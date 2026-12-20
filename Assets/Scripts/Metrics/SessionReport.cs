using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace IntoTheBlue
{
    public enum Discomfort { NotRecorded, None, Mild, Moderate, Severe }
    public enum Knee { Left, Right, Both }

    /// <summary>
    /// Todos los datos de una sesion. Se guarda como JSON, un archivo por sesion, en
    /// persistentDataPath/sessions (en el visor: Android/data/com.citm.intothedeep/files/sessions).
    /// La mision de prueba no cuenta. Tiempos en segundos y alturas en metros.
    /// </summary>
    [Serializable]
    public class SessionReport
    {
        public int version = 1;
        public string patientId;
        public string startedAt;
        public string endedAt;

        // ---- Sesion ----
        /// <summary>False = final anticipado.</summary>
        public bool completed;
        /// <summary>De principio a fin, con calibracion, descansos y pausas.</summary>
        public double durationSeconds;
        public double pausedSeconds;
        public int missionsPlanned;
        public int missionsCompleted;
        public int restsTaken;
        public int restsSkipped;
        public double restSeconds;

        // ---- Resultados ----
        public int objectsTouched;
        public int objectsMissed;
        /// <summary>Pececitos de los bancos. No estan en los dos anteriores.</summary>
        public int schoolFishTouched;
        public int schoolFishMissed;
        public int sharksDodged;
        public int sharksHit;
        public int jellyfishAvoided;
        public int jellyfishTouched;
        public int repetitions;
        /// <summary>Incluye las de la mision de prueba.</summary>
        public int barReleases;
        /// <summary>Las medias son 0 si no hay datos.</summary>
        public double averageReactionSeconds;
        public double averageSecondsBetweenRepetitions;

        /// <summary>Punto mas bajo dentro del rango calibrado: 0 = de pie, 1 = minimo calibrado.</summary>
        public double maxDepth;
        /// <summary>Altura mas baja de la cabeza (modo A) o de la mano (B y C). 0 si no se ha medido.</summary>
        public double lowestHeight;

        // ---- Valoracion, la anota el terapeuta en el resumen ----
        public string kneeDiscomfort = nameof(Discomfort.NotRecorded);
        /// <summary>Vacio si no hay molestias.</summary>
        public string discomfortKnee = "";

        // ---- Detalle ----
        /// <summary>False si se ha terminado antes de calibrar: entonces 'calibration' no tiene datos reales.</summary>
        public bool calibrated;
        public CalibrationData calibration;
        public GameConfig config;
        public List<MissionRecord> missions = new List<MissionRecord>();
        public List<ObjectRecord> objects = new List<ObjectRecord>();
        public List<RepetitionRecord> repetitionList = new List<RepetitionRecord>();

        [Serializable]
        public class MissionRecord
        {
            public int mission;
            public bool completed;
            /// <summary>Tiempo de juego, sin pausas.</summary>
            public double playSeconds;
            public int touched;
            public int missed;
            public int schoolFishTouched;
            public int schoolFishMissed;
            public int sharksDodged;
            public int sharksHit;
            public int jellyfishAvoided;
            public int jellyfishTouched;
            public int repetitions;
            public int barReleases;
            public double maxDepth;
        }

        [Serializable]
        public class ObjectRecord
        {
            public int mission;
            /// <summary>Segundos de juego desde el inicio de la mision.</summary>
            public double time;
            public bool touched;
            /// <summary>Iba en un banco de peces.</summary>
            public bool inSchool;
            /// <summary>Head, LeftHand o RightHand. Vacio si no se ha tocado.</summary>
            public string touchedBy = "";
            /// <summary>Altura pedida: 0 = minimo calibrado, 1 = punto mas alto.</summary>
            public double targetHeight;
            /// <summary>Desde que se puede tocar hasta el contacto. -1 si no se ha tocado.</summary>
            public double reactionSeconds;
        }

        [Serializable]
        public class RepetitionRecord
        {
            public int mission;
            /// <summary>Momento del punto mas bajo, en segundos de juego desde el inicio de la mision.</summary>
            public double time;
            public double depth;
        }

        public static string Folder => Path.Combine(UnityEngine.Application.persistentDataPath, "sessions");

        public string FileName
        {
            get
            {
                string id = string.Join("_", patientId.Split(Path.GetInvalidFileNameChars()));
                return $"{startedAt.Replace(':', '-')}_{id}.json";
            }
        }

        /// <summary>La ultima sesion guardada, o null si no hay ninguna que se pueda leer.</summary>
        public static SessionReport LoadLatest()
        {
            if (!Directory.Exists(Folder)) return null;

            // El nombre empieza por la fecha.
            string[] files = Directory.GetFiles(Folder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = files.Length - 1; i >= 0; i--)
            {
                try
                {
                    var report = JsonUtility.FromJson<SessionReport>(File.ReadAllText(files[i]));
                    if (report != null && report.config != null && !string.IsNullOrEmpty(report.startedAt)) return report;
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning($"[SessionReport] No se pudo leer '{files[i]}': {e.Message}");
                }
            }
            return null;
        }

        /// <summary>Guarda el archivo, o lo actualiza si ya existe. False si no se ha podido.</summary>
        public bool Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, FileName), JsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError($"[SessionReport] No se pudo guardar la sesion: {e.Message}");
                return false;
            }
        }
    }
}
