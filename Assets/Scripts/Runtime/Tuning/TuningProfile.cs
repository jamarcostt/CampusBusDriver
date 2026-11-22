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
        [SerializeField] private double _shortfallPenaltyPoints = 10.0;

        [Tooltip("Bonus base al alcanzar el objetivo de pasajeros (REP-05).")]
        [SerializeField] private double _objectiveMetBaseBonus = 3.0;

        [Tooltip("Puntos extra por cada 100 % adicional sobre el objetivo (REP-05).")]
        [SerializeField] private double _extraBonusPerExtraRatio = 12.0;

        [Tooltip("Tope del ratio extra aplicable al bonus (REP-05).")]
        [SerializeField] private double _maxExtraRatio = 0.33;

        [Tooltip("Cambio mínimo de reputación por jornada (REP-09).")]
        [SerializeField] private double _minShiftDelta = -15.0;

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

        [Header("Incident Tuning (REP-06)")]
        [Tooltip("Penalización por parada mal posicionada.")]
        [SerializeField] private double _mispositionedStopPenalty = 0.5;

        [Tooltip("Penalización por arranque indebido con puertas abiertas.")]
        [SerializeField] private double _improperDeparturePenalty = 1.0;

        [Tooltip("Penalización por parada saltada.")]
        [SerializeField] private double _skippedStopPenalty = 3.0;

        [Tooltip("Penalización por colisión.")]
        [SerializeField] private double _collisionPenalty = 4.0;

        [Tooltip("Penalización por atropello de peatón.")]
        [SerializeField] private double _pedestrianRunOverPenalty = 8.0;

        [Tooltip("Penalización por episodio de exceso de velocidad.")]
        [SerializeField] private double _speedingEpisodePenalty = 1.0;

        [Header("Passenger Tuning (JUG-11..JUG-12)")]
        [Tooltip("Fracción del total generado que se exige como objetivo (JUG-12).")]
        [Range(0.01f, 1f)]
        [SerializeField] private double _objectiveRatio = 0.75;

        [Tooltip("Capacidad máxima de pasajeros del autobús.")]
        [SerializeField] private int _busCapacity = 40;

        [Tooltip("Segundos reales por pasajero al subir.")]
        [SerializeField] private double _boardingSecondsPerPassenger = 1.5;

        [Tooltip("Segundos reales por pasajero al bajar.")]
        [SerializeField] private double _alightingSecondsPerPassenger = 1.0;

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
        [SerializeField] private double _gameMinutesPerRealSecond = 1.0;

        [Tooltip("Límite de velocidad en km/h para considerar exceso.")]
        [SerializeField] private double _speedingLimitKmh = 90.0;

        [Tooltip("Duración mínima del exceso de velocidad en segundos reales.")]
        [SerializeField] private double _speedingEpisodeSeconds = 3.0;

        [Header("Stop Tuning (JUG-17..JUG-21)")]
        [Tooltip("Velocidad (km/h) por debajo de la cual se considera detenido el autobús.")]
        [SerializeField] private double _stoppedSpeedThresholdKmh = 1.0;

        [Tooltip("Distancia máxima en metros a la acera para considerar parada válida.")]
        [SerializeField] private double _curbToleranceMeters = 1.5;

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

        public double StoppedSpeedThresholdKmh => _stoppedSpeedThresholdKmh;
        public double CurbToleranceMeters => _curbToleranceMeters;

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
                _abandonPenalty);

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
                _speedingEpisodeSeconds);

            var stops = new StopTuning(
                _stoppedSpeedThresholdKmh,
                _curbToleranceMeters);

            return new GameplayTuning(reputation, incidents, passengers, shift, stops);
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
