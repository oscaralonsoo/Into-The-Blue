using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Burbuja (modo A): se toca con la cabeza y estalla. Se ve ya a la altura exacta que hay que alcanzar, sin ningun
    /// aviso adicional: se balancea hacia los lados, pero la altura casi no cambia y en la zona de contacto es la exacta.
    /// Tambien llegan en fila, cada vez mas abajo (ObjectSpawner.SendSchool).
    /// </summary>
    public class Bubble : TargetObject
    {
        [Header("Flotar")]
        [SerializeField, Min(0f)] private float sway = 0.14f;
        [SerializeField, Min(0f)] private float bob = 0.02f;
        [SerializeField, Min(0.5f)] private float swaySeconds = 4.5f;

        protected override Vector2 GetOffset(float progress, float time)
        {
            float phase = (time / swaySeconds + Seed) * 2f * Mathf.PI;
            return new Vector2(Mathf.Sin(phase) * sway, Mathf.Sin(phase * 1.7f) * bob);
        }
    }
}
