using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Pez globo: se acerca subiendo y bajando despacio, y se va hinchando.</summary>
    public class Pufferfish : Fish
    {
        [Header("Recorrido")]
        [Tooltip("Metros que sube por encima de su altura. Nunca baja de ella, para no meterse en el suelo.")]
        [SerializeField, Min(0f)] private float height = 0.4f;
        [SerializeField, Min(0f)] private float frequency = 0.3f;

        [Header("Hincharse")]
        [SerializeField] private Transform body;
        [SerializeField, Range(0.3f, 1f)] private float deflatedSize = 0.6f;

        public override string Id => "pufferfish";

        protected override Vector2 GetOffset(float progress, float time) =>
            new Vector2(0f, Mathf.Sin((time * frequency + Seed) * 2f * Mathf.PI) * height * 0.5f + height * 0.5f);

        /// <summary>Solo cambia el dibujo: el radio de contacto es siempre el mismo.</summary>
        protected override void OnApproach(float progress) =>
            body.localScale = Vector3.one * Mathf.SmoothStep(deflatedSize, 1f, (progress - 0.4f) / 0.5f);
    }
}
