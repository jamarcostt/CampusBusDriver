using System;

namespace CampusBusDriver.Core.Help
{
    /// <summary>
    /// Contrato de la máquina de estados del panel de ayuda de conducción.
    /// </summary>
    public interface IHelpPanelStateMachine
    {
        HelpPanelSnapshot Snapshot { get; }
        bool IsOpen { get; }
        event Action<HelpPanelSnapshot> StateChanged;

        bool ShouldAutoShowAtShiftStart(bool hideShiftStartHelp);
        HelpPanelSnapshot OpenFromPause();
        bool TryOpenAtShiftStart(bool hideShiftStartHelp, out HelpPanelSnapshot snapshot);
        HelpPanelSnapshot SetDontShowAgain(bool isChecked);
        HelpCloseResult Close();
    }

    /// <summary>
    /// Máquina de estados pura para coordinar la apertura, preferencia de ocultación y cierre del panel de ayuda.
    /// </summary>
    public sealed class HelpPanelStateMachine : IHelpPanelStateMachine
    {
        private HelpPanelSnapshot _snapshot;

        public HelpPanelSnapshot Snapshot => _snapshot;
        public bool IsOpen => _snapshot.IsOpen;

        public event Action<HelpPanelSnapshot> StateChanged;

        public HelpPanelStateMachine()
        {
            _snapshot = new HelpPanelSnapshot(
                isOpen: false,
                mode: HelpPanelMode.PauseMenu,
                showDontShowAgainOption: false,
                dontShowAgainChecked: false);
        }

        public bool ShouldAutoShowAtShiftStart(bool hideShiftStartHelp)
        {
            return !hideShiftStartHelp;
        }

        public HelpPanelSnapshot OpenFromPause()
        {
            _snapshot = new HelpPanelSnapshot(
                isOpen: true,
                mode: HelpPanelMode.PauseMenu,
                showDontShowAgainOption: false,
                dontShowAgainChecked: false);

            StateChanged?.Invoke(_snapshot);
            return _snapshot;
        }

        public bool TryOpenAtShiftStart(bool hideShiftStartHelp, out HelpPanelSnapshot snapshot)
        {
            if (!ShouldAutoShowAtShiftStart(hideShiftStartHelp))
            {
                snapshot = _snapshot;
                return false;
            }

            _snapshot = new HelpPanelSnapshot(
                isOpen: true,
                mode: HelpPanelMode.ShiftStart,
                showDontShowAgainOption: true,
                dontShowAgainChecked: false);

            snapshot = _snapshot;
            StateChanged?.Invoke(_snapshot);
            return true;
        }

        public HelpPanelSnapshot SetDontShowAgain(bool isChecked)
        {
            if (!_snapshot.IsOpen || !_snapshot.ShowDontShowAgainOption)
            {
                return _snapshot;
            }

            if (_snapshot.DontShowAgainChecked == isChecked)
            {
                return _snapshot;
            }

            _snapshot = new HelpPanelSnapshot(
                isOpen: true,
                mode: _snapshot.Mode,
                showDontShowAgainOption: true,
                dontShowAgainChecked: isChecked);

            StateChanged?.Invoke(_snapshot);
            return _snapshot;
        }

        public HelpCloseResult Close()
        {
            if (!_snapshot.IsOpen)
            {
                return new HelpCloseResult(
                    wasOpen: false,
                    previousMode: _snapshot.Mode,
                    shouldPersistHideShiftStartHelp: false,
                    shouldReturnToPauseMenu: false,
                    shouldStartShift: false);
            }

            HelpPanelMode previousMode = _snapshot.Mode;
            bool shouldPersistHide = previousMode == HelpPanelMode.ShiftStart && _snapshot.DontShowAgainChecked;
            bool shouldReturnToPause = previousMode == HelpPanelMode.PauseMenu;
            bool shouldStartShift = previousMode == HelpPanelMode.ShiftStart;

            _snapshot = new HelpPanelSnapshot(
                isOpen: false,
                mode: previousMode,
                showDontShowAgainOption: false,
                dontShowAgainChecked: false);

            StateChanged?.Invoke(_snapshot);

            return new HelpCloseResult(
                wasOpen: true,
                previousMode: previousMode,
                shouldPersistHideShiftStartHelp: shouldPersistHide,
                shouldReturnToPauseMenu: shouldReturnToPause,
                shouldStartShift: shouldStartShift);
        }
    }
}
