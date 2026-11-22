namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Resultado inmutable de un embarque.
    /// </summary>
    public readonly struct BoardingResult
    {
        /// <summary>Desenlace del embarque.</summary>
        public BoardingOutcome Outcome { get; }

        /// <summary>Pasajeros que subieron.</summary>
        public int BoardedCount { get; }

        /// <summary>Pasajeros que permanecen en espera en la parada.</summary>
        public int RemainingWaiting { get; }

        /// <summary>
        /// Crea el resultado del embarque.
        /// </summary>
        public BoardingResult(BoardingOutcome outcome, int boardedCount, int remainingWaiting)
        {
            Outcome = outcome;
            BoardedCount = boardedCount;
            RemainingWaiting = remainingWaiting;
        }
    }
}
