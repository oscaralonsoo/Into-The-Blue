using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Seguridad de los modos A y B: si durante una mision una mano de apoyo suelta su barra,
    /// pausa la sesion. Solo el terapeuta la reanuda (TherapistControls).
    /// </summary>
    public class BarGuard : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private BarService bars;

        [Tooltip("Segundos con la mano fuera de la barra antes de pausar.")]
        [SerializeField, Min(0f)] private float awaySeconds = 0.5f;
        [Tooltip("Segundos sin ver la mano antes de pausar. Es mas largo porque el visor puede perderla " +
                 "un momento aunque siga en la barra.")]
        [SerializeField, Min(0f)] private float lostSeconds = 3f;

        private static readonly BodySide[] sides = { BodySide.Left, BodySide.Right };
        private readonly float[] away = new float[2];
        private readonly float[] lost = new float[2];

        private void OnEnable() => manager.OnPauseChanged += HandlePauseChanged;
        private void OnDisable() => manager.OnPauseChanged -= HandlePauseChanged;

        private void Update()
        {
            if (!manager.IsPlaying || !bars.IsMonitoring)
            {
                ResetTimers();
                return;
            }
            if (manager.IsPaused) return;

            for (int i = 0; i < sides.Length; i++)
            {
                if (!bars.HasBar(sides[i])) continue;

                GripState grip = bars.GetGrip(sides[i]);
                away[i] = grip == GripState.Away ? away[i] + Time.deltaTime : 0f;
                lost[i] = grip == GripState.Lost ? lost[i] + Time.deltaTime : 0f;

                if (away[i] > awaySeconds || lost[i] > lostSeconds)
                {
                    UnityEngine.Debug.Log($"[BarGuard] Mano {sides[i]}: {grip}. Sesion en pausa.");
                    manager.Pause(PauseReason.BarReleased);
                    return;
                }
            }
        }

        // Al reanudar, el paciente vuelve a tener todo el margen.
        private void HandlePauseChanged(bool paused) => ResetTimers();

        private void ResetTimers()
        {
            for (int i = 0; i < sides.Length; i++) away[i] = lost[i] = 0f;
        }
    }
}
