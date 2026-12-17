using System;
using System.Collections.Generic;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Locucion de cada texto de instrucciones. Para grabar una frase: buscar su texto en la lista
    /// y arrastrar el audio. Sin audio, la frase se queda solo en texto.
    /// El texto debe ser identico al que se muestra: si cambia en el codigo, la grabacion antigua deja de sonar.
    /// </summary>
    [CreateAssetMenu(fileName = "VoiceLines", menuName = "IntoTheBlue/Voice Lines")]
    public class VoiceLines : ScriptableObject
    {
        [Serializable]
        public class Line
        {
            [TextArea] public string text;
            public AudioClip clip;
        }

        [SerializeField] private List<Line> lines = new List<Line>();

        public AudioClip Find(string text) => lines.Find(line => line.text == text)?.clip;
    }
}
