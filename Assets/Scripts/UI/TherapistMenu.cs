using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Menu del terapeuta: paciente y cuatro preguntas. Recuerda los ajustes de cada paciente, asi que
    /// para repetir la sesion basta con elegirlo y continuar. El resto esta en "Mes opcions".
    /// </summary>
    public class TherapistMenu : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;

        [Header("Pagina sencilla")]
        [SerializeField] private GameObject simplePage;
        [SerializeField] private SettingRow patientRow;
        [SerializeField] private TMP_Text patientNote;
        [SerializeField] private Button newPatientButton;
        [SerializeField] private OptionRow modeRow;
        [SerializeField] private OptionRow sideRow;
        [SerializeField] private OptionRow levelRow;
        [SerializeField] private OptionRow timeRow;

        [Header("Mas opciones")]
        [SerializeField] private AdvancedSettings advanced;
        [SerializeField] private Button advancedButton;
        [SerializeField] private TMP_Text advancedButtonText;

        [Header("Pie")]
        [SerializeField] private TMP_Text summary;
        [SerializeField] private Button startButton;

        private static readonly float[] minutes = { 5f, 10f, 15f, 20f };

        public GameConfig Config { get; private set; }

        private void Awake()
        {
            // Ajustes guardados antes de que cada paciente tuviera los suyos.
            bool playedBefore = File.Exists(GameConfig.DefaultPath);
            Config = GameConfig.Load();
            if (playedBefore && !GameConfig.IsSavedPatient(Config.patientId)) Config.SavePatient();

            patientRow.Setup("Pacient", () => Config.patientId, ChangePatient);
            newPatientButton.onClick.AddListener(AddPatient);

            modeRow.Setup("Com jugarà?",
                new[]
                {
                    Option("Dues barres", "Bombolles amb el cap"),
                    Option("Una barra", "Peixos amb una mà"),
                    Option("Sense barres", "Peixos amb les mans")
                },
                () => (int)Config.Mode,
                i => Change(() => Config.mode = ((GameMode)i).ToString()));
            sideRow.Setup("Costat afectat", new[] { "Esquerre", "Dret" },
                () => (int)Config.AffectedSide,
                i => Change(() => Config.affectedSide = ((BodySide)i).ToString()),
                () => !Config.UsesBubbles);
            levelRow.Setup("Dificultat",
                new[]
                {
                    Option("Suau", "Lent, s'ajup poc"),
                    Option("Mitjana", "Ritme normal"),
                    Option("Intensa", "Ràpid, s'ajup més")
                },
                () => Config.difficulty.Level.HasValue ? (int)Config.difficulty.Level.Value : -1,
                i => Change(() => Config.difficulty.Apply((DifficultyLevel)i)));
            timeRow.Setup("Temps de joc", Array.ConvertAll(minutes, m => $"{m:0} min"),
                () => Array.FindIndex(minutes, m => Mathf.Approximately(m, Config.session.totalMinutes)),
                i => Change(() => Config.session.totalMinutes = minutes[i]));

            advancedButton.onClick.AddListener(() => ShowAdvanced(simplePage.activeSelf));
            startButton.onClick.AddListener(Confirm);
        }

        private void OnEnable() => ShowAdvanced(false);

        private void Confirm()
        {
            Config.Save();
            Config.SavePatient();
            flow.PrepareSession(Config);
        }

        private void Change(Action change)
        {
            change();
            Refresh();
        }

        private void ShowAdvanced(bool show)
        {
            simplePage.SetActive(!show);
            advanced.gameObject.SetActive(show);
            advancedButtonText.text = show ? "Torna" : "Més opcions";
            Refresh();
        }

        public void Refresh()
        {
            patientRow.Refresh();
            patientRow.ShowArrows(Patients().Count > 1);
            patientNote.text = GameConfig.IsSavedPatient(Config.patientId)
                ? "Amb els ajustos de l'última sessió"
                : "Pacient nou, amb els ajustos recomanats";

            modeRow.Refresh();
            sideRow.Refresh();
            levelRow.Refresh();
            timeRow.Refresh();
            advanced.Refresh();

            summary.text = $"{Describe()}\n{Schedule()}";
        }

        // --- Pacientes ---

        public void SelectPatient(string id)
        {
            Config = GameConfig.LoadPatient(id);
            Refresh();
        }

        private void ChangePatient(int direction)
        {
            List<string> all = Patients();
            int index = all.IndexOf(Config.patientId);
            SelectPatient(all[(index + direction + all.Count) % all.Count]);
        }

        private void AddPatient()
        {
            int last = 0;
            foreach (string id in GameConfig.SavedPatients()) last = Mathf.Max(last, PatientNumber(id));
            SelectPatient(PatientId(last + 1));
        }

        /// <summary>Los guardados y el que se esta preparando.</summary>
        private List<string> Patients()
        {
            List<string> all = GameConfig.SavedPatients();
            if (!all.Contains(Config.patientId)) all.Add(Config.patientId);
            all.Sort(StringComparer.OrdinalIgnoreCase);
            return all;
        }

        public static int PatientNumber(string id)
        {
            int.TryParse(id.Substring(id.LastIndexOf('-') + 1), out int number);
            return number;
        }

        public static string PatientId(int number) => $"P-{Mathf.Clamp(number, 1, 999):000}";

        // --- Textos ---

        private static string Option(string title, string hint) => $"{title}\n<size=65%>{hint}</size>";

        /// <summary>Que hara el paciente, en una frase, para comprobarlo de un vistazo.</summary>
        private string Describe()
        {
            switch (Config.Mode)
            {
                case GameMode.A:
                    return "Tocarà bombolles amb el cap, agafat a les dues barres.";
                case GameMode.B:
                    return Config.FreeHand == BodySide.Left
                        ? "Tocarà peixos amb la mà esquerra, agafat amb la dreta."
                        : "Tocarà peixos amb la mà dreta, agafat amb l'esquerra.";
                default:
                    if (Config.EffectiveObjectSide == ObjectSide.Both) return "Tocarà peixos a banda i banda, per igual.";
                    bool left = (Config.EffectiveObjectSide == ObjectSide.Affected) ==
                                (Config.AffectedSide == BodySide.Left);
                    return left
                        ? "Tocarà peixos a banda i banda, més a l'esquerra."
                        : "Tocarà peixos a banda i banda, més a la dreta.";
            }
        }

        private string Schedule()
        {
            int missions = Config.MissionCount;
            float total = missions * Config.session.missionSeconds + (missions - 1) * Config.session.restSeconds;
            int rounded = Mathf.CeilToInt(total / 60f);
            return missions == 1
                ? $"1 missió · uns {rounded} min"
                : $"{missions} missions · uns {rounded} min en total, amb els descansos";
        }
    }
}
