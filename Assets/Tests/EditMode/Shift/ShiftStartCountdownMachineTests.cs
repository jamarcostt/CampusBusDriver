using System.Collections.Generic;
using CampusBusDriver.Core.Shift;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    /// <summary>
    /// Verifica el comportamiento de <see cref="ShiftStartCountdownMachine"/> y <see cref="CountdownAnimationEvaluator"/>.
    /// </summary>
    [TestFixture]
    public sealed class ShiftStartCountdownMachineTests
    {
        private const float Tolerance = 1e-4f;

        private static ShiftStartCountdownSnapshot AdvanceInSteps(
            ShiftStartCountdownMachine machine,
            int stepCount,
            float stepDeltaSeconds = 0.10f)
        {
            ShiftStartCountdownSnapshot snapshot = machine.Snapshot;
            for (int i = 0; i < stepCount; i++)
            {
                snapshot = machine.Advance(stepDeltaSeconds);
            }

            return snapshot;
        }

        [Test]
        public void BeginWithoutHelp_WaitsMinimumOneSecondBeforeShowingThree()
        {
            var machine = new ShiftStartCountdownMachine();

            ShiftStartCountdownSnapshot initial = machine.Begin(helpOpenedAtShiftStart: false);
            Assert.That(initial.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(initial.IsOverlayVisible, Is.False);
            Assert.That(initial.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(initial.HasShiftStarted, Is.False);

            ShiftStartCountdownSnapshot beforeOneSecond = AdvanceInSteps(machine, 9, 0.10f);
            Assert.That(beforeOneSecond.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(beforeOneSecond.IsOverlayVisible, Is.False);
            Assert.That(beforeOneSecond.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(beforeOneSecond.HasShiftStarted, Is.False);

            ShiftStartCountdownSnapshot atOneSecond = machine.Advance(0.10f);
            Assert.That(atOneSecond.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(atOneSecond.IsOverlayVisible, Is.True);
            Assert.That(atOneSecond.DisplayText, Is.EqualTo("3"));
            Assert.That(atOneSecond.IsGoStep, Is.False);
            Assert.That(atOneSecond.HasShiftStarted, Is.False);
        }

        [Test]
        public void Advance_ClampsLargeFrameSpikeToMaxStepDeltaSeconds()
        {
            var machine = new ShiftStartCountdownMachine();
            machine.Begin(helpOpenedAtShiftStart: false);

            ShiftStartCountdownSnapshot afterSpike = machine.Advance(2.0f);

            Assert.That(afterSpike.SceneElapsedSeconds, Is.EqualTo(machine.Config.MaxStepDeltaSeconds).Within(Tolerance));
            Assert.That(afterSpike.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(afterSpike.IsOverlayVisible, Is.False);
            Assert.That(afterSpike.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(afterSpike.HasShiftStarted, Is.False);
        }

        [Test]
        public void BeginWithHelp_NeverShowsCountdownWhileWaitingForHelp_AndStartsImmediatelyIfClosedAfterOneSecond()
        {
            var machine = new ShiftStartCountdownMachine();
            ShiftStartCountdownSnapshot initial = machine.Begin(helpOpenedAtShiftStart: true);
            Assert.That(initial.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(initial.IsOverlayVisible, Is.False);

            ShiftStartCountdownSnapshot whileHelpOpen = AdvanceInSteps(machine, 25, 0.10f);
            Assert.That(whileHelpOpen.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(whileHelpOpen.IsOverlayVisible, Is.False);
            Assert.That(whileHelpOpen.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(whileHelpOpen.HasShiftStarted, Is.False);
            Assert.That(whileHelpOpen.SceneElapsedSeconds, Is.EqualTo(2.5f).Within(Tolerance));

            ShiftStartCountdownSnapshot afterClose = machine.NotifyHelpClosed();
            Assert.That(afterClose.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(afterClose.IsOverlayVisible, Is.True);
            Assert.That(afterClose.DisplayText, Is.EqualTo("3"));
            Assert.That(afterClose.HasShiftStarted, Is.False);
        }

        [Test]
        public void BeginWithHelp_WhenClosedBeforeOneSecond_WaitsRemainingDelayBeforeShowingThree()
        {
            var machine = new ShiftStartCountdownMachine();
            machine.Begin(helpOpenedAtShiftStart: true);

            AdvanceInSteps(machine, 3, 0.10f);
            ShiftStartCountdownSnapshot afterEarlyClose = machine.NotifyHelpClosed();

            Assert.That(afterEarlyClose.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(afterEarlyClose.IsOverlayVisible, Is.False);
            Assert.That(afterEarlyClose.DisplayText, Is.EqualTo(string.Empty));

            ShiftStartCountdownSnapshot atZeroPointNine = AdvanceInSteps(machine, 6, 0.10f);
            Assert.That(atZeroPointNine.Phase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(atZeroPointNine.IsOverlayVisible, Is.False);

            ShiftStartCountdownSnapshot atOneSecond = machine.Advance(0.10f);
            Assert.That(atOneSecond.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(atOneSecond.IsOverlayVisible, Is.True);
            Assert.That(atOneSecond.DisplayText, Is.EqualTo("3"));
        }

        [Test]
        public void FullSequence_TransitionsThreeTwoOneGoCompleted_AndFiresShiftStartedOnceOnGo()
        {
            var machine = new ShiftStartCountdownMachine();
            int shiftStartedCount = 0;
            machine.ShiftStarted += () => shiftStartedCount++;

            var observedLabels = new List<string>();
            machine.Begin(helpOpenedAtShiftStart: false);

            // 1.0 s de espera inicial -> entra en "3"
            ShiftStartCountdownSnapshot snap = AdvanceInSteps(machine, 10, 0.10f);
            observedLabels.Add(snap.DisplayText);
            Assert.That(snap.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(snap.HasShiftStarted, Is.False);
            Assert.That(shiftStartedCount, Is.EqualTo(0));

            // 1.0 s -> entra en "2"
            snap = AdvanceInSteps(machine, 10, 0.10f);
            observedLabels.Add(snap.DisplayText);
            Assert.That(snap.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(snap.HasShiftStarted, Is.False);
            Assert.That(shiftStartedCount, Is.EqualTo(0));

            // 1.0 s -> entra en "1"
            snap = AdvanceInSteps(machine, 10, 0.10f);
            observedLabels.Add(snap.DisplayText);
            Assert.That(snap.Phase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(snap.HasShiftStarted, Is.False);
            Assert.That(shiftStartedCount, Is.EqualTo(0));

            // 1.0 s -> entra en "¡YA!" y dispara ShiftStarted una única vez
            snap = AdvanceInSteps(machine, 10, 0.10f);
            observedLabels.Add(snap.DisplayText);
            Assert.That(snap.Phase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(snap.IsGoStep, Is.True);
            Assert.That(snap.IsOverlayVisible, Is.True);
            Assert.That(snap.HasShiftStarted, Is.True);
            Assert.That(shiftStartedCount, Is.EqualTo(1));

            // 0.80 s -> completa
            snap = AdvanceInSteps(machine, 8, 0.10f);
            Assert.That(snap.Phase, Is.EqualTo(ShiftStartCountdownPhase.Completed));
            Assert.That(snap.IsOverlayVisible, Is.False);
            Assert.That(snap.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(snap.HasShiftStarted, Is.True);
            Assert.That(shiftStartedCount, Is.EqualTo(1));

            Assert.That(observedLabels, Is.EqualTo(new[] { "3", "2", "1", "¡YA!" }));
        }

        [Test]
        public void ForceComplete_SetsCompleted_HidesOverlay_AndStartsShiftOnce()
        {
            var machine = new ShiftStartCountdownMachine();
            int shiftStartedCount = 0;
            machine.ShiftStarted += () => shiftStartedCount++;

            machine.Begin(helpOpenedAtShiftStart: false);

            ShiftStartCountdownSnapshot forced = machine.ForceComplete();
            Assert.That(forced.Phase, Is.EqualTo(ShiftStartCountdownPhase.Completed));
            Assert.That(forced.IsOverlayVisible, Is.False);
            Assert.That(forced.DisplayText, Is.EqualTo(string.Empty));
            Assert.That(forced.HasShiftStarted, Is.True);
            Assert.That(shiftStartedCount, Is.EqualTo(1));

            ShiftStartCountdownSnapshot forcedAgain = machine.ForceComplete();
            Assert.That(forcedAgain.Phase, Is.EqualTo(ShiftStartCountdownPhase.Completed));
            Assert.That(shiftStartedCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CountdownAnimationEvaluator_FollowsExpectedEntryOvershootPulseAndExitCurve(bool isGoStep)
        {
            CountdownVisualState atStart = CountdownAnimationEvaluator.Evaluate(0.0f, isGoStep);
            Assert.That(atStart.Scale, Is.LessThan(0.5f));
            Assert.That(atStart.Alpha, Is.EqualTo(0.0f).Within(Tolerance));

            float maxEntryScale = 0.0f;
            for (int i = 0; i <= 38; i++)
            {
                float t = i / 100.0f;
                CountdownVisualState state = CountdownAnimationEvaluator.Evaluate(t, isGoStep);
                if (state.Scale > maxEntryScale)
                {
                    maxEntryScale = state.Scale;
                }
            }

            Assert.That(maxEntryScale, Is.GreaterThan(1.15f));

            CountdownVisualState atEntryEnd = CountdownAnimationEvaluator.Evaluate(0.38f, isGoStep);
            Assert.That(atEntryEnd.Scale, Is.EqualTo(1.0f).Within(Tolerance));
            Assert.That(atEntryEnd.Alpha, Is.EqualTo(1.0f).Within(Tolerance));

            float minPulseScale = float.MaxValue;
            float maxPulseScale = float.MinValue;
            for (int i = 38; i <= 78; i++)
            {
                float t = i / 100.0f;
                CountdownVisualState pulseState = CountdownAnimationEvaluator.Evaluate(t, isGoStep);
                Assert.That(pulseState.Alpha, Is.EqualTo(1.0f).Within(Tolerance));
                if (pulseState.Scale < minPulseScale)
                {
                    minPulseScale = pulseState.Scale;
                }

                if (pulseState.Scale > maxPulseScale)
                {
                    maxPulseScale = pulseState.Scale;
                }
            }

            Assert.That(maxPulseScale, Is.GreaterThan(1.03f));
            Assert.That(minPulseScale, Is.LessThan(0.97f));

            CountdownVisualState atEnd = CountdownAnimationEvaluator.Evaluate(1.0f, isGoStep);
            Assert.That(atEnd.Alpha, Is.EqualTo(0.0f).Within(Tolerance));
        }
    }
}
