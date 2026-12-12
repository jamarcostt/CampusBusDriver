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

        private readonly struct HeapEntry
        {
            public readonly GraphNode Node;
            public readonly float GCost;
            public readonly float FCost;

            public HeapEntry(GraphNode node, float gCost, float fCost)
            {
                Node = node;
                GCost = gCost;
                FCost = fCost;
            }
        }

        private readonly struct LaneBoundsXZ
        {
            public readonly bool IsValid;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public LaneBoundsXZ(bool isValid, float minX, float maxX, float minZ, float maxZ)
            {
                IsValid = isValid;
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool ContainsWithPadding(TrafficPoint3 p, float pad)
            {
                return IsValid && p.X >= MinX - pad && p.X <= MaxX + pad && p.Z >= MinZ - pad && p.Z <= MaxZ + pad;
            }

            public float MinDistSqrXZ(TrafficPoint3 p)
            {
                float dx = 0f;
                if (p.X < MinX) dx = MinX - p.X;
                else if (p.X > MaxX) dx = p.X - MaxX;

                float dz = 0f;
                if (p.Z < MinZ) dz = MinZ - p.Z;
                else if (p.Z > MaxZ) dz = p.Z - MaxZ;

                return dx * dx + dz * dz;
            }
        }

        private readonly struct GoalCacheKey : IEquatable<GoalCacheKey>
        {
            public readonly float X;
            public readonly float Z;

            public GoalCacheKey(float x, float z)
            {
                X = x;
                Z = z;
            }

            public bool Equals(GoalCacheKey other) => X == other.X && Z == other.Z;
            public override bool Equals(object obj) => obj is GoalCacheKey other && Equals(other);
            public override int GetHashCode()
            {
                unchecked
                {
                    return (X.GetHashCode() * 397) ^ Z.GetHashCode();
                }
            }
        }

        private readonly struct CachedGoalData
        {
            public readonly Dictionary<string, GoalCandidate> Candidates;
            public readonly float MaxSnapDistanceMeters;

            public CachedGoalData(Dictionary<string, GoalCandidate> candidates, float maxSnapDistanceMeters)
            {
                Candidates = candidates;
                MaxSnapDistanceMeters = maxSnapDistanceMeters;
            }
        }

        private const float DefaultMaxSnapDistanceMeters = 60f;
        private const float DefaultMaxSnapDistanceMetersSq = DefaultMaxSnapDistanceMeters * DefaultMaxSnapDistanceMeters;
        private const float DirectArrivalDistanceMeters = 12f;
        private const float DirectArrivalDistanceMetersSq = DirectArrivalDistanceMeters * DirectArrivalDistanceMeters;
        private const float HeadingAlignmentThreshold = 0.20f;
        private const float WrongHeadingPenaltyMeters = 35f;
        private const float MinPointSpacingSqXZ = 0.25f;
        private const int MaxGoalCacheEntries = 64;

        private readonly Dictionary<GraphNode, float> _distByNode = new Dictionary<GraphNode, float>(256);
        private readonly Dictionary<GraphNode, PrevStep> _prevByNode = new Dictionary<GraphNode, PrevStep>(256);
        private readonly HashSet<GraphNode> _visited = new HashSet<GraphNode>();
        private readonly List<HeapEntry> _openHeap = new List<HeapEntry>(256);
        private readonly List<(string laneId, int sampleIndex, float distSqr)> _perLaneNearest = new List<(string, int, float)>(32);
        private readonly List<(GraphNode from, int toSample, bool wrapped, TrafficLaneTransition tr)> _reconstructSteps = new List<(GraphNode, int, bool, TrafficLaneTransition)>(32);
        private readonly Dictionary<GoalCacheKey, CachedGoalData> _goalCache = new Dictionary<GoalCacheKey, CachedGoalData>(16);
        private readonly List<TrafficPoint3> _repositionScratchWaypoints = new List<TrafficPoint3>(128);

        private TrafficNetworkGraph _cachedGraph;
        private LaneBoundsXZ[] _cachedLaneBounds;

        /// <summary>
        /// Calcula la distancia perpendicular mínima en el plano XZ desde <paramref name="position"/>
        /// hasta cualquier segmento de la trayectoria principal (Ida, Vuelta o Rotonda, excluyendo Afluente).
        /// </summary>
        public float GetMinDistanceToMainCorridorXZ(TrafficNetworkGraph graph, TrafficPoint3 position)
        {
            if (graph == null || graph.Lanes == null || graph.Lanes.Count == 0)
            {
                return float.MaxValue;
            }

            EnsureGraphCache(graph);

            float bestDistSq = float.MaxValue;
            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int l = 0; l < lanes.Count; l++)
            {
                TrafficLaneDefinition lane = lanes[l];
                if (lane?.Spec == null ||
                    lane.Spec.Direction == TrafficDirectionKind.Afluente ||
                    lane.Samples == null ||
                    lane.Samples.Count == 0)
                {
                    continue;
                }

                if (_cachedLaneBounds != null &&
                    l < _cachedLaneBounds.Length &&
                    _cachedLaneBounds[l].IsValid &&
                    _cachedLaneBounds[l].MinDistSqrXZ(position) >= bestDistSq)
                {
                    continue;
                }

                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                if (samples.Count == 1)
                {
                    float singleSq = DistanceSqrXZ(position, samples[0].Position);
                    if (singleSq < bestDistSq)
                    {
                        bestDistSq = singleSq;
                    }
                    continue;
                }

                for (int s = 0; s < samples.Count - 1; s++)
                {
                    float segSq = PointToSegmentDistSqXZ(position, samples[s].Position, samples[s + 1].Position);
                    if (segSq < bestDistSq)
                    {
                        bestDistSq = segSq;
                    }
                }

                if (lane.Spec.IsClosedLoop && samples.Count > 2)
                {
                    float closeSq = PointToSegmentDistSqXZ(position, samples[samples.Count - 1].Position, samples[0].Position);
                    if (closeSq < bestDistSq)
                    {
                        bestDistSq = closeSq;
                    }
                }
            }

            return bestDistSq < float.MaxValue ? (float)Math.Sqrt(bestDistSq) : float.MaxValue;
        }

        private static float PointToSegmentDistSqXZ(TrafficPoint3 p, TrafficPoint3 a, TrafficPoint3 b)
        {
            float abx = b.X - a.X;
            float abz = b.Z - a.Z;
            float abLenSq = abx * abx + abz * abz;
            if (abLenSq < 1e-6f)
            {
                return DistanceSqrXZ(p, a);
            }

            float t = ((p.X - a.X) * abx + (p.Z - a.Z) * abz) / abLenSq;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            float projX = a.X + abx * t;
            float projZ = a.Z + abz * t;
            float dx = p.X - projX;
            float dz = p.Z - projZ;
            return dx * dx + dz * dz;
        }

        /// <summary>
        /// Obtiene el punto más cercano de la carretera principal (Ida o Vuelta, excluyendo rotondas y afluentes)
        /// y la dirección/sentido de circulación adecuados con respecto a <paramref name="nextStopPosition"/>.
        /// </summary>
        public bool TryGetClosestRoadPoseAlongRoute(
            TrafficNetworkGraph graph,
            TrafficPoint3 currentPosition,
            TrafficPoint3 nextStopPosition,
            out TrafficPoint3 roadPosition,
            out TrafficPoint3 roadForward)
        {
            return TryGetClosestRoadPoseAlongRoute(
                graph,
                currentPosition,
                nextStopPosition,
                preferReturnLeg: null,
                out roadPosition,
                out roadForward);
        }

        /// <summary>
        /// Obtiene el punto más cercano de la carretera principal (Ida o Vuelta, excluyendo rotondas y afluentes)
        /// y la dirección/sentido de circulación adecuados con respecto a <paramref name="nextStopPosition"/>.
        /// </summary>
        public bool TryGetClosestRoadPoseAlongRoute(
            TrafficNetworkGraph graph,
            TrafficPoint3 currentPosition,
            TrafficPoint3 nextStopPosition,
            bool? preferReturnLeg,
            out TrafficPoint3 roadPosition,
            out TrafficPoint3 roadForward)
        {
            roadPosition = default;
            roadForward = default;

            if (graph == null || graph.Lanes == null || graph.Lanes.Count == 0)
            {
                return false;
            }

            EnsureGraphCache(graph);

            if (!TrySelectBestMainRoadCandidateWithRoute(
                    graph,
                    currentPosition,
                    nextStopPosition,
                    preferReturnLeg,
                    _repositionScratchWaypoints,
                    out TrafficLaneSample chosenSample))
            {
                return false;
            }

            return TryExtractMainRoadPose(chosenSample, out roadPosition, out roadForward);
        }

        /// <summary>
        /// Intenta calcular la ruta GPS normal desde <paramref name="startPosition"/>; si no hay camino directo
        /// (por ejemplo al salir de la calzada o entrar en un afluente sin salida), calcula la ruta desde
        /// el punto válido más cercano de la trayectoria principal (Ida o Vuelta).
        /// </summary>
        public bool TryFindRouteWithMainCorridorFallback(
            TrafficNetworkGraph graph,
            TrafficPoint3 startPosition,
            TrafficPoint3 startForwardXZ,
            TrafficPoint3 goalPosition,
            bool? preferReturnLeg,
            List<TrafficPoint3> outWaypoints)
        {
            if (TryFindRoute(graph, startPosition, startForwardXZ, goalPosition, outWaypoints))
            {
                return true;
            }

            if (graph == null || graph.Lanes == null || graph.Lanes.Count == 0)
            {
                return false;
            }

            EnsureGraphCache(graph);

            return TrySelectBestMainRoadCandidateWithRoute(
                graph,
                startPosition,
                goalPosition,
                preferReturnLeg,
                outWaypoints,
                out _);
        }

        private bool TrySelectBestMainRoadCandidateWithRoute(
            TrafficNetworkGraph graph,
            TrafficPoint3 currentPosition,
            TrafficPoint3 nextStopPosition,
            bool? preferReturnLeg,
            List<TrafficPoint3> outWaypoints,
            out TrafficLaneSample chosenSample)
        {
            chosenSample = default;

            TrafficDirectionKind firstDir = preferReturnLeg == true
                ? TrafficDirectionKind.Vuelta
                : TrafficDirectionKind.Ida;
            TrafficDirectionKind secondDir = firstDir == TrafficDirectionKind.Ida
                ? TrafficDirectionKind.Vuelta
                : TrafficDirectionKind.Ida;

            float firstCost = float.MaxValue;
            bool hasFirst = TryFindNearestMainRoadCandidate(graph, currentPosition, firstDir, out GraphNode firstNode, out TrafficLaneSample firstSample) &&
                            TryFindRouteFromStartNode(graph, firstNode, currentPosition, nextStopPosition, outWaypoints, out firstCost);
            if (preferReturnLeg.HasValue && hasFirst)
            {
                chosenSample = firstSample;
                return true;
            }

            float secondCost = float.MaxValue;
            bool hasSecond = TryFindNearestMainRoadCandidate(graph, currentPosition, secondDir, out GraphNode secondNode, out TrafficLaneSample secondSample) &&
                             TryFindRouteFromStartNode(graph, secondNode, currentPosition, nextStopPosition, outWaypoints, out secondCost);

            if (hasFirst && hasSecond)
            {
                float d1 = (float)Math.Sqrt(DistanceSqrXZ(currentPosition, firstSample.Position));
                float d2 = (float)Math.Sqrt(DistanceSqrXZ(currentPosition, secondSample.Position));
                bool pickFirst = (d1 + firstCost) <= (d2 + secondCost);
                TrafficLaneSample picked = pickFirst ? firstSample : secondSample;
                GraphNode pickedNode = pickFirst ? firstNode : secondNode;
                chosenSample = picked;
                return TryFindRouteFromStartNode(graph, pickedNode, currentPosition, nextStopPosition, outWaypoints, out _);
            }

            if (hasFirst)
            {
                chosenSample = firstSample;
                return TryFindRouteFromStartNode(graph, firstNode, currentPosition, nextStopPosition, outWaypoints, out _);
            }

            if (hasSecond)
            {
                chosenSample = secondSample;
                return true;
            }

            outWaypoints.Clear();
            return false;
        }

        private static bool TryExtractMainRoadPose(
            TrafficLaneSample sample,
            out TrafficPoint3 roadPosition,
            out TrafficPoint3 roadForward)
        {
            roadPosition = sample.Position;
            TrafficPoint3 fwd = sample.ForwardXZ.NormalizedXZ();
            if ((fwd.X * fwd.X + fwd.Z * fwd.Z) <= 0.01f)
            {
                roadForward = default;
                return false;
            }

            roadForward = fwd;
            return true;
        }

        private static bool TryFindNearestMainRoadCandidate(
            TrafficNetworkGraph graph,
            TrafficPoint3 pos,
            TrafficDirectionKind targetDirection,
            out GraphNode bestNode,
            out TrafficLaneSample bestSample)
        {
            bestNode = default;
            bestSample = default;
            float bestDistSq = float.MaxValue;
            bool found = false;

            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int l = 0; l < lanes.Count; l++)
            {
                TrafficLaneDefinition lane = lanes[l];
                if (lane?.Spec == null || lane.Spec.Direction != targetDirection || lane.Samples == null)
                {
                    continue;
                }

                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                for (int s = 0; s < samples.Count; s++)
                {
                    float distSq = DistanceSqrXZ(pos, samples[s].Position);
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestNode = new GraphNode(lane.LaneId, s);
                        bestSample = samples[s];
                        found = true;
                    }
                }
            }

            return found;
        }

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

            if (DistanceSqrXZ(startPosition, goalPosition) <= DirectArrivalDistanceMetersSq)
            {
                AddWaypointFiltered(outWaypoints, startPosition);
                AddWaypointFiltered(outWaypoints, goalPosition);
                return outWaypoints.Count >= 2;
            }

            EnsureGraphCache(graph);

            if (!TryFindStartNode(graph, startPosition, startForwardXZ, out GraphNode startNode))
            {
                return false;
            }

            return TryFindRouteFromStartNode(graph, startNode, startPosition, goalPosition, outWaypoints, out _);
        }

        private bool TryFindRouteFromStartNode(
            TrafficNetworkGraph graph,
            GraphNode startNode,
            TrafficPoint3 startPosition,
            TrafficPoint3 goalPosition,
            List<TrafficPoint3> outWaypoints,
            out float bestCostOut)
        {
            outWaypoints.Clear();
            bestCostOut = float.MaxValue;

            if (DistanceSqrXZ(startPosition, goalPosition) <= DirectArrivalDistanceMetersSq)
            {
                AddWaypointFiltered(outWaypoints, startPosition);
                AddWaypointFiltered(outWaypoints, goalPosition);
                bestCostOut = 0f;
                return outWaypoints.Count >= 2;
            }

            CachedGoalData goalData = GetOrBuildGoalCandidates(graph, goalPosition);
            Dictionary<string, GoalCandidate> goalCandidates = goalData.Candidates;
            if (goalCandidates.Count == 0)
            {
                return false;
            }

            float maxGoalSnapDist = goalData.MaxSnapDistanceMeters;

            _distByNode.Clear();
            _prevByNode.Clear();
            _visited.Clear();
            _openHeap.Clear();

            float startH = ComputeHeuristicMeters(graph, startNode, goalPosition, maxGoalSnapDist);
            _distByNode[startNode] = 0f;
            _prevByNode[startNode] = new PrevStep(false, default, null, false);
            HeapPush(_openHeap, new HeapEntry(startNode, 0f, startH));

            bool foundGoal = false;
            float bestGoalCost = float.MaxValue;
            GraphNode bestGoalPrevNode = default;
            int bestGoalSampleIndex = -1;
            bool bestGoalWrapped = false;

            while (_openHeap.Count > 0)
            {
                HeapEntry top = HeapPop(_openHeap);
                if (top.FCost >= bestGoalCost)
                {
                    break;
                }

                GraphNode current = top.Node;
                if (!_visited.Add(current))
                {
                    continue;
                }

                float minCost = top.GCost;
                if (minCost >= bestGoalCost)
                {
                    continue;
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
                    if (_visited.Contains(nextNode))
                    {
                        continue;
                    }

                    if (!_distByNode.TryGetValue(nextNode, out float existingCost) || nextCost < existingCost)
                    {
                        float nextH = ComputeHeuristicMeters(graph, nextNode, goalPosition, maxGoalSnapDist);
                        float nextF = nextCost + nextH;
                        if (nextF >= bestGoalCost)
                        {
                            continue;
                        }

                        _distByNode[nextNode] = nextCost;
                        _prevByNode[nextNode] = new PrevStep(true, current, tr, wrapped);
                        HeapPush(_openHeap, new HeapEntry(nextNode, nextCost, nextF));
                    }
                }
            }

            if (!foundGoal)
            {
                return false;
            }

            bestCostOut = bestGoalCost;
            ReconstructPath(
                graph,
                startPosition,
                goalPosition,
                bestGoalPrevNode,
                bestGoalSampleIndex,
                bestGoalWrapped,
                outWaypoints);

            return outWaypoints.Count >= 2;
        }

        private void EnsureGraphCache(TrafficNetworkGraph graph)
        {
            if (ReferenceEquals(_cachedGraph, graph) && _cachedLaneBounds != null)
            {
                return;
            }

            _cachedGraph = graph;
            _goalCache.Clear();

            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            _cachedLaneBounds = new LaneBoundsXZ[lanes.Count];
            for (int l = 0; l < lanes.Count; l++)
            {
                TrafficLaneDefinition lane = lanes[l];
                if (lane == null || lane.Samples == null || lane.Samples.Count == 0)
                {
                    _cachedLaneBounds[l] = default;
                    continue;
                }

                float minX = float.MaxValue;
                float maxX = float.MinValue;
                float minZ = float.MaxValue;
                float maxZ = float.MinValue;

                for (int s = 0; s < lane.Samples.Count; s++)
                {
                    TrafficPoint3 p = lane.Samples[s].Position;
                    if (p.X < minX) minX = p.X;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Z < minZ) minZ = p.Z;
                    if (p.Z > maxZ) maxZ = p.Z;
                }

                _cachedLaneBounds[l] = new LaneBoundsXZ(true, minX, maxX, minZ, maxZ);
            }
        }

        private static float ComputeHeuristicMeters(
            TrafficNetworkGraph graph,
            GraphNode node,
            TrafficPoint3 goalPosition,
            float maxGoalSnapDist)
        {
            if (!graph.TryGetLane(node.LaneId, out TrafficLaneDefinition lane) ||
                lane.Samples == null ||
                node.SampleIndex < 0 ||
                node.SampleIndex >= lane.Samples.Count)
            {
                return 0f;
            }

            float dist = DistanceXZ(lane.Samples[node.SampleIndex].Position, goalPosition) - maxGoalSnapDist;
            return dist > 0f ? dist : 0f;
        }

        private bool TryFindStartNode(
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

            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int l = 0; l < lanes.Count; l++)
            {
                if (!_cachedLaneBounds[l].ContainsWithPadding(pos, DefaultMaxSnapDistanceMeters))
                {
                    continue;
                }

                TrafficLaneDefinition lane = lanes[l];
                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                for (int s = 0; s < samples.Count; s++)
                {
                    TrafficLaneSample sample = samples[s];
                    float distSqr = DistanceSqrXZ(pos, sample.Position);
                    if (distSqr > DefaultMaxSnapDistanceMetersSq)
                    {
                        continue;
                    }

                    float dist = (float)Math.Sqrt(distSqr);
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

            float bestAnyDistSqr = float.MaxValue;
            GraphNode bestAny = default;
            bool foundAny = false;
            for (int l = 0; l < lanes.Count; l++)
            {
                if (!_cachedLaneBounds[l].IsValid || _cachedLaneBounds[l].MinDistSqrXZ(pos) >= bestAnyDistSqr)
                {
                    continue;
                }

                TrafficLaneDefinition lane = lanes[l];
                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                for (int s = 0; s < samples.Count; s++)
                {
                    float distSqr = DistanceSqrXZ(pos, samples[s].Position);
                    if (distSqr < bestAnyDistSqr)
                    {
                        bestAnyDistSqr = distSqr;
                        bestAny = new GraphNode(lane.LaneId, s);
                        foundAny = true;
                    }
                }
            }

            startNode = bestAny;
            return foundAny;
        }

        private CachedGoalData GetOrBuildGoalCandidates(
            TrafficNetworkGraph graph,
            TrafficPoint3 goalPos)
        {
            var key = new GoalCacheKey(goalPos.X, goalPos.Z);
            if (_goalCache.TryGetValue(key, out CachedGoalData cached))
            {
                return cached;
            }

            _perLaneNearest.Clear();
            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;

            for (int l = 0; l < lanes.Count; l++)
            {
                if (!_cachedLaneBounds[l].IsValid)
                {
                    continue;
                }

                TrafficLaneDefinition lane = lanes[l];
                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                float bestDistSqr = float.MaxValue;
                int bestSample = -1;
                for (int s = 0; s < samples.Count; s++)
                {
                    float dSqr = DistanceSqrXZ(goalPos, samples[s].Position);
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestSample = s;
                    }
                }

                if (bestSample >= 0)
                {
                    _perLaneNearest.Add((lane.LaneId, bestSample, bestDistSqr));
                }
            }

            _perLaneNearest.Sort((a, b) => a.distSqr.CompareTo(b.distSqr));

            var candidates = new Dictionary<string, GoalCandidate>(8, StringComparer.Ordinal);
            if (_perLaneNearest.Count == 0)
            {
                return new CachedGoalData(candidates, 0f);
            }

            float minDist = (float)Math.Sqrt(_perLaneNearest[0].distSqr);
            float threshold = Math.Max(22f, minDist + 14f);
            float maxSnapDist = minDist;
            int maxCandidates = Math.Min(6, _perLaneNearest.Count);
            for (int i = 0; i < _perLaneNearest.Count; i++)
            {
                var item = _perLaneNearest[i];
                float dist = (float)Math.Sqrt(item.distSqr);
                if (i >= maxCandidates && dist > threshold)
                {
                    break;
                }

                if (i == 0 || dist <= threshold)
                {
                    candidates[item.laneId] = new GoalCandidate(item.sampleIndex, dist);
                    if (dist > maxSnapDist)
                    {
                        maxSnapDist = dist;
                    }
                }
            }

            var result = new CachedGoalData(candidates, maxSnapDist);
            if (_goalCache.Count >= MaxGoalCacheEntries)
            {
                _goalCache.Clear();
            }
            _goalCache[key] = result;
            return result;
        }

        private static void HeapPush(List<HeapEntry> heap, HeapEntry entry)
        {
            heap.Add(entry);
            int idx = heap.Count - 1;
            while (idx > 0)
            {
                int parent = (idx - 1) >> 1;
                if (heap[parent].FCost <= entry.FCost)
                {
                    break;
                }
                heap[idx] = heap[parent];
                idx = parent;
            }
            heap[idx] = entry;
        }

        private static HeapEntry HeapPop(List<HeapEntry> heap)
        {
            HeapEntry min = heap[0];
            int lastIdx = heap.Count - 1;
            HeapEntry last = heap[lastIdx];
            heap.RemoveAt(lastIdx);

            if (lastIdx > 0)
            {
                int idx = 0;
                int half = lastIdx >> 1;
                while (idx < half)
                {
                    int left = (idx << 1) + 1;
                    int right = left + 1;
                    int smallest = (right < lastIdx && heap[right].FCost < heap[left].FCost) ? right : left;
                    if (last.FCost <= heap[smallest].FCost)
                    {
                        break;
                    }
                    heap[idx] = heap[smallest];
                    idx = smallest;
                }
                heap[idx] = last;
            }

            return min;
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

        private void ReconstructPath(
            TrafficNetworkGraph graph,
            TrafficPoint3 startPosition,
            TrafficPoint3 goalPosition,
            GraphNode goalPrevNode,
            int goalSampleIndex,
            bool goalWrapped,
            List<TrafficPoint3> outWaypoints)
        {
            _reconstructSteps.Clear();
            _reconstructSteps.Add((goalPrevNode, goalSampleIndex, goalWrapped, null));

            GraphNode cursor = goalPrevNode;
            while (_prevByNode.TryGetValue(cursor, out PrevStep prev) && prev.HasPrev)
            {
                _reconstructSteps.Add((prev.PrevNode, prev.TransitionUsed.FromSampleIndex, prev.WrappedLoop, prev.TransitionUsed));
                cursor = prev.PrevNode;
            }

            _reconstructSteps.Reverse();

            AddWaypointFiltered(outWaypoints, startPosition);

            for (int i = 0; i < _reconstructSteps.Count; i++)
            {
                var step = _reconstructSteps[i];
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

        private static float DistanceSqrXZ(TrafficPoint3 a, TrafficPoint3 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return dx * dx + dz * dz;
        }
    }
}
