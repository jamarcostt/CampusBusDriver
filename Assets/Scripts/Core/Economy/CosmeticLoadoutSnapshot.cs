using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Instantánea inmutable de los cosméticos desbloqueados y equipados del jugador.
    /// </summary>
    public readonly struct CosmeticLoadoutSnapshot
    {
        private readonly string[] _ownedItemIds;
        private readonly IReadOnlyDictionary<CosmeticCategory, string> _equippedByCategory;

        /// <summary>Lista de identificadores de cosméticos desbloqueados.</summary>
        public IReadOnlyList<string> OwnedItemIds => _ownedItemIds ?? Array.Empty<string>();

        /// <summary>Mapa de identificador equipado por cada categoría cosmética.</summary>
        public IReadOnlyDictionary<CosmeticCategory, string> EquippedByCategory =>
            _equippedByCategory ?? EmptyEquipped;

        private static readonly IReadOnlyDictionary<CosmeticCategory, string> EmptyEquipped =
            new ReadOnlyDictionary<CosmeticCategory, string>(new Dictionary<CosmeticCategory, string>());

        /// <summary>
        /// Crea una instantánea inmutable del equipamiento cosmético.
        /// </summary>
        public CosmeticLoadoutSnapshot(
            IEnumerable<string> ownedItemIds,
            IReadOnlyDictionary<CosmeticCategory, string> equippedByCategory)
        {
            if (ownedItemIds is null)
            {
                _ownedItemIds = Array.Empty<string>();
            }
            else
            {
                var list = new List<string>(ownedItemIds);
                list.Sort(StringComparer.Ordinal);
                _ownedItemIds = list.ToArray();
            }

            if (equippedByCategory is null)
            {
                _equippedByCategory = EmptyEquipped;
            }
            else
            {
                var copy = new Dictionary<CosmeticCategory, string>();
                foreach (KeyValuePair<CosmeticCategory, string> pair in equippedByCategory)
                {
                    copy[pair.Key] = pair.Value;
                }

                _equippedByCategory = new ReadOnlyDictionary<CosmeticCategory, string>(copy);
            }
        }

        /// <summary>Indica si un cosmético está incluido en los desbloqueados.</summary>
        public bool IsOwned(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || _ownedItemIds is null)
            {
                return false;
            }

            for (int i = 0; i < _ownedItemIds.Length; i++)
            {
                if (string.Equals(_ownedItemIds[i], itemId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Obtiene el identificador equipado en la categoría indicada, o null si no hay ninguno.</summary>
        public string GetEquippedId(CosmeticCategory category)
        {
            return EquippedByCategory.TryGetValue(category, out string itemId) ? itemId : null;
        }
    }
}
