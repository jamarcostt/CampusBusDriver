using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class GamepadMenuNavigationRuntimeTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        private List<Object> _createdObjects;
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            _createdObjects = new List<Object>();
            Time.timeScale = 1f;
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_GamepadNavTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            InputDeviceModeTracker.ResetForTest();
            Time.timeScale = 1f;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            if (!string.IsNullOrEmpty(_tempDirectory) && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, true);
                }
                catch
                {
                    // Ignorar bloqueos temporales de ficheros en Temp.
                }
            }
        }

        [Test]
        public void PauseMenuController_StartButtonTogglesPause_AndButtonEastBacksOutOfSettingsThenResumes()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                GameObject root = new GameObject("PauseMenuTestRoot");
                _createdObjects.Add(root);

                GameObject pausePanel = CreateUiObject("Panel_PauseMenu", root.transform);
                GameObject pauseCardRoot = CreateUiObject("PauseCardRoot", pausePanel.transform);
                GameObject settingsPanel = CreateUiObject("Panel_PauseSettings", pausePanel.transform);
                settingsPanel.SetActive(false);

                Button resumeBtn = CreateButton("Btn_Resume", pauseCardRoot.transform);
                Button restartBtn = CreateButton("Btn_Restart", pauseCardRoot.transform);
                Button abandonBtn = CreateButton("Btn_Abandon", pauseCardRoot.transform);
                Button settingsBtn = CreateButton("Btn_Settings", pauseCardRoot.transform);
                Button settingsControlBtn = CreateButton("Btn_SettingsControl", settingsPanel.transform);
            Button settingsBackBtn = CreateButton("Btn_SettingsBack", settingsPanel.transform);

                PauseMenuController pauseController = root.AddComponent<PauseMenuController>();
                pauseController.SetReferences(null, pausePanel, resumeBtn, restartBtn, abandonBtn, null);

                var so = new UnityEditor.SerializedObject(pauseController);
                so.FindProperty("_pauseCardRoot").objectReferenceValue = pauseCardRoot;
                so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
                so.FindProperty("_settingsButton").objectReferenceValue = settingsBtn;
                so.FindProperty("_settingsBackButton").objectReferenceValue = settingsBackBtn;
                so.ApplyModifiedPropertiesWithoutUndo();

                MethodInfo updateMethod = typeof(PauseMenuController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                // Frame base limpio
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();

                // Start abre pausa
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.Start, true));
                InputSystem.Update();
                updateMethod.Invoke(pauseController, null);

                Assert.That(pauseController.IsPaused, Is.True);
                Assert.That(pausePanel.activeSelf, Is.True);

                // Start cierra pausa
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.Start, true));
                InputSystem.Update();
                updateMethod.Invoke(pauseController, null);

                Assert.That(pauseController.IsPaused, Is.False);
                Assert.That(pausePanel.activeSelf, Is.False);
                Assert.That(PauseMenuController.ClosedFrame, Is.EqualTo(Time.frameCount));

                // Reabrir pausa y abrir Ajustes
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.Start, true));
                InputSystem.Update();
                updateMethod.Invoke(pauseController, null);

                Assert.That(pauseController.IsPaused, Is.True);
                pauseController.OpenSettings();
                Assert.That(settingsPanel.activeSelf, Is.True);
                Assert.That(pauseCardRoot.activeSelf, Is.False);

                // Primera pulsacion de buttonEast: cierra Ajustes pero mantiene pausa
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(pauseController, null);

                Assert.That(settingsPanel.activeSelf, Is.False);
                Assert.That(pauseCardRoot.activeSelf, Is.True);
                Assert.That(pauseController.IsPaused, Is.True);

                // Segunda pulsacion de buttonEast (otro frame): Resume() y actualiza ClosedFrame
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(pauseController, null);

                Assert.That(pauseController.IsPaused, Is.False);
                Assert.That(pausePanel.activeSelf, Is.False);
                Assert.That(PauseMenuController.ClosedFrame, Is.EqualTo(Time.frameCount));
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void PauseMenuController_FocusesInGamepadMode_AndDoesNotIntrudeInKeyboardMouseMode()
        {
            InputDeviceModeTracker.EnsureInitialized();

            GameObject eventSystemGo = new GameObject("EventSystem_Test", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            GameObject root = new GameObject("PauseMenuFocusTestRoot");
            _createdObjects.Add(root);

            GameObject pausePanel = CreateUiObject("Panel_PauseMenu", root.transform);
            GameObject pauseCardRoot = CreateUiObject("PauseCardRoot", pausePanel.transform);
            GameObject settingsPanel = CreateUiObject("Panel_PauseSettings", pausePanel.transform);
            settingsPanel.SetActive(false);

            Button resumeBtn = CreateButton("Btn_Resume", pauseCardRoot.transform);
            Button restartBtn = CreateButton("Btn_Restart", pauseCardRoot.transform);
            Button abandonBtn = CreateButton("Btn_Abandon", pauseCardRoot.transform);
            Button settingsBtn = CreateButton("Btn_Settings", pauseCardRoot.transform);
            Button settingsControlBtn = CreateButton("Btn_SettingsControl", settingsPanel.transform);
            Button settingsBackBtn = CreateButton("Btn_SettingsBack", settingsPanel.transform);

            PauseMenuController pauseController = root.AddComponent<PauseMenuController>();
            pauseController.SetReferences(null, pausePanel, resumeBtn, restartBtn, abandonBtn, null);

            var so = new UnityEditor.SerializedObject(pauseController);
            so.FindProperty("_pauseCardRoot").objectReferenceValue = pauseCardRoot;
            so.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("_settingsBackButton").objectReferenceValue = settingsBackBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            MethodInfo awakeMethod = typeof(PauseMenuController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo onDestroyMethod = typeof(PauseMenuController).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
            awakeMethod?.Invoke(pauseController, null);
            try
            {
                // 1. Modo KeyboardMouse: no debe forzar seleccion en EventSystem
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);
                eventSystem.SetSelectedGameObject(null);

                pauseController.Pause();
                Assert.That(pauseController.IsPaused, Is.True);
                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);

                pauseController.OpenSettings();
                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);

                pauseController.CloseSettings();
                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);

                // 2. Cambio a modo Gamepad: debe asignar foco automatico
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(resumeBtn.gameObject));

                pauseController.OpenSettings();
                Assert.That(settingsBackBtn.navigation.mode, Is.EqualTo(Navigation.Mode.None));
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(settingsControlBtn.gameObject));

                pauseController.CloseSettings();
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(settingsBtn.gameObject));

                // 3. Cambio de vuelta a KeyboardMouse: limpia la seleccion
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);
            }
            finally
            {
                onDestroyMethod?.Invoke(pauseController, null);
                esOnDisable?.Invoke(eventSystem, null);
            }
        }

        [Test]
        public void HelpPanelController_ButtonEastClosesHelp_AndUpdatesClosedThisFrame()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                GameObject root = new GameObject("HelpPanelTestRoot");
                _createdObjects.Add(root);

                GameObject helpPanel = CreateUiObject("Panel_HelpModal", root.transform);
                GameObject scrollGo = CreateUiObject("ScrollView", helpPanel.transform);
                ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
                RectTransform viewportRt = CreateUiObject("Viewport", scrollGo.transform).GetComponent<RectTransform>();
                RectTransform contentRt = CreateUiObject("Content", viewportRt).GetComponent<RectTransform>();
                scrollRect.viewport = viewportRt;
                scrollRect.content = contentRt;
                Button backButton = CreateButton("Btn_HelpBack", helpPanel.transform);
                Button startShiftButton = CreateButton("Btn_HelpStart", helpPanel.transform);
                GameObject footerContainer = CreateUiObject("Footer", helpPanel.transform);
                Toggle dontShowToggle = CreateUiObject("Toggle_DontShow", footerContainer.transform).AddComponent<Toggle>();

                HelpPanelController helpController = root.AddComponent<HelpPanelController>();
                helpController.SetReferences(
                    helpPanel,
                    scrollRect,
                    backButton,
                    startShiftButton,
                    footerContainer,
                    dontShowToggle,
                    null,
                    new JsonSaveGameRepository(_tempDirectory));

                MethodInfo updateMethod = typeof(HelpPanelController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                helpController.OpenFromPause();
                Assert.That(helpController.IsVisible, Is.True);
                Assert.That(helpPanel.activeSelf, Is.True);

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(helpController, null);

                Assert.That(helpController.IsVisible, Is.False);
                Assert.That(helpPanel.activeSelf, Is.False);
                Assert.That(helpController.ClosedThisFrame, Is.True);
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void MainMenuUIController_ButtonEastNavigatesBackAcrossSections()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                GameObject careerGo = new GameObject("CareerManager_Test");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-gamepad-test", "Conductor Test");

                GameObject menuGo = new GameObject("MainMenuUIController_Test");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject headerPanel = CreateUiObject("Panel_Header");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");

                var so = new UnityEditor.SerializedObject(mainMenu);
                so.FindProperty("_headerPanel").objectReferenceValue = headerPanel;
                so.ApplyModifiedPropertiesWithoutUndo();

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);

                mainMenu.ShowSection(MainMenuSection.Hub);
                mainMenu.ShowSection(MainMenuSection.Settings);
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Settings));

                MethodInfo updateMethod = typeof(MainMenuUIController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                // Settings -> Hub
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(mainMenu, null);
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

                // Hub -> Profiles
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(mainMenu, null);
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Profiles));

                // Profiles -> Start
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East, true));
                InputSystem.Update();
                updateMethod.Invoke(mainMenu, null);
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Start));
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void ThemedButton_And_UiButtonHoverAnimator_ScaleOnSelectAndRestoreOnDeselect_WithoutMutatingOutline()
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);

            GameObject eventSystemGo = new GameObject("EventSystem_ScaleTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            try
            {
                // 1. ThemedButton
                GameObject themedGo = new GameObject("ThemedButton_Test", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ThemedButton));
                _createdObjects.Add(themedGo);
                RectTransform themedRect = themedGo.GetComponent<RectTransform>();
                ThemedButton themedButton = themedGo.GetComponent<ThemedButton>();
                themedButton.Configure(theme, ButtonRole.Primary);

                // Modo Gamepad: OnSelect hunde a ~0.955f y muestra FocusFrame_Gamepad
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                eventSystem.SetSelectedGameObject(themedGo);
                themedButton.OnSelect(null);
                AdvanceMotorTicks(themedButton);
                Assert.That(themedRect.localScale.x, Is.EqualTo(0.955f).Within(0.015f));
                Transform themedFocus = themedGo.transform.Find("FocusFrame_Gamepad");
                Assert.That(themedFocus != null && themedFocus.gameObject.activeSelf, Is.True);

                eventSystem.SetSelectedGameObject(null);
                themedButton.OnDeselect(null);
                AdvanceMotorTicks(themedButton);
                Assert.That(themedRect.localScale.x, Is.EqualTo(1f).Within(0.01f));
                Assert.That(themedFocus == null || !themedFocus.gameObject.activeSelf, Is.True);

                // Modo KeyboardMouse: OnPointerEnter escala a ~1.03f sin FocusFrame_Gamepad
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
                themedButton.OnPointerEnter(null);
                AdvanceMotorTicks(themedButton);
                Assert.That(themedRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f));
                Assert.That(themedFocus == null || !themedFocus.gameObject.activeSelf, Is.True);

                themedButton.OnPointerExit(null);
                AdvanceMotorTicks(themedButton);
                Assert.That(themedRect.localScale.x, Is.EqualTo(1f).Within(0.01f));

                // 2. UiButtonHoverAnimator (sin mutar Image.color ni Outline.enabled)
                GameObject hoverGo = new GameObject("HoverAnimator_Test", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(UiButtonHoverAnimator));
                _createdObjects.Add(hoverGo);
                RectTransform hoverRect = hoverGo.GetComponent<RectTransform>();
                Image hoverImage = hoverGo.GetComponent<Image>();
                Color initialColor = new Color(0.21f, 0.52f, 0.77f, 0.91f);
                hoverImage.color = initialColor;

                Outline outline = hoverGo.GetComponent<Outline>();
                outline.enabled = true;

                UiButtonHoverAnimator hoverAnimator = hoverGo.GetComponent<UiButtonHoverAnimator>();
                hoverAnimator.Configure(theme);

                // Modo Gamepad: OnSelect hunde a ~0.955f y muestra FocusFrame_Gamepad
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                eventSystem.SetSelectedGameObject(hoverGo);
                hoverAnimator.OnSelect(null);
                AdvanceMotorTicks(hoverAnimator);
                Assert.That(hoverRect.localScale.x, Is.EqualTo(0.955f).Within(0.015f));
                Transform hoverFocus = hoverGo.transform.Find("FocusFrame_Gamepad");
                Assert.That(hoverFocus != null && hoverFocus.gameObject.activeSelf, Is.True);
                Assert.That(hoverImage.color, Is.EqualTo(initialColor));
                Assert.That(outline.enabled, Is.True);

                eventSystem.SetSelectedGameObject(null);
                hoverAnimator.OnDeselect(null);
                AdvanceMotorTicks(hoverAnimator);
                Assert.That(hoverRect.localScale.x, Is.EqualTo(1f).Within(0.01f));
                Assert.That(hoverFocus == null || !hoverFocus.gameObject.activeSelf, Is.True);
                Assert.That(hoverImage.color, Is.EqualTo(initialColor));
                Assert.That(outline.enabled, Is.True);

                // Modo KeyboardMouse: OnPointerEnter escala a ~1.03f
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
                hoverAnimator.OnPointerEnter(null);
                AdvanceMotorTicks(hoverAnimator);
                Assert.That(hoverRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f));

                hoverAnimator.OnPointerExit(null);
                AdvanceMotorTicks(hoverAnimator);
                Assert.That(hoverRect.localScale.x, Is.EqualTo(1f).Within(0.01f));
            }
            finally
            {
                esOnDisable?.Invoke(eventSystem, null);
            }
        }

        [Test]
        public void InputSystemActions_UiNavigate_IsValueWithDpadAndLeftStick_AndHasNoJoystickOrRightStickBinding()
        {
            const string actionsPath = "Assets/InputSystem_Actions.inputactions";
            InputActionAsset asset = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>(actionsPath);
            Assert.That(asset, Is.Not.Null, $"No se pudo cargar '{actionsPath}'.");

            InputActionMap uiMap = asset.FindActionMap("UI", true);
            InputAction navigateAction = uiMap.FindAction("Navigate", true);

            Assert.That(navigateAction.type, Is.EqualTo(InputActionType.Value));

            bool hasDpadBinding = false;
            bool hasLeftStickBinding = false;
            var bindings = navigateAction.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                string path = bindings[i].path ?? string.Empty;
                string effectivePath = bindings[i].effectivePath ?? string.Empty;
                Assert.That(
                    path.IndexOf("<Gamepad>/rightStick", StringComparison.OrdinalIgnoreCase) < 0 &&
                    effectivePath.IndexOf("<Gamepad>/rightStick", StringComparison.OrdinalIgnoreCase) < 0,
                    Is.True,
                    $"UI/Navigate no debe tener binding a <Gamepad>/rightStick (encontrado '{path}').");

                Assert.That(
                    path.IndexOf("<Joystick>/stick", StringComparison.OrdinalIgnoreCase) < 0 &&
                    effectivePath.IndexOf("<Joystick>/stick", StringComparison.OrdinalIgnoreCase) < 0,
                    Is.True,
                    $"UI/Navigate no debe tener binding a <Joystick>/stick (encontrado '{path}').");

                if (string.Equals(path, "<Gamepad>/dpad", StringComparison.OrdinalIgnoreCase))
                {
                    hasDpadBinding = true;
                }

                if (path.StartsWith("<Gamepad>/leftStick", StringComparison.OrdinalIgnoreCase))
                {
                    hasLeftStickBinding = true;
                }
            }

            Assert.That(hasDpadBinding, Is.True, "UI/Navigate debe incluir un binding a <Gamepad>/dpad.");
            Assert.That(hasLeftStickBinding, Is.True, "UI/Navigate debe incluir bindings a <Gamepad>/leftStick.");
        }

        [Test]
        public void GamepadUiNavigationHelper_HandleDpadNavigationAssist_SelectsDefaultControlWhenSelectionIsNull()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            EventSystem eventSystem = null;
            MethodInfo esOnDisable = null;
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                InputDeviceModeTracker.EnsureInitialized();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

                GameObject esGo = new GameObject("EventSystem_DpadAssistNullTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _createdObjects.Add(esGo);
                eventSystem = esGo.GetComponent<EventSystem>();
                MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
                esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                esOnEnable?.Invoke(eventSystem, null);
                EventSystem.current = eventSystem;

                GameObject panel = CreateUiObject("Panel_DpadAssistNull");
                Button defaultBtn = CreateButton("Btn_Default", panel.transform);
                CreateButton("Btn_Secondary", panel.transform);

                eventSystem.SetSelectedGameObject(null);
                Assert.That(eventSystem.currentSelectedGameObject, Is.Null);

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();

                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.DpadDown, true));
                InputSystem.Update();

                GamepadUiNavigationHelper.HandleDpadNavigationAssist(
                    panel.transform,
                    () => GamepadUiNavigationHelper.SelectFirstInteractable(defaultBtn));

                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(defaultBtn.gameObject));
            }
            finally
            {
                if (eventSystem != null)
                {
                    esOnDisable?.Invoke(eventSystem, null);
                }
                inputFixture.TearDown();
            }
        }

        [Test]
        public void GamepadUiNavigationHelper_HandleDpadNavigationAssist_MovesFocusToClosestEligibleHalfPlaneSelectable_WithInterleavedZeroLeftStick()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            EventSystem eventSystem = null;
            MethodInfo esOnDisable = null;
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                InputDeviceModeTracker.EnsureInitialized();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

                GameObject esGo = new GameObject("EventSystem_DpadAssistHalfPlaneTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _createdObjects.Add(esGo);
                eventSystem = esGo.GetComponent<EventSystem>();
                MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
                esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                esOnEnable?.Invoke(eventSystem, null);
                EventSystem.current = eventSystem;

                GameObject panel = CreateUiObject("Panel_DpadAssistHalfPlane");

                Button currentBtn = CreateButton("Btn_Current", panel.transform);
                currentBtn.transform.position = new Vector3(0f, 0f, 0f);
                currentBtn.navigation = new Navigation { mode = Navigation.Mode.Explicit };

                Button excludedCloserBtn = CreateButton("Btn_ExcludedCloser", panel.transform);
                excludedCloserBtn.transform.position = new Vector3(50f, 0f, 0f);
                excludedCloserBtn.navigation = new Navigation { mode = Navigation.Mode.None };

                Button closestEligibleBtn = CreateButton("Btn_ClosestEligible", panel.transform);
                closestEligibleBtn.transform.position = new Vector3(120f, 10f, 0f);
                closestEligibleBtn.navigation = new Navigation { mode = Navigation.Mode.Explicit };

                Button fartherEligibleBtn = CreateButton("Btn_FartherEligible", panel.transform);
                fartherEligibleBtn.transform.position = new Vector3(300f, 0f, 0f);
                fartherEligibleBtn.navigation = new Navigation { mode = Navigation.Mode.Explicit };

                eventSystem.SetSelectedGameObject(currentBtn.gameObject);

                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = Vector2.zero });
                InputSystem.Update();

                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = Vector2.zero }.WithButton(GamepadButton.DpadRight, true));
                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = Vector2.zero }.WithButton(GamepadButton.DpadRight, true));
                InputSystem.Update();

                GamepadUiNavigationHelper.HandleDpadNavigationAssist(panel.transform, () => false);

                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(closestEligibleBtn.gameObject));
            }
            finally
            {
                if (eventSystem != null)
                {
                    esOnDisable?.Invoke(eventSystem, null);
                }
                inputFixture.TearDown();
            }
        }

        [Test]
        public void MainMenuUIController_CalendarSection_L1AndR1SwitchMonthsClampedTo1And12()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                GameObject careerGo = new GameObject("CareerManager_CalendarTest");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-calendar-gamepad", "Conductor Calendario");

                GameObject menuGo = new GameObject("MainMenuUIController_CalendarTest");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);

                mainMenu.OpenAnnualCalendar();
                mainMenu.SelectAnnualMonth(1);
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));

                MethodInfo updateMethod = typeof(MainMenuUIController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                // L1 en mes 1 se mantiene acotado a 1
                PressGamepadButtonAndInvokeUpdate(gamepad, GamepadButton.LeftShoulder, updateMethod, mainMenu);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));

                // R1 avanza de mes (1 -> 2 -> 3)
                PressGamepadButtonAndInvokeUpdate(gamepad, GamepadButton.RightShoulder, updateMethod, mainMenu);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(2));

                PressGamepadButtonAndInvokeUpdate(gamepad, GamepadButton.RightShoulder, updateMethod, mainMenu);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(3));

                // R1 en mes 12 se mantiene acotado a 12
                mainMenu.SelectAnnualMonth(12);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(12));

                PressGamepadButtonAndInvokeUpdate(gamepad, GamepadButton.RightShoulder, updateMethod, mainMenu);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(12));

                // L1 retrocede de mes (12 -> 11)
                PressGamepadButtonAndInvokeUpdate(gamepad, GamepadButton.LeftShoulder, updateMethod, mainMenu);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(11));
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void RightStickY_ScrollsSettingsAndHelpPanelInBothModes()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                // 1. MainMenuUIController en seccion Settings
                GameObject careerGo = new GameObject("CareerManager_ScrollTest");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-scroll-gamepad", "Conductor Scroll");

                GameObject menuGo = new GameObject("MainMenuUIController_ScrollTest");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");
                ScrollRect settingsScroll = CreateScrollableScrollRect("SettingsScrollView", settingsPanel.transform);

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);
                mainMenu.ShowSection(MainMenuSection.Settings);

                MethodInfo menuUpdateMethod = typeof(MainMenuUIController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(menuUpdateMethod, Is.Not.Null);

                settingsScroll.verticalNormalizedPosition = 0.5f;
                float beforeMenuDown = settingsScroll.verticalNormalizedPosition;
                InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, -1f) });
                InputSystem.Update();
                menuUpdateMethod.Invoke(mainMenu, null);
                Assert.That(settingsScroll.verticalNormalizedPosition, Is.LessThan(beforeMenuDown));

                float beforeMenuUp = settingsScroll.verticalNormalizedPosition;
                InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, 1f) });
                InputSystem.Update();
                menuUpdateMethod.Invoke(mainMenu, null);
                Assert.That(settingsScroll.verticalNormalizedPosition, Is.GreaterThan(beforeMenuUp));

                // 2. HelpPanelController en ambos modos (PauseMenu y ShiftStart)
                GameObject helpRoot = new GameObject("HelpPanelScrollTestRoot");
                _createdObjects.Add(helpRoot);

                GameObject helpPanel = CreateUiObject("Panel_HelpModal", helpRoot.transform);
                ScrollRect helpScroll = CreateScrollableScrollRect("HelpScrollView", helpPanel.transform);
                Button backButton = CreateButton("Btn_HelpBack", helpPanel.transform);
                Button startShiftButton = CreateButton("Btn_HelpStart", helpPanel.transform);
                GameObject footerContainer = CreateUiObject("Footer", helpPanel.transform);
                Toggle dontShowToggle = CreateUiObject("Toggle_DontShow", footerContainer.transform).AddComponent<Toggle>();

                HelpPanelController helpController = helpRoot.AddComponent<HelpPanelController>();
                helpController.SetReferences(
                    helpPanel,
                    helpScroll,
                    backButton,
                    startShiftButton,
                    footerContainer,
                    dontShowToggle,
                    null,
                    new JsonSaveGameRepository(_tempDirectory));

                MethodInfo helpUpdateMethod = typeof(HelpPanelController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(helpUpdateMethod, Is.Not.Null);

                // Modo PauseMenu
                helpController.OpenFromPause();
                Assert.That(helpController.CurrentSnapshot.Mode, Is.EqualTo(CampusBusDriver.Core.Help.HelpPanelMode.PauseMenu));
                AssertHelpScrollRespondsToRightStick(gamepad, helpScroll, helpUpdateMethod, helpController);
                helpController.ForceCloseSilently();

                // Modo ShiftStart
                Assert.That(helpController.TryOpenAtShiftStart(), Is.True);
                Assert.That(helpController.CurrentSnapshot.Mode, Is.EqualTo(CampusBusDriver.Core.Help.HelpPanelMode.ShiftStart));
                AssertHelpScrollRespondsToRightStick(gamepad, helpScroll, helpUpdateMethod, helpController);
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test]
        public void RightStickY_ScrollsAchievementsSection()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();

                GameObject careerGo = new GameObject("CareerManager_AchievementsScrollTest");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-achievements-scroll", "Conductor Logros");

                GameObject menuGo = new GameObject("MainMenuUIController_AchievementsScrollTest");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");
                GameObject achievementsPanel = CreateUiObject("Panel_AchievementsModal");
                ScrollRect achievementsScroll = CreateScrollableScrollRect("Scroll_Achievements", achievementsPanel.transform);

                var so = new UnityEditor.SerializedObject(mainMenu);
                so.FindProperty("_achievementsPanel").objectReferenceValue = achievementsPanel;
                so.ApplyModifiedPropertiesWithoutUndo();

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);
                mainMenu.ShowSection(MainMenuSection.Achievements);

                MethodInfo menuUpdateMethod = typeof(MainMenuUIController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(menuUpdateMethod, Is.Not.Null);

                // Al entrar en Logros, el scroll debe arrancar arriba.
                Assert.That(achievementsScroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(0.001f));

                achievementsScroll.verticalNormalizedPosition = 0.5f;
                float beforeDown = achievementsScroll.verticalNormalizedPosition;
                InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, -1f) });
                InputSystem.Update();
                menuUpdateMethod.Invoke(mainMenu, null);
                Assert.That(achievementsScroll.verticalNormalizedPosition, Is.LessThan(beforeDown));

                float beforeUp = achievementsScroll.verticalNormalizedPosition;
                InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, 1f) });
                InputSystem.Update();
                menuUpdateMethod.Invoke(mainMenu, null);
                Assert.That(achievementsScroll.verticalNormalizedPosition, Is.GreaterThan(beforeUp));
            }
            finally
            {
                inputFixture.TearDown();
            }
        }

        [Test, Category("Scene")]
        public void IntegratedAndMainMenuScenes_ScrollbarsAndBackButtons_HaveNavigationNone_AndAreNeverSelected()
        {
            VerifyBackAndScrollbarsExcluded(MainMenuScenePath);
            VerifyBackAndScrollbarsExcluded(IntegratedScenePath);
        }

        [Test, Category("Scene")]
        public void IntegratedAndMainMenuScenes_HaveValidInputSystemUIInputModule_AndNoDisabledButtonNavigation()
        {
            VerifySceneNavigationAndInputModule(MainMenuScenePath);
            VerifySceneNavigationAndInputModule(IntegratedScenePath);
        }

        private void VerifySceneNavigationAndInputModule(string scenePath)
        {
            Scene scene = OpenForInspection(scenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"No se pudo abrir '{scenePath}'.");

                var modules = new List<InputSystemUIInputModule>();
                var disabledNavButtons = new List<string>();

                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    modules.AddRange(roots[i].GetComponentsInChildren<InputSystemUIInputModule>(true));

                    Button[] buttons = roots[i].GetComponentsInChildren<Button>(true);
                    for (int b = 0; b < buttons.Length; b++)
                    {
                        if (!IsBackOrReturnButton(buttons[b]) &&
                            buttons[b].navigation.mode == Navigation.Mode.None)
                        {
                            disabledNavButtons.Add(buttons[b].name);
                        }
                    }
                }

                Assert.That(modules.Count, Is.GreaterThan(0), $"'{scenePath}' debe tener un InputSystemUIInputModule.");
                InputSystemUIInputModule module = modules[0];
                Assert.That(module.actionsAsset, Is.Not.Null, $"'{scenePath}': InputSystemUIInputModule.actionsAsset es null.");
                Assert.That(module.move != null && module.move.action != null, Is.True, $"'{scenePath}': InputSystemUIInputModule.move sin accion.");
                Assert.That(module.submit != null && module.submit.action != null, Is.True, $"'{scenePath}': InputSystemUIInputModule.submit sin accion.");
                Assert.That(module.cancel != null && module.cancel.action != null, Is.True, $"'{scenePath}': InputSystemUIInputModule.cancel sin accion.");

                Assert.That(
                    disabledNavButtons,
                    Is.Empty,
                    $"'{scenePath}' tiene botones con Navigation.Mode.None: {string.Join(", ", disabledNavButtons)}");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        private static void PressGamepadButtonAndInvokeUpdate(
            Gamepad gamepad,
            GamepadButton button,
            MethodInfo updateMethod,
            object target)
        {
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            InputSystem.Update();
            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button, true));
            InputSystem.Update();
            updateMethod.Invoke(target, null);
        }

        private static void AssertHelpScrollRespondsToRightStick(
            Gamepad gamepad,
            ScrollRect scrollRect,
            MethodInfo updateMethod,
            HelpPanelController controller)
        {
            scrollRect.verticalNormalizedPosition = 0.5f;
            float beforeDown = scrollRect.verticalNormalizedPosition;
            InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, -1f) });
            InputSystem.Update();
            updateMethod.Invoke(controller, null);
            Assert.That(scrollRect.verticalNormalizedPosition, Is.LessThan(beforeDown));

            float beforeUp = scrollRect.verticalNormalizedPosition;
            InputSystem.QueueStateEvent(gamepad, new GamepadState { rightStick = new Vector2(0f, 1f) });
            InputSystem.Update();
            updateMethod.Invoke(controller, null);
            Assert.That(scrollRect.verticalNormalizedPosition, Is.GreaterThan(beforeUp));
        }

        private ScrollRect CreateScrollableScrollRect(string name, Transform parent)
        {
            GameObject scrollGo = CreateUiObject(name, parent);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.sizeDelta = new Vector2(400f, 300f);

            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.vertical = true;
            scrollRect.horizontal = false;

            RectTransform viewportRt = CreateUiObject("Viewport", scrollGo.transform).GetComponent<RectTransform>();
            viewportRt.sizeDelta = new Vector2(400f, 300f);

            RectTransform contentRt = CreateUiObject("Content", viewportRt).GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(400f, 900f);

            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;
            Canvas.ForceUpdateCanvases();
            return scrollRect;
        }

        private void VerifyBackAndScrollbarsExcluded(string scenePath)
        {
            Scene scene = OpenForInspection(scenePath, out bool openedByTest);
            EventSystem previousEventSystem = EventSystem.current;
            GameObject tempEventSystemGo = null;
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"No se pudo abrir '{scenePath}'.");

                if (EventSystem.current == null)
                {
                    tempEventSystemGo = new GameObject("TempEventSystem_BackCheck", typeof(EventSystem), typeof(InputSystemUIInputModule));
                    EventSystem tempEs = tempEventSystemGo.GetComponent<EventSystem>();
                    esOnEnable?.Invoke(tempEs, null);
                    EventSystem.current = tempEs;
                }

                var invalidControls = new List<string>();
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    Scrollbar[] scrollbars = roots[r].GetComponentsInChildren<Scrollbar>(true);
                    for (int s = 0; s < scrollbars.Length; s++)
                    {
                        CheckExcludedSelectable(scrollbars[s], invalidControls);
                    }

                    Button[] buttons = roots[r].GetComponentsInChildren<Button>(true);
                    for (int b = 0; b < buttons.Length; b++)
                    {
                        if (IsBackOrReturnButton(buttons[b]))
                        {
                            CheckExcludedSelectable(buttons[b], invalidControls);
                        }
                    }
                }

                Assert.That(
                    invalidControls,
                    Is.Empty,
                    $"'{scenePath}' tiene Scrollbars o botones Atrás/Volver con Navigation.Mode != None o seleccionables: {string.Join(", ", invalidControls)}");
            }
            finally
            {
                if (tempEventSystemGo != null)
                {
                    EventSystem tempEs = tempEventSystemGo.GetComponent<EventSystem>();
                    esOnDisable?.Invoke(tempEs, null);
                    Object.DestroyImmediate(tempEventSystemGo);
                }

                if (previousEventSystem != null)
                {
                    EventSystem.current = previousEventSystem;
                }
                CloseIfOpened(scene, openedByTest);
            }
        }

        private static void CheckExcludedSelectable(Selectable selectable, List<string> invalidControls)
        {
            if (selectable == null)
            {
                return;
            }

            if (selectable.navigation.mode != Navigation.Mode.None)
            {
                invalidControls.Add($"{selectable.name} (nav={selectable.navigation.mode})");
                return;
            }

            if (GamepadUiNavigationHelper.IsSelectableEligible(selectable) ||
                GamepadUiNavigationHelper.SelectFirstInteractable(selectable))
            {
                invalidControls.Add($"{selectable.name} (seleccionado por GamepadUiNavigationHelper)");
            }
        }

        private static bool IsBackOrReturnButton(Button button)
        {
            if (button == null || string.IsNullOrEmpty(button.name))
            {
                return false;
            }

            string name = button.name;
            return (name.StartsWith("Btn_", StringComparison.OrdinalIgnoreCase) &&
                    name.EndsWith("Back", StringComparison.OrdinalIgnoreCase)) ||
                   name.IndexOf("Volver", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        [Test]
        public void MainMenuUIController_GamepadDefaultFocus_SelectsExpectedControlOnProfilesCalendarCustomizeShopAndStats()
        {
            InputDeviceModeTracker.EnsureInitialized();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

            GameObject eventSystemGo = new GameObject("EventSystem_DefaultFocusTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            try
            {
                GameObject careerGo = new GameObject("CareerManager_DefaultFocus");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-foco-1", "Conductor Uno");

                GameObject menuGo = new GameObject("MainMenuUIController_DefaultFocus");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject headerPanel = CreateUiObject("Panel_Header");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");

                Button profileSlot0 = CreateButton("Btn_ProfileSlot_0", profilesPanel.transform);
                Button dayCell0 = CreateButton("Btn_AnnualDay_0", calendarPanel.transform);
                Button cosmeticBtn0 = CreateButton("Btn_Cosmetic_0", customizePanel.transform);
                Button upgradeBtn0 = CreateButton("Btn_Upgrade_0", shopPanel.transform);
                Button kpiSeasonProgress = CreateButton("KPI_SeasonProgress", statsPanel.transform);

                var so = new UnityEditor.SerializedObject(mainMenu);
                so.FindProperty("_headerPanel").objectReferenceValue = headerPanel;

                var profileSlotsProp = so.FindProperty("_profileSelectButtons");
                profileSlotsProp.arraySize = 1;
                profileSlotsProp.GetArrayElementAtIndex(0).objectReferenceValue = profileSlot0;

                var dayCellsProp = so.FindProperty("_annualDayCellButtons");
                dayCellsProp.arraySize = 1;
                dayCellsProp.GetArrayElementAtIndex(0).objectReferenceValue = dayCell0;

                var cosmeticBtnsProp = so.FindProperty("_cosmeticButtons");
                cosmeticBtnsProp.arraySize = 1;
                cosmeticBtnsProp.GetArrayElementAtIndex(0).objectReferenceValue = cosmeticBtn0;

                var upgradeBtnsProp = so.FindProperty("_upgradeButtons");
                upgradeBtnsProp.arraySize = 1;
                upgradeBtnsProp.GetArrayElementAtIndex(0).objectReferenceValue = upgradeBtn0;

                var statsKpiProp = so.FindProperty("_statsKpiSelectables");
                statsKpiProp.arraySize = 1;
                statsKpiProp.GetArrayElementAtIndex(0).objectReferenceValue = kpiSeasonProgress;

                so.ApplyModifiedPropertiesWithoutUndo();

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);

                mainMenu.ShowSection(MainMenuSection.Profiles);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(profileSlot0.gameObject));

                mainMenu.ShowSection(MainMenuSection.Calendar);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(dayCell0.gameObject));

                mainMenu.ShowSection(MainMenuSection.Customize);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(cosmeticBtn0.gameObject));

                mainMenu.ShowSection(MainMenuSection.Shop);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(upgradeBtn0.gameObject));

                mainMenu.ShowSection(MainMenuSection.Stats);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(kpiSeasonProgress.gameObject));
            }
            finally
            {
                esOnDisable?.Invoke(eventSystem, null);
            }
        }

        [Test]
        public void MainMenuUIController_CalendarShoulderNavigation_MovesFocusFromMonthTabToDayOne()
        {
            var inputFixture = new InputTestFixture();
            inputFixture.Setup();

            GameObject eventSystemGo = new GameObject("EventSystem_CalendarShoulderTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            try
            {
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                InputDeviceModeTracker.EnsureInitialized();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

                GameObject careerGo = new GameObject("CareerManager_CalendarShoulder");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                careerManager.CreateProfile("perfil-shoulder", "Conductor Meses");

                GameObject menuGo = new GameObject("MainMenuUIController_CalendarShoulder");
                _createdObjects.Add(menuGo);
                MainMenuUIController mainMenu = menuGo.AddComponent<MainMenuUIController>();

                GameObject startPanel = CreateUiObject("Panel_StartScreen");
                GameObject headerPanel = CreateUiObject("Panel_Header");
                GameObject profilesPanel = CreateUiObject("Panel_ProfilesScreen");
                GameObject hubPanel = CreateUiObject("Panel_GameHub");
                GameObject shopPanel = CreateUiObject("Panel_UpgradesModal");
                GameObject customizePanel = CreateUiObject("Panel_CustomizeModal");
                GameObject statsPanel = CreateUiObject("Panel_StatsModal");
                GameObject calendarPanel = CreateUiObject("Panel_AnnualCalendarModal");
                GameObject settingsPanel = CreateUiObject("Panel_SettingsModal");

                Button[] monthButtons = new Button[12];
                for (int i = 0; i < monthButtons.Length; i++)
                {
                    monthButtons[i] = CreateButton($"Btn_AnnualMonth_{i}", calendarPanel.transform);
                }

                Button[] dayCellButtons = new Button[35];
                for (int i = 0; i < dayCellButtons.Length; i++)
                {
                    dayCellButtons[i] = CreateButton($"Btn_AnnualDay_{i}", calendarPanel.transform);
                }

                var so = new UnityEditor.SerializedObject(mainMenu);
                so.FindProperty("_headerPanel").objectReferenceValue = headerPanel;

                var monthsProp = so.FindProperty("_annualMonthButtons");
                monthsProp.arraySize = monthButtons.Length;
                for (int i = 0; i < monthButtons.Length; i++)
                {
                    monthsProp.GetArrayElementAtIndex(i).objectReferenceValue = monthButtons[i];
                }

                var daysProp = so.FindProperty("_annualDayCellButtons");
                daysProp.arraySize = dayCellButtons.Length;
                for (int i = 0; i < dayCellButtons.Length; i++)
                {
                    daysProp.GetArrayElementAtIndex(i).objectReferenceValue = dayCellButtons[i];
                }

                so.ApplyModifiedPropertiesWithoutUndo();

                mainMenu.SetReferences(careerManager);
                mainMenu.SetSectionPanels(
                    profilesPanel,
                    hubPanel,
                    shopPanel,
                    statsPanel,
                    calendarPanel,
                    settingsPanel);
                mainMenu.SetCustomizePanel(customizePanel);
                mainMenu.SetStartPanel(startPanel);

                mainMenu.ShowSection(MainMenuSection.Calendar);
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));

                MethodInfo updateMethod = typeof(MainMenuUIController).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                // Foco en una pestaña de mes (Btn_AnnualMonth_3) y pulsar R1 -> pasa a mes 2 y mueve foco a Día 1 (_annualDayCellButtons[0])
                eventSystem.SetSelectedGameObject(monthButtons[3].gameObject);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(monthButtons[3].gameObject));

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.RightShoulder, true));
                InputSystem.Update();
                updateMethod.Invoke(mainMenu, null);

                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(2));
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(dayCellButtons[0].gameObject));

                // Foco en otra pestaña de mes (Btn_AnnualMonth_5) y pulsar L1 -> vuelve a mes 1 y mueve foco a Día 1 (_annualDayCellButtons[0])
                eventSystem.SetSelectedGameObject(monthButtons[5].gameObject);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(monthButtons[5].gameObject));

                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.LeftShoulder, true));
                InputSystem.Update();
                updateMethod.Invoke(mainMenu, null);

                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(1));
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(dayCellButtons[0].gameObject));
            }
            finally
            {
                esOnDisable?.Invoke(eventSystem, null);
                inputFixture.TearDown();
            }
        }

        [Test, Category("Scene")]
        public void MainMenuScene_CardNextShiftBrief_OpensCalendarAtExactNextShiftDayWithDetailAndFocus()
        {
            Scene mainMenuScene = OpenForInspection(MainMenuScenePath, out bool openedByTest);
            EventSystem createdEventSystem = null;
            EventSystem eventSystem = null;
            bool enabledSceneEventSystem = false;
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                Assert.That(mainMenuScene.IsValid() && mainMenuScene.isLoaded, Is.True);

                eventSystem = Object.FindAnyObjectByType<EventSystem>();
                if (eventSystem == null)
                {
                    GameObject esGo = new GameObject("EventSystem_NextShiftBriefSceneTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
                    _createdObjects.Add(esGo);
                    createdEventSystem = esGo.GetComponent<EventSystem>();
                    esOnEnable?.Invoke(createdEventSystem, null);
                    eventSystem = createdEventSystem;
                }
                else if (!eventSystem.enabled || EventSystem.current != eventSystem)
                {
                    esOnEnable?.Invoke(eventSystem, null);
                    enabledSceneEventSystem = true;
                }
                EventSystem.current = eventSystem;

                InputDeviceModeTracker.EnsureInitialized();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

                MainMenuUIController mainMenu = null;
                GameObject[] roots = mainMenuScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length && mainMenu == null; i++)
                {
                    mainMenu = roots[i].GetComponentInChildren<MainMenuUIController>(true);
                }
                Assert.That(mainMenu, Is.Not.Null, "Falta MainMenuUIController en MainMenuScene.");

                GameObject nextShiftBrief = null;
                for (int i = 0; i < roots.Length && nextShiftBrief == null; i++)
                {
                    Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                    for (int t = 0; t < transforms.Length; t++)
                    {
                        if (transforms[t].name == "Card_NextShiftBrief")
                        {
                            nextShiftBrief = transforms[t].gameObject;
                            break;
                        }
                    }
                }
                Assert.That(nextShiftBrief, Is.Not.Null, "Falta Card_NextShiftBrief en MainMenuScene.");

                Button nextShiftButton = nextShiftBrief.GetComponent<Button>();
                Assert.That(nextShiftButton, Is.Not.Null, "Card_NextShiftBrief debe tener componente Button.");

                GameObject careerGo = new GameObject("CareerManager_NextShiftBriefScene");
                _createdObjects.Add(careerGo);
                CareerManager careerManager = careerGo.AddComponent<CareerManager>();
                careerManager.Initialize(new JsonSaveGameRepository(_tempDirectory));
                mainMenu.SetReferences(careerManager);

                CareerState career = mainMenu.CreateAndSelectProfile("Conductor Próximo Turno");
                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Hub));

                int expectedMonthIndex = AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar);
                ShiftTuning shiftTuning = career.Tuning != null ? career.Tuning.Shift : ShiftTuning.Default;
                AnnualMonthView monthView = AnnualCalendarSchedule.BuildMonth(
                    career.Calendar,
                    career.BaseSeed,
                    expectedMonthIndex,
                    shiftTuning);

                int expectedCellIndex = -1;
                for (int i = 0; i < monthView.Cells.Count; i++)
                {
                    if (monthView.Cells[i].IsCurrent)
                    {
                        expectedCellIndex = i;
                        break;
                    }
                }
                Assert.That(expectedCellIndex, Is.GreaterThanOrEqualTo(0));

                nextShiftButton.onClick.Invoke();

                Assert.That(mainMenu.CurrentSection, Is.EqualTo(MainMenuSection.Calendar));
                Assert.That(mainMenu.SelectedAnnualMonthIndex, Is.EqualTo(expectedMonthIndex));
                Assert.That(mainMenu.SelectedAnnualDayCellIndex, Is.EqualTo(expectedCellIndex));

                var so = new UnityEditor.SerializedObject(mainMenu);
                var dayCellsProp = so.FindProperty("_annualDayCellButtons");
                Assert.That(dayCellsProp, Is.Not.Null);
                Assert.That(expectedCellIndex, Is.LessThan(dayCellsProp.arraySize));
                Button expectedCellButton = dayCellsProp.GetArrayElementAtIndex(expectedCellIndex).objectReferenceValue as Button;
                Assert.That(expectedCellButton, Is.Not.Null);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(expectedCellButton.gameObject));

                TMP_Text detailDateTitle = so.FindProperty("_annualDetailDateTitleText")?.objectReferenceValue as TMP_Text;
                TMP_Text detailSchedule = so.FindProperty("_annualDetailScheduleText")?.objectReferenceValue as TMP_Text;
                Assert.That(detailDateTitle, Is.Not.Null);
                Assert.That(detailDateTitle.text, Is.Not.Null.And.Not.Empty);
                Assert.That(detailSchedule, Is.Not.Null);
                Assert.That(detailSchedule.text, Is.Not.Null.And.Not.Empty);
            }
            finally
            {
                if (createdEventSystem != null)
                {
                    esOnDisable?.Invoke(createdEventSystem, null);
                }
                else if (enabledSceneEventSystem && eventSystem != null)
                {
                    esOnDisable?.Invoke(eventSystem, null);
                }
                CloseIfOpened(mainMenuScene, openedByTest);
            }
        }

        [Test]
        public void GamepadFriendlyInputField_OnProfileName_AllowsFreeNavigationOnSelect_AndEditsOnlyOnSubmit()
        {
            InputDeviceModeTracker.EnsureInitialized();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: false);

            GameObject eventSystemGo = new GameObject("EventSystem_InputFieldTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            try
            {
                GameObject root = CreateUiObject("ProfileInputTestRoot");
                GameObject inputGo = CreateUiObject("Input_ProfileName", root.transform);
                TMP_InputField inputField = inputGo.AddComponent<TMP_InputField>();

                GameObject textChild = CreateUiObject("Text", inputGo.transform);
                TextMeshProUGUI tmpText = textChild.AddComponent<TextMeshProUGUI>();
                inputField.textComponent = tmpText;

                GamepadFriendlyInputField gamepadInput = inputGo.AddComponent<GamepadFriendlyInputField>();
                Button adjacentButton = CreateButton("Btn_CreateProfile", root.transform);

                Navigation nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnDown = adjacentButton
                };
                inputField.navigation = nav;

                MethodInfo inputAwake = typeof(GamepadFriendlyInputField).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
                inputAwake?.Invoke(gamepadInput, null);

                MethodInfo tmpLateUpdate = typeof(TMP_InputField).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo gamepadLateUpdate = typeof(GamepadFriendlyInputField).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

                // 1. OnSelect en modo mando no activa edición
                eventSystem.SetSelectedGameObject(inputGo);
                gamepadInput.OnSelect(new BaseEventData(eventSystem));
                tmpLateUpdate?.Invoke(inputField, null);
                gamepadLateUpdate?.Invoke(gamepadInput, null);

                Assert.That(gamepadInput.IsEditingWithGamepad, Is.False);
                Assert.That(inputField.isFocused, Is.False);

                // 2. OnMove permite mover el foco hacia fuera libremente
                var moveEvent = new AxisEventData(eventSystem) { moveDir = MoveDirection.Down };
                gamepadInput.OnMove(moveEvent);
                Assert.That(moveEvent.used, Is.True);
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(adjacentButton.gameObject));

                // 3. Al volver a seleccionar y confirmar con OnSubmit, activa edición
                eventSystem.SetSelectedGameObject(inputGo);
                gamepadInput.OnSelect(new BaseEventData(eventSystem));
                gamepadInput.OnSubmit(new BaseEventData(eventSystem));
                tmpLateUpdate?.Invoke(inputField, null);

                Assert.That(inputField.isFocused, Is.True);
                Assert.That(gamepadInput.IsEditingWithGamepad, Is.True);

                // 4. ExitEditModeIfActive() cierra el modo edición
                bool exited = gamepadInput.ExitEditModeIfActive();
                Assert.That(exited, Is.True);
                Assert.That(gamepadInput.IsEditingWithGamepad, Is.False);
                Assert.That(inputField.isFocused, Is.False);
                Assert.That(gamepadInput.ExitEditModeIfActive(), Is.False);
            }
            finally
            {
                esOnDisable?.Invoke(eventSystem, null);
            }
        }

        [Test]
        public void UiButtonHoverAnimator_LinkedHoverSyncsInMouseMode_ButGamepadFocusStaysIndependent()
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);

            GameObject eventSystemGo = new GameObject("EventSystem_LinkedHoverTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(eventSystemGo);
            EventSystem eventSystem = eventSystemGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            try
            {
                GameObject parent = CreateUiObject("LinkedHoverRoot");

                GameObject playGo = CreateUiObject("Btn_PlayShift", parent.transform);
                playGo.AddComponent<Image>();
                playGo.AddComponent<Button>();
                UiButtonHoverAnimator playAnim = playGo.AddComponent<UiButtonHoverAnimator>();
                playAnim.Configure(theme);

                GameObject coopGo = CreateUiObject("Btn_ToggleCoopMode", parent.transform);
                coopGo.AddComponent<Image>();
                Button coopButton = coopGo.AddComponent<Button>();
                UiButtonHoverAnimator coopAnim = coopGo.AddComponent<UiButtonHoverAnimator>();
                coopAnim.Configure(theme);

                RectTransform playRect = playGo.GetComponent<RectTransform>();
                RectTransform coopRect = coopGo.GetComponent<RectTransform>();

                playAnim.SetLinkedHoverPartner(coopAnim);
                coopAnim.SetLinkedHoverPartner(playAnim);

                // Modo raton: hover sincronizado en ambos sentidos
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);

                playAnim.OnPointerEnter(null);
                AdvanceMotorTicks(playAnim);
                AdvanceMotorTicks(coopAnim);
                Assert.That(playRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f));
                Assert.That(coopRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f), "El hover de raton debe sincronizarse al partner enlazado.");

                playAnim.OnPointerExit(null);
                AdvanceMotorTicks(playAnim);
                AdvanceMotorTicks(coopAnim);

                coopAnim.OnPointerEnter(null);
                AdvanceMotorTicks(playAnim);
                AdvanceMotorTicks(coopAnim);
                Assert.That(playRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f), "El hover de raton debe sincronizarse en sentido inverso.");
                Assert.That(coopRect.localScale.x, Is.EqualTo(theme.HoverScale).Within(0.015f));

                // Subboton deshabilitado: no debe animarse aunque el partner reciba hover
                coopButton.interactable = false;
                playAnim.OnPointerExit(null);
                playAnim.OnPointerEnter(null);
                AdvanceMotorTicks(playAnim);
                AdvanceMotorTicks(coopAnim);
                Assert.That(coopRect.localScale.x, Is.EqualTo(1f).Within(0.01f), "Un subboton deshabilitado no debe animar hover.");

                coopButton.interactable = true;
                playAnim.OnPointerExit(null);
                coopAnim.OnPointerExit(null);
                AdvanceMotorTicks(playAnim);
                AdvanceMotorTicks(coopAnim);

                // Modo mando: el foco es independiente y no propaga hover de raton
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);

                eventSystem.SetSelectedGameObject(playGo);
                playAnim.OnSelect(null);
                AdvanceMotorTicks(playAnim);
                Transform playFocus = playGo.transform.Find("FocusFrame_Gamepad");
                Assert.That(playFocus != null && playFocus.gameObject.activeSelf, Is.True, "PlayShift debe mostrar su propio foco de mando.");
                Transform coopFocus = coopGo.transform.Find("FocusFrame_Gamepad");
                Assert.That(coopFocus == null || !coopFocus.gameObject.activeSelf, Is.True, "El foco de PlayShift no debe activar el foco de ToggleCoopMode.");
                Assert.That(coopRect.localScale.x, Is.Not.EqualTo(theme.HoverScale).Within(0.015f), "OnSelect no debe propagar hover de raton al partner.");

                eventSystem.SetSelectedGameObject(coopGo);
                coopAnim.OnSelect(null);
                AdvanceMotorTicks(coopAnim);
                coopFocus = coopGo.transform.Find("FocusFrame_Gamepad");
                Assert.That(coopFocus != null && coopFocus.gameObject.activeSelf, Is.True, "ToggleCoopMode debe activar su propio foco de mando de forma independiente.");
                Assert.That(playRect.localScale.x, Is.Not.EqualTo(theme.HoverScale).Within(0.015f), "El foco de ToggleCoopMode no debe propagar hover de raton a PlayShift.");
            }
            finally
            {
                esOnDisable?.Invoke(eventSystem, null);
            }
        }

        private static void AdvanceMotorTicks(MonoBehaviour component, int steps = 30, float dt = 0.016f)
        {
            FieldInfo motorField = component.GetType().GetField("_motor", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(motorField, Is.Not.Null);
            object motor = motorField.GetValue(component);
            Assert.That(motor, Is.Not.Null);
            MethodInfo tickMethod = motor.GetType().GetMethod("Tick", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(tickMethod, Is.Not.Null);

            object[] args = { dt };
            for (int i = 0; i < steps; i++)
            {
                tickMethod.Invoke(motor, args);
            }
        }

        private GameObject CreateUiObject(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                _createdObjects.Add(go);
            }
            return go;
        }

        private Button CreateButton(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                _createdObjects.Add(go);
            }
            return go.GetComponent<Button>();
        }

        private static Scene OpenForInspection(string scenePath, out bool openedByTest)
        {
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                openedByTest = false;
                return existing;
            }

            openedByTest = true;
            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        }

        private static void CloseIfOpened(Scene scene, bool openedByTest)
        {
            if (openedByTest && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
