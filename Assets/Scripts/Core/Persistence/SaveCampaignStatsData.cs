using System;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// DTO serializable mediante <c>UnityEngine.JsonUtility</c> para estadísticas acumuladas de campaña (GUA-02, INT-06).
    /// </summary>
    [Serializable]
    public sealed class SaveCampaignStatsData
    {
        public int TotalShiftsCompleted;
        public int TotalShiftsAbandoned;
        public int TotalPassengersTransported;
        public int TotalIncidents;
        public double TotalEarnings;
        public double HighestReputation;
        public double LowestReputation;
        public int ObjectiveMetCount;

        /// <summary>
        /// Crea una copia independiente del DTO de estadísticas.
        /// </summary>
        public SaveCampaignStatsData Clone()
        {
            return new SaveCampaignStatsData
            {
                TotalShiftsCompleted = TotalShiftsCompleted,
                TotalShiftsAbandoned = TotalShiftsAbandoned,
                TotalPassengersTransported = TotalPassengersTransported,
                TotalIncidents = TotalIncidents,
                TotalEarnings = TotalEarnings,
                HighestReputation = HighestReputation,
                LowestReputation = LowestReputation,
                ObjectiveMetCount = ObjectiveMetCount
            };
        }
    }
}
