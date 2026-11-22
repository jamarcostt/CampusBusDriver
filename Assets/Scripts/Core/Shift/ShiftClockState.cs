namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Estado del reloj de la jornada.
    /// </summary>
    public enum ShiftClockState
    {
        /// <summary>La jornada aún no ha comenzado.</summary>
        NotStarted,

        /// <summary>La jornada está en curso.</summary>
        Running,

        /// <summary>La jornada ha terminado.</summary>
        Finished
    }
}
