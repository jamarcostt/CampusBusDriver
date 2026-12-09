using System;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Especificación semántica extraída del nombre de una trayectoria de tráfico.
    /// </summary>
    public sealed class TrafficTrajectorySpec
    {
        public string RawName { get; }
        public TrafficDirectionKind Direction { get; }
        public int OrderNumber { get; }
        public string ZoneName { get; }
        public int LaneCount { get; }
        public TrafficRoadLayoutKind LayoutKind { get; }
        public float SpeedLimitKmh { get; }
        public bool HasExplicitSpeedLimit { get; }
        public bool IsClosedLoop => Direction == TrafficDirectionKind.Rotonda;

        public TrafficTrajectorySpec(
            string rawName,
            TrafficDirectionKind direction,
            int orderNumber,
            string zoneName,
            int laneCount,
            TrafficRoadLayoutKind layoutKind,
            float speedLimitKmh,
            bool hasExplicitSpeedLimit)
        {
            RawName = rawName ?? string.Empty;
            Direction = direction;
            OrderNumber = orderNumber < 0 ? 0 : orderNumber;
            ZoneName = string.IsNullOrWhiteSpace(zoneName) ? "SinZona" : zoneName;
            LaneCount = laneCount < 1 ? 1 : laneCount;
            LayoutKind = layoutKind;
            SpeedLimitKmh = Math.Max(10f, Math.Min(120f, speedLimitKmh));
            HasExplicitSpeedLimit = hasExplicitSpeedLimit;
        }
    }
}
