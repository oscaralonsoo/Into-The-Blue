using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Pantallas del juego: menu principal -> menu del terapeuta -> pasar el visor al paciente -> sesion -> resumen -> menu principal.
    /// Decide que panel se ve y lo coloca delante de quien lleva el visor.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private Transform head;
        [SerializeField] private UiPointers pointers;

        [Header("Paneles")]
        [SerializeField] private Transform mainPanel;
        [SerializeField] private Transform howToPanel;
        [SerializeField] private Transform menuPanel;
        [SerializeField] private Transform handoverPanel;
        [SerializeField] private Transform sessionPanel;
        [SerializeField] private Transform summaryPanel;
        [SerializeField, Min(0.5f)] private float panelDistance = 2f;
        [Tooltip("Altura de los paneles respecto a los ojos, en metros.")]
        [SerializeField] private float panelHeightOffset = -0.1f;

        [Header("Botones")]
        [SerializeField] private Button readyButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Button skipRestButton;
        [Tooltip("Aparece al terminar, en el panel que ve el paciente.")]
        [SerializeField] private Button summaryButton;
        [SerializeField] private Button newSessionButton;
        [Tooltip("Vuelven al menu principal.")]
        [SerializeField] private Button[] homeButtons;

        private GameConfig config;
        private Transform current;

        /// <summary>La sesion esta preparada y espera a que el paciente lleve el visor puesto.</summary>
        public bool IsWaitingForPatient => current == handoverPanel;

        /// <summary>Desde que el paciente empieza hasta que se abre el resumen.</summary>
        public bool IsInSession => current == sessionPanel;

        private void Awake()
        {
            readyButton.onClick.AddListener(BeginSession);
            backButton.onClick.AddListener(ShowMenu);
            skipRestButton.onClick.AddListener(() => manager.SkipRest());
            summaryButton.onClick.AddListener(ShowSummary);
            newSessionButton.onClick.AddListener(ShowMain);
            foreach (Button button in homeButtons) button.onClick.AddListener(ShowMain);
        }

        private void Start() => ShowMain();

        public void ShowMain() => Show(mainPanel);
        public void ShowHowTo() => Show(howToPanel);
        public void ShowSummary() => Show(summaryPanel);

        /// <summary>Menu del terapeuta: preparar la sesion.</summary>
        public void ShowMenu() => Show(menuPanel);

        /// <summary>El terapeuta ha terminado de configurar: falta darle el visor al paciente.</summary>
        public void PrepareSession(GameConfig sessionConfig)
        {
            config = sessionConfig;
            Show(handoverPanel);
        }

        /// <summary>El paciente ya lleva el visor. Lo confirma el terapeuta con el mando o el boton del panel.</summary>
        public void BeginSession()
        {
            if (!IsWaitingForPatient) return;

            Show(sessionPanel);
            manager.StartSession(config);
        }

        private void Update()
        {
            bool canSkip = manager.CanSkipRest;
            bool finished = manager.State == SessionState.Finished;
            skipRestButton.gameObject.SetActive(canSkip);
            summaryButton.gameObject.SetActive(finished);

            // Durante el juego no hay nada que pulsar: sin rayos no distraen al paciente.
            pointers.enabled = current != sessionPanel || canSkip || finished;
        }

        private void LateUpdate()
        {
            // En la sesion el panel se queda quieto. Antes, si queda fuera de la vista (al mover la cabeza
            // o al pasar el visor), vuelve delante de quien lo lleve.
            if (current != sessionPanel && IsOutOfView(current)) PlaceInFront(current);
        }

        private bool IsOutOfView(Transform panel)
        {
            Vector3 toPanel = panel.position - head.position;
            if (Mathf.Abs(toPanel.y - panelHeightOffset) > 0.3f) return true;

            toPanel.y = 0f;
            Vector3 forward = head.forward;
            forward.y = 0f;
            return toPanel.magnitude > panelDistance * 1.5f || Vector3.Angle(toPanel, forward) > 50f;
        }

        private void Show(Transform panel)
        {
            current = panel;
            mainPanel.gameObject.SetActive(panel == mainPanel);
            howToPanel.gameObject.SetActive(panel == howToPanel);
            menuPanel.gameObject.SetActive(panel == menuPanel);
            handoverPanel.gameObject.SetActive(panel == handoverPanel);
            sessionPanel.gameObject.SetActive(panel == sessionPanel);
            summaryPanel.gameObject.SetActive(panel == summaryPanel);
            PlaceInFront(panel);
        }

        private void PlaceInFront(Transform panel)
        {
            Vector3 forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) return;

            forward.Normalize();
            panel.SetPositionAndRotation(
                head.position + forward * panelDistance + Vector3.up * panelHeightOffset,
                Quaternion.LookRotation(forward));
        }
    }
}
