using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Sonido de ambiente, de cada contacto y de las celebraciones. Respeta los efectos de sonido que elige el terapeuta.
    /// Los contactos suenan a agua, no a melodia: cada uno con un tono un poco distinto para que no se repita.
    /// </summary>
    public class SessionAudio : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private AudioSource ambience;
        [SerializeField] private AudioSource effects;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.16f;
        [Tooltip("Segundos que tarda el ambiente en cambiar de volumen.")]
        [SerializeField, Min(0.1f)] private float fadeSeconds = 4f;

        [Header("Contacto")]
        [SerializeField] private AudioClip fishTouch;
        [SerializeField] private AudioClip bubblePop;
        [SerializeField, Range(0f, 1f)] private float touchVolume = 0.7f;
        [Tooltip("Cuanto cambia el tono de un contacto a otro.")]
        [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;
        [Tooltip("En un banco o una fila, cada contacto suena un poco mas agudo que el anterior.")]
        [SerializeField, Range(0f, 0.2f)] private float schoolPitchStep = 0.05f;

        [Header("Celebraciones")]
        [Tooltip("Banco seguido, tiburon esquivado o medusa evitada.")]
        [SerializeField] private AudioClip praise;
        [SerializeField] private AudioClip missionEnd;
        [SerializeField] private AudioClip sessionEnd;

        private readonly AudioSource[] voices = new AudioSource[6];
        private int nextVoice;
        private int schoolTouches;

        private void Awake()
        {
            ambience.volume = 0f;

            for (int i = 0; i < voices.Length; i++)
            {
                var voice = new GameObject("Touch").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.dopplerLevel = 0f;
                voices[i] = voice;
            }
        }

        private void OnEnable()
        {
            manager.OnSchoolArriving += HandleSchoolArriving;
            manager.OnPraise += PlayPraise;
            manager.OnMissionEnded += PlayMissionEnd;
            manager.OnSessionFinished += PlaySessionEnd;
        }

        private void OnDisable()
        {
            manager.OnSchoolArriving -= HandleSchoolArriving;
            manager.OnPraise -= PlayPraise;
            manager.OnMissionEnded -= PlayMissionEnd;
            manager.OnSessionFinished -= PlaySessionEnd;
        }

        private void Update()
        {
            float fade = ambienceVolume / fadeSeconds * Time.unscaledDeltaTime;
            ambience.volume = Mathf.MoveTowards(ambience.volume, ambienceVolume * Intensity, fade);
        }

        /// <summary>Sonido de un contacto, desde el sitio en el que ha sido.</summary>
        public void PlayTouch(TargetObject target)
        {
            if (Intensity <= 0f) return;

            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;

            voice.transform.position = target.transform.position;
            voice.clip = target is Bubble ? bubblePop : fishTouch;
            voice.pitch = target.InSchool
                ? 1f + schoolTouches++ * schoolPitchStep
                : 1f + Random.Range(-pitchVariation, pitchVariation);
            voice.volume = touchVolume * Intensity;
            voice.Play();
        }

        private void HandleSchoolArriving() => schoolTouches = 0;
        private void PlayPraise(PraiseReason reason) => effects.PlayOneShot(praise, 0.6f * Intensity);
        private void PlayMissionEnd(int mission) => effects.PlayOneShot(missionEnd, 0.8f * Intensity);

        private void PlaySessionEnd(bool completed)
        {
            if (completed) effects.PlayOneShot(sessionEnd, 0.8f * Intensity);
        }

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
