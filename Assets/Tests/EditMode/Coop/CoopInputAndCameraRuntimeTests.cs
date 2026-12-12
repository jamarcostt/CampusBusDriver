using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica la asignacion cooperativa de entradas por jugador y el comportamiento
    /// de la camara en pantalla dividida, sin cargar escenas ni prefabs.
    /// </summary>
    [TestFixture]
    public sealed class CoopInputAndCameraRuntimeTests
    {
        private InputTestFixture _inputFixture;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Gamepad> _createdGamepads = new List<Gamepad>();
        private MethodInfo _busInputUpdate;
        private MethodInfo _cameraHandleInput;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();

            _busInputUpdate = typeof(BusInputReader).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_busInputUpdate, Is.Not.Null, "No se encontro BusInputReader.Update().");

            _cameraHandleInput = typeof(CameraFollow).GetMethod(
                "HandleInput",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_cameraHandleInput, Is.Not.Null, "No se encontro CameraFollow.HandleInput().");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = _createdGamepads.Count - 1; i >= 0; i--)
            {
                if (_createdGamepads[i] != null && _createdGamepads[i].added)
                {
                    InputSystem.RemoveDevice(_createdGamepads[i]);
                }
            }
            _createdGamepads.Clear();

            InputDeviceModeTracker.ResetForTest();
            _inputFixture.TearDown();
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            gamepad.MakeCurrent();
            _createdGamepads.Add(gamepad);
            return gamepad;
        }

        private Keyboard AddKeyboard()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            return keyboard;
        }

        private BusInputReader CreateReader(string name, CoopPlayerInputAssignment assignment, Gamepad[] provided)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            var reader = go.AddComponent<BusInputReader>();
            reader.ApplyCoopAssignment(assignment);
            reader.SetGamepadsProviderForTest(() => provided);
            return reader;
        }

        private CameraFollow CreateCameraFollow(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go.AddComponent<CameraFollow>();
        }

        private static void SendGamepadState(Gamepad gamepad, GamepadState state)
        {
            InputSystem.QueueStateEvent(gamepad, state);
            InputSystem.Update();
        }

        private static void SendNeutralAndPressed(
            Gamepad neutralOne,
            Gamepad neutralTwo,
            Gamepad pressed,
            GamepadState pressedState)
        {
            InputSystem.QueueStateEvent(neutralOne, new GamepadState());
            if (neutralTwo != null)
            {
                InputSystem.QueueStateEvent(neutralTwo, new GamepadState());
            }
            InputSystem.QueueStateEvent(pressed, pressedState);
            InputSystem.Update();
        }

        [Test]
        public void OneGamepad_Player2OwnsPad_Player1KeepsKeyboard_AndModesStayIndependent()
        {
            Gamepad pad0 = AddGamepad("Pad_Coop_One");
            Keyboard keyboard = AddKeyboard();

            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(1);
            Assert.That(plan.IsCoopAvailable, Is.True);

            BusInputReader player1 = CreateReader("Reader_P1_OnePad", plan.Player1, new[] { pad0 });
            BusInputReader player2 = CreateReader("Reader_P2_OnePad", plan.Player2, new[] { pad0 });

            Assert.That(player1.HasExplicitAssignment, Is.True);
            Assert.That(player1.AllowKeyboardMouse, Is.True);
            Assert.That(player1.AssignedGamepadIndex, Is.EqualTo(-1));
            Assert.That(player2.AllowKeyboardMouse, Is.False);
            Assert.That(player2.AssignedGamepadIndex, Is.EqualTo(0));
            Assert.That(player2.ResolveAssignedGamepad(), Is.SameAs(pad0));

            SendGamepadState(pad0, new GamepadState
            {
                rightTrigger = 0.8f,
                leftStick = new Vector2(0.7f, 0f)
            });
            _busInputUpdate.Invoke(player1, null);
            _busInputUpdate.Invoke(player2, null);

            Assert.That(player2.ThrottleInput, Is.GreaterThan(0.1f), "P2 debe acelerar con el mando asignado.");
            Assert.That(player2.SteerInput, Is.GreaterThan(0.1f), "P2 debe girar con el mando asignado.");
            Assert.That(player2.LastActiveInputMode, Is.EqualTo(InputDeviceMode.Gamepad));
            Assert.That(player1.ThrottleInput, Is.EqualTo(0f), "P1 no debe leer el mando de P2.");
            Assert.That(player1.SteerInput, Is.EqualTo(0f), "P1 no debe leer el mando de P2.");
            Assert.That(player1.LastActiveInputMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));

            InputSystem.QueueStateEvent(pad0, new GamepadState());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
            InputSystem.Update();
            _busInputUpdate.Invoke(player1, null);
            _busInputUpdate.Invoke(player2, null);

            Assert.That(player1.ThrottleInput, Is.EqualTo(1f), "P1 debe acelerar con W.");
            Assert.That(player1.SteerInput, Is.GreaterThan(0f), "P1 debe girar con D.");
            Assert.That(player1.LastActiveInputMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));
            Assert.That(player2.ThrottleInput, Is.EqualTo(0f), "P2 no debe leer el teclado.");
            Assert.That(player2.SteerInput, Is.EqualTo(0f), "P2 no debe leer el teclado.");
            Assert.That(player2.LastActiveInputMode, Is.EqualTo(InputDeviceMode.Gamepad));
        }

        [Test]
        public void TwoGamepads_EachPadDrivesItsOwnReader_KeyboardStillDrivesPlayer1_WithNoCrossTalk()
        {
            Gamepad pad0 = AddGamepad("Pad_Coop_Two_A");
            Gamepad pad1 = AddGamepad("Pad_Coop_Two_B");
            Keyboard keyboard = AddKeyboard();

            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(2);
            Assert.That(plan.IsCoopAvailable, Is.True);
            Assert.That(plan.Player1.GamepadIndex, Is.EqualTo(0));
            Assert.That(plan.Player2.GamepadIndex, Is.EqualTo(1));

            BusInputReader player1 = CreateReader("Reader_P1_TwoPads", plan.Player1, new[] { pad0, pad1 });
            BusInputReader player2 = CreateReader("Reader_P2_TwoPads", plan.Player2, new[] { pad0, pad1 });

            var player1Modes = new List<InputDeviceMode>();
            var player2Modes = new List<InputDeviceMode>();
            player1.OnPlayerInputModeChanged += player1Modes.Add;
            player2.OnPlayerInputModeChanged += player2Modes.Add;

            Assert.That(player1.ResolveAssignedGamepad(), Is.SameAs(pad0));
            Assert.That(player2.ResolveAssignedGamepad(), Is.SameAs(pad1));

            SendNeutralAndPressed(pad0, pad1, pad0, new GamepadState
            {
                rightTrigger = 0.85f,
                leftStick = new Vector2(-0.75f, 0f)
            });
            _busInputUpdate.Invoke(player1, null);
            _busInputUpdate.Invoke(player2, null);

            Assert.That(player1.ThrottleInput, Is.GreaterThan(0.1f));
            Assert.That(player1.SteerInput, Is.LessThan(-0.1f));
            Assert.That(player2.ThrottleInput, Is.EqualTo(0f), "El pad0 no debe mover a P2.");
            Assert.That(player2.SteerInput, Is.EqualTo(0f), "El pad0 no debe mover a P2.");
            Assert.That(player1.LastActiveInputMode, Is.EqualTo(InputDeviceMode.Gamepad));
            Assert.That(player2.LastActiveInputMode, Is.EqualTo(InputDeviceMode.Gamepad));

            SendNeutralAndPressed(pad0, pad1, pad1, new GamepadState
            {
                rightTrigger = 0.9f,
                leftStick = new Vector2(0.8f, 0f)
            });
            _busInputUpdate.Invoke(player1, null);
            _busInputUpdate.Invoke(player2, null);

            Assert.That(player1.ThrottleInput, Is.EqualTo(0f), "El pad1 no debe mover a P1.");
            Assert.That(player1.SteerInput, Is.EqualTo(0f), "El pad1 no debe mover a P1.");
            Assert.That(player2.ThrottleInput, Is.GreaterThan(0.1f));
            Assert.That(player2.SteerInput, Is.GreaterThan(0.1f));

            InputSystem.QueueStateEvent(pad0, new GamepadState());
            InputSystem.QueueStateEvent(pad1, new GamepadState());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            _busInputUpdate.Invoke(player1, null);
            _busInputUpdate.Invoke(player2, null);

            Assert.That(player1.ThrottleInput, Is.EqualTo(1f), "El teclado debe seguir funcionando en P1.");
            Assert.That(player1.LastActiveInputMode, Is.EqualTo(InputDeviceMode.KeyboardMouse));
            Assert.That(player2.ThrottleInput, Is.EqualTo(0f), "El teclado no debe afectar a P2.");
            Assert.That(player2.LastActiveInputMode, Is.EqualTo(InputDeviceMode.Gamepad));

            Assert.That(player1Modes, Is.EqualTo(new[]
            {
                InputDeviceMode.Gamepad,
                InputDeviceMode.KeyboardMouse
            }), "P1 debe alternar su propio modo sin cruzar eventos.");
            Assert.That(player2Modes, Is.Empty, "P2 no debe recibir transiciones de P1 ni emitir las suyas.");
        }

        [Test]
        public void CameraFollow_SplitScreenViewports_ConfigureRectListenerAndTagPerPlayer()
        {
            var player1Go = new GameObject("Camera_P1_Split");
            _createdObjects.Add(player1Go);
            player1Go.tag = "MainCamera";
            UnityEngine.Camera player1Camera = player1Go.AddComponent<UnityEngine.Camera>();
            AudioListener player1Listener = player1Go.AddComponent<AudioListener>();
            CameraFollow player1Follow = player1Go.AddComponent<CameraFollow>();

            var player2Go = new GameObject("Camera_P2_Split");
            _createdObjects.Add(player2Go);
            player2Go.tag = "MainCamera";
            UnityEngine.Camera player2Camera = player2Go.AddComponent<UnityEngine.Camera>();
            AudioListener player2Listener = player2Go.AddComponent<AudioListener>();
            CameraFollow player2Follow = player2Go.AddComponent<CameraFollow>();

            var player1Rect = new Rect(0f, 0f, 0.5f, 1f);
            var player2Rect = new Rect(0.5f, 0f, 0.5f, 1f);

            player1Follow.ConfigureSplitScreenViewport(player1Rect, false);
            player2Follow.ConfigureSplitScreenViewport(player2Rect, true);

            Assert.That(player1Camera.rect, Is.EqualTo(player1Rect));
            Assert.That(player2Camera.rect, Is.EqualTo(player2Rect));

            Assert.That(player1Listener.enabled, Is.True, "P1 debe conservar su AudioListener.");
            Assert.That(player2Listener.enabled, Is.False, "P2 debe desactivar su AudioListener.");
            Assert.That(player1Go.tag, Is.EqualTo("MainCamera"), "P1 debe conservar la etiqueta MainCamera.");
            Assert.That(player2Go.tag, Is.EqualTo("Untagged"), "P2 debe quedar como Untagged.");
        }

        [Test]
        public void CameraFollow_InputUsesAssignedGamepad_WithoutAffectingOtherPlayer()
        {
            Gamepad pad0 = AddGamepad("Pad_Camera_A");
            Gamepad pad1 = AddGamepad("Pad_Camera_B");

            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(2);
            CameraFollow player1Follow = CreateCameraFollow("CameraFollow_P1_Input");
            CameraFollow player2Follow = CreateCameraFollow("CameraFollow_P2_Input");

            player1Follow.ApplyCoopAssignment(plan.Player1);
            player2Follow.ApplyCoopAssignment(plan.Player2);
            player1Follow.SetGamepadsProviderForTest(() => new[] { pad0, pad1 });
            player2Follow.SetGamepadsProviderForTest(() => new[] { pad0, pad1 });

            Assert.That(player1Follow.HasExplicitAssignment, Is.True);
            Assert.That(player1Follow.AllowKeyboardMouse, Is.True);
            Assert.That(player1Follow.AssignedGamepadIndex, Is.EqualTo(0));
            Assert.That(player1Follow.ResolveAssignedGamepad(), Is.SameAs(pad0));

            Assert.That(player2Follow.HasExplicitAssignment, Is.True);
            Assert.That(player2Follow.AllowKeyboardMouse, Is.False);
            Assert.That(player2Follow.AssignedGamepadIndex, Is.EqualTo(1));
            Assert.That(player2Follow.ResolveAssignedGamepad(), Is.SameAs(pad1));

            int player1TickBefore = player1Follow.CurrentGamepadZoomTick;
            int player2TickBefore = player2Follow.CurrentGamepadZoomTick;
            float player1TargetDistanceBefore = player1Follow.TargetDistance;

            SendNeutralAndPressed(pad0, pad1, pad1, new GamepadState().WithButton(GamepadButton.DpadDown, true));
            _cameraHandleInput.Invoke(player1Follow, null);
            _cameraHandleInput.Invoke(player2Follow, null);

            Assert.That(player2Follow.CurrentGamepadZoomTick, Is.Not.EqualTo(player2TickBefore), "P2 debe consumir el zoom de su mando.");
            Assert.That(player2Follow.TargetDistance, Is.Not.EqualTo(9.39f).Within(1e-4f), "El zoom de P2 debe cambiar la distancia objetivo.");
            Assert.That(player1Follow.CurrentGamepadZoomTick, Is.EqualTo(player1TickBefore), "P1 no debe reaccionar al mando de P2.");
            Assert.That(player1Follow.TargetDistance, Is.EqualTo(player1TargetDistanceBefore).Within(1e-5f), "P1 no debe cambiar su zoom por el mando de P2.");
        }
    }
}
