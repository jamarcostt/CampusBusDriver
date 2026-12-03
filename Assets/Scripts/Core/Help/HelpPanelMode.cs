namespace CampusBusDriver.Core.Help
{
    /// <summary>
    /// Contexto de apertura del panel de ayuda de conducción.
    /// </summary>
    public enum HelpPanelMode
    {
        /// <summary>Abierto manualmente desde el menú de pausa.</summary>
        PauseMenu = 0,

        /// <summary>Abierto automáticamente al iniciar un turno.</summary>
        ShiftStart = 1
    }
}
