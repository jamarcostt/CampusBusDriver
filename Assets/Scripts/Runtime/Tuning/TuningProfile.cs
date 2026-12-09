using UnityEngine;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Runtime.Tuning
{
    /// <summary>
    /// Perfil ScriptableObject para configurar todos los valores numéricos del juego (ECO-13)
    /// sin necesidad de modificar el código C#.
    /// </summary>
    [CreateAssetMenu(fileName = "TuningProfile", menuName = "CampusBusDriver/TuningProfile")]
    public class TuningProfile : ScriptableObject
    {
        [Header("Reputation Tuning (REP-01..REP-10)")]
        [Tooltip("Penalización máxima por no alcanzar el objetivo de pasajeros (REP-05).")]
        [SerializeField] private double _shortfallPenaltyPoints = 7.0;

        [Tooltip("Bonus base al alcanzar el objetivo de pasajeros (REP-05).")]
        [SerializeField] private double _objectiveMetBaseBonus = 6.0;

        [Tooltip("Puntos extra por cada 100 % adicional sobre el objetivo (REP-05).")]
        [SerializeField] private double _extraBonusPerExtraRatio = 12.0;

        [Tooltip("Tope del ratio extra aplicable al bonus (REP-05).")]
        [SerializeField] private double _maxExtraRatio = 0.50;

        [Tooltip("Cambio mínimo de reputación por jornada (REP-09).")]
        [SerializeField] private double _minShiftDelta = -12.0;

        [Tooltip("Cambio máximo de reputación por jornada (REP-09).")]
        [SerializeField] private double _maxShiftDelta = 12.0;

        [Tooltip("Reputación inicial de la partida (REP-01).")]
        [SerializeField] private double _initialReputation = 50.0;

        [Tooltip("Reputación mínima permitida (REP-01/REP-03).")]
        [SerializeField] private double _minReputation = 0.0;

        [Tooltip("Reputación máxima permitida (REP-01/REP-03).")]
        [SerializeField] private double _maxReputation = 100.0;

        [Tooltip("Penalización fija por abandonar el turno (REP-10).")]
        [SerializeField] private double _abandonPenalty = 5.0;

        [Tooltip("Puntos máximos de bonificación por tiempo sobrante al completar la ruta.")]
        [SerializeField] private double _maxTimeBonusPoints = 3.0;

        [Tooltip("Ratio mínimo de tiempo restante para obtener el 100 % de la bonificación temporal.")]
        [SerializeField] private double _fullBonusRemainingRatio = 0.25;

        [Header("Incident Tuning (REP-06)")]
        [Tooltip("Penalización por parada mal posicionada.")]
        [SerializeField] private double _mispositionedStopPenalty = 0.4;

        [Tooltip("Penalización por arranque indebido con puertas abiertas.")]
        [SerializeField] private double _improperDeparturePenalty = 0.75;

        [Tooltip("Penalización por parada saltada.")]
        [SerializeField] private double _skippedStopPenalty = 1.5;

        [Tooltip("Penalización por colisión.")]
        [SerializeField] private double _collisionPenalty = 2.0;

        [Tooltip("Penalización por atropello de peatón.")]
        [SerializeField] private double _pedestrianRunOverPenalty = 6.0;

        [Tooltip("Penalización por episodio de exceso de velocidad.")]
        [SerializeField] private double _speedingEpisodePenalty = 0.5;

        [Header("Passenger Tuning (JUG-11..JUG-12)")]
        [Tooltip("Fracción del total generado que se exige como objetivo (JUG-12).")]
        [Range(0.01f, 1f)]
        [SerializeField] private double _objectiveRatio = 0.65;

        [Tooltip("Capacidad máxima de pasajeros del autobús.")]
        [SerializeField] private int _busCapacity = 40;

        [Tooltip("Segundos reales por pasajero al subir.")]
        [SerializeField] private double _boardingSecondsPerPassenger = 0.5;

        [Tooltip("Segundos reales por pasajero al bajar.")]
        [SerializeField] private double _alightingSecondsPerPassenger = 0.5;

        [Tooltip("Mínimo de pasajeros generados por parada (JUG-11).")]
        [SerializeField] private int _minPassengersPerStop = 1;

        [Tooltip("Máximo de pasajeros generados por parada (JUG-11).")]
        [SerializeField] private int _maxPassengersPerStop = 6;

        [Header("Shift Tuning (JUG-06..JUG-07)")]
        [Tooltip("Hora de inicio de la jornada.")]
        [SerializeField] private int _shiftStartHour = 9;

        [Tooltip("Minuto de inicio de la jornada.")]
        [SerializeField] private int _shiftStartMinute = 0;

        [Tooltip("Hora de fin de la jornada.")]
        [SerializeField] private int _shiftEndHour = 12;

        [Tooltip("Minuto de fin de la jornada.")]
        [SerializeField] private int _shiftEndMinute = 0;

        [Tooltip("Minutos de juego transcurridos por cada segundo real.")]
        [SerializeField] private double _gameMinutesPerRealSecond = 0.15;

        [Tooltip("Límite de velocidad en km/h para considerar exceso.")]
        [SerializeField] private double _speedingLimitKmh = 90.0;

        [Tooltip("Duración mínima del exceso de velocidad en segundos reales.")]
        [SerializeField] private double _speedingEpisodeSeconds = 6.0;

        [Tooltip("Hora mínima de inicio para horarios variables (24h).")]
        [SerializeField] private int _variableStartMinHour = 9;

        [Tooltip("Hora máxima de inicio para horarios variables (24h).")]
        [SerializeField] private int _variableStartMaxHour = 19;

        [Tooltip("Paso en minutos entre franjas de inicio variables.")]
        [SerializeField] private int _variableStartStepMinutes = 30;

        [Tooltip("Duración estándar de la jornada en minutos de juego para horarios variables.")]
        [SerializeField] private int _durationGameMinutes = 180;

        [Header("Stop Tuning (JUG-17..JUG-21)")]
        [Tooltip("Velocidad (km/h) por debajo de la cual se considera detenido el autobús.")]
        [SerializeField] private double _stoppedSpeedThresholdKmh = 1.0;

        [Tooltip("Distancia máxima en metros a la acera para considerar parada válida.")]
        [SerializeField] private double _curbToleranceMeters = 1.5;

        [Header("Stress Tuning (EST-01..EST-07)")]
        [Tooltip("Valor mínimo de estrés permitido.")]
        [SerializeField] private double _minStress = 0.0;

        [Tooltip("Valor máximo de estrés permitido.")]
        [SerializeField] private double _maxStress = 100.0;

        [Tooltip("Umbral de entrada a zona amarilla (EST-03).")]
        [SerializeField] private double _yellowThreshold = 50.0;

        [Tooltip("Umbral de entrada a zona roja (EST-03).")]
        [SerializeField] private double _redThreshold = 80.0;

        [Tooltip("Subida base de estrés por uso del claxon (EST-05).")]
        [SerializeField] private double _hornIncrease = 4.0;

        [Tooltip("Subida base de estrés por segundo real con exceso de velocidad (EST-05).")]
        [SerializeField] private double _speedingIncreasePerSecond = 0.8;

        [Tooltip("Subida base de estrés por colisión (EST-05).")]
        [SerializeField] private double _collisionIncrease = 10.0;

        [Tooltip("Subida base de estrés por atropello de peatón (EST-05).")]
        [SerializeField] private double _pedestrianRunOverIncrease = 30.0;

        [Tooltip("Fracción de reducción de subidas por cada nivel de Comodidad (EST-05).")]
        [SerializeField] private double _comfortReductionPerLevel = 0.10;

        [Tooltip("Nivel máximo de la mejora de Comodidad (EST-05).")]
        [SerializeField] private int _maxComfortLevel = 5;

        [Tooltip("Reducción de estrés por parada bien hecha (EST-06).")]
        [SerializeField] private double _goodStopReduction = 10.0;

        [Tooltip("Reducción de estrés por segundo real sin eventos de subida ni exceso de velocidad (EST-06).")]
        [SerializeField] private double _cleanTimeReductionPerSecond = 0.6;

        [Tooltip("Penalización de reputación por segundo real en zona roja (REP-07).")]
        [SerializeField] private double _redZoneReputationPenaltyPerSecond = 0.03;

        [Header("Horn Tuning (JUG-03, ECO-10)")]
        [Tooltip("Tiempo de enfriamiento base del claxon en segundos reales (JUG-03).")]
        [SerializeField] private double _baseCooldownSeconds = 30.0;

        [Tooltip("Reducción de enfriamiento por cada nivel de mejora del claxon (ECO-10).")]
        [SerializeField] private double _cooldownReductionPerLevel = 3.0;

        [Tooltip("Límite inferior del tiempo de enfriamiento del claxon en segundos reales.")]
        [SerializeField] private double _minCooldownSeconds = 10.0;

        [Tooltip("Nivel máximo de mejora del claxon (ECO-10).")]
        [SerializeField] private int _maxHornUpgradeLevel = 5;

        [Header("Pedestrian & NPC Tuning (JUG-15, JUG-16)")]
        [Tooltip("Velocidad de cruce de peatones en pasos de cebra en m/s (JUG-16).")]
        [SerializeField] private double _crossingSpeedMetersPerSecond = 1.4;

        [Tooltip("Tiempo de espera en el bordillo antes de iniciar el cruce en segundos reales (JUG-16).")]
        [SerializeField] private double _waitAtCurbSeconds = 1.5;

        [Tooltip("Velocidad mínima del autobús en km/h para registrar un atropello (JUG-16).")]
        [SerializeField] private double _minRunOverSpeedKmh = 3.0;

        [Tooltip("Tiempo de recuperación tras un atropello en segundos reales (JUG-16).")]
        [SerializeField] private double _runOverCooldownSeconds = 2.0;

        [Tooltip("Velocidad de desplazamiento de pasajeros en paradas en m/s (JUG-15).")]
        [SerializeField] private double _passengerWalkSpeedMetersPerSecond = 1.6;

        [Header("Economy & Upgrades (ECO-01..ECO-11)")]
        [Tooltip("Saldo inicial al comenzar una partida nueva.")]
        [SerializeField] private double _initialBalance = 0.0;

        [Tooltip("Pago base por cada hora de jornada completada (ECO-01).")]
        [SerializeField] private double _hourlyBasePay = 25.0;

        [Tooltip("Multiplicador de pago en la reputación mínima (ECO-01).")]
        [SerializeField] private double _minReputationPayMultiplier = 0.5;

        [Tooltip("Multiplicador de pago en la reputación máxima (ECO-01).")]
        [SerializeField] private double _maxReputationPayMultiplier = 1.5;

        [Tooltip("Bono económico por cada pasajero transportado sobre el objetivo (ECO-02).")]
        [SerializeField] private double _bonusPerExtraPassenger = 2.0;

        [Tooltip("Nivel máximo de las mejoras del autobús (ECO-04).")]
        [SerializeField] private int _maxUpgradeLevel = 5;

        [Tooltip("Coste del nivel 1 de cada mejora (ECO-11).")]
        [SerializeField] private double _levelOneUpgradeCost = 200.0;

        [Tooltip("Factor multiplicador de coste por cada nivel adicional (ECO-11).")]
        [SerializeField] private double _upgradeCostGrowthFactor = 1.7;

        [Tooltip("Penalización máxima en respuesta direccional a plena carga (ECO-05).")]
        [SerializeField] private double _maxLoadHandlingPenalty = 0.25;

        [Tooltip("Fracción de reducción de la penalización de manejo por nivel (ECO-05).")]
        [SerializeField] private double _handlingLoadPenaltyReductionPerLevel = 0.20;

        [Tooltip("Penalización máxima de velocidad a plena carga (ECO-06).")]
        [SerializeField] private double _maxLoadSpeedPenalty = 0.20;

        [Tooltip("Fracción de reducción de la penalización de velocidad por nivel (ECO-06).")]
        [SerializeField] private double _speedLoadPenaltyReductionPerLevel = 0.20;

        [Tooltip("Incremento porcentual de aceleración por nivel de mejora (ECO-07).")]
        [SerializeField] private double _accelerationBonusPerLevel = 0.08;

        [Tooltip("Reducción porcentual de duración en apertura/cierre y flujo de puertas por nivel (ECO-08).")]
        [SerializeField] private double _doorDurationReductionPerLevel = 0.10;

        [Tooltip("Límite inferior del multiplicador de duración de puertas (ECO-08).")]
        [SerializeField] private double _minDoorDurationMultiplier = 0.40;

        // Propiedades públicas de solo lectura
        public double ShortfallPenaltyPoints => _shortfallPenaltyPoints;
        public double ObjectiveMetBaseBonus => _objectiveMetBaseBonus;
        public double ExtraBonusPerExtraRatio => _extraBonusPerExtraRatio;
        public double MaxExtraRatio => _maxExtraRatio;
        public double MinShiftDelta => _minShiftDelta;
        public double MaxShiftDelta => _maxShiftDelta;
        public double InitialReputation => _initialReputation;
        public double MinReputation => _minReputation;
        public double MaxReputation => _maxReputation;
        public double AbandonPenalty => _abandonPenalty;
        public double MaxTimeBonusPoints => _maxTimeBonusPoints;
        public double FullBonusRemainingRatio => _fullBonusRemainingRatio;

        public double MispositionedStopPenalty => _mispositionedStopPenalty;
        public double ImproperDeparturePenalty => _improperDeparturePenalty;
        public double SkippedStopPenalty => _skippedStopPenalty;
        public double CollisionPenalty => _collisionPenalty;
        public double PedestrianRunOverPenalty => _pedestrianRunOverPenalty;
        public double SpeedingEpisodePenalty => _speedingEpisodePenalty;

        public double ObjectiveRatio => _objectiveRatio;
        public int BusCapacity => _busCapacity;
        public double BoardingSecondsPerPassenger => _boardingSecondsPerPassenger;
        public double AlightingSecondsPerPassenger => _alightingSecondsPerPassenger;
        public int MinPassengersPerStop => _minPassengersPerStop;
        public int MaxPassengersPerStop => _maxPassengersPerStop;

        public int ShiftStartHour => _shiftStartHour;
        public int ShiftStartMinute => _shiftStartMinute;
        public int ShiftEndHour => _shiftEndHour;
        public int ShiftEndMinute => _shiftEndMinute;
        public double GameMinutesPerRealSecond => _gameMinutesPerRealSecond;
        public double SpeedingLimitKmh => _speedingLimitKmh;
        public double SpeedingEpisodeSeconds => _speedingEpisodeSeconds;
        public int VariableStartMinHour => _variableStartMinHour;
        public int VariableStartMaxHour => _variableStartMaxHour;
        public int VariableStartStepMinutes => _variableStartStepMinutes;
        public int DurationGameMinutes => _durationGameMinutes;

        public double StoppedSpeedThresholdKmh => _stoppedSpeedThresholdKmh;
        public double CurbToleranceMeters => _curbToleranceMeters;

        public double MinStress => _minStress;
        public double MaxStress => _maxStress;
        public double YellowThreshold => _yellowThreshold;
        public double RedThreshold => _redThreshold;
        public double HornIncrease => _hornIncrease;
        public double SpeedingIncreasePerSecond => _speedingIncreasePerSecond;
        public double CollisionIncrease => _collisionIncrease;
        public double PedestrianRunOverIncrease => _pedestrianRunOverIncrease;
        public double ComfortReductionPerLevel => _comfortReductionPerLevel;
        public int MaxComfortLevel => _maxComfortLevel;
        public double GoodStopReduction => _goodStopReduction;
        public double CleanTimeReductionPerSecond => _cleanTimeReductionPerSecond;
        public double RedZoneReputationPenaltyPerSecond => _redZoneReputationPenaltyPerSecond;

        public double BaseCooldownSeconds => _baseCooldownSeconds;
        public double CooldownReductionPerLevel => _cooldownReductionPerLevel;
        public double MinCooldownSeconds => _minCooldownSeconds;
        public int MaxHornUpgradeLevel => _maxHornUpgradeLevel;

        public double CrossingSpeedMetersPerSecond => _crossingSpeedMetersPerSecond;
        public double WaitAtCurbSeconds => _waitAtCurbSeconds;
        public double MinRunOverSpeedKmh => _minRunOverSpeedKmh;
        public double RunOverCooldownSeconds => _runOverCooldownSeconds;
        public double PassengerWalkSpeedMetersPerSecond => _passengerWalkSpeedMetersPerSecond;

        public double InitialBalance => _initialBalance;
        public double HourlyBasePay => _hourlyBasePay;
        public double MinReputationPayMultiplier => _minReputationPayMultiplier;
        public double MaxReputationPayMultiplier => _maxReputationPayMultiplier;
        public double BonusPerExtraPassenger => _bonusPerExtraPassenger;
        public int MaxUpgradeLevel => _maxUpgradeLevel;
        public double LevelOneUpgradeCost => _levelOneUpgradeCost;
        public double UpgradeCostGrowthFactor => _upgradeCostGrowthFactor;
        public double MaxLoadHandlingPenalty => _maxLoadHandlingPenalty;
        public double HandlingLoadPenaltyReductionPerLevel => _handlingLoadPenaltyReductionPerLevel;
        public double MaxLoadSpeedPenalty => _maxLoadSpeedPenalty;
        public double SpeedLoadPenaltyReductionPerLevel => _speedLoadPenaltyReductionPerLevel;
        public double AccelerationBonusPerLevel => _accelerationBonusPerLevel;
        public double DoorDurationReductionPerLevel => _doorDurationReductionPerLevel;
        public double MinDoorDurationMultiplier => _minDoorDurationMultiplier;

        /// <summary>
        /// Proyecta los parámetros del perfil a una instancia pura de <see cref="GameplayTuning"/> de Core.
        /// </summary>
        public GameplayTuning ToGameplayTuning()
        {
            var reputation = new ReputationTuning(
                _shortfallPenaltyPoints,
                _objectiveMetBaseBonus,
                _extraBonusPerExtraRatio,
                _maxExtraRatio,
                _minShiftDelta,
                _maxShiftDelta,
                _initialReputation,
                _minReputation,
                _maxReputation,
                _abandonPenalty,
                _maxTimeBonusPoints,
                _fullBonusRemainingRatio);

            var incidents = new IncidentTuning(
                _mispositionedStopPenalty,
                _improperDeparturePenalty,
                _skippedStopPenalty,
                _collisionPenalty,
                _pedestrianRunOverPenalty,
                _speedingEpisodePenalty);

            var passengers = new PassengerTuning(
                _objectiveRatio,
                _busCapacity,
                _boardingSecondsPerPassenger,
                _alightingSecondsPerPassenger,
                _minPassengersPerStop,
                _maxPassengersPerStop);

            var shift = new ShiftTuning(
                new GameTime(_shiftStartHour, _shiftStartMinute),
                new GameTime(_shiftEndHour, _shiftEndMinute),
                _gameMinutesPerRealSecond,
                _speedingLimitKmh,
                _speedingEpisodeSeconds,
                _variableStartMinHour,
                _variableStartMaxHour,
                _variableStartStepMinutes,
                _durationGameMinutes);

            var stops = new StopTuning(
                _stoppedSpeedThresholdKmh,
                _curbToleranceMeters);

            var stress = new StressTuning(
                _minStress,
                _maxStress,
                _yellowThreshold,
                _redThreshold,
                _hornIncrease,
                _speedingIncreasePerSecond,
                _collisionIncrease,
                _pedestrianRunOverIncrease,
                _comfortReductionPerLevel,
                _maxComfortLevel,
                _goodStopReduction,
                _cleanTimeReductionPerSecond,
                _redZoneReputationPenaltyPerSecond);

            var horn = new HornTuning(
                _baseCooldownSeconds,
                _cooldownReductionPerLevel,
                _minCooldownSeconds,
                _maxHornUpgradeLevel);

            var pedestrians = new PedestrianTuning(
                _crossingSpeedMetersPerSecond,
                _waitAtCurbSeconds,
                _minRunOverSpeedKmh,
                _runOverCooldownSeconds,
                _passengerWalkSpeedMetersPerSecond);

            var economy = new EconomyTuning(
                _initialBalance,
                _hourlyBasePay,
                _minReputationPayMultiplier,
                _maxReputationPayMultiplier,
                _bonusPerExtraPassenger,
                _maxUpgradeLevel,
                _levelOneUpgradeCost,
                _upgradeCostGrowthFactor,
                _maxLoadHandlingPenalty,
                _handlingLoadPenaltyReductionPerLevel,
                _maxLoadSpeedPenalty,
                _speedLoadPenaltyReductionPerLevel,
                _accelerationBonusPerLevel,
                _doorDurationReductionPerLevel,
                _minDoorDurationMultiplier);

            return new GameplayTuning(reputation, incidents, passengers, shift, stops, stress, horn, pedestrians, economy);
        }

        /// <summary>
        /// Resuelve de forma segura la configuración de gameplay. Retorna <see cref="GameplayTuning.Default"/> si el perfil es nulo.
        /// </summary>
        public static GameplayTuning ResolveTuning(TuningProfile profile)
        {
            return profile != null ? profile.ToGameplayTuning() : GameplayTuning.Default;
        }
    }
}
