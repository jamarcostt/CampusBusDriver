using System;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// DTO serializable mediante <c>UnityEngine.JsonUtility</c> para una entrada del historial de jornadas (GUA-02).
    /// </summary>
    [Serializable]
    public sealed class SaveShiftHistoryEntry
    {
        public int ShiftNumber;
        public int WeekIndex;
        public int DayOfWeekIndex;
        public string DailyEventId = string.Empty;
        public int PassengersTransported;
        public int PassengerObjective;
        public double ReputationBefore;
        public double ReputationAfter;
        public double Earnings;
        public bool WasAbandoned;
        public int IncidentsCount;
        public int StarsEarned;

        /// <summary>
        /// Crea una copia independiente de la entrada del historial.
        /// </summary>
        public SaveShiftHistoryEntry Clone()
        {
            return new SaveShiftHistoryEntry
            {
                ShiftNumber = ShiftNumber,
                WeekIndex = WeekIndex,
                DayOfWeekIndex = DayOfWeekIndex,
                DailyEventId = DailyEventId ?? string.Empty,
                PassengersTransported = PassengersTransported,
                PassengerObjective = PassengerObjective,
                ReputationBefore = ReputationBefore,
                ReputationAfter = ReputationAfter,
                Earnings = Earnings,
                WasAbandoned = WasAbandoned,
                IncidentsCount = IncidentsCount,
                StarsEarned = StarsEarned
            };
        }
    }
}
