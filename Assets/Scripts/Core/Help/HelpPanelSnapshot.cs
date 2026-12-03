namespace CampusBusDriver.Core.Help
{
    /// <summary>
    /// Instantánea inmutable del estado actual del panel de ayuda.
    /// </summary>
    public readonly struct HelpPanelSnapshot
    {
        public bool IsOpen { get; }
        public HelpPanelMode Mode { get; }
        public bool ShowDontShowAgainOption { get; }
        public bool DontShowAgainChecked { get; }

        public HelpPanelSnapshot(
            bool isOpen,
            HelpPanelMode mode,
            bool showDontShowAgainOption,
            bool dontShowAgainChecked)
        {
            IsOpen = isOpen;
            Mode = mode;
            ShowDontShowAgainOption = showDontShowAgainOption;
            DontShowAgainChecked = dontShowAgainChecked;
        }
    }
}
