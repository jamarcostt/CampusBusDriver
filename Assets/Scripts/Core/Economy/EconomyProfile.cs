using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Agregado unificado de progresión económica que coordina monedero, liquidación de jornadas,
    /// mejoras de 5 niveles y cosméticos del autobús (ECO-01..ECO-12).
    /// </summary>
    public sealed class EconomyProfile : IEconomyProfile
    {
        private bool _isInTransaction;

        /// <summary>
        /// Crea un perfil económico nuevo con la configuración por defecto.
        /// </summary>
        public EconomyProfile()
            : this(GameplayTuning.Default)
        {
        }

        /// <summary>
        /// Crea un perfil económico nuevo a partir de <paramref name="tuning"/>.
        /// </summary>
        public EconomyProfile(GameplayTuning tuning)
            : this(
                tuning ?? throw new ArgumentNullException(nameof(tuning)),
                UpgradeCatalog.CreateDefault(tuning.Economy),
                CosmeticCatalog.CreateDefault())
        {
        }

        /// <summary>
        /// Crea un perfil económico con catálogos personalizados.
        /// </summary>
        public EconomyProfile(
            GameplayTuning tuning,
            IUpgradeCatalog upgradeCatalog,
            ICosmeticCatalog cosmeticCatalog)
            : this(
                tuning ?? throw new ArgumentNullException(nameof(tuning)),
                new EconomyWallet(tuning.Economy),
                new PlayerUpgradeState(
                    upgradeCatalog ?? throw new ArgumentNullException(nameof(upgradeCatalog)),
                    tuning.Economy,
                    tuning.Stress,
                    tuning.Horn),
                new PlayerCosmeticLoadout(cosmeticCatalog ?? throw new ArgumentNullException(nameof(cosmeticCatalog))),
                new ShiftEarningsCalculator(tuning))
        {
        }

        /// <summary>
        /// Crea un perfil económico inyectando sus dependencias desacopladas.
        /// </summary>
        public EconomyProfile(
            GameplayTuning tuning,
            IEconomyWallet wallet,
            IPlayerUpgradeState upgrades,
            IPlayerCosmeticLoadout cosmetics,
            IShiftEarningsCalculator earningsCalculator)
        {
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            Upgrades = upgrades ?? throw new ArgumentNullException(nameof(upgrades));
            Cosmetics = cosmetics ?? throw new ArgumentNullException(nameof(cosmetics));
            EarningsCalculator = earningsCalculator ?? throw new ArgumentNullException(nameof(earningsCalculator));

            Wallet.BalanceChanged += HandleSubcomponentChanged;
            Upgrades.UpgradesChanged += HandleSubcomponentChanged;
            Cosmetics.LoadoutChanged += HandleSubcomponentChanged;
        }

        /// <inheritdoc />
        public IEconomyWallet Wallet { get; }

        /// <inheritdoc />
        public IPlayerUpgradeState Upgrades { get; }

        /// <inheritdoc />
        public IPlayerCosmeticLoadout Cosmetics { get; }

        /// <inheritdoc />
        public IShiftEarningsCalculator EarningsCalculator { get; }

        /// <inheritdoc />
        public GameplayTuning Tuning { get; }

        /// <inheritdoc />
        public EconomyProfileSnapshot Snapshot =>
            new EconomyProfileSnapshot(Wallet.Snapshot, Upgrades.Snapshot, Cosmetics.Snapshot);

        /// <inheritdoc />
        public event Action<EconomyProfileSnapshot> ProfileChanged;

        /// <inheritdoc />
        public ShiftEarningsResult ApplyShiftEarnings(ShiftEarningsInputs inputs)
        {
            ShiftEarningsResult result = EarningsCalculator.Calculate(inputs);
            if (!result.IsAbandoned && result.TotalEarnings > 0.0)
            {
                Wallet.Credit(result.TotalEarnings);
            }

            return result;
        }

        /// <inheritdoc />
        public UpgradePurchaseResult PurchaseUpgrade(UpgradeCategory category)
        {
            _isInTransaction = true;
            try
            {
                UpgradePurchaseResult result = Upgrades.TryPurchaseUpgrade(category, Wallet);
                if (result.Succeeded)
                {
                    ProfileChanged?.Invoke(Snapshot);
                }

                return result;
            }
            finally
            {
                _isInTransaction = false;
            }
        }

        /// <inheritdoc />
        public CosmeticPurchaseResult PurchaseCosmetic(string itemId, bool equipOnPurchase = false)
        {
            _isInTransaction = true;
            try
            {
                CosmeticPurchaseResult result = Cosmetics.TryPurchaseCosmetic(itemId, Wallet, equipOnPurchase);
                if (result.Succeeded)
                {
                    ProfileChanged?.Invoke(Snapshot);
                }

                return result;
            }
            finally
            {
                _isInTransaction = false;
            }
        }

        /// <inheritdoc />
        public bool EquipCosmetic(string itemId)
        {
            return Cosmetics.TryEquipCosmetic(itemId);
        }

        /// <inheritdoc />
        public AppliedUpgradeModifiers GetAppliedModifiers()
        {
            return Upgrades.CurrentModifiers;
        }

        private void HandleSubcomponentChanged<T>(T _)
        {
            if (_isInTransaction)
            {
                return;
            }

            ProfileChanged?.Invoke(Snapshot);
        }
    }
}
