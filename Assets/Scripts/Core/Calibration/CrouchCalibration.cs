using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;

public class CrouchCalibration : MonoBehaviour
{
    public enum State { Idle, Standing, Crouching, Done }

    [Header("References")]
    [SerializeField] XROrigin xrOrigin;
    [SerializeField] TMP_Text instructions;

    [Header("Detection")]
    [SerializeField] bool startOnPlay = false;
    [SerializeField] float minStandingHeight = 1.0f;
    [SerializeField] float holdSeconds = 1.5f;
    [SerializeField] float stillTolerance = 0.03f;
    [SerializeField] float minDrop = 0.10f;
    [SerializeField] float returnTolerance = 0.08f;

    [Header("Difficulty")]
    [Range(0.3f, 1f)] public float depthFactor = 1f;

    public UnityEvent onCalibrated;

    public State CurrentState { get; private set; } = State.Idle;
    public float StandingHeight { get; private set; }
    public float LowestHeight { get; private set; }
    public float Range => StandingHeight - LowestHeight;
    public float TargetHeadHeight => StandingHeight - Range * depthFactor;

    /// <summary>Ya se ha medido el punto bajo: solo falta volver a subir.</summary>
    public bool HasLowest => hasLowest;

    /// <summary>De 0 a 1: cuanto lleva aguantada la postura que se esta midiendo.</summary>
    public float Progress { get; private set; }

    float anchor, timer, sum;
    int samples;
    bool hasLowest;

    float HeadHeight =>
        xrOrigin.transform.InverseTransformPoint(xrOrigin.Camera.transform.position).y;

    void Start()
    {
        if (startOnPlay) StartCalibration();
    }

    public void StartCalibration()
    {
        CurrentState = State.Standing;
        hasLowest = false;
        ResetWindow(HeadHeight);
        Show("Dret i quiet");
    }

    void OnDisable() => Progress = 0f;

    void Update()
    {
        float y = HeadHeight;
        Measure(y);

        bool posture = CurrentState == State.Standing && y >= minStandingHeight
            || CurrentState == State.Crouching && !hasLowest && StandingHeight - y >= minDrop;
        Progress = posture ? Mathf.Clamp01(timer / holdSeconds) : 0f;
    }

    void Measure(float y)
    {

        if (CurrentState == State.Standing)
        {
            if (y < minStandingHeight) { ResetWindow(y); return; }
            if (!IsStill(y, out float average)) return;

            StandingHeight = average;
            CurrentState = State.Crouching;
            Show("Ajup-te\n<size=60%>Només fins on puguis sense dolor</size>");
        }
        else if (CurrentState == State.Crouching)
        {
            if (hasLowest && y > StandingHeight - returnTolerance)
            {
                CurrentState = State.Done;
                Show("Molt bé!");
                Debug.Log($"Calibración: de pie {StandingHeight:F2} m, abajo {LowestHeight:F2} m, rango {Range:F2} m");
                onCalibrated?.Invoke();
                return;
            }

            if (!IsStill(y, out float average)) return;
            if (StandingHeight - average < minDrop) return;

            if (!hasLowest || average < LowestHeight) LowestHeight = average;
            hasLowest = true;
            Show("Torna a pujar");
        }
    }

    public float BubbleWorldY(float bubbleRadius, float headRadius = 0.12f, float margin = 0.03f)
    {
        float local = TargetHeadHeight - headRadius - bubbleRadius + margin;
        return xrOrigin.transform.TransformPoint(new Vector3(0f, local, 0f)).y;
    }

    bool IsStill(float y, out float average)
    {
        average = 0f;
        if (Mathf.Abs(y - anchor) > stillTolerance) { ResetWindow(y); return false; }

        timer += Time.deltaTime;
        sum += y;
        samples++;
        if (timer < holdSeconds) return false;

        average = sum / samples;
        ResetWindow(y);
        return true;
    }

    void ResetWindow(float y)
    {
        anchor = y;
        timer = 0f;
        sum = 0f;
        samples = 0;
    }

    void Show(string message)
    {
        if (instructions != null) instructions.text = message;
    }
}