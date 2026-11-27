namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Instantánea unificada inmutable de la progresión económica del jugador (saldo, mejoras y cosméticos).
    /// </summary>
    public readonly struct EconomyProfileSnapshot
    {
        /// <summary>Estado actual del monedero.</summary>
        public WalletSnapshot Wallet { get; }

        /// <summary>Estado actual de niveles y modificadores de mejoras.</summary>
        public UpgradeStateSnapshot Upgrades { get; }

        /// <summary>Estado actual de cosméticos desbloqueados y equipados.</summary>
        public CosmeticLoadoutSnapshot Cosmetics { get; }

        /// <summary>
        /// Crea una instantánea unificada del perfil económico.
        /// </summary>
        public EconomyProfileSnapshot(
            WalletSnapshot wallet,
            UpgradeStateSnapshot upgrades,
            CosmeticLoadoutSnapshot cosmetics)
        {
            Wallet = wallet;
            Upgrades = upgrades;
            Cosmetics = cosmetics;
        }
    }
}
