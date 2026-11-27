using System.Collections.Generic;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del catálogo de cosméticos del autobús (ECO-12).
    /// </summary>
    public interface ICosmeticCatalog
    {
        /// <summary>Lista completa de cosméticos disponibles.</summary>
        IReadOnlyList<CosmeticItemDefinition> Items { get; }

        /// <summary>Obtiene todos los cosméticos pertenecientes a una categoría.</summary>
        IReadOnlyList<CosmeticItemDefinition> GetByCategory(CosmeticCategory category);

        /// <summary>Obtiene un cosmético por ID o lanza <see cref="KeyNotFoundException"/>.</summary>
        CosmeticItemDefinition GetById(string id);

        /// <summary>Intenta obtener un cosmético por identificador.</summary>
        bool TryGetById(string id, out CosmeticItemDefinition item);

        /// <summary>Devuelve el primer cosmético desbloqueado por defecto para la categoría, o null si no hay ninguno.</summary>
        CosmeticItemDefinition GetDefaultEquipped(CosmeticCategory category);
    }
}
