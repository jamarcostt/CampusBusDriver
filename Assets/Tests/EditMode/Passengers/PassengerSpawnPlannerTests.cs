using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Passengers
{
    /// <summary>
    /// Verifica el generador determinista de pasajeros (JUG-11/JUG-12).
    /// </summary>
    [TestFixture]
    public sealed class PassengerSpawnPlannerTests
    {
        private static PassengerTuning FixedTuning(int perStop, double ratio = 0.75, int capacity = 40) =>
            new PassengerTuning(ratio, capacity, 0.5, 0.5, perStop, perStop);

        [Test]
        public void CalculateObjective_RoundsUp()
        {
            Assert.That(PassengerSpawnPlanner.CalculateObjective(0, 0.75), Is.EqualTo(0));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(1, 0.75), Is.EqualTo(1));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(2, 0.75), Is.EqualTo(2));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(3, 0.75), Is.EqualTo(3));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(4, 0.75), Is.EqualTo(3));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(10, 0.75), Is.EqualTo(8));
            Assert.That(PassengerSpawnPlanner.CalculateObjective(100, 0.75), Is.EqualTo(75));
        }

        [Test]
        public void CalculateObjective_InvalidRatio_Throws()
        {
            Assert.Throws<ArgumentException>(() => PassengerSpawnPlanner.CalculateObjective(10, 0.0));
            Assert.Throws<ArgumentException>(() => PassengerSpawnPlanner.CalculateObjective(10, 1.5));
            Assert.Throws<ArgumentException>(() => PassengerSpawnPlanner.CalculateObjective(10, double.NaN));
        }

        [Test]
        public void SameSeed_ProducesIdenticalPlan()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            PassengerSpawnPlan first = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 12345);
            PassengerSpawnPlan second = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 12345);

            Assert.That(second.Seed, Is.EqualTo(first.Seed));
            Assert.That(second.Objective, Is.EqualTo(first.Objective));
            Assert.That(second.TotalGenerated, Is.EqualTo(first.TotalGenerated));

            for (int i = 0; i < route.StopCount; i++)
            {
                Assert.That(second.WaitingAtStop[i], Is.EqualTo(first.WaitingAtStop[i]));
                Assert.That(second.DestinedForStop[i], Is.EqualTo(first.DestinedForStop[i]));
            }

            for (int i = 0; i < first.Passengers.Count; i++)
            {
                Assert.That(second.Passengers[i], Is.EqualTo(first.Passengers[i]));
            }
        }

        [Test]
        public void DifferentSeeds_UsuallyProduceDifferentPlans()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = FixedTuning(5);

            PassengerSpawnPlan first = PassengerSpawnPlanner.Create(route, tuning, seed: 1);
            PassengerSpawnPlan second = PassengerSpawnPlanner.Create(route, tuning, seed: 2);

            bool different = first.TotalGenerated != second.TotalGenerated;
            for (int i = 0; i < first.Passengers.Count && !different; i++)
            {
                different = first.Passengers[i] != second.Passengers[i];
            }

            Assert.That(different, Is.True);
        }

        [Test]
        public void AllPassengers_HaveValidDestination()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 7);

            for (int i = 0; i < plan.Passengers.Count; i++)
            {
                PassengerDestination passenger = plan.Passengers[i];
                Assert.That(passenger.OriginStopIndex, Is.InRange(0, route.StopCount - 1));
                Assert.That(passenger.DestinationStopIndex, Is.InRange(0, route.StopCount - 1));
                Assert.That(passenger.OriginStopIndex, Is.Not.EqualTo(passenger.DestinationStopIndex));
            }
        }

        [Test]
        public void WaitingAtStop_MatchesPlan()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 42);

            for (int stop = 0; stop < route.StopCount; stop++)
            {
                int expected = 0;
                for (int i = 0; i < plan.Passengers.Count; i++)
                {
                    if (plan.Passengers[i].OriginStopIndex == stop)
                    {
                        expected++;
                    }
                }

                Assert.That(plan.WaitingAtStop[stop], Is.EqualTo(expected));
                Assert.That(plan.WaitingCountAt(stop), Is.EqualTo(expected));
            }
        }

        [Test]
        public void DestinedForStop_MatchesPlan()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 42);

            for (int stop = 0; stop < route.StopCount; stop++)
            {
                int expected = 0;
                for (int i = 0; i < plan.Passengers.Count; i++)
                {
                    if (plan.Passengers[i].DestinationStopIndex == stop)
                    {
                        expected++;
                    }
                }

                Assert.That(plan.DestinedForStop[stop], Is.EqualTo(expected));
                Assert.That(plan.DestinedCountFor(stop), Is.EqualTo(expected));
            }
        }

        [Test]
        public void WaitingPlusDestined_AreConsistent()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 42);

            int waiting = 0;
            int destined = 0;
            for (int stop = 0; stop < route.StopCount; stop++)
            {
                waiting += plan.WaitingAtStop[stop];
                destined += plan.DestinedForStop[stop];
            }

            Assert.That(waiting, Is.EqualTo(plan.TotalGenerated));
            Assert.That(destined, Is.EqualTo(plan.TotalGenerated));
        }

        [Test]
        public void Objective_IsCeilingOfRatio()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, FixedTuning(5), seed: 3);

            Assert.That(plan.TotalGenerated, Is.EqualTo(110));
            Assert.That(plan.Objective, Is.EqualTo(83));
        }

        [Test]
        public void NoPassengers_ObjectiveZero()
        {
            var plan = new PassengerSpawnPlan(
                seed: 1,
                objective: 0,
                passengers: Array.Empty<PassengerDestination>(),
                stopCount: 6);

            Assert.That(plan.TotalGenerated, Is.EqualTo(0));
            Assert.That(plan.Objective, Is.EqualTo(0));
        }

        [Test]
        public void Plan_ImmutableCopies()
        {
            var input = new List<PassengerDestination>
            {
                new PassengerDestination(0, 1),
                new PassengerDestination(1, 0)
            };

            var plan = new PassengerSpawnPlan(seed: 1, objective: 1, passengers: input, stopCount: 2);

            input.Clear();
            input.Add(new PassengerDestination(0, 1));

            Assert.That(plan.TotalGenerated, Is.EqualTo(2));
            Assert.That(plan.WaitingAtStop[0], Is.EqualTo(1));
            Assert.That(plan.WaitingAtStop[1], Is.EqualTo(1));
            Assert.That(plan.DestinedForStop[0], Is.EqualTo(1));
            Assert.That(plan.DestinedForStop[1], Is.EqualTo(1));
        }

        [Test]
        public void NullRoute_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => PassengerSpawnPlanner.Create(null, PassengerTuning.Default, seed: 1));
        }

        [Test]
        public void LineaCampus22Stops_OutboundStaysInOutbound_ReturnStaysInReturnUntilLC01Closure()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerSpawnPlan plan = PassengerSpawnPlanner.Create(route, PassengerTuning.Default, seed: 123);

            Assert.That(route.StopCount, Is.EqualTo(22));
            Assert.That(plan.TotalGenerated, Is.GreaterThan(0));

            for (int i = 0; i < plan.Passengers.Count; i++)
            {
                PassengerDestination p = plan.Passengers[i];
                if (p.OriginStopIndex <= 11)
                {
                    Assert.That(p.DestinationStopIndex, Is.InRange(p.OriginStopIndex + 1, 12),
                        $"Pasajero de ida origen {p.OriginStopIndex} tiene destino inválido {p.DestinationStopIndex}");
                }
                else if (p.OriginStopIndex <= 20)
                {
                    bool validReturn = (p.DestinationStopIndex >= p.OriginStopIndex + 1 && p.DestinationStopIndex <= 21)
                        || p.DestinationStopIndex == 0;
                    Assert.That(validReturn, Is.True,
                        $"Pasajero de vuelta origen {p.OriginStopIndex} tiene destino inválido {p.DestinationStopIndex}");
                }
                else
                {
                    Assert.That(p.OriginStopIndex, Is.EqualTo(21));
                    Assert.That(p.DestinationStopIndex, Is.EqualTo(0));
                }
            }
        }
    }
}
