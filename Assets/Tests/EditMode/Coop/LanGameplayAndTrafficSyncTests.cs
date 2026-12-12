using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using CampusBusDriver.Tests.EditMode.Traffic.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el gameplay cooperativo por red local sobre transporte en memoria: construccion del
    /// rig host/cliente, interpolacion de proxies, poses a 25 Hz, replicacion de trafico y HUD, y
    /// aplicacion autoritativa del resumen de jornada sin escribir en la carrera del cliente.
    /// </summary>
    [TestFixture]
    public sealed class LanGameplayAndTrafficSyncTests
    {
        private const string SedanPrefabPath = "Assets/Prefabs/Traffic/TrafficSedan.prefab";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Object> _assets = new List<Object>();
        private readonly List<LanNetworkSessionManager> _managers = new List<LanNetworkSessionManager>();
        private readonly List<ILanTransport> _transports = new List<ILanTransport>();
        private readonly List<ShiftSessionController> _sessions = new List<ShiftSessionController>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _managers.Count - 1; i >= 0; i--)
            {
                LanNetworkSessionManager manager = _managers[i];
                if (manager != null)
                {
                    manager.DisconnectAndReset();
                    ClearStaticInstanceIfMatches(manager);
                    Object.DestroyImmediate(manager.gameObject);
                }
            }

            _managers.Clear();

            DestroyTrackedCoopRigClones();

            for (int i = _transports.Count - 1; i >= 0; i--)
            {
                _transports[i]?.Dispose();
            }

            _transports.Clear();

            for (int i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null)
                {
                    Object.DestroyImmediate(_objects[i]);
                }
            }

            _objects.Clear();

            for (int i = _assets.Count - 1; i >= 0; i--)
            {
                if (_assets[i] != null)
                {
                    Object.DestroyImmediate(_assets[i]);
                }
            }

            _assets.Clear();

            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
        }

        // ------------------------------------------------------------------
        // Rig host y cliente
        // ------------------------------------------------------------------

        [Test]
        public void LanHostRig_BuildsFullscreenCameraPhysicalP1ProxyP2WithGuestLoadoutAndCollisions()
        {
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_HERITAGE_CRIMSON", "ACC_CHROME_TRIM");
            LanLobbyStateSnapshot lobby = BuildLobbySnapshot(CoopPlayVariant.LanHost, hostLoadout, guestLoadout);

            ShiftSessionController session = CreateSession(
                "LanHostRig",
                null,
                null,
                out BusController player1Bus,
                out _,
                out _,
                out CameraFollow cameraFollow,
                out _);

            Assert.That(session.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, lobby), Is.True);
            CoopRuntimeRig rig = session.CoopRig;
            Assert.That(rig, Is.Not.Null);
            Assert.That(rig.IsLanMode, Is.True);
            Assert.That(rig.LocalPlayerSlot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(rig.Player1Bus, Is.SameAs(player1Bus));
            Assert.That(rig.Player2Bus, Is.Not.Null);

            Assert.That(player1Bus.IsRemoteProxy, Is.False, "P1 debe conservar fisica local en el host.");
            Assert.That(rig.Player2Bus.IsRemoteProxy, Is.True, "P2 debe ser proxy remoto en el host.");
            Assert.That(rig.Player2Bus.Rigidbody.isKinematic, Is.True);

            var cameraComponent = cameraFollow.GetComponent<UnityEngine.Camera>();
            Assert.That(cameraComponent, Is.Not.Null);
            Assert.That(cameraComponent.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            Assert.That(cameraFollow.Target, Is.SameAs(player1Bus.transform));

            Assert.That(
                Physics.GetIgnoreLayerCollision(player1Bus.gameObject.layer, rig.Player2Bus.gameObject.layer),
                Is.False,
                "La colision P1-P2 debe permanecer activa por capas.");
            Assert.That(
                Physics.GetIgnoreCollision(player1Bus.GetComponent<Collider>(), rig.Player2Bus.GetComponent<Collider>()),
                Is.False);

            BusCosmeticsVisualizer player2Cosmetics = rig.Player2CosmeticsVisualizer;
            Assert.That(player2Cosmetics, Is.Not.Null);
            Assert.That(player2Cosmetics.AppliedPaintId, Is.EqualTo(guestLoadout.BusPaintId));
            Assert.That(player2Cosmetics.AppliedAccessoryId, Is.EqualTo(guestLoadout.BusAccessoryId));
            Assert.That(player2Cosmetics.AppliedPrimaryColor, Is.EqualTo(ExpectedPaintColor(guestLoadout.BusPaintId)));
        }

        [Test]
        public void LanClientRig_UsesPhysicalLocalP2WithLocalProgressionAndHostCosmeticsOnProxyP1()
        {
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(3, "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanLobbyStateSnapshot lobby = BuildLobbySnapshot(CoopPlayVariant.LanClient, hostLoadout, guestLoadout);

            ShiftSessionController session = CreateSession(
                "LanClientRig",
                null,
                null,
                out BusController player1Bus,
                out _,
                out _,
                out CameraFollow cameraFollow,
                out _);

            string localPaint = session.EconomyProfile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint);
            string localAccessory = session.EconomyProfile.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory);

            Assert.That(session.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, lobby), Is.True);
            CoopRuntimeRig rig = session.CoopRig;
            Assert.That(rig, Is.Not.Null);
            Assert.That(rig.LocalPlayerSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(rig.LocalBus, Is.SameAs(rig.Player2Bus));
            Assert.That(rig.RemoteBus, Is.SameAs(player1Bus));

            Assert.That(rig.Player2Bus.IsRemoteProxy, Is.False, "P2 debe ser fisico local en el cliente.");
            Assert.That(rig.Player2Bus.Rigidbody.isKinematic, Is.False);
            Assert.That(player1Bus.IsRemoteProxy, Is.True, "P1 debe ser proxy remoto en el cliente.");
            Assert.That(player1Bus.Rigidbody.isKinematic, Is.True);

            Assert.That(
                rig.Player2OccupancyDynamics.UpgradeModifiers.AccelerationMultiplier,
                Is.EqualTo(session.ActiveUpgradeModifiers.AccelerationMultiplier).Within(1e-9),
                "P2 debe recibir las mejoras locales del cliente.");

            Assert.That(rig.Player2CosmeticsVisualizer.AppliedPaintId, Is.EqualTo(localPaint));
            Assert.That(rig.Player2CosmeticsVisualizer.AppliedAccessoryId, Is.EqualTo(localAccessory));
            Assert.That(rig.Player1CosmeticsVisualizer.AppliedPaintId, Is.EqualTo(hostLoadout.BusPaintId));
            Assert.That(rig.Player1CosmeticsVisualizer.AppliedAccessoryId, Is.EqualTo(hostLoadout.BusAccessoryId));

            var cameraComponent = cameraFollow.GetComponent<UnityEngine.Camera>();
            Assert.That(cameraComponent, Is.Not.Null);
            Assert.That(cameraComponent.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            Assert.That(cameraFollow.Target, Is.SameAs(rig.Player2Bus.transform),
                "La unica camara debe seguir al bus local P2 en el cliente.");
        }

        [Test]
        public void LanRemoteBusInterpolator_SmoothsShortMovesSnapsFarMovesAndSyncsDoorsAndSpeed()
        {
            var busGo = Track(new GameObject("InterpolatorBus", typeof(BoxCollider), typeof(Rigidbody)));
            var input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            var bus = busGo.AddComponent<BusController>();
            bus.InputReader = input;
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            door.SetBusController(bus);
            door.SetInputReader(input);

            var interpolator = busGo.AddComponent<LanRemoteBusInterpolator>();
            interpolator.Configure(CoopPlayerSlot.Player2, bus, door);
            bus.SetRemoteProxyMode(true);
            bus.transform.position = Vector3.zero;
            bus.Rigidbody.position = Vector3.zero;

            interpolator.PushRemotePose(BuildPose(1, new Vector3(2f, 0f, 0f), 42.5f, 12f, 3, doorsOpen: true));
            Assert.That(bus.transform.position, Is.EqualTo(new Vector3(2f, 0f, 0f)));
            Assert.That(door.AreDoorsOpen, Is.True);
            Assert.That(bus.CurrentSpeedKmh, Is.EqualTo(42.5f).Within(1e-4f));
            Assert.That(bus.CurrentGear, Is.EqualTo(3));
            Assert.That(interpolator.TargetSpeedKmh, Is.EqualTo(42.5f).Within(1e-4f));
            Assert.That(interpolator.TargetSteerAngle, Is.EqualTo(12f).Within(1e-4f));

            interpolator.PushRemotePose(BuildPose(2, new Vector3(5f, 0f, 0f), 18f, 4f, 2, doorsOpen: false));
            Assert.That(bus.transform.position, Is.EqualTo(new Vector3(2f, 0f, 0f)),
                "Un desplazamiento corto no debe teletransportar antes de interpolar.");
            Assert.That(door.AreDoorsOpen, Is.False);

            interpolator.StepInterpolation(0.05f);

            Assert.That(bus.transform.position.x, Is.GreaterThan(2.05f));
            Assert.That(bus.transform.position.x, Is.LessThan(4.95f),
                "StepInterpolation debe dejar una posicion intermedia en desplazamientos cortos.");
            Assert.That(bus.CurrentSpeedKmh, Is.EqualTo(18f).Within(1e-4f));

            interpolator.PushRemotePose(BuildPose(3, new Vector3(40f, 0f, 0f), 22f, 0f, 2, doorsOpen: false));
            Assert.That(bus.transform.position, Is.EqualTo(new Vector3(40f, 0f, 0f)),
                "Un salto superior a 12 m debe aplicarse como snap inmediato.");
            Assert.That(interpolator.LastSequence, Is.EqualTo(3u));
        }

        // ------------------------------------------------------------------
        // Sincronizacion con InMemoryLanTransport
        // ------------------------------------------------------------------

        [Test]
        public void InMemoryTransport_BusPoseAt25Hz_UpdatesRemoteProxyOnBothSides()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN");
            ConnectInMemoryPair(clock, out LanNetworkSessionManager hostNet, out LanNetworkSessionManager clientNet, hostLoadout, guestLoadout);

            ShiftSessionController hostSession = CreateSession(
                "BusPoseHost",
                null,
                null,
                out BusController hostBus,
                out _,
                out _,
                out _,
                out _);
            ShiftSessionController clientSession = CreateSession(
                "BusPoseClient",
                null,
                null,
                out _,
                out _,
                out _,
                out _,
                out _);

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            BusController hostLocalBus = hostSession.CoopRig.LocalBus;
            BusController clientLocalBus = clientSession.CoopRig.LocalBus;
            hostLocalBus.transform.position = new Vector3(10f, 0f, 20f);
            clientLocalBus.transform.position = new Vector3(30f, 0f, 40f);

            hostSession.LanSynchronizer.TickSync(1f / 25f);
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            LanRemoteBusInterpolator hostViewOfClient = clientSession.CoopRig.RemoteBusInterpolator;
            Assert.That(hostViewOfClient, Is.Not.Null);
            Assert.That(hostViewOfClient.HasReceivedPose, Is.True);
            Assert.That(
                Vector3.Distance(hostViewOfClient.TargetPosition, hostLocalBus.transform.position),
                Is.LessThan(0.01f),
                "La pose de P1 enviada por el host a 25 Hz debe llegar al proxy del cliente.");

            clientSession.LanSynchronizer.TickSync(1f / 25f);
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);

            LanRemoteBusInterpolator clientViewOfHost = hostSession.CoopRig.RemoteBusInterpolator;
            Assert.That(clientViewOfHost, Is.Not.Null);
            Assert.That(clientViewOfHost.HasReceivedPose, Is.True);
            Assert.That(
                Vector3.Distance(clientViewOfHost.TargetPosition, clientLocalBus.transform.position),
                Is.LessThan(0.01f),
                "La pose de P2 enviada por el cliente a 25 Hz debe llegar al proxy del host.");
        }

        [Test]
        public void InMemoryTransport_TrafficSnapshot_ClientProxiesReflectPoseAndDisableAbsentVehicles()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, "Debe existir '" + SedanPrefabPath + "'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "LanTraffic_L0",
                "LanTraffic_T0",
                TrafficDirectionKind.Ida,
                0,
                1,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 1f),
                1200f,
                20f,
                50f);
            TrafficNetworkGraph graph = new TrafficNetworkGraph(
                new[] { lane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            TrafficSimulationManager hostTraffic = CreateTrafficManager(
                "LanTrafficHost",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 3,
                randomSeed: 2029);
            Assert.That(hostTraffic.ActiveAgents.Count, Is.GreaterThanOrEqualTo(1));

            for (int i = 0; i < hostTraffic.ActiveAgents.Count; i++)
            {
                TrafficVehicleAgent agent = hostTraffic.ActiveAgents[i];
                agent.State.Mode = TrafficAgentMode.Driving;
                agent.transform.position = new Vector3(100f + (i * 50f), 0f, 500f + (i * 25f));
                agent.State.CurrentSpeedMps = 8f + (i * 2f);
            }

            LanTrafficSnapshotDatagram snapshot = hostTraffic.CaptureLanTrafficSnapshot(7);
            Assert.That(snapshot.Sequence, Is.EqualTo(7u));
            Assert.That(snapshot.Vehicles.Length, Is.EqualTo(hostTraffic.ActiveAgents.Count));

            TrafficSimulationManager clientTraffic = CreateTrafficManager(
                "LanTrafficClient",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 0,
                randomSeed: 2030);
            clientTraffic.SetLanClientReplicationMode(true);
            clientTraffic.ApplyLanTrafficSnapshot(snapshot, 0.05f);

            TrafficVehicleAgent[] replicated = GetReplicatedAgents(clientTraffic);
            Assert.That(replicated, Is.Not.Null);

            for (int i = 0; i < snapshot.Vehicles.Length; i++)
            {
                LanTrafficVehiclePose pose = snapshot.Vehicles[i];
                TrafficVehicleAgent agent = replicated[pose.PoolIndex];
                Assert.That(agent, Is.Not.Null, "El cliente debe activar un proxy por cada vehiculo replicado.");
                Assert.That(agent.gameObject.activeSelf, Is.True);
                Assert.That(
                    Vector3.Distance(
                        agent.Rigidbody.position,
                        new Vector3(pose.PosX, pose.PosY, pose.PosZ)),
                    Is.LessThan(0.5f));
                Assert.That(agent.State.CurrentSpeedMps, Is.EqualTo(pose.SpeedMps).Within(1e-4f));
            }

            TrafficVehicleAgent secondAgent = replicated[snapshot.Vehicles[1].PoolIndex];
            var shorter = new LanTrafficSnapshotDatagram(8u, new[] { snapshot.Vehicles[0] });
            clientTraffic.ApplyLanTrafficSnapshot(shorter, 0.05f);

            Assert.That(replicated[snapshot.Vehicles[1].PoolIndex], Is.Null,
                "Los proxies ausentes deben retirarse del seguimiento interno.");
            Assert.That(secondAgent.gameObject.activeSelf, Is.False,
                "Los agentes ausentes en la nueva instantanea deben desactivarse.");
        }

        [Test]
        public void LanTrafficReplication_PreservesColorIndexAcrossPool_AndTracksVerticalSlopes()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, "Debe existir '" + SedanPrefabPath + "'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "LanColor_L0",
                "LanColor_T0",
                TrafficDirectionKind.Ida,
                0,
                1,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 1f),
                1200f,
                20f,
                50f);
            TrafficNetworkGraph graph = new TrafficNetworkGraph(
                new[] { lane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            // Host: dos agentes activos con colores de paleta distintos (4 y 6) y separados en X.
            TrafficSimulationManager hostTraffic = CreateTrafficManager(
                "LanColorHost",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 2,
                randomSeed: 2711);
            Assert.That(hostTraffic.ActiveAgents.Count, Is.GreaterThanOrEqualTo(2));

            TrafficVehicleAgent firstAgent = hostTraffic.ActiveAgents[0];
            TrafficVehicleAgent secondAgent = hostTraffic.ActiveAgents[1];
            firstAgent.State.Mode = TrafficAgentMode.Driving;
            secondAgent.State.Mode = TrafficAgentMode.Driving;
            firstAgent.transform.position = new Vector3(100f, 0f, 200f);
            secondAgent.transform.position = new Vector3(140f, 0f, 200f);
            firstAgent.State.CurrentSpeedMps = 0f;
            secondAgent.State.CurrentSpeedMps = 0f;

            firstAgent.State.ColorIndex = 4;
            secondAgent.State.ColorIndex = 6;
            Assert.That(firstAgent.Visual, Is.Not.Null);
            Assert.That(secondAgent.Visual, Is.Not.Null);
            firstAgent.Visual.ApplyColorIndex(4);
            secondAgent.Visual.ApplyColorIndex(6);

            LanTrafficSnapshotDatagram snapshot = hostTraffic.CaptureLanTrafficSnapshot(11u);
            Assert.That(snapshot.Vehicles.Length, Is.EqualTo(hostTraffic.ActiveAgents.Count));

            int firstPoseIndex = -1;
            int secondPoseIndex = -1;
            for (int i = 0; i < snapshot.Vehicles.Length; i++)
            {
                LanTrafficVehiclePose pose = snapshot.Vehicles[i];
                Vector3 posePosition = new Vector3(pose.PosX, pose.PosY, pose.PosZ);
                if (Vector3.Distance(posePosition, firstAgent.transform.position) < 0.5f)
                {
                    firstPoseIndex = i;
                }
                else if (Vector3.Distance(posePosition, secondAgent.transform.position) < 0.5f)
                {
                    secondPoseIndex = i;
                }
            }

            Assert.That(firstPoseIndex, Is.GreaterThanOrEqualTo(0), "El primer agente debe estar en la instantanea.");
            Assert.That(secondPoseIndex, Is.GreaterThanOrEqualTo(0), "El segundo agente debe estar en la instantanea.");
            Assert.That(
                (snapshot.Vehicles[firstPoseIndex].ActiveFlags >> 5) & 0x07,
                Is.EqualTo(4),
                "El color del primer agente debe viajar en la instantanea.");
            Assert.That(
                (snapshot.Vehicles[secondPoseIndex].ActiveFlags >> 5) & 0x07,
                Is.EqualTo(6),
                "El color del segundo agente debe viajar en la instantanea.");

            // Cliente: cada proxy replicado conserva su color de paleta en su slot del pool.
            TrafficSimulationManager clientTraffic = CreateTrafficManager(
                "LanColorClient",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 0,
                randomSeed: 2712);
            clientTraffic.SetLanClientReplicationMode(true);
            clientTraffic.ApplyLanTrafficSnapshot(snapshot, 0.05f);

            TrafficVehicleAgent[] replicated = GetReplicatedAgents(clientTraffic);
            Assert.That(replicated, Is.Not.Null);

            TrafficVehicleAgent firstProxy = replicated[snapshot.Vehicles[firstPoseIndex].PoolIndex];
            TrafficVehicleAgent secondProxy = replicated[snapshot.Vehicles[secondPoseIndex].PoolIndex];
            Assert.That(firstProxy, Is.Not.Null, "El cliente debe crear el proxy del primer vehiculo.");
            Assert.That(secondProxy, Is.Not.Null, "El cliente debe crear el proxy del segundo vehiculo.");
            Assert.That(firstProxy.Visual, Is.Not.Null);
            Assert.That(secondProxy.Visual, Is.Not.Null);
            Assert.That(firstProxy.Visual.AppliedColorIndex, Is.EqualTo(4),
                "El proxy replicado debe conservar el indice de color 4 (no caer a 0).");
            Assert.That(secondProxy.Visual.AppliedColorIndex, Is.EqualTo(6),
                "El proxy replicado debe conservar el indice de color 6 (no caer a 0).");

            // Pendiente: la velocidad de replicacion respeta el eje vertical real.
            MethodInfo computeVelocity = typeof(TrafficVehicleAgent).GetMethod(
                "ComputeLanReplicationLinearVelocity",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(computeVelocity, Is.Not.Null,
                "Debe existir TrafficVehicleAgent.ComputeLanReplicationLinearVelocity.");

            Vector3 current = new Vector3(10f, 5f, 20f);
            Vector3 downhillTarget = new Vector3(10f, 3f, 20f);
            Vector3 uphillTarget = new Vector3(10f, 8f, 20f);

            Vector3 downhillVelocity = InvokeStaticVector3(computeVelocity, current, downhillTarget, 0.05f, 6f, false);
            Vector3 uphillVelocity = InvokeStaticVector3(computeVelocity, current, uphillTarget, 0.05f, 6f, false);

            Assert.That(downhillVelocity.y, Is.LessThan(0f),
                "Un objetivo cuesta abajo debe producir velocidad Y negativa.");
            Assert.That(uphillVelocity.y, Is.GreaterThan(0f),
                "Un objetivo cuesta arriba debe producir velocidad Y positiva.");
            Assert.That(Mathf.Abs(downhillVelocity.y), Is.GreaterThan(1e-4f),
                "La velocidad vertical de bajada no debe anularse.");
            Assert.That(Mathf.Abs(uphillVelocity.y), Is.GreaterThan(1e-4f),
                "La velocidad vertical de subida no debe anularse.");

            Vector3 slopedTarget = current + new Vector3(2f, 1.5f, -3f);
            Vector3 slopedVelocity = InvokeStaticVector3(computeVelocity, current, slopedTarget, 0.05f, 6f, false);
            Assert.That(slopedVelocity.y, Is.GreaterThan(0f));
            Assert.That(
                new Vector2(slopedVelocity.x, slopedVelocity.z).sqrMagnitude,
                Is.GreaterThan(1e-4f),
                "Con delta horizontal la velocidad XZ no debe ser nula.");

            // El caso deshabilitado tambien conserva el signo vertical.
            Vector3 disabledDownhill = InvokeStaticVector3(computeVelocity, current, downhillTarget, 0.05f, 6f, true);
            Assert.That(disabledDownhill.y, Is.LessThan(0f));
            Assert.That(Mathf.Abs(disabledDownhill.y), Is.GreaterThan(1e-4f));
        }

        [Test]
        public void LanTrafficImpact_ClientDynamicAgent_DoesNotUseKinematicWall_ReportsImpactToHost_AndRespectsLocalGraceWindow()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, "Debe existir '" + SedanPrefabPath + "'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "LanImpact_L0",
                "LanImpact_T0",
                TrafficDirectionKind.Ida,
                0,
                1,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 1f),
                1200f,
                20f,
                50f);
            TrafficNetworkGraph graph = new TrafficNetworkGraph(
                new[] { lane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            TrafficSimulationManager hostTraffic = CreateTrafficManager(
                "LanImpactHost",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 1,
                randomSeed: 2401);
            Assert.That(hostTraffic.ActiveAgents.Count, Is.GreaterThanOrEqualTo(1));

            for (int i = 0; i < hostTraffic.ActiveAgents.Count; i++)
            {
                TrafficVehicleAgent agent = hostTraffic.ActiveAgents[i];
                agent.State.Mode = TrafficAgentMode.Driving;
                agent.transform.position = new Vector3(100f + (i * 25f), 0f, 300f);
                agent.State.CurrentSpeedMps = 6f;
            }

            LanTrafficSnapshotDatagram initialHostSnapshot = hostTraffic.CaptureLanTrafficSnapshot(1u);
            Assert.That(initialHostSnapshot.Vehicles.Length, Is.GreaterThanOrEqualTo(1));
            TrafficVehicleAgent hostAgent = hostTraffic.ActiveAgents[0];
            byte poolIndex = initialHostSnapshot.Vehicles[0].PoolIndex;
            Assert.That(poolIndex, Is.EqualTo(0));

            TrafficSimulationManager clientTraffic = CreateTrafficManager(
                "LanImpactClient",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 0,
                randomSeed: 2402);
            clientTraffic.SetLanClientReplicationMode(true);
            clientTraffic.ApplyLanTrafficSnapshot(initialHostSnapshot, 0.05f);

            TrafficVehicleAgent proxy = GetReplicatedAgents(clientTraffic)[poolIndex];
            Assert.That(proxy, Is.Not.Null, "El cliente debe crear un proxy para el vehiculo replicado.");
            Assert.That(proxy.LanPoolIndex, Is.EqualTo(0));
            Assert.That(proxy.Rigidbody, Is.Not.Null);
            Assert.That(proxy.Rigidbody.isKinematic, Is.False,
                "El proxy del cliente no debe comportarse como un muro kinematico.");

            // Ventana de gracia local: un snapshot del host con disabled==false no debe revertir el empujon.
            InvokePrivate(proxy, "EnterLanLocalImpactGrace");
            Assert.That(proxy.IsInLanLocalImpactGrace, Is.True);

            Vector3 shovedPosition = new Vector3(
                proxy.transform.position.x + 5f,
                proxy.transform.position.y,
                proxy.transform.position.z + 3f);
            proxy.Rigidbody.position = shovedPosition;
            proxy.transform.position = shovedPosition;

            LanTrafficSnapshotDatagram hostReplay = hostTraffic.CaptureLanTrafficSnapshot(2u);
            clientTraffic.ApplyLanTrafficSnapshot(hostReplay, 0.05f);

            Assert.That(proxy.IsInLanLocalImpactGrace, Is.True);
            Assert.That(proxy.Rigidbody.isKinematic, Is.False);
            Assert.That(
                Vector3.Distance(proxy.transform.position, shovedPosition),
                Is.LessThan(0.05f),
                "Durante la gracia local el snapshot del host no debe teletransportar el vehiculo empujado.");

            // El impacto viaja por InMemoryLanTransport y el host lo aplica a su agente autoritativo.
            var clock = new ManualClock();
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE"),
                BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE"));

            bool appliedOnHost = false;
            hostNet.OnTrafficImpactReceived += impact =>
            {
                appliedOnHost = hostTraffic.ApplyLanClientTrafficImpact(impact);
            };

            var impactEvent = new LanTrafficImpactEvent(
                poolIndex,
                false,
                8f,
                0f,
                0f,
                1f,
                hostAgent.transform.position.x,
                hostAgent.transform.position.y,
                hostAgent.transform.position.z,
                hostAgent.transform.position.x,
                hostAgent.transform.position.y,
                hostAgent.transform.position.z,
                0f,
                1f,
                0f,
                0f,
                8f);

            clientNet.SendTrafficImpact(impactEvent);
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);

            Assert.That(appliedOnHost, Is.True, "El host debe aceptar el impacto remoto del cliente.");
            Assert.That(hostAgent.State.Mode, Is.EqualTo(TrafficAgentMode.DisabledByCollision));
        }

        [Test]
        public void LanAudioIsolation_ConfiguresRemoteBusLinear3DProximity_AndBlocksRemoteStopVoiceAndCardBeeps()
        {
            ClearStaticInstanceForTest();

            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");

            ShiftSessionController hostSession = CreateSession(
                "LanAudioHost",
                null,
                null,
                out _,
                out _,
                out _,
                out _,
                out _);
            Assert.That(
                hostSession.ActivateLanCooperativeMode(
                    CoopPlayVariant.LanHost,
                    BuildLobbySnapshot(CoopPlayVariant.LanHost, hostLoadout, guestLoadout)),
                Is.True);
            AssertLanAudioIsolation(hostSession.CoopRig, isHost: true);

            ShiftSessionController clientSession = CreateSession(
                "LanAudioClient",
                null,
                null,
                out _,
                out _,
                out _,
                out _,
                out _);
            Assert.That(
                clientSession.ActivateLanCooperativeMode(
                    CoopPlayVariant.LanClient,
                    BuildLobbySnapshot(CoopPlayVariant.LanClient, hostLoadout, guestLoadout)),
                Is.True);
            AssertLanAudioIsolation(clientSession.CoopRig, isHost: false);

            // El HUD solo abre canal de megafonia para el slot local en LAN.
            DrivingHUDController hostHud = CreateLanHudObject("LanAudioHostHud");
            SetPrivateField(hostHud, "_sessionController", hostSession);

            hostHud.PlayNextStopAnnouncementForSlot(CoopPlayerSlot.Player2, 0, 0f);
            Assert.That(GetPrivateField(hostHud, "_paAudioSource"), Is.Null,
                "El HUD del host no debe crear el canal de megafonia del slot remoto P2 en LAN.");
            Assert.That(GetPrivateField(hostHud, "_paAudioSourceP2"), Is.Null);

            hostHud.PlayNextStopAnnouncementForSlot(CoopPlayerSlot.Player1, 0, 0f);
            Assert.That(GetPrivateField(hostHud, "_paAudioSource"), Is.Not.Null,
                "El HUD del host debe crear el canal de megafonia de su slot local P1.");

            DrivingHUDController clientHud = CreateLanHudObject("LanAudioClientHud");
            SetPrivateField(clientHud, "_sessionController", clientSession);

            clientHud.PlayNextStopAnnouncementForSlot(CoopPlayerSlot.Player1, 0, 0f);
            Assert.That(GetPrivateField(clientHud, "_paAudioSource"), Is.Null,
                "El HUD del cliente no debe crear el canal de megafonia del slot remoto P1 en LAN.");

            clientHud.PlayNextStopAnnouncementForSlot(CoopPlayerSlot.Player2, 0, 0f);
            Assert.That(GetPrivateField(clientHud, "_paAudioSource"), Is.Not.Null,
                "El HUD del cliente debe crear el canal de megafonia de su slot local P2.");

            // El pitido de validacion de tarjeta del pasajero remoto no debe reproducirse en LAN.
            var visualizerGo = Track(new GameObject("LanAudioStopVisualizer"));
            var visualizer = visualizerGo.AddComponent<StopPassengerVisualizer>();
            SetPrivateField(visualizer, "_sessionController", hostSession);

            AudioSource sentinel = visualizerGo.AddComponent<AudioSource>();
            sentinel.spatialBlend = 0.75f;
            sentinel.panStereo = 0.35f;
            SetPrivateField(visualizer, "_boardingAudioSource", sentinel);

            InvokePrivate(visualizer, "PlayPassengerBoardAudio", CoopPlayerSlot.Player2);

            Assert.That(sentinel.clip, Is.Null,
                "El visualizer no debe reproducir el pitido de tarjeta del pasajero remoto en LAN.");
            Assert.That(sentinel.spatialBlend, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(sentinel.panStereo, Is.EqualTo(0.35f).Within(1e-4f));
        }

        [Test]
        public void LanStopVoice_IgnoresRemoteStopVisitCompleted_AndOnlyAnnouncesLocalPlayerNextStop()
        {
            RunLanStopVoiceCase(CoopPlayVariant.LanHost);
            RunLanStopVoiceCase(CoopPlayVariant.LanClient);
        }

        private void RunLanStopVoiceCase(CoopPlayVariant role)
        {
            ClearStaticInstanceForTest();

            bool isHost = role == CoopPlayVariant.LanHost;
            string prefix = isHost ? "LanStopVoiceHost" : "LanStopVoiceClient";
            CoopPlayerSlot localSlot = isHost ? CoopPlayerSlot.Player1 : CoopPlayerSlot.Player2;
            CoopPlayerSlot remoteSlot = isHost ? CoopPlayerSlot.Player2 : CoopPlayerSlot.Player1;

            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN");

            ShiftSessionController session = CreateSession(prefix, null, null, out _, out _, out _, out _, out _);
            Assert.That(
                session.ActivateLanCooperativeMode(role, BuildLobbySnapshot(role, hostLoadout, guestLoadout)),
                Is.True);
            Assert.That(session.IsLanMode, Is.True);
            Assert.That(session.LocalPlayerSlot, Is.EqualTo(localSlot));

            DrivingHUDController hud = CreateLanStopVoiceHud(
                prefix + "Hud",
                session,
                out LedDotMatrixDisplay ledDisplay);
            Assert.That(hud.TrySetupLanCoopHudLayout(localSlot), Is.True,
                "El HUD debe activar el layout LAN del slot local (" + role + ").");
            Assert.That(hud.IsLanHudLayoutActive, Is.True);
            Assert.That(hud.LanLocalSlot, Is.EqualTo(localSlot));

            const int announcedSentinel = 77;
            const int completedSentinel = 66;
            const string routeLedText = "1J CÁNOVAS > CAMPUS";
            SetPrivateField(hud, "_lastAnnouncedNextStopIndex", announcedSentinel);
            SetPrivateField(hud, "_lastCompletedStopIndex", completedSentinel);
            ledDisplay.SetDisplayText(routeLedText);
            string ledBefore = ledDisplay.CurrentText;
            Assert.That(ledBefore, Is.EqualTo(routeLedText));

            // El HUD queda suscrito para que el evento sintetico llegue a HandleStopVisitCompleted.
            SetPrivateField(hud, "_isSubscribed", false);
            InvokePrivate(hud, "SubscribeEvents");

            int nextIndex = session.GetPlayerNextExpectedStopIndex(localSlot);
            session.TriggerStopVisitCompletedForTest(new StopVisitResult(nextIndex, StopVerdicts.Good));

            Assert.That(
                (int)GetPrivateField(hud, "_lastAnnouncedNextStopIndex"),
                Is.EqualTo(announcedSentinel),
                "Un StopVisitCompleted no debe alterar el anuncio de proxima parada en LAN (" + role + ").");
            Assert.That(
                (int)GetPrivateField(hud, "_lastCompletedStopIndex"),
                Is.EqualTo(completedSentinel),
                "Un StopVisitCompleted no debe marcar la parada completada en LAN (" + role + ").");
            Assert.That(
                ledDisplay.CurrentText,
                Is.EqualTo(ledBefore),
                "El cartel LED de ruta 1J no debe sobrescribirse con el StopVisitCompleted (" + role + ").");

            // El slot remoto se descarta antes de abrir ningun canal de megafonia.
            hud.PlayNextStopAnnouncementForSlot(remoteSlot, nextIndex, 0f);
            Assert.That(
                GetPrivateField(hud, "_paAudioSource"),
                Is.Null,
                "El HUD no debe abrir el canal de megafonia del slot remoto (" + remoteSlot + ").");
            Assert.That(
                GetPrivateField(hud, "_paAudioSourceP2"),
                Is.Null,
                "El HUD no debe crear el canal P2 para el slot remoto en LAN (" + role + ").");

            // Entrar y salir de la zona de parada sin cambiar nextIndex no repite la locucion.
            SetPrivateField(hud, "_hasLastNextStop", false);
            SetPrivateField(hud, "_lastNextStopHasRoute", false);
            SetPrivateField(hud, "_lastCurrentStopIndex", int.MinValue);
            SetPrivateField(hud, "_lastNextStopCompletedIndex", int.MinValue);
            SetPrivateField(hud, "_lastAnnouncedLanNextStopIndex", int.MinValue);
            SetPrivateField(hud, "_isShiftActiveForAudio", true);

            InvokePrivate(hud, "UpdateLanNextStop", localSlot);
            int announcedLanIndex = (int)GetPrivateField(hud, "_lastAnnouncedLanNextStopIndex");
            Assert.That(
                announcedLanIndex,
                Is.EqualTo(nextIndex),
                "La primera actualizacion fuera de zona debe anunciar la proxima parada local (" + role + ").");

            StopZoneTrigger zoneTrigger = CreateStopZoneTrigger(nextIndex);
            SetPlayerActiveStopTrigger(session, localSlot, zoneTrigger);
            InvokePrivate(hud, "UpdateLanNextStop", localSlot);
            Assert.That(
                (int)GetPrivateField(hud, "_lastAnnouncedLanNextStopIndex"),
                Is.EqualTo(announcedLanIndex),
                "Entrar en la zona de parada no debe repetir la locucion ya anunciada (" + role + ").");

            SetPlayerActiveStopTrigger(session, localSlot, null);
            InvokePrivate(hud, "UpdateLanNextStop", localSlot);
            Assert.That(
                (int)GetPrivateField(hud, "_lastAnnouncedLanNextStopIndex"),
                Is.EqualTo(announcedLanIndex),
                "Salir de la zona sin cambiar nextIndex no debe repetir la locucion (" + role + ").");

            InvokePrivate(hud, "UnsubscribeEvents");
        }

        private static void AssertLanAudioIsolation(CoopRuntimeRig rig, bool isHost)
        {
            Assert.That(rig, Is.Not.Null);
            Assert.That(rig.LocalBus, Is.Not.Null);
            Assert.That(rig.RemoteBus, Is.Not.Null);

            Assert.That(rig.RemoteBus.IsLanRemoteProximityAudio, Is.True,
                "El autobus remoto debe usar audio 3D de proximidad en LAN.");
            Assert.That(rig.RemoteBus.UseSessionHornSubscription, Is.False,
                "El claxon remoto no debe suscribirse a la sesion local.");
            Assert.That(rig.LocalBus.IsLanRemoteProximityAudio, Is.False);
            Assert.That(rig.LocalBus.UseSessionHornSubscription, Is.True);

            BusDoorController remoteDoor = isHost ? rig.Player2DoorController : rig.Player1DoorController;
            BusCollisionMonitor remoteCollision = isHost ? rig.Player2CollisionMonitor : rig.Player1CollisionMonitor;
            Assert.That(remoteDoor, Is.Not.Null);
            Assert.That(remoteDoor.IsLanRemoteProximityAudio, Is.True);
            Assert.That(remoteCollision, Is.Not.Null);
            Assert.That(remoteCollision.IsRemoteProxy, Is.True);
            Assert.That(remoteCollision.IsLanRemoteProximityAudio, Is.True);
        }

        [Test]
        public void InMemoryTransport_HudSyncAndStopWaveReplenished_UpdatesClientDisplayAndRaisesEvent()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(clock, out LanNetworkSessionManager hostNet, out LanNetworkSessionManager clientNet, hostLoadout, guestLoadout);

            ShiftSessionController hostSession = CreateSession("HudHost", null, null, out _, out _, out _, out _, out _);
            ShiftSessionController clientSession = CreateSession("HudClient", null, null, out _, out _, out _, out _, out _);
            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            int lastStopIndex = -1;
            int lastAdded = 0;
            bool lastExtraTime = false;
            clientSession.OnCoopStopWaveReplenished += replenish =>
            {
                lastStopIndex = replenish.StopIndex;
                lastAdded = replenish.AddedCount;
                lastExtraTime = replenish.IsExtraTimeWave;
            };

            var hudSync = new LanHudSyncDatagram(
                1u,
                300.0,
                12,
                25,
                0.5,
                5,
                8,
                3,
                7,
                2,
                4,
                25f,
                75f,
                0);
            hostNet.SendHudSync(hudSync);
            hostNet.SendSessionEvent(new LanSessionEvent(
                LanSessionEventKind.StopWaveReplenished,
                CoopPlayerSlot.Player1,
                4,
                6,
                1f,
                string.Empty));

            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientSession.RemainingStopsDisplayText, Is.EqualTo("P1: 5 | P2: 8"));
            Assert.That(clientSession.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1), Is.EqualTo(3));
            Assert.That(clientSession.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player2), Is.EqualTo(7));
            Assert.That(lastStopIndex, Is.EqualTo(4));
            Assert.That(lastAdded, Is.EqualTo(6));
            Assert.That(lastExtraTime, Is.True);
        }

        [Test]
        public void InMemoryTransport_ShiftFinished_AppliesClientSummaryWithoutTouchingClientCareer_AndHostCareerAdvances()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(clock, out LanNetworkSessionManager hostNet, out LanNetworkSessionManager clientNet, hostLoadout, guestLoadout);

            CareerState hostCareer = CareerState.CreateNew("lan_host_profile", "Host", baseSeed: 321);
            CareerState clientCareer = CareerState.CreateNew("lan_client_profile", "Client", baseSeed: 654);
            int hostShiftBefore = hostCareer.Calendar.CurrentShiftNumber;
            int clientShiftBefore = clientCareer.Calendar.CurrentShiftNumber;
            double clientWalletBefore = clientCareer.Economy.Wallet.Balance;

            ShiftSessionController hostSession = CreateSession(
                "FinishedHost",
                hostCareer,
                null,
                out _,
                out _,
                out _,
                out _,
                out _);
            ShiftSessionController clientSession = CreateSession(
                "FinishedClient",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _,
                out _);

            ShiftSummaryUI summary = CreateSummaryUi(
                clientSession,
                out TMP_Text coopBreakdownText,
                out TMP_Text earningsText);

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            InvokePrivate(hostSession, "HandleCooperativeClockFinished");
            Assert.That(
                hostCareer.Calendar.CurrentShiftNumber,
                Is.EqualTo(hostShiftBefore + 1),
                "El host debe avanzar su CareerState al cerrar la jornada cooperativa.");

            var player1 = new CoopPlayerShiftStats(CoopPlayerSlot.Player1, 7, 2, 1, false, 5);
            var player2 = new CoopPlayerShiftStats(CoopPlayerSlot.Player2, 5, 0, 3, false, 8);
            var breakdown = new CoopShiftBreakdown(true, player1, player2, 20);
            var payload = new LanShiftFinishedPayload(
                false,
                true,
                150,
                3,
                72.5,
                12.0,
                1.0,
                breakdown);

            hostNet.SendShiftFinished(payload);
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientSession.HasLanAuthoritativeFinish, Is.True);
            Assert.That(clientSession.LastCoopBreakdown.IsCooperative, Is.True);
            Assert.That(summary.IsVisible, Is.True);
            Assert.That(coopBreakdownText, Is.Not.Null);
            Assert.That(coopBreakdownText.gameObject.activeSelf, Is.True);
            Assert.That(coopBreakdownText.text, Does.Contain("P1: 7 pas. (+2 extra) \u00B7 1 inc."));
            Assert.That(coopBreakdownText.text, Does.Contain("P2: 5 pas. (+0 extra) \u00B7 3 inc."));
            Assert.That(earningsText, Is.Not.Null);
            Assert.That(earningsText.text, Does.Contain("150"));

            Assert.That(
                clientCareer.Calendar.CurrentShiftNumber,
                Is.EqualTo(clientShiftBefore),
                "El cliente no debe avanzar su calendario con el resumen autoritativo.");
            Assert.That(
                clientCareer.Economy.Wallet.Balance,
                Is.EqualTo(clientWalletBefore).Within(1e-9),
                "El cliente no debe modificar su monedero con el resumen autoritativo.");
        }

        // ------------------------------------------------------------------
        // Peatones LAN y barrera de cuenta atras
        // ------------------------------------------------------------------

        [Test]
        public void LanCrosswalk_IgnoresRemoteProxyBusRunOver_AndForwardsLocalClientRunOverToHost()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            ShiftSessionController hostSession = CreateSession("CrosswalkHost", null, null, out _, out _, out _, out _, out _);
            ShiftSessionController clientSession = CreateSession("CrosswalkClient", null, null, out _, out _, out _, out _, out _);
            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            hostSession.StartShift();
            clientSession.StartShift();
            Assert.That(hostSession.IsShiftActive, Is.True);
            Assert.That(clientSession.IsShiftActive, Is.True);

            BusController hostRemoteProxy = hostSession.CoopRig.RemoteBus;
            BusController clientRemoteProxy = clientSession.CoopRig.RemoteBus;
            Assert.That(hostRemoteProxy, Is.Not.Null);
            Assert.That(clientRemoteProxy, Is.Not.Null);
            Assert.That(hostRemoteProxy.IsRemoteProxy, Is.True);
            Assert.That(clientRemoteProxy.IsRemoteProxy, Is.True);

            // Los proxies remotos se mueven rapido: si faltase la guarda LAN registrarian atropello.
            hostSession.CoopRig.RemoteBusInterpolator.PushRemotePose(BuildPose(1u, Vector3.zero, 42f, 0f, 2, false));
            clientSession.CoopRig.RemoteBusInterpolator.PushRemotePose(BuildPose(1u, Vector3.zero, 42f, 0f, 2, false));
            Assert.That(hostRemoteProxy.CurrentSpeedKmh, Is.GreaterThan(3f));
            Assert.That(clientRemoteProxy.CurrentSpeedKmh, Is.GreaterThan(3f));

            CrossingPedestrianController hostPed = CreateCrossingPedestrian("CrosswalkHostPed", hostSession);
            CrossingPedestrianController clientPed = CreateCrossingPedestrian("CrosswalkClientPed", clientSession);
            Assert.That(hostPed.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(clientPed.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

            int hostIncidentsBefore = hostSession.Incidents.Count;
            int clientIncidentsBefore = clientSession.Incidents.Count;
            int hostP2IncidentsBefore = ReadPlayer2IncidentCount(hostSession);
            int clientP2IncidentsBefore = ReadPlayer2IncidentCount(clientSession);

            Assert.That(hostPed.HandleBusContact(hostRemoteProxy), Is.False,
                "Un proxy remoto no debe registrar atropellos en el host.");
            Assert.That(clientPed.HandleBusContact(clientRemoteProxy), Is.False,
                "Un proxy remoto no debe registrar atropellos en el cliente.");

            Assert.That(hostSession.Incidents.Count, Is.EqualTo(hostIncidentsBefore), "El host no debe sumar incidentes por un proxy remoto.");
            Assert.That(clientSession.Incidents.Count, Is.EqualTo(clientIncidentsBefore), "El cliente no debe sumar incidentes por un proxy remoto.");
            Assert.That(ReadPlayer2IncidentCount(hostSession), Is.EqualTo(hostP2IncidentsBefore));
            Assert.That(ReadPlayer2IncidentCount(clientSession), Is.EqualTo(clientP2IncidentsBefore));

            // El atropello del bus local del cliente viaja como IncidentRecorded y lo aplica el host a P2.
            double hostP2StressBefore = hostSession.GetPlayerStress(CoopPlayerSlot.Player2);
            BusController clientLocalBus = clientSession.CoopRig.LocalBus;
            Assert.That(clientLocalBus, Is.Not.Null);
            Assert.That(clientLocalBus.IsRemoteProxy, Is.False);
            clientLocalBus.Rigidbody.linearVelocity = new Vector3(0f, 0f, 5f);
            Assert.That(clientLocalBus.CurrentSpeedKmh, Is.GreaterThan(3f));

            Assert.That(clientPed.HandleBusContact(clientLocalBus), Is.True,
                "El bus local del cliente debe registrar el atropello y reenviarlo.");
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);

            Assert.That(hostSession.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(1),
                "El host debe registrar el atropello remoto de P2.");
            Assert.That(ReadPlayer2IncidentCount(hostSession), Is.EqualTo(hostP2IncidentsBefore + 1),
                "El host debe incrementar los incidentes de P2.");
            Assert.That(hostSession.GetPlayerStress(CoopPlayerSlot.Player2), Is.GreaterThan(hostP2StressBefore),
                "El host debe incrementar el estres de P2.");
            Assert.That(clientSession.Incidents.Count, Is.EqualTo(clientIncidentsBefore),
                "El cliente no debe registrar el incidente localmente en LAN.");

            // Dos zonas LAN con la misma semilla producen exactamente la misma oleada.
            CrosswalkZone zoneA = CreateLanCrosswalkZone(hostSession);
            CrosswalkZone zoneB = CreateLanCrosswalkZone(hostSession);
            AssertCrosswalkWavesIdentical(zoneA, zoneB, 0.1f, 400);
        }

        [Test]
        public void LanTrafficReplication_KeepsStablePoolIndicesAcrossDespawns_RejectsStaleSequence_AndInterpolatesEveryFixedStep()
        {
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SedanPrefabPath);
            Assert.That(prefabGo, Is.Not.Null, "Debe existir '" + SedanPrefabPath + "'.");
            TrafficVehicleAgent sedanPrefab = prefabGo.GetComponent<TrafficVehicleAgent>();
            Assert.That(sedanPrefab, Is.Not.Null);

            TrafficLaneDefinition lane = TrafficSimulationTestHelpers.CreateStraightLane(
                "LanTraffic_L0",
                "LanTraffic_T0",
                TrafficDirectionKind.Ida,
                0,
                1,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 1f),
                1200f,
                20f,
                50f);
            TrafficNetworkGraph graph = new TrafficNetworkGraph(
                new[] { lane },
                Array.Empty<TrafficLaneTransition>(),
                Array.Empty<TrafficValidationDiagnostic>());

            // Host: al eliminar el primer agente, el segundo conserva su PoolIndex.
            TrafficSimulationManager hostTraffic = CreateTrafficManager(
                "LanTrafficPoolHost",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 3,
                randomSeed: 2029);
            Assert.That(hostTraffic.ActiveAgents.Count, Is.GreaterThanOrEqualTo(2));

            for (int i = 0; i < hostTraffic.ActiveAgents.Count; i++)
            {
                TrafficVehicleAgent agent = hostTraffic.ActiveAgents[i];
                agent.State.Mode = TrafficAgentMode.Driving;
                agent.transform.position = new Vector3(1000f * i, 0f, 0f);
                agent.State.CurrentSpeedMps = 8f + i;
            }

            LanTrafficSnapshotDatagram snapshotBefore = hostTraffic.CaptureLanTrafficSnapshot(1u);
            Assert.That(snapshotBefore.Vehicles.Length, Is.EqualTo(hostTraffic.ActiveAgents.Count));
            byte secondSlotBefore = snapshotBefore.Vehicles[1].PoolIndex;
            TrafficVehicleAgent secondAgent = hostTraffic.ActiveAgents[1];
            Vector3 secondPosition = secondAgent.transform.position;
            TrafficVehicleAgent firstAgent = hostTraffic.ActiveAgents[0];
            int activeBefore = hostTraffic.ActiveAgents.Count;

            int cleared = hostTraffic.ClearVehiclesNearPosition(firstAgent.transform.position, 1f);
            Assert.That(cleared, Is.EqualTo(1));
            Assert.That(hostTraffic.ActiveAgents.Count, Is.EqualTo(activeBefore - 1));
            Assert.That(secondAgent.gameObject.activeSelf, Is.True, "El segundo agente no debe desaparecer.");

            LanTrafficSnapshotDatagram snapshotAfter = hostTraffic.CaptureLanTrafficSnapshot(2u);
            bool secondAgentFound = false;
            for (int i = 0; i < snapshotAfter.Vehicles.Length; i++)
            {
                LanTrafficVehiclePose pose = snapshotAfter.Vehicles[i];
                if (Vector3.Distance(new Vector3(pose.PosX, pose.PosY, pose.PosZ), secondPosition) > 0.01f)
                {
                    continue;
                }

                secondAgentFound = true;
                Assert.That(pose.PoolIndex, Is.EqualTo(secondSlotBefore),
                    "El segundo agente debe conservar su PoolIndex tras eliminar el primero.");
            }

            Assert.That(secondAgentFound, Is.True, "El segundo agente debe seguir en la instantanea del host.");

            // Cliente: una instantanea con Sequence <= LastSequence se descarta.
            TrafficSimulationManager staleClient = CreateTrafficManager(
                "LanTrafficStaleClient",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 0,
                randomSeed: 2030);
            staleClient.SetLanClientReplicationMode(true);
            staleClient.ApplyLanTrafficSnapshot(
                new LanTrafficSnapshotDatagram(5u, new[] { BuildTrafficPose(0, new Vector3(10f, 0f, 0f), 0f) }),
                0.05f);

            TrafficVehicleAgent staleAgent = GetReplicatedAgents(staleClient)[0];
            Assert.That(staleAgent, Is.Not.Null);
            Assert.That(Vector3.Distance(staleAgent.Rigidbody.position, new Vector3(10f, 0f, 0f)), Is.LessThan(1e-3f));

            staleClient.ApplyLanTrafficSnapshot(
                new LanTrafficSnapshotDatagram(5u, new[] { BuildTrafficPose(0, new Vector3(99f, 0f, 0f), 0f) }),
                0.05f);
            staleClient.ApplyLanTrafficSnapshot(
                new LanTrafficSnapshotDatagram(4u, new[] { BuildTrafficPose(0, new Vector3(-99f, 0f, 0f), 0f) }),
                0.05f);
            Assert.That(
                Vector3.Distance(staleAgent.Rigidbody.position, new Vector3(10f, 0f, 0f)),
                Is.LessThan(1e-3f),
                "Las instantaneas con secuencia repetida o anterior deben descartarse.");

            // Cliente: el dead-reckoning por fixed step acota la extrapolacion.
            TrafficSimulationManager interpClient = CreateTrafficManager(
                "LanTrafficInterpClient",
                graph,
                sedanPrefab,
                initialPrepopulateCount: 0,
                randomSeed: 2031);
            interpClient.SetLanClientReplicationMode(true);
            interpClient.ApplyLanTrafficSnapshot(
                new LanTrafficSnapshotDatagram(1u, new[] { BuildTrafficPose(0, Vector3.zero, 10f, 90f) }),
                0.02f);
            TrafficVehicleAgent interpAgent = GetReplicatedAgents(interpClient)[0];
            Assert.That(interpAgent, Is.Not.Null);

            interpClient.ApplyLanTrafficSnapshot(
                new LanTrafficSnapshotDatagram(2u, new[] { BuildTrafficPose(0, new Vector3(2f, 0f, 0f), 10f, 90f) }),
                0.02f);
            Assert.That(
                Vector3.Distance(interpAgent.Rigidbody.position, Vector3.zero),
                Is.LessThan(1e-3f),
                "Un paquete cercano no debe teletransportar el proxy.");

            interpClient.StepLanTrafficReplication(0.02f);
            float deadReckonedTargetX = 2f + (10f * 0.02f);
            float firstStepX = interpAgent.transform.position.x;
            Assert.That(firstStepX, Is.GreaterThan(2f + 0.01f),
                "El dead-reckoning debe adelantar el objetivo mas alla del ultimo paquete.");
            Assert.That(firstStepX, Is.EqualTo(deadReckonedTargetX).Within(1e-3f),
                "Sin simulacion fisica el proxy aplica el objetivo con un paso de dead-reckoning.");

            float maxX = firstStepX;
            for (int i = 0; i < 60; i++)
            {
                interpClient.StepLanTrafficReplication(0.02f);
                maxX = Mathf.Max(maxX, interpAgent.transform.position.x);
            }

            float deadReckoningCap = 2f + (10f * TrafficVehicleAgent.LanMaxExtrapolationSeconds);
            Assert.That(maxX, Is.LessThanOrEqualTo(deadReckoningCap + 0.01f),
                "El dead-reckoning no debe superar el maximo extrapolado.");
            Assert.That(maxX, Is.LessThanOrEqualTo(deadReckonedTargetX + 0.01f),
                "Cada paso de interpolacion debe permanecer acotado por el adelanto de un paso.");
        }

        [Test]
        public void LanStartCountdownBarrier_WaitsForHelpPanelAndSlowLoad_LocksClientLocalBus_AndStartsBothSimultaneously()
        {
            var readyEvent = new LanSessionEvent(
                LanSessionEventKind.CountdownReady,
                CoopPlayerSlot.Player2,
                0,
                0,
                0f,
                string.Empty);
            Assert.That(
                LanPacketCodec.TryDecodeSessionEvent(
                    LanPacketCodec.EncodeSessionEvent(readyEvent),
                    out LanSessionEvent decodedReady),
                Is.True);
            Assert.That(decodedReady.Kind, Is.EqualTo(LanSessionEventKind.CountdownReady));
            Assert.That(decodedReady.ActorSlot, Is.EqualTo(CoopPlayerSlot.Player2));

            var goEvent = new LanSessionEvent(
                LanSessionEventKind.CountdownGoSignal,
                CoopPlayerSlot.Player1,
                0,
                0,
                1.25f,
                string.Empty);
            Assert.That(
                LanPacketCodec.TryDecodeSessionEvent(
                    LanPacketCodec.EncodeSessionEvent(goEvent),
                    out LanSessionEvent decodedGo),
                Is.True);
            Assert.That(decodedGo.Kind, Is.EqualTo(LanSessionEventKind.CountdownGoSignal));
            Assert.That(decodedGo.ActorSlot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(decodedGo.FloatArg, Is.EqualTo(1.25f).Within(1e-6f));

            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            ShiftSessionController hostSession = CreateSession("LanStartHost", null, null, out _, out _, out _, out _, out _);
            ShiftSessionController clientSession = CreateSession("LanStartClient", null, null, out _, out _, out _, out _, out _);

            DrivingHUDController hostHud = CreateLanHudObject("LanStartHostHud");
            DrivingHUDController clientHud = CreateLanHudObject("LanStartClientHud");

            // Los prompts se crean antes que la ayuda para que el cliente no la auto-resuelva.
            StartShiftPromptUI hostPrompt = CreateLanPrompt("LanStartHostPrompt", hostSession);
            StartShiftPromptUI clientPrompt = CreateLanPrompt("LanStartClientPrompt", clientSession);

            CareerManager careerManager = CreateLanCareerManager("LanStartCareer");
            HelpPanelController hostHelp = CreateLanHelpPanelObject("LanStartHostHelp", careerManager);

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            BusInputReader hostLocalInput = hostSession.CoopRig.LocalBus.InputReader;
            BusInputReader clientLocalInput = clientSession.CoopRig.LocalBus.InputReader;
            Assert.That(hostLocalInput, Is.Not.Null);
            Assert.That(clientLocalInput, Is.Not.Null);

            ConfigureLanPrompt(hostPrompt, hostSession, hostLocalInput, hostHelp, hostHud);
            ConfigureLanPrompt(clientPrompt, clientSession, clientLocalInput, null, clientHud);

            hostSession.LanSynchronizer.Configure(hostSession, hostNet, null, hostHud, null, null, hostPrompt);
            clientSession.LanSynchronizer.Configure(clientSession, clientNet, null, clientHud, null, null, clientPrompt);

            // Host arranca con Panel_HelpModal abierto: no esta listo hasta cerrarla.
            hostPrompt.BeginCountdownForTest();
            Assert.That(hostHelp.IsVisible, Is.True);
            Assert.That(hostPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(hostPrompt.IsWaitingForLanCountdownSync, Is.False);
            Assert.That(hostLocalInput.IsInputLocked, Is.True);

            // El cliente es el ultimo manager creado, pero InitializeForTest conserva el host como Instance:
            // se apunta Instance al cliente para que el prompt resuelva el rol correcto sin ayuda.
            SetStaticInstanceForTest(clientNet);

            // Cliente cargado sin ayuda: queda esperando al anfitrion con el bus bloqueado.
            clientPrompt.BeginCountdownForTest();
            Assert.That(clientPrompt.IsWaitingForLanCountdownSync, Is.True);
            Assert.That(clientPrompt.IsLocalReadyForLanCountdown, Is.True);
            Assert.That(clientPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.NotInitialized));
            Assert.That(clientLocalInput.IsInputLocked, Is.True);
            Assert.That(clientHud.LanWaitingForStartOverlay, Is.Not.Null);
            Assert.That(clientHud.LanWaitingForStartOverlay.activeSelf, Is.True);
            Assert.That(clientHud.LanWaitingForStartText.text, Is.EqualTo("Esperando al anfitrión..."));

            // Aunque pase tiempo, la cuenta atras del cliente no avanza mientras espera.
            InvokePrivate(clientPrompt, "Update");
            Assert.That(clientPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.NotInitialized));
            Assert.That(clientPrompt.CurrentDisplayText, Is.Empty);

            // El CountdownReady del cliente llega antes de cerrar la ayuda: el host sigue esperando.
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);
            Assert.That(hostHelp.IsVisible, Is.True);
            Assert.That(hostPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(hostPrompt.IsWaitingForLanCountdownSync, Is.False);
            Assert.That(clientPrompt.IsWaitingForLanCountdownSync, Is.True);
            Assert.That(clientHud.LanWaitingForStartOverlay.activeSelf, Is.True);

            // Cerrar la ayuda libera el Go para ambos.
            hostHelp.CloseHelp();
            Assert.That(hostHelp.IsVisible, Is.False);

            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(hostPrompt.IsWaitingForLanCountdownSync, Is.False);
            Assert.That(clientPrompt.IsWaitingForLanCountdownSync, Is.False);
            Assert.That(hostPrompt.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(clientPrompt.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(clientHud.LanWaitingForStartOverlay.activeSelf, Is.False);

            int guard = 0;
            while ((hostPrompt.CurrentPhase != ShiftStartCountdownPhase.ShowingGo ||
                    clientPrompt.CurrentPhase != ShiftStartCountdownPhase.ShowingGo) &&
                   guard < 60)
            {
                hostPrompt.AdvanceCountdownForTest(0.1f);
                clientPrompt.AdvanceCountdownForTest(0.1f);
                guard++;
            }

            Assert.That(hostPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(clientPrompt.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(hostPrompt.CurrentDisplayText, Is.EqualTo("¡YA!"));
            Assert.That(clientPrompt.CurrentDisplayText, Is.EqualTo("¡YA!"));
            Assert.That(hostSession.IsShiftActive, Is.True, "El host debe iniciar la jornada al llegar a ¡YA!.");
            Assert.That(clientSession.IsShiftActive, Is.True, "El cliente debe iniciar la jornada al llegar a ¡YA!.");
            Assert.That(hostLocalInput.IsInputLocked, Is.False, "El bus local del host debe desbloquearse.");
            Assert.That(clientLocalInput.IsInputLocked, Is.False, "El bus local del cliente debe desbloquearse.");
        }

        // ------------------------------------------------------------------
        // Helpers de sesion y red
        // ------------------------------------------------------------------

        private ShiftSessionController CreateSession(
            string name,
            CareerState career,
            CareerManager careerManager,
            out BusController bus,
            out BusInputReader input,
            out BusDoorController door,
            out CameraFollow cameraFollow,
            out BusCosmeticsVisualizer cosmetics)
        {
            var busGo = Track(new GameObject(name + "_Bus", typeof(BoxCollider), typeof(Rigidbody)));
            input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            bus = busGo.AddComponent<BusController>();
            door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();
            var collision = busGo.AddComponent<BusCollisionMonitor>();
            cosmetics = busGo.AddComponent<BusCosmeticsVisualizer>();

            bus.InputReader = input;
            door.SetBusController(bus);
            door.SetInputReader(input);
            occupancy.SetBusController(bus);

            var cameraGo = Track(new GameObject(name + "_Camera"));
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            var sessionGo = Track(new GameObject(name + "_Session"));
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            SetPrivateField(session, "_cameraFollow", cameraFollow);
            session.Initialize(seed: 42, dailyEventId: "NONE", careerState: career);
            SetPrivateField(session, "_careerManager", careerManager);
            _sessions.Add(session);
            return session;
        }

        private LanNetworkSessionManager CreateManager(ILanTransport transport, Func<double> clock, string name)
        {
            var go = Track(new GameObject(name));
            var manager = go.AddComponent<LanNetworkSessionManager>();
            _managers.Add(manager);
            manager.InitializeForTest(transport, clock);
            return manager;
        }

        private void ConnectInMemoryPair(
            ManualClock clock,
            out LanNetworkSessionManager host,
            out LanNetworkSessionManager client,
            LanPlayerLoadoutDto hostLoadout,
            LanPlayerLoadoutDto guestLoadout)
        {
            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            host = CreateManager(hostTransport, clock.Read, "LanNetHost");
            client = CreateManager(clientTransport, clock.Read, "LanNetClient");

            Assert.That(
                host.StartHosting(
                    "HostLan",
                    hostLoadout,
                    321,
                    45,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: "4827"),
                Is.True);
            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig("127.0.0.1", "4827"),
                    "GuestLan",
                    guestLoadout),
                Is.True);

            host.TickNetwork(clock.Now);
            client.TickNetwork(clock.Now);

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
        }

        private static ShiftSchedule BuildSchedule() =>
            new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 30));

        private static LanPlayerLoadoutDto BuildLoadout(int baseLevel, string paintId, string accessoryId) =>
            new LanPlayerLoadoutDto(
                baseLevel,
                baseLevel + 1,
                baseLevel + 2,
                baseLevel + 3,
                baseLevel + 4,
                baseLevel + 5,
                paintId,
                accessoryId);

        private static LanLobbyStateSnapshot BuildLobbySnapshot(
            CoopPlayVariant role,
            LanPlayerLoadoutDto hostLoadout,
            LanPlayerLoadoutDto guestLoadout) =>
            new LanLobbyStateSnapshot(
                role == CoopPlayVariant.LanHost
                    ? LanLobbyPhase.HostingGuestConnected
                    : LanLobbyPhase.ClientConnectedWaitingHost,
                role,
                "127.0.0.1",
                "4827",
                "HostLan",
                "GuestLan",
                hostLoadout,
                guestLoadout,
                321,
                45,
                "NONE",
                480,
                750,
                LanRejectReason.None,
                LanDisconnectReason.None);

        private static LanBusPoseDatagram BuildPose(
            uint sequence,
            Vector3 position,
            float speedKmh,
            float steerAngle,
            byte gear,
            bool doorsOpen) =>
            new LanBusPoseDatagram(
                CoopPlayerSlot.Player2,
                sequence,
                position.x,
                position.y,
                position.z,
                0f,
                0f,
                0f,
                1f,
                speedKmh,
                steerAngle,
                gear,
                doorsOpen,
                false,
                true);

        private static Color ExpectedPaintColor(string paintId)
        {
            var catalog = CosmeticCatalog.CreateDefault();
            Assert.That(catalog.TryGetById(paintId, out CosmeticItemDefinition paint), Is.True);
            return new Color(
                paint.PrimaryColor.R,
                paint.PrimaryColor.G,
                paint.PrimaryColor.B,
                paint.PrimaryColor.A);
        }

        // ------------------------------------------------------------------
        // Helpers de trafico y UI
        // ------------------------------------------------------------------

        private TrafficSimulationManager CreateTrafficManager(
            string name,
            TrafficNetworkGraph graph,
            TrafficVehicleAgent sedanPrefab,
            int initialPrepopulateCount,
            int randomSeed)
        {
            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            asset.ApplyFromCoreGraph(graph);
            _assets.Add(asset);

            var anchorGo = Track(new GameObject(name + "_Anchor"));
            var anchor = anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
            anchor.SetNetworkAsset(asset);

            var busGo = Track(new GameObject(name + "_Bus"));
            BusController bus = busGo.AddComponent<BusController>();

            var poolGo = Track(new GameObject(name + "_Pool"));
            var managerGo = Track(new GameObject(name + "_Manager"));
            var manager = managerGo.AddComponent<TrafficSimulationManager>();
            manager.ConfigureForTest(
                networkAnchor: anchor,
                busController: bus,
                mainCamera: null,
                sedanPrefab: sedanPrefab,
                poolContainer: poolGo.transform,
                poolCapacity: 8,
                maxActiveVehicles: 4,
                targetActiveVehicles: initialPrepopulateCount,
                initialPrepopulateCount: initialPrepopulateCount,
                useFixedSeed: true,
                randomSeed: randomSeed);
            manager.InitializeSimulation();
            Assert.That(manager.IsInitialized, Is.True);
            return manager;
        }

        private static TrafficVehicleAgent[] GetReplicatedAgents(TrafficSimulationManager manager)
        {
            FieldInfo field = typeof(TrafficSimulationManager).GetField(
                "_lanReplicatedAgents",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (TrafficVehicleAgent[])field.GetValue(manager);
        }

        private ShiftSummaryUI CreateSummaryUi(
            ShiftSessionController session,
            out TMP_Text coopBreakdownText,
            out TMP_Text earningsText)
        {
            var summaryGo = Track(new GameObject("LanFinishedSummary"));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_LanFinishedSummary", typeof(RectTransform)));
            GameObject ticket = Track(new GameObject("Card_LanFinishedSummary", typeof(RectTransform)));
            ticket.transform.SetParent(panel.transform, false);

            TMP_Text passengersText = CreateText("Text_Passengers", ticket.transform);
            TMP_Text passengersBigText = CreateText("Text_PassengersBig", ticket.transform);
            TMP_Text stressSummaryText = CreateText("Text_StressSummary", ticket.transform);
            TMP_Text stressValueText = CreateText("Text_StressValue", ticket.transform);
            TMP_Text redZoneValueText = CreateText("Text_RedZoneValue", ticket.transform);
            coopBreakdownText = CreateText("Text_CoopBreakdown", ticket.transform);
            earningsText = CreateText("Text_Earnings", ticket.transform);

            var continueGo = Track(new GameObject("Button_Continue", typeof(RectTransform), typeof(Image), typeof(Button)));
            continueGo.transform.SetParent(panel.transform, false);
            Button continueButton = continueGo.GetComponent<Button>();

            summary.SetReferences(session, panel, null, passengersText, null, null, continueButton, null);
            SetPrivateField(summary, "_passengersBigText", passengersBigText);
            SetPrivateField(summary, "_stressSummaryText", stressSummaryText);
            SetPrivateField(summary, "_stressValueText", stressValueText);
            SetPrivateField(summary, "_redZoneValueText", redZoneValueText);
            SetPrivateField(summary, "_coopBreakdownText", coopBreakdownText);
            SetPrivateField(summary, "_earningsValueText", earningsText);
            SetPrivateField(summary, "_continueSceneName", "LanSync_NonexistentScene");
            return summary;
        }

        private static TMP_Text CreateText(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<TextMeshProUGUI>();
        }

        // ------------------------------------------------------------------
        // Helpers de peatones LAN y barrera de cuenta atras
        // ------------------------------------------------------------------

        private CrossingPedestrianController CreateCrossingPedestrian(string name, ShiftSessionController session)
        {
            var pedGo = Track(new GameObject(name, typeof(CapsuleCollider)));
            var ped = pedGo.AddComponent<CrossingPedestrianController>();
            ped.StartSingleCrossing(
                session,
                new Vector3(-4f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                startAtOppositeCurb: false,
                waitAtCurbSeconds: 0.0);
            ped.AdvanceStep(0.05f);
            return ped;
        }

        private static int ReadPlayer2IncidentCount(ShiftSessionController session)
        {
            object state = GetPrivateField(session, "_player2State");
            Assert.That(state, Is.Not.Null);
            return (int)GetObjectField(state, "IncidentsCount");
        }

        private static object GetObjectField(object target, string fieldName)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "No se encontro el campo '" + fieldName + "' en " + target.GetType().Name + ".");
            return field.GetValue(target);
        }

        private CrosswalkZone CreateLanCrosswalkZone(ShiftSessionController session)
        {
            var zoneGo = Track(new GameObject("Crosswalk_LanDeterminism"));
            zoneGo.transform.position = Vector3.zero;
            var zone = zoneGo.AddComponent<CrosswalkZone>();
            zone.Configure(
                new Vector3(-4f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                useLocalOffsets: true,
                pedestrianCount: 1,
                startAtOppositeCurb: false,
                sessionController: session);
            zone.ConfigureWaves(
                useWaves: true,
                minWaveSize: 1,
                maxWaveSize: 3,
                useFixedSeed: false);
            zone.SpawnPedestrians();
            zone.ReseedForLanSession(2024);
            return zone;
        }

        private static void AssertCrosswalkWavesIdentical(
            CrosswalkZone first,
            CrosswalkZone second,
            float stepSeconds,
            int maxSteps)
        {
            int steps = 0;
            while (steps < maxSteps &&
                   (first.ActivePedestrianCount == 0 || second.ActivePedestrianCount == 0))
            {
                first.AdvanceWaveStep(stepSeconds);
                second.AdvanceWaveStep(stepSeconds);
                steps++;
            }

            Assert.That(first.ActivePedestrianCount, Is.GreaterThan(0),
                "La zona LAN debe llegar a lanzar una oleada.");
            Assert.That(second.ActivePedestrianCount, Is.EqualTo(first.ActivePedestrianCount));
            Assert.That(second.IsWaveActive, Is.EqualTo(first.IsWaveActive));
            Assert.That(second.SpawnedPedestrians.Count, Is.EqualTo(first.SpawnedPedestrians.Count));

            for (int i = 0; i < first.SpawnedPedestrians.Count; i++)
            {
                CrossingPedestrianController firstPed = first.SpawnedPedestrians[i];
                CrossingPedestrianController secondPed = second.SpawnedPedestrians[i];
                Assert.That(secondPed, Is.Not.Null);
                Assert.That(secondPed.gameObject.activeSelf, Is.EqualTo(firstPed.gameObject.activeSelf));
                if (!firstPed.gameObject.activeSelf)
                {
                    continue;
                }

                Assert.That(Vector3.Distance(firstPed.StartPoint, secondPed.StartPoint), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(firstPed.EndPoint, secondPed.EndPoint), Is.LessThan(1e-4f));
                Assert.That(secondPed.CurrentPhase, Is.EqualTo(firstPed.CurrentPhase));
            }
        }

        private static LanTrafficVehiclePose BuildTrafficPose(
            byte poolIndex,
            Vector3 position,
            float speedMps,
            float yawDegrees = 0f) =>
            new LanTrafficVehiclePose(
                poolIndex,
                0x01,
                position.x,
                position.y,
                position.z,
                yawDegrees,
                0f,
                speedMps);

        private DrivingHUDController CreateLanHudObject(string name)
        {
            var hudGo = Track(new GameObject(name, typeof(RectTransform)));
            return hudGo.AddComponent<DrivingHUDController>();
        }

        private DrivingHUDController CreateLanStopVoiceHud(
            string name,
            ShiftSessionController session,
            out LedDotMatrixDisplay ledDisplay)
        {
            var hudGo = Track(new GameObject(name, typeof(RectTransform)));
            var hud = hudGo.AddComponent<DrivingHUDController>();

            TMP_Text nextStopText = CreateText(name + "_NextStop", hudGo.transform);

            var ledGo = Track(new GameObject(name + "_Led", typeof(RectTransform), typeof(Image)));
            ledGo.transform.SetParent(hudGo.transform, false);
            TMP_Text ledText = CreateText(name + "_LedText", ledGo.transform);
            ledDisplay = ledGo.AddComponent<LedDotMatrixDisplay>();
            ledDisplay.ConfigureReferences(null, ledText);

            SetPrivateField(hud, "_sessionController", session);
            SetPrivateField(hud, "_nextStopText", nextStopText);
            SetPrivateField(hud, "_nextStopLedDisplay", ledDisplay);
            return hud;
        }

        private StopZoneTrigger CreateStopZoneTrigger(int stopIndex)
        {
            var zoneGo = Track(new GameObject("LanStopVoiceZone_" + stopIndex, typeof(BoxCollider)));
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(stopIndex, "LC-01", "Cánovas");
            return trigger;
        }

        private static void SetPlayerActiveStopTrigger(
            ShiftSessionController session,
            CoopPlayerSlot slot,
            StopZoneTrigger trigger)
        {
            object state = GetPrivateField(
                session,
                slot == CoopPlayerSlot.Player1 ? "_player1State" : "_player2State");
            Assert.That(state, Is.Not.Null);

            FieldInfo activeStopField = state.GetType().GetField(
                "ActiveStopTrigger",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(activeStopField, Is.Not.Null,
                "No se encontro CoopPlayerRuntimeState.ActiveStopTrigger.");
            activeStopField.SetValue(state, trigger);
        }

        private StartShiftPromptUI CreateLanPrompt(string name, ShiftSessionController session)
        {
            var countdownPanel = Track(new GameObject(name + "_CountdownPanel", typeof(RectTransform), typeof(Image)));
            countdownPanel.SetActive(false);
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            TMP_Text countdownText = CreateText(name + "_CountdownText", countdownPanel.transform);

            var promptGo = Track(new GameObject(name));
            var prompt = promptGo.AddComponent<StartShiftPromptUI>();
            prompt.SetReferences(
                sessionController: session,
                promptPanel: null,
                promptText: null,
                startButton: null,
                cameraFollow: session != null ? session.CameraFollow : null,
                dailyEventText: null,
                helpPanelController: null,
                busInputReader: null,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownGroup,
                countdownText: countdownText);
            return prompt;
        }

        private CareerManager CreateLanCareerManager(string name)
        {
            var careerGo = Track(new GameObject(name));
            var manager = careerGo.AddComponent<CareerManager>();
            manager.Initialize(new InMemorySaveGameRepository());
            return manager;
        }

        private HelpPanelController CreateLanHelpPanelObject(string name, CareerManager careerManager)
        {
            var root = Track(new GameObject(name));
            var helpPanel = Track(new GameObject("Panel_HelpModal", typeof(RectTransform), typeof(Image)));
            helpPanel.transform.SetParent(root.transform, false);

            var repository = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repository.SaveSettings(settings);

            var help = root.AddComponent<HelpPanelController>();
            help.SetReferences(
                helpPanel,
                scrollRect: null,
                backButton: null,
                startShiftButton: null,
                footerContainer: null,
                dontShowAgainToggle: null,
                careerManager: careerManager,
                fallbackRepository: repository);
            return help;
        }

        private void ConfigureLanPrompt(
            StartShiftPromptUI prompt,
            ShiftSessionController session,
            BusInputReader localInput,
            HelpPanelController help,
            DrivingHUDController hud)
        {
            prompt.SetReferences(
                sessionController: session,
                promptPanel: null,
                promptText: null,
                startButton: null,
                cameraFollow: session.CameraFollow,
                dailyEventText: null,
                helpPanelController: help,
                busInputReader: localInput,
                countdownPanel: prompt.CountdownPanel,
                countdownCanvasGroup: prompt.CountdownCanvasGroup,
                countdownText: prompt.CountdownText);

            SetPrivateField(prompt, "_hudController", hud);
            if (help == null)
            {
                SetPrivateField(prompt, "_helpPanelController", null);
            }
        }

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------

        private GameObject Track(GameObject go)
        {
            _objects.Add(go);
            return go;
        }

        private static readonly FieldInfo LanInstanceBackingField = typeof(LanNetworkSessionManager).GetField(
            "<Instance>k__BackingField",
            BindingFlags.NonPublic | BindingFlags.Static);

        private static void SetStaticInstanceForTest(LanNetworkSessionManager manager)
        {
            Assert.That(LanInstanceBackingField, Is.Not.Null);
            LanInstanceBackingField.SetValue(null, manager);
        }

        private static void ClearStaticInstanceForTest()
        {
            LanInstanceBackingField?.SetValue(null, null);
        }

        private static void ClearStaticInstanceIfMatches(LanNetworkSessionManager manager)
        {
            if (LanInstanceBackingField == null || manager == null)
            {
                return;
            }

            if (ReferenceEquals(LanInstanceBackingField.GetValue(null), manager))
            {
                LanInstanceBackingField.SetValue(null, null);
            }
        }

        private void DestroyTrackedCoopRigClones()
        {
            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                ShiftSessionController session = _sessions[i];
                if (session == null || session.CoopRig == null)
                {
                    continue;
                }

                BusController player2Bus = session.CoopRig.Player2Bus;
                if (player2Bus != null && player2Bus != session.BusController)
                {
                    Object.DestroyImmediate(player2Bus.gameObject);
                }

                CameraFollow player2Camera = session.CoopRig.Player2Camera;
                if (player2Camera != null && (session.CameraFollow == null || player2Camera != session.CameraFollow))
                {
                    Object.DestroyImmediate(player2Camera.gameObject);
                }
            }

            _sessions.Clear();
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "No se encontro el campo '" + fieldName + "' en " + target.GetType().Name + ".");
            field.SetValue(target, value);
        }

        private static object GetPrivateField(object target, string fieldName)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "No se encontro el campo '" + fieldName + "' en " + target.GetType().Name + ".");
            return field.GetValue(target);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            Assert.That(target, Is.Not.Null);
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "No se encontro el metodo '" + methodName + "' en " + target.GetType().Name + ".");
            method.Invoke(target, args);
        }

        private static Vector3 InvokeStaticVector3(MethodInfo method, params object[] args)
        {
            Assert.That(method, Is.Not.Null);
            object result = method.Invoke(null, args);
            Assert.That(result, Is.Not.Null);
            return (Vector3)result;
        }

        private sealed class ManualClock
        {
            public double Now;

            public double Read() => Now;
        }
    }
}
