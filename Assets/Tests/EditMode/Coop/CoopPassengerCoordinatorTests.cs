using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el coordinador de pasajeros compartidos de la jornada cooperativa.
    /// </summary>
    [TestFixture]
    public sealed class CoopPassengerCoordinatorTests
    {
        private static RouteDefinition CreateShortRoute(int stopCount)
        {
            var stops = new StopDefinition[stopCount];
            for (int i = 0; i < stopCount; i++)
            {
                stops[i] = new StopDefinition($"S-{i + 1:D2}", $"Parada {i + 1}", i);
            }

            return new RouteDefinition("T", "Ruta de prueba", stops);
        }

        private static PassengerTuning FixedTuning(int perStop, int capacity, double ratio = 0.65) =>
            new PassengerTuning(ratio, capacity, 0.5, 0.5, perStop, perStop);

        private static int FindStopWithWaiting(
            CoopPassengerCoordinator coordinator,
            int stopCount,
            int minWaiting,
            int excludedStop = -1)
        {
            for (int i = 0; i < stopCount; i++)
            {
                if (i == excludedStop)
                {
                    continue;
                }

                if (coordinator.WaitingCountAt(i) >= minWaiting)
                {
                    return i;
                }
            }

            Assert.Fail($"No se encontro una parada con al menos {minWaiting} pasajeros en espera.");
            return -1;
        }

        private static int FindOnBoardDestination(
            CoopPassengerCoordinator coordinator,
            CoopPlayerSlot slot,
            int stopCount)
        {
            for (int destination = 0; destination < stopCount; destination++)
            {
                if (coordinator.OnBoardForStop(slot, destination) > 0)
                {
                    return destination;
                }
            }

            Assert.Fail("No se encontro ningun destino a bordo para el jugador.");
            return -1;
        }

        private static int EmptyStopWithSlot(
            CoopPassengerCoordinator coordinator,
            CoopPlayerSlot slot,
            int stopIndex)
        {
            int boarded = 0;
            while (coordinator.WaitingCountAt(stopIndex) > 0)
            {
                if (!coordinator.BoardOne(slot, stopIndex))
                {
                    break;
                }

                boarded++;
                if (boarded > 10000)
                {
                    Assert.Fail("El vaciado de la parada no converge.");
                }
            }

            return boarded;
        }

        private static int EmptyStopSharing(CoopPassengerCoordinator coordinator, int stopIndex)
        {
            int boarded = 0;
            bool usePlayer1 = true;
            while (coordinator.WaitingCountAt(stopIndex) > 0)
            {
                CoopPlayerSlot slot = usePlayer1 ? CoopPlayerSlot.Player1 : CoopPlayerSlot.Player2;
                if (!coordinator.BoardOne(slot, stopIndex))
                {
                    break;
                }

                boarded++;
                usePlayer1 = !usePlayer1;
                if (boarded > 10000)
                {
                    Assert.Fail("El vaciado compartido de la parada no converge.");
                }
            }

            return boarded;
        }

        [TestCase(1.0)]
        [TestCase(1.3)]
        public void Objective_IsDoubleOfSinglePlayerObjective(double demandMultiplier)
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = PassengerTuning.Default;
            const int seed = 2026;

            var coordinator = new CoopPassengerCoordinator(route, tuning, seed, demandMultiplier);
            PassengerSpawnPlan singlePlayerPlan =
                PassengerSpawnPlanner.Create(route, tuning, seed, demandMultiplier, null);

            Assert.That(coordinator.Objective, Is.EqualTo(singlePlayerPlan.Objective * 2));

            ShiftPassengerSummary summary = coordinator.GetCombinedSummary();
            Assert.That(summary.Objective, Is.EqualTo(coordinator.Objective));
            Assert.That(summary.TotalGenerated, Is.GreaterThanOrEqualTo(coordinator.Objective));
        }

        [Test]
        public void Boarding_SharedQueuePerPlayerCapacity_AndIndependentAlighting()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 3);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 7, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);
            int initialWaiting = coordinator.WaitingCountAt(stop);
            Assert.That(initialWaiting, Is.EqualTo(6));

            for (int i = 0; i < 3; i++)
            {
                Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.True);
            }

            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player1), Is.EqualTo(3));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(initialWaiting - 3));

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.False);
            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player1), Is.EqualTo(3));

            for (int i = 0; i < 3; i++)
            {
                Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player2, stop), Is.True);
            }

            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player2), Is.EqualTo(3));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player2, stop), Is.False);
            Assert.That(coordinator.WaitingCountAt(stop), Is.GreaterThanOrEqualTo(0));

            int player2OnBoardBefore = coordinator.OnBoardCountFor(CoopPlayerSlot.Player2);
            int destination = FindOnBoardDestination(coordinator, CoopPlayerSlot.Player1, 4);

            Assert.That(coordinator.AlightOne(CoopPlayerSlot.Player1, destination), Is.True);
            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player1), Is.EqualTo(2));
            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player2), Is.EqualTo(player2OnBoardBefore));
        }

        [Test]
        public void SimultaneousBoarding_ReducesWaitingExactlyBySuccessfulBoardings()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);
            int waitingBefore = coordinator.WaitingCountAt(stop);

            int successfulBoardings = 0;
            bool usePlayer1 = true;
            while (coordinator.WaitingCountAt(stop) > 0)
            {
                CoopPlayerSlot slot = usePlayer1 ? CoopPlayerSlot.Player1 : CoopPlayerSlot.Player2;
                if (!coordinator.BoardOne(slot, stop))
                {
                    break;
                }

                successfulBoardings++;
                usePlayer1 = !usePlayer1;
            }

            Assert.That(successfulBoardings, Is.EqualTo(waitingBefore));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(waitingBefore - successfulBoardings));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.False);
            Assert.That(coordinator.WaitingCountAt(stop), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void ReplenishAfterDeparture_PromotesWaveTwoWithEvent()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);
            var events = new List<CoopStopReplenishEvent>();
            int eventCount = 0;
            coordinator.StopWaveReplenished += replenishEvent =>
            {
                events.Add(replenishEvent);
                eventCount++;
            };

            int boarded = EmptyStopSharing(coordinator, stop);
            Assert.That(boarded, Is.GreaterThan(0));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));

            bool replenished = coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: false);

            Assert.That(replenished, Is.True);
            Assert.That(eventCount, Is.EqualTo(1));
            Assert.That(events[0].StopIndex, Is.EqualTo(stop));
            Assert.That(events[0].IsExtraTimeWave, Is.False);
            Assert.That(events[0].AddedCount, Is.GreaterThan(0));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(events[0].NewWaitingCount));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(events[0].AddedCount));
        }

        [Test]
        public void ExtraTimeWaves_AreCappedAtThreePerStop()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);
            var events = new List<CoopStopReplenishEvent>();
            coordinator.StopWaveReplenished += replenishEvent => events.Add(replenishEvent);

            EmptyStopSharing(coordinator, stop);
            Assert.That(coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: false), Is.True);

            EmptyStopSharing(coordinator, stop);
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));

            for (int wave = 0; wave < 3; wave++)
            {
                int eventCountBefore = events.Count;

                bool generated = coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: true);

                Assert.That(generated, Is.True);
                Assert.That(events.Count, Is.EqualTo(eventCountBefore + 1));

                CoopStopReplenishEvent replenishEvent = events[events.Count - 1];
                Assert.That(replenishEvent.StopIndex, Is.EqualTo(stop));
                Assert.That(replenishEvent.IsExtraTimeWave, Is.True);
                Assert.That(replenishEvent.AddedCount, Is.InRange(2, 4));
                Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(replenishEvent.AddedCount));

                EmptyStopSharing(coordinator, stop);
                Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));
            }

            int eventsBeforeFourth = events.Count;
            bool fourth = coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: true);

            Assert.That(fourth, Is.False);
            Assert.That(events.Count, Is.EqualTo(eventsBeforeFourth));
            Assert.That(coordinator.WaitingCountAt(stop), Is.EqualTo(0));
        }

        [Test]
        public void BoardingAndAlighting_IncrementsTransportedCounts()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);
            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.True);

            int destination = FindOnBoardDestination(coordinator, CoopPlayerSlot.Player1, 4);
            int transportedBefore = coordinator.GetTransportedFor(CoopPlayerSlot.Player1);
            int combinedBefore = coordinator.GetCombinedSummary().Transported;

            Assert.That(coordinator.AlightOne(CoopPlayerSlot.Player1, destination), Is.True);

            Assert.That(
                coordinator.GetTransportedFor(CoopPlayerSlot.Player1),
                Is.EqualTo(transportedBefore + 1));
            Assert.That(
                coordinator.GetCombinedSummary().Transported,
                Is.EqualTo(combinedBefore + 1));
        }

        [Test]
        public void ExtraTimePassengers_IncrementExtraTimeTransported()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 6);

            EmptyStopWithSlot(coordinator, CoopPlayerSlot.Player2, stop);
            Assert.That(coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: false), Is.True);

            EmptyStopWithSlot(coordinator, CoopPlayerSlot.Player2, stop);
            Assert.That(coordinator.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: true), Is.True);

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.True);

            int destination = FindOnBoardDestination(coordinator, CoopPlayerSlot.Player1, 4);
            int extraTimeBefore = coordinator.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1);
            int transportedBefore = coordinator.GetTransportedFor(CoopPlayerSlot.Player1);
            int combinedBefore = coordinator.GetCombinedSummary().Transported;

            Assert.That(coordinator.AlightOne(CoopPlayerSlot.Player1, destination), Is.True);

            Assert.That(
                coordinator.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1),
                Is.EqualTo(extraTimeBefore + 1));
            Assert.That(
                coordinator.GetTransportedFor(CoopPlayerSlot.Player1),
                Is.EqualTo(transportedBefore + 1));
            Assert.That(
                coordinator.GetCombinedSummary().Transported,
                Is.EqualTo(combinedBefore + 1));
        }

        [Test]
        public void CycleClosure_AlightsAllPassengersForEachPlayerAtOwnClosureStop()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();
            PassengerTuning tuning = PassengerTuning.Default;
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 2026, demandMultiplier: 1.0);

            int player1BoardingStop = FindStopWithWaiting(coordinator, route.StopCount, minWaiting: 2);
            int player2BoardingStop = FindStopWithWaiting(
                coordinator,
                route.StopCount,
                minWaiting: 1,
                excludedStop: player1BoardingStop);

            EmptyStopWithSlot(coordinator, CoopPlayerSlot.Player1, player1BoardingStop);
            EmptyStopWithSlot(coordinator, CoopPlayerSlot.Player2, player2BoardingStop);

            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player1), Is.GreaterThan(0));
            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player2), Is.GreaterThan(0));

            const int player1ClosureStop = 0;
            const int player2ClosureStop = 12;

            int player1OnBoard = coordinator.OnBoardCountFor(CoopPlayerSlot.Player1);
            Assert.That(
                coordinator.CountAlightingAt(
                    CoopPlayerSlot.Player1,
                    player1ClosureStop,
                    isCycleClosure: true),
                Is.EqualTo(player1OnBoard));

            int player1TransportedBefore = coordinator.GetTransportedFor(CoopPlayerSlot.Player1);
            int guard = 0;
            while (coordinator.OnBoardCountFor(CoopPlayerSlot.Player1) > 0)
            {
                Assert.That(
                    coordinator.AlightOne(
                        CoopPlayerSlot.Player1,
                        player1ClosureStop,
                        isCycleClosure: true),
                    Is.True);

                if (++guard > 1000)
                {
                    Assert.Fail("El cierre de ciclo de Player1 no converge.");
                }
            }

            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player1), Is.EqualTo(0));
            Assert.That(
                coordinator.GetTransportedFor(CoopPlayerSlot.Player1),
                Is.EqualTo(player1TransportedBefore + player1OnBoard));

            int player2OnBoard = coordinator.OnBoardCountFor(CoopPlayerSlot.Player2);
            Assert.That(
                coordinator.CountAlightingAt(
                    CoopPlayerSlot.Player2,
                    player2ClosureStop,
                    isCycleClosure: true),
                Is.EqualTo(player2OnBoard));

            int player2TransportedBefore = coordinator.GetTransportedFor(CoopPlayerSlot.Player2);
            guard = 0;
            while (coordinator.OnBoardCountFor(CoopPlayerSlot.Player2) > 0)
            {
                Assert.That(
                    coordinator.AlightOne(
                        CoopPlayerSlot.Player2,
                        player2ClosureStop,
                        isCycleClosure: true),
                    Is.True);

                if (++guard > 1000)
                {
                    Assert.Fail("El cierre de ciclo de Player2 no converge.");
                }
            }

            Assert.That(coordinator.OnBoardCountFor(CoopPlayerSlot.Player2), Is.EqualTo(0));
            Assert.That(
                coordinator.GetTransportedFor(CoopPlayerSlot.Player2),
                Is.EqualTo(player2TransportedBefore + player2OnBoard));
        }

        [Test]
        public void CombinedSummary_AndShiftBreakdown_ReportAggregatedTotals()
        {
            RouteDefinition route = CreateShortRoute(4);
            PassengerTuning tuning = FixedTuning(perStop: 6, capacity: 100);
            var coordinator = new CoopPassengerCoordinator(route, tuning, seed: 11, demandMultiplier: 1.0);

            int stop = FindStopWithWaiting(coordinator, 4, minWaiting: 2);

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player1, stop), Is.True);
            int player1Destination = FindOnBoardDestination(coordinator, CoopPlayerSlot.Player1, 4);
            Assert.That(coordinator.AlightOne(CoopPlayerSlot.Player1, player1Destination), Is.True);

            Assert.That(coordinator.BoardOne(CoopPlayerSlot.Player2, stop), Is.True);
            int player2Destination = FindOnBoardDestination(coordinator, CoopPlayerSlot.Player2, 4);
            Assert.That(coordinator.AlightOne(CoopPlayerSlot.Player2, player2Destination), Is.True);

            ShiftPassengerSummary summary = coordinator.GetCombinedSummary();

            int expectedTransported =
                coordinator.GetTransportedFor(CoopPlayerSlot.Player1) +
                coordinator.GetTransportedFor(CoopPlayerSlot.Player2);

            Assert.That(summary.Transported, Is.EqualTo(expectedTransported));
            Assert.That(summary.Objective, Is.EqualTo(coordinator.Objective));
            Assert.That(summary.ObjectiveMet, Is.EqualTo(summary.Transported >= summary.Objective));

            var player1Stats = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player1,
                transportedPassengers: coordinator.GetTransportedFor(CoopPlayerSlot.Player1),
                extraTimePassengers: coordinator.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1),
                incidentsCount: 2,
                completedPrimaryCycle: true,
                remainingStops: 0);

            var player2Stats = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player2,
                transportedPassengers: coordinator.GetTransportedFor(CoopPlayerSlot.Player2),
                extraTimePassengers: coordinator.GetExtraTimeTransportedFor(CoopPlayerSlot.Player2),
                incidentsCount: 1,
                completedPrimaryCycle: false,
                remainingStops: 3);

            var breakdown = new CoopShiftBreakdown(
                isCooperative: true,
                player1: player1Stats,
                player2: player2Stats,
                objective: coordinator.Objective);

            Assert.That(breakdown.IsCooperative, Is.True);
            Assert.That(
                breakdown.TotalTransported,
                Is.EqualTo(player1Stats.TransportedPassengers + player2Stats.TransportedPassengers));
            Assert.That(breakdown.TotalIncidents, Is.EqualTo(player1Stats.IncidentsCount + player2Stats.IncidentsCount));
            Assert.That(breakdown.TotalIncidents, Is.EqualTo(3));
            Assert.That(breakdown.Objective, Is.EqualTo(coordinator.Objective));
        }
    }
}
