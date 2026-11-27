namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Resultado inmutable de un intento de compra de un cosmético.
    /// </summary>
    public readonly struct CosmeticPurchaseResult
    {
        /// <summary>Resultado de la operación.</summary>
        public CosmeticPurchaseOutcome Outcome { get; }

        /// <summary>Indica si la compra tuvo éxito.</summary>
        public bool Succeeded => Outcome == CosmeticPurchaseOutcome.Success;

        /// <summary>Identificador del cosmético solicitado.</summary>
        public string ItemId { get; }

        /// <summary>Importe abonado en euros (0 si no se realizó cobro).</summary>
        public double CostPaid { get; }

        /// <summary>Saldo restante en el monedero tras la operación.</summary>
        public double RemainingBalance { get; }

        /// <summary>
        /// Crea un resultado de compra de cosmético.
        /// </summary>
        public CosmeticPurchaseResult(
            CosmeticPurchaseOutcome outcome,
            string itemId,
            double costPaid,
            double remainingBalance)
        {
            Outcome = outcome;
            ItemId = itemId;
            CostPaid = costPaid;
            RemainingBalance = remainingBalance;
        }
    }
}
