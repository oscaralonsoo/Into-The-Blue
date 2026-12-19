using System;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace IntoTheBlue
{

    public class CalibrationService : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private CrouchCalibration headCalibration;
        [SerializeField] private HandCalibration handCalibration;

        [Header("Peces (modos B y C)")]
        [Tooltip("Minimo para el punto alto: 0 = mano en reposo (muslo), 1 = alcance maximo. Normalmente queda mas arriba, donde no se llega agachado.")]
        [SerializeField, Range(0f, 1f)] private float reachFraction = 0.35f;

        [Tooltip("Metros por encima del suelo a los que puede ir el centro de un pez, como minimo.")]
        [SerializeField, Min(0f)] private float floorClearance = 0.1f;

        [Header("Burbujas (modo A)")]
        [Tooltip("Radio de la cabeza del paciente. Mismo valor por defecto que CrouchCalibration.BubbleWorldY.")]
        [SerializeField, Min(0f)] private float headRadius = 0.12f;

        [Tooltip("Cuanto se solapa la burbuja con la cabeza para que el contacto sea facil.")]
        [SerializeField, Min(0f)] private float margin = 0.03f;

        [Header("Tiburon")]
        [Tooltip("Metros que hay que bajar la cabeza, como mucho, para esquivarlo.")]
        [SerializeField, Min(0.1f)] private float maxHeadDrop = 0.4f;

        public bool IsCalibrated { get; private set; }

        public float HeadRadius => headRadius;

        public CalibrationData Data { get; private set; }

        public event Action<CalibrationData> OnCalibrated;

        private bool usesBubbles;

        private void Awake()
        {

            if (headCalibration != null) headCalibration.enabled = false;

            if (handCalibration != null)
            {
                handCalibration.startOnPlay = false;
                handCalibration.enabled = false;
            }
        }
        public void Begin(GameConfig config)
        {
            Cleanup();
            IsCalibrated = false;
            Data = null;
            usesBubbles = config.UsesBubbles;

            if (usesBubbles) BeginHead();
            else BeginHands(config);
        }
        public void Cancel()
        {
            Cleanup();
            if (headCalibration != null) headCalibration.enabled = false;
            if (handCalibration != null) handCalibration.enabled = false;
        }
        public void UseDefault(GameConfig config)
        {
            Cleanup();
            usesBubbles = config.UsesBubbles;
            Finish(usesBubbles ? new CalibrationData(1.2f, 1.6f, 1.6f, 1.6f) : CalibrationData.Default);
        }

        /// <summary>
        /// Altura del centro de un objeto para que el paciente tenga que llevar la cabeza o la mano
        /// a la altura pedida. Se toca por el borde, asi que el centro se aparta un radio.
        /// </summary>
        public float TargetWorldY(float normalizedHeight, float objectRadius)
        {
            float y = Current.HeightToWorldY(normalizedHeight);

            if (usesBubbles) return y - headRadius - objectRadius + margin;

            // Peces bajos: un radio por debajo de la mano. Peces altos: un radio por encima.
            float away = Mathf.Clamp((normalizedHeight - 0.5f) / 0.15f, -1f, 1f);
            float floor = xrOrigin != null ? xrOrigin.transform.position.y : 0f;
            return Mathf.Max(y + away * objectRadius, floor + floorClearance);
        }

        public float StandingHeadY => Current.standingHeadY;

        /// <summary>
        /// Altura por debajo de la que tiene que quedar la cabeza para esquivar algo que viene de frente.
        /// depth = parte de lo que el paciente ha bajado en la calibracion: 0 = de pie, 1 = su minimo.
        /// Con las manos se usa lo que ha bajado la mano, por eso hay un tope en metros.
        /// </summary>
        public float ClearanceWorldY(float depth)
        {
            float range = Current.restY - Current.lowY;
            float drop = Mathf.Min(depth * range, maxHeadDrop);
            return StandingHeadY - drop + headRadius;
        }

        /// <summary>0 = de pie, 1 = minimo calibrado. Para las metricas.</summary>
        public float ToDepth(float worldY) => Current.WorldYToDepth(worldY);

        private CalibrationData Current => Data ?? CalibrationData.Default;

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
            float low = xrOrigin.transform.TransformPoint(new Vector3(0f, headCalibration.LowestHeight, 0f)).y;
            float high = xrOrigin.transform.TransformPoint(new Vector3(0f, headCalibration.StandingHeight, 0f)).y;

            var data = new CalibrationData(low, high, high, high);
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
            float rest = handCalibration.RestY;
            float low = handCalibration.LowY;
            float reach = handCalibration.HighY;

            // Agachado del todo se llega a (alcance - lo que ha bajado): por encima de ahi hay que levantarse.
            // Nunca por encima de los ojos, para no forzar el hombro.
            float crouchedReach = reach - (rest - low);
            float high = Mathf.Max(crouchedReach, Mathf.Lerp(rest, reach, reachFraction));
            high = Mathf.Min(high, reach, handCalibration.StandingHeadY);

            var data = new CalibrationData(low, rest, high, handCalibration.StandingHeadY);
            if (!data.IsValid)
            {
                WarnRepeat(data);
                handCalibration.Begin();
                return;
            }

            handCalibration.enabled = false;
            Finish(data);
        }

        private static void WarnRepeat(CalibrationData data) =>
            UnityEngine.Debug.LogWarning(
                $"[CalibrationService] Rango muy pequeno ({data.restY - data.lowY:F2} m). Se repite la calibracion.");

        private void Finish(CalibrationData data)
        {
            Data = data;
            IsCalibrated = true;
            UnityEngine.Debug.Log(
                $"[CalibrationService] Rango: {data.lowY:F2} m .. {data.highY:F2} m (reposo {data.restY:F2} m). Cabeza de pie: {data.standingHeadY:F2} m");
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