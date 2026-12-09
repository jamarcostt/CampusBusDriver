using System;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Passengers
{
    /// <summary>
    /// Verifica el ciclo atómico de pasajeros (JUG-13/JUG-14).
    /// </summary>
    [TestFixture]
    public sealed class PassengerLedgerTests
    {
        private static PassengerSpawnPlan Plan(
            int seed,
            int objective,
            int stopCount,
            params PassengerDestination[] passengers) =>
            new PassengerSpawnPlan(seed, objective, passengers, stopCount);

        private static PassengerTuning Capacity(int capacity) =>
            new PassengerTuning(0.75, capacity, 0.5, 0.5, 1, 6);

        [Test]
        public void NewLedger_StartsEmptyOnBoard()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            Assert.That(ledger.OnBoardCount, Is.EqualTo(0));
            Assert.That(ledger.TotalTransported, Is.EqualTo(0));
        }

        [Test]
        public void NewLedger_WaitingMatchesPlan()
        {
            var plan = Plan(1, 0, 3,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 2),
                new PassengerDestination(2, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            Assert.That(ledger.WaitingCountAt(0), Is.EqualTo(2));
            Assert.That(ledger.WaitingCountAt(1), Is.EqualTo(0));
            Assert.That(ledger.WaitingCountAt(2), Is.EqualTo(1));
        }

        [Test]
        public void Board_WithDoorsClosed_IsRejected()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            BoardingResult result = ledger.Board(0, doorsOpen: false);

            Assert.That(result.Outcome, Is.EqualTo(BoardingOutcome.RejectedDoorsClosed));
            Assert.That(result.BoardedCount, Is.EqualTo(0));
            Assert.That(result.RemainingWaiting, Is.EqualTo(2));
            Assert.That(ledger.WaitingCountAt(0), Is.EqualTo(2));
        }

        [Test]
        public void Board_AtStop_BoardsAllWaiting()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            BoardingResult result = ledger.Board(0, doorsOpen: true);

            Assert.That(result.Outcome, Is.EqualTo(BoardingOutcome.Boarded));
            Assert.That(result.BoardedCount, Is.EqualTo(2));
            Assert.That(result.RemainingWaiting, Is.EqualTo(0));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(2));
        }

        [Test]
        public void Board_RespectsCapacity()
        {
            var plan = Plan(1, 0, 3,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(3));

            BoardingResult result = ledger.Board(0, doorsOpen: true);

            Assert.That(result.Outcome, Is.EqualTo(BoardingOutcome.PartiallyBoarded));
            Assert.That(result.BoardedCount, Is.EqualTo(3));
            Assert.That(result.RemainingWaiting, Is.EqualTo(2));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(3));
        }

        [Test]
        public void Board_WhenFull_IsRejected()
        {
            var plan = Plan(1, 0, 3,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(2));

            ledger.Board(0, doorsOpen: true);
            BoardingResult result = ledger.Board(0, doorsOpen: true);

            Assert.That(result.Outcome, Is.EqualTo(BoardingOutcome.RejectedFull));
            Assert.That(result.BoardedCount, Is.EqualTo(0));
            Assert.That(result.RemainingWaiting, Is.EqualTo(1));
        }

        [Test]
        public void Board_RequiresAlightingFirst()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);

            Assert.Throws<InvalidOperationException>(() => ledger.Board(1, doorsOpen: true));
        }

        [Test]
        public void Board_OutOfRange_Throws()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Board(-1, doorsOpen: true));
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.Board(3, doorsOpen: true));
        }

        [Test]
        public void Alight_RemovesOnlyMatchingDestination()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));
            ledger.Board(0, doorsOpen: true);

            AlightingResult first = ledger.Alight(1);

            Assert.That(first.AlightedCount, Is.EqualTo(1));
            Assert.That(first.RemainingOnBoard, Is.EqualTo(1));
            Assert.That(ledger.OnBoardForStop(2), Is.EqualTo(1));

            AlightingResult second = ledger.Alight(2);

            Assert.That(second.AlightedCount, Is.EqualTo(1));
            Assert.That(second.RemainingOnBoard, Is.EqualTo(0));
        }

        [Test]
        public void Alight_WithNone_ReturnsZero()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));
            ledger.Board(0, doorsOpen: true);

            AlightingResult result = ledger.Alight(2);

            Assert.That(result.AlightedCount, Is.EqualTo(0));
            Assert.That(result.RemainingOnBoard, Is.EqualTo(1));
        }

        [Test]
        public void Transported_CountsOnlyAfterAlighting()
        {
            var plan = Plan(1, 0, 2, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            Assert.That(ledger.TotalTransported, Is.EqualTo(0));

            ledger.Alight(1);
            Assert.That(ledger.TotalTransported, Is.EqualTo(1));
        }

        [Test]
        public void FullJourney_CountsTransported()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            ledger.Alight(1);

            Assert.That(ledger.TotalTransported, Is.EqualTo(1));
            Assert.That(ledger.TotalNotTransported, Is.EqualTo(1));
        }

        [Test]
        public void PassengersNeverBoarded_AreNotTransported()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(2, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);

            Assert.That(ledger.TotalTransported, Is.EqualTo(0));
            Assert.That(ledger.TotalNotTransported, Is.EqualTo(2));
        }

        [Test]
        public void PassengersStillOnBoardAtShiftEnd_AreNotTransported()
        {
            var plan = Plan(1, 1, 3, new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            ShiftPassengerSummary summary = ledger.GetSummary();

            Assert.That(summary.Transported, Is.EqualTo(0));
            Assert.That(summary.NotTransported, Is.EqualTo(1));
            Assert.That(summary.StillOnBoard, Is.EqualTo(1));
            Assert.That(summary.ObjectiveMet, Is.False);
        }

        [Test]
        public void Summary_IsConsistent()
        {
            var plan = Plan(1, 0, 3,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 2),
                new PassengerDestination(2, 0));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            ledger.Alight(1);

            ShiftPassengerSummary summary = ledger.GetSummary();

            Assert.That(summary.Transported + summary.NotTransported, Is.EqualTo(summary.TotalGenerated));
            Assert.That(summary.StillOnBoard + summary.StillWaiting, Is.EqualTo(summary.NotTransported));
        }

        [Test]
        public void ObjectiveMet_AtExactObjective()
        {
            var plan = Plan(seed: 1, objective: 2, stopCount: 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            ledger.Alight(1);
            Assert.That(ledger.IsObjectiveMet, Is.False);

            ledger.Alight(2);
            Assert.That(ledger.IsObjectiveMet, Is.True);
        }

        [Test]
        public void ObjectiveMet_WithExtra()
        {
            var plan = Plan(seed: 1, objective: 1, stopCount: 3, new PassengerDestination(0, 1), new PassengerDestination(0, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            ledger.Alight(1);
            ledger.Alight(2);

            Assert.That(ledger.TotalTransported, Is.EqualTo(2));
            Assert.That(ledger.IsObjectiveMet, Is.True);
        }

        [Test]
        public void CanBoard_ReflectsConditions()
        {
            var plan = Plan(1, 0, 2, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            Assert.That(ledger.CanBoard(0, doorsOpen: false), Is.False);
            Assert.That(ledger.CanBoard(0, doorsOpen: true), Is.True);

            ledger.Board(0, doorsOpen: true);
            Assert.That(ledger.CanBoard(0, doorsOpen: true), Is.False);

            var destinationPlan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(1, 2));
            var destinationLedger = new PassengerLedger(destinationPlan, Capacity(40));
            destinationLedger.Board(0, doorsOpen: true);

            Assert.That(destinationLedger.CanBoard(1, doorsOpen: true), Is.False);

            var fullPlan = Plan(1, 0, 2,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1));
            var fullLedger = new PassengerLedger(fullPlan, Capacity(1));
            fullLedger.Board(0, doorsOpen: true);

            Assert.That(fullLedger.CanBoard(0, doorsOpen: true), Is.False);
        }

        [Test]
        public void DefaultCapacity_IsForty()
        {
            var plan = Plan(1, 0, 2, new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, PassengerTuning.Default);

            Assert.That(ledger.Capacity, Is.EqualTo(40));
        }

        [Test]
        public void AlightOne_DecrementsOnBoardAndIncrementsTransported()
        {
            var plan = Plan(1, 0, 3, new PassengerDestination(0, 1), new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(2));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(2));
            Assert.That(ledger.TotalTransported, Is.EqualTo(0));

            // Bajar primer pasajero
            bool firstAlighted = ledger.AlightOne(1);
            Assert.That(firstAlighted, Is.True);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(1));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(1));
            Assert.That(ledger.TotalTransported, Is.EqualTo(1));

            // Bajar segundo pasajero
            bool secondAlighted = ledger.AlightOne(1);
            Assert.That(secondAlighted, Is.True);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(0));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(0));
            Assert.That(ledger.TotalTransported, Is.EqualTo(2));

            // Intentar bajar cuando ya no queda nadie
            bool thirdAlighted = ledger.AlightOne(1);
            Assert.That(thirdAlighted, Is.False);
            Assert.That(ledger.TotalTransported, Is.EqualTo(2));
        }

        [Test]
        public void BoardOne_GranularAndRespectsDoorsAndCapacity()
        {
            var plan = Plan(1, 0, 2,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1));
            var ledger = new PassengerLedger(plan, Capacity(1));

            // Puertas cerradas -> rechaza
            Assert.That(ledger.BoardOne(0, doorsOpen: false), Is.False);
            Assert.That(ledger.OnBoardCount, Is.EqualTo(0));
            Assert.That(ledger.WaitingCountAt(0), Is.EqualTo(2));

            // Puertas abiertas -> sube primer pasajero
            Assert.That(ledger.BoardOne(0, doorsOpen: true), Is.True);
            Assert.That(ledger.OnBoardCount, Is.EqualTo(1));
            Assert.That(ledger.WaitingCountAt(0), Is.EqualTo(1));

            // Autobús lleno (capacidad 1) -> rechaza siguiente subida
            Assert.That(ledger.BoardOne(0, doorsOpen: true), Is.False);
            Assert.That(ledger.OnBoardCount, Is.EqualTo(1));
            Assert.That(ledger.WaitingCountAt(0), Is.EqualTo(1));
        }

        [Test]
        public void AlightOne_And_BoardOne_OperateConcurrentlyWithoutMutualBlocking()
        {
            // En parada 1: hay 2 pasajeros que van a bajar (destino 1),
            // y 2 pasajeros esperando en parada 1 para subir con destino 2.
            var plan = Plan(1, 0, 3,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 1),
                new PassengerDestination(1, 2),
                new PassengerDestination(1, 2));
            var ledger = new PassengerLedger(plan, Capacity(40));

            // Embarcar en parada 0 los que van a parada 1
            ledger.Board(0, doorsOpen: true);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(2));
            Assert.That(ledger.WaitingCountAt(1), Is.EqualTo(2));

            // Con flujo concurrente, BoardOne(1, true) funciona en paralelo aunque aún queden pasajeros por bajar
            bool firstBoarded = ledger.BoardOne(1, doorsOpen: true);
            Assert.That(firstBoarded, Is.True, "BoardOne debe permitir embarcar por puerta delantera mientras otros bajan");
            Assert.That(ledger.WaitingCountAt(1), Is.EqualTo(1));

            // Baja 1 por puerta trasera
            bool firstAlighted = ledger.AlightOne(1);
            Assert.That(firstAlighted, Is.True);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(1));

            // Sube el segundo por puerta delantera
            bool secondBoarded = ledger.BoardOne(1, doorsOpen: true);
            Assert.That(secondBoarded, Is.True);
            Assert.That(ledger.WaitingCountAt(1), Is.EqualTo(0));

            // Baja el segundo por puerta trasera
            bool secondAlighted = ledger.AlightOne(1);
            Assert.That(secondAlighted, Is.True);
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(0));

            Assert.That(ledger.TotalTransported, Is.EqualTo(2));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(2)); // Los 2 nuevos a bordo con destino 2
            Assert.That(ledger.OnBoardForStop(2), Is.EqualTo(2));
        }

        [Test]
        public void AlightWithIncludeOverdue_DropsSkippedStopPassengersAtNextStop()
        {
            var plan = Plan(1, 0, 5,
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 2),
                new PassengerDestination(0, 3));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(0, doorsOpen: true);
            Assert.That(ledger.OnBoardCount, Is.EqualTo(3));

            // Se salta la parada 1; al llegar a parada 2 con includeOverdue=true bajan tanto destino 1 como destino 2.
            Assert.That(ledger.CountAlightingAt(2, includeOverdue: true), Is.EqualTo(2));
            AlightingResult result = ledger.Alight(2, includeOverdue: true);

            Assert.That(result.AlightedCount, Is.EqualTo(2));
            Assert.That(result.RemainingOnBoard, Is.EqualTo(1));
            Assert.That(ledger.OnBoardForStop(1), Is.EqualTo(0));
            Assert.That(ledger.OnBoardForStop(2), Is.EqualTo(0));
            Assert.That(ledger.OnBoardForStop(3), Is.EqualTo(1));
            Assert.That(ledger.TotalTransported, Is.EqualTo(2));
        }

        [Test]
        public void ReturnClosureAtLC01_AlightsAllRemainingPassengers()
        {
            var plan = Plan(1, 0, 22,
                new PassengerDestination(12, 0),
                new PassengerDestination(15, 18),
                new PassengerDestination(20, 21));
            var ledger = new PassengerLedger(plan, Capacity(40));

            ledger.Board(12, doorsOpen: true);
            ledger.Board(15, doorsOpen: true);
            ledger.Board(20, doorsOpen: true);
            Assert.That(ledger.OnBoardCount, Is.EqualTo(3));

            // Cierre en cabecera LC-01 (stopIndex=0, isReturnClosure=true) baja a todos los que queden a bordo.
            Assert.That(ledger.CountAlightingAt(0, includeOverdue: true, isReturnClosure: true), Is.EqualTo(3));
            AlightingResult result = ledger.Alight(0, includeOverdue: true, isReturnClosure: true);

            Assert.That(result.AlightedCount, Is.EqualTo(3));
            Assert.That(result.RemainingOnBoard, Is.EqualTo(0));
            Assert.That(ledger.OnBoardCount, Is.EqualTo(0));
            Assert.That(ledger.TotalTransported, Is.EqualTo(3));
        }
    }
}
