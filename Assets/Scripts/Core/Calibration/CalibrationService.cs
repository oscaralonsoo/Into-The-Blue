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
        [Tooltip("Punto alto del rango. 0 = mano en reposo (muslo), 1 = alcance maximo. 0.35 queda por la cintura o el pecho.")]
        [SerializeField, Range(0f, 1f)] private float reachFraction = 0.35f;

        [Header("Burbujas (modo A)")]
        [Tooltip("Radio de la cabeza del paciente. Mismo valor por defecto que CrouchCalibration.BubbleWorldY.")]
        [SerializeField, Min(0f)] private float headRadius = 0.12f;

        [Tooltip("Cuanto se solapa la burbuja con la cabeza para que el contacto sea facil.")]
        [SerializeField, Min(0f)] private float margin = 0.03f;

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
            Finish(CalibrationData.Default);
        }

        public float TargetWorldY(float normalizedHeight, float objectRadius = 0f)
        {
            var data = Data ?? CalibrationData.Default;
            float y = data.HeightToWorldY(normalizedHeight);

            if (usesBubbles) y += -headRadius - objectRadius + margin;
            return y;
        }
        public float ToNormalizedHeight(float worldY) =>
            (Data ?? CalibrationData.Default).WorldYToHeight(worldY);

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
            float high = Mathf.Lerp(handCalibration.RestY, handCalibration.HighY, reachFraction);
            var data = new CalibrationData(handCalibration.LowY, high, handCalibration.StandingHeadY);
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