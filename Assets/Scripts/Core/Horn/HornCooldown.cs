using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Horn
{
    /// <summary>
    /// Implementación pura del enfriamiento del claxon con soporte de mejora (JUG-03, ECO-10).
    /// </summary>
    public sealed class HornCooldown : IHornCooldown
    {
        private readonly int _hornLevel;
        private readonly double _cooldownDurationSeconds;

        private double _remainingCooldownSeconds;

        /// <summary>
        /// Crea un controlador de enfriamiento para el claxon con el nivel de mejora indicado.
        /// </summary>
        public HornCooldown(HornTuning tuning, int hornLevel = 0)
        {
            _hornLevel = Math.Max(0, Math.Min(tuning.MaxHornUpgradeLevel, hornLevel));
            _cooldownDurationSeconds = tuning.GetEffectiveCooldownSeconds(_hornLevel);
            _remainingCooldownSeconds = 0.0;
        }

        /// <inheritdoc />
        public bool IsReady => _remainingCooldownSeconds <= 0.0;

        /// <inheritdoc />
        public double RemainingCooldownSeconds => _remainingCooldownSeconds;

        /// <inheritdoc />
        public double CooldownDurationSeconds => _cooldownDurationSeconds;

        /// <inheritdoc />
        public double CooldownProgress
        {
            get
            {
                if (_cooldownDurationSeconds <= 0.0 || IsReady)
                {
                    return 1.0;
                }

                double progress = 1.0 - (_remainingCooldownSeconds / _cooldownDurationSeconds);
                return Math.Max(0.0, Math.Min(1.0, progress));
            }
        }

        /// <inheritdoc />
        public int HornLevel => _hornLevel;

        /// <inheritdoc />
        public HornSnapshot Snapshot => new HornSnapshot(
            IsReady,
            _remainingCooldownSeconds,
            _cooldownDurationSeconds,
            CooldownProgress);

        /// <inheritdoc />
        public event Action Honked;

        /// <inheritdoc />
        public event Action<HornSnapshot> StateChanged;

        /// <inheritdoc />
        public bool TryHonk()
        {
            if (!IsReady)
            {
                return false;
            }

            _remainingCooldownSeconds = _cooldownDurationSeconds;
            Honked?.Invoke();
            StateChanged?.Invoke(Snapshot);
            return true;
        }

        /// <inheritdoc />
        public void Advance(double realDeltaSeconds)
        {
            if (double.IsNaN(realDeltaSeconds) || double.IsInfinity(realDeltaSeconds) || realDeltaSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(realDeltaSeconds),
                    "El delta de tiempo real debe ser un número finito no negativo.");
            }

            if (realDeltaSeconds <= 0.0 || IsReady)
            {
                return;
            }

            _remainingCooldownSeconds = Math.Max(0.0, _remainingCooldownSeconds - realDeltaSeconds);
            StateChanged?.Invoke(Snapshot);
        }

        /// <inheritdoc />
        public void Reset()
        {
            if (IsReady)
            {
                return;
            }

            _remainingCooldownSeconds = 0.0;
            StateChanged?.Invoke(Snapshot);
        }
    }
}
