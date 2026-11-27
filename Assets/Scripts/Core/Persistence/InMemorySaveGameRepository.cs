using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Implementación en memoria de <see cref="ISaveGameRepository"/> aislada mediante copias profundas para dominio y pruebas unitarias.
    /// </summary>
    public sealed class InMemorySaveGameRepository : ISaveGameRepository
    {
        private readonly Dictionary<string, SaveGameData> _profiles =
            new Dictionary<string, SaveGameData>(StringComparer.Ordinal);

        private SaveSettingsData _settings = SaveSettingsData.CreateDefault();

        /// <inheritdoc />
        public IReadOnlyList<ProfileSlotSummary> ListProfiles()
        {
            var summaries = new List<ProfileSlotSummary>(_profiles.Count);
            foreach (SaveGameData profile in _profiles.Values)
            {
                summaries.Add(SaveGameMapper.ToSummary(profile));
            }

            summaries.Sort((left, right) =>
            {
                int dateComparison = string.CompareOrdinal(right.LastSavedUtcIso, left.LastSavedUtcIso);
                return dateComparison != 0
                    ? dateComparison
                    : string.CompareOrdinal(left.ProfileId, right.ProfileId);
            });

            return summaries;
        }

        /// <inheritdoc />
        public bool ProfileExists(string profileId)
        {
            return SaveProfileNameValidator.IsValidProfileId(profileId) && _profiles.ContainsKey(profileId);
        }

        /// <inheritdoc />
        public bool TryLoadProfile(string profileId, out SaveGameData data)
        {
            if (SaveProfileNameValidator.IsValidProfileId(profileId) &&
                _profiles.TryGetValue(profileId, out SaveGameData stored))
            {
                data = stored.Clone();
                return true;
            }

            data = null;
            return false;
        }

        /// <inheritdoc />
        public void SaveProfile(SaveGameData data)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (!SaveProfileNameValidator.IsValidProfileId(data.ProfileId))
            {
                throw new ArgumentException(
                    $"El identificador de perfil '{data.ProfileId}' no es válido o seguro para persistencia.",
                    nameof(data));
            }

            _profiles[data.ProfileId] = data.Clone();
        }

        /// <inheritdoc />
        public bool DeleteProfile(string profileId)
        {
            return SaveProfileNameValidator.IsValidProfileId(profileId) && _profiles.Remove(profileId);
        }

        /// <inheritdoc />
        public SaveSettingsData LoadSettings()
        {
            return _settings.Clone();
        }

        /// <inheritdoc />
        public void SaveSettings(SaveSettingsData settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            _settings = settings.Clone();
        }
    }
}
