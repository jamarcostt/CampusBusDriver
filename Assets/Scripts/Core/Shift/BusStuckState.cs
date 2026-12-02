namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Estado inmutable de detección de atasco del autobús.
    /// </summary>
    public readonly struct BusStuckState
    {
        /// <summary>Indica si el autobús se encuentra actualmente atascado.</summary>
        public bool IsStuck { get; }

        /// <summary>Duración acumulada en segundos de la condición de atasco activa.</summary>
        public float StuckDurationSeconds { get; }

        /// <summary>Motivo del atasco detectado.</summary>
        public BusStuckReason Reason { get; }

        /// <summary>Estado por defecto cuando el autobús no está atascado.</summary>
        public static BusStuckState NotStuck => new BusStuckState(false, 0f, BusStuckReason.None);

        /// <summary>
        /// Crea un nuevo estado de atasco.
        /// </summary>
        public BusStuckState(bool isStuck, float stuckDurationSeconds, BusStuckReason reason)
        {
            IsStuck = isStuck;
            StuckDurationSeconds = stuckDurationSeconds;
            Reason = reason;
        }
    }
}
