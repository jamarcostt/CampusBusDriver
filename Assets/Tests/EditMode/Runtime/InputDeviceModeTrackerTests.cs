using System.Collections.Generic;
using CampusBusDriver.Runtime.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class InputDeviceModeTrackerTests
    {
        private InputTestFixture _inputFixture;

        [SetUp]
        public void SetUp()
        {
            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();
            InputDeviceModeTracker.EnsureInitialized();
            InputDeviceModeTracker.ResetForTest(overrideGamepadPresent: false);
        }

        [TearDown]
        public void TearDown()
        {
            _inputFixture?.TearDown();
            InputDeviceModeTracker.ResetForTest();
        }

        [Test]
        public void InitialState_AndHotPlugging_ReflectsGamepadPresenceAndRemoval()
        {
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));
            Assert.That(InputDeviceModeTracker.IsGamepadActive, Is.False);

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            InputDeviceModeTracker.ResetForTest();

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));
            Assert.That(InputDeviceModeTracker.IsGamepadActive, Is.True);

            var observedModes = new List<InputDeviceMode>();
            void Handler(InputDeviceMode mode) => observedModes.Add(mode);
            InputDeviceModeTracker.OnModeChanged += Handler;
            try
            {
                InputSystem.RemoveDevice(gamepad);
                InputDeviceModeTracker.PollOnceForTest();

                Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));
                Assert.That(InputDeviceModeTracker.IsGamepadActive, Is.False);
                Assert.That(observedModes, Is.EqualTo(new[] { InputDeviceMode.KeyboardMouse }));
            }
            finally
            {
                InputDeviceModeTracker.OnModeChanged -= Handler;
            }
        }

        [Test]
        public void MouseHysteresis_IgnoresMicroDeltas_AndSwitchesOnClickScrollOrAccumulatedMove()
        {
            InputSystem.AddDevice<Gamepad>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            InputDeviceModeTracker.ResetForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));

            // Micro-deltas (< 4 px) no deben sacar de Gamepad incluso repetidos
            for (int i = 0; i < 20; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(3f, 0f) });
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();
            }

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));

            // Desplazamiento acumulado >= 24 px (3 movimientos de 8 px) cambia a KeyboardMouse
            for (int i = 0; i < 2; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(8f, 0f) });
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();
            }

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));

            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(8f, 0f) });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            // Volver a Gamepad y probar clic de raton
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            // Volver a Gamepad y probar rueda de raton
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, 120f) });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();

            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));
        }

        [Test]
        public void GamepadHysteresis_IgnoresSmallStick_AndSwitchesOnButtonTriggerOrLargeStick()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            InputDeviceModeTracker.ResetForTest();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            // Stick <= 0.15 no saca de KeyboardMouse
            InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = new Vector2(0.15f, 0f) });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            // Stick > 0.20 (tras deadzone del InputSystem) cambia a Gamepad
            InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = new Vector2(0.35f, 0f) });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));

            // Volver a KeyboardMouse y probar gatillo > 0.12
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            InputSystem.Update();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);

            InputSystem.QueueStateEvent(gamepad, new GamepadState { rightTrigger = 0.10f });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            InputSystem.QueueStateEvent(gamepad, new GamepadState { rightTrigger = 0.15f });
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));

            // Volver a KeyboardMouse y probar boton
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            InputSystem.Update();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);

            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.South, true));
            InputSystem.Update();
            InputDeviceModeTracker.PollOnceForTest();
            Assert.That(InputDeviceModeTracker.CurrentMode, Is.EqualTo(InputDeviceMode.Gamepad));
        }

        [Test]
        public void OnModeChanged_EmitsOnlyOnActualModeTransitions()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            InputDeviceModeTracker.ResetForTest();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);

            var observedModes = new List<InputDeviceMode>();
            void Handler(InputDeviceMode mode) => observedModes.Add(mode);
            InputDeviceModeTracker.OnModeChanged += Handler;
            try
            {
                // Mismo modo no debe emitir
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
                Assert.That(observedModes, Is.Empty);

                // Transicion real KeyboardMouse -> Gamepad
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.South, true));
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();

                Assert.That(observedModes, Is.EqualTo(new[] { InputDeviceMode.Gamepad }));

                // Entradas adicionales de mando mientras ya esta en Gamepad no deben re-emitir
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();

                Assert.That(observedModes, Is.EqualTo(new[] { InputDeviceMode.Gamepad }));

                // Transicion real Gamepad -> KeyboardMouse
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
                InputSystem.Update();
                InputDeviceModeTracker.PollOnceForTest();

                Assert.That(observedModes, Is.EqualTo(new[] { InputDeviceMode.Gamepad, InputDeviceMode.KeyboardMouse }));
            }
            finally
            {
                InputDeviceModeTracker.OnModeChanged -= Handler;
            }
        }
    }
}
