using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// El paciente puede parar cuando quiera, dejando la mano encima de un boton:
    ///  - "Pausa", siempre a su alcance en el lado por el que no vienen los peces.
    ///  - Con la sesion en pausa, "Acaba la sessio". Y "Continua", solo si la pausa la ha pedido el:
    ///    las del terapeuta y las de soltar una barra las reanuda el terapeuta.
    /// En el modo A las dos manos estan en las barras: durante una mision, soltar una ya pausa (BarGuard).
    /// </summary>
    public class PatientControls : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private CalibrationService calibration;
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private Transform head;

        [Header("Botones")]
        [SerializeField] private HoldButton pauseButton;
        [SerializeField] private Transform pausedPanel;
        [SerializeField] private HoldButton resumeButton;
        [SerializeField] private HoldButton endButton;

        [Header("Posicion respecto a la cabeza, en metros")]
        [SerializeField, Min(0.2f)] private float forwardDistance = 0.45f;
        [SerializeField, Min(0f)] private float pauseSideDistance = 0.3f;
        [SerializeField, Min(0f)] private float pauseBelowEyes = 0.28f;
        [SerializeField, Min(0f)] private float panelBelowEyes = 0.25f;

        [Header("Seguir al paciente")]
        [SerializeField, Range(10f, 90f)] private float turnTolerance = 35f;
        [SerializeField, Min(0.05f)] private float moveTolerance = 0.25f;
        [Tooltip("Segundos que tiene que durar el giro o el desplazamiento.")]
        [SerializeField, Min(0f)] private float settleSeconds = 0.7f;
        [Tooltip("Metros por debajo de la altura de pie a partir de los que se considera agachado.")]
        [SerializeField, Min(0.05f)] private float crouchMargin = 0.15f;

        private readonly List<Vector3> palms = new List<Vector3>();
        private PalmReader reader;
        private float standingEyes;
        private Vector3 placedPosition;
        private Vector3 placedForward;
        private float awayTime;

        private void Awake()
        {
            reader = new PalmReader(xrOrigin);
            pauseButton.OnHeld += () => manager.Pause(PauseReason.Patient);
            resumeButton.OnHeld += manager.Resume;
            endButton.OnHeld += manager.EndSession;
            Hide();
        }

        private void OnEnable() => manager.OnStateChanged += HandleState;

        private void OnDisable()
        {
            manager.OnStateChanged -= HandleState;
            Hide();
        }

        private void HandleState(SessionState state)
        {
            // Al empezar, el paciente esta de pie; despues se usa la altura medida.
            if (state == SessionState.Calibrating) standingEyes = head.position.y;
            else if (state == SessionState.Instructions) standingEyes = calibration.StandingHeadY;
            else return;

            Place();
        }

        private void Update()
        {
            bool paused = manager.IsRunning && manager.IsPaused;
            bool handsOnBars = manager.IsPlaying && manager.Config.Mode == GameMode.A;
            bool canPause = manager.IsRunning && !paused && !handsOnBars;

            if (paused != pausedPanel.gameObject.activeSelf)
            {
                pausedPanel.gameObject.SetActive(paused);
                resumeButton.gameObject.SetActive(paused && manager.PauseReason == PauseReason.Patient);
                Place();
            }
            pauseButton.gameObject.SetActive(canPause);
            if (!paused && !canPause) return;

            ReadPalms();
            bool touching;
            if (paused)
            {
                touching = endButton.Tick(palms);
                if (resumeButton.gameObject.activeSelf) touching |= resumeButton.Tick(palms);
            }
            else touching = pauseButton.Tick(palms);

            if (!touching) FollowPatient(paused);
        }

        private void ReadPalms()
        {
            palms.Clear();
            if (reader.TryRead(BodySide.Left, out Vector3 left)) palms.Add(left);
            if (reader.TryRead(BodySide.Right, out Vector3 right)) palms.Add(right);
        }

        /// <summary>
        /// Los botones se quedan quietos salvo que el paciente se gire o se mueva de verdad.
        /// Agachado no se mueven. En pausa si, porque puede haberla pedido agachado o sentarse despues.
        /// </summary>
        private void FollowPatient(bool paused)
        {
            Vector3 moved = head.position - placedPosition;
            if (!paused)
            {
                if (head.position.y < standingEyes - crouchMargin) return;
                moved.y = 0f;
            }

            bool away = moved.magnitude > moveTolerance || Vector3.Angle(Forward(), placedForward) > turnTolerance;
            awayTime = away ? awayTime + Time.unscaledDeltaTime : 0f;
            if (awayTime > settleSeconds) Place();
        }

        private void Place()
        {
            awayTime = 0f;
            placedPosition = head.position;
            placedForward = Forward();

            Quaternion facing = Quaternion.LookRotation(placedForward);
            Vector3 front = placedPosition + placedForward * forwardDistance;

            Vector3 pause = front + facing * Vector3.right * (pauseSideDistance * PauseSide());
            pause.y = standingEyes - pauseBelowEyes;
            pauseButton.transform.SetPositionAndRotation(pause, facing);
            pausedPanel.SetPositionAndRotation(front + Vector3.down * panelBelowEyes, facing);
        }

        /// <summary>-1 = izquierda, 1 = derecha: el lado contrario al de los peces.</summary>
        private float PauseSide()
        {
            float affected = manager.Config.AffectedSide == BodySide.Left ? -1f : 1f;
            return manager.Config.EffectiveObjectSide == ObjectSide.LessAffected ? affected : -affected;
        }

        // A partir del eje derecho: tambien vale si el paciente mira hacia el suelo.
        private Vector3 Forward() => Vector3.Cross(head.right, Vector3.up).normalized;

        private void Hide()
        {
            if (pauseButton != null) pauseButton.gameObject.SetActive(false);
            if (pausedPanel != null) pausedPanel.gameObject.SetActive(false);
        }
    }
}
