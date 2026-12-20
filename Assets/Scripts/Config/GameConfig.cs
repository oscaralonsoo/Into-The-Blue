using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace IntoTheBlue
{
    public enum GameMode { A, B, C }
    public enum HeightPattern { Random, Cycle, Fixed, Alternate }
    public enum BodySide { Left, Right }
    public enum ObjectSide { Affected, LessAffected, Both }
    public enum DifficultyLevel { Gentle, Medium, Intense }

    /// <summary>Auto = solo lo que el paciente todavia no ha visto.</summary>
    public enum TutorialMode { Auto, Always, Never }

    /// <summary>Tarjetas del tutorial, despues de las posturas que ya se practican al calibrar.</summary>
    public enum TutorialTopic { TouchFish, TouchBubbles, School, BubbleRow, Shark, Jellyfish, Pause }

    [Serializable]
    public class GameConfig
    {
        public const int CurrentVersion = 9;

        public int version = CurrentVersion;
        public string patientId = "P-001";
        public string mode = "c";
        public string affectedSide = "right";
        public string objectSide = "affected";

        /// <summary>Id del mapa (ver Assets/Environment/Maps). Vacio = cambia en cada mision.</summary>
        public string map = "";

        public SessionSettings session = new SessionSettings();
        public DifficultySettings difficulty = new DifficultySettings();
        public FeedbackSettings feedback = new FeedbackSettings();

        public List<string> enabledFishTypes = new List<string> { "sardine", "eel", "pufferfish", "angelfish", "clownfish" };

        /// <summary>Lo que este paciente ya ha visto del tutorial (TutorialTopic).</summary>
        public List<string> seenTutorial = new List<string>();

        /// <summary>Dia de su ultima sesion, "2026-12-20". Vacio = ninguna.</summary>
        public string lastPlayed = "";

        [Serializable]
        public class SessionSettings
        {
            public float totalMinutes = 10f;
            public float missionSeconds = 60f;
            public bool restMandatory = true;
            public float restSeconds = 30f;
            public string tutorial = "auto";
            public bool voice = true;
        }

        [Serializable]
        public class DifficultySettings
        {
            public float objectSpeed = 0.8f;
            public float spawnIntervalMin = 3f;
            public float spawnIntervalMax = 5f;
            public float heightMin = 0.1f;
            public float heightMax = 1f;
            public string heightPattern = "alternate";
            public float fixedHeight = 0.5f;
            public float objectScale = 1.3f;

            /// <summary>Metros a cada lado del centro por los que llegan los peces, para un paciente de 1,75 m.</summary>
            public float laneOffset = 0.45f;

            /// <summary>Cuanto se exageran las curvas de los peces: 1 = las de su prefab.</summary>
            public float movement = 1.6f;

            /// <summary>Tiburones que hay que esquivar en cada mision. 0 = ninguno.</summary>
            public int sharks = 2;

            /// <summary>Cuanto hay que agacharse para esquivarlos: 1 = el minimo calibrado.</summary>
            public float sharkDepth = 0.55f;

            /// <summary>Medusas que hay que evitar en cada mision, como mucho (modos B y C). 0 = ninguna.</summary>
            public int jellyfish = 1;

            /// <summary>Bancos de peces (o filas de burbujas, en el modo A) en cada mision, como mucho. 0 = ninguno.</summary>
            public int schools = 1;

            public HeightPattern Pattern => ParseEnum(heightPattern, HeightPattern.Cycle);

            /// <summary>Nivel que coincide con los valores actuales, o null si se han ajustado uno a uno.</summary>
            public DifficultyLevel? Level
            {
                get
                {
                    foreach (DifficultyLevel level in Enum.GetValues(typeof(DifficultyLevel)))
                    {
                        if (Matches(ForLevel(level))) return level;
                    }
                    return null;
                }
            }

            /// <summary>Un nivel cambia de golpe velocidad, cantidad, tamano y cuanto hay que agacharse.</summary>
            public void Apply(DifficultyLevel level)
            {
                DifficultySettings preset = ForLevel(level);
                objectSpeed = preset.objectSpeed;
                spawnIntervalMin = preset.spawnIntervalMin;
                spawnIntervalMax = preset.spawnIntervalMax;
                objectScale = preset.objectScale;
                heightMin = preset.heightMin;
                heightMax = preset.heightMax;
                heightPattern = preset.heightPattern;
                laneOffset = preset.laneOffset;
                movement = preset.movement;
                sharks = preset.sharks;
                sharkDepth = preset.sharkDepth;
                jellyfish = preset.jellyfish;
                schools = preset.schools;
            }

            /// <summary>Antes de la version 8 no habia bancos de peces.</summary>
            public void UpdateSchools() => schools = ClosestLevel().schools;

            /// <summary>Antes de la version 5 los peces venian casi centrados y con poco movimiento.</summary>
            public void UpdateMovement()
            {
                DifficultySettings preset = ClosestLevel();
                laneOffset = preset.laneOffset;
                movement = preset.movement;
            }

            /// <summary>Antes de la version 7 no habia tiburones ni medusas.</summary>
            public void UpdateObstacles()
            {
                DifficultySettings preset = ClosestLevel();
                sharks = preset.sharks;
                sharkDepth = preset.sharkDepth;
                jellyfish = preset.jellyfish;
            }

            /// <summary>Nivel con la misma velocidad, o el medio si se ha ajustado a mano.</summary>
            private DifficultySettings ClosestLevel()
            {
                foreach (DifficultyLevel level in Enum.GetValues(typeof(DifficultyLevel)))
                {
                    if (Same(objectSpeed, ForLevel(level).objectSpeed)) return ForLevel(level);
                }
                return new DifficultySettings();
            }

            // El nivel medio son los valores por defecto de esta clase.
            private static DifficultySettings ForLevel(DifficultyLevel level)
            {
                switch (level)
                {
                    case DifficultyLevel.Gentle:
                        return new DifficultySettings
                        {
                            objectSpeed = 0.6f, spawnIntervalMin = 4f, spawnIntervalMax = 6f,
                            objectScale = 1.6f, heightMin = 0.4f,
                            laneOffset = 0.35f, movement = 1f,
                            sharks = 1, sharkDepth = 0.4f
                        };
                    case DifficultyLevel.Intense:
                        return new DifficultySettings
                        {
                            objectSpeed = 1.1f, spawnIntervalMin = 2f, spawnIntervalMax = 4f,
                            objectScale = 1.1f, heightMin = 0f,
                            laneOffset = 0.55f, movement = 2.2f,
                            sharks = 3, sharkDepth = 0.7f, jellyfish = 2, schools = 2
                        };
                    default:
                        return new DifficultySettings();
                }
            }

            private bool Matches(DifficultySettings other) =>
                Same(objectSpeed, other.objectSpeed) && Same(objectScale, other.objectScale) &&
                Same(spawnIntervalMin, other.spawnIntervalMin) && Same(spawnIntervalMax, other.spawnIntervalMax) &&
                Same(heightMin, other.heightMin) && Same(heightMax, other.heightMax) &&
                Same(laneOffset, other.laneOffset) && Same(movement, other.movement) &&
                sharks == other.sharks && Same(sharkDepth, other.sharkDepth) &&
                jellyfish == other.jellyfish && schools == other.schools && Pattern == other.Pattern;

            private static bool Same(float a, float b) => Mathf.Abs(a - b) < 0.01f;
        }

        [Serializable]
        public class FeedbackSettings
        {
            public bool visual = true;
            public bool audio = true;

            public float visualIntensity = 1f;
            public float audioIntensity = 1f;
        }


        public GameMode Mode => ParseEnum(mode, GameMode.C);
        public BodySide AffectedSide => ParseEnum(affectedSide, BodySide.Right);

        public ObjectSide EffectiveObjectSide
        {
            get
            {
                var side = ParseEnum(objectSide, ObjectSide.Affected);
                return Mode == GameMode.B && side == ObjectSide.Both ? ObjectSide.Affected : side;
            }
        }

        public bool UsesBubbles => Mode == GameMode.A;

        public bool UsesBars => Mode != GameMode.C;

        public BodySide? FreeHand
        {
            get
            {
                if (Mode != GameMode.B) return null;
                return EffectiveObjectSide == ObjectSide.Affected ? AffectedSide : Opposite(AffectedSide);
            }
        }
        public bool UsesBarOn(BodySide side) => UsesBars && side != FreeHand;

        public TutorialMode Tutorial => ParseEnum(session.tutorial, TutorialMode.Auto);

        /// <summary>
        /// Lo que hay que ensenar en esta sesion. En automatico, solo lo que va a salir y el paciente no ha visto:
        /// todo la primera vez, nada las siguientes, y solo lo nuevo si el terapeuta cambia de modo o anade algo.
        /// Si hace mucho que no juega, se repite.
        /// </summary>
        public List<TutorialTopic> PendingTutorial()
        {
            const int forgetDays = 30;

            List<TutorialTopic> topics = SessionTopics();
            if (Tutorial == TutorialMode.Always) return topics;
            if (Tutorial == TutorialMode.Never) return new List<TutorialTopic>();

            bool forgotten = DateTime.TryParse(lastPlayed, out DateTime last) && (DateTime.Today - last).TotalDays > forgetDays;
            if (!forgotten) topics.RemoveAll(topic => seenTutorial.Contains(topic.ToString()));
            return topics;
        }

        /// <summary>El paciente ha terminado el tutorial: no se le vuelve a ensenar lo mismo.</summary>
        public void MarkTutorialSeen(List<TutorialTopic> topics)
        {
            foreach (TutorialTopic topic in topics)
                if (!seenTutorial.Contains(topic.ToString())) seenTutorial.Add(topic.ToString());
            lastPlayed = DateTime.Today.ToString("yyyy-MM-dd");
        }

        private List<TutorialTopic> SessionTopics()
        {
            var topics = new List<TutorialTopic> { UsesBubbles ? TutorialTopic.TouchBubbles : TutorialTopic.TouchFish };
            if (difficulty.schools > 0) topics.Add(UsesBubbles ? TutorialTopic.BubbleRow : TutorialTopic.School);
            if (difficulty.sharks > 0) topics.Add(TutorialTopic.Shark);

            // En el modo A las manos estan en las barras: ni medusas ni boton de pausa durante la mision.
            if (UsesBubbles) return topics;
            if (difficulty.jellyfish > 0) topics.Add(TutorialTopic.Jellyfish);
            topics.Add(TutorialTopic.Pause);
            return topics;
        }

        public int MissionCount =>
            Mathf.Max(1, Mathf.RoundToInt(session.totalMinutes * 60f / session.missionSeconds));

        public int ExpectedObjectsPerMission
        {
            get
            {
                float avg = (difficulty.spawnIntervalMin + difficulty.spawnIntervalMax) * 0.5f;
                return Mathf.Max(1, Mathf.RoundToInt(session.missionSeconds / avg));
            }
        }

        /// <summary>
        /// Una tanda de lados: -1 izquierda, 0 centro, 1 derecha. El lado elegido sale la mitad de las veces,
        /// y el centro y el otro lado el resto, para que el paciente vaya cambiando el peso de pierna.
        /// </summary>
        public int[] LaneRound()
        {
            if (UsesBubbles) return new[] { 0 };
            if (EffectiveObjectSide == ObjectSide.Both) return new[] { -1, 0, 1 };

            int main = SideToLane(EffectiveObjectSide == ObjectSide.Affected ? AffectedSide : Opposite(AffectedSide));
            return new[] { main, main, 0, -main };
        }

        /// <summary>
        /// Metros hacia el lado para esa posicion. Con una mano en la barra, el lado contrario queda mas cerca
        /// para que la mano libre llegue cruzando.
        /// </summary>
        public float LaneToMeters(int lane)
        {
            const float crossedReach = 0.4f;

            BodySide? free = FreeHand;
            bool crossed = free.HasValue && lane == -SideToLane(free.Value);
            return lane * difficulty.laneOffset * (crossed ? crossedReach : 1f);
        }

        public void Validate()
        {
            version = CurrentVersion;
            patientId ??= string.Empty;
            map ??= string.Empty;

            session ??= new SessionSettings();
            difficulty ??= new DifficultySettings();
            feedback ??= new FeedbackSettings();
            enabledFishTypes ??= new List<string>();
            seenTutorial ??= new List<string>();
            lastPlayed ??= string.Empty;
            session.tutorial = Camel(Tutorial.ToString());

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
            difficulty.laneOffset = Mathf.Clamp(difficulty.laneOffset, 0f, 0.6f);
            difficulty.movement = Mathf.Clamp(difficulty.movement, 0f, 3f);
            difficulty.sharks = Mathf.Clamp(difficulty.sharks, 0, 3);
            difficulty.jellyfish = Mathf.Clamp(difficulty.jellyfish, 0, 3);
            difficulty.schools = Mathf.Clamp(difficulty.schools, 0, 3);
            difficulty.sharkDepth = Mathf.Clamp(difficulty.sharkDepth, 0.3f, 0.9f);

            feedback.visualIntensity = Mathf.Clamp01(feedback.visualIntensity);
            feedback.audioIntensity = Mathf.Clamp01(feedback.audioIntensity);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            enabledFishTypes.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !seen.Add(id.Trim()));
        }

        public static string DefaultPath =>
            Path.Combine(UnityEngine.Application.persistentDataPath, "gameconfig.json");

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
                if (config.version < 3) config.ResetHeights();
                // Antes solo existia la sardina.
                if (config.version < 4) config.enabledFishTypes = new GameConfig().enabledFishTypes;
                if (config.version < 5) config.difficulty?.UpdateMovement();
                if (config.version < 7) config.difficulty?.UpdateObstacles();
                if (config.version < 8) config.difficulty?.UpdateSchools();
                config.Validate();
                return config;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[GameConfig] No se pudo leer '{path}': {e.Message}. Se usan valores por defecto.");
                return new GameConfig();
            }
        }

        /// <summary>Antes de la version 3 las alturas se median con otra escala: se vuelve a los valores nuevos.</summary>
        private void ResetHeights()
        {
            if (difficulty == null) return;

            var defaults = new DifficultySettings();
            difficulty.heightMin = defaults.heightMin;
            difficulty.heightMax = defaults.heightMax;
            difficulty.heightPattern = defaults.heightPattern;
            difficulty.fixedHeight = defaults.fixedHeight;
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


        private static string PatientsFolder =>
            Path.Combine(UnityEngine.Application.persistentDataPath, "patients");

        private static string PatientPath(string id) =>
            Path.Combine(PatientsFolder, string.Join("_", id.Split(Path.GetInvalidFileNameChars())) + ".json");

        public static bool IsSavedPatient(string id) => File.Exists(PatientPath(id));

        /// <summary>Ajustes con los que jugo este paciente la ultima vez, o los de fabrica si es nuevo.</summary>
        public static GameConfig LoadPatient(string id)
        {
            GameConfig config = IsSavedPatient(id) ? Load(PatientPath(id)) : new GameConfig();
            config.patientId = id;
            return config;
        }

        public void SavePatient() => Save(PatientPath(patientId));

        /// <summary>Pacientes con ajustes guardados, en orden.</summary>
        public static List<string> SavedPatients()
        {
            var ids = new List<string>();
            if (!Directory.Exists(PatientsFolder)) return ids;

            foreach (string file in Directory.GetFiles(PatientsFolder, "*.json"))
                ids.Add(Path.GetFileNameWithoutExtension(file));
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids;
        }

        private static BodySide Opposite(BodySide side) =>
            side == BodySide.Left ? BodySide.Right : BodySide.Left;

        private static int SideToLane(BodySide side) => side == BodySide.Left ? -1 : 1;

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