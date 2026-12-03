namespace CampusBusDriver.Core.Help
{
    /// <summary>
    /// Resultado inmutable devuelto al cerrar el panel de ayuda, indicando las acciones de flujo derivadas.
    /// </summary>
    public readonly struct HelpCloseResult
    {
        public bool WasOpen { get; }
        public HelpPanelMode PreviousMode { get; }
        public bool ShouldPersistHideShiftStartHelp { get; }
        public bool ShouldReturnToPauseMenu { get; }
        public bool ShouldStartShift { get; }

        public HelpCloseResult(
            bool wasOpen,
            HelpPanelMode previousMode,
            bool shouldPersistHideShiftStartHelp,
            bool shouldReturnToPauseMenu,
            bool shouldStartShift)
        {
            WasOpen = wasOpen;
            PreviousMode = previousMode;
            ShouldPersistHideShiftStartHelp = shouldPersistHideShiftStartHelp;
            ShouldReturnToPauseMenu = shouldReturnToPauseMenu;
            ShouldStartShift = shouldStartShift;
        }
    }
}
