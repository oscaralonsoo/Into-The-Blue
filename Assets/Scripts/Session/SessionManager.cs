using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    public enum SessionState
    {
        Idle,
        Calibrating,
        Instructions,
        Mission,
        Rest,
        Finished,
        /// <summary>Modos A y B: la mision no empieza hasta que las manos estan en las barras.</summary>
        WaitingForBars,
        /// <summary>Mision de prueba con pocos objetos. No cuenta para los resultados.</summary>
        Practice
    }

    /// <summary>Lo que el paciente acaba de hacer bien.</summary>
    public enum PraiseReason { School, Shark, Jellyfish }

    public enum PauseReason
    {
        Therapist,
        /// <summary>El paciente ha soltado una barra. No cuenta como error.</summary>
        BarReleased,
        /// <summary>La ha pedido el paciente con la mano. La puede reanudar el mismo (PatientControls).</summary>
        Patient
    }

    /// <summary>
    /// Bucle de la sesion (GDD): calibracion -> instrucciones -> prueba -> [mision -> descanso] x N -> resumen.
    /// El terapeuta o el paciente pueden pausar o terminar en cualquier momento.
    ///
    /// La pausa usa Time.timeScale = 0: congela objetos, temporizadores y spawner a la vez,
    /// y se reanuda exactamente donde estaba. Todo lo del juego debe usar Time.deltaTime (escalado).
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private CalibrationService calibration;
        [SerializeField] private ObjectSpawner spawner;
        [Tooltip("Necesario en los modos A y B.")]
        [SerializeField] private BarService bars;

        [Header("Flujo")]
        [Tooltip("Segundos de cada tarjeta del tutorial.")]
        [SerializeField, Min(0f)] private float instructionsSeconds = 3.5f;

        [Tooltip("Objetos de la mision de prueba.")]
        [SerializeField, Min(1)] private int practiceObjects = 3;

        [Tooltip("Segundos maximos que se espera a que terminen los objetos en vuelo al acabar una mision.")]
        [SerializeField, Min(0f)] private float missionEndGraceSeconds = 15f;

        [Tooltip("Segundos para celebrar el final de cada mision, antes del descanso.")]
        [SerializeField, Min(0f)] private float celebrationSeconds = 3.5f;

        [Tooltip("Parte de un banco que hay que tocar para celebrarlo. Si se tocan menos no se dice nada.")]
        [SerializeField, Range(0f, 1f)] private float schoolPraiseShare = 0.5f;

        [Tooltip("Segundos que las manos deben estar en las barras antes de empezar cada mision.")]
        [SerializeField, Min(0f)] private float barsReadySeconds = 1f;
        [Tooltip("Descanso tambien tras la ultima mision. Por defecto no: se pasa directo al resumen.")]
        [SerializeField] private bool restAfterLastMission = false;

        [Tooltip("SOLO EN EL EDITOR: salta la calibracion y usa el rango por defecto (0.4 - 1.8 m). En el visor se ignora.")]
        [SerializeField] private bool skipCalibrationInEditor = true;

        [Tooltip("Empieza la sesion sola al dar a Play o al abrir la app. Util para probar en el visor sin panel ni mandos.")]
        [SerializeField] private bool startOnPlay = false;

        // ---- Lectura publica ----
        public GameConfig Config { get; private set; }
        public SessionState State { get; private set; } = SessionState.Idle;
        public bool IsRunning => runner != null;
        public bool IsPaused { get; private set; }

        /// <summary>Hay objetos que tocar: mision o mision de prueba.</summary>
        public bool IsPlaying => State == SessionState.Mission || State == SessionState.Practice;

        /// <summary>El descanso actual es opcional y se puede saltar ahora.</summary>
        public bool CanSkipRest => State == SessionState.Rest && !IsPaused && !Config.session.restMandatory;

        /// <summary>Motivo de la ultima pausa.</summary>
        public PauseReason PauseReason { get; private set; }

        /// <summary>Pausas por soltar una barra en esta sesion. Para las metricas.</summary>
        public int BarReleaseCount { get; private set; }

        /// <summary>Mision actual, empezando en 1. 0 si aun no ha empezado.</summary>
        public int MissionIndex { get; private set; }
        public int MissionCount => Config != null ? Config.MissionCount : 0;

        /// <summary>Segundos que quedan de la mision, del descanso o de las instrucciones.</summary>
        public float StateTimeRemaining { get; private set; }

        public int TouchedCount { get; private set; }
        public int MissedCount { get; private set; }
        public int ObjectsInFlight => spawner != null ? spawner.ActiveCount : 0;

        public event Action<SessionState> OnStateChanged;
        public event Action<TutorialTopic> OnTutorial;
        public event Action<int> OnMissionStarted;
        public event Action<int> OnMissionEnded;
        public event Action<bool> OnPauseChanged;

        /// <summary>true = se completaron todas las misiones, false = terminada antes por el terapeuta o el paciente.</summary>
        public event Action<bool> OnSessionFinished;

        /// <summary>Un objeto ha terminado: true = tocado, false = no tocado.</summary>
        public event Action<TargetObject, bool> OnObjectResolved;

        /// <summary>Llega un banco de peces.</summary>
        public event Action OnSchoolArriving;

        /// <summary>Viene un tiburon y hay que agacharse.</summary>
        public event Action OnSharkWarning;

        /// <summary>true = esquivado, false = le ha rozado. Tambien en la mision de prueba.</summary>
        public event Action<bool> OnSharkResolved;

        /// <summary>Llega una medusa: no hay que tocarla.</summary>
        public event Action OnJellyfishArriving;

        /// <summary>true = evitada, false = la mano la ha tocado. Tambien en la mision de prueba.</summary>
        public event Action<bool> OnJellyfishResolved;

        /// <summary>Ha seguido un banco, esquivado un tiburon o evitado una medusa. Tambien en la mision de prueba.</summary>
        public event Action<PraiseReason> OnPraise;

        private Coroutine runner;
        private bool skipRest;

        private void Start()
        {
            if (startOnPlay) StartSession();
        }

        private void OnEnable()
        {
            if (spawner == null) return;
            spawner.OnObjectResolved += HandleObjectResolved;
            spawner.OnSchoolArriving += HandleSchoolArriving;
            spawner.OnSharkWarning += HandleSharkWarning;
            spawner.OnSharkResolved += HandleSharkResolved;
            spawner.OnJellyfishArriving += HandleJellyfishArriving;
            spawner.OnJellyfishResolved += HandleJellyfishResolved;
            spawner.OnJellyfishStayed += PraiseJellyfish;
            spawner.OnSchoolFinished += HandleSchoolFinished;
        }

        private void OnDisable()
        {
            if (spawner != null)
            {
                spawner.OnObjectResolved -= HandleObjectResolved;
                spawner.OnSchoolArriving -= HandleSchoolArriving;
                spawner.OnSharkWarning -= HandleSharkWarning;
                spawner.OnSharkResolved -= HandleSharkResolved;
                spawner.OnJellyfishArriving -= HandleJellyfishArriving;
                spawner.OnJellyfishResolved -= HandleJellyfishResolved;
                spawner.OnJellyfishStayed -= PraiseJellyfish;
                spawner.OnSchoolFinished -= HandleSchoolFinished;
            }
            if (IsPaused) SetPaused(false);
        }

        // ------------------------------------------------------------------
        // Control (lo llaman el terapeuta, la UI o el panel de depuracion)
        // ------------------------------------------------------------------

        /// <summary>Empieza una sesion. Sin parametro, carga el JSON de disco.</summary>
        public void StartSession(GameConfig config = null)
        {
            if (IsRunning) return;
            if (calibration == null || spawner == null)
            {
                UnityEngine.Debug.LogError("[SessionManager] Faltan referencias (calibration o spawner) en el Inspector.");
                return;
            }

            Config = config ?? GameConfig.Load();
            Config.Validate();

            if (Config.UsesBars && bars == null)
            {
                UnityEngine.Debug.LogError("[SessionManager] Los modos A y B necesitan 'bars' en el Inspector.");
                return;
            }

            MissionIndex = 0;
            TouchedCount = 0;
            MissedCount = 0;
            BarReleaseCount = 0;

            runner = StartCoroutine(RunSession());
        }

        public void Pause(PauseReason reason = PauseReason.Therapist)
        {
            if (!IsRunning || IsPaused) return;

            PauseReason = reason;
            if (reason == PauseReason.BarReleased) BarReleaseCount++;
            SetPaused(true);
        }

        public void Resume()
        {
            if (IsRunning && IsPaused) SetPaused(false);
        }

        /// <summary>Termina la sesion antes de tiempo.</summary>
        public void EndSession()
        {
            if (!IsRunning) return;

            StopCoroutine(runner);
            if (State == SessionState.Calibrating)
            {
                calibration.Cancel();
                if (bars != null) bars.Clear();
            }
            Finish(false);
        }

        /// <summary>Salta el descanso, solo si es opcional.</summary>
        public void SkipRest()
        {
            if (CanSkipRest) skipRest = true;
        }

        // ------------------------------------------------------------------
        // Bucle
        // ------------------------------------------------------------------

        private IEnumerator RunSession()
        {
            // 1. Calibracion
            SetState(SessionState.Calibrating);
            if (bars != null) bars.Clear();
            if (skipCalibrationInEditor && UnityEngine.Application.isEditor)
            {
                if (Config.UsesBars) bars.UseDefault(Config);
                calibration.UseDefault(Config);
            }
            else
            {
                // Primero las barras: el paciente las necesita para agacharse en la calibracion del rango.
                if (Config.UsesBars)
                {
                    bars.Begin(Config);
                    while (!bars.IsCalibrated) yield return null;
                }

                calibration.Begin(Config);
                while (!calibration.IsCalibrated) yield return null;

                // Un momento para ver que ha salido bien.
                yield return CountDown(1.5f, false);
            }

            // 2. Instrucciones, solo las que hacen falta
            SetState(SessionState.Instructions);
            List<TutorialTopic> lessons = Config.PendingTutorial();
            foreach (TutorialTopic topic in lessons)
            {
                OnTutorial?.Invoke(topic);
                yield return CountDown(instructionsSeconds, false);
            }

            // 3. Mision de prueba, si es la primera vez que toca peces o burbujas
            bool firstTime = lessons.Contains(TutorialTopic.TouchFish) || lessons.Contains(TutorialTopic.TouchBubbles);
            if (firstTime) yield return RunPractice();
            RememberTutorial(lessons);

            // 4. Misiones con descanso
            int total = Config.MissionCount;
            for (int mission = 1; mission <= total; mission++)
            {
                MissionIndex = mission;
                yield return RunMission();

                bool isLast = mission == total;
                if (!isLast || restAfterLastMission) yield return RunRest();
            }

            Finish(true);
        }

        private void RememberTutorial(List<TutorialTopic> lessons)
        {
            Config.MarkTutorialSeen(lessons);
            if (!GameConfig.IsSavedPatient(Config.patientId)) return;

            Config.SavePatient();
            Config.Save();
        }

        private IEnumerator WaitForBars()
        {
            SetState(SessionState.WaitingForBars);

            float held = 0f;
            while (held < barsReadySeconds)
            {
                held = bars.AllHeld ? held + Time.deltaTime : 0f;
                yield return null;
            }
        }

        private IEnumerator RunPractice()
        {
            if (Config.UsesBars) yield return WaitForBars();

            SetState(SessionState.Practice);
            spawner.BeginMission(Config, calibration, practiceObjects);
            while (spawner.IsSpawning || spawner.ActiveCount > 0) yield return null;

            // Deja terminar el destello del ultimo objeto.
            yield return CountDown(1f, false);
            spawner.ClearAll();
        }

        private IEnumerator RunMission()
        {
            if (Config.UsesBars) yield return WaitForBars();

            SetState(SessionState.Mission);
            OnMissionStarted?.Invoke(MissionIndex);
            spawner.BeginMission(Config, calibration);

            // Duracion fija: la mision dura missionSeconds pase lo que pase.
            yield return CountDown(Config.session.missionSeconds, false);

            // El spawner ya no crea objetos que no lleguen a tiempo; se espera a que acaben los que van en camino.
            spawner.StopSpawning();
            float grace = 0f;
            while (spawner.ActiveCount > 0 && grace < missionEndGraceSeconds)
            {
                grace += Time.deltaTime;
                yield return null;
            }

            if (spawner.ActiveCount > 0) spawner.ClearAll();
            OnMissionEnded?.Invoke(MissionIndex);

            yield return CountDown(celebrationSeconds, false);
            spawner.ClearAll();
        }

        private IEnumerator RunRest()
        {
            SetState(SessionState.Rest);
            skipRest = false;
            yield return CountDown(Config.session.restSeconds, true);
        }

        /// <summary>Espera 'duration' segundos de juego (respeta la pausa) actualizando StateTimeRemaining.</summary>
        private IEnumerator CountDown(float duration, bool skippable)
        {
            float elapsed = 0f;
            StateTimeRemaining = duration;

            while (elapsed < duration && !(skippable && skipRest))
            {
                elapsed += Time.deltaTime;
                StateTimeRemaining = Mathf.Max(0f, duration - elapsed);
                yield return null;
            }

            StateTimeRemaining = 0f;
        }

        private void Finish(bool completed)
        {
            runner = null;
            spawner.ClearAll();
            SetPaused(false);
            StateTimeRemaining = 0f;

            SetState(SessionState.Finished);
            OnSessionFinished?.Invoke(completed);
        }

        // ------------------------------------------------------------------

        private void SetState(SessionState next)
        {
            State = next;
            UnityEngine.Debug.Log($"[SessionManager] {next}" + (next == SessionState.Mission ? $" {MissionIndex}/{MissionCount}" : string.Empty));
            OnStateChanged?.Invoke(next);
        }

        private void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;

            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            OnPauseChanged?.Invoke(paused);
        }

        private void HandleSchoolArriving() => OnSchoolArriving?.Invoke();
        private void HandleSharkWarning() => OnSharkWarning?.Invoke();
        private void HandleSharkResolved(bool dodged)
        {
            OnSharkResolved?.Invoke(dodged);
            if (dodged) OnPraise?.Invoke(PraiseReason.Shark);
        }

        private void PraiseJellyfish() => OnPraise?.Invoke(PraiseReason.Jellyfish);

        private void HandleSchoolFinished(int touched, int total)
        {
            if (touched > 0 && touched >= total * schoolPraiseShare) OnPraise?.Invoke(PraiseReason.School);
        }
        private void HandleJellyfishArriving() => OnJellyfishArriving?.Invoke();
        private void HandleJellyfishResolved(bool avoided) => OnJellyfishResolved?.Invoke(avoided);

        private void HandleObjectResolved(TargetObject obj, bool touched)
        {
            if (State == SessionState.Practice) return;

            if (touched) TouchedCount++;
            else MissedCount++;

            OnObjectResolved?.Invoke(obj, touched);
        }
    }
}