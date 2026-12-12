using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Validacion end-to-end del modo cooperativo por red local. Cubre el flujo completo
    /// lobby -> handshake -> jornada -> pausa remota -> cierre autoritativo, el intercambio real
    /// por sockets en loopback, la desconexion inesperada en ambos roles y el aislamiento de
    /// las variantes individual y pantalla dividida tras una sesion LAN.
    /// </summary>
    [TestFixture]
    public sealed class LanEndToEndIntegrationTests
    {
        private const string Loopback = "127.0.0.1";
        private const string HostPin = "4321";
        private const int SocketMinPort = 18877;
        private const int SocketMaxPort = 18889;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Object> _assets = new List<Object>();
        private readonly List<LanNetworkSessionManager> _managers = new List<LanNetworkSessionManager>();
        private readonly List<ILanTransport> _transports = new List<ILanTransport>();
        private readonly List<ShiftSessionController> _sessions = new List<ShiftSessionController>();
        private readonly List<Gamepad> _gamepads = new List<Gamepad>();
        private readonly List<string> _tempDirectories = new List<string>();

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

            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                DestroySessionRigClones(_sessions[i]);
            }

            _sessions.Clear();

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
            ClearStaticInstance();

            for (int i = _transports.Count - 1; i >= 0; i--)
            {
                try
                {
                    _transports[i]?.Dispose();
                }
                catch (Exception)
                {
                }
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

            for (int i = _gamepads.Count - 1; i >= 0; i--)
            {
                if (_gamepads[i] != null && _gamepads[i].added)
                {
                    InputSystem.RemoveDevice(_gamepads[i]);
                }
            }

            _gamepads.Clear();

            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                try
                {
                    if (System.IO.Directory.Exists(_tempDirectories[i]))
                    {
                        System.IO.Directory.Delete(_tempDirectories[i], recursive: true);
                    }
                }
                catch (Exception)
                {
                }
            }

            _tempDirectories.Clear();

            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
        }

        // ------------------------------------------------------------------
        // Escenario 1: Lobby -> Handshake -> Jornada -> Pausa -> Cierre
        // ------------------------------------------------------------------

        [Test]
        public void FullLanFlow_LobbyHandshakeShiftRemotePauseAndAuthoritativeFinish()
        {
            var clock = new ManualClock();
            LanPair pair = CreateManagerPair(clock);

            CareerManager hostCareerManager = CreateCareerManager("LanE2E_HostCareer");
            CareerState hostCareer = hostCareerManager.CreateProfile("lan_e2e_host", "Conductor Host", baseSeed: 321);

            CareerManager guestCareerManager = CreateCareerManager("LanE2E_GuestCareer");
            CareerState guestCareer = guestCareerManager.CreateProfile("lan_e2e_guest", "Conductor Guest", baseSeed: 654);
            ConfigureGuestCareer(guestCareer);

            LanPlayerLoadoutDto guestLoadout = LanPlayerLoadoutDto.FromSnapshots(
                guestCareer.Economy.Upgrades.Snapshot,
                guestCareer.Economy.Cosmetics.Snapshot);

            // Host abre la sala con IP y PIN de cuatro digitos mediante el controlador de lobby.
            var lobbyGo = Track(new GameObject("LanE2E_HostLobby"));
            var lobbyPanel = new GameObject("Panel_LanLobbyModal", typeof(RectTransform));
            lobbyPanel.transform.SetParent(lobbyGo.transform, false);
            LanLobbyMenuController hostLobby = lobbyGo.AddComponent<LanLobbyMenuController>();
            hostLobby.SetNetworkSessionManagerForTest(pair.Host);
            hostLobby.SetLocalIpProviderForTest(() => Loopback);
            hostLobby.SetExplicitHostPinForTest(HostPin);
            hostLobby.SetLaunchCallbacks(
                () => { },
                variant => hostCareerManager.SetPendingCoopVariant(variant),
                () => { });

            hostLobby.OpenHostLobby(hostCareerManager);

            Assert.That(hostLobby.IsLobbyOpen, Is.True);
            Assert.That(hostLobby.HostIp, Is.EqualTo(Loopback));
            Assert.That(hostLobby.HostPin.Length, Is.EqualTo(4));
            Assert.That(LanPinGenerator.IsValidPin(hostLobby.HostPin), Is.True);
            Assert.That(pair.Host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            // Cliente se une con un equipamiento distinto al del host.
            Assert.That(
                pair.Client.JoinRoom(
                    new LanConnectionConfig(Loopback, hostLobby.HostPin),
                    "Guest Lan E2E",
                    guestLoadout),
                Is.True);
            pair.Host.TickNetwork(clock.Now);
            pair.Client.TickNetwork(clock.Now);

            Assert.That(pair.Host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(pair.Client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));

            LanPlayerLoadoutDto hostLoadout = pair.Host.LobbyState.HostLoadout;
            Assert.That(hostLoadout.BusPaintId, Is.Not.EqualTo(guestLoadout.BusPaintId),
                "El equipamiento del invitado debe diferir del host.");

            pair.Client.OnStartShiftReceived += _ =>
                guestCareerManager.SetPendingCoopVariant(CoopPlayVariant.LanClient);

            hostLobby.HandleHostStartShiftClicked();
            pair.Client.TickNetwork(clock.Now);

            Assert.That(hostCareerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.LanHost));
            Assert.That(guestCareerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.LanClient));
            Assert.That(pair.Host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));
            Assert.That(pair.Client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));

            // Host: rig LAN con proxy remoto y cosmeticos del invitado.
            ShiftSessionController hostSession = CreateSession(
                "LanE2E_Host",
                hostCareer,
                hostCareerManager,
                out BusController hostBus,
                out CameraFollow hostCamera,
                out _,
                out _);
            LanHud hostHud = CreateLanHud("LanE2E_HostHud", hostSession, hostBus);
            PauseMenuController hostPause = CreatePauseRig("LanE2E_HostPause");
            ShiftSummaryUI hostSummary = CreateSummary(
                "LanE2E_HostSummary",
                hostSession,
                out Button hostContinue,
                out TMP_Text hostBreakdown);
            Assert.That(hostContinue, Is.Not.Null);
            Assert.That(hostBreakdown, Is.Not.Null);

            Assert.That(
                hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, pair.Host.LobbyState, pair.Host),
                Is.True);
            Assert.That(hostSession.IsLanMode, Is.True);

            CoopRuntimeRig hostRig = hostSession.CoopRig;
            Assert.That(hostRig, Is.Not.Null);
            Assert.That(hostRig.LocalPlayerSlot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(hostRig.Player1Bus, Is.SameAs(hostBus));
            Assert.That(hostRig.Player2Bus, Is.Not.Null);
            Assert.That(hostRig.Player2Bus.IsRemoteProxy, Is.True);
            Assert.That(hostRig.Player2CosmeticsVisualizer, Is.Not.Null);
            Assert.That(
                hostRig.Player2CosmeticsVisualizer.AppliedPaintId,
                Is.EqualTo(guestLoadout.BusPaintId),
                "El host debe aplicar la pintura del invitado al proxy Bus_P2.");
            Assert.That(
                hostRig.Player2CosmeticsVisualizer.AppliedAccessoryId,
                Is.EqualTo(guestLoadout.BusAccessoryId));

            Assert.That(hostHud.Hud.TrySetupLanCoopHudLayout(CoopPlayerSlot.Player1), Is.True);
            Assert.That(hostHud.Hud.IsLanHudLayoutActive, Is.True);
            Assert.That(hostHud.Hud.IsCoopLayoutActive, Is.False);
            Assert.That(hostHud.Minimap.LanPartnerBlip, Is.Not.Null);
            Assert.That(hostHud.Minimap.LanPartnerBlip.gameObject.activeSelf, Is.True);
            Assert.That(hostHud.Minimap.TargetTransform, Is.SameAs(hostBus.transform));

            hostHud.Root.SetActive(false);
            hostPause.gameObject.SetActive(false);
            hostSummary.gameObject.SetActive(false);

            // Cliente: Bus_P2 fisico con sus mejoras/cosmeticos y camara fullscreen.
            ShiftSessionController clientSession = CreateSession(
                "LanE2E_Client",
                guestCareer,
                guestCareerManager,
                out BusController clientBus,
                out CameraFollow clientCamera,
                out _,
                out _);
            LanHud clientHud = CreateLanHud("LanE2E_ClientHud", clientSession, clientBus);
            PauseMenuController clientPause = CreatePauseRig("LanE2E_ClientPause");
            ShiftSummaryUI clientSummary = CreateSummary(
                "LanE2E_ClientSummary",
                clientSession,
                out Button clientContinue,
                out TMP_Text clientBreakdown);
            Assert.That(clientContinue, Is.Not.Null);
            Assert.That(clientBreakdown, Is.Not.Null);

            Assert.That(
                clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, pair.Client.LobbyState, pair.Client),
                Is.True);
            Assert.That(clientSession.IsLanMode, Is.True);

            CoopRuntimeRig clientRig = clientSession.CoopRig;
            Assert.That(clientRig, Is.Not.Null);
            Assert.That(clientRig.LocalPlayerSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(clientRig.LocalBus, Is.SameAs(clientRig.Player2Bus));
            Assert.That(clientRig.Player2Bus.IsRemoteProxy, Is.False,
                "El Bus_P2 del cliente debe ser fisico y local.");
            Assert.That(clientRig.Player1Bus.IsRemoteProxy, Is.True);

            string localPaint = guestCareer.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint);
            string localAccessory = guestCareer.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory);
            Assert.That(clientRig.Player2CosmeticsVisualizer.AppliedPaintId, Is.EqualTo(localPaint));
            Assert.That(clientRig.Player2CosmeticsVisualizer.AppliedAccessoryId, Is.EqualTo(localAccessory));
            Assert.That(
                clientRig.Player1CosmeticsVisualizer.AppliedPaintId,
                Is.EqualTo(pair.Client.LobbyState.HostLoadout.BusPaintId));
            Assert.That(
                clientRig.Player2OccupancyDynamics.UpgradeModifiers.AccelerationMultiplier,
                Is.EqualTo(clientSession.ActiveUpgradeModifiers.AccelerationMultiplier).Within(1e-9),
                "El Bus_P2 del cliente debe usar las mejoras locales.");

            var clientCameraComponent = clientCamera.GetComponent<UnityEngine.Camera>();
            Assert.That(clientCameraComponent, Is.Not.Null);
            Assert.That(clientCameraComponent.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)),
                "El cliente debe usar una unica camara fullscreen.");
            Assert.That(clientCamera.Target, Is.SameAs(clientRig.Player2Bus.transform));

            Assert.That(clientHud.Hud.TrySetupLanCoopHudLayout(CoopPlayerSlot.Player2), Is.True);
            Assert.That(clientHud.Hud.IsLanHudLayoutActive, Is.True);
            Assert.That(clientHud.Hud.LanLocalSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(clientHud.Minimap.LanPartnerBlip, Is.Not.Null);
            Assert.That(clientHud.Minimap.LanPartnerBlip.gameObject.activeSelf, Is.True);
            Assert.That(clientHud.Minimap.TargetTransform, Is.SameAs(clientRig.Player2Bus.transform));

            // Sincronizacion de poses a 25 Hz y HUD autoritativo en ambos sentidos.
            hostBus.transform.position = new Vector3(10f, 0f, 20f);
            clientRig.LocalBus.transform.position = new Vector3(30f, 0f, 40f);

            Assert.That(hostSession.LanSynchronizer, Is.Not.Null);
            Assert.That(clientSession.LanSynchronizer, Is.Not.Null);

            hostSession.LanSynchronizer.TickSync(0.1f);
            clock.Now += 0.1;
            pair.Client.TickNetwork(clock.Now);

            clientSession.LanSynchronizer.TickSync(0.1f);
            clock.Now += 0.1;
            pair.Host.TickNetwork(clock.Now);

            Assert.That(clientRig.RemoteBusInterpolator, Is.Not.Null);
            Assert.That(clientRig.RemoteBusInterpolator.HasReceivedPose, Is.True);
            Assert.That(
                Vector3.Distance(clientRig.RemoteBusInterpolator.TargetPosition, hostBus.transform.position),
                Is.LessThan(0.01f));

            Assert.That(hostRig.RemoteBusInterpolator, Is.Not.Null);
            Assert.That(hostRig.RemoteBusInterpolator.HasReceivedPose, Is.True);
            Assert.That(
                Vector3.Distance(hostRig.RemoteBusInterpolator.TargetPosition, clientRig.LocalBus.transform.position),
                Is.LessThan(0.01f));

            string expectedStops =
                "P1: " + hostSession.GetPlayerRemainingStops(CoopPlayerSlot.Player1) +
                " | P2: " + hostSession.GetPlayerRemainingStops(CoopPlayerSlot.Player2);
            Assert.That(clientSession.RemainingStopsDisplayText, Is.EqualTo(expectedStops),
                "El HUD del cliente debe reflejar la sincronizacion P1/P2 del host.");

            // Pausa remota autoritativa: el host pausa y el cliente queda bloqueado.
            hostPause.Pause();
            clock.Now += 0.1;
            pair.Client.TickNetwork(clock.Now);

            Assert.That(clientPause.IsLanPauseMode, Is.True);
            Assert.That(clientPause.IsRemoteLanPaused, Is.True);
            Assert.That(clientPause.IsPaused, Is.True);
            Assert.That(clientPause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(clientHud.Hud.LanRemotePauseOverlay, Is.Not.Null);
            Assert.That(clientHud.Hud.LanRemotePauseOverlay.activeSelf, Is.True);
            Assert.That(clientHud.Hud.LanRemotePauseText.text, Is.EqualTo("Pausado por Jugador 1"));

            hostPause.Resume();
            clock.Now += 0.1;
            pair.Client.TickNetwork(clock.Now);

            Assert.That(clientPause.IsRemoteLanPaused, Is.False);
            Assert.That(clientPause.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(clientHud.Hud.LanRemotePauseOverlay.activeSelf, Is.False);

            // Cierre autoritativo: el host avanza su calendario y el cliente no.
            int hostShiftBefore = hostCareer.Calendar.CurrentShiftNumber;
            int guestShiftBefore = guestCareer.Calendar.CurrentShiftNumber;
            double guestWalletBefore = guestCareer.Economy.Wallet.Balance;

            InvokePrivate(hostSession, "HandleCooperativeClockFinished");
            Assert.That(hostCareer.Calendar.CurrentShiftNumber, Is.EqualTo(hostShiftBefore + 1),
                "El host debe avanzar exactamente una jornada de su CareerState.");

            var player1Stats = new CoopPlayerShiftStats(CoopPlayerSlot.Player1, 7, 2, 1, false, 5);
            var player2Stats = new CoopPlayerShiftStats(CoopPlayerSlot.Player2, 5, 0, 3, false, 8);
            var breakdown = new CoopShiftBreakdown(true, player1Stats, player2Stats, 20);
            var payload = new LanShiftFinishedPayload(false, true, 150, 3, 72.5, 12.0, 1.0, breakdown);

            pair.Host.SendShiftFinished(payload);
            clock.Now += 0.1;
            pair.Client.TickNetwork(clock.Now);

            Assert.That(clientSession.HasLanAuthoritativeFinish, Is.True);
            Assert.That(clientSummary.IsVisible, Is.True);
            Assert.That(clientSummary.CoopBreakdownText, Is.Not.Null);
            Assert.That(clientSummary.CoopBreakdownText.text, Does.Contain("P1: 7 pas. (+2 extra) \u00B7 1 inc."));
            Assert.That(clientSummary.CoopBreakdownText.text, Does.Contain("P2: 5 pas. (+0 extra) \u00B7 3 inc."));
            Assert.That(clientSession.LastCoopBreakdown.TotalTransported, Is.EqualTo(12));

            Assert.That(guestCareer.Calendar.CurrentShiftNumber, Is.EqualTo(guestShiftBefore),
                "El cliente no debe avanzar su calendario con el resumen autoritativo.");
            Assert.That(guestCareer.Economy.Wallet.Balance, Is.EqualTo(guestWalletBefore).Within(1e-9),
                "El cliente no debe modificar su monedero con el resumen autoritativo.");

            // Continuar: desconecta la sesion y limpia la variante pendiente.
            SetStaticInstance(pair.Client);
            bool previousIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            try
            {
                clientContinue.onClick.Invoke();
            }
            catch (Exception)
            {
                // La escena de continuacion es inexistente en EditMode; el estado ya se limpio.
            }
            finally
            {
                LogAssert.ignoreFailingMessages = previousIgnore;
            }

            Assert.That(guestCareerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.None));
            Assert.That(pair.Client.IsLanActive, Is.False);
        }

        // ------------------------------------------------------------------
        // Escenario 2: Loopback por sockets reales
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator LoopbackSockets_RealHandshakeStartShiftPoseAndHudExchange()
        {
            var realClock = new StopwatchClock();
            Func<double> clock = realClock.Read;

            LanNetworkSessionManager host = CreateManager(CreateSocketTransport(), clock, "LanE2E_SocketHost");
            LanNetworkSessionManager client = CreateManager(CreateSocketTransport(), clock, "LanE2E_SocketClient");

            Assert.That(
                TryStartHosting(host, "HostSockets", BuildLoadout(1), SocketMinPort, out int tcpPort, out int udpPort, out int discoveryPort),
                Is.True,
                "El host debe abrir la sala en loopback.");
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig(Loopback, HostPin, tcpPort, udpPort, discoveryPort),
                    "GuestSockets",
                    BuildLoadout(2)),
                Is.True);

            int clientStartEvents = 0;
            client.OnStartShiftReceived += _ => clientStartEvents++;

            LanBusPoseDatagram receivedPose = default;
            int poseEvents = 0;
            host.OnBusPoseReceived += pose =>
            {
                receivedPose = pose;
                poseEvents++;
            };

            LanHudSyncDatagram receivedHud = default;
            int hudEvents = 0;
            host.OnHudSyncReceived += sync =>
            {
                receivedHud = sync;
                hudEvents++;
            };

            var handshake = Stopwatch.StartNew();
            while (handshake.Elapsed.TotalSeconds < 2.0 &&
                   !(host.LobbyState.Phase == LanLobbyPhase.HostingGuestConnected &&
                     client.LobbyState.Phase == LanLobbyPhase.ClientConnectedWaitingHost))
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));

            Assert.That(host.HostRequestStartShift(1.5), Is.True);

            var startWait = Stopwatch.StartNew();
            while (startWait.Elapsed.TotalSeconds < 2.0 &&
                   !(clientStartEvents > 0 && client.LobbyState.Phase == LanLobbyPhase.StartingShift))
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(clientStartEvents, Is.EqualTo(1), "El cliente debe recibir StartShift por TCP.");
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));

            var pose = new LanBusPoseDatagram(
                CoopPlayerSlot.Player2,
                42u,
                1.25f,
                0.5f,
                -3.75f,
                0.1f,
                0.2f,
                0.3f,
                0.9f,
                48.5f,
                6.5f,
                2,
                true,
                false,
                true);
            client.SendBusPose(pose);

            var poseWait = Stopwatch.StartNew();
            while (poseWait.Elapsed.TotalSeconds < 2.0 && poseEvents == 0)
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(poseEvents, Is.GreaterThanOrEqualTo(1), "El host debe recibir la pose por UDP.");
            Assert.That(receivedPose.Slot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(receivedPose.Sequence, Is.EqualTo(42u));
            Assert.That(receivedPose.SpeedKmh, Is.EqualTo(48.5f));
            Assert.That(receivedPose.DoorsOpen, Is.True);

            var hudSync = new LanHudSyncDatagram(
                3u,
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
            client.SendHudSync(hudSync);

            var hudWait = Stopwatch.StartNew();
            while (hudWait.Elapsed.TotalSeconds < 2.0 && hudEvents == 0)
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(hudEvents, Is.GreaterThanOrEqualTo(1), "El host debe recibir la sincronizacion HUD por UDP.");
            Assert.That(receivedHud.Sequence, Is.EqualTo(3u));
            Assert.That(receivedHud.P1RemainingStops, Is.EqualTo((byte)5));
            Assert.That(receivedHud.P2RemainingStops, Is.EqualTo((byte)8));

            host.DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            client.DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            Assert.That(host.IsLanActive, Is.False);
            Assert.That(client.IsLanActive, Is.False);
        }

        // ------------------------------------------------------------------
        // Escenario 3a: Desconexion inesperada del host (vista cliente)
        // ------------------------------------------------------------------

        [Test]
        public void UnexpectedDisconnect_Client_ShowsHostLostOverlayFreezesTimeAndKeepsCalendar()
        {
            var clock = new ManualClock();
            LanPair pair = ConnectInMemoryPair(clock, BuildLoadout(1), BuildLoadout(2));

            CareerState hostCareer = CareerState.CreateNew("lan_e2e_drop_host", "Host Drop", baseSeed: 321);
            CareerState clientCareer = CareerState.CreateNew("lan_e2e_drop_client", "Client Drop", baseSeed: 654);
            int hostShiftBefore = hostCareer.Calendar.CurrentShiftNumber;
            int clientShiftBefore = clientCareer.Calendar.CurrentShiftNumber;

            ShiftSessionController hostSession = CreateSession(
                "DropClient_Host",
                hostCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController hostHud = CreateMinimalHud("DropClient_HostHud");

            Assert.That(
                hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, pair.Host.LobbyState, pair.Host),
                Is.True);
            hostHud.gameObject.SetActive(false);

            ShiftSessionController clientSession = CreateSession(
                "DropClient_Client",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController clientHud = CreateMinimalHud("DropClient_ClientHud");

            Assert.That(
                clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, pair.Client.LobbyState, pair.Client),
                Is.True);

            pair.HostTransport.SimulateTransportDrop();
            InvokePrivate(pair.Client, "HandleTransportDisconnected", LanDisconnectReason.RemoteDisconnected);

            Assert.That(pair.Client.IsLanActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(clientHud.LanDisconnectOverlay, Is.Not.Null);
            Assert.That(clientHud.LanDisconnectOverlay.activeSelf, Is.True);
            Assert.That(clientHud.LanDisconnectMessageText.text, Is.EqualTo("Conexión perdida con el anfitrión"));
            Assert.That(hostCareer.Calendar.CurrentShiftNumber, Is.EqualTo(hostShiftBefore));
            Assert.That(clientCareer.Calendar.CurrentShiftNumber, Is.EqualTo(clientShiftBefore));
        }

        // ------------------------------------------------------------------
        // Escenario 3b: Desconexion inesperada del invitado (vista host)
        // ------------------------------------------------------------------

        [Test]
        public void UnexpectedDisconnect_Host_ShowsGuestLostOverlayFreezesTimeAndKeepsCalendar()
        {
            var clock = new ManualClock();
            LanPair pair = ConnectInMemoryPair(clock, BuildLoadout(1), BuildLoadout(2));

            CareerState hostCareer = CareerState.CreateNew("lan_e2e_drop_host2", "Host Drop", baseSeed: 321);
            CareerState clientCareer = CareerState.CreateNew("lan_e2e_drop_client2", "Client Drop", baseSeed: 654);
            int hostShiftBefore = hostCareer.Calendar.CurrentShiftNumber;
            int clientShiftBefore = clientCareer.Calendar.CurrentShiftNumber;

            ShiftSessionController hostSession = CreateSession(
                "DropHost_Host",
                hostCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController hostHud = CreateMinimalHud("DropHost_HostHud");

            Assert.That(
                hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, pair.Host.LobbyState, pair.Host),
                Is.True);
            hostHud.gameObject.SetActive(false);

            ShiftSessionController clientSession = CreateSession(
                "DropHost_Client",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController clientHud = CreateMinimalHud("DropHost_ClientHud");

            Assert.That(
                clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, pair.Client.LobbyState, pair.Client),
                Is.True);

            hostHud.gameObject.SetActive(true);

            pair.ClientTransport.SimulateTransportDrop();
            InvokePrivate(pair.Host, "HandleTransportDisconnected", LanDisconnectReason.RemoteDisconnected);

            Assert.That(pair.Host.IsLanActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(hostHud.LanDisconnectOverlay, Is.Not.Null);
            Assert.That(hostHud.LanDisconnectOverlay.activeSelf, Is.True);
            Assert.That(hostHud.LanDisconnectMessageText.text, Is.EqualTo("Jugador 2 se ha desconectado"));
            Assert.That(hostCareer.Calendar.CurrentShiftNumber, Is.EqualTo(hostShiftBefore));
            Assert.That(clientCareer.Calendar.CurrentShiftNumber, Is.EqualTo(clientShiftBefore));
        }

        // ------------------------------------------------------------------
        // Escenario 4: Aislamiento individual / pantalla dividida tras LAN
        // ------------------------------------------------------------------

        [Test]
        public void AfterLan_SinglePlayerAndSplitScreenStayIsolated()
        {
            // Etapa LAN: se activa una jornada de red y se comprueba que genera su proxy P2.
            CareerState lanCareer = CareerState.CreateNew("lan_e2e_isolation", "Conductor Lan", baseSeed: 321);
            ShiftSessionController lanSession = CreateSession(
                "Isolation_Lan",
                lanCareer,
                null,
                out BusController lanBus,
                out _,
                out _,
                out _);
            DrivingHUDController lanHud = CreateMinimalHud("Isolation_LanHud");
            Assert.That(
                lanSession.ActivateLanCooperativeMode(
                    CoopPlayVariant.LanHost,
                    BuildLobbySnapshot(CoopPlayVariant.LanHost, BuildLoadout(1), BuildLoadout(2)),
                    null),
                Is.True);
            Assert.That(lanSession.CoopRig, Is.Not.Null);
            Assert.That(lanSession.CoopRig.Player2Bus, Is.Not.Null);
            Assert.That(GameObject.Find("Bus_P2"), Is.Not.Null);
            Assert.That(lanBus, Is.SameAs(lanSession.BusController));

            // Cierre de la jornada LAN: se retiran camaras/autobuses clonados y la variante pendiente.
            DestroySessionRigClones(lanSession);
            lanHud.gameObject.SetActive(false);
            Assert.That(GameObject.Find("Bus_P2"), Is.Null, "No debe sobrevivir el autobus de P2 de la LAN.");

            // Nueva jornada individual: sin Bus_P2, sin blip LAN y sin overlays.
            ShiftSessionController singleSession = CreateSession(
                "Isolation_Single",
                null,
                null,
                out BusController singleBus,
                out CameraFollow singleCamera,
                out _,
                out _);
            LanHud singleHud = CreateLanHud("Isolation_SingleHud", singleSession, singleBus);

            Assert.That(GameObject.Find("Bus_P2"), Is.Null);
            Assert.That(singleSession.IsLanMode, Is.False);
            Assert.That(singleHud.Hud.TrySetupLanCoopHudLayout(CoopPlayerSlot.Player1), Is.False);
            Assert.That(singleHud.Hud.IsLanHudLayoutActive, Is.False);
            Assert.That(singleHud.Hud.LanDisconnectOverlay, Is.Null);
            Assert.That(singleHud.Hud.LanRemotePauseOverlay, Is.Null);
            Assert.That(singleHud.Minimap.LanPartnerBlip, Is.Null);
            Assert.That(singleCamera.GetComponent<UnityEngine.Camera>().rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));

            // Pantalla dividida: sigue creando viewports y divisor sin residuos LAN.
            ShiftSessionController splitSession = CreateSession(
                "Isolation_Split",
                null,
                null,
                out BusController splitBus,
                out CameraFollow splitCamera,
                out _,
                out _);

            var pads = new List<Gamepad>
            {
                AddGamepad("Pad_Isolation_A"),
                AddGamepad("Pad_Isolation_B")
            };

            var rigGo = Track(new GameObject("Isolation_SplitRig"));
            var splitRig = rigGo.AddComponent<CoopRuntimeRig>();
            List<Gamepad> padsForProvider = pads;
            Assert.That(
                splitRig.InitializeForSession(splitSession, SessionPlayMode.Cooperative, () => padsForProvider),
                Is.True);
            splitSession.ActivateCooperativeModeForTest(splitRig);

            Assert.That(splitRig.Player2Bus, Is.Not.Null);
            Assert.That(splitRig.Player2Camera, Is.Not.Null);
            Assert.That(splitCamera.GetComponent<UnityEngine.Camera>().rect, Is.EqualTo(new Rect(0f, 0f, 0.5f, 1f)));
            Assert.That(
                splitRig.Player2Camera.GetComponent<UnityEngine.Camera>().rect,
                Is.EqualTo(new Rect(0.5f, 0f, 0.5f, 1f)));

            DrivingHUDController splitHud = CreateSplitScreenHud("Isolation_SplitHud", splitSession, splitBus);
            Assert.That(splitHud.TrySetupCoopHudLayout(), Is.True);
            Assert.That(splitHud.IsCoopLayoutActive, Is.True);
            Assert.That(splitHud.IsLanHudLayoutActive, Is.False);
            Assert.That(splitHud.CoopDividerObject, Is.Not.Null);
            Assert.That(splitHud.transform.Find("Divider_CoopSplitScreen"), Is.Not.Null);
            Assert.That(splitHud.LanDisconnectOverlay, Is.Null);
            Assert.That(splitHud.LanRemotePauseOverlay, Is.Null);
        }

        // ------------------------------------------------------------------
        // Helpers de red
        // ------------------------------------------------------------------

        private LanPair CreateManagerPair(ManualClock clock)
        {
            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            return new LanPair
            {
                Clock = clock,
                HostTransport = hostTransport,
                ClientTransport = clientTransport,
                Host = CreateManager(hostTransport, clock.Read, "LanE2E_HostNet"),
                Client = CreateManager(clientTransport, clock.Read, "LanE2E_ClientNet")
            };
        }

        private LanPair ConnectInMemoryPair(
            ManualClock clock,
            LanPlayerLoadoutDto hostLoadout,
            LanPlayerLoadoutDto guestLoadout)
        {
            LanPair pair = CreateManagerPair(clock);

            Assert.That(
                pair.Host.StartHosting(
                    "HostLanE2E",
                    hostLoadout,
                    321,
                    45,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: HostPin),
                Is.True);
            Assert.That(
                pair.Client.JoinRoom(
                    new LanConnectionConfig(Loopback, HostPin),
                    "GuestLanE2E",
                    guestLoadout),
                Is.True);

            pair.Host.TickNetwork(clock.Now);
            pair.Client.TickNetwork(clock.Now);

            Assert.That(pair.Host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(pair.Client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            return pair;
        }

        private LanNetworkSessionManager CreateManager(ILanTransport transport, Func<double> clock, string name)
        {
            var go = Track(new GameObject(name));
            var manager = go.AddComponent<LanNetworkSessionManager>();
            _managers.Add(manager);
            manager.InitializeForTest(transport, clock);
            return manager;
        }

        private SocketLanTransport CreateSocketTransport()
        {
            var transport = new SocketLanTransport();
            _transports.Add(transport);
            return transport;
        }

        private static bool TryStartHosting(
            LanNetworkSessionManager host,
            string hostName,
            LanPlayerLoadoutDto loadout,
            int startPort,
            out int tcpPort,
            out int udpPort,
            out int discoveryPort)
        {
            tcpPort = 0;
            udpPort = 0;
            discoveryPort = 0;

            for (int candidate = startPort; candidate + 2 <= SocketMaxPort; candidate++)
            {
                if (host.StartHosting(
                        hostName,
                        loadout,
                        2024,
                        96,
                        "NONE",
                        BuildSchedule(),
                        explicitPin: HostPin,
                        tcpPort: candidate,
                        udpPort: candidate + 1,
                        discoveryPort: candidate + 2))
                {
                    tcpPort = candidate;
                    udpPort = candidate + 1;
                    discoveryPort = candidate + 2;
                    return true;
                }
            }

            return false;
        }

        private static void TickAll(double now, params LanNetworkSessionManager[] managers)
        {
            for (int i = 0; i < managers.Length; i++)
            {
                managers[i]?.TickNetwork(now);
            }
        }

        // ------------------------------------------------------------------
        // Helpers de sesion
        // ------------------------------------------------------------------

        private ShiftSessionController CreateSession(
            string name,
            CareerState career,
            CareerManager careerManager,
            out BusController bus,
            out CameraFollow cameraFollow,
            out BusDoorController door,
            out BusInputReader input)
        {
            var busGo = Track(new GameObject(name + "_Bus", typeof(BoxCollider), typeof(Rigidbody)));
            input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            bus = busGo.AddComponent<BusController>();
            door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();
            var collision = busGo.AddComponent<BusCollisionMonitor>();
            var cosmetics = busGo.AddComponent<BusCosmeticsVisualizer>();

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
            session.Initialize(seed: 42, dailyEventId: "NONE", careerState: career);
            SetPrivateField(session, "_cameraFollow", cameraFollow);
            SetPrivateField(session, "_careerManager", careerManager);

            _sessions.Add(session);
            return session;
        }

        private void DestroySessionRigClones(ShiftSessionController session)
        {
            if (session == null || session.CoopRig == null)
            {
                return;
            }

            BusController player2Bus = session.CoopRig.Player2Bus;
            if (player2Bus != null && player2Bus != session.BusController)
            {
                player2Bus.gameObject.SetActive(false);
                Object.DestroyImmediate(player2Bus.gameObject);
            }

            CameraFollow player2Camera = session.CoopRig.Player2Camera;
            if (player2Camera != null && player2Camera != session.CameraFollow)
            {
                player2Camera.gameObject.SetActive(false);
                Object.DestroyImmediate(player2Camera.gameObject);
            }
        }

        private void ConfigureGuestCareer(CareerState career)
        {
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Acceleration, 2);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Speed, 1);

            var equipped = new Dictionary<CosmeticCategory, string>
            {
                { CosmeticCategory.BusPaint, "PAINT_CANOVAS_BLUE" },
                { CosmeticCategory.BusAccessory, "ACC_LED_SIGN" }
            };
            career.Economy.Cosmetics.RestoreState(
                new[] { "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN" },
                equipped);
        }

        private CareerManager CreateCareerManager(string name)
        {
            string tempDirectory = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "CampusBusDriver_LanE2E_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempDirectory);
            _tempDirectories.Add(tempDirectory);

            var go = Track(new GameObject(name));
            var manager = go.AddComponent<CareerManager>();
            manager.Initialize(new JsonSaveGameRepository(tempDirectory));
            return manager;
        }

        // ------------------------------------------------------------------
        // Helpers de UI
        // ------------------------------------------------------------------

        private LanHud CreateLanHud(string name, ShiftSessionController session, BusController bus)
        {
            var root = Track(new GameObject(name, typeof(RectTransform)));
            var hud = root.AddComponent<DrivingHUDController>();

            var nextStopPanel = Track(new GameObject("Panel_NextStop", typeof(RectTransform)));
            nextStopPanel.transform.SetParent(root.transform, false);
            TMP_Text nextStopText = CreateText("Text_NextStop", nextStopPanel.transform);

            var infoPanel = Track(new GameObject("Panel_ShiftInfo", typeof(RectTransform)));
            infoPanel.transform.SetParent(root.transform, false);
            TMP_Text infoPassengers = CreateText("Text_InfoPassengers", infoPanel.transform);
            TMP_Text infoRemainingStops = CreateText("Text_InfoRemainingStops", infoPanel.transform);

            MinimapController minimap = CreateMinimap(root.transform, bus.transform);

            SetPrivateField(hud, "_sessionController", session);
            SetPrivateField(hud, "_busController", bus);
            SetPrivateField(hud, "_nextStopText", nextStopText);
            SetPrivateField(hud, "_infoPassengersValueText", infoPassengers);
            SetPrivateField(hud, "_infoRemainingStopsValueText", infoRemainingStops);

            return new LanHud
            {
                Root = root,
                Hud = hud,
                Minimap = minimap
            };
        }

        private MinimapController CreateMinimap(Transform parent, Transform localBus)
        {
            var panel = Track(new GameObject("Panel_Minimap", typeof(RectTransform)));
            panel.transform.SetParent(parent, false);
            var minimap = panel.AddComponent<MinimapController>();

            var markers = Track(new GameObject("Markers", typeof(RectTransform)));
            markers.transform.SetParent(panel.transform, false);
            RectTransform markersRect = markers.GetComponent<RectTransform>();
            markersRect.sizeDelta = new Vector2(220f, 220f);

            var cameraGo = Track(new GameObject("MinimapCamera", typeof(UnityEngine.Camera)));
            UnityEngine.Camera minimapCamera = cameraGo.GetComponent<UnityEngine.Camera>();
            var renderTexture = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32);
            renderTexture.Create();
            _assets.Add(renderTexture);
            minimapCamera.targetTexture = renderTexture;

            SetPrivateField(minimap, "_markersContainer", markersRect);
            SetPrivateField(minimap, "_minimapCamera", minimapCamera);
            SetPrivateField(minimap, "_target", localBus);
            return minimap;
        }

        private DrivingHUDController CreateMinimalHud(string name)
        {
            var go = Track(new GameObject(name, typeof(RectTransform)));
            return go.AddComponent<DrivingHUDController>();
        }

        private DrivingHUDController CreateSplitScreenHud(
            string name,
            ShiftSessionController session,
            BusController bus)
        {
            var root = Track(new GameObject(name, typeof(RectTransform)));
            var hud = root.AddComponent<DrivingHUDController>();

            GameObject statusPanel = CreateUiObject("Panel_StatusIndicators", root.transform);
            string[] indicatorNames =
            {
                "Indicator_Stress",
                "Indicator_Passengers",
                "Indicator_Doors",
                "Indicator_Horn",
                "Indicator_SpeedLimiter"
            };
            for (int i = 0; i < indicatorNames.Length; i++)
            {
                CreateUiObject(indicatorNames[i], statusPanel.transform);
            }

            CreateUiText("Text_OccupancyValue", statusPanel.transform.Find("Indicator_Passengers"), 18f);
            CreateUiText("Text_SpeedLimiterValue", statusPanel.transform.Find("Indicator_SpeedLimiter"), 18f);

            GameObject speedPanel = CreateUiObject("Panel_ArcSpeedometer", root.transform);
            CreateUiText("Text_SpeedValue", speedPanel.transform, 48f);
            CreateUiText("Text_SpeedUnit", speedPanel.transform, 18f, "KM/H");
            CreateUiText("Text_GearValue", speedPanel.transform, 18f);
            CreateUiImage("Img_SpeedoArcFill", speedPanel.transform);

            GameObject repositionPanel = CreateUiObject("Panel_RepositionNotification", root.transform);
            CanvasGroup repositionGroup = repositionPanel.AddComponent<CanvasGroup>();

            GameObject shiftInfo = CreateUiObject("Panel_ShiftInfo", root.transform);
            TMP_Text infoPassengers = CreateUiText("Text_InfoPassengers", shiftInfo.transform, 18f);
            TMP_Text infoRemainingStops = CreateUiText("Text_InfoRemainingStops", shiftInfo.transform, 18f);

            TMP_Text nextStopHeader = CreateUiText("Text_NextStopHeader", root.transform, 18f, "PRÓXIMA PARADA");
            TMP_Text stopRequestedPilot = CreateUiText("Text_StopRequestedPilot", root.transform, 18f, "PARADA SOLICITADA");

            SetPrivateField(hud, "_sessionController", session);
            SetPrivateField(hud, "_busController", bus);
            SetPrivateField(hud, "_panelStatusIndicators", statusPanel);
            SetPrivateField(hud, "_repositionPromptGroup", repositionGroup);
            SetPrivateField(hud, "_infoPassengersValueText", infoPassengers);
            SetPrivateField(hud, "_infoRemainingStopsValueText", infoRemainingStops);
            SetPrivateField(hud, "_nextStopHeaderText", nextStopHeader);
            SetPrivateField(hud, "_stopRequestedPilotText", stopRequestedPilot);
            return hud;
        }

        private PauseMenuController CreatePauseRig(string name)
        {
            var root = Track(new GameObject(name));
            GameObject pausePanel = Track(new GameObject("Panel_PauseMenu", typeof(RectTransform)));
            pausePanel.transform.SetParent(root.transform, false);
            GameObject pauseCard = Track(new GameObject("Card_Pause", typeof(RectTransform)));
            pauseCard.transform.SetParent(pausePanel.transform, false);
            GameObject settingsPanel = Track(new GameObject("Panel_Settings", typeof(RectTransform)));
            settingsPanel.transform.SetParent(root.transform, false);
            settingsPanel.SetActive(false);

            Button resumeButton = CreateButton("Btn_Resume", pauseCard.transform);
            Button restartButton = CreateButton("Btn_Restart", pauseCard.transform);
            Button abandonButton = CreateButton("Btn_Abandon", pauseCard.transform);

            var controller = root.AddComponent<PauseMenuController>();
            controller.SetReferences(null, pausePanel, resumeButton, restartButton, abandonButton, null);
            SetPrivateField(controller, "_pauseCardRoot", pauseCard);
            SetPrivateField(controller, "_settingsPanel", settingsPanel);
            return controller;
        }

        private ShiftSummaryUI CreateSummary(
            string name,
            ShiftSessionController session,
            out Button continueButton,
            out TMP_Text coopBreakdownText)
        {
            var summaryGo = Track(new GameObject(name));
            var summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_ShiftSummary", typeof(RectTransform)));
            panel.SetActive(false);
            GameObject ticket = CreateUiObject("Card_ShiftSummaryTicket", panel.transform);

            TMP_Text titleText = CreateUiText("Text_Title", ticket.transform, 24f);
            TMP_Text passengersText = CreateUiText("Text_Passengers", ticket.transform, 18f, string.Empty);
            TMP_Text passengersBigText = CreateUiText("Text_PassengersBig", ticket.transform, 48f, string.Empty);
            TMP_Text stressSummaryText = CreateUiText("Text_StressSummary", ticket.transform, 18f);
            TMP_Text stressValueText = CreateUiText("Text_StressValue", ticket.transform, 18f);
            TMP_Text redZoneValueText = CreateUiText("Text_RedZoneValue", ticket.transform, 18f);
            coopBreakdownText = CreateUiText("Text_CoopBreakdown", ticket.transform, 18f, string.Empty);
            TMP_Text earningsText = CreateUiText("Text_Earnings", ticket.transform, 18f);

            continueButton = CreateButton("Button_Continue", panel.transform);

            summary.SetReferences(session, panel, titleText, passengersText, null, null, continueButton, null);
            SetPrivateField(summary, "_passengersBigText", passengersBigText);
            SetPrivateField(summary, "_stressSummaryText", stressSummaryText);
            SetPrivateField(summary, "_stressValueText", stressValueText);
            SetPrivateField(summary, "_redZoneValueText", redZoneValueText);
            SetPrivateField(summary, "_coopBreakdownText", coopBreakdownText);
            SetPrivateField(summary, "_earningsValueText", earningsText);
            SetPrivateField(summary, "_continueSceneName", "LanE2E_NonexistentScene");
            return summary;
        }

        private Button CreateButton(string name, Transform parent)
        {
            var go = Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            go.transform.SetParent(parent, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        private GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            return go;
        }

        private TMP_Text CreateUiText(string name, Transform parent, float fontSize, string text = null)
        {
            GameObject go = CreateUiObject(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            if (text != null)
            {
                tmp.text = text;
            }

            return tmp;
        }

        private Image CreateUiImage(string name, Transform parent)
        {
            GameObject go = CreateUiObject(name, parent);
            return go.AddComponent<Image>();
        }

        private static TMP_Text CreateText(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<TextMeshProUGUI>();
        }

        // ------------------------------------------------------------------
        // Helpers de carga y datos
        // ------------------------------------------------------------------

        private static ShiftSchedule BuildSchedule() =>
            new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 0));

        private static LanPlayerLoadoutDto BuildLoadout(int baseLevel) =>
            new LanPlayerLoadoutDto(
                baseLevel,
                baseLevel + 1,
                baseLevel + 2,
                baseLevel + 3,
                baseLevel + 4,
                baseLevel + 5,
                "PAINT_CAMPUS_GREEN",
                "ACC_NONE");

        private static LanLobbyStateSnapshot BuildLobbySnapshot(
            CoopPlayVariant role,
            LanPlayerLoadoutDto hostLoadout,
            LanPlayerLoadoutDto guestLoadout) =>
            new LanLobbyStateSnapshot(
                role == CoopPlayVariant.LanHost
                    ? LanLobbyPhase.HostingGuestConnected
                    : LanLobbyPhase.ClientConnectedWaitingHost,
                role,
                Loopback,
                HostPin,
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

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------

        private GameObject Track(GameObject go)
        {
            _objects.Add(go);
            return go;
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>(name);
            _gamepads.Add(gamepad);
            return gamepad;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "No se encontro el campo '" + fieldName + "' en " + target.GetType().Name + ".");
            field.SetValue(target, value);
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

        private static void SetStaticInstance(LanNetworkSessionManager manager)
        {
            LanInstanceBackingField?.SetValue(null, manager);
        }

        private static void ClearStaticInstance()
        {
            LanInstanceBackingField?.SetValue(null, null);
        }

        private sealed class LanPair
        {
            public ManualClock Clock;
            public LanNetworkSessionManager Host;
            public LanNetworkSessionManager Client;
            public InMemoryLanTransport HostTransport;
            public InMemoryLanTransport ClientTransport;
        }

        private sealed class LanHud
        {
            public GameObject Root;
            public DrivingHUDController Hud;
            public MinimapController Minimap;
        }

        private sealed class ManualClock
        {
            public double Now;

            public double Read() => Now;
        }

        private sealed class StopwatchClock
        {
            private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

            public double Read() => _stopwatch.Elapsed.TotalSeconds;
        }
    }
}
