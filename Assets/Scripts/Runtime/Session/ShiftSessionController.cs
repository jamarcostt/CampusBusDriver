using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.Tuning;
using CampusBusDriver.Runtime.UI;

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
        private double _greenStressGameMinutes;
        private double _calmDrivingReputationBonus;
        private double _lastCalmCheckElapsedGameMinutes;
        private int _cachedRepPassengers = -1;
        private IncidentTally _cachedRepIncidents;
        private bool _cachedRepRouteCompleted;
        private double _cachedRepEventDelta;
        private float _lastRepRedZoneEvalTime = float.NegativeInfinity;
        private CameraFollow _cameraFollow;

        private CoopRouteCoordinator _coopRouteCoordinator;
        private CoopPassengerCoordinator _coopPassengers;
        private CoopShiftBreakdown _lastCoopBreakdown;
        private bool _hasCoopBreakdown;
        private CoopPlayerRuntimeState _player1State;
        private CoopPlayerRuntimeState _player2State;
        private CoopPlayVariant _activeCoopVariant = CoopPlayVariant.None;
        private LanHudSyncDatagram _lanHudMirror;
        private bool _hasLanHudMirror;
        private bool _lanAuthoritativeFinish;
        private bool _hasLanAuthoritativeFinish;
        private bool _shiftAbandonedEventRaised;
        private LanShiftSynchronizer _lanSynchronizer;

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

        /// <summary>Rig cooperativo de la jornada, si se ha construido.</summary>
        public CoopRuntimeRig CoopRig { get; private set; }

        /// <summary>Variante cooperativa activa de la jornada.</summary>
        public CoopPlayVariant ActiveCoopVariant => _activeCoopVariant;

        /// <summary>Indica si la jornada activa se ejecuta por red local.</summary>
        public bool IsLanMode =>
            _activeCoopVariant == CoopPlayVariant.LanHost || _activeCoopVariant == CoopPlayVariant.LanClient;

        /// <summary>Indica si la jornada activa se ejecuta como cliente de red local.</summary>
        public bool IsLanClientMode => _activeCoopVariant == CoopPlayVariant.LanClient;

        /// <summary>Franja del jugador local en la sesion activa.</summary>
        public CoopPlayerSlot LocalPlayerSlot =>
            CoopRig != null ? CoopRig.LocalPlayerSlot : CoopPlayerSlot.Player1;

        /// <summary>Sincronizador LAN de la jornada, si existe.</summary>
        public LanShiftSynchronizer LanSynchronizer => _lanSynchronizer;

        /// <summary>Indica si se ha recibido el resumen autoritativo de jornada del host.</summary>
        public bool HasLanAuthoritativeFinish => _hasLanAuthoritativeFinish;

        /// <summary>Modo de juego efectivo de la jornada activa.</summary>
        public SessionPlayMode ActivePlayMode { get; private set; } = SessionPlayMode.SinglePlayer;

        /// <summary>Indica si la jornada activa se encuentra en modo cooperativo.</summary>
        public bool IsCooperativeMode => ActivePlayMode == SessionPlayMode.Cooperative && _coopRouteCoordinator != null;

        /// <summary>Coordinador de progreso ciclico de ambos jugadores cooperativos.</summary>
        public CoopRouteCoordinator CoopRoute => _coopRouteCoordinator;

        /// <summary>Coordinador de pasajeros compartidos de la jornada cooperativa.</summary>
        public CoopPassengerCoordinator CoopPassengers => _coopPassengers;

        /// <summary>Ultimo desglose cooperativo calculado al finalizar o abandonar la jornada.</summary>
        public CoopShiftBreakdown LastCoopBreakdown => _lastCoopBreakdown;

        /// <summary>Indica si ya se ha calculado un desglose cooperativo para la sesion.</summary>
        public bool HasCoopBreakdown => _hasCoopBreakdown;

        /// <summary>Etiqueta de paradas restantes (cooperativo por jugador, individual por ruta).</summary>
        public string RemainingStopsDisplayText
        {
            get
            {
                if (IsLanClientMode && _hasLanHudMirror)
                {
                    return $"P1: {_lanHudMirror.P1RemainingStops} | P2: {_lanHudMirror.P2RemainingStops}";
                }

                return IsCooperativeMode
                    ? (_coopRouteCoordinator != null ? _coopRouteCoordinator.FormatRemainingStopsLabel() : "P1: 0 | P2: 0")
                    : RemainingStopsCount.ToString();
            }
        }

        /// <summary>Cámara orbital enlazada a la sesión.</summary>
        public CameraFollow CameraFollow => _cameraFollow;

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
        public int TotalPassengersTransported
        {
            get
            {
                if (IsLanClientMode && _hasLanHudMirror)
                {
                    return _lanHudMirror.TotalTransported;
                }

                return IsCooperativeMode && _coopPassengers != null
                    ? _coopPassengers.GetTransportedFor(CoopPlayerSlot.Player1) + _coopPassengers.GetTransportedFor(CoopPlayerSlot.Player2)
                    : (_passengerLedger?.TotalTransported ?? 0);
            }
        }

        /// <summary>Objetivo de pasajeros de la jornada actual.</summary>
        public int PassengerObjective
        {
            get
            {
                if (IsLanClientMode && _hasLanHudMirror)
                {
                    return _lanHudMirror.Objective;
                }

                return IsCooperativeMode && _coopPassengers != null
                    ? _coopPassengers.Objective
                    : (_passengerLedger?.Objective ?? 0);
            }
        }

        /// <summary>Pasajeros en espera en la parada indicada segun el modo activo.</summary>
        public int GetWaitingCountAt(int stopIndex)
        {
            if (IsCooperativeMode && _coopPassengers != null)
            {
                return _coopPassengers.WaitingCountAt(stopIndex);
            }

            return _passengerLedger != null ? _passengerLedger.WaitingCountAt(stopIndex) : 0;
        }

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
                if (IsLanClientMode && _hasLanHudMirror)
                {
                    return _lanHudMirror.LiveReputationDelta;
                }

                if (_gameplayTuning == null)
                {
                    return 0.0;
                }

                if (IsCooperativeMode)
                {
                    return EvaluateCooperativeLiveReputationDelta();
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
                    totalShiftGameMinutes: totalShiftGameMinutes,
                    calmDrivingBonus: _calmDrivingReputationBonus);

                _cachedLiveReputationDelta = ReputationEngine.EvaluateInProgressDelta(inputs, _gameplayTuning);
                return _cachedLiveReputationDelta;
            }
        }

        private double EvaluateCooperativeLiveReputationDelta()
        {
            IncidentTally incidents = _incidentLog != null ? _incidentLog.Tally : default;
            double redZoneSeconds = 0.0;
            if (_player1State?.StressMeter != null)
            {
                redZoneSeconds += _player1State.StressMeter.RedZoneSeconds;
            }

            if (_player2State?.StressMeter != null)
            {
                redZoneSeconds += _player2State.StressMeter.RedZoneSeconds;
            }

            var inputs = new ReputationInputs(
                TotalPassengersTransported,
                PassengerObjective,
                incidents,
                redZoneSeconds,
                ActiveDailyEvent.ReputationDelta,
                routeCompleted: _coopRouteCoordinator != null && _coopRouteCoordinator.BothCyclesCompleted,
                remainingGameMinutes: _shiftClock != null ? _shiftClock.RemainingGameMinutes : 0.0,
                totalShiftGameMinutes: _shiftClock != null ? _shiftClock.Schedule.DurationGameMinutes : 0.0,
                calmDrivingBonus: _calmDrivingReputationBonus);

            return ReputationEngine.EvaluateInProgressDelta(inputs, _gameplayTuning);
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
            if (IsCooperativeMode)
            {
                ToggleSpeedLimiter(CoopPlayerSlot.Player1);
                return;
            }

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

        /// <summary>Evento emitido una sola vez al abandonar la jornada.</summary>
        public event Action OnShiftAbandoned;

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

        /// <summary>Bonificación acumulada de reputación por mantener el estrés en zona verde cada 10 min de juego.</summary>
        public double CalmDrivingReputationBonus => _calmDrivingReputationBonus;

        /// <summary>Evento emitido justo antes de teletransportar el autobús a la última parada o inicio.</summary>
        public event Action<Vector3, RepositionTarget> OnBusRepositioned;

        /// <summary>Evento cooperativo emitido al subir pasajeros en el autobus del jugador indicado.</summary>
        public event Action<CoopPlayerSlot, int, BoardingResult> OnPlayerPassengersBoarded;

        /// <summary>Evento cooperativo emitido al bajar pasajeros en el autobus del jugador indicado.</summary>
        public event Action<CoopPlayerSlot, int, AlightingResult> OnPlayerPassengersAlighted;

        /// <summary>Evento cooperativo emitido cuando cambia el estres de un jugador.</summary>
        public event Action<CoopPlayerSlot, StressSnapshot> OnPlayerStressChanged;

        /// <summary>Evento cooperativo emitido cuando cambia el enfriamiento del claxon de un jugador.</summary>
        public event Action<CoopPlayerSlot, HornSnapshot> OnPlayerHornStateChanged;

        /// <summary>Evento cooperativo emitido cuando un jugador acciona el claxon con exito.</summary>
        public event Action<CoopPlayerSlot, BusController> OnPlayerHornTriggered;

        /// <summary>Evento cooperativo emitido justo antes de recolocar el autobus de un jugador.</summary>
        public event Action<CoopPlayerSlot, Vector3, RepositionTarget> OnPlayerBusRepositioned;

        /// <summary>Evento cooperativo emitido cuando una parada repone su oleada de pasajeros.</summary>
        public event Action<CoopStopReplenishEvent> OnCoopStopWaveReplenished;

        /// <summary>Se dispara cuando el autobús supera la distancia máxima permitida y es devuelto automáticamente a la zona de juego.</summary>
        public event Action OnBusReturnedToPlayArea;

        /// <summary>Se dispara cuando el autobús de un jugador cooperativo es devuelto automáticamente a la zona de juego.</summary>
        public event Action<CoopPlayerSlot> OnPlayerBusReturnedToPlayArea;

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

            SessionPlayMode pendingMode = _careerManager != null
                ? _careerManager.PendingPlayMode
                : SessionPlayMode.SinglePlayer;
            CoopPlayVariant pendingVariant = _careerManager != null
                ? _careerManager.PendingCoopVariant
                : CoopPlayVariant.None;
            LanNetworkSessionManager lanManager = LanNetworkSessionManager.Instance;

            if ((pendingVariant == CoopPlayVariant.LanHost || pendingVariant == CoopPlayVariant.LanClient) &&
                lanManager != null &&
                lanManager.IsLanActive)
            {
                ActivateLanCooperativeMode(pendingVariant, lanManager.LobbyState, lanManager);
            }
            else if (pendingMode == SessionPlayMode.Cooperative)
            {
                CoopRig = GetComponent<CoopRuntimeRig>();
                if (CoopRig == null)
                {
                    CoopRig = gameObject.AddComponent<CoopRuntimeRig>();
                }

                if (CoopRig.InitializeForSession(this, SessionPlayMode.Cooperative))
                {
                    ActivePlayMode = SessionPlayMode.Cooperative;
                    _activeCoopVariant = CoopRig.ActiveVariant;
                    InitializeCooperativeMode(CoopRig);
                }
            }
            else
            {
                ActivePlayMode = SessionPlayMode.SinglePlayer;
                _activeCoopVariant = CoopPlayVariant.None;
            }

            if (_autoStartShift && !IsShiftActive && !IsShiftFinished)
            {
                bool deferToLanPrompt = IsLanMode && FindAnyObjectByType<StartShiftPromptUI>() != null;
                if (!deferToLanPrompt)
                {
                    StartShift();
                }
            }
        }

        private void OnDestroy()
        {
            UnsubscribeCooperativeMode();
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

        /// <summary>Estado de runtime independiente de un jugador cooperativo.</summary>
        private sealed class CoopPlayerRuntimeState
        {
            public CoopPlayerSlot Slot;
            public BusController Bus;
            public BusDoorController DoorController;
            public BusInputReader InputReader;
            public BusCollisionMonitor CollisionMonitor;
            public BusOccupancyDynamics OccupancyDynamics;
            public StressMeter StressMeter;
            public HornCooldown HornCooldown;
            public StopEvaluationService StopEvaluation;
            public SpeedLimitComplianceTracker SpeedLimitTracker;
            public StopZoneTrigger ActiveStopTrigger;
            public bool IsNearCurb;
            public float AlightingTimer;
            public float BoardingTimer;
            public float ExtraClosureDwell;
            public float SecondsSinceLeftStop;
            public float SpeedingTimer;
            public bool IsCurrentlySpeeding;
            public bool SpeedLimiterEnabled = true;
            public float CurrentBaseRoadSpeedLimitKmh;
            public float CurrentRoadSpeedLimitKmh;
            public Vector3 LastSpeedLimitResolvePos;
            public float LastSpeedLimitResolveTime = float.NegativeInfinity;
            public bool HasResolvedSpeedLimitOnce;
            public int LastPassedStopIndex = -1;
            public Transform LastPassedStopTransform;
            public StopZoneTrigger LastPassedStopTrigger;
            public Vector3 InitialSpawnPosition;
            public Quaternion InitialSpawnRotation = Quaternion.identity;
            public bool HasInitialSpawnPose;
            public int IncidentsCount;
            public bool IsApproachingPlayAreaBoundary;
            public float OutOfBoundsCheckTimer;
            public float OutOfBoundsCooldown;
            public float CachedBusLengthMeters;
        }

        /// <summary>
        /// Activa el modo cooperativo desde tests EditMode usando el rig construido por el llamador.
        /// </summary>
        public void ActivateCooperativeModeForTest(CoopRuntimeRig rig)
        {
            CoopRig = rig;
            ActivePlayMode = SessionPlayMode.Cooperative;
            InitializeCooperativeMode(rig);
        }

        /// <summary>
        /// Activa la jornada cooperativa por red local, construyendo el rig, los sistemas cooperativos
        /// y el sincronizador de red.
        /// </summary>
        public bool ActivateLanCooperativeMode(
            CoopPlayVariant variant,
            LanLobbyStateSnapshot lobbyState,
            LanNetworkSessionManager netManager = null)
        {
            if (variant != CoopPlayVariant.LanHost && variant != CoopPlayVariant.LanClient)
            {
                return false;
            }

            if (!_isInitialized)
            {
                Initialize();
            }

            if (_busController == null)
            {
                return false;
            }

            CoopRig = GetComponent<CoopRuntimeRig>();
            if (CoopRig == null)
            {
                CoopRig = gameObject.AddComponent<CoopRuntimeRig>();
            }

            if (!CoopRig.InitializeForLanSession(this, variant, lobbyState))
            {
                return false;
            }

            _activeCoopVariant = variant;
            ActivePlayMode = SessionPlayMode.Cooperative;

            if (variant == CoopPlayVariant.LanClient)
            {
                ApplyLanHostShiftContext(lobbyState);
            }

            InitializeCooperativeSystems();
            ReseedCrosswalkZonesForLan();

            if (variant == CoopPlayVariant.LanClient)
            {
                TrafficSimulationManager traffic = FindAnyObjectByType<TrafficSimulationManager>();
                traffic?.SetLanClientReplicationMode(true);
            }

            EnsureLanSynchronizer(netManager);
            return true;
        }

        private void InitializeCooperativeSystems()
        {
            if (CoopRig == null)
            {
                return;
            }

            InitializeCooperativeMode(CoopRig);
        }

        private void ReseedCrosswalkZonesForLan()
        {
            CrosswalkZone[] zones = FindObjectsByType<CrosswalkZone>(FindObjectsInactive.Exclude);
            for (int i = 0; i < zones.Length; i++)
            {
                zones[i]?.ReseedForLanSession(_daySeed);
            }
        }

        private void ApplyLanHostShiftContext(LanLobbyStateSnapshot lobbyState)
        {
            _daySeed = lobbyState.DaySeed;

            DailyEventCatalog catalog = DailyEventCatalog.CreateDefault();
            if (catalog.TryGetById(lobbyState.DailyEventId, out DailyEventDefinition overriddenEvent))
            {
                _activeDailyEvent = overriddenEvent;
            }
            else
            {
                _activeDailyEvent = catalog.SelectForDay(_daySeed);
            }

            int startMinutes = lobbyState.ScheduleStartMinutes;
            int endMinutes = lobbyState.ScheduleEndMinutes;
            if (startMinutes >= 0 && endMinutes > startMinutes && _gameplayTuning != null)
            {
                GameTime start = GameTime.FromTotalMinutes(startMinutes);
                GameTime end = GameTime.FromTotalMinutes(endMinutes);
                var schedule = new ShiftSchedule(start, end);

                if (_shiftClock != null)
                {
                    _shiftClock.Updated -= HandleClockUpdated;
                    _shiftClock.ShiftEnded -= HandleClockFinished;
                }

                _shiftClock = new ShiftClock(schedule, _gameplayTuning.Shift.GameMinutesPerRealSecond);
                _shiftClock.Updated += HandleClockUpdated;
                _shiftClock.ShiftEnded += HandleClockFinished;
            }
        }

        private void EnsureLanSynchronizer(LanNetworkSessionManager netManager)
        {
            LanNetworkSessionManager net = netManager != null
                ? netManager
                : LanNetworkSessionManager.Instance;
            if (net == null)
            {
                return;
            }

            _lanSynchronizer = GetComponent<LanShiftSynchronizer>();
            if (_lanSynchronizer == null)
            {
                _lanSynchronizer = gameObject.AddComponent<LanShiftSynchronizer>();
            }

            TrafficSimulationManager traffic = FindAnyObjectByType<TrafficSimulationManager>();
            DrivingHUDController hud = FindAnyObjectByType<DrivingHUDController>();
            PauseMenuController pause = FindAnyObjectByType<PauseMenuController>();
            ShiftSummaryUI summary = FindAnyObjectByType<ShiftSummaryUI>();
            StartShiftPromptUI startShiftPrompt = FindAnyObjectByType<StartShiftPromptUI>();

            _lanSynchronizer.Configure(this, net, traffic, hud, pause, summary, startShiftPrompt);
        }

        /// <summary>Recibe la sincronizacion del HUD autoritativa del host.</summary>
        public void ApplyLanHudSync(LanHudSyncDatagram sync)
        {
            _lanHudMirror = sync;
            _hasLanHudMirror = true;
        }

        /// <summary>Replica en el cliente la reposicion de la oleada de una parada.</summary>
        public void ApplyLanStopWaveReplenished(int stopIndex, int addedCount, bool isExtraTime)
        {
            int newWaitingCount = 0;
            if (_coopPassengers != null && stopIndex >= 0 && stopIndex < StopCount)
            {
                newWaitingCount = _coopPassengers.WaitingCountAt(stopIndex);
            }

            OnCoopStopWaveReplenished?.Invoke(
                new CoopStopReplenishEvent(stopIndex, addedCount, newWaitingCount, isExtraTime));
        }

        /// <summary>
        /// Aplica el resumen autoritativo del host en el cliente sin persistir carrera ni monedero local.
        /// </summary>
        public void ApplyLanAuthoritativeShiftFinished(LanShiftFinishedPayload payload)
        {
            _lanAuthoritativeFinish = true;
            _hasLanAuthoritativeFinish = true;
            _lastCoopBreakdown = payload.Breakdown;
            _hasCoopBreakdown = true;
            LastShiftStarsEarned = payload.StarsEarned;
            CurrentReputation = payload.FinalReputation;
            StopShiftMusic();
        }

        /// <summary>Registra en el host un incidente atribuido al jugador remoto.</summary>
        public void RecordLanClientRemoteIncident(
            CoopPlayerSlot slot,
            int incidentKindInt,
            string details,
            float impactSpeedKmh = 40f)
        {
            if (!IsShiftActive)
            {
                return;
            }

            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state == null)
            {
                return;
            }

            int stopIndex = state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1;
            var kind = (IncidentKind)incidentKindInt;
            _incidentLog?.Record(kind, stopIndex, details);
            state.IncidentsCount++;

            if (kind == IncidentKind.PedestrianRunOver)
            {
                state.StressMeter?.ApplyPedestrianRunOver();
            }
            else if (kind == IncidentKind.Collision)
            {
                state.StressMeter?.ApplyCollision();
                CoopRig?.RemoteBus?.GetComponent<BusCollisionMonitor>()?.PlayRemoteCrashAudio(
                    impactSpeedKmh > 0f ? impactSpeedKmh : 40f);
            }
        }

        private void InitializeCooperativeMode(CoopRuntimeRig rig)
        {
            if (!_isInitialized)
            {
                Initialize();
            }

            UnsubscribeCooperativeMode();

            _coopRouteCoordinator = new CoopRouteCoordinator(StopCount, OutboundEndStopIndex);
            _coopPassengers = new CoopPassengerCoordinator(
                _route,
                _gameplayTuning.Passengers,
                _daySeed,
                ActiveDailyEvent.PassengerDemandMultiplier * ActiveScheduleModifiers.PassengerDemandMultiplier,
                OutboundEndStopIndex);
            _coopPassengers.StopWaveReplenished += HandleCoopStopWaveReplenished;
            _hasCoopBreakdown = false;
            _lastCoopBreakdown = default;

            _player1State = new CoopPlayerRuntimeState
            {
                Slot = CoopPlayerSlot.Player1,
                Bus = _busController,
                DoorController = _doorController,
                InputReader = _inputReader,
                CollisionMonitor = _collisionMonitor,
                OccupancyDynamics = _occupancyDynamics,
                StressMeter = _stressMeter ?? new StressMeter(_gameplayTuning.Stress, _activeUpgradeModifiers.ComfortLevel),
                HornCooldown = _hornCooldown ?? new HornCooldown(_gameplayTuning.Horn, _activeUpgradeModifiers.HornLevel),
                StopEvaluation = _stopEvaluationService ?? new StopEvaluationService(_gameplayTuning.Stops),
                SpeedLimitTracker = _speedLimitTracker ?? new SpeedLimitComplianceTracker(),
                SpeedLimiterEnabled = true,
                CurrentBaseRoadSpeedLimitKmh = _currentBaseRoadSpeedLimitKmh,
                CurrentRoadSpeedLimitKmh = CurrentRoadSpeedLimitKmh,
                InitialSpawnPosition = _hasInitialSpawnPose ? _initialSpawnPosition : (_busController != null ? _busController.transform.position : Vector3.zero),
                InitialSpawnRotation = _hasInitialSpawnPose ? _initialSpawnRotation : (_busController != null ? _busController.transform.rotation : Quaternion.identity),
                HasInitialSpawnPose = _hasInitialSpawnPose || _busController != null
            };

            BusController player2Bus = rig != null ? rig.Player2Bus : null;
            if (player2Bus != null)
            {
                _player2State = new CoopPlayerRuntimeState
                {
                    Slot = CoopPlayerSlot.Player2,
                    Bus = player2Bus,
                    DoorController = rig.Player2DoorController,
                    InputReader = rig.Player2Input,
                    CollisionMonitor = rig.Player2CollisionMonitor,
                    OccupancyDynamics = rig.Player2OccupancyDynamics,
                    StressMeter = new StressMeter(_gameplayTuning.Stress, _activeUpgradeModifiers.ComfortLevel),
                    HornCooldown = new HornCooldown(_gameplayTuning.Horn, _activeUpgradeModifiers.HornLevel),
                    StopEvaluation = new StopEvaluationService(_gameplayTuning.Stops),
                    SpeedLimitTracker = new SpeedLimitComplianceTracker(),
                    SpeedLimiterEnabled = true,
                    CurrentBaseRoadSpeedLimitKmh = _currentBaseRoadSpeedLimitKmh,
                    CurrentRoadSpeedLimitKmh = CurrentRoadSpeedLimitKmh,
                    InitialSpawnPosition = player2Bus.transform.position,
                    InitialSpawnRotation = player2Bus.transform.rotation,
                    HasInitialSpawnPose = true
                };
            }
            else
            {
                _player2State = null;
            }

            if (_player1State.Bus != null)
            {
                _player1State.Bus.SpeedLimiterEnabled = true;
                _player1State.Bus.SpeedLimiterTargetKmh = _player1State.CurrentRoadSpeedLimitKmh;
            }

            if (_player2State != null && _player2State.Bus != null)
            {
                _player2State.Bus.SpeedLimiterEnabled = true;
                _player2State.Bus.SpeedLimiterTargetKmh = _player2State.CurrentRoadSpeedLimitKmh;
            }

            SubscribeCooperativePlayers();
            RefreshStopPassengerVisualizersForCoop();
        }

        private void SubscribeCooperativePlayers()
        {
            if (_player1State != null)
            {
                if (_player1State.StressMeter != null)
                {
                    _player1State.StressMeter.StressChanged += HandlePlayer1StressChanged;
                }

                if (_player1State.HornCooldown != null)
                {
                    _player1State.HornCooldown.StateChanged += HandlePlayer1HornStateChanged;
                }

                if (_player1State.DoorController != null)
                {
                    _player1State.DoorController.OnDoorsStateChanged -= HandleDoorStateChanged;
                    _player1State.DoorController.OnDoorsStateChanged += HandlePlayer1DoorStateChanged;
                }
            }

            if (_player2State == null)
            {
                return;
            }

            _player2State.StressMeter.StressChanged += HandlePlayer2StressChanged;
            _player2State.HornCooldown.StateChanged += HandlePlayer2HornStateChanged;

            if (_player2State.InputReader != null)
            {
                _player2State.InputReader.OnHornTriggered += HandlePlayer2InputHornTriggered;
                _player2State.InputReader.OnRepositionTriggered += HandlePlayer2InputRepositionTriggered;
                _player2State.InputReader.OnToggleSpeedLimiterTriggered += HandlePlayer2InputToggleSpeedLimiter;
            }

            if (_player2State.CollisionMonitor != null)
            {
                _player2State.CollisionMonitor.OnObstacleCollision += HandlePlayer2ObstacleCollision;
            }

            if (_player2State.DoorController != null)
            {
                _player2State.DoorController.OnDoorsStateChanged += HandlePlayer2DoorStateChanged;
            }
        }

        private void UnsubscribeCooperativeMode()
        {
            if (_coopPassengers != null)
            {
                _coopPassengers.StopWaveReplenished -= HandleCoopStopWaveReplenished;
            }

            if (_player1State != null)
            {
                if (_player1State.StressMeter != null)
                {
                    _player1State.StressMeter.StressChanged -= HandlePlayer1StressChanged;
                }

                if (_player1State.HornCooldown != null)
                {
                    _player1State.HornCooldown.StateChanged -= HandlePlayer1HornStateChanged;
                }

                if (_player1State.DoorController != null)
                {
                    _player1State.DoorController.OnDoorsStateChanged -= HandlePlayer1DoorStateChanged;
                }
            }

            if (_player2State != null)
            {
                if (_player2State.StressMeter != null)
                {
                    _player2State.StressMeter.StressChanged -= HandlePlayer2StressChanged;
                }

                if (_player2State.HornCooldown != null)
                {
                    _player2State.HornCooldown.StateChanged -= HandlePlayer2HornStateChanged;
                }

                if (_player2State.InputReader != null)
                {
                    _player2State.InputReader.OnHornTriggered -= HandlePlayer2InputHornTriggered;
                    _player2State.InputReader.OnRepositionTriggered -= HandlePlayer2InputRepositionTriggered;
                    _player2State.InputReader.OnToggleSpeedLimiterTriggered -= HandlePlayer2InputToggleSpeedLimiter;
                }

                if (_player2State.CollisionMonitor != null)
                {
                    _player2State.CollisionMonitor.OnObstacleCollision -= HandlePlayer2ObstacleCollision;
                }

                if (_player2State.DoorController != null)
                {
                    _player2State.DoorController.OnDoorsStateChanged -= HandlePlayer2DoorStateChanged;
                }
            }

            _coopRouteCoordinator = null;
            _coopPassengers = null;
            _player1State = null;
            _player2State = null;
        }

        private void RefreshStopPassengerVisualizersForCoop()
        {
            StopPassengerVisualizer[] visualizers = FindObjectsByType<StopPassengerVisualizer>();
            for (int i = 0; i < visualizers.Length; i++)
            {
                visualizers[i]?.RefreshForCooperativeSession();
            }
        }

        private CoopPlayerRuntimeState GetCoopState(CoopPlayerSlot slot) =>
            slot == CoopPlayerSlot.Player1 ? _player1State : _player2State;

        private CoopPlayerRuntimeState GetCoopStateForBus(BusController bus)
        {
            if (bus == null)
            {
                return null;
            }

            if (_player2State != null && ReferenceEquals(_player2State.Bus, bus))
            {
                return _player2State;
            }

            if (_player1State != null && ReferenceEquals(_player1State.Bus, bus))
            {
                return _player1State;
            }

            return null;
        }

        /// <summary>Devuelve el autobus del jugador indicado.</summary>
        public BusController GetPlayerBus(CoopPlayerSlot slot) => GetCoopState(slot)?.Bus;

        /// <summary>Devuelve el controlador de puertas del jugador indicado.</summary>
        public BusDoorController GetPlayerDoorController(CoopPlayerSlot slot) => GetCoopState(slot)?.DoorController;

        /// <summary>Devuelve el lector de entrada del jugador indicado.</summary>
        public BusInputReader GetPlayerInputReader(CoopPlayerSlot slot) => GetCoopState(slot)?.InputReader;

        /// <summary>Devuelve el nivel de estres del jugador indicado.</summary>
        public double GetPlayerStress(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1 ? _lanHudMirror.P1Stress : _lanHudMirror.P2Stress;
            }

            return GetCoopState(slot)?.StressMeter?.Value ?? 0.0;
        }

        /// <summary>Devuelve la zona de estres del jugador indicado.</summary>
        public StressThresholdZone GetPlayerStressZone(CoopPlayerSlot slot) =>
            GetCoopState(slot)?.StressMeter?.Zone ?? StressThresholdZone.Green;

        /// <summary>Devuelve el control de claxon del jugador indicado.</summary>
        public IHornCooldown GetPlayerHorn(CoopPlayerSlot slot) => GetCoopState(slot)?.HornCooldown;

        /// <summary>Devuelve los pasajeros a bordo del jugador indicado.</summary>
        public int GetPlayerOnBoardCount(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1 ? _lanHudMirror.P1OnBoard : _lanHudMirror.P2OnBoard;
            }

            return _coopPassengers != null ? _coopPassengers.OnBoardCountFor(slot) : 0;
        }

        /// <summary>Devuelve la siguiente parada esperada del jugador indicado.</summary>
        public int GetPlayerNextExpectedStopIndex(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1
                    ? _lanHudMirror.P1NextStopIndex
                    : _lanHudMirror.P2NextStopIndex;
            }

            return _coopRouteCoordinator != null ? _coopRouteCoordinator.GetProgress(slot).NextStopIndex : 0;
        }

        /// <summary>Indica si el autobus del jugador indicado se aproxima al limite de la zona de juego.</summary>
        public bool IsPlayerApproachingPlayAreaBoundary(CoopPlayerSlot slot) =>
            GetCoopState(slot)?.IsApproachingPlayAreaBoundary ?? false;

        /// <summary>Indica si la siguiente parada del jugador cierra su ciclo primario.</summary>
        public bool IsPlayerNextStopCycleClosure(CoopPlayerSlot slot)
        {
            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(slot);
            return progress != null &&
                   !progress.HasCompletedPrimaryCycle &&
                   progress.StopsCompletedInPrimaryCycle >= StopCount - 1 &&
                   progress.NextStopIndex == progress.StartStopIndex;
        }

        /// <summary>Indica si el piloto de parada solicitada debe mostrarse activo para el jugador.</summary>
        public bool IsPlayerStopRequestedActive(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1
                    ? (_lanHudMirror.Flags & 0x01) != 0
                    : (_lanHudMirror.Flags & 0x02) != 0;
            }

            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state == null || state.ActiveStopTrigger != null || state.SecondsSinceLeftStop < 2.0f)
            {
                return false;
            }

            return HasPassengersAlightingAtNextStopFor(slot);
        }

        private bool HasPassengersAlightingAtNextStopFor(CoopPlayerSlot slot)
        {
            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(slot);
            if (progress == null || _coopPassengers == null)
            {
                return false;
            }

            return _coopPassengers.HasPendingAlighting(
                slot,
                progress.NextStopIndex,
                includeOverdue: true,
                isCycleClosure: IsPlayerNextStopCycleClosure(slot));
        }

        /// <summary>Devuelve el limite de velocidad de la via para el jugador indicado.</summary>
        public float GetPlayerRoadSpeedLimitKmh(CoopPlayerSlot slot) =>
            GetCoopState(slot)?.CurrentRoadSpeedLimitKmh ?? 0f;

        /// <summary>Indica si el limitador electronico del jugador esta activo.</summary>
        public bool IsPlayerSpeedLimiterEnabled(CoopPlayerSlot slot) =>
            GetCoopState(slot)?.SpeedLimiterEnabled ?? false;

        /// <summary>Indica si el autobus del jugador excede el limite actual.</summary>
        public bool IsPlayerCurrentlySpeeding(CoopPlayerSlot slot) =>
            GetCoopState(slot)?.IsCurrentlySpeeding ?? false;

        /// <summary>Indica si el jugador se encuentra en tiempo extra.</summary>
        public bool IsPlayerInExtraTime(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1
                    ? (_lanHudMirror.Flags & 0x04) != 0
                    : (_lanHudMirror.Flags & 0x08) != 0;
            }

            return _coopRouteCoordinator != null && _coopRouteCoordinator.GetProgress(slot).IsInExtraTime;
        }

        /// <summary>Indica si el jugador ha completado su ciclo primario.</summary>
        public bool HasPlayerCompletedPrimaryCycle(CoopPlayerSlot slot) =>
            _coopRouteCoordinator != null && _coopRouteCoordinator.GetProgress(slot).HasCompletedPrimaryCycle;

        /// <summary>Devuelve las paradas pendientes del ciclo primario del jugador.</summary>
        public int GetPlayerRemainingStops(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                return slot == CoopPlayerSlot.Player1
                    ? _lanHudMirror.P1RemainingStops
                    : _lanHudMirror.P2RemainingStops;
            }

            return _coopRouteCoordinator != null ? _coopRouteCoordinator.GetProgress(slot).RemainingStops : 0;
        }

        /// <summary>Devuelve la instantanea de estres del jugador indicado.</summary>
        public StressSnapshot GetPlayerStressSnapshot(CoopPlayerSlot slot)
        {
            if (IsLanClientMode && _hasLanHudMirror)
            {
                double mirroredStress = slot == CoopPlayerSlot.Player1
                    ? _lanHudMirror.P1Stress
                    : _lanHudMirror.P2Stress;
                double normalized = Mathf.Clamp01((float)(mirroredStress / 100.0));
                StressThresholdZone zone = normalized >= 0.8
                    ? StressThresholdZone.Red
                    : (normalized >= 0.5 ? StressThresholdZone.Yellow : StressThresholdZone.Green);
                return new StressSnapshot(mirroredStress, normalized, zone, 0.0);
            }

            CoopPlayerRuntimeState state = GetCoopState(slot);
            return state != null && state.StressMeter != null
                ? state.StressMeter.Snapshot
                : new StressSnapshot(0.0, 0.0, StressThresholdZone.Green, 0.0);
        }

        /// <summary>Devuelve la parada activa del jugador indicado o -1 si no esta en ninguna.</summary>
        public int GetPlayerCurrentStopIndex(CoopPlayerSlot slot)
        {
            CoopPlayerRuntimeState state = GetCoopState(slot);
            return state != null && state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1;
        }

        /// <summary>Indica si el autobus del jugador se encuentra dentro de una zona de parada.</summary>
        public bool IsPlayerInAnyStopZone(CoopPlayerSlot slot)
        {
            CoopPlayerRuntimeState state = GetCoopState(slot);
            return state != null && state.ActiveStopTrigger != null;
        }

        /// <summary>Devuelve el resumen de pasajeros del modo de juego activo.</summary>
        public ShiftPassengerSummary GetActivePassengerSummary()
        {
            if (IsCooperativeMode && _coopPassengers != null)
            {
                return _coopPassengers.GetCombinedSummary();
            }

            if (!IsCooperativeMode && _passengerLedger != null)
            {
                return _passengerLedger.GetSummary();
            }

            return default;
        }

        /// <summary>Devuelve el estres final efectivo (maximo cooperativo o individual).</summary>
        public double GetEffectiveFinalStress()
        {
            if (IsCooperativeMode)
            {
                return Math.Max(
                    GetPlayerStress(CoopPlayerSlot.Player1),
                    GetPlayerStress(CoopPlayerSlot.Player2));
            }

            return CurrentStress;
        }

        /// <summary>Devuelve los segundos en zona roja efectivos (suma cooperativa o individual).</summary>
        public double GetEffectiveRedZoneStressSeconds()
        {
            if (IsCooperativeMode)
            {
                return GetCombinedRedZoneStressSeconds();
            }

            return RedZoneStressSeconds;
        }

        /// <summary>Resuelve la franja del jugador propietario del autobus indicado.</summary>
        public CoopPlayerSlot ResolvePlayerSlot(BusController bus)
        {
            if (bus != null && _player2State != null && ReferenceEquals(_player2State.Bus, bus))
            {
                return CoopPlayerSlot.Player2;
            }

            return CoopPlayerSlot.Player1;
        }

        /// <summary>Alterna el limitador de velocidad del jugador indicado.</summary>
        public void ToggleSpeedLimiter(CoopPlayerSlot slot)
        {
            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state == null)
            {
                return;
            }

            state.SpeedLimiterEnabled = !state.SpeedLimiterEnabled;
            if (state.Bus != null)
            {
                state.Bus.SpeedLimiterEnabled = state.SpeedLimiterEnabled;
            }
        }

        /// <summary>Intenta accionar el claxon del jugador indicado aplicando su cooldown y estres.</summary>
        public bool TryTriggerHorn(CoopPlayerSlot slot)
        {
            if (!IsShiftActive)
            {
                return false;
            }

            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state?.HornCooldown == null)
            {
                return false;
            }

            if (!state.HornCooldown.TryHonk())
            {
                return false;
            }

            state.StressMeter?.ApplyHorn();

            if (slot == CoopPlayerSlot.Player1)
            {
                OnHornTriggered?.Invoke();
            }
            else
            {
                state.Bus?.PlayHornAudio();
            }

            OnPlayerHornTriggered?.Invoke(slot, state.Bus);
            return true;
        }

        /// <summary>Registra una colision vehicular atribuida al jugador indicado.</summary>
        public void RecordCollisionForPlayer(
            CoopPlayerSlot slot,
            string details = "Colision vehicular",
            float impactSpeedKmh = 40f)
        {
            if (IsLanMode && slot != LocalPlayerSlot)
            {
                return;
            }

            if (IsLanClientMode && slot == LocalPlayerSlot)
            {
                _lanSynchronizer?.ReportLocalIncident(IncidentKind.Collision, details, impactSpeedKmh);
            }

            if (!IsShiftActive)
            {
                return;
            }

            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state == null)
            {
                return;
            }

            int stopIndex = state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1;
            _incidentLog?.Record(IncidentKind.Collision, stopIndex, details);
            state.StressMeter?.ApplyCollision();
            state.IncidentsCount++;

            if (IsLanMode && slot == CoopPlayerSlot.Player1)
            {
                NotifyHostCollisionForRemoteAudio(impactSpeedKmh, details);
            }
        }

        /// <summary>Envia al cliente el choque del jugador 1 para que reproduzca el audio remoto.</summary>
        private void NotifyHostCollisionForRemoteAudio(float impactSpeedKmh, string details)
        {
            if (_lanSynchronizer == null || !IsLanMode)
            {
                return;
            }

            _lanSynchronizer.NotifyHostCollisionForRemoteAudio(impactSpeedKmh, details);
        }

        /// <summary>
        /// Registra un atropello atribuyendo el incidente al jugador correcto. En individual delega en el flujo clasico.
        /// </summary>
        public void RecordPedestrianRunOverForBus(BusController bus, string details = "Atropello de peaton")
        {
            if (IsLanMode && bus != null && bus.IsRemoteProxy)
            {
                return;
            }

            if (IsLanClientMode)
            {
                PlayRunOverAudio();
                _lanSynchronizer?.ReportLocalIncident(IncidentKind.PedestrianRunOver, details);
                return;
            }

            if (!IsCooperativeMode)
            {
                RecordPedestrianRunOver(details);
                return;
            }

            if (!IsShiftActive)
            {
                return;
            }

            CoopPlayerRuntimeState state = GetCoopStateForBus(bus);
            if (state == null)
            {
                return;
            }

            int stopIndex = state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1;
            _incidentLog?.Record(IncidentKind.PedestrianRunOver, stopIndex, details);
            state.StressMeter?.ApplyPedestrianRunOver();
            state.IncidentsCount++;
            PlayRunOverAudio();
        }

        /// <summary>
        /// Recoloca el autobus del jugador indicado junto a su ultima parada superada o en su spawn inicial.
        /// </summary>
        public RepositionTarget RepositionBusToLastStop(CoopPlayerSlot slot)
        {
            CoopPlayerRuntimeState state = GetCoopState(slot);
            if (state?.Bus == null)
            {
                return default;
            }

            if (state.DoorController != null && (state.DoorController.AreDoorsOpen || state.DoorController.IsTransitioning))
            {
                state.DoorController.CloseDoors();
            }

            state.AlightingTimer = 0f;
            state.BoardingTimer = 0f;
            state.ExtraClosureDwell = 0f;

            if (state.StopEvaluation != null && state.StopEvaluation.IsTracking)
            {
                state.StopEvaluation.ExitStop();
            }

            state.ActiveStopTrigger = null;
            state.IsNearCurb = false;

            RepositionTarget target;
            Vector3 targetPos;
            Quaternion targetRot;

            int nextStopIndex = GetPlayerNextExpectedStopIndex(slot);
            if (TryResolveClosestGpsRoadPoseFor(
                    state.Bus,
                    nextStopIndex,
                    preferReturnLeg: null,
                    out Vector3 gpsRoadPos,
                    out Quaternion gpsRoadRot))
            {
                float targetY = state.HasInitialSpawnPose ? state.InitialSpawnPosition.y : gpsRoadPos.y + 0.49f;
                Vector3 rayOrigin = new Vector3(gpsRoadPos.x, gpsRoadPos.y + 5f, gpsRoadPos.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    targetY = hit.point.y + 0.49f;
                }

                targetPos = new Vector3(gpsRoadPos.x, targetY, gpsRoadPos.z);
                targetRot = gpsRoadRot;
                target = new RepositionTarget(state.LastPassedStopIndex, isInitialSpawn: false);
            }
            else if (state.LastPassedStopIndex >= 0 && state.LastPassedStopTransform != null)
            {
                Vector3 basePos = state.LastPassedStopTransform.position;
                if (state.LastPassedStopTrigger != null && state.LastPassedStopTrigger.CurbMarker != null)
                {
                    Vector3 curbPos = state.LastPassedStopTrigger.CurbMarker.position;
                    basePos = new Vector3(curbPos.x, basePos.y, curbPos.z) - (state.LastPassedStopTransform.right * 2.5f);
                }

                float targetY = state.HasInitialSpawnPose ? state.InitialSpawnPosition.y : basePos.y + 0.49f;
                Vector3 rayOrigin = new Vector3(basePos.x, basePos.y + 5f, basePos.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    targetY = hit.point.y + 0.49f;
                }

                targetPos = new Vector3(basePos.x, targetY, basePos.z);
                targetRot = state.LastPassedStopTransform.rotation;
                target = new RepositionTarget(state.LastPassedStopIndex, isInitialSpawn: false);
            }
            else
            {
                if (!state.HasInitialSpawnPose)
                {
                    state.InitialSpawnPosition = state.Bus.transform.position;
                    state.InitialSpawnRotation = state.Bus.transform.rotation;
                    state.HasInitialSpawnPose = true;
                }

                targetPos = state.InitialSpawnPosition;
                targetRot = state.InitialSpawnRotation;
                target = new RepositionTarget(-1, isInitialSpawn: true);
            }

            OnPlayerBusRepositioned?.Invoke(slot, targetPos, target);
            state.Bus.TeleportAndResetPhysics(targetPos, targetRot);
            SnapCameraForSlot(slot);
            return target;
        }

        private void SnapCameraForSlot(CoopPlayerSlot slot)
        {
            CameraFollow camera = slot == CoopPlayerSlot.Player2
                ? (CoopRig != null ? CoopRig.Player2Camera : null)
                : _cameraFollow;
            if (camera == null)
            {
                camera = FindAnyObjectByType<CameraFollow>();
            }

            camera?.SnapToTarget();
        }

        private void HandlePlayer1StressChanged(StressSnapshot snapshot) =>
            OnPlayerStressChanged?.Invoke(CoopPlayerSlot.Player1, snapshot);

        private void HandlePlayer2StressChanged(StressSnapshot snapshot) =>
            OnPlayerStressChanged?.Invoke(CoopPlayerSlot.Player2, snapshot);

        private void HandlePlayer1HornStateChanged(HornSnapshot snapshot) =>
            OnPlayerHornStateChanged?.Invoke(CoopPlayerSlot.Player1, snapshot);

        private void HandlePlayer2HornStateChanged(HornSnapshot snapshot) =>
            OnPlayerHornStateChanged?.Invoke(CoopPlayerSlot.Player2, snapshot);

        private void HandlePlayer1DoorStateChanged(bool areDoorsOpen) =>
            HandleCoopDoorStateChanged(_player1State, areDoorsOpen);

        private void HandlePlayer2DoorStateChanged(bool areDoorsOpen) =>
            HandleCoopDoorStateChanged(_player2State, areDoorsOpen);

        private void HandleCoopDoorStateChanged(CoopPlayerRuntimeState state, bool areDoorsOpen)
        {
            if (state == null)
            {
                return;
            }

            if (areDoorsOpen)
            {
                if (state.ActiveStopTrigger == null)
                {
                    state.StopEvaluation?.DoorsOpened(insideZone: false, nearCurb: false);
                    _incidentLog?.Record(
                        IncidentKind.MispositionedStop,
                        state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1,
                        "Apertura de puertas fuera de parada.");
                }
                else
                {
                    Transform busTransform = state.Bus != null ? state.Bus.transform : null;
                    bool nearCurb = state.ActiveStopTrigger.EvaluateNearCurb(busTransform);
                    state.IsNearCurb = nearCurb;
                    double speedKmh = state.Bus != null ? state.Bus.CurrentSpeedKmh : 0.0;
                    state.StopEvaluation?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
                    state.StopEvaluation?.DoorsOpened(insideZone: true, nearCurb: nearCurb);
                }
            }
            else
            {
                state.AlightingTimer = 0f;
                state.BoardingTimer = 0f;
            }
        }

        private void HandlePlayer2InputHornTriggered() => TryTriggerHorn(CoopPlayerSlot.Player2);

        private void HandlePlayer2InputRepositionTriggered()
        {
            CoopPlayerRuntimeState state = _player2State;
            if (state?.Bus == null || !state.Bus.IsStuck)
            {
                return;
            }

            RepositionBusToLastStop(CoopPlayerSlot.Player2);
        }

        private void HandlePlayer2InputToggleSpeedLimiter() => ToggleSpeedLimiter(CoopPlayerSlot.Player2);

        private void HandlePlayer2ObstacleCollision(string details) =>
            RecordCollisionForPlayer(
                CoopPlayerSlot.Player2,
                details,
                _player2State?.CollisionMonitor != null
                    ? _player2State.CollisionMonitor.LastImpactSpeedKmh
                    : 40f);

        private void HandleCoopStopWaveReplenished(CoopStopReplenishEvent replenishEvent) =>
            OnCoopStopWaveReplenished?.Invoke(replenishEvent);

        private void UpdateCooperativeShift(float deltaTime)
        {
            _shiftClock.Advance(deltaTime);
            if (!IsShiftActive)
            {
                return;
            }

            UpdateCoopPlayer(_player1State, deltaTime);
            if (!IsShiftActive)
            {
                return;
            }

            UpdateCoopPlayer(_player2State, deltaTime);
            UpdateCalmDrivingReputationBonus();
        }

        private void UpdateCoopPlayer(CoopPlayerRuntimeState state, float deltaTime)
        {
            if (state == null)
            {
                return;
            }

            state.HornCooldown?.Advance(deltaTime);

            if (state.ActiveStopTrigger != null && state.StopEvaluation != null && state.StopEvaluation.IsTracking)
            {
                double currentSpeed = state.Bus != null ? state.Bus.CurrentSpeedKmh : 0.0;
                bool areDoorsOpen = state.DoorController != null && state.DoorController.AreDoorsOpen;
                state.StopEvaluation.UpdateInsideZone(currentSpeed, state.IsNearCurb, areDoorsOpen, passengersAlighting: false);
            }

            UpdateCoopPassengerExchange(state, deltaTime);

            if (state.ActiveStopTrigger != null)
            {
                state.SecondsSinceLeftStop = 0f;
            }
            else
            {
                state.SecondsSinceLeftStop += deltaTime;
            }

            state.IsCurrentlySpeeding = false;
            if (state.Bus != null && _gameplayTuning != null)
            {
                ResolveCoopRoadSpeedLimit(state);

                double speedKmh = state.Bus.CurrentSpeedKmh;
                bool isSpeeding = state.SpeedLimitTracker != null
                    ? state.SpeedLimitTracker.Evaluate(speedKmh, state.CurrentRoadSpeedLimitKmh, deltaTime)
                    : speedKmh > EffectiveSpeedingLimitKmh;

                state.IsCurrentlySpeeding = isSpeeding;
                if (isSpeeding)
                {
                    state.SpeedingTimer += deltaTime;
                    if (state.SpeedingTimer >= _gameplayTuning.Shift.SpeedingEpisodeSeconds)
                    {
                        int stopIndex = state.ActiveStopTrigger != null ? state.ActiveStopTrigger.StopIndex : -1;
                        _incidentLog.Record(IncidentKind.SpeedingEpisode, stopIndex, "Velocidad excesiva continua");
                        state.IncidentsCount++;
                        state.SpeedingTimer = 0f;
                    }
                }
                else
                {
                    state.SpeedingTimer = 0f;
                }
            }

            state.StressMeter?.Advance(deltaTime, state.IsCurrentlySpeeding);
            UpdateCoopPlayAreaBoundaryGuard(state, deltaTime);
            TryCompleteCoopPlayerCycle(state, deltaTime);
        }

        private void UpdateCoopPlayAreaBoundaryGuard(CoopPlayerRuntimeState state, float deltaTime)
        {
            if (state == null)
            {
                return;
            }

            if (state.Bus == null || !IsShiftActive)
            {
                state.IsApproachingPlayAreaBoundary = false;
                return;
            }

            if (state.OutOfBoundsCooldown > 0f)
            {
                state.IsApproachingPlayAreaBoundary = false;
                state.OutOfBoundsCooldown = Mathf.Max(0f, state.OutOfBoundsCooldown - deltaTime);
                return;
            }

            state.OutOfBoundsCheckTimer += deltaTime;
            if (state.OutOfBoundsCheckTimer < OutOfBoundsCheckIntervalSeconds)
            {
                return;
            }

            state.OutOfBoundsCheckTimer = 0f;

            if (!TryGetSceneTrafficGraph(out TrafficNetworkGraph graph))
            {
                state.IsApproachingPlayAreaBoundary = false;
                return;
            }

            float busLength = ResolveCoopBusLengthMeters(state);
            float warningDistanceMeters = WarningPlayAreaBusLengths * busLength;
            float maxDistanceMeters = MaxPlayAreaBusLengths * busLength;

            Vector3 busPos = state.Bus.transform.position;
            float distToCorridor = _repositionGpsPlanner.GetMinDistanceToMainCorridorXZ(
                graph,
                new TrafficPoint3(busPos.x, busPos.y, busPos.z));

            if (distToCorridor < float.MaxValue * 0.5f && distToCorridor > maxDistanceMeters)
            {
                state.IsApproachingPlayAreaBoundary = false;
                RepositionBusToLastStop(state.Slot);
                state.OutOfBoundsCooldown = OutOfBoundsCooldownSeconds;
                OnPlayerBusReturnedToPlayArea?.Invoke(state.Slot);
                return;
            }

            state.IsApproachingPlayAreaBoundary = distToCorridor < float.MaxValue * 0.5f &&
                                                  distToCorridor >= warningDistanceMeters;
        }

        private float ResolveCoopBusLengthMeters(CoopPlayerRuntimeState state)
        {
            if (state.CachedBusLengthMeters > 0f)
            {
                return state.CachedBusLengthMeters;
            }

            BusController bus = state.Bus;
            if (bus != null)
            {
                BoxCollider box = bus.GetComponent<BoxCollider>();
                if (box != null && box.size.z > 0.1f)
                {
                    float scaledLength = box.size.z * Mathf.Abs(bus.transform.lossyScale.z);
                    if (scaledLength >= 6f && scaledLength <= 18f)
                    {
                        state.CachedBusLengthMeters = scaledLength;
                        return state.CachedBusLengthMeters;
                    }
                }
            }

            state.CachedBusLengthMeters = DefaultBusLengthMeters;
            return state.CachedBusLengthMeters;
        }

        private void UpdateCoopPassengerExchange(CoopPlayerRuntimeState state, float deltaTime)
        {
            if (!CanExchangePassengersFor(state))
            {
                state.AlightingTimer = 0f;
                state.BoardingTimer = 0f;
                state.ExtraClosureDwell = 0f;
                return;
            }

            int stopIndex = state.ActiveStopTrigger.StopIndex;
            bool isCycleClosure = ResolveCoopCycleClosure(state, stopIndex);
            float doorFlowMultiplier = _isInitialized && _activeUpgradeModifiers.DoorFlowDurationMultiplier > 0.0
                ? (float)_activeUpgradeModifiers.DoorFlowDurationMultiplier
                : 1f;

            float alightingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.AlightingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.AlightingSecondsPerPassenger
                : 0.8f) * doorFlowMultiplier;

            float boardingInterval = (float)(_gameplayTuning != null && _gameplayTuning.Passengers.BoardingSecondsPerPassenger > 0.0
                ? _gameplayTuning.Passengers.BoardingSecondsPerPassenger
                : 1.0f) * doorFlowMultiplier;

            if (_coopPassengers.CountAlightingAt(state.Slot, stopIndex, includeOverdue: true, isCycleClosure) > 0)
            {
                state.AlightingTimer += deltaTime;
                if (state.AlightingTimer >= alightingInterval)
                {
                    state.AlightingTimer = 0f;
                    if (_coopPassengers.AlightOne(state.Slot, stopIndex, includeOverdue: true, isCycleClosure))
                    {
                        int onBoard = _coopPassengers.OnBoardCountFor(state.Slot);
                        var alightResult = new AlightingResult(1, onBoard);
                        OnPlayerPassengersAlighted?.Invoke(state.Slot, stopIndex, alightResult);
                        state.OccupancyDynamics?.SetPassengerCount(onBoard);
                    }
                }
            }
            else
            {
                state.AlightingTimer = 0f;
            }

            if (!isCycleClosure &&
                _coopPassengers.WaitingCountAt(stopIndex) > 0 &&
                _coopPassengers.OnBoardCountFor(state.Slot) < _coopPassengers.Capacity)
            {
                state.BoardingTimer += deltaTime;
                if (state.BoardingTimer >= boardingInterval)
                {
                    state.BoardingTimer = 0f;
                    if (_coopPassengers.BoardOne(state.Slot, stopIndex, doorsOpen: true))
                    {
                        int remainingWaiting = _coopPassengers.WaitingCountAt(stopIndex);
                        BoardingOutcome outcome = remainingWaiting == 0
                            ? BoardingOutcome.Boarded
                            : BoardingOutcome.PartiallyBoarded;
                        var boardResult = new BoardingResult(outcome, 1, remainingWaiting);
                        OnPlayerPassengersBoarded?.Invoke(state.Slot, stopIndex, boardResult);
                        state.OccupancyDynamics?.SetPassengerCount(_coopPassengers.OnBoardCountFor(state.Slot));
                    }
                }
            }
            else
            {
                state.BoardingTimer = 0f;
            }
        }

        private bool CanExchangePassengersFor(CoopPlayerRuntimeState state)
        {
            if (state?.Bus == null || state.DoorController == null || state.ActiveStopTrigger == null || _coopPassengers == null)
            {
                return false;
            }

            if (!state.DoorController.AreDoorsOpen)
            {
                return false;
            }

            double threshold = _gameplayTuning != null
                ? _gameplayTuning.Stops.StoppedSpeedThresholdKmh
                : 1.0;

            return state.Bus.CurrentSpeedKmh <= Math.Max(threshold, 1.0);
        }

        private bool ResolveCoopCycleClosure(CoopPlayerRuntimeState state, int stopIndex)
        {
            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(state.Slot);
            return progress != null &&
                   !progress.HasCompletedPrimaryCycle &&
                   progress.StopsCompletedInPrimaryCycle >= StopCount - 1 &&
                   stopIndex == progress.StartStopIndex;
        }

        private void TryCompleteCoopPlayerCycle(CoopPlayerRuntimeState state, float deltaTime)
        {
            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(state.Slot);
            if (progress == null || _coopPassengers == null || progress.HasCompletedPrimaryCycle || state.ActiveStopTrigger == null)
            {
                return;
            }

            int stopIndex = state.ActiveStopTrigger.StopIndex;
            if (stopIndex != progress.StartStopIndex ||
                progress.StopsCompletedInPrimaryCycle < StopCount - 1 ||
                _coopPassengers.OnBoardCountFor(state.Slot) != 0)
            {
                state.ExtraClosureDwell = 0f;
                return;
            }

            bool doorsOpen = state.DoorController != null && state.DoorController.AreDoorsOpen;
            double threshold = _gameplayTuning != null
                ? _gameplayTuning.Stops.StoppedSpeedThresholdKmh
                : 1.0;
            bool stopped = state.Bus != null && state.Bus.CurrentSpeedKmh <= Math.Max(threshold, 1.0);

            if (doorsOpen && stopped)
            {
                state.ExtraClosureDwell += deltaTime;
                if (state.ExtraClosureDwell < 1.0f)
                {
                    return;
                }
            }
            else if (doorsOpen)
            {
                state.ExtraClosureDwell = 0f;
                return;
            }

            CompleteCoopPlayerCycle(state);
        }

        private void CompleteCoopPlayerCycle(CoopPlayerRuntimeState state)
        {
            if (state.StopEvaluation != null && state.StopEvaluation.IsTracking)
            {
                StopVisitResult visitResult = state.StopEvaluation.ExitStop();
                _incidentLog?.RecordStopVisit(visitResult);
                if (visitResult.IsGood)
                {
                    GoodStopsCount++;
                    state.StressMeter?.ApplyGoodStop();
                }

                OnStopVisitCompleted?.Invoke(visitResult);
            }

            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(state.Slot);
            if (progress != null)
            {
                progress.AdvanceToStop(progress.StartStopIndex);
            }

            state.ExtraClosureDwell = 0f;

            if (!_completedRouteEarly &&
                _coopRouteCoordinator != null &&
                _coopRouteCoordinator.BothCyclesCompleted)
            {
                _completedRouteEarly = true;
                _shiftClock?.CompleteEarly();
            }
        }

        private void ResolveCoopRoadSpeedLimit(CoopPlayerRuntimeState state)
        {
            if (state.Bus == null || _roadSpeedLimitResolver == null)
            {
                return;
            }

            Vector3 busPos = state.Bus.transform.position;
            float now = Time.unscaledTime;
            if (state.HasResolvedSpeedLimitOnce)
            {
                Vector3 delta = busPos - state.LastSpeedLimitResolvePos;
                if (delta.sqrMagnitude < 2.25f && (now - state.LastSpeedLimitResolveTime) < 0.15f)
                {
                    return;
                }
            }

            state.LastSpeedLimitResolvePos = busPos;
            state.LastSpeedLimitResolveTime = now;
            state.HasResolvedSpeedLimitOnce = true;

            Vector3 busFwd = state.Bus.transform.forward;
            RoadSpeedLimitSample limitSample = _roadSpeedLimitResolver.Resolve(
                busPos.x,
                busPos.z,
                busFwd.x,
                busFwd.z,
                (float)ActiveDailyEvent.SpeedLimitOffsetKmh,
                state.CurrentBaseRoadSpeedLimitKmh);
            state.CurrentBaseRoadSpeedLimitKmh = limitSample.BaseLimitKmh;
            state.CurrentRoadSpeedLimitKmh = limitSample.EffectiveLimitKmh;
            state.Bus.SpeedLimiterTargetKmh = state.CurrentRoadSpeedLimitKmh;
        }

        private void AbandonCooperativeShift()
        {
            if (_reputationEngine != null)
            {
                CurrentReputation = _reputationEngine.ApplyAbandonPenalty(CurrentReputation);
            }

            ShiftPassengerSummary summary = _coopPassengers.GetCombinedSummary();

            if (_economyProfile != null && _shiftClock != null)
            {
                ShiftEarningsInputs earningsInputs = ShiftEarningsInputs.FromScheduleAndSummary(
                    _shiftClock.Schedule,
                    CurrentReputation,
                    summary,
                    isAbandoned: true);
                LastEarningsResult = _economyProfile.ApplyShiftEarnings(earningsInputs);
                _hasEarningsResult = true;
                OnShiftEarningsCalculated?.Invoke(LastEarningsResult);
            }

            BuildCoopBreakdown(summary);

            if (_boundCareer != null)
            {
                _boundCareer.RecordAbandonedShift(
                    CurrentReputation,
                    ActiveDailyEvent,
                    summary.Transported,
                    summary.Objective,
                    _incidentLog != null ? _incidentLog.Tally.TotalIncidents : 0);

                if (_careerManager != null && ReferenceEquals(_careerManager.ActiveCareer, _boundCareer))
                {
                    _careerManager.SaveActiveCareer();
                }
            }
        }

        private void HandleCooperativeClockFinished()
        {
            ShiftPassengerSummary summary = _coopPassengers.GetCombinedSummary();
            bool routeCompleted = _coopRouteCoordinator != null && _coopRouteCoordinator.BothCyclesCompleted;
            double redZoneSeconds = GetCombinedRedZoneStressSeconds();

            var inputs = new ReputationInputs(
                summary.Transported,
                summary.Objective,
                _incidentLog.Tally,
                redZoneSeconds,
                ActiveDailyEvent.ReputationDelta,
                routeCompleted: routeCompleted,
                remainingGameMinutes: _shiftClock.RemainingGameMinutes,
                totalShiftGameMinutes: _shiftClock.Schedule.DurationGameMinutes,
                calmDrivingBonus: _calmDrivingReputationBonus);

            LastShiftStarsEarned = ShiftStarRatingCalculator.CalculateStars(
                routeCompleted,
                _shiftClock.RemainingGameMinutes,
                _shiftClock.Schedule.DurationGameMinutes);

            FinalEvaluation = _reputationEngine.Evaluate(CurrentReputation, inputs);
            CurrentReputation = FinalEvaluation.NewReputation;

            if (_economyProfile != null && _shiftClock != null)
            {
                ShiftEarningsInputs earningsInputs = ShiftEarningsInputs.FromScheduleAndSummary(
                    _shiftClock.Schedule,
                    CurrentReputation,
                    summary,
                    isAbandoned: false);
                LastEarningsResult = _economyProfile.ApplyShiftEarnings(earningsInputs);
                _hasEarningsResult = true;
                OnShiftEarningsCalculated?.Invoke(LastEarningsResult);
            }

            BuildCoopBreakdown(summary);

            if (_boundCareer != null)
            {
                var achievementCtx = new AchievementShiftContext(
                    routeCompleted: routeCompleted,
                    collisions: _incidentLog.Tally.Collisions,
                    pedestrianRunOvers: _incidentLog.Tally.PedestrianRunOvers,
                    anyStressIncrease: HasAnyCoopStressIncrease(),
                    goodStopsInShift: GoodStopsCount,
                    shiftCompleted: true);

                _boundCareer.RecordCompletedShift(
                    FinalEvaluation,
                    LastEarningsResult,
                    ActiveDailyEvent,
                    summary.Transported,
                    summary.Objective,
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

        private void BuildCoopBreakdown(ShiftPassengerSummary summary)
        {
            if (_coopPassengers == null)
            {
                return;
            }

            ICoopBusRouteProgress player1Progress = _coopRouteCoordinator?.GetProgress(CoopPlayerSlot.Player1);
            ICoopBusRouteProgress player2Progress = _coopRouteCoordinator?.GetProgress(CoopPlayerSlot.Player2);

            var player1Stats = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player1,
                _coopPassengers.GetTransportedFor(CoopPlayerSlot.Player1),
                _coopPassengers.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1),
                _player1State != null ? _player1State.IncidentsCount : 0,
                player1Progress != null && player1Progress.HasCompletedPrimaryCycle,
                player1Progress != null ? player1Progress.RemainingStops : 0);

            var player2Stats = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player2,
                _coopPassengers.GetTransportedFor(CoopPlayerSlot.Player2),
                _coopPassengers.GetExtraTimeTransportedFor(CoopPlayerSlot.Player2),
                _player2State != null ? _player2State.IncidentsCount : 0,
                player2Progress != null && player2Progress.HasCompletedPrimaryCycle,
                player2Progress != null ? player2Progress.RemainingStops : 0);

            _lastCoopBreakdown = new CoopShiftBreakdown(true, player1Stats, player2Stats, summary.Objective);
            _hasCoopBreakdown = true;
        }

        private double GetCombinedRedZoneStressSeconds()
        {
            double total = 0.0;
            if (_player1State?.StressMeter != null)
            {
                total += _player1State.StressMeter.RedZoneSeconds;
            }

            if (_player2State?.StressMeter != null)
            {
                total += _player2State.StressMeter.RedZoneSeconds;
            }

            return total;
        }

        private bool HasAnyCoopStressIncrease()
        {
            bool player1Increase = _player1State?.StressMeter != null && _player1State.StressMeter.HasAnyStressIncrease;
            bool player2Increase = _player2State?.StressMeter != null && _player2State.StressMeter.HasAnyStressIncrease;
            return player1Increase || player2Increase;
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

            _shiftAbandonedEventRaised = false;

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
            _greenStressGameMinutes = 0.0;
            _calmDrivingReputationBonus = 0.0;
            _lastCalmCheckElapsedGameMinutes = 0.0;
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
            if (IsLanClientMode)
            {
                StopShiftMusic();
                return;
            }

            if (IsCooperativeMode)
            {
                AbandonCooperativeShift();
                RaiseShiftAbandoned();
                return;
            }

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

            RaiseShiftAbandoned();
        }

        /// <summary>Dispara una sola vez el evento de jornada abandonada.</summary>
        private void RaiseShiftAbandoned()
        {
            if (_shiftAbandonedEventRaised)
            {
                return;
            }

            _shiftAbandonedEventRaised = true;
            OnShiftAbandoned?.Invoke();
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

            if (IsCooperativeMode)
            {
                UpdateCooperativeShift(Time.deltaTime);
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
            UpdateCalmDrivingReputationBonus();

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
            if (IsCooperativeMode)
            {
                return;
            }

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
            if (IsCooperativeMode)
            {
                HandleCoopBusEntered(trigger, bus);
                return;
            }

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
            if (IsCooperativeMode)
            {
                HandleCoopBusStay(trigger, bus, nearCurb);
                return;
            }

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
            if (IsCooperativeMode)
            {
                HandleCoopBusExited(trigger, bus);
                return;
            }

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

        private void HandleCoopBusEntered(StopZoneTrigger trigger, BusController bus)
        {
            CoopPlayerRuntimeState state = GetCoopStateForBus(bus);
            if (state == null || trigger == null)
            {
                return;
            }

            state.ActiveStopTrigger = trigger;
            state.ExtraClosureDwell = 0f;
            state.IsNearCurb = trigger.EvaluateNearCurb(bus != null ? bus.transform : null);

            int stopIndex = trigger.StopIndex;
            bool isCycleClosure = ResolveCoopCycleClosure(state, stopIndex);
            bool waiting = !isCycleClosure && _coopPassengers.WaitingCountAt(stopIndex) > 0;
            bool forStop = _coopPassengers.CountAlightingAt(
                state.Slot,
                stopIndex,
                includeOverdue: true,
                isCycleClosure) > 0;

            if (state.StopEvaluation != null && !state.StopEvaluation.IsTracking)
            {
                state.StopEvaluation.EnterStop(stopIndex, waiting, forStop);
            }

            if (state.DoorController != null && state.DoorController.AreDoorsOpen)
            {
                bool nearCurb = trigger.EvaluateNearCurb(bus != null ? bus.transform : null);
                state.IsNearCurb = nearCurb;
                double speedKmh = bus != null ? bus.CurrentSpeedKmh : 0.0;
                state.StopEvaluation?.UpdateInsideZone(speedKmh, nearCurb, doorsOpen: true, passengersAlighting: false);
                state.StopEvaluation?.DoorsOpened(insideZone: true, nearCurb: nearCurb);
            }
        }

        private void HandleCoopBusStay(StopZoneTrigger trigger, BusController bus, bool nearCurb)
        {
            CoopPlayerRuntimeState state = GetCoopStateForBus(bus);
            if (state == null)
            {
                return;
            }

            state.IsNearCurb = nearCurb;
            if (state.StopEvaluation != null && state.StopEvaluation.IsTracking)
            {
                double speedKmh = bus != null ? bus.CurrentSpeedKmh : 0.0;
                bool doorsOpen = state.DoorController != null && state.DoorController.AreDoorsOpen;
                state.StopEvaluation.UpdateInsideZone(speedKmh, nearCurb, doorsOpen, passengersAlighting: false);
            }
        }

        private void HandleCoopBusExited(StopZoneTrigger trigger, BusController bus)
        {
            CoopPlayerRuntimeState state = GetCoopStateForBus(bus);
            if (state == null || trigger == null)
            {
                return;
            }

            state.AlightingTimer = 0f;
            state.BoardingTimer = 0f;
            state.ExtraClosureDwell = 0f;

            int stopIndex = trigger.StopIndex;

            if (state.StopEvaluation != null && state.StopEvaluation.IsTracking)
            {
                bool doorsOpen = state.DoorController != null && state.DoorController.AreDoorsOpen;
                if (doorsOpen)
                {
                    state.StopEvaluation.Departure(doorsOpen: true, passengersAlighting: false);
                }

                StopVisitResult visitResult = state.StopEvaluation.ExitStop();
                _incidentLog?.RecordStopVisit(visitResult);
                if (visitResult.IsGood)
                {
                    GoodStopsCount++;
                    state.StressMeter?.ApplyGoodStop();
                }

                OnStopVisitCompleted?.Invoke(visitResult);
            }

            ICoopBusRouteProgress progress = _coopRouteCoordinator?.GetProgress(state.Slot);
            if (progress != null)
            {
                progress.AdvanceToStop(stopIndex);

                if (!_completedRouteEarly && _coopRouteCoordinator.BothCyclesCompleted)
                {
                    _completedRouteEarly = true;
                    _shiftClock?.CompleteEarly();
                }
            }

            state.LastPassedStopIndex = stopIndex;
            state.LastPassedStopTransform = trigger.transform;
            state.LastPassedStopTrigger = trigger;

            if (ReferenceEquals(state.ActiveStopTrigger, trigger))
            {
                state.ActiveStopTrigger = null;
                state.IsNearCurb = false;
            }

            if (!trigger.IsBusInside && _coopPassengers != null)
            {
                bool anyPlayerInExtraTime = IsPlayerInExtraTime(CoopPlayerSlot.Player1) ||
                                            (_player2State != null && IsPlayerInExtraTime(CoopPlayerSlot.Player2));
                _coopPassengers.TryReplenishStopAfterDeparture(stopIndex, allowExtraTimeWave: anyPlayerInExtraTime);
            }
        }

        private void HandleClockUpdated(ShiftClockSnapshot snapshot)
        {
            OnShiftClockUpdated?.Invoke(snapshot);
        }

        private void HandleClockFinished(ShiftClockSnapshot snapshot)
        {
            if (IsLanClientMode || _lanAuthoritativeFinish)
            {
                StopShiftMusic();
                return;
            }

            if (IsCooperativeMode)
            {
                HandleCooperativeClockFinished();
                return;
            }

            var inputs = new ReputationInputs(
                _passengerLedger.TotalTransported,
                _passengerLedger.Objective,
                _incidentLog.Tally,
                RedZoneStressSeconds,
                ActiveDailyEvent.ReputationDelta,
                routeCompleted: _completedRouteEarly,
                remainingGameMinutes: _shiftClock.RemainingGameMinutes,
                totalShiftGameMinutes: _shiftClock.Schedule.DurationGameMinutes,
                calmDrivingBonus: _calmDrivingReputationBonus);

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
                _doorController.OnDoorsStateChanged -= HandlePlayer1DoorStateChanged;
            }

            _doorController = doorController;

            if (_player1State != null)
            {
                _player1State.DoorController = doorController;
            }

            if (_doorController != null)
            {
                if (IsCooperativeMode)
                {
                    _doorController.OnDoorsStateChanged += HandlePlayer1DoorStateChanged;
                }
                else
                {
                    _doorController.OnDoorsStateChanged += HandleDoorStateChanged;
                }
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

        private void HandleInputHornTriggered()
        {
            if (IsCooperativeMode)
            {
                TryTriggerHorn(CoopPlayerSlot.Player1);
                return;
            }

            TryTriggerHorn();
        }

        private void HandleInputRepositionTriggered()
        {
            if (IsCooperativeMode)
            {
                if (_busController == null || !_busController.IsStuck)
                {
                    return;
                }

                RepositionBusToLastStop(CoopPlayerSlot.Player1);
                return;
            }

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

        private void UpdateCalmDrivingReputationBonus()
        {
            if (_shiftClock == null || !IsShiftActive || _gameplayTuning == null)
            {
                return;
            }

            double elapsed = _shiftClock.ElapsedGameMinutes;
            double deltaGameMinutes = elapsed - _lastCalmCheckElapsedGameMinutes;
            _lastCalmCheckElapsedGameMinutes = elapsed;

            if (deltaGameMinutes <= 0.0)
            {
                return;
            }

            bool allGreen;
            if (IsCooperativeMode)
            {
                allGreen = _player1State?.StressMeter != null &&
                           _player2State?.StressMeter != null &&
                           _player1State.StressMeter.Zone == StressThresholdZone.Green &&
                           _player2State.StressMeter.Zone == StressThresholdZone.Green;
            }
            else
            {
                allGreen = _stressMeter != null && _stressMeter.Zone == StressThresholdZone.Green;
            }

            if (!allGreen)
            {
                _greenStressGameMinutes = 0.0;
                return;
            }

            double interval = _gameplayTuning.Reputation.CalmGreenIntervalGameMinutes;
            double bonusPerInterval = _gameplayTuning.Reputation.CalmGreenBonusPoints;
            if (interval <= 0.0 || bonusPerInterval <= 0.0)
            {
                return;
            }

            _greenStressGameMinutes += deltaGameMinutes;
            while (_greenStressGameMinutes >= interval)
            {
                _greenStressGameMinutes -= interval;
                _calmDrivingReputationBonus += bonusPerInterval;
            }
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

        private bool TryResolveClosestGpsRoadPose(out Vector3 roadPos, out Quaternion roadRot) =>
            TryResolveClosestGpsRoadPoseFor(_busController, NextExpectedStopIndex, IsReturnLegActive, out roadPos, out roadRot);

        private bool TryResolveClosestGpsRoadPoseFor(
            BusController bus,
            int nextStopIndex,
            bool? preferReturnLeg,
            out Vector3 roadPos,
            out Quaternion roadRot)
        {
            roadPos = default;
            roadRot = Quaternion.identity;

            if (bus == null || !TryGetSceneTrafficGraph(out TrafficNetworkGraph graph))
            {
                return false;
            }

            if (!TryResolveStopWorldPosition(nextStopIndex, out Vector3 nextStopPos))
            {
                return false;
            }

            Vector3 busPos = bus.transform.position;
            if (!_repositionGpsPlanner.TryGetClosestRoadPoseAlongRoute(
                    graph,
                    new TrafficPoint3(busPos.x, busPos.y, busPos.z),
                    new TrafficPoint3(nextStopPos.x, nextStopPos.y, nextStopPos.z),
                    preferReturnLeg,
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

        private bool TryResolveNextStopWorldPosition(out Vector3 stopPos) =>
            TryResolveStopWorldPosition(NextExpectedStopIndex, out stopPos);

        private bool TryResolveStopWorldPosition(int stopIndex, out Vector3 stopPos)
        {
            stopPos = default;
            if (_registeredTriggers.Count == 0)
            {
                RegisterAllStopTriggers();
            }

            for (int i = 0; i < _registeredTriggers.Count; i++)
            {
                StopZoneTrigger trigger = _registeredTriggers[i];
                if (trigger != null && trigger.StopIndex == stopIndex)
                {
                    stopPos = trigger.transform.position;
                    return true;
                }
            }

            return false;
        }

        private void HandleObstacleCollision(string details)
        {
            if (IsCooperativeMode)
            {
                RecordCollisionForPlayer(
                    CoopPlayerSlot.Player1,
                    details,
                    _collisionMonitor != null ? _collisionMonitor.LastImpactSpeedKmh : 40f);
                return;
            }

            RecordCollision(details);
        }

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
