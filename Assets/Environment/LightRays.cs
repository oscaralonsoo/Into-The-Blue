using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace IntoTheBlue
{
    public class LightRays : MonoBehaviour
    {
        private static readonly int SurfaceYId = Shader.PropertyToID("_SurfaceY");

        [Header("Rayos")]
        [SerializeField] private Material rayMaterial;
        [SerializeField, Range(1, 30)] private int count = 16;
        [SerializeField] private Vector2 distanceRange = new Vector2(8f, 14f);
        [SerializeField] private Vector2 widthRange = new Vector2(0.6f, 1.8f);
        [SerializeField, Range(30f, 360f)] private float arc = 360f;
        [SerializeField, Range(-30f, 30f)] private float tilt = 15f;

        [Header("Superficie y fondo")]
        [Tooltip("Plano de agua. Si se asigna, los rayos nacen exactamente a su altura.")]
        [SerializeField] private Transform waterSurface;
        [Tooltip("Altura local de la superficie. Solo se usa si no hay 'waterSurface'.")]
        [SerializeField] private float surfaceHeight = 8.5f;
        [Tooltip("Metros que baja el rayo desde la superficie. Ponlo igual o mayor que la profundidad hasta el fondo.")]
        [FormerlySerializedAs("height")]
        [SerializeField, Min(1f)] private float depth = 9f;
        [Tooltip("Cuanto sobresale el quad por encima del agua (queda oculto por la superficie).")]
        [SerializeField, Min(0f)] private float overshoot = 1f;

        private Material runtimeMaterial;

        private void Start()
        {
            if (rayMaterial == null)
            {
                UnityEngine.Debug.LogError("[LightRays] Falta asignar 'rayMaterial'.");
                return;
            }

            // Altura de la superficie en mundo y en local.
            float surfaceWorldY = waterSurface != null
                ? waterSurface.position.y
                : transform.TransformPoint(0f, surfaceHeight, 0f).y;
            float surfaceLocalY = waterSurface != null
                ? transform.InverseTransformPoint(new Vector3(transform.position.x, surfaceWorldY, transform.position.z)).y
                : surfaceHeight;

            // Instancia propia del material (no modifica el asset) para pasarle la altura del agua.
            runtimeMaterial = new Material(rayMaterial);
            if (runtimeMaterial.HasProperty(SurfaceYId))
            {
                runtimeMaterial.SetFloat(SurfaceYId, surfaceWorldY);
            }

            // Eje del haz (inclinado por 'tilt'). Para que el rayo baje 'depth' metros en vertical,
            // el eje debe medir depth / cos(tilt).
            Vector3 sunAxis = Quaternion.Euler(0f, 0f, tilt) * Vector3.up;
            float cosTilt = sunAxis.y;
            float axisLength = (depth + overshoot) / cosTilt;
            // Centro del tramo que va de (superficie + overshoot) a (superficie - depth), sobre el eje.
            float centerOffset = (overshoot - depth) * 0.5f / cosTilt;

            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float angle = Mathf.Lerp(-arc * 0.5f, arc * 0.5f, t) + Random.Range(-6f, 6f);
                float distance = Random.Range(distanceRange.x, distanceRange.y);

                var ray = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ray.name = "Ray";
                Destroy(ray.GetComponent<Collider>());

                ray.transform.SetParent(transform, false);
                Vector3 radial = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

                // Punto donde el rayo toca la superficie; el quad se centra sobre su eje a partir de ahi.
                Vector3 onSurface = radial * distance + Vector3.up * surfaceLocalY;

                ray.transform.localPosition = onSurface + sunAxis * centerOffset;
                ray.transform.localRotation =
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(radial, sunAxis), sunAxis);
                ray.transform.localScale = new Vector3(Random.Range(widthRange.x, widthRange.y), axisLength, 1f);

                var meshRenderer = ray.GetComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = runtimeMaterial;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }
    }
}