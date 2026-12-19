using System;
using UnityEngine;

namespace IntoTheBlue
{
    public enum ObjectState
    {
        /// <summary>Se acerca al paciente, antes de la zona de contacto.</summary>
        Approaching,

        /// <summary>Dentro de la zona de contacto: se puede tocar.</summary>
        Touchable,

        /// <summary>Tocado (estado final).</summary>
        Touched,

        /// <summary>No se toco: se desvanece suavemente, sin aviso negativo (estado final).</summary>
        Missed
    }

    /// <summary>
    /// Base de todo lo que se acerca al paciente: peces (se tocan con la mano) y burbujas (con la cabeza).
    /// Se encarga de lo comun: avanzar, estados, contacto y garantizar que llega a la zona
    /// en la altura asignada por el spawner. Quien toca (mano o cabeza) lo decide el TouchDetector.
    /// </summary>
    public abstract class TargetObject : MonoBehaviour
    {
        [Header("Movimiento")]
        [Tooltip("Multiplica la velocidad base (difficulty.objectSpeed).")]
        [SerializeField, Range(0.25f, 3f)] private float speedMultiplier = 1f;

        [Tooltip("Multiplica el tamano base (difficulty.objectScale).")]
        [SerializeField, Range(0.5f, 3f)] private float scale = 1f;

        [Tooltip("Grados que puede girarse como maximo respecto a la direccion del paciente.")]
        [SerializeField, Range(0f, 60f)] private float maxTurn = 40f;

        [Header("Zona de contacto")]
        [Tooltip("Metros, antes y despues del punto objetivo, durante los que se puede tocar.")]
        [SerializeField, Min(0.1f)] private float zoneHalfDepth = 0.4f;

        [Tooltip("Segundos que tarda en desvanecerse si no se toca.")]
        [SerializeField, Min(0.1f)] private float missFadeSeconds = 1f;

        [Tooltip("Segundos que tarda en desaparecer tras ser tocado (para dar tiempo al feedback).")]
        [SerializeField, Min(0f)] private float touchedDestroyDelay = 0.25f;

        [Header("Contacto")]
        [Tooltip("Radio de contacto en metros con escala 1. Se escala con el tamano del objeto. " +
                 "Mas grande = mas facil de tocar.")]
        [SerializeField, Min(0.01f)] private float touchRadius = 0.15f;

        // ---- Lectura publica ----
        public ObjectState State { get; private set; } = ObjectState.Approaching;

        /// <summary>Multiplicador de velocidad de esta especie. El spawner lo usa para calcular cuanto tarda en llegar.</summary>
        public float SpeedMultiplier => speedMultiplier;

        /// <summary>Radio de contacto que tendra con un tamano base dado. Sirve para el prefab, antes de instanciarlo.</summary>
        public float RadiusForBaseScale(float baseScale) => touchRadius * baseScale * scale;

        /// <summary>Escala que tendra con un tamano base dado.</summary>
        public float ScaleForBaseScale(float baseScale) => baseScale * scale;

        /// <summary>Radio de contacto actual (ya con el tamano real de esta instancia).</summary>
        public float CurrentTouchRadius => touchRadius * fullScale.x;

        /// <summary>Altura objetivo normalizada (0-1) que se le pidio al paciente. Para las metricas.</summary>
        public float TargetHeight { get; private set; }

        /// <summary>Va en un banco: se toca junto a los demas, con un solo gesto. Lo marca el spawner.</summary>
        public bool InSchool { get; set; }

        /// <summary>Punto en el que cruza la zona de contacto.</summary>
        public Vector3 TargetPoint { get; private set; }

        /// <summary>Segundos dentro de la zona hasta el contacto. -1 si no se ha tocado.</summary>
        public float ReactionTime { get; private set; } = -1f;

        public event Action<TargetObject> OnBecameTouchable;
        public event Action<TargetObject> OnTouched;
        public event Action<TargetObject> OnMissed;

        // ---- Estado interno ----
        private Vector3 basePosition;
        private Vector3 direction = Vector3.forward;
        private Vector3 right = Vector3.right;
        private Vector3 fullScale = Vector3.one;
        private float speed;
        private float movement = 1f;
        private float approachDistance;
        private float traveled;
        private float elapsed;
        private float timeInZone;
        private float fadeTimer;
        private float seed;
        private bool initialized;

        /// <summary>Valor aleatorio 0-1 fijo por objeto. Sirve para que no se muevan todos sincronizados.</summary>
        protected float Seed => seed;

        /// <summary>
        /// Lo llama el spawner justo despues de instanciar el objeto.
        /// target = punto en el que cruza la zona de contacto (su altura ya en metros).
        /// movement = cuanto se exagera el desvio del trayecto, segun la dificultad.
        /// sharedSeed = para que varios se muevan a la vez (un banco).
        /// </summary>
        public void Initialize(Vector3 start, Vector3 target, float baseSpeed, float baseScale, float targetHeight,
            float movement = 1f, float? sharedSeed = null)
        {
            Vector3 delta = target - start;
            approachDistance = Mathf.Max(0.1f, delta.magnitude);
            direction = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward;

            right = Vector3.Cross(Vector3.up, direction);
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            speed = Mathf.Max(0.01f, baseSpeed * speedMultiplier);
            fullScale = Vector3.one * (baseScale * scale);
            transform.localScale = fullScale;

            this.movement = movement;
            TargetHeight = targetHeight;
            TargetPoint = target;
            ReactionTime = -1f;
            seed = sharedSeed ?? UnityEngine.Random.value;
            basePosition = start;
            traveled = 0f;
            elapsed = 0f;
            timeInZone = 0f;
            fadeTimer = 0f;
            State = ObjectState.Approaching;
            initialized = true;

            transform.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
        }

        /// <summary>
        /// Desvio del trayecto en metros: x = lateral, y = vertical.
        /// El objeto lo anula solo antes de entrar en la zona, asi que cualquier subclase
        /// llega siempre a la altura objetivo sin que GetOffset tenga que preocuparse.
        /// </summary>
        /// <param name="progress">0 al salir, 1 al llegar al punto objetivo.</param>
        /// <param name="time">Segundos desde que salio.</param>
        protected abstract Vector2 GetOffset(float progress, float time);

        /// <summary>
        /// Cambios de ritmo: 1 = velocidad normal. Debe dar 1 de media, para que tarde lo mismo en llegar.
        /// Dentro de la zona de contacto siempre va a velocidad normal.
        /// </summary>
        protected virtual float GetSpeedFactor(float time) => 1f;

        /// <summary>Se llama cada frame mientras se acerca. progress: 0 al salir, 1 al entrar en la zona.</summary>
        protected virtual void OnApproach(float progress) { }

        /// <summary>Gancho para sonido, brillo o particulas al tocar. Vacio por defecto.</summary>
        protected virtual void OnTouchedFeedback() { }

        /// <summary>El TouchDetector llama a esto al detectar contacto. Devuelve true si cuenta como tocado.</summary>
        public bool TryTouch()
        {
            if (State != ObjectState.Touchable) return false;

            Touch();
            return true;
        }

        /// <summary>Lo da por tocado este donde este. Fuera de las misiones lo usa CalibrationGuide.</summary>
        public void Touch()
        {
            State = ObjectState.Touched;
            ReactionTime = timeInZone;
            OnTouched?.Invoke(this);
            OnTouchedFeedback();
            Destroy(gameObject, touchedDestroyDelay);
        }

        private void Update()
        {
            if (!initialized || State == ObjectState.Touched) return;

            float dt = Time.deltaTime;
            elapsed += dt;

            switch (State)
            {
                case ObjectState.Approaching:
                    Advance(dt);
                    if (traveled >= approachDistance - zoneHalfDepth)
                    {
                        State = ObjectState.Touchable;
                        OnBecameTouchable?.Invoke(this);
                    }
                    break;

                case ObjectState.Touchable:
                    Advance(dt);
                    timeInZone += dt;
                    if (traveled > approachDistance + zoneHalfDepth)
                    {
                        State = ObjectState.Missed;
                        OnMissed?.Invoke(this);
                    }
                    break;

                case ObjectState.Missed:
                    // Sin aviso negativo: se queda donde esta y se desvanece (encoge) suavemente.
                    fadeTimer += dt;
                    float t = Mathf.Clamp01(fadeTimer / missFadeSeconds);
                    transform.localScale = fullScale * (1f - t * t * (3f - 2f * t));
                    if (t >= 1f) Destroy(gameObject);
                    return;
            }

            ApplyPosition();
        }

        private void Advance(float dt)
        {
            float step = speed * dt;
            if (State == ObjectState.Approaching)
                step *= Mathf.Max(0f, Mathf.Lerp(1f, GetSpeedFactor(elapsed), DetourWeight()));

            basePosition += direction * step;
            traveled += step;
        }

        private void ApplyPosition()
        {
            Vector3 position = basePosition;

            if (State == ObjectState.Approaching)
            {
                float progress = Mathf.Clamp01(traveled / approachDistance);
                Vector2 offset = GetOffset(progress, elapsed) * (movement * DetourWeight());
                position += right * offset.x + Vector3.up * offset.y;
                OnApproach(Mathf.Clamp01(traveled / Mathf.Max(0.1f, approachDistance - zoneHalfDepth)));
            }

            Turn(position - transform.position);
            transform.position = position;
        }

        /// <summary>Gira hacia donde nada, pero sin dejar nunca de estar de cara al paciente.</summary>
        private void Turn(Vector3 movement)
        {
            if (Time.deltaTime <= 0f) return;

            Vector3 forward = movement.sqrMagnitude > 0.0000001f ? movement : direction;
            forward = Vector3.RotateTowards(direction, forward, maxTurn * Mathf.Deg2Rad, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forward),
                1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        /// <summary>
        /// 1 = desvio completo, 0 = ninguno. Se anula del todo al entrar en la zona de contacto,
        /// asi la altura objetivo (y la posicion lateral) son exactas cuando se puede tocar.
        /// </summary>
        private float DetourWeight()
        {
            const float convergeStart = 0.6f;
            const float startDistance = 1f;

            float entryDistance = Mathf.Max(0.1f, approachDistance - zoneHalfDepth);
            float q = traveled / entryDistance;

            if (q >= 1f) return 0f;
            if (q <= convergeStart) return Mathf.SmoothStep(0f, 1f, traveled / startDistance);

            float t = (q - convergeStart) / (1f - convergeStart);
            return 1f - t * t * (3f - 2f * t);   // smoothstep
        }
    }
}