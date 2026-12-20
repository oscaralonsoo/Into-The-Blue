using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Luz y burbujas cuando el paciente completa algo: un banco, un tiburon, una medusa, una mision o la sesion.
    /// Salen delante de el y por debajo de la vista, para no taparle ni asustarle. El sonido lo pone SessionAudio.
    /// </summary>
    public class Celebrations : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private Transform head;

        [Header("Banco, tiburon o medusa")]
        [SerializeField] private ParticleSystem praisePrefab;
        [Tooltip("Metros delante de la cabeza y por debajo de ella.")]
        [SerializeField] private Vector2 praisePlace = new Vector2(1.8f, 0.7f);

        [Header("Mision y sesion")]
        [SerializeField] private ParticleSystem fountainPrefab;
        [Tooltip("Metros a cada lado, por debajo y por delante de la cabeza.")]
        [SerializeField] private Vector3 fountainPlace = new Vector3(1f, 1.3f, 2.4f);

        private void OnEnable()
        {
            manager.OnPraise += HandlePraise;
            manager.OnMissionEnded += HandleMissionEnded;
            manager.OnSessionFinished += HandleFinished;
        }

        private void OnDisable()
        {
            manager.OnPraise -= HandlePraise;
            manager.OnMissionEnded -= HandleMissionEnded;
            manager.OnSessionFinished -= HandleFinished;
        }

        private void HandlePraise(PraiseReason reason) => Play(praisePrefab, 0f, praisePlace.y, praisePlace.x, 1f);

        private void HandleMissionEnded(int mission) => Fountains(1f, 1f);

        private void HandleFinished(bool completed)
        {
            if (!completed) return;
            Fountains(1f, 1f);
            Fountains(2f, 1f);
        }

        private void Fountains(float width, float amount)
        {
            Play(fountainPrefab, -fountainPlace.x * width, fountainPlace.y, fountainPlace.z, amount);
            Play(fountainPrefab, fountainPlace.x * width, fountainPlace.y, fountainPlace.z, amount);
        }

        private void Play(ParticleSystem prefab, float side, float down, float ahead, float amount)
        {
            GameConfig.FeedbackSettings feedback = manager.Config.feedback;
            if (!feedback.visual || feedback.visualIntensity <= 0f) return;

            Vector3 forward = Vector3.Cross(head.right, Vector3.up).normalized;
            Vector3 position = head.position + forward * ahead + Vector3.Cross(Vector3.up, forward) * side + Vector3.down * down;

            // El prefab se borra solo al terminar.
            ParticleSystem effect = Instantiate(prefab, position, Quaternion.identity);
            foreach (ParticleSystem part in effect.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.EmissionModule emission = part.emission;
                emission.rateOverTimeMultiplier *= amount * feedback.visualIntensity;
            }
        }
    }
}
