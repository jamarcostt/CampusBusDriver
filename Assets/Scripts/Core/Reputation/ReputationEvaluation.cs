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

        /// <summary>Componente de estrés en zona roja (REP-07).</summary>
        public double StressComponent { get; }

        /// <summary>Componente del evento diario (REP-08).</summary>
        public double DailyEventComponent { get; }

        /// <summary>Cambio bruto antes de aplicar límites.</summary>
        public double RawDelta { get; }

        /// <summary>Cambio tras aplicar el límite por jornada (REP-09).</summary>
        public double ClampedDelta { get; }

        /// <summary>Reputación previa normalizada.</summary>
        public double PreviousReputation { get; }

        /// <summary>Reputación resultante tras la jornada.</summary>
        public double NewReputation { get; }

        /// <summary>
        /// Crea el resultado de la evaluación con componentes de estrés y evento diario nulos.
        /// </summary>
        public ReputationEvaluation(
            double passengerComponent,
            double incidentComponent,
            double rawDelta,
            double clampedDelta,
            double previousReputation,
            double newReputation)
            : this(
                passengerComponent,
                incidentComponent,
                0.0,
                0.0,
                rawDelta,
                clampedDelta,
                previousReputation,
                newReputation)
        {
        }

        /// <summary>
        /// Crea el resultado completo de la evaluación con los cuatro componentes.
        /// </summary>
        public ReputationEvaluation(
            double passengerComponent,
            double incidentComponent,
            double stressComponent,
            double dailyEventComponent,
            double rawDelta,
            double clampedDelta,
            double previousReputation,
            double newReputation)
        {
            PassengerComponent = passengerComponent;
            IncidentComponent = incidentComponent;
            StressComponent = stressComponent;
            DailyEventComponent = dailyEventComponent;
            RawDelta = rawDelta;
            ClampedDelta = clampedDelta;
            PreviousReputation = previousReputation;
            NewReputation = newReputation;
        }
    }
}
