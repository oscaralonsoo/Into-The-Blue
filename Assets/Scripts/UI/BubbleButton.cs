using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>Boton con forma de burbuja: flota un poco y crece al apuntarle.</summary>
    public class BubbleButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform bubble;
        [SerializeField] private CanvasGroup group;
        [SerializeField, Min(1f)] private float hoverScale = 1.12f;
        [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.5f;

        [Header("Flotar")]
        [SerializeField, Min(0f)] private float height = 7f;
        [SerializeField, Min(0.1f)] private float seconds = 4f;

        private bool hovered;

        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) => hovered = false;

        private void OnDisable()
        {
            hovered = false;
            bubble.localScale = Vector3.one;
        }

        private void Update()
        {
            group.alpha = button.interactable ? 1f : disabledAlpha;

            // Cada una a su ritmo, segun donde esta.
            float phase = transform.localPosition.x * 0.01f;
            bubble.anchoredPosition = Vector2.up * (Mathf.Sin((Time.unscaledTime / seconds + phase) * 2f * Mathf.PI) * height);

            float target = hovered && button.interactable ? hoverScale : 1f;
            bubble.localScale = Vector3.one * Mathf.Lerp(bubble.localScale.x, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
    }
}
