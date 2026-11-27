using System;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del monedero del jugador con invariante de saldo no negativo y notificaciones reactivas.
    /// </summary>
    public interface IEconomyWallet
    {
        /// <summary>Saldo actual disponible en euros (>= 0).</summary>
        double Balance { get; }

        /// <summary>Total acumulado de ingresos abonados.</summary>
        double TotalEarned { get; }

        /// <summary>Total acumulado de gastos realizados.</summary>
        double TotalSpent { get; }

        /// <summary>Instantánea inmutable actual del monedero.</summary>
        WalletSnapshot Snapshot { get; }

        /// <summary>Evento emitido cuando cambia el saldo del monedero.</summary>
        event Action<WalletSnapshot> BalanceChanged;

        /// <summary>Ingresa una cantidad no negativa en el monedero.</summary>
        void Credit(double amount);

        /// <summary>Indica si el saldo actual cubre la cantidad indicada.</summary>
        bool CanAfford(double amount);

        /// <summary>Intenta descontar una cantidad si existe saldo suficiente.</summary>
        bool TrySpend(double amount);

        /// <summary>Descuenta una cantidad o lanza una excepción si el saldo es insuficiente.</summary>
        void Spend(double amount);

        /// <summary>Restaura el estado persistido del monedero validando no negatividad.</summary>
        void RestoreState(double balance, double totalEarned = 0.0, double totalSpent = 0.0);
    }
}
