using System;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Medusa (modos B y C): flota un rato delante del paciente y no hay que tocarla con la mano.
    /// Lleva la misma senal de aviso que el tiburon (AvoidSign) y los peces llegan siempre lejos de ella
    /// (ver ObjectSpawner). Si la mano se queda encima, la medusa se aparta con unas burbujas: sin sonido de error ni cambio de color.
    /// </summary>
    public class Jellyfish : MonoBehaviour
    {
        private enum Phase { Arriving, Hovering, Leaving }

        [Header("Lo que no hay que tocar: su cuerpo, de pie")]
        [SerializeField, Min(0.01f)] private float bodyRadius = 0.11f;
        [SerializeField, Min(0.01f)] private float bodyHalfHeight = 0.19f;
        [SerializeField] private AvoidSign sign;
        [Tooltip("La senal crece un poco cuando la mano esta a menos de esta distancia.")]
        [SerializeField, Min(0.01f)] private float nearDistance = 0.15f;
        [Tooltip("Segundos que la mano tiene que estar encima para que cuente. Rozarla de paso no cuenta.")]
        [SerializeField, Min(0f)] private float insideSeconds = 0.3f;

        [Header("Movimiento")]
        [SerializeField] private Transform body;
        [SerializeField, Min(0.1f)] private float arriveSeconds = 4f;
        [SerializeField, Min(1f)] private float hoverSeconds = 8f;
        [SerializeField, Min(0.1f)] private float leaveSeconds = 2.5f;
        [Tooltip("De donde viene: metros por encima y por delante de su sitio.")]
        [SerializeField] private Vector2 entry = new Vector2(1.4f, 1.6f);
        [SerializeField, Min(0.1f)] private float beatSeconds = 2.4f;

        [Header("Si se toca")]
        [SerializeField] private ParticleSystem bubbles;
        [SerializeField, Min(0)] private int bubbleCount = 14;

        /// <summary>Distancia desde su centro que tiene que quedar libre de peces.</summary>
        public float ZoneRadius => bodyHalfHeight;

        /// <summary>Metros entre un punto y la medusa con su senal, si flotase en 'place'.</summary>
        public float DistanceTo(Vector3 place, Vector3 point)
        {
            const float signHeight = 0.15f;
            Vector3 offset = point - place;
            offset.y -= Mathf.Clamp(offset.y, bodyRadius - bodyHalfHeight, bodyHalfHeight + signHeight - bodyRadius);
            return offset.magnitude - bodyRadius;
        }

        /// <summary>Segundos desde que sale hasta que empieza a irse.</summary>
        public float Duration => arriveSeconds + hoverSeconds;

        /// <summary>Sitio en el que flota. Los peces se reparten alrededor.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>Ha flotado todo su rato sin que la tocasen.</summary>
        public bool Stayed { get; private set; }

        /// <summary>true = evitada, false = la mano la ha tocado.</summary>
        public event Action<bool> OnResolved;

        private Phase phase;
        private float phaseTime;
        private float time;
        private float inside;
        // Cercania de la mano: 0 = lejos, 1 = la toca.
        private float closeness;
        private Vector3 entryPoint;
        private Vector3 leaveFrom;
        private Vector3 bodyScale;
        private GameConfig.FeedbackSettings feedback;

        /// <summary>outward = hacia delante del paciente: por ahi viene y se va.</summary>
        public void Initialize(Vector3 place, Vector3 outward, GameConfig.FeedbackSettings feedback)
        {
            Place = place;
            this.feedback = feedback;
            entryPoint = place + Vector3.up * entry.x + outward * entry.y;

            bodyScale = body.localScale;
            transform.position = entryPoint;
            transform.localScale = Vector3.one * 0.001f;
        }

        /// <summary>Lo llama el TouchDetector con cada mano que cuenta, en cada frame.</summary>
        public void CheckHand(Vector3 palm, float handRadius)
        {
            if (phase != Phase.Hovering) return;

            // Distancia a la linea vertical que va de la campana a las puntas de los tentaculos.
            Vector3 offset = palm - transform.position;
            float reach = Mathf.Max(0f, bodyHalfHeight - bodyRadius);
            offset.y -= Mathf.Clamp(offset.y, -reach, reach);
            float gap = offset.magnitude - bodyRadius - handRadius;
            closeness = Mathf.Max(closeness, 1f - Mathf.Clamp01(gap / nearDistance));
        }

        /// <summary>Se va antes de tiempo, por ejemplo porque llega un tiburon.</summary>
        public void Leave() => Leave(true);

        private void Leave(bool avoided)
        {
            if (phase == Phase.Leaving) return;

            phase = Phase.Leaving;
            phaseTime = 0f;
            leaveFrom = transform.position;
            sign.Visible = false;
            OnResolved?.Invoke(avoided);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            phaseTime += dt;

            switch (phase)
            {
                case Phase.Arriving:
                    float arrived = Mathf.SmoothStep(0f, 1f, phaseTime / arriveSeconds);
                    transform.position = Vector3.Lerp(entryPoint, Place, arrived);
                    transform.localScale = Vector3.one * Mathf.Clamp(phaseTime, 0.001f, 1f);
                    if (phaseTime >= arriveSeconds) Enter(Phase.Hovering);
                    break;

                case Phase.Hovering:
                    transform.position = Place + Vector3.up * (Mathf.Sin(phaseTime * 1.3f) * 0.02f);
                    if (phaseTime < hoverSeconds) break;
                    Stayed = true;
                    Leave(true);
                    break;

                case Phase.Leaving:
                    float gone = phaseTime / leaveSeconds;
                    transform.position = Vector3.Lerp(leaveFrom, entryPoint, Mathf.SmoothStep(0f, 1f, gone));
                    transform.localScale = Vector3.one * Mathf.Clamp(2f - gone * 2f, 0.001f, 1f);
                    if (gone >= 1f) Destroy(gameObject);
                    break;
            }

            Beat();
        }

        // Las manos se miran en el Update del TouchDetector: aqui ya se han mirado todas.
        private void LateUpdate()
        {
            inside = closeness >= 1f ? inside + Time.deltaTime : 0f;
            if (phase == Phase.Hovering && inside > insideSeconds)
            {
                if (feedback.visual) bubbles.Emit(Mathf.RoundToInt(bubbleCount * feedback.visualIntensity));
                Leave(false);
            }

            if (feedback.visual) sign.Emphasis = closeness * feedback.visualIntensity;
            closeness = 0f;
        }

        private void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        /// <summary>Late como una medusa: se estrecha y se alarga un poco.</summary>
        private void Beat()
        {
            float beat = Mathf.Sin(time / beatSeconds * 2f * Mathf.PI) * 0.1f;
            body.localScale = Vector3.Scale(bodyScale, new Vector3(1f + beat, 1f - beat, 1f + beat));
        }
    }
}
