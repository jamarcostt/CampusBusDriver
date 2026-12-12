using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros configurables del sistema de estrés y mejora de comodidad (EST-01..EST-07, ECO-13, REP-07).
    /// </summary>
    public readonly struct StressTuning
    {
        /// <summary>Valor mínimo de estrés permitido.</summary>
        public double MinStress { get; }

        /// <summary>Valor máximo de estrés permitido.</summary>
        public double MaxStress { get; }

        /// <summary>Umbral de entrada a zona amarilla (EST-03).</summary>
        public double YellowThreshold { get; }

        /// <summary>Umbral de entrada a zona roja (EST-03).</summary>
        public double RedThreshold { get; }

        /// <summary>Subida base de estrés por uso del claxon (EST-05).</summary>
        public double HornIncrease { get; }

        /// <summary>Subida base de estrés por segundo real con exceso de velocidad (EST-05).</summary>
        public double SpeedingIncreasePerSecond { get; }

        /// <summary>Subida base de estrés por colisión (EST-05).</summary>
        public double CollisionIncrease { get; }

        /// <summary>Subida base de estrés por atropello de peatón (EST-05).</summary>
        public double PedestrianRunOverIncrease { get; }

        /// <summary>Fracción de reducción de subidas por cada nivel de Comodidad (EST-05).</summary>
        public double ComfortReductionPerLevel { get; }

        /// <summary>Nivel máximo de la mejora de Comodidad (EST-05).</summary>
        public int MaxComfortLevel { get; }

        /// <summary>Reducción de estrés por parada bien hecha (EST-06).</summary>
        public double GoodStopReduction { get; }

        /// <summary>Reducción de estrés por segundo real sin eventos de subida ni exceso de velocidad (EST-06).</summary>
        public double CleanTimeReductionPerSecond { get; }

        /// <summary>Penalización de reputación por segundo real en zona roja (REP-07).</summary>
        public double RedZoneReputationPenaltyPerSecond { get; }

        /// <summary>
        /// Crea la configuración de estrés validando rangos, umbrales y tasas no negativas.
        /// </summary>
        public StressTuning(
            double minStress,
            double maxStress,
            double yellowThreshold,
            double redThreshold,
            double hornIncrease,
            double speedingIncreasePerSecond,
            double collisionIncrease,
            double pedestrianRunOverIncrease,
            double comfortReductionPerLevel,
            int maxComfortLevel,
            double goodStopReduction,
            double cleanTimeReductionPerSecond,
            double redZoneReputationPenaltyPerSecond)
        {
            ValidateFinite(minStress, nameof(minStress));
            ValidateFinite(maxStress, nameof(maxStress));
            ValidateFinite(yellowThreshold, nameof(yellowThreshold));
            ValidateFinite(redThreshold, nameof(redThreshold));
            ValidateNonNegativeFinite(hornIncrease, nameof(hornIncrease));
            ValidateNonNegativeFinite(speedingIncreasePerSecond, nameof(speedingIncreasePerSecond));
            ValidateNonNegativeFinite(collisionIncrease, nameof(collisionIncrease));
            ValidateNonNegativeFinite(pedestrianRunOverIncrease, nameof(pedestrianRunOverIncrease));
            ValidateNonNegativeFinite(comfortReductionPerLevel, nameof(comfortReductionPerLevel));
            ValidateNonNegativeFinite(goodStopReduction, nameof(goodStopReduction));
            ValidateNonNegativeFinite(cleanTimeReductionPerSecond, nameof(cleanTimeReductionPerSecond));
            ValidateNonNegativeFinite(redZoneReputationPenaltyPerSecond, nameof(redZoneReputationPenaltyPerSecond));

            if (minStress >= maxStress)
            {
                throw new ArgumentException("El estrés mínimo debe ser menor que el máximo.", nameof(minStress));
            }

            if (yellowThreshold < minStress || yellowThreshold > maxStress)
            {
                throw new ArgumentException("El umbral amarillo debe estar dentro del rango de estrés.", nameof(yellowThreshold));
            }

            if (redThreshold < yellowThreshold || redThreshold > maxStress)
            {
                throw new ArgumentException("El umbral rojo debe estar entre el umbral amarillo y el máximo.", nameof(redThreshold));
            }

            if (maxComfortLevel < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxComfortLevel), "El nivel máximo de comodidad no puede ser negativo.");
            }

            if (comfortReductionPerLevel * maxComfortLevel > 1.0)
            {
                throw new ArgumentException("La reducción acumulada de comodidad no puede superar el 100 %.");
            }

            MinStress = minStress;
            MaxStress = maxStress;
            YellowThreshold = yellowThreshold;
            RedThreshold = redThreshold;
            HornIncrease = hornIncrease;
            SpeedingIncreasePerSecond = speedingIncreasePerSecond;
            CollisionIncrease = collisionIncrease;
            PedestrianRunOverIncrease = pedestrianRunOverIncrease;
            ComfortReductionPerLevel = comfortReductionPerLevel;
            MaxComfortLevel = maxComfortLevel;
            GoodStopReduction = goodStopReduction;
            CleanTimeReductionPerSecond = cleanTimeReductionPerSecond;
            RedZoneReputationPenaltyPerSecond = redZoneReputationPenaltyPerSecond;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static StressTuning Default => new StressTuning(
            minStress: 0.0,
            maxStress: 100.0,
            yellowThreshold: 50.0,
            redThreshold: 80.0,
            hornIncrease: 4.0,
            speedingIncreasePerSecond: 0.35,
            collisionIncrease: 10.0,
            pedestrianRunOverIncrease: 30.0,
            comfortReductionPerLevel: 0.10,
            maxComfortLevel: 5,
            goodStopReduction: 10.0,
            cleanTimeReductionPerSecond: 0.6,
            redZoneReputationPenaltyPerSecond: 0.03);

        private static void ValidateFinite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentException("El valor debe ser un número finito.", paramName);
            }
        }

        private static void ValidateNonNegativeFinite(double value, string paramName)
        {
            ValidateFinite(value, paramName);

            if (value < 0.0)
            {
                throw new ArgumentException("El valor no puede ser negativo.", paramName);
            }
        }
    }
}
