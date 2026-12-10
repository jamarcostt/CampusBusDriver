using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class UiButtonFeedbackAndGamepadFocusTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string InputActionsAssetPath = "Assets/InputSystem_Actions.inputactions";
        private const string FocusFrameName = "FocusFrame_Gamepad";

        private List<Object> _createdObjects;
        private EventSystem _eventSystem;
        private MethodInfo _esOnDisable;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest(overrideGamepadPresent: false);

            GameObject esGo = new GameObject("EventSystem_UiFeedbackTest", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _createdObjects.Add(esGo);
            _eventSystem = esGo.GetComponent<EventSystem>();
            MethodInfo esOnEnable = typeof(EventSystem).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            _esOnDisable = typeof(EventSystem).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            esOnEnable?.Invoke(_eventSystem, null);
            EventSystem.current = _eventSystem;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (_eventSystem != null)
                {
                    _eventSystem.SetSelectedGameObject(null);
                    _esOnDisable?.Invoke(_eventSystem, null);
                }

                for (int i = _createdObjects.Count - 1; i >= 0; i--)
                {
                    if (_createdObjects[i] != null)
                    {
                        Object.DestroyImmediate(_createdObjects[i]);
                    }
                }
                _createdObjects.Clear();
            }
            finally
            {
                InputDeviceModeTracker.ResetForTest();
                Time.timeScale = 1f;
            }
        }

        // a) Auditoría en ambas escenas
        [Category("Scene")]
        [TestCase(MainMenuScenePath)]
        [TestCase(IntegratedScenePath)]
        public void SceneAudit_AllInteractiveButtonsHaveSingleFeedbackComponent_AndSlidersTogglesHaveFocusRing(string scenePath)
        {
            Scene scene = OpenForInspection(scenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, $"No se pudo abrir la escena '{scenePath}'.");

                var orphanButtons = new List<string>();
                var duplicateButtons = new List<string>();
                var missingFocusRing = new List<string>();

                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    Button[] buttons = roots[i].GetComponentsInChildren<Button>(true);
                    for (int b = 0; b < buttons.Length; b++)
                    {
                        Button btn = buttons[b];
                        if (!btn.interactable)
                        {
                            continue;
                        }

                        bool hasThemed = btn.GetComponent<ThemedButton>() != null;
                        bool hasHover = btn.GetComponent<UiButtonHoverAnimator>() != null;

                        if (!hasThemed && !hasHover)
                        {
                            orphanButtons.Add(GetHierarchyPath(btn.transform));
                        }
                        else if (hasThemed && hasHover)
                        {
                            duplicateButtons.Add(GetHierarchyPath(btn.transform));
                        }
                    }

                    Slider[] sliders = roots[i].GetComponentsInChildren<Slider>(true);
                    for (int s = 0; s < sliders.Length; s++)
                    {
                        Slider slider = sliders[s];
                        if (slider.interactable && slider.GetComponent<UiSelectableFocusRing>() == null)
                        {
                            missingFocusRing.Add($"Slider:{GetHierarchyPath(slider.transform)}");
                        }
                    }

                    Toggle[] toggles = roots[i].GetComponentsInChildren<Toggle>(true);
                    for (int t = 0; t < toggles.Length; t++)
                    {
                        Toggle toggle = toggles[t];
                        if (toggle.interactable && toggle.GetComponent<UiSelectableFocusRing>() == null)
                        {
                            missingFocusRing.Add($"Toggle:{GetHierarchyPath(toggle.transform)}");
                        }
                    }
                }

                Assert.That(orphanButtons, Is.Empty, $"'{scenePath}' tiene botones interactivos sin ThemedButton ni UiButtonHoverAnimator: {string.Join(", ", orphanButtons)}");
                Assert.That(duplicateButtons, Is.Empty, $"'{scenePath}' tiene botones con ambos ThemedButton y UiButtonHoverAnimator: {string.Join(", ", duplicateButtons)}");
                Assert.That(missingFocusRing, Is.Empty, $"'{scenePath}' tiene Sliders/Toggles interactivos sin UiSelectableFocusRing: {string.Join(", ", missingFocusRing)}");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        // b) Pulso de click (ratón y OnSubmit de mando)
        [Test]
        public void ClickPulse_PointerDownUp_OnClick_And_OnSubmit_PulseAndRecoverCleanly()
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);

            // 1. PointerDown / PointerUp + onClick en ThemedButton (ratón)
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
            ThemedButton themed = CreateThemedButton("PulseThemed_Mouse", theme, out RectTransform themedRect, out _);

            themed.OnPointerDown(null);
            AdvanceMotorTicks(themed, steps: 20, dt: 0.016f);
            Assert.That(themedRect.localScale.x, Is.LessThanOrEqualTo(0.93f), "ThemedButton debe bajar a <= 0.93f en OnPointerDown.");

            themed.OnPointerUp(null);
            AdvanceMotorTicks(themed, steps: 30, dt: 0.016f);
            Assert.That(themedRect.localScale.x, Is.EqualTo(1f).Within(0.01f), "ThemedButton debe recuperar 1.0f tras OnPointerUp.");

            themed.Button.onClick.Invoke();
            AdvanceMotorTicks(themed, steps: 7, dt: 0.01f);
            Assert.That(themedRect.localScale.x, Is.LessThanOrEqualTo(0.93f), "ThemedButton debe bajar a <= 0.93f durante pulso de onClick.");
            AdvanceMotorTicks(themed, steps: 30, dt: 0.016f);
            Assert.That(themedRect.localScale.x, Is.EqualTo(1f).Within(0.01f), "ThemedButton debe recuperar 1.0f tras finalizar el pulso de onClick.");

            // 2. OnSubmit en UiButtonHoverAnimator (mando)
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
            UiButtonHoverAnimator hover = CreateHoverAnimatorButton("PulseHover_Gamepad", theme, out RectTransform hoverRect, out _);
            _eventSystem.SetSelectedGameObject(hover.gameObject);
            hover.OnSelect(null);
            AdvanceMotorTicks(hover, steps: 30, dt: 0.016f);
            Assert.That(hoverRect.localScale.x, Is.EqualTo(0.955f).Within(0.015f));

            hover.OnSubmit(null);
            AdvanceMotorTicks(hover, steps: 7, dt: 0.01f);
            Assert.That(hoverRect.localScale.x, Is.LessThanOrEqualTo(0.93f), "UiButtonHoverAnimator debe bajar a <= 0.93f en OnSubmit.");
            AdvanceMotorTicks(hover, steps: 30, dt: 0.016f);
            Assert.That(hoverRect.localScale.x, Is.EqualTo(0.955f).Within(0.015f), "UiButtonHoverAnimator debe recuperar la escala de foco de mando tras OnSubmit.");

            // 3. OnSubmit en ThemedButton (mando) y onClick en UiButtonHoverAnimator (ratón)
            ThemedButton themedSubmit = CreateThemedButton("PulseThemed_GamepadSubmit", theme, out RectTransform themedSubmitRect, out _);
            _eventSystem.SetSelectedGameObject(themedSubmit.gameObject);
            themedSubmit.OnSelect(null);
            AdvanceMotorTicks(themedSubmit, steps: 30, dt: 0.016f);
            themedSubmit.OnSubmit(null);
            AdvanceMotorTicks(themedSubmit, steps: 7, dt: 0.01f);
            Assert.That(themedSubmitRect.localScale.x, Is.LessThanOrEqualTo(0.93f));
            AdvanceMotorTicks(themedSubmit, steps: 30, dt: 0.016f);
            Assert.That(themedSubmitRect.localScale.x, Is.EqualTo(0.955f).Within(0.015f));

            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
            UiButtonHoverAnimator hoverClick = CreateHoverAnimatorButton("PulseHover_MouseClick", theme, out RectTransform hoverClickRect, out _);
            hoverClick.GetComponent<Button>().onClick.Invoke();
            AdvanceMotorTicks(hoverClick, steps: 7, dt: 0.01f);
            Assert.That(hoverClickRect.localScale.x, Is.LessThanOrEqualTo(0.93f));
            AdvanceMotorTicks(hoverClick, steps: 30, dt: 0.016f);
            Assert.That(hoverClickRect.localScale.x, Is.EqualTo(1f).Within(0.01f));
        }

        // c) Foco "pulsado/levantado" exclusivo de mando
        [TestCase(true)]
        [TestCase(false)]
        public void GamepadFocus_SinksCompressesShadowAndShowsFocusFrame_AndRestoresOnDeselectDisableAndMouseMode(bool useThemedButton)
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);
            Vector2 originalShadowDist = new Vector2(4f, -4f);

            MonoBehaviour component;
            RectTransform rect;
            Shadow shadow;

            if (useThemedButton)
            {
                component = CreateThemedButton("FocusThemed_Test", theme, out rect, out shadow, originalShadowDist);
            }
            else
            {
                component = CreateHoverAnimatorButton("FocusHover_Test", theme, out rect, out shadow, originalShadowDist);
            }

            // 1. Modo Gamepad: OnSelect hunde a ~0.955f, activa FocusFrame_Gamepad y comprime Shadow
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
            _eventSystem.SetSelectedGameObject(component.gameObject);
            ((ISelectHandler)component).OnSelect(null);
            AdvanceMotorTicks(component);

            Assert.That(rect.localScale.x, Is.EqualTo(0.955f).Within(0.015f));
            Assert.That(IsFocusFrameActive(component.transform), Is.True, "FocusFrame_Gamepad debe estar activo en foco de mando.");
            Assert.That(Vector2.Distance(shadow.effectDistance, new Vector2(1f, -1f)), Is.LessThan(0.01f), "Shadow.effectDistance debe comprimirse a (1, -1).");

            // 2. OnDeselect levanta a 1.0f, restaura Shadow y oculta FocusFrame_Gamepad
            _eventSystem.SetSelectedGameObject(null);
            ((IDeselectHandler)component).OnDeselect(null);
            AdvanceMotorTicks(component);

            Assert.That(rect.localScale.x, Is.EqualTo(1f).Within(0.005f));
            Assert.That(IsFocusFrameActive(component.transform), Is.False, "FocusFrame_Gamepad debe ocultarse en OnDeselect.");
            Assert.That(Vector2.Distance(shadow.effectDistance, originalShadowDist), Is.LessThan(0.01f), "Shadow.effectDistance debe restaurarse en OnDeselect.");

            // 3. Re-seleccionar y probar OnDisable
            _eventSystem.SetSelectedGameObject(component.gameObject);
            ((ISelectHandler)component).OnSelect(null);
            AdvanceMotorTicks(component);
            Assert.That(IsFocusFrameActive(component.transform), Is.True);

            component.gameObject.SetActive(false);
            InvokeLifecycle(component, "OnDisable");
            Assert.That(rect.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(IsFocusFrameActive(component.transform), Is.False, "FocusFrame_Gamepad debe ocultarse en OnDisable.");
            Assert.That(Vector2.Distance(shadow.effectDistance, originalShadowDist), Is.LessThan(0.01f), "Shadow.effectDistance debe restaurarse en OnDisable.");

            // 4. Reactivar, re-seleccionar en Gamepad y cambiar a KeyboardMouse
            component.gameObject.SetActive(true);
            InvokeLifecycle(component, "OnEnable");
            _eventSystem.SetSelectedGameObject(component.gameObject);
            ((ISelectHandler)component).OnSelect(null);
            AdvanceMotorTicks(component);
            Assert.That(IsFocusFrameActive(component.transform), Is.True);

            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
            AdvanceMotorTicks(component);
            Assert.That(rect.localScale.x, Is.EqualTo(1f).Within(0.005f));
            Assert.That(IsFocusFrameActive(component.transform), Is.False, "FocusFrame_Gamepad debe ocultarse al cambiar a KeyboardMouse.");
            Assert.That(Vector2.Distance(shadow.effectDistance, originalShadowDist), Is.LessThan(0.01f), "Shadow.effectDistance debe restaurarse al cambiar a KeyboardMouse.");

            // 5. En modo KeyboardMouse: OnSelect nunca hunde ni muestra FocusFrame_Gamepad; OnPointerEnter aplica ~1.03f
            _eventSystem.SetSelectedGameObject(null);
            ((IDeselectHandler)component).OnDeselect(null);
            AdvanceMotorTicks(component);

            _eventSystem.SetSelectedGameObject(component.gameObject);
            ((ISelectHandler)component).OnSelect(null);
            AdvanceMotorTicks(component);
            Assert.That(rect.localScale.x, Is.EqualTo(1f).Within(0.005f), "En KeyboardMouse, OnSelect no debe hundir el botón.");
            Assert.That(IsFocusFrameActive(component.transform), Is.False, "En KeyboardMouse, OnSelect no debe mostrar FocusFrame_Gamepad.");
            Assert.That(Vector2.Distance(shadow.effectDistance, originalShadowDist), Is.LessThan(0.01f));

            ((IPointerEnterHandler)component).OnPointerEnter(null);
            AdvanceMotorTicks(component);
            Assert.That(rect.localScale.x, Is.EqualTo(1.03f).Within(0.015f), "En KeyboardMouse, OnPointerEnter debe escalar a ~1.03f.");
        }

        // d) UiSelectableFocusRing en Slider/Toggle
        [TestCase(true)]
        [TestCase(false)]
        public void UiSelectableFocusRing_ShowsInGamepadFocus_AndHidesOnDeselectDisableAndMouseMode(bool useSlider)
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);
            GameObject go = new GameObject(useSlider ? "Slider_FocusRingTest" : "Toggle_FocusRingTest", typeof(RectTransform));
            _createdObjects.Add(go);

            if (useSlider)
            {
                go.AddComponent<Slider>();
            }
            else
            {
                go.AddComponent<Toggle>();
            }

            UiSelectableFocusRing ring = go.AddComponent<UiSelectableFocusRing>();
            InvokeLifecycle(ring, "Awake");
            InvokeLifecycle(ring, "OnEnable");
            ring.Configure(theme);

            // Modo KeyboardMouse: OnSelect no muestra FocusFrame_Gamepad
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
            _eventSystem.SetSelectedGameObject(go);
            ring.OnSelect(null);
            Assert.That(IsFocusFrameActive(go.transform), Is.False);

            // Cambio a Gamepad mientras está seleccionado: muestra FocusFrame_Gamepad
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
            Assert.That(IsFocusFrameActive(go.transform), Is.True);

            // OnDeselect lo oculta
            _eventSystem.SetSelectedGameObject(null);
            ring.OnDeselect(null);
            Assert.That(IsFocusFrameActive(go.transform), Is.False);

            // Re-seleccionar y ocultar con OnDisable
            _eventSystem.SetSelectedGameObject(go);
            ring.OnSelect(null);
            Assert.That(IsFocusFrameActive(go.transform), Is.True);
            go.SetActive(false);
            InvokeLifecycle(ring, "OnDisable");
            Assert.That(IsFocusFrameActive(go.transform), Is.False);

            // Re-activar, seleccionar y cambiar a KeyboardMouse
            go.SetActive(true);
            InvokeLifecycle(ring, "OnEnable");
            _eventSystem.SetSelectedGameObject(go);
            ring.OnSelect(null);
            Assert.That(IsFocusFrameActive(go.transform), Is.True);
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
            Assert.That(IsFocusFrameActive(go.transform), Is.False);
            InvokeLifecycle(ring, "OnDisable");
            InvokeLifecycle(ring, "OnDestroy");
        }

        // e) Navegación explícita en Card_PauseTicket y InputSystem_Actions.inputactions
        [Test, Category("Scene")]
        public void PauseTicket_HasExplicit5ButtonCycle_AndInputActionsNavigateHasProperDeadzones()
        {
            Scene scene = OpenForInspection(IntegratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);
                GameObject pauseTicket = FindObjectInScene(scene, "Card_PauseTicket");
                Assert.That(pauseTicket, Is.Not.Null, "Falta Card_PauseTicket en CaceresCampusIntegrated.");

                Button[] buttons = pauseTicket.GetComponentsInChildren<Button>(true);
                Assert.That(buttons.Length, Is.EqualTo(5), "Card_PauseTicket debe tener exactamente 5 botones.");

                for (int i = 0; i < buttons.Length; i++)
                {
                    Assert.That(buttons[i].navigation.mode, Is.EqualTo(Navigation.Mode.Explicit),
                        $"El botón '{buttons[i].name}' de Card_PauseTicket debe tener Navigation.Mode.Explicit.");
                }

                // Recorrido ida (selectOnDown) por los 5 botones
                var visitedDown = new HashSet<Button>();
                Button current = buttons[0];
                for (int step = 0; step < 5; step++)
                {
                    Assert.That(current, Is.Not.Null, $"selectOnDown nulo en paso {step}.");
                    Assert.That(visitedDown.Add(current), Is.True, $"Ciclo prematuro en selectOnDown en '{current.name}'.");
                    current = current.navigation.selectOnDown as Button;
                }
                Assert.That(current, Is.EqualTo(buttons[0]), "selectOnDown debe cerrar el ciclo de 5 botones.");

                // Recorrido vuelta (selectOnUp) por los 5 botones
                var visitedUp = new HashSet<Button>();
                current = buttons[0];
                for (int step = 0; step < 5; step++)
                {
                    Assert.That(current, Is.Not.Null, $"selectOnUp nulo en paso {step}.");
                    Assert.That(visitedUp.Add(current), Is.True, $"Ciclo prematuro en selectOnUp en '{current.name}'.");
                    current = current.navigation.selectOnUp as Button;
                }
                Assert.That(current, Is.EqualTo(buttons[0]), "selectOnUp debe cerrar el ciclo de 5 botones.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }

            // Verificar InputSystem_Actions.inputactions -> UI/Navigate
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsAssetPath);
            Assert.That(inputAsset, Is.Not.Null, $"No se pudo cargar '{InputActionsAssetPath}'.");

            InputAction navigateAction = inputAsset.FindAction("UI/Navigate", throwIfNotFound: true);
            Assert.That(navigateAction.type, Is.EqualTo(InputActionType.Value), "UI/Navigate debe ser InputActionType.Value.");

            bool foundGamepadComposite = false;
            bool foundGamepadLeftStick = false;
            bool foundGamepadDpad = false;

            for (int i = 0; i < navigateAction.bindings.Count; i++)
            {
                InputBinding binding = navigateAction.bindings[i];
                string path = binding.path ?? string.Empty;
                string effectivePath = binding.effectivePath ?? string.Empty;

                Assert.That(
                    path.IndexOf("<Joystick>/stick", StringComparison.OrdinalIgnoreCase) < 0 &&
                    effectivePath.IndexOf("<Joystick>/stick", StringComparison.OrdinalIgnoreCase) < 0,
                    Is.True,
                    $"UI/Navigate no debe tener binding a <Joystick>/stick (encontrado '{path}').");

                Assert.That(
                    path.IndexOf("<Gamepad>/rightStick", StringComparison.OrdinalIgnoreCase) < 0 &&
                    effectivePath.IndexOf("<Gamepad>/rightStick", StringComparison.OrdinalIgnoreCase) < 0,
                    Is.True,
                    $"UI/Navigate no debe tener binding a <Gamepad>/rightStick (encontrado '{path}').");

                if (binding.isComposite && binding.name == "Gamepad")
                {
                    foundGamepadComposite = true;
                    Assert.That(binding.processors, Does.Contain("StickDeadzone"),
                        "El composite Gamepad de UI/Navigate debe tener StickDeadzone.");
                }
                else if (path.StartsWith("<Gamepad>/leftStick", StringComparison.OrdinalIgnoreCase))
                {
                    foundGamepadLeftStick = true;
                }
                else if (string.Equals(path, "<Gamepad>/dpad", StringComparison.OrdinalIgnoreCase))
                {
                    foundGamepadDpad = true;
                    Assert.That(string.IsNullOrEmpty(binding.processors), Is.True,
                        "El binding <Gamepad>/dpad de UI/Navigate no debe tener procesador.");
                }
            }

            Assert.That(foundGamepadComposite, Is.True, "Falta el composite Gamepad en UI/Navigate.");
            Assert.That(foundGamepadLeftStick, Is.True, "Falta el binding <Gamepad>/leftStick en UI/Navigate.");
            Assert.That(foundGamepadDpad, Is.True, "Falta el binding <Gamepad>/dpad en UI/Navigate.");
        }

        private ThemedButton CreateThemedButton(
            string name,
            CampusUiThemeAsset theme,
            out RectTransform rect,
            out Shadow shadow,
            Vector2? shadowDistance = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow), typeof(ThemedButton));
            _createdObjects.Add(go);
            rect = go.GetComponent<RectTransform>();
            shadow = go.GetComponent<Shadow>();
            shadow.effectDistance = shadowDistance ?? new Vector2(4f, -4f);

            ThemedButton btn = go.GetComponent<ThemedButton>();
            InvokeLifecycle(btn, "Awake");
            InvokeLifecycle(btn, "OnEnable");
            btn.Configure(theme, ButtonRole.Primary);
            return btn;
        }

        private UiButtonHoverAnimator CreateHoverAnimatorButton(
            string name,
            CampusUiThemeAsset theme,
            out RectTransform rect,
            out Shadow shadow,
            Vector2? shadowDistance = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow), typeof(UiButtonHoverAnimator));
            _createdObjects.Add(go);
            rect = go.GetComponent<RectTransform>();
            shadow = go.GetComponent<Shadow>();
            shadow.effectDistance = shadowDistance ?? new Vector2(4f, -4f);

            UiButtonHoverAnimator anim = go.GetComponent<UiButtonHoverAnimator>();
            InvokeLifecycle(anim, "Awake");
            InvokeLifecycle(anim, "OnEnable");
            anim.Configure(theme);
            return anim;
        }

        private static void InvokeLifecycle(MonoBehaviour component, string methodName)
        {
            MethodInfo method = component.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(component, null);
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

        private static bool IsFocusFrameActive(Transform parent)
        {
            Transform frame = parent.Find(FocusFrameName);
            return frame != null && frame.gameObject.activeSelf;
        }

        private static string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static GameObject FindObjectInScene(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == objectName)
                {
                    return roots[i];
                }

                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int c = 0; c < children.Length; c++)
                {
                    if (children[c].name == objectName)
                    {
                        return children[c].gameObject;
                    }
                }
            }
            return null;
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
