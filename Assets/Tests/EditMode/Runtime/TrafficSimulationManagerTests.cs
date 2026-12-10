using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class TrafficSimulationManagerTests
    {
        private const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";
        private const string AfluenteEntryLaneId = "Afluente_01_Entrada_1c_Manual_30kmh_L0";
        private const string AfluenteExitLaneId = "Afluente_02_Salida_1c_Manual_30kmh_L0";

        [Test]
        public void TrafficSimulationManager_Prepopulates_StepsWithoutNaN_ClearsNearPosition_AndRespectsAfluenteSpawningFlag()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficNetworkAsset networkAsset = BuildSyntheticNetworkAsset();
            GameObject anchorGo = new GameObject("TestNetworkAnchor");
            GameObject busGo = new GameObject("TestBus");
            GameObject poolGo = new GameObject("TestTrafficPool");
            GameObject managerGo = new GameObject("TestTrafficManager");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                TrafficNetworkGraph graph = anchor.GetOrBuildGraph();
                Assert.That(graph.GetLaneRole(AfluenteEntryLaneId), Is.EqualTo(TrafficLaneRole.AfluenteEntrySource));
                Assert.That(graph.GetLaneRole(AfluenteExitLaneId), Is.EqualTo(TrafficLaneRole.AfluenteExitSink));

                busGo.transform.position = Vector3.zero;
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                const int poolCapacity = 16;
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: poolCapacity,
                    maxActiveVehicles: 12,
                    targetActiveVehicles: 10,
                    initialPrepopulateCount: 6,
                    useFixedSeed: true,
                    randomSeed: 2026);

                manager.InitializeSimulation();

                Assert.That(manager.IsInitialized, Is.True);
                Assert.That(manager.ActiveVehicleCount, Is.GreaterThan(0), "Debe pre-poblar vehículos iniciales desde el pool.");
                Assert.That(manager.Pool.TotalInstantiations, Is.EqualTo(poolCapacity), "El pool debe pre-instanciar exactamente poolCapacity coches.");

                var initialProgress = new Dictionary<int, (string LaneId, float Distance)>();
                for (int i = 0; i < manager.ActiveAgents.Count; i++)
                {
                    TrafficVehicleAgent agent = manager.ActiveAgents[i];
                    initialProgress[agent.State.VehicleId] = (agent.State.CurrentLaneId, agent.State.DistanceAlongLaneMeters);
                }

                Assert.DoesNotThrow(() =>
                {
                    for (int step = 0; step < 30; step++)
                    {
                        manager.StepSimulationManual(0.05f);
                    }
                });

                Assert.That(manager.ActiveVehicleCount, Is.GreaterThan(0));
                bool anyMoved = false;
                for (int i = 0; i < manager.ActiveAgents.Count; i++)
                {
                    TrafficVehicleAgent agent = manager.ActiveAgents[i];
                    Vector3 pos = agent.transform.position;
                    Assert.That(float.IsNaN(pos.x) || float.IsNaN(pos.y) || float.IsNaN(pos.z), Is.False, "La posición del vehículo no debe contener NaN.");
                    Assert.That(float.IsNaN(agent.State.CurrentSpeedMps), Is.False, "La velocidad del vehículo no debe ser NaN.");

                    if (initialProgress.TryGetValue(agent.State.VehicleId, out var start) &&
                        (agent.State.DistanceAlongLaneMeters > start.Distance + 0.5f ||
                         !string.Equals(agent.State.CurrentLaneId, start.LaneId, StringComparison.Ordinal)) &&
                        agent.Rigidbody.linearVelocity.magnitude > 0.1f)
                    {
                        anyMoved = true;
                    }
                }
                Assert.That(anyMoved, Is.True, "Al menos un vehículo debe avanzar por la red tras 30 pasos de simulación.");

                TrafficVehicleAgent targetAgent = manager.ActiveAgents[0];
                Vector3 clearCenter = targetAgent.transform.position;
                int countBeforeClear = manager.ActiveVehicleCount;
                int cleared = manager.ClearVehiclesNearPosition(clearCenter, 5f);
                Assert.That(cleared, Is.GreaterThanOrEqualTo(1));
                Assert.That(manager.ActiveVehicleCount, Is.EqualTo(countBeforeClear - cleared));
                Assert.That(manager.Pool.TotalInstantiations, Is.EqualTo(poolCapacity));

                // Verificar enableAfluenteSpawning == false
                SerializedObject so = new SerializedObject(manager);
                so.FindProperty("_enableAfluenteSpawning").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();

                manager.InitializeSimulation();
                for (int step = 0; step < 30; step++)
                {
                    manager.StepSimulationManual(0.05f);
                }

                for (int i = 0; i < manager.ActiveAgents.Count; i++)
                {
                    Assert.That(
                        manager.ActiveAgents[i].State.CurrentLaneId,
                        Is.Not.EqualTo(AfluenteEntryLaneId),
                        "Con enableAfluenteSpawning == false no debe spawnear ningún vehículo en AfluenteEntrySource.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        [Test]
        public void TrafficSimulationManager_BrakesForCrossingPedestrianInCrosswalkZone_AndResumesWhenPedestrianReachesCurb()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficNetworkAsset networkAsset = BuildSingleStraightLaneNetworkAsset();
            GameObject anchorGo = new GameObject("TestNetworkAnchor");
            GameObject busGo = new GameObject("TestBus");
            GameObject poolGo = new GameObject("TestTrafficPool");
            GameObject managerGo = new GameObject("TestTrafficManager");
            GameObject crosswalkGo = new GameObject("TestCrosswalkZone");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                busGo.transform.position = new Vector3(3f, 0f, -40f);
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: 8,
                    maxActiveVehicles: 4,
                    targetActiveVehicles: 1,
                    initialPrepopulateCount: 1,
                    useFixedSeed: true,
                    randomSeed: 2026);

                manager.InitializeSimulation();
                Assert.That(manager.ActiveAgents.Count, Is.EqualTo(1));
                TrafficVehicleAgent agent = manager.ActiveAgents[0];

                // Acelerar brevemente antes de activar el paso de cebra por delante del coche.
                for (int step = 0; step < 15; step++)
                {
                    manager.StepSimulationManual(0.05f);
                }

                Assert.That(agent.State.CurrentSpeedMps, Is.GreaterThan(1.5f), "El vehículo debe haber ganado velocidad antes de llegar al paso de cebra.");

                Vector3 crosswalkCenter = agent.transform.position + agent.transform.forward * 24f;
                crosswalkGo.transform.position = crosswalkCenter;
                crosswalkGo.transform.rotation = agent.transform.rotation;

                CrosswalkZone crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
                crosswalk.Configure(
                    startCurbPoint: new Vector3(-3f, 0f, 0f),
                    endCurbPoint: new Vector3(3f, 0f, 0f),
                    useLocalOffsets: true,
                    pedestrianCount: 1,
                    startAtOppositeCurb: false);
                crosswalk.ConfigureWaves(
                    useWaves: true,
                    minWaveSize: 1,
                    maxWaveSize: 3,
                    useFixedSeed: true,
                    seed: 2028);
                crosswalk.SpawnPedestrians();
                crosswalk.TriggerWaveNowForTest(1, forceStartAtOppositeCurb: false);
                Assert.That(crosswalk.ActivePedestrianCount, Is.EqualTo(1));

                CrossingPedestrianController pedestrian = crosswalk.SpawnedPedestrians[0];
                Assert.That(pedestrian.gameObject.activeSelf, Is.True);
                manager.RegisterCrosswalkZonesForTest(new[] { crosswalk });

                // Avanzar la oleada hasta que el peatón entre en fase Crossing en mitad del carril.
                for (int i = 0; i < 60 && pedestrian.CurrentPhase != PedestrianCrossingPhase.Crossing; i++)
                {
                    crosswalk.AdvanceWaveStep(0.1f);
                }
                Assert.That(pedestrian.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

                for (int i = 0; i < 40 && pedestrian.Model.Progress01 < 0.45; i++)
                {
                    crosswalk.AdvanceWaveStep(0.05f);
                }
                Assert.That(pedestrian.Model.Progress01, Is.InRange(0.30, 0.70));

                // Simular el acercamiento del vehículo mientras el peatón permanece cruzando.
                for (int step = 0; step < 120; step++)
                {
                    manager.StepSimulationManual(0.05f);
                }

                Assert.That(agent.State.CurrentSpeedMps, Is.LessThanOrEqualTo(0.15f), "El vehículo debe frenar hasta detenerse ante el peatón cruzando.");
                Assert.That(string.IsNullOrEmpty(agent.State.LaneChangeTargetLaneId), Is.True, "El vehículo no debe cambiar de carril para esquivar al peatón.");

                Vector3 carPos = agent.transform.position;
                Vector3 pedPos = pedestrian.transform.position;
                float distXZ = Vector2.Distance(new Vector2(carPos.x, carPos.z), new Vector2(pedPos.x, pedPos.z));
                Assert.That(distXZ, Is.GreaterThanOrEqualTo(2.0f), $"El vehículo no debe atropellar al peatón (distancia XZ: {distXZ:F2}m).");

                // Avanzar la oleada hasta que el peatón alcance Completed y se desactive.
                for (int i = 0; i < 120 && pedestrian.gameObject.activeSelf; i++)
                {
                    crosswalk.AdvanceWaveStep(0.1f);
                }
                Assert.That(pedestrian.IsCompleted, Is.True);
                Assert.That(pedestrian.gameObject.activeSelf, Is.False);
                Assert.That(crosswalk.IsWaveActive, Is.False);

                // Al despejarse el paso de cebra, el vehículo debe volver a acelerar.
                for (int step = 0; step < 40; step++)
                {
                    manager.StepSimulationManual(0.05f);
                }

                Assert.That(agent.State.CurrentSpeedMps, Is.GreaterThan(1.0f), "El vehículo debe reanudar la marcha cuando el peatón llega al bordillo y se desactiva.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(crosswalkGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        [Test]
        public void TrafficSimulationManager_ClearsActiveAndDisabledVehicles_WhenShiftSessionRepositionsBus()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficNetworkAsset networkAsset = BuildSyntheticNetworkAsset();
            GameObject anchorGo = new GameObject("TestNetworkAnchor");
            GameObject busGo = new GameObject("TestBus");
            GameObject poolGo = new GameObject("TestTrafficPool");
            GameObject managerGo = new GameObject("TestTrafficManager");
            GameObject sessionGo = new GameObject("TestShiftSession");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                Vector3 repositionSpot = new Vector3(3f, 0f, 50f);
                busGo.transform.position = repositionSpot;
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
                session.Initialize(seed: 42, dailyEventId: "NONE");

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                const int poolCapacity = 16;
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: poolCapacity,
                    maxActiveVehicles: 12,
                    targetActiveVehicles: 10,
                    initialPrepopulateCount: 6,
                    useFixedSeed: true,
                    randomSeed: 2026);
                manager.SetSessionControllerForTest(session);
                manager.InitializeSimulation();

                Assert.That(manager.ActiveVehicleCount, Is.GreaterThanOrEqualTo(2));

                TrafficVehicleAgent activeNearby = manager.ActiveAgents[0];
                TrafficVehicleAgent disabledNearby = manager.ActiveAgents[1];
                activeNearby.transform.position = repositionSpot + new Vector3(0f, 0f, 6f);
                disabledNearby.transform.position = repositionSpot + new Vector3(0f, 0f, 10f);
                disabledNearby.TriggerDisabledByCollision(5f);
                Assert.That(disabledNearby.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));

                int countBefore = manager.ActiveVehicleCount;
                session.RepositionBusToLastStop();

                Assert.That(activeNearby.State.Mode, Is.EqualTo(TrafficAgentMode.Inactive), "El coche circulando cercano debe volver al pool.");
                Assert.That(disabledNearby.State.Mode, Is.EqualTo(TrafficAgentMode.Inactive), "El coche DisabledByCollision cercano debe volver al pool.");
                Assert.That(manager.ActiveVehicleCount, Is.LessThanOrEqualTo(countBefore - 2));
                Assert.That(manager.Pool.TotalInstantiations, Is.EqualTo(poolCapacity));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sessionGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        [Test]
        public void TrafficSimulationManager_AppliesDailyEventDensityMultiplier_WithoutPoolAllocations()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficNetworkAsset networkAsset = BuildSyntheticNetworkAsset();
            GameObject anchorGo = new GameObject("TestNetworkAnchor");
            GameObject busGo = new GameObject("TestBus");
            GameObject poolGo = new GameObject("TestTrafficPool");
            GameObject managerGo = new GameObject("TestTrafficManager");
            GameObject sessionGo = new GameObject("TestShiftSession");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                busGo.transform.position = Vector3.zero;
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
                session.Initialize(seed: 42, dailyEventId: "RAINY_DAY");

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                const int poolCapacity = 32;
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: poolCapacity,
                    maxActiveVehicles: 17,
                    targetActiveVehicles: 13,
                    initialPrepopulateCount: 9,
                    useFixedSeed: true,
                    randomSeed: 2026);
                manager.SetSessionControllerForTest(session);
                manager.InitializeSimulation();

                Assert.That(TrafficSimulationTuning.Default.TargetActiveVehicles, Is.EqualTo(13));
                Assert.That(TrafficSimulationTuning.Default.MaxActiveVehicles, Is.EqualTo(17));
                Assert.That(TrafficSimulationTuning.Default.InitialPrepopulateCount, Is.EqualTo(9));
                Assert.That(TrafficSimulationTuning.Default.MinInterVehicleSpawnSpacingMeters, Is.EqualTo(28f).Within(1e-4f));

                Assert.That(manager.Coordinator.Tuning.TargetActiveVehicles, Is.EqualTo(18), "RAINY_DAY (1.30x * 1.05x diurno) debe escalar 13 -> 18.");
                Assert.That(manager.Coordinator.Tuning.EventSpeedScale, Is.EqualTo(0.85f).Within(0.001f), "RAINY_DAY (-15 km/h) debe ajustar EventSpeedScale a 0.85.");
                Assert.That(manager.Pool.TotalInstantiations, Is.EqualTo(poolCapacity));

                session.Initialize(seed: 42, dailyEventId: "FREE_TRANSIT");

                Assert.That(manager.Coordinator.Tuning.TargetActiveVehicles, Is.EqualTo(12), "FREE_TRANSIT (0.85x * 1.05x diurno) debe escalar 13 -> 12.");
                Assert.That(manager.Coordinator.Tuning.EventSpeedScale, Is.EqualTo(1.0f).Within(0.001f), "FREE_TRANSIT (0 km/h) debe restaurar EventSpeedScale a 1.0.");
                Assert.That(manager.Pool.TotalInstantiations, Is.EqualTo(poolCapacity));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sessionGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        private static TrafficNetworkAsset BuildSingleStraightLaneNetworkAsset()
        {
            var idaSpec = new TrafficTrajectorySpec("Ida_01_Campus_1c_Sep_50kmh", TrafficDirectionKind.Ida, 1, "Campus", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 30; i++)
            {
                float z = i * 10f;
                samples.Add(new TrafficLaneSample(i, new TrafficPoint3(3f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
            }

            var lane = new TrafficLaneDefinition("Ida_01_Campus_1c_Sep_50kmh_L0", idaSpec.RawName, idaSpec, 0, 1, false, samples);
            var graph = new TrafficNetworkGraph(
                new[] { lane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            asset.ApplyFromCoreGraph(graph);
            return asset;
        }

        private static TrafficNetworkAsset BuildSyntheticNetworkAsset()
        {
            var idaSpec = new TrafficTrajectorySpec("Ida_01_Campus_1c_Sep_50kmh", TrafficDirectionKind.Ida, 1, "Campus", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var rotondaSpec = new TrafficTrajectorySpec("Rotonda_02_Campus_1c_Manual_40kmh", TrafficDirectionKind.Rotonda, 2, "Campus", 1, TrafficRoadLayoutKind.Manual, 40f, true);
            var vueltaSpec = new TrafficTrajectorySpec("Vuelta_03_Campus_1c_Sep_50kmh", TrafficDirectionKind.Vuelta, 3, "Campus", 1, TrafficRoadLayoutKind.Sep, 50f, true);
            var afluenteInSpec = new TrafficTrajectorySpec("Afluente_01_Entrada_1c_Manual_30kmh", TrafficDirectionKind.Afluente, 1, "Entrada", 1, TrafficRoadLayoutKind.Manual, 30f, true);
            var afluenteOutSpec = new TrafficTrajectorySpec("Afluente_02_Salida_1c_Manual_30kmh", TrafficDirectionKind.Afluente, 2, "Salida", 1, TrafficRoadLayoutKind.Manual, 30f, true);

            var idaSamples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 22; i++)
            {
                float z = i * 10f;
                idaSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(3f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
            }

            var vueltaSamples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 22; i++)
            {
                float z = 220f - i * 10f;
                vueltaSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(-3f, 0f, z), new TrafficPoint3(0f, 0f, -1f), 3.5f, 50f, i * 10f));
            }

            var rotondaSamples = new List<TrafficLaneSample>();
            const float radius = 15f;
            const int ringCount = 16;
            float ringStepLen = 2f * Mathf.PI * radius / ringCount;
            for (int i = 0; i < ringCount; i++)
            {
                float angle = (i / (float)ringCount) * Mathf.PI * 2f;
                float x = Mathf.Sin(angle) * radius;
                float z = 235f + Mathf.Cos(angle) * radius;
                var fwd = new TrafficPoint3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)).NormalizedXZ();
                rotondaSamples.Add(new TrafficLaneSample(i, new TrafficPoint3(x, 0f, z), fwd, 4.0f, 40f, i * ringStepLen));
            }

            var afluenteInSamples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(35f, 0f, 80f), new TrafficPoint3(-1f, 0f, 0f), 4.0f, 30f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(20f, 0f, 80f), new TrafficPoint3(-1f, 0f, 0f), 4.0f, 30f, 15f),
                new TrafficLaneSample(2, new TrafficPoint3(8f, 0f, 80f), new TrafficPoint3(-1f, 0f, 0f), 4.0f, 30f, 27f)
            };

            var afluenteOutSamples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(8f, 0f, 120f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(20f, 0f, 120f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 12f),
                new TrafficLaneSample(2, new TrafficPoint3(35f, 0f, 120f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 27f)
            };

            var idaLane = new TrafficLaneDefinition("Ida_01_Campus_1c_Sep_50kmh_L0", idaSpec.RawName, idaSpec, 0, 1, false, idaSamples);
            var rotondaLane = new TrafficLaneDefinition("Rotonda_02_Campus_1c_Manual_40kmh_L0", rotondaSpec.RawName, rotondaSpec, 0, 1, true, rotondaSamples);
            var vueltaLane = new TrafficLaneDefinition("Vuelta_03_Campus_1c_Sep_50kmh_L0", vueltaSpec.RawName, vueltaSpec, 0, 1, false, vueltaSamples);
            var afluenteInLane = new TrafficLaneDefinition(AfluenteEntryLaneId, afluenteInSpec.RawName, afluenteInSpec, 0, 1, false, afluenteInSamples);
            var afluenteOutLane = new TrafficLaneDefinition(AfluenteExitLaneId, afluenteOutSpec.RawName, afluenteOutSpec, 0, 1, false, afluenteOutSamples);

            var transitions = new[]
            {
                new TrafficLaneTransition(idaLane.LaneId, idaSamples.Count - 1, rotondaLane.LaneId, 0, TrafficTransitionKind.RoundaboutEntry, 5f, 0.9f),
                new TrafficLaneTransition(rotondaLane.LaneId, ringCount / 2, vueltaLane.LaneId, 0, TrafficTransitionKind.RoundaboutExit, 5f, 0.9f),
                new TrafficLaneTransition(vueltaLane.LaneId, vueltaSamples.Count - 1, idaLane.LaneId, 0, TrafficTransitionKind.Merge, 6f, 0.9f),
                new TrafficLaneTransition(afluenteInLane.LaneId, 2, idaLane.LaneId, 8, TrafficTransitionKind.BranchEntry, 5f, 0.7f),
                new TrafficLaneTransition(idaLane.LaneId, 12, afluenteOutLane.LaneId, 0, TrafficTransitionKind.BranchExit, 5f, 0.7f)
            };

            var graph = new TrafficNetworkGraph(
                new[] { idaLane, rotondaLane, vueltaLane, afluenteInLane, afluenteOutLane },
                transitions,
                Array.Empty<TrafficValidationDiagnostic>());

            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            asset.ApplyFromCoreGraph(graph);
            return asset;
        }

        [Test]
        public void TrafficSimulationManager_TwoLaneAvenueCrosswalk_BlocksOnlyInterceptedLane_AndLetsClearLanePass()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            var spec = new TrafficTrajectorySpec("Ida_01_Av_2c_Sep_50kmh", TrafficDirectionKind.Ida, 1, "Av", 2, TrafficRoadLayoutKind.Sep, 50f, true);
            var l0Samples = new List<TrafficLaneSample>();
            var l1Samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 20; i++)
            {
                float z = i * 10f;
                l0Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
                l1Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(3.5f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
            }

            var l0 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L0", spec.RawName, spec, 0, 2, false, l0Samples);
            var l1 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L1", spec.RawName, spec, 1, 2, false, l1Samples);
            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            TrafficNetworkAsset networkAsset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            networkAsset.ApplyFromCoreGraph(graph);

            GameObject anchorGo = new GameObject("TestNetworkAnchor_2c");
            GameObject busGo = new GameObject("TestBus_2c");
            GameObject poolGo = new GameObject("TestTrafficPool_2c");
            GameObject managerGo = new GameObject("TestTrafficManager_2c");
            GameObject crosswalkGo = new GameObject("TestCrosswalkZone_2c");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                busGo.transform.position = new Vector3(1.75f, 0f, -30f);
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: 8,
                    maxActiveVehicles: 4,
                    targetActiveVehicles: 2,
                    initialPrepopulateCount: 2,
                    useFixedSeed: true,
                    randomSeed: 2027);

                manager.InitializeSimulation();
                Assert.That(manager.ActiveAgents.Count, Is.EqualTo(2));

                TrafficVehicleAgent carL0 = manager.ActiveAgents[0];
                TrafficVehicleAgent carL1 = manager.ActiveAgents[1];

                // Paso de cebra cruzando L0 (x = 0) y L1 (x = 3.5) en z = 65 m.
                crosswalkGo.transform.position = new Vector3(1.75f, 0f, 65f);
                crosswalkGo.transform.rotation = Quaternion.identity;
                CrosswalkZone crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
                crosswalk.Configure(
                    startCurbPoint: new Vector3(-3.75f, 0f, 0f),
                    endCurbPoint: new Vector3(3.75f, 0f, 0f),
                    useLocalOffsets: true,
                    pedestrianCount: 1,
                    startAtOppositeCurb: false);
                crosswalk.ConfigureWaves(
                    useWaves: true,
                    minWaveSize: 1,
                    maxWaveSize: 3,
                    useFixedSeed: true,
                    seed: 2028);
                crosswalk.SpawnPedestrians();
                manager.RegisterCrosswalkZonesForTest(new[] { crosswalk });

                // 1) Oleada en descanso (0 peatones activos): L0 y L1 atraviesan el paso sin frenar.
                Assert.That(crosswalk.ActivePedestrianCount, Is.EqualTo(0));
                carL0.ActivateFromPool(1, new TrafficSpawnCandidate(
                    l0.LaneId, 45f, new TrafficPoint3(0f, 0f, 45f), new TrafficPoint3(0f, 0f, 1f),
                    12f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));
                carL1.ActivateFromPool(2, new TrafficSpawnCandidate(
                    l1.LaneId, 45f, new TrafficPoint3(3.5f, 0f, 45f), new TrafficPoint3(0f, 0f, 1f),
                    12f, TrafficSpawnOriginKind.MainRoad, 1, 1f, 0f));

                for (int step = 0; step < 30; step++)
                {
                    manager.StepSimulationManual(0.05f);
                    Assert.That(carL0.State.CachedCommand.BrakeLightsOn, Is.False, "Con 0 peatones activos, L0 no debe frenar.");
                    Assert.That(carL1.State.CachedCommand.BrakeLightsOn, Is.False, "Con 0 peatones activos, L1 no debe frenar.");
                }
                Assert.That(carL0.State.DistanceAlongLaneMeters, Is.GreaterThan(60f));
                Assert.That(carL1.State.DistanceAlongLaneMeters, Is.GreaterThan(60f));

                // 2) Peatón entrando por L0 hacia +X (fuera del alcance +2.8 m de L1): L0 frena, L1 circula libre.
                crosswalk.TriggerWaveNowForTest(1, forceStartAtOppositeCurb: false);
                CrossingPedestrianController pedestrian = crosswalk.SpawnedPedestrians[0];
                for (int i = 0; i < 100 && pedestrian.CurrentPhase != PedestrianCrossingPhase.Crossing; i++)
                {
                    crosswalk.AdvanceWaveStep(0.05f);
                }
                Assert.That(pedestrian.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
                Assert.That(pedestrian.transform.position.x, Is.InRange(-2.05f, -1.85f));

                carL0.ActivateFromPool(1, new TrafficSpawnCandidate(
                    l0.LaneId, 35f, new TrafficPoint3(0f, 0f, 35f), new TrafficPoint3(0f, 0f, 1f),
                    12f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));
                carL1.ActivateFromPool(2, new TrafficSpawnCandidate(
                    l1.LaneId, 35f, new TrafficPoint3(3.5f, 0f, 35f), new TrafficPoint3(0f, 0f, 1f),
                    12f, TrafficSpawnOriginKind.MainRoad, 1, 1f, 0f));

                bool l0Braked = false;
                bool l1Braked = false;
                for (int step = 0; step < 15; step++)
                {
                    manager.StepSimulationManual(0.05f);
                    if (carL0.State.CachedCommand.BrakeLightsOn || carL0.State.CurrentSpeedMps < 11.5f)
                    {
                        l0Braked = true;
                    }
                    if (carL1.State.CachedCommand.BrakeLightsOn || carL1.State.CurrentSpeedMps < 11.0f)
                    {
                        l1Braked = true;
                    }
                }

                Assert.That(l0Braked, Is.True, "El coche en L0 debe frenar cuando el peatón entra/cruza L0.");
                Assert.That(l1Braked, Is.False, "El coche en L1 (x = 3.5 m) debe seguir circulando libre mientras el peatón está en L0.");

                // 3) Cuando el peatón ya ha cruzado L0 y camina sobre L1: L1 frena y L0 queda libre para reanudar.
                for (int i = 0; i < 120 && (pedestrian.CurrentPhase != PedestrianCrossingPhase.Crossing || pedestrian.transform.position.x < 3.0f); i++)
                {
                    crosswalk.AdvanceWaveStep(0.05f);
                }
                Assert.That(pedestrian.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
                Assert.That(pedestrian.transform.position.x, Is.InRange(3.0f, 4.2f));

                carL0.ActivateFromPool(1, new TrafficSpawnCandidate(
                    l0.LaneId, 40f, new TrafficPoint3(0f, 0f, 40f), new TrafficPoint3(0f, 0f, 1f),
                    0f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));
                carL1.ActivateFromPool(2, new TrafficSpawnCandidate(
                    l1.LaneId, 35f, new TrafficPoint3(3.5f, 0f, 35f), new TrafficPoint3(0f, 0f, 1f),
                    12f, TrafficSpawnOriginKind.MainRoad, 1, 1f, 0f));

                bool l1BrakedOnSecondPhase = false;
                for (int step = 0; step < 20; step++)
                {
                    manager.StepSimulationManual(0.05f);
                    if (carL1.State.CachedCommand.BrakeLightsOn || carL1.State.CurrentSpeedMps < 11.5f)
                    {
                        l1BrakedOnSecondPhase = true;
                    }
                }

                Assert.That(l1BrakedOnSecondPhase, Is.True, "El coche en L1 debe frenar cuando el peatón camina sobre L1.");
                Assert.That(carL0.State.CachedCommand.BrakeLightsOn, Is.False, "L0 debe quedar libre cuando el peatón ya cruzó hacia L1.");
                Assert.That(carL0.State.CurrentSpeedMps, Is.GreaterThan(1.0f), "El coche en L0 debe reanudar la marcha cuando L0 queda despejado.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(crosswalkGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        [Test]
        public void HandleBusHornAt_DynamicRange_ReachesFarTargetAt80KmhOnly()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            var spec = new TrafficTrajectorySpec("Ida_01_Av_2c_Sep_50kmh", TrafficDirectionKind.Ida, 1, "Av", 2, TrafficRoadLayoutKind.Sep, 50f, true);
            var l0Samples = new List<TrafficLaneSample>();
            var l1Samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 20; i++)
            {
                float z = i * 10f;
                l0Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
                l1Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(3.5f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
            }

            var l0 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L0", spec.RawName, spec, 0, 2, false, l0Samples);
            var l1 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L1", spec.RawName, spec, 1, 2, false, l1Samples);
            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            TrafficNetworkAsset networkAsset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            networkAsset.ApplyFromCoreGraph(graph);

            GameObject anchorGo = new GameObject("TestNetworkAnchor_HornRange");
            GameObject busGo = new GameObject("TestBus_HornRange");
            GameObject poolGo = new GameObject("TestTrafficPool_HornRange");
            GameObject managerGo = new GameObject("TestTrafficManager_HornRange");
            GameObject crosswalkGo = new GameObject("TestCrosswalkZone_HornRange");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                busGo.transform.position = new Vector3(0f, 0f, 0f);
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: 4,
                    maxActiveVehicles: 2,
                    targetActiveVehicles: 1,
                    initialPrepopulateCount: 1,
                    useFixedSeed: true,
                    randomSeed: 2030);

                manager.InitializeSimulation();
                TrafficVehicleAgent farCar = manager.ActiveAgents[0];
                farCar.ActivateFromPool(1, new TrafficSpawnCandidate(
                    l0.LaneId, 55f, new TrafficPoint3(0f, 0f, 55f), new TrafficPoint3(0f, 0f, 1f),
                    10f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                crosswalkGo.transform.position = new Vector3(0f, 0f, 55f);
                crosswalkGo.transform.rotation = Quaternion.identity;
                CrosswalkZone crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
                crosswalk.Configure(
                    startCurbPoint: new Vector3(-2.5f, 0f, 0f),
                    endCurbPoint: new Vector3(2.5f, 0f, 0f),
                    useLocalOffsets: true,
                    pedestrianCount: 1,
                    startAtOppositeCurb: false);
                crosswalk.ConfigureWaves(false);
                crosswalk.SpawnPedestrians();
                manager.RegisterCrosswalkZonesForTest(new[] { crosswalk });

                CrossingPedestrianController farPed = crosswalk.SpawnedPedestrians[0];
                farPed.Configure(null, new Vector3(-2.5f, 0f, 55f), new Vector3(2.5f, 0f, 55f));
                for (int i = 0; i < 200 && farPed.CurrentPhase != PedestrianCrossingPhase.Crossing; i++)
                {
                    farPed.AdvanceStep(0.05f);
                }
                Assert.That(farPed.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

                // A 0 km/h (alcance max 22 m), un objetivo a 55 m NO es alcanzado
                manager.HandleBusHornAt(Vector3.zero, Vector3.forward, 0f);
                Assert.That(farCar.State.HornUrgeRemainingSeconds, Is.EqualTo(0f).Within(0.001f));
                Assert.That(farPed.IsHurrying, Is.False);

                // A 80 km/h (~22.22 m/s, alcance 75 m), ambos objetivos a 55 m SI son alcanzados
                manager.HandleBusHornAt(Vector3.zero, Vector3.forward, 80f / 3.6f);
                Assert.That(farCar.State.HornUrgeRemainingSeconds, Is.GreaterThan(0f));
                Assert.That(farPed.IsHurrying, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(crosswalkGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }

        [Test]
        public void HandleBusHornAt_CombinedPedestrianAndVehicle_PedestrianHurriesWhileCarWaitsThenProceeds()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, $"Debe existir '{SedanPrefabPath}'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            var spec = new TrafficTrajectorySpec("Ida_01_Av_2c_Sep_50kmh", TrafficDirectionKind.Ida, 1, "Av", 2, TrafficRoadLayoutKind.Sep, 50f, true);
            var l0Samples = new List<TrafficLaneSample>();
            var l1Samples = new List<TrafficLaneSample>();
            for (int i = 0; i <= 20; i++)
            {
                float z = i * 10f;
                l0Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(0f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
                l1Samples.Add(new TrafficLaneSample(i, new TrafficPoint3(3.5f, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, z));
            }

            var l0 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L0", spec.RawName, spec, 0, 2, false, l0Samples);
            var l1 = new TrafficLaneDefinition("Ida_01_Av_2c_Sep_50kmh_L1", spec.RawName, spec, 1, 2, false, l1Samples);
            var graph = new TrafficNetworkGraph(new[] { l0, l1 }, Array.Empty<TrafficLaneTransition>(), Array.Empty<TrafficValidationDiagnostic>());
            TrafficNetworkAsset networkAsset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            networkAsset.ApplyFromCoreGraph(graph);

            GameObject anchorGo = new GameObject("TestNetworkAnchor_HornCombo");
            GameObject busGo = new GameObject("TestBus_HornCombo");
            GameObject poolGo = new GameObject("TestTrafficPool_HornCombo");
            GameObject managerGo = new GameObject("TestTrafficManager_HornCombo");
            GameObject crosswalkGo = new GameObject("TestCrosswalkZone_HornCombo");

            try
            {
                TrafficNetworkSceneAnchor anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(networkAsset);
                anchor.GetOrBuildGraph();

                busGo.transform.position = new Vector3(0f, 0f, 15f);
                busGo.transform.rotation = Quaternion.identity;
                BusController busController = busGo.AddComponent<BusController>();

                TrafficSimulationManager manager = managerGo.AddComponent<TrafficSimulationManager>();
                manager.ConfigureForTest(
                    networkAnchor: anchor,
                    busController: busController,
                    mainCamera: null,
                    sedanPrefab: sedanPrefab,
                    poolContainer: poolGo.transform,
                    poolCapacity: 4,
                    maxActiveVehicles: 2,
                    targetActiveVehicles: 1,
                    initialPrepopulateCount: 1,
                    useFixedSeed: true,
                    randomSeed: 2031);

                manager.InitializeSimulation();
                TrafficVehicleAgent carL0 = manager.ActiveAgents[0];
                carL0.ActivateFromPool(1, new TrafficSpawnCandidate(
                    l0.LaneId, 30f, new TrafficPoint3(0f, 0f, 30f), new TrafficPoint3(0f, 0f, 1f),
                    11f, TrafficSpawnOriginKind.MainRoad, 0, 1f, 0f));

                crosswalkGo.transform.position = new Vector3(1.75f, 0f, 55f);
                crosswalkGo.transform.rotation = Quaternion.identity;
                CrosswalkZone crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
                crosswalk.Configure(
                    startCurbPoint: new Vector3(-3.75f, 0f, 0f),
                    endCurbPoint: new Vector3(3.75f, 0f, 0f),
                    useLocalOffsets: true,
                    pedestrianCount: 1,
                    startAtOppositeCurb: false);
                crosswalk.ConfigureWaves(false);
                crosswalk.SpawnPedestrians();
                manager.RegisterCrosswalkZonesForTest(new[] { crosswalk });

                CrossingPedestrianController ped = crosswalk.SpawnedPedestrians[0];
                ped.Configure(null, new Vector3(-4.5f, 0f, 55f), new Vector3(5.5f, 0f, 55f));
                for (int i = 0; i < 400 && (ped.CurrentPhase != PedestrianCrossingPhase.Crossing || ped.transform.position.x < 0.6f); i++)
                {
                    ped.AdvanceStep(0.05f);
                }
                Assert.That(ped.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

                // Suena el claxon pasada la mitad del cruce: el peatón huye hacia el bordillo opuesto (endCurb) y el coche recibe HornUrge
                manager.HandleBusHornAt(new Vector3(0f, 0f, 15f), Vector3.forward, 15f);
                Assert.That(ped.IsHurrying, Is.True);
                Assert.That(carL0.State.HornUrgeRemainingSeconds, Is.GreaterThan(0f));

                // Mientras el peatón sigue sobre L0 (x < 1.8 m), el coche frena y no invade al peatón
                bool carBraked = false;
                for (int step = 0; step < 12 && ped.transform.position.x < 1.8f; step++)
                {
                    ped.AdvanceStep(0.05f);
                    manager.StepSimulationManual(0.05f);

                    if (carL0.State.CachedCommand.BrakeLightsOn || carL0.State.CurrentSpeedMps < 10.0f)
                    {
                        carBraked = true;
                    }

                    if (ped.transform.position.x < 1.8f)
                    {
                        Assert.That(carL0.State.Position.Z, Is.LessThan(53f),
                            "El coche no debe invadir el paso mientras el peatón sigue en su carril.");
                    }
                }
                Assert.That(carBraked, Is.True, "El coche debe frenar ante el peatón pese a tener HornUrge.");

                // Cuando el peatón despeja L0 (cruza hacia L1/bordillo opuesto), el coche acelera o cambia de carril
                for (int step = 0; step < 50 && ped.transform.position.x < 3.0f; step++)
                {
                    ped.AdvanceStep(0.05f);
                    manager.StepSimulationManual(0.05f);
                }

                float speedAtClear = carL0.State.CurrentSpeedMps;
                bool acceleratedOrChanged = false;
                for (int step = 0; step < 30; step++)
                {
                    ped.AdvanceStep(0.05f);
                    manager.StepSimulationManual(0.05f);
                    if (carL0.State.Mode == TrafficAgentMode.ChangingLane || carL0.State.CurrentSpeedMps > speedAtClear + 1.5f)
                    {
                        acceleratedOrChanged = true;
                    }
                }

                Assert.That(acceleratedOrChanged, Is.True, "Al despejar el peatón el carril L0, el coche con HornUrge debe acelerar o cambiar de carril.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(crosswalkGo);
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(poolGo);
                UnityEngine.Object.DestroyImmediate(busGo);
                UnityEngine.Object.DestroyImmediate(anchorGo);
                UnityEngine.Object.DestroyImmediate(networkAsset);
            }
        }
    }
}
