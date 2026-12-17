using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Menu del terapeuta: cambia todos los ajustes de GameConfig dentro del visor y los guarda.
    /// Cada ajuste es una fila creada a partir de 'rowPrefab'. Para anadir uno basta con otra llamada a Add.
    /// </summary>
    public class TherapistMenu : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [SerializeField] private SettingRow rowPrefab;
        [SerializeField] private Transform sessionColumn;
        [SerializeField] private Transform objectsColumn;
        [SerializeField] private TMP_Text summary;
        [SerializeField] private Button startButton;

        private readonly List<SettingRow> rows = new List<SettingRow>();
        private GameConfig config;

        private static readonly Dictionary<string, string> names = new Dictionary<string, string>
        {
            { nameof(GameMode.A), "A · Dues barres" },
            { nameof(GameMode.B), "B · Una barra" },
            { nameof(GameMode.C), "C · Mans lliures" },
            { nameof(BodySide.Left), "Esquerre" },
            { nameof(BodySide.Right), "Dret" },
            { nameof(ObjectSide.Affected), "Afectat" },
            { nameof(ObjectSide.LessAffected), "Menys afectat" },
            { nameof(ObjectSide.Both), "Tots dos" },
            { nameof(HeightPattern.Random), "A l'atzar" },
            { nameof(HeightPattern.Cycle), "Puja i baixa" },
            { nameof(HeightPattern.Fixed), "Fixa" }
        };

        private void Awake()
        {
            config = GameConfig.Load();
            BuildSessionRows();
            BuildObjectRows();
            startButton.onClick.AddListener(Confirm);
        }

        private void OnEnable() => Refresh();

        private void Confirm()
        {
            config.Save();
            flow.PrepareSession(config);
        }

        // ------------------------------------------------------------------
        // Ajustes
        // ------------------------------------------------------------------

        private void BuildSessionRows()
        {
            Transform c = sessionColumn;

            Add(c, "Pacient", () => config.patientId, ChangePatient);
            Add(c, "Mode de joc", () => names[config.Mode.ToString()],
                d => config.mode = Cycle(config.Mode, d));
            Add(c, "Costat afectat", () => names[config.AffectedSide.ToString()],
                d => config.affectedSide = Cycle(config.AffectedSide, d),
                () => !config.UsesBubbles);
            Add(c, "Objectes al costat", () => names[config.EffectiveObjectSide.ToString()],
                d => config.objectSide = NextObjectSide(d),
                () => !config.UsesBubbles);
            Add(c, "Durada total", () => $"{config.session.totalMinutes:0} min",
                d => Step(ref config.session.totalMinutes, d, 1f, 1f, 60f));
            Add(c, "Durada de cada missió", () => $"{config.session.missionSeconds:0} s",
                d => Step(ref config.session.missionSeconds, d, 15f, 30f, 300f));
            Add(c, "Descans", () => config.session.restMandatory ? "Obligatori" : "Opcional",
                d => config.session.restMandatory = !config.session.restMandatory);
            Add(c, "Durada del descans", () => $"{config.session.restSeconds:0} s",
                d => Step(ref config.session.restSeconds, d, 5f, 5f, 300f));
            Add(c, "Missió de prova", () => YesNo(config.session.practice),
                d => config.session.practice = !config.session.practice);
        }

        private void BuildObjectRows()
        {
            Transform c = objectsColumn;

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
            Add(c, "Efectes visuals", () => Feedback(config.feedback.visual, config.feedback.visualIntensity),
                d => ChangeFeedback(ref config.feedback.visual, ref config.feedback.visualIntensity, d));
            Add(c, "Efectes de so", () => Feedback(config.feedback.audio, config.feedback.audioIntensity),
                d => ChangeFeedback(ref config.feedback.audio, ref config.feedback.audioIntensity, d));
            Add(c, "Veu de les instruccions", () => YesNo(config.session.voice),
                d => config.session.voice = !config.session.voice);
        }

        /// <summary>Codigo P-001, P-002... Identifica al paciente en los archivos sin guardar su nombre.</summary>
        private void ChangePatient(int direction)
        {
            int.TryParse(config.patientId.Substring(config.patientId.LastIndexOf('-') + 1), out int number);
            config.patientId = $"P-{Mathf.Clamp(number + direction, 1, 999):000}";
        }

        /// <summary>El modo B necesita una sola mano libre: no admite los dos lados.</summary>
        private string NextObjectSide(int direction)
        {
            string next = Cycle(config.EffectiveObjectSide, direction);
            return config.Mode == GameMode.B && next == nameof(ObjectSide.Both)
                ? Cycle(ObjectSide.Both, direction)
                : next;
        }

        /// <summary>Mas cantidad = menos segundos entre objetos. Conserva la variacion entre minimo y maximo.</summary>
        private void ChangeAmount(int direction)
        {
            var d = config.difficulty;
            float shift = -0.5f * direction;
            if (d.spawnIntervalMin + shift < 1f || d.spawnIntervalMax + shift > 15f) return;

            d.spawnIntervalMin += shift;
            d.spawnIntervalMax += shift;
        }

        /// <summary>Validate() limita la altura fija al rango: el rango se abre para que llegue a cualquier valor.</summary>
        private void ChangeFixedHeight(int direction)
        {
            var d = config.difficulty;
            Step(ref d.fixedHeight, direction, 0.1f, 0f, 1f);
            d.heightMin = Mathf.Min(d.heightMin, d.fixedHeight);
            d.heightMax = Mathf.Max(d.heightMax, d.fixedHeight);
        }

        /// <summary>Desactivado, 25 %, 50 %, 75 % y 100 % en una sola fila.</summary>
        private static void ChangeFeedback(ref bool enabled, ref float intensity, int direction)
        {
            float level = enabled ? intensity : 0f;
            Step(ref level, direction, 0.25f, 0f, 1f);
            enabled = level > 0f;
            if (enabled) intensity = level;
        }

        // ------------------------------------------------------------------

        private void Add(Transform column, string title, Func<string> read, Action<int> change,
            Func<bool> isVisible = null)
        {
            SettingRow row = Instantiate(rowPrefab, column);
            row.Setup(title, read, d => { change(d); Refresh(); }, isVisible);
            rows.Add(row);
        }

        private void Refresh()
        {
            foreach (SettingRow row in rows) row.Refresh();

            int missions = config.MissionCount;
            float minutes = (missions * config.session.missionSeconds + (missions - 1) * config.session.restSeconds) / 60f;
            summary.text = missions == 1
                ? $"1 missió · uns {Mathf.CeilToInt(minutes)} min"
                : $"{missions} missions · uns {Mathf.CeilToInt(minutes)} min amb els descansos";
        }

        /// <summary>Redondea al paso para no acumular decimales.</summary>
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
