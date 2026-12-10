using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Pedestrians
{
    /// <summary>
    /// Verifica el ciclo de cruce de peatones y detección de atropellos en Core (JUG-16).
    /// </summary>
    [TestFixture]
    public sealed class PedestrianCrossingModelTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void InitialState_StartsWaitingAtConfiguredCurb()
        {
            var fromStart = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);

            Assert.That(fromStart.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(fromStart.Progress01, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(fromStart.MovingToEnd, Is.True);
            Assert.That(fromStart.RunOverCount, Is.EqualTo(0));
            Assert.That(fromStart.CrossingLengthMeters, Is.EqualTo(7.0).Within(Tolerance));
            Assert.That(fromStart.Snapshot.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(fromStart.Snapshot.Progress01, Is.EqualTo(0.0).Within(Tolerance));

            var fromOpposite = new PedestrianCrossingModel(
                PedestrianTuning.Default,
                crossingLengthMeters: 7.0,
                startAtOppositeCurb: true);

            Assert.That(fromOpposite.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(fromOpposite.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(fromOpposite.MovingToEnd, Is.False);
            Assert.That(fromOpposite.RunOverCount, Is.EqualTo(0));
        }

        [Test]
        public void Advance_TransitionsFromWaitToCrossingAndReversesAtOppositeCurb()
        {
            // 7.0 m a 1.4 m/s = 5.0 s de cruce; 1.5 s de espera en bordillo.
            var model = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);

            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(0.0).Within(Tolerance));

            model.Advance(0.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.0).Within(Tolerance));

            model.Advance(2.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);

            model.Advance(2.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.False);

            // Vuelta hacia el bordillo inicial.
            model.Advance(1.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            model.Advance(5.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);
        }

        [Test]
        public void TryRegisterRunOver_RequiresCrossingPhaseAndSpeedThreshold()
        {
            var model = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);
            int runOverEvents = 0;
            var snapshots = new List<PedestrianCrossingSnapshot>();

            model.RunOverOccurred += () => runOverEvents++;
            model.StateChanged += snapshot => snapshots.Add(snapshot);

            // En bordillo (WaitingAtCurb) no cuenta como atropello aunque el autobús vaya rápido.
            Assert.That(model.TryRegisterRunOver(30.0), Is.False);
            Assert.That(model.RunOverCount, Is.EqualTo(0));
            Assert.That(runOverEvents, Is.EqualTo(0));

            // Pasa a Crossing.
            model.Advance(1.5);
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

            // Velocidad inferior a MinRunOverSpeedKmh (3.0 km/h) no registra atropello.
            Assert.That(model.TryRegisterRunOver(2.99), Is.False);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.RunOverCount, Is.EqualTo(0));
            Assert.That(runOverEvents, Is.EqualTo(0));

            int snapshotsBeforeRunOver = snapshots.Count;

            // Velocidad >= 3.0 km/h en Crossing sí registra atropello.
            Assert.That(model.TryRegisterRunOver(3.0), Is.True);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.RunOverCount, Is.EqualTo(1));
            Assert.That(runOverEvents, Is.EqualTo(1));
            Assert.That(snapshots.Count, Is.EqualTo(snapshotsBeforeRunOver + 1));
            Assert.That(snapshots[snapshots.Count - 1].Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(snapshots[snapshots.Count - 1].RunOverCount, Is.EqualTo(1));
        }

        [Test]
        public void KnockedDown_BlocksDoubleRunOverAndRecoversAfterCooldown()
        {
            var model = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);
            model.Advance(1.5);
            model.Advance(2.5);

            Assert.That(model.TryRegisterRunOver(25.0), Is.True);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));

            // Bloquea dobles atropellos mientras está derribado.
            Assert.That(model.TryRegisterRunOver(40.0), Is.False);
            Assert.That(model.RunOverCount, Is.EqualTo(1));

            // A mitad del cooldown (2.0 s) sigue derribado.
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.TryRegisterRunOver(40.0), Is.False);

            // Al completar el cooldown vuelve a WaitingAtCurb en el bordillo de salida.
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);
        }

        [Test]
        public void Reset_RestoresInitialStateAndEmitsStateChangedOnlyWhenChanged()
        {
            var model = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);
            int stateChanges = 0;
            model.StateChanged += _ => stateChanges++;

            // Ya está en el estado inicial: no debe emitir evento.
            model.Reset();
            Assert.That(stateChanges, Is.EqualTo(0));

            model.Advance(1.5);
            model.Advance(2.0);
            Assert.That(model.TryRegisterRunOver(20.0), Is.True);
            int changesBeforeReset = stateChanges;

            model.Reset(startAtOppositeCurb: true);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.False);
            Assert.That(model.RunOverCount, Is.EqualTo(0));
            Assert.That(stateChanges, Is.EqualTo(changesBeforeReset + 1));
        }

        [Test]
        public void InvalidArguments_ThrowArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: -5.0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: double.NaN));

            var model = new PedestrianCrossingModel(PedestrianTuning.Default, crossingLengthMeters: 7.0);

            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(-0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.TryRegisterRunOver(-1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.TryRegisterRunOver(double.NaN));
        }

        [Test]
        public void PhaseRemainingSeconds_TracksWaitingAtCurbCrossingAndKnockedDown()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(tuning, crossingLengthMeters: 7.0);

            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(tuning.WaitAtCurbSeconds).Within(Tolerance));

            model.Advance(0.6);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(tuning.WaitAtCurbSeconds - 0.6).Within(Tolerance));

            // Transición a Crossing
            model.Advance(tuning.WaitAtCurbSeconds - 0.6);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(0.0).Within(Tolerance));

            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(0.0).Within(Tolerance));

            // Transición a KnockedDown
            Assert.That(model.TryRegisterRunOver(20.0), Is.True);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(tuning.RunOverCooldownSeconds).Within(Tolerance));

            model.Advance(0.75);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(tuning.RunOverCooldownSeconds - 0.75).Within(Tolerance));

            // Recuperación a WaitingAtCurb
            model.Advance(tuning.RunOverCooldownSeconds - 0.75);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(tuning.WaitAtCurbSeconds).Within(Tolerance));
        }

        [Test]
        public void SingleCrossing_TransitionsToCompletedAtOppositeCurb_AndDoesNotReverse()
        {
            // 7.0 m a 1.4 m/s = 5.0 s de cruce; 1.5 s de espera en bordillo.
            var model = new PedestrianCrossingModel(
                PedestrianTuning.Default,
                crossingLengthMeters: 7.0,
                startAtOppositeCurb: false,
                singleCrossing: true);

            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.IsSingleCrossing, Is.True);
            Assert.That(model.IsCompleted, Is.False);

            model.Advance(1.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.IsCompleted, Is.False);

            model.Advance(2.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.5).Within(Tolerance));

            model.Advance(2.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Completed));
            Assert.That(model.IsCompleted, Is.True);
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);

            // Avances posteriores mantienen Completed y no revierten hacia el bordillo inicial.
            model.Advance(5.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Completed));
            Assert.That(model.IsCompleted, Is.True);
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);
        }

        [Test]
        public void SingleCrossing_KnockedDown_TransitionsToCompletedAfterCooldown()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(
                tuning,
                crossingLengthMeters: 7.0,
                startAtOppositeCurb: false,
                singleCrossing: true);

            model.Advance(tuning.WaitAtCurbSeconds);
            model.Advance(2.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

            Assert.That(model.TryRegisterRunOver(25.0), Is.True);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.IsCompleted, Is.False);

            model.Advance(tuning.RunOverCooldownSeconds * 0.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(model.IsCompleted, Is.False);

            model.Advance(tuning.RunOverCooldownSeconds * 0.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Completed));
            Assert.That(model.IsCompleted, Is.True);

            model.Advance(3.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Completed));
            Assert.That(model.IsCompleted, Is.True);
        }

        [Test]
        public void TriggerHornHurry_DuringCrossing_SetsIsHurryingMultipliesSpeedBy23AndResetsAtCurb()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(tuning, crossingLengthMeters: 7.0);

            // Avanza hasta progress = 0.70 moviéndose hacia 1.0 (7.0 m / 1.4 m/s = 5.0 s -> 3.5 s)
            model.Advance(tuning.WaitAtCurbSeconds);
            model.Advance(3.5);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.70).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);
            Assert.That(model.IsHurrying, Is.False);

            double progressBefore = model.Progress01;
            Assert.That(model.TriggerHornHurry(), Is.True);
            Assert.That(model.IsHurrying, Is.True);
            Assert.That(model.MovingToEnd, Is.True);

            // 1.4 m/s * 2.3 * 0.5 s = 1.61 m en 7.0 m => +0.23 de progreso (0.93)
            model.Advance(0.5);
            double expectedDelta = (tuning.CrossingSpeedMetersPerSecond * 2.3 * 0.5) / 7.0;
            Assert.That(model.Progress01 - progressBefore, Is.EqualTo(expectedDelta).Within(Tolerance));
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.MovingToEnd, Is.True);
            Assert.That(model.IsHurrying, Is.True);

            // Al llegar al bordillo opuesto debe resetear IsHurrying
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.IsHurrying, Is.False);
        }

        [Test]
        public void TriggerHornHurry_BeforeHalfwayMovingToEnd_ReversesTowardsStartCurbAndHurries()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(tuning, crossingLengthMeters: 7.0);

            // Avanza hasta progress = 0.25 moviéndose hacia 1.0
            model.Advance(tuning.WaitAtCurbSeconds);
            model.Advance(1.25);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.25).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.True);

            Assert.That(model.TriggerHornHurry(), Is.True);
            Assert.That(model.MovingToEnd, Is.False);
            Assert.That(model.IsHurrying, Is.True);

            // Corre hacia 0.0: 1.4 m/s * 2.3 * 0.25 s = 0.805 m en 7.0 m => -0.115 de progreso (0.135)
            model.Advance(0.25);
            double expectedDelta = (tuning.CrossingSpeedMetersPerSecond * 2.3 * 0.25) / 7.0;
            Assert.That(model.Progress01, Is.EqualTo(0.25 - expectedDelta).Within(Tolerance));
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.MovingToEnd, Is.False);
            Assert.That(model.IsHurrying, Is.True);

            // Completa el regreso al bordillo inicial
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(model.IsHurrying, Is.False);
        }

        [Test]
        public void TriggerHornHurry_PastHalfwayMovingToStart_ReversesTowardsOppositeCurbAndHurries()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(
                tuning,
                crossingLengthMeters: 7.0,
                startAtOppositeCurb: true);

            // Avanza hasta progress = 0.75 moviéndose hacia 0.0
            model.Advance(tuning.WaitAtCurbSeconds);
            model.Advance(1.25);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.Progress01, Is.EqualTo(0.75).Within(Tolerance));
            Assert.That(model.MovingToEnd, Is.False);

            Assert.That(model.TriggerHornHurry(), Is.True);
            Assert.That(model.MovingToEnd, Is.True);
            Assert.That(model.IsHurrying, Is.True);

            // Corre hacia 1.0: 1.4 m/s * 2.3 * 0.25 s = 0.805 m en 7.0 m => +0.115 de progreso (0.865)
            model.Advance(0.25);
            double expectedDelta = (tuning.CrossingSpeedMetersPerSecond * 2.3 * 0.25) / 7.0;
            Assert.That(model.Progress01, Is.EqualTo(0.75 + expectedDelta).Within(Tolerance));
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
            Assert.That(model.MovingToEnd, Is.True);
            Assert.That(model.IsHurrying, Is.True);

            // Completa el regreso al bordillo opuesto
            model.Advance(1.0);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(model.IsHurrying, Is.False);
        }

        [Test]
        public void TriggerHornHurry_DuringWaitingAtCurb_PostponesCrossingByAtLeast18Seconds()
        {
            PedestrianTuning tuning = PedestrianTuning.Default;
            var model = new PedestrianCrossingModel(tuning, crossingLengthMeters: 7.0);

            // Avanzamos casi todo el tiempo de espera en bordillo
            model.Advance(tuning.WaitAtCurbSeconds - 0.2);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.PhaseRemainingSeconds, Is.EqualTo(0.2).Within(Tolerance));

            Assert.That(model.TriggerHornHurry(), Is.True);
            Assert.That(model.IsHurrying, Is.False);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(model.PhaseRemainingSeconds, Is.GreaterThanOrEqualTo(1.8 - Tolerance));

            // Tras 1.7 s sigue esperando en bordillo; tras completar 1.8 s inicia el cruce
            model.Advance(1.7);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            model.Advance(0.11);
            Assert.That(model.Phase, Is.EqualTo(PedestrianCrossingPhase.Crossing));
        }
    }
}
