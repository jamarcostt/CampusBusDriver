using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros de generación y flujo de pasajeros (JUG-11/JUG-12).
    /// </summary>
    public readonly struct PassengerTuning
    {
        /// <summary>Fracción del total generado que se exige como objetivo (JUG-12).</summary>
        public double ObjectiveRatio { get; }

        /// <summary>Capacidad máxima del autobús.</summary>
        public int BusCapacity { get; }

        /// <summary>Segundos reales por pasajero al subir.</summary>
        public double BoardingSecondsPerPassenger { get; }

        /// <summary>Segundos reales por pasajero al bajar.</summary>
        public double AlightingSecondsPerPassenger { get; }

        /// <summary>Mínimo de pasajeros generados por parada (JUG-11).</summary>
        public int MinPassengersPerStop { get; }

        /// <summary>Máximo de pasajeros generados por parada (JUG-11).</summary>
        public int MaxPassengersPerStop { get; }

        /// <summary>
        /// Crea la configuración de pasajeros usando el rango de generación por defecto (1..6).
        /// </summary>
        public PassengerTuning(
            double objectiveRatio,
            int busCapacity,
            double boardingSecondsPerPassenger,
            double alightingSecondsPerPassenger)
            : this(
                objectiveRatio,
                busCapacity,
                boardingSecondsPerPassenger,
                alightingSecondsPerPassenger,
                minPassengersPerStop: 1,
                maxPassengersPerStop: 6)
        {
        }

        /// <summary>
        /// Crea la configuración de pasajeros validando ratio, capacidad y rango de generación.
        /// </summary>
        public PassengerTuning(
            double objectiveRatio,
            int busCapacity,
            double boardingSecondsPerPassenger,
            double alightingSecondsPerPassenger,
            int minPassengersPerStop,
            int maxPassengersPerStop)
        {
            if (objectiveRatio <= 0.0 || objectiveRatio > 1.0)
            {
                throw new ArgumentException("El ratio objetivo debe estar en (0, 1].", nameof(objectiveRatio));
            }

            if (busCapacity <= 0)
            {
                throw new ArgumentException("La capacidad debe ser mayor que cero.", nameof(busCapacity));
            }

            if (minPassengersPerStop < 1)
            {
                throw new ArgumentException("El mínimo de pasajeros por parada debe ser al menos uno.", nameof(minPassengersPerStop));
            }

            if (maxPassengersPerStop < minPassengersPerStop)
            {
                throw new ArgumentException("El máximo de pasajeros por parada no puede ser menor que el mínimo.", nameof(maxPassengersPerStop));
            }

            ObjectiveRatio = objectiveRatio;
            BusCapacity = busCapacity;
            BoardingSecondsPerPassenger = boardingSecondsPerPassenger;
            AlightingSecondsPerPassenger = alightingSecondsPerPassenger;
            MinPassengersPerStop = minPassengersPerStop;
            MaxPassengersPerStop = maxPassengersPerStop;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static PassengerTuning Default => new PassengerTuning(
            objectiveRatio: 0.65,
            busCapacity: 40,
            boardingSecondsPerPassenger: 0.5,
            alightingSecondsPerPassenger: 0.5,
            minPassengersPerStop: 1,
            maxPassengersPerStop: 6);
    }
}
