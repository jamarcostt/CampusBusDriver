using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del HUD de conducción principal (INT-10, JUG-27).
    /// Muestra en tiempo real velocímetro radial sin tacómetro, marcha, reloj de jornada,
    /// pasajeros a bordo, próxima parada en matriz LED, estado de puertas, estrés y claxon.
    /// </summary>
    [DisallowMultipleComponent]
    public class DrivingHUDController : MonoBehaviour
    {
        public const float SpeedArcStartFill = 1f / 6f;
        public const float SpeedArcEndFill = 5f / 6f;

        private static readonly string[] SpeedStrings = CreateSpeedStrings(160);
        private static readonly string[] GearStrings = { "R", "N", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        private static readonly Color StopRequestedPilotOnColor = new Color(1f, 0.22f, 0.20f, 1f);
        private static readonly Color StopRequestedPilotOffColor = new Color(0.38f, 0.36f, 0.34f, 0.35f);
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Controlador del vehículo. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusController _busController;

        [Tooltip("Controlador de puertas del vehículo. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusDoorController _doorController;

        [Header("UI Text Bindings")]
        [Tooltip("Texto para mostrar la velocidad actual en km/h.")]
        [SerializeField] private TMP_Text _speedometerText;

        [Tooltip("Texto para mostrar el reloj de jornada y tiempo restante.")]
        [SerializeField] private TMP_Text _clockText;

        [Tooltip("Texto para mostrar pasajeros a bordo y aforo total.")]
        [SerializeField] private TMP_Text _occupancyText;

        [Tooltip("Texto para mostrar el estado de las puertas (ABIERTAS/CERRADAS).")]
        [SerializeField] private TMP_Text _doorsStateText;

        [Tooltip("Texto para mostrar la próxima parada o la parada en la que está detenido.")]
        [SerializeField] private TMP_Text _nextStopText;

        [Header("Stress & Horn UI Bindings")]
        [Tooltip("Imagen de relleno de la barra de estrés.")]
        [SerializeField] private Image _stressBarFill;

        [Tooltip("Texto del porcentaje de estrés.")]
        [SerializeField] private TMP_Text _stressText;

        [Tooltip("Texto de estado del claxon.")]
        [SerializeField] private TMP_Text _hornStatusText;

        [Tooltip("Imagen opcional de progreso de enfriamiento del claxon.")]
        [SerializeField] private Image _hornCooldownFill;

        [Header("Visual HUD Bindings (JUG-27)")]
        [Tooltip("Valor numérico principal de velocidad en km/h.")]
        [SerializeField] private TMP_Text _speedValueText;

        [Tooltip("Etiqueta fija de unidad ('KM/H').")]
        [SerializeField] private TMP_Text _speedUnitText;

        [Tooltip("Indicador compacto de marcha ('R', 'N', '1'..'5').")]
        [SerializeField] private TMP_Text _gearText;

        [Tooltip("Imagen radial (Radial360) del arco de velocidad.")]
        [SerializeField] private Image _speedArcFill;

        [Tooltip("Texto secundario con el tiempo restante de la jornada.")]
        [SerializeField] private TMP_Text _remainingClockText;

        [Tooltip("Widget analógico del reloj de jornada.")]
        [SerializeField] private AnalogShiftClockWidget _analogShiftClock;

        [Tooltip("Cabecera del display LED de parada ('PRÓXIMA PARADA' / 'EN PARADA').")]
        [SerializeField] private TMP_Text _nextStopHeaderText;

        [Tooltip("Componente LED matricial de próxima parada.")]
        [SerializeField] private LedDotMatrixDisplay _nextStopLedDisplay;

        [Tooltip("Luz indicadora circular del estado de puertas.")]
        [SerializeField] private Image _doorIndicatorLight;

        [Header("Circular Status Indicators")]
        [SerializeField] private GameObject _panelStatusIndicators;
        [SerializeField] private Image _passengersCircleBackground;
        [SerializeField] private Image _passengersAlertRing;
        [SerializeField] private TMP_Text _passengersCircleText;
        [SerializeField] private Image _passengersSilhouetteIcon;
        [SerializeField] private Image _doorsCircleBackground;
        [SerializeField] private Image _doorsAlertRing;
        [SerializeField] private Image _doorsStateIcon;
        [SerializeField] private Sprite _doorsClosedSprite;
        [SerializeField] private Sprite _doorsOpenSprite;
        [SerializeField] private Image _stressCircleBackground;
        [SerializeField] private Image _stressRingFill;
        [SerializeField] private Image _stressFaceIcon;
        [SerializeField] private Sprite _faceHappySprite;
        [SerializeField] private Sprite _faceNeutralSprite;
        [SerializeField] private Sprite _faceStressedSprite;
        [SerializeField] private float _alertBlinkSpeed = 6.0f;

        [Header("Horn Circular Indicator")]
        [SerializeField] private Image _hornCircleBackground;
        [SerializeField] private Image _hornContourFill;
        [SerializeField] private Image _hornIcon;
        [SerializeField] private GameObject _hornKeyBadge;

        [Header("Input Prompt Badges")]
        [SerializeField] private GameObject _doorsKeyBadge;
        [SerializeField] private GameObject _speedLimiterKeyBadge;
        [SerializeField] private GameObject _doorsGamepadBadge;
        [SerializeField] private GameObject _hornGamepadBadge;
        [SerializeField] private GameObject _speedLimiterGamepadBadge;
        [SerializeField] private GameObject _repositionGamepadContainer;

        [Header("Speed Limiter & Stop Request UI")]
        [SerializeField] private Image _speedLimiterBgImage;
        [SerializeField] private Image _speedLimiterAlertRingImage;
        [SerializeField] private TMP_Text _speedLimiterValueText;
        [SerializeField] private Image _nextStopBorderImage;
        [SerializeField] private TMP_Text _stopRequestedPilotText;
        [SerializeField] private TMP_Text _clockScheduleRangeText;

        [Header("Reposition Prompt UI")]
        [Tooltip("Grupo de canvas para la notificación latente de recolocación cuando el autobús queda atascado.")]
        [SerializeField] private CanvasGroup _repositionPromptGroup;

        [Tooltip("Texto TMP de la notificación latente de recolocación.")]
        [SerializeField] private TMP_Text _repositionPromptText;

        [Tooltip("Velocidad de pulsación sinusoidal de la notificación de recolocación.")]
        [SerializeField] private float _promptPulseSpeed = 2.2f;

        [Header("Clock Audio")]
        [Tooltip("Sonido de alarma al iniciar turno, pasar cada hora y finalizar turno.")]
        [SerializeField] private AudioClip _clockAlarmClip;

        [Tooltip("Sonido de tic-tac en bucle durante la última hora del turno.")]
        [SerializeField] private AudioClip _clockTickTockClip;

        [Tooltip("Volumen base de la alarma del reloj.")]
        [SerializeField] [Range(0f, 1f)] private float _clockAlarmVolume = 0.45f;

        [Tooltip("Volumen base del tic-tac de última hora.")]
        [SerializeField] [Range(0f, 1f)] private float _clockTickTockVolume = 0.95f;

        [Tooltip("Multiplicador de velocidad (pitch) del tic-tac en los últimos 10 minutos del turno.")]
        [SerializeField] [Range(1f, 1.6f)] private float _last10MinTickTockPitch = 1.25f;

        [Header("Next Stop PA Audio")]
        [Tooltip("Locuciones de megafonía por cada parada en orden de ruta (0..21).")]
        [SerializeField] private AudioClip[] _nextStopAnnouncementClips;

        [Tooltip("Volumen base de las locuciones de megafonía de próxima parada.")]
        [SerializeField] [Range(0f, 1f)] private float _nextStopAnnouncementVolume = 0.65f;

        [Header("Shift Info Panel")]
        [SerializeField] private GameObject _shiftInfoPanel;
        [SerializeField] private TMP_Text _infoPassengersValueText;
        [SerializeField] private TMP_Text _infoRemainingStopsValueText;
        [SerializeField] private TMP_Text _infoReputationIndexValueText;
        [SerializeField] private Image _infoReputationTrendIcon;

        private int _lastCompletedStopIndex = -1;
        private int _boardedThisStop;
        private int _alightedThisStop;
        private const float OutOfBoundsNoticeDurationSeconds = 2.5f;
        private const float OutOfBoundsFadeInSeconds = 0.35f;
        private const float OutOfBoundsFadeOutSeconds = 1.1f;
        private const string OutOfBoundsNoticeText = "Volviendo a la zona de juego...";
        private const string ApproachingBoundaryText = "Abandonando la zona de juego...";

        private bool _isSubscribed;
        private float _outOfBoundsNoticeRemaining;
        private string _defaultRepositionPromptText;
        private Color _defaultRepositionPromptColor = Color.white;
        private bool _hasDefaultRepositionPromptStyle;
        private bool _isInputModeSubscribed;
        private float _doorsOpenDurationSeconds;
        private bool _isStressMaxed;
        private AudioSource _clockAlarmSource;
        private AudioSource _clockTickTockSource;
        private AudioSource _paAudioSource;
        private int _lastClockWholeHour = -1;
        private float _lastAlarmTime = -1f;
        private bool _isShiftActiveForAudio;
        private int _lastAnnouncedNextStopIndex = -1;

        // UI dirty-checking cache
        private bool _hasLastSpeed;
        private int _lastSpeedKmh = int.MinValue;
        private int _lastGearIndex = int.MinValue;
        private float _lastSpeedArcFill = -1f;

        private bool _hasLastClock;
        private bool _lastClockHasData;
        private int _lastFormattedGameMinute = int.MinValue;
        private int _lastRemainingMinutes = int.MinValue;

        private bool _hasLastOccupancy;
        private int _lastPassengerCount = int.MinValue;
        private int _lastPassengerCapacity = int.MinValue;
        private bool _lastInStopOpen;
        private int _lastBoarded = int.MinValue;
        private int _lastAlighted = int.MinValue;
        private int _lastOccupancyZone = -1;

        private bool _hasLastDoors;
        private bool _lastDoorsOpen;
        private bool _lastDoorsAlertActive;

        private bool _hasLastNextStop;
        private bool _lastNextStopHasRoute;
        private int _lastCurrentStopIndex = int.MinValue;
        private int _lastNextStopCompletedIndex = int.MinValue;
        private bool _lastIsNextStopReturnClosure;

        private bool _hasLastSpeedLimiter;
        private bool _lastSpeedLimiterEnabled;
        private int _lastSpeedLimitKmh = int.MinValue;
        private bool _lastIsSpeeding;

        private bool _hasLastStopRequested;
        private bool _lastStopRequested;

        private bool _hasLastClockScheduleTag;
        private int _lastScheduleStartMinutes = int.MinValue;
        private int _lastScheduleEndMinutes = int.MinValue;

        private bool _hasLastStress;
        private float _lastStressNormalized = -1f;
        private StressThresholdZone _lastStressZone = (StressThresholdZone)(-1);
        private int _lastStressPercentInt = int.MinValue;
        private bool _lastStressMaxed;

        private bool _hasLastHorn;
        private bool _lastHornReady;
        private int _lastHornRemainingTenths = int.MinValue;
        private float _lastHornCooldownFill = -1f;
        private int _lastHornColorTier = -1;

        private bool _hasLastShiftInfo;
        private int _lastInfoPassengers = int.MinValue;
        private int _lastInfoPassengerObjective = int.MinValue;
        private int _lastInfoRemainingStops = int.MinValue;
        private int _lastInfoTotalStops = int.MinValue;
        private int _lastInfoReputationTenths = int.MinValue;

        private bool _hasLastInputPromptMode;
        private bool _lastPromptWasGamepad;

        /// <summary>Tema visual resuelto para el HUD.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Controlador de autobús enlazado.</summary>
        public BusController BusController => _busController;

        /// <summary>Controlador de puertas enlazado.</summary>
        public BusDoorController DoorController => _doorController;

        /// <summary>Widget analógico del reloj de jornada.</summary>
        public AnalogShiftClockWidget AnalogShiftClock => _analogShiftClock;

        /// <summary>Número de pasajeros que han subido al autobús en la parada actual.</summary>
        public int BoardedThisStop => _boardedThisStop;

        /// <summary>Número de pasajeros que han bajado del autobús en la parada actual.</summary>
        public int AlightedThisStop => _alightedThisStop;

        /// <summary>Elemento de texto del velocímetro.</summary>
        public TMP_Text SpeedometerText => _speedometerText;

        /// <summary>Elemento de texto del reloj.</summary>
        public TMP_Text ClockText => _clockText;

        /// <summary>Elemento de texto de ocupación.</summary>
        public TMP_Text OccupancyText => _occupancyText;

        /// <summary>Elemento de texto del estado de puertas.</summary>
        public TMP_Text DoorsStateText => _doorsStateText;

        /// <summary>Elemento de texto de próxima parada.</summary>
        public TMP_Text NextStopText => _nextStopText;

        /// <summary>Imagen de relleno de la barra de estrés.</summary>
        public Image StressBarFill => _stressBarFill;

        /// <summary>Elemento de texto del porcentaje de estrés.</summary>
        public TMP_Text StressText => _stressText;

        /// <summary>Elemento de texto del estado del claxon.</summary>
        public TMP_Text HornStatusText => _hornStatusText;

        /// <summary>Imagen de progreso de enfriamiento del claxon.</summary>
        public Image HornCooldownFill => _hornCooldownFill;

        /// <summary>Texto numérico principal de velocidad.</summary>
        public TMP_Text SpeedValueText => _speedValueText;

        /// <summary>Texto de unidad del velocímetro.</summary>
        public TMP_Text SpeedUnitText => _speedUnitText;

        /// <summary>Texto compacto de marcha.</summary>
        public TMP_Text GearText => _gearText;

        /// <summary>Imagen radial del arco del velocímetro.</summary>
        public Image SpeedArcFill => _speedArcFill;

        /// <summary>Texto secundario del tiempo restante de turno.</summary>
        public TMP_Text RemainingClockText => _remainingClockText;

        /// <summary>Cabecera del cartel LED de parada.</summary>
        public TMP_Text NextStopHeaderText => _nextStopHeaderText;

        /// <summary>Display LED matricial de próxima parada.</summary>
        public LedDotMatrixDisplay NextStopLedDisplay => _nextStopLedDisplay;

        /// <summary>Luz indicadora de estado de puertas.</summary>
        public Image DoorIndicatorLight => _doorIndicatorLight;

        /// <summary>Último índice de parada completada.</summary>
        public int LastCompletedStopIndex => _lastCompletedStopIndex;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);
            ResolveReferences();
        }

        private void Start()
        {
            SubscribeEvents();
            RefreshAll();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            SubscribeInputDeviceMode();
            RefreshAll();
            ApplyInputPromptMode(InputDeviceModeTracker.IsGamepadActive, force: true);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            UnsubscribeInputDeviceMode();
            StopClockTickTock();
            StopNextStopAnnouncement();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            UnsubscribeInputDeviceMode();
        }

        private void Update()
        {
            if (_sessionController == null || _busController == null || _doorController == null)
            {
                bool hadSession = _sessionController != null;
                ResolveReferences();
                if (!hadSession && _sessionController != null)
                {
                    UnsubscribeEvents();
                    InvalidateUiCache();
                }

                SubscribeEvents();
            }

            UpdateSpeedometer();
            UpdateClock();
            UpdateClockScheduleTag();
            UpdateOccupancy();
            UpdateDoorsState();
            UpdateNextStop();
            UpdateStopRequestedIndicator();
            UpdateSpeedLimiter();
            UpdateStressFromSession();
            UpdateHornFromSession();
            UpdateShiftInfoPanel();
            UpdateRepositionPrompt();
            if (_clockTickTockSource != null && _clockTickTockSource.isPlaying && Time.timeScale <= 0.001f)
            {
                _clockTickTockSource.volume = 0f;
            }
        }

        /// <summary>
        /// Invalida la caché de dirty-checking del HUD para forzar el repintado de todos los sub-paneles.
        /// </summary>
        public void InvalidateUiCache()
        {
            _hasLastSpeed = false;
            _lastSpeedKmh = int.MinValue;
            _lastGearIndex = int.MinValue;
            _lastSpeedArcFill = -1f;

            _hasLastClock = false;
            _lastClockUpdateTime = float.NegativeInfinity;
            _lastShiftInfoUpdateTime = float.NegativeInfinity;
            _lastClockHasData = false;
            _lastFormattedGameMinute = int.MinValue;
            _lastRemainingMinutes = int.MinValue;

            _hasLastOccupancy = false;
            _lastPassengerCount = int.MinValue;
            _lastPassengerCapacity = int.MinValue;
            _lastInStopOpen = false;
            _lastBoarded = int.MinValue;
            _lastAlighted = int.MinValue;
            _lastOccupancyZone = -1;

            _hasLastDoors = false;
            _lastDoorsOpen = false;
            _lastDoorsAlertActive = false;

            _hasLastNextStop = false;
            _lastNextStopHasRoute = false;
            _lastCurrentStopIndex = int.MinValue;
            _lastNextStopCompletedIndex = int.MinValue;
            _lastIsNextStopReturnClosure = false;

            _hasLastSpeedLimiter = false;
            _lastSpeedLimiterEnabled = false;
            _lastSpeedLimitKmh = int.MinValue;
            _lastIsSpeeding = false;

            _hasLastStopRequested = false;
            _lastStopRequested = false;

            _hasLastClockScheduleTag = false;
            _lastScheduleStartMinutes = int.MinValue;
            _lastScheduleEndMinutes = int.MinValue;

            _hasLastStress = false;
            _lastStressNormalized = -1f;
            _lastStressZone = (StressThresholdZone)(-1);
            _lastStressPercentInt = int.MinValue;
            _lastStressMaxed = false;

            _hasLastHorn = false;
            _lastHornReady = false;
            _lastHornRemainingTenths = int.MinValue;
            _lastHornCooldownFill = -1f;
            _lastHornColorTier = -1;

            _hasLastShiftInfo = false;
            _lastInfoPassengers = int.MinValue;
            _lastInfoPassengerObjective = int.MinValue;
            _lastInfoRemainingStops = int.MinValue;
            _lastInfoTotalStops = int.MinValue;
            _lastInfoReputationTenths = int.MinValue;

            _hasLastInputPromptMode = false;
            _lastPromptWasGamepad = false;
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI y runtime (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            BusController busController,
            BusDoorController doorController,
            TMP_Text speedometerText,
            TMP_Text clockText,
            TMP_Text occupancyText,
            TMP_Text doorsStateText,
            TMP_Text nextStopText)
        {
            InvalidateUiCache();
            UnsubscribeEvents();

            _sessionController = sessionController;
            _busController = busController;
            _doorController = doorController;
            _speedometerText = speedometerText;
            _clockText = clockText;
            _occupancyText = occupancyText;
            _doorsStateText = doorsStateText;
            _nextStopText = nextStopText;

            SubscribeEvents();
            RefreshAll();
        }

        /// <summary>
        /// Configura manualmente los elementos UI de estrés y claxon (útil para tests e inicialización procedural).
        /// </summary>
        public void SetStressAndHornReferences(
            Image stressBarFill,
            TMP_Text stressText,
            TMP_Text hornStatusText,
            Image hornCooldownFill = null)
        {
            InvalidateUiCache();
            _stressBarFill = stressBarFill;
            _stressText = stressText;
            _hornStatusText = hornStatusText;
            _hornCooldownFill = hornCooldownFill;

            UpdateStressFromSession();
            UpdateHornFromSession();
            UpdateShiftInfoPanel();
        }

        /// <summary>
        /// Configura manualmente los elementos visuales del HUD rediseñado (JUG-27).
        /// </summary>
        public void SetHudVisualReferences(
            TMP_Text speedValueText,
            TMP_Text speedUnitText,
            TMP_Text gearText,
            Image speedArcFill,
            TMP_Text remainingClockText,
            TMP_Text nextStopHeaderText,
            LedDotMatrixDisplay nextStopLedDisplay,
            Image doorIndicatorLight)
        {
            InvalidateUiCache();
            _speedValueText = speedValueText;
            _speedUnitText = speedUnitText;
            _gearText = gearText;
            _speedArcFill = speedArcFill;
            _remainingClockText = remainingClockText;
            _nextStopHeaderText = nextStopHeaderText;
            _nextStopLedDisplay = nextStopLedDisplay;
            _doorIndicatorLight = doorIndicatorLight;

            RefreshAll();
        }

        /// <summary>
        /// Configura manualmente la referencia al widget analógico del reloj de jornada.
        /// </summary>
        public void SetAnalogClockReference(AnalogShiftClockWidget analogShiftClock)
        {
            InvalidateUiCache();
            _analogShiftClock = analogShiftClock;
            UpdateClock();
        }

        /// <summary>
        /// Configura manualmente los elementos UI de limitador de velocidad, parada solicitada y franja horaria.
        /// </summary>
        public void SetSpeedLimiterAndStopRequestReferences(
            Image speedLimiterBgImage,
            Image speedLimiterAlertRingImage,
            TMP_Text speedLimiterValueText,
            Image nextStopBorderImage,
            TMP_Text stopRequestedPilotText,
            TMP_Text clockScheduleRangeText = null)
        {
            InvalidateUiCache();
            _speedLimiterBgImage = speedLimiterBgImage;
            _speedLimiterAlertRingImage = speedLimiterAlertRingImage;
            _speedLimiterValueText = speedLimiterValueText;
            _nextStopBorderImage = nextStopBorderImage;
            _stopRequestedPilotText = stopRequestedPilotText;
            if (clockScheduleRangeText != null)
            {
                _clockScheduleRangeText = clockScheduleRangeText;
            }

            UpdateSpeedLimiter();
            UpdateStopRequestedIndicator();
            UpdateClockScheduleTag();
        }

        /// <summary>
        /// Configura manualmente los badges de prompt de teclado/gamepad para tests EditMode.
        /// </summary>
        public void SetInputPromptReferences(
            GameObject doorsKeyBadge,
            GameObject hornKeyBadge,
            GameObject speedLimiterKeyBadge,
            GameObject doorsGamepadBadge,
            GameObject hornGamepadBadge,
            GameObject speedLimiterGamepadBadge,
            GameObject repositionGamepadContainer)
        {
            _doorsKeyBadge = doorsKeyBadge;
            _hornKeyBadge = hornKeyBadge;
            _speedLimiterKeyBadge = speedLimiterKeyBadge;
            _doorsGamepadBadge = doorsGamepadBadge;
            _hornGamepadBadge = hornGamepadBadge;
            _speedLimiterGamepadBadge = speedLimiterGamepadBadge;
            _repositionGamepadContainer = repositionGamepadContainer;

            ApplyInputPromptMode(InputDeviceModeTracker.IsGamepadActive, force: true);
        }

        /// <summary>
        /// Actualiza todos los textos del HUD con el estado actual de los controladores.
        /// </summary>
        public void RefreshAll()
        {
            InvalidateUiCache();
            UpdateSpeedometer();
            UpdateClock();
            UpdateClockScheduleTag();
            UpdateOccupancy();
            UpdateDoorsState();
            UpdateNextStop();
            UpdateStopRequestedIndicator();
            UpdateSpeedLimiter();
            UpdateStressFromSession();
            UpdateHornFromSession();
            UpdateShiftInfoPanel();
            ApplyInputPromptMode(InputDeviceModeTracker.IsGamepadActive, force: true);
        }

        private void ResolveReferences()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_busController == null)
            {
                _busController = FindAnyObjectByType<BusController>();
            }

            if (_doorController == null)
            {
                _doorController = FindAnyObjectByType<BusDoorController>();
            }

            if (_speedLimiterValueText == null)
            {
                _speedLimiterValueText = transform.Find("Panel_StatusIndicators/Indicator_SpeedLimiter/Text_SpeedLimiterValue")?.GetComponent<TMP_Text>();
            }

            if (_doorsKeyBadge == null)
            {
                _doorsKeyBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_Doors/Badge_DoorsKey");
            }

            if (_doorsGamepadBadge == null)
            {
                _doorsGamepadBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_Doors/Badge_DoorsGamepad");
            }

            if (_hornKeyBadge == null)
            {
                _hornKeyBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_Horn/Badge_HornKey");
            }

            if (_hornGamepadBadge == null)
            {
                _hornGamepadBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_Horn/Badge_HornGamepad");
            }

            if (_speedLimiterKeyBadge == null)
            {
                _speedLimiterKeyBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_SpeedLimiter/Badge_Key_X");
            }

            if (_speedLimiterGamepadBadge == null)
            {
                _speedLimiterGamepadBadge = ResolveChildGameObject("Panel_StatusIndicators/Indicator_SpeedLimiter/Badge_SpeedLimiterGamepad");
            }

            if (_repositionGamepadContainer == null)
            {
                _repositionGamepadContainer = ResolveChildGameObject("Panel_RepositionNotification/Container_RepositionGamepad");
            }
        }

        private GameObject ResolveChildGameObject(string relativePath)
        {
            Transform child = transform.Find(relativePath);
            return child != null ? child.gameObject : null;
        }

        private void SubscribeInputDeviceMode()
        {
            if (_isInputModeSubscribed)
            {
                return;
            }

            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
            _isInputModeSubscribed = true;
        }

        private void UnsubscribeInputDeviceMode()
        {
            if (!_isInputModeSubscribed)
            {
                return;
            }

            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            _isInputModeSubscribed = false;
        }

        private void HandleInputDeviceModeChanged(InputDeviceMode mode)
        {
            ApplyInputPromptMode(mode == InputDeviceMode.Gamepad);
        }

        /// <summary>
        /// Alterna la visibilidad de los prompts de teclado/ratón frente a los de gamepad.
        /// </summary>
        public void ApplyInputPromptMode(bool isGamepad, bool force = false)
        {
            if (!force && _hasLastInputPromptMode && _lastPromptWasGamepad == isGamepad)
            {
                return;
            }

            SetActiveIfChanged(_doorsKeyBadge, !isGamepad);
            SetActiveIfChanged(_doorsGamepadBadge, isGamepad);
            SetActiveIfChanged(_hornKeyBadge, !isGamepad);
            SetActiveIfChanged(_hornGamepadBadge, isGamepad);
            SetActiveIfChanged(_speedLimiterKeyBadge, !isGamepad);
            SetActiveIfChanged(_speedLimiterGamepadBadge, isGamepad);

            if (_repositionPromptText != null)
            {
                SetActiveIfChanged(_repositionPromptText.gameObject, !isGamepad);
            }

            SetActiveIfChanged(_repositionGamepadContainer, isGamepad);

            if (_repositionGamepadContainer != null && isGamepad)
            {
                RectTransform containerRect = _repositionGamepadContainer.transform as RectTransform;
                if (containerRect != null && _repositionGamepadContainer.activeInHierarchy)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
                }
            }

            if (_hornStatusText != null)
            {
                HornSnapshot snapshot = _sessionController != null && _sessionController.Horn != null
                    ? _sessionController.Horn.Snapshot
                    : new HornSnapshot(true, 0.0, 3.0, 1.0);
                UpdateHornStatusText(snapshot, isGamepad);
            }

            _hasLastInputPromptMode = true;
            _lastPromptWasGamepad = isGamepad;
        }

        private static void SetActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_sessionController != null)
            {
                _sessionController.OnShiftClockUpdated += HandleClockUpdated;
                _sessionController.OnShiftStarted += HandleShiftStarted;
                _sessionController.OnShiftFinished += HandleShiftFinished;
                _sessionController.OnPassengersBoarded += HandlePassengersBoarded;
                _sessionController.OnPassengersAlighted += HandlePassengersAlighted;
                _sessionController.OnStopVisitCompleted += HandleStopVisitCompleted;
                _sessionController.OnStressChanged += HandleStressChanged;
                _sessionController.OnHornStateChanged += HandleHornStateChanged;
                _sessionController.OnBusReturnedToPlayArea += HandleBusReturnedToPlayArea;
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged += HandleDoorsStateChanged;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_sessionController != null)
            {
                _sessionController.OnShiftClockUpdated -= HandleClockUpdated;
                _sessionController.OnShiftStarted -= HandleShiftStarted;
                _sessionController.OnShiftFinished -= HandleShiftFinished;
                _sessionController.OnPassengersBoarded -= HandlePassengersBoarded;
                _sessionController.OnPassengersAlighted -= HandlePassengersAlighted;
                _sessionController.OnStopVisitCompleted -= HandleStopVisitCompleted;
                _sessionController.OnStressChanged -= HandleStressChanged;
                _sessionController.OnHornStateChanged -= HandleHornStateChanged;
                _sessionController.OnBusReturnedToPlayArea -= HandleBusReturnedToPlayArea;
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged -= HandleDoorsStateChanged;
            }

            _isSubscribed = false;
        }

        private void HandleShiftStarted(ShiftClockSnapshot snapshot)
        {
            _boardedThisStop = 0;
            _alightedThisStop = 0;
            _analogShiftClock?.ResetFeedback();
            _isShiftActiveForAudio = true;
            _lastClockWholeHour = Mathf.FloorToInt((float)(snapshot.ElapsedGameMinutes / 60.0));
            _lastAnnouncedNextStopIndex = -1;
            StopClockTickTock();
            StopNextStopAnnouncement();
            PlayClockAlarm();
            FormatClock(snapshot);
            UpdateClockScheduleTag();
            UpdateNextStop();
            UpdateStopRequestedIndicator();
            UpdateSpeedLimiter();
            UpdateOccupancy();
            UpdateStressFromSession();
            UpdateHornFromSession();
            UpdateShiftInfoPanel();
        }

        private void HandleShiftFinished(ReputationEvaluation evaluation)
        {
            _isShiftActiveForAudio = false;
            StopClockTickTock();
            StopNextStopAnnouncement();
            PlayClockAlarm();
        }

        private void HandleStressChanged(StressSnapshot snapshot)
        {
            ApplyStressSnapshot(snapshot);
        }

        private void HandleHornStateChanged(HornSnapshot snapshot)
        {
            ApplyHornSnapshot(snapshot);
        }

        private void HandleClockUpdated(ShiftClockSnapshot snapshot)
        {
            FormatClock(snapshot);

            if (snapshot.State == ShiftClockState.Running)
            {
                int wholeHour = Mathf.FloorToInt((float)(snapshot.ElapsedGameMinutes / 60.0));
                if (_lastClockWholeHour >= 0 && wholeHour > _lastClockWholeHour)
                {
                    PlayClockAlarm();
                }
                _lastClockWholeHour = wholeHour;

                bool inLastHour = _isShiftActiveForAudio &&
                                  snapshot.RemainingGameMinutes > 0.0 &&
                                  snapshot.RemainingGameMinutes <= 60.0;
                bool inLast10Minutes = _isShiftActiveForAudio &&
                                       snapshot.RemainingGameMinutes > 0.0 &&
                                       snapshot.RemainingGameMinutes <= 10.0;
                UpdateClockTickTock(inLastHour, inLast10Minutes);
            }
            else
            {
                UpdateClockTickTock(false);
            }
        }

        private void PlayClockAlarm()
        {
            if (!Application.isPlaying || _clockAlarmClip == null)
            {
                return;
            }

            if (_lastAlarmTime >= 0f && Time.unscaledTime >= _lastAlarmTime && Time.unscaledTime - _lastAlarmTime < 0.25f)
            {
                return;
            }

            if (_clockAlarmSource == null)
            {
                _clockAlarmSource = gameObject.AddComponent<AudioSource>();
                _clockAlarmSource.playOnAwake = false;
                _clockAlarmSource.loop = false;
                _clockAlarmSource.spatialBlend = 0f;
            }

            _lastAlarmTime = Time.unscaledTime;
            _clockAlarmSource.PlayOneShot(_clockAlarmClip, _clockAlarmVolume * CareerManager.ActiveSfxVolume);
        }

        private void UpdateClockTickTock(bool shouldPlay, bool inLast10Minutes = false)
        {
            if (!Application.isPlaying || _clockTickTockClip == null)
            {
                return;
            }

            if (!shouldPlay)
            {
                StopClockTickTock();
                return;
            }

            if (_clockTickTockSource == null)
            {
                _clockTickTockSource = gameObject.AddComponent<AudioSource>();
                _clockTickTockSource.clip = _clockTickTockClip;
                _clockTickTockSource.playOnAwake = false;
                _clockTickTockSource.loop = true;
                _clockTickTockSource.spatialBlend = 0f;
            }

            _clockTickTockSource.volume = Time.timeScale > 0.001f
                ? _clockTickTockVolume * CareerManager.ActiveSfxVolume
                : 0f;
            float targetPitch = inLast10Minutes ? _last10MinTickTockPitch : 1f;
            _clockTickTockSource.pitch = Mathf.MoveTowards(_clockTickTockSource.pitch, targetPitch, Time.deltaTime * 0.5f);
            if (!_clockTickTockSource.isPlaying)
            {
                _clockTickTockSource.Play();
            }
        }

        private void StopClockTickTock()
        {
            if (_clockTickTockSource != null)
            {
                if (_clockTickTockSource.isPlaying)
                {
                    _clockTickTockSource.Stop();
                }

                _clockTickTockSource.pitch = 1f;
            }
        }

        private void PlayNextStopAnnouncement(int stopIndex, float delaySeconds)
        {
            if (!Application.isPlaying || _nextStopAnnouncementClips == null ||
                stopIndex < 0 || stopIndex >= _nextStopAnnouncementClips.Length)
            {
                return;
            }

            AudioClip clip = _nextStopAnnouncementClips[stopIndex];
            if (clip == null)
            {
                return;
            }

            if (_paAudioSource == null)
            {
                _paAudioSource = gameObject.AddComponent<AudioSource>();
                _paAudioSource.playOnAwake = false;
                _paAudioSource.loop = false;
                _paAudioSource.spatialBlend = 0f;
            }

            _paAudioSource.Stop();
            _paAudioSource.clip = clip;
            _paAudioSource.volume = _nextStopAnnouncementVolume * CareerManager.ActiveSfxVolume;
            if (delaySeconds > 0f)
            {
                _paAudioSource.PlayDelayed(delaySeconds);
            }
            else
            {
                _paAudioSource.Play();
            }
        }

        private void StopNextStopAnnouncement()
        {
            if (_paAudioSource != null && _paAudioSource.isPlaying)
            {
                _paAudioSource.Stop();
            }
        }

        private void HandlePassengersBoarded(int stopIndex, BoardingResult result)
        {
            _boardedThisStop += result.BoardedCount;
            UpdateOccupancy();
        }

        private void HandlePassengersAlighted(int stopIndex, AlightingResult result)
        {
            _alightedThisStop += result.AlightedCount;
            UpdateOccupancy();
        }

        private void HandleDoorsStateChanged(bool areDoorsOpen)
        {
            UpdateDoorsState();
            UpdateOccupancy();
        }

        private void HandleStopVisitCompleted(StopVisitResult result)
        {
            _lastCompletedStopIndex = result.StopIndex;
            _boardedThisStop = 0;
            _alightedThisStop = 0;
            UpdateNextStop();
            UpdateOccupancy();
        }

        private void UpdateSpeedometer()
        {
            int speed = _busController != null ? Mathf.RoundToInt(_busController.CurrentSpeedKmh) : 0;
            int gearIndex = _busController != null ? _busController.CurrentGear : 0;

            float maxSpeed = _busController != null && _busController.EffectiveMaxSpeedKmh > 0f
                ? _busController.EffectiveMaxSpeedKmh
                : 60f;
            float t = Mathf.Clamp01(speed / maxSpeed);
            float targetArcFill = Mathf.Lerp(SpeedArcStartFill, SpeedArcEndFill, t);

            bool speedOrGearChanged = !_hasLastSpeed || speed != _lastSpeedKmh || gearIndex != _lastGearIndex;
            bool arcChanged = !_hasLastSpeed || Mathf.Abs(targetArcFill - _lastSpeedArcFill) > 0.001f;

            if (!speedOrGearChanged && !arcChanged)
            {
                return;
            }

            if (speedOrGearChanged)
            {
                string compactGear = GetGearString(gearIndex);
                string speedStr = GetSpeedString(speed);

                if (_speedValueText != null)
                {
                    _speedValueText.text = speedStr;
                }

                if (_speedUnitText != null && !_hasLastSpeed)
                {
                    _speedUnitText.text = "KM/H";
                }

                if (_gearText != null)
                {
                    _gearText.text = compactGear;
                }

                if (_speedometerText != null && _speedometerText != _speedValueText)
                {
                    _speedometerText.text = $"{speedStr} km/h  [{compactGear}]";
                }

                _lastSpeedKmh = speed;
                _lastGearIndex = gearIndex;
            }

            if (arcChanged && _speedArcFill != null)
            {
                _speedArcFill.fillAmount = targetArcFill;
            }

            _lastSpeedArcFill = targetArcFill;
            _hasLastSpeed = true;
        }

        private float _lastClockUpdateTime = float.NegativeInfinity;
        private float _lastShiftInfoUpdateTime = float.NegativeInfinity;

        private void UpdateClock()
        {
            float now = Time.unscaledTime;
            if ((now - _lastClockUpdateTime) < 0.25f)
            {
                return;
            }

            _lastClockUpdateTime = now;

            if (_sessionController != null && _sessionController.Clock != null)
            {
                FormatClock(_sessionController.Clock.Snapshot);
                return;
            }

            if (_analogShiftClock != null)
            {
                ShiftSchedule fallbackSchedule = ShiftSchedule.FromTuning(ShiftTuning.Default);
                _analogShiftClock.ApplySnapshot(AnalogClockCalculator.EvaluateFallback(fallbackSchedule));
            }

            if (_hasLastClock && !_lastClockHasData)
            {
                return;
            }

            if (_remainingClockText != null)
            {
                if (_clockText != null)
                {
                    _clockText.text = "--:--";
                }

                _remainingClockText.text = "Restan -- min";
            }
            else if (_clockText != null)
            {
                _clockText.text = "--:-- | Restante: --";
            }

            _hasLastClock = true;
            _lastClockHasData = false;
            _lastFormattedGameMinute = int.MinValue;
            _lastRemainingMinutes = int.MinValue;
        }

        private void FormatClock(ShiftClockSnapshot snapshot)
        {
            if (_analogShiftClock != null)
            {
                ShiftSchedule schedule = _sessionController != null && _sessionController.Clock != null
                    ? _sessionController.Clock.Schedule
                    : ShiftSchedule.FromTuning(ShiftTuning.Default);
                _analogShiftClock.ApplySnapshot(
                    AnalogClockCalculator.Evaluate(schedule, snapshot),
                    schedule,
                    snapshot.State == ShiftClockState.Running);
            }

            int gameMinute = snapshot.CurrentGameTime.TotalMinutes;
            int remaining = Mathf.Max(0, Mathf.RoundToInt((float)snapshot.RemainingGameMinutes));

            if (_hasLastClock &&
                _lastClockHasData &&
                _lastFormattedGameMinute == gameMinute &&
                _lastRemainingMinutes == remaining)
            {
                return;
            }

            int hours = remaining / 60;
            int minutes = remaining % 60;

            if (_remainingClockText != null)
            {
                if (_clockText != null)
                {
                    _clockText.text = snapshot.CurrentGameTime.ToString();
                }

                _remainingClockText.text = remaining >= 60
                    ? $"Restan {hours} h {minutes:00} min"
                    : $"Restan {remaining} min";
            }
            else if (_clockText != null)
            {
                _clockText.text = $"{snapshot.CurrentGameTime} | Restante: {hours}h {minutes:D2}m";
            }

            _hasLastClock = true;
            _lastClockHasData = true;
            _lastFormattedGameMinute = gameMinute;
            _lastRemainingMinutes = remaining;
        }

        private void UpdateOccupancy()
        {
            if (_occupancyText == null && _passengersCircleText == null && _passengersCircleBackground == null)
            {
                return;
            }

            int count = 0;
            int capacity = 40;

            if (_sessionController != null)
            {
                if (_sessionController.Passengers != null)
                {
                    count = _sessionController.Passengers.OnBoardCount;
                }

                if (_sessionController.GameplayTuning?.Passengers != null)
                {
                    capacity = _sessionController.GameplayTuning.Passengers.BusCapacity;
                }
            }

            CampusUiThemeAsset resolvedTheme = Theme;
            float ratio = capacity > 0 ? Mathf.Clamp01((float)count / capacity) : 0f;
            int occupancyZone = ratio >= 0.8f ? 2 : (ratio >= 0.5f ? 1 : 0);

            bool passengersFull = capacity > 0 && count >= capacity;
            ApplyAlertBlink(_passengersAlertRing, passengersFull, resolvedTheme);

            bool inStopWithDoorsOpen = _doorController != null &&
                                      _doorController.AreDoorsOpen &&
                                      _sessionController != null &&
                                      _sessionController.CurrentStopIndex >= 0;

            bool needsUpdate = !_hasLastOccupancy ||
                               count != _lastPassengerCount ||
                               capacity != _lastPassengerCapacity ||
                               occupancyZone != _lastOccupancyZone ||
                               inStopWithDoorsOpen != _lastInStopOpen ||
                               (inStopWithDoorsOpen && (_boardedThisStop != _lastBoarded || _alightedThisStop != _lastAlighted));

            if (!needsUpdate)
            {
                return;
            }

            if (_passengersCircleBackground != null && (!_hasLastOccupancy || occupancyZone != _lastOccupancyZone))
            {
                if (occupancyZone == 2)
                {
                    _passengersCircleBackground.color = resolvedTheme.AlertRed;
                }
                else if (occupancyZone == 1)
                {
                    _passengersCircleBackground.color = resolvedTheme.SignalAmber;
                }
                else
                {
                    _passengersCircleBackground.color = resolvedTheme.BusGreenSoft;
                }
            }

            if (_passengersCircleText != null &&
                (!_hasLastOccupancy || count != _lastPassengerCount || capacity != _lastPassengerCapacity))
            {
                _passengersCircleText.text = $"{count}/{capacity}";
            }

            if (_occupancyText != null)
            {
                if (inStopWithDoorsOpen)
                {
                    _occupancyText.text = $"Pasajeros: {count} / {capacity} (+{_boardedThisStop} / -{_alightedThisStop})";
                }
                else
                {
                    _occupancyText.text = $"Pasajeros: {count} / {capacity}";
                }
            }

            _hasLastOccupancy = true;
            _lastPassengerCount = count;
            _lastPassengerCapacity = capacity;
            _lastOccupancyZone = occupancyZone;
            _lastInStopOpen = inStopWithDoorsOpen;
            _lastBoarded = _boardedThisStop;
            _lastAlighted = _alightedThisStop;
        }

        private void UpdateDoorsState()
        {
            bool open = _doorController != null &&
                        (_doorController.AreDoorsOpen || _doorController.DoorOpenRatio > 0.05f);
            CampusUiThemeAsset resolvedTheme = Theme;

            if (open)
            {
                _doorsOpenDurationSeconds += Time.deltaTime;
            }
            else
            {
                _doorsOpenDurationSeconds = 0f;
            }

            bool movingWithOpenDoors = _busController != null && _busController.CurrentSpeedKmh > 1.0f;
            bool doorsAlert = open && (_doorsOpenDurationSeconds >= 10.0f || movingWithOpenDoors);
            if (doorsAlert || _lastDoorsAlertActive || !_hasLastDoors)
            {
                ApplyAlertBlink(_doorsAlertRing, doorsAlert, resolvedTheme);
            }
            _lastDoorsAlertActive = doorsAlert;

            if (_hasLastDoors && open == _lastDoorsOpen)
            {
                return;
            }

            if (_doorsCircleBackground != null)
            {
                _doorsCircleBackground.color = open ? resolvedTheme.AlertRed : resolvedTheme.BusGreenSoft;
            }

            if (_doorsStateIcon != null)
            {
                Sprite targetSprite = open ? _doorsOpenSprite : _doorsClosedSprite;
                if (targetSprite != null)
                {
                    _doorsStateIcon.sprite = targetSprite;
                }

                _doorsStateIcon.color = resolvedTheme.TextOnDark;
            }

            if (_doorsStateText != null)
            {
                _doorsStateText.text = open ? "Puertas: ABIERTAS" : "Puertas: CERRADAS";
            }

            if (_doorIndicatorLight != null)
            {
                _doorIndicatorLight.color = open ? resolvedTheme.SignalAmber : resolvedTheme.BusGreenSoft;
            }

            _hasLastDoors = true;
            _lastDoorsOpen = open;
        }

        private void UpdateNextStop()
        {
            if (_nextStopText == null && _nextStopHeaderText == null && _nextStopLedDisplay == null)
            {
                return;
            }

            if (_sessionController == null || _sessionController.Route == null)
            {
                if (_hasLastNextStop && !_lastNextStopHasRoute)
                {
                    return;
                }

                if (_nextStopText != null)
                {
                    _nextStopText.text = "Línea: Sin datos";
                }

                if (_nextStopHeaderText != null)
                {
                    _nextStopHeaderText.text = "PRÓXIMA PARADA";
                }

                if (_nextStopLedDisplay != null)
                {
                    _nextStopLedDisplay.SetDisplayText("SIN DATOS");
                }

                _hasLastNextStop = true;
                _lastNextStopHasRoute = false;
                _lastCurrentStopIndex = int.MinValue;
                _lastNextStopCompletedIndex = int.MinValue;
                return;
            }

            RouteDefinition route = _sessionController.Route;
            int currentStop = _sessionController.CurrentStopIndex;
            bool isReturnClosure = _sessionController.IsNextStopReturnClosure;

            if (_hasLastNextStop &&
                _lastNextStopHasRoute &&
                _lastCurrentStopIndex == currentStop &&
                _lastNextStopCompletedIndex == _lastCompletedStopIndex &&
                _lastIsNextStopReturnClosure == isReturnClosure)
            {
                return;
            }

            if (currentStop >= 0 && currentStop < route.StopCount)
            {
                StopDefinition stop = route.GetStop(currentStop);
                if (_nextStopText != null)
                {
                    _nextStopText.text = $"En parada: {stop.Id} {stop.DisplayName}";
                }

                if (_nextStopHeaderText != null)
                {
                    _nextStopHeaderText.text = "EN PARADA";
                }

                if (_nextStopLedDisplay != null)
                {
                    _nextStopLedDisplay.SetDisplayText($"{stop.Id} {stop.DisplayName}");
                }
            }
            else
            {
                int nextIndex = _lastCompletedStopIndex + 1;
                if (nextIndex < route.StopCount)
                {
                    StopDefinition nextStop = route.GetStop(nextIndex);
                    if (_nextStopText != null)
                    {
                        _nextStopText.text = $"Próxima parada: {nextStop.Id} {nextStop.DisplayName}";
                    }

                    if (_nextStopHeaderText != null)
                    {
                        _nextStopHeaderText.text = "PRÓXIMA PARADA";
                    }

                    if (_nextStopLedDisplay != null)
                    {
                        _nextStopLedDisplay.SetDisplayText($"{nextStop.Id} {nextStop.DisplayName}");
                    }

                    if (_isShiftActiveForAudio && nextIndex >= 0 && nextIndex != _lastAnnouncedNextStopIndex)
                    {
                        _lastAnnouncedNextStopIndex = nextIndex;
                        PlayNextStopAnnouncement(nextIndex, nextIndex == 0 ? 1.25f : 0.15f);
                    }
                }
                else if (isReturnClosure)
                {
                    if (_nextStopText != null)
                    {
                        _nextStopText.text = "LC-01 · Plaza de América (Fin)";
                    }

                    if (_nextStopHeaderText != null)
                    {
                        _nextStopHeaderText.text = "PRÓXIMA PARADA";
                    }

                    if (_nextStopLedDisplay != null)
                    {
                        _nextStopLedDisplay.SetDisplayText("LC-01 · Plaza de América (Fin)");
                    }

                    if (_isShiftActiveForAudio && _lastAnnouncedNextStopIndex != 0)
                    {
                        _lastAnnouncedNextStopIndex = 0;
                        PlayNextStopAnnouncement(0, 0.15f);
                    }
                }
                else
                {
                    if (_nextStopText != null)
                    {
                        _nextStopText.text = "Fin de trayecto";
                    }

                    if (_nextStopHeaderText != null)
                    {
                        _nextStopHeaderText.text = "FIN DE TRAYECTO";
                    }

                    if (_nextStopLedDisplay != null)
                    {
                        _nextStopLedDisplay.SetDisplayText("FIN DE TRAYECTO");
                    }
                }
            }

            _hasLastNextStop = true;
            _lastNextStopHasRoute = true;
            _lastCurrentStopIndex = currentStop;
            _lastNextStopCompletedIndex = _lastCompletedStopIndex;
            _lastIsNextStopReturnClosure = isReturnClosure;
        }

        private void UpdateSpeedLimiter()
        {
            if (_speedLimiterBgImage == null && _speedLimiterAlertRingImage == null && _speedLimiterValueText == null)
            {
                return;
            }

            bool limiterEnabled = _sessionController == null || _sessionController.IsSpeedLimiterEnabled;
            int limitKmh = _sessionController != null
                ? Mathf.RoundToInt(_sessionController.CurrentRoadSpeedLimitKmh)
                : 55;
            bool isSpeeding = _sessionController != null && _sessionController.IsCurrentlySpeeding;

            CampusUiThemeAsset resolvedTheme = Theme;
            if (isSpeeding || _lastIsSpeeding || !_hasLastSpeedLimiter)
            {
                ApplyAlertBlink(_speedLimiterAlertRingImage, isSpeeding, resolvedTheme);
            }

            bool enabledChanged = !_hasLastSpeedLimiter || limiterEnabled != _lastSpeedLimiterEnabled;
            bool limitChanged = !_hasLastSpeedLimiter || limitKmh != _lastSpeedLimitKmh;
            bool speedingChanged = !_hasLastSpeedLimiter || isSpeeding != _lastIsSpeeding;

            if (!enabledChanged && !limitChanged && !speedingChanged)
            {
                return;
            }

            if (enabledChanged && _speedLimiterBgImage != null)
            {
                _speedLimiterBgImage.color = limiterEnabled ? resolvedTheme.BusGreenSoft : resolvedTheme.AlertRed;
            }

            if (limitChanged && _speedLimiterValueText != null)
            {
                _speedLimiterValueText.text = GetSpeedString(limitKmh);
            }

            _hasLastSpeedLimiter = true;
            _lastSpeedLimiterEnabled = limiterEnabled;
            _lastSpeedLimitKmh = limitKmh;
            _lastIsSpeeding = isSpeeding;
        }

        private void UpdateStopRequestedIndicator()
        {
            if (_nextStopBorderImage == null && _stopRequestedPilotText == null)
            {
                return;
            }

            bool stopRequested = _sessionController != null && _sessionController.IsStopRequestedActive;
            if (_hasLastStopRequested && stopRequested == _lastStopRequested)
            {
                return;
            }

            CampusUiThemeAsset resolvedTheme = Theme;
            if (_nextStopBorderImage != null)
            {
                _nextStopBorderImage.color = stopRequested
                    ? resolvedTheme.AlertRed
                    : resolvedTheme.BorderGranite;
            }

            if (_stopRequestedPilotText != null)
            {
                _stopRequestedPilotText.text = "PARADA SOLICITADA";
                _stopRequestedPilotText.color = stopRequested
                    ? StopRequestedPilotOnColor
                    : StopRequestedPilotOffColor;
            }

            _hasLastStopRequested = true;
            _lastStopRequested = stopRequested;
        }

        private void UpdateClockScheduleTag()
        {
            if (_clockScheduleRangeText == null)
            {
                return;
            }

            ShiftSchedule schedule = _sessionController != null
                ? _sessionController.ActiveSchedule
                : ShiftSchedule.FromTuning(ShiftTuning.Default);

            int startMinutes = schedule.Start.TotalMinutes;
            int endMinutes = schedule.End.TotalMinutes;

            if (_hasLastClockScheduleTag &&
                _lastScheduleStartMinutes == startMinutes &&
                _lastScheduleEndMinutes == endMinutes)
            {
                return;
            }

            _clockScheduleRangeText.text = schedule.FormatRange24h();
            _hasLastClockScheduleTag = true;
            _lastScheduleStartMinutes = startMinutes;
            _lastScheduleEndMinutes = endMinutes;
        }

        private void UpdateStressFromSession()
        {
            StressSnapshot snapshot = _sessionController != null && _sessionController.Stress != null
                ? _sessionController.Stress.Snapshot
                : new StressSnapshot(0.0, 0.0, StressThresholdZone.Green, 0.0);

            ApplyStressSnapshot(snapshot);
        }

        private void ApplyStressSnapshot(StressSnapshot snapshot)
        {
            CampusUiThemeAsset resolvedTheme = Theme;
            float normalized = Mathf.Clamp01((float)snapshot.Normalized);
            _isStressMaxed = normalized >= 0.999f;
            int percentInt = Mathf.RoundToInt((float)(snapshot.Normalized * 100.0));

            bool normalizedChanged = !_hasLastStress || Mathf.Abs(normalized - _lastStressNormalized) > 0.002f;
            bool zoneChanged = !_hasLastStress || snapshot.Zone != _lastStressZone;
            bool percentChanged = !_hasLastStress || percentInt != _lastStressPercentInt;
            bool maxedChanged = !_hasLastStress || _isStressMaxed != _lastStressMaxed;

            if (!normalizedChanged && !zoneChanged && !percentChanged && !maxedChanged)
            {
                if (_isStressMaxed && _stressRingFill != null)
                {
                    _stressRingFill.color = GetBlinkingAlertColor(resolvedTheme);
                }

                return;
            }

            if (_stressRingFill != null)
            {
                if (normalizedChanged)
                {
                    _stressRingFill.fillAmount = normalized;
                }

                if (_isStressMaxed)
                {
                    _stressRingFill.color = GetBlinkingAlertColor(resolvedTheme);
                }
                else if (maxedChanged || !_hasLastStress)
                {
                    _stressRingFill.color = resolvedTheme.TextOnDark;
                }
            }

            if (zoneChanged)
            {
                Color zoneColor = resolvedTheme.GetStressZoneColor(snapshot.Zone);
                Color circleColor;
                Sprite faceSprite;
                Color faceTint;
                switch (snapshot.Zone)
                {
                    case StressThresholdZone.Yellow:
                        circleColor = resolvedTheme.SignalAmber;
                        faceSprite = _faceNeutralSprite;
                        faceTint = resolvedTheme.TextOnDark;
                        break;
                    case StressThresholdZone.Red:
                        circleColor = resolvedTheme.AlertRed;
                        faceSprite = _faceStressedSprite;
                        faceTint = resolvedTheme.TextOnDark;
                        break;
                    default:
                        circleColor = resolvedTheme.BusGreenSoft;
                        faceSprite = _faceHappySprite;
                        faceTint = resolvedTheme.TextOnDark;
                        break;
                }

                if (_stressCircleBackground != null)
                {
                    _stressCircleBackground.color = circleColor;
                }

                if (_stressFaceIcon != null)
                {
                    if (faceSprite != null)
                    {
                        _stressFaceIcon.sprite = faceSprite;
                    }

                    _stressFaceIcon.color = faceTint;
                }

                if (_stressBarFill != null)
                {
                    _stressBarFill.color = zoneColor;
                }
            }

            if (normalizedChanged && _stressBarFill != null)
            {
                _stressBarFill.fillAmount = normalized;
            }

            if (percentChanged && _stressText != null)
            {
                double percent = snapshot.Normalized * 100.0;
                _stressText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Estrés: {0:F0} %",
                    percent);
            }

            _hasLastStress = true;
            _lastStressNormalized = normalized;
            _lastStressZone = snapshot.Zone;
            _lastStressPercentInt = percentInt;
            _lastStressMaxed = _isStressMaxed;
        }

        private void UpdateHornFromSession()
        {
            HornSnapshot snapshot = _sessionController != null && _sessionController.Horn != null
                ? _sessionController.Horn.Snapshot
                : new HornSnapshot(true, 0.0, 3.0, 1.0);

            ApplyHornSnapshot(snapshot);
        }

        private void ApplyHornSnapshot(HornSnapshot snapshot)
        {
            int remainingTenths = snapshot.IsReady
                ? 0
                : Mathf.RoundToInt((float)snapshot.RemainingCooldownSeconds * 10f);
            float cooldownFill = Mathf.Clamp01((float)snapshot.CooldownProgress);
            int colorTier = snapshot.IsReady ? 0 : (snapshot.CooldownProgress >= 0.70 ? 1 : 2);

            bool readyChanged = !_hasLastHorn || snapshot.IsReady != _lastHornReady;
            bool tenthsChanged = !_hasLastHorn || remainingTenths != _lastHornRemainingTenths;
            bool fillChanged = !_hasLastHorn || Mathf.Abs(cooldownFill - _lastHornCooldownFill) > 0.002f;
            bool tierChanged = !_hasLastHorn || colorTier != _lastHornColorTier;

            if (!readyChanged && !tenthsChanged && !fillChanged && !tierChanged)
            {
                return;
            }

            CampusUiThemeAsset resolvedTheme = Theme;

            if (tierChanged && _hornCircleBackground != null)
            {
                if (colorTier == 0)
                {
                    _hornCircleBackground.color = resolvedTheme.BusGreenSoft;
                }
                else if (colorTier == 1)
                {
                    _hornCircleBackground.color = resolvedTheme.SignalAmber;
                }
                else
                {
                    _hornCircleBackground.color = resolvedTheme.AlertRed;
                }
            }

            if ((readyChanged || fillChanged) && _hornContourFill != null)
            {
                _hornContourFill.fillAmount = snapshot.IsReady
                    ? 0f
                    : Mathf.Clamp01(1f - cooldownFill);
                if (!_hasLastHorn)
                {
                    _hornContourFill.color = resolvedTheme.TextOnDark;
                }
            }

            if ((readyChanged || tenthsChanged) && _hornStatusText != null)
            {
                bool isGamepad = _hasLastInputPromptMode ? _lastPromptWasGamepad : InputDeviceModeTracker.IsGamepadActive;
                UpdateHornStatusText(snapshot, isGamepad);
            }

            if (fillChanged && _hornCooldownFill != null)
            {
                _hornCooldownFill.fillAmount = cooldownFill;
            }

            _hasLastHorn = true;
            _lastHornReady = snapshot.IsReady;
            _lastHornRemainingTenths = remainingTenths;
            _lastHornCooldownFill = cooldownFill;
            _lastHornColorTier = colorTier;
        }

        private void HandleBusReturnedToPlayArea()
        {
            _outOfBoundsNoticeRemaining = OutOfBoundsNoticeDurationSeconds;
        }

        private void ShowCustomRepositionBanner(string message, Color textColor, float alpha)
        {
            if (!_repositionPromptGroup.gameObject.activeSelf)
            {
                _repositionPromptGroup.gameObject.SetActive(true);
            }

            if (_repositionGamepadContainer != null && _repositionGamepadContainer.activeSelf)
            {
                _repositionGamepadContainer.SetActive(false);
            }

            if (_repositionPromptText != null)
            {
                if (!_repositionPromptText.gameObject.activeSelf)
                {
                    _repositionPromptText.gameObject.SetActive(true);
                }

                if (!string.Equals(_repositionPromptText.text, message, StringComparison.Ordinal))
                {
                    _repositionPromptText.text = message;
                }

                if (_repositionPromptText.color != textColor)
                {
                    _repositionPromptText.color = textColor;
                }

                if (_repositionPromptText.fontSharedMaterial != null)
                {
                    _repositionPromptText.outlineWidth = 0.25f;
                    _repositionPromptText.outlineColor = new Color32(18, 17, 15, 255);
                }
            }

            _repositionPromptGroup.alpha = alpha;
        }

        private void UpdateRepositionPrompt()
        {
            if (_repositionPromptGroup == null)
            {
                return;
            }

            if (_repositionPromptText != null && !_hasDefaultRepositionPromptStyle)
            {
                _defaultRepositionPromptText = _repositionPromptText.text;
                _defaultRepositionPromptColor = _repositionPromptText.color;
                _hasDefaultRepositionPromptStyle = true;
            }

            if (_outOfBoundsNoticeRemaining > 0f)
            {
                _outOfBoundsNoticeRemaining = Mathf.Max(0f, _outOfBoundsNoticeRemaining - Time.deltaTime);
                float elapsed = OutOfBoundsNoticeDurationSeconds - _outOfBoundsNoticeRemaining;
                float alpha;
                if (elapsed < OutOfBoundsFadeInSeconds)
                {
                    alpha = Mathf.Clamp01(elapsed / OutOfBoundsFadeInSeconds);
                }
                else if (_outOfBoundsNoticeRemaining < OutOfBoundsFadeOutSeconds)
                {
                    alpha = Mathf.Clamp01(_outOfBoundsNoticeRemaining / OutOfBoundsFadeOutSeconds);
                }
                else
                {
                    alpha = 1f;
                }

                ShowCustomRepositionBanner(OutOfBoundsNoticeText, _defaultRepositionPromptColor, alpha);
                return;
            }

            bool isApproachingBoundary = _sessionController != null &&
                                         _sessionController.IsShiftActive &&
                                         _sessionController.IsApproachingPlayAreaBoundary;
            if (isApproachingBoundary)
            {
                float t = (Mathf.Sin(Time.time * _promptPulseSpeed) + 1f) * 0.5f;
                ShowCustomRepositionBanner(ApproachingBoundaryText, Theme.SignalAmber, Mathf.Lerp(0.35f, 0.95f, t));
                return;
            }

            if (_repositionPromptText != null && _hasDefaultRepositionPromptStyle)
            {
                bool changed = !string.Equals(_repositionPromptText.text, _defaultRepositionPromptText, StringComparison.Ordinal) ||
                               _repositionPromptText.color != _defaultRepositionPromptColor;
                if (changed)
                {
                    _repositionPromptText.text = _defaultRepositionPromptText;
                    _repositionPromptText.color = _defaultRepositionPromptColor;
                    ApplyInputPromptMode(InputDeviceModeTracker.IsGamepadActive, force: true);
                }
            }

            bool isStuck = _sessionController != null &&
                           _sessionController.BusController != null &&
                           _sessionController.BusController.IsStuck;

            if (isStuck)
            {
                if (!_repositionPromptGroup.gameObject.activeSelf)
                {
                    _repositionPromptGroup.gameObject.SetActive(true);
                    if (_repositionPromptText != null && _repositionPromptText.fontSharedMaterial != null)
                    {
                        _repositionPromptText.outlineWidth = 0.25f;
                        _repositionPromptText.outlineColor = new Color32(18, 17, 15, 255);
                    }

                    if (InputDeviceModeTracker.IsGamepadActive && _repositionGamepadContainer != null)
                    {
                        RectTransform containerRect = _repositionGamepadContainer.transform as RectTransform;
                        if (containerRect != null && _repositionGamepadContainer.activeInHierarchy)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
                        }
                    }
                }

                float t = (Mathf.Sin(Time.time * _promptPulseSpeed) + 1f) * 0.5f;
                _repositionPromptGroup.alpha = Mathf.Lerp(0.20f, 0.95f, t);
            }
            else if (_repositionPromptGroup.gameObject.activeSelf)
            {
                _repositionPromptGroup.alpha = 0f;
                _repositionPromptGroup.gameObject.SetActive(false);
            }
        }

        private void UpdateHornStatusText(HornSnapshot snapshot, bool isGamepad)
        {
            if (_hornStatusText == null)
            {
                return;
            }

            if (snapshot.IsReady)
            {
                _hornStatusText.text = isGamepad ? "Claxon [△]: LISTO" : "Claxon [H]: LISTO";
            }
            else
            {
                _hornStatusText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    isGamepad ? "Claxon [△]: {0:F1}s" : "Claxon [H]: {0:F1}s",
                    snapshot.RemainingCooldownSeconds);
            }
        }

        private void UpdateShiftInfoPanel()
        {
            float now = Time.unscaledTime;
            if ((now - _lastShiftInfoUpdateTime) < 0.25f)
            {
                return;
            }

            _lastShiftInfoUpdateTime = now;

            if (_shiftInfoPanel == null &&
                _infoPassengersValueText == null &&
                _infoRemainingStopsValueText == null &&
                _infoReputationIndexValueText == null &&
                _infoReputationTrendIcon == null)
            {
                return;
            }

            int passengers = _sessionController != null ? _sessionController.TotalPassengersTransported : 0;
            int objective = _sessionController != null ? _sessionController.PassengerObjective : 0;
            int remaining = _sessionController != null ? _sessionController.RemainingStopsCount : 0;
            int totalStops = _sessionController != null ? _sessionController.TotalRouteStopsCount : 0;
            double liveDelta = _sessionController != null ? _sessionController.LiveReputationDelta : 0.0;
            int repTenths = Mathf.RoundToInt((float)(liveDelta * 10.0));

            if (_hasLastShiftInfo &&
                _lastInfoPassengers == passengers &&
                _lastInfoPassengerObjective == objective &&
                _lastInfoRemainingStops == remaining &&
                _lastInfoTotalStops == totalStops &&
                _lastInfoReputationTenths == repTenths)
            {
                return;
            }

            _hasLastShiftInfo = true;
            _lastInfoPassengers = passengers;
            _lastInfoPassengerObjective = objective;
            _lastInfoRemainingStops = remaining;
            _lastInfoTotalStops = totalStops;
            _lastInfoReputationTenths = repTenths;

            if (_infoPassengersValueText != null)
            {
                _infoPassengersValueText.text = $"Pasajeros: {passengers} / {objective}";
            }

            if (_infoRemainingStopsValueText != null)
            {
                _infoRemainingStopsValueText.text = $"Paradas restantes: {remaining}";
            }

            if (_infoReputationIndexValueText != null)
            {
                int absTenths = Mathf.Abs(repTenths);
                int whole = absTenths / 10;
                int frac = absTenths % 10;
                _infoReputationIndexValueText.text = $"Índice de reputación: {whole}.{frac}";
            }

            if (_infoReputationTrendIcon != null)
            {
                _infoReputationTrendIcon.enabled = true;
                if (repTenths > 0)
                {
                    _infoReputationTrendIcon.rectTransform.localRotation = Quaternion.identity;
                    _infoReputationTrendIcon.color = _theme != null ? _theme.BusGreen : new Color(0.18f, 0.80f, 0.44f, 1f);
                }
                else if (repTenths < 0)
                {
                    _infoReputationTrendIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                    _infoReputationTrendIcon.color = _theme != null ? _theme.AlertRed : new Color(0.91f, 0.30f, 0.24f, 1f);
                }
                else
                {
                    _infoReputationTrendIcon.rectTransform.localRotation = Quaternion.identity;
                    _infoReputationTrendIcon.color = Color.white;
                }
            }
        }

        private static string[] CreateSpeedStrings(int maxSpeed)
        {
            string[] values = new string[maxSpeed + 1];
            for (int i = 0; i <= maxSpeed; i++)
            {
                values[i] = i.ToString(CultureInfo.InvariantCulture);
            }

            return values;
        }

        private static string GetSpeedString(int speed)
        {
            return speed >= 0 && speed < SpeedStrings.Length
                ? SpeedStrings[speed]
                : speed.ToString(CultureInfo.InvariantCulture);
        }

        private static string GetGearString(int gearIndex)
        {
            if (gearIndex < 0)
            {
                return GearStrings[0];
            }

            if (gearIndex == 0)
            {
                return GearStrings[1];
            }

            return gearIndex <= 9
                ? GearStrings[gearIndex + 1]
                : gearIndex.ToString(CultureInfo.InvariantCulture);
        }

        private void ApplyAlertBlink(Image alertRing, bool isActive, CampusUiThemeAsset resolvedTheme)
        {
            if (alertRing == null)
            {
                return;
            }

            if (isActive)
            {
                if (!alertRing.enabled)
                {
                    alertRing.enabled = true;
                }

                alertRing.color = GetBlinkingAlertColor(resolvedTheme);
            }
            else if (alertRing.enabled)
            {
                alertRing.enabled = false;
            }
        }

        private Color GetBlinkingAlertColor(CampusUiThemeAsset resolvedTheme)
        {
            float pulse = (Mathf.Sin(Time.time * _alertBlinkSpeed) + 1f) * 0.5f;
            Color c = resolvedTheme.SignalAmber;
            c.a = Mathf.Lerp(0.18f, 1.0f, pulse);
            return c;
        }
    }
}
