using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Economy
{
    /// <summary>
    /// Verifica la configuración económica, el monedero del jugador y el cálculo de ingresos por jornada (ECO-01..ECO-03, ECO-11).
    /// </summary>
    [TestFixture]
    public sealed class EconomyWalletAndEarningsTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void EconomyTuning_DefaultAndGameplayTuning_ExposeExpectedValuesAndFiveLevelCostTable()
        {
            EconomyTuning tuning = EconomyTuning.Default;
            EconomyTuning fromGameplay = GameplayTuning.Default.Economy;

            Assert.That(fromGameplay, Is.EqualTo(tuning));
            Assert.That(tuning.InitialBalance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(tuning.HourlyBasePay, Is.EqualTo(25.0).Within(Tolerance));
            Assert.That(tuning.MinReputationPayMultiplier, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(tuning.MaxReputationPayMultiplier, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(tuning.BonusPerExtraPassenger, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(tuning.MaxUpgradeLevel, Is.EqualTo(5));
            Assert.That(tuning.LevelOneUpgradeCost, Is.EqualTo(200.0).Within(Tolerance));
            Assert.That(tuning.UpgradeCostGrowthFactor, Is.EqualTo(1.7).Within(Tolerance));
            Assert.That(tuning.MaxLoadHandlingPenalty, Is.EqualTo(0.25).Within(Tolerance));
            Assert.That(tuning.HandlingLoadPenaltyReductionPerLevel, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(tuning.MaxLoadSpeedPenalty, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(tuning.SpeedLoadPenaltyReductionPerLevel, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(tuning.AccelerationBonusPerLevel, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(tuning.DoorDurationReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(tuning.MinDoorDurationMultiplier, Is.EqualTo(0.40).Within(Tolerance));

            double[] expectedCosts = { 200.0, 340.0, 578.0, 983.0, 1671.0 };
            Assert.That(tuning.BuildUpgradeCostTable(), Is.EqualTo(expectedCosts).Within(Tolerance));
            for (int level = 1; level <= 5; level++)
            {
                Assert.That(tuning.GetUpgradeCost(level), Is.EqualTo(expectedCosts[level - 1]).Within(Tolerance));
            }
        }

        [Test]
        public void EconomyTuning_InvalidArguments_ThrowExpectedExceptions()
        {
            Assert.Throws<ArgumentException>(() => new EconomyTuning(
                -1.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentException>(() => new EconomyTuning(
                0.0, 25.0, 1.5, 1.0, 2.0, 5, 200.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 0, 200.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 0.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 0.9, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 1.7, 1.0, 0.20, 0.20, 0.20, 0.08, 0.10, 0.40));

            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 0.0));

            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 1.7, 0.25, 0.20, 0.20, 0.20, 0.08, 0.10, 1.2));

            Assert.Throws<ArgumentOutOfRangeException>(() => EconomyTuning.Default.GetUpgradeCost(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => EconomyTuning.Default.GetUpgradeCost(6));
        }

        [Test]
        public void EconomyWallet_CreditAndTrySpend_UpdateTotalsEmitBalanceChangedAndKeepBalanceNonNegative()
        {
            var wallet = new EconomyWallet(EconomyTuning.Default);
            var events = new List<WalletSnapshot>();
            wallet.BalanceChanged += snapshot => events.Add(snapshot);

            Assert.That(wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(wallet.CanAfford(0.0), Is.True);
            Assert.That(wallet.CanAfford(10.0), Is.False);

            wallet.Credit(0.0);
            Assert.That(events, Is.Empty);

            wallet.Credit(150.0);
            Assert.That(wallet.Balance, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(wallet.TotalEarned, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(wallet.TotalSpent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(events, Has.Count.EqualTo(1));
            Assert.That(events[0].Balance, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(events[0].LastDelta, Is.EqualTo(150.0).Within(Tolerance));

            Assert.That(wallet.CanAfford(150.0), Is.True);
            Assert.That(wallet.CanAfford(150.01), Is.False);

            bool spentZero = wallet.TrySpend(0.0);
            Assert.That(spentZero, Is.True);
            Assert.That(events, Has.Count.EqualTo(1));

            bool spentTooMuch = wallet.TrySpend(200.0);
            Assert.That(spentTooMuch, Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(wallet.TotalSpent, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(events, Has.Count.EqualTo(1));

            bool spentValid = wallet.TrySpend(60.0);
            Assert.That(spentValid, Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(90.0).Within(Tolerance));
            Assert.That(wallet.TotalEarned, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(wallet.TotalSpent, Is.EqualTo(60.0).Within(Tolerance));
            Assert.That(events, Has.Count.EqualTo(2));
            Assert.That(events[1].Balance, Is.EqualTo(90.0).Within(Tolerance));
            Assert.That(events[1].LastDelta, Is.EqualTo(-60.0).Within(Tolerance));
        }

        [Test]
        public void EconomyWallet_SpendAndRestoreState_EnforceValidationsAndEmitDelta()
        {
            var wallet = new EconomyWallet(initialBalance: 80.0);
            var events = new List<WalletSnapshot>();
            wallet.BalanceChanged += snapshot => events.Add(snapshot);

            Assert.Throws<InvalidOperationException>(() => wallet.Spend(80.5));
            Assert.That(wallet.Balance, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(events, Is.Empty);

            wallet.Spend(30.0);
            Assert.That(wallet.Balance, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(events, Has.Count.EqualTo(1));
            Assert.That(events[0].LastDelta, Is.EqualTo(-30.0).Within(Tolerance));

            wallet.RestoreState(balance: 250.0, totalEarned: 400.0, totalSpent: 150.0);
            Assert.That(wallet.Balance, Is.EqualTo(250.0).Within(Tolerance));
            Assert.That(wallet.TotalEarned, Is.EqualTo(400.0).Within(Tolerance));
            Assert.That(wallet.TotalSpent, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(events, Has.Count.EqualTo(2));
            Assert.That(events[1].LastDelta, Is.EqualTo(200.0).Within(Tolerance));

            wallet.RestoreState(balance: 250.0, totalEarned: 400.0, totalSpent: 150.0);
            Assert.That(events, Has.Count.EqualTo(2));

            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Credit(-5.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.CanAfford(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.RestoreState(-1.0));
        }

        [Test]
        public void ShiftEarningsCalculator_AbandonedShift_ReturnsZeroEarningsEvenWithReputationAndExtraPassengers()
        {
            var calculator = new ShiftEarningsCalculator(GameplayTuning.Default);
            var inputs = new ShiftEarningsInputs(
                shiftHours: 3.0,
                finalReputation: 100.0,
                passengersTransported: 35,
                passengerObjective: 20,
                isAbandoned: true);

            ShiftEarningsResult result = calculator.Calculate(inputs);

            Assert.That(result.IsAbandoned, Is.True);
            Assert.That(result.ShiftHours, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.FinalReputation, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(result.ReputationMultiplier, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(result.BaseHourlyPay, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(result.BasePay, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(result.ExtraPassengers, Is.EqualTo(0));
            Assert.That(result.PassengerBonus, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(result.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void ShiftEarningsCalculator_ScalesByReputationAndAddsExtraPassengerBonus()
        {
            var calculator = new ShiftEarningsCalculator(GameplayTuning.Default);

            ShiftEarningsResult minRepResult = calculator.Calculate(new ShiftEarningsInputs(
                shiftHours: 3.0,
                finalReputation: -25.0,
                passengersTransported: 15,
                passengerObjective: 20));

            Assert.That(minRepResult.FinalReputation, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(minRepResult.ReputationMultiplier, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(minRepResult.BaseHourlyPay, Is.EqualTo(75.0).Within(Tolerance));
            Assert.That(minRepResult.BasePay, Is.EqualTo(37.5).Within(Tolerance));
            Assert.That(minRepResult.ExtraPassengers, Is.EqualTo(0));
            Assert.That(minRepResult.PassengerBonus, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(minRepResult.TotalEarnings, Is.EqualTo(37.5).Within(Tolerance));

            ShiftEarningsResult midRepResult = calculator.Calculate(new ShiftEarningsInputs(
                shiftHours: 3.0,
                finalReputation: 50.0,
                passengersTransported: 20,
                passengerObjective: 20));

            Assert.That(midRepResult.ReputationMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(midRepResult.BasePay, Is.EqualTo(75.0).Within(Tolerance));
            Assert.That(midRepResult.TotalEarnings, Is.EqualTo(75.0).Within(Tolerance));

            ShiftEarningsResult maxRepWithExtras = calculator.Calculate(new ShiftEarningsInputs(
                shiftHours: 3.0,
                finalReputation: 140.0,
                passengersTransported: 27,
                passengerObjective: 20));

            Assert.That(maxRepWithExtras.FinalReputation, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(maxRepWithExtras.ReputationMultiplier, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(maxRepWithExtras.BasePay, Is.EqualTo(112.5).Within(Tolerance));
            Assert.That(maxRepWithExtras.ExtraPassengers, Is.EqualTo(7));
            Assert.That(maxRepWithExtras.PassengerBonus, Is.EqualTo(14.0).Within(Tolerance));
            Assert.That(maxRepWithExtras.TotalEarnings, Is.EqualTo(126.5).Within(Tolerance));
        }

        [Test]
        public void ShiftEarningsCalculator_FromScheduleAndSummary_ComputesHoursAndExtraPassengers()
        {
            var calculator = new ShiftEarningsCalculator(GameplayTuning.Default);
            ShiftSchedule schedule = ShiftSchedule.FromTuning(ShiftTuning.Default);
            var summary = new ShiftPassengerSummary(
                totalGenerated: 28,
                objective: 20,
                transported: 25,
                notTransported: 3,
                stillOnBoard: 0,
                stillWaiting: 0,
                objectiveMet: true);

            ShiftEarningsInputs inputs = ShiftEarningsInputs.FromScheduleAndSummary(
                schedule: schedule,
                finalReputation: 75.0,
                summary: summary);

            ShiftEarningsResult result = calculator.Calculate(inputs);

            Assert.That(inputs.ShiftHours, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(result.ReputationMultiplier, Is.EqualTo(1.25).Within(Tolerance));
            Assert.That(result.BaseHourlyPay, Is.EqualTo(75.0).Within(Tolerance));
            Assert.That(result.BasePay, Is.EqualTo(93.75).Within(Tolerance));
            Assert.That(result.ExtraPassengers, Is.EqualTo(5));
            Assert.That(result.PassengerBonus, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(result.TotalEarnings, Is.EqualTo(103.75).Within(Tolerance));

            Assert.Throws<ArgumentNullException>(() => new ShiftEarningsCalculator((GameplayTuning)null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftEarningsInputs(-1.0, 50.0, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftEarningsInputs(3.0, double.NaN, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftEarningsInputs(3.0, 50.0, -1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShiftEarningsInputs(3.0, 50.0, 0, -1));
        }
    }
}
