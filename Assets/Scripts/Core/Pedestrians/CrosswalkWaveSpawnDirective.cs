namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Directiva inmutable de aparición para un peatón dentro de una oleada de paso de cebra.
    /// </summary>
    public readonly struct CrosswalkWaveSpawnDirective
    {
        public int SlotIndex { get; }
        public bool StartAtOppositeCurb { get; }
        public double LateralOffsetMeters { get; }
        public double WaitAtCurbSeconds { get; }

        public CrosswalkWaveSpawnDirective(
            int slotIndex,
            bool startAtOppositeCurb,
            double lateralOffsetMeters,
            double waitAtCurbSeconds)
        {
            SlotIndex = slotIndex;
            StartAtOppositeCurb = startAtOppositeCurb;
            LateralOffsetMeters = lateralOffsetMeters;
            WaitAtCurbSeconds = waitAtCurbSeconds;
        }
    }
}
