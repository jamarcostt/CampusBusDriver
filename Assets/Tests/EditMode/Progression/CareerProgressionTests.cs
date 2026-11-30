using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Progression
{
    /// <summary>
    /// Pruebas unitarias de progresión anual, calendario de 260 jornadas, abandono (GUA-03) y reinicio de temporada (JUG-05, JUG-08).
    /// </summary>
    [TestFixture]
    public sealed class CareerProgressionTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void CalendarPosition_ComputesWeekDayNamesAndSeasonCompletionAcross260Shifts()
        {
            CareerCalendarConfig config = CareerCalendarConfig.Default;
            Assert.That(config.WeeksPerSeason, Is.EqualTo(52));
            Assert.That(config.DaysPerWeek, Is.EqualTo(5));
            Assert.That(config.TotalShifts, Is.EqualTo(260));

            var position = new CalendarPosition(0, config);

            Assert.That(position.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(position.CurrentShiftNumber, Is.EqualTo(1));
            Assert.That(position.WeekIndex, Is.EqualTo(1));
            Assert.That(position.DayOfWeekIndex, Is.EqualTo(1));
            Assert.That(position.DayName, Is.EqualTo("Lunes"));
            Assert.That(position.IsSeasonCompleted, Is.False);
            Assert.That(position.Progress01, Is.EqualTo(0.0).Within(Tolerance));

            int initialSeed = position.GetDaySeed(CareerCalendarConfig.DefaultBaseSeed);
            Assert.That(initialSeed, Is.GreaterThanOrEqualTo(0));
            Assert.That(position.GetDaySeed(CareerCalendarConfig.DefaultBaseSeed), Is.EqualTo(initialSeed));

            string[] expectedWeekDays = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" };

            for (int completed = 0; completed < 260; completed++)
            {
                int expectedShift = completed + 1;
                int expectedWeek = (completed / 5) + 1;
                int expectedDay = (completed % 5) + 1;

                Assert.That(position.TotalShiftsCompleted, Is.EqualTo(completed));
                Assert.That(position.CurrentShiftNumber, Is.EqualTo(expectedShift));
                Assert.That(position.WeekIndex, Is.EqualTo(expectedWeek));
                Assert.That(position.DayOfWeekIndex, Is.EqualTo(expectedDay));
                Assert.That(position.DayName, Is.EqualTo(expectedWeekDays[expectedDay - 1]));
                Assert.That(position.IsSeasonCompleted, Is.False);

                if (expectedShift == 5)
                {
                    Assert.That(position.WeekIndex, Is.EqualTo(1));
                    Assert.That(position.DayOfWeekIndex, Is.EqualTo(5));
                    Assert.That(position.DayName, Is.EqualTo("Viernes"));
                }
                else if (expectedShift == 6)
                {
                    Assert.That(position.WeekIndex, Is.EqualTo(2));
                    Assert.That(position.DayOfWeekIndex, Is.EqualTo(1));
                    Assert.That(position.DayName, Is.EqualTo("Lunes"));
                }

                position = position.Advance();
            }

            Assert.That(position.TotalShiftsCompleted, Is.EqualTo(260));
            Assert.That(position.CurrentShiftNumber, Is.EqualTo(260));
            Assert.That(position.WeekIndex, Is.EqualTo(52));
            Assert.That(position.DayOfWeekIndex, Is.EqualTo(5));
            Assert.That(position.DayName, Is.EqualTo("Viernes"));
            Assert.That(position.IsSeasonCompleted, Is.True);
            Assert.That(position.Progress01, Is.EqualTo(1.0).Within(Tolerance));

            int finalDaySeed = position.GetDaySeed(CareerCalendarConfig.DefaultBaseSeed);
            Assert.That(finalDaySeed, Is.GreaterThanOrEqualTo(0));
            Assert.That(finalDaySeed, Is.Not.EqualTo(initialSeed));

            CalendarPosition beyondSeason = position.Advance();
            Assert.That(beyondSeason.TotalShiftsCompleted, Is.EqualTo(260));
            Assert.That(beyondSeason.IsSeasonCompleted, Is.True);
        }

        [Test]
        public void CareerState_RecordCompletedShift_UpdatesCalendarReputationEconomyStatsAndEvent()
        {
            GameplayTuning tuning = GameplayTuning.Default;
            CareerState career = CareerState.CreateNew("driver_campus", "Lucía", tuning, baseSeed: 4242);

            double initialBalance = career.Economy.Wallet.Balance;
            var careerEvents = new List<CareerSnapshot>();
            var walletEvents = new List<WalletSnapshot>();
            career.CareerUpdated += snapshot => careerEvents.Add(snapshot);
            career.Economy.Wallet.BalanceChanged += snapshot => walletEvents.Add(snapshot);

            var repEval = new ReputationEvaluation(
                passengerComponent: 4.0,
                incidentComponent: 0.0,
                stressComponent: 0.0,
                dailyEventComponent: 2.0,
                rawDelta: 6.0,
                clampedDelta: 6.0,
                previousReputation: 50.0,
                newReputation: 56.0);

            var earnings = new ShiftEarningsResult(
                isAbandoned: false,
                shiftHours: 8.0,
                finalReputation: 56.0,
                reputationMultiplier: 1.06,
                baseHourlyPay: 12.0,
                basePay: 101.76,
                extraPassengers: 4,
                passengerBonus: 20.0,
                totalEarnings: 121.76);

            DailyEventDefinition dailyEvent = DailyEventCatalog.CreateDefault().Events[0];

            CompletedShiftRecord record = career.RecordCompletedShift(
                repEval: repEval,
                earnings: earnings,
                dailyEvent: dailyEvent,
                passengersTransported: 24,
                passengerObjective: 20,
                incidentsCount: 1,
                applyEarningsToWallet: true);

            Assert.That(record.ShiftNumber, Is.EqualTo(1));
            Assert.That(record.WeekIndex, Is.EqualTo(1));
            Assert.That(record.DayOfWeekIndex, Is.EqualTo(1));
            Assert.That(record.DailyEventId, Is.EqualTo(dailyEvent.Id));
            Assert.That(record.PassengersTransported, Is.EqualTo(24));
            Assert.That(record.PassengerObjective, Is.EqualTo(20));
            Assert.That(record.ObjectiveMet, Is.True);
            Assert.That(record.WasAbandoned, Is.False);
            Assert.That(record.ReputationBefore, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(record.ReputationAfter, Is.EqualTo(56.0).Within(Tolerance));
            Assert.That(record.Earnings, Is.EqualTo(121.76).Within(Tolerance));
            Assert.That(record.IncidentsCount, Is.EqualTo(1));

            Assert.That(walletEvents, Has.Count.EqualTo(1));
            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(initialBalance + 121.76).Within(Tolerance));
            Assert.That(career.Economy.Wallet.TotalEarned, Is.EqualTo(121.76).Within(Tolerance));

            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(2));
            Assert.That(career.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.DayOfWeekIndex, Is.EqualTo(2));
            Assert.That(career.Calendar.DayName, Is.EqualTo("Martes"));

            Assert.That(career.CurrentReputation, Is.EqualTo(56.0).Within(Tolerance));
            Assert.That(career.Stats.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.Stats.TotalShiftsAbandoned, Is.EqualTo(0));
            Assert.That(career.Stats.ObjectiveMetCount, Is.EqualTo(1));
            Assert.That(career.Stats.TotalPassengersTransported, Is.EqualTo(24));
            Assert.That(career.Stats.TotalIncidents, Is.EqualTo(1));
            Assert.That(career.Stats.TotalEarnings, Is.EqualTo(121.76).Within(Tolerance));
            Assert.That(career.Stats.HighestReputation, Is.EqualTo(56.0).Within(Tolerance));
            Assert.That(career.Stats.LowestReputation, Is.EqualTo(50.0).Within(Tolerance));

            Assert.That(career.History, Has.Count.EqualTo(1));
            Assert.That(careerEvents, Has.Count.EqualTo(1));
            Assert.That(careerEvents[0].Calendar.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(careerEvents[0].CurrentReputation, Is.EqualTo(56.0).Within(Tolerance));
            Assert.That(careerEvents[0].Economy.Wallet.Balance, Is.EqualTo(initialBalance + 121.76).Within(Tolerance));
            Assert.That(careerEvents[0].HistoryCount, Is.EqualTo(1));
        }

        [Test]
        public void CareerState_RecordAbandonedShift_UpdatesReputationAndStatsAndAdvancesCalendar()
        {
            CareerState career = CareerState.CreateNew("driver_gua03", "Marcos", GameplayTuning.Default, baseSeed: 1234);

            // Avanzamos primero una jornada completada para verificar que el abandono consume la siguiente jornada.
            career.RecordCompletedShift(
                new ReputationEvaluation(3.0, 0.0, 3.0, 3.0, 50.0, 53.0),
                new ShiftEarningsResult(false, 8.0, 53.0, 1.03, 12.0, 98.88, 0, 0.0, 98.88),
                DailyEventDefinition.None,
                passengersTransported: 15,
                passengerObjective: 15,
                incidentsCount: 0);

            double balanceBeforeAbandon = career.Economy.Wallet.Balance;
            double totalEarnedBeforeAbandon = career.Economy.Wallet.TotalEarned;
            int completedBeforeAbandon = career.Calendar.TotalShiftsCompleted;
            int shiftBeforeAbandon = career.Calendar.CurrentShiftNumber;

            var careerEvents = new List<CareerSnapshot>();
            career.CareerUpdated += snapshot => careerEvents.Add(snapshot);

            CompletedShiftRecord abandonedRecord = career.RecordAbandonedShift(
                newReputation: 48.0,
                dailyEvent: DailyEventDefinition.None,
                passengersTransported: 9,
                passengerObjective: 15,
                incidentsCount: 2);

            Assert.That(abandonedRecord.WasAbandoned, Is.True);
            Assert.That(abandonedRecord.Earnings, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(abandonedRecord.ObjectiveMet, Is.False);
            Assert.That(abandonedRecord.ShiftNumber, Is.EqualTo(shiftBeforeAbandon));
            Assert.That(abandonedRecord.ReputationBefore, Is.EqualTo(53.0).Within(Tolerance));
            Assert.That(abandonedRecord.ReputationAfter, Is.EqualTo(48.0).Within(Tolerance));

            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(completedBeforeAbandon + 1));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(shiftBeforeAbandon + 1));
            Assert.That(career.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.DayOfWeekIndex, Is.EqualTo(3));

            Assert.That(career.CurrentReputation, Is.EqualTo(48.0).Within(Tolerance));
            Assert.That(career.Stats.TotalShiftsCompleted, Is.EqualTo(1));
            Assert.That(career.Stats.TotalShiftsAbandoned, Is.EqualTo(1));
            Assert.That(career.Stats.ObjectiveMetCount, Is.EqualTo(1));
            Assert.That(career.Stats.TotalPassengersTransported, Is.EqualTo(15));
            Assert.That(career.Stats.TotalIncidents, Is.EqualTo(0));
            Assert.That(career.Stats.TotalEarnings, Is.EqualTo(98.88).Within(Tolerance));
            Assert.That(career.Stats.LowestReputation, Is.EqualTo(48.0).Within(Tolerance));

            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(balanceBeforeAbandon).Within(Tolerance));
            Assert.That(career.Economy.Wallet.TotalEarned, Is.EqualTo(totalEarnedBeforeAbandon).Within(Tolerance));
            Assert.That(career.History, Has.Count.EqualTo(2));
            Assert.That(careerEvents, Has.Count.EqualTo(1));
            Assert.That(careerEvents[0].Calendar.TotalShiftsCompleted, Is.EqualTo(2));
        }

        [Test]
        public void CareerState_ResetNewSeason_ResetsCalendarKeepingProfileIdentity()
        {
            const string createdIso = "2026-09-01T08:00:00.0000000Z";
            GameplayTuning tuning = GameplayTuning.Default;
            CareerState career = CareerState.CreateNew(
                profileId: "caceres_pro",
                driverName: "Elena",
                tuning: tuning,
                baseSeed: 1000,
                createdUtcIso: createdIso);

            career.RecordCompletedShift(
                new ReputationEvaluation(5.0, 0.0, 5.0, 5.0, 50.0, 55.0),
                new ShiftEarningsResult(false, 8.0, 55.0, 1.05, 12.0, 100.8, 2, 10.0, 500.0),
                DailyEventDefinition.None,
                passengersTransported: 22,
                passengerObjective: 20,
                incidentsCount: 0);

            career.Economy.Upgrades.TryPurchaseUpgrade(UpgradeCategory.Speed, career.Economy.Wallet);
            career.Economy.Cosmetics.TryPurchaseCosmetic("PAINT_CANOVAS_BLUE", career.Economy.Wallet, equipOnPurchase: true);

            var events = new List<CareerSnapshot>();
            career.CareerUpdated += snapshot => events.Add(snapshot);

            career.ResetNewSeason(newBaseSeed: 7777, resetEconomy: true);

            Assert.That(career.ProfileId, Is.EqualTo("caceres_pro"));
            Assert.That(career.DriverName, Is.EqualTo("Elena"));
            Assert.That(career.CreatedUtcIso, Is.EqualTo(createdIso));
            Assert.That(career.BaseSeed, Is.EqualTo(7777));

            Assert.That(career.Calendar.WeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.DayOfWeekIndex, Is.EqualTo(1));
            Assert.That(career.Calendar.CurrentShiftNumber, Is.EqualTo(1));
            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(career.Calendar.IsSeasonCompleted, Is.False);

            Assert.That(career.CurrentReputation, Is.EqualTo(tuning.Reputation.InitialReputation).Within(Tolerance));
            Assert.That(career.Stats.TotalShiftsCompleted, Is.EqualTo(0));
            Assert.That(career.Stats.TotalShiftsAbandoned, Is.EqualTo(0));
            Assert.That(career.Stats.ObjectiveMetCount, Is.EqualTo(0));
            Assert.That(career.Stats.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(career.History, Is.Empty);

            Assert.That(career.Economy.Wallet.Balance, Is.EqualTo(tuning.Economy.InitialBalance).Within(Tolerance));
            Assert.That(career.Economy.Upgrades.GetLevel(UpgradeCategory.Speed), Is.EqualTo(0));
            Assert.That(career.Economy.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(career.Economy.Cosmetics.IsOwned("PAINT_CANOVAS_BLUE"), Is.False);
            Assert.That(events, Has.Count.EqualTo(1));
        }
    }
}
