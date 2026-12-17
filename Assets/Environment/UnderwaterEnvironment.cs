using UnityEngine;
using UnityEngine.Rendering;

namespace IntoTheBlue
{
    /// <summary>
    /// Ambiente submarino: niebla, color de fondo, luz y un suelo de arena con dunas.
    /// El centro queda plano para que el paciente y los objetos no tengan desniveles.
    /// Colocar en un objeto vacio en (0,0,0), al nivel del suelo real.
    /// </summary>
    public class UnderwaterEnvironment : MonoBehaviour
    {
        [Header("Agua")]
        [SerializeField] private Color waterColor = new Color(0.04f, 0.27f, 0.36f);
        [SerializeField, Range(0.01f, 0.2f)] private float fogDensity = 0.08f;
        [SerializeField] private Color ambientColor = new Color(0.25f, 0.45f, 0.55f);

        [Header("Luz")]
        [SerializeField] private Light sun;
        [SerializeField] private Color sunColor = new Color(0.65f, 0.85f, 0.95f);

        [Header("Arena")]
        [SerializeField] private Material sandMaterial;
        [SerializeField, Min(10f)] private float size = 40f;
        [SerializeField, Range(10, 150)] private int resolution = 80;
        [SerializeField, Min(0f)] private float duneHeight = 0.5f;
        [SerializeField, Min(0.01f)] private float duneScale = 0.18f;
        [SerializeField, Min(1f)] private float flatRadius = 3f;

        private Mesh sandMesh;

        private void Start()
        {
            ApplyWater();
            BuildSand();
        }

        private void ApplyWater()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = waterColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = waterColor;
            }

            if (sun != null)
            {
                sun.color = sunColor;
                sun.transform.rotation = Quaternion.Euler(70f, 20f, 0f);
            }
        }

        private void BuildSand()
        {
            if (sandMaterial == null) return;

            int side = resolution + 1;
            var vertices = new Vector3[side * side];
            var triangles = new int[resolution * resolution * 6];

            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    float px = ((float)x / resolution - 0.5f) * size;
                    float pz = ((float)z / resolution - 0.5f) * size;

                    float distance = new Vector2(px, pz).magnitude;
                    float weight = Mathf.SmoothStep(0f, 1f, (distance - flatRadius) / 4f);
                    float noise = Mathf.PerlinNoise(px * duneScale + 37f, pz * duneScale + 11f) - 0.5f;

                    vertices[z * side + x] = new Vector3(px, noise * 2f * duneHeight * weight, pz);
                }
            }

            int t = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int i = z * side + x;
                    triangles[t++] = i;
                    triangles[t++] = i + side;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + side;
                    triangles[t++] = i + side + 1;
                }
            }

            sandMesh = new Mesh { name = "Sand", vertices = vertices, triangles = triangles };
            sandMesh.RecalculateNormals();
            sandMesh.RecalculateBounds();

            var sand = new GameObject("Sand");
            sand.transform.SetParent(transform, false);
            sand.AddComponent<MeshFilter>().sharedMesh = sandMesh;

            var meshRenderer = sand.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = sandMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (sandMesh != null) Destroy(sandMesh);
        }
    }
}
