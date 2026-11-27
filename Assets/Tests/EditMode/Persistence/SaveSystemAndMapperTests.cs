using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Persistence
{
    /// <summary>
    /// Pruebas unitarias de validación de nombres de perfil, mapeo carrera-DTO y repositorio en memoria (GUA-01, GUA-02, GUA-03).
    /// </summary>
    [TestFixture]
    public sealed class SaveSystemAndMapperTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void SaveProfileNameValidator_SanitizesAndRejectsPathTraversalOrReservedNames()
        {
            Assert.That(SaveProfileNameValidator.IsValidProfileId(null), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId(string.Empty), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("   "), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId(".."), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("../perfil"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("a..b"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("dir/perfil"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("dir\\perfil"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("CON"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("nul"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("COM1"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("LPT1"), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId(new string('a', 65)), Is.False);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("perfil con espacios"), Is.False);

            Assert.That(SaveProfileNameValidator.IsValidProfileId("driver_1"), Is.True);
            Assert.That(SaveProfileNameValidator.IsValidProfileId("Caceres-Line_2026"), Is.True);
            Assert.That(SaveProfileNameValidator.IsValidProfileId(new string('x', 64)), Is.True);

            Assert.That(SaveProfileNameValidator.TrySanitize("../Juan Pérez!", out string sanitizedName), Is.True);
            Assert.That(sanitizedName, Is.EqualTo("Juan_Perez"));
            Assert.That(SaveProfileNameValidator.IsValidProfileId(sanitizedName), Is.True);

            Assert.That(SaveProfileNameValidator.TrySanitize("CON", out string sanitizedReserved), Is.True);
            Assert.That(sanitizedReserved, Is.EqualTo("profile_CON"));
            Assert.That(SaveProfileNameValidator.IsValidProfileId(sanitizedReserved), Is.True);

            Assert.That(SaveProfileNameValidator.TrySanitize(new string('z', 90), out string sanitizedLong), Is.True);
            Assert.That(sanitizedLong.Length, Is.LessThanOrEqualTo(SaveProfileNameValidator.MaxProfileIdLength));
            Assert.That(SaveProfileNameValidator.IsValidProfileId(sanitizedLong), Is.True);

            Assert.That(SaveProfileNameValidator.TrySanitize("...///\\\\", out string emptyResult), Is.False);
            Assert.That(emptyResult, Is.EqualTo(string.Empty));
            Assert.That(SaveProfileNameValidator.SanitizeOrFallback("///", "driver_1"), Is.EqualTo("driver_1"));
            Assert.Throws<ArgumentException>(() => SaveProfileNameValidator.SanitizeOrThrow("///"));
        }

        [Test]
        public void SaveGameMapper_RoundTrip_PreservesCareerCalendarEconomyUpgradesCosmeticsStatsAndHistory()
        {
            const string createdIso = "2026-10-01T07:30:00.0000000Z";
            const string savedIso = "2026-10-05T19:45:00.0000000Z";

            GameplayTuning tuning = GameplayTuning.Default;
            CareerState career = CareerState.CreateNew(
                profileId: "campus_veteran",
                driverName: "Carlos",
                tuning: tuning,
                baseSeed: 9876,
                createdUtcIso: createdIso);

            DailyEventCatalog eventCatalog = DailyEventCatalog.CreateDefault();

            career.RecordCompletedShift(
                new ReputationEvaluation(4.0, -1.0, 0.0, 1.0, 4.0, 4.0, 50.0, 54.0),
                new ShiftEarningsResult(false, 8.0, 54.0, 1.04, 12.0, 99.84, 3, 15.0, 114.84),
                eventCatalog.Events[0],
                passengersTransported: 23,
                passengerObjective: 20,
                incidentsCount: 1);

            career.RecordAbandonedShift(
                newReputation: 49.0,
                dailyEvent: eventCatalog.Events[1],
                passengersTransported: 6,
                passengerObjective: 20,
                incidentsCount: 2);

            career.RecordCompletedShift(
                new ReputationEvaluation(5.0, 0.0, 0.0, 0.0, 5.0, 5.0, 49.0, 54.0),
                new ShiftEarningsResult(false, 8.0, 54.0, 1.04, 12.0, 99.84, 0, 0.0, 600.0),
                DailyEventDefinition.None,
                passengersTransported: 18,
                passengerObjective: 20,
                incidentsCount: 0);

            career.Economy.Wallet.Credit(1500.0);
            career.Economy.Wallet.TrySpend(120.0);

            career.Economy.Upgrades.SetLevel(UpgradeCategory.Handling, 0);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Speed, 1);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Acceleration, 2);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Doors, 3);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Comfort, 4);
            career.Economy.Upgrades.SetLevel(UpgradeCategory.Horn, 5);

            career.Economy.Cosmetics.TryPurchaseCosmetic("PAINT_CANOVAS_BLUE", career.Economy.Wallet, equipOnPurchase: true);
            career.Economy.Cosmetics.TryPurchaseCosmetic("ACC_LED_SIGN", career.Economy.Wallet, equipOnPurchase: true);

            SaveGameData dto = SaveGameMapper.ToSaveData(career, savedIso);
            CareerState restored = SaveGameMapper.FromSaveData(dto, tuning);
            ProfileSlotSummary summary = SaveGameMapper.ToSummary(dto);

            Assert.That(restored.ProfileId, Is.EqualTo(career.ProfileId));
            Assert.That(restored.DriverName, Is.EqualTo(career.DriverName));
            Assert.That(restored.BaseSeed, Is.EqualTo(career.BaseSeed));
            Assert.That(restored.CreatedUtcIso, Is.EqualTo(createdIso));

            Assert.That(restored.Calendar.TotalShiftsCompleted, Is.EqualTo(2));
            Assert.That(restored.Calendar.CurrentShiftNumber, Is.EqualTo(3));
            Assert.That(restored.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(restored.Calendar.DayOfWeekIndex, Is.EqualTo(3));
            Assert.That(restored.CurrentReputation, Is.EqualTo(career.CurrentReputation).Within(Tolerance));

            Assert.That(restored.Economy.Wallet.Balance, Is.EqualTo(career.Economy.Wallet.Balance).Within(Tolerance));
            Assert.That(restored.Economy.Wallet.TotalEarned, Is.EqualTo(career.Economy.Wallet.TotalEarned).Within(Tolerance));
            Assert.That(restored.Economy.Wallet.TotalSpent, Is.EqualTo(career.Economy.Wallet.TotalSpent).Within(Tolerance));

            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Handling), Is.EqualTo(0));
            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Speed), Is.EqualTo(1));
            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Acceleration), Is.EqualTo(2));
            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Doors), Is.EqualTo(3));
            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Comfort), Is.EqualTo(4));
            Assert.That(restored.Economy.Upgrades.GetLevel(UpgradeCategory.Horn), Is.EqualTo(5));

            Assert.That(restored.Economy.Cosmetics.IsOwned("PAINT_CAMPUS_GREEN"), Is.True);
            Assert.That(restored.Economy.Cosmetics.IsOwned("PAINT_CANOVAS_BLUE"), Is.True);
            Assert.That(restored.Economy.Cosmetics.IsOwned("ACC_NONE"), Is.True);
            Assert.That(restored.Economy.Cosmetics.IsOwned("ACC_LED_SIGN"), Is.True);
            Assert.That(restored.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CANOVAS_BLUE"));
            Assert.That(restored.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo("ACC_LED_SIGN"));

            Assert.That(restored.Stats.TotalShiftsCompleted, Is.EqualTo(career.Stats.TotalShiftsCompleted));
            Assert.That(restored.Stats.TotalShiftsAbandoned, Is.EqualTo(career.Stats.TotalShiftsAbandoned));
            Assert.That(restored.Stats.TotalPassengersTransported, Is.EqualTo(career.Stats.TotalPassengersTransported));
            Assert.That(restored.Stats.TotalIncidents, Is.EqualTo(career.Stats.TotalIncidents));
            Assert.That(restored.Stats.TotalEarnings, Is.EqualTo(career.Stats.TotalEarnings).Within(Tolerance));
            Assert.That(restored.Stats.HighestReputation, Is.EqualTo(career.Stats.HighestReputation).Within(Tolerance));
            Assert.That(restored.Stats.LowestReputation, Is.EqualTo(career.Stats.LowestReputation).Within(Tolerance));
            Assert.That(restored.Stats.ObjectiveMetCount, Is.EqualTo(career.Stats.ObjectiveMetCount));

            Assert.That(restored.History, Has.Count.EqualTo(3));
            for (int i = 0; i < career.History.Count; i++)
            {
                CompletedShiftRecord expected = career.History[i];
                CompletedShiftRecord actual = restored.History[i];
                Assert.That(actual.ShiftNumber, Is.EqualTo(expected.ShiftNumber));
                Assert.That(actual.WeekIndex, Is.EqualTo(expected.WeekIndex));
                Assert.That(actual.DayOfWeekIndex, Is.EqualTo(expected.DayOfWeekIndex));
                Assert.That(actual.DailyEventId, Is.EqualTo(expected.DailyEventId));
                Assert.That(actual.PassengersTransported, Is.EqualTo(expected.PassengersTransported));
                Assert.That(actual.PassengerObjective, Is.EqualTo(expected.PassengerObjective));
                Assert.That(actual.ReputationBefore, Is.EqualTo(expected.ReputationBefore).Within(Tolerance));
                Assert.That(actual.ReputationAfter, Is.EqualTo(expected.ReputationAfter).Within(Tolerance));
                Assert.That(actual.Earnings, Is.EqualTo(expected.Earnings).Within(Tolerance));
                Assert.That(actual.WasAbandoned, Is.EqualTo(expected.WasAbandoned));
                Assert.That(actual.IncidentsCount, Is.EqualTo(expected.IncidentsCount));
            }

            Assert.That(summary.ProfileId, Is.EqualTo(career.ProfileId));
            Assert.That(summary.DriverName, Is.EqualTo(career.DriverName));
            Assert.That(summary.WeekIndex, Is.EqualTo(restored.Calendar.WeekIndex));
            Assert.That(summary.DayOfWeekIndex, Is.EqualTo(restored.Calendar.DayOfWeekIndex));
            Assert.That(summary.ShiftsCompleted, Is.EqualTo(2));
            Assert.That(summary.CurrentReputation, Is.EqualTo(restored.CurrentReputation).Within(Tolerance));
            Assert.That(summary.WalletBalance, Is.EqualTo(restored.Economy.Wallet.Balance).Within(Tolerance));
            Assert.That(summary.LastSavedUtcIso, Is.EqualTo(savedIso));
            Assert.That(summary.IsSeasonCompleted, Is.False);
        }

        [Test]
        public void SaveGameMapper_FromSaveData_ToleratesCorruptNullArraysAndOutOfRangeValues()
        {
            GameplayTuning tuning = GameplayTuning.Default;

            var corruptOutOfRange = new SaveGameData
            {
                ProfileId = "../CON",
                DriverName = "   ",
                ShiftsCompleted = 999,
                CurrentReputation = 999.0,
                WalletBalance = -250.0,
                TotalEarned = double.PositiveInfinity,
                TotalSpent = -10.0,
                HandlingLevel = -3,
                SpeedLevel = 99,
                AccelerationLevel = -1,
                DoorsLevel = 12,
                ComfortLevel = -5,
                HornLevel = 42,
                OwnedCosmeticIds = null,
                EquippedPaintId = "INVALID_PAINT",
                EquippedAccessoryId = null,
                Stats = null,
                History = null
            };

            CareerState restoredClamped = SaveGameMapper.FromSaveData(corruptOutOfRange, tuning);

            Assert.That(SaveProfileNameValidator.IsValidProfileId(restoredClamped.ProfileId), Is.True);
            Assert.That(restoredClamped.DriverName, Is.EqualTo("Conductor"));
            Assert.That(restoredClamped.Calendar.TotalShiftsCompleted, Is.EqualTo(260));
            Assert.That(restoredClamped.Calendar.IsSeasonCompleted, Is.True);
            Assert.That(restoredClamped.CurrentReputation, Is.EqualTo(tuning.Reputation.MaxReputation).Within(Tolerance));
            Assert.That(restoredClamped.Economy.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(restoredClamped.Economy.Wallet.TotalEarned, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(restoredClamped.Economy.Wallet.TotalSpent, Is.EqualTo(0.0).Within(Tolerance));

            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Handling), Is.EqualTo(0));
            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Speed), Is.EqualTo(5));
            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Acceleration), Is.EqualTo(0));
            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Doors), Is.EqualTo(5));
            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Comfort), Is.EqualTo(0));
            Assert.That(restoredClamped.Economy.Upgrades.GetLevel(UpgradeCategory.Horn), Is.EqualTo(5));

            Assert.That(restoredClamped.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(restoredClamped.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo("ACC_NONE"));
            Assert.That(restoredClamped.History, Is.Empty);
            Assert.That(restoredClamped.Stats.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(restoredClamped.Stats.HighestReputation, Is.EqualTo(tuning.Reputation.MaxReputation).Within(Tolerance));

            var corruptNaN = new SaveGameData
            {
                ProfileId = "valid_fallback",
                ShiftsCompleted = -8,
                CurrentReputation = double.NaN,
                WalletBalance = double.NaN,
                OwnedCosmeticIds = null,
                Stats = null,
                History = null
            };

            CareerState restoredNaN = SaveGameMapper.FromSaveData(corruptNaN, tuning);
            Assert.That(restoredNaN.Calendar.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(restoredNaN.CurrentReputation, Is.EqualTo(tuning.Reputation.InitialReputation).Within(Tolerance));
            Assert.That(restoredNaN.Economy.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));

            ProfileSlotSummary corruptSummary = SaveGameMapper.ToSummary(corruptNaN);
            Assert.That(corruptSummary.ShiftsCompleted, Is.EqualTo(0));
            Assert.That(corruptSummary.CurrentReputation, Is.EqualTo(tuning.Reputation.InitialReputation).Within(Tolerance));
            Assert.That(corruptSummary.WalletBalance, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void InMemorySaveGameRepository_CrudProfilesAndSettings_IsolatesClonesAndListsSorted()
        {
            var repository = new InMemorySaveGameRepository();

            Assert.That(repository.ProfileExists("alpha"), Is.False);
            Assert.That(repository.ProfileExists("../bad"), Is.False);
            Assert.That(repository.TryLoadProfile("alpha", out SaveGameData missingData), Is.False);
            Assert.That(missingData, Is.Null);

            Assert.Throws<ArgumentNullException>(() => repository.SaveProfile(null));
            Assert.Throws<ArgumentException>(() => repository.SaveProfile(new SaveGameData { ProfileId = "../CON" }));

            var profileA = new SaveGameData
            {
                ProfileId = "alpha",
                DriverName = "Alpha",
                LastSavedUtcIso = "2026-10-01T10:00:00Z",
                WalletBalance = 100.0,
                OwnedCosmeticIds = new[] { "PAINT_CAMPUS_GREEN" },
                History = new[] { new SaveShiftHistoryEntry { ShiftNumber = 1, Earnings = 50.0 } }
            };

            var profileB = new SaveGameData
            {
                ProfileId = "beta",
                DriverName = "Beta",
                LastSavedUtcIso = "2026-10-03T12:00:00Z",
                WalletBalance = 300.0
            };

            var profileC = new SaveGameData
            {
                ProfileId = "aardvark",
                DriverName = "Aardvark",
                LastSavedUtcIso = "2026-10-03T12:00:00Z",
                WalletBalance = 200.0
            };

            repository.SaveProfile(profileA);
            repository.SaveProfile(profileB);
            repository.SaveProfile(profileC);

            // Mutar el DTO original tras guardar no debe afectar al almacén interno.
            profileA.WalletBalance = 9999.0;
            profileA.OwnedCosmeticIds[0] = "MUTATED";
            profileA.History[0].Earnings = 8888.0;

            Assert.That(repository.ProfileExists("alpha"), Is.True);
            Assert.That(repository.TryLoadProfile("alpha", out SaveGameData loadedA), Is.True);
            Assert.That(loadedA.WalletBalance, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(loadedA.OwnedCosmeticIds[0], Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(loadedA.History[0].Earnings, Is.EqualTo(50.0).Within(Tolerance));

            // Mutar el DTO devuelto por TryLoadProfile no debe afectar a futuras lecturas.
            loadedA.WalletBalance = 12345.0;
            Assert.That(repository.TryLoadProfile("alpha", out SaveGameData reloadedA), Is.True);
            Assert.That(reloadedA.WalletBalance, Is.EqualTo(100.0).Within(Tolerance));

            IReadOnlyList<ProfileSlotSummary> list = repository.ListProfiles();
            Assert.That(list, Has.Count.EqualTo(3));
            Assert.That(list[0].ProfileId, Is.EqualTo("aardvark"));
            Assert.That(list[1].ProfileId, Is.EqualTo("beta"));
            Assert.That(list[2].ProfileId, Is.EqualTo("alpha"));

            Assert.That(repository.DeleteProfile("beta"), Is.True);
            Assert.That(repository.DeleteProfile("beta"), Is.False);
            Assert.That(repository.DeleteProfile("../bad"), Is.False);
            Assert.That(repository.ProfileExists("beta"), Is.False);
            Assert.That(repository.ListProfiles(), Has.Count.EqualTo(2));

            SaveSettingsData defaultSettings = repository.LoadSettings();
            Assert.That(defaultSettings.MasterVolume, Is.EqualTo(1.0f));
            Assert.Throws<ArgumentNullException>(() => repository.SaveSettings(null));

            var customSettings = new SaveSettingsData
            {
                MasterVolume = 0.45f,
                MusicVolume = 0.25f,
                SfxVolume = 0.8f,
                FullScreen = false,
                QualityLevelIndex = 1,
                CameraSensitivity = 1.6f,
                InverseSteering = true
            };

            repository.SaveSettings(customSettings);
            customSettings.MasterVolume = 0.0f;

            SaveSettingsData loadedSettings = repository.LoadSettings();
            Assert.That(loadedSettings.MasterVolume, Is.EqualTo(0.45f));
            Assert.That(loadedSettings.MusicVolume, Is.EqualTo(0.25f));
            Assert.That(loadedSettings.SfxVolume, Is.EqualTo(0.8f));
            Assert.That(loadedSettings.FullScreen, Is.False);
            Assert.That(loadedSettings.QualityLevelIndex, Is.EqualTo(1));
            Assert.That(loadedSettings.CameraSensitivity, Is.EqualTo(1.6f));
            Assert.That(loadedSettings.InverseSteering, Is.True);

            loadedSettings.InverseSteering = false;
            Assert.That(repository.LoadSettings().InverseSteering, Is.True);
        }
    }
}
