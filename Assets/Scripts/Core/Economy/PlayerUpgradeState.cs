using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Estado reactivo de las mejoras adquiridas por el jugador (ECO-04..ECO-11).
    /// </summary>
    public sealed class PlayerUpgradeState : IPlayerUpgradeState
    {
        private readonly IUpgradeCatalog _catalog;
        private readonly EconomyTuning _economyTuning;
        private readonly StressTuning _stressTuning;
        private readonly HornTuning _hornTuning;
        private readonly Dictionary<UpgradeCategory, int> _levels;

        /// <summary>
        /// Crea un estado de mejoras vacío usando el catálogo y configuración por defecto.
        /// </summary>
        public PlayerUpgradeState()
            : this(GameplayTuning.Default)
        {
        }

        /// <summary>
        /// Crea un estado de mejoras usando el catálogo generado desde <paramref name="tuning"/>.
        /// </summary>
        public PlayerUpgradeState(GameplayTuning tuning)
            : this(
                UpgradeCatalog.CreateDefault(tuning != null ? tuning.Economy : throw new ArgumentNullException(nameof(tuning))),
                tuning.Economy,
                tuning.Stress,
                tuning.Horn)
        {
        }

        /// <summary>
        /// Crea un estado de mejoras con catálogo y secciones de tuning explícitas.
        /// </summary>
        public PlayerUpgradeState(
            IUpgradeCatalog catalog,
            EconomyTuning economyTuning,
            StressTuning stressTuning,
            HornTuning hornTuning)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _economyTuning = economyTuning;
            _stressTuning = stressTuning;
            _hornTuning = hornTuning;
            _levels = new Dictionary<UpgradeCategory, int>();

            for (int i = 0; i < _catalog.Upgrades.Count; i++)
            {
                _levels[_catalog.Upgrades[i].Category] = 0;
            }
        }

        /// <inheritdoc />
        public IUpgradeCatalog Catalog => _catalog;

        /// <inheritdoc />
        public AppliedUpgradeModifiers CurrentModifiers =>
            AppliedUpgradeModifiers.FromLevels(
                handlingLevel: GetLevel(UpgradeCategory.Handling),
                speedLevel: GetLevel(UpgradeCategory.Speed),
                accelerationLevel: GetLevel(UpgradeCategory.Acceleration),
                doorsLevel: GetLevel(UpgradeCategory.Doors),
                comfortLevel: GetLevel(UpgradeCategory.Comfort),
                hornLevel: GetLevel(UpgradeCategory.Horn),
                economyTuning: _economyTuning,
                stressTuning: _stressTuning,
                hornTuning: _hornTuning);

        /// <inheritdoc />
        public UpgradeStateSnapshot Snapshot =>
            new UpgradeStateSnapshot(
                handlingLevel: GetLevel(UpgradeCategory.Handling),
                speedLevel: GetLevel(UpgradeCategory.Speed),
                accelerationLevel: GetLevel(UpgradeCategory.Acceleration),
                doorsLevel: GetLevel(UpgradeCategory.Doors),
                comfortLevel: GetLevel(UpgradeCategory.Comfort),
                hornLevel: GetLevel(UpgradeCategory.Horn),
                modifiers: CurrentModifiers);

        /// <inheritdoc />
        public int InstalledUpgradeCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _catalog.Upgrades.Count; i++)
                {
                    total += GetLevel(_catalog.Upgrades[i].Category);
                }

                return total;
            }
        }

        /// <inheritdoc />
        public int MaxUpgradeLevels => _catalog.TotalMaxLevels;

        /// <inheritdoc />
        public event Action<UpgradeStateSnapshot> UpgradesChanged;

        /// <inheritdoc />
        public event Action<UpgradePurchaseResult> UpgradePurchased;

        /// <inheritdoc />
        public int GetLevel(UpgradeCategory category)
        {
            return _levels.TryGetValue(category, out int level) ? level : 0;
        }

        /// <inheritdoc />
        public int GetMaxLevel(UpgradeCategory category)
        {
            return _catalog.TryGetByCategory(category, out UpgradeDefinition definition)
                ? definition.MaxLevel
                : 0;
        }

        /// <inheritdoc />
        public bool IsMaxLevel(UpgradeCategory category)
        {
            if (!_catalog.TryGetByCategory(category, out UpgradeDefinition definition))
            {
                return false;
            }

            return GetLevel(category) >= definition.MaxLevel;
        }

        /// <inheritdoc />
        public bool TryGetNextLevelCost(UpgradeCategory category, out double cost)
        {
            if (!_catalog.TryGetByCategory(category, out UpgradeDefinition definition))
            {
                cost = 0.0;
                return false;
            }

            int currentLevel = GetLevel(category);
            if (currentLevel >= definition.MaxLevel)
            {
                cost = 0.0;
                return false;
            }

            cost = definition.GetCostForLevel(currentLevel + 1);
            return true;
        }

        /// <inheritdoc />
        public AppliedUpgradeModifiers ComputeModifiers(GameplayTuning tuning)
        {
            if (tuning is null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            return AppliedUpgradeModifiers.FromLevels(
                handlingLevel: GetLevel(UpgradeCategory.Handling),
                speedLevel: GetLevel(UpgradeCategory.Speed),
                accelerationLevel: GetLevel(UpgradeCategory.Acceleration),
                doorsLevel: GetLevel(UpgradeCategory.Doors),
                comfortLevel: GetLevel(UpgradeCategory.Comfort),
                hornLevel: GetLevel(UpgradeCategory.Horn),
                tuning: tuning);
        }

        /// <inheritdoc />
        public UpgradePurchaseResult TryPurchaseUpgrade(UpgradeCategory category, IEconomyWallet wallet)
        {
            if (wallet is null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (!_catalog.TryGetByCategory(category, out UpgradeDefinition definition))
            {
                return new UpgradePurchaseResult(
                    UpgradePurchaseOutcome.UpgradeNotFound,
                    category,
                    0,
                    0,
                    0.0,
                    wallet.Balance);
            }

            int currentLevel = GetLevel(category);
            if (currentLevel >= definition.MaxLevel)
            {
                return new UpgradePurchaseResult(
                    UpgradePurchaseOutcome.AlreadyAtMaxLevel,
                    category,
                    currentLevel,
                    currentLevel,
                    0.0,
                    wallet.Balance);
            }

            int nextLevel = currentLevel + 1;
            double cost = definition.GetCostForLevel(nextLevel);

            if (!wallet.TrySpend(cost))
            {
                return new UpgradePurchaseResult(
                    UpgradePurchaseOutcome.InsufficientFunds,
                    category,
                    currentLevel,
                    currentLevel,
                    0.0,
                    wallet.Balance);
            }

            _levels[category] = nextLevel;

            var result = new UpgradePurchaseResult(
                UpgradePurchaseOutcome.Success,
                category,
                currentLevel,
                nextLevel,
                cost,
                wallet.Balance);

            UpgradePurchased?.Invoke(result);
            UpgradesChanged?.Invoke(Snapshot);
            return result;
        }

        /// <inheritdoc />
        public void SetLevel(UpgradeCategory category, int level)
        {
            if (!_catalog.TryGetByCategory(category, out UpgradeDefinition definition))
            {
                throw new KeyNotFoundException($"La categoría '{category}' no existe en el catálogo.");
            }

            int clamped = Math.Max(0, Math.Min(definition.MaxLevel, level));
            int previous = GetLevel(category);
            if (clamped == previous)
            {
                return;
            }

            _levels[category] = clamped;
            UpgradesChanged?.Invoke(Snapshot);
        }

        /// <inheritdoc />
        public void RestoreLevels(IReadOnlyDictionary<UpgradeCategory, int> levels)
        {
            if (levels is null)
            {
                throw new ArgumentNullException(nameof(levels));
            }

            bool changed = false;
            for (int i = 0; i < _catalog.Upgrades.Count; i++)
            {
                UpgradeDefinition definition = _catalog.Upgrades[i];
                int target = levels.TryGetValue(definition.Category, out int savedLevel)
                    ? Math.Max(0, Math.Min(definition.MaxLevel, savedLevel))
                    : 0;

                if (GetLevel(definition.Category) != target)
                {
                    _levels[definition.Category] = target;
                    changed = true;
                }
            }

            if (changed)
            {
                UpgradesChanged?.Invoke(Snapshot);
            }
        }
    }
}
