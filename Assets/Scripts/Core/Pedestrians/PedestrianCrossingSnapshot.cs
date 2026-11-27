namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Fotografía inmutable del estado actual de un peatón en un paso de cebra (JUG-16).
    /// </summary>
    public readonly struct PedestrianCrossingSnapshot
    {
        /// <summary>Fase actual del ciclo de cruce.</summary>
        public PedestrianCrossingPhase Phase { get; }

        /// <summary>Progreso normalizado sobre la longitud del cruce en el rango [0, 1].</summary>
        public double Progress01 { get; }

        /// <summary>Indica si el desplazamiento se dirige hacia el extremo 1.0 (true) o hacia 0.0 (false).</summary>
        public bool MovingToEnd { get; }

        /// <summary>Número acumulado de atropellos sufridos por este peatón.</summary>
        public int RunOverCount { get; }

        /// <summary>
        /// Crea una fotografía inmutable del estado del peatón en cruce.
        /// </summary>
        public PedestrianCrossingSnapshot(
            PedestrianCrossingPhase phase,
            double progress01,
            bool movingToEnd,
            int runOverCount)
        {
            Phase = phase;
            Progress01 = progress01;
            MovingToEnd = movingToEnd;
            RunOverCount = runOverCount;
        }
    }
}
