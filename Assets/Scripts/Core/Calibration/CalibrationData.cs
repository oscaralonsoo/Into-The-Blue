using System;
using UnityEngine;

namespace IntoTheBlue
{
    /// <summary>
    /// Rango del paciente de la sesion actual, siempre en altura de MUNDO (metros).
    /// Lo construye CalibrationService a partir de CrouchCalibration (modo A) o HandCalibration (modos B y C).
    ///  - highY: punto alto del rango (1 en la escala normalizada).
    ///  - restY: de pie y relajado. Manos: brazo caido (0.5 en la escala). Cabeza: igual que highY.
    ///  - lowY: punto mas bajo que alcanza el paciente (0 en la escala normalizada).
    /// Todo el juego trabaja con alturas 0-1 y convierte a metros solo aqui.
    /// </summary>
    [Serializable]
    public class CalibrationData
    {
        public const float MinRange = 0.1f;

        public float lowY = 0.4f;
        public float restY = 0.75f;
        public float highY = 1.5f;

        /// <summary>Altura de la cabeza con el paciente de pie, en metros de mundo. Se mide en todos los modos.</summary>
        public float standingHeadY = 1.6f;

        public CalibrationData() { }

        public CalibrationData(float lowY, float restY, float highY, float standingHeadY)
        {
            this.lowY = lowY;
            this.restY = restY;
            this.highY = highY;
            this.standingHeadY = standingHeadY;
        }

        /// <summary>False si el rango es demasiado pequeno para que las alturas tengan sentido.</summary>
        public bool IsValid => restY - lowY >= MinRange;

        /// <summary>Valores razonables para probar en el editor sin calibrar.</summary>
        public static CalibrationData Default => new CalibrationData();

        /// <summary>
        /// Cabeza: de 0 (agachado) a 1 (de pie). Manos: de 0 a 0.5 hay que agacharse y de 0.5 a 1 hay que
        /// estar de pie y levantar el brazo.
        /// </summary>
        public float HeightToWorldY(float normalizedHeight)
        {
            float h = Mathf.Clamp01(normalizedHeight);
            if (restY >= highY) return Mathf.Lerp(lowY, highY, h);
            return h < 0.5f ? Mathf.Lerp(lowY, restY, h * 2f) : Mathf.Lerp(restY, highY, h * 2f - 1f);
        }

        /// <summary>Cuanto se ha bajado: 0 = de pie (o por encima), 1 = minimo calibrado.</summary>
        public float WorldYToDepth(float worldY) => Mathf.InverseLerp(restY, lowY, worldY);
    }
}