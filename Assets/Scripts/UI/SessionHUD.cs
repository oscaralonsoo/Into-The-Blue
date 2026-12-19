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

        private string textBeforePause = "";

        private void OnEnable()
        {
            if (manager == null) return;
            manager.OnStateChanged += ShowState;
            manager.OnPauseChanged += HandlePause;
        }

        private void OnDisable()
        {
            if (manager == null) return;
            manager.OnStateChanged -= ShowState;
            manager.OnPauseChanged -= HandlePause;
        }

        private void ShowState(SessionState state)
        {
            CancelInvoke(nameof(Clear));

            switch (state)
            {
                case SessionState.Instructions:
                    Set(InstructionsFor(manager.Config.Mode));
                    break;

                case SessionState.WaitingForBars:
                    Set(manager.Config.Mode == GameMode.A
                        ? "Agafa't a les dues barres per començar"
                        : "Agafa't a la barra per començar");
                    break;

                case SessionState.Practice:
                    Set("Primer farem una prova amb pocs objectes.");
                    Invoke(nameof(Clear), practiceMessageSeconds);
                    break;

                case SessionState.Mission:
                    Set($"Missió {manager.MissionIndex} de {manager.MissionCount}");
                    Invoke(nameof(Clear), missionMessageSeconds);
                    break;

                case SessionState.Rest:
                    Set("Descansa una estona i respira amb calma.");
                    break;

                case SessionState.Finished:
                    // Sin recuento: los resultados son para el terapeuta (SummaryPanel).
                    Set("Sessió acabada. Molt bona feina!\nJa et pots treure el visor.");
                    break;
            }
        }

        private static string InstructionsFor(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.A:
                    return "Toca les bombolles amb el cap.\nAjup-te a poc a poc, només fins on puguis sense dolor.";
                case GameMode.B:
                    return "Toca els peixos amb la mà lliure.\nAjup-te a poc a poc, només fins on puguis sense dolor.";
                default:
                    return "Toca els peixos amb les mans.\nAjup-te a poc a poc, només fins on puguis sense dolor.";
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
                // La calibracion escribe sus propias instrucciones: hay que devolverlas.
                if (manager.State == SessionState.Calibrating) Set(textBeforePause);
                else ShowState(manager.State);
            }
        }

        private static string PauseMessage(PauseReason reason)
        {
            switch (reason)
            {
                case PauseReason.BarReleased:
                    return "Sessió en pausa.\nTorna a agafar-te a la barra quan estiguis a punt.";
                case PauseReason.Patient:
                    return "Sessió en pausa.\nPosa la mà a «Continua» quan estiguis a punt.";
                default:
                    return "Sessió en pausa";
            }
        }

        private void Clear() => Set("");

        private void Set(string value)
        {
            if (text != null) text.text = value;
        }
    }
}