using System;
using System.Collections;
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
        Finished
    }

    /// <summary>
    /// Bucle de la sesion (GDD): calibracion -> instrucciones -> [mision -> descanso] x N -> resumen.
    /// El terapeuta puede pausar, reanudar o terminar en cualquier momento.
    ///
    /// La pausa usa Time.timeScale = 0: congela objetos, temporizadores y spawner a la vez,
    /// y se reanuda exactamente donde estaba. Todo lo del juego debe usar Time.deltaTime (escalado).
    /// </summary>
    public class SessionManager : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private CalibrationService calibration;
        [SerializeField] private ObjectSpawner spawner;

        [Header("Flujo")]
        [Tooltip("Segundos de la pantalla de instrucciones (de momento solo una espera; la UI se engancha a OnStateChanged).")]
        [SerializeField, Min(0f)] private float instructionsSeconds = 3f;

        [Tooltip("Segundos maximos que se espera a que terminen los objetos en vuelo al acabar una mision.")]
        [SerializeField, Min(0f)] private float missionEndGraceSeconds = 15f;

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

        /// <summary>Mision actual, empezando en 1. 0 si aun no ha empezado.</summary>
        public int MissionIndex { get; private set; }
        public int MissionCount => Config != null ? Config.MissionCount : 0;

        /// <summary>Segundos que quedan de la mision, del descanso o de las instrucciones.</summary>
        public float StateTimeRemaining { get; private set; }

        public int TouchedCount { get; private set; }
        public int MissedCount { get; private set; }
        public int ObjectsInFlight => spawner != null ? spawner.ActiveCount : 0;

        public event Action<SessionState> OnStateChanged;
        public event Action<int> OnMissionStarted;
        public event Action<int> OnMissionEnded;
        public event Action<bool> OnPauseChanged;

        /// <summary>true = se completaron todas las misiones, false = terminada antes por el terapeuta o el paciente.</summary>
        public event Action<bool> OnSessionFinished;

        /// <summary>Un objeto ha terminado: true = tocado, false = no tocado.</summary>
        public event Action<TargetObject, bool> OnObjectResolved;

        private Coroutine runner;
        private bool skipRest;

        private void Start()
        {
            if (startOnPlay) StartSession();
        }

        private void OnEnable()
        {
            if (spawner != null) spawner.OnObjectResolved += HandleObjectResolved;
        }

        private void OnDisable()
        {
            if (spawner != null) spawner.OnObjectResolved -= HandleObjectResolved;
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

            MissionIndex = 0;
            TouchedCount = 0;
            MissedCount = 0;

            runner = StartCoroutine(RunSession());
        }

        public void Pause()
        {
            if (IsRunning && !IsPaused) SetPaused(true);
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
            if (State == SessionState.Calibrating) calibration.Cancel();
            Finish(false);
        }

        /// <summary>
        /// Salta el descanso. Si es obligatorio solo funciona con force = true
        /// (por ejemplo, si lo pide el terapeuta).
        /// </summary>
        public void SkipRest(bool force = false)
        {
            if (State != SessionState.Rest) return;
            if (force || !Config.session.restMandatory) skipRest = true;
        }

        // ------------------------------------------------------------------
        // Bucle
        // ------------------------------------------------------------------

        private IEnumerator RunSession()
        {
            // 1. Calibracion
            SetState(SessionState.Calibrating);
            if (skipCalibrationInEditor && UnityEngine.Application.isEditor)
            {
                calibration.UseDefault(Config);
            }
            else
            {
                calibration.Begin(Config);
                while (!calibration.IsCalibrated) yield return null;
            }

            // 2. Instrucciones
            SetState(SessionState.Instructions);
            yield return CountDown(instructionsSeconds, false);

            // 3. Misiones con descanso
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

        private IEnumerator RunMission()
        {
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

            spawner.ClearAll();
            OnMissionEnded?.Invoke(MissionIndex);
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

        private void HandleObjectResolved(TargetObject obj, bool touched)
        {
            if (touched) TouchedCount++;
            else MissedCount++;

            OnObjectResolved?.Invoke(obj, touched);
        }
    }
}