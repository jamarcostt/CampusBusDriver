using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Resultado de consulta de vehículo líder por delante en el carril o transición.
    /// </summary>
    public readonly struct TrafficLeaderQueryResult
    {
        public bool HasLeader { get; }
        public float NetDistanceMeters { get; }
        public float LeaderSpeedMps { get; }
        public bool IsBus { get; }
        public bool IsDisabledObstacle { get; }
        public int LeaderVehicleId { get; }
        public bool IsPedestrian { get; }

        public static TrafficLeaderQueryResult None => new TrafficLeaderQueryResult(
            false,
            float.MaxValue,
            0f,
            false,
            false,
            -1,
            false);

        public TrafficLeaderQueryResult(
            bool hasLeader,
            float netDistanceMeters,
            float leaderSpeedMps,
            bool isBus,
            bool isDisabledObstacle,
            int leaderVehicleId,
            bool isPedestrian = false)
        {
            HasLeader = hasLeader;
            NetDistanceMeters = netDistanceMeters;
            LeaderSpeedMps = leaderSpeedMps;
            IsBus = isBus;
            IsDisabledObstacle = isDisabledObstacle;
            LeaderVehicleId = leaderVehicleId;
            IsPedestrian = isPedestrian;
        }
    }

    /// <summary>
    /// Índice espacial zero-allocation por carril para consultas de líder, cambio de carril y zonas de conflicto.
    /// </summary>
    public sealed class TrafficOccupancyIndex
    {
        private readonly struct LaneOccupancyEntry
        {
            public readonly int VehicleId;
            public readonly float DistanceAlongLaneMeters;
            public readonly float SpeedMps;
            public readonly float HalfLengthMeters;
            public readonly bool IsBus;
            public readonly bool IsDisabledObstacle;
            public readonly bool IsStopped;
            public readonly TrafficPoint3 Position;
            public readonly float PendingRoundaboutExitTriggerDist;
            public readonly bool IsPedestrian;

            public LaneOccupancyEntry(
                int vehicleId,
                float distanceAlongLaneMeters,
                float speedMps,
                float halfLengthMeters,
                bool isBus,
                bool isDisabledObstacle,
                bool isStopped,
                TrafficPoint3 position,
                float pendingRoundaboutExitTriggerDist = -1f,
                bool isPedestrian = false)
            {
                VehicleId = vehicleId;
                DistanceAlongLaneMeters = distanceAlongLaneMeters;
                SpeedMps = speedMps;
                HalfLengthMeters = halfLengthMeters;
                IsBus = isBus;
                IsDisabledObstacle = isDisabledObstacle;
                IsStopped = isStopped;
                Position = position;
                PendingRoundaboutExitTriggerDist = pendingRoundaboutExitTriggerDist;
                IsPedestrian = isPedestrian;
            }
        }

        private readonly struct ActiveVehicleSnapshot
        {
            public readonly int VehicleId;
            public readonly TrafficPoint3 Position;
            public readonly TrafficPoint3 ForwardXZ;
            public readonly float SpeedMps;
            public readonly float HalfLength;
            public readonly bool IsBus;
            public readonly bool IsDisabledObstacle;
            public readonly bool IsStopped;
            public readonly float PendingRoundaboutExitTriggerDist;
            public readonly string CurrentLaneId;
            public readonly bool IsPedestrian;

            public ActiveVehicleSnapshot(
                int vehicleId,
                TrafficPoint3 position,
                TrafficPoint3 forwardXZ,
                float speedMps,
                float halfLength,
                bool isBus,
                bool isDisabledObstacle,
                bool isStopped,
                float pendingRoundaboutExitTriggerDist,
                string currentLaneId,
                bool isPedestrian = false)
            {
                VehicleId = vehicleId;
                Position = position;
                ForwardXZ = forwardXZ;
                SpeedMps = speedMps;
                HalfLength = halfLength;
                IsBus = isBus;
                IsDisabledObstacle = isDisabledObstacle;
                IsStopped = isStopped;
                PendingRoundaboutExitTriggerDist = pendingRoundaboutExitTriggerDist;
                CurrentLaneId = currentLaneId;
                IsPedestrian = isPedestrian;
            }
        }

        private readonly struct LaneBoundsXZ
        {
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public LaneBoundsXZ(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool ContainsWithPadding(TrafficPoint3 p, float pad)
            {
                return p.X >= MinX - pad && p.X <= MaxX + pad && p.Z >= MinZ - pad && p.Z <= MaxZ + pad;
            }
        }

        private const float SpatialGridCellSizeMeters = 40f;
        private const float InvSpatialGridCellSize = 1f / SpatialGridCellSizeMeters;

        private readonly TrafficNetworkGraph _graph;
        private readonly TrafficPathEvaluator _pathEvaluator;
        private readonly Dictionary<string, List<LaneOccupancyEntry>> _entriesByLane;
        private readonly List<List<LaneOccupancyEntry>> _allEntryLists;
        private readonly Dictionary<TrafficLaneTransition, List<LaneOccupancyEntry>> _entriesByTransition;
        private readonly List<List<LaneOccupancyEntry>> _allTransitionLists;
        private readonly List<ActiveVehicleSnapshot> _activeSnapshots;
        private readonly LaneBoundsXZ[] _laneBounds;
        private readonly LaneBoundsXZ[] _transitionBounds;
        private readonly int[] _laneVisitStamps;
        private readonly int[] _transitionVisitStamps;
        private readonly Dictionary<long, int[]> _laneGrid;
        private readonly Dictionary<long, int[]> _transitionGrid;
        private readonly float[][] _transitionSegmentLengths;
        private int _visitStamp;
        private readonly TrafficPoint3[] _busProbePoints = new TrafficPoint3[5];

        public TrafficOccupancyIndex(TrafficNetworkGraph graph, TrafficPathEvaluator pathEvaluator)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _pathEvaluator = pathEvaluator ?? throw new ArgumentNullException(nameof(pathEvaluator));

            IReadOnlyList<TrafficLaneDefinition> lanes = _graph.Lanes;
            _entriesByLane = new Dictionary<string, List<LaneOccupancyEntry>>(lanes.Count, StringComparer.Ordinal);
            _allEntryLists = new List<List<LaneOccupancyEntry>>(lanes.Count);
            _laneBounds = new LaneBoundsXZ[lanes.Count];
            _laneVisitStamps = new int[lanes.Count];
            var laneGridLists = new Dictionary<long, List<int>>(lanes.Count);

            IReadOnlyList<TrafficLaneTransition> transitions = _graph.Transitions;
            _entriesByTransition = new Dictionary<TrafficLaneTransition, List<LaneOccupancyEntry>>(transitions.Count);
            _allTransitionLists = new List<List<LaneOccupancyEntry>>(transitions.Count);
            _transitionBounds = new LaneBoundsXZ[transitions.Count];
            _transitionVisitStamps = new int[transitions.Count];
            _transitionSegmentLengths = new float[transitions.Count][];
            var trGridLists = new Dictionary<long, List<int>>(transitions.Count);

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                var trList = new List<LaneOccupancyEntry>(4);
                _entriesByTransition[tr] = trList;
                _allTransitionLists.Add(trList);

                IReadOnlyList<TrafficLaneSample> conn = tr.ConnectorSamples;
                if (conn == null || conn.Count < 2)
                {
                    continue;
                }

                float minX = float.MaxValue;
                float maxX = float.MinValue;
                float minZ = float.MaxValue;
                float maxZ = float.MinValue;
                for (int s = 0; s < conn.Count; s++)
                {
                    TrafficPoint3 p = conn[s].Position;
                    if (p.X < minX) minX = p.X;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Z < minZ) minZ = p.Z;
                    if (p.Z > maxZ) maxZ = p.Z;
                }

                _transitionBounds[i] = new LaneBoundsXZ(minX, maxX, minZ, maxZ);

                float[] segLens = new float[conn.Count - 1];
                for (int s = 0; s < conn.Count - 1; s++)
                {
                    segLens[s] = TrafficPoint3.Distance(conn[s].Position, conn[s + 1].Position);
                }
                _transitionSegmentLengths[i] = segLens;

                int minCx = FloorToCell(minX);
                int maxCx = FloorToCell(maxX);
                int minCz = FloorToCell(minZ);
                int maxCz = FloorToCell(maxZ);
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    for (int cz = minCz; cz <= maxCz; cz++)
                    {
                        long key = PackCell(cx, cz);
                        if (!trGridLists.TryGetValue(key, out List<int> cellList))
                        {
                            cellList = new List<int>(4);
                            trGridLists[key] = cellList;
                        }
                        cellList.Add(i);
                    }
                }
            }

            _transitionGrid = new Dictionary<long, int[]>(trGridLists.Count);
            foreach (KeyValuePair<long, List<int>> kvp in trGridLists)
            {
                _transitionGrid[kvp.Key] = kvp.Value.ToArray();
            }

            _activeSnapshots = new List<ActiveVehicleSnapshot>(32);

            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                var list = new List<LaneOccupancyEntry>(8);
                _entriesByLane[lane.LaneId] = list;
                _allEntryLists.Add(list);

                if (lane.Samples.Count < 2)
                {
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

                _laneBounds[i] = new LaneBoundsXZ(minX, maxX, minZ, maxZ);

                int minCx = FloorToCell(minX);
                int maxCx = FloorToCell(maxX);
                int minCz = FloorToCell(minZ);
                int maxCz = FloorToCell(maxZ);
                for (int cx = minCx; cx <= maxCx; cx++)
                {
                    for (int cz = minCz; cz <= maxCz; cz++)
                    {
                        long key = PackCell(cx, cz);
                        if (!laneGridLists.TryGetValue(key, out List<int> cellList))
                        {
                            cellList = new List<int>(4);
                            laneGridLists[key] = cellList;
                        }
                        cellList.Add(i);
                    }
                }
            }

            _laneGrid = new Dictionary<long, int[]>(laneGridLists.Count);
            foreach (KeyValuePair<long, List<int>> kvp in laneGridLists)
            {
                _laneGrid[kvp.Key] = kvp.Value.ToArray();
            }
        }

        /// <summary>
        /// Reconstruye el índice de ocupación para un único autobús de referencia.
        /// </summary>
        public void Rebuild(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            TrafficBusSnapshot bus,
            IReadOnlyList<TrafficObstacleSnapshot> externalObstacles = null,
            float vehicleLengthMeters = 4.35f,
            float vehicleWidthMeters = 1.80f)
        {
            Rebuild(
                activeVehicles,
                bus,
                TrafficBusSnapshot.Invalid,
                externalObstacles,
                vehicleLengthMeters,
                vehicleWidthMeters);
        }

        /// <summary>
        /// Reconstruye el índice de ocupación admitiendo un segundo autobús de referencia opcional.
        /// Cuando <paramref name="secondaryBus"/> no es válido el comportamiento es idéntico al de un único autobús.
        /// </summary>
        public void Rebuild(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            TrafficBusSnapshot bus,
            TrafficBusSnapshot secondaryBus,
            IReadOnlyList<TrafficObstacleSnapshot> externalObstacles = null,
            float vehicleLengthMeters = 4.35f,
            float vehicleWidthMeters = 1.80f)
        {
            for (int i = 0; i < _allEntryLists.Count; i++)
            {
                _allEntryLists[i].Clear();
            }

            for (int i = 0; i < _allTransitionLists.Count; i++)
            {
                _allTransitionLists[i].Clear();
            }

            _activeSnapshots.Clear();

            float vehHalfLen = vehicleLengthMeters * 0.5f;
            float vehHalfWidth = vehicleWidthMeters * 0.5f;

            if (activeVehicles != null)
            {
                for (int i = 0; i < activeVehicles.Count; i++)
                {
                    TrafficVehicleState v = activeVehicles[i];
                    if (v == null || v.Mode == TrafficAgentMode.Inactive)
                    {
                        continue;
                    }

                    float pendingExitTrig = -1f;
                    if (v.PendingRoundaboutExitTransition != null &&
                        !string.IsNullOrEmpty(v.CurrentLaneId) &&
                        _pathEvaluator.TryGetLane(v.CurrentLaneId, out TrafficLaneDefinition curLane))
                    {
                        pendingExitTrig = _pathEvaluator.GetTransitionTriggerDistance(curLane, v.PendingRoundaboutExitTransition);
                    }

                    bool isStopped = v.CurrentSpeedMps <= 0.2f || v.Mode == TrafficAgentMode.DisabledByCollision;
                    _activeSnapshots.Add(new ActiveVehicleSnapshot(
                        v.VehicleId,
                        v.Position,
                        v.ForwardXZ,
                        v.Mode == TrafficAgentMode.DisabledByCollision ? 0f : v.CurrentSpeedMps,
                        vehHalfLen,
                        false,
                        v.Mode == TrafficAgentMode.DisabledByCollision,
                        isStopped,
                        pendingExitTrig,
                        v.CurrentLaneId));

                    if (v.Mode == TrafficAgentMode.DisabledByCollision)
                    {
                        RegisterDisabledVehicle(v, vehHalfLen, vehHalfWidth);
                        continue;
                    }

                    if (v.Mode == TrafficAgentMode.ChangingLane)
                    {
                        RegisterProjectedOnLane(v.LaneChangeFromLaneId, v.VehicleId, v.Position, v.CurrentSpeedMps, vehHalfLen, false, false, v.CurrentSpeedMps <= 0.2f, -1f, vehicleWidthMeters);
                        RegisterProjectedOnLane(v.LaneChangeTargetLaneId, v.VehicleId, v.Position, v.CurrentSpeedMps, vehHalfLen, false, false, v.CurrentSpeedMps <= 0.2f, -1f, vehicleWidthMeters);
                        continue;
                    }

                    if (v.ActiveTransition != null)
                    {
                        if (_entriesByTransition.TryGetValue(v.ActiveTransition, out List<LaneOccupancyEntry> trList))
                        {
                            trList.Add(new LaneOccupancyEntry(
                                v.VehicleId,
                                v.DistanceAlongTransitionMeters,
                                v.CurrentSpeedMps,
                                vehHalfLen,
                                false,
                                false,
                                v.CurrentSpeedMps <= 0.2f,
                                v.Position,
                                -1f));
                        }

                        bool skipFromLaneProjection =
                            (v.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutExit &&
                             v.DistanceAlongTransitionMeters > 1.5f) ||
                            (v.ActiveTransition.Kind == TrafficTransitionKind.BranchExit &&
                             (v.DistanceAlongTransitionMeters > 2.0f ||
                              IsOutsideLaneLateralBounds(v.ActiveTransition.FromLaneId, v.Position, 0.4f)));
                        if (!skipFromLaneProjection)
                        {
                            RegisterProjectedOnLane(v.ActiveTransition.FromLaneId, v.VehicleId, v.Position, v.CurrentSpeedMps, vehHalfLen, false, false, v.CurrentSpeedMps <= 0.2f, -1f, vehicleWidthMeters);
                        }
                        RegisterProjectedOnLane(v.ActiveTransition.ToLaneId, v.VehicleId, v.Position, v.CurrentSpeedMps, vehHalfLen, false, false, v.CurrentSpeedMps <= 0.2f, -1f, vehicleWidthMeters);
                        continue;
                    }

                    if (!string.IsNullOrEmpty(v.CurrentLaneId) && _entriesByLane.TryGetValue(v.CurrentLaneId, out List<LaneOccupancyEntry> list))
                    {
                        list.Add(new LaneOccupancyEntry(
                            v.VehicleId,
                            v.DistanceAlongLaneMeters,
                            v.CurrentSpeedMps,
                            vehHalfLen,
                            false,
                            false,
                            v.CurrentSpeedMps <= 0.2f,
                            v.Position,
                            pendingExitTrig));
                    }
                }
            }

            if (bus.IsValid)
            {
                _activeSnapshots.Add(new ActiveVehicleSnapshot(
                    -1,
                    bus.Position,
                    bus.ForwardXZ,
                    bus.SpeedMps,
                    bus.LengthMeters * 0.5f,
                    true,
                    false,
                    bus.IsStopped,
                    -1f,
                    null));
                RegisterBusObb(bus);
            }

            if (secondaryBus.IsValid)
            {
                RegisterBusObb(secondaryBus);
            }

            if (externalObstacles != null)
            {
                for (int i = 0; i < externalObstacles.Count; i++)
                {
                    TrafficObstacleSnapshot obs = externalObstacles[i];
                    if (!obs.IsActive)
                    {
                        continue;
                    }

                    int obstacleId = obs.IsPedestrian ? -3 : -2;
                    float obstacleSpeedMps = obs.IsPedestrian ? 0f : obs.SpeedMps;
                    bool obstacleIsStopped = obs.IsPedestrian || obs.SpeedMps <= 0.2f;

                    _activeSnapshots.Add(new ActiveVehicleSnapshot(
                        obstacleId,
                        obs.Position,
                        new TrafficPoint3(0f, 0f, 1f),
                        obstacleSpeedMps,
                        obs.RadiusMeters,
                        false,
                        true,
                        obstacleIsStopped,
                        -1f,
                        null,
                        obs.IsPedestrian));
                    RegisterExternalObstacle(obs);
                }
            }
        }

        public int GetLaneOccupancyCount(string laneId)
        {
            if (!string.IsNullOrEmpty(laneId) && _entriesByLane.TryGetValue(laneId, out List<LaneOccupancyEntry> list))
            {
                return list.Count;
            }
            return 0;
        }

        public TrafficLeaderQueryResult FindLeaderAhead(
            TrafficVehicleState state,
            float maxSearchMeters,
            float selfLengthMeters = 4.35f,
            TrafficSimulationTuning tuning = null)
        {
            if (state == null || string.IsNullOrEmpty(state.CurrentLaneId) || maxSearchMeters <= 0f)
            {
                return TrafficLeaderQueryResult.None;
            }

            float selfHalfLen = selfLengthMeters * 0.5f;
            float roundaboutConeDist = tuning != null ? tuning.RoundaboutSpatialConeDistanceMeters : 11.0f;
            TrafficLeaderQueryResult best = TrafficLeaderQueryResult.None;

            // Si está en transición activa: primero buscar en la misma transición, luego en ToLaneId (+ hasta 3 saltos)
            if (state.ActiveTransition != null)
            {
                SearchTransitionForward(
                    state.ActiveTransition,
                    state.DistanceAlongTransitionMeters,
                    0f,
                    maxSearchMeters,
                    state,
                    selfHalfLen,
                    ref best);

                if (state.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutEntry ||
                    state.ActiveTransition.Kind == TrafficTransitionKind.Merge)
                {
                    SearchConvergingSiblingTransitionsForward(
                        state,
                        maxSearchMeters,
                        selfHalfLen,
                        tuning,
                        ref best);
                }

                if (_pathEvaluator.TryGetLane(state.ActiveTransition.ToLaneId, out TrafficLaneDefinition trToLane) &&
                    trToLane.Samples.Count >= 2)
                {
                    float trRemaining = Math.Max(0f, _pathEvaluator.GetTransitionLengthMeters(state.ActiveTransition) - state.DistanceAlongTransitionMeters);
                    int toIdx = ClampInt(state.ActiveTransition.ToSampleIndex, 0, trToLane.Samples.Count - 1);
                    float startDist = trToLane.Samples[toIdx].DistanceAlongLaneMeters;
                    SearchLaneForward(
                        trToLane,
                        startDist,
                        trRemaining,
                        maxSearchMeters,
                        state,
                        selfHalfLen,
                        ref best);

                    if (!trToLane.IsClosedLoop)
                    {
                        TrafficLaneDefinition hopLane = trToLane;
                        TrafficLaneTransition hopTr = FindDefaultOutgoingTransition(hopLane);
                        float baseOffset = hopTr != null
                            ? trRemaining + Math.Max(0f, _pathEvaluator.GetTransitionTriggerDistance(hopLane, hopTr) - startDist)
                            : trRemaining + Math.Max(0f, trToLane.TotalLengthMeters - startDist);

                        for (int hop = 0; hop < 3 && baseOffset < maxSearchMeters && hopTr != null; hop++)
                        {
                            SearchTransitionForward(
                                hopTr,
                                0f,
                                baseOffset,
                                maxSearchMeters,
                                state,
                                selfHalfLen,
                                ref best);

                            if (!_pathEvaluator.TryGetLane(hopTr.ToLaneId, out TrafficLaneDefinition nextLane) || nextLane.Samples.Count < 2)
                            {
                                break;
                            }

                            float hopTrLen = _pathEvaluator.GetTransitionLengthMeters(hopTr);
                            int hopIdx = ClampInt(hopTr.ToSampleIndex, 0, nextLane.Samples.Count - 1);
                            float hopStart = nextLane.Samples[hopIdx].DistanceAlongLaneMeters;
                            float laneOffset = baseOffset + hopTrLen;

                            SearchLaneForward(
                                nextLane,
                                hopStart,
                                laneOffset,
                                maxSearchMeters,
                                state,
                                selfHalfLen,
                                ref best);

                            if (nextLane.IsClosedLoop)
                            {
                                break;
                            }

                            hopLane = nextLane;
                            hopTr = FindDefaultOutgoingTransition(hopLane);
                            baseOffset = hopTr != null
                                ? laneOffset + Math.Max(0f, _pathEvaluator.GetTransitionTriggerDistance(hopLane, hopTr) - hopStart)
                                : laneOffset + Math.Max(0f, nextLane.TotalLengthMeters - hopStart);
                        }
                    }
                }

                SearchSpatialConeAhead(state, selfHalfLen, Math.Min(maxSearchMeters, 28f), roundaboutConeDist, tuning, ref best);
                return best;
            }

            if (!_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane) || currentLane.Samples.Count < 2)
            {
                return TrafficLeaderQueryResult.None;
            }

            SearchLaneForward(
                currentLane,
                state.DistanceAlongLaneMeters,
                0f,
                maxSearchMeters,
                state,
                selfHalfLen,
                ref best);

            // Multi-hop hacia delante (hasta 3 saltos) cuando la distancia restante < maxSearchMeters
            if (!currentLane.IsClosedLoop)
            {
                TrafficLaneDefinition hopLane = currentLane;
                TrafficLaneTransition nextTr = state.PlannedTransition ?? FindDefaultOutgoingTransition(hopLane);
                float baseOffset = nextTr != null
                    ? Math.Max(0f, _pathEvaluator.GetTransitionTriggerDistance(hopLane, nextTr) - state.DistanceAlongLaneMeters)
                    : Math.Max(0f, currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters);

                for (int hop = 0; hop < 3 && baseOffset < maxSearchMeters && nextTr != null; hop++)
                {
                    SearchTransitionForward(
                        nextTr,
                        0f,
                        baseOffset,
                        maxSearchMeters,
                        state,
                        selfHalfLen,
                        ref best);

                    if (!_pathEvaluator.TryGetLane(nextTr.ToLaneId, out TrafficLaneDefinition nextLane) || nextLane.Samples.Count < 2)
                    {
                        break;
                    }

                    float trLen = _pathEvaluator.GetTransitionLengthMeters(nextTr);
                    int toIdx = ClampInt(nextTr.ToSampleIndex, 0, nextLane.Samples.Count - 1);
                    float nextStart = nextLane.Samples[toIdx].DistanceAlongLaneMeters;
                    float laneOffset = baseOffset + trLen;

                    SearchLaneForward(
                        nextLane,
                        nextStart,
                        laneOffset,
                        maxSearchMeters,
                        state,
                        selfHalfLen,
                        ref best);

                    if (nextLane.IsClosedLoop)
                    {
                        break;
                    }

                    hopLane = nextLane;
                    nextTr = FindDefaultOutgoingTransition(hopLane);
                    baseOffset = nextTr != null
                        ? laneOffset + Math.Max(0f, _pathEvaluator.GetTransitionTriggerDistance(hopLane, nextTr) - nextStart)
                        : laneOffset + Math.Max(0f, nextLane.TotalLengthMeters - nextStart);
                }
            }

            // Respaldo espacial 2D frontal (28 m para bus/peatón/obstáculo, caja ultra-corta para IA normal)
            SearchSpatialConeAhead(state, selfHalfLen, Math.Min(maxSearchMeters, 28f), roundaboutConeDist, tuning, ref best);
            return best;
        }

        public bool IsAdjacentLaneClearForLaneChange(
            TrafficVehicleState state,
            TrafficLaneDefinition targetLane,
            float targetDistanceAlongLane,
            TrafficSimulationTuning tuning)
        {
            if (state == null || targetLane == null || tuning == null)
            {
                return false;
            }

            if (!_entriesByLane.TryGetValue(targetLane.LaneId, out List<LaneOccupancyEntry> entries) || entries.Count == 0)
            {
                return true;
            }

            float totalLen = targetLane.TotalLengthMeters;
            bool isLoop = targetLane.IsClosedLoop && totalLen > 1e-3f;

            for (int i = 0; i < entries.Count; i++)
            {
                LaneOccupancyEntry e = entries[i];
                if (!e.IsBus && e.VehicleId == state.VehicleId)
                {
                    continue;
                }

                float signedDelta = e.DistanceAlongLaneMeters - targetDistanceAlongLane;
                if (isLoop)
                {
                    // Ignorar vehículos del anillo cuya salida comprometida esté antes de conflictDistanceMeters
                    if (!e.IsBus && e.PendingRoundaboutExitTriggerDist >= 0f)
                    {
                        float distToExit = TrafficPathEvaluator.CircularForwardDistance(
                            e.DistanceAlongLaneMeters,
                            e.PendingRoundaboutExitTriggerDist,
                            totalLen);
                        float distToConflict = TrafficPathEvaluator.CircularForwardDistance(
                            e.DistanceAlongLaneMeters,
                            targetDistanceAlongLane,
                            totalLen);
                        if (distToExit < distToConflict && distToExit < totalLen * 0.5f)
                        {
                            continue;
                        }
                    }

                    if (signedDelta > totalLen * 0.5f) signedDelta -= totalLen;
                    else if (signedDelta < -totalLen * 0.5f) signedDelta += totalLen;
                }

                if (e.IsPedestrian)
                {
                    if (signedDelta >= -4.0f && signedDelta <= tuning.AdjacentLaneFrontClearanceMeters + 8.0f)
                    {
                        return false;
                    }
                    continue;
                }

                if (e.IsBus || e.IsDisabledObstacle)
                {
                    float rearBlock = tuning.AdjacentLaneRearClearanceMeters + e.HalfLengthMeters;
                    float frontBlock = tuning.AdjacentLaneFrontClearanceMeters + e.HalfLengthMeters;
                    if (signedDelta >= -rearBlock && signedDelta <= frontBlock)
                    {
                        return false;
                    }
                    continue;
                }

                if (signedDelta >= 0f)
                {
                    float netAhead = signedDelta - (e.HalfLengthMeters + tuning.VehicleLengthMeters * 0.5f);
                    if (netAhead < tuning.AdjacentLaneFrontClearanceMeters)
                    {
                        return false;
                    }
                }
                else
                {
                    float netBehind = (-signedDelta) - (e.HalfLengthMeters + tuning.VehicleLengthMeters * 0.5f);
                    float speedDiff = Math.Max(0f, e.SpeedMps - state.CurrentSpeedMps);
                    float dynamicRearMargin = tuning.AdjacentLaneRearClearanceMeters + speedDiff * 2.5f;
                    if (netBehind < dynamicRearMargin)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool IsConflictZoneOccupied(
            string targetLaneId,
            float conflictDistanceMeters,
            float lookbackMeters,
            int ignoreVehicleId,
            out int blockingVehicleId,
            out bool blockedByBus,
            out bool blockerIsStopped,
            float slowSpeedThreshold = 0.8f)
        {
            blockingVehicleId = -1;
            blockedByBus = false;
            blockerIsStopped = false;

            if (string.IsNullOrEmpty(targetLaneId) ||
                !_entriesByLane.TryGetValue(targetLaneId, out List<LaneOccupancyEntry> entries) ||
                entries.Count == 0)
            {
                return false;
            }

            if (!_pathEvaluator.TryGetLane(targetLaneId, out TrafficLaneDefinition targetLane))
            {
                return false;
            }

            bool isLoop = targetLane.IsClosedLoop && targetLane.TotalLengthMeters > 1e-3f;
            float totalLen = targetLane.TotalLengthMeters;

            for (int i = 0; i < entries.Count; i++)
            {
                LaneOccupancyEntry e = entries[i];
                if (!e.IsBus && e.VehicleId == ignoreVehicleId)
                {
                    continue;
                }

                float signedDelta = conflictDistanceMeters - e.DistanceAlongLaneMeters;
                if (isLoop)
                {
                    // Ignorar vehículos del anillo cuya salida comprometida esté antes de conflictDistanceMeters
                    if (!e.IsBus && e.PendingRoundaboutExitTriggerDist >= 0f)
                    {
                        float distToExit = TrafficPathEvaluator.CircularForwardDistance(
                            e.DistanceAlongLaneMeters,
                            e.PendingRoundaboutExitTriggerDist,
                            totalLen);
                        float distToConflict = TrafficPathEvaluator.CircularForwardDistance(
                            e.DistanceAlongLaneMeters,
                            conflictDistanceMeters,
                            totalLen);
                        if (distToExit < distToConflict && distToExit < totalLen * 0.5f)
                        {
                            continue;
                        }
                    }

                    if (signedDelta > totalLen * 0.5f) signedDelta -= totalLen;
                    else if (signedDelta < -totalLen * 0.5f) signedDelta += totalLen;
                }

                // Dentro de la ventana [conflict - lookback, conflict + 0.5m]
                if (signedDelta >= -0.5f && signedDelta <= lookbackMeters + e.HalfLengthMeters)
                {
                    blockingVehicleId = e.VehicleId;
                    blockedByBus = e.IsBus;
                    blockerIsStopped = e.IsStopped || e.SpeedMps <= slowSpeedThreshold;
                    return true;
                }
            }

            return false;
        }

        public bool IsMergeSiblingOccupied(
            string currentLaneId,
            TrafficLaneTransition mergeTransition,
            float selfDistanceToMergeMeters,
            float horizonMeters,
            int selfVehicleId,
            out int blockingVehicleId,
            out bool blockedByBus,
            out bool blockerIsStopped,
            float slowSpeedThreshold = 0.8f,
            float convergenceProximityMeters = 10.0f)
        {
            blockingVehicleId = -1;
            blockedByBus = false;
            blockerIsStopped = false;

            if (mergeTransition == null || string.IsNullOrEmpty(mergeTransition.ToLaneId))
            {
                return false;
            }

            bool hasSelfLane = _pathEvaluator.TryGetLane(currentLaneId, out TrafficLaneDefinition selfLane);
            int selfLaneIndex = hasSelfLane ? selfLane.LaneIndex : 0;
            _pathEvaluator.TryGetLane(mergeTransition.ToLaneId, out TrafficLaneDefinition toLane);

            IReadOnlyList<TrafficLaneTransition> incoming = _graph.GetIncomingTransitions(mergeTransition.ToLaneId);
            for (int t = 0; t < incoming.Count; t++)
            {
                TrafficLaneTransition siblingTr = incoming[t];
                if (string.Equals(siblingTr.FromLaneId, currentLaneId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (siblingTr.Kind != mergeTransition.Kind)
                {
                    continue;
                }

                bool hasSiblingLane = _pathEvaluator.TryGetLane(siblingTr.FromLaneId, out TrafficLaneDefinition siblingLane);
                if (!AreTransitionsConverging(
                        mergeTransition,
                        siblingTr,
                        hasSelfLane ? selfLane : null,
                        hasSiblingLane ? siblingLane : null,
                        toLane,
                        convergenceProximityMeters))
                {
                    continue;
                }

                float siblingTrLen = _pathEvaluator.GetTransitionLengthMeters(siblingTr);
                int otherLaneIndex = hasSiblingLane ? siblingLane.LaneIndex : 0;

                if (_entriesByTransition.TryGetValue(siblingTr, out List<LaneOccupancyEntry> trEntries))
                {
                    for (int i = 0; i < trEntries.Count; i++)
                    {
                        LaneOccupancyEntry e = trEntries[i];
                        if (!e.IsBus && e.VehicleId == selfVehicleId)
                        {
                            continue;
                        }

                        float otherDistToMerge = Math.Max(0f, siblingTrLen - e.DistanceAlongLaneMeters);
                        bool hasPriority = e.IsBus
                            ? (otherDistToMerge < selfDistanceToMergeMeters + 2.5f)
                            : (otherDistToMerge < selfDistanceToMergeMeters - 0.5f ||
                               (Math.Abs(otherDistToMerge - selfDistanceToMergeMeters) <= 0.5f &&
                                (otherLaneIndex < selfLaneIndex ||
                                 (otherLaneIndex == selfLaneIndex && e.VehicleId < selfVehicleId))));

                        if (otherDistToMerge <= horizonMeters && hasPriority)
                        {
                            blockingVehicleId = e.VehicleId;
                            blockedByBus = e.IsBus;
                            blockerIsStopped = e.IsStopped || e.SpeedMps <= slowSpeedThreshold;
                            return true;
                        }
                    }
                }

                if (hasSiblingLane &&
                    _entriesByLane.TryGetValue(siblingLane.LaneId, out List<LaneOccupancyEntry> laneEntries))
                {
                    float trigDist = _pathEvaluator.GetTransitionTriggerDistance(siblingLane, siblingTr);
                    for (int i = 0; i < laneEntries.Count; i++)
                    {
                        LaneOccupancyEntry e = laneEntries[i];
                        if (!e.IsBus && e.VehicleId == selfVehicleId)
                        {
                            continue;
                        }

                        float distOnLane = trigDist - e.DistanceAlongLaneMeters;
                        if (distOnLane < -4.0f)
                        {
                            continue;
                        }

                        float otherDistToMerge = Math.Max(0f, distOnLane) + siblingTrLen;
                        bool hasPriority = e.IsBus
                            ? (otherDistToMerge < selfDistanceToMergeMeters + 2.5f)
                            : (otherDistToMerge < selfDistanceToMergeMeters - 0.5f ||
                               (Math.Abs(otherDistToMerge - selfDistanceToMergeMeters) <= 0.5f &&
                                (otherLaneIndex < selfLaneIndex ||
                                 (otherLaneIndex == selfLaneIndex && e.VehicleId < selfVehicleId))));

                        if (otherDistToMerge <= horizonMeters && hasPriority)
                        {
                            blockingVehicleId = e.VehicleId;
                            blockedByBus = e.IsBus;
                            blockerIsStopped = e.IsStopped || e.SpeedMps <= slowSpeedThreshold;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void SearchLaneForward(
            TrafficLaneDefinition lane,
            float startDistance,
            float baseOffsetMeters,
            float maxSearchMeters,
            TrafficVehicleState selfState,
            float selfHalfLen,
            ref TrafficLeaderQueryResult best)
        {
            if (!_entriesByLane.TryGetValue(lane.LaneId, out List<LaneOccupancyEntry> entries) || entries.Count == 0)
            {
                return;
            }

            bool isLoop = lane.IsClosedLoop && lane.TotalLengthMeters > 1e-3f;
            float totalLen = lane.TotalLengthMeters;

            for (int i = 0; i < entries.Count; i++)
            {
                LaneOccupancyEntry e = entries[i];
                if (!e.IsBus && e.VehicleId == selfState.VehicleId)
                {
                    continue;
                }

                if (e.IsBus)
                {
                    TrafficPoint3 toBus = e.Position - selfState.Position;
                    if (TrafficPoint3.DotXZ(toBus, selfState.ForwardXZ) <= 0.25f)
                    {
                        continue;
                    }
                }

                float fwdDist;
                if (isLoop)
                {
                    fwdDist = TrafficPathEvaluator.CircularForwardDistance(startDistance, e.DistanceAlongLaneMeters, totalLen);
                    if (fwdDist < 0.05f || fwdDist > totalLen * 0.55f)
                    {
                        continue;
                    }
                }
                else
                {
                    fwdDist = e.DistanceAlongLaneMeters - startDistance;
                    if (fwdDist <= 0.05f)
                    {
                        continue;
                    }
                }

                float totalCenterDist = baseOffsetMeters + fwdDist;
                float netDist = totalCenterDist - (selfHalfLen + e.HalfLengthMeters);
                if (netDist < 0f)
                {
                    netDist = 0f;
                }

                if (totalCenterDist <= maxSearchMeters && (!best.HasLeader || netDist < best.NetDistanceMeters))
                {
                    best = new TrafficLeaderQueryResult(
                        true,
                        netDist,
                        e.SpeedMps,
                        e.IsBus,
                        e.IsDisabledObstacle,
                        e.VehicleId,
                        e.IsPedestrian);
                }
            }
        }

        private void SearchTransitionForward(
            TrafficLaneTransition transition,
            float startDistance,
            float baseOffsetMeters,
            float maxSearchMeters,
            TrafficVehicleState selfState,
            float selfHalfLen,
            ref TrafficLeaderQueryResult best)
        {
            if (transition == null ||
                !_entriesByTransition.TryGetValue(transition, out List<LaneOccupancyEntry> entries) ||
                entries.Count == 0)
            {
                return;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                LaneOccupancyEntry e = entries[i];
                if (!e.IsBus && e.VehicleId == selfState.VehicleId)
                {
                    continue;
                }

                float fwdDist = e.DistanceAlongLaneMeters - startDistance;
                if (fwdDist <= 0.05f)
                {
                    continue;
                }

                float totalCenterDist = baseOffsetMeters + fwdDist;
                float netDist = totalCenterDist - (selfHalfLen + e.HalfLengthMeters);
                if (netDist < 0f)
                {
                    netDist = 0f;
                }

                if (totalCenterDist <= maxSearchMeters && (!best.HasLeader || netDist < best.NetDistanceMeters))
                {
                    best = new TrafficLeaderQueryResult(
                        true,
                        netDist,
                        e.SpeedMps,
                        e.IsBus,
                        e.IsDisabledObstacle,
                        e.VehicleId,
                        e.IsPedestrian);
                }
            }
        }

        private void SearchConvergingSiblingTransitionsForward(
            TrafficVehicleState selfState,
            float maxSearchMeters,
            float selfHalfLen,
            TrafficSimulationTuning tuning,
            ref TrafficLeaderQueryResult best)
        {
            TrafficLaneTransition activeTr = selfState.ActiveTransition;
            if (activeTr == null || string.IsNullOrEmpty(activeTr.ToLaneId))
            {
                return;
            }

            float convergenceProximity = tuning != null
                ? tuning.RoundaboutEntryConvergenceProximityMeters
                : 10.0f;

            float selfRemaining = Math.Max(0f, _pathEvaluator.GetTransitionLengthMeters(activeTr) - selfState.DistanceAlongTransitionMeters);
            _pathEvaluator.TryGetLane(activeTr.FromLaneId, out TrafficLaneDefinition selfLane);
            _pathEvaluator.TryGetLane(activeTr.ToLaneId, out TrafficLaneDefinition toLane);

            IReadOnlyList<TrafficLaneTransition> incoming = _graph.GetIncomingTransitions(activeTr.ToLaneId);
            for (int t = 0; t < incoming.Count; t++)
            {
                TrafficLaneTransition siblingTr = incoming[t];
                if (ReferenceEquals(siblingTr, activeTr) ||
                    string.Equals(siblingTr.FromLaneId, activeTr.FromLaneId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (siblingTr.Kind != activeTr.Kind)
                {
                    continue;
                }

                _pathEvaluator.TryGetLane(siblingTr.FromLaneId, out TrafficLaneDefinition siblingLane);
                if (!AreTransitionsConverging(activeTr, siblingTr, selfLane, siblingLane, toLane, convergenceProximity))
                {
                    continue;
                }

                if (!_entriesByTransition.TryGetValue(siblingTr, out List<LaneOccupancyEntry> entries) ||
                    entries.Count == 0)
                {
                    continue;
                }

                float siblingTrLen = _pathEvaluator.GetTransitionLengthMeters(siblingTr);
                for (int i = 0; i < entries.Count; i++)
                {
                    LaneOccupancyEntry e = entries[i];
                    if (!e.IsBus && e.VehicleId == selfState.VehicleId)
                    {
                        continue;
                    }

                    float otherRemaining = Math.Max(0f, siblingTrLen - e.DistanceAlongLaneMeters);
                    float fwdDist = selfRemaining - otherRemaining;
                    if (fwdDist <= 0.05f || fwdDist > maxSearchMeters)
                    {
                        continue;
                    }

                    float netDist = fwdDist - (selfHalfLen + e.HalfLengthMeters);
                    if (netDist < 0f)
                    {
                        netDist = 0f;
                    }

                    if (!best.HasLeader || netDist < best.NetDistanceMeters)
                    {
                        best = new TrafficLeaderQueryResult(
                            true,
                            netDist,
                            e.SpeedMps,
                            e.IsBus,
                            e.IsDisabledObstacle,
                            e.VehicleId,
                            e.IsPedestrian);
                    }
                }
            }
        }

        private static bool AreTransitionsConverging(
            TrafficLaneTransition primary,
            TrafficLaneTransition sibling,
            TrafficLaneDefinition primaryFromLane,
            TrafficLaneDefinition siblingFromLane,
            TrafficLaneDefinition toLane,
            float convergenceProximityMeters)
        {
            if (primaryFromLane != null &&
                siblingFromLane != null &&
                string.Equals(primaryFromLane.TrajectoryId, siblingFromLane.TrajectoryId, StringComparison.Ordinal))
            {
                return true;
            }

            if (toLane == null || toLane.Samples.Count == 0)
            {
                return false;
            }

            int idxA = ClampInt(primary.ToSampleIndex, 0, toLane.Samples.Count - 1);
            int idxB = ClampInt(sibling.ToSampleIndex, 0, toLane.Samples.Count - 1);
            float distA = toLane.Samples[idxA].DistanceAlongLaneMeters;
            float distB = toLane.Samples[idxB].DistanceAlongLaneMeters;
            float longDist = Math.Abs(distA - distB);
            if (toLane.IsClosedLoop && toLane.TotalLengthMeters > 1e-3f)
            {
                longDist = Math.Min(longDist, toLane.TotalLengthMeters - longDist);
            }

            return longDist <= convergenceProximityMeters;
        }

        private bool IsOutsideLaneLateralBounds(string laneId, TrafficPoint3 worldPos, float marginMeters)
        {
            if (string.IsNullOrEmpty(laneId) ||
                !_pathEvaluator.TryGetLane(laneId, out TrafficLaneDefinition lane) ||
                lane.Samples.Count < 2 ||
                !_pathEvaluator.TryProjectPointToLane(lane, worldPos, out float projDist, out float absLat, out _))
            {
                return false;
            }

            TrafficLaneSample sample = _pathEvaluator.SampleLaneAtDistance(lane, projDist);
            float laneHalfWidth = (sample.LaneWidthMeters > 0.1f ? sample.LaneWidthMeters : 3.5f) * 0.5f;
            return absLat > laneHalfWidth + marginMeters;
        }

        private void SearchSpatialConeAhead(
            TrafficVehicleState selfState,
            float selfHalfLen,
            float maxConeDistanceMeters,
            float roundaboutConeDistanceMeters,
            TrafficSimulationTuning tuning,
            ref TrafficLeaderQueryResult best)
        {
            TrafficPoint3 selfFwd = selfState.ForwardXZ.NormalizedXZ();
            if (selfFwd.LengthSquared <= 1e-6f)
            {
                return;
            }

            bool inRoundaboutOrCurvedTransition =
                (selfState.ActiveTransition != null &&
                 (selfState.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutEntry ||
                  selfState.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutExit ||
                  selfState.ActiveTransition.AlignmentDotXZ < 0.96f)) ||
                (!string.IsNullOrEmpty(selfState.CurrentLaneId) &&
                 _pathEvaluator.TryGetLane(selfState.CurrentLaneId, out TrafficLaneDefinition curLane) &&
                 curLane.IsClosedLoop);

            if (inRoundaboutOrCurvedTransition)
            {
                maxConeDistanceMeters = Math.Min(maxConeDistanceMeters, roundaboutConeDistanceMeters);
            }

            float aiConeDist = tuning != null ? tuning.AiEmergencyConeDistanceMeters : 6.5f;
            float aiConeHalfWidth = tuning != null ? tuning.AiEmergencyConeHalfWidthMeters : 1.05f;
            float aiConeMinDot = tuning != null ? tuning.AiEmergencyConeMinDotXZ : 0.75f;
            float pedConeDist = tuning != null ? tuning.PedestrianSpatialConeDistanceMeters : 40.0f;

            TrafficPoint3 selfRight = selfFwd.RightXZ();

            for (int i = 0; i < _activeSnapshots.Count; i++)
            {
                ActiveVehicleSnapshot other = _activeSnapshots[i];
                if (!other.IsBus && other.VehicleId == selfState.VehicleId)
                {
                    continue;
                }

                TrafficPoint3 delta = other.Position - selfState.Position;
                float longitudinal = delta.X * selfFwd.X + delta.Z * selfFwd.Z;
                float lateral = Math.Abs(delta.X * selfRight.X + delta.Z * selfRight.Z);

                if (other.IsBus || other.IsPedestrian || other.IsDisabledObstacle)
                {
                    if (Math.Abs(delta.Y) > 2.5f)
                    {
                        continue;
                    }

                    if (other.IsBus && TrafficPoint3.DotXZ(delta, selfFwd) <= 0.25f)
                    {
                        continue;
                    }

                    float effectiveMaxDist = other.IsPedestrian
                        ? Math.Max(maxConeDistanceMeters, pedConeDist)
                        : maxConeDistanceMeters;

                    if (longitudinal <= 0.2f || longitudinal >= effectiveMaxDist)
                    {
                        continue;
                    }

                    if (other.IsPedestrian)
                    {
                        float pedLatLimit = (tuning != null ? tuning.PedestrianConeLateralMarginMeters : 1.05f) + other.HalfLength;
                        if (lateral > pedLatLimit)
                        {
                            continue;
                        }
                    }
                    else if (other.IsDisabledObstacle && other.IsStopped)
                    {
                        if (lateral > 1.25f)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        if (lateral > 1.35f)
                        {
                            continue;
                        }

                        if (!other.IsBus && TrafficPoint3.DotXZ(selfFwd, other.ForwardXZ) <= 0.35f)
                        {
                            continue;
                        }
                    }
                }
                else
                {
                    // Coches IA normales: caja anti-solape ultra-corta para evitar bloqueos cruzados en cruces
                    if (Math.Abs(delta.Y) > 2.2f)
                    {
                        continue;
                    }

                    if (longitudinal <= 0.1f || longitudinal > aiConeDist)
                    {
                        continue;
                    }

                    if (lateral > aiConeHalfWidth)
                    {
                        continue;
                    }

                    if (TrafficPoint3.DotXZ(selfFwd, other.ForwardXZ) <= aiConeMinDot)
                    {
                        continue;
                    }
                }

                float netDist = longitudinal - (selfHalfLen + other.HalfLength);
                if (netDist < 0f)
                {
                    netDist = 0f;
                }

                if (!best.HasLeader || netDist < best.NetDistanceMeters)
                {
                    best = new TrafficLeaderQueryResult(
                        true,
                        netDist,
                        other.IsPedestrian ? 0f : other.SpeedMps,
                        other.IsBus,
                        other.IsDisabledObstacle,
                        other.VehicleId,
                        other.IsPedestrian);
                }
            }
        }

        private TrafficLaneTransition FindDefaultOutgoingTransition(TrafficLaneDefinition lane)
        {
            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(lane.LaneId);
            TrafficLaneTransition fallbackBranchExit = null;
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (!_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                if (tr.Kind != TrafficTransitionKind.BranchExit)
                {
                    return tr;
                }

                if (fallbackBranchExit == null && tr.FromSampleIndex >= lane.Samples.Count - 2)
                {
                    fallbackBranchExit = tr;
                }
            }
            return fallbackBranchExit;
        }

        private void RegisterDisabledVehicle(TrafficVehicleState v, float vehHalfLen, float vehHalfWidth)
        {
            if (string.IsNullOrEmpty(v.CurrentLaneId) ||
                !_pathEvaluator.TryGetLane(v.CurrentLaneId, out TrafficLaneDefinition lane) ||
                !_pathEvaluator.TryProjectPointToLane(lane, v.Position, out float dist, out float latOffset, out _))
            {
                return;
            }

            TrafficLaneSample sample = _pathEvaluator.SampleLaneAtDistance(lane, dist);
            float laneHalfWidth = Math.Max(1.5f, sample.LaneWidthMeters * 0.5f);
            if (Math.Abs(latOffset) <= laneHalfWidth + vehHalfWidth)
            {
                _entriesByLane[lane.LaneId].Add(new LaneOccupancyEntry(
                    v.VehicleId,
                    dist,
                    0f,
                    vehHalfLen,
                    false,
                    true,
                    true,
                    v.Position,
                    -1f));
            }
        }

        private void RegisterProjectedOnLane(
            string laneId,
            int vehicleId,
            TrafficPoint3 pos,
            float speedMps,
            float halfLen,
            bool isBus,
            bool isDisabled,
            bool isStopped,
            float pendingRoundaboutExitTriggerDist,
            float vehicleWidthMeters = 1.80f)
        {
            if (string.IsNullOrEmpty(laneId) ||
                !_pathEvaluator.TryGetLane(laneId, out TrafficLaneDefinition lane) ||
                !_entriesByLane.TryGetValue(laneId, out List<LaneOccupancyEntry> list))
            {
                return;
            }

            if (_pathEvaluator.TryProjectPointToLane(lane, pos, out float dist, out float lateralSignedOffset, out _))
            {
                TrafficLaneSample sample = _pathEvaluator.SampleLaneAtDistance(lane, dist);
                float laneHalfWidth = sample.LaneWidthMeters > 0.1f ? sample.LaneWidthMeters * 0.5f : 2.0f;
                if (Math.Abs(lateralSignedOffset) > laneHalfWidth + (vehicleWidthMeters * 0.5f) * 0.85f)
                {
                    return;
                }

                list.Add(new LaneOccupancyEntry(vehicleId, dist, speedMps, halfLen, isBus, isDisabled, isStopped, pos, pendingRoundaboutExitTriggerDist));
            }
        }

        private void RegisterBusObb(TrafficBusSnapshot bus)
        {
            float halfLen = bus.LengthMeters * 0.5f;
            float halfWidth = bus.WidthMeters * 0.5f;
            TrafficPoint3 fwd = bus.ForwardXZ;
            TrafficPoint3 right = fwd.RightXZ();

            _busProbePoints[0] = bus.Position;
            _busProbePoints[1] = bus.Position + fwd * halfLen + right * halfWidth;
            _busProbePoints[2] = bus.Position + fwd * halfLen - right * halfWidth;
            _busProbePoints[3] = bus.Position - fwd * halfLen + right * halfWidth;
            _busProbePoints[4] = bus.Position - fwd * halfLen - right * halfWidth;

            float searchPad = halfLen + 4.5f;
            IReadOnlyList<TrafficLaneDefinition> lanes = _graph.Lanes;
            int minCx = FloorToCell(bus.Position.X - searchPad);
            int maxCx = FloorToCell(bus.Position.X + searchPad);
            int minCz = FloorToCell(bus.Position.Z - searchPad);
            int maxCz = FloorToCell(bus.Position.Z + searchPad);
            int stamp = NextVisitStamp();

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cz = minCz; cz <= maxCz; cz++)
                {
                    if (!_laneGrid.TryGetValue(PackCell(cx, cz), out int[] laneIndices))
                    {
                        continue;
                    }

                    for (int k = 0; k < laneIndices.Length; k++)
                    {
                        int laneIdx = laneIndices[k];
                        if (_laneVisitStamps[laneIdx] == stamp)
                        {
                            continue;
                        }
                        _laneVisitStamps[laneIdx] = stamp;

                        if (!_laneBounds[laneIdx].ContainsWithPadding(bus.Position, searchPad))
                        {
                            continue;
                        }

                        TrafficLaneDefinition lane = lanes[laneIdx];
                        bool hitsLane = false;
                        float minDist = float.MaxValue;
                        float maxDist = float.MinValue;

                        for (int p = 0; p < _busProbePoints.Length; p++)
                        {
                            if (_pathEvaluator.TryProjectPointToLane(lane, _busProbePoints[p], out float d, out float lat, out _))
                            {
                                TrafficLaneSample s = _pathEvaluator.SampleLaneAtDistance(lane, d);
                                float laneHalfWidth = Math.Max(1.5f, s.LaneWidthMeters * 0.5f);
                                if (Math.Abs(lat) <= laneHalfWidth + 0.35f)
                                {
                                    hitsLane = true;
                                    if (d < minDist) minDist = d;
                                    if (d > maxDist) maxDist = d;
                                }
                            }
                        }

                        if (hitsLane)
                        {
                            float centerDist = (minDist + maxDist) * 0.5f;
                            float spanHalf = Math.Max(halfLen, (maxDist - minDist) * 0.5f);
                            _allEntryLists[laneIdx].Add(new LaneOccupancyEntry(
                                -1,
                                centerDist,
                                bus.SpeedMps,
                                spanHalf,
                                true,
                                false,
                                bus.IsStopped,
                                bus.Position,
                                -1f));
                        }
                    }
                }
            }
        }

        private void RegisterExternalObstacle(TrafficObstacleSnapshot obs)
        {
            float pad = obs.RadiusMeters + 4.5f;
            IReadOnlyList<TrafficLaneDefinition> lanes = _graph.Lanes;
            int minCx = FloorToCell(obs.Position.X - pad);
            int maxCx = FloorToCell(obs.Position.X + pad);
            int minCz = FloorToCell(obs.Position.Z - pad);
            int maxCz = FloorToCell(obs.Position.Z + pad);
            int stamp = NextVisitStamp();

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cz = minCz; cz <= maxCz; cz++)
                {
                    if (!_laneGrid.TryGetValue(PackCell(cx, cz), out int[] laneIndices))
                    {
                        continue;
                    }

                    for (int k = 0; k < laneIndices.Length; k++)
                    {
                        int laneIdx = laneIndices[k];
                        if (_laneVisitStamps[laneIdx] == stamp)
                        {
                            continue;
                        }
                        _laneVisitStamps[laneIdx] = stamp;

                        if (!_laneBounds[laneIdx].ContainsWithPadding(obs.Position, pad))
                        {
                            continue;
                        }

                        TrafficLaneDefinition lane = lanes[laneIdx];
                        if (_pathEvaluator.TryProjectPointToLane(lane, obs.Position, out float d, out float lat, out _))
                        {
                            TrafficLaneSample s = _pathEvaluator.SampleLaneAtDistance(lane, d);
                            float laneHalfWidth = Math.Max(1.5f, s.LaneWidthMeters * 0.5f);
                            float lateralMargin = laneHalfWidth + obs.RadiusMeters;
                            if (Math.Abs(lat) <= lateralMargin)
                            {
                                int obstacleId = obs.IsPedestrian ? -3 : -2;
                                float obstacleSpeedMps = obs.IsPedestrian ? 0f : obs.SpeedMps;
                                bool obstacleIsStopped = obs.IsPedestrian || obs.SpeedMps <= 0.2f;

                                _allEntryLists[laneIdx].Add(new LaneOccupancyEntry(
                                    obstacleId,
                                    d,
                                    obstacleSpeedMps,
                                    obs.RadiusMeters,
                                    false,
                                    true,
                                    obstacleIsStopped,
                                    obs.Position,
                                    -1f,
                                    obs.IsPedestrian));
                            }
                        }
                    }
                }
            }

            if (obs.IsPedestrian)
            {
                float trPad = obs.RadiusMeters + 6.0f;
                int trMinCx = FloorToCell(obs.Position.X - trPad);
                int trMaxCx = FloorToCell(obs.Position.X + trPad);
                int trMinCz = FloorToCell(obs.Position.Z - trPad);
                int trMaxCz = FloorToCell(obs.Position.Z + trPad);
                IReadOnlyList<TrafficLaneTransition> transitions = _graph.Transitions;

                for (int cx = trMinCx; cx <= trMaxCx; cx++)
                {
                    for (int cz = trMinCz; cz <= trMaxCz; cz++)
                    {
                        if (!_transitionGrid.TryGetValue(PackCell(cx, cz), out int[] trIndices))
                        {
                            continue;
                        }

                        for (int k = 0; k < trIndices.Length; k++)
                        {
                            int trIdx = trIndices[k];
                            if (_transitionVisitStamps[trIdx] == stamp)
                            {
                                continue;
                            }
                            _transitionVisitStamps[trIdx] = stamp;

                            if (!_transitionBounds[trIdx].ContainsWithPadding(obs.Position, trPad))
                            {
                                continue;
                            }

                            TrafficLaneTransition tr = transitions[trIdx];
                            IReadOnlyList<TrafficLaneSample> conn = tr.ConnectorSamples;
                            float[] segLens = _transitionSegmentLengths[trIdx];
                            if (conn == null || conn.Count < 2 || segLens == null)
                            {
                                continue;
                            }

                            float cumDist = 0f;
                            float bestDistSqXZ = float.MaxValue;
                            float bestDistAlong = 0f;
                            float bestHalfWidth = 1.75f;

                            for (int s = 0; s < conn.Count - 1; s++)
                            {
                                TrafficPoint3 p0 = conn[s].Position;
                                TrafficPoint3 p1 = conn[s + 1].Position;
                                float segLen = segLens[s];
                                float dx = p1.X - p0.X;
                                float dz = p1.Z - p0.Z;
                                float segLenSqXZ = dx * dx + dz * dz;
                                float t = segLenSqXZ > 1e-6f
                                    ? ((obs.Position.X - p0.X) * dx + (obs.Position.Z - p0.Z) * dz) / segLenSqXZ
                                    : 0f;
                                if (t < 0f) t = 0f;
                                else if (t > 1f) t = 1f;

                                float projX = p0.X + dx * t;
                                float projZ = p0.Z + dz * t;
                                float ddx = obs.Position.X - projX;
                                float ddz = obs.Position.Z - projZ;
                                float distSqXZ = ddx * ddx + ddz * ddz;

                                if (distSqXZ < bestDistSqXZ)
                                {
                                    bestDistSqXZ = distSqXZ;
                                    bestDistAlong = cumDist + segLen * t;
                                    bestHalfWidth = Math.Max(1.5f, conn[s].LaneWidthMeters * 0.5f);
                                }

                                cumDist += segLen;
                            }

                            float trMargin = bestHalfWidth + obs.RadiusMeters;
                            if (bestDistSqXZ <= trMargin * trMargin)
                            {
                                _allTransitionLists[trIdx].Add(new LaneOccupancyEntry(
                                    -3,
                                    bestDistAlong,
                                    0f,
                                    obs.RadiusMeters,
                                    false,
                                    true,
                                    true,
                                    obs.Position,
                                    -1f,
                                    true));
                            }
                        }
                    }
                }
            }
        }

        private static int FloorToCell(float coord)
        {
            return (int)Math.Floor(coord * InvSpatialGridCellSize);
        }

        private static long PackCell(int cx, int cz)
        {
            return ((long)cx << 32) | (uint)cz;
        }

        private int NextVisitStamp()
        {
            if (_visitStamp == int.MaxValue)
            {
                Array.Clear(_laneVisitStamps, 0, _laneVisitStamps.Length);
                Array.Clear(_transitionVisitStamps, 0, _transitionVisitStamps.Length);
                _visitStamp = 1;
            }
            else
            {
                _visitStamp++;
            }

            return _visitStamp;
        }

        private static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
