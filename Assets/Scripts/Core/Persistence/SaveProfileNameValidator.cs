using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Validador y sanitizador de identificadores de perfil seguros para nombres de archivo multiplataforma (INT-02).
    /// </summary>
    public static class SaveProfileNameValidator
    {
        /// <summary>Longitud máxima permitida para un identificador de perfil.</summary>
        public const int MaxProfileIdLength = 64;

        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private static readonly HashSet<char> InvalidFileChars = new HashSet<char>(Path.GetInvalidFileNameChars());

        /// <summary>
        /// Indica si <paramref name="profileId"/> es un segmento de archivo seguro sin rutas ni caracteres inválidos.
        /// </summary>
        public static bool IsValidProfileId(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                return false;
            }

            if (profileId.Length > MaxProfileIdLength)
            {
                return false;
            }

            if (profileId.Contains("..") ||
                profileId.IndexOf('/') >= 0 ||
                profileId.IndexOf('\\') >= 0)
            {
                return false;
            }

            for (int i = 0; i < profileId.Length; i++)
            {
                char ch = profileId[i];
                if (!IsAllowedSafeChar(ch) || InvalidFileChars.Contains(ch))
                {
                    return false;
                }
            }

            if (ReservedDeviceNames.Contains(profileId))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Intenta sanitizar una cadena arbitraria para obtener un identificador de perfil seguro.
        /// </summary>
        public static bool TrySanitize(string rawProfileId, out string sanitizedId)
        {
            sanitizedId = string.Empty;
            if (string.IsNullOrWhiteSpace(rawProfileId))
            {
                return false;
            }

            string trimmed = rawProfileId.Trim();
            var builder = new StringBuilder(trimmed.Length);
            bool lastWasSeparator = false;

            for (int i = 0; i < trimmed.Length; i++)
            {
                char mapped = MapAsciiChar(trimmed[i]);
                if (IsAllowedSafeChar(mapped))
                {
                    if (mapped == '_' && lastWasSeparator)
                    {
                        continue;
                    }

                    builder.Append(mapped);
                    lastWasSeparator = mapped == '_';
                }
                else if (!lastWasSeparator && builder.Length > 0)
                {
                    builder.Append('_');
                    lastWasSeparator = true;
                }
            }

            string candidate = builder.ToString().Trim('_', '-');
            if (string.IsNullOrEmpty(candidate))
            {
                return false;
            }

            if (ReservedDeviceNames.Contains(candidate))
            {
                candidate = "profile_" + candidate;
            }

            if (candidate.Length > MaxProfileIdLength)
            {
                candidate = candidate.Substring(0, MaxProfileIdLength).TrimEnd('_', '-');
            }

            if (!IsValidProfileId(candidate))
            {
                return false;
            }

            sanitizedId = candidate;
            return true;
        }

        /// <summary>
        /// Sanitiza una cadena o lanza <see cref="ArgumentException"/> si no produce ningún carácter válido.
        /// </summary>
        public static string SanitizeOrThrow(string rawProfileId)
        {
            if (TrySanitize(rawProfileId, out string sanitized))
            {
                return sanitized;
            }

            throw new ArgumentException(
                "El identificador del perfil debe contener al menos un carácter alfanumérico válido.",
                nameof(rawProfileId));
        }

        /// <summary>
        /// Sanitiza una cadena o devuelve un identificador de respaldo garantizado como válido.
        /// </summary>
        public static string SanitizeOrFallback(string rawProfileId, string fallback = "driver_1")
        {
            if (TrySanitize(rawProfileId, out string sanitized))
            {
                return sanitized;
            }

            return TrySanitize(fallback, out string safeFallback) ? safeFallback : "driver_1";
        }

        private static bool IsAllowedSafeChar(char ch)
        {
            return (ch >= 'a' && ch <= 'z') ||
                   (ch >= 'A' && ch <= 'Z') ||
                   (ch >= '0' && ch <= '9') ||
                   ch == '_' ||
                   ch == '-';
        }

        private static char MapAsciiChar(char ch)
        {
            switch (ch)
            {
                case 'á': case 'à': case 'ä': case 'â': return 'a';
                case 'Á': case 'À': case 'Ä': case 'Â': return 'A';
                case 'é': case 'è': case 'ë': case 'ê': return 'e';
                case 'É': case 'È': case 'Ë': case 'Ê': return 'E';
                case 'í': case 'ì': case 'ï': case 'î': return 'i';
                case 'Í': case 'Ì': case 'Ï': case 'Î': return 'I';
                case 'ó': case 'ò': case 'ö': case 'ô': return 'o';
                case 'Ó': case 'Ò': case 'Ö': case 'Ô': return 'O';
                case 'ú': case 'ù': case 'ü': case 'û': return 'u';
                case 'Ú': case 'Ù': case 'Ü': case 'Û': return 'U';
                case 'ñ': return 'n';
                case 'Ñ': return 'N';
                case 'ç': return 'c';
                case 'Ç': return 'C';
                default: return ch;
            }
        }
    }
}
