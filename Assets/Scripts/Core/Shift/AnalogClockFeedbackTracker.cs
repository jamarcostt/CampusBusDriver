using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Rastreador puro de transiciones horarias y última hora para disparar feedback visual del reloj analógico.
    /// </summary>
    public sealed class AnalogClockFeedbackTracker
    {
        /// <summary>Duración por defecto del pulso horario en segundos.</summary>
        public const float DefaultPulseDurationSeconds = 0.85f;

        /// <summary>Duración por defecto de la sacudida de última hora en segundos.</summary>
        public const float DefaultWiggleDurationSeconds = 1.25f;

        /// <summary>Umbral en minutos de juego restantes para activar el aviso de última hora.</summary>
        public const double FinalHourThresholdGameMinutes = 60.0;

        /// <summary>Incremento máximo de escala durante el pulso horario.</summary>
        public const float PulseMaxScaleBoost = 0.12f;

        /// <summary>Ángulo máximo de sacudida en grados durante la última hora.</summary>
        public const float WiggleMaxAngleDegrees = 10.5f;

        /// <summary>Número de ciclos de oscilación durante la sacudida de última hora.</summary>
        public const float WiggleCycles = 5.0f;

        /// <summary>Incremento máximo de escala durante la sacudida de última hora.</summary>
        public const float WiggleScaleBoost = 0.06f;

        private readonly float _pulseDurationSeconds;
        private readonly float _wiggleDurationSeconds;

        private bool _hasBaseline;
        private int _lastCompletedWholeHour;
        private bool _wasAboveFinalHour;
        private bool _finalHourWiggleTriggered;

        private AnalogClockEffectKind _activeEffect;
        private float _elapsedEffectSeconds;
        private float _activeDurationSeconds;

        /// <summary>Estado actual del efecto de retroalimentación.</summary>
        public AnalogClockEffectState CurrentState { get; private set; } = AnalogClockEffectState.Idle;

        /// <summary>Indica si hay un efecto reproduciéndose actualmente.</summary>
        public bool IsPlaying => CurrentState.IsPlaying;

        /// <summary>
        /// Crea un rastreador con las duraciones por defecto o personalizadas.
        /// </summary>
        public AnalogClockFeedbackTracker(
            float pulseDurationSeconds = DefaultPulseDurationSeconds,
            float wiggleDurationSeconds = DefaultWiggleDurationSeconds)
        {
            _pulseDurationSeconds = pulseDurationSeconds > 0f ? pulseDurationSeconds : DefaultPulseDurationSeconds;
            _wiggleDurationSeconds = wiggleDurationSeconds > 0f ? wiggleDurationSeconds : DefaultWiggleDurationSeconds;
            Reset();
        }

        /// <summary>
        /// Reinicia la línea base y detiene cualquier efecto activo.
        /// </summary>
        public void Reset()
        {
            _hasBaseline = false;
            _lastCompletedWholeHour = 0;
            _wasAboveFinalHour = false;
            _finalHourWiggleTriggered = false;
            _activeEffect = AnalogClockEffectKind.None;
            _elapsedEffectSeconds = 0f;
            _activeDurationSeconds = 0f;
            CurrentState = AnalogClockEffectState.Idle;
        }

        /// <summary>
        /// Evalúa si el avance de la jornada ha cruzado una hora completa o el umbral de la última hora.
        /// </summary>
        public AnalogClockEffectKind EvaluateTransition(
            ShiftSchedule schedule,
            double elapsedGameMinutes,
            bool isShiftRunning)
        {
            if (!isShiftRunning)
            {
                return AnalogClockEffectKind.None;
            }

            double duration = Math.Max(0.0, schedule.DurationGameMinutes);
            double clampedElapsed = ClampElapsed(elapsedGameMinutes, duration);
            double remaining = Math.Max(0.0, duration - clampedElapsed);
            int completedWholeHours = (int)Math.Floor(clampedElapsed / AnalogClockCalculator.MinutesPerHour);

            if (!_hasBaseline)
            {
                _hasBaseline = true;
                _lastCompletedWholeHour = completedWholeHours;
                _wasAboveFinalHour = remaining > FinalHourThresholdGameMinutes;
                _finalHourWiggleTriggered = false;
                return AnalogClockEffectKind.None;
            }

            if (remaining <= 0.0)
            {
                _lastCompletedWholeHour = Math.Max(_lastCompletedWholeHour, completedWholeHours);
                _wasAboveFinalHour = false;
                return AnalogClockEffectKind.None;
            }

            if (_wasAboveFinalHour && remaining <= FinalHourThresholdGameMinutes && !_finalHourWiggleTriggered)
            {
                _finalHourWiggleTriggered = true;
                _wasAboveFinalHour = false;
                _lastCompletedWholeHour = Math.Max(_lastCompletedWholeHour, completedWholeHours);
                StartEffect(AnalogClockEffectKind.FinalHourWiggle, _wiggleDurationSeconds);
                return AnalogClockEffectKind.FinalHourWiggle;
            }

            _wasAboveFinalHour = remaining > FinalHourThresholdGameMinutes;

            if (completedWholeHours > _lastCompletedWholeHour)
            {
                _lastCompletedWholeHour = completedWholeHours;
                StartEffect(AnalogClockEffectKind.HourlyPulse, _pulseDurationSeconds);
                return AnalogClockEffectKind.HourlyPulse;
            }

            return AnalogClockEffectKind.None;
        }

        /// <summary>
        /// Avanza el efecto activo en segundos de tiempo real y devuelve el estado resultante.
        /// </summary>
        public AnalogClockEffectState Advance(float deltaSeconds)
        {
            if (_activeEffect == AnalogClockEffectKind.None)
            {
                CurrentState = AnalogClockEffectState.Idle;
                return CurrentState;
            }

            float safeDelta = float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds < 0f
                ? 0f
                : deltaSeconds;

            _elapsedEffectSeconds += safeDelta;
            if (_activeDurationSeconds <= 0f || _elapsedEffectSeconds >= _activeDurationSeconds)
            {
                _activeEffect = AnalogClockEffectKind.None;
                _elapsedEffectSeconds = 0f;
                _activeDurationSeconds = 0f;
                CurrentState = AnalogClockEffectState.Idle;
                return CurrentState;
            }

            float t = _elapsedEffectSeconds / _activeDurationSeconds;
            float scale;
            float rotationOffset;

            if (_activeEffect == AnalogClockEffectKind.HourlyPulse)
            {
                scale = 1f + MathF.Sin(MathF.PI * t) * PulseMaxScaleBoost;
                rotationOffset = 0f;
            }
            else
            {
                float envelope = MathF.Sin(MathF.PI * t) * (1f - 0.35f * t);
                rotationOffset = MathF.Sin(t * 2f * MathF.PI * WiggleCycles) * WiggleMaxAngleDegrees * envelope;
                scale = 1f + MathF.Sin(MathF.PI * t) * WiggleScaleBoost;
            }

            CurrentState = new AnalogClockEffectState(_activeEffect, t, scale, rotationOffset);
            return CurrentState;
        }

        private void StartEffect(AnalogClockEffectKind effectKind, float durationSeconds)
        {
            _activeEffect = effectKind;
            _elapsedEffectSeconds = 0f;
            _activeDurationSeconds = durationSeconds;
            CurrentState = new AnalogClockEffectState(effectKind, 0f, 1f, 0f);
        }

        private static double ClampElapsed(double elapsedGameMinutes, double duration)
        {
            if (double.IsNaN(elapsedGameMinutes) || double.IsNegativeInfinity(elapsedGameMinutes))
            {
                return 0.0;
            }

            if (double.IsPositiveInfinity(elapsedGameMinutes))
            {
                return duration;
            }

            if (elapsedGameMinutes <= 0.0)
            {
                return 0.0;
            }

            return elapsedGameMinutes >= duration ? duration : elapsedGameMinutes;
        }
    }
}
