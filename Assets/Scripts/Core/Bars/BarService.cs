using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{
    public enum GripState
    {
        /// <summary>La mano esta en la barra.</summary>
        Held,
        /// <summary>La mano se ve, pero lejos de la barra.</summary>
        Away,
        /// <summary>El visor no ve la mano: no se sabe donde esta.</summary>
        Lost
    }

    /// <summary>
    /// Barras de apoyo de los modos A (dos) y B (una, en el lado contrario a la mano libre).
    /// Antes de cada sesion el paciente agarra las barras fisicas y se mide donde estan sus manos:
    /// ahi se colocan las barras virtuales. Despues informa de si cada mano sigue en su barra.
    /// </summary>
    public class BarService : MonoBehaviour
    {
        private class Bar
        {
            public BodySide side;
            public Vector3 center;
            public Transform visual;

            // Medicion en curso
            public Vector3 anchor;
            public Vector3 sum;
        }

        [Header("Referencias")]
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private TMP_Text instructions;
        [Tooltip("Barra virtual. Su eje largo es Z y mide 1 metro: se escala a 'barLength'.")]
        [SerializeField] private Transform barPrefab;

        [Header("Calibracion")]
        [Tooltip("Segundos que las manos deben estar quietas en las barras.")]
        [SerializeField, Min(0.5f)] private float holdSeconds = 3f;
        [SerializeField, Min(0.005f)] private float stillTolerance = 0.03f;

        [Header("Barra")]
        [SerializeField, Min(0.1f)] private float barLength = 1f;
        [Tooltip("Distancia maxima de la palma a la barra para considerar que la mano esta en ella.")]
        [SerializeField, Min(0.02f)] private float contactDistance = 0.12f;

        private readonly List<Bar> bars = new List<Bar>();
        private PalmReader palms;
        private Vector3 axis = Vector3.forward;
        private bool measuring;
        private float timer;
        private int samples;

        public bool IsCalibrated { get; private set; }

        /// <summary>False en el modo C y al probar en el editor sin manos: entonces no se vigila nada.</summary>
        public bool IsMonitoring { get; private set; }

        /// <summary>True si todas las manos de apoyo estan en su barra.</summary>
        public bool AllHeld
        {
            get
            {
                if (!IsMonitoring) return true;

                foreach (Bar bar in bars)
                {
                    if (GetGrip(bar.side) != GripState.Held) return false;
                }
                return true;
            }
        }

        /// <summary>De 0 a 1: cuanto llevan quietas las manos en las barras.</summary>
        public float Progress => measuring ? Mathf.Clamp01(timer / holdSeconds) : 0f;

        private void Awake()
        {
            palms = new PalmReader(xrOrigin);
        }

        /// <summary>Empieza a medir las barras que necesita el modo de la configuracion.</summary>
        public void Begin(GameConfig config)
        {
            Prepare(config);
            measuring = true;
            ResetMeasure();

            if (instructions != null) instructions.text = Caption(config);
        }

        /// <summary>Texto que pide agarrarse a las barras de ese modo.</summary>
        public static string Caption(GameConfig config)
        {
            bool left = config.UsesBarOn(BodySide.Left);
            if (left && config.UsesBarOn(BodySide.Right)) return "Mans a les barres";
            return left ? "Mà esquerra a la barra" : "Mà dreta a la barra";
        }

        /// <summary>Para probar en el editor sin gafas: barras en un sitio razonable y sin vigilancia.</summary>
        public void UseDefault(GameConfig config)
        {
            Prepare(config);
            foreach (Bar bar in bars)
            {
                float side = bar.side == BodySide.Left ? -0.35f : 0.35f;
                bar.center = xrOrigin.transform.TransformPoint(new Vector3(side, 0.95f, 0.2f));
            }
            axis = xrOrigin.transform.forward;
            Place();
            IsCalibrated = true;
        }

        /// <summary>Quita las barras y deja de medir y de vigilar.</summary>
        public void Clear()
        {
            foreach (Bar bar in bars)
            {
                if (bar.visual != null) Destroy(bar.visual.gameObject);
            }
            bars.Clear();
            measuring = false;
            IsCalibrated = false;
            IsMonitoring = false;
        }

        public bool HasBar(BodySide side) => bars.Exists(b => b.side == side);

        public GripState GetGrip(BodySide side)
        {
            Bar bar = bars.Find(b => b.side == side);
            if (bar == null || !palms.TryRead(side, out Vector3 palm)) return GripState.Lost;

            // Distancia a la barra entera, no a su centro: la mano puede deslizarse por ella.
            float along = Mathf.Clamp(Vector3.Dot(palm - bar.center, axis), -barLength * 0.5f, barLength * 0.5f);
            Vector3 closest = bar.center + axis * along;
            return Vector3.Distance(palm, closest) <= contactDistance ? GripState.Held : GripState.Away;
        }

        // ------------------------------------------------------------------

        private void Prepare(GameConfig config)
        {
            Clear();
            if (config.UsesBarOn(BodySide.Left)) bars.Add(new Bar { side = BodySide.Left });
            if (config.UsesBarOn(BodySide.Right)) bars.Add(new Bar { side = BodySide.Right });
        }

        private void Update()
        {
            if (!measuring) return;

            foreach (Bar bar in bars)
            {
                if (!palms.TryRead(bar.side, out Vector3 palm))
                {
                    ResetMeasure();
                    return;
                }

                if (samples == 0) bar.anchor = palm;
                if (Vector3.Distance(palm, bar.anchor) > stillTolerance)
                {
                    ResetMeasure();
                    return;
                }
                bar.sum += palm;
            }

            samples++;
            timer += Time.deltaTime;
            if (timer < holdSeconds) return;

            foreach (Bar bar in bars) bar.center = bar.sum / samples;
            axis = MeasureAxis();
            Place();

            measuring = false;
            IsCalibrated = true;
            IsMonitoring = true;
            UnityEngine.Debug.Log($"[BarService] {bars.Count} barra(s) a {bars[0].center.y:F2} m de altura");
        }

        private void ResetMeasure()
        {
            timer = 0f;
            samples = 0;
            foreach (Bar bar in bars) bar.sum = Vector3.zero;
        }

        /// <summary>Las barras van de atras hacia delante, a los lados del paciente.</summary>
        private Vector3 MeasureAxis()
        {
            if (bars.Count > 1)
            {
                Vector3 across = bars[1].center - bars[0].center;
                across.y = 0f;
                if (across.sqrMagnitude > 0.01f) return Vector3.Cross(across.normalized, Vector3.up);
            }

            Vector3 forward = xrOrigin.Camera.transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : xrOrigin.transform.forward;
        }

        private void Place()
        {
            foreach (Bar bar in bars)
            {
                bar.visual = Instantiate(barPrefab, bar.center, Quaternion.LookRotation(axis), transform);
                bar.visual.localScale = new Vector3(1f, 1f, barLength);
            }
        }
    }
}
