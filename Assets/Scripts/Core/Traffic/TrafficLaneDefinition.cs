using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Definición inmutable de un carril compilado perteneciente a una trayectoria.
    /// </summary>
    public sealed class TrafficLaneDefinition
    {
        private readonly TrafficLaneSample[] _samples;

        public string LaneId { get; }
        public string TrajectoryId { get; }
        public TrafficTrajectorySpec Spec { get; }
        public int LaneIndex { get; }
        public int TotalLanesInTrajectory { get; }
        public bool IsClosedLoop { get; }
        public float TotalLengthMeters { get; }
        public IReadOnlyList<TrafficLaneSample> Samples => _samples;

        public TrafficLaneDefinition(
            string laneId,
            string trajectoryId,
            TrafficTrajectorySpec spec,
            int laneIndex,
            int totalLanesInTrajectory,
            bool isClosedLoop,
            IEnumerable<TrafficLaneSample> samples)
        {
            if (string.IsNullOrWhiteSpace(laneId))
            {
                throw new ArgumentException("El identificador del carril no puede estar vacío.", nameof(laneId));
            }

            if (string.IsNullOrWhiteSpace(trajectoryId))
            {
                throw new ArgumentException("El identificador de trayectoria no puede estar vacío.", nameof(trajectoryId));
            }

            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (samples is null)
            {
                throw new ArgumentNullException(nameof(samples));
            }

            LaneId = laneId;
            TrajectoryId = trajectoryId;
            LaneIndex = laneIndex < 0 ? 0 : laneIndex;
            TotalLanesInTrajectory = totalLanesInTrajectory < 1 ? 1 : totalLanesInTrajectory;
            IsClosedLoop = isClosedLoop;
            _samples = new List<TrafficLaneSample>(samples).ToArray();

            float totalLen = 0f;
            if (_samples.Length > 0)
            {
                totalLen = _samples[_samples.Length - 1].DistanceAlongLaneMeters;
                if (isClosedLoop && _samples.Length > 1)
                {
                    totalLen += TrafficPoint3.Distance(_samples[_samples.Length - 1].Position, _samples[0].Position);
                }
            }

            TotalLengthMeters = totalLen;
        }
    }
}
