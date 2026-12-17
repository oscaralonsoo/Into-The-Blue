using UnityEngine;
using UnityEngine.Rendering;

namespace IntoTheBlue
{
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

        [Header("Particulas en suspension")]
        [Tooltip("Material URP/Particles/Unlit con Surface Type = Transparent")]
        [SerializeField] private Material particleMaterial;
        [SerializeField, Range(0, 1500)] private int particleCount = 600;

        private Material particleInstance;
        private Texture2D particleTexture;
        private Texture2D causticTexture;

        private void Start()
        {
            ApplyWater();
            BuildCaustics();
            BuildParticles();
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

#if UNITY_EDITOR
        // Clic derecho en el componente > Crear arena en la escena.
        [ContextMenu("Crear arena en la escena")]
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

            var sandMesh = new Mesh { name = "Sand", vertices = vertices, triangles = triangles };
            sandMesh.RecalculateNormals();
            sandMesh.RecalculateBounds();

            string path = UnityEditor.AssetDatabase.GenerateUniqueAssetPath("Assets/SandMesh.asset");
            UnityEditor.AssetDatabase.CreateAsset(sandMesh, path);
            UnityEditor.AssetDatabase.SaveAssets();

            var sand = new GameObject("Sand");
            UnityEditor.Undo.RegisterCreatedObjectUndo(sand, "Crear arena");
            sand.transform.SetParent(transform, false);
            sand.AddComponent<MeshFilter>().sharedMesh = sandMesh;

            var meshRenderer = sand.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = sandMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }
#endif

        private void BuildCaustics()
        {
            const int res = 256;
            const int cells = 6;

            var random = new System.Random(7);
            var points = new Vector2[cells * cells];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());

            var pixels = new Color32[res * res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = (float)x / res;
                    float v = (float)y / res;
                    var p = new Vector2(u * cells + 0.2f * Mathf.Sin(v * Mathf.PI * 4f),
                                        v * cells + 0.2f * Mathf.Sin(u * Mathf.PI * 6f));
                    int cx = Mathf.FloorToInt(p.x);
                    int cy = Mathf.FloorToInt(p.y);

                    float nearest = 10f;
                    for (int j = -1; j <= 1; j++)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            int wx = (cx + i + cells) % cells;
                            int wy = (cy + j + cells) % cells;
                            Vector2 point = new Vector2(cx + i, cy + j) + points[wy * cells + wx];
                            nearest = Mathf.Min(nearest, Vector2.Distance(p, point));
                        }
                    }

                    byte value = (byte)(Mathf.Pow(Mathf.Clamp01(nearest / 0.85f), 4f) * 255f);
                    pixels[y * res + x] = new Color32(value, value, value, 255);
                }
            }

            causticTexture = new Texture2D(res, res, TextureFormat.RGBA32, true, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            causticTexture.SetPixels32(pixels);
            causticTexture.Apply();

            Shader.SetGlobalTexture("_CausticTex", causticTexture);
            Shader.SetGlobalFloat("_CausticReady", 1f);
        }

        private void BuildParticles()
        {
            if (particleMaterial == null || particleCount == 0) return;

            const int res = 32;
            particleTexture = new Texture2D(res, res, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float d = new Vector2(x + 0.5f - res / 2f, y + 0.5f - res / 2f).magnitude / (res / 2f);
                    particleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d)));
                }
            }
            particleTexture.Apply();
            particleInstance = new Material(particleMaterial);
            particleInstance.SetTexture("_BaseMap", particleTexture);

            var go = new GameObject("SuspendedSand");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.3f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 12f;
            main.startLifetime = 12f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.018f);
            main.startColor = new Color(0.8f, 0.85f, 0.75f, 0.6f);
            main.maxParticles = particleCount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = particleCount / 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(10f, 2.4f, 10f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.1f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                        new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;

            var particleRenderer = go.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleInstance;
            particleRenderer.alignment = ParticleSystemRenderSpace.Facing;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
        }

        private void OnDestroy()
        {
            if (particleInstance != null) Destroy(particleInstance);
            if (particleTexture != null) Destroy(particleTexture);
            if (causticTexture != null) Destroy(causticTexture);
            Shader.SetGlobalFloat("_CausticReady", 0f);
        }
    }
}