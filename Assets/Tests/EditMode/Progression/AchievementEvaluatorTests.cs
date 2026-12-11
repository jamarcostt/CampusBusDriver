using System.Collections.Generic;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Progression
{
    public sealed class AchievementEvaluatorTests
    {
        [Test]
        public void EvaluateCumulativePassengers_UnlocksMilestonesInOrder()
        {
            var unlocked = new HashSet<string>();

            Assert.AreEqual(0, AchievementEvaluator.EvaluateCumulativePassengers(199, unlocked));
            Assert.AreEqual(1, AchievementEvaluator.EvaluateCumulativePassengers(200, unlocked));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.Passengers200Id));

            Assert.AreEqual(2, AchievementEvaluator.EvaluateCumulativePassengers(700, unlocked));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.Passengers500Id));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.Passengers700Id));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.Passengers1000Id));

            Assert.AreEqual(1, AchievementEvaluator.EvaluateCumulativePassengers(1000, unlocked));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.Passengers1000Id));
        }

        [Test]
        public void EvaluateCompletedShift_SeparatesShiftAndFullLineRequirements()
        {
            var unlocked = new HashSet<string>();
            var shiftOnlyNoRoute = new AchievementShiftContext(
                routeCompleted: false,
                collisions: 0,
                pedestrianRunOvers: 0,
                anyStressIncrease: false,
                goodStopsInShift: 100,
                shiftCompleted: true);

            AchievementEvaluator.EvaluateCompletedShift(50, 100, shiftOnlyNoRoute, unlocked);

            Assert.IsTrue(unlocked.Contains(AchievementCatalog.NoCrashFullLineId));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.NoRunOverFullLineId));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.GoodStops100Id));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.ZeroStressFullLineId));

            var withRoute = new AchievementShiftContext(
                routeCompleted: true,
                collisions: 0,
                pedestrianRunOvers: 0,
                anyStressIncrease: false);
            AchievementEvaluator.EvaluateCompletedShift(50, 100, withRoute, unlocked);
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.ZeroStressFullLineId));
        }

        [Test]
        public void EvaluateCompletedShift_UnlocksCleanLineAchievementsIndependently()
        {
            var unlocked = new HashSet<string>();
            var noRunOverButCrashAndStress = new AchievementShiftContext(
                routeCompleted: true,
                collisions: 1,
                pedestrianRunOvers: 0,
                anyStressIncrease: true);

            AchievementEvaluator.EvaluateCompletedShift(50, 0, noRunOverButCrashAndStress, unlocked);
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.NoCrashFullLineId));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.NoRunOverFullLineId));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.ZeroStressFullLineId));

            var cleanShift = new AchievementShiftContext(
                routeCompleted: true,
                collisions: 0,
                pedestrianRunOvers: 0,
                anyStressIncrease: false);

            AchievementEvaluator.EvaluateCompletedShift(80, 0, cleanShift, unlocked);
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.NoCrashFullLineId));
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.ZeroStressFullLineId));
        }

        [Test]
        public void CareerState_PersistsUnlockedAchievementsAcrossSaveAndLoad()
        {
            var career = new CareerState("driver_ach", "Conductor", GameplayTuning.Default);
            var repEval = new ReputationEvaluation(50.0, 52.0, 2.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
            var earnings = new ShiftEarningsResult(false, 3.0, 52.0, 1.0, 100.0, 100.0, 0, 0.0, 100.0);

            career.RecordCompletedShift(
                repEval,
                earnings,
                DailyEventDefinition.None,
                passengersTransported: 210,
                passengerObjective: 100,
                incidentsCount: 0,
                achievementContext: new AchievementShiftContext(true, 0, 0, false, goodStopsInShift: 105, shiftCompleted: true));

            SaveGameData saved = SaveGameMapper.ToSaveData(career);
            CareerState reloaded = SaveGameMapper.FromSaveData(saved, GameplayTuning.Default);

            Assert.AreEqual(105, reloaded.TotalGoodStops);
            Assert.IsTrue(reloaded.IsAchievementUnlocked(AchievementCatalog.Passengers200Id));
            Assert.IsTrue(reloaded.IsAchievementUnlocked(AchievementCatalog.NoCrashFullLineId));
            Assert.IsTrue(reloaded.IsAchievementUnlocked(AchievementCatalog.NoRunOverFullLineId));
            Assert.IsTrue(reloaded.IsAchievementUnlocked(AchievementCatalog.GoodStops100Id));
            Assert.IsTrue(reloaded.IsAchievementUnlocked(AchievementCatalog.ZeroStressFullLineId));
            Assert.IsFalse(reloaded.IsAchievementUnlocked(AchievementCatalog.Passengers500Id));
        }
    }
}
