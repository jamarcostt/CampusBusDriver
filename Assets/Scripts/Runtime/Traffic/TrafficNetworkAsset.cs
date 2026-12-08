using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Asset serializable que persiste el grafo compilado de la red vial de tráfico.
    /// </summary>
    [CreateAssetMenu(menuName = "CampusBusDriver/Traffic/Traffic Network Asset", fileName = "TrafficNetworkAsset")]
    public sealed class TrafficNetworkAsset : ScriptableObject
    {
        [Serializable]
        public struct SerializedTrafficLaneSample
        {
            public int sampleIndex;
            public Vector3 position;
            public Vector3 forwardXZ;
            public float laneWidthMeters;
            public float speedLimitKmh;
            public float distanceAlongLaneMeters;
        }

        [Serializable]
        public sealed class SerializedTrafficLane
        {
            public string laneId;
            public string trajectoryId;
            public string rawName;
            public TrafficDirectionKind direction;
            public int orderNumber;
            public string zoneName;
            public int laneCount;
            public TrafficRoadLayoutKind layoutKind;
            public float speedLimitKmh;
            public bool hasExplicitSpeedLimit;
            public int laneIndex;
            public int totalLanesInTrajectory;
            public bool isClosedLoop;
            public float totalLengthMeters;
            public SerializedTrafficLaneSample[] samples;
        }

        [Serializable]
        public sealed class SerializedTrafficTransition
        {
            public string fromLaneId;
            public int fromSampleIndex;
            public string toLaneId;
            public int toSampleIndex;
            public TrafficTransitionKind kind;
            public float distanceMeters;
            public float alignmentDotXZ;
            public SerializedTrafficLaneSample[] connectorSamples;
            public float curveLengthMeters;
        }

        [Serializable]
        public sealed class SerializedTrafficDiagnostic
        {
            public TrafficDiagnosticSeverity severity;
            public string code;
            public string trajectoryId;
            public string message;
        }

        [SerializeField] private SerializedTrafficLane[] _lanes = Array.Empty<SerializedTrafficLane>();
        [SerializeField] private SerializedTrafficTransition[] _transitions = Array.Empty<SerializedTrafficTransition>();
        [SerializeField] private SerializedTrafficDiagnostic[] _diagnostics = Array.Empty<SerializedTrafficDiagnostic>();

        public IReadOnlyList<SerializedTrafficLane> Lanes => _lanes ?? Array.Empty<SerializedTrafficLane>();
        public IReadOnlyList<SerializedTrafficTransition> Transitions => _transitions ?? Array.Empty<SerializedTrafficTransition>();
        public IReadOnlyList<SerializedTrafficDiagnostic> Diagnostics => _diagnostics ?? Array.Empty<SerializedTrafficDiagnostic>();

        public int LaneCount => _lanes != null ? _lanes.Length : 0;
        public int TransitionCount => _transitions != null ? _transitions.Length : 0;
        public int DiagnosticCount => _diagnostics != null ? _diagnostics.Length : 0;

        /// <summary>
        /// Puebla el ScriptableObject a partir de un grafo compilado de Core.
        /// </summary>
        public void ApplyFromCoreGraph(TrafficNetworkGraph graph)
        {
            if (graph == null)
            {
                _lanes = Array.Empty<SerializedTrafficLane>();
                _transitions = Array.Empty<SerializedTrafficTransition>();
                _diagnostics = Array.Empty<SerializedTrafficDiagnostic>();
                return;
            }

            IReadOnlyList<TrafficLaneDefinition> srcLanes = graph.Lanes;
            _lanes = new SerializedTrafficLane[srcLanes.Count];
            for (int i = 0; i < srcLanes.Count; i++)
            {
                TrafficLaneDefinition lane = srcLanes[i];
                _lanes[i] = new SerializedTrafficLane
                {
                    laneId = lane.LaneId,
                    trajectoryId = lane.TrajectoryId,
                    rawName = lane.Spec.RawName,
                    direction = lane.Spec.Direction,
                    orderNumber = lane.Spec.OrderNumber,
                    zoneName = lane.Spec.ZoneName,
                    laneCount = lane.Spec.LaneCount,
                    layoutKind = lane.Spec.LayoutKind,
                    speedLimitKmh = lane.Spec.SpeedLimitKmh,
                    hasExplicitSpeedLimit = lane.Spec.HasExplicitSpeedLimit,
                    laneIndex = lane.LaneIndex,
                    totalLanesInTrajectory = lane.TotalLanesInTrajectory,
                    isClosedLoop = lane.IsClosedLoop,
                    totalLengthMeters = lane.TotalLengthMeters,
                    samples = SerializeSamples(lane.Samples)
                };
            }

            IReadOnlyList<TrafficLaneTransition> srcTransitions = graph.Transitions;
            _transitions = new SerializedTrafficTransition[srcTransitions.Count];
            for (int i = 0; i < srcTransitions.Count; i++)
            {
                TrafficLaneTransition tr = srcTransitions[i];
                _transitions[i] = new SerializedTrafficTransition
                {
                    fromLaneId = tr.FromLaneId,
                    fromSampleIndex = tr.FromSampleIndex,
                    toLaneId = tr.ToLaneId,
                    toSampleIndex = tr.ToSampleIndex,
                    kind = tr.Kind,
                    distanceMeters = tr.DistanceMeters,
                    alignmentDotXZ = tr.AlignmentDotXZ,
                    connectorSamples = SerializeSamples(tr.ConnectorSamples),
                    curveLengthMeters = tr.CurveLengthMeters
                };
            }

            IReadOnlyList<TrafficValidationDiagnostic> srcDiagnostics = graph.Diagnostics;
            _diagnostics = new SerializedTrafficDiagnostic[srcDiagnostics.Count];
            for (int i = 0; i < srcDiagnostics.Count; i++)
            {
                TrafficValidationDiagnostic diag = srcDiagnostics[i];
                _diagnostics[i] = new SerializedTrafficDiagnostic
                {
                    severity = diag.Severity,
                    code = diag.Code,
                    trajectoryId = diag.TrajectoryId,
                    message = diag.Message
                };
            }
        }

        /// <summary>
        /// Reconstruye el grafo inmutable de Core a partir de los datos serializados.
        /// </summary>
        public TrafficNetworkGraph ToCoreGraph()
        {
            var lanes = new List<TrafficLaneDefinition>(LaneCount);
            if (_lanes != null)
            {
                for (int i = 0; i < _lanes.Length; i++)
                {
                    SerializedTrafficLane dto = _lanes[i];
                    if (dto == null || string.IsNullOrWhiteSpace(dto.laneId) || string.IsNullOrWhiteSpace(dto.trajectoryId))
                    {
                        continue;
                    }

                    var spec = new TrafficTrajectorySpec(
                        dto.rawName,
                        dto.direction,
                        dto.orderNumber,
                        dto.zoneName,
                        dto.laneCount,
                        dto.layoutKind,
                        dto.speedLimitKmh,
                        dto.hasExplicitSpeedLimit);

                    TrafficLaneSample[] samples = DeserializeSamples(dto.samples);

                    lanes.Add(new TrafficLaneDefinition(
                        dto.laneId,
                        dto.trajectoryId,
                        spec,
                        dto.laneIndex,
                        dto.totalLanesInTrajectory,
                        dto.isClosedLoop,
                        samples));
                }
            }

            var transitions = new List<TrafficLaneTransition>(TransitionCount);
            if (_transitions != null)
            {
                for (int i = 0; i < _transitions.Length; i++)
                {
                    SerializedTrafficTransition dto = _transitions[i];
                    if (dto == null || string.IsNullOrWhiteSpace(dto.fromLaneId) || string.IsNullOrWhiteSpace(dto.toLaneId))
                    {
                        continue;
                    }

                    TrafficLaneSample[] connectorSamples = DeserializeSamples(dto.connectorSamples);

                    transitions.Add(new TrafficLaneTransition(
                        dto.fromLaneId,
                        dto.fromSampleIndex,
                        dto.toLaneId,
                        dto.toSampleIndex,
                        dto.kind,
                        dto.distanceMeters,
                        dto.alignmentDotXZ,
                        connectorSamples,
                        dto.curveLengthMeters));
                }
            }

            var diagnostics = new List<TrafficValidationDiagnostic>(DiagnosticCount);
            if (_diagnostics != null)
            {
                for (int i = 0; i < _diagnostics.Length; i++)
                {
                    SerializedTrafficDiagnostic dto = _diagnostics[i];
                    if (dto == null)
                    {
                        continue;
                    }

                    diagnostics.Add(new TrafficValidationDiagnostic(
                        dto.severity,
                        dto.code,
                        dto.trajectoryId,
                        dto.message ?? string.Empty));
                }
            }

            return new TrafficNetworkGraph(lanes, transitions, diagnostics);
        }

        private static SerializedTrafficLaneSample[] SerializeSamples(IReadOnlyList<TrafficLaneSample> srcSamples)
        {
            if (srcSamples == null || srcSamples.Count == 0)
            {
                return Array.Empty<SerializedTrafficLaneSample>();
            }

            var serialized = new SerializedTrafficLaneSample[srcSamples.Count];
            for (int s = 0; s < srcSamples.Count; s++)
            {
                TrafficLaneSample sample = srcSamples[s];
                serialized[s] = new SerializedTrafficLaneSample
                {
                    sampleIndex = sample.SampleIndex,
                    position = new Vector3(sample.Position.X, sample.Position.Y, sample.Position.Z),
                    forwardXZ = new Vector3(sample.ForwardXZ.X, sample.ForwardXZ.Y, sample.ForwardXZ.Z),
                    laneWidthMeters = sample.LaneWidthMeters,
                    speedLimitKmh = sample.SpeedLimitKmh,
                    distanceAlongLaneMeters = sample.DistanceAlongLaneMeters
                };
            }

            return serialized;
        }

        private static TrafficLaneSample[] DeserializeSamples(SerializedTrafficLaneSample[] srcSamples)
        {
            if (srcSamples == null || srcSamples.Length == 0)
            {
                return Array.Empty<TrafficLaneSample>();
            }

            var samples = new TrafficLaneSample[srcSamples.Length];
            for (int s = 0; s < srcSamples.Length; s++)
            {
                SerializedTrafficLaneSample sd = srcSamples[s];
                samples[s] = new TrafficLaneSample(
                    sd.sampleIndex,
                    new TrafficPoint3(sd.position.x, sd.position.y, sd.position.z),
                    new TrafficPoint3(sd.forwardXZ.x, sd.forwardXZ.y, sd.forwardXZ.z),
                    sd.laneWidthMeters,
                    sd.speedLimitKmh,
                    sd.distanceAlongLaneMeters);
            }

            return samples;
        }
    }
}
