namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Instantánea inmutable de los niveles actuales de todas las mejoras y sus modificadores efectivos.
    /// </summary>
    public readonly struct UpgradeStateSnapshot
    {
        /// <summary>Nivel actual de Manejo.</summary>
        public int HandlingLevel { get; }

        /// <summary>Nivel actual de Velocidad.</summary>
        public int SpeedLevel { get; }

        /// <summary>Nivel actual de Aceleración.</summary>
        public int AccelerationLevel { get; }

        /// <summary>Nivel actual de Puertas.</summary>
        public int DoorsLevel { get; }

        /// <summary>Nivel actual de Comodidad.</summary>
        public int ComfortLevel { get; }

        /// <summary>Nivel actual de Claxon.</summary>
        public int HornLevel { get; }

        /// <summary>Modificadores efectivos derivados de estos niveles.</summary>
        public AppliedUpgradeModifiers Modifiers { get; }

        /// <summary>Suma total de niveles de mejora instalados en todas las categorías.</summary>
        public int InstalledUpgradeCount =>
            HandlingLevel +
            SpeedLevel +
            AccelerationLevel +
            DoorsLevel +
            ComfortLevel +
            HornLevel;

        /// <summary>
        /// Crea una instantánea del estado de mejoras.
        /// </summary>
        public UpgradeStateSnapshot(
            int handlingLevel,
            int speedLevel,
            int accelerationLevel,
            int doorsLevel,
            int comfortLevel,
            int hornLevel,
            AppliedUpgradeModifiers modifiers)
        {
            HandlingLevel = handlingLevel;
            SpeedLevel = speedLevel;
            AccelerationLevel = accelerationLevel;
            DoorsLevel = doorsLevel;
            ComfortLevel = comfortLevel;
            HornLevel = hornLevel;
            Modifiers = modifiers;
        }

        /// <summary>
        /// Obtiene el nivel correspondiente a la categoría indicada.
        /// </summary>
        public int GetLevel(UpgradeCategory category)
        {
            switch (category)
            {
                case UpgradeCategory.Handling: return HandlingLevel;
                case UpgradeCategory.Speed: return SpeedLevel;
                case UpgradeCategory.Acceleration: return AccelerationLevel;
                case UpgradeCategory.Doors: return DoorsLevel;
                case UpgradeCategory.Comfort: return ComfortLevel;
                case UpgradeCategory.Horn: return HornLevel;
                default: return 0;
            }
        }
    }
}
