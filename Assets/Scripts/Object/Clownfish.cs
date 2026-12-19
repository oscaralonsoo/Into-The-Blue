using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Pez payaso: va a tirones, con acelerones y pausas, y en cada aceleron cambia de lado.</summary>
    public class Clownfish : Fish
    {
        [Header("Ritmo")]
        [Tooltip("0 = velocidad constante, 1 = llega a pararse entre acelerones.")]
        [SerializeField, Range(0f, 1f)] private float contrast = 0.9f;
        [SerializeField, Min(0f)] private float burstsPerSecond = 0.5f;

        [Header("Recorrido")]
        [Tooltip("Metros que se aparta hacia cada lado.")]
        [SerializeField, Min(0f)] private float dart = 0.2f;

        public override string Id => "clownfish";

        protected override Vector2 GetOffset(float progress, float time)
        {
            // Media vuelta por aceleron: cruza mientras corre y se queda a un lado mientras frena.
            float side = Mathf.Sin((time * burstsPerSecond + Seed - 0.25f) * Mathf.PI);
            return new Vector2(Mathf.Clamp(side * 1.5f, -1f, 1f) * dart, 0f);
        }

        protected override float GetSpeedFactor(float time) =>
            1f + contrast * Mathf.Sin((time * burstsPerSecond + Seed) * 2f * Mathf.PI);
    }
}
