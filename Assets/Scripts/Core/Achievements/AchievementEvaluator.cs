using System.Collections.Generic;

namespace CampusBusDriver.Core.Achievements
{
    /// <summary>
    /// Evaluador puro de logros acumulados y por jornada completada.
    /// </summary>
    public static class AchievementEvaluator
    {
        public static int EvaluateCumulativeMilestones(
            int totalPassengersTransported,
            int totalGoodStops,
            int totalStars,
            ISet<string> unlockedAchievementIds)
        {
            if (unlockedAchievementIds == null)
            {
                return 0;
            }

            int newlyUnlocked = 0;
            IReadOnlyList<AchievementDefinition> all = AchievementCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                AchievementDefinition def = all[i];
                if (def.RequiredPassengers > 0 &&
                    totalPassengersTransported >= def.RequiredPassengers &&
                    unlockedAchievementIds.Add(def.Id))
                {
                    newlyUnlocked++;
                }

                if (def.RequiredGoodStops > 0 &&
                    totalGoodStops >= def.RequiredGoodStops &&
                    unlockedAchievementIds.Add(def.Id))
                {
                    newlyUnlocked++;
                }

                if (def.RequiredTotalStars > 0 &&
                    totalStars >= def.RequiredTotalStars &&
                    unlockedAchievementIds.Add(def.Id))
                {
                    newlyUnlocked++;
                }
            }

            return newlyUnlocked;
        }

        public static int EvaluateCumulativeMilestones(
            int totalPassengersTransported,
            int totalGoodStops,
            ISet<string> unlockedAchievementIds) =>
            EvaluateCumulativeMilestones(totalPassengersTransported, totalGoodStops, 0, unlockedAchievementIds);

        public static int EvaluateCumulativePassengers(
            int totalPassengersTransported,
            ISet<string> unlockedAchievementIds) =>
            EvaluateCumulativeMilestones(totalPassengersTransported, 0, 0, unlockedAchievementIds);

        public static int EvaluateCompletedShift(
            int totalPassengersTransported,
            int totalGoodStops,
            int totalStars,
            int shiftStarsEarned,
            AchievementShiftContext shiftContext,
            ISet<string> unlockedAchievementIds)
        {
            if (unlockedAchievementIds == null)
            {
                return 0;
            }

            int newlyUnlocked = EvaluateCumulativeMilestones(
                totalPassengersTransported,
                totalGoodStops,
                totalStars,
                unlockedAchievementIds);

            if (shiftStarsEarned >= 3 &&
                unlockedAchievementIds.Add(AchievementCatalog.ThreeStarsShiftId))
            {
                newlyUnlocked++;
            }

            if (shiftContext.ShiftCompleted)
            {
                if (shiftContext.Collisions == 0 &&
                    unlockedAchievementIds.Add(AchievementCatalog.NoCrashFullLineId))
                {
                    newlyUnlocked++;
                }

                if (shiftContext.PedestrianRunOvers == 0 &&
                    unlockedAchievementIds.Add(AchievementCatalog.NoRunOverFullLineId))
                {
                    newlyUnlocked++;
                }
            }

            if (shiftContext.RouteCompleted &&
                !shiftContext.AnyStressIncrease &&
                unlockedAchievementIds.Add(AchievementCatalog.ZeroStressFullLineId))
            {
                newlyUnlocked++;
            }

            return newlyUnlocked;
        }

        public static int EvaluateCompletedShift(
            int totalPassengersTransported,
            int totalGoodStops,
            AchievementShiftContext shiftContext,
            ISet<string> unlockedAchievementIds) =>
            EvaluateCompletedShift(totalPassengersTransported, totalGoodStops, 0, 0, shiftContext, unlockedAchievementIds);

        public static int EvaluateCompletedShift(
            int totalPassengersTransported,
            AchievementShiftContext shiftContext,
            ISet<string> unlockedAchievementIds) =>
            EvaluateCompletedShift(totalPassengersTransported, 0, shiftContext, unlockedAchievementIds);
    }
}
