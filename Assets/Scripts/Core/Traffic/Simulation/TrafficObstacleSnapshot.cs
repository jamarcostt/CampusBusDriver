namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Instantánea inmutable de un obstáculo externo en la calzada (por ejemplo, peatones o incidencias).
    /// </summary>
    public readonly struct TrafficObstacleSnapshot
    {
        public TrafficPoint3 Position { get; }
        public float RadiusMeters { get; }
        public float SpeedMps { get; }
        public bool IsActive { get; }
        public bool IsPedestrian { get; }

        public TrafficObstacleSnapshot(
            TrafficPoint3 position,
            float radiusMeters,
            float speedMps = 0f,
            bool isActive = true,
            bool isPedestrian = false)
        {
            Position = position;
            RadiusMeters = radiusMeters > 0f ? radiusMeters : 0f;
            SpeedMps = speedMps < 0f ? 0f : speedMps;
            IsActive = isActive;
            IsPedestrian = isPedestrian;
        }
    }
}
