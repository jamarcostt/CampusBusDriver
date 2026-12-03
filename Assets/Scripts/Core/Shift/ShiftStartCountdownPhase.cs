namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Fases del conteo regresivo de inicio de jornada.
    /// </summary>
    public enum ShiftStartCountdownPhase
    {
        NotInitialized = 0,
        WaitingForHelp = 1,
        WaitingLoadDelay = 2,
        CountingDown = 3,
        ShowingGo = 4,
        Completed = 5
    }
}
