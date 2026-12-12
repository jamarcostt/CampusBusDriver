using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el HUD hibrido LAN sin pantalla dividida, la pausa remota con dueno exclusivo y el
    /// flujo de desconexion inesperada con su overlay, congelacion de tiempo y continuacion limpia.
    /// </summary>
    [TestFixture]
    public sealed class LanHybridHudPauseAndDisconnectTests
    {
        private InputTestFixture _inputFixture;
        private MethodInfo _pauseUpdate;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<Object> _assets = new List<Object>();
        private readonly List<LanNetworkSessionManager> _managers = new List<LanNetworkSessionManager>();
        private readonly List<ILanTransport> _transports = new List<ILanTransport>();
        private readonly List<Gamepad> _gamepads = new List<Gamepad>();
        private readonly List<ShiftSessionController> _sessions = new List<ShiftSessionController>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();

            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();

            _pauseUpdate = typeof(PauseMenuController).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_pauseUpdate, Is.Not.Null, "No se encontro PauseMenuController.Update().");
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

            for (int i = _gamepads.Count - 1; i >= 0; i--)
            {
                if (_gamepads[i] != null && _gamepads[i].added)
                {
                    InputSystem.RemoveDevice(_gamepads[i]);
                }
            }

            _gamepads.Clear();

            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            _inputFixture?.TearDown();
        }

        // ------------------------------------------------------------------
        // HUD hibrido LAN
        // ------------------------------------------------------------------

        [Test]
        public void LanHudLayout_KeepsSinglePlayerPanelsWithoutSplitScreenOrP2Clones()
        {
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CANOVAS_BLUE", "ACC_LED_SIGN");
            LanLobbyStateSnapshot lobby = BuildLobbySnapshot(CoopPlayVariant.LanHost, hostLoadout, guestLoadout);

            ShiftSessionController session = CreateSession(
                "LanHudSession",
                null,
                null,
                out BusController player1Bus,
                out CameraFollow cameraFollow,
                out _,
                out _);
            Assert.That(session.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, lobby), Is.True);

            DrivingHUDController hud = CreateLanHud(
                session,
                player1Bus,
                out TMP_Text nextStopText,
                out TMP_Text infoRemainingStops,
                out TMP_Text infoPassengers,
                out MinimapController minimap);

            Assert.That(hud.TrySetupLanCoopHudLayout(CoopPlayerSlot.Player1), Is.True);
            Assert.That(hud.IsLanHudLayoutActive, Is.True);
            Assert.That(hud.IsCoopLayoutActive, Is.False);
            Assert.That(hud.LanLocalSlot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(hud.BusController, Is.SameAs(player1Bus));

            Assert.That(hud.CoopDividerObject, Is.Null);
            Assert.That(hud.transform.Find("Divider_CoopSplitScreen"), Is.Null);
            Assert.That(hud.transform.Find("Panel_NextStop_P1"), Is.Null);
            Assert.That(hud.transform.Find("Panel_NextStop_P2"), Is.Null);
            Assert.That(hud.transform.Find("Panel_Speedometer_P2"), Is.Null);
            Assert.That(hud.transform.Find("Panel_StatusIndicators_P2"), Is.Null);
            Assert.That(hud.CoopNextStopP1Text, Is.Null);
            Assert.That(hud.CoopNextStopP2Text, Is.Null);

            SetPrivateField(hud, "_lastShiftInfoUpdateTime", -1000f);
            SetPrivateField(hud, "_hasLastShiftInfo", false);
            InvokePrivate(hud, "UpdateLanNextStop", CoopPlayerSlot.Player1);
            InvokePrivate(hud, "UpdateShiftInfoPanel");

            int player1Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1);
            var nextStop = session.Route.GetStop(player1Next);
            Assert.That(nextStopText.text, Does.StartWith("Próxima parada:"));
            Assert.That(nextStopText.text, Does.Contain(nextStop.Id));
            Assert.That(nextStopText.text, Does.Contain(nextStop.DisplayName));

            Assert.That(
                infoRemainingStops.text,
                Is.EqualTo(
                    "Paradas restantes: P1: " + session.GetPlayerRemainingStops(CoopPlayerSlot.Player1) +
                    " | P2: " + session.GetPlayerRemainingStops(CoopPlayerSlot.Player2)));

            PassengerSpawnPlan expectedWave = PassengerSpawnPlanner.Create(
                session.Route,
                session.GameplayTuning.Passengers,
                session.DaySeed,
                session.ActiveDailyEvent.PassengerDemandMultiplier * session.ActiveScheduleModifiers.PassengerDemandMultiplier,
                outboundEndStopIndex: 12);
            Assert.That(session.PassengerObjective, Is.EqualTo(expectedWave.Objective * 2));
            Assert.That(infoPassengers.text, Is.EqualTo("Pasajeros: 0 / " + session.PassengerObjective));

            Assert.That(minimap, Is.Not.Null);
            Assert.That(minimap.LanPartnerBlip, Is.Not.Null);
            Assert.That(minimap.LanPartnerBlip.gameObject.activeSelf, Is.True,
                "El blip del companero LAN debe quedar activo con el bus remoto.");
            Assert.That(minimap.TargetTransform, Is.SameAs(player1Bus.transform));
        }

        // ------------------------------------------------------------------
        // Pausa remota con dueno exclusivo
        // ------------------------------------------------------------------

        [Test]
        public void LanRemotePause_OwnerExclusiveBlocksLocalInputAndResumesOnHost()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            ShiftSessionController hostSession = CreateSession("PauseHost", null, null, out _, out _, out _, out _);
            ShiftSessionController clientSession = CreateSession("PauseClient", null, null, out _, out _, out _, out _);

            PauseMenuController hostPause = CreatePauseRig("HostPauseUI");
            DrivingHUDController hostHud = CreateHud("HostPauseHud");

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(hostPause.IsLanPauseMode, Is.True);

            hostPause.gameObject.SetActive(false);
            hostHud.gameObject.SetActive(false);

            PauseMenuController clientPause = CreatePauseRig("ClientPauseUI");
            DrivingHUDController clientHud = CreateHud("ClientPauseHud");

            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);
            Assert.That(clientPause.IsLanPauseMode, Is.True);

            hostPause.Pause();
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientPause.IsRemoteLanPaused, Is.True);
            Assert.That(clientPause.IsPaused, Is.True);
            Assert.That(clientPause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(clientHud.LanRemotePauseOverlay, Is.Not.Null);
            Assert.That(clientHud.LanRemotePauseOverlay.activeSelf, Is.True);
            Assert.That(clientHud.LanRemotePauseText.text, Is.EqualTo("Pausado por Jugador 1"));

            QueueKey(Key.Escape);
            _pauseUpdate.Invoke(clientPause, null);
            Assert.That(clientPause.IsPaused, Is.True, "Esc local no debe cerrar la pausa remota.");
            Assert.That(clientPause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player1));

            Gamepad pad = AddGamepad("LanPausePad");
            QueueButton(pad, GamepadButton.Start);
            _pauseUpdate.Invoke(clientPause, null);
            Assert.That(clientPause.IsPaused, Is.True, "Start local no debe cerrar la pausa remota.");
            Assert.That(clientHud.LanRemotePauseOverlay.activeSelf, Is.True);

            hostPause.Resume();
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientPause.IsRemoteLanPaused, Is.False);
            Assert.That(clientPause.IsPaused, Is.False);
            Assert.That(clientPause.ActivePauseOwner, Is.Null);
            Assert.That(clientHud.LanRemotePauseOverlay.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        // ------------------------------------------------------------------
        // Desconexion inesperada
        // ------------------------------------------------------------------

        [Test]
        public void LanTransportDrop_Client_ShowsHostLostOverlayFreezesTimeAndKeepsCalendar()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            CareerState clientCareer = CareerState.CreateNew("lan_client_drop", "Client", baseSeed: 654);
            int shiftBefore = clientCareer.Calendar.CurrentShiftNumber;

            ShiftSessionController hostSession = CreateSession("DropClientHost", null, null, out _, out _, out _, out _);
            ShiftSessionController clientSession = CreateSession(
                "DropClient",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _);

            DrivingHUDController clientHud = CreateHud("ClientDropHud");

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);
            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            var (hostTransport, _) = GetLinkedTransports(clientNet);
            Assert.That(hostTransport, Is.Not.Null);
            hostTransport.SimulateTransportDrop();
            InvokePrivate(clientNet, "HandleTransportDisconnected", LanDisconnectReason.RemoteDisconnected);

            Assert.That(clientNet.IsLanActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(clientHud.LanDisconnectOverlay, Is.Not.Null);
            Assert.That(clientHud.LanDisconnectOverlay.activeSelf, Is.True);
            Assert.That(clientHud.LanDisconnectMessageText.text, Is.EqualTo("Conexión perdida con el anfitrión"));
            Assert.That(clientCareer.Calendar.CurrentShiftNumber, Is.EqualTo(shiftBefore));
        }

        [Test]
        public void LanTransportDrop_Host_ShowsGuestDisconnectedOverlay_AndSummaryContinueClearsPendingCoopVariant()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            CareerState hostCareer = CareerState.CreateNew("lan_host_drop", "Host", baseSeed: 321);
            int shiftBefore = hostCareer.Calendar.CurrentShiftNumber;
            CareerManager careerManager = CreateInactiveCareerManager("LanDropCareerManager");
            careerManager.SetPendingCoopVariant(CoopPlayVariant.LanHost);

            ShiftSessionController hostSession = CreateSession(
                "DropHost",
                hostCareer,
                careerManager,
                out _,
                out _,
                out _,
                out _);
            ShiftSessionController clientSession = CreateSession("DropHostPeer", null, null, out _, out _, out _, out _);

            DrivingHUDController hostHud = CreateHud("HostDropHud");
            ShiftSummaryUI summary = CreateContinueSummary(hostSession, out Button continueButton);

            Assert.That(hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet), Is.True);

            // Evita que el sincronizador del cliente reutilice el HUD o el resumen del host.
            hostHud.gameObject.SetActive(false);
            summary.gameObject.SetActive(false);

            Assert.That(clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet), Is.True);

            var (_, clientTransport) = GetLinkedTransports(hostNet);
            Assert.That(clientTransport, Is.Not.Null);
            clientTransport.SimulateTransportDrop();
            InvokePrivate(hostNet, "HandleTransportDisconnected", LanDisconnectReason.RemoteDisconnected);

            Assert.That(hostNet.IsLanActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(hostHud.LanDisconnectOverlay, Is.Not.Null);
            Assert.That(hostHud.LanDisconnectOverlay.activeSelf, Is.True);
            Assert.That(hostHud.LanDisconnectMessageText.text, Is.EqualTo("Jugador 2 se ha desconectado"));
            Assert.That(hostCareer.Calendar.CurrentShiftNumber, Is.EqualTo(shiftBefore));

            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.LanHost));
            Assert.That(continueButton, Is.Not.Null);

            summary.gameObject.SetActive(true);

            bool previousIgnore = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            try
            {
                continueButton.onClick.Invoke();
            }
            catch (Exception)
            {
                // La escena de continuacion es inexistente en EditMode; el estado ya se ha limpiado.
            }
            finally
            {
                LogAssert.ignoreFailingMessages = previousIgnore;
            }

            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.None));
            Assert.That(hostNet.IsLanActive, Is.False);
        }

        // ------------------------------------------------------------------
        // Abandono LAN en ambos roles
        // ------------------------------------------------------------------

        [Test]
        public void LanAbandon_ByHostOrClient_ClearsRemotePauseOverlay_AndOpensSummaryOnBothPeers()
        {
            RunLanAbandonByHost();
            ResetBetweenLanCases();
            RunLanAbandonByClient();
        }

        private void RunLanAbandonByHost()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            CareerState clientCareer = CareerState.CreateNew("lan_abandon_host_client", "Client", baseSeed: 654);
            int clientShiftBefore = clientCareer.Calendar.CurrentShiftNumber;
            double clientWalletBefore = clientCareer.Economy.Wallet.Balance;

            ShiftSessionController hostSession = CreateSession(
                "AbandonByHost",
                null,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController hostHud = CreateHud("AbandonByHostHud");
            ShiftSummaryUI hostSummary = CreateLanAbandonSummary("AbandonByHostSummary", hostSession, out _);
            PauseMenuController hostPause = CreateLanPauseRig("AbandonByHostPause", hostSession, hostSummary);

            Assert.That(
                hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet),
                Is.True);

            // Se ocultan las vistas del host para que el sincronizador del cliente enlace las suyas.
            hostHud.gameObject.SetActive(false);
            hostPause.gameObject.SetActive(false);
            hostSummary.gameObject.SetActive(false);

            ShiftSessionController clientSession = CreateSession(
                "AbandonByHostClient",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController clientHud = CreateHud("AbandonByHostClientHud");
            ShiftSummaryUI clientSummary = CreateLanAbandonSummary(
                "AbandonByHostClientSummary",
                clientSession,
                out TMP_Text clientStamp);
            PauseMenuController clientPause = CreateLanPauseRig(
                "AbandonByHostClientPause",
                clientSession,
                clientSummary);

            Assert.That(
                clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet),
                Is.True);

            hostHud.gameObject.SetActive(true);
            hostPause.gameObject.SetActive(true);
            hostSummary.gameObject.SetActive(true);

            // Caso A: el host pausa y el cliente muestra la pausa remota.
            hostPause.Pause();
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientPause.IsRemoteLanPaused, Is.True);
            Assert.That(clientPause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(clientHud.LanRemotePauseOverlay, Is.Not.Null);
            Assert.That(clientHud.LanRemotePauseOverlay.activeSelf, Is.True);
            Assert.That(clientHud.LanRemotePauseText.text, Is.EqualTo("Pausado por Jugador 1"));

            // El host abandona: debe limpiar la pausa remota y abrir el resumen en el cliente.
            hostPause.Abandon();
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(clientPause.IsRemoteLanPaused, Is.False);
            Assert.That(clientPause.IsPaused, Is.False);
            Assert.That(clientPause.ActivePauseOwner, Is.Null);
            Assert.That(clientHud.LanRemotePauseOverlay.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(clientSummary.IsVisible, Is.True,
                "El cliente debe abrir el resumen autoritativo cuando el host abandona.");
            Assert.That(clientStamp.text, Is.EqualTo("ABANDONADA"));
            Assert.That(clientCareer.Calendar.CurrentShiftNumber, Is.EqualTo(clientShiftBefore));
            Assert.That(clientCareer.Economy.Wallet.Balance, Is.EqualTo(clientWalletBefore).Within(1e-9));
        }

        private void RunLanAbandonByClient()
        {
            var clock = new ManualClock();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2, "PAINT_CAMPUS_GREEN", "ACC_NONE");
            ConnectInMemoryPair(
                clock,
                out LanNetworkSessionManager hostNet,
                out LanNetworkSessionManager clientNet,
                hostLoadout,
                guestLoadout);

            CareerState clientCareer = CareerState.CreateNew("lan_abandon_client", "Client", baseSeed: 987);
            int clientShiftBefore = clientCareer.Calendar.CurrentShiftNumber;
            double clientWalletBefore = clientCareer.Economy.Wallet.Balance;

            ShiftSessionController hostSession = CreateSession(
                "AbandonByClientHost",
                null,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController hostHud = CreateHud("AbandonByClientHostHud");
            ShiftSummaryUI hostSummary = CreateLanAbandonSummary(
                "AbandonByClientHostSummary",
                hostSession,
                out TMP_Text hostStamp);
            PauseMenuController hostPause = CreateLanPauseRig(
                "AbandonByClientHostPause",
                hostSession,
                hostSummary);

            Assert.That(
                hostSession.ActivateLanCooperativeMode(CoopPlayVariant.LanHost, hostNet.LobbyState, hostNet),
                Is.True);

            hostHud.gameObject.SetActive(false);
            hostPause.gameObject.SetActive(false);
            hostSummary.gameObject.SetActive(false);

            ShiftSessionController clientSession = CreateSession(
                "AbandonByClient",
                clientCareer,
                null,
                out _,
                out _,
                out _,
                out _);
            DrivingHUDController clientHud = CreateHud("AbandonByClientHud");
            ShiftSummaryUI clientSummary = CreateLanAbandonSummary(
                "AbandonByClientSummary",
                clientSession,
                out TMP_Text clientStamp);
            PauseMenuController clientPause = CreateLanPauseRig(
                "AbandonByClientPause",
                clientSession,
                clientSummary);

            Assert.That(
                clientSession.ActivateLanCooperativeMode(CoopPlayVariant.LanClient, clientNet.LobbyState, clientNet),
                Is.True);

            hostHud.gameObject.SetActive(true);
            hostPause.gameObject.SetActive(true);
            hostSummary.gameObject.SetActive(true);

            // Caso B: el cliente pausa y el host muestra la pausa remota.
            clientPause.Pause();
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);

            Assert.That(hostPause.IsRemoteLanPaused, Is.True);
            Assert.That(hostPause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(hostHud.LanRemotePauseOverlay, Is.Not.Null);
            Assert.That(hostHud.LanRemotePauseOverlay.activeSelf, Is.True);
            Assert.That(hostHud.LanRemotePauseText.text, Is.EqualTo("Pausado por Jugador 2"));

            // El cliente abandona: el host limpia la pausa, cierra la jornada y abre su resumen.
            clientPause.Abandon();
            clock.Now += 0.1;
            hostNet.TickNetwork(clock.Now);
            clock.Now += 0.1;
            clientNet.TickNetwork(clock.Now);

            Assert.That(hostPause.IsRemoteLanPaused, Is.False);
            Assert.That(hostPause.IsPaused, Is.False);
            Assert.That(hostHud.LanRemotePauseOverlay.activeSelf, Is.False);
            Assert.That(hostSummary.IsVisible, Is.True,
                "El host debe abrir el resumen cuando el cliente abandona.");
            Assert.That(hostStamp.text, Is.EqualTo("ABANDONADA"));

            Assert.That(clientSession.HasLanAuthoritativeFinish, Is.True);
            Assert.That(clientSummary.IsVisible, Is.True,
                "El cliente debe abrir el resumen autoritativo recibido del host.");
            Assert.That(clientStamp.text, Is.EqualTo("ABANDONADA"));
            Assert.That(clientCareer.Calendar.CurrentShiftNumber, Is.EqualTo(clientShiftBefore));
            Assert.That(clientCareer.Economy.Wallet.Balance, Is.EqualTo(clientWalletBefore).Within(1e-9));
        }

        private void ResetBetweenLanCases()
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null)
                {
                    _objects[i].SetActive(false);
                }
            }

            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
        }

        // ------------------------------------------------------------------
        // Compactacion de la tarjeta de pausa LAN
        // ------------------------------------------------------------------

        [Test]
        public void LanPauseMenu_CompactsCardHeightAndMovesAbandonButtonUp_WhenRestartHidden()
        {
            RectTransform cardRt;
            Button restartButton;
            Button abandonButton;
            PauseMenuController controller = CreateLanPauseCompactionRig(
                "LanPauseCompaction",
                out cardRt,
                out restartButton,
                out abandonButton);

            RectTransform abandonRt = abandonButton.GetComponent<RectTransform>();
            float originalHeight = cardRt.sizeDelta.y;
            float restartHeight = restartButton.GetComponent<RectTransform>().sizeDelta.y;
            Vector2 abandonBefore = abandonRt.anchoredPosition;

            controller.ConfigureLanPause(CoopPlayerSlot.Player1, null, null, null);

            Assert.That(restartButton.gameObject.activeSelf, Is.False,
                "El reinicio debe ocultarse en la pausa LAN.");

            float expectedHeight = originalHeight - restartHeight;
            Assert.That(cardRt.sizeDelta.y, Is.EqualTo(expectedHeight).Within(0.01f),
                "La tarjeta debe reducir su altura exactamente el paso vertical liberado.");
            Assert.That(abandonRt.anchoredPosition.y, Is.EqualTo(abandonBefore.y + restartHeight).Within(0.01f),
                "El boton abandonar debe subir eliminando el hueco dejado por reiniciar.");
        }

        private PauseMenuController CreateLanPauseRig(
            string name,
            ShiftSessionController session,
            ShiftSummaryUI summary)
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
            controller.SetReferences(session, pausePanel, resumeButton, restartButton, abandonButton, summary);
            SetPrivateField(controller, "_pauseCardRoot", pauseCard);
            SetPrivateField(controller, "_settingsPanel", settingsPanel);
            return controller;
        }

        private ShiftSummaryUI CreateLanAbandonSummary(
            string name,
            ShiftSessionController session,
            out TMP_Text statusStampText)
        {
            var summaryGo = Track(new GameObject(name));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_" + name, typeof(RectTransform)));
            panel.transform.SetParent(summaryGo.transform, false);
            GameObject ticket = Track(new GameObject("Card_" + name, typeof(RectTransform)));
            ticket.transform.SetParent(panel.transform, false);

            TMP_Text titleText = CreateText("Text_Title", ticket.transform);
            TMP_Text passengersText = CreateText("Text_Passengers", ticket.transform);
            TMP_Text stressSummaryText = CreateText("Text_StressSummary", ticket.transform);
            TMP_Text stressValueText = CreateText("Text_StressValue", ticket.transform);
            TMP_Text redZoneValueText = CreateText("Text_RedZoneValue", ticket.transform);
            TMP_Text coopBreakdownText = CreateText("Text_CoopBreakdown", ticket.transform);
            TMP_Text earningsText = CreateText("Text_Earnings", ticket.transform);
            statusStampText = CreateText("Text_StatusStamp", ticket.transform);

            var continueGo = Track(new GameObject("Button_Continue", typeof(RectTransform), typeof(Image), typeof(Button)));
            continueGo.transform.SetParent(panel.transform, false);
            Button continueButton = continueGo.GetComponent<Button>();
            continueButton.targetGraphic = continueGo.GetComponent<Image>();

            summary.SetReferences(session, panel, titleText, passengersText, null, null, continueButton, null);
            SetPrivateField(summary, "_stressSummaryText", stressSummaryText);
            SetPrivateField(summary, "_stressValueText", stressValueText);
            SetPrivateField(summary, "_redZoneValueText", redZoneValueText);
            SetPrivateField(summary, "_coopBreakdownText", coopBreakdownText);
            SetPrivateField(summary, "_earningsValueText", earningsText);
            SetPrivateField(summary, "_statusStampText", statusStampText);
            SetPrivateField(summary, "_continueSceneName", "LanAbandon_NonexistentScene");
            panel.SetActive(false);
            return summary;
        }

        private PauseMenuController CreateLanPauseCompactionRig(
            string name,
            out RectTransform cardRt,
            out Button restartButton,
            out Button abandonButton)
        {
            var root = Track(new GameObject(name, typeof(RectTransform)));
            GameObject pausePanel = Track(new GameObject("Panel_PauseMenu", typeof(RectTransform)));
            pausePanel.transform.SetParent(root.transform, false);

            GameObject pauseCard = Track(new GameObject("Card_Pause", typeof(RectTransform)));
            pauseCard.transform.SetParent(pausePanel.transform, false);
            cardRt = pauseCard.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(340f, 420f);
            cardRt.anchoredPosition = Vector2.zero;

            Button resumeButton = CreateVerticalButton("Btn_Resume", cardRt, new Vector2(0f, 120f));
            CreateVerticalButton("Btn_Settings", cardRt, new Vector2(0f, 40f));
            restartButton = CreateVerticalButton("Btn_Restart", cardRt, new Vector2(0f, -40f));
            abandonButton = CreateVerticalButton("Btn_Abandon", cardRt, new Vector2(0f, -120f));

            GameObject settingsPanel = Track(new GameObject("Panel_Settings", typeof(RectTransform)));
            settingsPanel.transform.SetParent(root.transform, false);
            settingsPanel.SetActive(false);

            var controller = root.AddComponent<PauseMenuController>();
            controller.SetReferences(null, pausePanel, resumeButton, restartButton, abandonButton, null);
            SetPrivateField(controller, "_pauseCardRoot", pauseCard);
            SetPrivateField(controller, "_settingsPanel", settingsPanel);
            return controller;
        }

        private Button CreateVerticalButton(string name, Transform parent, Vector2 anchoredPosition)
        {
            var go = Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            go.transform.SetParent(parent, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 60f);
            rect.anchoredPosition = anchoredPosition;

            return go.GetComponent<Button>();
        }

        // ------------------------------------------------------------------
        // Helpers de HUD, pausa y resumen
        // ------------------------------------------------------------------

        private DrivingHUDController CreateLanHud(
            ShiftSessionController session,
            BusController bus,
            out TMP_Text nextStopText,
            out TMP_Text infoRemainingStops,
            out TMP_Text infoPassengers,
            out MinimapController minimap)
        {
            var root = Track(new GameObject("Canvas_HUD_Lan", typeof(RectTransform)));
            var hud = root.AddComponent<DrivingHUDController>();

            var nextStopPanel = Track(new GameObject("Panel_NextStop", typeof(RectTransform)));
            nextStopPanel.transform.SetParent(root.transform, false);
            nextStopText = CreateText("Text_NextStop", nextStopPanel.transform);

            var infoPanel = Track(new GameObject("Panel_ShiftInfo", typeof(RectTransform)));
            infoPanel.transform.SetParent(root.transform, false);
            infoPassengers = CreateText("Text_InfoPassengers", infoPanel.transform);
            infoRemainingStops = CreateText("Text_InfoRemainingStops", infoPanel.transform);

            minimap = CreateMinimap(root.transform, bus);

            SetPrivateField(hud, "_sessionController", session);
            SetPrivateField(hud, "_busController", bus);
            SetPrivateField(hud, "_nextStopText", nextStopText);
            SetPrivateField(hud, "_infoRemainingStopsValueText", infoRemainingStops);
            SetPrivateField(hud, "_infoPassengersValueText", infoPassengers);
            return hud;
        }

        private MinimapController CreateMinimap(Transform parent, BusController localBus)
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
            SetPrivateField(minimap, "_target", localBus.transform);
            return minimap;
        }

        private DrivingHUDController CreateHud(string name)
        {
            var go = Track(new GameObject(name, typeof(RectTransform)));
            return go.AddComponent<DrivingHUDController>();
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

        private ShiftSummaryUI CreateContinueSummary(ShiftSessionController session, out Button continueButton)
        {
            var summaryGo = Track(new GameObject("HostDropSummary"));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_HostDropSummary", typeof(RectTransform)));
            TMP_Text passengersText = CreateText("Text_Passengers", panel.transform);
            continueButton = CreateButton("Button_Continue", panel.transform);

            summary.SetReferences(session, panel, null, passengersText, null, null, continueButton, null);
            SetPrivateField(summary, "_continueSceneName", "LanDrop_NonexistentScene");
            return summary;
        }

        private Button CreateButton(string name, Transform parent)
        {
            var go = Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }

        private static TMP_Text CreateText(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<TextMeshProUGUI>();
        }

        // ------------------------------------------------------------------
        // Helpers de sesion y red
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

            host = CreateManager(hostTransport, clock.Read, "LanPauseHostNet");
            client = CreateManager(clientTransport, clock.Read, "LanPauseClientNet");

            Assert.That(
                host.StartHosting(
                    "HostLan",
                    hostLoadout,
                    321,
                    45,
                    "NONE",
                    new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 30)),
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

        private (InMemoryLanTransport host, InMemoryLanTransport client) GetLinkedTransports(LanNetworkSessionManager manager)
        {
            // Se localizan los transportes in-memory registrados para el par de prueba activo.
            for (int i = 0; i < _transports.Count; i++)
            {
                if (_transports[i] is InMemoryLanTransport hostTransport)
                {
                    for (int j = 0; j < _transports.Count; j++)
                    {
                        if (i != j && _transports[j] is InMemoryLanTransport clientTransport)
                        {
                            return (hostTransport, clientTransport);
                        }
                    }
                }
            }

            Assert.Fail("No se encontro el par de transportes en memoria.");
            return (null, null);
        }

        private CareerManager CreateInactiveCareerManager(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var manager = go.AddComponent<CareerManager>();
            Track(go);
            return manager;
        }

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

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------

        private void QueueKey(Key key)
        {
            if (Keyboard.current == null)
            {
                InputSystem.AddDevice<Keyboard>();
            }

            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            InputSystem.Update();
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>(name);
            _gamepads.Add(gamepad);
            return gamepad;
        }

        private static void QueueButton(Gamepad gamepad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button, true));
            InputSystem.Update();
        }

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
