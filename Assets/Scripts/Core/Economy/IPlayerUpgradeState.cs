using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del estado de mejoras compradas por el jugador con validación y notificaciones reactivas.
    /// </summary>
    public interface IPlayerUpgradeState
    {
        /// <summary>Catálogo de mejoras asociado.</summary>
        IUpgradeCatalog Catalog { get; }

        /// <summary>Modificadores efectivos calculados con la configuración activa.</summary>
        AppliedUpgradeModifiers CurrentModifiers { get; }

        /// <summary>Instantánea actual del estado de mejoras.</summary>
        UpgradeStateSnapshot Snapshot { get; }

        /// <summary>Total de niveles de mejora instalados actualmente en todas las categorías.</summary>
        int InstalledUpgradeCount { get; }

        /// <summary>Suma máxima de niveles instalables según el catálogo activo (p. ej., 30).</summary>
        int MaxUpgradeLevels { get; }

        /// <summary>Evento emitido cada vez que cambia el nivel de alguna mejora.</summary>
        event Action<UpgradeStateSnapshot> UpgradesChanged;

        /// <summary>Evento emitido cuando se completa la compra de una mejora.</summary>
        event Action<UpgradePurchaseResult> UpgradePurchased;

        /// <summary>Obtiene el nivel actual de una categoría (0 si no tiene mejoras).</summary>
        int GetLevel(UpgradeCategory category);

        /// <summary>Obtiene el nivel máximo permitido para la categoría en el catálogo.</summary>
        int GetMaxLevel(UpgradeCategory category);

        /// <summary>Indica si la mejora ya alcanzó su nivel máximo.</summary>
        bool IsMaxLevel(UpgradeCategory category);

        /// <summary>Obtiene el coste del siguiente nivel si la mejora existe y no está al máximo.</summary>
        bool TryGetNextLevelCost(UpgradeCategory category, out double cost);

        /// <summary>Calcula los modificadores efectivos para una configuración concreta.</summary>
        AppliedUpgradeModifiers ComputeModifiers(GameplayTuning tuning);

        /// <summary>Intenta comprar el siguiente nivel de una mejora cobrando al monedero.</summary>
        UpgradePurchaseResult TryPurchaseUpgrade(UpgradeCategory category, IEconomyWallet wallet);

        /// <summary>Establece directamente el nivel de una mejora (uso en restauración o pruebas).</summary>
        void SetLevel(UpgradeCategory category, int level);

        /// <summary>Restaura en bloque los niveles guardados de las mejoras.</summary>
        void RestoreLevels(IReadOnlyDictionary<UpgradeCategory, int> levels);
    }
}
