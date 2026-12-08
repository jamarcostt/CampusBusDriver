using System;

namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Configuración inmutable para la generación por oleadas en pasos de cebra.
    /// </summary>
    public readonly struct CrosswalkWaveConfig
    {
        public int MinWaveSize { get; }
        public int MaxWaveSize { get; }
        public double MinCooldownSeconds { get; }
        public double MaxCooldownSeconds { get; }
        public double MaxStaggerSeconds { get; }
        public double WaitAtCurbWaveSeconds { get; }
        public double LateralSpacingMeters { get; }

        public static CrosswalkWaveConfig Default => new CrosswalkWaveConfig(
            minWaveSize: 1,
            maxWaveSize: 3,
            minCooldownSeconds: 7.0,
            maxCooldownSeconds: 15.0,
            maxStaggerSeconds: 1.2,
            waitAtCurbWaveSeconds: 0.7,
            lateralSpacingMeters: 0.85);

        public CrosswalkWaveConfig(
            int minWaveSize = 1,
            int maxWaveSize = 3,
            double minCooldownSeconds = 7.0,
            double maxCooldownSeconds = 15.0,
            double maxStaggerSeconds = 1.2,
            double waitAtCurbWaveSeconds = 0.7,
            double lateralSpacingMeters = 0.85)
        {
            if (minWaveSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(minWaveSize), "El tamaño mínimo de oleada debe ser >= 1.");
            }

            if (maxWaveSize < minWaveSize)
            {
                throw new ArgumentOutOfRangeException(nameof(maxWaveSize), "El tamaño máximo de oleada debe ser >= MinWaveSize.");
            }

            ValidateFiniteMin(minCooldownSeconds, 0.5, nameof(minCooldownSeconds));
            ValidateFiniteMin(maxCooldownSeconds, minCooldownSeconds, nameof(maxCooldownSeconds));
            ValidateFiniteMin(maxStaggerSeconds, 0.0, nameof(maxStaggerSeconds));
            ValidateFiniteMin(waitAtCurbWaveSeconds, 0.0, nameof(waitAtCurbWaveSeconds));
            ValidateFiniteMin(lateralSpacingMeters, 0.0, nameof(lateralSpacingMeters));

            MinWaveSize = minWaveSize;
            MaxWaveSize = maxWaveSize;
            MinCooldownSeconds = minCooldownSeconds;
            MaxCooldownSeconds = maxCooldownSeconds;
            MaxStaggerSeconds = maxStaggerSeconds;
            WaitAtCurbWaveSeconds = waitAtCurbWaveSeconds;
            LateralSpacingMeters = lateralSpacingMeters;
        }

        private static void ValidateFiniteMin(double value, double minValue, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < minValue)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    $"El valor debe ser un número finito >= {minValue}.");
            }
        }
    }
}
