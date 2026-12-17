using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Crea los objetos de una mision: burbujas en el modo A, peces en B y C.
    /// Decide cuando aparece cada uno (intervalo del JSON), a que altura (patron + rango), en que lado
    /// (GameConfig.PickLane) y los lanza hacia el paciente con TargetObject.Initialize().
    /// No sabe nada de misiones ni descansos: lo gobierna SessionManager.
    /// </summary>
    public class ObjectSpawner : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private FishCatalog fishCatalog;
        [SerializeField] private Bubble bubblePrefab;

        [Header("Posicion respecto al paciente")]
        [Tooltip("Referencia del paciente: de aqui salen su posicion y hacia donde mira. Normalmente el XR Origin.")]
        [SerializeField] private Transform playerAnchor;

        [Tooltip("Metros delante del paciente desde los que sale cada objeto.")]
        [SerializeField, Min(1f)] private float spawnDistance = 6f;

        [Tooltip("Metros delante del paciente a los que se cruza la zona de contacto.")]
        [SerializeField, Min(0.1f)] private float touchDistance = 0.5f;

        [Tooltip("Metros a izquierda o derecha en los modos B y C (lane = -1 o +1).")]
        [SerializeField, Min(0f)] private float laneOffset = 0.4f;

        [Header("Ritmo")]
        [Tooltip("Segundos hasta el primer objeto de cada mision.")]
        [SerializeField, Min(0f)] private float firstSpawnDelay = 1.5f;

        [Tooltip("Niveles de altura del patron 'cycle' (alto, medio, bajo, medio...).")]
        [SerializeField, Range(2, 9)] private int cycleSteps = 5;

        // ---- Lectura publica ----

        /// <summary>Objetos que han aparecido y aun no se han tocado ni han desaparecido.</summary>
        public int ActiveCount => unresolved;

        /// <summary>Objetos creados en esta mision (puede incluir alguno ya destruido: comprobar null).</summary>
        public IReadOnlyList<TargetObject> Active => active;

        /// <summary>Un objeto ha terminado: true = tocado, false = no tocado.</summary>
        public event Action<TargetObject, bool> OnObjectResolved;

        public event Action<TargetObject> OnObjectSpawned;

        // ---- Estado interno ----
        private readonly List<TargetObject> active = new List<TargetObject>();
        private List<Fish> enabledFish = new List<Fish>();
        private GameConfig config;
        private CalibrationService calibration;
        private Coroutine loop;
        private int unresolved;
        private int cycleIndex;
        private int practiceObjects;

        /// <summary>
        /// Empieza a crear objetos para una mision nueva. Con 'practice' mayor que 0 crea ese numero de
        /// objetos y para, sin tener en cuenta la duracion de la mision.
        /// </summary>
        public void BeginMission(GameConfig gameConfig, CalibrationService calibrationService, int practice = 0)
        {
            ClearAll();

            practiceObjects = practice;

            config = gameConfig;
            calibration = calibrationService;
            cycleIndex = 0;

            if (config.UsesBubbles)
            {
                if (bubblePrefab == null)
                {
                    UnityEngine.Debug.LogError("[ObjectSpawner] Falta asignar 'bubblePrefab' (modo A).");
                    return;
                }
            }
            else
            {
                enabledFish = fishCatalog != null
                    ? fishCatalog.ResolveEnabled(config.enabledFishTypes)
                    : new List<Fish>();

                if (enabledFish.Count == 0)
                {
                    UnityEngine.Debug.LogError("[ObjectSpawner] No hay peces disponibles: revisa el FishCatalog y enabledFishTypes.");
                    return;
                }
            }

            loop = StartCoroutine(SpawnLoop());
        }

        /// <summary>Deja de crear objetos. Los que ya estan en camino siguen su curso.</summary>
        public void StopSpawning()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
        }

        /// <summary>Para el spawner y elimina todos los objetos que queden.</summary>
        public void ClearAll()
        {
            StopSpawning();

            foreach (var obj in active)
            {
                if (obj == null) continue;
                obj.OnTouched -= HandleTouched;
                obj.OnMissed -= HandleMissed;
                Destroy(obj.gameObject);
            }

            active.Clear();
            unresolved = 0;
        }

        /// <summary>Para pruebas en el editor: toca el primer objeto que se pueda tocar ahora.</summary>
        public bool TouchNextTouchable()
        {
            foreach (var obj in active)
            {
                if (obj != null && obj.State == ObjectState.Touchable && obj.TryTouch()) return true;
            }

            return false;
        }

        // ------------------------------------------------------------------

        private IEnumerator SpawnLoop()
        {
            float elapsed = 0f;
            float wait = firstSpawnDelay;
            int spawned = 0;

            while (true)
            {
                float waited = 0f;
                while (waited < wait)
                {
                    waited += Time.deltaTime;
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                TargetObject prefab = ChoosePrefab();
                if (prefab == null) yield break;

                // La mision no se corta a medias: no sale ningun objeto que no llegue antes de que acabe.
                float speed = config.difficulty.objectSpeed * prefab.SpeedMultiplier;
                float travelTime = spawnDistance / Mathf.Max(0.01f, speed);
                if (practiceObjects == 0 && elapsed + travelTime > config.session.missionSeconds) yield break;

                Spawn(prefab);
                spawned++;
                if (spawned == practiceObjects) yield break;

                wait = UnityEngine.Random.Range(config.difficulty.spawnIntervalMin, config.difficulty.spawnIntervalMax);
            }
        }

        private TargetObject ChoosePrefab()
        {
            if (config.UsesBubbles) return bubblePrefab;
            return FishCatalog.PickWeighted(enabledFish);
        }

        private void Spawn(TargetObject prefab)
        {
            float height = NextHeight();
            float lane = config.PickLane();
            // Modo A: la burbuja se coloca justo por debajo de la cabeza, y para eso hace falta su radio real.
            float radius = config.UsesBubbles ? prefab.RadiusForBaseScale(config.difficulty.objectScale) : 0f;

            GetPlayerFrame(out Vector3 origin, out Vector3 forward, out Vector3 right);

            Vector3 target = origin + forward * touchDistance + right * (lane * laneOffset);
            target.y = calibration.TargetWorldY(height, radius);
            Vector3 start = target + forward * spawnDistance;

            TargetObject obj = Instantiate(prefab, start, Quaternion.identity);
            obj.Initialize(start, target, config.difficulty.objectSpeed, config.difficulty.objectScale, height);

            obj.OnTouched += HandleTouched;
            obj.OnMissed += HandleMissed;

            active.RemoveAll(o => o == null);
            active.Add(obj);
            unresolved++;

            OnObjectSpawned?.Invoke(obj);
        }

        /// <summary>Altura normalizada (0-1) del siguiente objeto, segun el patron del terapeuta.</summary>
        private float NextHeight()
        {
            var d = config.difficulty;

            switch (d.Pattern)
            {
                case HeightPattern.Fixed:
                    return d.fixedHeight;

                case HeightPattern.Random:
                    return UnityEngine.Random.Range(d.heightMin, d.heightMax);

                default: // Cycle: alto -> bajo -> alto, empezando por lo mas facil
                    int period = 2 * (cycleSteps - 1);
                    int pos = cycleIndex % period;
                    cycleIndex++;

                    int level = pos < cycleSteps ? pos : period - pos;
                    float t = 1f - (float)level / (cycleSteps - 1);
                    return Mathf.Lerp(d.heightMin, d.heightMax, t);
            }
        }

        private void GetPlayerFrame(out Vector3 origin, out Vector3 forward, out Vector3 right)
        {
            origin = Vector3.zero;
            forward = Vector3.forward;

            if (playerAnchor != null)
            {
                origin = playerAnchor.position;
                Vector3 flat = playerAnchor.forward;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f) forward = flat.normalized;
            }

            right = Vector3.Cross(Vector3.up, forward);
        }

        private void HandleTouched(TargetObject obj) => Resolve(obj, true);
        private void HandleMissed(TargetObject obj) => Resolve(obj, false);

        private void Resolve(TargetObject obj, bool touched)
        {
            unresolved = Mathf.Max(0, unresolved - 1);
            OnObjectResolved?.Invoke(obj, touched);
        }

        private void OnDestroy() => ClearAll();
    }
}