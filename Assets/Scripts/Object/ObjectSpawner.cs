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
        [SerializeField] private Shark sharkPrefab;
        [SerializeField] private Jellyfish jellyfishPrefab;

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

        [Header("Tiburon")]
        [Tooltip("Metros delante del paciente desde los que sale.")]
        [SerializeField, Min(2f)] private float sharkDistance = 9f;
        [Tooltip("Multiplica la velocidad de los objetos.")]
        [SerializeField, Min(0.1f)] private float sharkSpeed = 1.4f;
        [Tooltip("Segundos sin peces antes y despues de que llegue, para que solo haya que pensar en agacharse.")]
        [SerializeField, Min(0f)] private float sharkClearSeconds = 3f;

        [Header("Medusa")]
        [Tooltip("Altura en la que flota: entre los peces bajos y los altos.")]
        [SerializeField, Range(0f, 1f)] private float jellyfishHeight = 0.65f;
        [Tooltip("Metros libres entre ella y los peces, para que quepa la mano.")]
        [SerializeField, Min(0f)] private float jellyfishGap = 0.12f;
        [Tooltip("Boton de pausa: la medusa nunca se pone delante, para poder pulsarlo siempre.")]
        [SerializeField] private Transform pauseButton;
        [SerializeField, Min(0f)] private float pauseClearance = 0.1f;
        [Tooltip("Segundos que tienen que faltar para el siguiente tiburon. Si la medusa sigue ahi cuando se avisa, se va.")]
        [SerializeField, Min(0f)] private float jellyfishBeforeShark = 8f;

        /// <summary>Medusa que hay que evitar ahora, o null.</summary>
        public Jellyfish Jellyfish { get; private set; }

        /// <summary>Objetos, tiburones y medusas que todavia no han terminado.</summary>
        public int ActiveCount =>
            unresolved + (shark != null && !sharkResolved ? 1 : 0) + (Jellyfish != null ? 1 : 0);

        /// <summary>Todavia tiene que salir algo.</summary>
        public bool IsSpawning => loop != null;

        public IReadOnlyList<TargetObject> Active => active;

        public event Action<TargetObject, bool> OnObjectResolved;

        public event Action<TargetObject> OnObjectSpawned;

        /// <summary>Viene un tiburon: es el momento de avisar al paciente.</summary>
        public event Action OnSharkWarning;

        /// <summary>true = esquivado, false = le ha rozado.</summary>
        public event Action<bool> OnSharkResolved;

        /// <summary>Llega una medusa.</summary>
        public event Action OnJellyfishArriving;

        /// <summary>true = evitada, false = la mano la ha tocado.</summary>
        public event Action<bool> OnJellyfishResolved;

        private readonly List<TargetObject> active = new List<TargetObject>();
        private List<Fish> enabledFish = new List<Fish>();
        private GameConfig config;
        private CalibrationService calibration;
        private Coroutine loop;
        private int unresolved;
        private Shark shark;
        private bool sharkResolved;
        private float lastObjectArrival;
        private float sharkArrival;
        private GameObject jellyfishObject;
        private float jellyfishEnd;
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
            lastObjectArrival = sharkArrival = float.NegativeInfinity;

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

            if (shark != null) Destroy(shark.gameObject);
            shark = null;

            if (jellyfishObject != null) Destroy(jellyfishObject);
            Jellyfish = null;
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
            yield return practiceObjects > 0 ? SpawnPractice() : SpawnMission();
            loop = null;
        }

        private IEnumerator SpawnPractice()
        {
            yield return new WaitForSeconds(firstSpawnDelay);

            for (int i = 0; i < practiceObjects; i++)
            {
                if (i > 0) yield return new WaitForSeconds(NextInterval());
                Spawn(ChoosePrefab());
                // Con el segundo pez, cuando ya se han leido las instrucciones.
                if (i == 1 && Jellies > 0) TrySendJellyfish();
            }

            // El primer tiburon sale en la prueba, donde no cuenta si le roza.
            if (config.difficulty.sharks > 0) yield return SendShark();
        }

        private IEnumerator SpawnMission()
        {
            float start = Time.time;
            float end = start + config.session.missionSeconds;

            // Repartidos por la mision. En las misiones cortas no caben todos.
            const float minSecondsPerShark = 20f;
            int sharks = Mathf.Min(config.difficulty.sharks, Mathf.FloorToInt(config.session.missionSeconds / minSecondsPerShark));
            int sharksSent = 0;
            int jelliesSent = 0;
            float SharkTime(int index) => start + config.session.missionSeconds * (index + 1) / (sharks + 1);

            yield return new WaitForSeconds(firstSpawnDelay);

            while (true)
            {
                if (sharksSent < sharks && Time.time + SharkTravelTime >= SharkTime(sharksSent))
                {
                    sharksSent++;
                    yield return SendShark();
                }

                bool jellyfishDue = jelliesSent < Jellies && Jellyfish == null
                    && Time.time >= start + config.session.missionSeconds * (jelliesSent + 0.1f) / Jellies;
                float nextShark = sharksSent < sharks ? SharkTime(sharksSent) : float.PositiveInfinity;
                if (jellyfishDue && HasTimeForJellyfish(end, nextShark) && TrySendJellyfish()) jelliesSent++;

                TargetObject prefab = ChoosePrefab();
                float travelTime = TravelTime(prefab);
                while (Time.time + travelTime < sharkArrival + sharkClearSeconds) yield return null;
                if (Time.time + travelTime > end) yield break;

                Spawn(prefab);
                yield return new WaitForSeconds(NextInterval());
            }
        }

        private float NextInterval() =>
            UnityEngine.Random.Range(config.difficulty.spawnIntervalMin, config.difficulty.spawnIntervalMax);

        private float TravelTime(TargetObject prefab) =>
            spawnDistance / Mathf.Max(0.01f, config.difficulty.objectSpeed * prefab.SpeedMultiplier);

        private float SharkSpeed => config.difficulty.objectSpeed * sharkSpeed;
        private float SharkTravelTime => sharkPrefab.TravelDistance(sharkDistance) / SharkSpeed;

        /// <summary>Espera a que los objetos que ya van de camino lleguen bastante antes que el tiburon.</summary>
        private IEnumerator SendShark()
        {
            // Un segundo mas, porque el objeto todavia se puede tocar un momento despues de llegar.
            float clearTime = lastObjectArrival + 1f + sharkPrefab.WarningSeconds;
            while (Time.time + SharkTravelTime < clearTime) yield return null;

            FollowPlayer();
            sharkArrival = Time.time + SharkTravelTime;
            sharkResolved = false;

            Transform headSource = head != null ? head : Camera.main.transform;
            shark = Instantiate(sharkPrefab);
            shark.Initialize(headSource, calibration.HeadRadius, frameOrigin + frameForward * sharkDistance, -frameForward,
                calibration.ClearanceWorldY(config.difficulty.sharkDepth), SharkSpeed, config.feedback);
            shark.OnWarning += HandleSharkWarning;
            shark.OnResolved += HandleSharkResolved;
        }

        private void HandleSharkWarning()
        {
            // Primero se aparta la medusa, para que solo haya que pensar en agacharse.
            if (Jellyfish != null) Jellyfish.Leave();
            OnSharkWarning?.Invoke();
        }

        private void HandleSharkResolved(bool dodged)
        {
            sharkResolved = true;
            OnSharkResolved?.Invoke(dodged);
        }

        /// <summary>Medusas por mision. En el modo A no hay: las dos manos estan en las barras.</summary>
        private int Jellies => config.UsesBubbles ? 0 : config.difficulty.jellyfish;

        private bool HasTimeForJellyfish(float missionEnd, float nextShark) =>
            Time.time + jellyfishPrefab.Duration <= missionEnd
            && Time.time >= sharkArrival + sharkClearSeconds
            && Time.time + jellyfishBeforeShark <= nextShark;

        /// <summary>False si no hay sitio sin tapar a un pez que ya viene.</summary>
        private bool TrySendJellyfish()
        {
            FollowPlayer();

            float y = calibration.TargetWorldY(jellyfishHeight, 0f);
            var places = new List<Vector3>();
            for (int lane = -1; lane <= 1; lane++)
            {
                Vector3 place = PointAt(LaneSide(lane), y);
                if (jellyfishPrefab.DistanceTo(place, pauseButton.position) < pauseClearance) continue;

                bool free = active.TrueForAll(o => o == null || IsFinished(o)
                    || IsClear(place, o.TargetPoint, o.CurrentTouchRadius));
                if (free) places.Add(place);
            }
            if (places.Count == 0) return false;

            Jellyfish = Instantiate(jellyfishPrefab);
            Jellyfish.Initialize(places[UnityEngine.Random.Range(0, places.Count)], frameForward, config.feedback);
            Jellyfish.OnResolved += HandleJellyfishResolved;
            jellyfishObject = Jellyfish.gameObject;
            jellyfishEnd = Time.time + jellyfishPrefab.Duration;
            OnJellyfishArriving?.Invoke();
            return true;
        }

        private void HandleJellyfishResolved(bool avoided)
        {
            Jellyfish = null;
            OnJellyfishResolved?.Invoke(avoided);
        }

        private static bool IsFinished(TargetObject obj) =>
            obj.State == ObjectState.Touched || obj.State == ObjectState.Missed;

        /// <summary>Hay sitio para tocar un objeto sin rozar la medusa.</summary>
        private bool IsClear(Vector3 jellyfishPlace, Vector3 target, float radius) =>
            Vector3.Distance(jellyfishPlace, target) >= jellyfishPrefab.ZoneRadius + radius + jellyfishGap;

        /// <summary>El lado que tocaba o, si ahi esta la medusa, otro que este libre.</summary>
        private float AvoidJellyfish(float side, float y, float radius, float arrival)
        {
            // El pez ya se puede tocar un poco antes de llegar, y la medusa tarda en apartarse.
            const float leaveMargin = 2f;
            if (Jellyfish == null || arrival > jellyfishEnd + leaveMargin) return side;
            if (IsClear(Jellyfish.Place, PointAt(side, y), radius)) return side;

            var sides = new List<float>();
            foreach (int lane in config.LaneRound())
            {
                float other = LaneSide(lane);
                if (IsClear(Jellyfish.Place, PointAt(other, y), radius)) sides.Add(other);
            }
            if (sides.Count > 0) return sides[UnityEngine.Random.Range(0, sides.Count)];

            // No cabe en ningun lado (peces muy grandes o sin separacion): se va la medusa.
            Jellyfish.Leave();
            return side;
        }

        /// <summary>Punto de la zona de contacto a 'side' metros del centro y a la altura 'y'.</summary>
        private Vector3 PointAt(float side, float y)
        {
            Vector3 point = frameOrigin + frameForward * touchDistance + Vector3.Cross(Vector3.up, frameForward) * side;
            point.y = y;
            return point;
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

            float y = calibration.TargetWorldY(height, radius);
            float side = AvoidJellyfish(NextSide(), y, radius, Time.time + TravelTime(prefab));

            Vector3 target = PointAt(side, y);
            Vector3 start = target + frameForward * spawnDistance + right * (side * (startSpread - 1f));

            TargetObject obj = Instantiate(prefab, start, Quaternion.identity);
            obj.Initialize(start, target, config.difficulty.objectSpeed, config.difficulty.objectScale, height,
                config.difficulty.movement);

            obj.OnTouched += HandleTouched;
            obj.OnMissed += HandleMissed;

            active.RemoveAll(o => o == null);
            active.Add(obj);
            unresolved++;
            lastObjectArrival = Time.time + TravelTime(prefab);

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

            return LaneSide(lane) * UnityEngine.Random.Range(0.85f, 1f);
        }

        private float LaneSide(int lane)
        {
            // La altura da una idea de lo que alcanzan los brazos: a los pacientes bajos les llegan mas cerca.
            const float referenceHeadY = 1.65f;
            float build = Mathf.Clamp(calibration.StandingHeadY / referenceHeadY, 0.75f, 1.1f);
            return config.LaneToMeters(lane) * build;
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