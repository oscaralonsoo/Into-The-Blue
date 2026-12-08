using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class SessionFlow : MonoBehaviour
{
    public float sessionMinutes = 2f;
    public TMP_Text message;

    public UnityEvent onSessionStart;
    public UnityEvent onSessionEnd;

    public bool IsRunning { get; private set; }
    float endTime;

    public void StartSession()
    {
        if (IsRunning) return;
        IsRunning = true;
        endTime = Time.time + sessionMinutes * 60f;
        if (message != null) message.text = "";
        onSessionStart.Invoke();
    }

    void Update()
    {
        if (IsRunning && Time.time >= endTime) EndSession();
    }

    public void EndSession()
    {
        if (!IsRunning) return;
        IsRunning = false;
        onSessionEnd.Invoke();
        if (message != null) message.text = "Sessió acabada. Gràcies!";
    }
}
