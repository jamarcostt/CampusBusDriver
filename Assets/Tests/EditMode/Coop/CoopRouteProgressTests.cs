using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Route;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el progreso ciclico por jugador y la coordinacion del tiempo extra.
    /// </summary>
    [TestFixture]
    public sealed class CoopRouteProgressTests
    {
        private static readonly RouteDefinition Route = RouteDefinition.CreateLineaCampus();

        private static CoopRouteCoordinator CreateCoordinator() =>
            new CoopRouteCoordinator(Route.StopCount);

        private static List<int> Player1FullCycleOrder()
        {
            var order = new List<int>();
            for (int i = 1; i < Route.StopCount; i++)
            {
                order.Add(i);
            }

            order.Add(0);
            return order;
        }

        private static List<int> Player2FullCycleOrder()
        {
            var order = new List<int>();
            for (int i = 13; i < Route.StopCount; i++)
            {
                order.Add(i);
            }

            order.Add(0);
            for (int i = 1; i <= 12; i++)
            {
                order.Add(i);
            }

            return order;
        }

        [Test]
        public void NewCoordinator_StartsWithFullRemainingStopsAndLiteralLabel()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();

            Assert.That(coordinator.Player1.RemainingStops, Is.EqualTo(Route.StopCount));
            Assert.That(coordinator.Player2.RemainingStops, Is.EqualTo(Route.StopCount));
            Assert.That(coordinator.BothCyclesCompleted, Is.False);

            Assert.That(coordinator.FormatRemainingStopsLabel(), Is.EqualTo("P1: 22 | P2: 22"));
            Assert.That(
                coordinator.FormatRemainingStopsLabel(),
                Is.EqualTo($"P1: {coordinator.Player1.RemainingStops} | P2: {coordinator.Player2.RemainingStops}"));
        }

        [Test]
        public void Player1_FullCycle_DecrementsEveryStepAndCompletesOnClosingAdvance()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();
            CoopBusRouteProgress player1 = coordinator.Player1;

            Assert.That(player1.RemainingStops, Is.EqualTo(Route.StopCount));

            int expectedRemaining = Route.StopCount;
            List<int> order = Player1FullCycleOrder();
            Assert.That(order.Count, Is.EqualTo(Route.StopCount));

            for (int i = 0; i < order.Count - 1; i++)
            {
                CoopStopAdvanceResult step = player1.AdvanceToStop(order[i]);
                expectedRemaining--;

                Assert.That(step.VisitedStopIndex, Is.EqualTo(order[i]));
                Assert.That(step.RemainingStops, Is.EqualTo(expectedRemaining));
                Assert.That(step.CompletedPrimaryCycleNow, Is.False);
                Assert.That(step.IsInExtraTime, Is.False);
                Assert.That(player1.HasCompletedPrimaryCycle, Is.False);
            }

            CoopStopAdvanceResult closing = player1.AdvanceToStop(order[order.Count - 1]);

            Assert.That(closing.RemainingStops, Is.EqualTo(0));
            Assert.That(closing.CompletedPrimaryCycleNow, Is.True);
            Assert.That(closing.IsInExtraTime, Is.True);
            Assert.That(player1.RemainingStops, Is.EqualTo(0));
            Assert.That(player1.HasCompletedPrimaryCycle, Is.True);
            Assert.That(player1.IsInExtraTime, Is.True);
            Assert.That(player1.StopsCompletedInPrimaryCycle, Is.GreaterThanOrEqualTo(Route.StopCount));
        }

        [Test]
        public void Player2_FullCycle_FromStop12CompletesPrimaryCycle()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();
            CoopBusRouteProgress player2 = coordinator.Player2;

            Assert.That(player2.StartStopIndex, Is.EqualTo(12));
            Assert.That(player2.LastVisitedStopIndex, Is.EqualTo(12));

            List<int> order = Player2FullCycleOrder();
            Assert.That(order.Count, Is.EqualTo(Route.StopCount));

            for (int i = 0; i < order.Count - 1; i++)
            {
                CoopStopAdvanceResult step = player2.AdvanceToStop(order[i]);
                Assert.That(step.CompletedPrimaryCycleNow, Is.False);
                Assert.That(player2.HasCompletedPrimaryCycle, Is.False);
            }

            CoopStopAdvanceResult closing = player2.AdvanceToStop(order[order.Count - 1]);

            Assert.That(closing.RemainingStops, Is.EqualTo(0));
            Assert.That(closing.CompletedPrimaryCycleNow, Is.True);
            Assert.That(player2.RemainingStops, Is.EqualTo(0));
            Assert.That(player2.HasCompletedPrimaryCycle, Is.True);
            Assert.That(player2.IsInExtraTime, Is.True);
            Assert.That(coordinator.BothCyclesCompleted, Is.False);
        }

        [Test]
        public void SkippingStops_ReportsSkippedCount_AndSameStopReentryIsIdempotent()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();
            CoopBusRouteProgress player1 = coordinator.Player1;

            player1.AdvanceToStop(21);

            CoopStopAdvanceResult jump = player1.AdvanceToStop(1);
            Assert.That(jump.SkippedStopCount, Is.EqualTo(1));

            int completedBefore = player1.StopsCompletedInPrimaryCycle;
            CoopStopAdvanceResult reentry = player1.AdvanceToStop(1);

            Assert.That(reentry.SkippedStopCount, Is.EqualTo(0));
            Assert.That(reentry.CompletedPrimaryCycleNow, Is.False);
            Assert.That(player1.StopsCompletedInPrimaryCycle, Is.EqualTo(completedBefore));
        }

        [Test]
        public void ExtraTime_Player1CompletesFirst_Player2KeepsAdvancingUntilBothCyclesComplete()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();

            foreach (int stopIndex in Player1FullCycleOrder())
            {
                coordinator.Player1.AdvanceToStop(stopIndex);
            }

            Assert.That(coordinator.Player1.IsInExtraTime, Is.True);
            Assert.That(coordinator.Player1.RemainingStops, Is.EqualTo(0));
            Assert.That(coordinator.BothCyclesCompleted, Is.False);

            List<int> player2Order = Player2FullCycleOrder();
            for (int i = 0; i < player2Order.Count; i++)
            {
                coordinator.Player2.AdvanceToStop(player2Order[i]);
                Assert.That(coordinator.Player1.RemainingStops, Is.EqualTo(0));
            }

            Assert.That(coordinator.Player2.IsInExtraTime, Is.True);
            Assert.That(coordinator.Player2.RemainingStops, Is.EqualTo(0));
            Assert.That(coordinator.BothCyclesCompleted, Is.True);
        }

        [Test]
        public void Events_ProgressAndCoordinatorFireWithExpectedSlotAndResult()
        {
            CoopRouteCoordinator coordinator = CreateCoordinator();

            var progressEvents = new List<CoopStopAdvanceResult>();
            var playerEvents = new List<(CoopPlayerSlot Slot, CoopStopAdvanceResult Result)>();

            coordinator.Player1.StopAdvanced += result => progressEvents.Add(result);
            coordinator.PlayerStopAdvanced += (slot, result) => playerEvents.Add((slot, result));

            CoopStopAdvanceResult player1Result = coordinator.Player1.AdvanceToStop(1);

            Assert.That(progressEvents.Count, Is.EqualTo(1));
            Assert.That(progressEvents[0].VisitedStopIndex, Is.EqualTo(1));

            Assert.That(playerEvents.Count, Is.EqualTo(1));
            Assert.That(playerEvents[0].Slot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(playerEvents[0].Result.VisitedStopIndex, Is.EqualTo(player1Result.VisitedStopIndex));
            Assert.That(playerEvents[0].Result.RemainingStops, Is.EqualTo(player1Result.RemainingStops));

            CoopStopAdvanceResult player2Result = coordinator.Player2.AdvanceToStop(13);

            Assert.That(progressEvents.Count, Is.EqualTo(1));
            Assert.That(playerEvents.Count, Is.EqualTo(2));
            Assert.That(playerEvents[1].Slot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(playerEvents[1].Result.VisitedStopIndex, Is.EqualTo(player2Result.VisitedStopIndex));
        }
    }
}
