namespace CampusBusDriver.Core.Stops
{
    /// <summary>
    /// Resultado inmutable de evaluar una visita a parada.
    /// </summary>
    public readonly struct StopVisitResult
    {
        /// <summary>Índice de la parada visitada.</summary>
        public int StopIndex { get; }

        /// <summary>Veredictos acumulados durante la visita.</summary>
        public StopVerdicts Verdicts { get; }

        /// <summary>Indica si la visita fue considerada buena.</summary>
        public bool IsGood => (Verdicts & StopVerdicts.Good) != 0;

        /// <summary>
        /// Crea el resultado de la visita.
        /// </summary>
        public StopVisitResult(int stopIndex, StopVerdicts verdicts)
        {
            StopIndex = stopIndex;
            Verdicts = verdicts;
        }

        /// <summary>Indica si el resultado contiene el veredicto indicado.</summary>
        public bool Has(StopVerdicts verdict) => (Verdicts & verdict) != 0;
    }
}
