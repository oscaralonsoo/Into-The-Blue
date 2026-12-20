using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Todo lo que pasa al tocar un pez o una burbuja. Como las manos no vibran, el contacto se confirma con la vista y el oido:
    ///  - Antes: se ilumina poco a poco cuando la mano (o la cabeza) esta cerca.
    ///  - Al tocar: se hincha, se ilumina, suelta destellos de su color y suena una nota (SessionAudio).
    ///  - Despues: el pez da una vuelta contento y se va; la burbuja estalla.
    /// </summary>
    [RequireComponent(typeof(TargetObject))]
    public class TouchFeedback : MonoBehaviour
    {
        [Tooltip("Vacio = todas las mallas de los hijos (la estela no).")]
        [SerializeField] private Renderer[] renderers;

        [Header("Al acercar la mano")]
        [SerializeField, Range(0f, 1f)] private float nearGlow = 0.35f;

        [Header("Al tocar")]
        [SerializeField] private Color flashColor = new Color(1f, 1f, 0.6f);
        [SerializeField, Range(0f, 2f)] private float glowStrength = 0.7f;
        [SerializeField, Min(1f)] private float popScale = 1.4f;
        [SerializeField, Min(0.05f)] private float popSeconds = 0.16f;

        [Header("Al irse")]
        [Tooltip("La burbuja estalla en vez de irse nadando.")]
        [SerializeField] private bool bursts;
        [Tooltip("Tiene que caber en 'touchedDestroyDelay' del objeto, junto con 'popSeconds'.")]
        [SerializeField, Min(0.05f)] private float leaveSeconds = 0.65f;
        [SerializeField, Min(0f)] private float rise = 0.35f;
        [SerializeField] private float turns = 1f;

        [Header("Destellos")]
        [SerializeField] private ParticleSystem burstPrefab;
        [SerializeField] private Color sparkleColor = Color.white;
        [Tooltip("Metros que se separan de la cara.")]
        [SerializeField, Min(0f)] private float burstAway = 0.1f;

        private static readonly int GlowColor = Shader.PropertyToID("_GlowColor");
        private static readonly int Fade = Shader.PropertyToID("_Fade");

        private TargetObject target;
        private MaterialPropertyBlock block;
        private float intensity;
        private float near;
        private float age = -1f;
        private Vector3 startScale;
        private Vector3 startPosition;
        private Quaternion startRotation;

        private void Awake()
        {
            target = GetComponent<TargetObject>();
            block = new MaterialPropertyBlock();
            if (renderers == null || renderers.Length == 0)
                renderers = GetComponentsInChildren<MeshRenderer>();

            target.OnBecameTouchable += ReadIntensity;
            target.OnTouched += HandleTouched;
        }

        private void OnDestroy()
        {
            if (target == null) return;
            target.OnBecameTouchable -= ReadIntensity;
            target.OnTouched -= HandleTouched;
        }

        private void ReadIntensity(TargetObject obj)
        {
            var manager = FindFirstObjectByType<SessionManager>();
            GameConfig.FeedbackSettings settings = manager != null && manager.Config != null
                ? manager.Config.feedback
                : new GameConfig.FeedbackSettings();
            intensity = settings.visual ? settings.visualIntensity : 0f;
        }

        private void HandleTouched(TargetObject obj)
        {
            ReadIntensity(obj);
            age = 0f;
            startScale = transform.localScale;
            startPosition = transform.position;
            startRotation = transform.rotation;

            var audio = FindFirstObjectByType<SessionAudio>();
            if (audio != null) audio.PlayTouch(target);

            if (intensity > 0f && burstPrefab != null) Burst();
        }

        private void Burst()
        {
            Vector3 position = startPosition;
            if (Camera.main != null)
                position += (position - Camera.main.transform.position).normalized * burstAway;

            // Suelto: sigue aunque el pez ya se haya ido. El prefab se borra solo al terminar.
            ParticleSystem burst = Instantiate(burstPrefab, position, Quaternion.identity);
            // En un banco llegan seis seguidos: destellos mas pequenos.
            burst.transform.localScale = Vector3.one * (target.InSchool ? 0.6f : 1f);

            foreach (ParticleSystem part in burst.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = part.main;
                Color color = sparkleColor;
                color.a = intensity;
                // Las burbujas se quedan de su color.
                if (part.name != "Bubbles") main.startColor = color;

                ParticleSystem.EmissionModule emission = part.emission;
                emission.rateOverTimeMultiplier *= intensity;
                for (int i = 0; i < emission.burstCount; i++)
                {
                    ParticleSystem.Burst wave = emission.GetBurst(i);
                    wave.count = Mathf.Max(1f, wave.count.constant * intensity);
                    emission.SetBurst(i, wave);
                }
            }
        }

        // Despues del Update del TouchDetector, que es quien dice lo cerca que esta la mano.
        private void LateUpdate()
        {
            if (age >= 0f)
            {
                Leave();
                return;
            }

            if (target.State != ObjectState.Touchable && near <= 0f) return;

            near = Mathf.MoveTowards(near, target.Nearness, Time.deltaTime * 5f);
            target.Nearness = 0f;
            Glow(near * nearGlow);
        }

        private void Leave()
        {
            age += Time.deltaTime;

            // Sin efectos visuales solo encoge, rapido y sin brillo.
            if (intensity <= 0f)
            {
                transform.localScale = startScale * Mathf.Clamp01(1f - age / 0.25f);
                return;
            }

            float pop = Mathf.Clamp01(age / popSeconds);
            float gone = Mathf.Clamp01((age - popSeconds) / (bursts ? 0.1f : leaveSeconds));
            float swell = 1f + (popScale - 1f) * intensity * Mathf.Sin(pop * Mathf.PI * 0.5f);

            if (bursts)
            {
                // La membrana se abre y desaparece; quedan las gotas.
                transform.localScale = startScale * (swell + gone * 0.5f);
            }
            else
            {
                // Se aplasta un instante, como al darle una palmada suave, y se recupera.
                float squash = 0.22f * intensity * Mathf.Sin(pop * Mathf.PI);
                float size = swell * (1f - gone * gone * gone);
                transform.localScale = Vector3.Scale(startScale, new Vector3(1f + squash, 1f + squash, 1f - squash)) * size;

                float eased = Mathf.SmoothStep(0f, 1f, gone);
                transform.position = startPosition + Vector3.up * (rise * eased);
                transform.rotation = Quaternion.AngleAxis(360f * turns * eased, Vector3.up) * startRotation;
            }

            float strength = target.InSchool ? 0.5f : 1f;
            Glow(Mathf.Max(near * nearGlow, pop * strength * glowStrength) * (1f - gone * 0.6f), bursts ? 1f - gone : 1f);
        }

        private void Glow(float amount, float visible = 1f)
        {
            amount *= intensity;
            foreach (Renderer part in renderers)
            {
                if (part == null) continue;
                if (amount <= 0.001f && visible >= 1f)
                {
                    part.SetPropertyBlock(null);
                    continue;
                }

                part.GetPropertyBlock(block);
                block.SetColor(GlowColor, flashColor * amount);
                block.SetFloat(Fade, visible);
                part.SetPropertyBlock(block);
            }
        }
    }
}
