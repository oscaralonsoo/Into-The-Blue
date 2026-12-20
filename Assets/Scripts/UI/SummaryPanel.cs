using System;
using System.Text;
using TMPro;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Resumen de la sesion para el terapeuta, con las molestias que le cuenta el paciente.</summary>
    public class SummaryPanel : MonoBehaviour
    {
        [SerializeField] private SessionRecorder recorder;
        [SerializeField] private TMP_Text labels;
        [SerializeField] private TMP_Text values;
        [SerializeField] private SettingRow discomfortRow;
        [SerializeField] private SettingRow kneeRow;
        [SerializeField] private TMP_Text fileText;

        private static readonly string[] discomfortNames = { "Sense anotar", "Cap", "Lleus", "Moderades", "Fortes" };
        private static readonly string[] kneeNames = { "Esquerre", "Dret", "Tots dos" };

        private readonly StringBuilder names = new StringBuilder();
        private readonly StringBuilder results = new StringBuilder();
        private Discomfort discomfort;
        private Knee knee;

        private void Awake()
        {
            discomfortRow.Setup("Molèsties al genoll", () => discomfortNames[(int)discomfort],
                d => { discomfort = Cycle(discomfort, d); Record(); });
            kneeRow.Setup("Quin genoll", () => kneeNames[(int)knee],
                d => { knee = Cycle(knee, d); Record(); },
                () => discomfort >= Discomfort.Mild);
        }

        private void OnEnable()
        {
            SessionReport report = recorder.Report;
            if (report == null) return;

            // Si ya se habia anotado (la ultima sesion, abierta desde el menu principal), se mantiene.
            if (!Enum.TryParse(report.kneeDiscomfort, out discomfort)) discomfort = Discomfort.NotRecorded;
            if (!Enum.TryParse(report.discomfortKnee, out knee))
                knee = report.config.AffectedSide == BodySide.Left ? Knee.Left : Knee.Right;

            ShowResults(report);
            Record();
        }

        private void ShowResults(SessionReport r)
        {
            names.Clear();
            results.Clear();

            Line("Pacient", r.patientId);
            Line("Data", When(r.startedAt));
            Line("Sessió", r.completed ? "Completada" : "Acabada abans d'hora");
            Line("Durada real", Duration(r.durationSeconds));
            Line("Missions completades", $"{r.missionsCompleted} de {r.missionsPlanned}");
            Line("Descansos", r.restsSkipped > 0 ? $"{r.restsTaken} ({r.restsSkipped} escurçats)" : $"{r.restsTaken}");
            Line("Objectes tocats", $"{r.objectsTouched} de {r.objectsTouched + r.objectsMissed}");
            int schoolFish = r.schoolFishTouched + r.schoolFishMissed;
            if (schoolFish > 0) Line(r.config.UsesBubbles ? "Bombolles de les files" : "Peixets dels bancs", $"{r.schoolFishTouched} de {schoolFish}");
            int sharks = r.sharksDodged + r.sharksHit;
            if (sharks > 0) Line("Taurons esquivats", $"{r.sharksDodged} de {sharks}");
            int jellyfish = r.jellyfishAvoided + r.jellyfishTouched;
            if (jellyfish > 0) Line("Meduses evitades", $"{r.jellyfishAvoided} de {jellyfish}");
            Line("Repeticions", $"{r.repetitions}");
            Line("Temps entre repeticions", Seconds(r.averageSecondsBetweenRepetitions));
            Line("Temps de reacció", Seconds(r.averageReactionSeconds));
            Line("Profunditat màxima", r.maxDepth > 0 ? $"{r.maxDepth * 100:0} % del rang" : "–");
            if (r.config.UsesBars) Line("Cops que ha deixat la barra", $"{r.barReleases}");

            labels.text = names.ToString();
            values.text = results.ToString();
        }

        private void Line(string label, string value)
        {
            names.AppendLine(label);
            results.AppendLine(value);
        }

        private void Record()
        {
            SessionReport report = recorder.Report;
            report.kneeDiscomfort = discomfort.ToString();
            report.discomfortKnee = discomfort >= Discomfort.Mild ? knee.ToString() : "";

            // Solo se avisa si algo ha ido mal.
            fileText.text = report.Save() ? "" : "No s'ha pogut desar la sessió";
            discomfortRow.Refresh();
            kneeRow.Refresh();
        }

        private static T Cycle<T>(T value, int direction) where T : Enum
        {
            int count = Enum.GetValues(typeof(T)).Length;
            return (T)(object)(((int)(object)value + direction + count) % count);
        }

        private static string When(string timestamp) =>
            DateTime.TryParse(timestamp, out DateTime date) ? date.ToString("dd/MM/yyyy HH:mm") : "–";

        private static string Seconds(double value) => value > 0 ? $"{value:0.0} s" : "–";

        private static string Duration(double seconds)
        {
            int total = (int)Math.Round(seconds);
            return total < 60 ? $"{total} s" : $"{total / 60} min {total % 60} s";
        }
    }
}
