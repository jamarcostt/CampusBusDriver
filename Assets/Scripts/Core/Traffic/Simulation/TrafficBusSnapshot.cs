namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Instantánea inmutable de la pose, velocidad y dimensiones del autobús del jugador.
    /// </summary>
    public readonly struct TrafficBusSnapshot
    {
        public bool IsValid { get; }
        public TrafficPoint3 Position { get; }
        public TrafficPoint3 ForwardXZ { get; }
        public float SpeedMps { get; }
        public float WidthMeters { get; }
        public float LengthMeters { get; }
        public bool IsStopped { get; }

        public static TrafficBusSnapshot Invalid => new TrafficBusSnapshot(
            false,
            TrafficPoint3.Zero,
            new TrafficPoint3(0f, 0f, 1f),
            0f);

        public TrafficBusSnapshot(
            bool isValid,
            TrafficPoint3 position,
            TrafficPoint3 forwardXZ,
            float speedMps,
            float widthMeters = 2.05f,
            float lengthMeters = 8.20f,
            bool isStopped = false)
        {
            IsValid = isValid;
            Position = position;
            TrafficPoint3 normFwd = forwardXZ.NormalizedXZ();
            ForwardXZ = normFwd.LengthSquared > 1e-6f ? normFwd : new TrafficPoint3(0f, 0f, 1f);
            SpeedMps = speedMps < 0f ? 0f : speedMps;
            WidthMeters = widthMeters > 0f ? widthMeters : 2.05f;
            LengthMeters = lengthMeters > 0f ? lengthMeters : 8.20f;
            IsStopped = isStopped || SpeedMps <= 0.15f;
        }
    }
}
