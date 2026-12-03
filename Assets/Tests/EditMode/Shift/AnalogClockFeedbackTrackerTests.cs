using CampusBusDriver.Core.Shift;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    /// <summary>
    /// Verifica las transiciones horarias, el aviso de última hora y la animación pura en <see cref="AnalogClockFeedbackTracker"/>.
    /// </summary>
    [TestFixture]
    public sealed class AnalogClockFeedbackTrackerTests
    {
        private const float FloatTolerance = 1e-5f;

        private static ShiftSchedule DefaultSchedule =>
            new ShiftSchedule(new GameTime(9, 0), new GameTime(12, 0));

        [Test]
        public void EvaluateTransition_InitialCallAtStart_DoesNotTriggerAnyEffect()
        {
            var tracker = new AnalogClockFeedbackTracker();

            AnalogClockEffectKind effect = tracker.EvaluateTransition(DefaultSchedule, 0.0, isShiftRunning: true);

            Assert.That(effect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(tracker.IsPlaying, Is.False);
            Assert.That(tracker.CurrentState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(tracker.CurrentState.Scale, Is.EqualTo(1f).Within(FloatTolerance));
            Assert.That(tracker.CurrentState.RotationOffsetDegrees, Is.EqualTo(0f).Within(FloatTolerance));
        }

        [Test]
        public void EvaluateTransition_CrossingTenOClock_TriggersHourlyPulseAndReturnsToIdle()
        {
            var tracker = new AnalogClockFeedbackTracker();
            tracker.EvaluateTransition(DefaultSchedule, 0.0, isShiftRunning: true);
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 59.5, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));

            AnalogClockEffectKind effect = tracker.EvaluateTransition(DefaultSchedule, 60.0, isShiftRunning: true);

            Assert.That(effect, Is.EqualTo(AnalogClockEffectKind.HourlyPulse));
            Assert.That(tracker.IsPlaying, Is.True);

            AnalogClockEffectState midState = tracker.Advance(AnalogClockFeedbackTracker.DefaultPulseDurationSeconds * 0.5f);
            Assert.That(midState.IsPlaying, Is.True);
            Assert.That(midState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.HourlyPulse));
            Assert.That(midState.Scale, Is.GreaterThan(1f));
            Assert.That(midState.RotationOffsetDegrees, Is.EqualTo(0f).Within(FloatTolerance));

            AnalogClockEffectState endState = tracker.Advance(AnalogClockFeedbackTracker.DefaultPulseDurationSeconds);
            Assert.That(endState.IsPlaying, Is.False);
            Assert.That(endState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(endState.Scale, Is.EqualTo(1f).Within(FloatTolerance));
            Assert.That(endState.RotationOffsetDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(tracker.IsPlaying, Is.False);
        }

        [Test]
        public void EvaluateTransition_CrossingElevenOClock_TriggersFinalHourWiggleOnceWithOscillation()
        {
            var tracker = new AnalogClockFeedbackTracker();
            tracker.EvaluateTransition(DefaultSchedule, 0.0, isShiftRunning: true);
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 60.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.HourlyPulse));
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 119.5, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));

            AnalogClockEffectKind effect = tracker.EvaluateTransition(DefaultSchedule, 120.0, isShiftRunning: true);

            Assert.That(effect, Is.EqualTo(AnalogClockEffectKind.FinalHourWiggle));
            Assert.That(tracker.IsPlaying, Is.True);

            // No vuelve a dispararse tras cruzar el umbral de última hora.
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 125.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 150.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));

            bool sawPositiveRotation = false;
            bool sawNegativeRotation = false;
            const float stepSeconds = 0.05f;
            float elapsed = 0f;
            while (elapsed < AnalogClockFeedbackTracker.DefaultWiggleDurationSeconds)
            {
                AnalogClockEffectState state = tracker.Advance(stepSeconds);
                elapsed += stepSeconds;

                if (state.IsPlaying)
                {
                    if (state.RotationOffsetDegrees > 0f)
                    {
                        sawPositiveRotation = true;
                    }
                    else if (state.RotationOffsetDegrees < 0f)
                    {
                        sawNegativeRotation = true;
                    }
                }
            }

            Assert.That(sawPositiveRotation, Is.True);
            Assert.That(sawNegativeRotation, Is.True);

            AnalogClockEffectState finalState = tracker.Advance(stepSeconds);
            Assert.That(finalState.IsPlaying, Is.False);
            Assert.That(finalState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(finalState.RotationOffsetDegrees, Is.EqualTo(0f).Within(FloatTolerance));
            Assert.That(finalState.Scale, Is.EqualTo(1f).Within(FloatTolerance));
            Assert.That(tracker.IsPlaying, Is.False);
        }

        [Test]
        public void EvaluateTransition_ReachingShiftEndAtTwelveOClock_DoesNotTriggerEffect()
        {
            var tracker = new AnalogClockFeedbackTracker();
            tracker.EvaluateTransition(DefaultSchedule, 0.0, isShiftRunning: true);
            tracker.EvaluateTransition(DefaultSchedule, 60.0, isShiftRunning: true);
            tracker.EvaluateTransition(DefaultSchedule, 120.0, isShiftRunning: true);

            AnalogClockEffectKind endEffect = tracker.EvaluateTransition(DefaultSchedule, 180.0, isShiftRunning: true);

            Assert.That(endEffect, Is.EqualTo(AnalogClockEffectKind.None));
        }

        [Test]
        public void EvaluateTransition_ShortShiftAtOrUnderSixtyMinutes_DoesNotTriggerFalsePositives()
        {
            var oneHourSchedule = new ShiftSchedule(new GameTime(9, 0), new GameTime(10, 0));
            var oneHourTracker = new AnalogClockFeedbackTracker();

            Assert.That(oneHourTracker.EvaluateTransition(oneHourSchedule, 0.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(oneHourTracker.EvaluateTransition(oneHourSchedule, 30.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(oneHourTracker.EvaluateTransition(oneHourSchedule, 60.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(oneHourTracker.IsPlaying, Is.False);

            var shortSchedule = new ShiftSchedule(new GameTime(9, 0), new GameTime(9, 45));
            var shortTracker = new AnalogClockFeedbackTracker();

            Assert.That(shortTracker.EvaluateTransition(shortSchedule, 0.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(shortTracker.EvaluateTransition(shortSchedule, 20.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(shortTracker.EvaluateTransition(shortSchedule, 45.0, isShiftRunning: true), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(shortTracker.IsPlaying, Is.False);
        }

        [Test]
        public void EvaluateTransition_WhenShiftIsPaused_DoesNotTriggerEffects()
        {
            var tracker = new AnalogClockFeedbackTracker();
            tracker.EvaluateTransition(DefaultSchedule, 0.0, isShiftRunning: true);

            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 60.0, isShiftRunning: false), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(tracker.EvaluateTransition(DefaultSchedule, 120.0, isShiftRunning: false), Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(tracker.IsPlaying, Is.False);
        }
    }
}
