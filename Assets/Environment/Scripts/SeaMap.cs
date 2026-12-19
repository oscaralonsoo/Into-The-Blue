using System;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Un mapa: luz, colores del agua y decoracion. Se edita en Assets/Environment/Maps.</summary>
    [CreateAssetMenu(menuName = "Into The Blue/Sea Map", fileName = "Map")]
    public class SeaMap : ScriptableObject
    {
        [Serializable]
        public struct Look
        {
            [Header("Agua")]
            public Color water;
            [Range(0.01f, 0.2f)] public float fogDensity;
            public Color surfaceDeep;
            public Color surfaceLight;

            [Header("Luz")]
            public Color ambient;
            public Color sun;
            [Range(0f, 2f)] public float sunIntensity;
            public Color rays;
            [Range(0f, 1f)] public float raysIntensity;

            [Header("Arena")]
            public Color sand;
            public Color caustics;
            [Range(0f, 1f)] public float causticsStrength;

            public static Look Lerp(Look a, Look b, float t) => new Look
            {
                water = Color.Lerp(a.water, b.water, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                surfaceDeep = Color.Lerp(a.surfaceDeep, b.surfaceDeep, t),
                surfaceLight = Color.Lerp(a.surfaceLight, b.surfaceLight, t),
                ambient = Color.Lerp(a.ambient, b.ambient, t),
                sun = Color.Lerp(a.sun, b.sun, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                rays = Color.Lerp(a.rays, b.rays, t),
                raysIntensity = Mathf.Lerp(a.raysIntensity, b.raysIntensity, t),
                sand = Color.Lerp(a.sand, b.sand, t),
                caustics = Color.Lerp(a.caustics, b.caustics, t),
                causticsStrength = Mathf.Lerp(a.causticsStrength, b.causticsStrength, t)
            };
        }

        [Tooltip("Nombre que ve el terapeuta.")]
        [SerializeField] private string displayName;
        [Tooltip("Usa la luz y los colores con los que esta montada la escena, y no los de aqui.")]
        [SerializeField] private bool useSceneLook;
        [SerializeField] private Look look;
        [Tooltip("Prefab con la decoracion. Sus hijos directos crecen desde la arena al llegar a este mapa.")]
        [SerializeField] private GameObject decoration;

        /// <summary>Es el que se guarda en el JSON.</summary>
        public string Id => name;
        public string DisplayName => displayName;
        public bool UseSceneLook => useSceneLook;
        public Look Settings => look;
        public GameObject Decoration => decoration;
    }
}
