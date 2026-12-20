using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Al aparecer, asigna un material al azar de la lista para que no todos los peces
    /// de una especie se vean iguales (p. ej. M_ClownFish, M_ClownFish_Black, M_ClownFish_Percula).
    /// Usa sharedMaterial para no crear copias del material y mantener el batching en Quest.
    /// </summary>
    public class RandomMaterialVariant : MonoBehaviour
    {
        [Tooltip("Renderer del pez. Vacio = se busca en los hijos.")]
        [SerializeField] private Renderer targetRenderer;

        [Tooltip("Variantes posibles. Se elige una al azar cada vez que el objeto se activa.")]
        [SerializeField] private Material[] variants;

        private void Awake()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponentInChildren<Renderer>();
        }

        private void OnEnable()
        {
            if (targetRenderer == null || variants == null || variants.Length == 0)
                return;

            Material chosen = variants[Random.Range(0, variants.Length)];
            if (chosen != null)
                targetRenderer.sharedMaterial = chosen;
        }
    }
}
