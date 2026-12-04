using UnityEngine;
using UnityEngine.XR.Hands;

public class HandTouchCollider : MonoBehaviour
{
    public Handedness handedness;
    public XRHandJointID joint = XRHandJointID.Palm;

    XRHandSubsystem subsystem;

    void Update()
    {
        if (subsystem == null || !subsystem.running)
        {
            var list = new System.Collections.Generic.List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(list);
            if (list.Count == 0) return;
            subsystem = list[0];
        }

        var hand = handedness == Handedness.Left ? subsystem.leftHand : subsystem.rightHand;
        if (!hand.isTracked) return;

        if (hand.GetJoint(joint).TryGetPose(out Pose pose))
        {
            var origin = transform.parent;
            transform.position = origin.TransformPoint(pose.position);
            transform.rotation = origin.rotation * pose.rotation;
        }
    }
}