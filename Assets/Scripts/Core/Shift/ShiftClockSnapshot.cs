namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Fotografía inmutable del estado del reloj de la jornada.
    /// </summary>
    public readonly struct ShiftClockSnapshot
    {
        /// <summary>Estado actual del reloj.</summary>
        public ShiftClockState State { get; }

        /// <summary>Hora de juego actual.</summary>
        public GameTime CurrentGameTime { get; }

        /// <summary>Minutos de juego transcurridos.</summary>
        public double ElapsedGameMinutes { get; }

        /// <summary>Minutos de juego restantes.</summary>
        public double RemainingGameMinutes { get; }

        /// <summary>Progreso de la jornada en el rango [0, 1].</summary>
        public double Progress01 { get; }

        /// <summary>
        /// Crea una fotografía del reloj.
        /// </summary>
        public ShiftClockSnapshot(
            ShiftClockState state,
            GameTime currentGameTime,
            double elapsedGameMinutes,
            double remainingGameMinutes,
            double progress01)
        {
            State = state;
            CurrentGameTime = currentGameTime;
            ElapsedGameMinutes = elapsedGameMinutes;
            RemainingGameMinutes = remainingGameMinutes;
            Progress01 = progress01;
        }
    }
}
