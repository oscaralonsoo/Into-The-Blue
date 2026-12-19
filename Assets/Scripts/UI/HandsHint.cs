using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Avisa si el juego necesita ver las manos y no las ve. Sin el aviso, la calibracion
    /// se queda esperando sin explicar por que (por ejemplo, con los mandos en la mano).
    /// Durante las misiones no avisa: es normal que las manos salgan un momento de la vista.
    /// </summary>
    public class HandsHint : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private BarService bars;
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private GameObject message;
        [Tooltip("Segundos sin ver ninguna mano antes de avisar.")]
        [SerializeField, Min(0f)] private float delaySeconds = 3f;

        private PalmReader palms;
        private float missing;

        private void Awake()
        {
            palms = new PalmReader(xrOrigin);
            message.SetActive(false);
        }

        private void Update()
        {
            bool seen = palms.TryRead(BodySide.Left, out _) || palms.TryRead(BodySide.Right, out _);
            missing = NeedsHands() && !seen ? missing + Time.deltaTime : 0f;
            message.SetActive(missing > delaySeconds);
        }

        private bool NeedsHands()
        {
            if (manager.IsPaused) return false;
            if (manager.State == SessionState.WaitingForBars) return true;
            if (manager.State != SessionState.Calibrating) return false;

            // Modo A: despues de las barras solo se mide la cabeza.
            return manager.Config.Mode != GameMode.A || !bars.IsCalibrated;
        }
    }
}
