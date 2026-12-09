using TMPro;
using UnityEngine;

namespace IntoTheBlue
{
    public class SessionHUD : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private TMP_Text text;
        [SerializeField, Min(0f)] private float missionMessageSeconds = 2f;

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
                    Set("Toca els objectes que s'apropen.\nAjup-te només fins on puguis.");
                    break;

                case SessionState.Mission:
                    Set($"Missió {manager.MissionIndex} de {manager.MissionCount}");
                    Invoke(nameof(Clear), missionMessageSeconds);
                    break;

                case SessionState.Rest:
                    Set("Descans");
                    break;

                case SessionState.Finished:
                    int total = manager.TouchedCount + manager.MissedCount;
                    Set($"Sessió acabada. Gràcies!\nObjectes tocats: {manager.TouchedCount} de {total}");
                    break;
            }
        }

        private void HandlePause(bool paused)
        {
            if (paused)
            {
                CancelInvoke(nameof(Clear));
                Set("Sessió en pausa");
            }
            else
            {
                ShowState(manager.State);
            }
        }

        private void Clear() => Set("");

        private void Set(string value)
        {
            if (text != null) text.text = value;
        }
    }
}