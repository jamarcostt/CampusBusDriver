using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Planificador de rutas GPS en C# puro sobre <see cref="TrafficNetworkGraph"/>.
    /// Calcula el camino más corto respetando el sentido de circulación y las transiciones
    /// legales entre carriles desde la posición del autobús hasta la parada destino.
    /// </summary>
    public sealed class TrafficGpsRoutePlanner
    {
        private readonly struct GraphNode : IEquatable<GraphNode>
        {
            public readonly string LaneId;
            public readonly int SampleIndex;

            public GraphNode(string laneId, int sampleIndex)
            {
                LaneId = laneId;
                SampleIndex = sampleIndex;
            }

            public bool Equals(GraphNode other)
            {
                return SampleIndex == other.SampleIndex &&
                       string.Equals(LaneId, other.LaneId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) => obj is GraphNode other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((LaneId != null ? StringComparer.Ordinal.GetHashCode(LaneId) : 0) * 397) ^ SampleIndex;
                }
            }
        }

        private readonly struct PrevStep
        {
            public readonly bool HasPrev;
            public readonly GraphNode PrevNode;
            public readonly TrafficLaneTransition TransitionUsed;
            public readonly bool WrappedLoop;

            public PrevStep(bool hasPrev, GraphNode prevNode, TrafficLaneTransition transitionUsed, bool wrappedLoop)
            {
                HasPrev = hasPrev;
                PrevNode = prevNode;
                TransitionUsed = transitionUsed;
                WrappedLoop = wrappedLoop;
            }
        }

        private readonly struct GoalCandidate
        {
            public readonly int SampleIndex;
            public readonly float SnapDistanceMeters;

            public GoalCandidate(int sampleIndex, float snapDistanceMeters)
            {
                SampleIndex = sampleIndex;
                SnapDistanceMeters = snapDistanceMeters;
            }
        }

        private const float DefaultMaxSnapDistanceMeters = 60f;
        private const float DirectArrivalDistanceMeters = 12f;
        private const float HeadingAlignmentThreshold = 0.20f;
        private const float WrongHeadingPenaltyMeters = 35f;
        private const float MinPointSpacingSqXZ = 0.25f;

        /// <summary>
        /// Calcula una polilínea de puntos 3D siguiendo carriles y transiciones válidas
        /// desde <paramref name="startPosition"/> hasta <paramref name="goalPosition"/>.
        /// </summary>
        public bool TryFindRoute(
            TrafficNetworkGraph graph,
            TrafficPoint3 startPosition,
            TrafficPoint3 startForwardXZ,
            TrafficPoint3 goalPosition,
            List<TrafficPoint3> outWaypoints)
        {
            if (outWaypoints == null)
            {
                throw new ArgumentNullException(nameof(outWaypoints));
            }

            outWaypoints.Clear();

            if (graph == null || graph.Lanes == null || graph.Lanes.Count == 0)
            {
                return false;
            }

            if (DistanceXZ(startPosition, goalPosition) <= DirectArrivalDistanceMeters)
            {
                AddWaypointFiltered(outWaypoints, startPosition);
                AddWaypointFiltered(outWaypoints, goalPosition);
                return outWaypoints.Count >= 2;
            }

            if (!TryFindStartNode(graph, startPosition, startForwardXZ, out GraphNode startNode))
            {
                return false;
            }

            Dictionary<string, GoalCandidate> goalCandidates = FindGoalCandidates(graph, goalPosition);
            if (goalCandidates.Count == 0)
            {
                return false;
            }

            var distByNode = new Dictionary<GraphNode, float>(128);
            var prevByNode = new Dictionary<GraphNode, PrevStep>(128);
            var visited = new HashSet<GraphNode>();
            var openList = new List<(GraphNode node, float cost)>(128);

            distByNode[startNode] = 0f;
            prevByNode[startNode] = new PrevStep(false, default, null, false);
            openList.Add((startNode, 0f));

            bool foundGoal = false;
            float bestGoalCost = float.MaxValue;
            GraphNode bestGoalPrevNode = default;
            int bestGoalSampleIndex = -1;
            bool bestGoalWrapped = false;

            while (openList.Count > 0)
            {
                int minIdx = 0;
                float minCost = openList[0].cost;
                for (int i = 1; i < openList.Count; i++)
                {
                    if (openList[i].cost < minCost)
                    {
                        minCost = openList[i].cost;
                        minIdx = i;
                    }
                }

                GraphNode current = openList[minIdx].node;
                openList.RemoveAt(minIdx);

                if (visited.Contains(current))
                {
                    continue;
                }

                visited.Add(current);

                if (minCost >= bestGoalCost)
                {
                    break;
                }

                if (!graph.TryGetLane(current.LaneId, out TrafficLaneDefinition lane) ||
                    lane.Samples == null ||
                    lane.Samples.Count == 0)
                {
                    continue;
                }

                if (goalCandidates.TryGetValue(current.LaneId, out GoalCandidate goalCand))
                {
                    if (TryComputeAlongLaneDistance(lane, current.SampleIndex, goalCand.SampleIndex, out float toGoalAlong, out bool goalWrapped))
                    {
                        float totalGoalCost = minCost + toGoalAlong + goalCand.SnapDistanceMeters * 0.25f;
                        if (totalGoalCost < bestGoalCost)
                        {
                            foundGoal = true;
                            bestGoalCost = totalGoalCost;
                            bestGoalPrevNode = current;
                            bestGoalSampleIndex = goalCand.SampleIndex;
                            bestGoalWrapped = goalWrapped;
                        }
                    }
                }

                IReadOnlyList<TrafficLaneTransition> outgoing = graph.GetOutgoingTransitions(current.LaneId);
                for (int i = 0; i < outgoing.Count; i++)
                {
                    TrafficLaneTransition tr = outgoing[i];
                    if (tr == null)
                    {
                        continue;
                    }

                    if (!TryComputeAlongLaneDistance(lane, current.SampleIndex, tr.FromSampleIndex, out float alongCost, out bool wrapped))
                    {
                        continue;
                    }

                    float trCost = tr.CurveLengthMeters > 0f ? tr.CurveLengthMeters : tr.DistanceMeters;
                    float nextCost = minCost + alongCost + Math.Max(0.1f, trCost);
                    if (nextCost >= bestGoalCost)
                    {
                        continue;
                    }

                    var nextNode = new GraphNode(tr.ToLaneId, tr.ToSampleIndex);
                    if (visited.Contains(nextNode))
                    {
                        continue;
                    }

                    if (!distByNode.TryGetValue(nextNode, out float existingCost) || nextCost < existingCost)
                    {
                        distByNode[nextNode] = nextCost;
                        prevByNode[nextNode] = new PrevStep(true, current, tr, wrapped);
                        openList.Add((nextNode, nextCost));
                    }
                }
            }

            if (!foundGoal)
            {
                return false;
            }

            ReconstructPath(
                graph,
                startPosition,
                goalPosition,
                bestGoalPrevNode,
                bestGoalSampleIndex,
                bestGoalWrapped,
                prevByNode,
                outWaypoints);

            return outWaypoints.Count >= 2;
        }

        private static bool TryFindStartNode(
            TrafficNetworkGraph graph,
            TrafficPoint3 pos,
            TrafficPoint3 forwardXZ,
            out GraphNode startNode)
        {
            TrafficPoint3 normalizedFwd = forwardXZ.NormalizedXZ();
            bool hasHeading = (normalizedFwd.X * normalizedFwd.X + normalizedFwd.Z * normalizedFwd.Z) > 0.01f;

            float bestAlignedScore = float.MaxValue;
            GraphNode bestAligned = default;
            bool foundAligned = false;

            float bestAnyScore = float.MaxValue;
            GraphNode bestAny = default;
            bool foundAny = false;

            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int l = 0; l < lanes.Count; l++)
            {
                TrafficLaneDefinition lane = lanes[l];
                if (lane == null || lane.Samples == null || lane.Samples.Count == 0)
                {
                    continue;
                }

                for (int s = 0; s < lane.Samples.Count; s++)
                {
                    TrafficLaneSample sample = lane.Samples[s];
                    float dist = DistanceXZ(pos, sample.Position);
                    if (dist < bestAnyScore)
                    {
                        bestAnyScore = dist;
                        bestAny = new GraphNode(lane.LaneId, s);
                        foundAny = true;
                    }

                    if (dist > DefaultMaxSnapDistanceMeters)
                    {
                        continue;
                    }

                    float headingPenalty = 0f;
                    if (hasHeading)
                    {
                        float dot = TrafficPoint3.DotXZ(normalizedFwd, sample.ForwardXZ);
                        headingPenalty = dot < HeadingAlignmentThreshold
                            ? WrongHeadingPenaltyMeters
                            : (1f - dot) * 4f;
                    }

                    float score = dist + headingPenalty;
                    if (score < bestAlignedScore)
                    {
                        bestAlignedScore = score;
                        bestAligned = new GraphNode(lane.LaneId, s);
                        foundAligned = true;
                    }
                }
            }

            if (foundAligned)
            {
                startNode = bestAligned;
                return true;
            }

            startNode = bestAny;
            return foundAny;
        }

        private static Dictionary<string, GoalCandidate> FindGoalCandidates(
            TrafficNetworkGraph graph,
            TrafficPoint3 goalPos)
        {
            var perLaneNearest = new List<(string laneId, int sampleIndex, float dist)>(16);
            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;

            for (int l = 0; l < lanes.Count; l++)
            {
                TrafficLaneDefinition lane = lanes[l];
                if (lane == null || lane.Samples == null || lane.Samples.Count == 0)
                {
                    continue;
                }

                float bestDist = float.MaxValue;
                int bestSample = -1;
                for (int s = 0; s < lane.Samples.Count; s++)
                {
                    float d = DistanceXZ(goalPos, lane.Samples[s].Position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestSample = s;
                    }
                }

                if (bestSample >= 0)
                {
                    perLaneNearest.Add((lane.LaneId, bestSample, bestDist));
                }
            }

            perLaneNearest.Sort((a, b) => a.dist.CompareTo(b.dist));

            var candidates = new Dictionary<string, GoalCandidate>(StringComparer.Ordinal);
            if (perLaneNearest.Count == 0)
            {
                return candidates;
            }

            float threshold = Math.Max(22f, perLaneNearest[0].dist + 14f);
            int maxCandidates = Math.Min(6, perLaneNearest.Count);
            for (int i = 0; i < perLaneNearest.Count; i++)
            {
                var item = perLaneNearest[i];
                if (i >= maxCandidates && item.dist > threshold)
                {
                    break;
                }

                if (i == 0 || item.dist <= threshold)
                {
                    candidates[item.laneId] = new GoalCandidate(item.sampleIndex, item.dist);
                }
            }

            return candidates;
        }

        private static bool TryComputeAlongLaneDistance(
            TrafficLaneDefinition lane,
            int fromSampleIndex,
            int toSampleIndex,
            out float distanceMeters,
            out bool wrapped)
        {
            IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
            int count = samples.Count;
            if (fromSampleIndex < 0 || fromSampleIndex >= count || toSampleIndex < 0 || toSampleIndex >= count)
            {
                distanceMeters = 0f;
                wrapped = false;
                return false;
            }

            if (toSampleIndex >= fromSampleIndex)
            {
                distanceMeters = Math.Max(0f, samples[toSampleIndex].DistanceAlongLaneMeters - samples[fromSampleIndex].DistanceAlongLaneMeters);
                wrapped = false;
                return true;
            }

            if (lane.IsClosedLoop)
            {
                float tail = Math.Max(0f, lane.TotalLengthMeters - samples[fromSampleIndex].DistanceAlongLaneMeters);
                float head = Math.Max(0f, samples[toSampleIndex].DistanceAlongLaneMeters);
                distanceMeters = tail + head;
                wrapped = true;
                return true;
            }

            distanceMeters = 0f;
            wrapped = false;
            return false;
        }

        private static void ReconstructPath(
            TrafficNetworkGraph graph,
            TrafficPoint3 startPosition,
            TrafficPoint3 goalPosition,
            GraphNode goalPrevNode,
            int goalSampleIndex,
            bool goalWrapped,
            Dictionary<GraphNode, PrevStep> prevByNode,
            List<TrafficPoint3> outWaypoints)
        {
            var steps = new List<(GraphNode from, int toSample, bool wrapped, TrafficLaneTransition tr)>(16);

            steps.Add((goalPrevNode, goalSampleIndex, goalWrapped, null));

            GraphNode cursor = goalPrevNode;
            while (prevByNode.TryGetValue(cursor, out PrevStep prev) && prev.HasPrev)
            {
                steps.Add((prev.PrevNode, prev.TransitionUsed.FromSampleIndex, prev.WrappedLoop, prev.TransitionUsed));
                cursor = prev.PrevNode;
            }

            steps.Reverse();

            AddWaypointFiltered(outWaypoints, startPosition);

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (graph.TryGetLane(step.from.LaneId, out TrafficLaneDefinition lane) &&
                    lane.Samples != null &&
                    lane.Samples.Count > 0)
                {
                    AppendLaneSamples(lane.Samples, step.from.SampleIndex, step.toSample, step.wrapped, outWaypoints);
                }

                if (step.tr != null && step.tr.ConnectorSamples != null)
                {
                    for (int c = 0; c < step.tr.ConnectorSamples.Count; c++)
                    {
                        AddWaypointFiltered(outWaypoints, step.tr.ConnectorSamples[c].Position);
                    }
                }
            }

            AddWaypointFiltered(outWaypoints, goalPosition);
        }

        private static void AppendLaneSamples(
            IReadOnlyList<TrafficLaneSample> samples,
            int fromIdx,
            int toIdx,
            bool wrapped,
            List<TrafficPoint3> outWaypoints)
        {
            int count = samples.Count;
            if (!wrapped)
            {
                for (int s = fromIdx; s <= toIdx && s < count; s++)
                {
                    AddWaypointFiltered(outWaypoints, samples[s].Position);
                }
                return;
            }

            for (int s = fromIdx; s < count; s++)
            {
                AddWaypointFiltered(outWaypoints, samples[s].Position);
            }

            for (int s = 0; s <= toIdx && s < count; s++)
            {
                AddWaypointFiltered(outWaypoints, samples[s].Position);
            }
        }

        private static void AddWaypointFiltered(List<TrafficPoint3> list, TrafficPoint3 pt)
        {
            if (list.Count == 0)
            {
                list.Add(pt);
                return;
            }

            TrafficPoint3 last = list[list.Count - 1];
            float dx = pt.X - last.X;
            float dz = pt.Z - last.Z;
            if ((dx * dx + dz * dz) >= MinPointSpacingSqXZ)
            {
                list.Add(pt);
            }
        }

        private static float DistanceXZ(TrafficPoint3 a, TrafficPoint3 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
