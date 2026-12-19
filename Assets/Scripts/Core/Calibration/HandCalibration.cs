using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;

public class HandCalibration : MonoBehaviour
{
    public enum HandChoice { Left, Right, Both }

    [Header("References")]
    public XROrigin xrOrigin;
    public TMP_Text instructions;

    [Header("Settings")]
    public HandChoice hands = HandChoice.Both;
    public bool startOnPlay = true;
    [Range(0.1f, 1f)] public float depthFactor = 0.8f;
    public float holdSeconds = 1.5f;
    public float minMovement = 0.15f;
    public float stillTolerance = 0.02f;

    public UnityEvent onCalibrated;

    public bool IsCalibrated { get; private set; }
    public float RestY { get; private set; }
    public float HighY { get; private set; }
    public float LowY { get; private set; }

    /// <summary>Altura de la cabeza (mundo) medida de pie, a la vez que la mano en reposo.</summary>
    public float StandingHeadY { get; private set; }

    public float FishWorldY() => Mathf.Lerp(RestY, LowY, depthFactor);

    public enum Step { Off, Rest, Reach, Crouch, Rise, Done }
    Step step = Step.Off;

    public Step CurrentStep => step;

    /// <summary>De 0 a 1: cuanto lleva aguantada la postura que se esta midiendo.</summary>
    public float Progress { get; private set; }

    /// <summary>Palma mas alta y mas baja de las manos que se miden, en el mundo.</summary>
    public Vector3 HighestPalm { get; private set; }
    public Vector3 LowestPalm { get; private set; }

    static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
    XRHandSubsystem handSystem;
    float anchor, extreme, timer;

    void Start()
    {
        if (startOnPlay) Begin();
    }

    public void Begin()
    {
        IsCalibrated = false;
        EnterStep(Step.Rest);
    }

    void Update()
    {
        if (step == Step.Off || step == Step.Done) return;
        if (!TryRead(out float highest, out float lowest))
        {
            timer = 0f;
            Progress = 0f;
            return;
        }

        switch (step)
        {
            case Step.Rest:
                if (Still(highest))
                {
                    RestY = anchor;
                    StandingHeadY = xrOrigin.Camera.transform.position.y;
                    EnterStep(Step.Reach);
                }
                break;

            case Step.Reach:
                if (highest > extreme) extreme = highest;
                if (extreme - anchor > stillTolerance) { anchor = extreme; timer = 0f; }
                else timer += Time.deltaTime;
                if (extreme >= RestY + minMovement && timer >= holdSeconds)
                {
                    HighY = extreme;
                    EnterStep(Step.Crouch);
                }
                break;

            case Step.Crouch:
                if (lowest < extreme) extreme = lowest;
                if (anchor - extreme > stillTolerance) { anchor = extreme; timer = 0f; }
                else timer += Time.deltaTime;
                if (extreme <= RestY - minMovement && timer >= holdSeconds)
                {
                    LowY = extreme;
                    EnterStep(Step.Rise);
                }
                break;

            case Step.Rise:
                if (highest >= LowY + minMovement)
                {
                    IsCalibrated = true;
                    EnterStep(Step.Done);
                    onCalibrated.Invoke();
                }
                break;
        }

        bool posture = step == Step.Rest
            || step == Step.Reach && extreme >= RestY + minMovement
            || step == Step.Crouch && extreme <= RestY - minMovement;
        Progress = posture ? Mathf.Clamp01(timer / holdSeconds) : 0f;
    }

    void OnDisable() => Progress = 0f;

    bool Still(float y)
    {
        if (Mathf.Abs(y - anchor) > stillTolerance) { anchor = y; timer = 0f; }
        else timer += Time.deltaTime;
        return timer >= holdSeconds;
    }

    void EnterStep(Step next)
    {
        step = next;
        timer = 0f;
        switch (next)
        {
            case Step.Rest:
                anchor = float.MinValue;
                Say("Dret i quiet, braços avall");
                break;
            case Step.Reach:
                anchor = extreme = RestY;
                Say(hands == HandChoice.Left ? "Mà esquerra amunt" : hands == HandChoice.Right ? "Mà dreta amunt" : "Mà amunt");
                break;
            case Step.Crouch:
                anchor = extreme = RestY;
                Say("Ajup-te, mà avall\n<size=60%>Només fins on puguis sense dolor</size>");
                break;
            case Step.Rise:
                Say("Torna a pujar");
                break;
            case Step.Done:
                Say("Molt bé!");
                break;
        }
    }

    void Say(string text)
    {
        if (instructions != null) instructions.text = text;
    }

    bool TryRead(out float highest, out float lowest)
    {
        highest = float.MinValue;
        lowest = float.MaxValue;
        bool any = false;

        if (handSystem == null || !handSystem.running)
        {
            SubsystemManager.GetSubsystems(subsystems);
            handSystem = subsystems.Count > 0 ? subsystems[0] : null;
            if (handSystem == null) return false;
        }

        if (hands != HandChoice.Right && TryPalm(handSystem.leftHand, out Vector3 l))
        {
            Add(l, ref highest, ref lowest);
            any = true;
        }
        if (hands != HandChoice.Left && TryPalm(handSystem.rightHand, out Vector3 r))
        {
            Add(r, ref highest, ref lowest);
            any = true;
        }
        return any;
    }

    void Add(Vector3 palm, ref float highest, ref float lowest)
    {
        if (palm.y > highest) { highest = palm.y; HighestPalm = palm; }
        if (palm.y < lowest) { lowest = palm.y; LowestPalm = palm; }
    }

    bool TryPalm(XRHand hand, out Vector3 position)
    {
        position = Vector3.zero;
        if (!hand.isTracked) return false;
        if (!hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose pose)) return false;

        Transform space = xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null
            ? xrOrigin.CameraFloorOffsetObject.transform
            : (xrOrigin != null ? xrOrigin.transform : null);
        if (space == null) return false;

        position = space.TransformPoint(pose.position);
        return true;
    }
}
