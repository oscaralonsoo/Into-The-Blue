using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>Dibujo animado: va alternando sus imagenes.</summary>
    [RequireComponent(typeof(Image))]
    public class PictureLoop : MonoBehaviour
    {
        [SerializeField] private Sprite[] pictures;
        [SerializeField, Min(0.2f)] private float frameSeconds = 1.1f;

        private Image image;

        private void Awake() => image = GetComponent<Image>();

        private void Update() => image.sprite = pictures[(int)(Time.unscaledTime / frameSeconds) % pictures.Length];
    }
}
