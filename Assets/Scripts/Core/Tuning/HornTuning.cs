using System;

namespace CampusBusDriver.Core.Tuning
{
    /// <summary>
    /// Parámetros configurables del claxon y su mejora de enfriamiento (JUG-03, ECO-10, ECO-13).
    /// </summary>
    public readonly struct HornTuning
    {
        /// <summary>Tiempo de enfriamiento base en segundos reales (JUG-03).</summary>
        public double BaseCooldownSeconds { get; }

        /// <summary>Reducción de enfriamiento por cada nivel de mejora (ECO-10).</summary>
        public double CooldownReductionPerLevel { get; }

        /// <summary>Límite inferior del tiempo de enfriamiento en segundos reales.</summary>
        public double MinCooldownSeconds { get; }

        /// <summary>Nivel máximo de mejora del claxon (ECO-10).</summary>
        public int MaxHornUpgradeLevel { get; }

        /// <summary>
        /// Crea la configuración del claxon validando tiempos y límites de mejora.
        /// </summary>
        public HornTuning(
            double baseCooldownSeconds,
            double cooldownReductionPerLevel,
            double minCooldownSeconds,
            int maxHornUpgradeLevel)
        {
            if (double.IsNaN(baseCooldownSeconds) || double.IsInfinity(baseCooldownSeconds) || baseCooldownSeconds <= 0.0)
            {
                throw new ArgumentException("El cooldown base debe ser finito y mayor que cero.", nameof(baseCooldownSeconds));
            }

            if (double.IsNaN(cooldownReductionPerLevel) || double.IsInfinity(cooldownReductionPerLevel) || cooldownReductionPerLevel < 0.0)
            {
                throw new ArgumentException("La reducción por nivel debe ser finita y no negativa.", nameof(cooldownReductionPerLevel));
            }

            if (double.IsNaN(minCooldownSeconds) || double.IsInfinity(minCooldownSeconds) || minCooldownSeconds <= 0.0)
            {
                throw new ArgumentException("El cooldown mínimo debe ser finito y mayor que cero.", nameof(minCooldownSeconds));
            }

            if (minCooldownSeconds > baseCooldownSeconds)
            {
                throw new ArgumentException("El cooldown mínimo no puede superar al cooldown base.", nameof(minCooldownSeconds));
            }

            if (maxHornUpgradeLevel < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHornUpgradeLevel), "El nivel máximo del claxon no puede ser negativo.");
            }

            BaseCooldownSeconds = baseCooldownSeconds;
            CooldownReductionPerLevel = cooldownReductionPerLevel;
            MinCooldownSeconds = minCooldownSeconds;
            MaxHornUpgradeLevel = maxHornUpgradeLevel;
        }

        /// <summary>
        /// Calcula el tiempo de enfriamiento efectivo en segundos reales para un nivel dado.
        /// </summary>
        public double GetEffectiveCooldownSeconds(int hornUpgradeLevel)
        {
            int clampedLevel = Math.Max(0, Math.Min(MaxHornUpgradeLevel, hornUpgradeLevel));
            double reduced = BaseCooldownSeconds - (clampedLevel * CooldownReductionPerLevel);
            return Math.Max(MinCooldownSeconds, reduced);
        }

        /// <summary>Valores por defecto definidos en la especificación.</summary>
        public static HornTuning Default => new HornTuning(
            baseCooldownSeconds: 30.0,
            cooldownReductionPerLevel: 3.0,
            minCooldownSeconds: 10.0,
            maxHornUpgradeLevel: 5);
    }
}
