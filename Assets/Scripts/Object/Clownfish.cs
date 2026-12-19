using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Pez payaso: va recto pero a tirones, con acelerones y pausas.</summary>
    public class Clownfish : Fish
    {
        [Header("Ritmo")]
        [Tooltip("0 = velocidad constante, 1 = llega a pararse entre acelerones.")]
        [SerializeField, Range(0f, 1f)] private float contrast = 0.9f;
        [SerializeField, Min(0f)] private float burstsPerSecond = 0.5f;

        public override string Id => "clownfish";

        protected override Vector2 GetOffset(float progress, float time) => Vector2.zero;

        protected override float GetSpeedFactor(float time) =>
            1f + contrast * Mathf.Sin((time * burstsPerSecond + Seed) * 2f * Mathf.PI);
    }
}
