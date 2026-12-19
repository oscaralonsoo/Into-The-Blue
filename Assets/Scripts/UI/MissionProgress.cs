using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>
    /// Marca de progreso: una perla por mision, que se ilumina al terminarla.
    /// Se ve en los descansos y al final, nunca durante el juego.
    /// </summary>
    public class MissionProgress : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private Image pearlPrefab;
        [SerializeField] private RectTransform row;
        [SerializeField] private Color pending = new Color(1f, 1f, 1f, 0.2f);
        [SerializeField] private Color done = new Color(1f, 0.93f, 0.75f, 1f);
        [SerializeField, Min(1f)] private float pearlSize = 56f;
        [SerializeField, Min(0.05f)] private float popSeconds = 0.6f;

        private readonly List<Image> pearls = new List<Image>();
        private int completed;

        private void OnEnable()
        {
            manager.OnStateChanged += HandleState;
            manager.OnMissionEnded += HandleMissionEnded;
        }

        private void OnDisable()
        {
            manager.OnStateChanged -= HandleState;
            manager.OnMissionEnded -= HandleMissionEnded;
        }

        private void HandleState(SessionState state)
        {
            if (state == SessionState.Calibrating) Build();

            bool visible = completed > 0 && manager.Config.feedback.visual
                && (state == SessionState.Rest || state == SessionState.Finished);
            row.gameObject.SetActive(visible);
            if (visible) StartCoroutine(Pop(pearls[completed - 1].rectTransform));
        }

        private void HandleMissionEnded(int mission)
        {
            completed = mission;
            pearls[mission - 1].color = done;
        }

        private void Build()
        {
            foreach (Image pearl in pearls) Destroy(pearl.gameObject);
            pearls.Clear();
            completed = 0;

            // Con muchas misiones las perlas se hacen mas pequenas para caber en una fila.
            float slot = Mathf.Min(pearlSize * 1.25f, row.rect.width / manager.MissionCount);
            for (int i = 0; i < manager.MissionCount; i++)
            {
                Image pearl = Instantiate(pearlPrefab, row);
                pearl.color = pending;
                pearl.rectTransform.sizeDelta = Vector2.one * (slot * 0.8f);
                pearl.rectTransform.anchoredPosition =
                    new Vector2((i - (manager.MissionCount - 1) * 0.5f) * slot, 0f);
                pearls.Add(pearl);
            }
        }

        private IEnumerator Pop(Transform pearl)
        {
            float intensity = manager.Config.feedback.visualIntensity;
            for (float t = 0f; t < 1f; t += Time.deltaTime / popSeconds)
            {
                pearl.localScale = Vector3.one * (1f + intensity * Mathf.Sin(t * Mathf.PI));
                yield return null;
                if (pearl == null) yield break;
            }
            pearl.localScale = Vector3.one;
        }
    }
}
