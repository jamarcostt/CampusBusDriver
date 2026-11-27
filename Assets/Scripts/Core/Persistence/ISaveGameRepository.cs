using System.Collections.Generic;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Puerto hexagonal para la persistencia de perfiles de carrera y ajustes globales (GUA-01..GUA-03, INT-02, INT-04).
    /// </summary>
    public interface ISaveGameRepository
    {
        /// <summary>Lista los resúmenes de todos los perfiles disponibles.</summary>
        IReadOnlyList<ProfileSlotSummary> ListProfiles();

        /// <summary>Comprueba si existe un perfil guardado con el identificador indicado.</summary>
        bool ProfileExists(string profileId);

        /// <summary>Intenta cargar los datos completos de un perfil guardado.</summary>
        bool TryLoadProfile(string profileId, out SaveGameData data);

        /// <summary>Guarda o sobrescribe un perfil de carrera.</summary>
        void SaveProfile(SaveGameData data);

        /// <summary>Elimina un perfil guardado si existe.</summary>
        bool DeleteProfile(string profileId);

        /// <summary>Carga los ajustes globales de la aplicación.</summary>
        SaveSettingsData LoadSettings();

        /// <summary>Guarda los ajustes globales de la aplicación.</summary>
        void SaveSettings(SaveSettingsData settings);
    }
}
