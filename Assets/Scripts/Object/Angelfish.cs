using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Pez angel: se acerca dando vueltas en circulo.</summary>
    public class Angelfish : Fish
    {
        [Header("Recorrido")]
        [SerializeField, Min(0f)] private float radius = 0.22f;
        [SerializeField, Min(0f)] private float turnsPerSecond = 0.35f;

        public override string Id => "angelfish";

        protected override Vector2 GetOffset(float progress, float time)
        {
            // El punto mas bajo del circulo es su altura objetivo, para no meterse en el suelo.
            float angle = (time * turnsPerSecond + Seed) * 2f * Mathf.PI;
            return new Vector2(Mathf.Sin(angle) * radius, (1f - Mathf.Cos(angle)) * radius);
        }
    }
}
