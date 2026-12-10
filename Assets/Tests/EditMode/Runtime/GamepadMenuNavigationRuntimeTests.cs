using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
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
                Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(settingsBackBtn.gameObject));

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
                        if (buttons[b].navigation.mode == Navigation.Mode.None)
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
