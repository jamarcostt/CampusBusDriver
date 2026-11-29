using System.Collections.Generic;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del catálogo de mejoras disponibles para el autobús.
    /// </summary>
    public interface IUpgradeCatalog
    {
        /// <summary>Lista ordenada de todas las mejoras configuradas.</summary>
        IReadOnlyList<UpgradeDefinition> Upgrades { get; }

        /// <summary>Suma total de niveles máximos disponibles en todo el catálogo (p. ej., 30).</summary>
        int TotalMaxLevels { get; }

        /// <summary>Obtiene una mejora por categoría o lanza <see cref="KeyNotFoundException"/>.</summary>
        UpgradeDefinition GetByCategory(UpgradeCategory category);

        /// <summary>Intenta obtener una mejora por categoría.</summary>
        bool TryGetByCategory(UpgradeCategory category, out UpgradeDefinition definition);

        /// <summary>Obtiene una mejora por identificador o lanza <see cref="KeyNotFoundException"/>.</summary>
        UpgradeDefinition GetById(string id);

        /// <summary>Intenta obtener una mejora por identificador.</summary>
        bool TryGetById(string id, out UpgradeDefinition definition);
    }
}
