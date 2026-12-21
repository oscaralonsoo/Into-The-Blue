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

        [Tooltip("Metros que se sigue pudiendo tocar despues del punto objetivo, para que no se escape justo de las manos.")]
        [SerializeField, Min(0.1f)] private float passDistance = 0.4f;

        [Tooltip("Metros que se aparta como mucho de su punto dentro de la zona (x = a los lados, y = en altura). " +
                 "Conserva su forma de nadar, pero siempre al alcance del paciente.")]
        [SerializeField] private Vector2 zoneDetour = new Vector2(0.18f, 0.1f);

        [Tooltip("Marcado: nada siempre igual (sin variacion al azar) y no cambia su trayectoria al final: " +
                 "ni reduce su desvio en la zona de contacto ni se aparta al pasar junto al paciente (escena de placeholders).")]
        [SerializeField] private bool regularPath;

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

        /// <summary>Metros despues del punto objetivo en los que todavia se puede tocar.</summary>
        public float PassDistance => passDistance;

        /// <summary>Tamano final de esta instancia. Al aparecer el dibujo empieza mas pequeno (SpawnEffect).</summary>
        public float FullScale => initialized ? fullScale.x : transform.lossyScale.x;

        /// <summary>0 = todavia no se ve, 1 = a su tamano. No cambia el radio de contacto.</summary>
        public float AppearScale { get; set; } = 1f;

        /// <summary>Cercania de la mano (o la cabeza): 0 = lejos, 1 = la toca. Lo pone el TouchDetector en cada frame.</summary>
        public float Nearness { get; set; }

        /// <summary>Hay una medusa cerca: dentro de la zona va recto, para no acercar la mano a ella.</summary>
        public bool Calm { get; set; }

        /// <summary>
        /// Metros hacia su derecha que se va apartando desde el punto objetivo hasta la altura del paciente,
        /// para pasarle por el lado y no por la cara. Lo pone el spawner.
        /// </summary>
        public float SideStep { get; set; }

        /// <summary>Metros desde el punto objetivo hasta el paciente. Lo pone el spawner.</summary>
        public float PatientDistance { get; set; } = 0.5f;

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

        /// <summary>Acaba de salir, ya colocado en su sitio.</summary>
        public event Action<TargetObject> OnSpawned;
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
        private Vector2 zoneWeight;
        private float calmWeight;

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
            seed = regularPath ? 0f : sharedSeed ?? UnityEngine.Random.value;
            basePosition = start;
            traveled = 0f;
            elapsed = 0f;
            timeInZone = 0f;
            fadeTimer = 0f;
            State = ObjectState.Approaching;
            initialized = true;

            transform.SetPositionAndRotation(start, Quaternion.LookRotation(direction));

            zoneWeight = ZoneWeight();
            calmWeight = Calm ? 0f : 1f;
            OnSpawned?.Invoke(this);
        }

        /// <summary>
        /// Desvio del trayecto en metros: x = lateral, y = vertical.
        /// Al entrar en la zona el objeto lo reduce solo hasta 'zoneDetour', asi que cualquier subclase
        /// sigue nadando a su manera delante del paciente sin salirse de su alcance.
        /// </summary>
        /// <param name="progress">0 al salir, 1 al llegar al punto objetivo.</param>
        /// <param name="time">Segundos desde que salio.</param>
        protected abstract Vector2 GetOffset(float progress, float time);

        /// <summary>
        /// Cambios de ritmo: 1 = velocidad normal. Debe dar 1 de media, para que tarde lo mismo en llegar.
        /// Dentro de la zona de contacto el cambio es la mitad.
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
            calmWeight = Mathf.MoveTowards(calmWeight, Calm ? 0f : 1f, dt);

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
                    if (traveled > approachDistance + passDistance)
                    {
                        State = ObjectState.Missed;
                        OnMissed?.Invoke(this);
                    }
                    break;

                case ObjectState.Missed:
                    // Sin aviso negativo: sigue nadando y se desvanece (encoge) suavemente.
                    Advance(dt);
                    fadeTimer += dt;
                    float t = Mathf.Clamp01(fadeTimer / missFadeSeconds);
                    AppearScale = 1f - t * t * (3f - 2f * t);
                    if (t >= 1f) Destroy(gameObject);
                    break;
            }

            transform.localScale = fullScale * AppearScale;
            ApplyPosition();
        }

        private void Advance(float dt)
        {
            const float zoneRhythm = 0.5f;
            float rhythm = Mathf.Lerp(zoneRhythm, 1f, DetourWeight()) * Mathf.SmoothStep(0f, 1f, traveled);
            float step = speed * dt * Mathf.Max(0f, Mathf.Lerp(1f, GetSpeedFactor(elapsed), rhythm));

            basePosition += direction * step;
            traveled += step;
        }

        private void ApplyPosition()
        {
            float progress = Mathf.Clamp01(traveled / approachDistance);
            float weight = DetourWeight();
            float start = Mathf.SmoothStep(0f, 1f, traveled / StartDistance);
            Vector2 offset = GetOffset(progress, elapsed) * (movement * start);
            offset = Vector2.Scale(offset, Vector2.Lerp(zoneWeight * calmWeight, Vector2.one, weight));
            if (!regularPath) offset.x += SideStep * Mathf.SmoothStep(0f, 1f, (traveled - approachDistance) / PatientDistance);
            Vector3 position = basePosition + right * offset.x + Vector3.up * offset.y;

            if (State == ObjectState.Approaching)
            {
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
        /// Cuanto hay que reducir el desvio de esta especie para que en la zona no pase de 'zoneDetour'.
        /// Los que se mueven poco lo conservan entero.
        /// </summary>
        private Vector2 ZoneWeight()
        {
            Vector2 widest = Vector2.zero;
            for (int i = 0; i < 100; i++)
            {
                Vector2 offset = GetOffset(1f, i * 0.1f) * movement;
                widest = Vector2.Max(widest, new Vector2(Mathf.Abs(offset.x), Mathf.Abs(offset.y)));
            }
            return new Vector2(Mathf.Min(1f, zoneDetour.x / Mathf.Max(0.001f, widest.x)),
                Mathf.Min(1f, zoneDetour.y / Mathf.Max(0.001f, widest.y)));
        }

        // Al salir empieza recto y se va abriendo en este primer metro.
        private const float StartDistance = 1f;

        /// <summary>
        /// 1 = desvio completo, 0 = el reducido de la zona de contacto. Cambia poco a poco antes de entrar en ella.
        /// </summary>
        private float DetourWeight()
        {
            const float convergeStart = 0.6f;
            if (regularPath) return 1f;

            float entryDistance = Mathf.Max(0.1f, approachDistance - zoneHalfDepth);
            float q = traveled / entryDistance;

            if (q >= 1f) return 0f;
            if (q <= convergeStart) return 1f;

            float t = (q - convergeStart) / (1f - convergeStart);
            return 1f - t * t * (3f - 2f * t);   // smoothstep
        }
    }
}