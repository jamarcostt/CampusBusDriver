using CampusBusDriver.Core.Coop;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica la asignacion determinista de dispositivos para la jornada cooperativa.
    /// </summary>
    [TestFixture]
    public sealed class CoopInputAssignmentResolverTests
    {
        [Test]
        public void NoGamepads_CoopIsUnavailable_AndModeIsSanitizedToSinglePlayer()
        {
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(0);

            Assert.That(plan.IsCoopAvailable, Is.False);

            Assert.That(plan.Player1.Slot, Is.EqualTo(CoopPlayerSlot.Player1));
            Assert.That(plan.Player1.AllowKeyboardMouse, Is.False);
            Assert.That(plan.Player1.GamepadIndex, Is.EqualTo(-1));
            Assert.That(plan.Player1.HasGamepad, Is.False);

            Assert.That(plan.Player2.Slot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(plan.Player2.AllowKeyboardMouse, Is.False);
            Assert.That(plan.Player2.GamepadIndex, Is.EqualTo(-1));
            Assert.That(plan.Player2.HasGamepad, Is.False);

            Assert.That(
                CoopInputAssignmentResolver.SanitizeRequestedMode(SessionPlayMode.Cooperative, 0),
                Is.EqualTo(SessionPlayMode.SinglePlayer));
            Assert.That(
                CoopInputAssignmentResolver.SanitizeRequestedMode(SessionPlayMode.SinglePlayer, 0),
                Is.EqualTo(SessionPlayMode.SinglePlayer));
        }

        [Test]
        public void OneGamepad_Player1UsesKeyboardAndMouse_Player2UsesGamepadZero()
        {
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(1);

            Assert.That(plan.IsCoopAvailable, Is.True);

            Assert.That(plan.Player1.AllowKeyboardMouse, Is.True);
            Assert.That(plan.Player1.GamepadIndex, Is.EqualTo(-1));
            Assert.That(plan.Player1.HasGamepad, Is.False);

            Assert.That(plan.Player2.AllowKeyboardMouse, Is.False);
            Assert.That(plan.Player2.GamepadIndex, Is.EqualTo(0));
            Assert.That(plan.Player2.HasGamepad, Is.True);

            Assert.That(
                CoopInputAssignmentResolver.SanitizeRequestedMode(SessionPlayMode.Cooperative, 1),
                Is.EqualTo(SessionPlayMode.Cooperative));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void TwoOrMoreGamepads_Player1TakesGamepadZero_Player2TakesGamepadOne(int connectedGamepads)
        {
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(connectedGamepads);

            Assert.That(plan.IsCoopAvailable, Is.True);

            Assert.That(plan.Player1.AllowKeyboardMouse, Is.True);
            Assert.That(plan.Player1.GamepadIndex, Is.EqualTo(0));
            Assert.That(plan.Player1.HasGamepad, Is.True);

            Assert.That(plan.Player2.AllowKeyboardMouse, Is.False);
            Assert.That(plan.Player2.GamepadIndex, Is.EqualTo(1));
            Assert.That(plan.Player2.HasGamepad, Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void HasGamepad_IsCoherentWithGamepadIndex(int connectedGamepads)
        {
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(connectedGamepads);

            Assert.That(plan.Player1.HasGamepad, Is.EqualTo(plan.Player1.GamepadIndex >= 0));
            Assert.That(plan.Player2.HasGamepad, Is.EqualTo(plan.Player2.GamepadIndex >= 0));
        }
    }
}
