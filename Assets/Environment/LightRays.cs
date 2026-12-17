using UnityEngine;
using UnityEngine.Rendering;

namespace IntoTheBlue
{
    /// <summary>
    /// Rayos de luz hechos con planos aditivos repartidos en un arco delante del paciente.
    /// Colocar en un objeto en (0,0,0) y asignar un material con IntoTheBlue/LightRays.
    /// </summary>
    public class LightRays : MonoBehaviour
    {
        [SerializeField] private Material rayMaterial;
        [SerializeField, Range(1, 12)] private int count = 7;
        [SerializeField] private Vector2 distanceRange = new Vector2(8f, 14f);
        [SerializeField] private Vector2 widthRange = new Vector2(0.6f, 1.8f);
        [SerializeField, Min(1f)] private float height = 9f;
        [SerializeField, Range(30f, 180f)] private float arc = 110f;
        [SerializeField, Range(-30f, 30f)] private float tilt = 15f;

        private void Start()
        {
            if (rayMaterial == null)
            {
                UnityEngine.Debug.LogError("[LightRays] Falta asignar 'rayMaterial'.");
                return;
            }

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (float)i / (count - 1);
                float angle = Mathf.Lerp(-arc * 0.5f, arc * 0.5f, t) + Random.Range(-6f, 6f);
                float distance = Random.Range(distanceRange.x, distanceRange.y);

                var ray = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ray.name = "Ray";
                Destroy(ray.GetComponent<Collider>());

                ray.transform.SetParent(transform, false);
                ray.transform.localPosition =
                    Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance + Vector3.up * (height * 0.45f);
                ray.transform.localRotation = Quaternion.Euler(0f, angle, tilt);
                ray.transform.localScale = new Vector3(Random.Range(widthRange.x, widthRange.y), height, 1f);

                var meshRenderer = ray.GetComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = rayMaterial;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }
        }
    }
}
