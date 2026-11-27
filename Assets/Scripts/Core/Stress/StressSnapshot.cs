namespace CampusBusDriver.Core.Stress
{
    /// <summary>
    /// Fotografía inmutable del estado actual del medidor de estrés (EST-01..EST-07).
    /// </summary>
    public readonly struct StressSnapshot
    {
        /// <summary>Nivel actual de estrés.</summary>
        public double Value { get; }

        /// <summary>Nivel normalizado de estrés en el rango [0, 1].</summary>
        public double Normalized { get; }

        /// <summary>Zona de umbral actual.</summary>
        public StressThresholdZone Zone { get; }

        /// <summary>Segundos reales acumulados en zona roja durante la jornada (EST-07, REP-07).</summary>
        public double RedZoneSeconds { get; }

        /// <summary>
        /// Crea una fotografía inmutable del medidor de estrés.
        /// </summary>
        public StressSnapshot(
            double value,
            double normalized,
            StressThresholdZone zone,
            double redZoneSeconds)
        {
            Value = value;
            Normalized = normalized;
            Zone = zone;
            RedZoneSeconds = redZoneSeconds;
        }
    }
}
