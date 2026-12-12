using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;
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

        [Tooltip("Lector de entrada para capturar eventos de claxon. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusInputReader _inputReader;

        [Tooltip("Monitor de colisiones del autobús. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusCollisionMonitor _collisionMonitor;

        [Tooltip("Visualizador de cosméticos del autobús. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusCosmeticsVisualizer _cosmeticsVisualizer;

        [Header("Shift Settings")]
        [Tooltip("Semilla determinista para la generación de pasajeros de la jornada.")]
        [SerializeField] private int _daySeed = 42;

        [Tooltip("Reputación inicial al arrancar la jornada.")]
        [SerializeField] private double _initialReputation = 50.0;

        [Tooltip("Si es verdadero, inicia automáticamente la jornada en Start().")]
        [SerializeField] private bool _autoStartShift = true;

        [Tooltip("Si es verdadero, selecciona de forma determinista una franja horaria variable para la jornada.")]
        [SerializeField] private bool _useVariableShiftSchedule = true;

        [Tooltip("Minuto de inicio desde medianoche para forzar un horario manual (-1 desactivado).")]
        [SerializeField] private int _overrideShiftStartMinutes = -1;

        [Header("Upgrades (EST-05, ECO-10)")]
        [Tooltip("Nivel de mejora de comodidad (0..5) que reduce las subidas de estrés.")]
        [Range(0, 5)]
        [SerializeField] private int _comfortUpgradeLevel;

        [Tooltip("Nivel de mejora del claxon (0..5) que reduce su enfriamiento.")]
        [Range(0, 5)]
        [SerializeField] private int _hornUpgradeLevel;

        [Header("Economy & Upgrades (ECO-01..ECO-12)")]
        [Tooltip("Nivel de mejora de manejo bajo carga (0..5).")]
        [Range(0, 5)]
        [SerializeField] private int _handlingUpgradeLevel;

        [Tooltip("Nivel de mejora de velocidad punta bajo carga (0..5).")]
        [Range(0, 5)]
        [SerializeField] private int _speedUpgradeLevel;

        [Tooltip("Nivel de mejora de aceleración y par motor (0..5).")]
        [Range(0, 5)]
        [SerializeField] private int _accelerationUpgradeLevel;

        [Tooltip("Nivel de mejora de flujo de puertas y pasajeros (0..5).")]
        [Range(0, 5)]
        [SerializeField] private int _doorsUpgradeLevel;

        [Tooltip("Saldo inicial del monedero al crear un perfil económico por defecto.")]
        [SerializeField] private double _initialWalletBalance;

        [Tooltip("Identificador de pintura equipada por defecto al iniciar sin perfil externo.")]
        [SerializeField] private string _equippedPaintId;

        [Tooltip("Identificador de accesorio equipado por defecto al iniciar sin perfil externo.")]
        [SerializeField] private string _equippedAccessoryId;

        [Header("Daily Event (JUG-09, JUG-10)")]
        [Tooltip("Identificador opcional de evento diario para forzar su selección en lugar del sorteo por semilla.")]
        [SerializeField] private string _overrideDailyEventId;

        [Header("Career Progression (JUG-05, GUA-01..03)")]
        [Tooltip("Gestor opcional de carrera y persistencia. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CareerManager _careerManager;

        [Header("Traffic & Speed Limit")]
        [Tooltip("Asset de red vial compilada para resolver el límite de velocidad por tramo.")]
        [SerializeField] private TrafficNetworkAsset _trafficNetworkAsset;

        [Header("Audio")]
        [Tooltip("Sonido de atropello a peatón.")]
        [SerializeField] private AudioClip _runOverClip;

        [Tooltip("Grito masculino reproducido tras el atropello.")]
        [SerializeField] private AudioClip _maleScreamClip;

        [Tooltip("Grito femenino reproducido tras el atropello.")]
        [SerializeField] private AudioClip _femaleScreamClip;

        [Tooltip("Volumen base del sonido de atropello.")]
        [SerializeField] [Range(0f, 1f)] private float _runOverVolume = 0.45f;

        [Tooltip("Volumen base del grito tras el atropello.")]
        [SerializeField] [Range(0f, 1f)] private float _screamVolume = 0.38f;

        [Tooltip("Música en bucle durante el turno diurno.")]
        [SerializeField] private AudioClip _shiftMusicClip;

        [Tooltip("Música en bucle durante los turnos de tarde/noche (inicio >= 17:00).")]
        [SerializeField] private AudioClip _eveningShiftMusicClip;

        [Tooltip("Volumen base de la música durante el turno.")]
        [SerializeField] [Range(0f, 1f)] private float _shiftMusicVolume = 0.32f;

        [Tooltip("Volumen base de la música de tarde/noche.")]
        [SerializeField] [Range(0f, 1f)] private float _eveningShiftMusicVolume = 0.32f;

        [Tooltip("Multiplicador de velocidad (pitch) de la música durante la última hora del turno.")]
        [SerializeField] [Range(1f, 1.5f)] private float _lastHourMusicPitch = 1.12f;

        [Tooltip("Multiplicador de velocidad (pitch) de la música durante los últimos 10 minutos del turno.")]
        [SerializeField] [Range(1f, 1.6f)] private float _last10MinMusicPitch = 1.24f;

        private AudioSource _runOverAudioSource;
        private AudioSource _screamAudioSource;
        private AudioSource _shiftMusicSource;

        private GameplayTuning _gameplayTuning;
        private CareerState _boundCareer;
        private RouteDefinition _route;
        private DailyEventDefinition _activeDailyEvent = DailyEventDefinition.None;
        private PassengerSpawnPlan _spawnPlan;
        private PassengerLedger _passengerLedger;
        private ShiftClock _shiftClock;
        private StopEvaluationService _stopEvaluationService;
        private IncidentLog _incidentLog;
        private ReputationEngine _reputationEngine;
        private StressMeter _stressMeter;
        private HornCooldown _hornCooldown;
        private EconomyProfile _economyProfile;
        private AppliedUpgradeModifiers _activeUpgradeModifiers;
        private bool _hasInjectedEconomyProfile;
        private bool _hasEarningsResult;

        private StopZoneTrigger _activeStopTrigger;
        private bool _isNearCurb;
        private float _speedingTimer;
        private float _alightingTimer;
        private float _boardingTimer;
        private bool _isInitialized;
        private readonly List<StopZoneTrigger> _registeredTriggers = new List<StopZoneTrigger>();
        private Vector3 _initialSpawnPosition;
        private Quaternion _initialSpawnRotation = Quaternion.identity;
        private bool _hasInitialSpawnPose;
        private int _lastPassedStopIndex = -1;
        private Transform _lastPassedStopTransform;
        private StopZoneTrigger _lastPassedStopTrigger;
        private bool _hasReachedReturnLeg;
        private bool _completedRouteEarly;
        private bool _returnClosureAwaitingFinish;
        private float _returnClosureDwellSeconds;
        private BusRoadSpeedLimitResolver _roadSpeedLimitResolver;
        private SpeedLimitComplianceTracker _speedLimitTracker;
        private float _currentBaseRoadSpeedLimitKmh;
        private Vector3 _lastSpeedLimitResolvePos;
        private const float WarningPlayAreaBusLengths = 3f;
        private const float MaxPlayAreaBusLengths = 5f;
        private const float DefaultBusLengthMeters = 12f;
        private const float OutOfBoundsCheckIntervalSeconds = 0.25f;
        private const float OutOfBoundsCooldownSeconds = 1.0f;

        [SerializeField] private TrafficNetworkSceneAnchor _trafficAnchor;
        private readonly TrafficGpsRoutePlanner _repositionGpsPlanner = new TrafficGpsRoutePlanner();
        private TrafficNetworkGraph _cachedTrafficGraph;
        private float _outOfBoundsCheckTimer;
        private float _outOfBoundsCooldown;
        private float _cachedBusLengthMeters;
        private float _lastSpeedLimitResolveTime = float.NegativeInfinity;
        private bool _hasResolvedSpeedLimitOnce;
        private double _cachedLiveReputationDelta;
        private int _cachedRepPassengers = -1;
        private IncidentTally _cachedRepIncidents;
        private bool _cachedRepRouteCompleted;
        private double _cachedRepEventDelta;
        private float _lastRepRedZoneEvalTime = float.NegativeInfinity;
        private CameraFollow _cameraFollow;

        /// <summary>Reloj de la jornada (horario configurable según turno).</summary>
        public ShiftClock Clock => _shiftClock;

        /// <summary>Libro y aforo de pasajeros.</summary>
        public PassengerLedger Passengers => _passengerLedger;

        /// <summary>Servicio evaluador de paradas en curso.</summary>
        public StopEvaluationService StopEvaluation => _stopEvaluationService;

        /// <summary>Registro de incidentes acumulados durante el turno.</summary>
        public IncidentLog Incidents => _incidentLog;

        /// <summary>Medidor reactivo de estrés de la jornada.</summary>
        public IStressMeter Stress => _stressMeter;

        /// <summary>Controlador de enfriamiento del claxon.</summary>
        public IHornCooldown Horn => _hornCooldown;

        /// <summary>Nivel actual de estrés del conductor.</summary>
        public double CurrentStress => _stressMeter != null ? _stressMeter.Value : 0.0;

        /// <summary>Zona de umbral actual del estrés.</summary>
        public StressThresholdZone CurrentStressZone => _stressMeter != null ? _stressMeter.Zone : StressThresholdZone.Green;

        /// <summary>Segundos reales acumulados en zona roja de estrés durante el turno.</summary>
        public double RedZoneStressSeconds => _stressMeter != null ? _stressMeter.RedZoneSeconds : 0.0;

        /// <summary>Nivel de mejora de comodidad configurado.</summary>
        public int ComfortUpgradeLevel => _comfortUpgradeLevel;

        /// <summary>Nivel de mejora del claxon configurado.</summary>
        public int HornUpgradeLevel => _hornUpgradeLevel;

        /// <summary>Nivel de mejora de manejo configurado.</summary>
        public int HandlingUpgradeLevel => _handlingUpgradeLevel;

        /// <summary>Nivel de mejora de velocidad configurado.</summary>
        public int SpeedUpgradeLevel => _speedUpgradeLevel;

        /// <summary>Nivel de mejora de aceleración configurado.</summary>
        public int AccelerationUpgradeLevel => _accelerationUpgradeLevel;

        /// <summary>Nivel de mejora de puertas configurado.</summary>
        public int DoorsUpgradeLevel => _doorsUpgradeLevel;

        /// <summary>Identificador de la pintura actualmente equipada.</summary>
        public string EquippedPaintId => _equippedPaintId;

        /// <summary>Identificador del accesorio actualmente equipado.</summary>
        public string EquippedAccessoryId => _equippedAccessoryId;

        /// <summary>Perfil económico unificado del jugador (ECO-01..ECO-12).</summary>
        public EconomyProfile EconomyProfile => _economyProfile;

        /// <summary>Modificadores efectivos de mejoras aplicados a la jornada actual.</summary>
        public AppliedUpgradeModifiers ActiveUpgradeModifiers => _activeUpgradeModifiers;

        /// <summary>Último desglose de ingresos calculado al finalizar o abandonar el turno.</summary>
        public ShiftEarningsResult LastEarningsResult { get; private set; }

        /// <summary>Indica si ya se ha calculado un resultado de ingresos para la sesión.</summary>
        public bool HasEarningsResult => _hasEarningsResult;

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

        /// <summary>Carrera activa enlazada a la sesión actual.</summary>
        public CareerState BoundCareer => _boundCareer;

        /// <summary>Gestor de carrera y persistencia enlazado.</summary>
        public CareerManager CareerManager => _careerManager;

        /// <summary>Semilla determinista del día.</summary>
        public int DaySeed => _daySeed;

        /// <summary>Evento diario activo de la jornada.</summary>
        public DailyEventDefinition ActiveDailyEvent => _activeDailyEvent ?? DailyEventDefinition.None;

        /// <summary>Límite efectivo de velocidad en km/h aplicando el ajuste del evento diario.</summary>
        public double EffectiveSpeedingLimitKmh => BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(
            _gameplayTuning != null ? (float)_gameplayTuning.Shift.SpeedingLimitKmh : 50f,
            (float)ActiveDailyEvent.SpeedLimitOffsetKmh,
            BusRoadSpeedLimitResolver.DefaultBusSpeedBonusKmh);

        /// <summary>Modificadores efectivos de la franja horaria activa (diurno vs tarde/noche).</summary>
        public ShiftScheduleModifiers ActiveScheduleModifiers => ShiftScheduleModifiers.ForSchedule(ActiveSchedule);

        /// <summary>Multiplicador de densidad de tráfico asociado únicamente a la franja horaria.</summary>
        public double ScheduleTrafficDensityMultiplier => ActiveScheduleModifiers.TrafficDensityMultiplier;

        /// <summary>Multiplicador de actividad peatonal efectivo (evento diario + franja horaria).</summary>
        public double PedestrianActivityMultiplier =>
            ActiveDailyEvent.PedestrianActivityMultiplier * ActiveScheduleModifiers.PedestrianActivityMultiplier;

        /// <summary>Multiplicador de densidad de tráfico efectivo (evento diario + franja horaria).</summary>
        public double TrafficDensityMultiplier =>
            ActiveDailyEvent.TrafficDensityMultiplier * ActiveScheduleModifiers.TrafficDensityMultiplier;

        /// <summary>Paradas completadas correctamente durante la jornada actual.</summary>
        public int GoodStopsCount { get; private set; }

        /// <summary>Estrellas conseguidas al finalizar la jornada actual (0..3).</summary>
        public int LastShiftStarsEarned { get; private set; }

        /// <summary>Controlador de autobús enlazado.</summary>
        public BusController BusController => _busController;

        /// <summary>Índice de la última parada superada por el autobús (-1 si aún no ha pasado ninguna).</summary>
        public int LastPassedStopIndex => _lastPassedStopIndex;

        private int StopCount => _route != null && _route.Stops != null ? _route.Stops.Count : 22;

        private int OutboundEndStopIndex => StopCount == 22 ? 12 : Math.Max(1, StopCount / 2);

        /// <summary>Horario activo de la jornada actual.</summary>
        public ShiftSchedule ActiveSchedule => _shiftClock != null
            ? _shiftClock.Schedule
            : (_gameplayTuning != null ? ShiftSchedule.FromTuning(_gameplayTuning.Shift) : ShiftSchedule.FromTuning(GameplayTuning.Default.Shift));

        /// <summary>Indica si el autobús ha alcanzado el tramo de vuelta de la ruta.</summary>
        public bool IsReturnLegActive => _hasReachedReturnLeg;

        /// <summary>Índice de la siguiente parada esperada en la ruta.</summary>
        public int NextExpectedStopIndex
        {
            get
            {
                int stopCount = StopCount;
                if (_lastPassedStopIndex < 0)
                {
                    return 0;
                }

                if (_lastPassedStopIndex >= stopCount - 1 && _hasReachedReturnLeg)
                {
                    return 0;
                }

                return Math.Min(_lastPassedStopIndex + 1, stopCount - 1);
            }
        }

        /// <summary>Indica si la siguiente parada esperada es el cierre de ruta en LC-01.</summary>
        public bool IsNextStopReturnClosure => _hasReachedReturnLeg && NextExpectedStopIndex == 0;

        /// <summary>Indica si el cierre de ruta en LC-01 está esperando finalización.</summary>
        public bool IsReturnClosureAwaitingFinish => _returnClosureAwaitingFinish;

        /// <summary>Total de pasajeros transportados en la jornada actual.</summary>
        public int TotalPassengersTransported => _passengerLedger?.TotalTransported ?? 0;

        /// <summary>Objetivo de pasajeros de la jornada actual.</summary>
        public int PassengerObjective => _passengerLedger?.Objective ?? 0;

        /// <summary>Número total de paradas configuradas en la ruta activa.</summary>
        public int TotalRouteStopsCount => _route != null && _route.Stops != null ? _route.Stops.Count : 0;

        /// <summary>Número de paradas restantes hasta completar la ruta (incluyendo el cierre en LC-01).</summary>
        public int RemainingStopsCount
        {
            get
            {
                if (_route == null || _route.Stops == null || _route.Stops.Count == 0)
                {
                    return 0;
                }

                if (_completedRouteEarly)
                {
                    return 0;
                }

                if (_hasReachedReturnLeg && NextExpectedStopIndex == 0)
                {
                    return 1;
                }

                int count = _route.Stops.Count;
                int remaining = (count - NextExpectedStopIndex) + 1;
                return Mathf.Clamp(remaining, 0, count);
            }
        }

        /// <summary>Delta de reputación proyectado en vivo durante la jornada en curso.</summary>
        public double LiveReputationDelta
        {
            get
            {
                if (_gameplayTuning == null)
                {
                    return 0.0;
                }

                IncidentTally incidents = _incidentLog != null ? _incidentLog.Tally : default;
                int passengers = TotalPassengersTransported;
                double eventDelta = ActiveDailyEvent.ReputationDelta;
                bool inRedZone = _stressMeter != null && _stressMeter.Zone == StressThresholdZone.Red;
                float now = Time.unscaledTime;

                bool stateChanged = _cachedRepPassengers < 0 ||
                                    passengers != _cachedRepPassengers ||
                                    !incidents.Equals(_cachedRepIncidents) ||
                                    _completedRouteEarly != _cachedRepRouteCompleted ||
                                    !eventDelta.Equals(_cachedRepEventDelta);
                bool redZoneDue = inRedZone && (now - _lastRepRedZoneEvalTime) >= 0.5f;

                if (!stateChanged && !redZoneDue)
                {
                    return _cachedLiveReputationDelta;
                }

                _cachedRepPassengers = passengers;
                _cachedRepIncidents = incidents;
                _cachedRepRouteCompleted = _completedRouteEarly;
                _cachedRepEventDelta = eventDelta;
                if (inRedZone)
                {
                    _lastRepRedZoneEvalTime = now;
                }

                double redZoneSeconds = _stressMeter != null ? _stressMeter.RedZoneSeconds : 0.0;
                double remainingGameMinutes = _shiftClock != null ? _shiftClock.RemainingGameMinutes : 0.0;
                double totalShiftGameMinutes = _shiftClock != null ? _shiftClock.Schedule.DurationGameMinutes : 0.0;

                var inputs = new ReputationInputs(
                    passengers,
                    PassengerObjective,
                    incidents,
                    redZoneSeconds,
                    eventDelta,
                    routeCompleted: _completedRouteEarly,
                    remainingGameMinutes: remainingGameMinutes,
                    totalShiftGameMinutes: totalShiftGameMinutes);

                _cachedLiveReputationDelta = ReputationEngine.EvaluateInProgressDelta(inputs, _gameplayTuning);
                return _cachedLiveReputationDelta;
            }
        }

        /// <summary>Indica si hay pasajeros a bordo que deban bajar en la siguiente parada esperada.</summary>
        public bool HasPassengersAlightingAtNextStop() =>
            _passengerLedger != null &&
            _passengerLedger.CountAlightingAt(NextExpectedStopIndex, includeOverdue: true, isReturnClosure: IsNextStopReturnClosure) > 0;

        /// <summary>Límite de velocidad base de la vía actual sin bonificación ni evento en km/h.</summary>
        public float CurrentBaseRoadSpeedLimitKmh => _currentBaseRoadSpeedLimitKmh;

        /// <summary>Límite de velocidad efectivo de la vía actual en km/h.</summary>
        public float CurrentRoadSpeedLimitKmh { get; private set; }

        /// <summary>Indica si el limitador de velocidad electrónico está activo.</summary>
        public bool IsSpeedLimiterEnabled { get; private set; } = true;

        /// <summary>Indica si el autobús está excediendo actualmente el límite de velocidad de la vía.</summary>
        public bool IsCurrentlySpeeding { get; private set; }

        /// <summary>Segundos transcurridos desde que el autobús salió de la última zona de parada.</summary>
        public float SecondsSinceLeftStop { get; private set; }

        /// <summary>Indica si el autobús se encuentra actualmente dentro de alguna zona de parada.</summary>
        public bool IsBusInAnyStopZone => _activeStopTrigger != null;

        /// <summary>Indica si el piloto de parada solicitada debe mostrarse activo en el HUD.</summary>
        public bool IsStopRequestedActive => !IsBusInAnyStopZone && SecondsSinceLeftStop >= 2.0f && HasPassengersAlightingAtNextStop();

        /// <summary>Alterna el estado del limitador de velocidad y lo sincroniza con el autobús.</summary>
        public void ToggleSpeedLimiter()
        {
            IsSpeedLimiterEnabled = !IsSpeedLimiterEnabled;
            if (_busController != null)
            {
                _busController.SpeedLimiterEnabled = IsSpeedLimiterEnabled;
            }
        }

        /// <summary>Controlador de puertas enlazado.</summary>
        public BusDoorController DoorController => _doorController;

        /// <summary>Componente de dinámica de ocupación enlazado.</summary>
        public BusOccupancyDynamics OccupancyDynamics => _occupancyDynamics;

        /// <summary>Lector de entrada enlazado.</summary>
        public BusInputReader InputReader => _inputReader;

        /// <summary>Monitor de colisiones enlazado.</summary>
        public BusCollisionMonitor CollisionMonitor => _collisionMonitor;

        /// <summary>Visualizador de cosméticos enlazado.</summary>
        public BusCosmeticsVisualizer CosmeticsVisualizer => _cosmeticsVisualizer;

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

        /// <summary>Evento emitido cuando cambia el estado de estrés del conductor.</summary>
        public event Action<StressSnapshot> OnStressChanged;

        /// <summary>Evento emitido cuando cambia el estado de enfriamiento del claxon.</summary>
        public event Action<HornSnapshot> OnHornStateChanged;

        /// <summary>Evento emitido cuando el claxon se activa con éxito durante el turno.</summary>
        public event Action OnHornTriggered;

        /// <summary>Evento emitido al resolverse el evento diario activo de la jornada.</summary>
        public event Action<DailyEventDefinition> OnDailyEventSelected;

        /// <summary>Evento emitido al calcularse los ingresos económicos al terminar o abandonar el turno.</summary>
        public event Action<ShiftEarningsResult> OnShiftEarningsCalculated;

        /// <summary>Evento emitido justo antes de teletransportar el autobús a la última parada o inicio.</summary>
        public event Action<Vector3, RepositionTarget> OnBusRepositioned;

        /// <summary>Se dispara cuando el autobús supera la distancia máxima permitida y es devuelto automáticamente a la zona de juego.</summary>
        public event Action OnBusReturnedToPlayArea;

        /// <summary>Indica si el autobús se encuentra entre 3 y 5 longitudes de autobús de la trayectoria principal.</summary>
        public bool IsApproachingPlayAreaBoundary { get; private set; }

        private void Awake()
        {
            if (!_isInitialized)
            {
                Initialize();
            }
        }

        private void Start()
        {
            if (_busController != null && !_hasInitialSpawnPose)
            {
                _initialSpawnPosition = _busController.transform.position;
                _initialSpawnRotation = _busController.transform.rotation;
                _hasInitialSpawnPose = true;
            }

            RegisterAllStopTriggers();

            if (_autoStartShift && !IsShiftActive && !IsShiftFinished)
            {
                StartShift();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeSubsystemEvents();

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
        public void Initialize(
            TuningProfile profile = null,
            int? seed = null,
            double? initialReputation = null,
            int? comfortUpgradeLevel = null,
            int? hornUpgradeLevel = null,
            string dailyEventId = null,
            EconomyProfile economyProfile = null,
            CareerState careerState = null)
        {
            UnsubscribeSubsystemEvents();

            if (profile != null)
            {
                _tuningProfile = profile;
            }

            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            // Arranque directo en una escena de conducción sin pasar por el menú:
            // se crea el manager persistente y se recupera el último perfil guardado.
            if (_careerManager == null && Application.isPlaying && careerState == null)
            {
                var managerGo = new GameObject("CareerManager");
                _careerManager = managerGo.AddComponent<CareerManager>();
            }

            if (_careerManager != null && !_careerManager.HasActiveCareer && careerState == null)
            {
                _careerManager.LoadMostRecentProfile();
            }

            _boundCareer = careerState ?? (_careerManager != null ? _careerManager.ActiveCareer : null);

            if (seed.HasValue)
            {
                _daySeed = seed.Value;
            }
            else if (_boundCareer != null)
            {
                _daySeed = _boundCareer.GetCurrentDaySeed();
            }

            if (initialReputation.HasValue)
            {
                _initialReputation = initialReputation.Value;
            }
            else if (_boundCareer != null)
            {
                _initialReputation = _boundCareer.CurrentReputation;
            }

            _gameplayTuning = TuningProfile.ResolveTuning(_tuningProfile);

            EconomyProfile effectiveEconomyProfile = economyProfile ?? _boundCareer?.Economy;
            if (effectiveEconomyProfile != null)
            {
                _economyProfile = effectiveEconomyProfile;
                _hasInjectedEconomyProfile = true;
            }

            if (_economyProfile != null && _hasInjectedEconomyProfile)
            {
                if (comfortUpgradeLevel.HasValue)
                {
                    _economyProfile.Upgrades.SetLevel(UpgradeCategory.Comfort, comfortUpgradeLevel.Value);
                }

                if (hornUpgradeLevel.HasValue)
                {
                    _economyProfile.Upgrades.SetLevel(UpgradeCategory.Horn, hornUpgradeLevel.Value);
                }

                SyncStateFromEconomyProfile();
            }
            else
            {
                if (comfortUpgradeLevel.HasValue)
                {
                    _comfortUpgradeLevel = comfortUpgradeLevel.Value;
                }

                if (hornUpgradeLevel.HasValue)
                {
                    _hornUpgradeLevel = hornUpgradeLevel.Value;
                }

                _handlingUpgradeLevel = Mathf.Clamp(_handlingUpgradeLevel, 0, _gameplayTuning.Economy.MaxUpgradeLevel);
                _speedUpgradeLevel = Mathf.Clamp(_speedUpgradeLevel, 0, _gameplayTuning.Economy.MaxUpgradeLevel);
                _accelerationUpgradeLevel = Mathf.Clamp(_accelerationUpgradeLevel, 0, _gameplayTuning.Economy.MaxUpgradeLevel);
                _doorsUpgradeLevel = Mathf.Clamp(_doorsUpgradeLevel, 0, _gameplayTuning.Economy.MaxUpgradeLevel);
                _comfortUpgradeLevel = Mathf.Clamp(_comfortUpgradeLevel, 0, _gameplayTuning.Stress.MaxComfortLevel);
                _hornUpgradeLevel = Mathf.Clamp(_hornUpgradeLevel, 0, _gameplayTuning.Horn.MaxHornUpgradeLevel);

                _economyProfile = BuildDefaultEconomyProfile();
                SyncStateFromEconomyProfile();
            }

            _activeUpgradeModifiers = _economyProfile.GetAppliedModifiers();
            LastEarningsResult = default;
            _hasEarningsResult = false;

            if (dailyEventId != null)
            {
                _overrideDailyEventId = dailyEventId;
            }

            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();
            string requestedEventId = dailyEventId ?? _overrideDailyEventId;
            if (!string.IsNullOrWhiteSpace(requestedEventId) &&
                catalog.TryGetById(requestedEventId, out DailyEventDefinition overriddenEvent))
            {
                _activeDailyEvent = overriddenEvent;
            }
            else
            {
                _activeDailyEvent = catalog.SelectForDay(_daySeed);
            }

            ShiftSchedule activeSchedule;
            if (_overrideShiftStartMinutes >= 0)
            {
                GameTime startTime = GameTime.FromTotalMinutes(_overrideShiftStartMinutes);
                GameTime endTime = startTime.PlusMinutes(_gameplayTuning.Shift.DurationGameMinutes);
                activeSchedule = new ShiftSchedule(startTime, endTime);
            }
            else if (_useVariableShiftSchedule)
            {
                activeSchedule = ShiftSchedule.SelectVariableScheduleForDay(_daySeed, _gameplayTuning.Shift);
            }
            else
            {
                activeSchedule = ShiftSchedule.FromTuning(_gameplayTuning.Shift);
            }

            ShiftScheduleModifiers scheduleModifiers = ShiftScheduleModifiers.ForSchedule(activeSchedule);

            _route = RouteDefinition.CreateLineaCampus();
            _spawnPlan = PassengerSpawnPlanner.Create(
                _route,
                _gameplayTuning.Passengers,
                _daySeed,
                ActiveDailyEvent.PassengerDemandMultiplier * scheduleModifiers.PassengerDemandMultiplier);
            _passengerLedger = new PassengerLedger(_spawnPlan, _gameplayTuning.Passengers);

            _shiftClock = new ShiftClock(activeSchedule, _gameplayTuning.Shift.GameMinutesPerRealSecond);
            _hasReachedReturnLeg = false;
            _completedRouteEarly = false;
            _returnClosureAwaitingFinish = false;
            _returnClosureDwellSeconds = 0f;
            _lastPassedStopIndex = -1;
            _lastPassedStopTransform = null;
            _lastPassedStopTrigger = null;
            GoodStopsCount = 0;
            LastShiftStarsEarned = 0;
            _stopEvaluationService = new StopEvaluationService(_gameplayTuning.Stops);
            _incidentLog = new IncidentLog();
            _reputationEngine = new ReputationEngine(_gameplayTuning);
            _stressMeter = new StressMeter(_gameplayTuning.Stress, _activeUpgradeModifiers.ComfortLevel);
            _hornCooldown = new HornCooldown(_gameplayTuning.Horn, _activeUpgradeModifiers.HornLevel);
            CurrentReputation = _initialReputation;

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

            if (_inputReader == null)
            {
                if (_busController != null)
                {
                    _inputReader = _busController.InputReader != null
                        ? _busController.InputReader
                        : _busController.GetComponent<BusInputReader>();
                }

                if (_inputReader == null)
                {
                    _inputReader = FindAnyObjectByType<BusInputReader>();
                }
            }

            if (_collisionMonitor == null)
            {
                if (_busController != null)
                {
                    _collisionMonitor = _busController.GetComponent<BusCollisionMonitor>();
                }

                if (_collisionMonitor == null)
                {
                    _collisionMonitor = FindAnyObjectByType<BusCollisionMonitor>();
                }
            }

            if (_cosmeticsVisualizer == null)
            {
                if (_busController != null)
                {
                    _cosmeticsVisualizer = _busController.GetComponent<BusCosmeticsVisualizer>();
                }

                if (_cosmeticsVisualizer == null)
                {
                    _cosmeticsVisualizer = FindAnyObjectByType<BusCosmeticsVisualizer>();
                }
            }

            ApplyUpgradesAndCosmeticsToScene();
            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }
            if (_careerManager != null)
            {
                _careerManager.ApplySettingsToScene(_inputReader, _cameraFollow);
            }

            if (_trafficNetworkAsset == null)
            {
                TrafficNetworkSceneAnchor networkAnchor = FindAnyObjectByType<TrafficNetworkSceneAnchor>(FindObjectsInactive.Include);
                if (networkAnchor != null)
                {
                    _trafficNetworkAsset = networkAnchor.NetworkAsset;
                }
            }

            float fallbackSpeedLimit = _gameplayTuning != null ? (float)_gameplayTuning.Shift.SpeedingLimitKmh : 50f;
            IReadOnlyList<TrafficLaneDefinition> lanes = _trafficNetworkAsset != null
                ? _trafficNetworkAsset.ToCoreGraph().Lanes
                : Array.Empty<TrafficLaneDefinition>();
            _roadSpeedLimitResolver = new BusRoadSpeedLimitResolver(
                lanes,
                fallbackSpeedLimit,
                BusRoadSpeedLimitResolver.DefaultBusSpeedBonusKmh);
            _speedLimitTracker = new SpeedLimitComplianceTracker();

            IsSpeedLimiterEnabled = true;
            IsCurrentlySpeeding = false;
            SecondsSinceLeftStop = 0f;
            _speedingTimer = 0f;
            _currentBaseRoadSpeedLimitKmh = fallbackSpeedLimit;
            CurrentRoadSpeedLimitKmh = BusRoadSpeedLimitResolver.ComputeEffectiveBusLimitKmh(
                fallbackSpeedLimit,
                (float)ActiveDailyEvent.SpeedLimitOffsetKmh,
                BusRoadSpeedLimitResolver.DefaultBusSpeedBonusKmh);

            if (_busController != null)
            {
                ResolveCurrentRoadSpeedLimitInternal(force: true);
                _busController.SpeedLimiterEnabled = true;
                _busController.SpeedLimiterTargetKmh = CurrentRoadSpeedLimitKmh;
            }

            SubscribeSubsystemEvents();

            _isInitialized = true;
            OnDailyEventSelected?.Invoke(ActiveDailyEvent);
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
                IsSpeedLimiterEnabled = true;
                IsCurrentlySpeeding = false;
                SecondsSinceLeftStop = 0f;
                _speedingTimer = 0f;
                _speedLimitTracker?.Reset();
                ResolveCurrentRoadSpeedLimitInternal(force: true);
                if (_busController != null)
                {
                    _busController.SpeedLimiterEnabled = true;
                    _busController.SpeedLimiterTargetKmh = CurrentRoadSpeedLimitKmh;
                }

                _shiftClock.Start();
                StartShiftMusic();
                OnShiftStarted?.Invoke(_shiftClock.Snapshot);
            }
        }

        private void StartShiftMusic()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            bool isEveningOrNight = ActiveSchedule.Start.Hours >= 17;
            AudioClip clipToPlay = isEveningOrNight && _eveningShiftMusicClip != null
                ? _eveningShiftMusicClip
                : _shiftMusicClip;
            if (clipToPlay == null)
            {
                return;
            }

            float baseVolume = isEveningOrNight && _eveningShiftMusicClip != null
                ? _eveningShiftMusicVolume
                : _shiftMusicVolume;

            if (_shiftMusicSource == null)
            {
                _shiftMusicSource = gameObject.AddComponent<AudioSource>();
                _shiftMusicSource.playOnAwake = false;
                _shiftMusicSource.loop = true;
                _shiftMusicSource.spatialBlend = 0f;
            }

            _shiftMusicSource.clip = clipToPlay;
            _shiftMusicSource.volume = baseVolume * CareerManager.ActiveMusicVolume;
            _shiftMusicSource.pitch = 1f;
            if (!_shiftMusicSource.isPlaying)
            {
                _shiftMusicSource.Play();
            }
        }

        private float GetActiveShiftMusicBaseVolume()
        {
            bool isEveningOrNight = ActiveSchedule.Start.Hours >= 17;
            return isEveningOrNight && _eveningShiftMusicClip != null
                ? _eveningShiftMusicVolume
                : _shiftMusicVolume;
        }

        private void StopShiftMusic()
        {
            if (_shiftMusicSource != null)
            {
                if (_shiftMusicSource.isPlaying)
                {
                    _shiftMusicSource.Stop();
                }

                _shiftMusicSource.pitch = 1f;
            }
        }

        /// <summary>
        /// Aplica la penalización por abandonar el turno voluntariamente (REP-10)
        /// y liquida los ingresos a 0 € (ECO-03).
        /// </summary>
        public void AbandonShift()
        {
            if (_reputationEngine != null)
            {
                CurrentReputation = _reputationEngine.ApplyAbandonPenalty(CurrentReputation);
            }

            if (_economyProfile != null && _shiftClock != null && _passengerLedger != null)
            {
                ShiftEarningsInputs earningsInputs = ShiftEarningsInputs.FromScheduleAndSummary(
                    _shiftClock.Schedule,
                    CurrentReputation,
                    _passengerLedger.GetSummary(),
                    isAbandoned: true);
                LastEarningsResult = _economyProfile.ApplyShiftEarnings(earningsInputs);
                _hasEarningsResult = true;
                OnShiftEarningsCalculated?.Invoke(LastEarningsResult);
            }

            if (_boundCareer != null)
            {
                int transported = _passengerLedger != null ? _passengerLedger.TotalTransported : 0;
                int objective = _passengerLedger != null ? _passengerLedger.Objective : 0;
                int incidentsCount = _incidentLog != null ? _incidentLog.Tally.TotalIncidents : 0;

                _boundCareer.RecordAbandonedShift(
                    CurrentReputation,
                    ActiveDailyEvent,
                    transported,
                    objective,
                    incidentsCount);

                if (_careerManager != null && ReferenceEquals(_careerManager.ActiveCareer, _boundCareer))
                {
                    _careerManager.SaveActiveCareer();
                }
            }
        }

        /// <summary>
        /// Intenta accionar el claxon durante el turno activo, aplicando su cooldown y subida de estrés.
        /// </summary>
        public bool TryTriggerHorn()
        {
            if (!IsShiftActive || _hornCooldown == null)
            {
                return false;
            }

            if (!_hornCooldown.TryHonk())
            {
                return false;
            }

            _stressMeter?.ApplyHorn();
            OnHornTriggered?.Invoke();
            return true;
        }

        /// <summary>
        /// Registra una colisión vehicular en el historial de incidentes y aplica el estrés correspondiente.
        /// </summary>
        public void RecordCollision(string details = "Colisión vehicular")
        {
            if (!IsShiftActive)
            {
                return;
            }

            _incidentLog?.Record(IncidentKind.Collision, CurrentStopIndex, details);
            _stressMeter?.ApplyCollision();
        }

        /// <summary>
        /// Registra un atropello de peatón en el historial de incidentes y aplica el estrés correspondiente.
        /// </summary>
        public void RecordPedestrianRunOver(string details = "Atropello de peatón")
        {
            if (!IsShiftActive)
            {
                return;
            }

            _incidentLog?.Record(IncidentKind.PedestrianRunOver, CurrentStopIndex, details);
            _stressMeter?.ApplyPedestrianRunOver();
            PlayRunOverAudio();
        }

        private void PlayRunOverAudio()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float sfxScale = CareerManager.ActiveSfxVolume;

            if (_runOverClip != null)
            {
                if (_runOverAudioSource == null)
                {
                    _runOverAudioSource = gameObject.AddComponent<AudioSource>();
                    _runOverAudioSource.playOnAwake = false;
                    _runOverAudioSource.loop = false;
                    _runOverAudioSource.spatialBlend = 0.25f;
                }

                _runOverAudioSource.PlayOneShot(_runOverClip, _runOverVolume * sfxScale);
            }

            AudioClip screamClip = _maleScreamClip != null && _femaleScreamClip != null
                ? (UnityEngine.Random.value < 0.5f ? _maleScreamClip : _femaleScreamClip)
                : (_maleScreamClip != null ? _maleScreamClip : _femaleScreamClip);

            if (screamClip != null)
            {
                if (_screamAudioSource == null)
                {
                    _screamAudioSource = gameObject.AddComponent<AudioSource>();
                    _screamAudioSource.playOnAwake = false;
                    _screamAudioSource.loop = false;
                    _screamAudioSource.spatialBlend = 0.25f;
                }

                double delay = _runOverClip != null ? _runOverClip.length : 0.0;
                _screamAudioSource.clip = screamClip;
                _screamAudioSource.volume = _screamVolume * sfxScale;
                _screamAudioSource.PlayScheduled(AudioSettings.dspTime + delay);
            }
        }

        /// <summary>
        /// Busca y registra todos los componentes <see cref="StopZoneTrigger"/> presentes en la escena.
        /// </summary>
        public void RegisterAllStopTriggers()
        {
            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>();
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
            bool isReturnClosure = _hasReachedReturnLeg && stopIndex == 0;

            // Actualizar evidencia de detención dentro de zona y bordillo
            double speedKmh = _busController != null ? _busController.CurrentSpeedKmh : 0.0;
            _stopEvaluationService?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
            _stopEvaluationService?.DoorsOpened(insideZone: true, nearCurb: nearCurb);

            // Prohibición con vehículo en marcha: Los pasajeros SOLO pueden subir o bajar si <= 1.0 km/h y puertas abiertas
            if (!CanExchangePassengers)
            {
                return;
            }

            if (_passengerLedger.CountAlightingAt(stopIndex, includeOverdue: true, isReturnClosure: isReturnClosure) > 0)
            {
                AlightingResult alightResult = _passengerLedger.Alight(stopIndex, includeOverdue: true, isReturnClosure: isReturnClosure);
                OnPassengersAlighted?.Invoke(stopIndex, alightResult);
            }

            if (!isReturnClosure)
            {
                BoardingResult boardResult = _passengerLedger.Board(stopIndex, doorsOpen: true);
                OnPassengersBoarded?.Invoke(stopIndex, boardResult);
            }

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
                _returnClosureDwellSeconds = 0f;
                return;
            }

            int stopIndex = _activeStopTrigger.StopIndex;
            bool isReturnClosure = _hasReachedReturnLeg && stopIndex == 0;
            float doorFlowMultiplier = _isInitialized && _activeUpgradeModifiers.DoorFlowDurationMultiplier > 0.0
                ? (float)_activeUpgradeModifiers.DoorFlowDurationMultiplier
                : 1f;

            float alightingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.AlightingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.AlightingSecondsPerPassenger
                : 0.8f) * doorFlowMultiplier;

            float boardingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.BoardingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.BoardingSecondsPerPassenger
                : 1.0f) * doorFlowMultiplier;

            // 1. Cola de bajada de pasajeros (puerta trasera)
            if (_passengerLedger.CountAlightingAt(stopIndex, includeOverdue: true, isReturnClosure: isReturnClosure) > 0)
            {
                _alightingTimer += deltaTime;
                if (_alightingTimer >= alightingInterval)
                {
                    _alightingTimer = 0f;
                    if (_passengerLedger.AlightOne(stopIndex, includeOverdue: true, isReturnClosure: isReturnClosure))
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
            if (!isReturnClosure && _passengerLedger.WaitingCountAt(stopIndex) > 0 && _passengerLedger.OnBoardCount < _passengerLedger.Capacity)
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

            if (isReturnClosure && !_completedRouteEarly)
            {
                if (_passengerLedger.OnBoardCount == 0)
                {
                    _returnClosureAwaitingFinish = true;
                    _returnClosureDwellSeconds += deltaTime;
                    if (_returnClosureDwellSeconds >= 1.0f)
                    {
                        CompleteReturnClosure();
                    }
                }
                else
                {
                    _returnClosureAwaitingFinish = false;
                    _returnClosureDwellSeconds = 0f;
                }
            }
        }

        private void Update()
        {
            if (_shiftMusicSource != null && _shiftMusicSource.isPlaying)
            {
                float pauseDuck = Time.timeScale <= 0.001f ? 0.4f : 1f;
                _shiftMusicSource.volume = GetActiveShiftMusicBaseVolume() * CareerManager.ActiveMusicVolume * pauseDuck;

                double remainingMinutes = _shiftClock != null ? _shiftClock.Snapshot.RemainingGameMinutes : 0.0;
                bool inLast10Min = IsShiftActive && remainingMinutes > 0.0 && remainingMinutes <= 10.0;
                bool inLastHour = IsShiftActive && remainingMinutes > 0.0 && remainingMinutes <= 60.0;
                float targetPitch = inLast10Min
                    ? _last10MinMusicPitch
                    : (inLastHour ? _lastHourMusicPitch : 1f);
                _shiftMusicSource.pitch = Mathf.MoveTowards(_shiftMusicSource.pitch, targetPitch, Time.deltaTime * 0.25f);
            }

            if (!IsShiftActive)
            {
                IsApproachingPlayAreaBoundary = false;
                if (!IsShiftFinished)
                {
                    ResolveCurrentRoadSpeedLimit();
                }

                return;
            }

            _shiftClock.Advance(Time.deltaTime);
            _hornCooldown?.Advance(Time.deltaTime);

            if (_activeStopTrigger != null && _stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                double currentSpeed = _busController != null ? _busController.CurrentSpeedKmh : 0.0;
                bool areDoorsOpen = _doorController != null && _doorController.AreDoorsOpen;
                _stopEvaluationService.UpdateInsideZone(currentSpeed, _isNearCurb, areDoorsOpen, passengersAlighting: false);
            }

            UpdatePassengerExchange(Time.deltaTime);
            UpdatePlayAreaBoundaryGuard(Time.deltaTime);

            if (IsBusInAnyStopZone)
            {
                SecondsSinceLeftStop = 0f;
            }
            else
            {
                SecondsSinceLeftStop += Time.deltaTime;
            }

            IsCurrentlySpeeding = false;
            if (_busController != null && _gameplayTuning != null)
            {
                ResolveCurrentRoadSpeedLimit();

                double speedKmh = _busController.CurrentSpeedKmh;
                bool isSpeeding = _speedLimitTracker != null
                    ? _speedLimitTracker.Evaluate(speedKmh, CurrentRoadSpeedLimitKmh, Time.deltaTime)
                    : speedKmh > EffectiveSpeedingLimitKmh;

                IsCurrentlySpeeding = isSpeeding;
                if (isSpeeding)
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

            _stressMeter?.Advance(Time.deltaTime, IsCurrentlySpeeding);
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
                _returnClosureDwellSeconds = 0f;

                if (IsShiftActive &&
                    !_completedRouteEarly &&
                    _activeStopTrigger != null &&
                    _hasReachedReturnLeg &&
                    _activeStopTrigger.StopIndex == 0 &&
                    _passengerLedger != null &&
                    _passengerLedger.OnBoardCount == 0)
                {
                    CompleteReturnClosure();
                }
            }
        }

        private void CompleteReturnClosure()
        {
            if (_completedRouteEarly || !IsShiftActive)
            {
                return;
            }

            _returnClosureAwaitingFinish = false;

            if (_stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                StopVisitResult visitResult = _stopEvaluationService.ExitStop();
                _incidentLog?.RecordStopVisit(visitResult);
                if (visitResult.IsGood)
                {
                    GoodStopsCount++;
                    _stressMeter?.ApplyGoodStop();
                }

                OnStopVisitCompleted?.Invoke(visitResult);
            }

            _completedRouteEarly = true;
            _shiftClock?.CompleteEarly();
        }

        private void HandleBusEntered(StopZoneTrigger trigger, BusController bus)
        {
            if (trigger == null || trigger.StopIndex != NextExpectedStopIndex)
            {
                return;
            }

            _activeStopTrigger = trigger;
            _isNearCurb = trigger.EvaluateNearCurb(bus != null ? bus.transform : null);

            int stopIndex = trigger.StopIndex;
            if (stopIndex >= OutboundEndStopIndex)
            {
                _hasReachedReturnLeg = true;
            }

            bool isReturnClosure = _hasReachedReturnLeg && stopIndex == 0;
            bool waiting = !isReturnClosure && _passengerLedger.WaitingCountAt(stopIndex) > 0;
            bool forStop = _passengerLedger.CountAlightingAt(stopIndex, includeOverdue: true, isReturnClosure: isReturnClosure) > 0;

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
            if (trigger == null || trigger != _activeStopTrigger || trigger.StopIndex != NextExpectedStopIndex)
            {
                return;
            }

            if (trigger.StopIndex >= OutboundEndStopIndex)
            {
                _hasReachedReturnLeg = true;
            }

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
            if (trigger == null || trigger != _activeStopTrigger || trigger.StopIndex != NextExpectedStopIndex)
            {
                if (trigger != null && _activeStopTrigger == trigger)
                {
                    _activeStopTrigger = null;
                    _isNearCurb = false;
                }
                return;
            }

            _alightingTimer = 0f;
            _boardingTimer = 0f;
            _returnClosureAwaitingFinish = false;
            _returnClosureDwellSeconds = 0f;

            if (trigger.StopIndex >= OutboundEndStopIndex)
            {
                _hasReachedReturnLeg = true;
            }

            if (_stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                bool doorsOpen = _doorController != null && _doorController.AreDoorsOpen;
                if (doorsOpen)
                {
                    _stopEvaluationService.Departure(doorsOpen: true, passengersAlighting: false);
                }

                StopVisitResult visitResult = _stopEvaluationService.ExitStop();
                _incidentLog.RecordStopVisit(visitResult);
                if (visitResult.IsGood)
                {
                    GoodStopsCount++;
                    _stressMeter?.ApplyGoodStop();
                }
                OnStopVisitCompleted?.Invoke(visitResult);
            }

            _lastPassedStopIndex = trigger.StopIndex;
            _lastPassedStopTransform = trigger.transform;
            _lastPassedStopTrigger = trigger;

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
                _incidentLog.Tally,
                RedZoneStressSeconds,
                ActiveDailyEvent.ReputationDelta,
                routeCompleted: _completedRouteEarly,
                remainingGameMinutes: _shiftClock.RemainingGameMinutes,
                totalShiftGameMinutes: _shiftClock.Schedule.DurationGameMinutes);

            LastShiftStarsEarned = ShiftStarRatingCalculator.CalculateStars(
                _completedRouteEarly,
                _shiftClock.RemainingGameMinutes,
                _shiftClock.Schedule.DurationGameMinutes);

            FinalEvaluation = _reputationEngine.Evaluate(CurrentReputation, inputs);
            CurrentReputation = FinalEvaluation.NewReputation;

            if (_economyProfile != null && _shiftClock != null && _passengerLedger != null)
            {
                ShiftEarningsInputs earningsInputs = ShiftEarningsInputs.FromScheduleAndSummary(
                    _shiftClock.Schedule,
                    CurrentReputation,
                    _passengerLedger.GetSummary(),
                    isAbandoned: false);
                LastEarningsResult = _economyProfile.ApplyShiftEarnings(earningsInputs);
                _hasEarningsResult = true;
                OnShiftEarningsCalculated?.Invoke(LastEarningsResult);
            }

            if (_boundCareer != null)
            {
                var achievementCtx = new AchievementShiftContext(
                    routeCompleted: _completedRouteEarly,
                    collisions: _incidentLog.Tally.Collisions,
                    pedestrianRunOvers: _incidentLog.Tally.PedestrianRunOvers,
                    anyStressIncrease: _stressMeter != null && _stressMeter.HasAnyStressIncrease,
                    goodStopsInShift: GoodStopsCount,
                    shiftCompleted: true);

                _boundCareer.RecordCompletedShift(
                    FinalEvaluation,
                    LastEarningsResult,
                    ActiveDailyEvent,
                    _passengerLedger.TotalTransported,
                    _passengerLedger.Objective,
                    _incidentLog.Tally.TotalIncidents,
                    applyEarningsToWallet: !ReferenceEquals(_boundCareer.Economy, _economyProfile),
                    achievementContext: achievementCtx,
                    starsEarned: LastShiftStarsEarned);

                if (_careerManager != null && ReferenceEquals(_careerManager.ActiveCareer, _boundCareer))
                {
                    _careerManager.SaveActiveCareer();
                }
            }

            StopShiftMusic();
            OnShiftFinished?.Invoke(FinalEvaluation);
        }

        /// <summary>
        /// Permite enlazar manualmente el perfil económico (ECO-01..ECO-12) y sincronizar mejoras y cosméticos.
        /// </summary>
        public void SetEconomyProfile(EconomyProfile economyProfile)
        {
            if (_economyProfile != null)
            {
                _economyProfile.ProfileChanged -= HandleEconomyProfileChanged;
            }

            _economyProfile = economyProfile;
            _hasInjectedEconomyProfile = economyProfile != null;

            if (_economyProfile == null)
            {
                return;
            }

            SyncStateFromEconomyProfile();
            _activeUpgradeModifiers = _economyProfile.GetAppliedModifiers();

            if (_isInitialized)
            {
                if (!IsShiftActive && !IsShiftFinished && _gameplayTuning != null)
                {
                    if (_stressMeter != null)
                    {
                        _stressMeter.StressChanged -= HandleStressChanged;
                    }
                    if (_hornCooldown != null)
                    {
                        _hornCooldown.StateChanged -= HandleHornStateChanged;
                    }

                    _stressMeter = new StressMeter(_gameplayTuning.Stress, _activeUpgradeModifiers.ComfortLevel);
                    _hornCooldown = new HornCooldown(_gameplayTuning.Horn, _activeUpgradeModifiers.HornLevel);
                    _stressMeter.StressChanged += HandleStressChanged;
                    _hornCooldown.StateChanged += HandleHornStateChanged;
                }

                ApplyUpgradesAndCosmeticsToScene();
                _economyProfile.ProfileChanged += HandleEconomyProfileChanged;
            }
        }

        /// <summary>
        /// Permite enlazar el visualizador de cosméticos del autobús manualmente.
        /// </summary>
        public void SetCosmeticsVisualizer(BusCosmeticsVisualizer visualizer)
        {
            _cosmeticsVisualizer = visualizer;
            if (_isInitialized && _cosmeticsVisualizer != null && _economyProfile != null)
            {
                _cosmeticsVisualizer.ApplyLoadout(_economyProfile.Cosmetics);
            }
        }

        /// <summary>
        /// Permite enlazar el BusController manualmente (útil en tests o inicialización procedural).
        /// </summary>
        public void SetBusController(BusController controller)
        {
            _busController = controller;
            if (_isInitialized)
            {
                ApplyUpgradesAndCosmeticsToScene();
            }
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
            if (_isInitialized && _occupancyDynamics != null)
            {
                _occupancyDynamics.SetUpgradeModifiers(_activeUpgradeModifiers);
            }
        }

        /// <summary>
        /// Permite enlazar el BusInputReader manualmente gestionando sus suscripciones.
        /// </summary>
        public void SetInputReader(BusInputReader inputReader)
        {
            if (_inputReader != null)
            {
                _inputReader.OnHornTriggered -= HandleInputHornTriggered;
                _inputReader.OnRepositionTriggered -= HandleInputRepositionTriggered;
                _inputReader.OnToggleSpeedLimiterTriggered -= ToggleSpeedLimiter;
            }

            _inputReader = inputReader;

            if (_inputReader != null)
            {
                _inputReader.OnHornTriggered += HandleInputHornTriggered;
                _inputReader.OnRepositionTriggered += HandleInputRepositionTriggered;
                _inputReader.OnToggleSpeedLimiterTriggered += ToggleSpeedLimiter;
            }
        }

        /// <summary>
        /// Permite enlazar el BusCollisionMonitor manualmente gestionando sus suscripciones.
        /// </summary>
        public void SetCollisionMonitor(BusCollisionMonitor collisionMonitor)
        {
            if (_collisionMonitor != null)
            {
                _collisionMonitor.OnObstacleCollision -= HandleObstacleCollision;
            }

            _collisionMonitor = collisionMonitor;

            if (_collisionMonitor != null)
            {
                _collisionMonitor.OnObstacleCollision += HandleObstacleCollision;
            }
        }

        private void SubscribeSubsystemEvents()
        {
            if (_shiftClock != null)
            {
                _shiftClock.Updated += HandleClockUpdated;
                _shiftClock.ShiftEnded += HandleClockFinished;
            }

            if (_stressMeter != null)
            {
                _stressMeter.StressChanged += HandleStressChanged;
            }

            if (_hornCooldown != null)
            {
                _hornCooldown.StateChanged += HandleHornStateChanged;
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged += HandleDoorStateChanged;
            }

            if (_inputReader != null)
            {
                _inputReader.OnHornTriggered += HandleInputHornTriggered;
                _inputReader.OnRepositionTriggered += HandleInputRepositionTriggered;
                _inputReader.OnToggleSpeedLimiterTriggered += ToggleSpeedLimiter;
            }

            if (_collisionMonitor != null)
            {
                _collisionMonitor.OnObstacleCollision += HandleObstacleCollision;
            }

            if (_economyProfile != null)
            {
                _economyProfile.ProfileChanged += HandleEconomyProfileChanged;
            }
        }

        private void UnsubscribeSubsystemEvents()
        {
            if (_shiftClock != null)
            {
                _shiftClock.Updated -= HandleClockUpdated;
                _shiftClock.ShiftEnded -= HandleClockFinished;
            }

            if (_stressMeter != null)
            {
                _stressMeter.StressChanged -= HandleStressChanged;
            }

            if (_hornCooldown != null)
            {
                _hornCooldown.StateChanged -= HandleHornStateChanged;
            }

            if (_doorController != null)
            {
                _doorController.OnDoorsStateChanged -= HandleDoorStateChanged;
            }

            if (_inputReader != null)
            {
                _inputReader.OnHornTriggered -= HandleInputHornTriggered;
                _inputReader.OnRepositionTriggered -= HandleInputRepositionTriggered;
                _inputReader.OnToggleSpeedLimiterTriggered -= ToggleSpeedLimiter;
            }

            if (_collisionMonitor != null)
            {
                _collisionMonitor.OnObstacleCollision -= HandleObstacleCollision;
            }

            if (_economyProfile != null)
            {
                _economyProfile.ProfileChanged -= HandleEconomyProfileChanged;
            }
        }

        private EconomyProfile BuildDefaultEconomyProfile()
        {
            var profile = new EconomyProfile(_gameplayTuning);
            if (_initialWalletBalance > 0.0)
            {
                profile.Wallet.RestoreState(_initialWalletBalance);
            }

            profile.Upgrades.RestoreLevels(new Dictionary<UpgradeCategory, int>
            {
                { UpgradeCategory.Handling, _handlingUpgradeLevel },
                { UpgradeCategory.Speed, _speedUpgradeLevel },
                { UpgradeCategory.Acceleration, _accelerationUpgradeLevel },
                { UpgradeCategory.Doors, _doorsUpgradeLevel },
                { UpgradeCategory.Comfort, _comfortUpgradeLevel },
                { UpgradeCategory.Horn, _hornUpgradeLevel }
            });

            var ownedCosmetics = new List<string>();
            var equippedCosmetics = new Dictionary<CosmeticCategory, string>();

            if (!string.IsNullOrWhiteSpace(_equippedPaintId) &&
                profile.Cosmetics.Catalog.TryGetById(_equippedPaintId, out CosmeticItemDefinition paintDef) &&
                paintDef.Category == CosmeticCategory.BusPaint)
            {
                ownedCosmetics.Add(paintDef.Id);
                equippedCosmetics[CosmeticCategory.BusPaint] = paintDef.Id;
            }

            if (!string.IsNullOrWhiteSpace(_equippedAccessoryId) &&
                profile.Cosmetics.Catalog.TryGetById(_equippedAccessoryId, out CosmeticItemDefinition accDef) &&
                accDef.Category == CosmeticCategory.BusAccessory)
            {
                ownedCosmetics.Add(accDef.Id);
                equippedCosmetics[CosmeticCategory.BusAccessory] = accDef.Id;
            }

            if (ownedCosmetics.Count > 0)
            {
                profile.Cosmetics.RestoreState(ownedCosmetics, equippedCosmetics);
            }

            return profile;
        }

        private void SyncStateFromEconomyProfile()
        {
            if (_economyProfile == null)
            {
                return;
            }

            _handlingUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Handling);
            _speedUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Speed);
            _accelerationUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Acceleration);
            _doorsUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Doors);
            _comfortUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Comfort);
            _hornUpgradeLevel = _economyProfile.Upgrades.GetLevel(UpgradeCategory.Horn);
            _equippedPaintId = _economyProfile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint);
            _equippedAccessoryId = _economyProfile.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory);
        }

        private void ApplyUpgradesAndCosmeticsToScene()
        {
            if (_occupancyDynamics != null)
            {
                _occupancyDynamics.SetUpgradeModifiers(_activeUpgradeModifiers);
            }
            else if (_busController != null)
            {
                _busController.ApplyUpgradeModifiers(
                    (float)_activeUpgradeModifiers.GetSteeringResponsivenessMultiplier(0.0),
                    (float)_activeUpgradeModifiers.GetTopSpeedMultiplier(0.0),
                    (float)_activeUpgradeModifiers.AccelerationMultiplier);
            }

            if (_cosmeticsVisualizer != null && _economyProfile != null)
            {
                _cosmeticsVisualizer.ApplyLoadout(_economyProfile.Cosmetics);
            }
        }

        private void HandleEconomyProfileChanged(EconomyProfileSnapshot _)
        {
            if (_economyProfile == null)
            {
                return;
            }

            SyncStateFromEconomyProfile();
            _activeUpgradeModifiers = _economyProfile.GetAppliedModifiers();
            ApplyUpgradesAndCosmeticsToScene();
        }

        private void HandleStressChanged(StressSnapshot snapshot) => OnStressChanged?.Invoke(snapshot);

        private void HandleHornStateChanged(HornSnapshot snapshot) => OnHornStateChanged?.Invoke(snapshot);

        private void HandleInputHornTriggered() => TryTriggerHorn();

        private void HandleInputRepositionTriggered()
        {
            if (_busController == null || !_busController.IsStuck)
            {
                return;
            }

            RepositionBusToLastStop();
        }

        /// <summary>
        /// Recoloca el autobús en el carril junto a la última parada superada (o en el spawn inicial si no hay ninguna),
        /// cerrando puertas e intercambios en curso, reseteando físicas y alineando la cámara al instante.
        /// </summary>
        public RepositionTarget RepositionBusToLastStop()
        {
            if (_doorController != null && (_doorController.AreDoorsOpen || _doorController.IsTransitioning))
            {
                _doorController.CloseDoors();
            }

            _alightingTimer = 0f;
            _boardingTimer = 0f;

            if (_stopEvaluationService != null && _stopEvaluationService.IsTracking)
            {
                _stopEvaluationService.ExitStop();
            }

            _activeStopTrigger = null;
            _isNearCurb = false;

            RepositionTarget target;
            Vector3 targetPos;
            Quaternion targetRot;

            if (TryResolveClosestGpsRoadPose(out Vector3 gpsRoadPos, out Quaternion gpsRoadRot))
            {
                float targetY = _hasInitialSpawnPose ? _initialSpawnPosition.y : gpsRoadPos.y + 0.49f;
                Vector3 rayOrigin = new Vector3(gpsRoadPos.x, gpsRoadPos.y + 5f, gpsRoadPos.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    targetY = hit.point.y + 0.49f;
                }

                targetPos = new Vector3(gpsRoadPos.x, targetY, gpsRoadPos.z);
                targetRot = gpsRoadRot;
                target = new RepositionTarget(_lastPassedStopIndex, isInitialSpawn: false);
            }
            else if (_lastPassedStopIndex >= 0 && _lastPassedStopTransform != null)
            {
                Vector3 basePos = _lastPassedStopTransform.position;
                if (_lastPassedStopTrigger != null && _lastPassedStopTrigger.CurbMarker != null)
                {
                    Vector3 curbPos = _lastPassedStopTrigger.CurbMarker.position;
                    basePos = new Vector3(curbPos.x, basePos.y, curbPos.z) - (_lastPassedStopTransform.right * 2.5f);
                }

                float targetY = _hasInitialSpawnPose ? _initialSpawnPosition.y : basePos.y + 0.49f;
                Vector3 rayOrigin = new Vector3(basePos.x, basePos.y + 5f, basePos.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    targetY = hit.point.y + 0.49f;
                }

                targetPos = new Vector3(basePos.x, targetY, basePos.z);
                targetRot = _lastPassedStopTransform.rotation;
                target = new RepositionTarget(_lastPassedStopIndex, isInitialSpawn: false);
            }
            else
            {
                if (!_hasInitialSpawnPose && _busController != null)
                {
                    _initialSpawnPosition = _busController.transform.position;
                    _initialSpawnRotation = _busController.transform.rotation;
                    _hasInitialSpawnPose = true;
                }

                targetPos = _initialSpawnPosition;
                targetRot = _initialSpawnRotation;
                target = new RepositionTarget(-1, isInitialSpawn: true);
            }

            OnBusRepositioned?.Invoke(targetPos, target);

            if (_busController != null)
            {
                _busController.TeleportAndResetPhysics(targetPos, targetRot);
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }
            if (_cameraFollow != null)
            {
                _cameraFollow.SnapToTarget();
            }

            return target;
        }

        private void UpdatePlayAreaBoundaryGuard(float deltaTime)
        {
            if (_busController == null || !IsShiftActive)
            {
                IsApproachingPlayAreaBoundary = false;
                return;
            }

            if (_outOfBoundsCooldown > 0f)
            {
                IsApproachingPlayAreaBoundary = false;
                _outOfBoundsCooldown = Mathf.Max(0f, _outOfBoundsCooldown - deltaTime);
                return;
            }

            _outOfBoundsCheckTimer += deltaTime;
            if (_outOfBoundsCheckTimer < OutOfBoundsCheckIntervalSeconds)
            {
                return;
            }

            _outOfBoundsCheckTimer = 0f;

            if (!TryGetSceneTrafficGraph(out TrafficNetworkGraph graph))
            {
                IsApproachingPlayAreaBoundary = false;
                return;
            }

            float busLength = ResolveBusLengthMeters();
            float warningDistanceMeters = WarningPlayAreaBusLengths * busLength;
            float maxDistanceMeters = MaxPlayAreaBusLengths * busLength;

            Vector3 busPos = _busController.transform.position;
            float distToCorridor = _repositionGpsPlanner.GetMinDistanceToMainCorridorXZ(
                graph,
                new TrafficPoint3(busPos.x, busPos.y, busPos.z));

            if (distToCorridor < float.MaxValue * 0.5f && distToCorridor > maxDistanceMeters)
            {
                IsApproachingPlayAreaBoundary = false;
                RepositionBusToLastStop();
                _outOfBoundsCooldown = OutOfBoundsCooldownSeconds;
                OnBusReturnedToPlayArea?.Invoke();
                return;
            }

            IsApproachingPlayAreaBoundary = distToCorridor < float.MaxValue * 0.5f &&
                                            distToCorridor >= warningDistanceMeters;
        }

        private float ResolveBusLengthMeters()
        {
            if (_cachedBusLengthMeters > 0f)
            {
                return _cachedBusLengthMeters;
            }

            if (_busController != null)
            {
                BoxCollider box = _busController.GetComponent<BoxCollider>();
                if (box != null && box.size.z > 0.1f)
                {
                    float scaledLength = box.size.z * Mathf.Abs(_busController.transform.lossyScale.z);
                    if (scaledLength >= 6f && scaledLength <= 18f)
                    {
                        _cachedBusLengthMeters = scaledLength;
                        return _cachedBusLengthMeters;
                    }
                }
            }

            _cachedBusLengthMeters = DefaultBusLengthMeters;
            return _cachedBusLengthMeters;
        }

        private bool TryGetSceneTrafficGraph(out TrafficNetworkGraph graph)
        {
            graph = null;
            if (_trafficAnchor == null)
            {
                TrafficNetworkSceneAnchor candidate = FindAnyObjectByType<TrafficNetworkSceneAnchor>();
                if (candidate != null && candidate.gameObject.scene == gameObject.scene)
                {
                    _trafficAnchor = candidate;
                }
            }

            if (_trafficAnchor == null || _trafficAnchor.gameObject.scene != gameObject.scene)
            {
                return false;
            }

            if (_cachedTrafficGraph == null)
            {
                _cachedTrafficGraph = _trafficAnchor.GetOrBuildGraph();
            }

            if (_cachedTrafficGraph == null || _cachedTrafficGraph.Lanes == null || _cachedTrafficGraph.Lanes.Count == 0)
            {
                return false;
            }

            graph = _cachedTrafficGraph;
            return true;
        }

        private bool TryResolveClosestGpsRoadPose(out Vector3 roadPos, out Quaternion roadRot)
        {
            roadPos = default;
            roadRot = Quaternion.identity;

            if (_busController == null || !TryGetSceneTrafficGraph(out TrafficNetworkGraph graph))
            {
                return false;
            }

            if (!TryResolveNextStopWorldPosition(out Vector3 nextStopPos))
            {
                return false;
            }

            Vector3 busPos = _busController.transform.position;
            if (!_repositionGpsPlanner.TryGetClosestRoadPoseAlongRoute(
                    graph,
                    new TrafficPoint3(busPos.x, busPos.y, busPos.z),
                    new TrafficPoint3(nextStopPos.x, nextStopPos.y, nextStopPos.z),
                    IsReturnLegActive,
                    out TrafficPoint3 closestRoad,
                    out TrafficPoint3 roadForward))
            {
                return false;
            }

            Vector3 forwardVec = new Vector3(roadForward.X, 0f, roadForward.Z);
            if (forwardVec.sqrMagnitude < 0.001f)
            {
                return false;
            }

            roadPos = new Vector3(closestRoad.X, closestRoad.Y, closestRoad.Z);
            roadRot = Quaternion.LookRotation(forwardVec.normalized, Vector3.up);
            return true;
        }

        private bool TryResolveNextStopWorldPosition(out Vector3 stopPos)
        {
            stopPos = default;
            if (_registeredTriggers.Count == 0)
            {
                RegisterAllStopTriggers();
            }

            int nextStopIndex = NextExpectedStopIndex;
            for (int i = 0; i < _registeredTriggers.Count; i++)
            {
                StopZoneTrigger trigger = _registeredTriggers[i];
                if (trigger != null && trigger.StopIndex == nextStopIndex)
                {
                    stopPos = trigger.transform.position;
                    return true;
                }
            }

            return false;
        }

        private void HandleObstacleCollision(string details) => RecordCollision(details);

        /// <summary>
        /// Permite enlazar el CareerManager manualmente.
        /// </summary>
        public void SetCareerManager(CareerManager careerManager)
        {
            _careerManager = careerManager;
        }

        /// <summary>
        /// Permite enlazar el TuningProfile manualmente.
        /// </summary>
        public void SetTuningProfile(TuningProfile profile)
        {
            _tuningProfile = profile;
        }

        /// <summary>
        /// Permite configurar manualmente el identificador de evento diario forzado.
        /// </summary>
        public void SetDailyEventOverride(string dailyEventId)
        {
            _overrideDailyEventId = dailyEventId;
        }

        /// <summary>
        /// Configura las opciones de horario variable/manual para pruebas.
        /// </summary>
        public void ConfigureScheduleForTest(bool useVariableSchedule, int overrideStartMinutes = -1)
        {
            _useVariableShiftSchedule = useVariableSchedule;
            _overrideShiftStartMinutes = overrideStartMinutes;
        }

        private void ResolveCurrentRoadSpeedLimit()
        {
            ResolveCurrentRoadSpeedLimitInternal(false);
        }

        private void ResolveCurrentRoadSpeedLimitInternal(bool force)
        {
            if (_busController == null || _roadSpeedLimitResolver == null)
            {
                return;
            }

            Vector3 busPos = _busController.transform.position;
            float now = Time.unscaledTime;
            if (!force && _hasResolvedSpeedLimitOnce)
            {
                Vector3 delta = busPos - _lastSpeedLimitResolvePos;
                if (delta.sqrMagnitude < 2.25f && (now - _lastSpeedLimitResolveTime) < 0.15f)
                {
                    return;
                }
            }

            _lastSpeedLimitResolvePos = busPos;
            _lastSpeedLimitResolveTime = now;
            _hasResolvedSpeedLimitOnce = true;

            Vector3 busFwd = _busController.transform.forward;
            RoadSpeedLimitSample limitSample = _roadSpeedLimitResolver.Resolve(
                busPos.x,
                busPos.z,
                busFwd.x,
                busFwd.z,
                (float)ActiveDailyEvent.SpeedLimitOffsetKmh,
                _currentBaseRoadSpeedLimitKmh);
            _currentBaseRoadSpeedLimitKmh = limitSample.BaseLimitKmh;
            CurrentRoadSpeedLimitKmh = limitSample.EffectiveLimitKmh;
            _busController.SpeedLimiterTargetKmh = CurrentRoadSpeedLimitKmh;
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
