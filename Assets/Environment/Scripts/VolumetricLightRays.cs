using UnityEngine;
using UnityEngine.Rendering;

namespace IntoTheBlue
{

    public class VolumetricLightRays : MonoBehaviour
    {
        private static readonly int SurfaceYId = Shader.PropertyToID("_SurfaceY");
        private static readonly int LightDirId = Shader.PropertyToID("_LightDir");

        [Tooltip("Material con el shader IntoTheBlue/VolumetricLightRays.")]
        [SerializeField] private Material rayMaterial;
        [Tooltip("Plano de agua. Si se asigna, los rayos usan su altura (y la siguen si se mueve).")]
        [SerializeField] private Transform waterSurface;
        [Tooltip("Altura en mundo de la superficie. Solo se usa si no hay 'waterSurface'.")]
        [SerializeField] private float surfaceHeight = 8.5f;
        [Tooltip("Inclinacion de los rayos respecto a la vertical.")]
        [SerializeField, Range(-30f, 30f)] private float tilt = 15f;

        private Material runtimeMaterial;
        private Mesh mesh;

        private void Start()
        {
            if (rayMaterial == null)
            {
                UnityEngine.Debug.LogError("[VolumetricLightRays] Falta asignar 'rayMaterial'.");
                enabled = false;
                return;
            }

            runtimeMaterial = new Material(rayMaterial);

            mesh = new Mesh { name = "LightRaysFullscreenQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);

            var go = new GameObject("VolumetricLightRays_Quad");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = runtimeMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            ApplyParameters();
        }

        private void LateUpdate()
        {
            if (runtimeMaterial != null) ApplyParameters();
        }

        private void ApplyParameters()
        {
            float surfaceY = waterSurface != null ? waterSurface.position.y : surfaceHeight;
            runtimeMaterial.SetFloat(SurfaceYId, surfaceY);

            Vector3 lightUp = transform.rotation * (Quaternion.Euler(0f, 0f, tilt) * Vector3.up);
            runtimeMaterial.SetVector(LightDirId, -lightUp);
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (mesh != null) Destroy(mesh);
        }
    }
}
