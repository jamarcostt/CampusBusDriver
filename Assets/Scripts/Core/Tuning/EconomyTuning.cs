using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros configurables del sistema económico y mejoras del autobús (ECO-01..ECO-13).
    /// </summary>
    public readonly struct EconomyTuning
    {
        /// <summary>Saldo inicial al comenzar una partida nueva.</summary>
        public double InitialBalance { get; }

        /// <summary>Pago base por cada hora de jornada completada (ECO-01).</summary>
        public double HourlyBasePay { get; }

        /// <summary>Multiplicador de pago en la reputación mínima (ECO-01).</summary>
        public double MinReputationPayMultiplier { get; }

        /// <summary>Multiplicador de pago en la reputación máxima (ECO-01).</summary>
        public double MaxReputationPayMultiplier { get; }

        /// <summary>Bono económico por cada pasajero transportado sobre el objetivo (ECO-02).</summary>
        public double BonusPerExtraPassenger { get; }

        /// <summary>Nivel máximo de las mejoras del autobús (ECO-04).</summary>
        public int MaxUpgradeLevel { get; }

        /// <summary>Coste del nivel 1 de cada mejora (ECO-11).</summary>
        public double LevelOneUpgradeCost { get; }

        /// <summary>Factor multiplicador de coste por cada nivel adicional (ECO-11).</summary>
        public double UpgradeCostGrowthFactor { get; }

        /// <summary>Penalización máxima en respuesta direccional a plena carga (ECO-05).</summary>
        public double MaxLoadHandlingPenalty { get; }

        /// <summary>Fracción de reducción de la penalización de manejo por nivel (ECO-05).</summary>
        public double HandlingLoadPenaltyReductionPerLevel { get; }

        /// <summary>Penalización máxima de velocidad a plena carga (ECO-06).</summary>
        public double MaxLoadSpeedPenalty { get; }

        /// <summary>Fracción de reducción de la penalización de velocidad por nivel (ECO-06).</summary>
        public double SpeedLoadPenaltyReductionPerLevel { get; }

        /// <summary>Incremento porcentual de aceleración por nivel de mejora (ECO-07).</summary>
        public double AccelerationBonusPerLevel { get; }

        /// <summary>Reducción porcentual de duración en apertura/cierre y flujo de puertas por nivel (ECO-08).</summary>
        public double DoorDurationReductionPerLevel { get; }

        /// <summary>Límite inferior del multiplicador de duración de puertas (ECO-08).</summary>
        public double MinDoorDurationMultiplier { get; }

        /// <summary>
        /// Crea la configuración económica validando rangos, multiplicadores y costes.
        /// </summary>
        public EconomyTuning(
            double initialBalance,
            double hourlyBasePay,
            double minReputationPayMultiplier,
            double maxReputationPayMultiplier,
            double bonusPerExtraPassenger,
            int maxUpgradeLevel,
            double levelOneUpgradeCost,
            double upgradeCostGrowthFactor,
            double maxLoadHandlingPenalty,
            double handlingLoadPenaltyReductionPerLevel,
            double maxLoadSpeedPenalty,
            double speedLoadPenaltyReductionPerLevel,
            double accelerationBonusPerLevel,
            double doorDurationReductionPerLevel,
            double minDoorDurationMultiplier)
        {
            ValidateNonNegativeFinite(initialBalance, nameof(initialBalance));
            ValidateNonNegativeFinite(hourlyBasePay, nameof(hourlyBasePay));
            ValidateNonNegativeFinite(minReputationPayMultiplier, nameof(minReputationPayMultiplier));
            ValidateNonNegativeFinite(maxReputationPayMultiplier, nameof(maxReputationPayMultiplier));
            ValidateNonNegativeFinite(bonusPerExtraPassenger, nameof(bonusPerExtraPassenger));
            ValidatePositiveFinite(levelOneUpgradeCost, nameof(levelOneUpgradeCost));
            ValidateFinite(upgradeCostGrowthFactor, nameof(upgradeCostGrowthFactor));
            ValidateUnitFraction(maxLoadHandlingPenalty, nameof(maxLoadHandlingPenalty));
            ValidateNonNegativeFinite(handlingLoadPenaltyReductionPerLevel, nameof(handlingLoadPenaltyReductionPerLevel));
            ValidateUnitFraction(maxLoadSpeedPenalty, nameof(maxLoadSpeedPenalty));
            ValidateNonNegativeFinite(speedLoadPenaltyReductionPerLevel, nameof(speedLoadPenaltyReductionPerLevel));
            ValidateNonNegativeFinite(accelerationBonusPerLevel, nameof(accelerationBonusPerLevel));
            ValidateNonNegativeFinite(doorDurationReductionPerLevel, nameof(doorDurationReductionPerLevel));
            ValidateFinite(minDoorDurationMultiplier, nameof(minDoorDurationMultiplier));

            if (maxReputationPayMultiplier < minReputationPayMultiplier)
            {
                throw new ArgumentException(
                    "El multiplicador máximo de reputación no puede ser menor que el mínimo.",
                    nameof(maxReputationPayMultiplier));
            }

            if (maxUpgradeLevel < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxUpgradeLevel),
                    "El nivel máximo de mejora debe ser al menos 1.");
            }

            if (upgradeCostGrowthFactor < 1.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(upgradeCostGrowthFactor),
                    "El factor de crecimiento del coste debe ser mayor o igual que 1.");
            }

            if (minDoorDurationMultiplier <= 0.0 || minDoorDurationMultiplier > 1.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minDoorDurationMultiplier),
                    "El multiplicador mínimo de duración de puertas debe estar en (0, 1].");
            }

            InitialBalance = initialBalance;
            HourlyBasePay = hourlyBasePay;
            MinReputationPayMultiplier = minReputationPayMultiplier;
            MaxReputationPayMultiplier = maxReputationPayMultiplier;
            BonusPerExtraPassenger = bonusPerExtraPassenger;
            MaxUpgradeLevel = maxUpgradeLevel;
            LevelOneUpgradeCost = levelOneUpgradeCost;
            UpgradeCostGrowthFactor = upgradeCostGrowthFactor;
            MaxLoadHandlingPenalty = maxLoadHandlingPenalty;
            HandlingLoadPenaltyReductionPerLevel = handlingLoadPenaltyReductionPerLevel;
            MaxLoadSpeedPenalty = maxLoadSpeedPenalty;
            SpeedLoadPenaltyReductionPerLevel = speedLoadPenaltyReductionPerLevel;
            AccelerationBonusPerLevel = accelerationBonusPerLevel;
            DoorDurationReductionPerLevel = doorDurationReductionPerLevel;
            MinDoorDurationMultiplier = minDoorDurationMultiplier;
        }

        /// <summary>
        /// Calcula el coste redondeado para alcanzar el nivel indicado (1..MaxUpgradeLevel) según ECO-11.
        /// </summary>
        public double GetUpgradeCost(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > MaxUpgradeLevel)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(targetLevel),
                    $"El nivel objetivo debe estar entre 1 y {MaxUpgradeLevel}.");
            }

            double cost = Math.Round(LevelOneUpgradeCost, 0, MidpointRounding.AwayFromZero);
            for (int level = 2; level <= targetLevel; level++)
            {
                cost = Math.Round(cost * UpgradeCostGrowthFactor, 0, MidpointRounding.AwayFromZero);
            }

            return cost;
        }

        /// <summary>
        /// Construye la tabla completa de costes para los niveles 1..MaxUpgradeLevel.
        /// </summary>
        public double[] BuildUpgradeCostTable()
        {
            var costs = new double[MaxUpgradeLevel];
            for (int i = 0; i < MaxUpgradeLevel; i++)
            {
                costs[i] = GetUpgradeCost(i + 1);
            }

            return costs;
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static EconomyTuning Default => new EconomyTuning(
            initialBalance: 0.0,
            hourlyBasePay: 25.0,
            minReputationPayMultiplier: 0.5,
            maxReputationPayMultiplier: 1.5,
            bonusPerExtraPassenger: 2.0,
            maxUpgradeLevel: 5,
            levelOneUpgradeCost: 200.0,
            upgradeCostGrowthFactor: 1.7,
            maxLoadHandlingPenalty: 0.25,
            handlingLoadPenaltyReductionPerLevel: 0.20,
            maxLoadSpeedPenalty: 0.20,
            speedLoadPenaltyReductionPerLevel: 0.20,
            accelerationBonusPerLevel: 0.08,
            doorDurationReductionPerLevel: 0.10,
            minDoorDurationMultiplier: 0.40);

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

        private static void ValidatePositiveFinite(double value, string paramName)
        {
            ValidateFinite(value, paramName);

            if (value <= 0.0)
            {
                throw new ArgumentException("El valor debe ser mayor que cero.", paramName);
            }
        }

        private static void ValidateUnitFraction(double value, string paramName)
        {
            ValidateFinite(value, paramName);

            if (value < 0.0 || value >= 1.0)
            {
                throw new ArgumentOutOfRangeException(paramName, "La penalización debe estar en [0, 1).");
            }
        }
    }
}
