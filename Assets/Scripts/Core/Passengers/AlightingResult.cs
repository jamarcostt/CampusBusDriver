namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Resultado inmutable de un desembarque.
    /// </summary>
    public readonly struct AlightingResult
    {
        /// <summary>Pasajeros que bajaron.</summary>
        public int AlightedCount { get; }

        /// <summary>Pasajeros que permanecen a bordo.</summary>
        public int RemainingOnBoard { get; }

        /// <summary>
        /// Crea el resultado del desembarque.
        /// </summary>
        public AlightingResult(int alightedCount, int remainingOnBoard)
        {
            AlightedCount = alightedCount;
            RemainingOnBoard = remainingOnBoard;
        }
    }
}
