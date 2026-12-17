using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace IntoTheBlue
{
    /// <summary>Lee la posicion de mundo de las palmas con el seguimiento de manos.</summary>
    public class PalmReader
    {
        private static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();

        private readonly XROrigin xrOrigin;
        private XRHandSubsystem handSystem;

        public PalmReader(XROrigin xrOrigin)
        {
            this.xrOrigin = xrOrigin;
        }

        /// <summary>False si la mano no se esta viendo ahora mismo.</summary>
        public bool TryRead(BodySide side, out Vector3 position)
        {
            position = Vector3.zero;
            if (!EnsureHandSystem()) return false;

            XRHand hand = side == BodySide.Left ? handSystem.leftHand : handSystem.rightHand;
            if (!hand.isTracked) return false;
            if (!hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose pose)) return false;

            Transform space = xrOrigin.CameraFloorOffsetObject != null
                ? xrOrigin.CameraFloorOffsetObject.transform
                : xrOrigin.transform;

            position = space.TransformPoint(pose.position);
            return true;
        }

        private bool EnsureHandSystem()
        {
            if (handSystem != null && handSystem.running) return true;

            SubsystemManager.GetSubsystems(subsystems);
            handSystem = subsystems.Find(s => s.running);
            return handSystem != null;
        }
    }
}
