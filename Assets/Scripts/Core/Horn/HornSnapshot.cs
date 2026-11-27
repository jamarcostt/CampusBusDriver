namespace CampusBusDriver.Core.Horn
{
    /// <summary>
    /// Fotografía inmutable del estado de enfriamiento del claxon (JUG-03, ECO-10).
    /// </summary>
    public readonly struct HornSnapshot
    {
        /// <summary>Indica si el claxon está listo para sonar.</summary>
        public bool IsReady { get; }

        /// <summary>Segundos reales restantes de enfriamiento.</summary>
        public double RemainingCooldownSeconds { get; }

        /// <summary>Duración total efectiva del enfriamiento en segundos reales.</summary>
        public double CooldownDurationSeconds { get; }

        /// <summary>Progreso normalizado del enfriamiento en [0, 1], donde 1 significa listo.</summary>
        public double CooldownProgress { get; }

        /// <summary>
        /// Crea una fotografía inmutable del estado del claxon.
        /// </summary>
        public HornSnapshot(
            bool isReady,
            double remainingCooldownSeconds,
            double cooldownDurationSeconds,
            double cooldownProgress)
        {
            IsReady = isReady;
            RemainingCooldownSeconds = remainingCooldownSeconds;
            CooldownDurationSeconds = cooldownDurationSeconds;
            CooldownProgress = cooldownProgress;
        }
    }
}
