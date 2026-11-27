using System.Collections.Generic;

namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Contrato del catálogo de eventos diarios disponibles y su selección determinista por jornada.
    /// </summary>
    public interface IDailyEventCatalog
    {
        /// <summary>Lista de eventos configurados en el catálogo.</summary>
        IReadOnlyList<DailyEventDefinition> Events { get; }

        /// <summary>Obtiene un evento por su identificador.</summary>
        DailyEventDefinition GetById(string id);

        /// <summary>Intenta obtener un evento por su identificador.</summary>
        bool TryGetById(string id, out DailyEventDefinition dailyEvent);

        /// <summary>Selecciona de forma determinista el evento correspondiente a la semilla de jornada.</summary>
        DailyEventDefinition SelectForDay(int daySeed);
    }
}
