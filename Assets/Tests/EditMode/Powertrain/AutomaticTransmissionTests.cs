using System;
using NUnit.Framework;
using CampusBusDriver.Core.Powertrain;

namespace CampusBusDriver.Tests.EditMode.Powertrain
{
    [TestFixture]
    public class AutomaticTransmissionTests
    {
        private AutomaticTransmission _transmission;

        [SetUp]
        public void SetUp()
        {
            _transmission = new AutomaticTransmission(TransmissionTuning.Default);
        }

        [Test]
        public void Transmission_AtStandstill_StartsAtIdleRpmInNeutralAndDrive()
        {
            // En Neutral y ruedas paradas (0 RPM): debe marcar ralentí (800 RPM)
            _transmission.Update(0.1f, 0f);
            Assert.That(_transmission.CurrentMode, Is.EqualTo(TransmissionMode.Neutral));
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(0));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("N"));
            Assert.That(_transmission.CurrentRpm, Is.EqualTo(800f));
            Assert.That(_transmission.IdleRpm, Is.EqualTo(800f));
            Assert.That(_transmission.MaxRpm, Is.EqualTo(2500f));

            // Al conmutar a Drive con ruedas paradas: debe empezar en D1 con ralentí (800 RPM)
            _transmission.SetMode(TransmissionMode.Drive);
            _transmission.Update(0.1f, 0f);
            Assert.That(_transmission.CurrentMode, Is.EqualTo(TransmissionMode.Drive));
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(1));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("D1"));
            Assert.That(_transmission.CurrentRpm, Is.EqualTo(800f));
        }

        [Test]
        public void Transmission_AcceleratingAboveUpshiftThreshold_ShiftsToNextGear()
        {
            _transmission.SetMode(TransmissionMode.Drive);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(1));

            // En D1 (ratio 3.4, diff 4.5 -> total 15.3)
            // Para superar 2200 RPM se necesitan > 143.8 RPM de rueda (ej. 150 RPM -> 2295 RPM)
            float highWheelRpm = 150f;
            _transmission.Update(0.05f, highWheelRpm);

            // Debe haber iniciado el cambio hacia D2 (IsShifting = true)
            Assert.That(_transmission.IsShifting, Is.True);
            Assert.That(_transmission.TargetGearIndex, Is.EqualTo(2));
            Assert.That(_transmission.ShiftTimer, Is.GreaterThan(0f));

            // Durante la transición, entrega par continuo con ShiftPowerRetention (65%)
            float expectedShiftingTorque = 100f * 3.4f * 4.5f * 0.9f * 0.65f;
            Assert.That(_transmission.GetEffectiveTorque(100f), Is.EqualTo(expectedShiftingTorque).Within(0.01f));

            // Transcurrido el ShiftDuration (0.20s), la marcha se consolida en D2
            _transmission.Update(0.20f, highWheelRpm);
            Assert.That(_transmission.IsShifting, Is.False);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(2));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("D2"));
            Assert.That(_transmission.CooldownTimer, Is.EqualTo(1.5f).Within(0.01f));

            // En D2 con 150 RPM de rueda (ratio 2.1, diff 4.5 -> 9.45): RPM cae a 1417.5 RPM
            Assert.That(_transmission.CurrentRpm, Is.EqualTo(150f * 2.1f * 4.5f).Within(0.1f));
        }

        [Test]
        public void Transmission_BrakingBelowDownshiftThreshold_ReducesGear()
        {
            _transmission.SetMode(TransmissionMode.Drive);

            // Acelerar a D2
            _transmission.Update(0.05f, 150f);
            _transmission.Update(0.25f, 150f);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(2));

            // Esperar a que expire el tiempo de enfriamiento (1.5s)
            _transmission.Update(1.6f, 150f);
            Assert.That(_transmission.CooldownTimer, Is.EqualTo(0f));

            // Reducir velocidad de ruedas a 90 RPM (en D2: 90 * 9.45 = 850.5 RPM, por debajo de 1000 RPM)
            float lowWheelRpm = 90f;
            _transmission.Update(0.05f, lowWheelRpm);

            // Inicia reducción a D1
            Assert.That(_transmission.IsShifting, Is.True);
            Assert.That(_transmission.TargetGearIndex, Is.EqualTo(1));

            // Consolidar cambio tras ShiftDuration (0.20s)
            _transmission.Update(0.20f, lowWheelRpm);
            Assert.That(_transmission.IsShifting, Is.False);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(1));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("D1"));
        }

        [Test]
        public void Transmission_ReverseGearAndTorqueMultiplication_CalculatedCorrectly()
        {
            // Conmutar a Reversa
            _transmission.SetMode(TransmissionMode.Reverse);
            Assert.That(_transmission.CurrentMode, Is.EqualTo(TransmissionMode.Reverse));
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(-1));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("R"));

            // En parada: RPM en ralentí (800)
            _transmission.Update(0.1f, 0f);
            Assert.That(_transmission.CurrentRpm, Is.EqualTo(800f));

            // Ruedas girando en reversa a 100 RPM (ratio reversa 3.2, diff 4.5 -> total 14.4 -> 1440 RPM)
            _transmission.Update(0.1f, -100f);
            Assert.That(_transmission.CurrentRpm, Is.EqualTo(1440f).Within(0.1f));

            // Torque efectivo en reversa: engineTorque * 3.2 * 4.5 * 0.9 = engineTorque * 12.96
            float reverseEffectiveTorque = _transmission.GetEffectiveTorque(100f);
            Assert.That(reverseEffectiveTorque, Is.EqualTo(100f * 3.2f * 4.5f * 0.9f).Within(0.01f));

            // Torque efectivo en 1ª marcha: engineTorque * 3.4 * 4.5 * 0.9 = engineTorque * 13.77
            _transmission.SetMode(TransmissionMode.Drive);
            float d1EffectiveTorque = _transmission.GetEffectiveTorque(100f);
            Assert.That(d1EffectiveTorque, Is.EqualTo(100f * 3.4f * 4.5f * 0.9f).Within(0.01f));

            // En Neutral el torque es 0
            _transmission.SetMode(TransmissionMode.Neutral);
            Assert.That(_transmission.GetEffectiveTorque(100f), Is.EqualTo(0f));
        }

        [Test]
        public void TransmissionTuning_DefaultValuesAndGearRatios_CalculatedCorrectly()
        {
            var tuning = TransmissionTuning.Default;
            Assert.That(tuning.ReverseRatio, Is.EqualTo(3.2f));
            Assert.That(tuning.DifferentialRatio, Is.EqualTo(4.5f));
            Assert.That(tuning.IdleRpm, Is.EqualTo(800f));
            Assert.That(tuning.MaxRpm, Is.EqualTo(2500f));
            Assert.That(tuning.UpshiftRpm, Is.EqualTo(2200f));
            Assert.That(tuning.DownshiftRpm, Is.EqualTo(1000f));
            Assert.That(tuning.ShiftDuration, Is.EqualTo(0.2f));
            Assert.That(tuning.ShiftCooldown, Is.EqualTo(1.5f));
            Assert.That(tuning.ShiftPowerRetention, Is.EqualTo(0.65f));
            Assert.That(tuning.Efficiency, Is.EqualTo(0.9f));

            Assert.That(tuning.GetGearRatio(1), Is.EqualTo(3.4f));
            Assert.That(tuning.GetGearRatio(2), Is.EqualTo(2.1f));
            Assert.That(tuning.GetGearRatio(3), Is.EqualTo(1.4f));
            Assert.That(tuning.GetGearRatio(4), Is.EqualTo(1.2f));
            Assert.That(tuning.GetGearRatio(5), Is.EqualTo(0.75f));

            // Fuera de rango devuelven 0
            Assert.That(tuning.GetGearRatio(0), Is.EqualTo(0f));
            Assert.That(tuning.GetGearRatio(-1), Is.EqualTo(0f));
            Assert.That(tuning.GetGearRatio(6), Is.EqualTo(0f));
        }

        [Test]
        public void Transmission_TopGear_DoesNotUpshiftPastGear5()
        {
            _transmission.SetMode(TransmissionMode.Drive);

            // Subir progresivamente hasta D5 esperando el fin del cambio y la expiración del cooldown
            for (int gear = 1; gear < 5; gear++)
            {
                _transmission.Update(0.05f, 500f);  // Inicia cambio a marcha superior
                _transmission.Update(0.20f, 500f);  // Completa cambio
                _transmission.Update(1.55f, 500f);  // Expira cooldown anti-hunting
            }
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(5));
            Assert.That(_transmission.CurrentGearName, Is.EqualTo("D5"));

            // A RPM muy altas en 5ª, no debe intentar subir a marcha 6
            _transmission.Update(0.05f, 1000f);
            Assert.That(_transmission.IsShifting, Is.False);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(5));
        }

        [Test]
        public void Transmission_CooldownTimer_PreventsHuntingImmediatelyAfterShift()
        {
            _transmission.SetMode(TransmissionMode.Drive);

            // 1. Acelerar en D1 para provocar upshift a D2
            _transmission.Update(0.05f, 150f);
            Assert.That(_transmission.IsShifting, Is.True);
            Assert.That(_transmission.TargetGearIndex, Is.EqualTo(2));

            // Completar transición (ShiftDuration = 0.20s)
            _transmission.Update(0.20f, 150f);
            Assert.That(_transmission.IsShifting, Is.False);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(2));
            Assert.That(_transmission.CooldownTimer, Is.EqualTo(1.5f).Within(0.01f));

            // 2. Caída abrupta de RPM por debajo de DownshiftRpm (1000 RPM)
            // En D2, 50 RPM * 9.45 = 472.5 RPM < 1000 RPM
            _transmission.Update(0.5f, 50f);

            // Gracias al cooldown de 1.5s, no debe iniciar reducción (anti-hunting activo)
            Assert.That(_transmission.IsShifting, Is.False);
            Assert.That(_transmission.CurrentGearIndex, Is.EqualTo(2));
            Assert.That(_transmission.CooldownTimer, Is.EqualTo(1.0f).Within(0.01f));

            // 3. Una vez expirado el tiempo de guarda restante (1.1s > 1.0s) con RPM bajas:
            _transmission.Update(1.1f, 50f);

            // Ahora sí debe iniciar la reducción a D1
            Assert.That(_transmission.IsShifting, Is.True);
            Assert.That(_transmission.TargetGearIndex, Is.EqualTo(1));
        }
    }
}
