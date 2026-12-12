using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica la construccion del rig cooperativo (segundo autobus, camara, audio y
    /// progresion) y la pausa con dueno exclusivo, sin cargar escenas ni prefabs.
    /// </summary>
    [TestFixture]
    public sealed class CoopPauseOwnershipAndRigTests
    {
        private const float PanTolerance = 1e-4f;
        private const float ValueTolerance = 1e-5f;

        private InputTestFixture _inputFixture;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Gamepad> _createdGamepads = new List<Gamepad>();
        private CoopRuntimeRig _rig;
        private MethodInfo _pauseUpdate;
        private MethodInfo _applySettings;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();

            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();

            _pauseUpdate = typeof(PauseMenuController).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_pauseUpdate, Is.Not.Null, "No se encontro PauseMenuController.Update().");

            _applySettings = typeof(PauseMenuController).GetMethod(
                "ApplySettingsFromSliders",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(_applySettings, Is.Not.Null, "No se encontro PauseMenuController.ApplySettingsFromSliders().");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_rig != null)
            {
                DetachRigDeviceChange(_rig);

                if (_rig.Player2Camera != null)
                {
                    _rig.Player2Camera.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Camera.gameObject);
                }

                if (_rig.Player2Bus != null)
                {
                    _rig.Player2Bus.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Bus.gameObject);
                }

                _rig = null;
            }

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
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            _inputFixture.TearDown();
        }

        private static void DetachRigDeviceChange(CoopRuntimeRig rig)
        {
            MethodInfo handler = typeof(CoopRuntimeRig).GetMethod(
                "HandleInputDeviceChange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (handler == null)
            {
                return;
            }

            var action = (Action<InputDevice, InputDeviceChange>)Delegate.CreateDelegate(
                typeof(Action<InputDevice, InputDeviceChange>),
                rig,
                handler,
                throwOnBindFailure: false);
            if (action != null)
            {
                InputSystem.onDeviceChange -= action;
            }
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            _createdGamepads.Add(gamepad);
            return gamepad;
        }

        private GameObject CreateGo(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            return go;
        }

        private Button CreateButton(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            _createdObjects.Add(go);
            return go.GetComponent<Button>();
        }

        private CameraFollow CreateCameraFollow(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go.AddComponent<CameraFollow>();
        }

        private BusInputReader CreateInputReader(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            var reader = go.AddComponent<BusInputReader>();
            reader.ReadHardwareInput = false;
            return reader;
        }

        private BusController CreatePlayer1BusRig(
            out BusInputReader input,
            out BusDoorController door,
            out BusOccupancyDynamics occupancy,
            out BusCollisionMonitor collision,
            out BusCosmeticsVisualizer cosmetics,
            out CameraFollow cameraFollow)
        {
            var busGo = new GameObject("Bus_P1");
            _createdObjects.Add(busGo);
            busGo.AddComponent<BoxCollider>();
            busGo.AddComponent<Rigidbody>();

            input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;

            var bus = busGo.AddComponent<BusController>();
            door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            occupancy = busGo.AddComponent<BusOccupancyDynamics>();
            collision = busGo.AddComponent<BusCollisionMonitor>();
            cosmetics = busGo.AddComponent<BusCosmeticsVisualizer>();

            bus.InputReader = input;
            door.SetBusController(bus);
            door.SetInputReader(input);
            occupancy.SetBusController(bus);

            var cameraGo = new GameObject("Main Camera");
            _createdObjects.Add(cameraGo);
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            return bus;
        }

        private ShiftSessionController CreateSessionRig(
            out BusController bus,
            out BusInputReader input,
            out BusDoorController door,
            out BusOccupancyDynamics occupancy,
            out BusCollisionMonitor collision,
            out BusCosmeticsVisualizer cosmetics,
            out CameraFollow cameraFollow)
        {
            bus = CreatePlayer1BusRig(
                out input,
                out door,
                out occupancy,
                out collision,
                out cosmetics,
                out cameraFollow);

            var sessionGo = new GameObject("Session_Coop");
            _createdObjects.Add(sessionGo);
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            session.Initialize();
            return session;
        }

        private void CreateSpawnStopTrigger()
        {
            var stopGo = new GameObject("Stop_Coop_Spawn");
            _createdObjects.Add(stopGo);
            stopGo.transform.SetPositionAndRotation(new Vector3(100f, 0f, 50f), Quaternion.identity);

            var box = stopGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 3f, 3f);

            var trigger = stopGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(CoopRuntimeRig.P2DefaultSpawnStopIndex, "LC-12", "Parada Coop");
        }

        private CoopRuntimeRig CreateRig(GameObject parent = null)
        {
            var rigGo = new GameObject("CoopRuntimeRig_Test");
            if (parent != null)
            {
                rigGo.transform.SetParent(parent.transform, false);
            }
            _createdObjects.Add(rigGo);
            _rig = rigGo.AddComponent<CoopRuntimeRig>();
            return _rig;
        }

        private PauseMenuController CreatePauseRig(
            out GameObject pausePanel,
            out Button resumeButton,
            out Button restartButton,
            out Button abandonButton)
        {
            var root = new GameObject("Pause_Root");
            _createdObjects.Add(root);

            pausePanel = CreateGo("Panel_PauseMenu", root.transform);
            var pauseCard = CreateGo("Card_Pause", pausePanel.transform);
            var settingsPanel = CreateGo("Panel_Settings", root.transform);
            settingsPanel.SetActive(false);

            resumeButton = CreateButton("Btn_Resume", pauseCard.transform);
            restartButton = CreateButton("Btn_Restart", pauseCard.transform);
            abandonButton = CreateButton("Btn_Abandon", pauseCard.transform);

            var controller = root.AddComponent<PauseMenuController>();
            controller.SetReferences(null, pausePanel, resumeButton, restartButton, abandonButton, null);

            var so = new UnityEditor.SerializedObject(controller);
            so.FindProperty("_pauseCardRoot").objectReferenceValue = pauseCard;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            so.ApplyModifiedPropertiesWithoutUndo();

            return controller;
        }

        private static void QueuePressed(
            Gamepad neutralOne,
            Gamepad neutralTwo,
            Gamepad pressed,
            GamepadButton button)
        {
            InputSystem.QueueStateEvent(neutralOne, new GamepadState());
            if (neutralTwo != null)
            {
                InputSystem.QueueStateEvent(neutralTwo, new GamepadState());
            }
            InputSystem.QueueStateEvent(pressed, new GamepadState().WithButton(button, true));
            InputSystem.Update();
        }

        [Test]
        public void Rig_SinglePlayerAndCoopWithoutGamepads_DegradesToSinglePlayerWithoutClones()
        {
            ShiftSessionController session = CreateSessionRig(
                out BusController bus,
                out _,
                out _,
                out _,
                out _,
                out _,
                out CameraFollow cameraFollow);

            CoopRuntimeRig rig = CreateRig();
            bool coop = rig.InitializeForSession(session, SessionPlayMode.SinglePlayer, () => Array.Empty<Gamepad>());

            Assert.That(coop, Is.False);
            Assert.That(rig.IsCooperative, Is.False);
            Assert.That(rig.Player2Bus, Is.Null);
            Assert.That(rig.Player2Camera, Is.Null);
            Assert.That(rig.Player1Bus, Is.SameAs(bus));

            var player1Camera = cameraFollow.GetComponent<UnityEngine.Camera>();
            Assert.That(player1Camera.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            Assert.That(cameraFollow.HasExplicitAssignment, Is.False);

            bool coopWithNoPads = rig.InitializeForSession(session, SessionPlayMode.Cooperative, () => Array.Empty<Gamepad>());

            Assert.That(coopWithNoPads, Is.False);
            Assert.That(rig.IsCooperative, Is.False);
            Assert.That(rig.Player2Bus, Is.Null);
            Assert.That(rig.Player2Camera, Is.Null);
            Assert.That(player1Camera.rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
            Assert.That(GameObject.Find("Bus_P2"), Is.Null);
            Assert.That(GameObject.Find("Main Camera P2"), Is.Null);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Rig_CooperativeWithGamepads_BuildsPlayer2BusCameraAudioInputAndProgression(int gamepadCount)
        {
            CreateSpawnStopTrigger();

            ShiftSessionController session = CreateSessionRig(
                out BusController player1Bus,
                out BusInputReader player1Input,
                out _,
                out BusOccupancyDynamics player1Occupancy,
                out _,
                out BusCosmeticsVisualizer player1Cosmetics,
                out CameraFollow player1Camera);

            var pads = new List<Gamepad>(gamepadCount);
            for (int i = 0; i < gamepadCount; i++)
            {
                pads.Add(AddGamepad("Pad_Rig_" + i));
            }

            CoopRuntimeRig rig = CreateRig();
            bool coop = rig.InitializeForSession(
                session,
                SessionPlayMode.Cooperative,
                () => pads);

            Assert.That(coop, Is.True);
            Assert.That(rig.IsCooperative, Is.True);
            Assert.That(rig.Player2Bus, Is.Not.Null);
            Assert.That(rig.Player2Camera, Is.Not.Null);
            Assert.That(rig.Player2Bus.name, Is.EqualTo("Bus_P2"));

            Vector3 spawn = rig.Player2Bus.transform.position;
            Assert.That(spawn.x, Is.EqualTo(100f).Within(0.5f), "El spawn cooperativo debe usar la parada configurada.");
            Assert.That(spawn.z, Is.EqualTo(50f).Within(0.5f), "El spawn cooperativo debe usar la parada configurada.");
            Assert.That(spawn.y, Is.EqualTo(0.49f).Within(1.0f), "El spawn cooperativo debe quedar a ras de suelo.");

            Assert.That(rig.Player2Input, Is.Not.Null);
            Assert.That(rig.Player2Input.HasExplicitAssignment, Is.True);
            Assert.That(rig.Player2Input.PlayerSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(rig.Player2Bus.InputReader, Is.SameAs(rig.Player2Input));
            Assert.That(rig.Player2DoorController, Is.Not.Null);
            Assert.That(rig.Player2DoorController.InputReader, Is.SameAs(rig.Player2Input));
            Assert.That(rig.Player2DoorController.BusController, Is.SameAs(rig.Player2Bus));
            Assert.That(rig.Player2OccupancyDynamics, Is.Not.Null);
            Assert.That(rig.Player2OccupancyDynamics.BusController, Is.SameAs(rig.Player2Bus));

            Assert.That(rig.Player2Bus.AudioStereoPan, Is.EqualTo(CoopRuntimeRig.P2StereoPan).Within(PanTolerance));
            Assert.That(rig.Player2Bus.UseNonSpatialCoopAudio, Is.True);
            Assert.That(player1Bus.AudioStereoPan, Is.EqualTo(CoopRuntimeRig.P1StereoPan).Within(PanTolerance));
            Assert.That(player1Bus.UseNonSpatialCoopAudio, Is.True);

            Assert.That(rig.Player2DoorController.AudioStereoPan, Is.EqualTo(CoopRuntimeRig.P2StereoPan).Within(PanTolerance));
            Assert.That(rig.Player2DoorController.UseNonSpatialCoopAudio, Is.True);
            Assert.That(rig.Player2CollisionMonitor, Is.Not.Null);
            Assert.That(rig.Player2CollisionMonitor.AudioStereoPan, Is.EqualTo(CoopRuntimeRig.P2StereoPan).Within(PanTolerance));
            Assert.That(rig.Player2CollisionMonitor.UseNonSpatialCoopAudio, Is.True);

            Assert.That(rig.Player2CosmeticsVisualizer, Is.Not.Null);
            Assert.That(player1Cosmetics, Is.Not.Null);
            Assert.That(rig.Player2CosmeticsVisualizer.AppliedPaintId, Is.EqualTo(player1Cosmetics.AppliedPaintId));
            Assert.That(rig.Player2CosmeticsVisualizer.AppliedAccessoryId, Is.EqualTo(player1Cosmetics.AppliedAccessoryId));
            Assert.That(rig.Player2CosmeticsVisualizer.AppliedPrimaryColor, Is.EqualTo(player1Cosmetics.AppliedPrimaryColor));
            Assert.That(rig.Player2CosmeticsVisualizer.AppliedSecondaryColor, Is.EqualTo(player1Cosmetics.AppliedSecondaryColor));

            AppliedUpgradeModifiers applied = session.ActiveUpgradeModifiers;
            Assert.That(rig.Player2OccupancyDynamics.UpgradeModifiers.HandlingLevel, Is.EqualTo(applied.HandlingLevel));
            Assert.That(rig.Player2OccupancyDynamics.UpgradeModifiers.AccelerationMultiplier, Is.EqualTo(applied.AccelerationMultiplier).Within(1e-9));
            Assert.That(rig.Player1OccupancyDynamics.UpgradeModifiers.AccelerationMultiplier, Is.EqualTo(applied.AccelerationMultiplier).Within(1e-9));
            Assert.That(
                rig.Player2OccupancyDynamics.UpgradeModifiers.AccelerationMultiplier,
                Is.EqualTo(player1Occupancy.UpgradeModifiers.AccelerationMultiplier).Within(1e-9));

            int player1Layer = player1Bus.gameObject.layer;
            int player2Layer = rig.Player2Bus.gameObject.layer;
            Assert.That(
                Physics.GetIgnoreLayerCollision(player1Layer, player2Layer),
                Is.False,
                "Los autobuses cooperativos deben mantener la colision por capas.");
            Assert.That(
                Physics.GetIgnoreCollision(player1Bus.GetComponent<Collider>(), rig.Player2Bus.GetComponent<Collider>()),
                Is.False,
                "No debe usarse Physics.IgnoreCollision entre los colliders de P1 y P2.");

            var player2CameraComponent = rig.Player2Camera.GetComponent<UnityEngine.Camera>();
            Assert.That(player2CameraComponent, Is.Not.Null);
            Assert.That(rig.Player2Camera.name, Is.EqualTo("Main Camera P2"));
            Assert.That(player2CameraComponent.rect, Is.EqualTo(CoopRuntimeRig.P2ViewportRect));
            var player2Listener = rig.Player2Camera.GetComponent<AudioListener>();
            Assert.That(player2Listener, Is.Not.Null);
            Assert.That(player2Listener.enabled, Is.False);
            Assert.That(rig.Player2Camera.gameObject.tag, Is.EqualTo("Untagged"));
            Assert.That(rig.Player2Camera.Target, Is.SameAs(rig.Player2Bus.transform));

            var player1CameraComponent = player1Camera.GetComponent<UnityEngine.Camera>();
            Assert.That(player1CameraComponent.rect, Is.EqualTo(CoopRuntimeRig.P1ViewportRect));
            Assert.That(player1Camera.gameObject.tag, Is.EqualTo("MainCamera"));
            Assert.That(rig.Player1Input, Is.SameAs(player1Input));
            Assert.That(player1Input.HasExplicitAssignment, Is.True);
        }

        [Test]
        public void PauseMenu_CoopOwnerIsExclusive_IgnoresOtherPlayerAndResumesWithOwnerInput()
        {
            var pads = new List<Gamepad> { AddGamepad("Pad_Pause_A"), AddGamepad("Pad_Pause_B") };
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(2);

            PauseMenuController pause = CreatePauseRig(
                out GameObject pausePanel,
                out _,
                out _,
                out _);

            CameraFollow player1Camera = CreateCameraFollow("Pause_Camera_P1");
            CameraFollow player2Camera = CreateCameraFollow("Pause_Camera_P2");
            BusInputReader player1Input = CreateInputReader("Pause_Input_P1");
            BusInputReader player2Input = CreateInputReader("Pause_Input_P2");

            player1Input.ApplyCoopAssignment(plan.Player1);
            player2Input.ApplyCoopAssignment(plan.Player2);

            pause.SetGamepadsProviderForTest(() => pads);
            pause.ConfigureCoopParticipants(plan, player2Camera, player2Input);

            var so = new UnityEditor.SerializedObject(pause);
            so.FindProperty("_cameraFollow").objectReferenceValue = player1Camera;
            so.FindProperty("_busInputReader").objectReferenceValue = player1Input;
            so.ApplyModifiedPropertiesWithoutUndo();

            pause.PauseForOwner(CoopPlayerSlot.Player2);

            Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(pause.IsCoopPauseActive, Is.True);
            Assert.That(pause.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.True);
            Assert.That(player1Camera.IsMenuOpen, Is.True);
            Assert.That(player2Camera.IsMenuOpen, Is.True);

            // Start/Cancel del mando de P1 no deben cerrar la pausa del dueno P2.
            QueuePressed(pads[1], pads[0], pads[0], GamepadButton.Start);
            _pauseUpdate.Invoke(pause, null);
            Assert.That(pause.IsPaused, Is.True);
            Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));

            QueuePressed(pads[1], pads[0], pads[0], GamepadButton.East);
            _pauseUpdate.Invoke(pause, null);
            Assert.That(pause.IsPaused, Is.True);
            Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));

            // Start del mando de P2 reanuda la partida y libera el dueno.
            QueuePressed(pads[0], pads[1], pads[1], GamepadButton.Start);
            _pauseUpdate.Invoke(pause, null);

            Assert.That(pause.IsPaused, Is.False);
            Assert.That(pause.ActivePauseOwner, Is.Null);
            Assert.That(pausePanel.activeSelf, Is.False);
            Assert.That(player1Camera.IsMenuOpen, Is.False);
            Assert.That(player2Camera.IsMenuOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void PauseMenu_SettingsPropagation_UpdatesSecondaryCameraAndInput()
        {
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(2);

            PauseMenuController pause = CreatePauseRig(
                out _,
                out _,
                out _,
                out _);

            CameraFollow player1Camera = CreateCameraFollow("Settings_Camera_P1");
            CameraFollow player2Camera = CreateCameraFollow("Settings_Camera_P2");
            BusInputReader player1Input = CreateInputReader("Settings_Input_P1");
            BusInputReader player2Input = CreateInputReader("Settings_Input_P2");

            Slider cameraSlider = CreateSlider("Slider_Camera", 1.75f);
            Slider gamepadSlider = CreateSlider("Slider_Gamepad", 2.25f);
            Toggle inverseToggle = CreateToggle("Toggle_Inverse", true);

            pause.ConfigureCoopParticipants(plan, player2Camera, player2Input);

            var so = new UnityEditor.SerializedObject(pause);
            so.FindProperty("_cameraFollow").objectReferenceValue = player1Camera;
            so.FindProperty("_busInputReader").objectReferenceValue = player1Input;
            so.FindProperty("_cameraSensitivitySlider").objectReferenceValue = cameraSlider;
            so.FindProperty("_gamepadCameraSensitivitySlider").objectReferenceValue = gamepadSlider;
            so.FindProperty("_inverseSteeringToggle").objectReferenceValue = inverseToggle;
            so.FindProperty("_careerManager").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            _applySettings.Invoke(pause, null);

            Assert.That(player1Camera.SensitivityMultiplier, Is.EqualTo(1.75f).Within(ValueTolerance));
            Assert.That(player1Camera.GamepadSensitivityMultiplier, Is.EqualTo(2.25f).Within(ValueTolerance));
            Assert.That(player2Camera.SensitivityMultiplier, Is.EqualTo(1.75f).Within(ValueTolerance));
            Assert.That(player2Camera.GamepadSensitivityMultiplier, Is.EqualTo(2.25f).Within(ValueTolerance));
            Assert.That(player1Input.InvertSteering, Is.True);
            Assert.That(player2Input.InvertSteering, Is.True);
        }

        [Test]
        public void PauseMenu_UiInputDevices_AreRestoredToNullOnResumeAbandonDestroyAndDirectRestore()
        {
            Gamepad pad0 = AddGamepad("Pad_Ui_Restore");

            PauseMenuController pause = CreatePauseRig(
                out _,
                out _,
                out _,
                out _);

            var eventSystemGo = new GameObject("EventSystem_CoopRestore", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            var eventSystem = eventSystemGo.GetComponent<EventSystem>();
            var module = eventSystemGo.GetComponent<InputSystemUIInputModule>();

            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(esOnEnable, Is.Not.Null);
            Assert.That(esOnDisable, Is.Not.Null);
            esOnEnable.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            module.AssignDefaultActions();
            Assert.That(module.actionsAsset, Is.Not.Null, "El modulo UI sintetico debe tener actionsAsset.");

            // Se inyecta la cache privada para no depender de que currentInputModule se resuelva en EditMode.
            FieldInfo uiModuleField = typeof(PauseMenuController).GetField(
                "_uiInputModule",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(uiModuleField, Is.Not.Null, "Debe existir PauseMenuController._uiInputModule.");
            uiModuleField.SetValue(pause, module);

            try
            {
                module.actionsAsset.devices = new ReadOnlyArray<InputDevice>(new InputDevice[] { pad0 });
                Assert.That(module.actionsAsset.devices.HasValue, Is.True);

                pause.RestoreUiInputDevices();
                Assert.That(module.actionsAsset.devices.HasValue, Is.False, "RestoreUiInputDevices debe limpiar los dispositivos de UI.");

                module.actionsAsset.devices = new ReadOnlyArray<InputDevice>(new InputDevice[] { pad0 });
                pause.Resume();
                Assert.That(module.actionsAsset.devices.HasValue, Is.False, "Resume debe restaurar los dispositivos de UI.");

                module.actionsAsset.devices = new ReadOnlyArray<InputDevice>(new InputDevice[] { pad0 });
                pause.Abandon();
                Assert.That(module.actionsAsset.devices.HasValue, Is.False, "Abandon debe restaurar los dispositivos de UI.");

                module.actionsAsset.devices = new ReadOnlyArray<InputDevice>(new InputDevice[] { pad0 });
                MethodInfo onDestroy = typeof(PauseMenuController).GetMethod(
                    "OnDestroy",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(onDestroy, Is.Not.Null);
                onDestroy.Invoke(pause, null);
                Assert.That(module.actionsAsset.devices.HasValue, Is.False, "OnDestroy debe restaurar los dispositivos de UI.");
            }
            finally
            {
                esOnDisable.Invoke(eventSystem, null);
            }
        }

        private Slider CreateSlider(string name, float value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            _createdObjects.Add(go);
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 4f;
            slider.wholeNumbers = false;
            slider.SetValueWithoutNotify(value);
            return slider;
        }

        private Toggle CreateToggle(string name, bool value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            _createdObjects.Add(go);
            var toggle = go.GetComponent<Toggle>();
            toggle.SetIsOnWithoutNotify(value);
            return toggle;
        }
    }
}
