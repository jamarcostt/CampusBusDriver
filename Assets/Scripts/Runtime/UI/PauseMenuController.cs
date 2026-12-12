using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del menú de pausa de la simulación (INT-03).
    /// Permite pausar el tiempo del motor, reanudar la marcha, reiniciar la escena
    /// o abandonar el turno en curso con penalización de reputación.
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseMenuController : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Interfaz de resumen de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSummaryUI _summaryUI;

        [Tooltip("Pantalla inicial de bienvenida. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private StartShiftPromptUI _startPromptUI;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("UI Panel Elements")]
        [Tooltip("Panel contenedor de la ventana de pausa.")]
        [SerializeField] private GameObject _pausePanel;

        [Tooltip("Botón para reanudar el juego.")]
        [SerializeField] private Button _resumeButton;

        [Tooltip("Botón para reiniciar la escena.")]
        [SerializeField] private Button _restartButton;

        [Tooltip("Botón para abrir el panel de ayuda.")]
        [SerializeField] private Button _helpButton;

        [Tooltip("Botón para abrir el panel de ajustes.")]
        [SerializeField] private Button _settingsButton;

        [Tooltip("Botón para abandonar voluntariamente el turno.")]
        [SerializeField] private Button _abandonButton;

        [Tooltip("Controlador del panel de ayuda. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private HelpPanelController _helpPanelController;

        [Header("Settings Panel")]
        [SerializeField] private GameObject _pauseCardRoot;
        [SerializeField] private GameObject _settingsPanel;
        [SerializeField] private Slider _masterVolumeSlider;
        [SerializeField] private Slider _musicVolumeSlider;
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private TMP_Text _masterVolumeValueText;
        [SerializeField] private TMP_Text _musicVolumeValueText;
        [SerializeField] private TMP_Text _sfxVolumeValueText;
        [SerializeField] private Slider _cameraSensitivitySlider;
        [SerializeField] private TMP_Text _cameraSensitivityValueText;
        [SerializeField] private Slider _gamepadCameraSensitivitySlider;
        [SerializeField] private TMP_Text _gamepadCameraSensitivityValueText;
        [SerializeField] private Toggle _inverseSteeringToggle;
        [SerializeField] private BusInputReader _busInputReader;
        [SerializeField] private Button _settingsBackButton;
        [SerializeField] private CareerManager _careerManager;

        [Header("Audio")]
        [Tooltip("Sonido reproducido al abrir el menú de pausa con ESC.")]
        [SerializeField] private AudioClip _pauseOpenClip;

        private bool _isSettingsOpen;
        private bool _isSyncingSettingsUi;
        private readonly List<Selectable> _navigationBuffer = new List<Selectable>(8);

        private bool _isCoopActive;
        private CoopInputAssignmentPlan _coopPlan;
        private CameraFollow _secondaryCameraFollow;
        private BusInputReader _secondaryInputReader;
        private Func<IReadOnlyList<Gamepad>> _gamepadsProvider;
        private InputSystemUIInputModule _uiInputModule;
        private InputDevice[] _previousUiDevices;
        private bool _hasSavedUiDevices;
        private bool _coopOwnerInputReleased;

        private bool _isLanPauseMode;
        private bool _isRemoteLanPaused;
        private CoopPlayerSlot _lanLocalSlot;
        private Action _onLocalPauseRequested;
        private Action _onLocalResumeRequested;
        private Action _onLocalAbandonRequested;

        private bool _lanLayoutCompacted;
        private Vector2 _originalPauseCardSize;
        private readonly Dictionary<RectTransform, Vector2> _originalSiblingPositions =
            new Dictionary<RectTransform, Vector2>();

        /// <summary>Dueno exclusivo de la pausa cooperativa activa.</summary>
        public CoopPlayerSlot? ActivePauseOwner { get; private set; }

        /// <summary>Indica si la pausa cooperativa con dueno exclusivo esta habilitada.</summary>
        public bool IsCoopPauseActive => _isCoopActive;

        /// <summary>Indica si la pausa opera en modo red local.</summary>
        public bool IsLanPauseMode => _isLanPauseMode;

        /// <summary>Indica si el otro jugador ha pausado la partida en red local.</summary>
        public bool IsRemoteLanPaused => _isRemoteLanPaused;

        /// <summary>Franja del jugador local en la pausa LAN.</summary>
        public CoopPlayerSlot LanLocalSlot => _lanLocalSlot;

        /// <summary>Tema visual resuelto para el menú de pausa.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Indica si el juego se encuentra actualmente en pausa.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>Último frame en el que se cerró el menú de pausa mediante Resume().</summary>
        public static int ClosedFrame { get; private set; }

        public static void ResetClosedFrameForTest()
        {
            ClosedFrame = -1;
        }

        /// <summary>Panel contenedor de la interfaz de pausa.</summary>
        public GameObject PausePanel => _pausePanel;

        /// <summary>Botón para reanudar.</summary>
        public Button ResumeButton => _resumeButton;

        /// <summary>Botón para reiniciar.</summary>
        public Button RestartButton => _restartButton;

        /// <summary>Botón para abrir la ayuda.</summary>
        public Button HelpButton => _helpButton;

        /// <summary>Botón para abandonar.</summary>
        public Button AbandonButton => _abandonButton;

        /// <summary>Controlador del panel de ayuda enlazado.</summary>
        public HelpPanelController HelpPanelController => _helpPanelController;

        /// <summary>Controlador de resumen enlazado.</summary>
        public ShiftSummaryUI SummaryUI => _summaryUI;

        /// <summary>Pantalla inicial enlazada.</summary>
        public StartShiftPromptUI StartPromptUI => _startPromptUI;

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Cámara orbital enlazada.</summary>
        public CameraFollow CameraFollow => _cameraFollow;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_summaryUI == null)
            {
                _summaryUI = FindAnyObjectByType<ShiftSummaryUI>();
            }

            if (_startPromptUI == null)
            {
                _startPromptUI = FindAnyObjectByType<StartShiftPromptUI>();
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }

            if (_busInputReader == null)
            {
                _busInputReader = FindAnyObjectByType<BusInputReader>();
            }

            if (_helpPanelController == null)
            {
                _helpPanelController = FindAnyObjectByType<HelpPanelController>();
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
            ConfigureExplicitPauseNavigation();
        }

        private void Start()
        {
            BindButtons();
            CampusUiThemeAsset.RegisterSceneClickSounds(_theme);
        }

        private void OnDestroy()
        {
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            UnbindButtons();
            RestoreUiInputDevices();

            if (IsPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            if (_helpPanelController != null && (_helpPanelController.IsVisible || _helpPanelController.ClosedThisFrame))
            {
                return;
            }

            if (_summaryUI != null && _summaryUI.IsVisible)
            {
                return;
            }

            if (_startPromptUI != null && !_startPromptUI.HasStarted)
            {
                return;
            }

            if (_isRemoteLanPaused)
            {
                return;
            }

            if (_isCoopActive)
            {
                UpdateCoopInput();
                return;
            }

            bool pauseTriggered = false;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)
                {
                    pauseTriggered = true;
                }
            }

            if (GamepadUiNavigationHelper.WasStartPressedThisFrame())
            {
                pauseTriggered = true;
            }

            if (pauseTriggered)
            {
                TogglePause();
                return;
            }

            if (IsPaused && GamepadUiNavigationHelper.WasCancelPressedThisFrame())
            {
                if (_isSettingsOpen)
                {
                    CloseSettings();
                }
                else
                {
                    Resume();
                }
                return;
            }

            if (IsPaused && InputDeviceModeTracker.IsGamepadActive)
            {
                Transform activeRoot = _isSettingsOpen
                    ? (_settingsPanel != null ? _settingsPanel.transform : transform)
                    : (_pauseCardRoot != null
                        ? _pauseCardRoot.transform
                        : (_pausePanel != null ? _pausePanel.transform : transform));

                GamepadUiNavigationHelper.HandleDpadNavigationAssist(activeRoot, SelectDefaultPauseControl);
            }
        }

        private void UpdateCoopInput()
        {
            Gamepad player1Gamepad = GetGamepadForSlot(CoopPlayerSlot.Player1);
            Gamepad player2Gamepad = GetGamepadForSlot(CoopPlayerSlot.Player2);

            if (IsPaused)
            {
                if (ActivePauseOwner.HasValue && !IsOwnerDeviceAvailable())
                {
                    ReleaseOwnerRestriction();
                }

                CoopPlayerInputAssignment ownerAssignment = GetOwnerAssignment();
                bool ownerAllowKeyboard = _coopOwnerInputReleased || ownerAssignment.AllowKeyboardMouse;
                Gamepad ownerGamepad = _coopOwnerInputReleased
                    ? (Gamepad.current ?? player1Gamepad ?? player2Gamepad)
                    : (ActivePauseOwner.HasValue
                        ? GetGamepadForSlot(ActivePauseOwner.Value)
                        : player1Gamepad);

                bool ownerEscape = ownerAllowKeyboard &&
                                   Keyboard.current != null &&
                                   Keyboard.current.escapeKey.wasPressedThisFrame;
                bool ownerPauseKey = ownerAllowKeyboard &&
                                     Keyboard.current != null &&
                                     Keyboard.current.pKey.wasPressedThisFrame;
                bool ownerStart = GamepadUiNavigationHelper.WasStartPressedThisFrame(ownerGamepad);
                bool ownerCancel = GamepadUiNavigationHelper.WasCancelPressedThisFrame(ownerGamepad) || ownerEscape;

                if (ownerCancel)
                {
                    if (_isSettingsOpen)
                    {
                        CloseSettings();
                    }
                    else
                    {
                        Resume();
                    }

                    return;
                }

                if (ownerStart || ownerPauseKey)
                {
                    TogglePause();
                    return;
                }

                Transform activeRoot = _isSettingsOpen
                    ? (_settingsPanel != null ? _settingsPanel.transform : transform)
                    : (_pauseCardRoot != null
                        ? _pauseCardRoot.transform
                        : (_pausePanel != null ? _pausePanel.transform : transform));

                GamepadUiNavigationHelper.HandleDpadNavigationAssist(activeRoot, SelectDefaultPauseControl, ownerGamepad);
                return;
            }

            bool pauseRequestedByPlayer1 = _coopPlan.Player1.AllowKeyboardMouse &&
                                           Keyboard.current != null &&
                                           (Keyboard.current.escapeKey.wasPressedThisFrame ||
                                            Keyboard.current.pKey.wasPressedThisFrame);
            pauseRequestedByPlayer1 |= GamepadUiNavigationHelper.WasStartPressedThisFrame(player1Gamepad);

            if (pauseRequestedByPlayer1)
            {
                PauseForOwner(CoopPlayerSlot.Player1);
                return;
            }

            if (GamepadUiNavigationHelper.WasStartPressedThisFrame(player2Gamepad))
            {
                PauseForOwner(CoopPlayerSlot.Player2);
            }
        }

        private bool SelectDefaultPauseControl()
        {
            if (_isSettingsOpen)
            {
                if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                        _masterVolumeSlider,
                        _musicVolumeSlider,
                        _sfxVolumeSlider) && _settingsPanel != null)
                {
                    return GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_settingsPanel.transform);
                }

                return EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null;
            }

            return GamepadUiNavigationHelper.SelectFirstInteractable(
                _resumeButton,
                _settingsButton,
                _helpButton,
                _restartButton,
                _abandonButton);
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            GameObject pausePanel,
            Button resumeButton,
            Button restartButton,
            Button abandonButton,
            ShiftSummaryUI summaryUI,
            StartShiftPromptUI startPromptUI = null,
            CameraFollow cameraFollow = null,
            Button helpButton = null,
            HelpPanelController helpPanelController = null)
        {
            UnbindButtons();

            _sessionController = sessionController;
            _pausePanel = pausePanel;
            _resumeButton = resumeButton;
            _restartButton = restartButton;
            _abandonButton = abandonButton;
            _summaryUI = summaryUI;
            _startPromptUI = startPromptUI;

            if (cameraFollow != null)
            {
                _cameraFollow = cameraFollow;
            }

            if (helpButton != null)
            {
                _helpButton = helpButton;
            }

            if (helpPanelController != null)
            {
                _helpPanelController = helpPanelController;
            }

            BindButtons();
        }

        /// <summary>
        /// Configura los participantes cooperativos para la pausa con dueno exclusivo.
        /// </summary>
        public void ConfigureCoopParticipants(
            CoopInputAssignmentPlan plan,
            CameraFollow secondaryCameraFollow,
            BusInputReader secondaryInputReader)
        {
            _isCoopActive = plan.IsCoopAvailable;
            _coopPlan = plan;
            _secondaryCameraFollow = secondaryCameraFollow;
            _secondaryInputReader = secondaryInputReader;
            _coopOwnerInputReleased = false;
            ActivePauseOwner = null;
            RestoreUiInputDevices();
        }

        /// <summary>
        /// Elimina los participantes cooperativos y restaura los dispositivos de UI.
        /// </summary>
        public void ClearCoopParticipants()
        {
            _isCoopActive = false;
            _coopPlan = default;
            _secondaryCameraFollow = null;
            _secondaryInputReader = null;
            _gamepadsProvider = null;
            _coopOwnerInputReleased = false;
            ActivePauseOwner = null;
            RestoreUiInputDevices();
        }

        /// <summary>
        /// Configura la pausa para una partida cooperativa por red local con callbacks de peticion.
        /// </summary>
        public void ConfigureLanPause(
            CoopPlayerSlot localSlot,
            Action onLocalPauseRequested,
            Action onLocalResumeRequested,
            Action onLocalAbandonRequested)
        {
            _isLanPauseMode = true;
            _isRemoteLanPaused = false;
            _isCoopActive = false;
            _lanLocalSlot = localSlot;
            _onLocalPauseRequested = onLocalPauseRequested;
            _onLocalResumeRequested = onLocalResumeRequested;
            _onLocalAbandonRequested = onLocalAbandonRequested;

            if (_restartButton != null)
            {
                _restartButton.gameObject.SetActive(false);
            }

            CompactLanPauseCardLayout();
        }

        /// <summary>Cierra el panel de pausa local al finalizar una jornada LAN.</summary>
        public void ForceCloseLocalPausePanelForLanFinish()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
                _helpPanelController.ClearCoopOwnerFilter();
            }

            _isSettingsOpen = false;
            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            IsPaused = false;
            _isRemoteLanPaused = false;
            ActivePauseOwner = null;
            _coopOwnerInputReleased = false;
            RestoreUiInputDevices();

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = false;
            }

            Time.timeScale = 1f;
        }

        /// <summary>Compacta la tarjeta de pausa en red local tras ocultar el reinicio.</summary>
        private void CompactLanPauseCardLayout()
        {
            if (_lanLayoutCompacted)
            {
                return;
            }

            RectTransform cardRt = _pauseCardRoot != null
                ? _pauseCardRoot.GetComponent<RectTransform>()
                : (_pausePanel != null ? _pausePanel.GetComponent<RectTransform>() : null);

            if (cardRt == null)
            {
                return;
            }

            _originalPauseCardSize = cardRt.sizeDelta;

            RectTransform restartRt = _restartButton != null
                ? _restartButton.GetComponent<RectTransform>()
                : null;

            LayoutGroup layoutGroup = cardRt.GetComponent<LayoutGroup>();
            if (layoutGroup != null)
            {
                CompactLayoutGroupPauseCard(cardRt, restartRt, layoutGroup);
                _lanLayoutCompacted = true;
                ConfigureExplicitPauseNavigation();
                return;
            }

            CompactManualPauseCard(cardRt, restartRt);
            _lanLayoutCompacted = true;
            ConfigureExplicitPauseNavigation();
        }

        private static void CompactLayoutGroupPauseCard(
            RectTransform cardRt,
            RectTransform restartRt,
            LayoutGroup layoutGroup)
        {
            layoutGroup.enabled = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardRt);

            float spacing = 0f;
            if (layoutGroup is VerticalLayoutGroup vertical)
            {
                spacing = vertical.spacing;
            }
            else if (layoutGroup is HorizontalLayoutGroup horizontal)
            {
                spacing = horizontal.spacing;
            }

            float restartHeight = restartRt != null
                ? Mathf.Max(restartRt.rect.height, restartRt.sizeDelta.y)
                : 0f;
            float freedHeight = restartHeight > 0f ? restartHeight + spacing : 0f;

            Vector2 size = cardRt.sizeDelta;
            if (freedHeight > 0f)
            {
                size.y = Mathf.Max(220f, size.y - freedHeight);
                cardRt.sizeDelta = size;
            }

            layoutGroup.enabled = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardRt);
        }

        private void CompactManualPauseCard(RectTransform cardRt, RectTransform restartRt)
        {
            RectTransform parentRt = cardRt.parent as RectTransform;
            if (parentRt == null)
            {
                return;
            }

            _originalSiblingPositions.Clear();
            for (int i = 0; i < parentRt.childCount; i++)
            {
                if (parentRt.GetChild(i) is RectTransform child)
                {
                    _originalSiblingPositions[child] = child.anchoredPosition;
                }
            }

            bool verticallyStretched = !Mathf.Approximately(cardRt.anchorMin.y, cardRt.anchorMax.y);
            float restartHeight = restartRt != null
                ? Mathf.Max(restartRt.rect.height, restartRt.sizeDelta.y)
                : 0f;
            if (restartHeight <= 0f)
            {
                return;
            }

            float actualFreedHeight = 0f;
            if (!verticallyStretched)
            {
                Vector2 size = cardRt.sizeDelta;
                float baseHeight = _originalPauseCardSize.y > 0f ? _originalPauseCardSize.y : size.y;
                float newHeight = Mathf.Max(220f, baseHeight - restartHeight);
                actualFreedHeight = size.y - newHeight;
                cardRt.sizeDelta = new Vector2(size.x, newHeight);
            }

            // El hermano inmediatamente inferior (priorizando abandon) sube para cerrar el hueco.
            RectTransform abandonRt = _abandonButton != null
                ? _abandonButton.GetComponent<RectTransform>()
                : null;
            RectTransform referenceBelow = abandonRt != null && abandonRt.anchoredPosition.y < cardRt.anchoredPosition.y
                ? abandonRt
                : FindNearestSiblingBelow(parentRt, cardRt);

            foreach (KeyValuePair<RectTransform, Vector2> pair in _originalSiblingPositions)
            {
                RectTransform sibling = pair.Key;
                if (sibling == cardRt || sibling == restartRt || sibling == referenceBelow)
                {
                    continue;
                }

                Vector2 position = pair.Value;
                if (position.y < cardRt.anchoredPosition.y)
                {
                    position.y += actualFreedHeight;
                    sibling.anchoredPosition = position;
                }
            }

            if (referenceBelow != null && referenceBelow != restartRt)
            {
                Vector2 position = referenceBelow.anchoredPosition;
                position.y += actualFreedHeight;
                referenceBelow.anchoredPosition = position;
            }

            // Mantiene la tarjeta centrada cuando su anclaje vertical es central.
            bool centeredAnchor = Mathf.Approximately(cardRt.anchorMin.y, 0.5f) &&
                                  Mathf.Approximately(cardRt.anchorMax.y, 0.5f);
            if (centeredAnchor && actualFreedHeight > 0f)
            {
                Vector2 position = cardRt.anchoredPosition;
                position.y += actualFreedHeight * 0.5f;
                cardRt.anchoredPosition = position;
            }
        }

        private static RectTransform FindNearestSiblingBelow(RectTransform parentRt, RectTransform cardRt)
        {
            RectTransform nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < parentRt.childCount; i++)
            {
                if (!(parentRt.GetChild(i) is RectTransform sibling) || sibling == cardRt)
                {
                    continue;
                }

                float delta = cardRt.anchoredPosition.y - sibling.anchoredPosition.y;
                if (delta > 0f && delta < nearestDistance)
                {
                    nearestDistance = delta;
                    nearest = sibling;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Aplica una pausa remota solicitada por el otro jugador sin mostrar el panel local.
        /// </summary>
        public void ApplyRemoteLanPause(CoopPlayerSlot remoteOwner)
        {
            _isRemoteLanPaused = true;
            IsPaused = true;
            ActivePauseOwner = remoteOwner;

            Time.timeScale = 0f;
            RestoreUiInputDevices();

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = true;
                _secondaryCameraFollow.RecenterSmooth();
            }
        }

        /// <summary>
        /// Revierte la pausa remota y restaura el tiempo normal.
        /// </summary>
        public void ApplyRemoteLanResume()
        {
            _isRemoteLanPaused = false;
            IsPaused = false;
            ActivePauseOwner = null;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            Time.timeScale = 1f;
            RestoreUiInputDevices();

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = false;
            }
        }

        private void NotifyLanPauseRequested()
        {
            if (_isLanPauseMode && !_isRemoteLanPaused)
            {
                _onLocalPauseRequested?.Invoke();
            }
        }

        private void NotifyLanResumeRequested()
        {
            if (_isLanPauseMode && !_isRemoteLanPaused)
            {
                _onLocalResumeRequested?.Invoke();
            }
        }

        private void NotifyLanAbandonRequested()
        {
            if (_isLanPauseMode && !_isRemoteLanPaused)
            {
                _onLocalAbandonRequested?.Invoke();
            }
        }

        /// <summary>Permite inyectar un proveedor de mandos en pruebas sin depender del hardware real.</summary>
        public void SetGamepadsProviderForTest(Func<IReadOnlyList<Gamepad>> provider)
        {
            _gamepadsProvider = provider;
        }

        /// <summary>
        /// Abre la pausa asignando el dueno exclusivo del menu.
        /// </summary>
        public void PauseForOwner(CoopPlayerSlot owner)
        {
            if (!_isCoopActive)
            {
                Pause();
                return;
            }

            ActivePauseOwner = owner;
            _coopOwnerInputReleased = false;
            Pause();
            ApplyOwnerUiRestriction();

            if (owner == CoopPlayerSlot.Player2)
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.None;
                GamepadUiNavigationHelper.SelectFirstInteractable(_resumeButton);
            }
        }

        /// <summary>
        /// Restaura los dispositivos del modulo de UI a todos los dispositivos disponibles.
        /// </summary>
        public void RestoreUiInputDevices()
        {
            if (_uiInputModule == null)
            {
                _uiInputModule = ResolveUiInputModule();
            }

            if (_uiInputModule != null && _uiInputModule.actionsAsset != null)
            {
                _uiInputModule.actionsAsset.devices = null;
            }

            _hasSavedUiDevices = false;
            _previousUiDevices = null;
        }

        private InputSystemUIInputModule ResolveUiInputModule()
        {
            EventSystem eventSystem = EventSystem.current;
            return eventSystem != null ? eventSystem.currentInputModule as InputSystemUIInputModule : null;
        }

        private CoopPlayerInputAssignment GetOwnerAssignment()
        {
            return ActivePauseOwner == CoopPlayerSlot.Player2
                ? _coopPlan.Player2
                : _coopPlan.Player1;
        }

        private Gamepad GetGamepadForSlot(CoopPlayerSlot slot)
        {
            CoopPlayerInputAssignment assignment = slot == CoopPlayerSlot.Player2
                ? _coopPlan.Player2
                : _coopPlan.Player1;

            if (assignment.GamepadIndex < 0)
            {
                return null;
            }

            IReadOnlyList<Gamepad> provided = _gamepadsProvider?.Invoke();
            if (provided != null && assignment.GamepadIndex < provided.Count)
            {
                return provided[assignment.GamepadIndex];
            }

            if (assignment.GamepadIndex < Gamepad.all.Count)
            {
                return Gamepad.all[assignment.GamepadIndex];
            }

            return null;
        }

        private void ApplyOwnerUiRestriction()
        {
            if (!ActivePauseOwner.HasValue)
            {
                return;
            }

            InputSystemUIInputModule module = ResolveUiInputModule();
            if (module == null)
            {
                return;
            }

            _uiInputModule = module;

            InputActionAsset actionsAsset = module.actionsAsset;
            if (actionsAsset == null)
            {
                return;
            }

            if (!_hasSavedUiDevices)
            {
                ReadOnlyArray<InputDevice>? currentDevices = actionsAsset.devices;
                _previousUiDevices = currentDevices.HasValue
                    ? currentDevices.Value.ToArray()
                    : Array.Empty<InputDevice>();
                _hasSavedUiDevices = true;
            }

            CoopPlayerInputAssignment assignment = GetOwnerAssignment();
            var ownerDevices = new List<InputDevice>(4);

            if (assignment.AllowKeyboardMouse)
            {
                if (Keyboard.current != null)
                {
                    ownerDevices.Add(Keyboard.current);
                }

                if (Mouse.current != null)
                {
                    ownerDevices.Add(Mouse.current);
                }
            }

            Gamepad ownerGamepad = GetGamepadForSlot(ActivePauseOwner.Value);
            if (ownerGamepad != null)
            {
                ownerDevices.Add(ownerGamepad);
            }

            actionsAsset.devices = new ReadOnlyArray<InputDevice>(ownerDevices.ToArray());
        }

        private bool IsOwnerDeviceAvailable()
        {
            if (!ActivePauseOwner.HasValue)
            {
                return true;
            }

            CoopPlayerInputAssignment assignment = GetOwnerAssignment();
            if (assignment.AllowKeyboardMouse && Keyboard.current != null)
            {
                return true;
            }

            return assignment.HasGamepad && GetGamepadForSlot(ActivePauseOwner.Value) != null;
        }

        private void ReleaseOwnerRestriction()
        {
            _coopOwnerInputReleased = true;
            RestoreUiInputDevices();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>
        /// Alterna entre estado de pausa y ejecución normal.
        /// </summary>
        public void TogglePause()
        {
            if (_helpPanelController != null && (_helpPanelController.IsVisible || _helpPanelController.ClosedThisFrame))
            {
                return;
            }

            if (_startPromptUI != null && !_startPromptUI.HasStarted)
            {
                return;
            }

            if (_isSettingsOpen)
            {
                CloseSettings();
                return;
            }

            if (IsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        /// <summary>
        /// Detiene el tiempo, abre la ventana de pausa y recentra suavemente la cámara.
        /// </summary>
        public void Pause()
        {
            NotifyLanPauseRequested();

            IsPaused = true;
            _isSettingsOpen = false;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(true);
            }

            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_pauseOpenClip != null)
            {
                CampusUiThemeAsset.PlayClickSound(_pauseOpenClip, _theme);
            }

            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = true;
                _secondaryCameraFollow.RecenterSmooth();
            }

            if (InputDeviceModeTracker.IsGamepadActive)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(
                    _resumeButton,
                    _settingsButton,
                    _helpButton,
                    _restartButton,
                    _abandonButton);
            }

            ConfigureExplicitPauseNavigation();
        }

        /// <summary>
        /// Oculta temporalmente la ventana de pausa y abre el panel de ayuda.
        /// </summary>
        public void OpenHelp()
        {
            if (_helpPanelController == null)
            {
                _helpPanelController = FindAnyObjectByType<HelpPanelController>();
            }

            if (_helpPanelController == null)
            {
                return;
            }

            if (_isCoopActive && ActivePauseOwner.HasValue)
            {
                CoopPlayerInputAssignment assignment = GetOwnerAssignment();
                _helpPanelController.SetCoopOwnerFilter(
                    assignment.AllowKeyboardMouse,
                    GetGamepadForSlot(ActivePauseOwner.Value));
            }
            else
            {
                _helpPanelController.ClearCoopOwnerFilter();
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            _helpPanelController.OpenFromPause();
        }

        /// <summary>
        /// Restaura la visibilidad del menú de pausa al regresar desde la ayuda.
        /// </summary>
        public void ReturnFromHelp()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ClearCoopOwnerFilter();
            }

            if (IsPaused && _pausePanel != null)
            {
                _pausePanel.SetActive(true);

                if (_isCoopActive && ActivePauseOwner.HasValue)
                {
                    ApplyOwnerUiRestriction();
                    if (ActivePauseOwner.Value == CoopPlayerSlot.Player2)
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_resumeButton);
                        return;
                    }
                }

                if (InputDeviceModeTracker.IsGamepadActive)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractable(_helpButton, _resumeButton);
                }
            }
        }

        /// <summary>
        /// Restaura el tiempo normal, oculta la ventana de pausa y reactiva el control de cámara.
        /// </summary>
        public void Resume()
        {
            NotifyLanResumeRequested();

            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
                _helpPanelController.ClearCoopOwnerFilter();
            }

            _isSettingsOpen = false;
            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            ClosedFrame = Time.frameCount;
            IsPaused = false;
            RestoreUiInputDevices();
            ActivePauseOwner = null;
            _coopOwnerInputReleased = false;

            if (_isCoopActive)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            Time.timeScale = 1f;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = false;
            }
        }

        /// <summary>
        /// Restablece el tiempo y recarga la escena actual.
        /// </summary>
        public void Restart()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
            }

            Time.timeScale = 1f;
            ClosedFrame = Time.frameCount;
            IsPaused = false;
            RestoreUiInputDevices();
            ActivePauseOwner = null;
            _coopOwnerInputReleased = false;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = false;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.isLoaded)
            {
                SceneManager.LoadScene(activeScene.buildIndex);
            }
        }

        /// <summary>
        /// Abandona el turno voluntariamente, penaliza reputación y muestra el resumen.
        /// </summary>
        public void Abandon()
        {
            if (_isLanPauseMode && _sessionController != null)
            {
                if (_sessionController.LocalPlayerSlot == CoopPlayerSlot.Player2)
                {
                    ForceCloseLocalPausePanelForLanFinish();
                    _onLocalAbandonRequested?.Invoke();
                    return;
                }

                if (_sessionController.LocalPlayerSlot == CoopPlayerSlot.Player1)
                {
                    ForceCloseLocalPausePanelForLanFinish();
                    _sessionController.AbandonShift();
                    _summaryUI?.ShowSummaryForAbandonment();
                    return;
                }
            }

            NotifyLanAbandonRequested();

            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
            }

            Time.timeScale = 1f;
            ClosedFrame = Time.frameCount;
            IsPaused = false;
            RestoreUiInputDevices();
            ActivePauseOwner = null;
            _coopOwnerInputReleased = false;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.IsMenuOpen = true;
                _secondaryCameraFollow.RecenterSmooth();
            }

            if (_sessionController != null)
            {
                _sessionController.AbandonShift();
            }

            if (_summaryUI != null)
            {
                _summaryUI.ShowSummaryForAbandonment();
            }
        }

        /// <summary>
        /// Muestra el panel de ajustes de audio dentro del menú de pausa.
        /// </summary>
        public void OpenSettings()
        {
            if (_settingsPanel == null)
            {
                return;
            }

            _isSettingsOpen = true;
            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(false);
            }

            _settingsPanel.SetActive(true);
            SyncSettingsUi();
            ConfigureExplicitPauseNavigation();
            if (InputDeviceModeTracker.IsGamepadActive)
            {
                if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                        _masterVolumeSlider,
                        _musicVolumeSlider,
                        _sfxVolumeSlider) && _settingsPanel != null)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_settingsPanel.transform);
                }
            }
        }

        /// <summary>
        /// Guarda los ajustes de audio y regresa al menú principal de pausa.
        /// </summary>
        public void CloseSettings()
        {
            ApplySettingsFromSliders();
            _isSettingsOpen = false;

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (IsPaused && _pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            if (IsPaused && InputDeviceModeTracker.IsGamepadActive)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_settingsButton, _resumeButton);
            }
        }

        private void HandleInputDeviceModeChanged(InputDeviceMode mode)
        {
            if (!IsPaused || (_helpPanelController != null && _helpPanelController.IsVisible))
            {
                return;
            }

            if (_isCoopActive)
            {
                return;
            }

            if (mode == InputDeviceMode.KeyboardMouse)
            {
                GamepadUiNavigationHelper.ClearSelectionUnlessInputFieldFocused();
                return;
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null ||
                (eventSystem.currentSelectedGameObject != null &&
                 eventSystem.currentSelectedGameObject.activeInHierarchy))
            {
                return;
            }

            if (_isSettingsOpen)
            {
                if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                        _masterVolumeSlider,
                        _musicVolumeSlider,
                        _sfxVolumeSlider) && _settingsPanel != null)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_settingsPanel.transform);
                }
            }
            else
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(
                    _resumeButton,
                    _settingsButton,
                    _helpButton,
                    _restartButton,
                    _abandonButton);
            }
        }

        private void SyncSettingsUi()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            bool hasCareerSettings = _careerManager != null && _careerManager.Settings != null;
            SaveSettingsData current = hasCareerSettings
                ? _careerManager.Settings
                : SaveSettingsData.CreateDefault();

            float cameraSensitivity = current.CameraSensitivity;
            float gamepadSensitivity = current.GamepadCameraSensitivity;
            bool inverseSteering = current.InverseSteering;
            if (!hasCareerSettings)
            {
                if (_cameraFollow != null)
                {
                    cameraSensitivity = _cameraFollow.SensitivityMultiplier;
                    gamepadSensitivity = _cameraFollow.GamepadSensitivityMultiplier;
                }

                if (_busInputReader != null)
                {
                    inverseSteering = _busInputReader.InvertSteering;
                }
            }

            _isSyncingSettingsUi = true;
            try
            {
                SyncSlider(_masterVolumeSlider, current.MasterVolume, _masterVolumeValueText);
                SyncSlider(_musicVolumeSlider, current.MusicVolume, _musicVolumeValueText);
                SyncSlider(_sfxVolumeSlider, current.SfxVolume, _sfxVolumeValueText);
                SyncSensitivitySlider(_cameraSensitivitySlider, cameraSensitivity, _cameraSensitivityValueText);
                SyncSensitivitySlider(_gamepadCameraSensitivitySlider, gamepadSensitivity, _gamepadCameraSensitivityValueText);

                if (_inverseSteeringToggle != null)
                {
                    _inverseSteeringToggle.SetIsOnWithoutNotify(inverseSteering);
                }
            }
            finally
            {
                _isSyncingSettingsUi = false;
            }
        }

        private static void SyncSlider(Slider slider, float value, TMP_Text label)
        {
            float clamped = Mathf.Clamp(value, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            if (slider != null)
            {
                slider.minValue = SaveSettingsValidator.MinVolume;
                slider.maxValue = SaveSettingsValidator.MaxVolume;
                slider.SetValueWithoutNotify(clamped);
            }

            if (label != null)
            {
                label.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", clamped);
            }
        }

        private static void SyncSensitivitySlider(Slider slider, float value, TMP_Text label)
        {
            float clamped = Mathf.Clamp(value, SaveSettingsValidator.MinCameraSensitivity, SaveSettingsValidator.MaxCameraSensitivity);
            if (slider != null)
            {
                slider.minValue = SaveSettingsValidator.MinCameraSensitivity;
                slider.maxValue = SaveSettingsValidator.MaxCameraSensitivity;
                slider.SetValueWithoutNotify(clamped);
            }

            if (label != null)
            {
                label.text = string.Format(CultureInfo.InvariantCulture, "{0:0.00}x", clamped);
            }
        }

        private void HandleSettingsSliderChanged(float _)
        {
            if (_isSyncingSettingsUi)
            {
                return;
            }

            ApplySettingsFromSliders();
        }

        private void HandleSettingsToggleChanged(bool _)
        {
            if (_isSyncingSettingsUi)
            {
                return;
            }

            ApplySettingsFromSliders();
        }

        private void ApplySettingsFromSliders()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            SaveSettingsData baseSettings = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings.Clone()
                : SaveSettingsData.CreateDefault();

            float master = _masterVolumeSlider != null ? _masterVolumeSlider.value : baseSettings.MasterVolume;
            float music = _musicVolumeSlider != null ? _musicVolumeSlider.value : baseSettings.MusicVolume;
            float sfx = _sfxVolumeSlider != null ? _sfxVolumeSlider.value : baseSettings.SfxVolume;
            float cameraSens = _cameraSensitivitySlider != null ? _cameraSensitivitySlider.value : baseSettings.CameraSensitivity;
            float gamepadSens = _gamepadCameraSensitivitySlider != null ? _gamepadCameraSensitivitySlider.value : baseSettings.GamepadCameraSensitivity;
            bool inverseSteering = _inverseSteeringToggle != null ? _inverseSteeringToggle.isOn : baseSettings.InverseSteering;

            baseSettings.MasterVolume = Mathf.Clamp(master, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            baseSettings.MusicVolume = Mathf.Clamp(music, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            baseSettings.SfxVolume = Mathf.Clamp(sfx, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            baseSettings.CameraSensitivity = Mathf.Clamp(cameraSens, SaveSettingsValidator.MinCameraSensitivity, SaveSettingsValidator.MaxCameraSensitivity);
            baseSettings.GamepadCameraSensitivity = Mathf.Clamp(gamepadSens, SaveSettingsValidator.MinCameraSensitivity, SaveSettingsValidator.MaxCameraSensitivity);
            baseSettings.InverseSteering = inverseSteering;

            if (_masterVolumeValueText != null) _masterVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.MasterVolume);
            if (_musicVolumeValueText != null) _musicVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.MusicVolume);
            if (_sfxVolumeValueText != null) _sfxVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.SfxVolume);
            if (_cameraSensitivityValueText != null) _cameraSensitivityValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:0.00}x", baseSettings.CameraSensitivity);
            if (_gamepadCameraSensitivityValueText != null) _gamepadCameraSensitivityValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:0.00}x", baseSettings.GamepadCameraSensitivity);

            if (_careerManager != null)
            {
                _careerManager.ApplyAndSaveSettings(baseSettings);
            }
            else
            {
                AudioListener.volume = baseSettings.MasterVolume;
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.ApplySensitivityMultiplier(baseSettings.CameraSensitivity);
                _cameraFollow.ApplyGamepadSensitivityMultiplier(baseSettings.GamepadCameraSensitivity);
            }

            if (_secondaryCameraFollow != null)
            {
                _secondaryCameraFollow.ApplySensitivityMultiplier(baseSettings.CameraSensitivity);
                _secondaryCameraFollow.ApplyGamepadSensitivityMultiplier(baseSettings.GamepadCameraSensitivity);
            }

            if (_busInputReader == null)
            {
                _busInputReader = FindAnyObjectByType<BusInputReader>();
            }

            if (_busInputReader != null)
            {
                _busInputReader.InvertSteering = baseSettings.InverseSteering;
            }

            if (_secondaryInputReader != null)
            {
                _secondaryInputReader.InvertSteering = baseSettings.InverseSteering;
            }
        }

        private void BindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.AddListener(Resume);
            }

            if (_helpButton != null)
            {
                _helpButton.onClick.AddListener(OpenHelp);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.AddListener(OpenSettings);
            }

            if (_settingsBackButton != null)
            {
                _settingsBackButton.onClick.AddListener(CloseSettings);
            }

            if (_masterVolumeSlider != null) _masterVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_musicVolumeSlider != null) _musicVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_cameraSensitivitySlider != null) _cameraSensitivitySlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_gamepadCameraSensitivitySlider != null) _gamepadCameraSensitivitySlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_inverseSteeringToggle != null) _inverseSteeringToggle.onValueChanged.AddListener(HandleSettingsToggleChanged);

            if (_restartButton != null)
            {
                _restartButton.onClick.AddListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.AddListener(Abandon);
            }

            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToPauseMenu -= ReturnFromHelp;
                _helpPanelController.OnClosedToPauseMenu += ReturnFromHelp;
            }
        }

        private void UnbindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.RemoveListener(Resume);
            }

            if (_helpButton != null)
            {
                _helpButton.onClick.RemoveListener(OpenHelp);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.RemoveListener(OpenSettings);
            }

            if (_settingsBackButton != null)
            {
                _settingsBackButton.onClick.RemoveListener(CloseSettings);
            }

            if (_masterVolumeSlider != null) _masterVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_musicVolumeSlider != null) _musicVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_cameraSensitivitySlider != null) _cameraSensitivitySlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_gamepadCameraSensitivitySlider != null) _gamepadCameraSensitivitySlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_inverseSteeringToggle != null) _inverseSteeringToggle.onValueChanged.RemoveListener(HandleSettingsToggleChanged);

            if (_restartButton != null)
            {
                _restartButton.onClick.RemoveListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.RemoveListener(Abandon);
            }

            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToPauseMenu -= ReturnFromHelp;
            }
        }

        private void ConfigureExplicitPauseNavigation()
        {
            ConfigureVerticalExplicitChain(
                _resumeButton,
                _helpButton,
                _settingsButton,
                _restartButton,
                _abandonButton);

            ConfigureVerticalExplicitChain(
                _masterVolumeSlider,
                _musicVolumeSlider,
                _sfxVolumeSlider,
                _cameraSensitivitySlider,
                _gamepadCameraSensitivitySlider,
                _inverseSteeringToggle);

            if (_settingsBackButton != null)
            {
                Navigation backNav = _settingsBackButton.navigation;
                backNav.mode = Navigation.Mode.None;
                _settingsBackButton.navigation = backNav;
            }
        }

        private void ConfigureVerticalExplicitChain(params Selectable[] candidates)
        {
            _navigationBuffer.Clear();
            if (candidates == null)
            {
                return;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                Selectable candidate = candidates[i];
                if (candidate != null && candidate.gameObject.activeSelf && candidate.IsInteractable())
                {
                    _navigationBuffer.Add(candidate);
                }
            }

            int count = _navigationBuffer.Count;
            if (count == 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Selectable current = _navigationBuffer[i];
                Navigation nav = current.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = _navigationBuffer[(i - 1 + count) % count];
                nav.selectOnDown = _navigationBuffer[(i + 1) % count];
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                current.navigation = nav;
            }

            _navigationBuffer.Clear();
        }
    }
}
