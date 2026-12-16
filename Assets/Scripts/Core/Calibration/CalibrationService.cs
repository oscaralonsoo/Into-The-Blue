using System;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Puente entre los calibradores existentes (CrouchCalibration y HandCalibration, que no se modifican)
    /// y el resto del juego. Elige el calibrador segun el modo, lo lanza, y al terminar publica un
    /// CalibrationData con el que se convierte cualquier altura 0-1 a metros de mundo.
    ///
    ///  - Modo A (cabeza): rango = punto mas bajo de la cabeza .. cabeza de pie.
    ///  - Modos B y C (manos): rango = punto mas bajo de la mano .. mano en reposo (brazo caido).
    ///    Los peces van "a ras de suelo", por eso la parte alta es el reposo y no el alcance maximo (HighY).
    ///    Si prefieres usar el alcance, cambia RestY por HighY en BuildHandData.
    ///
    /// Nota: depthFactor, TargetHeadHeight, BubbleWorldY y FishWorldY de los calibradores ya no se usan:
    /// la profundidad la decide el terapeuta con heightMin / heightMax y el patron de alturas.
    /// </summary>
    public class CalibrationService : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private CrouchCalibration headCalibration;
        [SerializeField] private HandCalibration handCalibration;

        [Header("Burbujas (modo A)")]
        [Tooltip("Radio de la cabeza del paciente. Mismo valor por defecto que CrouchCalibration.BubbleWorldY.")]
        [SerializeField, Min(0f)] private float headRadius = 0.12f;

        [Tooltip("Cuanto se solapa la burbuja con la cabeza para que el contacto sea facil.")]
        [SerializeField, Min(0f)] private float margin = 0.03f;

        public bool IsCalibrated { get; private set; }

        /// <summary>Radio de la cabeza. TouchDetector lo usa para el contacto del modo A.</summary>
        public float HeadRadius => headRadius;

        /// <summary>Rango medido en esta sesion. null hasta que termina la calibracion.</summary>
        public CalibrationData Data { get; private set; }

        /// <summary>Se dispara al terminar la calibracion, con el rango medido.</summary>
        public event Action<CalibrationData> OnCalibrated;

        private bool usesBubbles;

        private void Awake()
        {
            // Los calibradores arrancan solos con startOnPlay. Se mantienen apagados hasta Begin():
            // un componente desactivado no ejecuta Start() ni Update().
            if (headCalibration != null) headCalibration.enabled = false;

            if (handCalibration != null)
            {
                handCalibration.startOnPlay = false;
                handCalibration.enabled = false;
            }
        }

        /// <summary>Lanza la calibracion que corresponde al modo de la configuracion.</summary>
        public void Begin(GameConfig config)
        {
            Cleanup();
            IsCalibrated = false;
            Data = null;
            usesBubbles = config.UsesBubbles;

            if (usesBubbles) BeginHead();
            else BeginHands(config);
        }

        /// <summary>Detiene la calibracion en curso, por ejemplo si la sesion se termina antes.</summary>
        public void Cancel()
        {
            Cleanup();
            if (headCalibration != null) headCalibration.enabled = false;
            if (handCalibration != null) handCalibration.enabled = false;
        }

        /// <summary>Para probar en el editor sin gafas ni calibracion.</summary>
        public void UseDefault(GameConfig config)
        {
            Cleanup();
            usesBubbles = config.UsesBubbles;
            Finish(CalibrationData.Default);
        }

        /// <summary>
        /// Altura de mundo (metros) a la que debe aparecer un objeto para una altura normalizada (0-1).
        /// objectRadius solo importa en modo A: la burbuja se coloca por debajo de la cabeza
        /// (mismo calculo que CrouchCalibration.BubbleWorldY) para que el paciente tenga que bajar a tocarla.
        /// </summary>
        public float TargetWorldY(float normalizedHeight, float objectRadius = 0f)
        {
            var data = Data ?? CalibrationData.Default;
            float y = data.HeightToWorldY(normalizedHeight);

            if (usesBubbles) y += -headRadius - objectRadius + margin;
            return y;
        }

        /// <summary>Convierte una altura medida (metros de mundo) a 0-1. Para las metricas de movimiento.</summary>
        public float ToNormalizedHeight(float worldY) =>
            (Data ?? CalibrationData.Default).WorldYToHeight(worldY);

        // ------------------------------------------------------------------

        private void BeginHead()
        {
            if (!Check(headCalibration, nameof(headCalibration)) || !Check(xrOrigin, nameof(xrOrigin))) return;

            headCalibration.onCalibrated.AddListener(OnHeadCalibrated);
            headCalibration.enabled = true;
            headCalibration.StartCalibration();
        }

        private void BeginHands(GameConfig config)
        {
            if (!Check(handCalibration, nameof(handCalibration))) return;

            // Modo B: solo se calibra la mano libre. Modo C: las dos.
            var choice = HandCalibration.HandChoice.Both;
            BodySide? free = config.FreeHand;
            if (free.HasValue)
                choice = free.Value == BodySide.Left ? HandCalibration.HandChoice.Left : HandCalibration.HandChoice.Right;

            handCalibration.hands = choice;
            handCalibration.onCalibrated.AddListener(OnHandCalibrated);
            handCalibration.enabled = true;
            handCalibration.Begin();
        }

        private void OnHeadCalibrated()
        {
            // StandingHeight y LowestHeight estan en el espacio local del XROrigin: se pasan a mundo.
            float low = xrOrigin.transform.TransformPoint(new Vector3(0f, headCalibration.LowestHeight, 0f)).y;
            float high = xrOrigin.transform.TransformPoint(new Vector3(0f, headCalibration.StandingHeight, 0f)).y;

            var data = new CalibrationData(low, high, high);
            if (!data.IsValid)
            {
                WarnRepeat(data);
                headCalibration.StartCalibration();
                return;
            }

            headCalibration.enabled = false;
            Finish(data);
        }

        private void OnHandCalibrated()
        {
            // RestY y LowY de HandCalibration ya estan en altura de mundo.
            var data = new CalibrationData(
                handCalibration.LowY, handCalibration.RestY, handCalibration.StandingHeadY);
            if (!data.IsValid)
            {
                WarnRepeat(data);
                handCalibration.Begin();
                return;
            }

            handCalibration.enabled = false;
            Finish(data);
        }

        /// <summary>Rango demasiado pequeno para jugar: el calibrador vuelve a empezar desde el primer paso.</summary>
        private static void WarnRepeat(CalibrationData data) =>
            UnityEngine.Debug.LogWarning(
                $"[CalibrationService] Rango muy pequeno ({data.highY - data.lowY:F2} m). Se repite la calibracion.");

        private void Finish(CalibrationData data)
        {
            Data = data;
            IsCalibrated = true;
            UnityEngine.Debug.Log(
                $"[CalibrationService] Rango: {data.lowY:F2} m .. {data.highY:F2} m. Cabeza de pie: {data.standingHeadY:F2} m");
            OnCalibrated?.Invoke(data);
        }

        private bool Check(UnityEngine.Object reference, string fieldName)
        {
            if (reference != null) return true;

            UnityEngine.Debug.LogError($"[CalibrationService] Falta asignar '{fieldName}' en el Inspector.");
            return false;
        }

        private void Cleanup()
        {
            if (headCalibration != null) headCalibration.onCalibrated.RemoveListener(OnHeadCalibrated);
            if (handCalibration != null) handCalibration.onCalibrated.RemoveListener(OnHandCalibrated);
        }

        private void OnDestroy() => Cleanup();
    }
}