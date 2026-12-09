using CampusBusDriver.Core.Shift;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Shift
{
    [TestFixture]
    public class SpeedLimitComplianceTrackerTests
    {
        [Test]
        public void Evaluate_AppliesTwoKmhToleranceMargin()
        {
            var tracker = new SpeedLimitComplianceTracker();

            Assert.That(SpeedLimitComplianceTracker.DefaultToleranceKmh, Is.EqualTo(2.0));
            Assert.That(tracker.ToleranceKmh, Is.EqualTo(2.0));
            Assert.That(tracker.DropGraceSeconds, Is.EqualTo(3.5));

            // 52.0 km/h en zona de 50 km/h está dentro del margen +2 km/h
            Assert.That(tracker.Evaluate(52.0, 50.0, 0.1), Is.False);
            Assert.That(tracker.IsExceedingLimit, Is.False);

            // 52.5 km/h en zona de 50 km/h supera el margen y marca exceso
            Assert.That(tracker.Evaluate(52.5, 50.0, 0.1), Is.True);
            Assert.That(tracker.IsExceedingLimit, Is.True);
        }

        [Test]
        public void Evaluate_GrantsThreePointFiveSecondsGrace_WhenLimitDropsFrom80To40()
        {
            var tracker = new SpeedLimitComplianceTracker();

            // Circulando a 78 km/h en zona de 80 km/h (sin exceso)
            Assert.That(tracker.Evaluate(78.0, 80.0, 0.1), Is.False);
            Assert.That(tracker.IsInGraceWindow, Is.False);

            // Baja el límite a 40 km/h: al instante (delta = 0.0 s) entra en gracia de 3.5 s y no marca exceso
            Assert.That(tracker.Evaluate(78.0, 40.0, 0.0), Is.False);
            Assert.That(tracker.IsInGraceWindow, Is.True);

            // A los 3.4 s (acumulados) sigue en gracia sin marcar exceso
            Assert.That(tracker.Evaluate(78.0, 40.0, 3.4), Is.False);
            Assert.That(tracker.IsInGraceWindow, Is.True);

            // Al cumplirse/superar 3.5 s (+0.15 s para evitar borde IEEE-754), expira la gracia y sí marca exceso
            Assert.That(tracker.Evaluate(78.0, 40.0, 0.15), Is.True);
            Assert.That(tracker.IsInGraceWindow, Is.False);
            Assert.That(tracker.IsExceedingLimit, Is.True);
        }

        [Test]
        public void Evaluate_CancelsGraceEarly_WhenDriverSlowsBelowEffectiveLimitPlusTolerance()
        {
            var tracker = new SpeedLimitComplianceTracker();

            Assert.That(tracker.Evaluate(78.0, 80.0, 0.1), Is.False);

            // Entra en gracia al bajar a 40 km/h
            Assert.That(tracker.Evaluate(78.0, 40.0, 0.5), Is.False);
            Assert.That(tracker.IsInGraceWindow, Is.True);

            // El conductor reduce a 41.5 km/h (<= 40 + 2 = 42.0 km/h) antes de terminar la gracia -> cancelación anticipada
            Assert.That(tracker.Evaluate(41.5, 40.0, 0.5), Is.False);
            Assert.That(tracker.IsInGraceWindow, Is.False);

            // Si vuelve a acelerar a 50.0 km/h en zona de 40 km/h, ya no hay gracia y marca exceso de inmediato
            Assert.That(tracker.Evaluate(50.0, 40.0, 0.1), Is.True);
            Assert.That(tracker.IsInGraceWindow, Is.False);
            Assert.That(tracker.IsExceedingLimit, Is.True);
        }
    }
}
