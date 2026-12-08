using System;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Lista de todos los prefabs de pez del juego.
    /// Anadir un pez nuevo = crear su prefab (con un script que herede de Fish) y arrastrarlo aqui.
    /// Crear: clic derecho en Project > Create > IntoTheBlue > Fish Catalog.
    /// </summary>
    [CreateAssetMenu(fileName = "FishCatalog", menuName = "IntoTheBlue/Fish Catalog")]
    public class FishCatalog : ScriptableObject
    {
        [SerializeField] private List<Fish> prefabs = new List<Fish>();

        /// <summary>Todos los peces (para mostrarlos en el menu del fisio).</summary>
        public IReadOnlyList<Fish> Prefabs => prefabs;

        public Fish Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            foreach (var prefab in prefabs)
            {
                if (prefab != null && string.Equals(prefab.Id, id, StringComparison.OrdinalIgnoreCase))
                    return prefab;
            }

            return null;
        }

        /// <summary>
        /// Resuelve los ids activos del JSON a prefabs reales.
        /// Lista vacia, o con ids que no existen, cae a "todos los peces con peso":
        /// la partida nunca se queda sin peces.
        /// </summary>
        public List<Fish> ResolveEnabled(IReadOnlyList<string> enabledIds)
        {
            var result = new List<Fish>();

            if (enabledIds != null)
            {
                foreach (var id in enabledIds)
                {
                    var prefab = Get(id);
                    if (prefab == null)
                    {
                        UnityEngine.Debug.LogWarning($"[FishCatalog] El pez '{id}' no existe en el catalogo. Se ignora.");
                        continue;
                    }

                    if (prefab.SpawnWeight > 0f && !result.Contains(prefab)) result.Add(prefab);
                }
            }

            if (result.Count == 0)
            {
                foreach (var prefab in prefabs)
                {
                    if (prefab != null && prefab.SpawnWeight > 0f) result.Add(prefab);
                }
            }

            return result;
        }

        /// <summary>Elige un pez al azar segun su SpawnWeight dentro de los candidatos.</summary>
        public static Fish PickWeighted(IReadOnlyList<Fish> candidates)
        {
            if (candidates == null || candidates.Count == 0) return null;

            float total = 0f;
            foreach (var fish in candidates) total += fish.SpawnWeight;
            if (total <= 0f) return candidates[0];

            float roll = UnityEngine.Random.value * total;
            foreach (var fish in candidates)
            {
                roll -= fish.SpawnWeight;
                if (roll <= 0f) return fish;
            }

            return candidates[candidates.Count - 1];
        }
    }
}