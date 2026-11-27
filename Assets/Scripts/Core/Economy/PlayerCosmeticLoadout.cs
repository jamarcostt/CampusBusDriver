using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Gestión reactiva de cosméticos desbloqueados y equipados por el jugador (ECO-12).
    /// </summary>
    public sealed class PlayerCosmeticLoadout : IPlayerCosmeticLoadout
    {
        private readonly ICosmeticCatalog _catalog;
        private readonly HashSet<string> _ownedItemIds;
        private readonly Dictionary<CosmeticCategory, string> _equippedByCategory;

        /// <summary>
        /// Crea un equipamiento cosmético con el catálogo por defecto.
        /// </summary>
        public PlayerCosmeticLoadout()
            : this(CosmeticCatalog.CreateDefault())
        {
        }

        /// <summary>
        /// Crea un equipamiento cosmético desbloqueando y equipando los artículos base del catálogo.
        /// </summary>
        public PlayerCosmeticLoadout(ICosmeticCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _ownedItemIds = new HashSet<string>(StringComparer.Ordinal);
            _equippedByCategory = new Dictionary<CosmeticCategory, string>();

            InitializeDefaults();
        }

        /// <inheritdoc />
        public ICosmeticCatalog Catalog => _catalog;

        /// <inheritdoc />
        public CosmeticLoadoutSnapshot Snapshot => new CosmeticLoadoutSnapshot(_ownedItemIds, _equippedByCategory);

        /// <inheritdoc />
        public event Action<CosmeticLoadoutSnapshot> LoadoutChanged;

        /// <inheritdoc />
        public event Action<CosmeticPurchaseResult> CosmeticPurchased;

        /// <inheritdoc />
        public bool IsOwned(string itemId)
        {
            return !string.IsNullOrWhiteSpace(itemId) && _ownedItemIds.Contains(itemId);
        }

        /// <inheritdoc />
        public string GetEquippedId(CosmeticCategory category)
        {
            return _equippedByCategory.TryGetValue(category, out string id) ? id : null;
        }

        /// <inheritdoc />
        public bool TryGetEquippedItem(CosmeticCategory category, out CosmeticItemDefinition item)
        {
            if (_equippedByCategory.TryGetValue(category, out string itemId) &&
                _catalog.TryGetById(itemId, out item))
            {
                return true;
            }

            item = null;
            return false;
        }

        /// <inheritdoc />
        public CosmeticPurchaseResult TryPurchaseCosmetic(
            string itemId,
            IEconomyWallet wallet,
            bool equipOnPurchase = false)
        {
            if (wallet is null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (string.IsNullOrWhiteSpace(itemId) || !_catalog.TryGetById(itemId, out CosmeticItemDefinition item))
            {
                return new CosmeticPurchaseResult(
                    CosmeticPurchaseOutcome.ItemNotFound,
                    itemId ?? string.Empty,
                    0.0,
                    wallet.Balance);
            }

            if (_ownedItemIds.Contains(item.Id))
            {
                return new CosmeticPurchaseResult(
                    CosmeticPurchaseOutcome.AlreadyOwned,
                    item.Id,
                    0.0,
                    wallet.Balance);
            }

            if (!wallet.TrySpend(item.Price))
            {
                return new CosmeticPurchaseResult(
                    CosmeticPurchaseOutcome.InsufficientFunds,
                    item.Id,
                    0.0,
                    wallet.Balance);
            }

            _ownedItemIds.Add(item.Id);

            if (equipOnPurchase)
            {
                _equippedByCategory[item.Category] = item.Id;
            }

            var result = new CosmeticPurchaseResult(
                CosmeticPurchaseOutcome.Success,
                item.Id,
                item.Price,
                wallet.Balance);

            CosmeticPurchased?.Invoke(result);
            LoadoutChanged?.Invoke(Snapshot);
            return result;
        }

        /// <inheritdoc />
        public bool TryEquipCosmetic(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || !_catalog.TryGetById(itemId, out CosmeticItemDefinition item))
            {
                return false;
            }

            if (!_ownedItemIds.Contains(item.Id))
            {
                return false;
            }

            if (_equippedByCategory.TryGetValue(item.Category, out string currentId) &&
                string.Equals(currentId, item.Id, StringComparison.Ordinal))
            {
                return true;
            }

            _equippedByCategory[item.Category] = item.Id;
            LoadoutChanged?.Invoke(Snapshot);
            return true;
        }

        /// <inheritdoc />
        public void RestoreState(
            IEnumerable<string> ownedItemIds,
            IReadOnlyDictionary<CosmeticCategory, string> equippedByCategory)
        {
            _ownedItemIds.Clear();
            _equippedByCategory.Clear();

            UnlockDefaultItems();

            if (ownedItemIds != null)
            {
                foreach (string id in ownedItemIds)
                {
                    if (!string.IsNullOrWhiteSpace(id) && _catalog.TryGetById(id, out CosmeticItemDefinition item))
                    {
                        _ownedItemIds.Add(item.Id);
                    }
                }
            }

            if (equippedByCategory != null)
            {
                foreach (KeyValuePair<CosmeticCategory, string> pair in equippedByCategory)
                {
                    if (!string.IsNullOrWhiteSpace(pair.Value) &&
                        _catalog.TryGetById(pair.Value, out CosmeticItemDefinition item) &&
                        item.Category == pair.Key &&
                        _ownedItemIds.Contains(item.Id))
                    {
                        _equippedByCategory[pair.Key] = item.Id;
                    }
                }
            }

            EnsureDefaultEquippedForMissingCategories();
            LoadoutChanged?.Invoke(Snapshot);
        }

        private void InitializeDefaults()
        {
            UnlockDefaultItems();
            EnsureDefaultEquippedForMissingCategories();
        }

        private void UnlockDefaultItems()
        {
            for (int i = 0; i < _catalog.Items.Count; i++)
            {
                CosmeticItemDefinition item = _catalog.Items[i];
                if (item.UnlockedByDefault)
                {
                    _ownedItemIds.Add(item.Id);
                }
            }
        }

        private void EnsureDefaultEquippedForMissingCategories()
        {
            Array categories = Enum.GetValues(typeof(CosmeticCategory));
            for (int i = 0; i < categories.Length; i++)
            {
                var category = (CosmeticCategory)categories.GetValue(i);
                if (_equippedByCategory.ContainsKey(category))
                {
                    continue;
                }

                CosmeticItemDefinition defaultItem = _catalog.GetDefaultEquipped(category);
                if (defaultItem != null && _ownedItemIds.Contains(defaultItem.Id))
                {
                    _equippedByCategory[category] = defaultItem.Id;
                }
            }
        }
    }
}
