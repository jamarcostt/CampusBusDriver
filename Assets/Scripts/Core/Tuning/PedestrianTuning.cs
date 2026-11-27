using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros configurables de peatones en cruces y pasajeros caminando (JUG-15, JUG-16, ECO-13).
    /// </summary>
    public readonly struct PedestrianTuning
    {
        /// <summary>Velocidad de cruce de peatones en pasos de cebra en m/s (JUG-16).</summary>
        public double CrossingSpeedMetersPerSecond { get; }

        /// <summary>Tiempo de espera en el bordillo antes de iniciar el cruce en segundos reales (JUG-16).</summary>
        public double WaitAtCurbSeconds { get; }

        /// <summary>Velocidad mínima del autobús en km/h para registrar un atropello (JUG-16).</summary>
        public double MinRunOverSpeedKmh { get; }

        /// <summary>Tiempo de recuperación tras un atropello en segundos reales (JUG-16).</summary>
        public double RunOverCooldownSeconds { get; }

        /// <summary>Velocidad de desplazamiento de pasajeros en paradas en m/s (JUG-15).</summary>
        public double PassengerWalkSpeedMetersPerSecond { get; }

        /// <summary>
        /// Crea la configuración de peatones validando velocidades positivas y tiempos/umbrales no negativos.
        /// </summary>
        public PedestrianTuning(
            double crossingSpeedMetersPerSecond,
            double waitAtCurbSeconds,
            double minRunOverSpeedKmh,
            double runOverCooldownSeconds,
            double passengerWalkSpeedMetersPerSecond)
        {
            ValidatePositiveFinite(crossingSpeedMetersPerSecond, nameof(crossingSpeedMetersPerSecond));
            ValidateNonNegativeFinite(waitAtCurbSeconds, nameof(waitAtCurbSeconds));
            ValidateNonNegativeFinite(minRunOverSpeedKmh, nameof(minRunOverSpeedKmh));
            ValidateNonNegativeFinite(runOverCooldownSeconds, nameof(runOverCooldownSeconds));
            ValidatePositiveFinite(passengerWalkSpeedMetersPerSecond, nameof(passengerWalkSpeedMetersPerSecond));

            CrossingSpeedMetersPerSecond = crossingSpeedMetersPerSecond;
            WaitAtCurbSeconds = waitAtCurbSeconds;
            MinRunOverSpeedKmh = minRunOverSpeedKmh;
            RunOverCooldownSeconds = runOverCooldownSeconds;
            PassengerWalkSpeedMetersPerSecond = passengerWalkSpeedMetersPerSecond;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static PedestrianTuning Default => new PedestrianTuning(
            crossingSpeedMetersPerSecond: 1.4,
            waitAtCurbSeconds: 1.5,
            minRunOverSpeedKmh: 3.0,
            runOverCooldownSeconds: 2.0,
            passengerWalkSpeedMetersPerSecond: 1.6);

        private static void ValidatePositiveFinite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
            {
                throw new ArgumentException("El valor debe ser un número finito y mayor que cero.", paramName);
            }
        }

        private static void ValidateNonNegativeFinite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                throw new ArgumentException("El valor debe ser un número finito y no negativo.", paramName);
            }
        }
    }
}
