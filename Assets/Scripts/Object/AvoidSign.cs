using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Senal de aviso que flota sobre lo que hay que evitar (medusa y tiburon). Es la misma en los dos:
    /// el paciente la aprende una vez. Siempre mira al paciente y se lee igual de lejos que de cerca.
    /// </summary>
    public class AvoidSign : MonoBehaviour
    {
        [Tooltip("Tamano segun la distancia: metros de senal por cada metro hasta el paciente.")]
        [SerializeField, Min(0.01f)] private float sizePerMeter = 0.11f;
        [SerializeField, Min(0.01f)] private float minSize = 0.1f;
        [SerializeField, Min(0.01f)] private float maxSize = 0.6f;
        [Tooltip("Desaparece poco a poco entre estas dos distancias, para no taparle la vista al pasar. 0 = nunca.")]
        [SerializeField] private Vector2 hideDistance = Vector2.zero;

        [Header("Latido suave")]
        [SerializeField, Min(0.1f)] private float beatSeconds = 1.6f;
        [SerializeField, Range(0f, 0.3f)] private float beatSize = 0.06f;

        /// <summary>0 = normal, 1 = algo mas grande, para cuando la mano se acerca.</summary>
        public float Emphasis { get; set; }

        /// <summary>false = se encoge hasta desaparecer: ya no hay nada que evitar.</summary>
        public bool Visible { get; set; } = true;

        private Transform viewer;
        private Vector3 anchor;
        private float emphasis;
        private float shown;

        private void Awake()
        {
            anchor = transform.localPosition;
            viewer = Camera.main.transform;
            transform.localScale = Vector3.zero;
        }

        private void LateUpdate()
        {
            Vector3 place = transform.parent.TransformPoint(anchor);
            float distance = Vector3.Distance(place, viewer.position);

            emphasis = Mathf.Lerp(emphasis, Emphasis, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float size = Mathf.Clamp(distance * sizePerMeter, minSize, maxSize) * (1f + emphasis * 0.35f);
            size *= 1f + Mathf.Sin(Time.time / beatSeconds * 2f * Mathf.PI) * beatSize;

            shown = Mathf.MoveTowards(shown, Visible ? 1f : 0f, Time.deltaTime / 0.4f);
            size *= shown;
            if (hideDistance.y > 0f) size *= Mathf.InverseLerp(hideDistance.x, hideDistance.y, distance);

            // La base de la senal se queda en el sitio: si crece, crece hacia arriba y no tapa al animal.
            transform.localScale = Vector3.one * size;
            transform.position = place + Vector3.up * (size * 0.5f * transform.parent.lossyScale.y);

            Vector3 away = transform.position - viewer.position;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away);
        }
    }
}
