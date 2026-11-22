namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Agrupa todas las secciones de configuración del gameplay del MVP 1.
    /// </summary>
    public sealed class GameplayTuning
    {
        /// <summary>Configuración de reputación.</summary>
        public ReputationTuning Reputation { get; }

        /// <summary>Configuración de incidentes.</summary>
        public IncidentTuning Incidents { get; }

        /// <summary>Configuración de pasajeros.</summary>
        public PassengerTuning Passengers { get; }

        /// <summary>Configuración de la jornada.</summary>
        public ShiftTuning Shift { get; }

        /// <summary>Configuración de las paradas.</summary>
        public StopTuning Stops { get; }

        /// <summary>
        /// Crea el agregado de configuración usando los valores de parada por defecto.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift)
            : this(reputation, incidents, passengers, shift, StopTuning.Default)
        {
        }

        /// <summary>
        /// Crea el agregado de configuración a partir de sus cinco secciones.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift,
            StopTuning stops)
        {
            // Todas las secciones son tipos valor, por lo que no pueden ser nulas.
            Reputation = reputation;
            Incidents = incidents;
            Passengers = passengers;
            Shift = shift;
            Stops = stops;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static GameplayTuning Default => new GameplayTuning(
            reputation: ReputationTuning.Default,
            incidents: IncidentTuning.Default,
            passengers: PassengerTuning.Default,
            shift: ShiftTuning.Default,
            stops: StopTuning.Default);
    }
}
