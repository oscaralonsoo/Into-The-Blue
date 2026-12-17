using UnityEngine;
using UnityEngine.InputSystem;

namespace IntoTheBlue
{
    /// <summary>
    /// Control de la sesion con un mando de Quest que sostiene el terapeuta:
    ///  - A o X: empezar cuando el paciente ya lleva el visor; despues, pausar y reanudar.
    ///  - B o Y: saltar el descanso, si es opcional. Mantenido: terminar la sesion.
    /// En el editor: Espacio y Retroceso.
    /// TherapistControllerFeature permite usar el mando a la vez que las manos del paciente.
    /// </summary>
    public class TherapistControls : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private GameFlow flow;
        [Tooltip("Segundos que hay que mantener el boton para terminar, para no hacerlo sin querer.")]
        [SerializeField, Min(0f)] private float endHoldSeconds = 1.5f;

        private InputAction pause;
        private InputAction end;
        private float held;

        private void Awake()
        {
            pause = new InputAction("Pausa", InputActionType.Button, "<XRController>/primaryButton");
            end = new InputAction("Terminar", InputActionType.Button, "<XRController>/secondaryButton");
#if UNITY_EDITOR
            pause.AddBinding("<Keyboard>/space");
            end.AddBinding("<Keyboard>/backspace");
#endif
        }

        private void OnEnable()
        {
            pause.Enable();
            end.Enable();
        }

        private void OnDisable()
        {
            pause.Disable();
            end.Disable();
        }

        private void OnDestroy()
        {
            pause.Dispose();
            end.Dispose();
        }

        private void Update()
        {
            if (pause.WasPressedThisFrame())
            {
                if (flow.IsWaitingForPatient) flow.BeginSession();
                else if (manager.IsPaused) manager.Resume();
                else manager.Pause();
            }

            // Al soltar, para no confundirlo con mantener.
            if (end.WasReleasedThisFrame() && held < 0.5f) manager.SkipRest();

            // Tiempo real: tambien se puede terminar con la sesion en pausa.
            held = end.IsPressed() ? held + Time.unscaledDeltaTime : 0f;
            if (held > endHoldSeconds) manager.EndSession();
        }
    }
}
