namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Resultado posible al intentar comprar el siguiente nivel de una mejora.
    /// </summary>
    public enum UpgradePurchaseOutcome
    {
        /// <summary>La mejora se adquirió y subió de nivel correctamente.</summary>
        Success = 0,

        /// <summary>La mejora ya había alcanzado su nivel máximo.</summary>
        AlreadyAtMaxLevel = 1,

        /// <summary>El saldo del monedero es insuficiente para cubrir el coste.</summary>
        InsufficientFunds = 2,

        /// <summary>La categoría solicitada no existe en el catálogo activo.</summary>
        UpgradeNotFound = 3
    }
}
