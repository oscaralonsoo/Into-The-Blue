using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Estela que deja el pez, con sus colores, para ver por donde ha venido.</summary>
    [RequireComponent(typeof(TrailRenderer))]
    public class FishTrail : MonoBehaviour
    {
        [Tooltip("Color junto al pez.")]
        [SerializeField] private Color startColor = Color.white;
        [Tooltip("Color al final, donde se desvanece.")]
        [SerializeField] private Color endColor = Color.white;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.75f;

        private TargetObject target;
        private TrailRenderer trail;

        private void Awake()
        {
            trail = GetComponent<TrailRenderer>();
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
                new[]
                {
                    new GradientAlphaKey(opacity, 0f), new GradientAlphaKey(opacity * 0.7f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            trail.colorGradient = gradient;

            target = GetComponentInParent<TargetObject>();
            target.OnTouched += Release;
        }

        // La anchura de la estela no sigue sola al tamano: los pececitos de un banco la llevan mas fina.
        private void Start() => trail.widthMultiplier *= Mathf.Min(1f, target.transform.lossyScale.x);

        private void OnDestroy()
        {
            if (target != null) target.OnTouched -= Release;
        }

        /// <summary>Al tocar el pez la estela se queda en el agua y se borra sola, en vez de desaparecer de golpe.</summary>
        private void Release(TargetObject obj)
        {
            transform.SetParent(null, true);
            Destroy(gameObject, trail.time);
        }
    }
}
