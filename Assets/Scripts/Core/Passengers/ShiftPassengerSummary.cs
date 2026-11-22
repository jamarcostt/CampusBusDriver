namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Resumen inmutable del ciclo de pasajeros al final de una jornada.
    /// </summary>
    public readonly struct ShiftPassengerSummary
    {
        /// <summary>Total de pasajeros generados.</summary>
        public int TotalGenerated { get; }

        /// <summary>Objetivo de pasajeros de la jornada.</summary>
        public int Objective { get; }

        /// <summary>Pasajeros transportados hasta su destino.</summary>
        public int Transported { get; }

        /// <summary>Pasajeros generados que no fueron transportados.</summary>
        public int NotTransported { get; }

        /// <summary>Pasajeros que siguen a bordo al terminar.</summary>
        public int StillOnBoard { get; }

        /// <summary>Pasajeros que siguen esperando en alguna parada.</summary>
        public int StillWaiting { get; }

        /// <summary>Indica si se alcanzó el objetivo.</summary>
        public bool ObjectiveMet { get; }

        /// <summary>
        /// Crea el resumen del ciclo de pasajeros.
        /// </summary>
        public ShiftPassengerSummary(
            int totalGenerated,
            int objective,
            int transported,
            int notTransported,
            int stillOnBoard,
            int stillWaiting,
            bool objectiveMet)
        {
            TotalGenerated = totalGenerated;
            Objective = objective;
            Transported = transported;
            NotTransported = notTransported;
            StillOnBoard = stillOnBoard;
            StillWaiting = stillWaiting;
            ObjectiveMet = objectiveMet;
        }
    }
}
