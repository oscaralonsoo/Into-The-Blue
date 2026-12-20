using System;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>"Mes opcions" del menu: todos los ajustes uno a uno, para quien quiera afinar.</summary>
    public class AdvancedSettings : MonoBehaviour
    {
        [SerializeField] private TherapistMenu menu;
        [SerializeField] private FishCatalog fishCatalog;
        [SerializeField] private MapCycle maps;
        [SerializeField] private SettingRow rowPrefab;
        [SerializeField] private Transform sessionColumn;
        [SerializeField] private Transform objectsColumn;

        private readonly List<SettingRow> rows = new List<SettingRow>();

        // El menu cambia de configuracion al cambiar de paciente: no se guarda una copia aqui.
        private GameConfig config => menu.Config;

        private static readonly Dictionary<string, string> names = new Dictionary<string, string>
        {
            { nameof(ObjectSide.Affected), "Afectat" },
            { nameof(ObjectSide.LessAffected), "Menys afectat" },
            { nameof(ObjectSide.Both), "Tots dos" },
            { nameof(HeightPattern.Random), "A l'atzar" },
            { nameof(HeightPattern.Cycle), "Puja i baixa" },
            { nameof(HeightPattern.Fixed), "Fixa" },
            { nameof(HeightPattern.Alternate), "Dalt i baix" },
            { nameof(TutorialMode.Auto), "Automàtic" },
            { nameof(TutorialMode.Always), "Sempre" },
            { nameof(TutorialMode.Never), "Mai" }
        };

        public void Refresh()
        {
            if (rows.Count == 0)
            {
                BuildSessionRows();
                BuildObjectRows();
            }
            foreach (SettingRow row in rows) row.Refresh();
        }

        private void BuildSessionRows()
        {
            Transform c = sessionColumn;

            Add(c, "Número de pacient", () => config.patientId, ChangePatient);
            Add(c, "Més peixos al costat", () => names[config.EffectiveObjectSide.ToString()],
                d => config.objectSide = NextObjectSide(d),
                () => !config.UsesBubbles);
            Add(c, "Temps de joc", () => $"{config.session.totalMinutes:0} min",
                d => Step(ref config.session.totalMinutes, d, 1f, 1f, 60f));
            Add(c, "Durada de cada missió", () => $"{config.session.missionSeconds:0} s",
                d => Step(ref config.session.missionSeconds, d, 15f, 30f, 300f));
            Add(c, "Descans", () => config.session.restMandatory ? "Obligatori" : "Opcional",
                d => config.session.restMandatory = !config.session.restMandatory);
            Add(c, "Durada del descans", () => $"{config.session.restSeconds:0} s",
                d => Step(ref config.session.restSeconds, d, 5f, 5f, 300f));
            Add(c, "Tutorial", () => names[config.Tutorial.ToString()],
                d => config.session.tutorial = Cycle(config.Tutorial, d));
            Add(c, "Veu de les instruccions", () => YesNo(config.session.voice),
                d => config.session.voice = !config.session.voice);
            Add(c, "Mapa", () => maps.DisplayName(config.map), ChangeMap);
            Add(c, "Moviment dels peixos", () => Percent(config.difficulty.movement),
                d => Step(ref config.difficulty.movement, d, 0.2f, 0f, 3f),
                () => !config.UsesBubbles);
            Add(c, "Separació lateral", () => $"{config.difficulty.laneOffset * 100f:0} cm",
                d => Step(ref config.difficulty.laneOffset, d, 0.05f, 0f, 0.6f),
                () => !config.UsesBubbles);
        }

        /// <summary>El fondo cambia al momento, para que el terapeuta vea lo que elige.</summary>
        private void ChangeMap(int direction)
        {
            config.map = maps.NextId(config.map, direction);
            maps.ShowForMission(1, config.map);
        }

        private void BuildObjectRows()
        {
            Transform c = objectsColumn;

            Add(c, "Peixos", FishName, ChangeFish, () => !config.UsesBubbles);
            Add(c, "Velocitat", () => $"{config.difficulty.objectSpeed:0.0} m/s",
                d => Step(ref config.difficulty.objectSpeed, d, 0.1f, 0.4f, 2f));
            Add(c, "Quantitat", () =>
                $"Un cada {(config.difficulty.spawnIntervalMin + config.difficulty.spawnIntervalMax) * 0.5f:0.#} s",
                ChangeAmount);
            Add(c, "Mida", () => Percent(config.difficulty.objectScale),
                d => Step(ref config.difficulty.objectScale, d, 0.1f, 0.8f, 3f));
            Add(c, "Alçades", () => names[config.difficulty.Pattern.ToString()],
                d => config.difficulty.heightPattern = Cycle(config.difficulty.Pattern, d));
            Add(c, "Punt més alt", () => Percent(config.difficulty.heightMax),
                d => Step(ref config.difficulty.heightMax, d, 0.1f, config.difficulty.heightMin, 1f),
                () => config.difficulty.Pattern != HeightPattern.Fixed);
            Add(c, "Punt més baix", () => Percent(config.difficulty.heightMin),
                d => Step(ref config.difficulty.heightMin, d, 0.1f, 0f, config.difficulty.heightMax),
                () => config.difficulty.Pattern != HeightPattern.Fixed);
            Add(c, "Alçada fixa", () => Percent(config.difficulty.fixedHeight), ChangeFixedHeight,
                () => config.difficulty.Pattern == HeightPattern.Fixed);
            AddSchools(c, "Bancs de peixos", () => !config.UsesBubbles);
            AddSchools(c, "Files de bombolles", () => config.UsesBubbles);
            Add(c, "Taurons per esquivar", () => config.difficulty.sharks == 0 ? "Cap" : $"{config.difficulty.sharks} per missió",
                d => config.difficulty.sharks = Mathf.Clamp(config.difficulty.sharks + d, 0, 3));
            Add(c, "Ajupir-se pel tauró", () => Percent(config.difficulty.sharkDepth),
                d => Step(ref config.difficulty.sharkDepth, d, 0.1f, 0.3f, 0.9f),
                () => config.difficulty.sharks > 0);
            Add(c, "Meduses per evitar", () => config.difficulty.jellyfish == 0 ? "Cap" : $"{config.difficulty.jellyfish} per missió",
                d => config.difficulty.jellyfish = Mathf.Clamp(config.difficulty.jellyfish + d, 0, 3),
                () => !config.UsesBubbles);
            Add(c, "Efectes visuals", () => Feedback(config.feedback.visual, config.feedback.visualIntensity),
                d => ChangeFeedback(ref config.feedback.visual, ref config.feedback.visualIntensity, d));
            Add(c, "Efectes de so", () => Feedback(config.feedback.audio, config.feedback.audioIntensity),
                d => ChangeFeedback(ref config.feedback.audio, ref config.feedback.audioIntensity, d));
        }

        private void AddSchools(Transform column, string title, Func<bool> isVisible) =>
            Add(column, title, () => config.difficulty.schools == 0 ? "Cap" : $"{config.difficulty.schools} per missió",
                d => config.difficulty.schools = Mathf.Clamp(config.difficulty.schools + d, 0, 3), isVisible);

        /// <summary>Una sola especie o todas. Con una seleccion a medida en el JSON se muestran sus nombres.</summary>
        private string FishName()
        {
            List<Fish> enabled = fishCatalog.ResolveEnabled(config.enabledFishTypes);
            return enabled.Count == fishCatalog.Prefabs.Count
                ? "Tots"
                : string.Join(", ", enabled.ConvertAll(fish => fish.DisplayName));
        }

        private void ChangeFish(int direction)
        {
            // Posicion 0 = todas; 1, 2, 3... = una especie.
            IReadOnlyList<Fish> all = fishCatalog.Prefabs;
            List<Fish> enabled = fishCatalog.ResolveEnabled(config.enabledFishTypes);
            int current = enabled.Count == 1 ? IndexOf(all, enabled[0]) + 1 : 0;
            int next = (current + direction + all.Count + 1) % (all.Count + 1);

            config.enabledFishTypes.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                if (next == 0 || next == i + 1) config.enabledFishTypes.Add(all[i].Id);
            }
        }

        private static int IndexOf(IReadOnlyList<Fish> all, Fish fish)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == fish) return i;
            }
            return -1;
        }

        private void ChangePatient(int direction)
        {
            int number = TherapistMenu.PatientNumber(config.patientId);
            menu.SelectPatient(TherapistMenu.PatientId(number + direction));
        }

        private string NextObjectSide(int direction)
        {
            string next = Cycle(config.EffectiveObjectSide, direction);
            return config.Mode == GameMode.B && next == nameof(ObjectSide.Both)
                ? Cycle(ObjectSide.Both, direction)
                : next;
        }

        private void ChangeAmount(int direction)
        {
            var d = config.difficulty;
            float shift = -0.5f * direction;
            if (d.spawnIntervalMin + shift < 1f || d.spawnIntervalMax + shift > 15f) return;

            d.spawnIntervalMin += shift;
            d.spawnIntervalMax += shift;
        }

        private void ChangeFixedHeight(int direction)
        {
            var d = config.difficulty;
            Step(ref d.fixedHeight, direction, 0.1f, 0f, 1f);
            d.heightMin = Mathf.Min(d.heightMin, d.fixedHeight);
            d.heightMax = Mathf.Max(d.heightMax, d.fixedHeight);
        }

        private static void ChangeFeedback(ref bool enabled, ref float intensity, int direction)
        {
            float level = enabled ? intensity : 0f;
            Step(ref level, direction, 0.25f, 0f, 1f);
            enabled = level > 0f;
            if (enabled) intensity = level;
        }

        private void Add(Transform column, string title, Func<string> read, Action<int> change,
            Func<bool> isVisible = null)
        {
            SettingRow row = Instantiate(rowPrefab, column);
            row.Setup(title, read, d => { change(d); menu.Refresh(); }, isVisible);
            rows.Add(row);
        }

        private static void Step(ref float value, int direction, float step, float min, float max) =>
            value = Mathf.Clamp(Mathf.Round((value + direction * step) / step) * step, min, max);

        private static string Cycle<T>(T value, int direction) where T : Enum
        {
            Array all = Enum.GetValues(typeof(T));
            int index = (Array.IndexOf(all, value) + direction + all.Length) % all.Length;
            return all.GetValue(index).ToString();
        }

        private static string Percent(float value) => $"{value * 100f:0} %";
        private static string YesNo(bool value) => value ? "Sí" : "No";
        private static string Feedback(bool enabled, float intensity) => enabled ? Percent(intensity) : "Desactivats";
    }
}
