using System;
using CampusBusDriver.Core.Progression;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// DTO raíz serializable mediante <c>UnityEngine.JsonUtility</c> para la persistencia de un perfil de carrera (GUA-01..GUA-03).
    /// </summary>
    [Serializable]
    public sealed class SaveGameData
    {
        /// <summary>Versión actual del esquema de guardado.</summary>
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public string ProfileId = string.Empty;
        public string DriverName = string.Empty;
        public string CreatedUtcIso = string.Empty;
        public string LastSavedUtcIso = string.Empty;
        public int BaseSeed = CareerCalendarConfig.DefaultBaseSeed;
        public int ShiftsCompleted;
        public double CurrentReputation;
        public double WalletBalance;
        public double TotalEarned;
        public double TotalSpent;
        public int HandlingLevel;
        public int SpeedLevel;
        public int AccelerationLevel;
        public int DoorsLevel;
        public int ComfortLevel;
        public int HornLevel;
        public string[] OwnedCosmeticIds = Array.Empty<string>();
        public string[] UnlockedAchievementIds = Array.Empty<string>();
        public int TotalGoodStops;
        public string EquippedPaintId = string.Empty;
        public string EquippedAccessoryId = string.Empty;
        public SaveCampaignStatsData Stats = new SaveCampaignStatsData();
        public SaveShiftHistoryEntry[] History = Array.Empty<SaveShiftHistoryEntry>();

        /// <summary>
        /// Crea una copia profunda e independiente del DTO de guardado.
        /// </summary>
        public SaveGameData Clone()
        {
            string[] clonedCosmetics = OwnedCosmeticIds != null
                ? (string[])OwnedCosmeticIds.Clone()
                : Array.Empty<string>();

            string[] clonedAchievements = UnlockedAchievementIds != null
                ? (string[])UnlockedAchievementIds.Clone()
                : Array.Empty<string>();

            SaveShiftHistoryEntry[] clonedHistory;
            if (History != null)
            {
                clonedHistory = new SaveShiftHistoryEntry[History.Length];
                for (int i = 0; i < History.Length; i++)
                {
                    clonedHistory[i] = History[i] != null ? History[i].Clone() : null;
                }
            }
            else
            {
                clonedHistory = Array.Empty<SaveShiftHistoryEntry>();
            }

            return new SaveGameData
            {
                SchemaVersion = SchemaVersion,
                ProfileId = ProfileId ?? string.Empty,
                DriverName = DriverName ?? string.Empty,
                CreatedUtcIso = CreatedUtcIso ?? string.Empty,
                LastSavedUtcIso = LastSavedUtcIso ?? string.Empty,
                BaseSeed = BaseSeed,
                ShiftsCompleted = ShiftsCompleted,
                CurrentReputation = CurrentReputation,
                WalletBalance = WalletBalance,
                TotalEarned = TotalEarned,
                TotalSpent = TotalSpent,
                HandlingLevel = HandlingLevel,
                SpeedLevel = SpeedLevel,
                AccelerationLevel = AccelerationLevel,
                DoorsLevel = DoorsLevel,
                ComfortLevel = ComfortLevel,
                HornLevel = HornLevel,
                OwnedCosmeticIds = clonedCosmetics,
                UnlockedAchievementIds = clonedAchievements,
                TotalGoodStops = TotalGoodStops < 0 ? 0 : TotalGoodStops,
                EquippedPaintId = EquippedPaintId ?? string.Empty,
                EquippedAccessoryId = EquippedAccessoryId ?? string.Empty,
                Stats = Stats != null ? Stats.Clone() : new SaveCampaignStatsData(),
                History = clonedHistory
            };
        }
    }
}
