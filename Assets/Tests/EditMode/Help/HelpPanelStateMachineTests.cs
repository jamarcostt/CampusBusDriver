using System;
using System.Collections.Generic;
using System.Linq;
using CampusBusDriver.Core.Help;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Help
{
    /// <summary>
    /// Pruebas unitarias de la máquina de estados del panel de ayuda y del catálogo de muestras HUD.
    /// </summary>
    [TestFixture]
    public sealed class HelpPanelStateMachineTests
    {
        [Test]
        public void OpenFromPause_OpensInPauseMenuWithoutDontShowAgainOption()
        {
            var machine = new HelpPanelStateMachine();

            HelpPanelSnapshot snapshot = machine.OpenFromPause();

            Assert.That(machine.IsOpen, Is.True);
            Assert.That(snapshot.IsOpen, Is.True);
            Assert.That(snapshot.Mode, Is.EqualTo(HelpPanelMode.PauseMenu));
            Assert.That(snapshot.ShowDontShowAgainOption, Is.False);
            Assert.That(snapshot.DontShowAgainChecked, Is.False);
        }

        [Test]
        public void TryOpenAtShiftStart_WhenNotHidden_OpensInShiftStartWithDontShowAgainOption()
        {
            var machine = new HelpPanelStateMachine();

            bool opened = machine.TryOpenAtShiftStart(hideShiftStartHelp: false, out HelpPanelSnapshot snapshot);

            Assert.That(opened, Is.True);
            Assert.That(machine.IsOpen, Is.True);
            Assert.That(snapshot.IsOpen, Is.True);
            Assert.That(snapshot.Mode, Is.EqualTo(HelpPanelMode.ShiftStart));
            Assert.That(snapshot.ShowDontShowAgainOption, Is.True);
            Assert.That(snapshot.DontShowAgainChecked, Is.False);
        }

        [Test]
        public void TryOpenAtShiftStart_WhenHidden_ReturnsFalseAndRemainsClosed()
        {
            var machine = new HelpPanelStateMachine();

            bool opened = machine.TryOpenAtShiftStart(hideShiftStartHelp: true, out HelpPanelSnapshot snapshot);

            Assert.That(opened, Is.False);
            Assert.That(machine.IsOpen, Is.False);
            Assert.That(snapshot.IsOpen, Is.False);
        }

        [Test]
        public void SetDontShowAgain_UpdatesCheckInShiftStart_AndIsIgnoredInPauseMenu()
        {
            var machine = new HelpPanelStateMachine();

            machine.TryOpenAtShiftStart(hideShiftStartHelp: false, out _);
            HelpPanelSnapshot shiftSnapshot = machine.SetDontShowAgain(true);

            Assert.That(shiftSnapshot.DontShowAgainChecked, Is.True);

            machine.OpenFromPause();
            HelpPanelSnapshot pauseSnapshot = machine.SetDontShowAgain(true);

            Assert.That(pauseSnapshot.ShowDontShowAgainOption, Is.False);
            Assert.That(pauseSnapshot.DontShowAgainChecked, Is.False);
        }

        [Test]
        public void Close_InPauseMenu_ReturnsToPauseMenuWithoutStartingShiftOrPersisting()
        {
            var machine = new HelpPanelStateMachine();
            machine.OpenFromPause();
            machine.SetDontShowAgain(true);

            HelpCloseResult result = machine.Close();

            Assert.That(machine.IsOpen, Is.False);
            Assert.That(result.WasOpen, Is.True);
            Assert.That(result.PreviousMode, Is.EqualTo(HelpPanelMode.PauseMenu));
            Assert.That(result.ShouldReturnToPauseMenu, Is.True);
            Assert.That(result.ShouldStartShift, Is.False);
            Assert.That(result.ShouldPersistHideShiftStartHelp, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Close_InShiftStart_StartsShiftAndPersistsOnlyWhenChecked(bool dontShowAgainChecked)
        {
            var machine = new HelpPanelStateMachine();
            machine.TryOpenAtShiftStart(hideShiftStartHelp: false, out _);
            machine.SetDontShowAgain(dontShowAgainChecked);

            HelpCloseResult result = machine.Close();

            Assert.That(machine.IsOpen, Is.False);
            Assert.That(result.WasOpen, Is.True);
            Assert.That(result.PreviousMode, Is.EqualTo(HelpPanelMode.ShiftStart));
            Assert.That(result.ShouldStartShift, Is.True);
            Assert.That(result.ShouldReturnToPauseMenu, Is.False);
            Assert.That(result.ShouldPersistHideShiftStartHelp, Is.EqualTo(dontShowAgainChecked));
        }

        [Test]
        public void Close_WhenAlreadyClosed_IsIdempotentWithWasOpenFalse()
        {
            var machine = new HelpPanelStateMachine();

            HelpCloseResult initialClose = machine.Close();

            Assert.That(initialClose.WasOpen, Is.False);
            Assert.That(initialClose.ShouldPersistHideShiftStartHelp, Is.False);
            Assert.That(initialClose.ShouldReturnToPauseMenu, Is.False);
            Assert.That(initialClose.ShouldStartShift, Is.False);

            machine.OpenFromPause();
            machine.Close();
            HelpCloseResult secondClose = machine.Close();

            Assert.That(secondClose.WasOpen, Is.False);
            Assert.That(secondClose.ShouldPersistHideShiftStartHelp, Is.False);
            Assert.That(secondClose.ShouldReturnToPauseMenu, Is.False);
            Assert.That(secondClose.ShouldStartShift, Is.False);
        }

        [Test]
        public void HudIndicatorPreviewSpec_AllKindsHaveValidSamples_IncludingPassengersTonesAndDoorMovingAlert()
        {
            foreach (HudIndicatorKind kind in Enum.GetValues(typeof(HudIndicatorKind)))
            {
                IReadOnlyList<HudIndicatorStateSample> samples = HudIndicatorPreviewSpec.GetSamples(kind);
                Assert.That(samples, Is.Not.Null.And.Not.Empty, $"Missing samples for {kind}");
                Assert.That(samples.All(s => s.Kind == kind), Is.True, $"Kind mismatch in {kind}");
            }

            IReadOnlyList<HudIndicatorStateSample> passengers = HudIndicatorPreviewSpec.GetSamples(HudIndicatorKind.Passengers);
            Assert.That(passengers.Select(s => s.Tone).Distinct(), Is.EquivalentTo(new[]
            {
                HudIndicatorTone.Green,
                HudIndicatorTone.Amber,
                HudIndicatorTone.Red
            }));

            IReadOnlyList<HudIndicatorStateSample> doors = HudIndicatorPreviewSpec.GetSamples(HudIndicatorKind.Doors);
            Assert.That(doors.Count, Is.EqualTo(3));
            Assert.That(doors.Any(s => s.StateKey == "doors_open_moving" && s.HasBlinkingAlertRing), Is.True);
        }
    }
}
