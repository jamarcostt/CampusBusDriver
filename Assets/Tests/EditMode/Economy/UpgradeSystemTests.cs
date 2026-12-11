using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Economy
{
    /// <summary>
    /// Verifica el catálogo de mejoras, la progresión de niveles 0..5 y los modificadores efectivos (ECO-04..ECO-11).
    /// </summary>
    [TestFixture]
    public sealed class UpgradeSystemTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void UpgradeCatalog_CreateDefault_ContainsAllSixCategoriesWithFiveAscendingLevels()
        {
            UpgradeCatalog catalog = UpgradeCatalog.CreateDefault();
            double[] expectedCosts = { 200.0, 340.0, 578.0, 983.0, 1671.0 };

            UpgradeCategory[] expectedCategories =
            {
                UpgradeCategory.Handling,
                UpgradeCategory.Speed,
                UpgradeCategory.Acceleration,
                UpgradeCategory.Doors,
                UpgradeCategory.Comfort,
                UpgradeCategory.Horn
            };

            Assert.That(catalog.Upgrades.Count, Is.EqualTo(expectedCategories.Length));

            foreach (UpgradeCategory category in expectedCategories)
            {
                UpgradeDefinition definition = catalog.GetByCategory(category);
                Assert.That(definition.MaxLevel, Is.EqualTo(5));
                Assert.That(definition.LevelCosts, Is.EqualTo(expectedCosts).Within(Tolerance));
                Assert.That(catalog.TryGetById(definition.Id, out UpgradeDefinition byId), Is.True);
                Assert.That(byId, Is.SameAs(definition));

                for (int level = 2; level <= definition.MaxLevel; level++)
                {
                    Assert.That(definition.GetCostForLevel(level), Is.GreaterThan(definition.GetCostForLevel(level - 1)));
                }
            }
        }

        [Test]
        public void PlayerUpgradeState_TryPurchaseUpgrade_PurchasesLevelsZeroToFiveEmitsEventsAndHandlesLimits()
        {
            var state = new PlayerUpgradeState(GameplayTuning.Default);
            var wallet = new EconomyWallet(initialBalance: 4000.0);
            var purchasedEvents = new List<UpgradePurchaseResult>();
            var changedEvents = new List<UpgradeStateSnapshot>();

            state.UpgradePurchased += result => purchasedEvents.Add(result);
            state.UpgradesChanged += snapshot => changedEvents.Add(snapshot);

            double[] expectedCosts = { 200.0, 340.0, 578.0, 983.0, 1671.0 };
            double expectedRemaining = 4000.0;

            for (int level = 1; level <= 5; level++)
            {
                Assert.That(state.TryGetNextLevelCost(UpgradeCategory.Acceleration, out double nextCost), Is.True);
                Assert.That(nextCost, Is.EqualTo(expectedCosts[level - 1]).Within(Tolerance));

                UpgradePurchaseResult result = state.TryPurchaseUpgrade(UpgradeCategory.Acceleration, wallet);
                expectedRemaining -= expectedCosts[level - 1];

                Assert.That(result.Succeeded, Is.True);
                Assert.That(result.Outcome, Is.EqualTo(UpgradePurchaseOutcome.Success));
                Assert.That(result.Category, Is.EqualTo(UpgradeCategory.Acceleration));
                Assert.That(result.PreviousLevel, Is.EqualTo(level - 1));
                Assert.That(result.NewLevel, Is.EqualTo(level));
                Assert.That(result.CostPaid, Is.EqualTo(expectedCosts[level - 1]).Within(Tolerance));
                Assert.That(result.RemainingBalance, Is.EqualTo(expectedRemaining).Within(Tolerance));
                Assert.That(state.GetLevel(UpgradeCategory.Acceleration), Is.EqualTo(level));
            }

            Assert.That(state.IsMaxLevel(UpgradeCategory.Acceleration), Is.True);
            Assert.That(state.TryGetNextLevelCost(UpgradeCategory.Acceleration, out double maxNextCost), Is.False);
            Assert.That(maxNextCost, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(purchasedEvents, Has.Count.EqualTo(5));
            Assert.That(changedEvents, Has.Count.EqualTo(5));
            Assert.That(changedEvents[4].AccelerationLevel, Is.EqualTo(5));

            UpgradePurchaseResult atMax = state.TryPurchaseUpgrade(UpgradeCategory.Acceleration, wallet);
            Assert.That(atMax.Succeeded, Is.False);
            Assert.That(atMax.Outcome, Is.EqualTo(UpgradePurchaseOutcome.AlreadyAtMaxLevel));
            Assert.That(atMax.CostPaid, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(wallet.Balance, Is.EqualTo(expectedRemaining).Within(Tolerance));

            var poorWallet = new EconomyWallet(initialBalance: 199.0);
            UpgradePurchaseResult insufficient = state.TryPurchaseUpgrade(UpgradeCategory.Doors, poorWallet);
            Assert.That(insufficient.Succeeded, Is.False);
            Assert.That(insufficient.Outcome, Is.EqualTo(UpgradePurchaseOutcome.InsufficientFunds));
            Assert.That(insufficient.PreviousLevel, Is.EqualTo(0));
            Assert.That(insufficient.NewLevel, Is.EqualTo(0));
            Assert.That(insufficient.CostPaid, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(poorWallet.Balance, Is.EqualTo(199.0).Within(Tolerance));
            Assert.That(state.GetLevel(UpgradeCategory.Doors), Is.EqualTo(0));
            Assert.That(purchasedEvents, Has.Count.EqualTo(5));
            Assert.That(changedEvents, Has.Count.EqualTo(5));
        }

        [Test]
        public void PlayerUpgradeState_RestoreLevels_ClampsOutOfRangeLevelsAndEmitsWhenChanged()
        {
            var state = new PlayerUpgradeState(GameplayTuning.Default);
            var changedEvents = new List<UpgradeStateSnapshot>();
            state.UpgradesChanged += snapshot => changedEvents.Add(snapshot);

            var saved = new Dictionary<UpgradeCategory, int>
            {
                { UpgradeCategory.Handling, 3 },
                { UpgradeCategory.Speed, 99 },
                { UpgradeCategory.Comfort, -4 },
                { UpgradeCategory.Horn, 2 }
            };

            state.RestoreLevels(saved);

            Assert.That(state.GetLevel(UpgradeCategory.Handling), Is.EqualTo(3));
            Assert.That(state.GetLevel(UpgradeCategory.Speed), Is.EqualTo(5));
            Assert.That(state.GetLevel(UpgradeCategory.Acceleration), Is.EqualTo(0));
            Assert.That(state.GetLevel(UpgradeCategory.Doors), Is.EqualTo(0));
            Assert.That(state.GetLevel(UpgradeCategory.Comfort), Is.EqualTo(0));
            Assert.That(state.GetLevel(UpgradeCategory.Horn), Is.EqualTo(2));
            Assert.That(changedEvents, Has.Count.EqualTo(1));

            state.RestoreLevels(new Dictionary<UpgradeCategory, int>
            {
                { UpgradeCategory.Handling, 3 },
                { UpgradeCategory.Speed, 5 },
                { UpgradeCategory.Horn, 2 }
            });
            Assert.That(changedEvents, Has.Count.EqualTo(1));
        }

        [Test]
        public void AppliedUpgradeModifiers_ComputeExpectedEffectsForAllSixCategories()
        {
            AppliedUpgradeModifiers level0 = AppliedUpgradeModifiers.Default;
            Assert.That(level0.MaxLoadHandlingPenalty, Is.EqualTo(0.25).Within(Tolerance));
            Assert.That(level0.GetSteeringResponsivenessMultiplier(1.0), Is.EqualTo(0.75).Within(Tolerance));
            Assert.That(level0.MaxLoadSpeedPenalty, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(level0.GetTopSpeedMultiplier(1.0), Is.EqualTo(0.80).Within(Tolerance));
            Assert.That(level0.AccelerationMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(level0.DoorFlowDurationMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(level0.StressIncreaseMultiplier, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(level0.HornCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));

            AppliedUpgradeModifiers level3 = AppliedUpgradeModifiers.FromLevels(
                handlingLevel: 3,
                speedLevel: 3,
                accelerationLevel: 3,
                doorsLevel: 3,
                comfortLevel: 3,
                hornLevel: 3,
                GameplayTuning.Default);

            Assert.That(level3.MaxLoadHandlingPenalty, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(level3.GetSteeringResponsivenessMultiplier(1.0), Is.EqualTo(0.90).Within(Tolerance));
            Assert.That(level3.MaxLoadSpeedPenalty, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(level3.GetTopSpeedMultiplier(0.0), Is.EqualTo(116.0 / 110.0).Within(Tolerance));
            Assert.That(level3.GetTopSpeedMultiplier(1.0), Is.EqualTo((116.0 / 110.0) * 0.92).Within(Tolerance));
            Assert.That(level3.AccelerationMultiplier, Is.EqualTo(1.24).Within(Tolerance));
            Assert.That(level3.DoorFlowDurationMultiplier, Is.EqualTo(0.70).Within(Tolerance));
            Assert.That(level3.StressIncreaseMultiplier, Is.EqualTo(0.70).Within(Tolerance));
            Assert.That(level3.HornCooldownSeconds, Is.EqualTo(21.0).Within(Tolerance));

            AppliedUpgradeModifiers level5 = AppliedUpgradeModifiers.FromLevels(
                handlingLevel: 5,
                speedLevel: 5,
                accelerationLevel: 5,
                doorsLevel: 5,
                comfortLevel: 5,
                hornLevel: 5,
                GameplayTuning.Default);

            Assert.That(level5.MaxLoadHandlingPenalty, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(level5.GetSteeringResponsivenessMultiplier(1.0), Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(level5.MaxLoadSpeedPenalty, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(level5.GetTopSpeedMultiplier(0.0), Is.EqualTo(120.0 / 110.0).Within(Tolerance));
            Assert.That(level5.GetTopSpeedMultiplier(1.0), Is.EqualTo(120.0 / 110.0).Within(Tolerance));
            Assert.That(level5.AccelerationMultiplier, Is.EqualTo(1.40).Within(Tolerance));
            Assert.That(level5.DoorFlowDurationMultiplier, Is.EqualTo(0.50).Within(Tolerance));
            Assert.That(level5.StressIncreaseMultiplier, Is.EqualTo(0.50).Within(Tolerance));
            Assert.That(level5.HornCooldownSeconds, Is.EqualTo(15.0).Within(Tolerance));

            var aggressiveDoorsTuning = new EconomyTuning(
                0.0, 25.0, 0.5, 1.5, 2.0, 5, 200.0, 1.7,
                0.25, 0.20, 0.20, 0.20, 0.08,
                doorDurationReductionPerLevel: 0.25,
                minDoorDurationMultiplier: 0.40);

            AppliedUpgradeModifiers flooredDoors = AppliedUpgradeModifiers.FromLevels(
                0, 0, 0, doorsLevel: 5, 0, 0,
                aggressiveDoorsTuning,
                StressTuning.Default,
                HornTuning.Default);

            Assert.That(flooredDoors.DoorFlowDurationMultiplier, Is.EqualTo(0.40).Within(Tolerance));
        }
    }
}
