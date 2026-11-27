using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Implementación pura del monedero del jugador garantizando saldo siempre >= 0.
    /// </summary>
    public sealed class EconomyWallet : IEconomyWallet
    {
        private double _balance;
        private double _totalEarned;
        private double _totalSpent;

        /// <summary>
        /// Crea un monedero a partir de la configuración económica.
        /// </summary>
        public EconomyWallet(EconomyTuning tuning)
            : this(tuning.InitialBalance, 0.0, 0.0)
        {
        }

        /// <summary>
        /// Crea un monedero con un saldo inicial y totales históricos opcionales.
        /// </summary>
        public EconomyWallet(
            double initialBalance = 0.0,
            double totalEarned = 0.0,
            double totalSpent = 0.0)
        {
            ValidateNonNegativeFinite(initialBalance, nameof(initialBalance));
            ValidateNonNegativeFinite(totalEarned, nameof(totalEarned));
            ValidateNonNegativeFinite(totalSpent, nameof(totalSpent));

            _balance = initialBalance;
            _totalEarned = totalEarned;
            _totalSpent = totalSpent;
        }

        /// <inheritdoc />
        public double Balance => _balance;

        /// <inheritdoc />
        public double TotalEarned => _totalEarned;

        /// <inheritdoc />
        public double TotalSpent => _totalSpent;

        /// <inheritdoc />
        public WalletSnapshot Snapshot => new WalletSnapshot(_balance, _totalEarned, _totalSpent, 0.0);

        /// <inheritdoc />
        public event Action<WalletSnapshot> BalanceChanged;

        /// <inheritdoc />
        public void Credit(double amount)
        {
            ValidateNonNegativeFinite(amount, nameof(amount));

            if (amount == 0.0)
            {
                return;
            }

            _balance += amount;
            _totalEarned += amount;

            BalanceChanged?.Invoke(new WalletSnapshot(_balance, _totalEarned, _totalSpent, amount));
        }

        /// <inheritdoc />
        public bool CanAfford(double amount)
        {
            ValidateNonNegativeFinite(amount, nameof(amount));
            return _balance >= amount;
        }

        /// <inheritdoc />
        public bool TrySpend(double amount)
        {
            ValidateNonNegativeFinite(amount, nameof(amount));

            if (amount == 0.0)
            {
                return true;
            }

            if (_balance < amount)
            {
                return false;
            }

            _balance = Math.Max(0.0, _balance - amount);
            _totalSpent += amount;

            BalanceChanged?.Invoke(new WalletSnapshot(_balance, _totalEarned, _totalSpent, -amount));
            return true;
        }

        /// <inheritdoc />
        public void Spend(double amount)
        {
            if (!TrySpend(amount))
            {
                throw new InvalidOperationException(
                    $"Saldo insuficiente: requerido {amount:0.##} €, disponible {_balance:0.##} €.");
            }
        }

        /// <inheritdoc />
        public void RestoreState(double balance, double totalEarned = 0.0, double totalSpent = 0.0)
        {
            ValidateNonNegativeFinite(balance, nameof(balance));
            ValidateNonNegativeFinite(totalEarned, nameof(totalEarned));
            ValidateNonNegativeFinite(totalSpent, nameof(totalSpent));

            double delta = balance - _balance;
            bool changed = balance != _balance || totalEarned != _totalEarned || totalSpent != _totalSpent;

            _balance = balance;
            _totalEarned = totalEarned;
            _totalSpent = totalSpent;

            if (changed)
            {
                BalanceChanged?.Invoke(new WalletSnapshot(_balance, _totalEarned, _totalSpent, delta));
            }
        }

        private static void ValidateNonNegativeFinite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    "La cantidad económica debe ser un número finito no negativo.");
            }
        }
    }
}
