using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Trayectoria cruda de entrada (puntos de spline y datos opcionales de vía dual / secciones).
    /// </summary>
    public sealed class TrafficRawTrajectory
    {
        private readonly TrafficPoint3[] _points;
        private readonly TrafficRoadCrossSection[] _crossSections;

        public string TrajectoryId { get; }
        public TrafficTrajectorySpec Spec { get; }
        public IReadOnlyList<TrafficPoint3> Points => _points;
        public IReadOnlyList<TrafficRoadCrossSection> CrossSections => _crossSections;

        public bool HasDualTracks { get; }
        public float LeftTrackCenterOffset { get; }
        public float LeftTrackWidth { get; }
        public float RightTrackCenterOffset { get; }
        public float RightTrackWidth { get; }

        public TrafficRawTrajectory(
            string trajectoryId,
            TrafficTrajectorySpec spec,
            IEnumerable<TrafficPoint3> points,
            IEnumerable<TrafficRoadCrossSection> crossSections = null,
            bool hasDualTracks = false,
            float leftTrackCenterOffset = 0f,
            float leftTrackWidth = 3.2f,
            float rightTrackCenterOffset = 0f,
            float rightTrackWidth = 3.2f)
        {
            if (string.IsNullOrWhiteSpace(trajectoryId))
            {
                throw new ArgumentException("El identificador de la trayectoria no puede estar vacío.", nameof(trajectoryId));
            }

            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            TrajectoryId = trajectoryId;
            _points = new List<TrafficPoint3>(points).ToArray();
            _crossSections = crossSections != null
                ? new List<TrafficRoadCrossSection>(crossSections).ToArray()
                : Array.Empty<TrafficRoadCrossSection>();

            HasDualTracks = hasDualTracks;
            LeftTrackCenterOffset = leftTrackCenterOffset;
            LeftTrackWidth = leftTrackWidth > 0f ? leftTrackWidth : 3.2f;
            RightTrackCenterOffset = rightTrackCenterOffset;
            RightTrackWidth = rightTrackWidth > 0f ? rightTrackWidth : 3.2f;
        }
    }
}
