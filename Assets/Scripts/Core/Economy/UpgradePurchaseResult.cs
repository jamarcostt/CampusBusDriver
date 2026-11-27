namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Resultado inmutable de un intento de compra de mejora.
    /// </summary>
    public readonly struct UpgradePurchaseResult
    {
        /// <summary>Resultado de la operación.</summary>
        public UpgradePurchaseOutcome Outcome { get; }

        /// <summary>Indica si la compra se completó con éxito.</summary>
        public bool Succeeded => Outcome == UpgradePurchaseOutcome.Success;

        /// <summary>Categoría de la mejora solicitada.</summary>
        public UpgradeCategory Category { get; }

        /// <summary>Nivel previo antes del intento de compra.</summary>
        public int PreviousLevel { get; }

        /// <summary>Nivel resultante tras la operación.</summary>
        public int NewLevel { get; }

        /// <summary>Importe abonado en euros (0 si no se realizó la compra).</summary>
        public double CostPaid { get; }

        /// <summary>Saldo restante en el monedero tras la operación.</summary>
        public double RemainingBalance { get; }

        /// <summary>
        /// Crea un resultado de compra de mejora.
        /// </summary>
        public UpgradePurchaseResult(
            UpgradePurchaseOutcome outcome,
            UpgradeCategory category,
            int previousLevel,
            int newLevel,
            double costPaid,
            double remainingBalance)
        {
            Outcome = outcome;
            Category = category;
            PreviousLevel = previousLevel;
            NewLevel = newLevel;
            CostPaid = costPaid;
            RemainingBalance = remainingBalance;
        }
    }
}
