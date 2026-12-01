using CampusBusDriver.Core.Powertrain;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class BusTransmissionAndReverseTests
    {
        [Test]
        public void AutomaticTransmission_SetReverse_SetsReverseGearIndexAndName()
        {
            var transmission = new AutomaticTransmission(TransmissionTuning.Default);

            transmission.SetReverse();

            Assert.That(transmission.CurrentMode, Is.EqualTo(TransmissionMode.Reverse));
            Assert.That(transmission.CurrentGearIndex, Is.EqualTo(-1));
            Assert.That(transmission.CurrentGearName, Is.EqualTo("R"));
        }

        [Test]
        public void ReverseDriveConstants_HaveExpectedDefaultTorqueAndMaxSpeed()
        {
            Assert.That(ReverseDriveConstants.DefaultReverseWheelTorqueNm, Is.EqualTo(7000f));
            Assert.That(ReverseDriveConstants.DefaultMaxReverseSpeedKmh, Is.EqualTo(18f));
        }

        [Test]
        public void SanitizeReverseWheelTorqueNm_ElevatesLegacyValuesBelowMinimumToDefault_AndPreservesValidValues()
        {
            float sanitizedLegacy = ReverseDriveControl.SanitizeReverseWheelTorqueNm(2500f);
            float preservedValid = ReverseDriveControl.SanitizeReverseWheelTorqueNm(6500f);

            Assert.That(sanitizedLegacy, Is.EqualTo(ReverseDriveConstants.DefaultReverseWheelTorqueNm));
            Assert.That(preservedValid, Is.EqualTo(6500f));
        }

        [Test]
        public void ComputeReverseMotorTorque_BelowTaperStart_DeliversFullNegativeTorqueWithoutHalving()
        {
            float fullTorque = ReverseDriveControl.ComputeReverseMotorTorque(
                brakeInput: 1.0f,
                reverseWheelTorqueNm: ReverseDriveConstants.DefaultReverseWheelTorqueNm,
                reverseSpeedKmh: 10.0f);

            float halfBrakeTorque = ReverseDriveControl.ComputeReverseMotorTorque(
                brakeInput: 0.5f,
                reverseWheelTorqueNm: ReverseDriveConstants.DefaultReverseWheelTorqueNm,
                reverseSpeedKmh: 0.0f);

            Assert.That(fullTorque, Is.EqualTo(-7000f).Within(0.01f));
            Assert.That(halfBrakeTorque, Is.EqualTo(-3500f).Within(0.01f));
        }

        [TestCase(-0.3f)]
        [TestCase(0.0f)]
        [TestCase(0.25f)]
        [TestCase(0.3f)]
        public void ResolveContextualPedalAction_WithinHysteresisBand_WithBrake_ResolvesReverseDrive(float forwardSpeedMs)
        {
            ContextualPedalAction action = ReverseDriveControl.ResolveContextualPedalAction(
                throttleInput: 0.0f,
                brakeInput: 0.6f,
                handbrakeInput: false,
                forwardSpeedMs: forwardSpeedMs);

            Assert.That(action, Is.EqualTo(ContextualPedalAction.ReverseDrive));
        }

        [TestCase(-0.3f)]
        [TestCase(0.0f)]
        [TestCase(0.25f)]
        [TestCase(0.3f)]
        public void ResolveContextualPedalAction_WithinHysteresisBand_WithThrottle_ResolvesForwardDrive(float forwardSpeedMs)
        {
            ContextualPedalAction action = ReverseDriveControl.ResolveContextualPedalAction(
                throttleInput: 0.6f,
                brakeInput: 0.0f,
                handbrakeInput: false,
                forwardSpeedMs: forwardSpeedMs);

            Assert.That(action, Is.EqualTo(ContextualPedalAction.ForwardDrive));
        }

        [TestCase(0.35f)]
        [TestCase(5.0f)]
        public void ResolveContextualPedalAction_MovingForwardAboveHysteresis_WithBrake_ResolvesServiceBrake(float forwardSpeedMs)
        {
            ContextualPedalAction action = ReverseDriveControl.ResolveContextualPedalAction(
                throttleInput: 0.0f,
                brakeInput: 0.5f,
                handbrakeInput: false,
                forwardSpeedMs: forwardSpeedMs);

            Assert.That(action, Is.EqualTo(ContextualPedalAction.ServiceBrake));
        }

        [TestCase(0.0f, 0.0f, 0.0f)]
        [TestCase(1.0f, 0.0f, 5.0f)]
        [TestCase(0.0f, 1.0f, -3.0f)]
        public void ResolveContextualPedalAction_WithHandbrake_HasAbsolutePrecedence(
            float throttleInput,
            float brakeInput,
            float forwardSpeedMs)
        {
            ContextualPedalAction action = ReverseDriveControl.ResolveContextualPedalAction(
                throttleInput: throttleInput,
                brakeInput: brakeInput,
                handbrakeInput: true,
                forwardSpeedMs: forwardSpeedMs);

            Assert.That(action, Is.EqualTo(ContextualPedalAction.Handbrake));
        }

        [TestCase(0.0f)]
        [TestCase(10.0f)]
        [TestCase(14.0f)]
        public void ComputeReverseSpeedTaper_AtOrBelowTaperStart_ReturnsOne(float reverseSpeedKmh)
        {
            float taper = ReverseDriveControl.ComputeReverseSpeedTaper(reverseSpeedKmh);

            Assert.That(taper, Is.EqualTo(1.0f).Within(0.0001f));
        }

        [Test]
        public void ComputeReverseSpeedTaper_AtMidpointOfTaperWindow_ReturnsHalf()
        {
            float taper = ReverseDriveControl.ComputeReverseSpeedTaper(16.0f);

            Assert.That(taper, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [TestCase(18.0f)]
        [TestCase(22.0f)]
        public void ComputeReverseSpeedTaperAndTorque_AtOrAboveMaxSpeed_ReturnsZero(float reverseSpeedKmh)
        {
            float taper = ReverseDriveControl.ComputeReverseSpeedTaper(reverseSpeedKmh);
            float torque = ReverseDriveControl.ComputeReverseMotorTorque(
                brakeInput: 1.0f,
                reverseWheelTorqueNm: ReverseDriveConstants.DefaultReverseWheelTorqueNm,
                reverseSpeedKmh: reverseSpeedKmh);

            Assert.That(taper, Is.EqualTo(0.0f).Within(0.0001f));
            Assert.That(torque, Is.EqualTo(0.0f).Within(0.0001f));
        }

        [Test]
        public void ResolveContextualPedalAction_ReversingBelowNegativeHysteresis_WithThrottle_ResolvesServiceBrake()
        {
            ContextualPedalAction action = ReverseDriveControl.ResolveContextualPedalAction(
                throttleInput: 0.8f,
                brakeInput: 0.0f,
                handbrakeInput: false,
                forwardSpeedMs: -2.0f);

            Assert.That(action, Is.EqualTo(ContextualPedalAction.ServiceBrake));
        }
    }
}
