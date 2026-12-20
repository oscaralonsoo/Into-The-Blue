using System;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Dibujos y locucion de cada texto que ve el paciente. El texto es corto porque lo explica el dibujo;
    /// la voz dice la frase completa de 'spoken'. Para grabarla: leer 'spoken' y arrastrar el audio a 'clip'.
    /// El texto debe ser identico al que se muestra: si cambia en el codigo, hay que cambiarlo tambien aqui.
    /// </summary>
    [CreateAssetMenu(fileName = "VoiceLines", menuName = "IntoTheBlue/Voice Lines")]
    public class VoiceLines : ScriptableObject
    {
        [Serializable]
        public class Line
        {
            [TextArea] public string text;
            [Tooltip("Se van alternando.")]
            public Sprite[] pictures;
            [Tooltip("Sale durante el juego: mas pequeno y mas abajo.")]
            public bool duringPlay;
            [Tooltip("Felicitacion: aparece con un pequeno bote.")]
            public bool praise;
            [Tooltip("Frase completa que tiene que decir la grabacion.")]
            [TextArea] public string spoken;
            public AudioClip clip;
        }

        [SerializeField] private List<Line> lines = new List<Line>();

        public Line Find(string text) => lines.Find(line => line.text == text);
    }
}
