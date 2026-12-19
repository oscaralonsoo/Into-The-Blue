using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Base de todas las especies de pez (modos B y C: se tocan con la mano).
    /// Para crear una especie nueva: heredar de Fish, devolver su Id y sobrescribir GetOffset
    /// (ver Sardine, Eel, Pufferfish, Angelfish y Clownfish). Despues crear el prefab y anadirlo al FishCatalog.
    /// </summary>
    public abstract class Fish : TargetObject
    {
        /// <summary>Identificador de la especie. Es el que se escribe en enabledFishTypes del JSON.</summary>
        public abstract string Id { get; }

        [Header("Datos del pez")]
        [Tooltip("Nombre que se puede mostrar en el menu del terapeuta. Vacio = se usa el Id.")]
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;

        [Tooltip("Probabilidad relativa de aparecer entre las especies activas. 0 = nunca.")]
        [SerializeField, Min(0f)] private float spawnWeight = 1f;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? Id : displayName;
        public Sprite Icon => icon;
        public float SpawnWeight => spawnWeight;
    }
}