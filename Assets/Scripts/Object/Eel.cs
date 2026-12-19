using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Anguila: se acerca serpenteando de lado a lado.</summary>
    public class Eel : Fish
    {
        [Header("Recorrido")]
        [SerializeField, Min(0f)] private float width = 0.35f;
        [SerializeField, Min(0f)] private float frequency = 0.35f;

        public override string Id => "eel";

        protected override Vector2 GetOffset(float progress, float time) =>
            new Vector2(Mathf.Sin((time * frequency + Seed) * 2f * Mathf.PI) * width, 0f);
    }
}
