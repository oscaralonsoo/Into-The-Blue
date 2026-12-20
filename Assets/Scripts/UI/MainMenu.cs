using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>Primera pantalla del juego. Mientras se ve, el fondo va pasando por los mapas.</summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [SerializeField] private SessionRecorder recorder;
        [SerializeField] private MapCycle maps;
        [Tooltip("Segundos que se queda cada mapa.")]
        [SerializeField, Min(5f)] private float mapSeconds = 25f;
        [Tooltip("Mapa con el que arranca el juego, empezando en 1.")]
        [SerializeField, Min(1)] private int firstMap = 2;

        [Header("Botones")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button howToButton;
        [Tooltip("Solo se puede pulsar si hay alguna sesion guardada.")]
        [SerializeField] private Button lastSessionButton;
        [SerializeField] private Button quitButton;

        private float shownTime;

        private void Awake()
        {
            playButton.onClick.AddListener(flow.ShowMenu);
            howToButton.onClick.AddListener(flow.ShowHowTo);
            lastSessionButton.onClick.AddListener(flow.ShowSummary);
            quitButton.onClick.AddListener(Quit);
            maps.ShowForMission(firstMap, string.Empty);
        }

        private void OnEnable()
        {
            shownTime = 0f;
            lastSessionButton.interactable = recorder.LoadLatest();
        }

        private void Update()
        {
            shownTime += Time.deltaTime;
            if (shownTime < mapSeconds) return;

            shownTime = 0f;
            maps.ShowNext();
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}
