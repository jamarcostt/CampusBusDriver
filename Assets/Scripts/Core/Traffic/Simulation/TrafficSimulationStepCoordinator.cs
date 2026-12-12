using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Evento de despawn emitido por el coordinador de simulación.
    /// </summary>
    public readonly struct TrafficDespawnEvent
    {
        public TrafficVehicleState Vehicle { get; }
        public TrafficDespawnReason Reason { get; }

        public TrafficDespawnEvent(TrafficVehicleState vehicle, TrafficDespawnReason reason)
        {
            Vehicle = vehicle;
            Reason = reason;
        }
    }

    /// <summary>
    /// Fachada pura de coordinación por paso de simulación: ocupación, despawn,
    /// evaluación táctica/avance de agentes y planificación de spawns.
    /// </summary>
    public sealed class TrafficSimulationStepCoordinator
    {
        public TrafficNetworkGraph Graph { get; }
        public TrafficSimulationTuning Tuning { get; private set; }
        public TrafficPathEvaluator PathEvaluator { get; }
        public TrafficRouteSelector RouteSelector { get; }
        public TrafficOccupancyIndex Occupancy { get; }
        public TrafficAgentBrain Brain { get; }
        public TrafficSpawnerPlanner Spawner { get; }
        private IReadOnlyList<TrafficVehicleState> _lastActiveVehicles;
        private readonly List<TrafficSpawnCandidate> _secondarySpawnScratch = new List<TrafficSpawnCandidate>(64);

        public TrafficSimulationStepCoordinator(TrafficNetworkGraph graph, TrafficSimulationTuning tuning = null)
        {
            Graph = graph ?? throw new ArgumentNullException(nameof(graph));
            Tuning = tuning ?? TrafficSimulationTuning.Default;

            PathEvaluator = new TrafficPathEvaluator(Graph);
            RouteSelector = new TrafficRouteSelector(Graph, PathEvaluator);
            Occupancy = new TrafficOccupancyIndex(Graph, PathEvaluator);
            Brain = new TrafficAgentBrain(Graph, PathEvaluator, RouteSelector);
            Spawner = new TrafficSpawnerPlanner(Graph, PathEvaluator);
        }

        public void UpdateTuning(TrafficSimulationTuning newTuning)
        {
            Tuning = newTuning ?? TrafficSimulationTuning.Default;
        }

        /// <summary>
        /// Ejecuta un paso de simulación con un único autobús de referencia.
        /// </summary>
        public void Step(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            TrafficBusSnapshot bus,
            IReadOnlyList<TrafficObstacleSnapshot> externalObstacles,
            ITrafficRandom rng,
            float deltaTime,
            int currentTick,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            List<TrafficDespawnEvent> despawnEvents,
            List<TrafficSpawnCandidate> spawnCandidates,
            int availablePoolSlots,
            bool isInitialPrepopulate = false,
            bool advancePositionsInCore = false)
        {
            Step(
                activeVehicles,
                bus,
                TrafficBusSnapshot.Invalid,
                externalObstacles,
                rng,
                deltaTime,
                currentTick,
                isVisibleToCamera,
                despawnEvents,
                spawnCandidates,
                availablePoolSlots,
                isInitialPrepopulate,
                advancePositionsInCore);
        }

        /// <summary>
        /// Ejecuta un paso de simulación admitiendo un segundo autobús de referencia opcional.
        /// Cada agente usa el autobús más cercano en el plano XZ para despawn y evaluación táctica,
        /// y los spawns se reparten entre ambos carriles cuando el segundo autobús es válido.
        /// </summary>
        public void Step(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            TrafficBusSnapshot bus,
            TrafficBusSnapshot secondaryBus,
            IReadOnlyList<TrafficObstacleSnapshot> externalObstacles,
            ITrafficRandom rng,
            float deltaTime,
            int currentTick,
            Func<TrafficPoint3, bool> isVisibleToCamera,
            List<TrafficDespawnEvent> despawnEvents,
            List<TrafficSpawnCandidate> spawnCandidates,
            int availablePoolSlots,
            bool isInitialPrepopulate = false,
            bool advancePositionsInCore = false)
        {
            if (despawnEvents != null) despawnEvents.Clear();
            if (spawnCandidates != null) spawnCandidates.Clear();
            _lastActiveVehicles = activeVehicles;

            Occupancy.Rebuild(
                activeVehicles,
                bus,
                secondaryBus,
                externalObstacles,
                Tuning.VehicleLengthMeters,
                Tuning.VehicleWidthMeters);

            int activeCount = 0;
            if (activeVehicles != null)
            {
                for (int i = 0; i < activeVehicles.Count; i++)
                {
                    TrafficVehicleState state = activeVehicles[i];
                    if (state == null || state.Mode == TrafficAgentMode.Inactive)
                    {
                        continue;
                    }

                    TrafficBusSnapshot nearestBus = ResolveNearestBus(state, bus, secondaryBus);
                    bool visible = isVisibleToCamera != null && isVisibleToCamera(state.Position);
                    TrafficDespawnReason despawnReason = Spawner.EvaluateDespawn(state, nearestBus, visible, Tuning);
                    if (despawnReason != TrafficDespawnReason.None)
                    {
                        if (despawnEvents != null)
                        {
                            despawnEvents.Add(new TrafficDespawnEvent(state, despawnReason));
                        }
                        continue;
                    }

                    activeCount++;
                    TrafficDriveCommand cmd = Brain.EvaluateTick(
                        state,
                        nearestBus,
                        Occupancy,
                        Tuning,
                        rng,
                        deltaTime,
                        currentTick,
                        evaluateTwoAxlePose: advancePositionsInCore);
                    if (advancePositionsInCore && state.Mode != TrafficAgentMode.DisabledByCollision)
                    {
                        state.PhysicalSpeedMps = cmd.TargetSpeedMps;
                        Brain.AdvanceVehicleAlongPath(state, cmd.TargetSpeedMps * deltaTime, Tuning, rng);
                    }
                }
            }

            if (spawnCandidates != null &&
                availablePoolSlots > 0 &&
                rng != null &&
                (isInitialPrepopulate || (currentTick % 6) == 0))
            {
                if (!secondaryBus.IsValid)
                {
                    Spawner.PlanSpawns(
                        bus,
                        activeVehicles,
                        activeCount,
                        availablePoolSlots,
                        isInitialPrepopulate,
                        isVisibleToCamera,
                        Tuning,
                        rng,
                        spawnCandidates);
                }
                else if (isInitialPrepopulate)
                {
                    int slotsP1 = (availablePoolSlots + 1) / 2;
                    Spawner.PlanSpawns(
                        bus,
                        activeVehicles,
                        activeCount,
                        slotsP1,
                        true,
                        isVisibleToCamera,
                        Tuning,
                        rng,
                        spawnCandidates);

                    int remaining = availablePoolSlots - spawnCandidates.Count;
                    if (remaining > 0)
                    {
                        _secondarySpawnScratch.Clear();
                        Spawner.PlanSpawns(
                            secondaryBus,
                            activeVehicles,
                            activeCount + spawnCandidates.Count,
                            remaining,
                            true,
                            isVisibleToCamera,
                            Tuning,
                            rng,
                            _secondarySpawnScratch);

                        for (int i = 0; i < _secondarySpawnScratch.Count; i++)
                        {
                            spawnCandidates.Add(_secondarySpawnScratch[i]);
                        }
                    }
                }
                else
                {
                    bool choosePrimary = ((currentTick / 6) % 2) == 0;
                    TrafficBusSnapshot spawnBus = choosePrimary ? bus : secondaryBus;
                    if (!spawnBus.IsValid)
                    {
                        spawnBus = choosePrimary ? secondaryBus : bus;
                    }

                    int allowedSlots = Math.Min(
                        availablePoolSlots,
                        Math.Max(0, Tuning.MaxActiveVehicles - activeCount - spawnCandidates.Count));

                    Spawner.PlanSpawns(
                        spawnBus,
                        activeVehicles,
                        activeCount + spawnCandidates.Count,
                        allowedSlots,
                        false,
                        isVisibleToCamera,
                        Tuning,
                        rng,
                        spawnCandidates);
                }
            }
        }

        private static TrafficBusSnapshot ResolveNearestBus(
            TrafficVehicleState state,
            TrafficBusSnapshot bus,
            TrafficBusSnapshot secondaryBus)
        {
            bool busValid = bus.IsValid;
            bool secondaryValid = secondaryBus.IsValid;

            if (busValid && secondaryValid)
            {
                float dxPrimary = state.Position.X - bus.Position.X;
                float dzPrimary = state.Position.Z - bus.Position.Z;
                float dxSecondary = state.Position.X - secondaryBus.Position.X;
                float dzSecondary = state.Position.Z - secondaryBus.Position.Z;
                float distPrimarySqr = dxPrimary * dxPrimary + dzPrimary * dzPrimary;
                float distSecondarySqr = dxSecondary * dxSecondary + dzSecondary * dzSecondary;
                return distSecondarySqr < distPrimarySqr ? secondaryBus : bus;
            }

            if (secondaryValid)
            {
                return secondaryBus;
            }

            return bus;
        }

        public int NotifyBusHorn(TrafficBusSnapshot bus, float rangeMeters, float urgeDurationSeconds)
        {
            return NotifyBusHorn(_lastActiveVehicles, bus, rangeMeters, urgeDurationSeconds);
        }

        public int NotifyBusHorn(
            IReadOnlyList<TrafficVehicleState> activeVehicles,
            TrafficBusSnapshot bus,
            float rangeMeters,
            float urgeDurationSeconds)
        {
            if (!bus.IsValid || activeVehicles == null || rangeMeters <= 0f || urgeDurationSeconds <= 0f)
            {
                return 0;
            }

            TrafficPoint3 busFwd = bus.ForwardXZ.NormalizedXZ();
            if (busFwd.LengthSquared <= 1e-6f)
            {
                return 0;
            }

            string busLaneId = null;
            float bestLaneSqrDist = 6.0f * 6.0f;
            IReadOnlyList<TrafficLaneDefinition> lanes = Graph.Lanes;
            if (lanes != null)
            {
                for (int i = 0; i < lanes.Count; i++)
                {
                    TrafficLaneDefinition lane = lanes[i];
                    if (!PathEvaluator.TryProjectPointToLane(lane, bus.Position, out float distAlong, out _, out float sqrDistXZ))
                    {
                        continue;
                    }

                    if (sqrDistXZ > bestLaneSqrDist)
                    {
                        continue;
                    }

                    TrafficLaneSample sample = PathEvaluator.SampleLaneAtDistance(lane, distAlong);
                    if (TrafficPoint3.DotXZ(busFwd, sample.ForwardXZ.NormalizedXZ()) < 0.45f)
                    {
                        continue;
                    }

                    bestLaneSqrDist = sqrDistXZ;
                    busLaneId = lane.LaneId;
                }
            }

            IReadOnlyList<TrafficLaneTransition> busOutgoing = !string.IsNullOrEmpty(busLaneId)
                ? Graph.GetOutgoingTransitions(busLaneId)
                : null;

            int notifiedCount = 0;
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                TrafficVehicleState state = activeVehicles[i];
                if (state == null || (state.Mode != TrafficAgentMode.Driving && state.Mode != TrafficAgentMode.Yielding))
                {
                    continue;
                }

                TrafficPoint3 delta = state.Position - bus.Position;
                float forwardDist = TrafficPoint3.DotXZ(delta, busFwd);
                if (forwardDist <= 0f || forwardDist > rangeMeters)
                {
                    continue;
                }

                TrafficPoint3 carFwd = state.ForwardXZ.NormalizedXZ();
                if (TrafficPoint3.DotXZ(busFwd, carFwd) < 0.45f)
                {
                    continue;
                }

                float lateralDist = delta.X * (-busFwd.Z) + delta.Z * busFwd.X;
                bool sameOrContinuation = IsOnBusLaneOrContinuation(state, busLaneId, busOutgoing);
                if (!sameOrContinuation && Math.Abs(lateralDist) > 2.8f)
                {
                    continue;
                }

                state.HornUrgeRemainingSeconds = Math.Max(state.HornUrgeRemainingSeconds, urgeDurationSeconds);
                notifiedCount++;
            }

            return notifiedCount;
        }

        private static bool IsOnBusLaneOrContinuation(
            TrafficVehicleState state,
            string busLaneId,
            IReadOnlyList<TrafficLaneTransition> busOutgoing)
        {
            if (string.IsNullOrEmpty(busLaneId))
            {
                return false;
            }

            if (string.Equals(state.CurrentLaneId, busLaneId, StringComparison.Ordinal))
            {
                return true;
            }

            if (state.ActiveTransition != null &&
                string.Equals(state.ActiveTransition.FromLaneId, busLaneId, StringComparison.Ordinal))
            {
                return true;
            }

            if (busOutgoing != null)
            {
                for (int i = 0; i < busOutgoing.Count; i++)
                {
                    TrafficLaneTransition transition = busOutgoing[i];
                    if (transition == null)
                    {
                        continue;
                    }

                    if (string.Equals(state.CurrentLaneId, transition.ToLaneId, StringComparison.Ordinal))
                    {
                        return true;
                    }

                    if (state.ActiveTransition != null &&
                        string.Equals(state.ActiveTransition.FromLaneId, transition.ToLaneId, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
