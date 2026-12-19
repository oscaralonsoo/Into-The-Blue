using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Sardina: va casi recta hacia el jugador, con un vaiven pequeno. La mas facil.</summary>
    public class Sardine : Fish
    {
        [Header("Recorrido")]
        [SerializeField, Min(0f)] private float sway = 0.1f;
        [SerializeField, Min(0f)] private float frequency = 0.5f;

        public override string Id => "sardine";

        protected override Vector2 GetOffset(float progress, float time) =>
            new Vector2(Mathf.Sin((time * frequency + Seed) * 2f * Mathf.PI) * sway, 0f);
    }
}