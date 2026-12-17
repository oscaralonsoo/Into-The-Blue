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

        private CalibrationData frameCalibration;
        private bool hasFrame;
        private Vector3 frameOrigin = Vector3.zero;
        private Vector3 frameForward = Vector3.forward;
        private Vector3 frameRight = Vector3.right;

        public void BeginMission(GameConfig gameConfig, CalibrationService calibrationService, int practice = 0)
        {
            ClearAll();

            practiceObjects = practice;

            config = gameConfig;
            calibration = calibrationService;
            cycleIndex = 0;

            if (!hasFrame || frameCalibration != calibration.Data) CapturePlayerFrame();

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

        public void CapturePlayerFrame()
        {
            Transform source = head;
            if (source == null && Camera.main != null) source = Camera.main.transform;

            if (source == null)
            {
                UnityEngine.Debug.LogError("[ObjectSpawner] No hay cabeza asignada ni Camera.main.");
                return;
            }

            Vector3 flat = source.forward;
            flat.y = 0f;

            frameOrigin = source.position;
            frameForward = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
            frameRight = Vector3.Cross(Vector3.up, frameForward);
            frameCalibration = calibration != null ? calibration.Data : null;
            hasFrame = true;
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
            float lane = config.PickLane();
            float radius = config.UsesBubbles ? prefab.RadiusForBaseScale(config.difficulty.objectScale) : 0f;

            Vector3 target = frameOrigin + frameForward * touchDistance
                             + frameRight * (lane * config.difficulty.laneOffset);
            target.y = calibration.TargetWorldY(height, radius);
            Vector3 start = target + frameForward * spawnDistance;

            TargetObject obj = Instantiate(prefab, start, Quaternion.identity);
            obj.Initialize(start, target, config.difficulty.objectSpeed, config.difficulty.objectScale, height);

            obj.OnTouched += HandleTouched;
            obj.OnMissed += HandleMissed;

            active.RemoveAll(o => o == null);
            active.Add(obj);
            unresolved++;

            OnObjectSpawned?.Invoke(obj);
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