using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Burbuja (modo A): se toca con la cabeza. Se ve ya a la altura exacta que hay que alcanzar,
    /// sin ningun aviso adicional, asi que va recta hacia el paciente.
    /// </summary>
    public class Bubble : TargetObject
    {
        protected override Vector2 GetOffset(float progress, float time) => Vector2.zero;
    }
}