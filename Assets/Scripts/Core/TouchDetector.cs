using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace IntoTheBlue
{
    public enum TouchSource { Head, LeftHand, RightHand }

    /// <summary>
    /// Contacto real con el visor. Cada frame, durante una mision, comprueba si la cabeza (modo A)
    /// o las manos (modos B y C) estan dentro del radio de contacto de un objeto que se puede tocar.
    ///  - Modo A: la cabeza (posicion de la camara) toca burbujas.
    ///  - Modo B: solo la mano libre (la de la barra no cuenta).
    ///  - Modo C: las dos manos.
    /// Usa la palma de la mano, igual que HandCalibration, para que coincida con lo calibrado.
    /// Es por distancia: no hacen falta Rigidbody ni triggers.
    /// </summary>
    public class TouchDetector : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private SessionManager manager;
        [SerializeField] private ObjectSpawner spawner;
        [SerializeField] private CalibrationService calibration;
        [SerializeField] private XROrigin xrOrigin;

        [Header("Radios de contacto")]
        [Tooltip("Radio de la palma. Se suma al radio del objeto: mas grande = mas facil tocar.")]
        [SerializeField, Min(0f)] private float handRadius = 0.06f;
        [Tooltip("Metros antes del contacto en los que el objeto empieza a iluminarse. Solo es un efecto visual.")]
        [SerializeField, Min(0.01f)] private float nearDistance = 0.3f;

        /// <summary>Un objeto ha sido tocado, y por quien. Para las metricas.</summary>
        public event Action<TargetObject, TouchSource> OnTouch;

        private static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        private XRHandSubsystem handSystem;

        private void Update()
        {
            if (manager == null || spawner == null || calibration == null || xrOrigin == null) return;
            if (!manager.IsPlaying || manager.IsPaused) return;

            GameConfig config = manager.Config;
            if (config == null) return;

            if (config.UsesBubbles) CheckHead();
            else CheckHands(config);
        }

        private void CheckHead()
        {
            if (xrOrigin.Camera == null) return;

            // La burbuja se coloca por debajo de la cabeza (ver CalibrationService.TargetWorldY),
            // asi que se toca cuando la cabeza llega a la altura pedida.
            TouchAt(xrOrigin.Camera.transform.position, calibration.HeadRadius, TouchSource.Head);
        }

        private void CheckHands(GameConfig config)
        {
            if (!EnsureHandSystem()) return;

            BodySide? free = config.FreeHand;   // modo B: solo la mano libre. Otros modos: null = las dos

            if ((free == null || free == BodySide.Left) && TryPalm(handSystem.leftHand, out Vector3 left))
                HandAt(left, TouchSource.LeftHand);

            if ((free == null || free == BodySide.Right) && TryPalm(handSystem.rightHand, out Vector3 right))
                HandAt(right, TouchSource.RightHand);
        }

        private void HandAt(Vector3 palm, TouchSource source)
        {
            if (spawner.Jellyfish != null) spawner.Jellyfish.CheckHand(palm, handRadius);
            TouchAt(palm, handRadius, source);
        }

        private void TouchAt(Vector3 point, float radius, TouchSource source)
        {
            IReadOnlyList<TargetObject> objects = spawner.Active;

            for (int i = 0; i < objects.Count; i++)
            {
                TargetObject obj = objects[i];
                if (obj == null || obj.State != ObjectState.Touchable) continue;

                float reach = radius + obj.CurrentTouchRadius;
                float gap = Vector3.Distance(obj.transform.position, point) - reach;
                obj.Nearness = Mathf.Max(obj.Nearness, 1f - Mathf.Clamp01(gap / nearDistance));
                if (gap > 0f) continue;

                if (obj.TryTouch()) OnTouch?.Invoke(obj, source);
            }
        }

        private bool EnsureHandSystem()
        {
            if (handSystem != null && handSystem.running) return true;

            SubsystemManager.GetSubsystems(subsystems);
            handSystem = subsystems.Count > 0 ? subsystems[0] : null;
            return handSystem != null;
        }

        /// <summary>Posicion de mundo de la palma. Mismo espacio que usa HandCalibration.</summary>
        private bool TryPalm(XRHand hand, out Vector3 position)
        {
            position = Vector3.zero;
            if (!hand.isTracked) return false;
            if (!hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose pose)) return false;

            Transform space = xrOrigin.CameraFloorOffsetObject != null
                ? xrOrigin.CameraFloorOffsetObject.transform
                : xrOrigin.transform;

            position = space.TransformPoint(pose.position);
            return true;
        }
    }
}