using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Detector puro de dominio para identificar si el autobús está atascado mediante múltiples
    /// criterios físicos y un integrador leaky-bucket para esfuerzo contra obstáculos.
    /// </summary>
    public sealed class BusStuckDetector
    {
        private readonly BusStuckThresholds _thresholds;
        private float _driveWheelsAirborneTimerSeconds;
        private float _majorityAirborneTimerSeconds;
        private float _tiltTimerSeconds;
        private float _effortAccumulatorSeconds;

        /// <summary>Umbrales activos utilizados por el detector.</summary>
        public BusStuckThresholds Thresholds => _thresholds;

        /// <summary>Último estado de atasco evaluado por el detector.</summary>
        public BusStuckState CurrentState { get; private set; }

        /// <summary>Último resultado completo de evaluación.</summary>
        public StuckEvaluationResult CurrentResult { get; private set; }

        /// <summary>Indica si el autobús está actualmente atascado.</summary>
        public bool IsStuck => CurrentResult.IsStuck;

        /// <summary>Motivo actual del atasco, o <see cref="BusStuckReason.None"/> si no está atascado.</summary>
        public BusStuckReason Reason => CurrentResult.Reason;

        /// <summary>Evento emitido cuando cambia el estado o el motivo de atasco.</summary>
        public event Action<StuckEvaluationResult> StuckStateChanged;

        /// <summary>
        /// Crea un detector con los umbrales predeterminados.
        /// </summary>
        public BusStuckDetector()
            : this(BusStuckThresholds.Default)
        {
        }

        /// <summary>
        /// Crea un detector con los umbrales especificados.
        /// </summary>
        public BusStuckDetector(BusStuckThresholds thresholds)
        {
            _thresholds = thresholds;
            CurrentState = BusStuckState.NotStuck;
            CurrentResult = StuckEvaluationResult.NotStuck;
        }

        /// <summary>
        /// Evalúa la telemetría física actual del autobús, actualiza los acumuladores
        /// y devuelve el resultado de detección resultante.
        /// </summary>
        public StuckEvaluationResult Evaluate(
            float deltaTime,
            float speedKmh,
            float linearSpeedSqrMagnitude,
            float throttleInput,
            float brakeInput,
            float uprightDot,
            int groundedWheelCount,
            bool driveWheelsGrounded)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            {
                return CurrentResult;
            }

            float absSpeedKmh = Math.Abs(speedKmh);

            // Causa A: Ruedas motrices en el aire a baja velocidad.
            if (!driveWheelsGrounded && absSpeedKmh < _thresholds.MaxSpeedForAirborneStuckKmh)
            {
                _driveWheelsAirborneTimerSeconds += deltaTime;
            }
            else
            {
                _driveWheelsAirborneTimerSeconds = 0f;
            }

            // Causa B: Chasis empanzado (<= 1 rueda apoyada) a baja velocidad.
            if (groundedWheelCount <= 1 && absSpeedKmh < _thresholds.MaxSpeedForAirborneStuckKmh)
            {
                _majorityAirborneTimerSeconds += deltaTime;
            }
            else
            {
                _majorityAirborneTimerSeconds = 0f;
            }

            // Causa C: Inclinación excesiva o vuelco.
            if (uprightDot < _thresholds.TiltAngleThresholdDot)
            {
                _tiltTimerSeconds += deltaTime;
            }
            else
            {
                _tiltTimerSeconds = 0f;
            }

            // Causa D: Inmovilizado con contacto (integrador leaky-bucket).
            if (absSpeedKmh >= _thresholds.RecoverySpeedKmh ||
                linearSpeedSqrMagnitude >= _thresholds.RecoveryLinearSpeedSqr)
            {
                _effortAccumulatorSeconds = 0f;
            }
            else if (linearSpeedSqrMagnitude < _thresholds.MaxLinearSpeedSqrForObstacleStuck ||
                     absSpeedKmh < _thresholds.MaxLinearSpeedForStuckKmh)
            {
                bool hasPedalInput = Math.Abs(throttleInput) > _thresholds.MinPedalInput ||
                                     Math.Abs(brakeInput) > _thresholds.MinPedalInput;
                if (hasPedalInput)
                {
                    _effortAccumulatorSeconds += deltaTime;
                }
                else
                {
                    _effortAccumulatorSeconds = Math.Max(
                        0f,
                        _effortAccumulatorSeconds - _thresholds.EffortAccumulatorDecayRate * deltaTime);
                }
            }

            StuckEvaluationResult previousResult = CurrentResult;
            UpdateActiveState();

            if (CurrentResult.IsStuck != previousResult.IsStuck ||
                CurrentResult.Reason != previousResult.Reason)
            {
                StuckStateChanged?.Invoke(CurrentResult);
            }

            return CurrentResult;
        }

        /// <summary>
        /// Reinicia todos los acumuladores y restablece el estado a no atascado.
        /// </summary>
        public void Reset()
        {
            _driveWheelsAirborneTimerSeconds = 0f;
            _majorityAirborneTimerSeconds = 0f;
            _tiltTimerSeconds = 0f;
            _effortAccumulatorSeconds = 0f;

            bool wasStuck = CurrentResult.IsStuck;
            CurrentState = BusStuckState.NotStuck;
            CurrentResult = StuckEvaluationResult.NotStuck;

            if (wasStuck)
            {
                StuckStateChanged?.Invoke(CurrentResult);
            }
        }

        private void UpdateActiveState()
        {
            if (_tiltTimerSeconds >= _thresholds.TiltThresholdSeconds)
            {
                SetStuckState(BusStuckReason.ExcessiveTilt, _tiltTimerSeconds, _thresholds.TiltThresholdSeconds);
            }
            else if (_majorityAirborneTimerSeconds >= _thresholds.MajorityAirborneThresholdSeconds)
            {
                SetStuckState(
                    BusStuckReason.ChassisBeached,
                    _majorityAirborneTimerSeconds,
                    _thresholds.MajorityAirborneThresholdSeconds);
            }
            else if (_driveWheelsAirborneTimerSeconds >= _thresholds.DriveWheelsAirborneThresholdSeconds)
            {
                SetStuckState(
                    BusStuckReason.DriveWheelsAirborne,
                    _driveWheelsAirborneTimerSeconds,
                    _thresholds.DriveWheelsAirborneThresholdSeconds);
            }
            else if (_effortAccumulatorSeconds >= _thresholds.ObstacleEffortAccumulatorThresholdSeconds)
            {
                SetStuckState(
                    BusStuckReason.ImmobilizedWithContact,
                    _effortAccumulatorSeconds,
                    _thresholds.ObstacleEffortAccumulatorThresholdSeconds);
            }
            else
            {
                CurrentState = BusStuckState.NotStuck;
                CurrentResult = StuckEvaluationResult.NotStuck;
            }
        }

        private void SetStuckState(BusStuckReason reason, float accumulatedSeconds, float thresholdSeconds)
        {
            float confidence = thresholdSeconds > 0f
                ? Math.Min(1f, accumulatedSeconds / thresholdSeconds)
                : 1f;

            CurrentState = new BusStuckState(true, accumulatedSeconds, reason);
            CurrentResult = new StuckEvaluationResult(true, reason, confidence);
        }
    }
}
