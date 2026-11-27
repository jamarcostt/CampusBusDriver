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

        /// <summary>Configuración del sistema de estrés.</summary>
        public StressTuning Stress { get; }

        /// <summary>Configuración del sistema de claxon.</summary>
        public HornTuning Horn { get; }

        /// <summary>Configuración de peatones en cruces y pasajeros caminando.</summary>
        public PedestrianTuning Pedestrians { get; }

        /// <summary>Configuración del sistema económico y mejoras.</summary>
        public EconomyTuning Economy { get; }

        /// <summary>
        /// Crea el agregado de configuración usando los valores de parada, estrés, claxon, peatones y economía por defecto.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift)
            : this(
                reputation,
                incidents,
                passengers,
                shift,
                StopTuning.Default,
                StressTuning.Default,
                HornTuning.Default,
                PedestrianTuning.Default,
                EconomyTuning.Default)
        {
        }

        /// <summary>
        /// Crea el agregado de configuración usando los valores de estrés, claxon, peatones y economía por defecto.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift,
            StopTuning stops)
            : this(
                reputation,
                incidents,
                passengers,
                shift,
                stops,
                StressTuning.Default,
                HornTuning.Default,
                PedestrianTuning.Default,
                EconomyTuning.Default)
        {
        }

        /// <summary>
        /// Crea el agregado de configuración usando los valores de peatones y economía por defecto.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift,
            StopTuning stops,
            StressTuning stress,
            HornTuning horn)
            : this(
                reputation,
                incidents,
                passengers,
                shift,
                stops,
                stress,
                horn,
                PedestrianTuning.Default,
                EconomyTuning.Default)
        {
        }

        /// <summary>
        /// Crea el agregado de configuración usando los valores de economía por defecto.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift,
            StopTuning stops,
            StressTuning stress,
            HornTuning horn,
            PedestrianTuning pedestrians)
            : this(
                reputation,
                incidents,
                passengers,
                shift,
                stops,
                stress,
                horn,
                pedestrians,
                EconomyTuning.Default)
        {
        }

        /// <summary>
        /// Crea el agregado de configuración a partir de todas sus secciones.
        /// </summary>
        public GameplayTuning(
            ReputationTuning reputation,
            IncidentTuning incidents,
            PassengerTuning passengers,
            ShiftTuning shift,
            StopTuning stops,
            StressTuning stress,
            HornTuning horn,
            PedestrianTuning pedestrians,
            EconomyTuning economy)
        {
            // Todas las secciones son tipos valor, por lo que no pueden ser nulas.
            Reputation = reputation;
            Incidents = incidents;
            Passengers = passengers;
            Shift = shift;
            Stops = stops;
            Stress = stress;
            Horn = horn;
            Pedestrians = pedestrians;
            Economy = economy;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static GameplayTuning Default => new GameplayTuning(
            reputation: ReputationTuning.Default,
            incidents: IncidentTuning.Default,
            passengers: PassengerTuning.Default,
            shift: ShiftTuning.Default,
            stops: StopTuning.Default,
            stress: StressTuning.Default,
            horn: HornTuning.Default,
            pedestrians: PedestrianTuning.Default,
            economy: EconomyTuning.Default);
    }
}
