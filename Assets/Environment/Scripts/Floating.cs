using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Sube y baja despacio, como una medusa.</summary>
    public class Floating : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float height = 0.25f;
        [SerializeField, Min(0.1f)] private float seconds = 9f;

        private Vector3 origin;

        private void Awake() => origin = transform.localPosition;

        private void Update()
        {
            float phase = Time.time / seconds * 2f * Mathf.PI + origin.x * 1.7f + origin.z;
            transform.localPosition = origin + Vector3.up * (Mathf.Sin(phase) * height);
        }
    }
}
