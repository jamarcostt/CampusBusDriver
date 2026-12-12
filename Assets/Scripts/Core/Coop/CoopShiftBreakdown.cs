namespace CampusBusDriver.Core.Coop
{
    /// <summary>Estadisticas inmutables de un jugador al cerrar la jornada cooperativa.</summary>
    public readonly struct CoopPlayerShiftStats
    {
        /// <summary>Franja del jugador.</summary>
        public CoopPlayerSlot Slot { get; }

        /// <summary>Pasajeros transportados por el jugador.</summary>
        public int TransportedPassengers { get; }

        /// <summary>Pasajeros transportados en tiempo extra por el jugador.</summary>
        public int ExtraTimePassengers { get; }

        /// <summary>Incidentes registrados por el jugador.</summary>
        public int IncidentsCount { get; }

        /// <summary>Indica si el jugador completo su ciclo primario.</summary>
        public bool CompletedPrimaryCycle { get; }

        /// <summary>Paradas pendientes del jugador al cerrar la jornada.</summary>
        public int RemainingStops { get; }

        /// <summary>
        /// Crea las estadisticas de un jugador.
        /// </summary>
        public CoopPlayerShiftStats(
            CoopPlayerSlot slot,
            int transportedPassengers,
            int extraTimePassengers,
            int incidentsCount,
            bool completedPrimaryCycle,
            int remainingStops)
        {
            Slot = slot;
            TransportedPassengers = transportedPassengers;
            ExtraTimePassengers = extraTimePassengers;
            IncidentsCount = incidentsCount;
            CompletedPrimaryCycle = completedPrimaryCycle;
            RemainingStops = remainingStops;
        }
    }

    /// <summary>Desglose inmutable de la jornada cooperativa al finalizar.</summary>
    public readonly struct CoopShiftBreakdown
    {
        /// <summary>Indica si la jornada fue cooperativa.</summary>
        public bool IsCooperative { get; }

        /// <summary>Estadisticas del primer jugador.</summary>
        public CoopPlayerShiftStats Player1 { get; }

        /// <summary>Estadisticas del segundo jugador.</summary>
        public CoopPlayerShiftStats Player2 { get; }

        /// <summary>Total de pasajeros transportados por ambos jugadores.</summary>
        public int TotalTransported { get; }

        /// <summary>Objetivo de pasajeros de la jornada.</summary>
        public int Objective { get; }

        /// <summary>Total de incidentes de ambos jugadores.</summary>
        public int TotalIncidents { get; }

        /// <summary>
        /// Crea el desglose calculando los totales de transporte e incidentes.
        /// </summary>
        public CoopShiftBreakdown(
            bool isCooperative,
            CoopPlayerShiftStats player1,
            CoopPlayerShiftStats player2,
            int objective)
        {
            IsCooperative = isCooperative;
            Player1 = player1;
            Player2 = player2;
            Objective = objective;
            TotalTransported = player1.TransportedPassengers + player2.TransportedPassengers;
            TotalIncidents = player1.IncidentsCount + player2.IncidentsCount;
        }
    }
}
