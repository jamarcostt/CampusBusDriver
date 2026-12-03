using System;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Passengers
{
    /// <summary>
    /// Verifica el escalado de demanda de pasajeros por multiplicador de evento diario (JUG-10).
    /// </summary>
    [TestFixture]
    public sealed class PassengerSpawnPlannerDemandTests
    {
        private static PassengerTuning FixedTuning(int perStop, double ratio = 0.75, int capacity = 40) =>
            new PassengerTuning(ratio, capacity, 0.5, 0.5, perStop, perStop);

        [Test]
        public void MultiplierOne_MatchesThreeArgumentOverload()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = PassengerTuning.Default;

            PassengerSpawnPlan baseline = PassengerSpawnPlanner.Create(route, tuning, seed: 2026);
            PassengerSpawnPlan neutral = PassengerSpawnPlanner.Create(route, tuning, seed: 2026, demandMultiplier: 1.0);

            Assert.That(neutral.Seed, Is.EqualTo(baseline.Seed));
            Assert.That(neutral.TotalGenerated, Is.EqualTo(baseline.TotalGenerated));
            Assert.That(neutral.Objective, Is.EqualTo(baseline.Objective));

            for (int i = 0; i < route.StopCount; i++)
            {
                Assert.That(neutral.WaitingAtStop[i], Is.EqualTo(baseline.WaitingAtStop[i]));
                Assert.That(neutral.DestinedForStop[i], Is.EqualTo(baseline.DestinedForStop[i]));
            }

            for (int i = 0; i < baseline.Passengers.Count; i++)
            {
                Assert.That(neutral.Passengers[i], Is.EqualTo(baseline.Passengers[i]));
            }
        }

        [Test]
        public void MultiplierOneAndHalf_ScalesStopsAndRecalculatesObjective()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = FixedTuning(perStop: 2, ratio: 0.75);

            PassengerSpawnPlan scaled = PassengerSpawnPlanner.Create(route, tuning, seed: 99, demandMultiplier: 1.5);

            Assert.That(scaled.TotalGenerated, Is.EqualTo(66));
            Assert.That(scaled.Objective, Is.EqualTo(50));

            for (int i = 0; i < route.StopCount; i++)
            {
                Assert.That(scaled.WaitingAtStop[i], Is.EqualTo(3));
            }
        }

        [Test]
        public void MultiplierZeroPointSeven_ScalesDownStopsAndRecalculatesObjective()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = FixedTuning(perStop: 2, ratio: 0.75);

            PassengerSpawnPlan scaled = PassengerSpawnPlanner.Create(route, tuning, seed: 99, demandMultiplier: 0.7);

            Assert.That(scaled.TotalGenerated, Is.EqualTo(22));
            Assert.That(scaled.Objective, Is.EqualTo(17));

            for (int i = 0; i < route.StopCount; i++)
            {
                Assert.That(scaled.WaitingAtStop[i], Is.EqualTo(1));
            }
        }

        [Test]
        public void ScaledPlan_WithDefaultTuning_RecalculatesObjectiveAndPreservesValidDestinations()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = PassengerTuning.Default;

            PassengerSpawnPlan highDemand = PassengerSpawnPlanner.Create(route, tuning, seed: 77, demandMultiplier: 1.5);
            PassengerSpawnPlan lowDemand = PassengerSpawnPlanner.Create(route, tuning, seed: 77, demandMultiplier: 0.7);

            Assert.That(
                highDemand.Objective,
                Is.EqualTo(PassengerSpawnPlanner.CalculateObjective(highDemand.TotalGenerated, tuning.ObjectiveRatio)));
            Assert.That(
                lowDemand.Objective,
                Is.EqualTo(PassengerSpawnPlanner.CalculateObjective(lowDemand.TotalGenerated, tuning.ObjectiveRatio)));

            for (int i = 0; i < highDemand.Passengers.Count; i++)
            {
                PassengerDestination passenger = highDemand.Passengers[i];
                Assert.That(passenger.OriginStopIndex, Is.InRange(0, route.StopCount - 1));
                Assert.That(passenger.DestinationStopIndex, Is.InRange(0, route.StopCount - 1));
                Assert.That(passenger.DestinationStopIndex, Is.Not.EqualTo(passenger.OriginStopIndex));
            }
        }

        [Test]
        public void InvalidDemandMultiplier_ThrowsArgumentOutOfRangeException()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = PassengerTuning.Default;

            Assert.Throws<ArgumentOutOfRangeException>(() => PassengerSpawnPlanner.Create(route, tuning, 1, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => PassengerSpawnPlanner.Create(route, tuning, 1, -0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => PassengerSpawnPlanner.Create(route, tuning, 1, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => PassengerSpawnPlanner.Create(route, tuning, 1, double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => PassengerSpawnPlanner.Create(route, tuning, 1, double.NegativeInfinity));
        }

        [Test]
        public void NullRoute_WithMultiplier_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => PassengerSpawnPlanner.Create(null, PassengerTuning.Default, seed: 1, demandMultiplier: 1.5));
        }
    }
}
