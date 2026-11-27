using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using CampusBusDriver.Core.Persistence;

namespace CampusBusDriver.Runtime.Persistence
{
    /// <summary>
    /// Implementación en disco de <see cref="ISaveGameRepository"/> usando <c>UnityEngine.JsonUtility</c>
    /// y escritura atómica por perfil en &lt;root&gt;/Profiles/&lt;profileId&gt;.json y ajustes en &lt;root&gt;/settings.json (GUA-01..GUA-03, INT-02, INT-04).
    /// </summary>
    public sealed class JsonSaveGameRepository : ISaveGameRepository
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        /// <summary>Directorio raíz donde se almacenan los perfiles y los ajustes globales.</summary>
        public string RootDirectory { get; }

        /// <summary>Directorio donde se almacenan los archivos JSON de cada perfil.</summary>
        public string ProfilesDirectory { get; }

        /// <summary>Ruta completa del archivo JSON de ajustes globales.</summary>
        public string SettingsFilePath { get; }

        /// <summary>
        /// Crea un repositorio JSON en <paramref name="rootDirectory"/> o en <c>Application.persistentDataPath/CampusBusDriverSaves</c> si es nulo o vacío.
        /// </summary>
        public JsonSaveGameRepository(string rootDirectory = null)
        {
            RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
                ? Path.Combine(Application.persistentDataPath, "CampusBusDriverSaves")
                : rootDirectory.Trim();
            ProfilesDirectory = Path.Combine(RootDirectory, "Profiles");
            SettingsFilePath = Path.Combine(RootDirectory, "settings.json");
        }

        /// <inheritdoc />
        public IReadOnlyList<ProfileSlotSummary> ListProfiles()
        {
            if (!Directory.Exists(ProfilesDirectory))
            {
                return Array.Empty<ProfileSlotSummary>();
            }

            string[] files = Directory.GetFiles(ProfilesDirectory, "*.json", SearchOption.TopDirectoryOnly);
            var summaries = new List<ProfileSlotSummary>(files.Length);

            for (int i = 0; i < files.Length; i++)
            {
                string filePath = files[i];
                string fileId = Path.GetFileNameWithoutExtension(filePath);
                if (!SaveProfileNameValidator.IsValidProfileId(fileId))
                {
                    continue;
                }

                if (!TryReadJson(filePath, out SaveGameData parsed) ||
                    !SaveProfileNameValidator.IsValidProfileId(parsed.ProfileId))
                {
                    continue;
                }

                summaries.Add(SaveGameMapper.ToSummary(parsed.Clone()));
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
            return SaveProfileNameValidator.IsValidProfileId(profileId) && File.Exists(GetProfileFilePath(profileId));
        }

        /// <inheritdoc />
        public bool TryLoadProfile(string profileId, out SaveGameData data)
        {
            if (!SaveProfileNameValidator.IsValidProfileId(profileId))
            {
                data = null;
                return false;
            }

            string profilePath = GetProfileFilePath(profileId);
            if (!TryReadJson(profilePath, out SaveGameData parsed) ||
                !SaveProfileNameValidator.IsValidProfileId(parsed.ProfileId))
            {
                data = null;
                return false;
            }

            data = parsed.Clone();
            return true;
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

            SaveGameData normalized = data.Clone();
            string json = JsonUtility.ToJson(normalized, prettyPrint: true);
            WriteJsonAtomic(GetProfileFilePath(normalized.ProfileId), json);
        }

        /// <inheritdoc />
        public bool DeleteProfile(string profileId)
        {
            if (!SaveProfileNameValidator.IsValidProfileId(profileId))
            {
                return false;
            }

            string profilePath = GetProfileFilePath(profileId);
            if (!File.Exists(profilePath))
            {
                return false;
            }

            File.Delete(profilePath);
            return true;
        }

        /// <inheritdoc />
        public SaveSettingsData LoadSettings()
        {
            if (TryReadJson(SettingsFilePath, out SaveSettingsData parsed))
            {
                return parsed.Clone();
            }

            return SaveSettingsData.CreateDefault();
        }

        /// <inheritdoc />
        public void SaveSettings(SaveSettingsData settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            SaveSettingsData normalized = settings.Clone();
            string json = JsonUtility.ToJson(normalized, prettyPrint: true);
            WriteJsonAtomic(SettingsFilePath, json);
        }

        private string GetProfileFilePath(string profileId)
        {
            return Path.Combine(ProfilesDirectory, profileId + ".json");
        }

        private static bool TryReadJson<T>(string filePath, out T result) where T : class
        {
            result = null;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return false;
                }

                result = JsonUtility.FromJson<T>(json);
                return result != null;
            }
            catch (Exception)
            {
                result = null;
                return false;
            }
        }

        private static void WriteJsonAtomic(string targetPath, string json)
        {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json, Utf8NoBom);
                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.Replace(tempPath, targetPath, destinationBackupFileName: null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Delete(targetPath);
                        File.Move(tempPath, targetPath);
                    }
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }
    }
}
