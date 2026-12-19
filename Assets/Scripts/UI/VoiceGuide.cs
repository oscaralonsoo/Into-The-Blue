using TMPro;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>Lee en voz alta el texto de instrucciones cada vez que cambia (ver VoiceLines).</summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceGuide : MonoBehaviour
    {
        [SerializeField] private SessionManager manager;
        [SerializeField] private TMP_Text text;
        [SerializeField] private VoiceLines lines;

        private AudioSource source;
        private string lastText = "";

        private void Awake() => source = GetComponent<AudioSource>();

        private void LateUpdate()
        {
            if (text.text == lastText) return;
            lastText = text.text;

            AudioClip clip = manager.Config != null && manager.Config.session.voice ? lines.Find(lastText)?.clip : null;

            // Un texto vacio solo significa que se quita el cartel: la frase en curso termina.
            if (clip == null && lastText == "") return;

            source.Stop();
            source.clip = clip;
            if (clip != null) source.Play();
        }
    }
}
