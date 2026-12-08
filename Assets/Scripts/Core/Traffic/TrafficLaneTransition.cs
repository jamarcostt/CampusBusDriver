using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Transición dirigida entre dos carriles dentro del grafo de tráfico.
    /// </summary>
    public sealed class TrafficLaneTransition
    {
        private readonly TrafficLaneSample[] _connectorSamples;

        public string FromLaneId { get; }
        public int FromSampleIndex { get; }
        public string ToLaneId { get; }
        public int ToSampleIndex { get; }
        public TrafficTransitionKind Kind { get; }
        public float DistanceMeters { get; }
        public float AlignmentDotXZ { get; }
        public IReadOnlyList<TrafficLaneSample> ConnectorSamples => _connectorSamples;
        public float CurveLengthMeters { get; }

        public TrafficLaneTransition(
            string fromLaneId,
            int fromSampleIndex,
            string toLaneId,
            int toSampleIndex,
            TrafficTransitionKind kind,
            float distanceMeters,
            float alignmentDotXZ,
            IEnumerable<TrafficLaneSample> connectorSamples = null,
            float curveLengthMeters = 0f)
        {
            if (string.IsNullOrWhiteSpace(fromLaneId))
            {
                throw new ArgumentException("El carril origen no puede estar vacío.", nameof(fromLaneId));
            }

            if (string.IsNullOrWhiteSpace(toLaneId))
            {
                throw new ArgumentException("El carril destino no puede estar vacío.", nameof(toLaneId));
            }

            FromLaneId = fromLaneId;
            FromSampleIndex = fromSampleIndex;
            ToLaneId = toLaneId;
            ToSampleIndex = toSampleIndex;
            Kind = kind;
            DistanceMeters = distanceMeters < 0f ? 0f : distanceMeters;
            AlignmentDotXZ = alignmentDotXZ;
            _connectorSamples = connectorSamples == null
                ? Array.Empty<TrafficLaneSample>()
                : new List<TrafficLaneSample>(connectorSamples).ToArray();
            CurveLengthMeters = curveLengthMeters < 0f ? 0f : curveLengthMeters;
        }
    }
}
