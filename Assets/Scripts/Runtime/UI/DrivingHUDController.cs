using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del HUD de conducción principal (INT-10).
    /// Muestra en tiempo real velocímetro, timer/reloj de jornada, pasajeros a bordo,
    /// aforo máximo, próxima parada en ruta y estado de las puertas.
    /// </summary>
    [DisallowMultipleComponent]
    public class DrivingHUDController : MonoBehaviour
    {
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

        private int _lastCompletedStopIndex = -1;
        private int _boardedThisStop;
        private int _alightedThisStop;
        private bool _isSubscribed;

        /// <summary>Tema visual resuelto para el HUD.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Controlador de autobús enlazado.</summary>
        public BusController BusController => _busController;

        /// <summary>Controlador de puertas enlazado.</summary>
        public BusDoorController DoorController => _doorController;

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
            RefreshAll();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            UpdateSpeedometer();
            UpdateNextStop();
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
            _stressBarFill = stressBarFill;
            _stressText = stressText;
            _hornStatusText = hornStatusText;
            _hornCooldownFill = hornCooldownFill;

            UpdateStressFromSession();
            UpdateHornFromSession();
        }

        /// <summary>
        /// Actualiza todos los textos del HUD con el estado actual de los controladores.
        /// </summary>
        public void RefreshAll()
        {
            UpdateSpeedometer();
            UpdateClock();
            UpdateOccupancy();
            UpdateDoorsState();
            UpdateNextStop();
            UpdateStressFromSession();
            UpdateHornFromSession();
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
                _sessionController.OnPassengersBoarded += HandlePassengersBoarded;
                _sessionController.OnPassengersAlighted += HandlePassengersAlighted;
                _sessionController.OnStopVisitCompleted += HandleStopVisitCompleted;
                _sessionController.OnStressChanged += HandleStressChanged;
                _sessionController.OnHornStateChanged += HandleHornStateChanged;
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
                _sessionController.OnPassengersBoarded -= HandlePassengersBoarded;
                _sessionController.OnPassengersAlighted -= HandlePassengersAlighted;
                _sessionController.OnStopVisitCompleted -= HandleStopVisitCompleted;
                _sessionController.OnStressChanged -= HandleStressChanged;
                _sessionController.OnHornStateChanged -= HandleHornStateChanged;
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
            FormatClock(snapshot);
            UpdateNextStop();
            UpdateOccupancy();
            UpdateStressFromSession();
            UpdateHornFromSession();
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
            if (_speedometerText == null)
            {
                return;
            }

            int speed = _busController != null ? Mathf.RoundToInt(_busController.CurrentSpeedKmh) : 0;
            string gear = _busController != null ? _busController.CurrentGearName : "N";
            int rpm = _busController != null ? Mathf.RoundToInt(_busController.CurrentRpm) : 800;
            _speedometerText.text = $"{speed} km/h  [{gear}]  {rpm} RPM";
        }

        private void UpdateClock()
        {
            if (_clockText == null)
            {
                return;
            }

            if (_sessionController != null && _sessionController.Clock != null)
            {
                FormatClock(_sessionController.Clock.Snapshot);
            }
            else
            {
                _clockText.text = "--:-- | Restante: --";
            }
        }

        private void FormatClock(ShiftClockSnapshot snapshot)
        {
            if (_clockText == null)
            {
                return;
            }

            int remainingMinutes = Mathf.Max(0, (int)Math.Round(snapshot.RemainingGameMinutes));
            int hours = remainingMinutes / 60;
            int minutes = remainingMinutes % 60;
            _clockText.text = $"{snapshot.CurrentGameTime} | Restante: {hours}h {minutes:D2}m";
        }

        private void UpdateOccupancy()
        {
            if (_occupancyText == null)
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

            bool inStopWithDoorsOpen = _doorController != null &&
                                      _doorController.AreDoorsOpen &&
                                      _sessionController != null &&
                                      _sessionController.CurrentStopIndex >= 0;

            if (inStopWithDoorsOpen)
            {
                _occupancyText.text = $"Pasajeros: {count} / {capacity} (+{_boardedThisStop} / -{_alightedThisStop})";
            }
            else
            {
                _occupancyText.text = $"Pasajeros: {count} / {capacity}";
            }
        }

        private void UpdateDoorsState()
        {
            if (_doorsStateText == null)
            {
                return;
            }

            bool open = _doorController != null && _doorController.AreDoorsOpen;
            _doorsStateText.text = open ? "Puertas: ABIERTAS" : "Puertas: CERRADAS";
        }

        private void UpdateNextStop()
        {
            if (_nextStopText == null)
            {
                return;
            }

            if (_sessionController == null || _sessionController.Route == null)
            {
                _nextStopText.text = "Línea: Sin datos";
                return;
            }

            RouteDefinition route = _sessionController.Route;
            int currentStop = _sessionController.CurrentStopIndex;

            if (currentStop >= 0 && currentStop < route.StopCount)
            {
                StopDefinition stop = route.GetStop(currentStop);
                _nextStopText.text = $"En parada: {stop.Id} {stop.DisplayName}";
            }
            else
            {
                int nextIndex = _lastCompletedStopIndex + 1;
                if (nextIndex < route.StopCount)
                {
                    StopDefinition nextStop = route.GetStop(nextIndex);
                    _nextStopText.text = $"Próxima parada: {nextStop.Id} {nextStop.DisplayName}";
                }
                else
                {
                    _nextStopText.text = "Fin de trayecto";
                }
            }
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
            Color zoneColor = Theme.GetStressZoneColor(snapshot.Zone);

            if (_stressBarFill != null)
            {
                _stressBarFill.fillAmount = Mathf.Clamp01((float)snapshot.Normalized);
                _stressBarFill.color = zoneColor;
            }

            if (_stressText != null)
            {
                double percent = snapshot.Normalized * 100.0;
                _stressText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Estrés: {0:F0} %",
                    percent);
            }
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
            if (_hornStatusText != null)
            {
                _hornStatusText.text = snapshot.IsReady
                    ? "Claxon [H]: LISTO"
                    : string.Format(CultureInfo.InvariantCulture, "Claxon [H]: {0:F1}s", snapshot.RemainingCooldownSeconds);
            }

            if (_hornCooldownFill != null)
            {
                _hornCooldownFill.fillAmount = Mathf.Clamp01((float)snapshot.CooldownProgress);
            }
        }
    }
}
