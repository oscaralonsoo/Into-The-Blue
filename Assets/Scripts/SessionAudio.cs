using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Sonido de ambiente y de final de mision. Respeta los efectos de sonido que elige el terapeuta.</summary>
    public class SessionAudio : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private AudioSource ambience;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip missionEnd;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.35f;
        [Tooltip("Segundos que tarda el ambiente en cambiar de volumen.")]
        [SerializeField, Min(0.1f)] private float fadeSeconds = 2f;

        private void Awake() => ambience.volume = 0f;

        private void OnEnable() => manager.OnMissionEnded += PlayMissionEnd;
        private void OnDisable() => manager.OnMissionEnded -= PlayMissionEnd;

        private void Update()
        {
            float step = ambienceVolume / fadeSeconds * Time.unscaledDeltaTime;
            ambience.volume = Mathf.MoveTowards(ambience.volume, ambienceVolume * Intensity, step);
        }

        private void PlayMissionEnd(int mission) => effects.PlayOneShot(missionEnd, Intensity);

        /// <summary>1 en el menu, antes de que haya una sesion.</summary>
        private float Intensity
        {
            get
            {
                if (manager.Config == null) return 1f;
                GameConfig.FeedbackSettings feedback = manager.Config.feedback;
                return feedback.audio ? feedback.audioIntensity : 0f;
            }
        }
    }
}
