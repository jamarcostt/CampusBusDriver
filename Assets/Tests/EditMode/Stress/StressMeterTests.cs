using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Tuning;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Stress
{
    /// <summary>
    /// Verifica las reglas del medidor de estrés (EST-01, EST-02, EST-03, EST-05, EST-06, EST-07, ECO-13).
    /// </summary>
    [TestFixture]
    public sealed class StressMeterTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void InitialState_StartsAtZeroGreenAndZeroRedZoneSeconds()
        {
            var meter = new StressMeter(StressTuning.Default);

            Assert.That(meter.Value, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Normalized, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Green));
            Assert.That(meter.RedZoneSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.ComfortLevel, Is.EqualTo(0));
            Assert.That(meter.Snapshot.Value, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Snapshot.Normalized, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Snapshot.Zone, Is.EqualTo(StressThresholdZone.Green));
            Assert.That(meter.Snapshot.RedZoneSeconds, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void Value_IsClampedBetweenMinAndMax()
        {
            var meter = new StressMeter(StressTuning.Default);

            meter.ApplyGoodStop();
            Assert.That(meter.Value, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Normalized, Is.EqualTo(0.0).Within(Tolerance));

            meter.ApplyPedestrianRunOver();
            meter.ApplyPedestrianRunOver();
            meter.ApplyPedestrianRunOver();
            meter.ApplyPedestrianRunOver();
            Assert.That(meter.Value, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(meter.Normalized, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Red));
        }

        [Test]
        public void ThresholdZones_FollowSpecificationBoundaries()
        {
            var meter = new StressMeter(StressTuning.Default);

            meter.ApplyIncrease(49.99);
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Green));

            meter.ApplyIncrease(0.01);
            Assert.That(meter.Value, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Yellow));

            meter.ApplyIncrease(29.99);
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Yellow));

            meter.ApplyIncrease(0.01);
            Assert.That(meter.Value, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Red));

            meter.ApplyIncrease(20.0);
            Assert.That(meter.Value, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Red));
        }

        [Test]
        public void StressIncreases_ApplyExactSpecificationDeltasWithoutComfort()
        {
            var meter = new StressMeter(StressTuning.Default);

            meter.ApplyHorn();
            Assert.That(meter.Value, Is.EqualTo(4.0).Within(Tolerance));

            meter.ApplyCollision();
            Assert.That(meter.Value, Is.EqualTo(14.0).Within(Tolerance));

            meter.ApplyPedestrianRunOver();
            Assert.That(meter.Value, Is.EqualTo(44.0).Within(Tolerance));

            meter.Advance(2.0, isSpeeding: true);
            Assert.That(meter.Value, Is.EqualTo(45.6).Within(Tolerance));
        }

        [Test]
        public void ComfortUpgrade_ReducesIncreasesTenPercentPerLevelUpToFiftyPercent_AndDoesNotReduceDecreases()
        {
            var level1 = new StressMeter(StressTuning.Default, comfortLevel: 1);
            level1.ApplyHorn();
            Assert.That(level1.Value, Is.EqualTo(3.6).Within(Tolerance));
            level1.ApplyCollision();
            Assert.That(level1.Value, Is.EqualTo(12.6).Within(Tolerance));
            level1.ApplyPedestrianRunOver();
            Assert.That(level1.Value, Is.EqualTo(39.6).Within(Tolerance));
            level1.Advance(2.0, isSpeeding: true);
            Assert.That(level1.Value, Is.EqualTo(41.04).Within(Tolerance));

            var level5 = new StressMeter(StressTuning.Default, comfortLevel: 5);
            level5.ApplyHorn();
            Assert.That(level5.Value, Is.EqualTo(2.0).Within(Tolerance));
            level5.ApplyCollision();
            Assert.That(level5.Value, Is.EqualTo(7.0).Within(Tolerance));
            level5.ApplyPedestrianRunOver();
            Assert.That(level5.Value, Is.EqualTo(22.0).Within(Tolerance));
            level5.Advance(2.0, isSpeeding: true);
            Assert.That(level5.Value, Is.EqualTo(22.8).Within(Tolerance));

            // Las bajadas no deben verse afectadas por la mejora de Comodidad.
            level5.ApplyGoodStop();
            Assert.That(level5.Value, Is.EqualTo(12.8).Within(Tolerance));

            level5.Advance(4.0, isSpeeding: false);
            Assert.That(level5.Value, Is.EqualTo(10.4).Within(Tolerance));
        }

        [Test]
        public void ComfortLevel_IsClampedToValidRange()
        {
            var belowZero = new StressMeter(StressTuning.Default, comfortLevel: -3);
            Assert.That(belowZero.ComfortLevel, Is.EqualTo(0));
            belowZero.ApplyHorn();
            Assert.That(belowZero.Value, Is.EqualTo(4.0).Within(Tolerance));

            var aboveMax = new StressMeter(StressTuning.Default, comfortLevel: 99);
            Assert.That(aboveMax.ComfortLevel, Is.EqualTo(5));
            aboveMax.ApplyHorn();
            Assert.That(aboveMax.Value, Is.EqualTo(2.0).Within(Tolerance));
        }

        [Test]
        public void StressDecreases_ApplyGoodStopAndCleanTime_SkippingCleanTimeImmediatelyAfterIncrease()
        {
            var meter = new StressMeter(StressTuning.Default);

            meter.ApplyCollision();
            Assert.That(meter.Value, Is.EqualTo(10.0).Within(Tolerance));

            // El paso inmediato tras una subida no aplica bajada por tiempo limpio.
            meter.Advance(2.0, isSpeeding: false);
            Assert.That(meter.Value, Is.EqualTo(10.0).Within(Tolerance));

            // El siguiente paso limpio si reduce -0.6/s.
            meter.Advance(4.0, isSpeeding: false);
            Assert.That(meter.Value, Is.EqualTo(7.6).Within(Tolerance));

            // Parada bien hecha reduce -10.
            meter.ApplyGoodStop();
            Assert.That(meter.Value, Is.EqualTo(0.0).Within(Tolerance));
        }

        [Test]
        public void CleanTimeReduction_IsAlsoBlockedWhenIncreaseOccurredAtMaxStress()
        {
            var meter = new StressMeter(StressTuning.Default);
            meter.ApplyIncrease(100.0);
            meter.ApplyHorn();

            meter.Advance(2.0, isSpeeding: false);
            Assert.That(meter.Value, Is.EqualTo(100.0).Within(Tolerance));

            meter.Advance(2.0, isSpeeding: false);
            Assert.That(meter.Value, Is.EqualTo(98.8).Within(Tolerance));
        }

        [Test]
        public void RedZoneSeconds_AccumulatesInRealSecondsWhileInRedZone()
        {
            var meter = new StressMeter(StressTuning.Default);

            meter.ApplyIncrease(79.0);
            meter.Advance(3.0, isSpeeding: false);
            Assert.That(meter.RedZoneSeconds, Is.EqualTo(0.0).Within(Tolerance));

            // Entra en zona roja durante este paso por exceso de velocidad.
            meter.Advance(5.0, isSpeeding: true);
            Assert.That(meter.Value, Is.GreaterThanOrEqualTo(80.0));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Red));
            Assert.That(meter.RedZoneSeconds, Is.EqualTo(5.0).Within(Tolerance));

            // Continua acumulando mientras permanece en zona roja.
            meter.Advance(2.5, isSpeeding: false);
            Assert.That(meter.RedZoneSeconds, Is.EqualTo(7.5).Within(Tolerance));
        }

        [Test]
        public void ReactiveEvents_AndReset_WorkAsExpected()
        {
            var meter = new StressMeter(StressTuning.Default);
            var snapshots = new List<StressSnapshot>();
            var zones = new List<StressThresholdZone>();

            meter.StressChanged += snapshot => snapshots.Add(snapshot);
            meter.ZoneChanged += zone => zones.Add(zone);

            // Sin cambio real no debe disparar eventos.
            meter.ApplyGoodStop();
            meter.Advance(0.0, isSpeeding: false);
            Assert.That(snapshots, Is.Empty);
            Assert.That(zones, Is.Empty);

            meter.ApplyIncrease(50.0);
            meter.ApplyIncrease(30.0);
            meter.Advance(1.5, isSpeeding: true);

            Assert.That(snapshots, Has.Count.EqualTo(3));
            Assert.That(zones, Is.EqualTo(new[] { StressThresholdZone.Yellow, StressThresholdZone.Red }));
            Assert.That(snapshots[2].RedZoneSeconds, Is.EqualTo(1.5).Within(Tolerance));

            meter.Reset();

            Assert.That(meter.Value, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.RedZoneSeconds, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(meter.Zone, Is.EqualTo(StressThresholdZone.Green));
            Assert.That(snapshots, Has.Count.EqualTo(4));
            Assert.That(zones, Is.EqualTo(new[]
            {
                StressThresholdZone.Yellow,
                StressThresholdZone.Red,
                StressThresholdZone.Green
            }));

            // Tras Reset, no debe quedar bloqueado el tiempo limpio del estado previo.
            meter.ApplyIncrease(10.0);
            meter.Reset();
            meter.ApplyIncrease(10.0);
            meter.Advance(2.0, isSpeeding: false);
            Assert.That(meter.Value, Is.EqualTo(10.0).Within(Tolerance));
        }

        [Test]
        public void InvalidInputs_ThrowArgumentOutOfRangeException()
        {
            var meter = new StressMeter(StressTuning.Default);

            Assert.Throws<ArgumentOutOfRangeException>(() => meter.ApplyIncrease(-0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => meter.ApplyIncrease(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => meter.ApplyIncrease(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => meter.Advance(-0.1, isSpeeding: false));
            Assert.Throws<ArgumentOutOfRangeException>(() => meter.Advance(double.NaN, isSpeeding: false));
        }
    }
}
