using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Como aparece un pez o una burbuja: sale creciendo de un remolino de burbujas, con un brillo que se apaga,
    /// en vez de aparecer de golpe. Solo cambia el dibujo: el recorrido y el radio de contacto son los de siempre.
    /// </summary>
    [RequireComponent(typeof(TargetObject))]
    public class SpawnEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem bubblesPrefab;
        [SerializeField, Min(0)] private int bubbleCount = 26;
        [SerializeField, Min(0.1f)] private float growSeconds = 0.9f;
        [Tooltip("Cuanto se pasa de su tamano antes de quedarse en el suyo.")]
        [SerializeField, Range(0f, 3f)] private float overshoot = 1.4f;
        [SerializeField] private Color glowColor = new Color(0.55f, 0.95f, 1f);
        [SerializeField, Range(0f, 2f)] private float glowStrength = 0.9f;

        private static readonly int GlowColor = Shader.PropertyToID("_GlowColor");

        private TargetObject target;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float intensity;
        private float age;
        private bool playing;

        private void Awake()
        {
            target = GetComponent<TargetObject>();
            target.OnSpawned += Play;
        }

        private void OnDestroy()
        {
            if (target != null) target.OnSpawned -= Play;
        }

        private void Play(TargetObject obj)
        {
            var manager = FindFirstObjectByType<SessionManager>();
            GameConfig.FeedbackSettings feedback = manager != null && manager.Config != null
                ? manager.Config.feedback
                : new GameConfig.FeedbackSettings();
            intensity = feedback.visual ? feedback.visualIntensity : 0f;

            renderers = GetComponentsInChildren<MeshRenderer>();
            block = new MaterialPropertyBlock();
            age = 0f;
            playing = true;
            target.AppearScale = 0f;
            transform.localScale = Vector3.zero;

            int count = Mathf.RoundToInt(bubbleCount * intensity * Mathf.Min(1f, target.FullScale));
            if (bubblesPrefab == null || count == 0) return;

            // Suelto: las burbujas se quedan donde ha salido el pez y suben. El prefab se borra solo al terminar.
            ParticleSystem bubbles = Instantiate(bubblesPrefab, transform.position, Quaternion.identity);
            bubbles.transform.localScale = Vector3.one * Mathf.Max(0.5f, target.FullScale);
            bubbles.Emit(count);
        }

        private void Update()
        {
            if (!playing) return;

            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / growSeconds);

            // Crece rapido, se pasa un poco y se asienta.
            float s = t - 1f;
            target.AppearScale = 1f + (overshoot + 1f) * s * s * s + overshoot * s * s;
            playing = t < 1f;

            foreach (Renderer part in renderers)
            {
                if (part == null || !part.sharedMaterial.HasProperty(GlowColor)) continue;
                block.SetColor(GlowColor, glowColor * ((1f - t) * (1f - t) * glowStrength * intensity));
                part.SetPropertyBlock(playing ? block : null);
            }
        }
    }
}
