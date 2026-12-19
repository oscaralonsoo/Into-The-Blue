using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{

    public class ObjectSpawner : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private FishCatalog fishCatalog;
        [SerializeField] private Bubble bubblePrefab;

        [Header("Posicion respecto al paciente")]
        [SerializeField] private Transform head;

        [Tooltip("Metros delante del paciente desde los que sale cada objeto.")]
        [SerializeField, Min(1f)] private float spawnDistance = 6f;

        [Tooltip("Metros delante del paciente a los que se cruza la zona de contacto.")]
        [SerializeField, Min(0.1f)] private float touchDistance = 0.5f;

        [Tooltip("Los peces de los lados salen mas abiertos de lo que llegan, para que se vea de lejos por donde vienen. " +
                 "1 = van en paralelo.")]
        [SerializeField, Min(1f)] private float startSpread = 2.5f;

        [Header("Seguir la mirada del paciente")]
        [Tooltip("Grados que tiene que girarse el paciente para que los objetos cambien de direccion. " +
                 "Tiene que ser mayor que el giro normal al mirar un objeto que pasa por el lado.")]
        [SerializeField, Range(10f, 90f)] private float turnTolerance = 30f;

        [Tooltip("Metros que tiene que desplazarse el paciente para que los objetos vayan a su nueva posicion.")]
        [SerializeField, Min(0.1f)] private float moveTolerance = 0.3f;

        [Tooltip("Segundos de suavizado, para ignorar miradas rapidas hacia un lado.")]
        [SerializeField, Min(0.05f)] private float gazeSmoothing = 0.7f;

        [Tooltip("Metros por debajo de la altura de pie a partir de los que se considera agachado. " +
                 "Agachado no se actualiza la direccion, porque la cabeza se inclina hacia delante.")]
        [SerializeField, Min(0.05f)] private float crouchMargin = 0.15f;

        [Header("Ritmo")]
        [Tooltip("Segundos hasta el primer objeto de cada mision.")]
        [SerializeField, Min(0f)] private float firstSpawnDelay = 1.5f;

        [Tooltip("Niveles de altura del patron 'cycle' (alto, medio, bajo, medio...).")]
        [SerializeField, Range(2, 9)] private int cycleSteps = 5;

        public int ActiveCount => unresolved;

        public IReadOnlyList<TargetObject> Active => active;

        public event Action<TargetObject, bool> OnObjectResolved;

        public event Action<TargetObject> OnObjectSpawned;

        private readonly List<TargetObject> active = new List<TargetObject>();
        private List<Fish> enabledFish = new List<Fish>();
        private GameConfig config;
        private CalibrationService calibration;
        private Coroutine loop;
        private int unresolved;
        private int cycleIndex;
        private int practiceObjects;
        private readonly List<int> lanes = new List<int>();

        // Direccion y posicion del paciente que usan los objetos nuevos.
        private Vector3 frameOrigin = Vector3.zero;
        private Vector3 frameForward = Vector3.forward;
        private Vector3 gazePosition;
        private Vector3 gazeForward = Vector3.forward;

        public void BeginMission(GameConfig gameConfig, CalibrationService calibrationService, int practice = 0)
        {
            ClearAll();

            practiceObjects = practice;

            config = gameConfig;
            calibration = calibrationService;
            cycleIndex = 0;
            lanes.Clear();

            CapturePlayerFrame();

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

        /// <summary>Toma ahora mismo la posicion del paciente y hacia donde mira.</summary>
        public void CapturePlayerFrame()
        {
            if (!TryReadHead(out Vector3 position, out Vector3 forward))
            {
                UnityEngine.Debug.LogError("[ObjectSpawner] No hay cabeza asignada ni Camera.main.");
                return;
            }

            frameOrigin = gazePosition = position;
            frameForward = gazeForward = forward;
        }

        private void Update()
        {
            if (loop == null || Time.deltaTime <= 0f) return;
            if (!TryReadHead(out Vector3 position, out Vector3 forward)) return;
            if (position.y < calibration.StandingHeadY - crouchMargin) return;

            // Al ir a por un pez de un lado el paciente se gira y se inclina: no es que haya cambiado de sitio.
            if (active.Exists(o => o != null && o.State == ObjectState.Touchable)) return;

            float blend = 1f - Mathf.Exp(-Time.deltaTime / gazeSmoothing);
            gazePosition = Vector3.Lerp(gazePosition, position, blend);
            gazeForward = Vector3.RotateTowards(gazeForward, forward,
                Vector3.Angle(gazeForward, forward) * Mathf.Deg2Rad * blend, 0f);
        }

        /// <summary>
        /// Se llama antes de crear cada objeto. Solo cambia si el paciente se ha girado o movido de verdad:
        /// si siguiera cada mirada, mirar un pez que pasa por el lado desviaria el siguiente y acabaria girando.
        /// </summary>
        private void FollowPlayer()
        {
            if (Vector3.Angle(frameForward, gazeForward) > turnTolerance) frameForward = gazeForward;

            Vector3 moved = gazePosition - frameOrigin;
            moved.y = 0f;
            if (moved.magnitude > moveTolerance) frameOrigin = gazePosition;
        }

        private bool TryReadHead(out Vector3 position, out Vector3 forward)
        {
            Transform source = head;
            if (source == null && Camera.main != null) source = Camera.main.transform;

            position = source != null ? source.position : Vector3.zero;
            // A partir del eje derecho: tambien vale si el paciente mira hacia el suelo.
            forward = source != null ? Vector3.Cross(source.right, Vector3.up).normalized : Vector3.zero;
            return forward != Vector3.zero;
        }

        public void StopSpawning()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
        }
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

        public bool TouchNextTouchable()
        {
            foreach (var obj in active)
            {
                if (obj != null && obj.State == ObjectState.Touchable && obj.TryTouch()) return true;
            }

            return false;
        }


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
            float radius = prefab.RadiusForBaseScale(config.difficulty.objectScale);

            FollowPlayer();
            Vector3 right = Vector3.Cross(Vector3.up, frameForward);

            float side = NextSide();

            Vector3 target = frameOrigin + frameForward * touchDistance + right * side;
            target.y = calibration.TargetWorldY(height, radius);
            Vector3 start = target + frameForward * spawnDistance + right * (side * (startSpread - 1f));

            TargetObject obj = Instantiate(prefab, start, Quaternion.identity);
            obj.Initialize(start, target, config.difficulty.objectSpeed, config.difficulty.objectScale, height,
                config.difficulty.movement);

            obj.OnTouched += HandleTouched;
            obj.OnMissed += HandleMissed;

            active.RemoveAll(o => o == null);
            active.Add(obj);
            unresolved++;

            OnObjectSpawned?.Invoke(obj);
        }

        /// <summary>Metros hacia la derecha (o la izquierda, si es negativo) por los que llega el siguiente objeto.</summary>
        private float NextSide()
        {
            // Se reparten por tandas barajadas: salen todos los lados sin que se pueda adivinar el siguiente.
            if (lanes.Count == 0) lanes.AddRange(config.LaneRound());
            int index = UnityEngine.Random.Range(0, lanes.Count);
            int lane = lanes[index];
            lanes.RemoveAt(index);

            // La altura da una idea de lo que alcanzan los brazos: a los pacientes bajos les llegan mas cerca.
            const float referenceHeadY = 1.65f;
            float build = Mathf.Clamp(calibration.StandingHeadY / referenceHeadY, 0.75f, 1.1f);
            return config.LaneToMeters(lane) * build * UnityEngine.Random.Range(0.85f, 1f);
        }

        private float NextHeight()
        {
            var d = config.difficulty;

            switch (d.Pattern)
            {
                case HeightPattern.Fixed:
                    return d.fixedHeight;

                case HeightPattern.Random:
                    return UnityEngine.Random.Range(d.heightMin, d.heightMax);

                case HeightPattern.Alternate:
                    return cycleIndex++ % 2 == 0 ? d.heightMax : d.heightMin;

                default:
                    int period = 2 * (cycleSteps - 1);
                    int pos = cycleIndex % period;
                    cycleIndex++;

                    int level = pos < cycleSteps ? pos : period - pos;
                    float t = 1f - (float)level / (cycleSteps - 1);
                    return Mathf.Lerp(d.heightMin, d.heightMax, t);
            }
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