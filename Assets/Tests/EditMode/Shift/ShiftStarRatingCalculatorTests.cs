using System;
using System.Collections.Generic;
using NUnit.Framework;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    public class ShiftStarRatingCalculatorTests
    {
        [Test]
        public void CalculateStars_ReturnsZero_WhenRouteNotCompleted()
        {
            Assert.AreEqual(0, ShiftStarRatingCalculator.CalculateStars(false, 90.0, 180.0));
            Assert.AreEqual(0, ShiftStarRatingCalculator.CalculateStars(false, 0.0, 180.0));
        }

        [Test]
        public void CalculateStars_ReturnsExpectedStars_ForRemainingTimeThresholds()
        {
            const double totalMinutes = 180.0;

            Assert.AreEqual(1, ShiftStarRatingCalculator.CalculateStars(true, 0.0, totalMinutes));
            Assert.AreEqual(1, ShiftStarRatingCalculator.CalculateStars(true, 26.9, totalMinutes));
            Assert.AreEqual(2, ShiftStarRatingCalculator.CalculateStars(true, 27.0, totalMinutes));
            Assert.AreEqual(2, ShiftStarRatingCalculator.CalculateStars(true, 44.9, totalMinutes));
            Assert.AreEqual(3, ShiftStarRatingCalculator.CalculateStars(true, 45.0, totalMinutes));
            Assert.AreEqual(3, ShiftStarRatingCalculator.CalculateStars(true, 120.0, totalMinutes));
        }

        [Test]
        public void DeadlineElapsedFractions_MatchThresholds()
        {
            Assert.AreEqual(0.75, ShiftStarRatingCalculator.ThreeStarDeadlineElapsedFraction, 1e-6);
            Assert.AreEqual(0.85, ShiftStarRatingCalculator.TwoStarDeadlineElapsedFraction, 1e-6);
        }

        [Test]
        public void AchievementEvaluator_UnlocksStarAchievements()
        {
            var unlocked = new HashSet<string>();
            var ctx = new AchievementShiftContext(shiftCompleted: true, routeCompleted: true, collisions: 1, pedestrianRunOvers: 0, anyStressIncrease: true, goodStopsInShift: 5);

            AchievementEvaluator.EvaluateCompletedShift(10, 5, 19, 3, ctx, unlocked);
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.ThreeStarsShiftId));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.TotalStars20Id));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.TotalStars60Id));

            AchievementEvaluator.EvaluateCumulativeMilestones(10, 5, 20, unlocked);
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.TotalStars20Id));
            Assert.IsFalse(unlocked.Contains(AchievementCatalog.TotalStars60Id));

            AchievementEvaluator.EvaluateCumulativeMilestones(10, 5, 60, unlocked);
            Assert.IsTrue(unlocked.Contains(AchievementCatalog.TotalStars60Id));
        }

        [Test]
        public void CareerState_TracksBestStarsPerShiftAndTotalStars()
        {
            var career = new CareerState("p_stars", "Tester");

            career.RecordCompletedShift(
                default(ReputationEvaluation), default(ShiftEarningsResult), DailyEventDefinition.None,
                20, 20, 0, starsEarned: 2);
            Assert.AreEqual(2, career.GetStarsForShift(1));
            Assert.AreEqual(2, career.TotalStars);

            career.RecordCompletedShift(
                default(ReputationEvaluation), default(ShiftEarningsResult), DailyEventDefinition.None,
                18, 20, 0, starsEarned: 1);
            Assert.AreEqual(1, career.GetStarsForShift(2));
            Assert.AreEqual(3, career.TotalStars);

            // Persistence round-trip keeps TotalStars and best stars per shift on replay
            var saveData = SaveGameMapper.ToSaveData(career);
            int baseLen = saveData.History.Length;
            Array.Resize(ref saveData.History, baseLen + 2);
            saveData.History[baseLen] = new SaveShiftHistoryEntry
            {
                ShiftNumber = 1,
                WeekIndex = 1,
                DayOfWeekIndex = 1,
                DailyEventId = DailyEventDefinition.None.Id,
                PassengersTransported = 20,
                PassengerObjective = 20,
                StarsEarned = 1
            };
            saveData.History[baseLen + 1] = new SaveShiftHistoryEntry
            {
                ShiftNumber = 2,
                WeekIndex = 1,
                DayOfWeekIndex = 2,
                DailyEventId = DailyEventDefinition.None.Id,
                PassengersTransported = 20,
                PassengerObjective = 20,
                StarsEarned = 3
            };

            var summary = SaveGameMapper.ToSummary(saveData);
            Assert.AreEqual(5, summary.TotalStars);

            var restored = SaveGameMapper.FromSaveData(saveData);
            Assert.AreEqual(2, restored.GetStarsForShift(1));
            Assert.AreEqual(3, restored.GetStarsForShift(2));
            Assert.AreEqual(5, restored.TotalStars);
        }
    }
}
