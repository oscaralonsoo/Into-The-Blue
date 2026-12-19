using System.Collections;
using UnityEngine;

namespace IntoTheBlue
{

    [RequireComponent(typeof(TargetObject))]
    public class TouchFeedback : MonoBehaviour
    {
        [Tooltip("Vacio = todas las mallas de los hijos (la estela no).")]
        [SerializeField] private Renderer[] renderers;
        [SerializeField] private Color flashColor = new Color(1f, 1f, 0.6f);
        [SerializeField, Range(0f, 2f)] private float glowStrength = 0.6f;
        [SerializeField, Min(1f)] private float popScale = 1.25f;
        [SerializeField, Min(0.05f)] private float duration = 0.2f;

        [Header("Sonido")]
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        private static readonly int GlowColor = Shader.PropertyToID("_GlowColor");

        private TargetObject target;

        private void Awake()
        {
            target = GetComponent<TargetObject>();
            if (renderers == null || renderers.Length == 0)
                renderers = GetComponentsInChildren<MeshRenderer>();

            target.OnTouched += HandleTouched;
        }

        private void OnDestroy()
        {
            if (target != null) target.OnTouched -= HandleTouched;
        }

        private void HandleTouched(TargetObject obj)
        {
            var manager = FindFirstObjectByType<SessionManager>();
            GameConfig.FeedbackSettings settings = manager != null && manager.Config != null
                ? manager.Config.feedback
                : new GameConfig.FeedbackSettings();

            if (settings.visual) StartCoroutine(Flash(settings.visualIntensity));

            if (settings.audio && clip != null)
                AudioSource.PlayClipAtPoint(clip, transform.position, volume * settings.audioIntensity);
        }

        private IEnumerator Flash(float intensity)
        {
            var materials = new Material[renderers.Length];
            var original = new Color[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                materials[i] = renderers[i].material;
                if (!materials[i].HasProperty(GlowColor)) original[i] = materials[i].color;
            }

            Vector3 startScale = transform.localScale;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                transform.localScale = startScale * Mathf.Lerp(1f, popScale, t * intensity);

                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;

                    // Los peces con textura se iluminan; los demas materiales cambian de color.
                    if (materials[i].HasProperty(GlowColor))
                        materials[i].SetColor(GlowColor, flashColor * (t * intensity * glowStrength));
                    else
                        materials[i].color = Color.Lerp(original[i], flashColor, t * intensity);
                }

                yield return null;
            }
        }
    }
}
