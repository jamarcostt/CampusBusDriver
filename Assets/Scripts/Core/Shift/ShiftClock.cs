using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Reloj de la jornada: convierte segundos reales en minutos de juego y notifica su progreso.
    /// </summary>
    public sealed class ShiftClock
    {
        private readonly ShiftSchedule _schedule;
        private readonly double _gameMinutesPerRealSecond;

        private ShiftClockState _state;
        private double _elapsedGameMinutes;

        /// <summary>
        /// Crea un reloj para el horario indicado con la conversión temporal dada.
        /// </summary>
        public ShiftClock(ShiftSchedule schedule, double gameMinutesPerRealSecond)
        {
            if (double.IsNaN(gameMinutesPerRealSecond) || double.IsInfinity(gameMinutesPerRealSecond) ||
                gameMinutesPerRealSecond <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(gameMinutesPerRealSecond),
                    "La conversión temporal debe ser un número finito mayor que cero.");
            }

            _schedule = schedule;
            _gameMinutesPerRealSecond = gameMinutesPerRealSecond;
            _state = ShiftClockState.NotStarted;
            _elapsedGameMinutes = 0.0;
        }

        /// <summary>
        /// Crea un reloj a partir de la configuración de jornada.
        /// </summary>
        public ShiftClock(ShiftTuning tuning)
            : this(ShiftSchedule.FromTuning(tuning), tuning.GameMinutesPerRealSecond)
        {
        }

        /// <summary>Horario configurado de la jornada.</summary>
        public ShiftSchedule Schedule => _schedule;

        /// <summary>Estado actual del reloj.</summary>
        public ShiftClockState State => _state;

        /// <summary>Hora de juego actual, nunca posterior al final del horario.</summary>
        public GameTime CurrentGameTime => _schedule.Start.PlusMinutes(_elapsedGameMinutes);

        /// <summary>Minutos de juego transcurridos.</summary>
        public double ElapsedGameMinutes => _elapsedGameMinutes;

        /// <summary>Minutos de juego restantes.</summary>
        public double RemainingGameMinutes => _schedule.DurationGameMinutes - _elapsedGameMinutes;

        /// <summary>Progreso de la jornada en el rango [0, 1].</summary>
        public double Progress01 => _elapsedGameMinutes / _schedule.DurationGameMinutes;

        /// <summary>Fotografía inmutable del estado actual.</summary>
        public ShiftClockSnapshot Snapshot => new ShiftClockSnapshot(
            _state,
            CurrentGameTime,
            _elapsedGameMinutes,
            RemainingGameMinutes,
            Progress01);

        /// <summary>Se dispara cada vez que el reloj cambia de estado o de tiempo.</summary>
        public event Action<ShiftClockSnapshot> Updated;

        /// <summary>Se dispara exactamente una vez al alcanzar el final de la jornada.</summary>
        public event Action<ShiftClockSnapshot> ShiftEnded;

        /// <summary>
        /// Inicia la jornada si aún no ha comenzado.
        /// </summary>
        public void Start()
        {
            if (_state != ShiftClockState.NotStarted)
            {
                return;
            }

            _state = ShiftClockState.Running;
            Updated?.Invoke(Snapshot);
        }

        /// <summary>
        /// Avanza el reloj según el tiempo real transcurrido. Solo tiene efecto en marcha.
        /// </summary>
        public void Advance(double realSeconds)
        {
            if (double.IsNaN(realSeconds) || double.IsInfinity(realSeconds) || realSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(realSeconds),
                    "El tiempo real debe ser un número finito no negativo.");
            }

            if (_state != ShiftClockState.Running)
            {
                return;
            }

            double total = _schedule.DurationGameMinutes;
            double nextElapsed = _elapsedGameMinutes + (realSeconds * _gameMinutesPerRealSecond);

            if (nextElapsed >= total)
            {
                _elapsedGameMinutes = total;
                _state = ShiftClockState.Finished;
                ShiftClockSnapshot snapshot = Snapshot;
                Updated?.Invoke(snapshot);
                ShiftEnded?.Invoke(snapshot);
                return;
            }

            if (nextElapsed > _elapsedGameMinutes)
            {
                _elapsedGameMinutes = nextElapsed;
                Updated?.Invoke(Snapshot);
            }
        }

        /// <summary>
        /// Finaliza anticipadamente la jornada en curso conservando el tiempo transcurrido y restante.
        /// </summary>
        public void CompleteEarly()
        {
            if (_state != ShiftClockState.Running)
            {
                return;
            }

            _state = ShiftClockState.Finished;
            ShiftClockSnapshot snapshot = Snapshot;
            Updated?.Invoke(snapshot);
            ShiftEnded?.Invoke(snapshot);
        }

        /// <summary>
        /// Devuelve el reloj al estado inicial sin disparar eventos.
        /// </summary>
        public void Reset()
        {
            _state = ShiftClockState.NotStarted;
            _elapsedGameMinutes = 0.0;
        }
    }
}
