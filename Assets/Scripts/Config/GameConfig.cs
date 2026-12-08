using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// A: manos en las barras, la cabeza toca burbujas.
    /// B: una mano en la barra, la otra (libre) toca peces a ras de suelo.
    /// C: manos libres, tocan peces a ras de suelo.
    /// </summary>
    public enum GameMode { A, B, C }

    public enum HeightPattern { Random, Cycle, Fixed }
    public enum BodySide { Left, Right }

    /// <summary>En que lado aparecen los objetos respecto al lado afectado del paciente.</summary>
    public enum ObjectSide { Affected, LessAffected, Both }

    /// <summary>
    /// Configuracion que fija el terapeuta antes de la sesion. Se guarda y carga como JSON (JsonUtility).
    /// Los enums se guardan como texto ("c", "cycle", "lessAffected"...) para poder editarlos a mano.
    /// Alturas: siempre normalizadas 0-1 sobre el rango calibrado (ver CalibrationData).
    /// La calibracion NO esta aqui: se mide en cada sesion.
    /// </summary>
    [Serializable]
    public class GameConfig
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public string patientId = "P-001";

        /// <summary>"a", "b" o "c".</summary>
        public string mode = "c";

        /// <summary>Lado afectado del paciente: "left" o "right". No se usa en el modo A.</summary>
        public string affectedSide = "right";

        /// <summary>"affected", "lessAffected" o "both". En el modo B no admite "both". No se usa en el modo A.</summary>
        public string objectSide = "affected";

        public SessionSettings session = new SessionSettings();
        public DifficultySettings difficulty = new DifficultySettings();
        public FeedbackSettings feedback = new FeedbackSettings();

        /// <summary>
        /// Ids de las especies de pez que pueden aparecer (p. ej. ["sardina", "anguila"]).
        /// Los datos de cada especie viven en su clase y su prefab. Lista vacia = todos los del FishCatalog.
        /// </summary>
        public List<string> enabledFishTypes = new List<string> { "sardina" };

        // ------------------------------------------------------------------
        // Ajustes
        // ------------------------------------------------------------------

        [Serializable]
        public class SessionSettings
        {
            /// <summary>Tiempo total de juego en minutos (suma de las misiones, sin contar descansos).</summary>
            public float totalMinutes = 10f;

            /// <summary>Duracion fija de cada mision. Una mision nunca se corta a medias.</summary>
            public float missionSeconds = 60f;

            /// <summary>Si el descanso entre misiones es obligatorio. Si no, el paciente puede saltarlo.</summary>
            public bool restMandatory = true;

            public float restSeconds = 30f;
        }

        [Serializable]
        public class DifficultySettings
        {
            /// <summary>Velocidad de aproximacion de los objetos en metros por segundo ("Ritmo").</summary>
            public float objectSpeed = 0.8f;

            /// <summary>Segundos entre objetos (valor aleatorio entre min y max).</summary>
            public float spawnIntervalMin = 3f;
            public float spawnIntervalMax = 5f;

            /// <summary>Rango de alturas (0-1) del rango prescrito en el que aparecen objetos.</summary>
            public float heightMin = 0.2f;
            public float heightMax = 0.8f;

            /// <summary>"random", "cycle" o "fixed".</summary>
            public string heightPattern = "cycle";

            /// <summary>Altura usada cuando heightPattern es "fixed".</summary>
            public float fixedHeight = 0.5f;

            /// <summary>Tamano base de los objetos (cada pez lo multiplica por su propio scale).</summary>
            public float objectScale = 1.3f;

            public HeightPattern Pattern => ParseEnum(heightPattern, HeightPattern.Cycle);
        }

        [Serializable]
        public class FeedbackSettings
        {
            public bool visual = true;
            public bool audio = true;

            /// <summary>0-1. Con el feedback desactivado no se aplica.</summary>
            public float visualIntensity = 1f;
            public float audioIntensity = 1f;
        }

        // ------------------------------------------------------------------
        // Lectura comoda (propiedades: JsonUtility las ignora)
        // ------------------------------------------------------------------

        public GameMode Mode => ParseEnum(mode, GameMode.C);
        public BodySide AffectedSide => ParseEnum(affectedSide, BodySide.Right);

        /// <summary>El ajuste de lado, ya corregido segun el modo (en B "both" no existe).</summary>
        public ObjectSide EffectiveObjectSide
        {
            get
            {
                var side = ParseEnum(objectSide, ObjectSide.Affected);
                return Mode == GameMode.B && side == ObjectSide.Both ? ObjectSide.Affected : side;
            }
        }

        /// <summary>En el modo A el contacto es con la cabeza y los objetos son burbujas.</summary>
        public bool UsesBubbles => Mode == GameMode.A;

        /// <summary>Hay barras (fisicas y virtuales) en los modos A y B.</summary>
        public bool UsesBars => Mode != GameMode.C;

        /// <summary>Mano libre del modo B: la del lado donde aparecen los objetos. En otros modos, null.</summary>
        public BodySide? FreeHand
        {
            get
            {
                if (Mode != GameMode.B) return null;
                return EffectiveObjectSide == ObjectSide.Affected ? AffectedSide : Opposite(AffectedSide);
            }
        }

        /// <summary>Numero de misiones: minutos totales entre la duracion de cada mision.</summary>
        public int MissionCount =>
            Mathf.Max(1, Mathf.RoundToInt(session.totalMinutes * 60f / session.missionSeconds));

        /// <summary>Estimacion de objetos por mision, para mostrarla en el menu del terapeuta.</summary>
        public int ExpectedObjectsPerMission
        {
            get
            {
                float avg = (difficulty.spawnIntervalMin + difficulty.spawnIntervalMax) * 0.5f;
                return Mathf.Max(1, Mathf.RoundToInt(session.missionSeconds / avg));
            }
        }

        /// <summary>Lado del siguiente objeto: -1 izquierda, +1 derecha, 0 centro (modo A).</summary>
        public float PickLane()
        {
            if (Mode == GameMode.A) return 0f;

            BodySide affected = AffectedSide;
            switch (EffectiveObjectSide)
            {
                case ObjectSide.Affected: return SideToLane(affected);
                case ObjectSide.LessAffected: return SideToLane(Opposite(affected));
                default: return UnityEngine.Random.value < 0.5f ? -1f : 1f;
            }
        }

        // ------------------------------------------------------------------
        // Validacion: un JSON mal editado nunca debe producir una sesion injugable
        // ------------------------------------------------------------------

        public void Validate()
        {
            version = CurrentVersion;
            patientId ??= string.Empty;

            session ??= new SessionSettings();
            difficulty ??= new DifficultySettings();
            feedback ??= new FeedbackSettings();
            enabledFishTypes ??= new List<string>();

            // Enums: se normalizan a texto canonico (un valor desconocido cae al por defecto).
            mode = Camel(Mode.ToString());
            affectedSide = Camel(AffectedSide.ToString());
            objectSide = Camel(EffectiveObjectSide.ToString());
            difficulty.heightPattern = Camel(difficulty.Pattern.ToString());

            session.totalMinutes = Mathf.Clamp(session.totalMinutes, 1f, 120f);
            session.missionSeconds = Mathf.Clamp(session.missionSeconds, 20f, 600f);
            session.restSeconds = Mathf.Clamp(session.restSeconds, 5f, 300f);

            difficulty.objectSpeed = Mathf.Clamp(difficulty.objectSpeed, 0.2f, 2f);
            difficulty.spawnIntervalMin = Mathf.Clamp(difficulty.spawnIntervalMin, 1f, 15f);
            difficulty.spawnIntervalMax = Mathf.Clamp(difficulty.spawnIntervalMax, difficulty.spawnIntervalMin, 15f);

            difficulty.heightMin = Mathf.Clamp01(difficulty.heightMin);
            difficulty.heightMax = Mathf.Clamp01(difficulty.heightMax);
            if (difficulty.heightMin > difficulty.heightMax)
            {
                float tmp = difficulty.heightMin;
                difficulty.heightMin = difficulty.heightMax;
                difficulty.heightMax = tmp;
            }

            difficulty.fixedHeight = Mathf.Clamp(difficulty.fixedHeight, difficulty.heightMin, difficulty.heightMax);
            difficulty.objectScale = Mathf.Clamp(difficulty.objectScale, 0.8f, 3f);

            feedback.visualIntensity = Mathf.Clamp01(feedback.visualIntensity);
            feedback.audioIntensity = Mathf.Clamp01(feedback.audioIntensity);

            // Ids de peces: sin vacios ni repetidos. Que existan lo comprueba FishCatalog.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            enabledFishTypes.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !seen.Add(id.Trim()));
        }

        // ------------------------------------------------------------------
        // Guardar y cargar
        // ------------------------------------------------------------------

        /// <summary>Ruta por defecto. persistentDataPath funciona en Quest y en el editor.</summary>
        public static string DefaultPath =>
            Path.Combine(UnityEngine.Application.persistentDataPath, "gameconfig.json");

        /// <summary>
        /// Carga la configuracion. Si el archivo no existe lo crea con valores por defecto;
        /// si esta corrupto, devuelve los valores por defecto sin romper el juego.
        /// </summary>
        public static GameConfig Load(string path = null)
        {
            path ??= DefaultPath;

            try
            {
                if (!File.Exists(path))
                {
                    var defaults = new GameConfig();
                    defaults.Save(path);
                    return defaults;
                }

                var config = JsonUtility.FromJson<GameConfig>(File.ReadAllText(path)) ?? new GameConfig();
                config.Validate();
                return config;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[GameConfig] No se pudo leer '{path}': {e.Message}. Se usan valores por defecto.");
                return new GameConfig();
            }
        }

        public void Save(string path = null)
        {
            path ??= DefaultPath;

            try
            {
                Validate();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError($"[GameConfig] No se pudo guardar '{path}': {e.Message}");
            }
        }

        // ------------------------------------------------------------------

        private static BodySide Opposite(BodySide side) =>
            side == BodySide.Left ? BodySide.Right : BodySide.Left;

        private static float SideToLane(BodySide side) => side == BodySide.Left ? -1f : 1f;

        private static string Camel(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);

        private static T ParseEnum<T>(string value, T fallback) where T : struct
        {
            return Enum.TryParse(value, true, out T result) && Enum.IsDefined(typeof(T), result)
                ? result
                : fallback;
        }
    }
}