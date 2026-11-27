namespace CampusBusDriver.Core.Stress
{
    /// <summary>
    /// Zonas de umbral del medidor de estrés (EST-03).
    /// </summary>
    public enum StressThresholdZone
    {
        /// <summary>Zona verde: [0, 50).</summary>
        Green = 0,

        /// <summary>Zona amarilla: [50, 80).</summary>
        Yellow = 1,

        /// <summary>Zona roja: [80, 100].</summary>
        Red = 2
    }
}
