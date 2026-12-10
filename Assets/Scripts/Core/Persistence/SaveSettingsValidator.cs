namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Validador y sanitizador puro para preferencias de usuario serializadas (<see cref="SaveSettingsData"/>) (INT-04).
    /// </summary>
    public static class SaveSettingsValidator
    {
        /// <summary>Volumen mínimo permitido para los canales de audio.</summary>
        public const float MinVolume = 0f;

        /// <summary>Volumen máximo permitido para los canales de audio.</summary>
        public const float MaxVolume = 1f;

        /// <summary>Sensibilidad mínima permitida para la cámara.</summary>
        public const float MinCameraSensitivity = 0.25f;

        /// <summary>Sensibilidad máxima permitida para la cámara.</summary>
        public const float MaxCameraSensitivity = 3.0f;

        /// <summary>
        /// Devuelve una copia saneada de <paramref name="settings"/> con todos los campos dentro de rangos seguros.
        /// Si <paramref name="settings"/> es nulo, parte de los valores predeterminados de fábrica.
        /// </summary>
        public static SaveSettingsData Sanitize(SaveSettingsData settings, int maxQualityLevelIndex = 5)
        {
            SaveSettingsData source = settings ?? SaveSettingsData.CreateDefault();
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();
            int safeMaxQuality = maxQualityLevelIndex < 0 ? 0 : maxQualityLevelIndex;

            return new SaveSettingsData
            {
                SchemaVersion = SaveSettingsData.CurrentSchemaVersion,
                MasterVolume = SanitizeFloat(source.MasterVolume, MinVolume, MaxVolume, defaults.MasterVolume),
                MusicVolume = SanitizeFloat(source.MusicVolume, MinVolume, MaxVolume, defaults.MusicVolume),
                SfxVolume = SanitizeFloat(source.SfxVolume, MinVolume, MaxVolume, defaults.SfxVolume),
                FullScreen = source.FullScreen,
                QualityLevelIndex = ClampInt(source.QualityLevelIndex, 0, safeMaxQuality),
                CameraSensitivity = SanitizeFloat(
                    source.CameraSensitivity,
                    MinCameraSensitivity,
                    MaxCameraSensitivity,
                    defaults.CameraSensitivity),
                GamepadCameraSensitivity = source.GamepadCameraSensitivity <= 0f ||
                                           float.IsNaN(source.GamepadCameraSensitivity) ||
                                           float.IsInfinity(source.GamepadCameraSensitivity)
                    ? defaults.GamepadCameraSensitivity
                    : SanitizeFloat(
                        source.GamepadCameraSensitivity,
                        MinCameraSensitivity,
                        MaxCameraSensitivity,
                        defaults.GamepadCameraSensitivity),
                InverseSteering = source.InverseSteering,
                HideShiftStartHelp = source.HideShiftStartHelp
            };
        }

        private static float SanitizeFloat(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
