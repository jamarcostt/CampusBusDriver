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
            if (despawnEvents != null) despawnEvents.Clear();
            if (spawnCandidates != null) spawnCandidates.Clear();

            Occupancy.Rebuild(
                activeVehicles,
                bus,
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

                    bool visible = isVisibleToCamera != null && isVisibleToCamera(state.Position);
                    TrafficDespawnReason despawnReason = Spawner.EvaluateDespawn(state, bus, visible, Tuning);
                    if (despawnReason != TrafficDespawnReason.None)
                    {
                        if (despawnEvents != null)
                        {
                            despawnEvents.Add(new TrafficDespawnEvent(state, despawnReason));
                        }
                        continue;
                    }

                    activeCount++;
                    TrafficDriveCommand cmd = Brain.EvaluateTick(state, bus, Occupancy, Tuning, rng, deltaTime, currentTick);
                    if (advancePositionsInCore && state.Mode != TrafficAgentMode.DisabledByCollision)
                    {
                        state.PhysicalSpeedMps = cmd.TargetSpeedMps;
                        Brain.AdvanceVehicleAlongPath(state, cmd.TargetSpeedMps * deltaTime, Tuning, rng);
                    }
                }
            }

            if (spawnCandidates != null && availablePoolSlots > 0 && rng != null)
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
        }
    }
}
