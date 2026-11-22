using System;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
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
        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Controlador del vehículo. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusController _busController;

        [Tooltip("Controlador de puertas del vehículo. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusDoorController _doorController;

        [Header("UI Text Bindings")]
        [Tooltip("Texto para mostrar la velocidad actual en km/h.")]
        [SerializeField] private Text _speedometerText;

        [Tooltip("Texto para mostrar el reloj de jornada y tiempo restante.")]
        [SerializeField] private Text _clockText;

        [Tooltip("Texto para mostrar pasajeros a bordo y aforo total.")]
        [SerializeField] private Text _occupancyText;

        [Tooltip("Texto para mostrar el estado de las puertas (ABIERTAS/CERRADAS).")]
        [SerializeField] private Text _doorsStateText;

        [Tooltip("Texto para mostrar la próxima parada o la parada en la que está detenido.")]
        [SerializeField] private Text _nextStopText;

        private int _lastCompletedStopIndex = -1;
        private int _boardedThisStop;
        private int _alightedThisStop;
        private bool _isSubscribed;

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
        public Text SpeedometerText => _speedometerText;

        /// <summary>Elemento de texto del reloj.</summary>
        public Text ClockText => _clockText;

        /// <summary>Elemento de texto de ocupación.</summary>
        public Text OccupancyText => _occupancyText;

        /// <summary>Elemento de texto del estado de puertas.</summary>
        public Text DoorsStateText => _doorsStateText;

        /// <summary>Elemento de texto de próxima parada.</summary>
        public Text NextStopText => _nextStopText;

        /// <summary>Último índice de parada completada.</summary>
        public int LastCompletedStopIndex => _lastCompletedStopIndex;

        private void Awake()
        {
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
            Text speedometerText,
            Text clockText,
            Text occupancyText,
            Text doorsStateText,
            Text nextStopText)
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
        /// Actualiza todos los textos del HUD con el estado actual de los controladores.
        /// </summary>
        public void RefreshAll()
        {
            UpdateSpeedometer();
            UpdateClock();
            UpdateOccupancy();
            UpdateDoorsState();
            UpdateNextStop();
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
    }
}
