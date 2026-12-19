using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Boton que se pulsa dejando la mano encima un momento, sin gestos ni mandos.
    /// Un roce al pasar la mano no lo activa. Funciona con la sesion en pausa.
    /// </summary>
    public class HoldButton : MonoBehaviour
    {
        [Tooltip("Circulo que se llena mientras la mano esta encima.")]
        [SerializeField] private Image fill;
        [SerializeField, Min(0.1f)] private float holdSeconds = 1f;
        [Tooltip("Distancia maxima de la palma al centro del boton, en metros.")]
        [SerializeField, Min(0.02f)] private float reach = 0.14f;

        public event Action OnHeld;

        private float held;
        private bool armed;

        private void OnEnable()
        {
            // Si el boton aparece donde ya hay una mano, primero hay que apartarla.
            armed = false;
            SetHeld(0f);
        }

        /// <summary>Lo llama cada frame PatientControls con las palmas que se ven. Devuelve si hay una encima.</summary>
        public bool Tick(List<Vector3> palms)
        {
            bool inside = palms.Exists(palm => (palm - transform.position).sqrMagnitude < reach * reach);

            // Sin ver ninguna mano no se sabe si se ha apartado.
            if (!inside && palms.Count > 0) armed = true;
            SetHeld(inside && armed ? held + Time.unscaledDeltaTime : 0f);

            if (held >= holdSeconds)
            {
                armed = false;
                SetHeld(0f);
                OnHeld?.Invoke();
            }
            return inside;
        }

        private void SetHeld(float value)
        {
            held = value;
            fill.fillAmount = held / holdSeconds;
        }
    }
}
