using System;
using CampusBusDriver.Core.Input;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Input
{
    [TestFixture]
    public sealed class GamepadInputConditionerTests
    {
        private const float Tolerance = 1e-5f;

        [Test]
        public void ApplyTriggerCurve_RespectsDeadzoneMonotonicProgressivenessAndUnitMax()
        {
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(0f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(0.05f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(-0.2f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(float.NaN), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(float.PositiveInfinity), Is.EqualTo(0f));

            float[] samples = { 0.2f, 0.5f, 0.8f };
            float previous = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float raw = samples[i];
                float curved = GamepadInputConditioner.ApplyTriggerCurve(raw);
                float linear = (raw - 0.05f) / 0.95f;

                Assert.That(curved, Is.GreaterThan(previous));
                Assert.That(curved, Is.LessThan(linear));
                Assert.That(curved, Is.EqualTo((float)Math.Pow(linear, 1.35f)).Within(Tolerance));
                previous = curved;
            }

            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(1.0f), Is.EqualTo(1.0f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ApplyTriggerCurve(1.5f), Is.EqualTo(1.0f).Within(Tolerance));
        }

        [Test]
        public void ApplyStickAxisCurve_RespectsDeadzoneSymmetryAndMonotonicProgressiveness()
        {
            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(0f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(0.14f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(-0.14f), Is.EqualTo(0f));
            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(float.NaN), Is.EqualTo(0f));

            float[] samples = { 0.25f, 0.55f, 0.9f };
            float previous = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float raw = samples[i];
                float positive = GamepadInputConditioner.ApplyStickAxisCurve(raw);
                float negative = GamepadInputConditioner.ApplyStickAxisCurve(-raw);
                float linear = (raw - 0.14f) / 0.86f;

                Assert.That(positive, Is.GreaterThan(previous));
                Assert.That(positive, Is.LessThan(linear));
                Assert.That(negative, Is.EqualTo(-positive).Within(Tolerance));
                previous = positive;
            }

            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(1.0f), Is.EqualTo(1.0f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ApplyStickAxisCurve(-1.0f), Is.EqualTo(-1.0f).Within(Tolerance));
        }

        [Test]
        public void ApplyRadialDeadzone_ZeroesInsideRadiusAndPreservesDirectionOutside()
        {
            GamepadInputConditioner.ApplyRadialDeadzone(0f, 0f, out float zeroX, out float zeroY);
            Assert.That(zeroX, Is.EqualTo(0f));
            Assert.That(zeroY, Is.EqualTo(0f));

            GamepadInputConditioner.ApplyRadialDeadzone(0.10f, 0.10f, out float insideX, out float insideY);
            Assert.That(insideX, Is.EqualTo(0f));
            Assert.That(insideY, Is.EqualTo(0f));

            GamepadInputConditioner.ApplyRadialDeadzone(0.15f, 0f, out float boundaryX, out float boundaryY);
            Assert.That(boundaryX, Is.EqualTo(0f));
            Assert.That(boundaryY, Is.EqualTo(0f));

            const float rawX = 0.6f;
            const float rawY = 0.3f;
            GamepadInputConditioner.ApplyRadialDeadzone(rawX, rawY, out float outX, out float outY);

            float rawMag = (float)Math.Sqrt((rawX * rawX) + (rawY * rawY));
            float outMag = (float)Math.Sqrt((outX * outX) + (outY * outY));
            float expectedLinearMag = (rawMag - 0.15f) / 0.85f;
            float expectedCurvedMag = (float)Math.Pow(expectedLinearMag, 1.5f);

            Assert.That(outMag, Is.GreaterThan(0f).And.LessThan(expectedLinearMag));
            Assert.That(outMag, Is.EqualTo(expectedCurvedMag).Within(Tolerance));

            float dot = ((rawX / rawMag) * (outX / outMag)) + ((rawY / rawMag) * (outY / outMag));
            Assert.That(dot, Is.EqualTo(1.0f).Within(Tolerance));

            GamepadInputConditioner.ApplyRadialDeadzone(1.0f, 0f, out float maxX, out float maxY);
            Assert.That(maxX, Is.EqualTo(1.0f).Within(Tolerance));
            Assert.That(maxY, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void ZoomTicks_ComputeNextAndFindNearest_WorkForFourTicks()
        {
            const float defaultDistance = 10f;
            const float maxDistance = 22f;

            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(0, defaultDistance, maxDistance, 4), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(1, defaultDistance, maxDistance, 4), Is.EqualTo(14f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(2, defaultDistance, maxDistance, 4), Is.EqualTo(18f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(3, defaultDistance, maxDistance, 4), Is.EqualTo(22f).Within(Tolerance));

            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(-1, defaultDistance, maxDistance, 4), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(GamepadInputConditioner.ComputeZoomTickDistance(9, defaultDistance, maxDistance, 4), Is.EqualTo(22f).Within(Tolerance));

            Assert.That(GamepadInputConditioner.NextZoomTick(0, 4), Is.EqualTo(1));
            Assert.That(GamepadInputConditioner.NextZoomTick(1, 4), Is.EqualTo(2));
            Assert.That(GamepadInputConditioner.NextZoomTick(2, 4), Is.EqualTo(3));
            Assert.That(GamepadInputConditioner.NextZoomTick(3, 4), Is.EqualTo(0));

            Assert.That(GamepadInputConditioner.FindNearestZoomTick(10.5f, defaultDistance, maxDistance, 4), Is.EqualTo(0));
            Assert.That(GamepadInputConditioner.FindNearestZoomTick(13.8f, defaultDistance, maxDistance, 4), Is.EqualTo(1));
            Assert.That(GamepadInputConditioner.FindNearestZoomTick(18.1f, defaultDistance, maxDistance, 4), Is.EqualTo(2));
            Assert.That(GamepadInputConditioner.FindNearestZoomTick(21.9f, defaultDistance, maxDistance, 4), Is.EqualTo(3));
        }
    }
}
