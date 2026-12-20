using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Animal del fondo que da vueltas despacio alrededor del paciente, siempre lejos:
    /// mas alla de donde salen los peces que hay que tocar (6 m), para que no se confundan con ellos.
    /// </summary>
    public class Wanderer : MonoBehaviour
    {
        [SerializeField, Min(8f)] private float radius = 11f;
        [SerializeField] private float height = 3f;
        [Tooltip("Metros por segundo. Negativa = en el otro sentido.")]
        [SerializeField] private float speed = 0.4f;
        [Tooltip("Donde empieza, en grados. 0 = delante del paciente.")]
        [SerializeField] private float startAngle;

        [Header("Cambios de rumbo")]
        [SerializeField, Min(0f)] private float heightChange = 0.5f;
        [SerializeField, Min(0f)] private float radiusChange = 0.8f;
        [Tooltip("Metros que recorre entre una subida y la siguiente.")]
        [SerializeField, Min(1f)] private float waveLength = 10f;

        private float angle;

        private void Awake()
        {
            angle = startAngle * Mathf.Deg2Rad;
            Place();
        }

        private void Update()
        {
            angle += speed / radius * Time.deltaTime;
            Place();
        }

        private void Place()
        {
            Vector3 here = At(angle);
            transform.localPosition = here;
            transform.localRotation = Quaternion.LookRotation(At(angle + Mathf.Sign(speed) * 0.02f) - here);
        }

        /// <summary>El recorrido solo depende del angulo, asi que el animal siempre mira hacia donde va.</summary>
        private Vector3 At(float a)
        {
            float wave = a * radius / waveLength * 2f * Mathf.PI;
            float r = radius + Mathf.Sin(wave * 0.7f) * radiusChange;
            return new Vector3(Mathf.Sin(a) * r, height + Mathf.Sin(wave) * heightChange, Mathf.Cos(a) * r);
        }
    }
}
