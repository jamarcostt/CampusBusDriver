using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Session;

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

        /// <summary>Tema visual resuelto para el cartel inicial.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Indica si ya se ha activado el inicio de la jornada.</summary>
        public bool HasStarted { get; private set; }

        /// <summary>Panel contenedor de la pantalla de bienvenida.</summary>
        public GameObject PromptPanel => _promptPanel;

        /// <summary>Texto descriptivo del prompt.</summary>
        public TMP_Text PromptText => _promptText;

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

            if (_promptPanel != null)
            {
                _promptPanel.SetActive(true);
            }

            if (_promptText != null && string.IsNullOrEmpty(_promptText.text))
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

            if (_cameraFollow != null && !HasStarted)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            SubscribeEvents();
            RefreshDailyEventDisplay();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();

            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartShift);
            }
        }

        private void Update()
        {
            if (HasStarted)
            {
                return;
            }

            if (_helpPanelController != null && (_helpPanelController.IsVisible || _helpPanelController.ClosedThisFrame))
            {
                return;
            }

            bool playerAction = false;

            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            {
                if (!Keyboard.current.escapeKey.wasPressedThisFrame && !Keyboard.current.pKey.wasPressedThisFrame)
                {
                    playerAction = true;
                }
            }

            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
            {
                playerAction = true;
            }

            if (playerAction)
            {
                StartShift();
            }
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
            HelpPanelController helpPanelController = null)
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

            if (_startButton != null)
            {
                _startButton.onClick.AddListener(StartShift);
            }

            if (_cameraFollow != null && !HasStarted)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_promptText != null && string.IsNullOrEmpty(_promptText.text))
            {
                _promptText.text = _defaultMessage;
            }

            CaptureBasePromptMessage();
            SubscribeEvents();
            RefreshDailyEventDisplay();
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
        /// Oculta el aviso inicial, abre la ayuda inicial si procede o da comienzo formal a la jornada.
        /// </summary>
        public void StartShift()
        {
            if (HasStarted)
            {
                return;
            }

            if (_helpPanelController != null && !_helpPanelController.IsVisible && _helpPanelController.TryOpenAtShiftStart())
            {
                if (_promptPanel != null)
                {
                    _promptPanel.SetActive(false);
                }

                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;

                if (_cameraFollow != null)
                {
                    _cameraFollow.IsMenuOpen = true;
                }

                return;
            }

            CompleteStartShift();
        }

        private void CompleteStartShift()
        {
            if (HasStarted)
            {
                return;
            }

            HasStarted = true;

            if (_promptPanel != null)
            {
                _promptPanel.SetActive(false);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_sessionController != null && !_sessionController.IsShiftActive && !_sessionController.IsShiftFinished)
            {
                _sessionController.StartShift();
            }
        }

        private void SubscribeEvents()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToStartShift -= CompleteStartShift;
                _helpPanelController.OnClosedToStartShift += CompleteStartShift;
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
                _helpPanelController.OnClosedToStartShift -= CompleteStartShift;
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
