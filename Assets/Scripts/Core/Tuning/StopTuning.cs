using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros de evaluación de paradas (JUG-17..JUG-21).
    /// </summary>
    public readonly struct StopTuning
    {
        /// <summary>Velocidad (km/h) por debajo de la cual se considera que el autobús está detenido.</summary>
        public double StoppedSpeedThresholdKmh { get; }

        /// <summary>Distancia máxima (m) a la acera para considerar una parada bien posicionada.</summary>
        public double CurbToleranceMeters { get; }

        /// <summary>
        /// Crea la configuración de paradas validando que ambos valores sean finitos y positivos.
        /// </summary>
        public StopTuning(double stoppedSpeedThresholdKmh, double curbToleranceMeters)
        {
            if (double.IsNaN(stoppedSpeedThresholdKmh) ||
                double.IsInfinity(stoppedSpeedThresholdKmh) ||
                stoppedSpeedThresholdKmh <= 0.0)
            {
                throw new ArgumentException("El umbral de velocidad debe ser finito y mayor que cero.", nameof(stoppedSpeedThresholdKmh));
            }

            if (double.IsNaN(curbToleranceMeters) ||
                double.IsInfinity(curbToleranceMeters) ||
                curbToleranceMeters <= 0.0)
            {
                throw new ArgumentException("La tolerancia de acera debe ser finita y mayor que cero.", nameof(curbToleranceMeters));
            }

            StoppedSpeedThresholdKmh = stoppedSpeedThresholdKmh;
            CurbToleranceMeters = curbToleranceMeters;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static StopTuning Default => new StopTuning(
            stoppedSpeedThresholdKmh: 1.0,
            curbToleranceMeters: 1.5);
    }
}
