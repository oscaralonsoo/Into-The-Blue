namespace IntoTheBlue
{
    /// <summary>
    /// Cuenta repeticiones: bajar y volver a subir al menos 'minTravel' del rango calibrado.
    /// Trabaja con la profundidad: 0 = de pie, 1 = minimo calibrado.
    /// </summary>
    public class RepetitionCounter
    {
        private readonly float minTravel;
        private bool goingDown;
        private float high;
        private float low;
        private float lowTime;

        public RepetitionCounter(float minTravel)
        {
            this.minTravel = minTravel;
            Reset();
        }

        public void Reset()
        {
            goingDown = false;
            high = float.MaxValue;
        }

        /// <summary>True cuando se completa una repeticion: devuelve su punto mas bajo y cuando fue.</summary>
        public bool Add(float depth, float time, out float lowestDepth, out float lowestTime)
        {
            lowestDepth = low;
            lowestTime = lowTime;

            if (!goingDown)
            {
                if (depth < high) high = depth;
                if (depth - high < minTravel) return false;

                goingDown = true;
                low = depth;
                lowTime = time;
                return false;
            }

            if (depth > low)
            {
                low = depth;
                lowTime = time;
            }
            if (low - depth < minTravel) return false;

            goingDown = false;
            high = depth;
            return true;
        }
    }
}
