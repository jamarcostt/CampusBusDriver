namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Instantánea inmutable del estado financiero del monedero del jugador.
    /// </summary>
    public readonly struct WalletSnapshot
    {
        /// <summary>Saldo actual disponible en euros.</summary>
        public double Balance { get; }

        /// <summary>Total histórico de ingresos abonados en euros.</summary>
        public double TotalEarned { get; }

        /// <summary>Total histórico de gastos realizados en euros.</summary>
        public double TotalSpent { get; }

        /// <summary>Última variación aplicada al saldo (positiva en abonos, negativa en cargos).</summary>
        public double LastDelta { get; }

        /// <summary>
        /// Crea una instantánea del monedero.
        /// </summary>
        public WalletSnapshot(
            double balance,
            double totalEarned,
            double totalSpent,
            double lastDelta = 0.0)
        {
            Balance = balance;
            TotalEarned = totalEarned;
            TotalSpent = totalSpent;
            LastDelta = lastDelta;
        }
    }
}
