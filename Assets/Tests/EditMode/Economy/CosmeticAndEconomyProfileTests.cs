using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Economy
{
    /// <summary>
    /// Verifica el catálogo/equipamiento cosmético y la integración completa del perfil económico (ECO-01..ECO-12).
    /// </summary>
    [TestFixture]
    public sealed class CosmeticAndEconomyProfileTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void CosmeticCatalog_CreateDefault_ContainsPaintsAndAccessoriesWithDefaultUnlockedItems()
        {
            CosmeticCatalog catalog = CosmeticCatalog.CreateDefault();

            IReadOnlyList<CosmeticItemDefinition> paints = catalog.GetByCategory(CosmeticCategory.BusPaint);
            IReadOnlyList<CosmeticItemDefinition> accessories = catalog.GetByCategory(CosmeticCategory.BusAccessory);

            Assert.That(paints, Is.Not.Empty);
            Assert.That(accessories, Is.Not.Empty);

            CosmeticItemDefinition defaultPaint = catalog.GetDefaultEquipped(CosmeticCategory.BusPaint);
            CosmeticItemDefinition defaultAccessory = catalog.GetDefaultEquipped(CosmeticCategory.BusAccessory);

            Assert.That(defaultPaint, Is.Not.Null);
            Assert.That(defaultPaint.UnlockedByDefault, Is.True);
            Assert.That(defaultPaint.Price, Is.EqualTo(0.0).Within(Tolerance));

            Assert.That(defaultAccessory, Is.Not.Null);
            Assert.That(defaultAccessory.UnlockedByDefault, Is.True);
            Assert.That(defaultAccessory.Price, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void PlayerCosmeticLoadout_PurchaseEquipAndErrors_BehaveCorrectly()
        {
            var loadout = new PlayerCosmeticLoadout();
            var wallet = new EconomyWallet(initialBalance: 400.0);
            var purchasedEvents = new List<CosmeticPurchaseResult>();
            var changedEvents = new List<CosmeticLoadoutSnapshot>();

            loadout.CosmeticPurchased += result => purchasedEvents.Add(result);
            loadout.LoadoutChanged += snapshot => changedEvents.Add(snapshot);

            Assert.That(loadout.IsOwned("PAINT_CAMPUS_GREEN"), Is.True);
            Assert.That(loadout.IsOwned("ACC_NONE"), Is.True);
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo("ACC_NONE"));

            Assert.That(loadout.TryEquipCosmetic("PAINT_CANOVAS_BLUE"), Is.False);
            Assert.That(loadout.TryEquipCosmetic("UNKNOWN_ITEM"), Is.False);
            Assert.That(changedEvents, Is.Empty);

            CosmeticPurchaseResult purchaseNoEquip = loadout.TryPurchaseCosmetic("PAINT_CANOVAS_BLUE", wallet, equipOnPurchase: false);
            Assert.That(purchaseNoEquip.Succeeded, Is.True);
            Assert.That(purchaseNoEquip.Outcome, Is.EqualTo(CosmeticPurchaseOutcome.Success));
            Assert.That(purchaseNoEquip.CostPaid, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(purchaseNoEquip.RemainingBalance, Is.EqualTo(250.0).Within(Tolerance));
            Assert.That(loadout.IsOwned("PAINT_CANOVAS_BLUE"), Is.True);
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));

            Assert.That(loadout.TryEquipCosmetic("PAINT_CANOVAS_BLUE"), Is.True);
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CANOVAS_BLUE"));

            CosmeticPurchaseResult purchaseAndEquip = loadout.TryPurchaseCosmetic("ACC_LED_SIGN", wallet, equipOnPurchase: true);
            Assert.That(purchaseAndEquip.Succeeded, Is.True);
            Assert.That(purchaseAndEquip.RemainingBalance, Is.EqualTo(70.0).Within(Tolerance));
            Assert.That(loadout.IsOwned("ACC_LED_SIGN"), Is.True);
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo("ACC_LED_SIGN"));

            CosmeticPurchaseResult alreadyOwned = loadout.TryPurchaseCosmetic("PAINT_CANOVAS_BLUE", wallet);
            Assert.That(alreadyOwned.Succeeded, Is.False);
            Assert.That(alreadyOwned.Outcome, Is.EqualTo(CosmeticPurchaseOutcome.AlreadyOwned));
            Assert.That(wallet.Balance, Is.EqualTo(70.0).Within(Tolerance));

            CosmeticPurchaseResult insufficientFunds = loadout.TryPurchaseCosmetic("PAINT_SPECIAL_GOLD", wallet);
            Assert.That(insufficientFunds.Succeeded, Is.False);
            Assert.That(insufficientFunds.Outcome, Is.EqualTo(CosmeticPurchaseOutcome.InsufficientFunds));
            Assert.That(wallet.Balance, Is.EqualTo(70.0).Within(Tolerance));

            CosmeticPurchaseResult itemNotFound = loadout.TryPurchaseCosmetic("DOES_NOT_EXIST", wallet);
            Assert.That(itemNotFound.Succeeded, Is.False);
            Assert.That(itemNotFound.Outcome, Is.EqualTo(CosmeticPurchaseOutcome.ItemNotFound));

            Assert.That(purchasedEvents, Has.Count.EqualTo(2));
            Assert.That(changedEvents, Has.Count.EqualTo(3));
        }

        [Test]
        public void PlayerCosmeticLoadout_RestoreState_RestoresValidOwnedAndEquippedAndFallsBackToDefaults()
        {
            var loadout = new PlayerCosmeticLoadout();
            var changedEvents = new List<CosmeticLoadoutSnapshot>();
            loadout.LoadoutChanged += snapshot => changedEvents.Add(snapshot);

            loadout.RestoreState(
                ownedItemIds: new[] { "PAINT_HERITAGE_CRIMSON", "INVALID_ID" },
                equippedByCategory: new Dictionary<CosmeticCategory, string>
                {
                    { CosmeticCategory.BusPaint, "PAINT_HERITAGE_CRIMSON" },
                    { CosmeticCategory.BusAccessory, "ACC_LED_SIGN" }
                });

            Assert.That(loadout.IsOwned("PAINT_CAMPUS_GREEN"), Is.True);
            Assert.That(loadout.IsOwned("ACC_NONE"), Is.True);
            Assert.That(loadout.IsOwned("PAINT_HERITAGE_CRIMSON"), Is.True);
            Assert.That(loadout.IsOwned("ACC_LED_SIGN"), Is.False);
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_HERITAGE_CRIMSON"));
            Assert.That(loadout.GetEquippedId(CosmeticCategory.BusAccessory), Is.EqualTo("ACC_NONE"));
            Assert.That(changedEvents, Has.Count.EqualTo(1));
        }

        [Test]
        public void EconomyProfile_IntegratedShiftToGarageCycle_UpdatesWalletUpgradesCosmeticsAndProfileChanged()
        {
            var profile = new EconomyProfile();
            var profileSnapshots = new List<EconomyProfileSnapshot>();
            profile.ProfileChanged += snapshot => profileSnapshots.Add(snapshot);

            ShiftEarningsResult abandoned = profile.ApplyShiftEarnings(new ShiftEarningsInputs(
                shiftHours: 3.0,
                finalReputation: 100.0,
                passengersTransported: 30,
                passengerObjective: 20,
                isAbandoned: true));

            Assert.That(abandoned.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(profile.Wallet.Balance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(profileSnapshots, Is.Empty);

            ShiftSchedule schedule = ShiftSchedule.FromTuning(profile.Tuning.Shift);
            var summary = new ShiftPassengerSummary(
                totalGenerated: 190,
                objective: 20,
                transported: 165,
                notTransported: 25,
                stillOnBoard: 0,
                stillWaiting: 0,
                objectiveMet: true);

            ShiftEarningsResult earned = profile.ApplyShiftEarnings(
                ShiftEarningsInputs.FromScheduleAndSummary(schedule, finalReputation: 100.0, summary));

            double expectedShiftEarnings = (3.0 * 25.0 * 1.5) + (145 * 2.0);
            Assert.That(earned.TotalEarnings, Is.EqualTo(expectedShiftEarnings).Within(Tolerance));
            Assert.That(profile.Wallet.Balance, Is.EqualTo(expectedShiftEarnings).Within(Tolerance));
            Assert.That(profileSnapshots, Has.Count.EqualTo(1));

            UpgradePurchaseResult upgradeResult = profile.PurchaseUpgrade(UpgradeCategory.Comfort);
            Assert.That(upgradeResult.Succeeded, Is.True);
            Assert.That(upgradeResult.NewLevel, Is.EqualTo(1));
            Assert.That(profile.Wallet.Balance, Is.EqualTo(expectedShiftEarnings - 200.0).Within(Tolerance));
            Assert.That(profile.GetAppliedModifiers().ComfortLevel, Is.EqualTo(1));
            Assert.That(profile.GetAppliedModifiers().StressIncreaseMultiplier, Is.EqualTo(0.90).Within(Tolerance));
            Assert.That(profileSnapshots, Has.Count.EqualTo(2));

            CosmeticPurchaseResult cosmeticResult = profile.PurchaseCosmetic("PAINT_CANOVAS_BLUE", equipOnPurchase: false);
            Assert.That(cosmeticResult.Succeeded, Is.True);
            Assert.That(profile.Wallet.Balance, Is.EqualTo(expectedShiftEarnings - 350.0).Within(Tolerance));
            Assert.That(profile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(profileSnapshots, Has.Count.EqualTo(3));

            bool equipped = profile.EquipCosmetic("PAINT_CANOVAS_BLUE");
            Assert.That(equipped, Is.True);
            Assert.That(profile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CANOVAS_BLUE"));
            Assert.That(profileSnapshots, Has.Count.EqualTo(4));

            EconomyProfileSnapshot latest = profileSnapshots[3];
            Assert.That(latest.Wallet.Balance, Is.EqualTo(expectedShiftEarnings - 350.0).Within(Tolerance));
            Assert.That(latest.Upgrades.ComfortLevel, Is.EqualTo(1));
            Assert.That(latest.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CANOVAS_BLUE"));
        }
    }
}
