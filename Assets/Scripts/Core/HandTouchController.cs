using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

[RequireComponent(typeof(Collider))]
public class HandTouchController : MonoBehaviour
{
    public Handedness handedness;
    public XRHandJointID joint = XRHandJointID.Palm;

    static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();

    XRHandSubsystem subsystem;
    Collider touchCollider;
    Transform trackingSpace;

    void Awake()
    {
        touchCollider = GetComponent<Collider>();
        touchCollider.enabled = false;
    }

    void Start()
    {
        var origin = GetComponentInParent<XROrigin>();
        trackingSpace = origin.CameraFloorOffsetObject.transform;
    }

    void Update()
    {
        touchCollider.enabled = TryFollowHand();
    }

    bool TryFollowHand()
    {
        if (subsystem == null || !subsystem.running)
        {
            SubsystemManager.GetSubsystems(subsystems);
            subsystem = subsystems.Find(s => s.running);
            if (subsystem == null) return false;
        }

        var hand = handedness == Handedness.Left ? subsystem.leftHand : subsystem.rightHand;
        if (!hand.isTracked) return false;
        if (!hand.GetJoint(joint).TryGetPose(out Pose pose)) return false;

        transform.SetPositionAndRotation(
            trackingSpace.TransformPoint(pose.position),
            trackingSpace.rotation * pose.rotation);
        return true;
    }
}