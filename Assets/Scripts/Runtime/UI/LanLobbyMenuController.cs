using System;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>Paso actual del popover de seleccion de modo cooperativo.</summary>
    public enum CoopPopoverStep
    {
        Closed = 0,
        ModeChoice = 1,
        LanRoleChoice = 2
    }

    /// <summary>Vista activa del lobby LAN.</summary>
    public enum LanLobbyViewMode
    {
        None = 0,
        Host = 1,
        Join = 2
    }

    /// <summary>
    /// Controla el popover de seleccion cooperativa y el lobby LAN de dos pasos
    /// (crear sala o unirse) desde el menu principal.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LanLobbyMenuController : MonoBehaviour
    {
        private const string PrimarySplitScreenTitle = "PANTALLA DIVIDIDA";
        private const string PrimarySplitScreenSubtitleReady = "2 jugadores en el mismo equipo";
        private const string PrimarySplitScreenSubtitleMissing = "Requiere al menos 1 mando";
        private const string SecondaryLanTitle = "LAN";
        private const string SecondaryLanSubtitle = "2 jugadores en red local";
        private const string PrimaryHostTitle = "CREAR SALA";
        private const string PrimaryHostSubtitle = "Abre una sala en tu red local";
        private const string SecondaryJoinTitle = "UNIRSE A PARTIDA";
        private const string SecondaryJoinSubtitle = "Conecta mediante IP y contraseña";
        private const string HostWaitingStatus = "ESPERANDO";
        private const string HostConnectedStatus = "\u2713 CONECTADO";
        private const string JoinIdleStatus = "SIN CONECTAR";
        private const string JoinConnectingStatus = "CONECTANDO";
        private const string JoinConnectedStatus = "CONECTADO";
        private const string JoinDisconnectedStatus = "DESCONECTADO";
        private const string JoinWrongPinStatus = "CONTRASEÑA INCORRECTA";
        private const string JoinErrorStatus = "ERROR";

        [Header("Popover cooperativo")]
        [SerializeField] private GameObject _popoverPanel;
        [SerializeField] private Button _optionPrimaryButton;
        [SerializeField] private Image _optionPrimaryBg;
        [SerializeField] private Outline _optionPrimaryOutline;
        [SerializeField] private Image _optionPrimaryIcon;
        [SerializeField] private TMP_Text _optionPrimaryTitle;
        [SerializeField] private TMP_Text _optionPrimarySubtitle;
        [SerializeField] private Button _optionSecondaryButton;
        [SerializeField] private Image _optionSecondaryBg;
        [SerializeField] private Outline _optionSecondaryOutline;
        [SerializeField] private Image _optionSecondaryIcon;
        [SerializeField] private TMP_Text _optionSecondaryTitle;
        [SerializeField] private TMP_Text _optionSecondarySubtitle;
        [SerializeField] private Sprite _splitScreenSprite;
        [SerializeField] private Sprite _lanSprite;

        [Header("Lobby LAN")]
        [SerializeField] private GameObject _lobbyPanel;
        [SerializeField] private GameObject _hostViewRoot;
        [SerializeField] private GameObject _joinViewRoot;
        [SerializeField] private TMP_Text _hostIpValueText;
        [SerializeField] private TMP_Text _hostPinValueText;
        [SerializeField] private TMP_Text _hostP1NameText;
        [SerializeField] private Outline _hostP2CardOutline;
        [SerializeField] private Image _hostP2Icon;
        [SerializeField] private TMP_Text _hostP2TitleText;
        [SerializeField] private TMP_Text _hostP2SubtitleText;
        [SerializeField] private TMP_Text _hostP2StatusText;
        [SerializeField] private Button _hostBackButton;
        [SerializeField] private Button _hostStartShiftButton;
        [SerializeField] private TMP_InputField _joinIpInput;
        [SerializeField] private TMP_InputField _joinPinInput;
        [SerializeField] private Image _joinStatusDot;
        [SerializeField] private TMP_Text _joinStatusText;
        [SerializeField] private TMP_Text _joinHelpText;
        [SerializeField] private Button _joinDiscoveredRoomButton;
        [SerializeField] private TMP_Text _joinDiscoveredRoomLabel;
        [SerializeField] private Button _joinBackButton;
        [SerializeField] private Button _joinConnectButton;

        private Action _onLaunchSplitScreen;
        private Action<CoopPlayVariant> _onLaunchLan;
        private Action _onReturnToHub;
        private Func<string> _localIpProvider;
        private LanNetworkSessionManager _networkSessionManager;
        private CareerManager _careerManager;
        private MainMenuUIController _mainMenu;
        private CoopPopoverStep _popoverStep = CoopPopoverStep.Closed;
        private LanLobbyViewMode _activeLobbyView = LanLobbyViewMode.None;
        private string _explicitHostPin;
        private string _hostIp = string.Empty;
        private string _hostPin = string.Empty;
        private string _lastErrorMessage = string.Empty;
        private string _discoveredRoomIp = string.Empty;
        private bool _splitScreenAvailable = true;
        private bool _networkSubscribed;

        /// <summary>Indica si el popover cooperativo esta visible.</summary>
        public bool IsPopoverOpen => _popoverStep != CoopPopoverStep.Closed;

        /// <summary>Paso actual del popover cooperativo.</summary>
        public CoopPopoverStep PopoverStep => _popoverStep;

        /// <summary>Vista activa del lobby LAN.</summary>
        public LanLobbyViewMode ActiveLobbyView => _activeLobbyView;

        /// <summary>Direccion IPv4 anunciada por el host.</summary>
        public string HostIp => _hostIp;

        /// <summary>PIN de cuatro digitos de la sala.</summary>
        public string HostPin => _hostPin;

        /// <summary>Ultimo mensaje de error mostrado en el lobby.</summary>
        public string LastErrorMessage => _lastErrorMessage;

        /// <summary>Indica si la tarjeta de pantalla dividida acepta interaccion.</summary>
        public bool IsSplitScreenCardInteractable =>
            _optionPrimaryButton != null && _optionPrimaryButton.interactable;

        /// <summary>Indica si hay una sala descubierta visible en la vista de union.</summary>
        public bool IsDiscoveredRoomVisible =>
            _joinDiscoveredRoomButton != null && _joinDiscoveredRoomButton.gameObject.activeSelf;

        /// <summary>Direccion IPv4 de la sala descubierta.</summary>
        public string DiscoveredRoomIp => _discoveredRoomIp;

        /// <summary>Boton de arranque de jornada del host.</summary>
        public Button HostStartShiftButton => _hostStartShiftButton;

        /// <summary>Boton de conexion del invitado.</summary>
        public Button JoinConnectButton => _joinConnectButton;

        /// <summary>Boton de sala descubierta en la vista de union.</summary>
        public Button JoinDiscoveredRoomButton => _joinDiscoveredRoomButton;

        /// <summary>Campo de entrada de la IP del host.</summary>
        public TMP_InputField JoinIpInput => _joinIpInput;

        /// <summary>Campo de entrada del PIN de la sala.</summary>
        public TMP_InputField JoinPinInput => _joinPinInput;

        /// <summary>Boton principal del popover cooperativo.</summary>
        public Button OptionPrimaryButton => _optionPrimaryButton;

        /// <summary>Boton secundario del popover cooperativo.</summary>
        public Button OptionSecondaryButton => _optionSecondaryButton;

        /// <summary>Boton de retroceso de la vista de host.</summary>
        public Button HostBackButton => _hostBackButton;

        /// <summary>Boton de retroceso de la vista de union.</summary>
        public Button JoinBackButton => _joinBackButton;

        /// <summary>Indica si el panel del lobby esta visible.</summary>
        public bool IsLobbyOpen => _lobbyPanel != null && _lobbyPanel.activeSelf;

        /// <summary>Raiz visual de la vista activa del lobby.</summary>
        public GameObject ActiveLobbyViewRoot
        {
            get
            {
                if (_activeLobbyView == LanLobbyViewMode.Host)
                {
                    return _hostViewRoot;
                }

                return _activeLobbyView == LanLobbyViewMode.Join ? _joinViewRoot : null;
            }
        }

        private void Awake()
        {
            _mainMenu = GetComponentInParent<MainMenuUIController>();
            ResolveVisualReferences();
            WireButtonListeners();
        }

        private void OnDisable()
        {
            UnsubscribeNetworkEvents();
        }

        private void OnDestroy()
        {
            UnwireButtonListeners();
            UnsubscribeNetworkEvents();
        }

        /// <summary>Inyecta el gestor de red para pruebas sin resolver la instancia global.</summary>
        public void SetNetworkSessionManagerForTest(LanNetworkSessionManager manager)
        {
            UnsubscribeNetworkEvents();
            _networkSessionManager = manager;
            SubscribeNetworkEvents();
        }

        /// <summary>Fija un PIN explicito para pruebas deterministas.</summary>
        public void SetExplicitHostPinForTest(string pin)
        {
            _explicitHostPin = pin;
        }

        /// <summary>Inyecta un proveedor de IP local para pruebas.</summary>
        public void SetLocalIpProviderForTest(Func<string> provider)
        {
            _localIpProvider = provider;
        }

        /// <summary>Enlaza las acciones de lanzamiento y vuelta al garaje.</summary>
        public void SetLaunchCallbacks(
            Action onLaunchSplitScreen,
            Action<CoopPlayVariant> onLaunchLan,
            Action onReturnToHub)
        {
            _onLaunchSplitScreen = onLaunchSplitScreen;
            _onLaunchLan = onLaunchLan;
            _onReturnToHub = onReturnToHub;
        }

        /// <summary>Abre el popover cooperativo en el primer paso.</summary>
        public void OpenPopover(bool splitScreenAvailable)
        {
            ResolveVisualReferences();
            WireButtonListeners();
            _popoverStep = CoopPopoverStep.ModeChoice;
            _splitScreenAvailable = splitScreenAvailable;

            if (_popoverPanel != null)
            {
                _popoverPanel.SetActive(true);
                _popoverPanel.transform.SetAsLastSibling();
            }

            ApplyModeChoiceVisuals();
            RefreshSplitScreenAvailability(splitScreenAvailable);
            SelectPopoverDefaultControl();
        }

        /// <summary>Cierra el popover cooperativo.</summary>
        public void ClosePopover()
        {
            _popoverStep = CoopPopoverStep.Closed;
            if (_popoverPanel != null)
            {
                _popoverPanel.SetActive(false);
            }
        }

        /// <summary>Actualiza la disponibilidad de la pantalla dividida.</summary>
        public void RefreshSplitScreenAvailability(bool splitScreenAvailable)
        {
            _splitScreenAvailable = splitScreenAvailable;

            if (_optionPrimaryButton != null)
            {
                _optionPrimaryButton.interactable = _popoverStep == CoopPopoverStep.LanRoleChoice
                    ? true
                    : splitScreenAvailable;
            }

            if (_popoverStep != CoopPopoverStep.LanRoleChoice)
            {
                CampusUiThemeAsset theme = ResolveTheme();
                if (_optionPrimaryBg != null)
                {
                    _optionPrimaryBg.color = splitScreenAvailable ? theme.PaperSurface : theme.ButtonDisabledBackground;
                }

                if (_optionPrimaryIcon != null)
                {
                    _optionPrimaryIcon.color = splitScreenAvailable ? theme.InkMuted : theme.OffDutyGrey;
                }

                if (_optionPrimaryTitle != null)
                {
                    _optionPrimaryTitle.color = splitScreenAvailable ? theme.InkDark : theme.InkMuted;
                }

                if (_optionPrimarySubtitle != null)
                {
                    _optionPrimarySubtitle.text = string.Empty;
                    _optionPrimarySubtitle.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Acciona la tarjeta principal del popover.</summary>
        public void HandleOptionPrimaryClicked()
        {
            if (_popoverStep == CoopPopoverStep.ModeChoice)
            {
                if (!_splitScreenAvailable)
                {
                    return;
                }

                ClosePopover();
                _onLaunchSplitScreen?.Invoke();
                return;
            }

            if (_popoverStep == CoopPopoverStep.LanRoleChoice)
            {
                ClosePopover();
                OpenHostLobby(ResolveCareerManager());
            }
        }

        /// <summary>Acciona la tarjeta secundaria del popover.</summary>
        public void HandleOptionSecondaryClicked()
        {
            if (_popoverStep == CoopPopoverStep.ModeChoice)
            {
                _popoverStep = CoopPopoverStep.LanRoleChoice;
                ApplyLanRoleVisuals();
                SelectPopoverDefaultControl();
                return;
            }

            if (_popoverStep == CoopPopoverStep.LanRoleChoice)
            {
                ClosePopover();
                OpenJoinLobby(ResolveCareerManager());
            }
        }

        /// <summary>Retrocede un paso en el popover. Devuelve false si ya estaba cerrado.</summary>
        public bool HandlePopoverBack()
        {
            if (_popoverStep == CoopPopoverStep.LanRoleChoice)
            {
                _popoverStep = CoopPopoverStep.ModeChoice;
                ApplyModeChoiceVisuals();
                RefreshSplitScreenAvailability(_splitScreenAvailable);
                SelectPopoverDefaultControl();
                return true;
            }

            if (_popoverStep == CoopPopoverStep.ModeChoice)
            {
                ClosePopover();
                return true;
            }

            return false;
        }

        /// <summary>Abre una sala como host y muestra el lobby.</summary>
        public void OpenHostLobby(CareerManager careerManager)
        {
            ResolveVisualReferences();
            WireButtonListeners();

            if (careerManager != null)
            {
                _careerManager = careerManager;
            }

            CareerState career = ResolveCareer();
            if (career == null)
            {
                SetError("No hay una partida activa para crear la sala.");
                return;
            }

            LanNetworkSessionManager network = ResolveNetworkManager();
            if (network == null)
            {
                SetError("No se pudo inicializar la red local.");
                return;
            }

            string ip = _localIpProvider != null
                ? _localIpProvider()
                : LanLocalAddressResolver.GetBestLocalIPv4Address();
            string pin = LanPinGenerator.IsValidPin(_explicitHostPin)
                ? _explicitHostPin
                : LanPinGenerator.GeneratePin();

            _hostIp = ip ?? string.Empty;
            _hostPin = pin;

            LanPlayerLoadoutDto hostLoadout = LanPlayerLoadoutDto.FromSnapshots(
                career.Economy.Upgrades.Snapshot,
                career.Economy.Cosmetics.Snapshot);

            int daySeed = career.GetCurrentDaySeed();
            int calendarDayNumber = career.Calendar.CurrentShiftNumber;
            string dailyEventId = career.PreviewCurrentDailyEvent()?.Id ?? string.Empty;
            ShiftSchedule schedule = ShiftSchedule.SelectVariableScheduleForDay(daySeed, career.Tuning.Shift);

            bool started = network.StartHosting(
                career.DriverName,
                hostLoadout,
                daySeed,
                calendarDayNumber,
                dailyEventId,
                schedule,
                _hostPin);

            if (!started)
            {
                SetError("No se pudo abrir la sala. Revisa la red local.");
                return;
            }

            _lastErrorMessage = string.Empty;

            if (_hostIpValueText != null)
            {
                _hostIpValueText.text = _hostIp;
            }

            if (_hostPinValueText != null)
            {
                _hostPinValueText.text = _hostPin;
            }

            if (_hostP1NameText != null)
            {
                _hostP1NameText.text = career.DriverName;
            }

            SetHostPlayerTwoConnected(false, string.Empty);
            ShowLobbyView(LanLobbyViewMode.Host);
        }

        /// <summary>Abre la vista de union y comienza a escuchar salas anunciadas.</summary>
        public void OpenJoinLobby(CareerManager careerManager)
        {
            ResolveVisualReferences();
            WireButtonListeners();

            if (careerManager != null)
            {
                _careerManager = careerManager;
            }

            LanNetworkSessionManager network = ResolveNetworkManager();
            if (network != null)
            {
                network.StartDiscoveryScan();
            }

            _lastErrorMessage = string.Empty;
            _discoveredRoomIp = string.Empty;
            SetDiscoveredRoomVisible(false);
            ShowLobbyView(LanLobbyViewMode.Join);
            SetJoinStatus(JoinIdleStatus, "Introduce la direccion IP del host y el PIN de cuatro digitos.", ResolveTheme().TextMutedOnDark);
        }

        /// <summary>Solicita al host iniciar la jornada cooperativa.</summary>
        public void HandleHostStartShiftClicked()
        {
            LanNetworkSessionManager network = ResolveNetworkManager();
            if (network == null)
            {
                return;
            }

            if (!network.LobbyState.CanHostStartShift)
            {
                return;
            }

            if (!network.HostRequestStartShift())
            {
                SetError("No se pudo iniciar la jornada.");
                return;
            }

            _onLaunchLan?.Invoke(CoopPlayVariant.LanHost);
        }

        /// <summary>Valida los datos y solicita la union al host.</summary>
        public void HandleJoinConnectClicked()
        {
            string ip = _joinIpInput != null ? _joinIpInput.text.Trim() : string.Empty;
            string pin = _joinPinInput != null ? _joinPinInput.text.Trim() : string.Empty;
            var config = new LanConnectionConfig(ip, pin);

            if (!config.TryValidateClientConfig(out string error))
            {
                SetJoinStatus(JoinErrorStatus, error, ResolveTheme().AlertRed);
                SetError(error);
                return;
            }

            CareerState career = ResolveCareer();
            LanPlayerLoadoutDto guestLoadout = career != null
                ? LanPlayerLoadoutDto.FromSnapshots(
                    career.Economy.Upgrades.Snapshot,
                    career.Economy.Cosmetics.Snapshot)
                : default;

            string driverName = career != null && !string.IsNullOrWhiteSpace(career.DriverName)
                ? career.DriverName
                : "Jugador 2";

            LanNetworkSessionManager network = ResolveNetworkManager();
            bool joined = network != null && network.JoinRoom(config, driverName, guestLoadout);
            if (!joined)
            {
                SetJoinStatus(JoinErrorStatus, "No se pudo iniciar la conexion.", ResolveTheme().AlertRed);
                SetError("No se pudo iniciar la conexion.");
                return;
            }

            _lastErrorMessage = string.Empty;
            SetJoinStatus(JoinConnectingStatus, "Esperando respuesta del host...", ResolveTheme().SignalAmber);
        }

        /// <summary>Rellena la IP con la sala descubierta y enfoca el PIN.</summary>
        public void HandleDiscoveredRoomClicked()
        {
            if (string.IsNullOrEmpty(_discoveredRoomIp) || _joinIpInput == null)
            {
                return;
            }

            _joinIpInput.text = _discoveredRoomIp;

            if (_joinPinInput == null)
            {
                return;
            }

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_joinPinInput.gameObject);
            }

            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                _joinPinInput.ActivateInputField();
            }
        }

        /// <summary>Abandona el lobby, desconecta la red y vuelve al garaje.</summary>
        public void LeaveLobbyToHub()
        {
            LanNetworkSessionManager network = _networkSessionManager != null
                ? _networkSessionManager
                : LanNetworkSessionManager.Instance;
            network?.DisconnectAndReset(LanDisconnectReason.LocalCancelled);

            UnsubscribeNetworkEvents();
            _activeLobbyView = LanLobbyViewMode.None;
            _lastErrorMessage = string.Empty;

            if (_lobbyPanel != null)
            {
                _lobbyPanel.SetActive(false);
            }

            if (_onReturnToHub != null)
            {
                _onReturnToHub();
                return;
            }

            ResolveMainMenu()?.ShowSection(MainMenuSection.Hub);
        }

        private void ApplyModeChoiceVisuals()
        {
            CampusUiThemeAsset theme = ResolveTheme();

            if (_optionPrimaryTitle != null)
            {
                _optionPrimaryTitle.text = PrimarySplitScreenTitle;
                _optionPrimaryTitle.color = theme.InkDark;
            }

            if (_optionPrimarySubtitle != null)
            {
                _optionPrimarySubtitle.text = string.Empty;
                _optionPrimarySubtitle.gameObject.SetActive(false);
            }

            if (_optionPrimaryIcon != null)
            {
                _optionPrimaryIcon.sprite = _splitScreenSprite;
                _optionPrimaryIcon.color = theme.InkMuted;
                _optionPrimaryIcon.preserveAspect = true;
            }

            if (_optionPrimaryBg != null)
            {
                _optionPrimaryBg.color = theme.PaperSurface;
            }

            if (_optionPrimaryOutline != null)
            {
                _optionPrimaryOutline.effectColor = theme.SignalAmber;
                _optionPrimaryOutline.effectDistance = new Vector2(2f, -2f);
            }

            if (_optionSecondaryTitle != null)
            {
                _optionSecondaryTitle.text = SecondaryLanTitle;
                _optionSecondaryTitle.color = theme.InkDark;
            }

            if (_optionSecondarySubtitle != null)
            {
                _optionSecondarySubtitle.text = string.Empty;
                _optionSecondarySubtitle.gameObject.SetActive(false);
            }

            if (_optionSecondaryIcon != null)
            {
                _optionSecondaryIcon.sprite = _lanSprite;
                _optionSecondaryIcon.color = theme.InkMuted;
                _optionSecondaryIcon.preserveAspect = true;
            }

            if (_optionSecondaryBg != null)
            {
                _optionSecondaryBg.color = theme.PaperSurface;
            }

            if (_optionSecondaryOutline != null)
            {
                _optionSecondaryOutline.effectColor = theme.SignalAmber;
                _optionSecondaryOutline.effectDistance = new Vector2(2f, -2f);
            }

            if (_optionSecondaryButton != null)
            {
                _optionSecondaryButton.interactable = true;
            }
        }

        private void ApplyLanRoleVisuals()
        {
            CampusUiThemeAsset theme = ResolveTheme();

            if (_optionPrimaryTitle != null)
            {
                _optionPrimaryTitle.text = PrimaryHostTitle;
                _optionPrimaryTitle.color = theme.InkDark;
            }

            if (_optionPrimarySubtitle != null)
            {
                _optionPrimarySubtitle.text = string.Empty;
                _optionPrimarySubtitle.gameObject.SetActive(false);
            }

            if (_optionPrimaryIcon != null)
            {
                _optionPrimaryIcon.sprite = _lanSprite;
                _optionPrimaryIcon.color = theme.InkMuted;
            }

            if (_optionPrimaryBg != null)
            {
                _optionPrimaryBg.color = theme.PaperSurface;
            }

            if (_optionPrimaryButton != null)
            {
                _optionPrimaryButton.interactable = true;
            }

            if (_optionSecondaryTitle != null)
            {
                _optionSecondaryTitle.text = SecondaryJoinTitle;
                _optionSecondaryTitle.color = theme.InkDark;
            }

            if (_optionSecondarySubtitle != null)
            {
                _optionSecondarySubtitle.text = string.Empty;
                _optionSecondarySubtitle.gameObject.SetActive(false);
            }

            if (_optionSecondaryIcon != null)
            {
                _optionSecondaryIcon.sprite = _lanSprite;
                _optionSecondaryIcon.color = theme.InkMuted;
            }
        }

        private void ShowLobbyView(LanLobbyViewMode view)
        {
            _activeLobbyView = view;

            if (_lobbyPanel != null)
            {
                _lobbyPanel.SetActive(true);
                _lobbyPanel.transform.SetAsLastSibling();
            }

            if (_hostViewRoot != null)
            {
                _hostViewRoot.SetActive(view == LanLobbyViewMode.Host);
            }

            if (_joinViewRoot != null)
            {
                _joinViewRoot.SetActive(view == LanLobbyViewMode.Join);
            }

            if (view == LanLobbyViewMode.Join)
            {
                RefreshJoinLobbyNavigation();
            }

            ResolveMainMenu()?.ShowSection(MainMenuSection.LanLobby);
        }

        private void SetHostPlayerTwoConnected(bool connected, string guestName)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            if (_hostP2CardOutline != null)
            {
                _hostP2CardOutline.enabled = true;
                _hostP2CardOutline.effectColor = connected ? theme.BusGreen : theme.BorderGranite;
                _hostP2CardOutline.effectDistance = connected
                    ? new Vector2(2f, -2f)
                    : new Vector2(1.2f, -1.2f);
            }

            if (_hostP2Icon != null)
            {
                _hostP2Icon.color = connected ? theme.BusGreen : theme.TextMutedOnDark;
            }

            if (_hostP2TitleText != null)
            {
                _hostP2TitleText.text = connected
                    ? "JUGADOR 2 CONECTADO"
                    : "ESPERANDO JUGADOR 2";
            }

            if (_hostP2SubtitleText != null)
            {
                _hostP2SubtitleText.text = connected
                    ? "Contraseña validada"
                    : "Comparte la IP y el PIN";
            }

            if (_hostP2StatusText != null)
            {
                _hostP2StatusText.text = connected ? HostConnectedStatus : HostWaitingStatus;
                _hostP2StatusText.color = connected ? theme.BusGreen : theme.SignalAmber;
            }

            if (_hostStartShiftButton != null)
            {
                _hostStartShiftButton.interactable = connected;
            }

            if (connected &&
                InputDeviceModeTracker.IsGamepadActive &&
                _activeLobbyView == LanLobbyViewMode.Host &&
                _hostStartShiftButton != null &&
                _hostStartShiftButton.gameObject.activeInHierarchy)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_hostStartShiftButton);
            }
            else if (!connected &&
                     EventSystem.current != null &&
                     _hostStartShiftButton != null &&
                     EventSystem.current.currentSelectedGameObject == _hostStartShiftButton.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void SetJoinStatus(string status, string help, Color color)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            if (_joinStatusDot != null)
            {
                _joinStatusDot.color = color;
            }

            if (_joinStatusText != null)
            {
                _joinStatusText.text = status;
                _joinStatusText.color = color;
            }

            if (_joinHelpText != null)
            {
                _joinHelpText.text = help ?? string.Empty;
                _joinHelpText.color = color == theme.AlertRed ? theme.AlertRed : theme.TextMutedOnDark;
            }

            if (_joinConnectButton != null)
            {
                _joinConnectButton.interactable = status != JoinConnectingStatus;
            }
        }

        private void SetError(string message)
        {
            CampusUiThemeAsset theme = ResolveTheme();
            _lastErrorMessage = message ?? string.Empty;

            if (_joinStatusText != null && _joinStatusText.gameObject.activeInHierarchy)
            {
                SetJoinStatus(JoinErrorStatus, _lastErrorMessage, theme.AlertRed);
            }
            else if (_joinHelpText != null)
            {
                _joinHelpText.text = _lastErrorMessage;
                _joinHelpText.color = theme.AlertRed;
            }
        }

        private void SetDiscoveredRoomVisible(bool visible)
        {
            if (_joinDiscoveredRoomButton != null)
            {
                _joinDiscoveredRoomButton.gameObject.SetActive(visible);
                _joinDiscoveredRoomButton.interactable = visible;
            }

            if (!visible)
            {
                _discoveredRoomIp = string.Empty;

                if (InputDeviceModeTracker.IsGamepadActive &&
                    EventSystem.current != null &&
                    _joinDiscoveredRoomButton != null &&
                    EventSystem.current.currentSelectedGameObject == _joinDiscoveredRoomButton.gameObject)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractable(_joinIpInput, _joinConnectButton);
                }
            }

            RefreshJoinLobbyNavigation();
        }

        private void RefreshJoinLobbyNavigation()
        {
            bool hasDiscovered = _joinDiscoveredRoomButton != null
                && _joinDiscoveredRoomButton.gameObject.activeSelf
                && _joinDiscoveredRoomButton.interactable;

            if (_joinIpInput != null)
            {
                Navigation n = _joinIpInput.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnRight = _joinPinInput;
                n.selectOnDown = hasDiscovered ? (Selectable)_joinDiscoveredRoomButton : _joinConnectButton;
                _joinIpInput.navigation = n;
            }

            if (_joinPinInput != null)
            {
                Navigation n = _joinPinInput.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnLeft = _joinIpInput;
                n.selectOnDown = hasDiscovered ? (Selectable)_joinDiscoveredRoomButton : _joinConnectButton;
                _joinPinInput.navigation = n;
            }

            if (_joinDiscoveredRoomButton != null)
            {
                Navigation n = _joinDiscoveredRoomButton.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = _joinIpInput;
                n.selectOnDown = _joinConnectButton;
                n.selectOnLeft = _joinIpInput;
                n.selectOnRight = _joinPinInput;
                _joinDiscoveredRoomButton.navigation = n;
            }

            if (_joinConnectButton != null)
            {
                Navigation n = _joinConnectButton.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = hasDiscovered
                    ? (Selectable)_joinDiscoveredRoomButton
                    : (_joinPinInput != null ? (Selectable)_joinPinInput : (Selectable)_joinIpInput);
                _joinConnectButton.navigation = n;
            }
        }

        private void HandleLobbyStateChanged(LanLobbyStateSnapshot snapshot)
        {
            if (_activeLobbyView == LanLobbyViewMode.Host)
            {
                if (snapshot.Phase == LanLobbyPhase.HostingGuestConnected &&
                    snapshot.Role == CoopPlayVariant.LanHost)
                {
                    SetHostPlayerTwoConnected(true, snapshot.GuestPlayerName);
                }
                else if (snapshot.Phase == LanLobbyPhase.HostingWaitingGuest)
                {
                    SetHostPlayerTwoConnected(false, string.Empty);
                }
                else if (snapshot.Phase == LanLobbyPhase.Idle)
                {
                    SetHostPlayerTwoConnected(false, string.Empty);
                }
            }
            else if (_activeLobbyView == LanLobbyViewMode.Join)
            {
                HandleJoinLobbyState(snapshot);
            }
        }

        private void HandleJoinLobbyState(LanLobbyStateSnapshot snapshot)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            switch (snapshot.Phase)
            {
                case LanLobbyPhase.ClientConnecting:
                    SetJoinStatus(JoinConnectingStatus, "Esperando respuesta del host...", theme.SignalAmber);
                    break;

                case LanLobbyPhase.ClientConnectedWaitingHost:
                    SetJoinStatus(JoinConnectedStatus, "Conexion establecida. Esperando al host.", theme.BusGreen);
                    break;

                case LanLobbyPhase.Rejected:
                    string status = snapshot.RejectReason == LanRejectReason.InvalidPin
                        ? JoinWrongPinStatus
                        : JoinErrorStatus;
                    SetJoinStatus(status, DescribeReject(snapshot.RejectReason), theme.AlertRed);
                    _lastErrorMessage = DescribeReject(snapshot.RejectReason);
                    break;

                case LanLobbyPhase.Disconnected:
                    SetJoinStatus(JoinDisconnectedStatus, "La conexion se ha cerrado.", theme.AlertRed);
                    break;
            }
        }

        private void HandleDiscoveryUpdated(System.Collections.Generic.IReadOnlyList<LanDiscoveryBeacon> rooms)
        {
            if (_activeLobbyView != LanLobbyViewMode.Join)
            {
                return;
            }

            bool found = false;
            LanDiscoveryBeacon beacon = default;

            if (rooms != null)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (!rooms[i].HasGuest)
                    {
                        beacon = rooms[i];
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                SetDiscoveredRoomVisible(false);
                return;
            }

            _discoveredRoomIp = beacon.HostIp ?? string.Empty;
            if (_joinDiscoveredRoomLabel != null)
            {
                string hostName = string.IsNullOrWhiteSpace(beacon.HostPlayerName)
                    ? "Host"
                    : beacon.HostPlayerName;
                _joinDiscoveredRoomLabel.text =
                    $"Sala encontrada: {hostName} ({beacon.HostIp}) · Rellenar IP";
            }

            SetDiscoveredRoomVisible(true);
        }

        private void HandleStartShiftReceived(LanStartShiftCommand command)
        {
            if (_activeLobbyView == LanLobbyViewMode.Host)
            {
                return;
            }

            _onLaunchLan?.Invoke(CoopPlayVariant.LanClient);
        }

        private void HandleNetworkDisconnected(LanDisconnectReason reason)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            if (_activeLobbyView == LanLobbyViewMode.Host)
            {
                SetHostPlayerTwoConnected(false, string.Empty);
                return;
            }

            if (_activeLobbyView == LanLobbyViewMode.Join)
            {
                SetJoinStatus(JoinDisconnectedStatus, "La conexion se ha cerrado.", theme.AlertRed);
                _lastErrorMessage = "La conexion se ha cerrado.";
                if (_joinConnectButton != null)
                {
                    _joinConnectButton.interactable = true;
                }
            }
        }

        private static string DescribeReject(LanRejectReason reason)
        {
            switch (reason)
            {
                case LanRejectReason.InvalidPin:
                    return "El PIN de la sala no es correcto.";
                case LanRejectReason.RoomFull:
                    return "La sala ya tiene dos jugadores.";
                case LanRejectReason.ProtocolMismatch:
                    return "La version del juego no coincide con la del host.";
                case LanRejectReason.RoomNotAccepting:
                    return "La sala ya no acepta jugadores.";
                default:
                    return "No se pudo conectar con el host.";
            }
        }

        private void SelectPopoverDefaultControl()
        {
            if (EventSystem.current == null)
            {
                return;
            }

            Button target = _popoverStep == CoopPopoverStep.LanRoleChoice
                ? _optionPrimaryButton
                : (_splitScreenAvailable ? _optionPrimaryButton : _optionSecondaryButton);
            if (target != null && target.interactable)
            {
                EventSystem.current.SetSelectedGameObject(target.gameObject);
            }
        }

        private CareerManager ResolveCareerManager()
        {
            if (_careerManager == null)
            {
                MainMenuUIController mainMenu = ResolveMainMenu();
                if (mainMenu != null)
                {
                    _careerManager = mainMenu.CareerManager;
                }
            }

            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            return _careerManager;
        }

        private CareerState ResolveCareer()
        {
            CareerManager manager = ResolveCareerManager();
            return manager != null ? manager.ActiveCareer : null;
        }

        private MainMenuUIController ResolveMainMenu()
        {
            if (_mainMenu == null)
            {
                _mainMenu = GetComponentInParent<MainMenuUIController>();
            }

            return _mainMenu;
        }

        private CampusUiThemeAsset ResolveTheme()
        {
            MainMenuUIController mainMenu = ResolveMainMenu();
            return mainMenu != null ? mainMenu.Theme : CampusUiThemeAsset.Resolve(null);
        }

        private LanNetworkSessionManager ResolveNetworkManager()
        {
            if (_networkSessionManager == null)
            {
                _networkSessionManager = LanNetworkSessionManager.Instance;
            }

            if (_networkSessionManager == null)
            {
                _networkSessionManager = FindAnyObjectByType<LanNetworkSessionManager>();
            }

            if (_networkSessionManager == null)
            {
                var networkGo = new GameObject("LanNetworkSessionManager");
                _networkSessionManager = networkGo.AddComponent<LanNetworkSessionManager>();
            }

            SubscribeNetworkEvents();
            return _networkSessionManager;
        }

        private void SubscribeNetworkEvents()
        {
            if (_networkSessionManager == null || _networkSubscribed)
            {
                return;
            }

            _networkSessionManager.OnLobbyStateChanged += HandleLobbyStateChanged;
            _networkSessionManager.OnDiscoveryUpdated += HandleDiscoveryUpdated;
            _networkSessionManager.OnStartShiftReceived += HandleStartShiftReceived;
            _networkSessionManager.OnDisconnected += HandleNetworkDisconnected;
            _networkSubscribed = true;
        }

        private void UnsubscribeNetworkEvents()
        {
            if (_networkSessionManager == null || !_networkSubscribed)
            {
                return;
            }

            _networkSessionManager.OnLobbyStateChanged -= HandleLobbyStateChanged;
            _networkSessionManager.OnDiscoveryUpdated -= HandleDiscoveryUpdated;
            _networkSessionManager.OnStartShiftReceived -= HandleStartShiftReceived;
            _networkSessionManager.OnDisconnected -= HandleNetworkDisconnected;
            _networkSubscribed = false;
        }

        private void WireButtonListeners()
        {
            if (_optionPrimaryButton != null)
            {
                _optionPrimaryButton.onClick.RemoveListener(HandleOptionPrimaryClicked);
                _optionPrimaryButton.onClick.AddListener(HandleOptionPrimaryClicked);
            }

            if (_optionSecondaryButton != null)
            {
                _optionSecondaryButton.onClick.RemoveListener(HandleOptionSecondaryClicked);
                _optionSecondaryButton.onClick.AddListener(HandleOptionSecondaryClicked);
            }

            if (_hostBackButton != null)
            {
                _hostBackButton.onClick.RemoveListener(LeaveLobbyToHub);
                _hostBackButton.onClick.AddListener(LeaveLobbyToHub);
            }

            if (_hostStartShiftButton != null)
            {
                _hostStartShiftButton.onClick.RemoveListener(HandleHostStartShiftClicked);
                _hostStartShiftButton.onClick.AddListener(HandleHostStartShiftClicked);
            }

            if (_joinBackButton != null)
            {
                _joinBackButton.onClick.RemoveListener(LeaveLobbyToHub);
                _joinBackButton.onClick.AddListener(LeaveLobbyToHub);
            }

            if (_joinConnectButton != null)
            {
                _joinConnectButton.onClick.RemoveListener(HandleJoinConnectClicked);
                _joinConnectButton.onClick.AddListener(HandleJoinConnectClicked);
            }

            if (_joinDiscoveredRoomButton != null)
            {
                _joinDiscoveredRoomButton.onClick.RemoveListener(HandleDiscoveredRoomClicked);
                _joinDiscoveredRoomButton.onClick.AddListener(HandleDiscoveredRoomClicked);
            }
        }

        private void UnwireButtonListeners()
        {
            if (_optionPrimaryButton != null)
            {
                _optionPrimaryButton.onClick.RemoveListener(HandleOptionPrimaryClicked);
            }

            if (_optionSecondaryButton != null)
            {
                _optionSecondaryButton.onClick.RemoveListener(HandleOptionSecondaryClicked);
            }

            if (_hostBackButton != null)
            {
                _hostBackButton.onClick.RemoveListener(LeaveLobbyToHub);
            }

            if (_hostStartShiftButton != null)
            {
                _hostStartShiftButton.onClick.RemoveListener(HandleHostStartShiftClicked);
            }

            if (_joinBackButton != null)
            {
                _joinBackButton.onClick.RemoveListener(LeaveLobbyToHub);
            }

            if (_joinConnectButton != null)
            {
                _joinConnectButton.onClick.RemoveListener(HandleJoinConnectClicked);
            }

            if (_joinDiscoveredRoomButton != null)
            {
                _joinDiscoveredRoomButton.onClick.RemoveListener(HandleDiscoveredRoomClicked);
            }
        }

        private void ResolveVisualReferences()
        {
            MainMenuUIController mainMenu = ResolveMainMenu();
            Transform root = mainMenu != null ? mainMenu.transform : transform;

            if (_popoverPanel == null)
            {
                Transform popover = FindDescendantByName(root, "Panel_CoopModePopover");
                if (popover != null)
                {
                    _popoverPanel = popover.gameObject;
                }
            }

            if (_lobbyPanel == null)
            {
                Transform lobby = FindDescendantByName(root, "Panel_LanLobbyModal");
                if (lobby != null)
                {
                    _lobbyPanel = lobby.gameObject;
                }
            }

            if (_popoverPanel != null)
            {
                Transform popoverRoot = _popoverPanel.transform;
                _optionPrimaryButton ??= FindButton(popoverRoot, "Btn_CoopOptionPrimary");
                _optionPrimaryBg ??= FindImage(popoverRoot, "Btn_CoopOptionPrimary");
                _optionPrimaryOutline ??= FindOutline(popoverRoot, "Btn_CoopOptionPrimary");
                _optionPrimaryIcon ??= FindImage(popoverRoot, "Icon_CoopOptionPrimary");
                _optionPrimaryTitle ??= FindText(popoverRoot, "Text_CoopOptionPrimaryTitle");
                _optionPrimarySubtitle ??= FindText(popoverRoot, "Text_CoopOptionPrimarySubtitle");
                _optionSecondaryButton ??= FindButton(popoverRoot, "Btn_CoopOptionSecondary");
                _optionSecondaryBg ??= FindImage(popoverRoot, "Btn_CoopOptionSecondary");
                _optionSecondaryOutline ??= FindOutline(popoverRoot, "Btn_CoopOptionSecondary");
                _optionSecondaryIcon ??= FindImage(popoverRoot, "Icon_CoopOptionSecondary");
                _optionSecondaryTitle ??= FindText(popoverRoot, "Text_CoopOptionSecondaryTitle");
                _optionSecondarySubtitle ??= FindText(popoverRoot, "Text_CoopOptionSecondarySubtitle");
            }

            if (_lobbyPanel != null)
            {
                Transform lobbyRoot = _lobbyPanel.transform;
                _hostViewRoot ??= FindGameObject(lobbyRoot, "View_LanHost");
                _joinViewRoot ??= FindGameObject(lobbyRoot, "View_LanJoin");
                _hostIpValueText ??= FindText(lobbyRoot, "Text_LanHostIpValue");
                _hostPinValueText ??= FindText(lobbyRoot, "Text_LanHostPinValue");
                _hostP1NameText ??= FindText(lobbyRoot, "Text_LanHostP1Name");
                _hostP2CardOutline ??= FindOutline(lobbyRoot, "Card_LanHostP2");
                _hostP2Icon ??= FindImage(lobbyRoot, "Icon_LanPlayer2");
                _hostP2TitleText ??= FindText(lobbyRoot, "Text_LanHostP2Title");
                _hostP2SubtitleText ??= FindText(lobbyRoot, "Text_LanHostP2Subtitle");
                _hostP2StatusText ??= FindText(lobbyRoot, "Text_LanHostP2Status");
                _hostBackButton ??= FindButton(lobbyRoot, "Btn_LanHostBack");
                _hostStartShiftButton ??= FindButton(lobbyRoot, "Btn_LanHostStartShift");
                _joinIpInput ??= FindInput(lobbyRoot, "Input_LanHostIp");
                _joinPinInput ??= FindInput(lobbyRoot, "Input_LanPin");
                _joinStatusDot ??= FindImage(lobbyRoot, "Img_LanJoinStatusDot");
                _joinStatusText ??= FindText(lobbyRoot, "Text_LanJoinStatus");
                _joinHelpText ??= FindText(lobbyRoot, "Text_LanJoinHelp");
                _joinDiscoveredRoomButton ??= FindButton(lobbyRoot, "Btn_LanDiscoveredRoom");
                _joinDiscoveredRoomLabel ??= FindText(lobbyRoot, "Text_LanDiscoveredRoomLabel");
                _joinBackButton ??= FindButton(lobbyRoot, "Btn_LanJoinBack");
                _joinConnectButton ??= FindButton(lobbyRoot, "Btn_LanJoinConnect");
            }
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (string.Equals(children[i].name, targetName, StringComparison.Ordinal))
                {
                    return children[i];
                }
            }

            return null;
        }

        private static Button FindButton(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.GetComponent<Button>() : null;
        }

        private static Image FindImage(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.GetComponent<Image>() : null;
        }

        private static Outline FindOutline(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.GetComponent<Outline>() : null;
        }

        private static TMP_Text FindText(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.GetComponent<TMP_Text>() : null;
        }

        private static TMP_InputField FindInput(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.GetComponent<TMP_InputField>() : null;
        }

        private static GameObject FindGameObject(Transform root, string name)
        {
            Transform target = FindDescendantByName(root, name);
            return target != null ? target.gameObject : null;
        }
    }
}
