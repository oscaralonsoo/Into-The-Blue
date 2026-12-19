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

        private const string SharkWarning = "Ajup-te!";
        private const string SchoolMessage = "Segueix-los!";
        private const string JellyfishMessage = "No la toquis!";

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
                    Set("Molt bona feina!\nJa et pots treure el visor");
                    break;
            }
        }

        private void ShowSharkWarning()
        {
            CancelInvoke(nameof(Clear));
            Set(SharkWarning);
        }

        private void HideSharkWarning(bool dodged) => Clear();

        private void ShowJellyfishMessage() => ShowFor(JellyfishMessage, jellyfishMessageSeconds);
        private void ShowSchoolMessage() => ShowFor(SchoolMessage, schoolMessageSeconds);

        private void ShowFor(string message, float seconds)
        {
            CancelInvoke(nameof(Clear));
            Set(message);
            Invoke(nameof(Clear), seconds);
        }

        private void ShowTutorial(TutorialTopic topic) => Set(TutorialText(topic));

        private string TutorialText(TutorialTopic topic)
        {
            switch (topic)
            {
                case TutorialTopic.School: return "Banc de peixos: segueix-los amb la mà";
                case TutorialTopic.Shark: return "Tauró: ajup-te";
                case TutorialTopic.Jellyfish: return "Medusa: no la toquis";
                case TutorialTopic.Pause: return "Vols parar? Mantén la mà aquí";
                default: return manager.Config.UsesBubbles ? "Toca les bombolles amb el cap" : "Toca els peixos amb la mà";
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
                    return "Pausa\nMantén la mà per continuar";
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