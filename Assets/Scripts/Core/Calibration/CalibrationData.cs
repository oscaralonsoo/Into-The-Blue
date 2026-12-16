using System;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Rango del paciente de la sesion actual, siempre en altura de MUNDO (metros).
    /// Lo construye CalibrationService a partir de CrouchCalibration (modo A) o HandCalibration (modos B y C).
    ///  - highY: punto alto del rango (1 en la escala normalizada).
    ///  - lowY: punto mas bajo que alcanza el paciente (0 en la escala normalizada).
    /// Todo el juego trabaja con alturas 0-1 y convierte a metros solo aqui.
    /// </summary>
    [Serializable]
    public class CalibrationData
    {
        public const float MinRange = 0.1f;

        public float lowY = 0.4f;
        public float highY = 1.8f;

        /// <summary>Altura de la cabeza con el paciente de pie, en metros de mundo. Se mide en todos los modos.</summary>
        public float standingHeadY = 1.6f;

        public CalibrationData() { }

        public CalibrationData(float lowY, float highY, float standingHeadY)
        {
            this.lowY = lowY;
            this.highY = highY;
            this.standingHeadY = standingHeadY;
        }

        /// <summary>False si el rango es demasiado pequeno para que las alturas tengan sentido.</summary>
        public bool IsValid => highY - lowY >= MinRange;

        /// <summary>Valores razonables para probar en el editor sin calibrar.</summary>
        public static CalibrationData Default => new CalibrationData();

        public float HeightToWorldY(float normalizedHeight) =>
            Mathf.Lerp(lowY, highY, Mathf.Clamp01(normalizedHeight));

        public float WorldYToHeight(float worldY) =>
            Mathf.InverseLerp(lowY, highY, worldY);
    }
}