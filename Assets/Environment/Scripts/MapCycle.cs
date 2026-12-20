using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Cambia de mapa en cada mision. El cambio se hace durante el descanso, poco a poco y sin mover
    /// el suelo ni al paciente: la luz se funde, y la decoracion se encoge y crece desde la arena.
    /// </summary>
    public class MapCycle : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [Tooltip("En el orden en que salen. Al llegar al ultimo se vuelve a empezar.")]
        [SerializeField] private SeaMap[] maps;
        [SerializeField, Min(0.1f)] private float changeSeconds = 4f;

        [Header("Escena")]
        [SerializeField] private Light sun;
        [SerializeField] private Renderer sand;
        [SerializeField] private Renderer waterSurface;
        [SerializeField] private VolumetricLightRays rays;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int CausticColor = Shader.PropertyToID("_CausticColor");
        private static readonly int CausticStrength = Shader.PropertyToID("_CausticStrength");
        private static readonly int DeepColor = Shader.PropertyToID("_DeepColor");
        private static readonly int LightColor = Shader.PropertyToID("_LightColor");
        private static readonly int RayColor = Shader.PropertyToID("_Color");
        private static readonly int RayIntensity = Shader.PropertyToID("_Intensity");

        private class Item
        {
            public Transform transform;
            public Vector3 fullScale;
            public float delay;
        }

        private class Decoration
        {
            public GameObject root;
            public readonly List<Item> items = new List<Item>();
            public ParticleSystem[] particles;
            /// <summary>0 = escondida, 1 = entera.</summary>
            public float amount;
        }

        private readonly List<Decoration> decorations = new List<Decoration>();
        private SeaMap.Look sceneLook;
        private SeaMap.Look shown;
        private Material rayMaterial;
        private Camera view;
        private int current;

        /// <summary>Mapa que se ve, o al que se esta cambiando.</summary>
        public SeaMap Current => maps[current];

        private IEnumerator Start()
        {
            // UnderwaterEnvironment y VolumetricLightRays preparan la escena en su Start.
            yield return null;

            view = Camera.main;
            rayMaterial = rays.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            sceneLook = ReadScene();

            // Todo se crea ahora, para que no haya tirones al cambiar de mapa.
            foreach (SeaMap map in maps) decorations.Add(Build(map));

            Apply(LookOf(Current));
            SetAmount(decorations[current], 1f);
        }

        private void OnEnable() => manager.OnStateChanged += HandleState;
        private void OnDisable() => manager.OnStateChanged -= HandleState;

        private void HandleState(SessionState state)
        {
            if (state == SessionState.Calibrating) ShowForMission(1, manager.Config.map);
            else if (state == SessionState.Rest) ShowForMission(manager.MissionIndex + 1, manager.Config.map);
        }

        // --- Eleccion del terapeuta ---

        /// <summary>'id' vacio = cambia en cada mision.</summary>
        public string DisplayName(string id)
        {
            int index = IndexOf(id);
            return index < 0 ? "Van canviant" : maps[index].DisplayName;
        }

        /// <summary>Siguiente opcion del menu: primero "van cambiando" y despues cada mapa.</summary>
        public string NextId(string id, int direction)
        {
            int count = maps.Length + 1;
            int next = (IndexOf(id) + 1 + direction + count) % count;
            return next == 0 ? string.Empty : maps[next - 1].Id;
        }

        /// <summary>Mapa de una mision (empezando en 1). Con un mapa elegido, siempre es ese.</summary>
        public void ShowForMission(int mission, string chosenId)
        {
            int chosen = IndexOf(chosenId);
            Show(chosen >= 0 ? chosen : (mission - 1) % maps.Length);
        }

        /// <summary>El siguiente, para ambientar el menu principal.</summary>
        public void ShowNext() => Show((current + 1) % maps.Length);

        private int IndexOf(string id) => Array.FindIndex(maps, map => map.Id == id);

        // --- Cambio ---

        private void Show(int index)
        {
            if (index == current) return;
            current = index;

            // Si aun no se ha preparado la escena, basta con recordar cual toca: lo pone Start.
            if (decorations.Count == 0) return;

            StopAllCoroutines();
            StartCoroutine(Change(decorations[index], LookOf(maps[index])));
        }

        private IEnumerator Change(Decoration next, SeaMap.Look to)
        {
            SeaMap.Look from = shown;
            float step = 2f / changeSeconds;

            for (float t = 0f; t < 1f; t += Time.deltaTime / changeSeconds)
            {
                Apply(SeaMap.Look.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));

                // Primero se va la decoracion anterior y luego llega la nueva.
                foreach (Decoration decoration in decorations)
                {
                    float target = decoration == next && t > 0.5f ? 1f : 0f;
                    if (decoration == next && target < decoration.amount) continue;
                    SetAmount(decoration, Mathf.MoveTowards(decoration.amount, target, step * Time.deltaTime));
                }
                yield return null;
            }

            Apply(to);
            foreach (Decoration decoration in decorations) SetAmount(decoration, decoration == next ? 1f : 0f);
        }

        private Decoration Build(SeaMap map)
        {
            var decoration = new Decoration { root = new GameObject(map.Id) };
            decoration.root.transform.SetParent(transform, false);

            if (map.Decoration != null)
            {
                foreach (Transform child in Instantiate(map.Decoration, decoration.root.transform).transform)
                {
                    // Las particulas no crecen: empiezan a salir.
                    if (child.GetComponent<ParticleSystem>() != null) continue;

                    decoration.items.Add(new Item
                    {
                        transform = child,
                        fullScale = child.localScale,
                        delay = UnityEngine.Random.value * 0.5f
                    });
                }
            }

            decoration.particles = decoration.root.GetComponentsInChildren<ParticleSystem>();
            decoration.root.SetActive(false);
            return decoration;
        }

        /// <summary>Cada pieza crece un poco antes o despues que las demas.</summary>
        private static void SetAmount(Decoration decoration, float amount)
        {
            if (Mathf.Approximately(decoration.amount, amount)) return;

            bool arriving = amount > decoration.amount;
            decoration.amount = amount;
            decoration.root.SetActive(amount > 0f);
            foreach (ParticleSystem system in decoration.particles)
            {
                // Al irse, las que quedan acaban su vida deprisa en vez de desaparecer de golpe.
                ParticleSystem.MainModule main = system.main;
                main.simulationSpeed = arriving ? 1f : 5f;
                if (arriving && !system.isEmitting) system.Play(false);
                else if (!arriving && system.isEmitting) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            foreach (Item item in decoration.items)
            {
                float grown = Mathf.SmoothStep(0f, 1f, (amount - item.delay) / 0.5f);
                item.transform.localScale = item.fullScale * Mathf.Max(0.001f, grown);
            }
        }

        // --- Aspecto ---

        private SeaMap.Look LookOf(SeaMap map) => map.UseSceneLook ? sceneLook : map.Settings;

        private SeaMap.Look ReadScene() => new SeaMap.Look
        {
            water = RenderSettings.fogColor,
            fogDensity = RenderSettings.fogDensity,
            surfaceDeep = waterSurface.material.GetColor(DeepColor),
            surfaceLight = waterSurface.material.GetColor(LightColor),
            ambient = RenderSettings.ambientLight,
            sun = sun.color,
            sunIntensity = sun.intensity,
            rays = rayMaterial.GetColor(RayColor),
            raysIntensity = rayMaterial.GetFloat(RayIntensity),
            sand = sand.material.GetColor(BaseColor),
            caustics = sand.material.GetColor(CausticColor),
            causticsStrength = sand.material.GetFloat(CausticStrength)
        };

        private void Apply(SeaMap.Look look)
        {
            shown = look;

            RenderSettings.fogColor = look.water;
            RenderSettings.fogDensity = look.fogDensity;
            RenderSettings.ambientLight = look.ambient;
            view.backgroundColor = look.water;
            sun.color = look.sun;
            sun.intensity = look.sunIntensity;

            // .material es una copia de esta escena: los materiales del proyecto no se tocan.
            waterSurface.material.SetColor(DeepColor, look.surfaceDeep);
            waterSurface.material.SetColor(LightColor, look.surfaceLight);
            rayMaterial.SetColor(RayColor, look.rays);
            rayMaterial.SetFloat(RayIntensity, look.raysIntensity);
            sand.material.SetColor(BaseColor, look.sand);
            sand.material.SetColor(CausticColor, look.caustics);
            sand.material.SetFloat(CausticStrength, look.causticsStrength);
        }
    }
}
