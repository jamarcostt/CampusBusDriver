using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador de la pantalla/aviso inicial de bienvenida a la jornada (INT-01).
    /// Muestra la línea y horario del turno y espera acción del jugador (tecla, clic o botón)
    /// para comenzar la jornada de simulación.
    /// </summary>
    [DisallowMultipleComponent]
    public class StartShiftPromptUI : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Tooltip("Controlador del panel de ayuda. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private HelpPanelController _helpPanelController;

        [Tooltip("Lector de entrada del autobús. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusInputReader _busInputReader;

        [Header("Countdown Overlay Elements")]
        [Tooltip("Panel contenedor del overlay de conteo regresivo (Panel_StartCountdown).")]
        [SerializeField] private GameObject _countdownPanel;

        [Tooltip("CanvasGroup del overlay de conteo regresivo.")]
        [SerializeField] private CanvasGroup _countdownCanvasGroup;

        [Tooltip("Texto TMP del conteo regresivo (3, 2, 1, ¡YA!).")]
        [SerializeField] private TMP_Text _countdownText;

        [Header("Countdown Timing")]
        [SerializeField] private float _initialLoadDelaySeconds = 1.0f;
        [SerializeField] private float _digitDurationSeconds = 1.0f;
        [SerializeField] private float _goDurationSeconds = 0.80f;

        [Header("UI Prompt Elements")]
        [Tooltip("Panel contenedor de la ventana inicial.")]
        [SerializeField] private GameObject _promptPanel;

        [Tooltip("Texto descriptivo de la línea y el turno asignado.")]
        [SerializeField] private TMP_Text _promptText;

        [Tooltip("Texto opcional dedicado para mostrar el evento diario activo.")]
        [SerializeField] private TMP_Text _dailyEventText;

        [Tooltip("Botón para iniciar la jornada con el cursor.")]
        [SerializeField] private Button _startButton;

        [Header("Settings")]
        [Tooltip("Texto por defecto a presentar en el cartel de bienvenida.")]
        [SerializeField] private string _defaultMessage =
            "LÍNEA CAMPUS - TURNO DE MAÑANA (09:00 - 12:00)\nPulsa cualquier tecla o haz clic para iniciar";

        [Tooltip("Cuando está activo y _dailyEventText es nulo, mantiene el aviso compacto mostrando solo el texto principal de línea.")]
        [SerializeField] private bool _minimalistPrompt;

        private string _basePromptMessage;
        private bool _isSubscribed;
        private bool _hasBeganSequence;
        private ShiftStartCountdownMachine _machine;
        private PauseMenuController _pauseMenuController;
        private Material _countdownOutlineMaterial;
        private LanShiftSynchronizer _lanSynchronizer;
        private DrivingHUDController _hudController;
        private bool _lanCountdownStarted;

        /// <summary>Tema visual resuelto para el cartel inicial.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Indica si ya se ha activado el inicio de la jornada.</summary>
        public bool HasStarted { get; private set; }

        /// <summary>Indica si el jugador local esta esperando la cuenta atras sincronizada del companero.</summary>
        public bool IsWaitingForLanCountdownSync { get; private set; }

        /// <summary>Indica si el jugador local ya ha comunicado que esta listo para la cuenta atras.</summary>
        public bool IsLocalReadyForLanCountdown { get; private set; }

        /// <summary>Panel contenedor de la pantalla de bienvenida o conteo regresivo.</summary>
        public GameObject PromptPanel => _countdownPanel != null ? _countdownPanel : _promptPanel;

        /// <summary>Texto descriptivo del prompt o conteo regresivo.</summary>
        public TMP_Text PromptText => _countdownText != null ? _countdownText : _promptText;

        /// <summary>Panel contenedor del conteo regresivo.</summary>
        public GameObject CountdownPanel => _countdownPanel;

        /// <summary>CanvasGroup del conteo regresivo.</summary>
        public CanvasGroup CountdownCanvasGroup => _countdownCanvasGroup;

        /// <summary>Texto TMP del conteo regresivo.</summary>
        public TMP_Text CountdownText => _countdownText;

        /// <summary>Lector de entrada del autobús enlazado.</summary>
        public BusInputReader BusInputReader => _busInputReader;

        /// <summary>Fase actual de la máquina de conteo regresivo.</summary>
        public ShiftStartCountdownPhase CurrentPhase => EnsureMachine().Snapshot.Phase;

        /// <summary>Indica si el overlay de conteo regresivo está visible.</summary>
        public bool IsCountdownVisible => EnsureMachine().Snapshot.IsOverlayVisible;

        /// <summary>Texto actualmente mostrado en el conteo regresivo.</summary>
        public string CurrentDisplayText => EnsureMachine().Snapshot.DisplayText;

        /// <summary>Texto opcional del evento diario.</summary>
        public TMP_Text DailyEventText => _dailyEventText;

        /// <summary>Botón para iniciar turno.</summary>
        public Button StartButton => _startButton;

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Cámara orbital enlazada.</summary>
        public CameraFollow CameraFollow => _cameraFollow;

        /// <summary>Controlador del panel de ayuda enlazado.</summary>
        public HelpPanelController HelpPanelController => _helpPanelController;

        /// <summary>Indica si el cartel de inicio usa modo minimalista sin volcar evento diario en el texto principal.</summary>
        public bool MinimalistPrompt => _minimalistPrompt;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }

            if (_helpPanelController == null)
            {
                _helpPanelController = FindAnyObjectByType<HelpPanelController>();
            }

            if (_busInputReader == null)
            {
                _busInputReader = FindAnyObjectByType<BusInputReader>();
            }

            if (_pauseMenuController == null)
            {
                _pauseMenuController = FindAnyObjectByType<PauseMenuController>();
            }

            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
                if (_countdownCanvasGroup != null)
                {
                    _countdownCanvasGroup.alpha = 0f;
                }
            }
            else if (_promptPanel != null)
            {
                _promptPanel.SetActive(true);
            }

            if (_promptText != null && _promptText != _countdownText && string.IsNullOrEmpty(_promptText.text))
            {
                _promptText.text = _defaultMessage;
            }

            CaptureBasePromptMessage();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            RefreshDailyEventDisplay();
        }

        private void Start()
        {
            if (_startButton != null)
            {
                _startButton.onClick.AddListener(StartShift);
            }

            SubscribeEvents();
            RefreshDailyEventDisplay();

            if (!HasStarted && !_hasBeganSequence)
            {
                BeginCountdownSequence();
            }

            if (!HasStarted &&
                _promptPanel != null &&
                _promptPanel.activeInHierarchy &&
                _startButton != null &&
                _startButton.gameObject.activeInHierarchy)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_startButton);
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();

            SetLocalBusInputLocked(false);
            if (_hudController != null)
            {
                _hudController.HideLanWaitingForStartOverlay();
            }

            if (_countdownOutlineMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_countdownOutlineMaterial);
                }
                else
                {
                    DestroyImmediate(_countdownOutlineMaterial);
                }
                _countdownOutlineMaterial = null;
            }

            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartShift);
            }
        }

        private void Update()
        {
            if (IsWaitingForLanCountdownSync)
            {
                return;
            }

            if (!HasStarted &&
                _promptPanel != null &&
                _promptPanel.activeInHierarchy &&
                _startButton != null &&
                _startButton.gameObject.activeInHierarchy &&
                _startButton.IsInteractable())
            {
                if (EventSystem.current != null &&
                    EventSystem.current.currentSelectedGameObject == null &&
                    GamepadUiNavigationHelper.IsGamepadNavigationActiveThisFrame())
                {
                    GamepadUiNavigationHelper.SelectFirstInteractable(_startButton);
                }

                if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
                {
                    StartShift();
                    return;
                }
            }

            ShiftStartCountdownMachine machine = EnsureMachine();
            ShiftStartCountdownPhase phase = machine.Snapshot.Phase;
            if (phase == ShiftStartCountdownPhase.NotInitialized || phase == ShiftStartCountdownPhase.Completed)
            {
                return;
            }

            bool isGamePaused = (_pauseMenuController != null && _pauseMenuController.IsPaused) || Time.timeScale <= 0f;
            if (phase == ShiftStartCountdownPhase.ShowingGo && isGamePaused)
            {
                ShiftStartCountdownSnapshot completed = machine.ForceComplete();
                ApplyCountdownSnapshot(completed);
                return;
            }

            ShiftStartCountdownSnapshot snapshot = machine.Advance(Time.unscaledDeltaTime);
            ApplyCountdownSnapshot(snapshot);
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            GameObject promptPanel,
            TMP_Text promptText,
            Button startButton,
            CameraFollow cameraFollow = null,
            TMP_Text dailyEventText = null,
            HelpPanelController helpPanelController = null,
            BusInputReader busInputReader = null,
            GameObject countdownPanel = null,
            CanvasGroup countdownCanvasGroup = null,
            TMP_Text countdownText = null)
        {
            UnsubscribeEvents();

            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartShift);
            }

            if (_promptText != promptText)
            {
                _basePromptMessage = null;
            }

            _sessionController = sessionController;
            _promptPanel = promptPanel;
            _promptText = promptText;
            _startButton = startButton;

            if (cameraFollow != null)
            {
                _cameraFollow = cameraFollow;
            }

            if (dailyEventText != null)
            {
                _dailyEventText = dailyEventText;
            }

            if (helpPanelController != null)
            {
                _helpPanelController = helpPanelController;
            }

            if (busInputReader != null)
            {
                _busInputReader = busInputReader;
            }

            if (countdownPanel != null)
            {
                _countdownPanel = countdownPanel;
            }

            if (countdownCanvasGroup != null)
            {
                _countdownCanvasGroup = countdownCanvasGroup;
            }

            if (countdownText != null)
            {
                _countdownText = countdownText;
            }

            if (_startButton != null)
            {
                _startButton.onClick.AddListener(StartShift);
            }

            if (_cameraFollow != null && !HasStarted)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_promptText != null && _promptText != _countdownText && string.IsNullOrEmpty(_promptText.text))
            {
                _promptText.text = _defaultMessage;
            }

            CaptureBasePromptMessage();
            SubscribeEvents();
            RefreshDailyEventDisplay();
        }

        /// <summary>
        /// Inicia manualmente la secuencia de conteo regresivo (útil para pruebas EditMode).
        /// </summary>
        public void BeginCountdownForTest()
        {
            if (!HasStarted && !_hasBeganSequence)
            {
                BeginCountdownSequence();
            }

            if (!HasStarted &&
                _promptPanel != null &&
                _promptPanel.activeInHierarchy &&
                _startButton != null &&
                _startButton.gameObject.activeInHierarchy)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_startButton);
            }
        }

        /// <summary>
        /// Avanza manualmente el conteo regresivo (útil para pruebas EditMode).
        /// </summary>
        public ShiftStartCountdownSnapshot AdvanceCountdownForTest(float deltaSeconds)
        {
            ShiftStartCountdownMachine machine = EnsureMachine();
            if (machine.Snapshot.Phase == ShiftStartCountdownPhase.NotInitialized)
            {
                bool helpOpened = _helpPanelController != null && _helpPanelController.IsVisible;
                machine.Begin(helpOpened);
            }

            ShiftStartCountdownSnapshot snapshot = machine.Advance(deltaSeconds);
            ApplyCountdownSnapshot(snapshot);
            return snapshot;
        }

        /// <summary>
        /// Configura manualmente el texto dedicado al evento diario y refresca la visualización.
        /// </summary>
        public void SetDailyEventText(TMP_Text dailyEventText)
        {
            _dailyEventText = dailyEventText;
            RefreshDailyEventDisplay();
        }

        /// <summary>
        /// Refresca en la interfaz la información del evento diario activo de la sesión.
        /// </summary>
        public void RefreshDailyEventDisplay()
        {
            string baseMessage = ResolveBasePromptMessage();

            if (_sessionController == null)
            {
                if (_dailyEventText != null)
                {
                    _dailyEventText.text = string.Empty;
                }

                if (_promptText != null)
                {
                    _promptText.text = baseMessage;
                }
                return;
            }

            string formattedEvent = FormatDailyEvent(_sessionController.ActiveDailyEvent);
            string displayContent = formattedEvent;

            if (_sessionController.BoundCareer != null)
            {
                CalendarPosition calendar = _sessionController.BoundCareer.Calendar;
                int totalShifts = calendar.Config.TotalShifts;
                string calendarInfo = $"Semana {calendar.WeekIndex} · {calendar.DayName} (Jornada {calendar.CurrentShiftNumber}/{totalShifts})";
                displayContent = $"{calendarInfo}\n{formattedEvent}";
            }

            if (_dailyEventText != null)
            {
                _dailyEventText.text = displayContent;
                if (_promptText != null)
                {
                    _promptText.text = baseMessage;
                }
            }
            else if (_promptText != null)
            {
                if (_minimalistPrompt)
                {
                    _promptText.text = baseMessage;
                }
                else
                {
                    _promptText.text = string.IsNullOrEmpty(baseMessage)
                        ? displayContent
                        : $"{baseMessage}\n\n{displayContent}";
                }
            }
        }

        /// <summary>
        /// Oculta el aviso inicial, abre la ayuda inicial si procede o completa de forma controlada el inicio de jornada.
        /// </summary>
        public void StartShift()
        {
            if (HasStarted)
            {
                return;
            }

            if (_helpPanelController != null && !_helpPanelController.IsVisible && _helpPanelController.TryOpenAtShiftStart())
            {
                if (_promptPanel != null && _promptPanel != _countdownPanel)
                {
                    _promptPanel.SetActive(false);
                }

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;

                if (_cameraFollow != null)
                {
                    _cameraFollow.IsMenuOpen = true;
                }

                _hasBeganSequence = true;
                ShiftStartCountdownSnapshot waitingSnapshot = EnsureMachine().Begin(helpOpenedAtShiftStart: true);
                ApplyCountdownSnapshot(waitingSnapshot);
                return;
            }

            CompleteStartShift();
        }

        private void BeginCountdownSequence()
        {
            _hasBeganSequence = true;

            SetLocalBusInputLocked(true, holdHandbrake: true);

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
            }

            if (_countdownCanvasGroup != null)
            {
                _countdownCanvasGroup.alpha = 0f;
            }

            bool helpOpened = _helpPanelController != null && _helpPanelController.TryOpenAtShiftStart();
            if (helpOpened)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }

            if (IsLanSessionActive() && !helpOpened)
            {
                EnterLanWaitingForPartnerState();
                return;
            }

            ShiftStartCountdownSnapshot snapshot = EnsureMachine().Begin(helpOpened);
            ApplyCountdownSnapshot(snapshot);
        }

        private void HandleHelpClosedToStartShift()
        {
            if (IsLanSessionActive() && !_lanCountdownStarted)
            {
                EnterLanWaitingForPartnerState();
                return;
            }

            ShiftStartCountdownSnapshot snapshot = EnsureMachine().NotifyHelpClosed();
            ApplyCountdownSnapshot(snapshot);
        }

        private void CompleteStartShift()
        {
            ShiftStartCountdownSnapshot completed = EnsureMachine().ForceComplete();
            ApplyCountdownSnapshot(completed);

            if (_promptPanel != null && _promptPanel != _countdownPanel)
            {
                _promptPanel.SetActive(false);
            }
        }

        private void ApplyCountdownSnapshot(ShiftStartCountdownSnapshot snapshot)
        {
            if (snapshot.HasShiftStarted && !HasStarted)
            {
                HasStarted = true;

                SetLocalBusInputLocked(false);

                if (_cameraFollow != null)
                {
                    _cameraFollow.IsMenuOpen = false;
                }

                if (_sessionController != null && !_sessionController.IsShiftActive && !_sessionController.IsShiftFinished)
                {
                    _sessionController.StartShift();
                }
            }

            if (!snapshot.IsOverlayVisible)
            {
                if (_countdownCanvasGroup != null)
                {
                    _countdownCanvasGroup.alpha = 0f;
                }

                if (_countdownPanel != null && _countdownPanel.activeSelf)
                {
                    _countdownPanel.SetActive(false);
                }

                if (_countdownText != null)
                {
                    _countdownText.transform.localScale = Vector3.one;
                }

                return;
            }

            CampusUiThemeAsset theme = Theme;
            if (_countdownPanel != null && !_countdownPanel.activeSelf)
            {
                _countdownPanel.SetActive(true);
            }

            CountdownVisualState visual = CountdownAnimationEvaluator.Evaluate(snapshot.StepProgress01, snapshot.IsGoStep);

            if (_countdownText != null)
            {
                _countdownText.text = snapshot.DisplayText;
                _countdownText.color = snapshot.IsGoStep ? theme.SignalAmber : theme.TextOnDark;
                _countdownText.transform.localScale = Vector3.one * visual.Scale;
                EnsureCountdownOutlineMaterial(theme);
            }

            if (_countdownCanvasGroup != null)
            {
                _countdownCanvasGroup.alpha = visual.Alpha;
            }
        }

        private bool IsLanSessionActive()
        {
            if (_sessionController != null && _sessionController.IsLanMode)
            {
                return true;
            }

            LanNetworkSessionManager manager = LanNetworkSessionManager.Instance;
            return manager != null && manager.IsLanActive;
        }

        /// <summary>Bloquea o desbloquea la entrada del autobus local y del autobus cooperativo local si difieren.</summary>
        private void SetLocalBusInputLocked(bool locked, bool holdHandbrake = false)
        {
            if (_busInputReader != null)
            {
                _busInputReader.SetInputLocked(locked, holdHandbrake);
            }

            if (_sessionController == null)
            {
                return;
            }

            var coopRig = _sessionController.CoopRig;
            if (coopRig == null)
            {
                return;
            }

            var localBus = coopRig.LocalBus;
            if (localBus == null)
            {
                return;
            }

            BusInputReader coopInput = localBus.InputReader;
            if (coopInput != null && !ReferenceEquals(coopInput, _busInputReader))
            {
                coopInput.SetInputLocked(locked, holdHandbrake);
            }
        }

        private void EnterLanWaitingForPartnerState()
        {
            IsLocalReadyForLanCountdown = true;
            IsWaitingForLanCountdownSync = true;
            SetLocalBusInputLocked(true, holdHandbrake: true);

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
            }

            if (_hudController == null)
            {
                _hudController = FindAnyObjectByType<DrivingHUDController>();
            }

            bool isHost =
                (_sessionController != null && _sessionController.ActiveCoopVariant == CoopPlayVariant.LanHost) ||
                (LanNetworkSessionManager.Instance != null &&
                 LanNetworkSessionManager.Instance.Role == CoopPlayVariant.LanHost);

            _hudController?.ShowLanWaitingForStartOverlay(isHost);

            if (_lanSynchronizer == null)
            {
                _lanSynchronizer = _sessionController?.LanSynchronizer;
            }

            NotifyLocalReadyForCountdown();
        }

        /// <summary>Enlaza el sincronizador LAN de la jornada con este aviso de inicio.</summary>
        public void BindLanSynchronizer(LanShiftSynchronizer synchronizer)
        {
            _lanSynchronizer = synchronizer;
            if (_lanSynchronizer == null || HasStarted)
            {
                return;
            }

            SetLocalBusInputLocked(true, holdHandbrake: true);

            if (IsLocalReadyForLanCountdown && !_lanCountdownStarted)
            {
                NotifyLocalReadyForCountdown();
            }
        }

        private void NotifyLocalReadyForCountdown()
        {
            _lanSynchronizer?.NotifyLocalReadyForCountdown();
        }

        /// <summary>Inicia la cuenta atras sincronizada desde el instante indicado para recuperar el desfase de red.</summary>
        public void StartSynchronizedLanCountdown(float catchUpElapsedSeconds = 0f)
        {
            if (_lanCountdownStarted || HasStarted)
            {
                return;
            }

            _lanCountdownStarted = true;
            IsWaitingForLanCountdownSync = false;
            _hudController?.HideLanWaitingForStartOverlay();

            var config = new ShiftStartCountdownConfig(
                0f,
                _digitDurationSeconds,
                _goDurationSeconds);
            _machine = new ShiftStartCountdownMachine(config);

            ShiftStartCountdownSnapshot snapshot = _machine.Begin(helpOpenedAtShiftStart: false);
            float remaining = Mathf.Max(0f, catchUpElapsedSeconds);
            while (remaining > 0f)
            {
                float step = Mathf.Min(0.05f, remaining);
                snapshot = _machine.Advance(step);
                remaining -= step;
            }

            ApplyCountdownSnapshot(snapshot);
        }

        private void EnsureCountdownOutlineMaterial(CampusUiThemeAsset theme)
        {
            if (_countdownText == null)
            {
                return;
            }

            if (_countdownOutlineMaterial == null)
            {
                Material sourceMat = _countdownText.fontMaterial;
                if (sourceMat != null)
                {
                    _countdownOutlineMaterial = new Material(sourceMat);
                    _countdownOutlineMaterial.name = $"{sourceMat.name}_CountdownInstance";
                    _countdownText.fontMaterial = _countdownOutlineMaterial;
                }
            }

            if (_countdownOutlineMaterial != null)
            {
                _countdownOutlineMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                _countdownOutlineMaterial.SetColor(ShaderUtilities.ID_OutlineColor, theme.LedHousingDark);
            }
        }

        private ShiftStartCountdownMachine EnsureMachine()
        {
            if (_machine == null)
            {
                var config = new ShiftStartCountdownConfig(
                    _initialLoadDelaySeconds,
                    _digitDurationSeconds,
                    _goDurationSeconds);
                _machine = new ShiftStartCountdownMachine(config);
            }

            return _machine;
        }

        private void SubscribeEvents()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToStartShift -= HandleHelpClosedToStartShift;
                _helpPanelController.OnClosedToStartShift += HandleHelpClosedToStartShift;
            }

            if (_isSubscribed || _sessionController == null)
            {
                return;
            }

            _sessionController.OnDailyEventSelected += HandleDailyEventSelected;
            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToStartShift -= HandleHelpClosedToStartShift;
            }

            if (!_isSubscribed)
            {
                return;
            }

            if (_sessionController != null)
            {
                _sessionController.OnDailyEventSelected -= HandleDailyEventSelected;
            }

            _isSubscribed = false;
        }

        private void HandleDailyEventSelected(DailyEventDefinition dailyEvent)
        {
            RefreshDailyEventDisplay();
        }

        private void CaptureBasePromptMessage()
        {
            if (_promptText != null && string.IsNullOrEmpty(_basePromptMessage))
            {
                _basePromptMessage = string.IsNullOrEmpty(_promptText.text)
                    ? _defaultMessage
                    : _promptText.text;
            }
        }

        private string ResolveBasePromptMessage()
        {
            CaptureBasePromptMessage();
            return _basePromptMessage ?? _defaultMessage;
        }

        private static string FormatDailyEvent(DailyEventDefinition dailyEvent)
        {
            DailyEventDefinition active = dailyEvent ?? DailyEventDefinition.None;
            string baseInfo = $"Evento del día: {active.Title}\n{active.Description}";

            if (!active.HasGameplayModifiers && active.ReputationDelta == 0.0)
            {
                return baseInfo;
            }

            var modifiers = new List<string>();
            if (active.PassengerDemandMultiplier != 1.0)
            {
                modifiers.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "Demanda x{0:0.##}",
                    active.PassengerDemandMultiplier));
            }

            if (active.SpeedLimitOffsetKmh != 0.0)
            {
                modifiers.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "Límite velocidad {0:+0;-0;0} km/h",
                    active.SpeedLimitOffsetKmh));
            }

            if (active.PedestrianActivityMultiplier != 1.0)
            {
                modifiers.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "Actividad peatonal x{0:0.##}",
                    active.PedestrianActivityMultiplier));
            }

            if (active.ReputationDelta != 0.0)
            {
                modifiers.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "Reputación {0:+0.#;-0.#;0} pts",
                    active.ReputationDelta));
            }

            return $"{baseInfo}\nModificadores: {string.Join(", ", modifiers)}";
        }
    }
}
