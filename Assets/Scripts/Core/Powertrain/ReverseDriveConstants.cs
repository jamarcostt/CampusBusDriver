namespace CampusBusDriver.Core.Powertrain
{
    /// <summary>
    /// Constantes de diseño para la conducción en marcha atrás (JUG-23, JUG-25).
    /// Core puro sin referencias a UnityEngine.
    /// </summary>
    public static class ReverseDriveConstants
    {
        public const float DefaultMaxReverseSpeedKmh = 18.0f;
        public const float ReverseSpeedTaperWindowKmh = 4.0f;
        public const float DefaultReverseWheelTorqueNm = 7000.0f;
        public const float MinSerializedReverseWheelTorqueNm = 5000.0f;
        public const float DirectionSwitchHysteresisSpeedMs = 0.3f; // ~1.08 km/h
    }
}
