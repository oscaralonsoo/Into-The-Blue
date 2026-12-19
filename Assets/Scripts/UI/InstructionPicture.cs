using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Dibujo que acompana a cada texto del paciente: busca el texto en VoiceLines y anima sus imagenes.
    /// Durante la calibracion, el anillo se llena mientras el paciente aguanta la postura.
    /// </summary>
    public class InstructionPicture : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private VoiceLines lines;
        [SerializeField] private SessionManager manager;

        [Header("Calibracion")]
        [SerializeField] private BarService bars;
        [SerializeField] private CrouchCalibration head;
        [SerializeField] private HandCalibration hands;

        [Header("Tarjeta")]
        [Tooltip("Contiene el dibujo y el texto.")]
        [SerializeField] private RectTransform card;
        [SerializeField] private GameObject badge;
        [SerializeField] private Image picture;
        [SerializeField] private Image ring;
        [Tooltip("Posicion del texto cuando tiene dibujo encima. Sin dibujo va centrado.")]
        [SerializeField] private float textBelow = -105f;
        [SerializeField, Min(0.1f)] private float scale = 1.4f;
        [SerializeField] private float height = 90f;
        [SerializeField, Min(0.2f)] private float frameSeconds = 1.1f;

        [Header("Avisos durante el juego")]
        [Tooltip("Mas pequenos y mas abajo, para no tapar lo que llega.")]
        [SerializeField, Min(0.1f)] private float playScale = 0.85f;
        [SerializeField] private float playHeight = -330f;

        private string shownText;
        private Sprite[] frames;
        private float shownTime;

        private void LateUpdate()
        {
            if (text.text != shownText) Show(text.text);

            bool visible = frames != null && frames.Length > 0;
            if (badge.activeSelf != visible) badge.SetActive(visible);
            if (!visible) return;

            // Con la sesion en pausa tambien se mueve.
            picture.sprite = frames[(int)((Time.unscaledTime - shownTime) / frameSeconds) % frames.Length];
            ring.fillAmount = HoldProgress();
        }

        private void Show(string value)
        {
            shownText = value;
            shownTime = Time.unscaledTime;

            VoiceLines.Line line = lines.Find(value);
            frames = line?.pictures;
            bool small = line != null && line.duringPlay;
            bool hasPicture = frames != null && frames.Length > 0;

            card.localScale = Vector3.one * (small ? playScale : scale);
            card.anchoredPosition = Vector2.up * (small ? playHeight : height);
            text.rectTransform.anchoredPosition = hasPicture ? Vector2.up * textBelow : Vector2.zero;
        }

        private float HoldProgress()
        {
            if (manager.State != SessionState.Calibrating) return 0f;
            return Mathf.Max(bars.Progress, head.Progress, hands.Progress);
        }
    }
}
