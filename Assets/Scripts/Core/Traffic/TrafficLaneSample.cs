namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Muestra geométrica y operativa de un carril compilado.
    /// </summary>
    public readonly struct TrafficLaneSample
    {
        public int SampleIndex { get; }
        public TrafficPoint3 Position { get; }
        public TrafficPoint3 ForwardXZ { get; }
        public float LaneWidthMeters { get; }
        public float SpeedLimitKmh { get; }
        public float DistanceAlongLaneMeters { get; }

        public TrafficLaneSample(
            int sampleIndex,
            TrafficPoint3 position,
            TrafficPoint3 forwardXZ,
            float laneWidthMeters,
            float speedLimitKmh,
            float distanceAlongLaneMeters)
        {
            SampleIndex = sampleIndex;
            Position = position;
            ForwardXZ = forwardXZ.NormalizedXZ();
            LaneWidthMeters = laneWidthMeters < 0f ? 0f : laneWidthMeters;
            SpeedLimitKmh = speedLimitKmh;
            DistanceAlongLaneMeters = distanceAlongLaneMeters < 0f ? 0f : distanceAlongLaneMeters;
        }
    }
}
