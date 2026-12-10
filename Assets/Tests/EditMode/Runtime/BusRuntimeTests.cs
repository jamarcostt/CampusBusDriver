using System.Reflection;
using CampusBusDriver.Core.Input;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class BusRuntimeTests
    {
        private GameObject _busGo;

        [SetUp]
        public void SetUp()
        {
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            _busGo = new GameObject("TestBus");
            _busGo.AddComponent<BoxCollider>();
        }

        [TearDown]
        public void TearDown()
        {
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            if (_busGo != null)
            {
                Object.DestroyImmediate(_busGo);
            }
        }

        [Test]
        public void BusInputReader_DirectInputs_SetsAndClampsValues()
        {
            var reader = _busGo.AddComponent<BusInputReader>();
            reader.ReadHardwareInput = false;

            reader.SetDirectInputs(1.5f, -0.5f, 2.0f, true);

            Assert.That(reader.ThrottleInput, Is.EqualTo(1.0f));
            Assert.That(reader.BrakeInput, Is.EqualTo(0.0f));
            Assert.That(reader.SteerInput, Is.EqualTo(1.0f));
            Assert.That(reader.HandbrakeInput, Is.True);

            bool doorToggled = false;
            reader.OnToggleDoorsTriggered += () => doorToggled = true;
            reader.TriggerToggleDoors();

            Assert.That(doorToggled, Is.True);
        }

        [Test]
        public void BusController_InitializesRigidbodyAndSpeed()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var controller = _busGo.AddComponent<BusController>();

            Assert.That(controller.Rigidbody, Is.EqualTo(rb));
            Assert.That(controller.CurrentSpeedKmh, Is.EqualTo(0.0f).Within(0.001f));
            Assert.That(controller.IsStopped, Is.True);
            Assert.That(controller.MotorTorque, Is.EqualTo(8500f));
            Assert.That(controller.BrakeTorque, Is.EqualTo(20000f));
            Assert.That(controller.HandbrakeTorque, Is.EqualTo(30000f));
            Assert.That(controller.CurrentGearName, Is.EqualTo("N").Or.EqualTo("D1"));
            Assert.That(controller.CurrentRpm, Is.EqualTo(800f));
            Assert.That(controller.MaxRpm, Is.EqualTo(2500f));
            Assert.That(controller.Transmission, Is.Not.Null);
        }

        [Test]
        public void BusController_EnforcesRigidbodyInterpolation_OnInitAndTeleport()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var controller = _busGo.AddComponent<BusController>();

            Assert.That(controller.Rigidbody, Is.EqualTo(rb));
            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));

            controller.Rigidbody.interpolation = RigidbodyInterpolation.None;
            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.None));

            controller.TeleportAndResetPhysics(new Vector3(10f, 0f, 20f), Quaternion.Euler(0f, 90f, 0f));

            Assert.That(controller.Rigidbody.interpolation, Is.EqualTo(RigidbodyInterpolation.Interpolate));
        }

        [Test]
        public void BusDoorController_InstantOpenAndClose_UpdatesStateAndEmitsEvents()
        {
            var doorController = _busGo.AddComponent<BusDoorController>();
            doorController.DoorTransitionDuration = 0f;

            Assert.That(doorController.AreDoorsOpen, Is.False);
            Assert.That(doorController.IsTransitioning, Is.False);

            bool openStateChanged = false;
            bool openedInvoked = false;
            doorController.OnDoorsStateChanged += state => openStateChanged = state;
            doorController.OnDoorsOpened += () => openedInvoked = true;

            doorController.OpenDoors();

            Assert.That(doorController.AreDoorsOpen, Is.True);
            Assert.That(doorController.IsTransitioning, Is.False);
            Assert.That(doorController.DoorOpenRatio, Is.EqualTo(1.0f));
            Assert.That(openStateChanged, Is.True);
            Assert.That(openedInvoked, Is.True);

            bool closedInvoked = false;
            doorController.OnDoorsClosed += () => closedInvoked = true;

            doorController.CloseDoors();

            Assert.That(doorController.AreDoorsOpen, Is.False);
            Assert.That(doorController.DoorOpenRatio, Is.EqualTo(0.0f));
            Assert.That(openStateChanged, Is.False);
            Assert.That(closedInvoked, Is.True);

            doorController.ToggleDoors();
            Assert.That(doorController.AreDoorsOpen, Is.True);
        }

        [Test]
        public void BusDoorController_RespondsToInputReaderToggle()
        {
            var inputReader = _busGo.AddComponent<BusInputReader>();
            inputReader.ReadHardwareInput = false;

            var doorController = _busGo.AddComponent<BusDoorController>();
            doorController.DoorTransitionDuration = 0f;
            doorController.SetInputReader(inputReader);

            Assert.That(doorController.AreDoorsOpen, Is.False);

            inputReader.TriggerToggleDoors();

            Assert.That(doorController.AreDoorsOpen, Is.True);

            inputReader.TriggerToggleDoors();

            Assert.That(doorController.AreDoorsOpen, Is.False);
        }

        [Test]
        public void BusOccupancyDynamics_UpdatesMassAndCenterOfMass()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var dynamics = _busGo.AddComponent<BusOccupancyDynamics>();

            // 0 pasajeros: masa base (9000 kg)
            dynamics.SetPassengerCount(0);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(0));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(9000f));
            Assert.That(rb.mass, Is.EqualTo(9000f));
            Assert.That(rb.centerOfMass.y, Is.EqualTo(-0.5f).Within(0.01f));

            // 20 pasajeros: 9000 + 20 * 75 = 10500 kg
            dynamics.SetPassengerCount(20);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(20));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(10500f));
            Assert.That(rb.mass, Is.EqualTo(10500f));

            // 40 pasajeros (plena carga): 9000 + 40 * 75 = 12000 kg
            dynamics.SetPassengerCount(40);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(40));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(12000f));
            Assert.That(rb.mass, Is.EqualTo(12000f));
            Assert.That(rb.centerOfMass.y, Is.EqualTo(0.2f).Within(0.01f));

            // Negativo se clampa a 0
            dynamics.SetPassengerCount(-5);
            Assert.That(dynamics.CurrentPassengerCount, Is.EqualTo(0));
            Assert.That(dynamics.CurrentMass, Is.EqualTo(9000f));
        }

        [Test]
        public void BusController_SpeedLimiter_AttenuatesThrottleNearTargetAndAllowsExceedingWhenToggledOff()
        {
            var rb = _busGo.AddComponent<Rigidbody>();
            var inputReader = _busGo.AddComponent<BusInputReader>();
            inputReader.ReadHardwareInput = false;

            var rearLeftGo = new GameObject("RearLeftWheel");
            rearLeftGo.transform.SetParent(_busGo.transform, false);
            var rearLeftWheel = rearLeftGo.AddComponent<WheelCollider>();

            var rearRightGo = new GameObject("RearRightWheel");
            rearRightGo.transform.SetParent(_busGo.transform, false);
            var rearRightWheel = rearRightGo.AddComponent<WheelCollider>();

            var controller = _busGo.AddComponent<BusController>();
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("_inputReader").objectReferenceValue = inputReader;
            controllerSo.FindProperty("_rearLeftWheel").objectReferenceValue = rearLeftWheel;
            controllerSo.FindProperty("_rearRightWheel").objectReferenceValue = rearRightWheel;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            var sessionGo = new GameObject("TestSession_SpeedLimiter");
            try
            {
                var session = sessionGo.AddComponent<ShiftSessionController>();
                session.SetBusController(controller);
                session.SetInputReader(inputReader);
                session.Initialize();

                controller.SpeedLimiterTargetKmh = 30f;
                Assert.That(controller.SpeedLimiterEnabled, Is.True);
                Assert.That(session.IsSpeedLimiterEnabled, Is.True);

                MethodInfo applyDriveMethod = typeof(BusController).GetMethod(
                    "ApplyDriveAndBraking",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(applyDriveMethod, Is.Not.Null, "No se encontró ApplyDriveAndBraking en BusController.");

                inputReader.SetDirectInputs(1.0f, 0.0f, 0.0f, false);

                // A 29.5 km/h (dentro de la ventana de 1.0 km/h del objetivo de 30 km/h) con limitador ON: atenúa el par motor (~50%)
                rb.linearVelocity = Vector3.forward * (29.5f / 3.6f);
                applyDriveMethod.Invoke(controller, null);
                float limitedTorqueAt29_5 = controller.LastAppliedMotorTorque;
                Assert.That(limitedTorqueAt29_5, Is.GreaterThan(0f));

                // A 30.5 km/h con limitador ON: corta el par motor a 0 para no superar el límite
                rb.linearVelocity = Vector3.forward * (30.5f / 3.6f);
                applyDriveMethod.Invoke(controller, null);
                Assert.That(controller.LastAppliedMotorTorque, Is.EqualTo(0f));

                // Al alternar mediante TriggerToggleSpeedLimiter() -> limitador OFF
                inputReader.TriggerToggleSpeedLimiter();
                Assert.That(session.IsSpeedLimiterEnabled, Is.False);
                Assert.That(controller.SpeedLimiterEnabled, Is.False);

                // A 29.5 km/h con limitador OFF: par motor completo (> que atenuado)
                rb.linearVelocity = Vector3.forward * (29.5f / 3.6f);
                applyDriveMethod.Invoke(controller, null);
                float unlimitedTorqueAt29_5 = controller.LastAppliedMotorTorque;
                Assert.That(unlimitedTorqueAt29_5, Is.GreaterThan(limitedTorqueAt29_5));

                // A 30.5 km/h con limitador OFF: mantiene par motor positivo para superar los 30 km/h
                rb.linearVelocity = Vector3.forward * (30.5f / 3.6f);
                applyDriveMethod.Invoke(controller, null);
                Assert.That(controller.LastAppliedMotorTorque, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(sessionGo);
            }
        }

        [Test]
        public void BusInputReader_GamepadFullMapping_AppliesCurvesButtonsAndInvertSteering()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                var gamepad = InputSystem.AddDevice<Gamepad>();
                var reader = _busGo.AddComponent<BusInputReader>();
                reader.ReadHardwareInput = true;
                reader.InvertSteering = false;

                MethodInfo updateMethod = typeof(BusInputReader).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null, "No se encontró Update() en BusInputReader.");

                bool speedLimiterToggled = false;
                bool doorsToggled = false;
                bool hornTriggered = false;
                bool repositionTriggered = false;

                reader.OnToggleSpeedLimiterTriggered += () => speedLimiterToggled = true;
                reader.OnToggleDoorsTriggered += () => doorsToggled = true;
                reader.OnHornTriggered += () => hornTriggered = true;
                reader.OnRepositionTriggered += () => repositionTriggered = true;

                // Frame base limpio para que los botones puedan detectarse en el siguiente frame como wasPressedThisFrame
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();

                var activeState = new GamepadState
                {
                    rightTrigger = 0.55f,
                    leftTrigger = 0.65f,
                    leftStick = new Vector2(0.6f, 0f)
                }
                .WithButton(GamepadButton.DpadLeft, true) // dpad.x debe ser ignorado por dirección
                .WithButton(GamepadButton.East, true)     // freno de mano
                .WithButton(GamepadButton.South, true)    // limitador
                .WithButton(GamepadButton.West, true)     // puertas
                .WithButton(GamepadButton.North, true)    // claxon
                .WithButton(GamepadButton.DpadUp, true);  // recolocar

                InputSystem.QueueStateEvent(gamepad, activeState);
                InputSystem.Update();
                updateMethod.Invoke(reader, null);

                float rawRightTrigger = gamepad.rightTrigger.ReadValue();
                float rawLeftTrigger = gamepad.leftTrigger.ReadValue();
                float rawLeftStickX = gamepad.leftStick.x.ReadValue();

                float expectedThrottle = GamepadInputConditioner.ApplyTriggerCurve(rawRightTrigger);
                float expectedBrake = GamepadInputConditioner.ApplyTriggerCurve(rawLeftTrigger);
                float expectedSteer = GamepadInputConditioner.ApplyStickAxisCurve(rawLeftStickX);

                Assert.That(reader.ThrottleInput, Is.EqualTo(expectedThrottle).Within(0.0001f));
                Assert.That(reader.ThrottleInput, Is.GreaterThan(0f).And.LessThan((rawRightTrigger - 0.05f) / 0.95f));
                Assert.That(reader.BrakeInput, Is.EqualTo(expectedBrake).Within(0.0001f));
                Assert.That(reader.BrakeInput, Is.GreaterThan(0f).And.LessThan((rawLeftTrigger - 0.05f) / 0.95f));
                Assert.That(reader.SteerInput, Is.EqualTo(expectedSteer).Within(0.0001f));
                Assert.That(reader.HandbrakeInput, Is.True);
                Assert.That(speedLimiterToggled, Is.True);
                Assert.That(doorsToggled, Is.True);
                Assert.That(hornTriggered, Is.True);
                Assert.That(repositionTriggered, Is.True);
                InputDeviceModeTracker.PollOnceForTest();
                Assert.That(BusInputReader.LastInputWasGamepad, Is.True);

                // InvertSteering invierte también la dirección del mando
                reader.InvertSteering = true;
                InputSystem.QueueStateEvent(gamepad, new GamepadState
                {
                    leftStick = new Vector2(0.6f, 0f)
                });
                InputSystem.Update();
                updateMethod.Invoke(reader, null);

                Assert.That(reader.SteerInput, Is.EqualTo(-expectedSteer).Within(0.0001f));
                Assert.That(reader.HandbrakeInput, Is.False);
            }
            finally
            {
                InputDeviceModeTracker.ResetForTest();
                inputFixture.TearDown();
            }
        }

        [Test]
        public void BusInputReader_WhenPausedTimeScaleZero_IgnoresGamepadButtonsAndEvents()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Time.timeScale = 0f;

                var gamepad = InputSystem.AddDevice<Gamepad>();
                var reader = _busGo.AddComponent<BusInputReader>();
                reader.ReadHardwareInput = true;

                MethodInfo updateMethod = typeof(BusInputReader).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null, "No se encontró Update() en BusInputReader.");

                bool speedLimiterToggled = false;
                bool doorsToggled = false;
                bool hornTriggered = false;
                bool repositionTriggered = false;

                reader.OnToggleSpeedLimiterTriggered += () => speedLimiterToggled = true;
                reader.OnToggleDoorsTriggered += () => doorsToggled = true;
                reader.OnHornTriggered += () => hornTriggered = true;
                reader.OnRepositionTriggered += () => repositionTriggered = true;

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();

                var activeState = new GamepadState()
                    .WithButton(GamepadButton.DpadUp, true)
                    .WithButton(GamepadButton.South, true)
                    .WithButton(GamepadButton.West, true)
                    .WithButton(GamepadButton.North, true)
                    .WithButton(GamepadButton.East, true);

                InputSystem.QueueStateEvent(gamepad, activeState);
                InputSystem.Update();
                updateMethod.Invoke(reader, null);

                Assert.That(repositionTriggered, Is.False);
                Assert.That(speedLimiterToggled, Is.False);
                Assert.That(doorsToggled, Is.False);
                Assert.That(hornTriggered, Is.False);
                Assert.That(reader.HandbrakeInput, Is.False);
            }
            finally
            {
                Time.timeScale = 1f;
                InputDeviceModeTracker.ResetForTest();
                inputFixture.TearDown();
            }
        }
    }
}
