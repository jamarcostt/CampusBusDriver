namespace CampusBusDriver.Core.Reputation
{
    /// <summary>
    /// Resultado inmutable de evaluar la reputación de una jornada.
    /// </summary>
    public readonly struct ReputationEvaluation
    {
        /// <summary>Componente de pasajeros.</summary>
        public double PassengerComponent { get; }

        /// <summary>Componente de incidentes.</summary>
        public double IncidentComponent { get; }

        /// <summary>Cambio bruto antes de aplicar límites.</summary>
        public double RawDelta { get; }

        /// <summary>Cambio tras aplicar el límite por jornada (REP-09).</summary>
        public double ClampedDelta { get; }

        /// <summary>Reputación previa normalizada.</summary>
        public double PreviousReputation { get; }

        /// <summary>Reputación resultante tras la jornada.</summary>
        public double NewReputation { get; }

        /// <summary>
        /// Crea el resultado de la evaluación.
        /// </summary>
        public ReputationEvaluation(
            double passengerComponent,
            double incidentComponent,
            double rawDelta,
            double clampedDelta,
            double previousReputation,
            double newReputation)
        {
            PassengerComponent = passengerComponent;
            IncidentComponent = incidentComponent;
            RawDelta = rawDelta;
            ClampedDelta = clampedDelta;
            PreviousReputation = previousReputation;
            NewReputation = newReputation;
        }
    }
}
