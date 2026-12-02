namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Constantes de calibración por defecto para la detección robusta de atasco del autobús.
    /// </summary>
    public static class StuckDetectionConstants
    {
        /// <summary>Segundos acumulados con ruedas motrices en el aire para declarar atasco.</summary>
        public const float DriveWheelsAirborneThresholdSeconds = 1.2f;

        /// <summary>Segundos acumulados con la mayoría de ruedas en el aire (chasis empanzado).</summary>
        public const float MajorityAirborneThresholdSeconds = 1.0f;

        /// <summary>Producto escalar mínimo respecto a la vertical (~35 grados de inclinación).</summary>
        public const float TiltAngleThresholdDot = 0.82f;

        /// <summary>Segundos acumulados con inclinación excesiva para declarar atasco.</summary>
        public const float TiltThresholdSeconds = 1.5f;

        /// <summary>Segundos acumulados de esfuerzo contra obstáculo para declarar atasco.</summary>
        public const float ObstacleEffortAccumulatorThresholdSeconds = 2.2f;

        /// <summary>Tasa de decaimiento por segundo del acumulador de esfuerzo sin pedal (leaky-bucket).</summary>
        public const float EffortAccumulatorDecayRate = 0.4f;

        /// <summary>Velocidad lineal máxima (km/h) para considerar el vehículo inmovilizado.</summary>
        public const float MaxLinearSpeedForStuckKmh = 1.0f;

        /// <summary>Velocidad lineal al cuadrado máxima (m²/s²) para considerar atasco por obstáculo.</summary>
        public const float MaxLinearSpeedSqrForObstacleStuck = 0.15f;

        /// <summary>Velocidad máxima (km/h) bajo la cual se evalúan causas de ruedas en el aire.</summary>
        public const float MaxSpeedForAirborneStuckKmh = 15.0f;

        /// <summary>Entrada mínima de pedal (acelerador o freno) para considerar intención de movimiento.</summary>
        public const float MinPedalInputThreshold = 0.1f;

        /// <summary>Velocidad real (km/h) que reinicia de inmediato el acumulador de esfuerzo.</summary>
        public const float RecoverySpeedKmh = 5.0f;

        /// <summary>Velocidad lineal al cuadrado (m²/s²) que reinicia de inmediato el acumulador de esfuerzo.</summary>
        public const float RecoveryLinearSpeedSqr = 2.0f;
    }
}
