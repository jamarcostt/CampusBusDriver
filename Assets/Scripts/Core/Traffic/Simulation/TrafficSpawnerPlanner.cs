using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Candidato de spawn validado y listo para instanciarse/activarse desde el pool.
    /// </summary>
    public readonly struct TrafficSpawnCandidate
    {
        public string LaneId { get; }
        public float DistanceAlongLaneMeters { get; }
        public TrafficPoint3 Position { get; }
        public TrafficPoint3 ForwardXZ { get; }
        public float SpeedLimitMps { get; }
        public TrafficSpawnOriginKind OriginKind { get; }
        public int ColorIndex { get; }
        public float SpeedFactor { get; }
        public float OrganicLateralOffsetMeters { get; }

        public TrafficSpawnCandidate(
            string laneId,
            float distanceAlongLaneMeters,
            TrafficPoint3 position,
            TrafficPoint3 forwardXZ,
            float speedLimitMps,
            TrafficSpawnOriginKind originKind,
            int colorIndex,
            float speedFactor,
            float organicLateralOffsetMeters)
        {
            LaneId = laneId;
            DistanceAlongLaneMeters = distanceAlongLaneMeters;
            Position = position;
            ForwardXZ = forwardXZ;
            SpeedLimitMps = speedLimitMps;
            OriginKind = originKind;
            ColorIndex = colorIndex;
            SpeedFactor = speedFactor;
            OrganicLateralOffsetMeters = organicLateralOffsetMeters;
        }
    }

    /// <summary>
    /// Planificador puro de spawn y despawn de tráfico en anillo móvil respecto al autobús.
    /// </summary>
    public sealed class TrafficSpawnerPlanner
    {
        private const float KmhToMps = 1f / 3.6f;

        private readonly struct SampleSlot
        {
            public readonly TrafficLaneDefinition Lane;
            public readonly TrafficLaneSample Sample;
            public readonly TrafficLaneRole Role;

            public SampleSlot(TrafficLaneDefinition lane, TrafficLaneSample sample, TrafficLaneRole role)
            {
                Lane = lane;
                Sample = sample;
                Role = role;
            }
        }

        private readonly TrafficNetworkGraph _graph;
        private readonly TrafficPathEvaluator _pathEvaluator;
        private readonly List<SampleSlot> _mainRoadSlots = new List<SampleSlot>(256);
        private readonly List<SampleSlot> _afluenteEntrySlots = new List<SampleSlot>(64);
        private readonly List<SampleSlot> _candidatePool = new List<SampleSlot>(64);
        private readonly List<SampleSlot> _sameOrNeutralPool = new List<SampleSlot>(64);
        private readonly List<SampleSlot> _oppositeDirectionPool = new List<SampleSlot>(64);
        private TrafficPoint3 _lastBusMainDirection;
        private bool _hasLastBusMainDirection;

        public TrafficSpawnerPlanner(TrafficNetworkGraph graph, TrafficPathEvaluator pathEvaluator)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _pathEvaluator = pathEvaluator ?? throw new ArgumentNullException(nameof(pathEvaluator));

            IReadOnlyList<TrafficLaneDefinition> lanes = _graph.Lanes;
            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (lane.Samples.Count < 2)
                {
                    continue;
                }

                TrafficLaneRole role = _graph.GetLaneRole(lane.LaneId);
                if (role == TrafficLaneRole.AfluenteDisconnected)
                {
                    continue;
                }

                if (role == TrafficLaneRole.MainRoad || role == TrafficLaneRole.Roundabout)
                {
                    // Muestreo cada ~10 m para selección rápida de candidatos en anillo
                    float lastD = -100f;
                    for (int s = 0; s < lane.Samples.Count; s++)
                    {
                        TrafficLaneSample sample = lane.Samples[s];
                        if (sample.DistanceAlongLaneMeters - lastD >= 10f)
                        {
                            _mainRoadSlots.Add(new SampleSlot(lane, sample, role));
                            lastD = sample.DistanceAlongLaneMeters;
                        }
                    }
                }
                else if (role == TrafficLaneRole.AfluenteEntrySource && _graph.CanSpawnAtLaneStart(lane.LaneId))
                {
                    _afluenteEntrySlots.Add(new SampleSlot(lane, lane.Samples[0], role));
                }
            }
        }

        public TrafficDespawnReason EvaluateDespawn(
            TrafficVehicleState state,
            TrafficBusSnapshot bus,
            bool isVisibleToCamera,
            TrafficSimulationTuning tuning)
        {
            if (state == null || state.Mode == TrafficAgentMode.Inactive)
            {
                return TrafficDespawnReason.None;
            }

            if (tuning == null) tuning = TrafficSimulationTuning.Default;

            if (!_pathEvaluator.IsLaneNavigable(state.CurrentLaneId))
            {
                return TrafficDespawnReason.InvalidLane;
            }

            if (state.ReachedExitSinkEnd && _graph.CanDespawnAtLaneEnd(state.CurrentLaneId))
            {
                return TrafficDespawnReason.ReachedExitSink;
            }

            if (!bus.IsValid)
            {
                return TrafficDespawnReason.None;
            }

            float distToBus = TrafficPoint3.DistanceXZ(state.Position, bus.Position);

            if (state.IsDisabledObstacle)
            {
                if (!isVisibleToCamera && distToBus > tuning.DisabledDespawnDistanceMeters)
                {
                    return TrafficDespawnReason.DisabledOutOfRange;
                }
                return TrafficDespawnReason.None;
            }

            if (distToBus > tuning.MaxDespawnDistanceMeters)
            {
                return TrafficDespawnReason.TooFarFromBus;
            }

            if (!isVisibleToCamera && distToBus > tuning.BehindBusDespawnDistanceMeters)
            {
                TrafficPoint3 toVehicle = state.Position - bus.Position;
                if (TrafficPoint3.DotXZ(toVehicle, bus.ForwardXZ) < 0f)
                {
                    return TrafficDespawnReason.BehindBusOutOfView;
                }
            }

            if (!isVisibleToCamera && state.StuckTimerSeconds >= tuning.StuckDespawnSeconds)
            {
                return TrafficDespawnReason.StuckOutOfView;
            }

            return TrafficDespawnReason.None;
        }

        public void PlanSpawns(
            TrafficBusSnapshot bus,
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            int currentActiveCount,
            int availablePoolSlots,
            bool isInitialPrepopulate,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            List<TrafficSpawnCandidate> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();

            if (!bus.IsValid || availablePoolSlots <= 0 || rng == null)
            {
                return;
            }

            if (tuning == null) tuning = TrafficSimulationTuning.Default;

            int desiredTarget = isInitialPrepopulate
                ? Math.Min(tuning.InitialPrepopulateCount, tuning.MaxActiveVehicles)
                : Math.Min(tuning.TargetActiveVehicles, tuning.MaxActiveVehicles);

            int needed = Math.Min(availablePoolSlots, desiredTarget - currentActiveCount);
            if (needed <= 0)
            {
                return;
            }

            float minDist = isInitialPrepopulate
                ? tuning.InitialPrepopulateMinDistanceMeters
                : tuning.MainRoadMinSpawnDistanceMeters;
            float maxDist = tuning.MainRoadMaxSpawnDistanceMeters;
            float exclusionRadius = isInitialPrepopulate
                ? tuning.InitialPrepopulateMinDistanceMeters
                : tuning.MainRoadExclusionRadiusMeters;

            float minSpacingSqr = tuning.MinInterVehicleSpawnSpacingMeters * tuning.MinInterVehicleSpawnSpacingMeters;
            bool hasBusMainDir = TryResolveBusMainDirection(bus, out TrafficPoint3 busMainDir);
            int maxOppositeAllowed = Math.Max(1, (int)Math.Round(desiredTarget * tuning.MaxOppositeDirectionShare));
            int activeOppositeMainCount = CountActiveOppositeMainVehicles(activeVehicles, hasBusMainDir, busMainDir);

            for (int i = 0; i < needed; i++)
            {
                bool tryAfluente = !isInitialPrepopulate &&
                                   tuning.EnableAfluenteSpawning &&
                                   _afluenteEntrySlots.Count > 0 &&
                                   rng.NextFloat() < tuning.AfluenteSpawnProbability;

                SampleSlot chosen = default;
                TrafficSpawnOriginKind originKind = isInitialPrepopulate
                    ? TrafficSpawnOriginKind.InitialPrepopulate
                    : TrafficSpawnOriginKind.MainRoad;

                bool found = false;
                if (tryAfluente)
                {
                    found = TryPickSlot(
                        _afluenteEntrySlots,
                        bus,
                        tuning.AfluenteEntryMinDistanceMeters,
                        tuning.AfluenteEntryMaxDistanceMeters,
                        tuning.AfluenteEntryMinDistanceMeters,
                        true,
                        activeVehicles,
                        results,
                        minSpacingSqr,
                        isVisibleToCamera,
                        tuning.PreferOutOfViewSpawnRadiusMeters,
                        rng,
                        out chosen);

                    if (found)
                    {
                        originKind = TrafficSpawnOriginKind.AfluenteEntry;
                    }
                }

                if (!found)
                {
                    found = TryPickMainRoadSlot(
                        bus,
                        minDist,
                        maxDist,
                        exclusionRadius,
                        activeVehicles,
                        results,
                        minSpacingSqr,
                        isVisibleToCamera,
                        tuning.PreferOutOfViewSpawnRadiusMeters,
                        hasBusMainDir,
                        busMainDir,
                        activeOppositeMainCount,
                        maxOppositeAllowed,
                        tuning.OppositeDirectionSpawnProbability,
                        rng,
                        out chosen,
                        out bool pickedOpposite);

                    if (found && pickedOpposite)
                    {
                        activeOppositeMainCount++;
                    }
                }

                if (!found)
                {
                    break;
                }

                float speedLimitMps = Math.Max(2.5f, chosen.Sample.SpeedLimitKmh * KmhToMps);
                float speedFactor = rng.Range(tuning.MinSpeedFactor, tuning.MaxSpeedFactor);
                float lateralOffset = rng.Range(-tuning.MaxOrganicLateralOffsetMeters, tuning.MaxOrganicLateralOffsetMeters);
                int colorIndex = rng.NextInt(0, Math.Max(1, tuning.ColorPaletteCount));

                results.Add(new TrafficSpawnCandidate(
                    chosen.Lane.LaneId,
                    chosen.Sample.DistanceAlongLaneMeters,
                    chosen.Sample.Position,
                    chosen.Sample.ForwardXZ,
                    speedLimitMps,
                    originKind,
                    colorIndex,
                    speedFactor,
                    lateralOffset));
            }
        }

        public bool ShouldClearForBusReposition(
            TrafficVehicleState state,
            TrafficPoint3 repositionPoint,
            float clearRadiusMeters = 15f)
        {
            if (state == null || state.Mode == TrafficAgentMode.Inactive)
            {
                return false;
            }

            return TrafficPoint3.DistanceXZ(state.Position, repositionPoint) <= clearRadiusMeters;
        }

        private bool TryResolveBusMainDirection(TrafficBusSnapshot bus, out TrafficPoint3 direction)
        {
            TrafficPoint3 busFwd = bus.ForwardXZ.NormalizedXZ();
            float bestDistSqr = 30f * 30f;
            bool found = false;
            TrafficPoint3 bestDir = busFwd;

            for (int i = 0; i < _mainRoadSlots.Count; i++)
            {
                SampleSlot slot = _mainRoadSlots[i];
                if (slot.Role != TrafficLaneRole.MainRoad)
                {
                    continue;
                }

                float dx = slot.Sample.Position.X - bus.Position.X;
                float dz = slot.Sample.Position.Z - bus.Position.Z;
                float distSqr = dx * dx + dz * dz;
                if (distSqr > bestDistSqr)
                {
                    continue;
                }

                if (TrafficPoint3.DotXZ(slot.Sample.ForwardXZ, busFwd) > 0.25f)
                {
                    bestDistSqr = distSqr;
                    bestDir = slot.Sample.ForwardXZ.NormalizedXZ();
                    found = true;
                }
            }

            if (found)
            {
                _lastBusMainDirection = bestDir;
                _hasLastBusMainDirection = true;
                direction = bestDir;
                return true;
            }

            if (_hasLastBusMainDirection)
            {
                direction = _lastBusMainDirection;
                return true;
            }

            direction = busFwd;
            return direction.LengthSquared > 1e-6f;
        }

        private int CountActiveOppositeMainVehicles(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            bool hasBusMainDir,
            TrafficPoint3 busMainDir)
        {
            if (!hasBusMainDir || activeVehicles == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                TrafficVehicleState v = activeVehicles[i];
                if (v == null || v.Mode == TrafficAgentMode.Inactive || string.IsNullOrEmpty(v.CurrentLaneId))
                {
                    continue;
                }

                if (_graph.GetLaneRole(v.CurrentLaneId) == TrafficLaneRole.MainRoad &&
                    TrafficPoint3.DotXZ(v.ForwardXZ, busMainDir) < -0.25f)
                {
                    count++;
                }
            }

            return count;
        }

        private bool TryPickMainRoadSlot(
            TrafficBusSnapshot bus,
            float minDist,
            float maxDist,
            float exclusionRadius,
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            List<TrafficSpawnCandidate> plannedSoFar,
            float minSpacingSqr,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            float preferOutOfViewRadius,
            bool hasBusMainDir,
            TrafficPoint3 busMainDir,
            int activeOppositeMainCount,
            int maxOppositeAllowed,
            float oppositeSpawnProbability,
            ITrafficRandom rng,
            out SampleSlot chosen,
            out bool pickedOpposite)
        {
            _sameOrNeutralPool.Clear();
            _oppositeDirectionPool.Clear();
            chosen = default;
            pickedOpposite = false;

            for (int i = 0; i < _mainRoadSlots.Count; i++)
            {
                SampleSlot slot = _mainRoadSlots[i];
                float d = TrafficPoint3.DistanceXZ(slot.Sample.Position, bus.Position);
                if (d < exclusionRadius || d < minDist || d > maxDist)
                {
                    continue;
                }

                if (!HasMinSpacing(slot.Sample.Position, activeVehicles, plannedSoFar, minSpacingSqr))
                {
                    continue;
                }

                bool isOppositeMain = hasBusMainDir &&
                                      slot.Role == TrafficLaneRole.MainRoad &&
                                      TrafficPoint3.DotXZ(slot.Sample.ForwardXZ, busMainDir) < -0.25f;

                if (isOppositeMain)
                {
                    _oppositeDirectionPool.Add(slot);
                }
                else
                {
                    _sameOrNeutralPool.Add(slot);
                }
            }

            bool useOpposite = false;
            if (_sameOrNeutralPool.Count == 0)
            {
                if (_oppositeDirectionPool.Count == 0)
                {
                    return false;
                }
                useOpposite = true;
            }
            else if (_oppositeDirectionPool.Count > 0 &&
                     activeOppositeMainCount < maxOppositeAllowed &&
                     rng.NextFloat() < oppositeSpawnProbability)
            {
                useOpposite = true;
            }

            List<SampleSlot> targetPool = useOpposite ? _oppositeDirectionPool : _sameOrNeutralPool;
            pickedOpposite = useOpposite;
            chosen = SelectPreferredCandidate(targetPool, bus, isVisibleToCamera, preferOutOfViewRadius, rng);
            return true;
        }

        private static SampleSlot SelectPreferredCandidate(
            List<SampleSlot> pool,
            TrafficBusSnapshot bus,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            float preferOutOfViewRadius,
            ITrafficRandom rng)
        {
            if (isVisibleToCamera != null)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    SampleSlot candidate = pool[rng.NextInt(0, pool.Count)];
                    float dist = TrafficPoint3.DistanceXZ(candidate.Sample.Position, bus.Position);
                    if (!isVisibleToCamera(candidate.Sample.Position) || dist >= preferOutOfViewRadius)
                    {
                        return candidate;
                    }
                }
            }

            return pool[rng.NextInt(0, pool.Count)];
        }

        private bool TryPickSlot(
            List<SampleSlot> sourceSlots,
            TrafficBusSnapshot bus,
            float minDist,
            float maxDist,
            float exclusionRadius,
            bool requireAheadOfBus,
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            List<TrafficSpawnCandidate> plannedSoFar,
            float minSpacingSqr,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            float preferOutOfViewRadius,
            ITrafficRandom rng,
            out SampleSlot chosen)
        {
            _candidatePool.Clear();
            chosen = default;

            for (int i = 0; i < sourceSlots.Count; i++)
            {
                SampleSlot slot = sourceSlots[i];
                float d = TrafficPoint3.DistanceXZ(slot.Sample.Position, bus.Position);
                if (d < exclusionRadius || d < minDist || d > maxDist)
                {
                    continue;
                }

                if (requireAheadOfBus)
                {
                    TrafficPoint3 toSlot = slot.Sample.Position - bus.Position;
                    if (TrafficPoint3.DotXZ(toSlot, bus.ForwardXZ) <= 0f)
                    {
                        continue;
                    }
                }

                if (!HasMinSpacing(slot.Sample.Position, activeVehicles, plannedSoFar, minSpacingSqr))
                {
                    continue;
                }

                _candidatePool.Add(slot);
            }

            if (_candidatePool.Count == 0)
            {
                return false;
            }

            // Preferir candidatos fuera de vista o más alejados del radio preferido
            if (isVisibleToCamera != null)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    SampleSlot candidate = _candidatePool[rng.NextInt(0, _candidatePool.Count)];
                    float dist = TrafficPoint3.DistanceXZ(candidate.Sample.Position, bus.Position);
                    if (!isVisibleToCamera(candidate.Sample.Position) || dist >= preferOutOfViewRadius)
                    {
                        chosen = candidate;
                        return true;
                    }
                }
            }

            chosen = _candidatePool[rng.NextInt(0, _candidatePool.Count)];
            return true;
        }

        private static bool HasMinSpacing(
            TrafficPoint3 pos,
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            List<TrafficSpawnCandidate> plannedSoFar,
            float minSpacingSqr)
        {
            if (activeVehicles != null)
            {
                for (int i = 0; i < activeVehicles.Count; i++)
                {
                    TrafficVehicleState v = activeVehicles[i];
                    if (v == null || v.Mode == TrafficAgentMode.Inactive)
                    {
                        continue;
                    }

                    float dx = pos.X - v.Position.X;
                    float dz = pos.Z - v.Position.Z;
                    if (dx * dx + dz * dz < minSpacingSqr)
                    {
                        return false;
                    }
                }
            }

            for (int i = 0; i < plannedSoFar.Count; i++)
            {
                TrafficPoint3 p = plannedSoFar[i].Position;
                float dx = pos.X - p.X;
                float dz = pos.Z - p.Z;
                if (dx * dx + dz * dz < minSpacingSqr)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
