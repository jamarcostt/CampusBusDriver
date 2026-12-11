using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Modificadores efectivos inmutables calculados a partir de los niveles de mejora del jugador (ECO-05..ECO-10).
    /// </summary>
    public readonly struct AppliedUpgradeModifiers
    {
        /// <summary>Nivel actual de Manejo (ECO-05).</summary>
        public int HandlingLevel { get; }

        /// <summary>Nivel actual de Velocidad (ECO-06).</summary>
        public int SpeedLevel { get; }

        /// <summary>Nivel actual de Aceleración (ECO-07).</summary>
        public int AccelerationLevel { get; }

        /// <summary>Nivel actual de Puertas (ECO-08).</summary>
        public int DoorsLevel { get; }

        /// <summary>Nivel actual de Comodidad (ECO-09).</summary>
        public int ComfortLevel { get; }

        /// <summary>Nivel actual de Claxon (ECO-10).</summary>
        public int HornLevel { get; }

        /// <summary>Multiplicador de par y aceleración del motor (ECO-07).</summary>
        public double AccelerationMultiplier { get; }

        /// <summary>Penalización máxima de dirección a plena carga tras aplicar Manejo (ECO-05).</summary>
        public double MaxLoadHandlingPenalty { get; }

        /// <summary>Penalización máxima de velocidad a plena carga tras aplicar Velocidad (ECO-06).</summary>
        public double MaxLoadSpeedPenalty { get; }

        /// <summary>Multiplicador de duración del flujo de puertas y pasajeros (ECO-08).</summary>
        public double DoorFlowDurationMultiplier { get; }

        /// <summary>Multiplicador aplicado a las subidas de estrés tras Comodidad (ECO-09, EST-05).</summary>
        public double StressIncreaseMultiplier { get; }

        /// <summary>Tiempo efectivo de enfriamiento del claxon en segundos reales (ECO-10).</summary>
        public double HornCooldownSeconds { get; }
        public double BaseTopSpeedMultiplier { get; }

        public const double BaseMaxSpeedKmh = 110.0;
        public const double UpgradedMaxSpeedKmh = 120.0;

        /// <summary>
        /// Crea la estructura de modificadores efectivos.
        /// </summary>
        public AppliedUpgradeModifiers(
            int handlingLevel,
            int speedLevel,
            int accelerationLevel,
            int doorsLevel,
            int comfortLevel,
            int hornLevel,
            double accelerationMultiplier,
            double maxLoadHandlingPenalty,
            double maxLoadSpeedPenalty,
            double doorFlowDurationMultiplier,
            double stressIncreaseMultiplier,
            double hornCooldownSeconds,
            double baseTopSpeedMultiplier = 1.0)
        {
            HandlingLevel = handlingLevel;
            SpeedLevel = speedLevel;
            AccelerationLevel = accelerationLevel;
            DoorsLevel = doorsLevel;
            ComfortLevel = comfortLevel;
            HornLevel = hornLevel;
            AccelerationMultiplier = accelerationMultiplier;
            MaxLoadHandlingPenalty = maxLoadHandlingPenalty;
            MaxLoadSpeedPenalty = maxLoadSpeedPenalty;
            DoorFlowDurationMultiplier = doorFlowDurationMultiplier;
            StressIncreaseMultiplier = stressIncreaseMultiplier;
            HornCooldownSeconds = hornCooldownSeconds;
            BaseTopSpeedMultiplier = baseTopSpeedMultiplier > 0.0 ? baseTopSpeedMultiplier : 1.0;
        }

        /// <summary>
        /// Calcula el multiplicador de respuesta direccional para un ratio de ocupación en [0, 1] (ECO-05).
        /// </summary>
        public double GetSteeringResponsivenessMultiplier(double loadRatio)
        {
            double clampedLoad = Clamp01(loadRatio);
            return Math.Max(0.0, 1.0 - (clampedLoad * MaxLoadHandlingPenalty));
        }

        /// <summary>
        /// Calcula el multiplicador de velocidad máxima efectiva para un ratio de ocupación en [0, 1] (ECO-06).
        /// </summary>
        public double GetTopSpeedMultiplier(double loadRatio)
        {
            double clampedLoad = Clamp01(loadRatio);
            double effectiveBase = BaseTopSpeedMultiplier > 0.0 ? BaseTopSpeedMultiplier : 1.0;
            return effectiveBase * Math.Max(0.0, 1.0 - (clampedLoad * MaxLoadSpeedPenalty));
        }

        /// <summary>
        /// Calcula los modificadores efectivos a partir de los niveles y el perfil de configuración completo.
        /// </summary>
        public static AppliedUpgradeModifiers FromLevels(
            int handlingLevel,
            int speedLevel,
            int accelerationLevel,
            int doorsLevel,
            int comfortLevel,
            int hornLevel,
            GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            return FromLevels(
                handlingLevel,
                speedLevel,
                accelerationLevel,
                doorsLevel,
                comfortLevel,
                hornLevel,
                tuning.Economy,
                tuning.Stress,
                tuning.Horn);
        }

        /// <summary>
        /// Calcula los modificadores efectivos a partir de los niveles y las secciones de configuración relevantes.
        /// </summary>
        public static AppliedUpgradeModifiers FromLevels(
            int handlingLevel,
            int speedLevel,
            int accelerationLevel,
            int doorsLevel,
            int comfortLevel,
            int hornLevel,
            EconomyTuning economyTuning,
            StressTuning stressTuning,
            HornTuning hornTuning)
        {
            int clampedHandling = ClampLevel(handlingLevel, economyTuning.MaxUpgradeLevel);
            int clampedSpeed = ClampLevel(speedLevel, economyTuning.MaxUpgradeLevel);
            int clampedAcceleration = ClampLevel(accelerationLevel, economyTuning.MaxUpgradeLevel);
            int clampedDoors = ClampLevel(doorsLevel, economyTuning.MaxUpgradeLevel);
            int clampedComfort = ClampLevel(comfortLevel, stressTuning.MaxComfortLevel);
            int clampedHorn = ClampLevel(hornLevel, hornTuning.MaxHornUpgradeLevel);

            double accelerationMultiplier = 1.0 + (clampedAcceleration * economyTuning.AccelerationBonusPerLevel);

            double handlingReductionFactor = Math.Max(0.0, 1.0 - (clampedHandling * economyTuning.HandlingLoadPenaltyReductionPerLevel));
            double effectiveHandlingPenalty = economyTuning.MaxLoadHandlingPenalty * handlingReductionFactor;

            double speedReductionFactor = Math.Max(0.0, 1.0 - (clampedSpeed * economyTuning.SpeedLoadPenaltyReductionPerLevel));
            double effectiveSpeedPenalty = economyTuning.MaxLoadSpeedPenalty * speedReductionFactor;

            double maxTopSpeedFactor = UpgradedMaxSpeedKmh / BaseMaxSpeedKmh;
            double speedLevelRatio = economyTuning.MaxUpgradeLevel > 0
                ? clampedSpeed / (double)economyTuning.MaxUpgradeLevel
                : 0.0;
            double baseTopSpeedMultiplier = 1.0 + (speedLevelRatio * (maxTopSpeedFactor - 1.0));

            double doorMultiplier = Math.Max(
                economyTuning.MinDoorDurationMultiplier,
                1.0 - (clampedDoors * economyTuning.DoorDurationReductionPerLevel));

            double stressMultiplier = Math.Max(
                0.0,
                1.0 - (clampedComfort * stressTuning.ComfortReductionPerLevel));

            double hornCooldownSeconds = hornTuning.GetEffectiveCooldownSeconds(clampedHorn);

            return new AppliedUpgradeModifiers(
                handlingLevel: clampedHandling,
                speedLevel: clampedSpeed,
                accelerationLevel: clampedAcceleration,
                doorsLevel: clampedDoors,
                comfortLevel: clampedComfort,
                hornLevel: clampedHorn,
                accelerationMultiplier: accelerationMultiplier,
                maxLoadHandlingPenalty: effectiveHandlingPenalty,
                maxLoadSpeedPenalty: effectiveSpeedPenalty,
                doorFlowDurationMultiplier: doorMultiplier,
                stressIncreaseMultiplier: stressMultiplier,
                hornCooldownSeconds: hornCooldownSeconds,
                baseTopSpeedMultiplier: baseTopSpeedMultiplier);
        }

        /// <summary>Modificadores base sin ninguna mejora comprada (nivel 0 en todas).</summary>
        public static AppliedUpgradeModifiers Default => FromLevels(
            0, 0, 0, 0, 0, 0,
            EconomyTuning.Default,
            StressTuning.Default,
            HornTuning.Default);

        private static int ClampLevel(int level, int maxLevel)
        {
            return Math.Max(0, Math.Min(maxLevel, level));
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value) || value <= 0.0)
            {
                return 0.0;
            }

            if (value >= 1.0)
            {
                return 1.0;
            }

            return value;
        }
    }
}
