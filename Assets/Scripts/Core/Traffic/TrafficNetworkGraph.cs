using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Grafo completo de la red vial de tráfico compilada.
    /// </summary>
    public sealed class TrafficNetworkGraph
    {
        private readonly TrafficLaneDefinition[] _lanes;
        private readonly TrafficLaneTransition[] _transitions;
        private readonly TrafficValidationDiagnostic[] _diagnostics;
        private readonly Dictionary<string, TrafficLaneDefinition> _laneById;
        private readonly Dictionary<string, List<TrafficLaneTransition>> _outgoingByLaneId;
        private readonly Dictionary<string, List<TrafficLaneTransition>> _incomingByLaneId;

        public IReadOnlyList<TrafficLaneDefinition> Lanes => _lanes;
        public IReadOnlyList<TrafficLaneTransition> Transitions => _transitions;
        public IReadOnlyList<TrafficValidationDiagnostic> Diagnostics => _diagnostics;
        public int WarningCount { get; }
        public int ErrorCount { get; }

        public TrafficNetworkGraph(
            IEnumerable<TrafficLaneDefinition> lanes,
            IEnumerable<TrafficLaneTransition> transitions,
            IEnumerable<TrafficValidationDiagnostic> diagnostics)
        {
            _lanes = lanes != null ? new List<TrafficLaneDefinition>(lanes).ToArray() : Array.Empty<TrafficLaneDefinition>();
            _transitions = transitions != null ? new List<TrafficLaneTransition>(transitions).ToArray() : Array.Empty<TrafficLaneTransition>();
            _diagnostics = diagnostics != null ? new List<TrafficValidationDiagnostic>(diagnostics).ToArray() : Array.Empty<TrafficValidationDiagnostic>();

            _laneById = new Dictionary<string, TrafficLaneDefinition>(_lanes.Length, StringComparer.Ordinal);
            for (int i = 0; i < _lanes.Length; i++)
            {
                _laneById[_lanes[i].LaneId] = _lanes[i];
            }

            _outgoingByLaneId = new Dictionary<string, List<TrafficLaneTransition>>(StringComparer.Ordinal);
            _incomingByLaneId = new Dictionary<string, List<TrafficLaneTransition>>(StringComparer.Ordinal);

            for (int i = 0; i < _transitions.Length; i++)
            {
                TrafficLaneTransition tr = _transitions[i];
                if (!_outgoingByLaneId.TryGetValue(tr.FromLaneId, out List<TrafficLaneTransition> outgoing))
                {
                    outgoing = new List<TrafficLaneTransition>();
                    _outgoingByLaneId[tr.FromLaneId] = outgoing;
                }
                outgoing.Add(tr);

                if (!_incomingByLaneId.TryGetValue(tr.ToLaneId, out List<TrafficLaneTransition> incoming))
                {
                    incoming = new List<TrafficLaneTransition>();
                    _incomingByLaneId[tr.ToLaneId] = incoming;
                }
                incoming.Add(tr);
            }

            int warnings = 0;
            int errors = 0;
            for (int i = 0; i < _diagnostics.Length; i++)
            {
                if (_diagnostics[i].Severity == TrafficDiagnosticSeverity.Warning) warnings++;
                else if (_diagnostics[i].Severity == TrafficDiagnosticSeverity.Error) errors++;
            }

            WarningCount = warnings;
            ErrorCount = errors;
        }

        public bool TryGetLane(string laneId, out TrafficLaneDefinition lane)
        {
            if (string.IsNullOrEmpty(laneId))
            {
                lane = null;
                return false;
            }

            return _laneById.TryGetValue(laneId, out lane);
        }

        public IReadOnlyList<TrafficLaneTransition> GetOutgoingTransitions(string laneId)
        {
            if (!string.IsNullOrEmpty(laneId) && _outgoingByLaneId.TryGetValue(laneId, out List<TrafficLaneTransition> list))
            {
                return list;
            }

            return Array.Empty<TrafficLaneTransition>();
        }

        public IReadOnlyList<TrafficLaneTransition> GetIncomingTransitions(string laneId)
        {
            if (!string.IsNullOrEmpty(laneId) && _incomingByLaneId.TryGetValue(laneId, out List<TrafficLaneTransition> list))
            {
                return list;
            }

            return Array.Empty<TrafficLaneTransition>();
        }

        public TrafficLaneRole GetLaneRole(string laneId)
        {
            if (!TryGetLane(laneId, out TrafficLaneDefinition lane))
            {
                return TrafficLaneRole.AfluenteDisconnected;
            }

            if (lane.Spec.Direction == TrafficDirectionKind.Rotonda || lane.IsClosedLoop)
            {
                return TrafficLaneRole.Roundabout;
            }

            if (lane.Spec.Direction == TrafficDirectionKind.Ida || lane.Spec.Direction == TrafficDirectionKind.Vuelta)
            {
                return TrafficLaneRole.MainRoad;
            }

            bool hasIncoming = HasNonLoopTransition(GetIncomingTransitions(laneId));
            bool hasOutgoing = HasNonLoopTransition(GetOutgoingTransitions(laneId));

            if (hasIncoming && hasOutgoing)
            {
                return TrafficLaneRole.AfluenteTransitConnector;
            }

            if (hasIncoming)
            {
                return TrafficLaneRole.AfluenteExitSink;
            }

            if (hasOutgoing)
            {
                return TrafficLaneRole.AfluenteEntrySource;
            }

            return TrafficLaneRole.AfluenteDisconnected;
        }

        public bool CanSpawnAtLaneStart(string laneId)
        {
            return GetLaneRole(laneId) == TrafficLaneRole.AfluenteEntrySource;
        }

        public bool CanDespawnAtLaneEnd(string laneId)
        {
            return GetLaneRole(laneId) == TrafficLaneRole.AfluenteExitSink;
        }

        private static bool HasNonLoopTransition(IReadOnlyList<TrafficLaneTransition> transitions)
        {
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].Kind != TrafficTransitionKind.RoundaboutLoop)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
