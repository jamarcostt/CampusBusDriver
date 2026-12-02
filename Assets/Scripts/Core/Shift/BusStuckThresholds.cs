namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Umbrales configurables para la detección robusta de atasco y vuelco del autobús.
    /// </summary>
    public readonly struct BusStuckThresholds
    {
        /// <summary>Segundos acumulados con ruedas motrices en el aire para declarar atasco.</summary>
        public float DriveWheelsAirborneThresholdSeconds { get; }

        /// <summary>Segundos acumulados con la mayoría de ruedas en el aire (chasis empanzado).</summary>
        public float MajorityAirborneThresholdSeconds { get; }

        /// <summary>Producto escalar mínimo entre el vector superior del autobús y la vertical del mundo.</summary>
        public float TiltAngleThresholdDot { get; }

        /// <summary>Segundos acumulados de inclinación excesiva para declarar atasco.</summary>
        public float TiltThresholdSeconds { get; }

        /// <summary>Segundos acumulados de esfuerzo bajo inmovilización con contacto para declarar atasco.</summary>
        public float ObstacleEffortAccumulatorThresholdSeconds { get; }

        /// <summary>Tasa de decaimiento por segundo del acumulador de esfuerzo sin entrada de pedal.</summary>
        public float EffortAccumulatorDecayRate { get; }

        /// <summary>Velocidad máxima (km/h) para considerar el vehículo inmovilizado con contacto.</summary>
        public float MaxLinearSpeedForStuckKmh { get; }

        /// <summary>Velocidad lineal al cuadrado máxima (m²/s²) para considerar atasco con contacto.</summary>
        public float MaxLinearSpeedSqrForObstacleStuck { get; }

        /// <summary>Velocidad máxima (km/h) para evaluar condiciones de ruedas en el aire.</summary>
        public float MaxSpeedForAirborneStuckKmh { get; }

        /// <summary>Entrada mínima de pedal (acelerador o freno) para considerar intención de movimiento.</summary>
        public float MinPedalInput { get; }

        /// <summary>Velocidad real (km/h) que reinicia inmediatamente el acumulador de esfuerzo.</summary>
        public float RecoverySpeedKmh { get; }

        /// <summary>Velocidad lineal al cuadrado (m²/s²) que reinicia inmediatamente el acumulador de esfuerzo.</summary>
        public float RecoveryLinearSpeedSqr { get; }

        /// <summary>Umbrales predeterminados del detector de atasco.</summary>
        public static BusStuckThresholds Default => new BusStuckThresholds(
            driveWheelsAirborneThresholdSeconds: StuckDetectionConstants.DriveWheelsAirborneThresholdSeconds,
            majorityAirborneThresholdSeconds: StuckDetectionConstants.MajorityAirborneThresholdSeconds,
            tiltAngleThresholdDot: StuckDetectionConstants.TiltAngleThresholdDot,
            tiltThresholdSeconds: StuckDetectionConstants.TiltThresholdSeconds,
            obstacleEffortAccumulatorThresholdSeconds: StuckDetectionConstants.ObstacleEffortAccumulatorThresholdSeconds,
            effortAccumulatorDecayRate: StuckDetectionConstants.EffortAccumulatorDecayRate,
            maxLinearSpeedForStuckKmh: StuckDetectionConstants.MaxLinearSpeedForStuckKmh,
            maxLinearSpeedSqrForObstacleStuck: StuckDetectionConstants.MaxLinearSpeedSqrForObstacleStuck,
            maxSpeedForAirborneStuckKmh: StuckDetectionConstants.MaxSpeedForAirborneStuckKmh,
            minPedalInput: StuckDetectionConstants.MinPedalInputThreshold,
            recoverySpeedKmh: StuckDetectionConstants.RecoverySpeedKmh,
            recoveryLinearSpeedSqr: StuckDetectionConstants.RecoveryLinearSpeedSqr);

        /// <summary>
        /// Crea un conjunto de umbrales de detección de atasco.
        /// </summary>
        public BusStuckThresholds(
            float driveWheelsAirborneThresholdSeconds,
            float majorityAirborneThresholdSeconds,
            float tiltAngleThresholdDot,
            float tiltThresholdSeconds,
            float obstacleEffortAccumulatorThresholdSeconds,
            float effortAccumulatorDecayRate,
            float maxLinearSpeedForStuckKmh,
            float maxLinearSpeedSqrForObstacleStuck,
            float maxSpeedForAirborneStuckKmh,
            float minPedalInput,
            float recoverySpeedKmh,
            float recoveryLinearSpeedSqr)
        {
            DriveWheelsAirborneThresholdSeconds = driveWheelsAirborneThresholdSeconds;
            MajorityAirborneThresholdSeconds = majorityAirborneThresholdSeconds;
            TiltAngleThresholdDot = tiltAngleThresholdDot;
            TiltThresholdSeconds = tiltThresholdSeconds;
            ObstacleEffortAccumulatorThresholdSeconds = obstacleEffortAccumulatorThresholdSeconds;
            EffortAccumulatorDecayRate = effortAccumulatorDecayRate;
            MaxLinearSpeedForStuckKmh = maxLinearSpeedForStuckKmh;
            MaxLinearSpeedSqrForObstacleStuck = maxLinearSpeedSqrForObstacleStuck;
            MaxSpeedForAirborneStuckKmh = maxSpeedForAirborneStuckKmh;
            MinPedalInput = minPedalInput;
            RecoverySpeedKmh = recoverySpeedKmh;
            RecoveryLinearSpeedSqr = recoveryLinearSpeedSqr;
        }
    }
}
