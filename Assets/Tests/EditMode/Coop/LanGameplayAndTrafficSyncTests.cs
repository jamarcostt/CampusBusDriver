using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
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
                        agent.transform.position,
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

        private sealed class ManualClock
        {
            public double Now;

            public double Read() => Now;
        }
    }
}
