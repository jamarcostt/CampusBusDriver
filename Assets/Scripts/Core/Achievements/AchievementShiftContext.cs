namespace CampusBusDriver.Core.Achievements
{
    /// <summary>
    /// Resumen de desempeño de una jornada completada para evaluar logros de línea completa.
    /// </summary>
    public readonly struct AchievementShiftContext
    {
        public bool RouteCompleted { get; }
        public bool ShiftCompleted { get; }
        public int Collisions { get; }
        public int PedestrianRunOvers { get; }
        public bool AnyStressIncrease { get; }
        public int GoodStopsInShift { get; }

        public AchievementShiftContext(
            bool routeCompleted,
            int collisions,
            int pedestrianRunOvers,
            bool anyStressIncrease,
            int goodStopsInShift = 0,
            bool shiftCompleted = true)
        {
            RouteCompleted = routeCompleted;
            ShiftCompleted = shiftCompleted;
            Collisions = collisions < 0 ? 0 : collisions;
            PedestrianRunOvers = pedestrianRunOvers < 0 ? 0 : pedestrianRunOvers;
            AnyStressIncrease = anyStressIncrease;
            GoodStopsInShift = goodStopsInShift < 0 ? 0 : goodStopsInShift;
        }
    }
}
