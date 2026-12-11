using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Stress
{
    /// <summary>
    /// Implementación pura del medidor de estrés con soporte de mejora de comodidad y zona roja (EST-01..EST-07).
    /// </summary>
    public sealed class StressMeter : IStressMeter
    {
        private readonly StressTuning _tuning;
        private readonly int _comfortLevel;
        private readonly double _comfortFactor;

        private double _value;
        private double _redZoneSeconds;
        private bool _hadStressIncreaseSinceLastAdvance;
        private bool _anyStressIncreaseRecorded;

        /// <summary>
        /// Crea un medidor de estrés iniciado en el mínimo configurado (0 por defecto).
        /// </summary>
        public StressMeter(StressTuning tuning, int comfortLevel = 0)
        {
            _tuning = tuning;
            _comfortLevel = Math.Max(0, Math.Min(tuning.MaxComfortLevel, comfortLevel));
            _comfortFactor = 1.0 - (_comfortLevel * tuning.ComfortReductionPerLevel);
            _value = tuning.MinStress;
            _redZoneSeconds = 0.0;
            _hadStressIncreaseSinceLastAdvance = false;
        }

        /// <inheritdoc />
        public double Value => _value;

        /// <inheritdoc />
        public double Normalized
        {
            get
            {
                double range = _tuning.MaxStress - _tuning.MinStress;
                if (range <= 0.0)
                {
                    return 0.0;
                }

                double ratio = (_value - _tuning.MinStress) / range;
                return Math.Max(0.0, Math.Min(1.0, ratio));
            }
        }

        /// <inheritdoc />
        public StressThresholdZone Zone => EvaluateZone(_value);

        /// <inheritdoc />
        public double RedZoneSeconds => _redZoneSeconds;

        /// <summary>Indica si el estrés llegó a incrementarse en algún momento de la jornada.</summary>
        public bool HasAnyStressIncrease => _anyStressIncreaseRecorded;

        /// <inheritdoc />
        public int ComfortLevel => _comfortLevel;

        /// <inheritdoc />
        public StressSnapshot Snapshot => new StressSnapshot(
            _value,
            Normalized,
            Zone,
            _redZoneSeconds);

        /// <inheritdoc />
        public event Action<StressSnapshot> StressChanged;

        /// <inheritdoc />
        public event Action<StressThresholdZone> ZoneChanged;

        /// <inheritdoc />
        public void Reset()
        {
            _hadStressIncreaseSinceLastAdvance = false;
            _anyStressIncreaseRecorded = false;
            ApplyState(_tuning.MinStress, 0.0);
        }

        /// <inheritdoc />
        public void ApplyHorn()
        {
            ApplyIncrease(_tuning.HornIncrease);
        }

        /// <inheritdoc />
        public void ApplyCollision()
        {
            ApplyIncrease(_tuning.CollisionIncrease);
        }

        /// <inheritdoc />
        public void ApplyPedestrianRunOver()
        {
            ApplyIncrease(_tuning.PedestrianRunOverIncrease);
        }

        /// <inheritdoc />
        public void ApplyIncrease(double rawAmount)
        {
            if (double.IsNaN(rawAmount) || double.IsInfinity(rawAmount) || rawAmount < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(rawAmount),
                    "El incremento de estrés debe ser un número finito no negativo.");
            }

            if (rawAmount == 0.0)
            {
                return;
            }

            // Bloquea la reducción por tiempo limpio en el siguiente paso incluso si ya estaba en el máximo.
            _hadStressIncreaseSinceLastAdvance = true;
            _anyStressIncreaseRecorded = true;

            double effectiveIncrease = rawAmount * _comfortFactor;
            ApplyState(_value + effectiveIncrease, _redZoneSeconds);
        }

        /// <inheritdoc />
        public void ApplyGoodStop()
        {
            ApplyState(_value - _tuning.GoodStopReduction, _redZoneSeconds);
        }

        /// <inheritdoc />
        public void Advance(double realDeltaSeconds, bool isSpeeding)
        {
            if (double.IsNaN(realDeltaSeconds) || double.IsInfinity(realDeltaSeconds) || realDeltaSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(realDeltaSeconds),
                    "El delta de tiempo real debe ser un número finito no negativo.");
            }

            if (realDeltaSeconds <= 0.0)
            {
                return;
            }

            bool wasInRedZone = _value >= _tuning.RedThreshold;
            double nextValue = _value;

            if (isSpeeding)
            {
                nextValue += _tuning.SpeedingIncreasePerSecond * realDeltaSeconds * _comfortFactor;
            }
            else if (!_hadStressIncreaseSinceLastAdvance)
            {
                nextValue -= _tuning.CleanTimeReductionPerSecond * realDeltaSeconds;
            }

            nextValue = ClampStress(nextValue);
            bool isInRedZone = wasInRedZone || nextValue >= _tuning.RedThreshold;
            double nextRedZoneSeconds = isInRedZone
                ? _redZoneSeconds + realDeltaSeconds
                : _redZoneSeconds;

            _hadStressIncreaseSinceLastAdvance = false;
            ApplyState(nextValue, nextRedZoneSeconds);
        }

        private void ApplyState(double targetValue, double targetRedZoneSeconds)
        {
            double clampedValue = ClampStress(targetValue);
            StressThresholdZone previousZone = EvaluateZone(_value);
            StressThresholdZone nextZone = EvaluateZone(clampedValue);

            bool valueChanged = clampedValue != _value;
            bool redZoneChanged = targetRedZoneSeconds != _redZoneSeconds;
            bool zoneChanged = nextZone != previousZone;

            if (!valueChanged && !redZoneChanged && !zoneChanged)
            {
                return;
            }

            _value = clampedValue;
            _redZoneSeconds = targetRedZoneSeconds;

            StressChanged?.Invoke(Snapshot);

            if (zoneChanged)
            {
                ZoneChanged?.Invoke(nextZone);
            }
        }

        private double ClampStress(double value)
        {
            return Math.Max(_tuning.MinStress, Math.Min(_tuning.MaxStress, value));
        }

        private StressThresholdZone EvaluateZone(double value)
        {
            if (value >= _tuning.RedThreshold)
            {
                return StressThresholdZone.Red;
            }

            if (value >= _tuning.YellowThreshold)
            {
                return StressThresholdZone.Yellow;
            }

            return StressThresholdZone.Green;
        }
    }
}
