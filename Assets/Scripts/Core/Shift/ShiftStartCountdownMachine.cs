using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Contrato de la máquina de estados del conteo regresivo de inicio de jornada.
    /// </summary>
    public interface IShiftStartCountdownMachine
    {
        /// <summary>Configuración activa del conteo regresivo.</summary>
        ShiftStartCountdownConfig Config { get; }

        /// <summary>Fotografía actual del estado.</summary>
        ShiftStartCountdownSnapshot Snapshot { get; }

        /// <summary>Se dispara cuando cambia el estado del conteo regresivo.</summary>
        event Action<ShiftStartCountdownSnapshot> Changed;

        /// <summary>Se dispara una única vez cuando la jornada queda iniciada.</summary>
        event Action ShiftStarted;

        /// <summary>Inicia la secuencia desde el comienzo de la escena.</summary>
        ShiftStartCountdownSnapshot Begin(bool helpOpenedAtShiftStart);

        /// <summary>Notifica que el panel de ayuda inicial se ha cerrado.</summary>
        ShiftStartCountdownSnapshot NotifyHelpClosed();

        /// <summary>Avanza el conteo regresivo según el delta de tiempo real.</summary>
        ShiftStartCountdownSnapshot Advance(float deltaSeconds);

        /// <summary>Fuerza la finalización inmediata del conteo regresivo.</summary>
        ShiftStartCountdownSnapshot ForceComplete();
    }

    /// <summary>
    /// Máquina de estados pura para el conteo regresivo 3-2-1-¡YA! al inicio de jornada.
    /// </summary>
    public sealed class ShiftStartCountdownMachine : IShiftStartCountdownMachine
    {
        private static readonly string[] DigitLabels = { "3", "2", "1" };
        private const string GoLabel = "¡YA!";

        private ShiftStartCountdownPhase _phase;
        private int _digitIndex;
        private float _stepElapsedSeconds;
        private float _sceneElapsedSeconds;
        private bool _hasShiftStarted;

        /// <inheritdoc />
        public ShiftStartCountdownConfig Config { get; }

        /// <inheritdoc />
        public ShiftStartCountdownSnapshot Snapshot => BuildSnapshot();

        /// <inheritdoc />
        public event Action<ShiftStartCountdownSnapshot> Changed;

        /// <inheritdoc />
        public event Action ShiftStarted;

        /// <summary>
        /// Crea una máquina de conteo regresivo con la configuración indicada (o por defecto si se omite).
        /// </summary>
        public ShiftStartCountdownMachine(ShiftStartCountdownConfig? config = null)
        {
            ShiftStartCountdownConfig resolved = config ?? ShiftStartCountdownConfig.Default;
            Config = resolved.DigitDurationSeconds <= 0f
                ? ShiftStartCountdownConfig.Default
                : resolved;

            _phase = ShiftStartCountdownPhase.NotInitialized;
            _digitIndex = 0;
            _stepElapsedSeconds = 0f;
            _sceneElapsedSeconds = 0f;
            _hasShiftStarted = false;
        }

        /// <inheritdoc />
        public ShiftStartCountdownSnapshot Begin(bool helpOpenedAtShiftStart)
        {
            _sceneElapsedSeconds = 0f;
            _stepElapsedSeconds = 0f;
            _digitIndex = 0;
            _hasShiftStarted = false;

            if (helpOpenedAtShiftStart)
            {
                _phase = ShiftStartCountdownPhase.WaitingForHelp;
            }
            else if (Config.InitialLoadDelaySeconds <= 0f)
            {
                _phase = ShiftStartCountdownPhase.CountingDown;
            }
            else
            {
                _phase = ShiftStartCountdownPhase.WaitingLoadDelay;
            }

            ShiftStartCountdownSnapshot snapshot = BuildSnapshot();
            Changed?.Invoke(snapshot);
            return snapshot;
        }

        /// <inheritdoc />
        public ShiftStartCountdownSnapshot NotifyHelpClosed()
        {
            if (_phase != ShiftStartCountdownPhase.WaitingForHelp)
            {
                return BuildSnapshot();
            }

            _stepElapsedSeconds = 0f;
            _digitIndex = 0;
            _phase = _sceneElapsedSeconds >= Config.InitialLoadDelaySeconds
                ? ShiftStartCountdownPhase.CountingDown
                : ShiftStartCountdownPhase.WaitingLoadDelay;

            ShiftStartCountdownSnapshot snapshot = BuildSnapshot();
            Changed?.Invoke(snapshot);
            return snapshot;
        }

        /// <inheritdoc />
        public ShiftStartCountdownSnapshot Advance(float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) ||
                float.IsInfinity(deltaSeconds) ||
                deltaSeconds <= 0f ||
                _phase == ShiftStartCountdownPhase.NotInitialized ||
                _phase == ShiftStartCountdownPhase.Completed)
            {
                return BuildSnapshot();
            }

            float stepDt = Math.Min(deltaSeconds, Config.MaxStepDeltaSeconds);
            _sceneElapsedSeconds += stepDt;

            bool startedNow = false;

            switch (_phase)
            {
                case ShiftStartCountdownPhase.WaitingForHelp:
                    break;

                case ShiftStartCountdownPhase.WaitingLoadDelay:
                    if (_sceneElapsedSeconds >= Config.InitialLoadDelaySeconds)
                    {
                        float carry = Math.Min(stepDt, _sceneElapsedSeconds - Config.InitialLoadDelaySeconds);
                        _phase = ShiftStartCountdownPhase.CountingDown;
                        _digitIndex = 0;
                        _stepElapsedSeconds = carry;
                        startedNow = AdvanceCountingDownAndGo();
                    }
                    break;

                case ShiftStartCountdownPhase.CountingDown:
                    _stepElapsedSeconds += stepDt;
                    startedNow = AdvanceCountingDownAndGo();
                    break;

                case ShiftStartCountdownPhase.ShowingGo:
                    _stepElapsedSeconds += stepDt;
                    AdvanceShowingGo();
                    break;
            }

            if (startedNow)
            {
                ShiftStarted?.Invoke();
            }

            ShiftStartCountdownSnapshot snapshot = BuildSnapshot();
            Changed?.Invoke(snapshot);
            return snapshot;
        }

        /// <inheritdoc />
        public ShiftStartCountdownSnapshot ForceComplete()
        {
            bool startedNow = false;
            if (!_hasShiftStarted)
            {
                _hasShiftStarted = true;
                startedNow = true;
            }

            _phase = ShiftStartCountdownPhase.Completed;
            _stepElapsedSeconds = 0f;
            _digitIndex = 0;

            if (startedNow)
            {
                ShiftStarted?.Invoke();
            }

            ShiftStartCountdownSnapshot snapshot = BuildSnapshot();
            Changed?.Invoke(snapshot);
            return snapshot;
        }

        private bool AdvanceCountingDownAndGo()
        {
            bool startedNow = false;

            while (_phase == ShiftStartCountdownPhase.CountingDown &&
                   _stepElapsedSeconds >= Config.DigitDurationSeconds)
            {
                _stepElapsedSeconds -= Config.DigitDurationSeconds;
                _digitIndex++;

                if (_digitIndex >= DigitLabels.Length)
                {
                    _phase = ShiftStartCountdownPhase.ShowingGo;
                    if (!_hasShiftStarted)
                    {
                        _hasShiftStarted = true;
                        startedNow = true;
                    }
                }
            }

            if (_phase == ShiftStartCountdownPhase.ShowingGo)
            {
                AdvanceShowingGo();
            }

            return startedNow;
        }

        private void AdvanceShowingGo()
        {
            if (_phase != ShiftStartCountdownPhase.ShowingGo)
            {
                return;
            }

            if (_stepElapsedSeconds >= Config.GoDurationSeconds)
            {
                _phase = ShiftStartCountdownPhase.Completed;
                _stepElapsedSeconds = 0f;
            }
        }

        private ShiftStartCountdownSnapshot BuildSnapshot()
        {
            bool isOverlayVisible = false;
            string displayText = string.Empty;
            bool isGoStep = false;
            float stepProgress01 = 0f;

            switch (_phase)
            {
                case ShiftStartCountdownPhase.CountingDown:
                    isOverlayVisible = true;
                    displayText = DigitLabels[_digitIndex];
                    isGoStep = false;
                    stepProgress01 = _stepElapsedSeconds / Config.DigitDurationSeconds;
                    break;

                case ShiftStartCountdownPhase.ShowingGo:
                    isOverlayVisible = true;
                    displayText = GoLabel;
                    isGoStep = true;
                    stepProgress01 = _stepElapsedSeconds / Config.GoDurationSeconds;
                    break;
            }

            return new ShiftStartCountdownSnapshot(
                _phase,
                isOverlayVisible,
                displayText,
                isGoStep,
                stepProgress01,
                _sceneElapsedSeconds,
                _hasShiftStarted);
        }
    }
}
