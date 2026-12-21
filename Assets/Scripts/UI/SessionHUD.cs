using TMPro;
using UnityEngine;

namespace IntoTheBlue
{
    public class SessionHUD : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(0f)] private float missionMessageSeconds = 2f;
        [SerializeField, Min(0f)] private float practiceMessageSeconds = 4f;
        [SerializeField, Min(0f)] private float jellyfishMessageSeconds = 5f;
        [SerializeField, Min(0f)] private float schoolMessageSeconds = 5f;

        [SerializeField, Min(0f)] private float praiseSeconds = 2.2f;
        [Tooltip("Sin marcar, no hay textos del tiburon: ni aviso al venir ni felicitacion al esquivarlo (escena de placeholders).")]
        [SerializeField] private bool sharkWarning = true;

        private const string SharkWarning = "Ajup-te!";
        private const string SchoolMessage = "Segueix-los!";
        private const string RowMessage = "Segueix-les!";
        private const string JellyfishMessage = "No la toquis!";
        private const string PraiseMessage = "Molt ben fet!";
        private const string SharkPraiseMessage = "Ben esquivat!";
        private const string MissionMessage = "Missió completada!";

        private string textBeforePause = "";

        private void OnEnable()
        {
            if (manager == null) return;
            manager.OnStateChanged += ShowState;
            manager.OnTutorial += ShowTutorial;
            manager.OnPauseChanged += HandlePause;
            manager.OnSchoolArriving += ShowSchoolMessage;
            manager.OnSharkWarning += ShowSharkWarning;
            manager.OnSharkResolved += HideSharkWarning;
            manager.OnJellyfishArriving += ShowJellyfishMessage;
            manager.OnPraise += ShowPraise;
            manager.OnMissionEnded += ShowMissionCompleted;
        }

        private void OnDisable()
        {
            if (manager == null) return;
            manager.OnStateChanged -= ShowState;
            manager.OnTutorial -= ShowTutorial;
            manager.OnPauseChanged -= HandlePause;
            manager.OnSchoolArriving -= ShowSchoolMessage;
            manager.OnSharkWarning -= ShowSharkWarning;
            manager.OnSharkResolved -= HideSharkWarning;
            manager.OnJellyfishArriving -= ShowJellyfishMessage;
            manager.OnPraise -= ShowPraise;
            manager.OnMissionEnded -= ShowMissionCompleted;
        }

        private void ShowState(SessionState state)
        {
            CancelInvoke(nameof(Clear));

            switch (state)
            {
                case SessionState.WaitingForBars:
                    Set(BarService.Caption(manager.Config));
                    break;

                case SessionState.Practice:
                    Set("Prova");
                    Invoke(nameof(Clear), practiceMessageSeconds);
                    break;

                case SessionState.Mission:
                    Set($"Missió {manager.MissionIndex} de {manager.MissionCount}");
                    Invoke(nameof(Clear), missionMessageSeconds);
                    break;

                case SessionState.Rest:
                    Set("Descansa");
                    break;

                case SessionState.Finished:
                    // Sin recuento: los resultados son para el terapeuta (SummaryPanel).
                    Set("Molt bona feina!");
                    break;
            }
        }

        private void ShowSharkWarning()
        {
            if (!sharkWarning) return;
            CancelInvoke(nameof(Clear));
            Set(SharkWarning);
        }

        private void HideSharkWarning(bool dodged) => Clear();

        private void ShowJellyfishMessage() => ShowFor(JellyfishMessage, jellyfishMessageSeconds);
        private void ShowSchoolMessage() => 
            ShowFor(manager.Config.UsesBubbles ? RowMessage : SchoolMessage, schoolMessageSeconds);


        private void ShowPraise(PraiseReason reason)
        {
            // El aviso del tiburon es lo primero: no se tapa con nada.
            if (!manager.Config.feedback.visual || text.text == SharkWarning) return;
            if (reason == PraiseReason.Shark && !sharkWarning) return;
            ShowFor(reason == PraiseReason.Shark ? SharkPraiseMessage : PraiseMessage, praiseSeconds);
        }

        /// <summary>Se quita solo al empezar el descanso o al acabar la sesion.</summary>
        private void ShowMissionCompleted(int mission)
        {
            CancelInvoke(nameof(Clear));
            Set(manager.Config.feedback.visual ? MissionMessage : "");
        }

        private void ShowFor(string message, float seconds)
        {
            CancelInvoke(nameof(Clear));
            Set(message);
            Invoke(nameof(Clear), seconds);
        }

        private void ShowTutorial(TutorialTopic topic) => Set(TutorialText(topic));

        private static string TutorialText(TutorialTopic topic)
        {
            switch (topic)
            {
                case TutorialTopic.TouchBubbles: return "Toca les bombolles";
                case TutorialTopic.School: return "Segueix-los";
                case TutorialTopic.BubbleRow: return "Segueix-les";
                case TutorialTopic.Shark: return "Esquiva'l";
                case TutorialTopic.Jellyfish: return "No la toquis";
                case TutorialTopic.Pause: return "Vols parar?";
                default: return "Toca els peixos";
            }
        }

        private void HandlePause(bool paused)
        {
            if (paused)
            {
                CancelInvoke(nameof(Clear));
                textBeforePause = text != null ? text.text : "";
                Set(PauseMessage(manager.PauseReason));
            }
            else
            {
                // La calibracion y el tutorial van por pasos: hay que devolver el suyo.
                bool keep = manager.State == SessionState.Calibrating || manager.State == SessionState.Instructions
                    || textBeforePause == SharkWarning;
                if (keep) Set(textBeforePause);
                else ShowState(manager.State);
            }
        }

        private string PauseMessage(PauseReason reason)
        {
            switch (reason)
            {
                case PauseReason.BarReleased:
                    return "Pausa\n" + BarService.Caption(manager.Config);
                case PauseReason.Patient:
                    return "Continuem?";
                default:
                    return "Pausa";
            }
        }

        private void Clear() => Set("");

        private void Set(string value)
        {
            if (text != null) text.text = value;
        }
    }
}