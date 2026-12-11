using System;
using System.Collections.Generic;
using System.Globalization;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Persistence
{
    /// <summary>
    /// Mapeador puro entre el agregado de dominio <see cref="CareerState"/> y los DTOs serializables <see cref="SaveGameData"/> / <see cref="ProfileSlotSummary"/>.
    /// </summary>
    public static class SaveGameMapper
    {
        /// <summary>
        /// Convierte una carrera en un DTO serializable compatible con <c>UnityEngine.JsonUtility</c>.
        /// </summary>
        public static SaveGameData ToSaveData(CareerState career, string timestampUtcIso = null)
        {
            if (career is null)
            {
                throw new ArgumentNullException(nameof(career));
            }

            string effectiveTimestamp = !string.IsNullOrWhiteSpace(timestampUtcIso)
                ? timestampUtcIso
                : DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

            string createdTimestamp = !string.IsNullOrWhiteSpace(career.CreatedUtcIso)
                ? career.CreatedUtcIso
                : effectiveTimestamp;

            CosmeticLoadoutSnapshot cosmeticsSnapshot = career.Economy.Cosmetics.Snapshot;
            var ownedCosmetics = new string[cosmeticsSnapshot.OwnedItemIds.Count];
            for (int i = 0; i < ownedCosmetics.Length; i++)
            {
                ownedCosmetics[i] = cosmeticsSnapshot.OwnedItemIds[i];
            }

            IReadOnlyList<CompletedShiftRecord> history = career.History;
            var savedHistory = new SaveShiftHistoryEntry[history.Count];
            for (int i = 0; i < history.Count; i++)
            {
                CompletedShiftRecord record = history[i];
                savedHistory[i] = new SaveShiftHistoryEntry
                {
                    ShiftNumber = record.ShiftNumber,
                    WeekIndex = record.WeekIndex,
                    DayOfWeekIndex = record.DayOfWeekIndex,
                    DailyEventId = record.DailyEventId,
                    PassengersTransported = record.PassengersTransported,
                    PassengerObjective = record.PassengerObjective,
                    ReputationBefore = record.ReputationBefore,
                    ReputationAfter = record.ReputationAfter,
                    Earnings = record.Earnings,
                    WasAbandoned = record.WasAbandoned,
                    IncidentsCount = record.IncidentsCount,
                    StarsEarned = record.StarsEarned
                };
            }

            CampaignStats stats = career.Stats;
            var savedStats = new SaveCampaignStatsData
            {
                TotalShiftsCompleted = stats.TotalShiftsCompleted,
                TotalShiftsAbandoned = stats.TotalShiftsAbandoned,
                TotalPassengersTransported = stats.TotalPassengersTransported,
                TotalIncidents = stats.TotalIncidents,
                TotalEarnings = stats.TotalEarnings,
                HighestReputation = stats.HighestReputation,
                LowestReputation = stats.LowestReputation,
                ObjectiveMetCount = stats.ObjectiveMetCount
            };

            var unlockedAchievements = new string[career.UnlockedAchievementIds.Count];
            int achIdx = 0;
            foreach (string achId in career.UnlockedAchievementIds)
            {
                unlockedAchievements[achIdx++] = achId;
            }

            return new SaveGameData
            {
                SchemaVersion = SaveGameData.CurrentSchemaVersion,
                ProfileId = career.ProfileId,
                DriverName = career.DriverName,
                CreatedUtcIso = createdTimestamp,
                LastSavedUtcIso = effectiveTimestamp,
                BaseSeed = career.BaseSeed,
                ShiftsCompleted = career.Calendar.TotalShiftsCompleted,
                CurrentReputation = career.CurrentReputation,
                WalletBalance = career.Economy.Wallet.Balance,
                TotalEarned = career.Economy.Wallet.TotalEarned,
                TotalSpent = career.Economy.Wallet.TotalSpent,
                HandlingLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Handling),
                SpeedLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Speed),
                AccelerationLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Acceleration),
                DoorsLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Doors),
                ComfortLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Comfort),
                HornLevel = career.Economy.Upgrades.GetLevel(UpgradeCategory.Horn),
                OwnedCosmeticIds = ownedCosmetics,
                UnlockedAchievementIds = unlockedAchievements,
                TotalGoodStops = career.TotalGoodStops,
                EquippedPaintId = cosmeticsSnapshot.GetEquippedId(CosmeticCategory.BusPaint) ?? string.Empty,
                EquippedAccessoryId = cosmeticsSnapshot.GetEquippedId(CosmeticCategory.BusAccessory) ?? string.Empty,
                Stats = savedStats,
                History = savedHistory
            };
        }

        /// <summary>
        /// Reconstruye un agregado <see cref="CareerState"/> tolerando arrays nulos, niveles fuera de rango o datos corruptos.
        /// </summary>
        public static CareerState FromSaveData(SaveGameData data, GameplayTuning tuning = null)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            GameplayTuning effectiveTuning = tuning ?? GameplayTuning.Default;
            CareerCalendarConfig calendarConfig = CareerCalendarConfig.Default;

            string safeProfileId = SaveProfileNameValidator.SanitizeOrFallback(data.ProfileId, "driver_1");
            string safeDriverName = string.IsNullOrWhiteSpace(data.DriverName) ? "Conductor" : data.DriverName.Trim();

            int clampedShiftsCompleted = Math.Max(0, Math.Min(calendarConfig.TotalShifts, data.ShiftsCompleted));
            var calendar = new CalendarPosition(clampedShiftsCompleted, calendarConfig);

            double reputation = SanitizeReputation(data.CurrentReputation, effectiveTuning.Reputation);

            var economy = new EconomyProfile(effectiveTuning);
            double balance = SanitizeNonNegativeFinite(data.WalletBalance);
            double totalEarned = SanitizeNonNegativeFinite(data.TotalEarned);
            double totalSpent = SanitizeNonNegativeFinite(data.TotalSpent);
            economy.Wallet.RestoreState(balance, totalEarned, totalSpent);

            var upgradeLevels = new Dictionary<UpgradeCategory, int>
            {
                { UpgradeCategory.Handling, data.HandlingLevel },
                { UpgradeCategory.Speed, data.SpeedLevel },
                { UpgradeCategory.Acceleration, data.AccelerationLevel },
                { UpgradeCategory.Doors, data.DoorsLevel },
                { UpgradeCategory.Comfort, data.ComfortLevel },
                { UpgradeCategory.Horn, data.HornLevel }
            };
            economy.Upgrades.RestoreLevels(upgradeLevels);

            var equipped = new Dictionary<CosmeticCategory, string>();
            if (!string.IsNullOrWhiteSpace(data.EquippedPaintId))
            {
                equipped[CosmeticCategory.BusPaint] = data.EquippedPaintId;
            }

            if (!string.IsNullOrWhiteSpace(data.EquippedAccessoryId))
            {
                equipped[CosmeticCategory.BusAccessory] = data.EquippedAccessoryId;
            }

            economy.Cosmetics.RestoreState(data.OwnedCosmeticIds ?? Array.Empty<string>(), equipped);

            List<CompletedShiftRecord> history = RestoreHistory(data.History, calendarConfig, effectiveTuning.Reputation);
            CampaignStats stats = RestoreStats(data.Stats, reputation, effectiveTuning.Reputation);

            string createdIso = string.IsNullOrWhiteSpace(data.CreatedUtcIso)
                ? data.LastSavedUtcIso
                : data.CreatedUtcIso;

            return new CareerState(
                profileId: safeProfileId,
                driverName: safeDriverName,
                baseSeed: data.BaseSeed,
                calendar: calendar,
                currentReputation: reputation,
                economy: economy,
                stats: stats,
                history: history,
                createdUtcIso: createdIso,
                unlockedAchievementIds: data.UnlockedAchievementIds,
                totalGoodStops: data.TotalGoodStops < 0 ? 0 : data.TotalGoodStops);
        }

        /// <summary>
        /// Proyecta un DTO de guardado en un resumen ligero para listados de perfiles.
        /// </summary>
        public static ProfileSlotSummary ToSummary(SaveGameData data)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            CareerCalendarConfig calendarConfig = CareerCalendarConfig.Default;
            int clampedShiftsCompleted = Math.Max(0, Math.Min(calendarConfig.TotalShifts, data.ShiftsCompleted));
            var calendar = new CalendarPosition(clampedShiftsCompleted, calendarConfig);

            double reputation = SanitizeReputation(data.CurrentReputation, ReputationTuning.Default);
            double walletBalance = SanitizeNonNegativeFinite(data.WalletBalance);
            string driverName = string.IsNullOrWhiteSpace(data.DriverName) ? "Conductor" : data.DriverName.Trim();

            return new ProfileSlotSummary(
                profileId: data.ProfileId ?? string.Empty,
                driverName: driverName,
                weekIndex: calendar.WeekIndex,
                dayOfWeekIndex: calendar.DayOfWeekIndex,
                shiftsCompleted: calendar.TotalShiftsCompleted,
                currentReputation: reputation,
                walletBalance: walletBalance,
                lastSavedUtcIso: data.LastSavedUtcIso ?? string.Empty,
                isSeasonCompleted: calendar.IsSeasonCompleted,
                totalStars: ComputeTotalStars(data.History));
        }

        private static int ComputeTotalStars(SaveShiftHistoryEntry[] history)
        {
            if (history == null || history.Length == 0)
            {
                return 0;
            }

            var bestByShift = new Dictionary<int, int>(history.Length);
            for (int i = 0; i < history.Length; i++)
            {
                SaveShiftHistoryEntry entry = history[i];
                if (entry == null || entry.WasAbandoned || entry.ShiftNumber < 1)
                {
                    continue;
                }

                int stars = Math.Max(0, Math.Min(3, entry.StarsEarned));
                if (!bestByShift.TryGetValue(entry.ShiftNumber, out int existing) || stars > existing)
                {
                    bestByShift[entry.ShiftNumber] = stars;
                }
            }

            int total = 0;
            foreach (int stars in bestByShift.Values)
            {
                total += stars;
            }

            return total;
        }

        private static List<CompletedShiftRecord> RestoreHistory(
            SaveShiftHistoryEntry[] rawHistory,
            CareerCalendarConfig calendarConfig,
            ReputationTuning reputationTuning)
        {
            var result = new List<CompletedShiftRecord>();
            if (rawHistory is null)
            {
                return result;
            }

            for (int i = 0; i < rawHistory.Length; i++)
            {
                SaveShiftHistoryEntry entry = rawHistory[i];
                if (entry is null)
                {
                    continue;
                }

                int shiftNumber = Math.Max(1, Math.Min(calendarConfig.TotalShifts, entry.ShiftNumber));
                int derivedWeek = ((shiftNumber - 1) / calendarConfig.DaysPerWeek) + 1;
                int derivedDay = ((shiftNumber - 1) % calendarConfig.DaysPerWeek) + 1;

                int weekIndex = entry.WeekIndex >= 1 && entry.WeekIndex <= calendarConfig.WeeksPerSeason
                    ? entry.WeekIndex
                    : derivedWeek;
                int dayIndex = entry.DayOfWeekIndex >= 1 && entry.DayOfWeekIndex <= calendarConfig.DaysPerWeek
                    ? entry.DayOfWeekIndex
                    : derivedDay;

                string eventId = string.IsNullOrWhiteSpace(entry.DailyEventId)
                    ? DailyEventDefinition.None.Id
                    : entry.DailyEventId;

                int passengers = Math.Max(0, entry.PassengersTransported);
                int objective = Math.Max(0, entry.PassengerObjective);
                int incidents = Math.Max(0, entry.IncidentsCount);
                double repBefore = SanitizeReputation(entry.ReputationBefore, reputationTuning);
                double repAfter = SanitizeReputation(entry.ReputationAfter, reputationTuning);
                double earnings = entry.WasAbandoned ? 0.0 : SanitizeNonNegativeFinite(entry.Earnings);

                result.Add(new CompletedShiftRecord(
                    shiftNumber: shiftNumber,
                    weekIndex: weekIndex,
                    dayOfWeekIndex: dayIndex,
                    dailyEventId: eventId,
                    passengersTransported: passengers,
                    passengerObjective: objective,
                    reputationBefore: repBefore,
                    reputationAfter: repAfter,
                    earnings: earnings,
                    wasAbandoned: entry.WasAbandoned,
                    incidentsCount: incidents,
                    starsEarned: Math.Max(0, Math.Min(3, entry.StarsEarned))));
            }

            return result;
        }

        private static CampaignStats RestoreStats(
            SaveCampaignStatsData rawStats,
            double currentReputation,
            ReputationTuning reputationTuning)
        {
            if (rawStats is null)
            {
                return CampaignStats.CreateInitial(currentReputation);
            }

            int completed = Math.Max(0, rawStats.TotalShiftsCompleted);
            int abandoned = Math.Max(0, rawStats.TotalShiftsAbandoned);
            int passengers = Math.Max(0, rawStats.TotalPassengersTransported);
            int incidents = Math.Max(0, rawStats.TotalIncidents);
            double earnings = SanitizeNonNegativeFinite(rawStats.TotalEarnings);
            int objectiveMet = Math.Max(0, rawStats.ObjectiveMetCount);

            bool hasUnsetBounds = completed == 0 &&
                                  abandoned == 0 &&
                                  rawStats.HighestReputation == 0.0 &&
                                  rawStats.LowestReputation == 0.0;

            double highest = hasUnsetBounds
                ? currentReputation
                : SanitizeReputation(rawStats.HighestReputation, reputationTuning);
            double lowest = hasUnsetBounds
                ? currentReputation
                : SanitizeReputation(rawStats.LowestReputation, reputationTuning);

            return new CampaignStats(
                totalShiftsCompleted: completed,
                totalShiftsAbandoned: abandoned,
                totalPassengersTransported: passengers,
                totalIncidents: incidents,
                totalEarnings: earnings,
                highestReputation: Math.Max(highest, lowest),
                lowestReputation: Math.Min(highest, lowest),
                objectiveMetCount: objectiveMet);
        }

        private static double SanitizeReputation(double value, ReputationTuning tuning)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return tuning.InitialReputation;
            }

            return ReputationEngine.ClampReputation(value, tuning);
        }

        private static double SanitizeNonNegativeFinite(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                return 0.0;
            }

            return value;
        }
    }
}
