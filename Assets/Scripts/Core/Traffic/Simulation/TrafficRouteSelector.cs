using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Selector de rutas desacoplado para decidir salidas de rotonda, bifurcaciones,
    /// desvíos afluentes y repartos equilibrados.
    /// </summary>
    public sealed class TrafficRouteSelector
    {
        private readonly TrafficNetworkGraph _graph;
        private readonly TrafficPathEvaluator _pathEvaluator;
        private readonly List<TrafficLaneTransition> _candidateBuffer = new List<TrafficLaneTransition>(8);
        private readonly List<float> _weightBuffer = new List<float>(8);
        private readonly List<(TrafficLaneTransition Tr, float TrigDist, float Prob)> _branchBuffer = new List<(TrafficLaneTransition, float, float)>(4);
        private readonly List<TrafficLaneTransition> _tieBuffer = new List<TrafficLaneTransition>(4);

        public TrafficRouteSelector(TrafficNetworkGraph graph, TrafficPathEvaluator pathEvaluator)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _pathEvaluator = pathEvaluator ?? throw new ArgumentNullException(nameof(pathEvaluator));
        }

        public TrafficLaneTransition SelectRoundaboutExit(
            TrafficLaneDefinition roundaboutLane,
            string entryFromLaneId,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            TrafficOccupancyIndex occupancy = null)
        {
            if (roundaboutLane == null || tuning == null || rng == null)
            {
                return null;
            }

            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(roundaboutLane.LaneId);
            _candidateBuffer.Clear();
            _weightBuffer.Clear();

            float totalWeight = 0f;
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (tr.Kind != TrafficTransitionKind.RoundaboutExit)
                {
                    continue;
                }

                if (!_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                TrafficLaneRole targetRole = _graph.GetLaneRole(tr.ToLaneId);
                if (targetRole == TrafficLaneRole.AfluenteExitSink && !tuning.EnableAfluenteExits)
                {
                    continue;
                }

                float w;
                if (targetRole == TrafficLaneRole.MainRoad)
                {
                    w = Math.Max(0.05f, tuning.MainRoadRouteWeight);
                }
                else
                {
                    w = tuning.EnableAfluenteExits ? Math.Max(0.01f, tuning.AfluenteExitProbability) : 0.05f;
                }

                _candidateBuffer.Add(tr);
                _weightBuffer.Add(w);
                totalWeight += w;
            }

            if (_candidateBuffer.Count == 0)
            {
                // Salida única obligatoria: si no hay continuación/split/merge/rotonda navegable, tomar BranchExit navegable
                for (int i = 0; i < outgoing.Count; i++)
                {
                    TrafficLaneTransition tr = outgoing[i];
                    if (tr.Kind != TrafficTransitionKind.BranchExit || !_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                    {
                        continue;
                    }

                    TrafficLaneRole role = _graph.GetLaneRole(tr.ToLaneId);
                    if (role == TrafficLaneRole.AfluenteTransitConnector || role == TrafficLaneRole.AfluenteExitSink)
                    {
                        return tr;
                    }
                }

                return null;
            }

            TrafficLaneTransition selected;
            if (_candidateBuffer.Count == 1 || totalWeight <= 1e-6f)
            {
                selected = _candidateBuffer[0];
            }
            else
            {
                float roll = rng.NextFloat() * totalWeight;
                float acc = 0f;
                selected = _candidateBuffer[_candidateBuffer.Count - 1];
                for (int i = 0; i < _candidateBuffer.Count; i++)
                {
                    acc += _weightBuffer[i];
                    if (roll <= acc)
                    {
                        selected = _candidateBuffer[i];
                        break;
                    }
                }
            }

            return BalanceMultiLaneCandidate(selected, _candidateBuffer, occupancy, rng);
        }

        public TrafficLaneTransition SelectNextTransition(
            TrafficLaneDefinition currentLane,
            TrafficVehicleState state,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            TrafficOccupancyIndex occupancy = null)
        {
            if (currentLane == null || state == null || tuning == null || rng == null)
            {
                return null;
            }

            if (!currentLane.IsClosedLoop &&
                state.HasLockedRouteDecision &&
                string.Equals(state.LockedTransitionLaneId, currentLane.LaneId, StringComparison.Ordinal) &&
                state.PlannedTransition != null &&
                _pathEvaluator.IsLaneNavigable(state.PlannedTransition.ToLaneId))
            {
                float remainingMeters = Math.Max(0f, currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters);
                if (remainingMeters <= 40f)
                {
                    return state.PlannedTransition;
                }
            }

            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(currentLane.LaneId);
            if (outgoing.Count == 0)
            {
                return null;
            }

            // En rotonda: usar la salida comprometida si estamos próximos, si no continuar el loop
            if (currentLane.IsClosedLoop || _graph.GetLaneRole(currentLane.LaneId) == TrafficLaneRole.Roundabout)
            {
                if (state.PendingRoundaboutExitTransition != null &&
                    string.Equals(state.PendingRoundaboutExitTransition.FromLaneId, currentLane.LaneId, StringComparison.Ordinal))
                {
                    float exitDist = _pathEvaluator.GetTransitionTriggerDistance(currentLane, state.PendingRoundaboutExitTransition);
                    float fwdDist = TrafficPathEvaluator.CircularForwardDistance(
                        state.DistanceAlongLaneMeters,
                        exitDist,
                        currentLane.TotalLengthMeters);

                    if (fwdDist <= 35f)
                    {
                        return state.PendingRoundaboutExitTransition;
                    }
                }

                for (int i = 0; i < outgoing.Count; i++)
                {
                    if (outgoing[i].Kind == TrafficTransitionKind.RoundaboutLoop &&
                        _pathEvaluator.IsLaneNavigable(outgoing[i].ToLaneId))
                    {
                        return outgoing[i];
                    }
                }

                return null;
            }

            // Evaluar posibles desvíos BranchExit a AfluenteExitSink o AfluenteTransitConnector con marca de agua monótona
            if (!string.Equals(state.EvaluatedBranchLaneId, currentLane.LaneId, StringComparison.Ordinal))
            {
                state.EvaluatedBranchLaneId = currentLane.LaneId;
                state.EvaluatedBranchMaxDistMeters = -1f;
            }

            _branchBuffer.Clear();
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (tr.Kind != TrafficTransitionKind.BranchExit || !_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                TrafficLaneRole targetRole = _graph.GetLaneRole(tr.ToLaneId);
                bool isSink = targetRole == TrafficLaneRole.AfluenteExitSink && tuning.EnableAfluenteExits;
                bool isTransit = targetRole == TrafficLaneRole.AfluenteTransitConnector;
                if (!isSink && !isTransit)
                {
                    continue;
                }

                float trigDist = _pathEvaluator.GetTransitionTriggerDistance(currentLane, tr);
                float prob = isTransit ? tuning.AfluenteTransitConnectorProbability : tuning.AfluenteExitProbability;
                _branchBuffer.Add((tr, trigDist, prob));
            }

            if (_branchBuffer.Count > 1)
            {
                _branchBuffer.Sort((a, b) => a.TrigDist.CompareTo(b.TrigDist));
            }

            for (int i = 0; i < _branchBuffer.Count; i++)
            {
                var item = _branchBuffer[i];
                if (item.TrigDist <= state.EvaluatedBranchMaxDistMeters + 0.25f ||
                    item.TrigDist < state.DistanceAlongLaneMeters - 1.5f)
                {
                    continue;
                }

                if (item.TrigDist - state.DistanceAlongLaneMeters > 45f)
                {
                    break;
                }

                state.EvaluatedBranchMaxDistMeters = item.TrigDist;
                state.LastEvaluatedBranchFromLaneId = item.Tr.FromLaneId;
                state.LastEvaluatedBranchSampleIndex = item.Tr.FromSampleIndex;
                if (rng.NextFloat() < item.Prob)
                {
                    return item.Tr;
                }
                break;
            }

            // Recoger candidatos principales (prevalencia MainRoad sobre afluentes)
            _candidateBuffer.Clear();
            bool hasMainRoadCandidate = false;
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (tr.Kind == TrafficTransitionKind.BranchExit || tr.Kind == TrafficTransitionKind.RoundaboutLoop)
                {
                    continue;
                }

                if (!_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                TrafficLaneRole role = _graph.GetLaneRole(tr.ToLaneId);
                if (role == TrafficLaneRole.MainRoad || role == TrafficLaneRole.Roundabout)
                {
                    hasMainRoadCandidate = true;
                }

                _candidateBuffer.Add(tr);
            }

            if (_candidateBuffer.Count == 0)
            {
                // Salida única obligatoria: si no hay continuación/split/merge/rotonda navegable, tomar BranchExit navegable
                for (int i = 0; i < outgoing.Count; i++)
                {
                    TrafficLaneTransition tr = outgoing[i];
                    if (tr.Kind != TrafficTransitionKind.BranchExit || !_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                    {
                        continue;
                    }

                    TrafficLaneRole role = _graph.GetLaneRole(tr.ToLaneId);
                    if (role == TrafficLaneRole.AfluenteTransitConnector || role == TrafficLaneRole.AfluenteExitSink)
                    {
                        return tr;
                    }
                }

                return null;
            }

            if (hasMainRoadCandidate)
            {
                for (int i = _candidateBuffer.Count - 1; i >= 0; i--)
                {
                    TrafficLaneRole role = _graph.GetLaneRole(_candidateBuffer[i].ToLaneId);
                    if (role != TrafficLaneRole.MainRoad && role != TrafficLaneRole.Roundabout)
                    {
                        _candidateBuffer.RemoveAt(i);
                    }
                }
            }

            if (_candidateBuffer.Count == 1)
            {
                return _candidateBuffer[0];
            }

            // Split / múltiple salida: reparto equilibrado según TrafficOccupancyIndex y 50/50 en empate
            if (occupancy != null)
            {
                int minCount = int.MaxValue;
                _tieBuffer.Clear();
                for (int i = 0; i < _candidateBuffer.Count; i++)
                {
                    int occ = occupancy.GetLaneOccupancyCount(_candidateBuffer[i].ToLaneId);
                    if (occ < minCount)
                    {
                        minCount = occ;
                        _tieBuffer.Clear();
                        _tieBuffer.Add(_candidateBuffer[i]);
                    }
                    else if (occ == minCount)
                    {
                        _tieBuffer.Add(_candidateBuffer[i]);
                    }
                }

                if (_tieBuffer.Count > 0)
                {
                    return _tieBuffer[rng.NextInt(0, _tieBuffer.Count)];
                }
            }

            return _candidateBuffer[rng.NextInt(0, _candidateBuffer.Count)];
        }

        private TrafficLaneTransition BalanceMultiLaneCandidate(
            TrafficLaneTransition selected,
            IReadOnlyList<TrafficLaneTransition> candidates,
            TrafficOccupancyIndex occupancy,
            ITrafficRandom rng)
        {
            if (selected == null || candidates == null || candidates.Count <= 1)
            {
                return selected;
            }

            if (!_pathEvaluator.TryGetLane(selected.ToLaneId, out TrafficLaneDefinition selectedLane) ||
                selectedLane.TotalLanesInTrajectory < 2)
            {
                return selected;
            }

            _tieBuffer.Clear();
            int minOcc = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                TrafficLaneTransition cand = candidates[i];
                if (!_pathEvaluator.TryGetLane(cand.ToLaneId, out TrafficLaneDefinition candLane) ||
                    !string.Equals(candLane.TrajectoryId, selectedLane.TrajectoryId, StringComparison.Ordinal))
                {
                    continue;
                }

                int occ = occupancy != null ? occupancy.GetLaneOccupancyCount(cand.ToLaneId) : 0;
                if (occ < minOcc)
                {
                    minOcc = occ;
                    _tieBuffer.Clear();
                    _tieBuffer.Add(cand);
                }
                else if (occ == minOcc)
                {
                    _tieBuffer.Add(cand);
                }
            }

            if (_tieBuffer.Count == 0)
            {
                return selected;
            }

            return _tieBuffer[rng.NextInt(0, _tieBuffer.Count)];
        }
    }
}
