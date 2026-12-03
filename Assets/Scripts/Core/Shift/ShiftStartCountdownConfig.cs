using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Configuración inmutable de tiempos para el conteo regresivo de inicio de jornada.
    /// </summary>
    public readonly struct ShiftStartCountdownConfig
    {
        private const float DefaultInitialLoadDelaySeconds = 1.0f;
        private const float DefaultDigitDurationSeconds = 1.0f;
        private const float DefaultGoDurationSeconds = 0.80f;
        private const float DefaultMaxStepDeltaSeconds = 0.10f;

        private const float MinLoadDelaySeconds = 0.0f;
        private const float MinStepDurationSeconds = 0.05f;
        private const float MinMaxStepDeltaSeconds = 0.01f;

        /// <summary>Retardo inicial tras cargar la escena antes de mostrar el primer dígito.</summary>
        public float InitialLoadDelaySeconds { get; }

        /// <summary>Duración de cada dígito ("3", "2", "1").</summary>
        public float DigitDurationSeconds { get; }

        /// <summary>Duración del paso final ("¡YA!").</summary>
        public float GoDurationSeconds { get; }

        /// <summary>Paso máximo permitido por llamada a Advance para evitar saltos por picos de frame.</summary>
        public float MaxStepDeltaSeconds { get; }

        /// <summary>Configuración por defecto.</summary>
        public static ShiftStartCountdownConfig Default => new ShiftStartCountdownConfig(
            DefaultInitialLoadDelaySeconds,
            DefaultDigitDurationSeconds,
            DefaultGoDurationSeconds,
            DefaultMaxStepDeltaSeconds);

        /// <summary>
        /// Crea una configuración validando mínimos seguros.
        /// </summary>
        public ShiftStartCountdownConfig(
            float initialLoadDelaySeconds = DefaultInitialLoadDelaySeconds,
            float digitDurationSeconds = DefaultDigitDurationSeconds,
            float goDurationSeconds = DefaultGoDurationSeconds,
            float maxStepDeltaSeconds = DefaultMaxStepDeltaSeconds)
        {
            InitialLoadDelaySeconds = Sanitize(initialLoadDelaySeconds, MinLoadDelaySeconds, DefaultInitialLoadDelaySeconds);
            DigitDurationSeconds = Sanitize(digitDurationSeconds, MinStepDurationSeconds, DefaultDigitDurationSeconds);
            GoDurationSeconds = Sanitize(goDurationSeconds, MinStepDurationSeconds, DefaultGoDurationSeconds);
            MaxStepDeltaSeconds = Sanitize(maxStepDeltaSeconds, MinMaxStepDeltaSeconds, DefaultMaxStepDeltaSeconds);
        }

        private static float Sanitize(float value, float minValue, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            return Math.Max(minValue, value);
        }
    }
}
