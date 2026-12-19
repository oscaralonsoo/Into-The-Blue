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

    [Serializable]
    public class GameConfig
    {
        public const int CurrentVersion = 4;

        public int version = CurrentVersion;
        public string patientId = "P-001";
        public string mode = "c";
        public string affectedSide = "right";
        public string objectSide = "affected";

        public SessionSettings session = new SessionSettings();
        public DifficultySettings difficulty = new DifficultySettings();
        public FeedbackSettings feedback = new FeedbackSettings();

        public List<string> enabledFishTypes = new List<string> { "sardine", "eel", "pufferfish", "angelfish", "clownfish" };

        [Serializable]
        public class SessionSettings
        {
            public float totalMinutes = 10f;
            public float missionSeconds = 60f;
            public bool restMandatory = true;
            public float restSeconds = 30f;
            public bool practice = true;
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

            public float laneOffset = 0.2f;

            public HeightPattern Pattern => ParseEnum(heightPattern, HeightPattern.Cycle);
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

        public void Validate()
        {
            version = CurrentVersion;
            patientId ??= string.Empty;

            session ??= new SessionSettings();
            difficulty ??= new DifficultySettings();
            feedback ??= new FeedbackSettings();
            enabledFishTypes ??= new List<string>();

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