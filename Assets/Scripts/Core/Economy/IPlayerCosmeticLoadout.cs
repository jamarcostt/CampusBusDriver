using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del inventario y equipamiento cosmético del jugador (ECO-12).
    /// </summary>
    public interface IPlayerCosmeticLoadout
    {
        /// <summary>Catálogo de cosméticos asociado.</summary>
        ICosmeticCatalog Catalog { get; }

        /// <summary>Instantánea actual de desbloqueos y equipamiento.</summary>
        CosmeticLoadoutSnapshot Snapshot { get; }

        /// <summary>Evento emitido cuando cambia la propiedad o el equipamiento de cosméticos.</summary>
        event Action<CosmeticLoadoutSnapshot> LoadoutChanged;

        /// <summary>Evento emitido al completar la compra de un cosmético.</summary>
        event Action<CosmeticPurchaseResult> CosmeticPurchased;

        /// <summary>Indica si el jugador posee el cosmético especificado.</summary>
        bool IsOwned(string itemId);

        /// <summary>Devuelve el identificador equipado para la categoría o null si no hay ninguno.</summary>
        string GetEquippedId(CosmeticCategory category);

        /// <summary>Intenta obtener la definición completa del cosmético equipado en una categoría.</summary>
        bool TryGetEquippedItem(CosmeticCategory category, out CosmeticItemDefinition item);

        /// <summary>Intenta comprar un cosmético cobrando su precio fijo al monedero.</summary>
        CosmeticPurchaseResult TryPurchaseCosmetic(
            string itemId,
            IEconomyWallet wallet,
            bool equipOnPurchase = false);

        /// <summary>Equipa un cosmético ya desbloqueado en su categoría correspondiente.</summary>
        bool TryEquipCosmetic(string itemId);

        /// <summary>Restaura los cosméticos desbloqueados y equipados desde un estado persistido.</summary>
        void RestoreState(
            IEnumerable<string> ownedItemIds,
            IReadOnlyDictionary<CosmeticCategory, string> equippedByCategory);
    }
}
