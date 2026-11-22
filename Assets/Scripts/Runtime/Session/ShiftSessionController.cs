using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Tuning;

namespace CampusBusDriver.Runtime.Session
{
    /// <summary>
    /// Orquestador central de la jornada de simulación (JUG-06, JUG-08, JUG-17..21, REP-01..02).
    /// Conecta la lógica pura de Core (reloj, pasajeros, incidentes, evaluación de paradas, reputación)
    /// con los componentes de escena de Unity (BusController, BusDoorController, StopZoneTrigger).
    /// </summary>
    [DisallowMultipleComponent]
    public class ShiftSessionController : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Perfil ScriptableObject con las constantes de juego. Si es nulo se usan los valores por defecto.")]
        [SerializeField] private TuningProfile _tuningProfile;

        [Header("Vehicle References")]
        [Tooltip("Controlador del autobús. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusController _busController;

        [Tooltip("Controlador de puertas. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusDoorController _doorController;

        [Tooltip("Gestor de dinámica de masas y pasajeros. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusOccupancyDynamics _occupancyDynamics;

        [Header("Shift Settings")]
        [Tooltip("Semilla determinista para la generación de pasajeros de la jornada.")]
        [SerializeField] private int _daySeed = 42;

        [Tooltip("Reputación inicial al arrancar la jornada.")]
        [SerializeField] private double _initialReputation = 50.0;

        [Tooltip("Si es verdadero, inicia automáticamente la jornada en Start().")]
        [SerializeField] private bool _autoStartShift = true;

        private GameplayTuning _gameplayTuning;
        private RouteDefinition _route;
        private PassengerSpawnPlan _spawnPlan;
        private PassengerLedger _passengerLedger;
        private ShiftClock _shiftClock;
        private StopEvaluationService _stopEvaluationService;
        private IncidentLog _incidentLog;
        private ReputationEngine _reputationEngine;

        private StopZoneTrigger _activeStopTrigger;
        private bool _isNearCurb;
        private float _speedingTimer;
        private float _alightingTimer;
        private float _boardingTimer;
        private bool _isInitialized;
        private readonly List<StopZoneTrigger> _registeredTriggers = new List<StopZoneTrigger>();

        /// <summary>Reloj de la jornada (horas 09:00 - 12:00).</summary>
        public ShiftClock Clock => _shiftClock;

        /// <summary>Libro y aforo de pasajeros.</summary>
        public PassengerLedger Passengers => _passengerLedger;

        /// <summary>Servicio evaluador de paradas en curso.</summary>
        public StopEvaluationService StopEvaluation => _stopEvaluationService;

        /// <summary>Registro de incidentes acumulados durante el turno.</summary>
        public IncidentLog Incidents => _incidentLog;

        /// <summary>Definición de la línea de autobús.</summary>
        public RouteDefinition Route => _route;

        /// <summary>Reputación actual de la partida.</summary>
        public double CurrentReputation { get; private set; }

        /// <summary>Evaluación final calculada al concluir el turno.</summary>
        public ReputationEvaluation FinalEvaluation { get; private set; }

        /// <summary>Indica si el turno se encuentra actualmente activo en curso.</summary>
        public bool IsShiftActive => _shiftClock != null && _shiftClock.State == ShiftClockState.Running;

        /// <summary>Indica si el turno ha finalizado.</summary>
        public bool IsShiftFinished => _shiftClock != null && _shiftClock.State == ShiftClockState.Finished;

        /// <summary>Índice de la parada actual o -1 si el autobús no se encuentra en ninguna.</summary>
        public int CurrentStopIndex => _activeStopTrigger != null ? _activeStopTrigger.StopIndex : -1;

        /// <summary>Trigger de la parada activa en curso.</summary>
        public StopZoneTrigger ActiveStopTrigger => _activeStopTrigger;

        /// <summary>Configuración activa de gameplay.</summary>
        public GameplayTuning GameplayTuning => _gameplayTuning;

        /// <summary>Plan de generación de pasajeros determinista.</summary>
        public PassengerSpawnPlan SpawnPlan => _spawnPlan;

        /// <summary>Perfil de tuning asignado.</summary>
        public TuningProfile TuningProfile => _tuningProfile;

        /// <summary>Semilla determinista del día.</summary>
        public int DaySeed => _daySeed;

        /// <summary>Controlador de autobús enlazado.</summary>
        public BusController BusController => _busController;

        /// <summary>Controlador de puertas enlazado.</summary>
        public BusDoorController DoorController => _doorController;

        /// <summary>Componente de dinámica de ocupación enlazado.</summary>
        public BusOccupancyDynamics OccupancyDynamics => _occupancyDynamics;

        /// <summary>Evento emitido al comenzar formalmente la jornada.</summary>
        public event Action<ShiftClockSnapshot> OnShiftStarted;

        /// <summary>Evento emitido en cada actualización del reloj de jornada.</summary>
        public event Action<ShiftClockSnapshot> OnShiftClockUpdated;

        /// <summary>Evento emitido al finalizar el horario de la jornada con el desglose de reputación.</summary>
        public event Action<ReputationEvaluation> OnShiftFinished;

        /// <summary>Evento emitido al subir pasajeros (índice de parada, resultado de subida).</summary>
        public event Action<int, BoardingResult> OnPassengersBoarded;

        /// <summary>Evento emitido al bajar pasajeros (índice de parada, resultado de bajada).</summary>
        public event Action<int, AlightingResult> OnPassengersAlighted;

        /// <summary>Evento emitido al cerrar la visita de una parada con sus veredictos.</summary>
        public event Action<StopVisitResult> OnStopVisitCompleted;

        private void Awake()
        {
            if (!_isInitialized)
            {
                Initialize();
            }
        }

        private void Start()
        {
            RegisterAllStopTriggers();

            if (_autoStartShift && !IsShiftActive && !IsShiftFinished)
            {
                StartShift();
            }
        }

        private void OnDestroy()
        {
            if (_shiftClock != null)
            {
                _shiftClock.Updated -= HandleClockUpdated;
                _shiftClock.ShiftEnded -= HandleClockFinished;
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged -= HandleDoorStateChanged;
            }

            for (int i = 0; i < _registeredTriggers.Count; i++)
            {
                if (_registeredTriggers[i] != null)
                {
                    _registeredTriggers[i].OnBusEntered -= HandleBusEntered;
                    _registeredTriggers[i].OnBusStay -= HandleBusStay;
                    _registeredTriggers[i].OnBusExited -= HandleBusExited;
                }
            }
            _registeredTriggers.Clear();
        }

        /// <summary>
        /// Inicializa todos los subsistemas puros de Core y resuelve las referencias de escena.
        /// </summary>
        public void Initialize(TuningProfile profile = null, int? seed = null, double? initialReputation = null)
        {
            if (profile != null)
            {
                _tuningProfile = profile;
            }

            if (seed.HasValue)
            {
                _daySeed = seed.Value;
            }

            if (initialReputation.HasValue)
            {
                _initialReputation = initialReputation.Value;
            }

            _gameplayTuning = TuningProfile.ResolveTuning(_tuningProfile);
            _route = RouteDefinition.CreateLineaCampus();
            _spawnPlan = PassengerSpawnPlanner.Create(_route, _gameplayTuning.Passengers, _daySeed);
            _passengerLedger = new PassengerLedger(_spawnPlan, _gameplayTuning.Passengers);
            _shiftClock = new ShiftClock(_gameplayTuning.Shift);
            _stopEvaluationService = new StopEvaluationService(_gameplayTuning.Stops);
            _incidentLog = new IncidentLog();
            _reputationEngine = new ReputationEngine(_gameplayTuning);
            CurrentReputation = _initialReputation;

            _shiftClock.Updated += HandleClockUpdated;
            _shiftClock.ShiftEnded += HandleClockFinished;

            if (_busController == null)
            {
                _busController = FindAnyObjectByType<BusController>();
            }

            if (_doorController == null)
            {
                _doorController = FindAnyObjectByType<BusDoorController>();
            }

            if (_occupancyDynamics == null)
            {
                _occupancyDynamics = FindAnyObjectByType<BusOccupancyDynamics>();
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged += HandleDoorStateChanged;
            }

            _isInitialized = true;
        }

        /// <summary>
        /// Comienza formalmente el reloj de la jornada si aún no ha iniciado.
        /// </summary>
        public void StartShift()
        {
            if (!_isInitialized)
            {
                Initialize();
            }

            if (_shiftClock != null && _shiftClock.State == ShiftClockState.NotStarted)
            {
                _shiftClock.Start();
                OnShiftStarted?.Invoke(_shiftClock.Snapshot);
            }
        }

        /// <summary>
        /// Aplica la penalización por abandonar el turno voluntariamente (REP-10).
        /// </summary>
        public void AbandonShift()
        {
            if (_reputationEngine != null)
            {
                CurrentReputation = _reputationEngine.ApplyAbandonPenalty(CurrentReputation);
            }
        }

        /// <summary>
        /// Busca y registra todos los componentes <see cref="StopZoneTrigger"/> presentes en la escena.
        /// </summary>
        public void RegisterAllStopTriggers()
        {
            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>(FindObjectsSortMode.None);
            for (int i = 0; i < triggers.Length; i++)
            {
                RegisterStopTrigger(triggers[i]);
            }
        }

        /// <summary>
        /// Registra un trigger de parada para escuchar sus eventos de entrada, permanencia y salida.
        /// </summary>
        public void RegisterStopTrigger(StopZoneTrigger trigger)
        {
            if (trigger == null || _registeredTriggers.Contains(trigger))
            {
                return;
            }

            _registeredTriggers.Add(trigger);
            trigger.OnBusEntered += HandleBusEntered;
            trigger.OnBusStay += HandleBusStay;
            trigger.OnBusExited += HandleBusExited;
        }

        /// <summary>
        /// Desregistra un trigger de parada.
        /// </summary>
        public void UnregisterStopTrigger(StopZoneTrigger trigger)
        {
            if (trigger == null || !_registeredTriggers.Remove(trigger))
            {
                return;
            }

            trigger.OnBusEntered -= HandleBusEntered;
            trigger.OnBusStay -= HandleBusStay;
            trigger.OnBusExited -= HandleBusExited;
        }

        /// <summary>
        /// Indica si se cumplen todas las condiciones estrictas para el embarque y desembarque de pasajeros:
        /// vehículo detenido (<= 1.0 km/h o StoppedSpeedThresholdKmh), puertas abiertas y autobús dentro de zona de parada activa.
        /// </summary>
        public bool CanExchangePassengers
        {
            get
            {
                if (_busController == null || _doorController == null || _activeStopTrigger == null || _passengerLedger == null)
                {
                    return false;
                }

                if (!_doorController.AreDoorsOpen)
                {
                    return false;
                }

                double threshold = _gameplayTuning != null
                    ? _gameplayTuning.Stops.StoppedSpeedThresholdKmh
                    : 1.0;

                return _busController.CurrentSpeedKmh <= Math.Max(threshold, 1.0);
            }
        }

        /// <summary>
        /// Ejecuta el intercambio de pasajeros en la parada activa respetando la restricción de vehículo detenido.
        /// En modo batch o manual, transfiere pasajeros en lote preservando compatibilidad con tests.
        /// </summary>
        public void ProcessPassengerExchange()
        {
            if (_activeStopTrigger == null)
            {
                _stopEvaluationService?.DoorsOpened(insideZone: false, nearCurb: false);
                _incidentLog?.Record(IncidentKind.MispositionedStop, -1, "Apertura de puertas fuera de parada.");
                return;
            }

            // Evaluación en caliente al abrir puertas midiendo desde el lateral derecho del autobús
            Transform busTransform = _busController != null ? _busController.transform : null;
            bool nearCurb = _activeStopTrigger.EvaluateNearCurb(busTransform);
            _isNearCurb = nearCurb;

            int stopIndex = _activeStopTrigger.StopIndex;

            // Actualizar evidencia de detención dentro de zona y bordillo
            double speedKmh = _busController != null ? _busController.CurrentSpeedKmh : 0.0;
            _stopEvaluationService?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
            _stopEvaluationService?.DoorsOpened(insideZone: true, nearCurb: nearCurb);

            // Prohibición con vehículo en marcha: Los pasajeros SOLO pueden subir o bajar si <= 1.0 km/h y puertas abiertas
            if (!CanExchangePassengers)
            {
                return;
            }

            if (_passengerLedger.OnBoardForStop(stopIndex) > 0)
            {
                AlightingResult alightResult = _passengerLedger.Alight(stopIndex);
                OnPassengersAlighted?.Invoke(stopIndex, alightResult);
            }

            BoardingResult boardResult = _passengerLedger.Board(stopIndex, doorsOpen: true);
            OnPassengersBoarded?.Invoke(stopIndex, boardResult);

            if (_occupancyDynamics != null)
            {
                _occupancyDynamics.SetPassengerCount(_passengerLedger.OnBoardCount);
            }
        }

        /// <summary>
        /// Procesa la bajada y subida granular y concurrente de pasajeros mediante temporizadores independientes en tiempo real.
        /// </summary>
        public void UpdatePassengerExchange(float deltaTime)
        {
            if (!CanExchangePassengers)
            {
                _alightingTimer = 0f;
                _boardingTimer = 0f;
                return;
            }

            int stopIndex = _activeStopTrigger.StopIndex;
            float alightingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.AlightingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.AlightingSecondsPerPassenger
                : 0.8f);

            float boardingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.BoardingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.BoardingSecondsPerPassenger
                : 1.0f);

            // 1. Cola de bajada de pasajeros (puerta trasera)
            if (_passengerLedger.OnBoardForStop(stopIndex) > 0)
            {
                _alightingTimer += deltaTime;
                if (_alightingTimer >= alightingInterval)
                {
                    _alightingTimer = 0f;
                    if (_passengerLedger.AlightOne(stopIndex))
                    {
                        var alightResult = new AlightingResult(1, _passengerLedger.OnBoardCount);
                        OnPassengersAlighted?.Invoke(stopIndex, alightResult);
                        if (_occupancyDynamics != null)
                        {
                            _occupancyDynamics.SetPassengerCount(_passengerLedger.OnBoardCount);
                        }
                    }
                }
            }
            else
            {
                _alightingTimer = 0f;
            }

            // 2. Cola de subida de pasajeros (puerta delantera, independiente y concurrente a la bajada)
            if (_passengerLedger.WaitingCountAt(stopIndex) > 0 && _passengerLedger.OnBoardCount < _passengerLedger.Capacity)
            {
                _boardingTimer += deltaTime;
                if (_boardingTimer >= boardingInterval)
                {
                    _boardingTimer = 0f;
                    if (_passengerLedger.BoardOne(stopIndex, doorsOpen: true))
                    {
                        int remainingWaiting = _passengerLedger.WaitingCountAt(stopIndex);
                        BoardingOutcome outcome = remainingWaiting == 0 ? BoardingOutcome.Boarded : BoardingOutcome.PartiallyBoarded;
                        var boardResult = new BoardingResult(outcome, 1, remainingWaiting);
                        OnPassengersBoarded?.Invoke(stopIndex, boardResult);
                        if (_occupancyDynamics != null)
                        {
                            _occupancyDynamics.SetPassengerCount(_passengerLedger.OnBoardCount);
                        }
                    }
                }
            }
            else
            {
                _boardingTimer = 0f;
            }
        }

        private void Update()
        {
            if (!IsShiftActive)
            {
                return;
            }

            _shiftClock.Advance(Time.deltaTime);

            if (_activeStopTrigger != null && _stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                double currentSpeed = _busController != null ? _busController.CurrentSpeedKmh : 0.0;
                bool areDoorsOpen = _doorController != null && _doorController.AreDoorsOpen;
                Transform busTransform = _busController != null ? _busController.transform : null;
                bool nearCurb = _activeStopTrigger.EvaluateNearCurb(busTransform);
                _isNearCurb = nearCurb;
                _stopEvaluationService.UpdateInsideZone(currentSpeed, nearCurb, areDoorsOpen, passengersAlighting: false);
            }

            UpdatePassengerExchange(Time.deltaTime);

            if (_busController != null && _gameplayTuning != null)
            {
                double speedKmh = _busController.CurrentSpeedKmh;
                if (speedKmh > _gameplayTuning.Shift.SpeedingLimitKmh)
                {
                    _speedingTimer += Time.deltaTime;
                    if (_speedingTimer >= _gameplayTuning.Shift.SpeedingEpisodeSeconds)
                    {
                        _incidentLog.Record(IncidentKind.SpeedingEpisode, CurrentStopIndex, "Velocidad excesiva continua");
                        _speedingTimer = 0f;
                    }
                }
                else
                {
                    _speedingTimer = 0f;
                }
            }
        }

        private void HandleDoorStateChanged(bool areDoorsOpen)
        {
            if (areDoorsOpen)
            {
                if (_activeStopTrigger == null)
                {
                    _stopEvaluationService?.DoorsOpened(insideZone: false, nearCurb: false);
                    _incidentLog?.Record(IncidentKind.MispositionedStop, -1, "Apertura de puertas fuera de parada.");
                }
                else
                {
                    Transform busTransform = _busController != null ? _busController.transform : null;
                    bool nearCurb = _activeStopTrigger.EvaluateNearCurb(busTransform);
                    _isNearCurb = nearCurb;
                    double speedKmh = _busController != null ? _busController.CurrentSpeedKmh : 0.0;
                    _stopEvaluationService?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
                    _stopEvaluationService?.DoorsOpened(insideZone: true, nearCurb: nearCurb);
                }
            }
            else
            {
                _alightingTimer = 0f;
                _boardingTimer = 0f;
            }
        }

        private void HandleBusEntered(StopZoneTrigger trigger, BusController bus)
        {
            _activeStopTrigger = trigger;
            _isNearCurb = trigger.EvaluateNearCurb(bus != null ? bus.transform : null);

            int stopIndex = trigger.StopIndex;
            bool waiting = _passengerLedger.WaitingCountAt(stopIndex) > 0;
            bool forStop = _passengerLedger.OnBoardForStop(stopIndex) > 0;

            if (!_stopEvaluationService.IsTracking)
            {
                _stopEvaluationService.EnterStop(stopIndex, waiting, forStop);
            }

            if (_doorController != null && _doorController.AreDoorsOpen)
            {
                Transform busTransform = bus != null ? bus.transform : null;
                bool nearCurb = trigger.EvaluateNearCurb(busTransform);
                _isNearCurb = nearCurb;
                double speedKmh = bus != null ? bus.CurrentSpeedKmh : 0.0;
                _stopEvaluationService?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
                _stopEvaluationService?.DoorsOpened(insideZone: true, nearCurb: nearCurb);
            }
        }

        private void HandleBusStay(StopZoneTrigger trigger, BusController bus, bool nearCurb)
        {
            _isNearCurb = nearCurb;
            if (_stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                double speedKmh = bus != null ? bus.CurrentSpeedKmh : 0.0;
                bool doorsOpen = _doorController != null && _doorController.AreDoorsOpen;
                _stopEvaluationService.UpdateInsideZone(speedKmh, nearCurb, doorsOpen, passengersAlighting: false);
            }
        }

        private void HandleBusExited(StopZoneTrigger trigger, BusController bus)
        {
            _alightingTimer = 0f;
            _boardingTimer = 0f;

            if (_stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                bool doorsOpen = _doorController != null && _doorController.AreDoorsOpen;
                if (doorsOpen)
                {
                    _stopEvaluationService.Departure(doorsOpen: true, passengersAlighting: false);
                }

                StopVisitResult visitResult = _stopEvaluationService.ExitStop();
                _incidentLog.RecordStopVisit(visitResult);
                OnStopVisitCompleted?.Invoke(visitResult);
            }

            if (_activeStopTrigger == trigger)
            {
                _activeStopTrigger = null;
                _isNearCurb = false;
            }
        }

        private void HandleClockUpdated(ShiftClockSnapshot snapshot)
        {
            OnShiftClockUpdated?.Invoke(snapshot);
        }

        private void HandleClockFinished(ShiftClockSnapshot snapshot)
        {
            var inputs = new ReputationInputs(
                _passengerLedger.TotalTransported,
                _passengerLedger.Objective,
                _incidentLog.Tally);

            FinalEvaluation = _reputationEngine.Evaluate(CurrentReputation, inputs);
            CurrentReputation = FinalEvaluation.NewReputation;
            OnShiftFinished?.Invoke(FinalEvaluation);
        }

        /// <summary>
        /// Permite enlazar el BusController manualmente (útil en tests o inicialización procedural).
        /// </summary>
        public void SetBusController(BusController controller)
        {
            _busController = controller;
        }

        /// <summary>
        /// Permite enlazar el BusDoorController manualmente.
        /// </summary>
        public void SetDoorController(BusDoorController doorController)
        {
            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged -= HandleDoorStateChanged;
            }

            _doorController = doorController;

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged += HandleDoorStateChanged;
            }
        }

        /// <summary>
        /// Permite enlazar el BusOccupancyDynamics manualmente.
        /// </summary>
        public void SetOccupancyDynamics(BusOccupancyDynamics dynamics)
        {
            _occupancyDynamics = dynamics;
        }

        /// <summary>
        /// Permite enlazar el TuningProfile manualmente.
        /// </summary>
        public void SetTuningProfile(TuningProfile profile)
        {
            _tuningProfile = profile;
        }

        /// <summary>
        /// Emite el evento OnPassengersBoarded manualmente (útil para tests unitarios).
        /// </summary>
        public void TriggerPassengersBoardedForTest(int stopIndex, BoardingResult result) => OnPassengersBoarded?.Invoke(stopIndex, result);

        /// <summary>
        /// Emite el evento OnPassengersAlighted manualmente (útil para tests unitarios).
        /// </summary>
        public void TriggerPassengersAlightedForTest(int stopIndex, AlightingResult result) => OnPassengersAlighted?.Invoke(stopIndex, result);

        /// <summary>
        /// Emite el evento OnStopVisitCompleted manualmente (útil para tests unitarios).
        /// </summary>
        public void TriggerStopVisitCompletedForTest(StopVisitResult result) => OnStopVisitCompleted?.Invoke(result);
    }
}
