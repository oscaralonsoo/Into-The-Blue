using System;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Tiburon: no se toca, se esquiva. Viene recto a la altura de la cabeza y el paciente tiene que agacharse
    /// para que pase por encima. Cuanto hay que bajar sale de la calibracion (CalibrationService.ClearanceWorldY).
    /// Lleva encima la misma senal de aviso que la medusa (AvoidSign).
    /// Si roza la cabeza, suelta unas burbujas y se aparta hacia arriba. Sin color, golpe ni sonido de error.
    /// </summary>
    public class Shark : MonoBehaviour
    {
        [Header("Medidas del modelo, desde su centro (m)")]
        [SerializeField, Min(0f)] private float noseDistance = 1.3f;
        [SerializeField, Min(0f)] private float bellyDepth = 0.26f;
        [Tooltip("Solo cuenta la parte delantera del cuerpo: cuando ha pasado, el paciente ya se puede levantar.")]
        [SerializeField] private float bodyEnd = -0.2f;
        [SerializeField, Min(0f)] private float halfWidth = 0.4f;

        [Header("Recorrido")]
        [Tooltip("Velocidad con la que corrige el rumbo hacia el paciente, en m/s.")]
        [SerializeField, Min(0f)] private float steerSpeed = 0.4f;
        [Tooltip("A esta distancia del paciente ya no corrige el rumbo.")]
        [SerializeField, Min(0f)] private float steerUntil = 2f;
        [Tooltip("Segundos antes de llegar con los que se avisa.")]
        [SerializeField, Min(0f)] private float warningSeconds = 4f;
        [Tooltip("Metros que sigue nadando detras del paciente antes de desaparecer.")]
        [SerializeField, Min(0f)] private float exitDistance = 3f;

        [Header("Si roza al paciente")]
        [Tooltip("Sin marcar, no reacciona al rozar: ni burbujas ni se aparta (escena de placeholders).")]
        [SerializeField] private bool reactWhenGrazed = true;
        [SerializeField] private ParticleSystem bubbles;
        [SerializeField, Min(0)] private int bubbleCount = 30;
        [SerializeField, Min(0f)] private float rise = 1.1f;

        public float WarningSeconds => warningSeconds;

        /// <summary>Metros que recorre el morro hasta llegar a un paciente que esta a esa distancia.</summary>
        public float TravelDistance(float spawnDistance) => spawnDistance - noseDistance;

        public event Action OnWarning;

        /// <summary>true = esquivado, false = le ha rozado.</summary>
        public event Action<bool> OnResolved;

        private Transform head;
        private float headRadius;
        private Vector3 right;
        private float speed;
        private GameConfig.FeedbackSettings feedback;
        private bool warned;
        private bool resolved;
        private bool grazed;
        private float grazeTime;
        private float cruiseY;

        /// <summary>clearanceY = altura por debajo de la que tiene que quedar la cabeza entera.</summary>
        public void Initialize(Transform head, float headRadius, Vector3 start, Vector3 direction, float clearanceY,
            float speed, GameConfig.FeedbackSettings feedback)
        {
            this.head = head;
            this.headRadius = headRadius;
            this.speed = speed;
            this.feedback = feedback;
            right = Vector3.Cross(Vector3.up, direction);

            cruiseY = clearanceY + bellyDepth;
            start.y = cruiseY;
            transform.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
        }

        private void Update()
        {
            Vector3 toHead = head.position - transform.position;
            float ahead = Vector3.Dot(toHead, transform.forward);
            float side = Vector3.Dot(toHead, right);

            if (!warned && ahead - noseDistance < speed * warningSeconds)
            {
                warned = true;
                OnWarning?.Invoke();
            }

            if (!resolved) CheckHead(ahead, side);

            if (grazed) MoveAway();
            else if (ahead > steerUntil + noseDistance)
                transform.position += right * Mathf.Clamp(side, -steerSpeed * Time.deltaTime, steerSpeed * Time.deltaTime);

            // Al rozarle se frena, para que el cuerpo no atraviese la vista del paciente mientras sube.
            float pace = grazed ? Mathf.SmoothStep(0f, 1f, (Time.time - grazeTime - 0.4f) / 0.6f) : 1f;
            transform.position += transform.forward * (speed * pace * Time.deltaTime);

            if (ahead < -exitDistance) Destroy(gameObject);
        }

        private void CheckHead(float ahead, float side)
        {
            if (ahead < bodyEnd)
            {
                Resolve(true);
                return;
            }

            bool touching = ahead < noseDistance + headRadius
                            && Mathf.Abs(side) < halfWidth + headRadius
                            && head.position.y + headRadius > transform.position.y - bellyDepth;
            if (touching) Resolve(false);
        }

        private void Resolve(bool dodged)
        {
            resolved = true;
            if (!dodged && reactWhenGrazed) Graze();
            OnResolved?.Invoke(dodged);
        }

        private void Graze()
        {
            grazed = true;
            grazeTime = Time.time;
            if (!feedback.visual) return;

            // Un poco por delante de los ojos: pegadas a la cara no se verian.
            bubbles.transform.position = head.position - transform.forward * 0.6f;
            bubbles.Emit(Mathf.RoundToInt(bubbleCount * feedback.visualIntensity));
        }

        private void MoveAway()
        {
            float t = Time.time - grazeTime;
            Vector3 position = transform.position;
            position.y = cruiseY + rise * Mathf.SmoothStep(0f, 1f, t / 0.9f);
            transform.position = position;
        }
    }
}
