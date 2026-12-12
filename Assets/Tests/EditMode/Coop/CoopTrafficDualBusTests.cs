using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Tests.EditMode.Traffic.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica la simulacion de trafico cooperativa con dos autobuses de referencia: registro de
    /// ambos buses en el indice de ocupacion, despawn relativo al bus mas cercano, reparto de spawns
    /// entre P1/P2, retrocompatibilidad de las firmas de un solo bus, frustum dual y claxon de P2.
    /// No carga escenas ni usa categorias lentas.
    /// </summary>
    [TestFixture]
    public sealed class CoopTrafficDualBusTests
    {
        private const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";

        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Object> _createdAssets = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = _createdAssets.Count - 1; i >= 0; i--)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();
        }

        private GameObject Track(GameObject go)
        {
            _createdObjects.Add(go);
            return go;
        }

        private static TrafficNetworkGraph BuildTwoLaneGraph(
            out TrafficLaneDefinition lanePrimary,
            out TrafficLaneDefinition laneSecondary)
        {
            lanePrimary = TrafficSimulationTestHelpers.CreateStraightLane(
                "Coop_L0",
                "Coop_T0",
                TrafficDirectionKind.Ida,
                laneIndex: 0,
                totalLanes: 1,
                startPos: new TrafficPoint3(0f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                lengthMeters: 2000f,
                sampleStepMeters: 10f,
                speedLimitKmh: 50f);

            laneSecondary = TrafficSimulationTestHelpers.CreateStraightLane(
                "Coop_L1",
                "Coop_T1",
                TrafficDirectionKind.Ida,
                laneIndex: 0,
                totalLanes: 1,
                startPos: new TrafficPoint3(2000f, 0f, 0f),
                forwardXZ: new TrafficPoint3(0f, 0f, 1f),
                lengthMeters: 2000f,
                sampleStepMeters: 10f,
                speedLimitKmh: 50f);

            return new TrafficNetworkGraph(
                new[] { lanePrimary, laneSecondary },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());
        }

        private static TrafficBusSnapshot BusAt(float x, float z) =>
            new TrafficBusSnapshot(true, new TrafficPoint3(x, 0f, z), new TrafficPoint3(0f, 0f, 1f), 0f);

        [Test]
        public void Step_DualBus_RegistersBothBusesInOccupancy()
        {
            TrafficNetworkGraph graph = BuildTwoLaneGraph(out TrafficLaneDefinition lanePrimary, out TrafficLaneDefinition laneSecondary);
            var tuning = new TrafficSimulationTuning(maxActiveVehicles: 10, targetActiveVehicles: 0, initialPrepopulateCount: 0);
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(1);

            TrafficBusSnapshot bus1 = BusAt(0f, 100f);
            TrafficBusSnapshot bus2 = BusAt(2000f, 100f);

            var despawns = new List<TrafficDespawnEvent>();
            var spawns = new List<TrafficSpawnCandidate>();
            var active = new List<TrafficVehicleState>();

            coordinator.Step(
                active,
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 1,
                isVisibleToCamera: _ => false,
                despawnEvents: despawns,
                spawnCandidates: spawns,
                availablePoolSlots: 0,
                isInitialPrepopulate: false,
                advancePositionsInCore: false);

            Assert.That(coordinator.Occupancy.GetLaneOccupancyCount(lanePrimary.LaneId), Is.GreaterThanOrEqualTo(1),
                "El bus primario debe registrarse en su carril.");
            Assert.That(coordinator.Occupancy.GetLaneOccupancyCount(laneSecondary.LaneId), Is.GreaterThanOrEqualTo(1),
                "El bus secundario debe registrarse en su carril.");

            TrafficVehicleState probe1 = TrafficSimulationTestHelpers.SpawnStateOnLane(
                101, coordinator.PathEvaluator, lanePrimary, 50f, initialSpeedMps: 5f);
            TrafficLeaderQueryResult leader1 = coordinator.Occupancy.FindLeaderAhead(
                probe1, 200f, coordinator.Tuning.VehicleLengthMeters, coordinator.Tuning);
            Assert.That(leader1.HasLeader, Is.True);
            Assert.That(leader1.IsBus, Is.True, "Delante del bus primario debe detectarse el autobus de P1.");

            TrafficVehicleState probe2 = TrafficSimulationTestHelpers.SpawnStateOnLane(
                102, coordinator.PathEvaluator, laneSecondary, 50f, initialSpeedMps: 5f);
            TrafficLeaderQueryResult leader2 = coordinator.Occupancy.FindLeaderAhead(
                probe2, 200f, coordinator.Tuning.VehicleLengthMeters, coordinator.Tuning);
            Assert.That(leader2.HasLeader, Is.True);
            Assert.That(leader2.IsBus, Is.True, "Delante del bus secundario debe detectarse el autobus de P2.");
        }

        [Test]
        public void Step_CarNearSecondaryBusFarFromPrimary_IsNotDespawnedByTooFarFromBus()
        {
            TrafficNetworkGraph graph = BuildTwoLaneGraph(out _, out TrafficLaneDefinition laneSecondary);
            var tuning = new TrafficSimulationTuning(
                maxActiveVehicles: 10,
                targetActiveVehicles: 0,
                initialPrepopulateCount: 0,
                maxDespawnDistanceMeters: 250f);
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(2);

            TrafficVehicleState car = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, coordinator.PathEvaluator, laneSecondary, 505f, initialSpeedMps: 8f);

            TrafficBusSnapshot bus1 = BusAt(0f, 0f);
            TrafficBusSnapshot bus2 = BusAt(2000f, 500f);

            var despawns = new List<TrafficDespawnEvent>();
            var spawns = new List<TrafficSpawnCandidate>();
            var active = new List<TrafficVehicleState> { car };

            coordinator.Step(
                active,
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 1,
                isVisibleToCamera: _ => false,
                despawnEvents: despawns,
                spawnCandidates: spawns,
                availablePoolSlots: 0,
                isInitialPrepopulate: false,
                advancePositionsInCore: false);

            Assert.That(car.Mode, Is.Not.EqualTo(TrafficAgentMode.Inactive),
                "Un coche a 5 m de P2 (y >500 m de P1) no debe despawnarse.");
            for (int i = 0; i < despawns.Count; i++)
            {
                Assert.That(ReferenceEquals(despawns[i].Vehicle, car), Is.False, "El coche no debe aparecer en despawnEvents.");
            }
        }

        [Test]
        public void Step_DualBus_SplitsInitialPrepopulateAndAlternatingTicks_WithoutExceedingCap()
        {
            TrafficNetworkGraph graph = BuildTwoLaneGraph(out TrafficLaneDefinition lanePrimary, out TrafficLaneDefinition laneSecondary);
            var tuning = new TrafficSimulationTuning(
                maxActiveVehicles: 10,
                targetActiveVehicles: 8,
                initialPrepopulateCount: 6,
                mainRoadMinSpawnDistanceMeters: 30f,
                mainRoadMaxSpawnDistanceMeters: 1000f,
                mainRoadExclusionRadiusMeters: 20f,
                initialPrepopulateMinDistanceMeters: 20f,
                minInterVehicleSpawnSpacingMeters: 20f,
                preferOutOfViewSpawnRadiusMeters: 10f,
                enableAfluenteSpawning: false,
                oppositeDirectionSpawnProbability: 0f,
                maxOppositeDirectionShare: 0f);
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(3);

            TrafficBusSnapshot bus1 = BusAt(0f, 100f);
            TrafficBusSnapshot bus2 = BusAt(2000f, 100f);

            // Pre-poblacion inicial: los slots se reparten entre P1 y P2.
            var prepopulateSpawns = new List<TrafficSpawnCandidate>();
            coordinator.Step(
                new List<TrafficVehicleState>(),
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 0,
                isVisibleToCamera: null,
                despawnEvents: new List<TrafficDespawnEvent>(),
                spawnCandidates: prepopulateSpawns,
                availablePoolSlots: 6,
                isInitialPrepopulate: true,
                advancePositionsInCore: false);

            int primaryCount = CountOnLane(prepopulateSpawns, lanePrimary.LaneId);
            int secondaryCount = CountOnLane(prepopulateSpawns, laneSecondary.LaneId);
            Assert.That(primaryCount, Is.GreaterThan(0), "La prepoblacion debe generar candidatos para P1.");
            Assert.That(secondaryCount, Is.GreaterThan(0), "La prepoblacion debe generar candidatos para P2.");
            Assert.That(prepopulateSpawns.Count, Is.LessThanOrEqualTo(tuning.MaxActiveVehicles));

            // Tick 6: (6/6) % 2 == 1 -> P2.
            var tick6Spawns = new List<TrafficSpawnCandidate>();
            coordinator.Step(
                new List<TrafficVehicleState>(),
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 6,
                isVisibleToCamera: null,
                despawnEvents: new List<TrafficDespawnEvent>(),
                spawnCandidates: tick6Spawns,
                availablePoolSlots: 10,
                isInitialPrepopulate: false,
                advancePositionsInCore: false);

            Assert.That(CountOnLane(tick6Spawns, laneSecondary.LaneId), Is.GreaterThan(0));
            Assert.That(CountOnLane(tick6Spawns, lanePrimary.LaneId), Is.EqualTo(0),
                "En un tick impar de bloque el reparto debe recaer en el bus secundario (P2).");

            // Tick 12: (12/6) % 2 == 0 -> P1.
            var tick12Spawns = new List<TrafficSpawnCandidate>();
            coordinator.Step(
                new List<TrafficVehicleState>(),
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 12,
                isVisibleToCamera: null,
                despawnEvents: new List<TrafficDespawnEvent>(),
                spawnCandidates: tick12Spawns,
                availablePoolSlots: 10,
                isInitialPrepopulate: false,
                advancePositionsInCore: false);

            Assert.That(CountOnLane(tick12Spawns, lanePrimary.LaneId), Is.GreaterThan(0));
            Assert.That(CountOnLane(tick12Spawns, laneSecondary.LaneId), Is.EqualTo(0),
                "En un tick par de bloque el reparto debe recaer en el bus primario (P1).");

            Assert.That(tick12Spawns.Count, Is.LessThanOrEqualTo(tuning.MaxActiveVehicles));
        }

        [Test]
        public void Step_DualBus_RespectsMaxActiveVehiclesCap()
        {
            TrafficNetworkGraph graph = BuildTwoLaneGraph(out _, out TrafficLaneDefinition laneSecondary);
            var tuning = new TrafficSimulationTuning(
                maxActiveVehicles: 10,
                targetActiveVehicles: 10,
                initialPrepopulateCount: 10,
                mainRoadMinSpawnDistanceMeters: 30f,
                mainRoadMaxSpawnDistanceMeters: 1000f,
                mainRoadExclusionRadiusMeters: 20f,
                initialPrepopulateMinDistanceMeters: 20f,
                minInterVehicleSpawnSpacingMeters: 20f,
                preferOutOfViewSpawnRadiusMeters: 10f,
                enableAfluenteSpawning: false,
                oppositeDirectionSpawnProbability: 0f,
                maxOppositeDirectionShare: 0f);
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(4);

            TrafficBusSnapshot bus1 = BusAt(0f, 100f);
            TrafficBusSnapshot bus2 = BusAt(2000f, 100f);

            // Los 9 vehiculos activos se colocan en el carril de P2 para no interferir con el reparto de P1.
            var active = new List<TrafficVehicleState>(9);
            for (int i = 0; i < 9; i++)
            {
                active.Add(TrafficSimulationTestHelpers.SpawnStateOnLane(
                    200 + i, coordinator.PathEvaluator, laneSecondary, 100f + (i * 25f), initialSpeedMps: 6f));
            }

            var spawns = new List<TrafficSpawnCandidate>();
            coordinator.Step(
                active,
                bus1,
                bus2,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 12,
                isVisibleToCamera: null,
                despawnEvents: new List<TrafficDespawnEvent>(),
                spawnCandidates: spawns,
                availablePoolSlots: 10,
                isInitialPrepopulate: false,
                advancePositionsInCore: false);

            Assert.That(spawns.Count, Is.LessThanOrEqualTo(1),
                "Con 9 vehiculos activos y limite 10 solo cabe un spawn.");
            Assert.That(active.Count + spawns.Count, Is.LessThanOrEqualTo(tuning.MaxActiveVehicles));
        }

        [Test]
        public void Step_LegacySingleBusSignature_StillWorksAndRespectsCap()
        {
            TrafficNetworkGraph graph = BuildTwoLaneGraph(out TrafficLaneDefinition lanePrimary, out _);
            var tuning = new TrafficSimulationTuning(
                maxActiveVehicles: 8,
                targetActiveVehicles: 6,
                initialPrepopulateCount: 4,
                mainRoadMinSpawnDistanceMeters: 30f,
                mainRoadMaxSpawnDistanceMeters: 500f,
                mainRoadExclusionRadiusMeters: 20f,
                initialPrepopulateMinDistanceMeters: 20f,
                minInterVehicleSpawnSpacingMeters: 20f,
                preferOutOfViewSpawnRadiusMeters: 10f,
                enableAfluenteSpawning: false);
            var coordinator = new TrafficSimulationStepCoordinator(graph, tuning);
            var rng = new SeededTrafficRandom(5);

            TrafficBusSnapshot bus = BusAt(0f, 100f);
            TrafficVehicleState car = TrafficSimulationTestHelpers.SpawnStateOnLane(
                1, coordinator.PathEvaluator, lanePrimary, 110f, initialSpeedMps: 8f);

            var despawns = new List<TrafficDespawnEvent>();
            var spawns = new List<TrafficSpawnCandidate>();
            var active = new List<TrafficVehicleState> { car };

            Assert.DoesNotThrow(() => coordinator.Step(
                active,
                bus,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 1,
                isVisibleToCamera: _ => false,
                despawnEvents: despawns,
                spawnCandidates: spawns,
                availablePoolSlots: 0,
                isInitialPrepopulate: false,
                advancePositionsInCore: false));

            Assert.That(despawns.Count, Is.EqualTo(0), "La firma antigua no debe despawnar un coche cerca del bus.");
            Assert.That(car.Mode, Is.Not.EqualTo(TrafficAgentMode.Inactive));

            var prepopulateSpawns = new List<TrafficSpawnCandidate>();
            Assert.DoesNotThrow(() => coordinator.Step(
                new List<TrafficVehicleState>(),
                bus,
                null,
                rng,
                deltaTime: 0.05f,
                currentTick: 0,
                isVisibleToCamera: null,
                despawnEvents: new List<TrafficDespawnEvent>(),
                spawnCandidates: prepopulateSpawns,
                availablePoolSlots: 4,
                isInitialPrepopulate: true,
                advancePositionsInCore: false));

            Assert.That(prepopulateSpawns.Count, Is.LessThanOrEqualTo(4));
            Assert.That(prepopulateSpawns.Count, Is.LessThanOrEqualTo(tuning.MaxActiveVehicles));
        }

        // ------------------------------------------------------------------
        // TrafficSimulationManager: frustum dual y claxon de P2
        // ------------------------------------------------------------------

        [Test]
        public void Manager_SecondaryFrustum_SeesPointInvisibleToPrimary()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Manager_L0", "Manager_T0", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 400f, 10f, 50f);
            TrafficNetworkAsset networkAsset = BuildNetworkAsset(
                new TrafficNetworkGraph(
                    new[] { lane },
                    Array.Empty<TrafficLaneTransition>(),
                    Array.Empty<TrafficValidationDiagnostic>()));

            GameObject anchorGo = Track(new GameObject("Manager_Anchor_Frustum"));
            GameObject bus1Go = Track(new GameObject("Manager_Bus1_Frustum"));
            GameObject bus2Go = Track(new GameObject("Manager_Bus2_Frustum"));
            GameObject poolGo = Track(new GameObject("Manager_Pool_Frustum"));
            GameObject managerGo = Track(new GameObject("Manager_Frustum"));
            GameObject mainCamGo = Track(new GameObject("Manager_MainCam_Frustum"));
            GameObject secondaryCamGo = Track(new GameObject("Manager_SecondaryCam_Frustum"));

            var anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
            anchor.SetNetworkAsset(networkAsset);
            BusController bus1 = bus1Go.AddComponent<BusController>();
            BusController bus2 = bus2Go.AddComponent<BusController>();

            UnityEngine.Camera mainCamera = mainCamGo.AddComponent<UnityEngine.Camera>();
            mainCamGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            UnityEngine.Camera secondaryCamera = secondaryCamGo.AddComponent<UnityEngine.Camera>();
            secondaryCamGo.transform.SetPositionAndRotation(new Vector3(500f, 0f, 0f), Quaternion.identity);

            var manager = managerGo.AddComponent<TrafficSimulationManager>();
            manager.ConfigureForTest(
                networkAnchor: anchor,
                busController: bus1,
                mainCamera: mainCamera,
                sedanPrefab: sedanPrefab,
                poolContainer: poolGo.transform,
                poolCapacity: 4,
                maxActiveVehicles: 4,
                targetActiveVehicles: 2,
                initialPrepopulateCount: 0,
                useFixedSeed: true,
                randomSeed: 2026);
            manager.InitializeSimulation();
            Assert.That(manager.IsInitialized, Is.True);

            manager.SetSecondaryParticipantForTest(bus2, secondaryCamera);

            MethodInfo updateFrustum = typeof(TrafficSimulationManager).GetMethod(
                "UpdateFrustumPlanes",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo isVisible = typeof(TrafficSimulationManager).GetMethod(
                "IsPointVisibleToCamera",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(updateFrustum, Is.Not.Null);
            Assert.That(isVisible, Is.Not.Null);

            updateFrustum.Invoke(manager, null);

            bool p2Only = (bool)isVisible.Invoke(manager, new object[] { new TrafficPoint3(500f, 0f, 10f) });
            bool p1Only = (bool)isVisible.Invoke(manager, new object[] { new TrafficPoint3(0f, 0f, 10f) });
            bool neither = (bool)isVisible.Invoke(manager, new object[] { new TrafficPoint3(0f, 0f, -1000f) });

            Assert.That(p2Only, Is.True, "Un punto visible solo en el frustum de P2 debe considerarse visible.");
            Assert.That(p1Only, Is.True, "Un punto visible en el frustum de P1 debe considerarse visible.");
            Assert.That(neither, Is.False, "Un punto fuera de ambos frustums debe considerarse invisible.");
        }

        [Test]
        public void Manager_Player2Horn_NotifiesCarsAheadOfP2_AndIgnoresBehindAndFarCars()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "Manager_Horn_L0", "Manager_Horn_T0", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 400f, 10f, 50f);
            TrafficNetworkAsset networkAsset = BuildNetworkAsset(
                new TrafficNetworkGraph(
                    new[] { lane },
                    Array.Empty<TrafficLaneTransition>(),
                    Array.Empty<TrafficValidationDiagnostic>()));

            GameObject anchorGo = Track(new GameObject("Manager_Horn_Anchor"));
            GameObject bus1Go = Track(new GameObject("Manager_Horn_Bus1"));
            GameObject bus2Go = Track(new GameObject("Manager_Horn_Bus2"));
            GameObject poolGo = Track(new GameObject("Manager_Horn_Pool"));
            GameObject managerGo = Track(new GameObject("Manager_Horn"));

            var anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
            anchor.SetNetworkAsset(networkAsset);
            BusController bus1 = bus1Go.AddComponent<BusController>();
            bus1Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            BusController bus2 = bus2Go.AddComponent<BusController>();
            bus2Go.transform.SetPositionAndRotation(new Vector3(0f, 0f, 100f), Quaternion.identity);

            var manager = managerGo.AddComponent<TrafficSimulationManager>();
            manager.ConfigureForTest(
                networkAnchor: anchor,
                busController: bus1,
                mainCamera: null,
                sedanPrefab: sedanPrefab,
                poolContainer: poolGo.transform,
                poolCapacity: 8,
                maxActiveVehicles: 4,
                targetActiveVehicles: 3,
                initialPrepopulateCount: 3,
                useFixedSeed: true,
                randomSeed: 2028);
            manager.InitializeSimulation();
            Assert.That(manager.ActiveAgents.Count, Is.EqualTo(3));

            manager.SetSecondaryParticipantForTest(bus2, null);

            // Un paso para que el coordinador registre la lista activa que consume NotifyBusHorn.
            manager.StepSimulationManual(0.05f);
            Assert.That(manager.ActiveAgents.Count, Is.GreaterThanOrEqualTo(3));

            TrafficVehicleAgent carAhead = manager.ActiveAgents[0];
            TrafficVehicleAgent carBehind = manager.ActiveAgents[1];
            TrafficVehicleAgent carFar = manager.ActiveAgents[2];

            carAhead.ActivateFromPool(1, MakeCandidate(lane, 110f));
            carBehind.ActivateFromPool(2, MakeCandidate(lane, 80f));
            carFar.ActivateFromPool(3, MakeCandidate(lane, 150f));

            MethodInfo player2Horn = typeof(TrafficSimulationManager).GetMethod(
                "HandlePlayerBusHornTriggered",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(player2Horn, Is.Not.Null);
            player2Horn.Invoke(manager, new object[] { CoopPlayerSlot.Player2, bus2 });

            Assert.That(carAhead.State.HornUrgeRemainingSeconds, Is.GreaterThan(0f),
                "El coche 10 m delante de P2 debe recibir la urgencia del claxon.");
            Assert.That(carBehind.State.HornUrgeRemainingSeconds, Is.EqualTo(0f),
                "Un coche detras de P2 no debe recibir la urgencia.");
            Assert.That(carFar.State.HornUrgeRemainingSeconds, Is.EqualTo(0f),
                "Un coche fuera del alcance del claxon no debe recibir la urgencia.");
        }

        private static TrafficSpawnCandidate MakeCandidate(TrafficLaneDefinition lane, float distance)
        {
            return new TrafficSpawnCandidate(
                lane.LaneId,
                distance,
                new TrafficPoint3(0f, 0f, distance),
                new TrafficPoint3(0f, 0f, 1f),
                10f,
                TrafficSpawnOriginKind.MainRoad,
                0,
                1f,
                0f);
        }

        private TrafficNetworkAsset BuildNetworkAsset(TrafficNetworkGraph graph)
        {
            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            asset.ApplyFromCoreGraph(graph);
            _createdAssets.Add(asset);
            return asset;
        }

        private static int CountOnLane(List<TrafficSpawnCandidate> candidates, string laneId)
        {
            int count = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (string.Equals(candidates[i].LaneId, laneId, StringComparison.Ordinal))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
