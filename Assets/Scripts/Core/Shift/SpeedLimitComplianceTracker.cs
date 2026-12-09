using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Evalúa el cumplimiento del límite de velocidad de la vía aplicando tolerancia y una ventana de gracia
    /// cuando el límite desciende bruscamente entre tramos.
    /// </summary>
    public sealed class SpeedLimitComplianceTracker
    {
        public const double DefaultToleranceKmh = 5.0;
        public const double DefaultDropGraceSeconds = 3.5;

        private bool _hasLastLimit;
        private double _lastLimitKmh;
        private double _graceRemainingSeconds;
        private double _graceCeilingKmh;

        public double ToleranceKmh { get; }
        public double DropGraceSeconds { get; }
        public bool IsInGraceWindow => _graceRemainingSeconds > 0.0;
        public bool IsExceedingLimit { get; private set; }

        public SpeedLimitComplianceTracker(
            double toleranceKmh = DefaultToleranceKmh,
            double dropGraceSeconds = DefaultDropGraceSeconds)
        {
            ToleranceKmh = toleranceKmh > 0.0 && !double.IsNaN(toleranceKmh) && !double.IsInfinity(toleranceKmh)
                ? toleranceKmh
                : 0.0;
            DropGraceSeconds = dropGraceSeconds > 0.0 && !double.IsNaN(dropGraceSeconds) && !double.IsInfinity(dropGraceSeconds)
                ? dropGraceSeconds
                : 0.0;
        }

        public bool Evaluate(double currentSpeedKmh, double effectiveLimitKmh, double deltaSeconds)
        {
            if (_hasLastLimit && effectiveLimitKmh < _lastLimitKmh - 0.5)
            {
                _graceRemainingSeconds = DropGraceSeconds;
                _graceCeilingKmh = Math.Max(_graceCeilingKmh, _lastLimitKmh);
            }

            if (_graceRemainingSeconds > 0.0)
            {
                _graceRemainingSeconds = Math.Max(0.0, _graceRemainingSeconds - Math.Max(0.0, deltaSeconds));
                if (currentSpeedKmh <= effectiveLimitKmh + ToleranceKmh || _graceRemainingSeconds <= 0.0)
                {
                    _graceRemainingSeconds = 0.0;
                    _graceCeilingKmh = 0.0;
                }
            }

            _lastLimitKmh = effectiveLimitKmh;
            _hasLastLimit = true;

            double allowedSpeed = (_graceRemainingSeconds > 0.0
                ? Math.Max(effectiveLimitKmh, _graceCeilingKmh)
                : effectiveLimitKmh) + ToleranceKmh;

            IsExceedingLimit = currentSpeedKmh > allowedSpeed;
            return IsExceedingLimit;
        }

        public void Reset()
        {
            _hasLastLimit = false;
            _lastLimitKmh = 0.0;
            _graceRemainingSeconds = 0.0;
            _graceCeilingKmh = 0.0;
            IsExceedingLimit = false;
        }
    }
}
