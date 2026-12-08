using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Sardina: va recta hacia el jugador. La mas facil.</summary>
    public class Sardine : Fish
    {
        public override string Id => "sardine";

        protected override Vector2 GetOffset(float progress, float time) => Vector2.zero;
    }
}