using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Registra todo lo que pasa en una sesion y lo guarda al terminar (ver SessionReport).
    /// Solo escucha: no cambia nada del juego.
    /// </summary>
    public class SessionRecorder : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private CalibrationService calibration;
        [SerializeField] private TouchDetector touchDetector;
        [SerializeField] private XROrigin xrOrigin;

        [Tooltip("Parte del rango calibrado que hay que bajar y subir para contar una repeticion.")]
        [SerializeField, Range(0.1f, 0.8f)] private float repetitionTravel = 0.15f;
        [Tooltip("Suaviza la altura medida para ignorar saltos del seguimiento, en segundos.")]
        [SerializeField, Min(0f)] private float smoothing = 0.05f;

        /// <summary>Sesion en curso o, si no hay, la ultima terminada.</summary>
        public SessionReport Report { get; private set; }

        /// <summary>Si en este arranque aun no ha habido sesion, recupera la ultima guardada. False si no hay ninguna.</summary>
        public bool LoadLatest()
        {
            Report ??= SessionReport.LoadLatest();
            return Report != null;
        }

        private PalmReader palms;
        private RepetitionCounter counter;
        private SessionReport.MissionRecord mission;
        private bool recording;
        private float startTime;
        private float pauseTime;
        private float missionTime;
        private float restTime;
        private float height;
        private bool hasHeight;
        private SessionState previousState;

        private void Awake()
        {
            palms = new PalmReader(xrOrigin);
            counter = new RepetitionCounter(repetitionTravel);
        }

        private void OnEnable()
        {
            manager.OnStateChanged += HandleState;
            manager.OnMissionEnded += HandleMissionEnded;
            manager.OnPauseChanged += HandlePause;
            manager.OnObjectResolved += HandleObject;
            manager.OnSharkResolved += HandleShark;
            manager.OnJellyfishResolved += HandleJellyfish;
            manager.OnSessionFinished += HandleFinished;
            touchDetector.OnTouch += HandleTouch;
        }

        private void OnDisable()
        {
            manager.OnStateChanged -= HandleState;
            manager.OnMissionEnded -= HandleMissionEnded;
            manager.OnPauseChanged -= HandlePause;
            manager.OnObjectResolved -= HandleObject;
            manager.OnSharkResolved -= HandleShark;
            manager.OnJellyfishResolved -= HandleJellyfish;
            manager.OnSessionFinished -= HandleFinished;
            touchDetector.OnTouch -= HandleTouch;
        }

        // El sistema puede cerrar la aplicacion al quitarse el visor: se guarda lo que haya.
        private void OnApplicationPause(bool paused)
        {
            if (paused && recording) Save(false);
        }

        // ------------------------------------------------------------------

        private void HandleState(SessionState state)
        {
            if (previousState == SessionState.Rest) EndRest(state);
            previousState = state;

            switch (state)
            {
                case SessionState.Calibrating:
                    Begin();
                    break;

                case SessionState.Instructions:
                    Report.calibrated = true;
                    Report.calibration = calibration.Data;
                    break;

                case SessionState.Mission:
                    mission = new SessionReport.MissionRecord { mission = manager.MissionIndex };
                    Report.missions.Add(mission);
                    missionTime = 0f;
                    hasHeight = false;
                    counter.Reset();
                    break;

                case SessionState.Rest:
                    Report.restsTaken++;
                    restTime = 0f;
                    break;
            }
        }

        private void Begin()
        {
            startTime = Time.realtimeSinceStartup;
            mission = null;
            recording = true;
            Report = new SessionReport
            {
                patientId = manager.Config.patientId,
                startedAt = Timestamp(),
                missionsPlanned = manager.MissionCount,
                // Copia: el menu puede cambiar la configuracion despues.
                config = JsonUtility.FromJson<GameConfig>(JsonUtility.ToJson(manager.Config))
            };
        }

        private void EndRest(SessionState next)
        {
            Report.restSeconds += restTime;
            bool cutShort = restTime < manager.Config.session.restSeconds - 0.5f;
            if (cutShort && next != SessionState.Finished) Report.restsSkipped++;
        }

        private void HandlePause(bool paused)
        {
            if (!recording) return;

            if (!paused)
            {
                Report.pausedSeconds += Time.realtimeSinceStartup - pauseTime;
                return;
            }

            pauseTime = Time.realtimeSinceStartup;
            if (manager.PauseReason == PauseReason.BarReleased && manager.State == SessionState.Mission)
                mission.barReleases++;
        }

        private void HandleObject(TargetObject obj, bool touched)
        {
            // Aparte: un banco son muchos pececitos para un solo gesto y cambiaria el resto de cifras.
            if (obj.InSchool)
            {
                if (touched) mission.schoolFishTouched++;
                else mission.schoolFishMissed++;
            }
            else if (touched) mission.touched++;
            else mission.missed++;

            Report.objects.Add(new SessionReport.ObjectRecord
            {
                mission = mission.mission,
                time = Round(missionTime),
                touched = touched,
                inSchool = obj.InSchool,
                targetHeight = Round(obj.TargetHeight),
                reactionSeconds = Round(obj.ReactionTime)
            });
        }

        private void HandleShark(bool dodged)
        {
            if (manager.State != SessionState.Mission) return;
            if (dodged) mission.sharksDodged++;
            else mission.sharksHit++;
        }

        private void HandleJellyfish(bool avoided)
        {
            if (manager.State != SessionState.Mission) return;
            if (avoided) mission.jellyfishAvoided++;
            else mission.jellyfishTouched++;
        }

        // Llega justo despues de HandleObject, con el mismo objeto.
        private void HandleTouch(TargetObject obj, TouchSource source)
        {
            if (manager.State == SessionState.Mission) Report.objects[^1].touchedBy = source.ToString();
        }

        private void HandleMissionEnded(int index)
        {
            mission.completed = true;
            Report.missionsCompleted++;
        }

        private void HandleFinished(bool completed)
        {
            recording = false;
            Save(completed);
        }

        // ------------------------------------------------------------------

        private void Update()
        {
            if (!recording || manager.IsPaused) return;

            if (manager.State == SessionState.Rest) restTime += Time.deltaTime;
            // Mientras se celebra el final, la mision ya no cuenta.
            if (manager.State != SessionState.Mission || mission.completed) return;

            missionTime += Time.deltaTime;
            mission.playSeconds = Round(missionTime);
            TrackMovement();
        }

        private void TrackMovement()
        {
            if (!TryReadHeight(out float y)) return;

            float blend = hasHeight && smoothing > 0f ? 1f - Mathf.Exp(-Time.deltaTime / smoothing) : 1f;
            height = Mathf.Lerp(height, y, blend);
            hasHeight = true;

            // Ya limitado al rango calibrado. Levantar el brazo no cuenta como agacharse.
            float depth = calibration.ToDepth(height);
            mission.maxDepth = Math.Max(mission.maxDepth, Round(depth));
            if (Report.lowestHeight == 0 || height < Report.lowestHeight) Report.lowestHeight = Round(height);

            if (!counter.Add(depth, missionTime, out float lowestDepth, out float lowestTime)) return;

            mission.repetitions++;
            Report.repetitionList.Add(new SessionReport.RepetitionRecord
            {
                mission = mission.mission,
                time = Round(lowestTime),
                depth = Round(lowestDepth)
            });
        }

        /// <summary>Lo mismo que se calibra: la cabeza en el modo A, la mano libre en el B y la mas baja en el C.</summary>
        private bool TryReadHeight(out float y)
        {
            GameConfig config = manager.Config;
            if (config.UsesBubbles)
            {
                y = xrOrigin.Camera.transform.position.y;
                return true;
            }

            y = float.MaxValue;
            foreach (BodySide side in new[] { BodySide.Left, BodySide.Right })
            {
                if (config.UsesBarOn(side)) continue;
                if (palms.TryRead(side, out Vector3 palm)) y = Mathf.Min(y, palm.y);
            }
            return y < float.MaxValue;
        }

        private void Save(bool completed)
        {
            Report.completed = completed;
            Report.endedAt = Timestamp();
            Report.durationSeconds = Round(Time.realtimeSinceStartup - startTime);
            Report.pausedSeconds = Round((float)Report.pausedSeconds);
            Report.restSeconds = Round((float)Report.restSeconds);
            Report.objectsTouched = Report.missions.Sum(m => m.touched);
            Report.objectsMissed = Report.missions.Sum(m => m.missed);
            Report.schoolFishTouched = Report.missions.Sum(m => m.schoolFishTouched);
            Report.schoolFishMissed = Report.missions.Sum(m => m.schoolFishMissed);
            Report.sharksDodged = Report.missions.Sum(m => m.sharksDodged);
            Report.sharksHit = Report.missions.Sum(m => m.sharksHit);
            Report.jellyfishAvoided = Report.missions.Sum(m => m.jellyfishAvoided);
            Report.jellyfishTouched = Report.missions.Sum(m => m.jellyfishTouched);
            Report.repetitions = Report.repetitionList.Count;
            Report.barReleases = manager.BarReleaseCount;
            Report.maxDepth = Report.missions.Select(m => m.maxDepth).DefaultIfEmpty().Max();
            Report.averageReactionSeconds =
                Round((float)Report.objects.Where(o => o.touched && !o.inSchool).Select(o => o.reactionSeconds).DefaultIfEmpty().Average());
            Report.averageSecondsBetweenRepetitions = Round(AverageRepetitionGap());

            if (Report.Save()) UnityEngine.Debug.Log($"[SessionRecorder] Guardado: {Report.FileName}");
        }

        /// <summary>Solo entre repeticiones de la misma mision: los descansos no cuentan.</summary>
        private float AverageRepetitionGap()
        {
            double total = 0;
            int gaps = 0;
            for (int i = 1; i < Report.repetitionList.Count; i++)
            {
                var previous = Report.repetitionList[i - 1];
                var current = Report.repetitionList[i];
                if (previous.mission != current.mission) continue;

                total += current.time - previous.time;
                gaps++;
            }
            return gaps > 0 ? (float)(total / gaps) : 0f;
        }

        private static double Round(float value) => Math.Round(value, 2);

        private static string Timestamp() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
    }
}
