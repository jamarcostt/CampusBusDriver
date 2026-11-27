using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Implementación pura del ciclo de cruce de un peatón y registro de atropellos (JUG-16).
    /// </summary>
    public sealed class PedestrianCrossingModel : IPedestrianCrossingModel
    {
        private readonly PedestrianTuning _tuning;
        private readonly double _crossingLengthMeters;

        private PedestrianCrossingPhase _phase;
        private double _progress01;
        private bool _movingToEnd;
        private int _runOverCount;
        private double _phaseRemainingSeconds;

        /// <summary>
        /// Crea un modelo de cruce de peatón con la configuración y longitud especificadas.
        /// </summary>
        public PedestrianCrossingModel(
            PedestrianTuning tuning,
            double crossingLengthMeters,
            bool startAtOppositeCurb = false)
        {
            if (double.IsNaN(crossingLengthMeters) ||
                double.IsInfinity(crossingLengthMeters) ||
                crossingLengthMeters <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(crossingLengthMeters),
                    "La longitud del cruce debe ser un número finito mayor que cero.");
            }

            _tuning = tuning;
            _crossingLengthMeters = crossingLengthMeters;
            InitializeState(startAtOppositeCurb);
        }

        /// <inheritdoc />
        public PedestrianCrossingPhase Phase => _phase;

        /// <inheritdoc />
        public double Progress01 => _progress01;

        /// <inheritdoc />
        public bool MovingToEnd => _movingToEnd;

        /// <inheritdoc />
        public int RunOverCount => _runOverCount;

        /// <inheritdoc />
        public double CrossingLengthMeters => _crossingLengthMeters;

        /// <inheritdoc />
        public PedestrianCrossingSnapshot Snapshot => new PedestrianCrossingSnapshot(
            _phase,
            _progress01,
            _movingToEnd,
            _runOverCount);

        /// <inheritdoc />
        public event Action RunOverOccurred;

        /// <inheritdoc />
        public event Action<PedestrianCrossingSnapshot> StateChanged;

        /// <inheritdoc />
        public void Advance(double realDeltaSeconds)
        {
            if (double.IsNaN(realDeltaSeconds) ||
                double.IsInfinity(realDeltaSeconds) ||
                realDeltaSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(realDeltaSeconds),
                    "El delta de tiempo real debe ser un número finito no negativo.");
            }

            if (realDeltaSeconds <= 0.0)
            {
                return;
            }

            PedestrianCrossingPhase previousPhase = _phase;
            double previousProgress = _progress01;
            bool previousMovingToEnd = _movingToEnd;

            switch (_phase)
            {
                case PedestrianCrossingPhase.WaitingAtCurb:
                    _phaseRemainingSeconds -= realDeltaSeconds;
                    if (_phaseRemainingSeconds <= 0.0)
                    {
                        _phaseRemainingSeconds = 0.0;
                        _phase = PedestrianCrossingPhase.Crossing;
                    }

                    break;

                case PedestrianCrossingPhase.Crossing:
                    double deltaProgress = (_tuning.CrossingSpeedMetersPerSecond / _crossingLengthMeters) * realDeltaSeconds;
                    double nextProgress = _movingToEnd
                        ? _progress01 + deltaProgress
                        : _progress01 - deltaProgress;

                    const double arrivalEpsilon = 1e-12;
                    if (_movingToEnd && nextProgress >= 1.0 - arrivalEpsilon)
                    {
                        _progress01 = 1.0;
                        _movingToEnd = false;
                        _phase = PedestrianCrossingPhase.WaitingAtCurb;
                        _phaseRemainingSeconds = _tuning.WaitAtCurbSeconds;
                    }
                    else if (!_movingToEnd && nextProgress <= arrivalEpsilon)
                    {
                        _progress01 = 0.0;
                        _movingToEnd = true;
                        _phase = PedestrianCrossingPhase.WaitingAtCurb;
                        _phaseRemainingSeconds = _tuning.WaitAtCurbSeconds;
                    }
                    else
                    {
                        _progress01 = nextProgress;
                    }

                    break;

                case PedestrianCrossingPhase.KnockedDown:
                    _phaseRemainingSeconds -= realDeltaSeconds;
                    if (_phaseRemainingSeconds <= 0.0)
                    {
                        // Reposiciona en el bordillo de partida coherente con la dirección actual para poder volver a cruzar.
                        _progress01 = _movingToEnd ? 0.0 : 1.0;
                        _phase = PedestrianCrossingPhase.WaitingAtCurb;
                        _phaseRemainingSeconds = _tuning.WaitAtCurbSeconds;
                    }

                    break;
            }

            if (_phase != previousPhase ||
                _progress01 != previousProgress ||
                _movingToEnd != previousMovingToEnd)
            {
                StateChanged?.Invoke(Snapshot);
            }
        }

        /// <inheritdoc />
        public bool TryRegisterRunOver(double busSpeedKmh)
        {
            if (double.IsNaN(busSpeedKmh) ||
                double.IsInfinity(busSpeedKmh) ||
                busSpeedKmh < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(busSpeedKmh),
                    "La velocidad del autobús debe ser un número finito no negativo.");
            }

            if (_phase != PedestrianCrossingPhase.Crossing ||
                busSpeedKmh < _tuning.MinRunOverSpeedKmh)
            {
                return false;
            }

            _phase = PedestrianCrossingPhase.KnockedDown;
            _phaseRemainingSeconds = _tuning.RunOverCooldownSeconds;
            _runOverCount++;

            RunOverOccurred?.Invoke();
            StateChanged?.Invoke(Snapshot);
            return true;
        }

        /// <inheritdoc />
        public void Reset(bool startAtOppositeCurb = false)
        {
            PedestrianCrossingPhase previousPhase = _phase;
            double previousProgress = _progress01;
            bool previousMovingToEnd = _movingToEnd;
            int previousRunOverCount = _runOverCount;

            InitializeState(startAtOppositeCurb);

            if (_phase != previousPhase ||
                _progress01 != previousProgress ||
                _movingToEnd != previousMovingToEnd ||
                _runOverCount != previousRunOverCount)
            {
                StateChanged?.Invoke(Snapshot);
            }
        }

        private void InitializeState(bool startAtOppositeCurb)
        {
            _phase = PedestrianCrossingPhase.WaitingAtCurb;
            _progress01 = startAtOppositeCurb ? 1.0 : 0.0;
            _movingToEnd = !startAtOppositeCurb;
            _runOverCount = 0;
            _phaseRemainingSeconds = _tuning.WaitAtCurbSeconds;
        }
    }
}
