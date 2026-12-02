using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Horn
{
    /// <summary>
    /// Verifica el enfriamiento del claxon y su mejora por niveles (JUG-03, ECO-10, ECO-13).
    /// </summary>
    [TestFixture]
    public sealed class HornCooldownTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void InitialState_IsReadyWithFullProgress()
        {
            var horn = new HornCooldown(HornTuning.Default);

            Assert.That(horn.IsReady, Is.True);
            Assert.That(horn.RemainingCooldownSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(horn.CooldownDurationSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(horn.CooldownProgress, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(horn.HornLevel, Is.EqualTo(0));
            Assert.That(horn.Snapshot.IsReady, Is.True);
            Assert.That(horn.Snapshot.CooldownProgress, Is.EqualTo(1.0).Within(Tolerance));
        }

        [Test]
        public void TryHonk_SucceedsOnce_FiresEvents_AndBlocksRepeatedCallsDuringCooldown()
        {
            var horn = new HornCooldown(HornTuning.Default);
            int honkCount = 0;
            var states = new List<HornSnapshot>();

            horn.Honked += () => honkCount++;
            horn.StateChanged += snapshot => states.Add(snapshot);

            bool firstAttempt = horn.TryHonk();
            bool secondAttempt = horn.TryHonk();

            Assert.That(firstAttempt, Is.True);
            Assert.That(secondAttempt, Is.False);
            Assert.That(honkCount, Is.EqualTo(1));
            Assert.That(states, Has.Count.EqualTo(1));
            Assert.That(horn.IsReady, Is.False);
            Assert.That(horn.RemainingCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(horn.CooldownProgress, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void Advance_ReducesRemainingCooldownAndUpdatesProgressFromZeroToOne()
        {
            var horn = new HornCooldown(HornTuning.Default);
            var states = new List<HornSnapshot>();
            horn.StateChanged += snapshot => states.Add(snapshot);

            Assert.That(horn.TryHonk(), Is.True);
            Assert.That(horn.CooldownProgress, Is.EqualTo(0.0).Within(Tolerance));

            horn.Advance(15.0);
            Assert.That(horn.IsReady, Is.False);
            Assert.That(horn.RemainingCooldownSeconds, Is.EqualTo(15.0).Within(Tolerance));
            Assert.That(horn.CooldownProgress, Is.EqualTo(0.5).Within(Tolerance));

            horn.Advance(15.0);
            Assert.That(horn.IsReady, Is.True);
            Assert.That(horn.RemainingCooldownSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(horn.CooldownProgress, Is.EqualTo(1.0).Within(Tolerance));

            int countWhenReady = states.Count;
            horn.Advance(1.0);
            Assert.That(states, Has.Count.EqualTo(countWhenReady));

            Assert.That(horn.TryHonk(), Is.True);
        }

        [Test]
        public void HornLevel_ReducesCooldownAndClampsAtMinCooldownSeconds()
        {
            var level3 = new HornCooldown(HornTuning.Default, hornLevel: 3);
            Assert.That(level3.HornLevel, Is.EqualTo(3));
            Assert.That(level3.CooldownDurationSeconds, Is.EqualTo(21.0).Within(Tolerance));

            var level5 = new HornCooldown(HornTuning.Default, hornLevel: 5);
            Assert.That(level5.HornLevel, Is.EqualTo(5));
            Assert.That(level5.CooldownDurationSeconds, Is.EqualTo(15.0).Within(Tolerance));

            var highReductionTuning = new HornTuning(
                baseCooldownSeconds: 30.0,
                cooldownReductionPerLevel: 8.0,
                minCooldownSeconds: 10.0,
                maxHornUpgradeLevel: 5);

            var floored = new HornCooldown(highReductionTuning, hornLevel: 4);
            Assert.That(floored.CooldownDurationSeconds, Is.EqualTo(10.0).Within(Tolerance));

            var clampedNegative = new HornCooldown(HornTuning.Default, hornLevel: -2);
            Assert.That(clampedNegative.HornLevel, Is.EqualTo(0));
            Assert.That(clampedNegative.CooldownDurationSeconds, Is.EqualTo(30.0).Within(Tolerance));

            var clampedAboveMax = new HornCooldown(HornTuning.Default, hornLevel: 99);
            Assert.That(clampedAboveMax.HornLevel, Is.EqualTo(5));
            Assert.That(clampedAboveMax.CooldownDurationSeconds, Is.EqualTo(15.0).Within(Tolerance));
        }

        [Test]
        public void Reset_RestoresReadyStateAndEmitsStateChangedOnlyIfNeeded()
        {
            var horn = new HornCooldown(HornTuning.Default);
            int stateChanges = 0;
            horn.StateChanged += _ => stateChanges++;

            horn.Reset();
            Assert.That(stateChanges, Is.EqualTo(0));

            Assert.That(horn.TryHonk(), Is.True);
            Assert.That(horn.IsReady, Is.False);
            Assert.That(stateChanges, Is.EqualTo(1));

            horn.Reset();
            Assert.That(horn.IsReady, Is.True);
            Assert.That(horn.RemainingCooldownSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(horn.CooldownProgress, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(stateChanges, Is.EqualTo(2));

            Assert.That(horn.TryHonk(), Is.True);
        }

        [Test]
        public void Advance_WithInvalidDelta_ThrowsArgumentOutOfRangeException()
        {
            var horn = new HornCooldown(HornTuning.Default);

            Assert.Throws<ArgumentOutOfRangeException>(() => horn.Advance(-0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => horn.Advance(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => horn.Advance(double.PositiveInfinity));
        }
    }
}
