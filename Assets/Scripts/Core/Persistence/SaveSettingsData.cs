using System;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// DTO serializable mediante <c>UnityEngine.JsonUtility</c> para preferencias de audio, vídeo y control (INT-04).
    /// </summary>
    [Serializable]
    public sealed class SaveSettingsData
    {
        /// <summary>Versión actual del esquema de ajustes.</summary>
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public float MasterVolume = 1.0f;
        public float MusicVolume = 0.8f;
        public float SfxVolume = 1.0f;
        public bool FullScreen = true;
        public int QualityLevelIndex = 2;
        public float CameraSensitivity = 1.0f;
        public float GamepadCameraSensitivity = 1.0f;
        public bool InverseSteering;
        public bool HideShiftStartHelp;

        /// <summary>
        /// Crea una instancia con los valores predeterminados de fábrica.
        /// </summary>
        public static SaveSettingsData CreateDefault()
        {
            return new SaveSettingsData();
        }

        /// <summary>
        /// Crea una copia independiente de los ajustes.
        /// </summary>
        public SaveSettingsData Clone()
        {
            return new SaveSettingsData
            {
                SchemaVersion = SchemaVersion,
                MasterVolume = MasterVolume,
                MusicVolume = MusicVolume,
                SfxVolume = SfxVolume,
                FullScreen = FullScreen,
                QualityLevelIndex = QualityLevelIndex,
                CameraSensitivity = CameraSensitivity,
                GamepadCameraSensitivity = GamepadCameraSensitivity,
                InverseSteering = InverseSteering,
                HideShiftStartHelp = HideShiftStartHelp
            };
        }
    }
}
