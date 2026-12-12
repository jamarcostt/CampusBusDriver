using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el popover cooperativo de dos pasos y el lobby LAN del menu principal
    /// sobre transporte en memoria, mas una auditoria estructural de la escena real.
    /// </summary>
    [TestFixture]
    public sealed class LanMainMenuAndLobbyUiTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string SplitScreenIconPath = "Assets/UI/Icons/hud-coop-splitscreen.png";
        private const string LanIconPath = "Assets/UI/Icons/hud-coop-lan.png";
        private const string HostPin = "4321";
        private const float FloatTolerance = 1e-4f;

        private static readonly string[] AutomaticNavigationButtons =
        {
            "Btn_CoopOptionPrimary",
            "Btn_CoopOptionSecondary",
            "Btn_LanHostStartShift",
            "Btn_LanJoinConnect",
            "Btn_LanDiscoveredRoom"
        };

        private static readonly string[] NoneNavigationButtons =
        {
            "Btn_LanHostBack",
            "Btn_LanJoinBack"
        };

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<LanNetworkSessionManager> _managers = new List<LanNetworkSessionManager>();
        private readonly List<ILanTransport> _transports = new List<ILanTransport>();
        private readonly List<Scene> _openedScenes = new List<Scene>();
        private readonly List<string> _tempDirectories = new List<string>();
        private EventSystem _tempEventSystem;
        private Scene _previousActiveScene;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            _previousActiveScene = SceneManager.GetActiveScene();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_tempEventSystem != null)
            {
                MethodInfo eventSystemOnDisable = typeof(EventSystem).GetMethod(
                    "OnDisable",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                eventSystemOnDisable?.Invoke(_tempEventSystem, null);

                if (EventSystem.current == _tempEventSystem)
                {
                    EventSystem.current = null;
                }

                Object.DestroyImmediate(_tempEventSystem.gameObject);
                _tempEventSystem = null;
            }

            InputDeviceModeTracker.ResetForTest();

            for (int i = _managers.Count - 1; i >= 0; i--)
            {
                LanNetworkSessionManager manager = _managers[i];
                if (manager != null)
                {
                    manager.DisconnectAndReset();
                    Object.DestroyImmediate(manager.gameObject);
                }
            }

            _managers.Clear();

            LanNetworkSessionManager instance = LanNetworkSessionManager.Instance;
            if (instance != null)
            {
                Object.DestroyImmediate(instance.gameObject);
            }

            ClearNetworkSessionInstance();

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

            if (_previousActiveScene.IsValid() && _previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(_previousActiveScene);
            }

            for (int i = _openedScenes.Count - 1; i >= 0; i--)
            {
                Scene opened = _openedScenes[i];
                if (opened.IsValid() && opened.isLoaded)
                {
                    EditorSceneManager.CloseScene(opened, true);
                }
            }

            _openedScenes.Clear();

            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                if (Directory.Exists(_tempDirectories[i]))
                {
                    Directory.Delete(_tempDirectories[i], recursive: true);
                }
            }

            _tempDirectories.Clear();
        }

        // ------------------------------------------------------------------
        // Popover cooperativo de dos pasos
        // ------------------------------------------------------------------

        [Test]
        public void CoopPopover_TwoStepFlow_TogglesSplitScreenAndLanRoles()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_PopoverCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            // 0 mandos: el toggle sigue activo y activa la jornada cooperativa (LAN disponible).
            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 0);
            ui.Menu.RefreshCoopModeUi();

            Assert.That(ui.Menu.IsCoopAvailable, Is.True);
            Assert.That(ui.Menu.IsSplitScreenAvailable, Is.False);
            Assert.That(ui.ToggleButton.interactable, Is.True);

            ui.Menu.ToggleCoopMode();
            Assert.That(ui.Menu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
            Assert.That(ui.PlayShiftTitle.text, Is.EqualTo("JORNADA\nCOOP."));
            Assert.That(ui.ToggleOutline.enabled, Is.True);

            // StartNextShift abre el primer paso del popover.
            ui.Menu.StartNextShift();
            Assert.That(ui.Lan.IsPopoverOpen, Is.True);
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));
            Assert.That(ui.PopoverPanel.activeSelf, Is.True);
            Assert.That(ui.PrimaryTitle.text, Is.EqualTo("PANTALLA DIVIDIDA"));
            Assert.That(ui.SecondaryTitle.text, Is.EqualTo("LAN"));
            Assert.That(ui.PrimaryButton.interactable, Is.False, "Sin mandos, la pantalla dividida no debe ser seleccionable.");
            Assert.That(ui.SecondaryButton.interactable, Is.True, "La opcion LAN debe seguir disponible sin mandos.");
            AssertPopoverSubtitlesHidden(ui.Lan);

            // Click en LAN: segundo paso in-place con CREAR SALA / UNIRSE A PARTIDA.
            ui.Lan.HandleOptionSecondaryClicked();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.LanRoleChoice));
            Assert.That(ui.PrimaryTitle.text, Is.EqualTo("CREAR SALA"));
            Assert.That(ui.SecondaryTitle.text, Is.EqualTo("UNIRSE A PARTIDA"));
            Assert.That(ui.PrimaryButton.interactable, Is.True);
            Assert.That(ui.SecondaryButton.interactable, Is.True);
            AssertPopoverSubtitlesHidden(ui.Lan);

            // Atras retrocede un paso y el segundo cierra el popover.
            Assert.That(ui.Menu.HandleBackAction(), Is.True);
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));
            Assert.That(ui.Lan.IsPopoverOpen, Is.True);

            Assert.That(ui.Menu.HandleBackAction(), Is.True);
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.Closed));
            Assert.That(ui.Lan.IsPopoverOpen, Is.False);
            Assert.That(ui.PopoverPanel.activeSelf, Is.False);

            // Con 1 mando, PANTALLA DIVIDIDA fija la variante SplitScreen.
            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 1);
            ui.Menu.RefreshCoopModeUi();
            Assert.That(ui.Menu.IsSplitScreenAvailable, Is.True);

            ui.Menu.StartNextShift();
            Assert.That(ui.Lan.IsPopoverOpen, Is.True);
            Assert.That(ui.PrimaryButton.interactable, Is.True);

            ui.Lan.HandleOptionPrimaryClicked();
            Assert.That(ui.Lan.IsPopoverOpen, Is.False);
            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.SplitScreen));
            Assert.That(careerManager.PendingPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
        }

        [Test]
        public void CoopPopover_SelectionOutsideClosesPopover()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_OutsideCloseCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 0);
            ui.Menu.RefreshCoopModeUi();
            ui.Menu.ToggleCoopMode();
            ui.Menu.StartNextShift();

            Assert.That(ui.Menu.IsCoopPopoverOpen, Is.True, "El popover debe estar abierto antes de probar el cierre.");
            Assert.That(ui.PopoverPanel.activeSelf, Is.True);
            Assert.That(ui.PlayShiftButton.gameObject.activeSelf, Is.True, "El boton externo debe estar activo.");
            Assert.That(
                ui.PlayShiftButton.transform.IsChildOf(ui.PopoverPanel.transform),
                Is.False,
                "El boton externo no debe pertenecer al popover.");

            Assert.That(
                ui.Menu.TryCloseCoopPopoverIfSelectionOutside(ui.PlayShiftButton.gameObject),
                Is.True,
                "Seleccionar un control fuera del popover debe cerrarlo.");
            Assert.That(ui.Menu.IsCoopPopoverOpen, Is.False);
            Assert.That(ui.PopoverPanel.activeSelf, Is.False);
        }

        [Test]
        public void CoopPopover_ButtonClicks_DriveSplitScreenHostAndJoinFlows()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_ButtonFlowCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            LanNetworkSessionManager hostManager = CreateManager(hostTransport, "LanUi_ButtonHostManager");
            LanNetworkSessionManager clientManager = CreateManager(clientTransport, "LanUi_ButtonClientManager");

            ui.Menu.CreateAndSelectProfile("Conductor Botones UI");

            // Modo cooperativo seleccionado y popover abierto en ModeChoice.
            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 0);
            ui.Menu.RefreshCoopModeUi();
            ui.Menu.ToggleCoopMode();
            ui.Menu.StartNextShift();

            Assert.That(ui.Lan.IsPopoverOpen, Is.True);
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));

            // 1) Secundario en ModeChoice: segundo paso del popover (rol LAN).
            ui.Lan.OptionSecondaryButton.onClick.Invoke();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.LanRoleChoice));

            // 2) Con 1 mando, primario en ModeChoice lanza la variante SplitScreen por callback.
            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 1);
            ui.Menu.RefreshCoopModeUi();
            Assert.That(ui.Menu.HandleBackAction(), Is.True);
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));
            Assert.That(ui.Lan.OptionPrimaryButton.interactable, Is.True);

            ui.Lan.OptionPrimaryButton.onClick.Invoke();
            Assert.That(ui.Lan.IsPopoverOpen, Is.False);
            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.SplitScreen));
            Assert.That(careerManager.PendingPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));

            // 3) Primario en LanRoleChoice abre la vista Host; Atras vuelve al Hub.
            ui.Lan.SetNetworkSessionManagerForTest(hostManager);
            ui.Lan.SetLocalIpProviderForTest(() => "127.0.0.1");
            ui.Lan.SetExplicitHostPinForTest(HostPin);

            ui.Menu.StartNextShift();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));
            ui.Lan.OptionSecondaryButton.onClick.Invoke();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.LanRoleChoice));

            ui.Lan.OptionPrimaryButton.onClick.Invoke();
            Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Host));
            Assert.That(ui.Menu.CurrentSection, Is.EqualTo(MainMenuSection.LanLobby));

            ui.Lan.HostBackButton.onClick.Invoke();
            Assert.That(ui.Menu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

            // 4) Secundario en LanRoleChoice abre la vista Join; con IP/PIN validos conecta; Atras vuelve al Hub.
            ui.Lan.SetNetworkSessionManagerForTest(clientManager);

            ui.Menu.StartNextShift();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.ModeChoice));
            ui.Lan.OptionSecondaryButton.onClick.Invoke();
            Assert.That(ui.Lan.PopoverStep, Is.EqualTo(CoopPopoverStep.LanRoleChoice));

            ui.Lan.OptionSecondaryButton.onClick.Invoke();
            Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Join));

            ui.JoinIpInput.text = "127.0.0.1";
            ui.JoinPinInput.text = HostPin;
            ui.Lan.JoinConnectButton.onClick.Invoke();
            Assert.That(ui.Lan.LastErrorMessage, Is.Empty);
            Assert.That(ui.JoinStatusText.text, Is.Not.EqualTo("ERROR"));

            ui.Lan.JoinBackButton.onClick.Invoke();
            Assert.That(ui.Menu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));
        }

        // ------------------------------------------------------------------
        // Lobby host
        // ------------------------------------------------------------------

        [Test]
        public void LanLobbyHost_ShowsIpPinAndEnablesStartWhenGuestConnects()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_HostCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            LanNetworkSessionManager hostManager = CreateManager(hostTransport, "LanUi_HostManager");
            LanNetworkSessionManager clientManager = CreateManager(clientTransport, "LanUi_HostClientManager");

            ui.Lan.SetNetworkSessionManagerForTest(hostManager);
            ui.Lan.SetLocalIpProviderForTest(() => "127.0.0.1");
            ui.Lan.SetExplicitHostPinForTest(HostPin);

            ui.Menu.CreateAndSelectProfile("Conductor Host UI");
            ui.Lan.OpenHostLobby(careerManager);

            Assert.That(ui.Lan.IsLobbyOpen, Is.True);
            Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Host));
            Assert.That(ui.HostIpText.text, Is.EqualTo("127.0.0.1"));
            Assert.That(ui.HostPinText.text, Is.EqualTo(HostPin));
            Assert.That(ui.HostPinText.text.Length, Is.EqualTo(4));
            Assert.That(ui.HostStartButton.interactable, Is.False, "INICIAR JORNADA debe esperar al segundo jugador.");
            Assert.That(ui.HostP2Title.text, Is.EqualTo("ESPERANDO JUGADOR 2"));
            Assert.That(ui.HostP2Status.text, Is.EqualTo("ESPERANDO"));

            Assert.That(
                clientManager.JoinRoom(
                    new LanConnectionConfig("127.0.0.1", HostPin),
                    "Guest Host UI",
                    default),
                Is.True);

            hostManager.TickNetwork(0d);
            clientManager.TickNetwork(0d);

            Assert.That(hostManager.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(ui.HostP2Title.text, Is.EqualTo("JUGADOR 2 CONECTADO"));
            Assert.That(ui.HostP2Subtitle.text, Is.EqualTo("Contraseña validada"));
            Assert.That(ui.HostP2Status.text, Is.EqualTo("\u2713 CONECTADO"));

            Color expectedGreen = ui.Menu.Theme.BusGreen;
            Assert.That(ui.HostP2Outline.enabled, Is.True);
            AssertColor(ui.HostP2Outline.effectColor, expectedGreen);
            Assert.That(ui.HostStartButton.interactable, Is.True, "INICIAR JORNADA debe habilitarse con el invitado conectado.");

            ui.Lan.HandleHostStartShiftClicked();

            Assert.That(hostManager.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));
            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.LanHost));
            Assert.That(careerManager.PendingPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
        }

        // ------------------------------------------------------------------
        // Lobby cliente + descubrimiento
        // ------------------------------------------------------------------

        [Test]
        public void LanLobbyClient_ValidatesInputsDiscoversRoomAndLaunchesLanClient()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_ClientCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            LanNetworkSessionManager hostManager = CreateManager(hostTransport, "LanUi_DiscoveryHostManager");
            LanNetworkSessionManager clientManager = CreateManager(clientTransport, "LanUi_DiscoveryClientManager");

            ui.Lan.SetNetworkSessionManagerForTest(clientManager);
            ui.Menu.CreateAndSelectProfile("Conductor Cliente UI");

            Assert.That(
                hostManager.StartHosting(
                    "Host Discovery UI",
                    default,
                    2024,
                    96,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: HostPin),
                Is.True);

            ui.Lan.OpenJoinLobby(careerManager);
            Assert.That(ui.Lan.IsLobbyOpen, Is.True);
            Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Join));

            // IP/PIN invalidos muestran error.
            ui.JoinIpInput.text = "not-an-ip";
            ui.JoinPinInput.text = "12";
            ui.Lan.HandleJoinConnectClicked();

            Assert.That(ui.Lan.LastErrorMessage, Is.Not.Empty);
            Assert.That(ui.JoinStatusText.text, Is.EqualTo("ERROR"));

            // Al recibir una baliza aparece la sala descubierta.
            hostManager.TickNetwork(0d);
            clientManager.TickNetwork(0d);

            Assert.That(ui.Lan.IsDiscoveredRoomVisible, Is.True);
            Assert.That(ui.DiscoveredButton.gameObject.activeSelf, Is.True);
            Assert.That(ui.Lan.DiscoveredRoomIp, Is.Not.Empty);

            // Al pulsar la sala descubierta se rellena la IP del host.
            ui.Lan.HandleDiscoveredRoomClicked();
            Assert.That(ui.JoinIpInput.text, Is.EqualTo(ui.Lan.DiscoveredRoomIp));
            Assert.That(ui.JoinIpInput.text, Is.Not.Empty);

            // Union con IP + PIN correctos: CONECTADO.
            ui.JoinPinInput.text = HostPin;
            ui.Lan.HandleJoinConnectClicked();

            hostManager.TickNetwork(0d);
            clientManager.TickNetwork(0d);

            Assert.That(clientManager.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            Assert.That(ui.JoinStatusText.text, Is.EqualTo("CONECTADO"));

            // StartShift del host fija la variante LanClient en el cliente.
            Assert.That(hostManager.HostRequestStartShift(1.5), Is.True);
            clientManager.TickNetwork(0d);

            Assert.That(careerManager.PendingCoopVariant, Is.EqualTo(CoopPlayVariant.LanClient));
            Assert.That(careerManager.PendingPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
        }

        // ------------------------------------------------------------------
        // Navegacion con mando en el lobby LAN
        // ------------------------------------------------------------------

        [Test]
        public void LanLobby_GamepadNavigation_BlocksHeaderStealAndFocusesControls()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                CareerManager careerManager = CreateCareerManager("LanUi_GamepadNavCareer");
                MenuUi ui = CreateMenuUi(careerManager);

                EventSystem eventSystem = CreateTemporaryEventSystem();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

                var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
                _transports.Add(hostTransport);
                _transports.Add(clientTransport);

                LanNetworkSessionManager hostManager = CreateManager(hostTransport, "LanUi_GamepadNavHostManager");

                ui.Lan.SetNetworkSessionManagerForTest(hostManager);
                ui.Lan.SetLocalIpProviderForTest(() => "127.0.0.1");
                ui.Lan.SetExplicitHostPinForTest(HostPin);

                ui.Menu.CreateAndSelectProfile("Conductor Nav UI");

                CanvasGroup headerCanvasGroup = ReadHeaderCanvasGroup(ui.Menu);
                Assert.That(headerCanvasGroup, Is.Not.Null, "El header debe tener CanvasGroup para la prueba.");

                // Vista Host: la cabecera queda bloqueada y sin recepcion de raycasts.
                ui.Lan.OpenHostLobby(careerManager);
                Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Host));
                Assert.That(headerCanvasGroup.interactable, Is.False);
                Assert.That(headerCanvasGroup.blocksRaycasts, Is.False);
                Assert.That(ui.HostStartButton.interactable, Is.False, "Sin P2 no se puede iniciar la jornada.");

                // Sin P2, una seleccion externa no deja el foco atrapado fuera de View_LanHost.
                eventSystem.SetSelectedGameObject(ui.HeaderButton.gameObject);
                QueueNeutralGamepadState(gamepad);
                InvokeMenuUpdate(ui.Menu);

                GameObject selectedHost = eventSystem.currentSelectedGameObject;
                Assert.That(
                    selectedHost == null || selectedHost.transform.IsChildOf(ui.HostView.transform),
                    Is.True,
                    "Sin P2, el foco no debe quedar atrapado fuera de View_LanHost.");

                // P2 conectado: INICIAR JORNADA se habilita y recibe el foco automaticamente.
                MethodInfo setHostPlayerTwoConnected = typeof(LanLobbyMenuController).GetMethod(
                    "SetHostPlayerTwoConnected",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(setHostPlayerTwoConnected, Is.Not.Null);
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);
                setHostPlayerTwoConnected.Invoke(ui.Lan, new object[] { true, "Invitado Nav UI" });

                Assert.That(ui.HostStartButton.interactable, Is.True);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(ui.HostStartButton.gameObject));

                // Vista Join: cabecera bloqueada y foco inicial en el campo de IP.
                ui.Lan.OpenJoinLobby(careerManager);
                Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Join));
                Assert.That(headerCanvasGroup.interactable, Is.False);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(ui.JoinIpInput.gameObject));

                // Una seleccion externa vuelve a caer dentro de View_LanJoin tras Update.
                eventSystem.SetSelectedGameObject(ui.HeaderButton.gameObject);
                QueueNeutralGamepadState(gamepad);
                InvokeMenuUpdate(ui.Menu);

                GameObject selectedJoin = eventSystem.currentSelectedGameObject;
                Assert.That(selectedJoin, Is.Not.Null);
                Assert.That(
                    selectedJoin.transform.IsChildOf(ui.JoinView.transform),
                    Is.True,
                    "El foco debe regresar a un control de View_LanJoin.");

                // Al volver al Hub la cabecera recupera interaccion y raycasts.
                ui.Menu.ShowSection(MainMenuSection.Hub);
                Assert.That(headerCanvasGroup.interactable, Is.True);
                Assert.That(headerCanvasGroup.blocksRaycasts, Is.True);
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void LanLobbyJoin_GamepadNavigation_ReachesDiscoveredRoomButtonWhenVisible()
        {
            CareerManager careerManager = CreateCareerManager("LanUi_DiscoveredNavCareer");
            MenuUi ui = CreateMenuUi(careerManager);

            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            CreateManager(hostTransport, "LanUi_DiscoveredNavHostManager");
            LanNetworkSessionManager clientManager = CreateManager(clientTransport, "LanUi_DiscoveredNavClientManager");

            ui.Lan.SetNetworkSessionManagerForTest(clientManager);
            ui.Menu.CreateAndSelectProfile("Conductor Descubrimiento UI");

            ui.Lan.OpenJoinLobby(careerManager);
            Assert.That(ui.Lan.ActiveLobbyView, Is.EqualTo(LanLobbyViewMode.Join));
            Assert.That(ui.Lan.IsDiscoveredRoomVisible, Is.False);

            Button discoveredRoomButton = ui.Lan.JoinDiscoveredRoomButton;
            Assert.That(discoveredRoomButton, Is.Not.Null, "La vista de union debe exponer el boton de sala descubierta.");

            // 1) Sin sala descubierta: IP y PIN bajan al boton de conectar, que sube al PIN.
            Assert.That(ui.JoinIpInput.navigation.selectOnDown, Is.SameAs(ui.JoinConnectButton));
            Assert.That(ui.JoinPinInput.navigation.selectOnDown, Is.SameAs(ui.JoinConnectButton));
            Assert.That(ui.JoinConnectButton.navigation.selectOnUp, Is.SameAs(ui.JoinPinInput));

            // 2) Sala descubierta visible: IP y PIN bajan al boton de sala y este conecta con el de conectar.
            InvokeSetDiscoveredRoomVisible(ui.Lan, true);

            Assert.That(ui.Lan.IsDiscoveredRoomVisible, Is.True);
            Assert.That(ui.JoinIpInput.navigation.selectOnDown, Is.SameAs(discoveredRoomButton));
            Assert.That(ui.JoinPinInput.navigation.selectOnDown, Is.SameAs(discoveredRoomButton));
            Assert.That(discoveredRoomButton.navigation.selectOnUp, Is.SameAs(ui.JoinIpInput));
            Assert.That(discoveredRoomButton.navigation.selectOnDown, Is.SameAs(ui.JoinConnectButton));
            Assert.That(ui.JoinConnectButton.navigation.selectOnUp, Is.SameAs(discoveredRoomButton));

            // 3) Al ocultar la sala, la navegacion vuelve a los campos de IP/PIN y al boton de conectar.
            InvokeSetDiscoveredRoomVisible(ui.Lan, false);

            Assert.That(ui.Lan.IsDiscoveredRoomVisible, Is.False);
            Assert.That(ui.JoinIpInput.navigation.selectOnDown, Is.SameAs(ui.JoinConnectButton));
            Assert.That(ui.JoinPinInput.navigation.selectOnDown, Is.SameAs(ui.JoinConnectButton));
            Assert.That(ui.JoinConnectButton.navigation.selectOnUp, Is.SameAs(ui.JoinPinInput));
        }

        // ------------------------------------------------------------------
        // Auditoria de escena
        // ------------------------------------------------------------------

        [Test, Category("Scene")]
        public void MainMenuScene_ContainsCoopPopoverAndLanLobby_WithAccessibleAudit()
        {
            Assert.That(File.Exists(SplitScreenIconPath), Is.True, $"Falta el icono '{SplitScreenIconPath}'.");
            Assert.That(File.Exists(LanIconPath), Is.True, $"Falta el icono '{LanIconPath}'.");
            Assert.That(
                AssetDatabase.LoadAssetAtPath<Sprite>(SplitScreenIconPath),
                Is.Not.Null,
                $"'{SplitScreenIconPath}' debe estar importado como Sprite.");
            Assert.That(
                AssetDatabase.LoadAssetAtPath<Sprite>(LanIconPath),
                Is.Not.Null,
                $"'{LanIconPath}' debe estar importado como Sprite.");
            Assert.That(File.Exists(MainMenuScenePath), Is.True, $"Falta la escena '{MainMenuScenePath}'.");

            Scene scene = OpenSceneForInspection(MainMenuScenePath);
            MainMenuUIController menu = FindInScene<MainMenuUIController>(scene);
            Assert.That(menu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");

            LanLobbyMenuController lan = FindInScene<LanLobbyMenuController>(scene);
            Assert.That(lan, Is.Not.Null, "Falta LanLobbyMenuController en MainMenuScene.");

            var menuSerialized = new SerializedObject(menu);
            SerializedProperty wiredController = menuSerialized.FindProperty("_lanLobbyController");
            Assert.That(wiredController, Is.Not.Null);
            Assert.That(
                wiredController.objectReferenceValue,
                Is.SameAs(lan),
                "MainMenuUIController._lanLobbyController debe apuntar al LanLobbyMenuController de la escena.");

            GameObject popover = FindGameObjectInScene(scene, "Panel_CoopModePopover");
            GameObject lobby = FindGameObjectInScene(scene, "Panel_LanLobbyModal");
            Assert.That(popover, Is.Not.Null, "Falta Panel_CoopModePopover.");
            Assert.That(lobby, Is.Not.Null, "Falta Panel_LanLobbyModal.");

            foreach (string viewName in new[] { "View_LanHost", "View_LanJoin" })
            {
                GameObject view = FindGameObjectInScene(scene, viewName);
                Assert.That(view, Is.Not.Null, $"Falta {viewName}.");

                RectTransform viewRect = view.GetComponent<RectTransform>();
                Assert.That(viewRect, Is.Not.Null, $"{viewName} debe tener RectTransform.");
                Assert.That(
                    viewRect.offsetMin.x,
                    Is.EqualTo(32f).Within(FloatTolerance),
                    $"{viewName} debe tener offsetMin.x = 32.");
                Assert.That(
                    viewRect.offsetMax.x,
                    Is.EqualTo(-32f).Within(FloatTolerance),
                    $"{viewName} debe tener offsetMax.x = -32.");
            }

            Transform[] popoverChildren = popover.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < popoverChildren.Length; i++)
            {
                string childName = popoverChildren[i].name;
                Assert.That(
                    childName,
                    Is.Not.EqualTo("Text_CoopOptionPrimarySubtitle"),
                    "Panel_CoopModePopover no debe contener Text_CoopOptionPrimarySubtitle.");
                Assert.That(
                    childName,
                    Is.Not.EqualTo("Text_CoopOptionSecondarySubtitle"),
                    "Panel_CoopModePopover no debe contener Text_CoopOptionSecondarySubtitle.");
            }

            foreach (string inputName in new[] { "Input_LanHostIp", "Input_LanPin" })
            {
                GameObject inputGo = FindGameObjectInScene(scene, inputName);
                Assert.That(inputGo, Is.Not.Null, $"Falta {inputName}.");
                Assert.That(inputGo.GetComponent<TMP_InputField>(), Is.Not.Null, $"{inputName} debe ser TMP_InputField.");
                Assert.That(
                    inputGo.GetComponent<GamepadFriendlyInputField>(),
                    Is.Not.Null,
                    $"{inputName} debe tener GamepadFriendlyInputField.");
            }

            foreach (string buttonName in NoneNavigationButtons)
            {
                Button button = FindButtonInScene(scene, buttonName);
                Assert.That(button, Is.Not.Null, $"Falta {buttonName}.");
                Assert.That(
                    button.navigation.mode,
                    Is.EqualTo(Navigation.Mode.None),
                    $"{buttonName} debe tener Navigation.Mode.None.");
            }

            foreach (string buttonName in AutomaticNavigationButtons)
            {
                Button button = FindButtonInScene(scene, buttonName);
                Assert.That(button, Is.Not.Null, $"Falta {buttonName}.");
                Assert.That(
                    button.navigation.mode,
                    Is.EqualTo(Navigation.Mode.Automatic),
                    $"{buttonName} debe tener Navigation.Mode.Automatic.");

                UiButtonHoverAnimator[] animators = button.GetComponents<UiButtonHoverAnimator>();
                Assert.That(
                    animators.Length,
                    Is.EqualTo(1),
                    $"{buttonName} debe tener exactamente un UiButtonHoverAnimator.");
            }

            AssertTmpFontSizes(popover);
            AssertTmpFontSizes(lobby);
            AssertNoForbiddenNames(popover);
            AssertNoForbiddenNames(lobby);
        }

        // ------------------------------------------------------------------
        // Utilidades de UI en memoria
        // ------------------------------------------------------------------

        private MenuUi CreateMenuUi(CareerManager careerManager)
        {
            var ui = new MenuUi();
            ui.Root = Track(new GameObject("MainMenuUIController_LanUi"));
            ui.Menu = ui.Root.AddComponent<MainMenuUIController>();

            ui.HubPanel = Track(new GameObject("Panel_GameHub", typeof(RectTransform), typeof(Image)));
            ui.HubPanel.transform.SetParent(ui.Root.transform, false);

            ui.HeaderPanel = Track(new GameObject("Panel_Header", typeof(RectTransform), typeof(CanvasGroup)));
            ui.HeaderPanel.transform.SetParent(ui.Root.transform, false);
            ui.HeaderButton = CreateButton("Btn_LanHeaderNav", ui.HeaderPanel.transform);

            var playShiftGo = Track(new GameObject(
                "Btn_PlayShift",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button)));
            playShiftGo.transform.SetParent(ui.HubPanel.transform, false);
            ui.PlayShiftButton = playShiftGo.GetComponent<Button>();

            var playTitleGo = Track(new GameObject(
                "Text_PlayShiftTitle",
                typeof(RectTransform),
                typeof(TextMeshProUGUI)));
            playTitleGo.transform.SetParent(playShiftGo.transform, false);
            ui.PlayShiftTitle = playTitleGo.GetComponent<TMP_Text>();

            var toggleGo = Track(new GameObject(
                "Btn_ToggleCoopMode",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline),
                typeof(Button)));
            toggleGo.transform.SetParent(ui.HubPanel.transform, false);
            ui.ToggleButton = toggleGo.GetComponent<Button>();
            ui.ToggleOutline = toggleGo.GetComponent<Outline>();

            var toggleIconGo = Track(new GameObject("Icon_ToggleCoopMode", typeof(RectTransform), typeof(Image)));
            toggleIconGo.transform.SetParent(toggleGo.transform, false);

            ui.PopoverPanel = Track(new GameObject(
                "Panel_CoopModePopover",
                typeof(RectTransform),
                typeof(Image)));
            ui.PopoverPanel.transform.SetParent(ui.HubPanel.transform, false);
            ui.PopoverPanel.SetActive(false);

            ui.PrimaryButton = CreatePopoverOption(
                ui.PopoverPanel.transform,
                "Primary",
                "PANTALLA DIVIDIDA",
                "2 jugadores en el mismo equipo",
                out ui.PrimaryTitle,
                out ui.PrimarySubtitle);
            ui.SecondaryButton = CreatePopoverOption(
                ui.PopoverPanel.transform,
                "Secondary",
                "LAN",
                "2 jugadores en red local",
                out ui.SecondaryTitle,
                out ui.SecondarySubtitle);

            ui.LobbyPanel = Track(new GameObject(
                "Panel_LanLobbyModal",
                typeof(RectTransform),
                typeof(Image)));
            ui.LobbyPanel.transform.SetParent(ui.Root.transform, false);
            ui.LobbyPanel.SetActive(false);

            ui.HostView = CreateView(ui.LobbyPanel.transform, "View_LanHost");
            ui.JoinView = CreateView(ui.LobbyPanel.transform, "View_LanJoin");

            ui.HostIpText = CreateText("Text_LanHostIpValue", ui.HostView.transform, "0.0.0.0");
            ui.HostPinText = CreateText("Text_LanHostPinValue", ui.HostView.transform, "0000");
            CreateText("Text_LanHostP1Name", ui.HostView.transform, "Host");

            var p2Card = new GameObject(
                "Card_LanHostP2",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            p2Card.transform.SetParent(ui.HostView.transform, false);
            ui.HostP2Outline = p2Card.GetComponent<Outline>();
            CreateImage("Icon_LanPlayer2", p2Card.transform);
            ui.HostP2Title = CreateText("Text_LanHostP2Title", p2Card.transform, "ESPERANDO JUGADOR 2");
            ui.HostP2Subtitle = CreateText("Text_LanHostP2Subtitle", p2Card.transform, "Comparte la IP y el PIN");
            ui.HostP2Status = CreateText("Text_LanHostP2Status", p2Card.transform, "ESPERANDO");

            CreateButton("Btn_LanHostBack", ui.HostView.transform);
            ui.HostStartButton = CreateButton("Btn_LanHostStartShift", ui.HostView.transform);

            ui.JoinIpInput = CreateInput("Input_LanHostIp", ui.JoinView.transform);
            ui.JoinPinInput = CreateInput("Input_LanPin", ui.JoinView.transform);
            CreateImage("Img_LanJoinStatusDot", ui.JoinView.transform);
            ui.JoinStatusText = CreateText("Text_LanJoinStatus", ui.JoinView.transform, "SIN CONECTAR");
            ui.JoinHelpText = CreateText(
                "Text_LanJoinHelp",
                ui.JoinView.transform,
                "Introduce la dirección IP del host y el PIN de la sala.");

            ui.DiscoveredButton = CreateButton("Btn_LanDiscoveredRoom", ui.JoinView.transform);
            CreateText("Text_LanDiscoveredRoomLabel", ui.DiscoveredButton.transform, "Sala encontrada");
            ui.DiscoveredButton.gameObject.SetActive(false);

            CreateButton("Btn_LanJoinBack", ui.JoinView.transform);
            ui.JoinConnectButton = CreateButton("Btn_LanJoinConnect", ui.JoinView.transform);

            var lanGo = Track(new GameObject("LanLobbyMenuController"));
            lanGo.transform.SetParent(ui.Root.transform, false);
            ui.Lan = lanGo.AddComponent<LanLobbyMenuController>();

            var serialized = new SerializedObject(ui.Menu);
            serialized.FindProperty("_playShiftButton").objectReferenceValue = ui.PlayShiftButton;
            serialized.FindProperty("_headerPanel").objectReferenceValue = ui.HeaderPanel;
            serialized.FindProperty("_headerCanvasGroup").objectReferenceValue = ui.HeaderPanel.GetComponent<CanvasGroup>();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            ui.Menu.SetSectionPanels(null, ui.HubPanel, null, null, null, null);
            ui.Menu.SetReferences(careerManager, gameplaySceneName: string.Empty);
            ui.Menu.SetConnectedGamepadCountProviderForTest(() => 0);
            ui.Menu.RefreshCoopModeUi();

            return ui;
        }

        private static Button CreatePopoverOption(
            Transform parent,
            string optionId,
            string title,
            string subtitle,
            out TMP_Text titleText,
            out TMP_Text subtitleText)
        {
            var go = new GameObject(
                "Btn_CoopOption" + optionId,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(Outline));
            go.transform.SetParent(parent, false);

            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            CreateImage("Icon_CoopOption" + optionId, go.transform);
            titleText = CreateText("Text_CoopOption" + optionId + "Title", go.transform, title);
            subtitleText = CreateText("Text_CoopOption" + optionId + "Subtitle", go.transform, subtitle);
            return button;
        }

        private static Button CreateButton(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            return button;
        }

        private static GameObject CreateView(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Image>();
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 18f;
            return tmp;
        }

        private static TMP_InputField CreateInput(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            go.transform.SetParent(parent, false);

            var input = go.GetComponent<TMP_InputField>();
            input.targetGraphic = go.GetComponent<Image>();

            var textAreaGo = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGo.transform.SetParent(go.transform, false);
            var textAreaRt = textAreaGo.GetComponent<RectTransform>();
            textAreaRt.anchorMin = Vector2.zero;
            textAreaRt.anchorMax = Vector2.one;
            textAreaRt.offsetMin = new Vector2(12f, 6f);
            textAreaRt.offsetMax = new Vector2(-12f, -6f);

            var placeholderGo = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            placeholderGo.transform.SetParent(textAreaGo.transform, false);
            var placeholder = placeholderGo.GetComponent<TextMeshProUGUI>();
            placeholder.text = "Placeholder";
            placeholder.fontSize = 18f;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(textAreaGo.transform, false);
            var textComponent = textGo.GetComponent<TextMeshProUGUI>();
            textComponent.fontSize = 18f;

            input.textViewport = textAreaRt;
            input.textComponent = textComponent;
            input.placeholder = placeholder;
            return input;
        }

        // ------------------------------------------------------------------
        // Utilidades de gestion
        // ------------------------------------------------------------------

        private GameObject Track(GameObject go)
        {
            _objects.Add(go);
            return go;
        }

        private CareerManager CreateCareerManager(string name)
        {
            string tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_LanUi_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            _tempDirectories.Add(tempDirectory);

            var go = Track(new GameObject(name));
            var manager = go.AddComponent<CareerManager>();
            manager.Initialize(new JsonSaveGameRepository(tempDirectory));
            return manager;
        }

        private LanNetworkSessionManager CreateManager(ILanTransport transport, string name)
        {
            var go = Track(new GameObject(name));
            var manager = go.AddComponent<LanNetworkSessionManager>();
            _managers.Add(manager);
            manager.InitializeForTest(transport, () => 0d);
            return manager;
        }

        private EventSystem CreateTemporaryEventSystem()
        {
            var go = new GameObject(
                "EventSystem_LanLobbyNavTest",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            _tempEventSystem = go.GetComponent<EventSystem>();

            MethodInfo eventSystemOnEnable = typeof(EventSystem).GetMethod(
                "OnEnable",
                BindingFlags.Instance | BindingFlags.NonPublic);
            eventSystemOnEnable?.Invoke(_tempEventSystem, null);

            EventSystem.current = _tempEventSystem;
            return _tempEventSystem;
        }

        private static void QueueNeutralGamepadState(Gamepad gamepad)
        {
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            InputSystem.Update();
        }

        private static void InvokeMenuUpdate(MainMenuUIController menu)
        {
            MethodInfo updateMethod = typeof(MainMenuUIController).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(updateMethod, Is.Not.Null, "MainMenuUIController debe exponer Update para la prueba.");
            updateMethod.Invoke(menu, null);
        }

        private static CanvasGroup ReadHeaderCanvasGroup(MainMenuUIController menu)
        {
            var serialized = new SerializedObject(menu);
            SerializedProperty property = serialized.FindProperty("_headerCanvasGroup");
            Assert.That(property, Is.Not.Null, "MainMenuUIController debe exponer _headerCanvasGroup.");
            return property.objectReferenceValue as CanvasGroup;
        }

        private static void InvokeSetDiscoveredRoomVisible(LanLobbyMenuController controller, bool visible)
        {
            MethodInfo method = typeof(LanLobbyMenuController).GetMethod(
                "SetDiscoveredRoomVisible",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "LanLobbyMenuController debe exponer SetDiscoveredRoomVisible para la prueba.");
            method.Invoke(controller, new object[] { visible });
        }

        private static void ClearNetworkSessionInstance()
        {
            FieldInfo instanceField = typeof(LanNetworkSessionManager).GetField(
                "<Instance>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic);
            instanceField?.SetValue(null, null);
        }

        private static ShiftSchedule BuildSchedule() =>
            new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 30));

        private static void AssertColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(FloatTolerance));
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(FloatTolerance));
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(FloatTolerance));
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(FloatTolerance));
        }

        private static void AssertPopoverSubtitlesHidden(LanLobbyMenuController controller)
        {
            AssertPopoverSubtitleHidden(
                ReadSerializedText(controller, "_optionPrimarySubtitle"),
                "Subtitulo primario del popover");
            AssertPopoverSubtitleHidden(
                ReadSerializedText(controller, "_optionSecondarySubtitle"),
                "Subtitulo secundario del popover");
        }

        private static void AssertPopoverSubtitleHidden(TMP_Text subtitle, string label)
        {
            if (subtitle == null)
            {
                return;
            }

            Assert.That(subtitle.gameObject.activeSelf, Is.False, $"{label} debe estar oculto.");
            Assert.That(subtitle.text, Is.EqualTo(string.Empty), $"{label} debe estar vacio.");
        }

        private static TMP_Text ReadSerializedText(LanLobbyMenuController controller, string fieldName)
        {
            FieldInfo field = typeof(LanLobbyMenuController).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.GetValue(controller) as TMP_Text;
        }

        // ------------------------------------------------------------------
        // Utilidades de escena
        // ------------------------------------------------------------------

        private Scene OpenSceneForInspection(string scenePath)
        {
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                return existing;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            _openedScenes.Add(scene);
            Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"No se pudo cargar '{scenePath}'.");
            return scene;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T component = roots[i].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindGameObjectInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < children.Length; j++)
                {
                    if (string.Equals(children[j].name, name, StringComparison.Ordinal))
                    {
                        return children[j].gameObject;
                    }
                }
            }

            return null;
        }

        private static Button FindButtonInScene(Scene scene, string name)
        {
            GameObject go = FindGameObjectInScene(scene, name);
            return go != null ? go.GetComponent<Button>() : null;
        }

        private static void AssertTmpFontSizes(GameObject root)
        {
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                Assert.That(
                    texts[i].fontSize,
                    Is.GreaterThanOrEqualTo(18f),
                    $"El TMP '{texts[i].name}' debe usar un tamano >= 18 px.");
            }
        }

        private static void AssertNoForbiddenNames(GameObject root)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                string name = transforms[i].name;
                Assert.That(name.IndexOf("Avatar", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1),
                    $"Nombre prohibido '{name}' en el nuevo arbol de UI.");
                Assert.That(name.IndexOf("DriverModel", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1),
                    $"Nombre prohibido '{name}' en el nuevo arbol de UI.");
                Assert.That(name.IndexOf("DriverCharacter", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1),
                    $"Nombre prohibido '{name}' en el nuevo arbol de UI.");
            }
        }

        private sealed class MenuUi
        {
            public GameObject Root;
            public MainMenuUIController Menu;
            public LanLobbyMenuController Lan;
            public GameObject HubPanel;
            public GameObject HeaderPanel;
            public Button HeaderButton;
            public Button PlayShiftButton;
            public TMP_Text PlayShiftTitle;
            public Button ToggleButton;
            public Outline ToggleOutline;
            public GameObject PopoverPanel;
            public Button PrimaryButton;
            public Button SecondaryButton;
            public TMP_Text PrimaryTitle;
            public TMP_Text PrimarySubtitle;
            public TMP_Text SecondaryTitle;
            public TMP_Text SecondarySubtitle;
            public GameObject LobbyPanel;
            public GameObject HostView;
            public GameObject JoinView;
            public TMP_Text HostIpText;
            public TMP_Text HostPinText;
            public Outline HostP2Outline;
            public TMP_Text HostP2Title;
            public TMP_Text HostP2Subtitle;
            public TMP_Text HostP2Status;
            public Button HostStartButton;
            public TMP_InputField JoinIpInput;
            public TMP_InputField JoinPinInput;
            public TMP_Text JoinStatusText;
            public TMP_Text JoinHelpText;
            public Button DiscoveredButton;
            public Button JoinConnectButton;
        }
    }
}
