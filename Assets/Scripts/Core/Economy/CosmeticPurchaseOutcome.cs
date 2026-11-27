namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Resultado posible al intentar comprar un artículo cosmético.
    /// </summary>
    public enum CosmeticPurchaseOutcome
    {
        /// <summary>El cosmético se compró y desbloqueó correctamente.</summary>
        Success = 0,

        /// <summary>El jugador ya poseía el cosmético.</summary>
        AlreadyOwned = 1,

        /// <summary>El saldo del monedero no es suficiente para pagar el precio.</summary>
        InsufficientFunds = 2,

        /// <summary>No existe ningún cosmético con el identificador indicado.</summary>
        ItemNotFound = 3
    }
}
