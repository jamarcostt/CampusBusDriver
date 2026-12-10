using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica la presencia, jerarquia, textos y ausencia de solapes en Diagram_Controls
    /// (incluyendo el limitador Key_X) en MainMenuScene y CaceresCampusIntegrated.
    /// </summary>
    [TestFixture]
    public sealed class ControlsDiagramUiTests
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string GamepadSilhouetteTexturePath = "Assets/UI/Textures/Tex_Controls_GamepadSilhouette.png";

        private static readonly string[] RequiredKeyNames =
        {
            "Key_W",
            "Key_A",
            "Key_S",
            "Key_D",
            "Key_Space",
            "Key_E",
            "Key_R",
            "Key_H",
            "Key_X"
        };

        private static readonly string[] RequiredGamepadLabelNames =
        {
            "Label_LeftTrigger",
            "Label_DpadUp",
            "Label_DpadLeft",
            "Label_DpadDown",
            "Label_LeftStick",
            "Label_RightStick",
            "Label_Start",
            "Label_RightTrigger",
            "Label_FaceTop",
            "Label_FaceRight",
            "Label_FaceBottom",
            "Label_FaceLeft"
        };

        private static readonly string[] RequiredGamepadArrowNames =
        {
            "Arrow_LeftTrigger",
            "Arrow_DpadUp",
            "Arrow_DpadLeft",
            "Arrow_DpadDown",
            "Arrow_LeftStick",
            "Arrow_RightStick",
            "Arrow_Start",
            "Arrow_RightTrigger",
            "Arrow_FaceTop",
            "Arrow_FaceRight",
            "Arrow_FaceBottom",
            "Arrow_FaceLeft"
        };

        private static readonly string[] StatsKpiCardNames =
        {
            "KPI_SeasonProgress",
            "KPI_ShiftsCompleted",
            "KPI_ObjectivesMet",
            "KPI_Passengers",
            "KPI_Earnings",
            "KPI_Reputation",
            "KPI_Incidents",
            "KPI_Abandoned"
        };

        [TearDown]
        public void TearDown()
        {
            InputDeviceModeTracker.ResetForTest();
        }

        [Test]
        public void ControlsTabSwitcher_RespectsInputDeviceModeTracker_AndPreservesManualChanges()
        {
            InputDeviceModeTracker.EnsureInitialized();
            InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);

            GameObject root = new GameObject("ControlsTabSwitcherTestRoot", typeof(RectTransform));
            MethodInfo onEnableMethod = typeof(ControlsTabSwitcher).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo onDisableMethod = typeof(ControlsTabSwitcher).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            ControlsTabSwitcher switcher = null;
            try
            {
                Button keyboardButton = new GameObject("Btn_TabKeyboard", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
                Button gamepadButton = new GameObject("Btn_TabGamepad", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
                GameObject keyboardDiagram = new GameObject("Diagram_Controls", typeof(RectTransform));
                GameObject gamepadDiagram = new GameObject("Diagram_GamepadControls", typeof(RectTransform));

                keyboardButton.transform.SetParent(root.transform, false);
                gamepadButton.transform.SetParent(root.transform, false);
                keyboardDiagram.transform.SetParent(root.transform, false);
                gamepadDiagram.transform.SetParent(root.transform, false);

                switcher = root.AddComponent<ControlsTabSwitcher>();
                switcher.Configure(keyboardButton, gamepadButton, keyboardDiagram, gamepadDiagram, null);
                onEnableMethod?.Invoke(switcher, null);

                // Respeta estado inicial KeyboardMouse
                Assert.That(switcher.IsGamepadTabActive, Is.False);
                Assert.That(keyboardDiagram.activeSelf, Is.True);
                Assert.That(gamepadDiagram.activeSelf, Is.False);

                // Transicion a Gamepad via OnModeChanged
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                Assert.That(switcher.IsGamepadTabActive, Is.True);
                Assert.That(keyboardDiagram.activeSelf, Is.False);
                Assert.That(gamepadDiagram.activeSelf, Is.True);

                // Cambio manual posterior a Teclado debe mantenerse aunque IsGamepadActive siga en true
                switcher.SelectKeyboardTab();
                Assert.That(switcher.IsGamepadTabActive, Is.False);
                Assert.That(keyboardDiagram.activeSelf, Is.True);
                Assert.That(gamepadDiagram.activeSelf, Is.False);

                // Llamada redundante sin cambio real de modo no sobrescribe la seleccion manual
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                Assert.That(switcher.IsGamepadTabActive, Is.False);

                // Transicion real a KeyboardMouse -> mantiene/actualiza a teclado
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: true);
                Assert.That(switcher.IsGamepadTabActive, Is.False);

                // Cambio manual posterior a Mando debe mantenerse
                switcher.SelectGamepadTab();
                Assert.That(switcher.IsGamepadTabActive, Is.True);
                Assert.That(keyboardDiagram.activeSelf, Is.False);
                Assert.That(gamepadDiagram.activeSelf, Is.True);

                // Nueva transicion real a Gamepad actualiza correctamente a mando
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad, notify: true);
                Assert.That(switcher.IsGamepadTabActive, Is.True);
            }
            finally
            {
                if (switcher != null)
                {
                    onDisableMethod?.Invoke(switcher, null);
                }
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GamepadSilhouetteTexture_HasExpectedDimensionsAndRefinedContour()
        {
            Assert.That(
                File.Exists(GamepadSilhouetteTexturePath),
                Is.True,
                $"Debe existir la textura '{GamepadSilhouetteTexturePath}'.");

            byte[] pngBytes = File.ReadAllBytes(GamepadSilhouetteTexturePath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(
                    tex.LoadImage(pngBytes),
                    Is.True,
                    $"No se pudo decodificar '{GamepadSilhouetteTexturePath}'.");

                Assert.That(tex.width, Is.EqualTo(512), "El ancho de Tex_Controls_GamepadSilhouette debe ser 512 px.");
                Assert.That(tex.height, Is.EqualTo(360), "El alto de Tex_Controls_GamepadSilhouette debe ser 360 px.");

                Color[] pixels = tex.GetPixels();
                int maxOpaqueY = -1;
                int opaqueWidthAtY85 = 0;

                for (int y = 0; y < tex.height; y++)
                {
                    int rowOffset = y * tex.width;
                    for (int x = 0; x < tex.width; x++)
                    {
                        if (pixels[rowOffset + x].a <= 0.5f)
                        {
                            continue;
                        }

                        if (y > maxOpaqueY)
                        {
                            maxOpaqueY = y;
                        }

                        if (y == 85)
                        {
                            opaqueWidthAtY85++;
                        }
                    }
                }

                Assert.That(
                    maxOpaqueY,
                    Is.GreaterThan(310).And.LessThanOrEqualTo(338),
                    $"Los gatillos (alpha > 0.5) no deben sobresalir por encima de y=338 (maxOpaqueY={maxOpaqueY}).");

                Assert.That(
                    opaqueWidthAtY85,
                    Is.GreaterThanOrEqualTo(200).And.LessThanOrEqualTo(260),
                    $"El ancho opaco de los agarres en y=85 debe ser coherente con SDF r1=64, r2=50 (opaqueWidthAtY85={opaqueWidthAtY85}).");

                int[] stickCenterXs = { 192, 320 };
                for (int i = 0; i < stickCenterXs.Length; i++)
                {
                    int stickX = stickCenterXs[i];
                    for (int y = 132; y <= 135; y++)
                    {
                        float alpha = pixels[(y * tex.width) + stickX].a;
                        Assert.That(
                            alpha,
                            Is.GreaterThan(0.5f),
                            $"El cuerpo bajo el joystick en ({stickX}, {y}) debe ser opaco (alpha > 0.5f, actual={alpha:F3}).");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [Test, Category("Scene")]
        public void Diagram_GamepadControls_PreservesAllTwelveArrowsAndLabels_InBothScenes()
        {
            Assert.That(RequiredGamepadArrowNames.Length, Is.EqualTo(12));
            Assert.That(RequiredGamepadLabelNames.Length, Is.EqualTo(12));

            WithSceneAdditive(MainMenuScenePath, scene =>
            {
                GameObject settingsModal = FindObjectInScene(scene, "Panel_SettingsModal");
                Assert.That(settingsModal, Is.Not.Null, "Falta Panel_SettingsModal en MainMenuScene.");

                GameObject settingsControlsCard = FindDescendantByName(settingsModal, "Card_SettingsControls");
                Assert.That(settingsControlsCard, Is.Not.Null, "Falta Card_SettingsControls en MainMenuScene.");

                GameObject diagramGamepad = FindChildOrDescendant(settingsControlsCard, "Diagram_GamepadControls");
                Assert.That(diagramGamepad, Is.Not.Null, "Falta Diagram_GamepadControls en MainMenuScene.");

                AssertGamepadDiagramArrowsAndLabelsIntact(diagramGamepad, "MainMenuScene/Card_SettingsControls");
            });

            WithSceneAdditive(IntegratedScenePath, scene =>
            {
                GameObject helpModal = FindObjectInScene(scene, "Panel_HelpModal");
                Assert.That(helpModal, Is.Not.Null, "Falta Panel_HelpModal en CaceresCampusIntegrated.");

                GameObject helpControlsCard = FindDescendantByName(helpModal, "Card_HelpControls");
                Assert.That(helpControlsCard, Is.Not.Null, "Falta Card_HelpControls en CaceresCampusIntegrated.");

                GameObject diagramGamepad = FindChildOrDescendant(helpControlsCard, "Diagram_GamepadControls");
                Assert.That(diagramGamepad, Is.Not.Null, "Falta Diagram_GamepadControls en CaceresCampusIntegrated.");

                AssertGamepadDiagramArrowsAndLabelsIntact(diagramGamepad, "CaceresCampusIntegrated/Card_HelpControls");
            });
        }

        private static void AssertGamepadDiagramArrowsAndLabelsIntact(GameObject diagramGamepad, string contextLabel)
        {
            for (int i = 0; i < RequiredGamepadArrowNames.Length; i++)
            {
                string arrowName = RequiredGamepadArrowNames[i];
                GameObject arrowGo = FindDescendantByName(diagramGamepad, arrowName);
                Assert.That(arrowGo, Is.Not.Null, $"Falta flecha '{arrowName}' en {contextLabel}/Diagram_GamepadControls.");
                Assert.That(arrowGo.GetComponent<RectTransform>(), Is.Not.Null, $"'{arrowName}' debe tener RectTransform en {contextLabel}.");
            }

            for (int i = 0; i < RequiredGamepadLabelNames.Length; i++)
            {
                string labelName = RequiredGamepadLabelNames[i];
                GameObject labelGo = FindDescendantByName(diagramGamepad, labelName);
                Assert.That(labelGo, Is.Not.Null, $"Falta etiqueta '{labelName}' en {contextLabel}/Diagram_GamepadControls.");
                TMP_Text tmp = labelGo.GetComponent<TMP_Text>();
                Assert.That(tmp, Is.Not.Null, $"'{labelName}' debe tener TMP_Text en {contextLabel}.");
                Assert.That(tmp.text, Is.Not.Empty, $"'{labelName}' no debe estar vacía en {contextLabel}.");
            }
        }

        [Test, Category("Scene")]
        public void MainMenuScene_SettingsControlsDiagram_IncludesSpeedLimiterKeyX_WithAllNineControls()
        {
            WithSceneAdditive(MainMenuScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "MainMenuScene debe cargarse correctamente.");

                GameObject settingsModal = FindObjectInScene(scene, "Panel_SettingsModal");
                Assert.That(settingsModal, Is.Not.Null, "Falta Panel_SettingsModal en MainMenuScene.");

                GameObject settingsControlsCard = FindDescendantByName(settingsModal, "Card_SettingsControls");
                Assert.That(settingsControlsCard, Is.Not.Null, "Falta Card_SettingsControls dentro de Panel_SettingsModal.");

                GameObject diagramControls = FindChildOrDescendant(settingsControlsCard, "Diagram_Controls");
                Assert.That(diagramControls, Is.Not.Null, "Falta Diagram_Controls dentro de Card_SettingsControls.");

                AssertAllNineControlsPresent(diagramControls);

                GameObject arrowX = FindDescendantByName(diagramControls, "Arrow_X");
                Assert.That(arrowX, Is.Not.Null, "Falta Arrow_X en Diagram_Controls.");

                GameObject labelXGo = FindDescendantByName(diagramControls, "Label_X");
                Assert.That(labelXGo, Is.Not.Null, "Falta Label_X en Diagram_Controls.");

                TMP_Text labelXText = labelXGo.GetComponent<TMP_Text>();
                Assert.That(labelXText, Is.Not.Null, "Label_X debe tener componente TMP_Text.");
                Assert.That(
                    labelXText.text,
                    Does.Contain("LIMITADOR").IgnoreCase,
                    "Label_X debe contener 'LIMITADOR'.");

                RectTransform diagramRt = diagramControls.GetComponent<RectTransform>();
                Assert.That(diagramRt, Is.Not.Null, "Diagram_Controls debe tener RectTransform.");

                RectTransform keyHRt = GetRequiredRectTransform(diagramControls, "Key_H");
                RectTransform keyXRt = GetRequiredRectTransform(diagramControls, "Key_X");
                RectTransform labelSpaceRt = GetRequiredRectTransform(diagramControls, "Label_Space");

                AssertNoOverlap(diagramRt, keyHRt, keyXRt);
                AssertNoOverlap(diagramRt, keyHRt, labelSpaceRt);
                AssertNoOverlap(diagramRt, keyXRt, labelSpaceRt);

                AssertControlsTabsAndGamepadDiagram(settingsControlsCard, "MainMenuScene/Card_SettingsControls");

                MainMenuUIController menuController = FindInScene<MainMenuUIController>(scene);
                if (menuController != null)
                {
                    SerializedObject menuSo = new SerializedObject(menuController);
                    SerializedProperty menuMusicProp = menuSo.FindProperty("_menuMusicClip");
                    Assert.That(menuMusicProp, Is.Not.Null, "No se encontro _menuMusicClip en MainMenuUIController.");
                    Assert.That(menuMusicProp.objectReferenceValue, Is.Not.Null, "MainMenuUIController._menuMusicClip debe permanecer asignado.");
                }

                AssertTask039MainMenuStripesRemoved(scene);
            });
        }

        [Test, Category("Scene")]
        public void CaceresIntegratedScene_HelpModal_ContainsControlsCardBetweenMechanicsAndIndicators()
        {
            WithSceneAdditive(IntegratedScenePath, scene =>
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "CaceresCampusIntegrated debe cargarse correctamente.");

                GameObject helpModal = FindObjectInScene(scene, "Panel_HelpModal");
                Assert.That(helpModal, Is.Not.Null, "Falta Panel_HelpModal en CaceresCampusIntegrated.");

                Transform contentTransform = helpModal.transform.Find("Panel_HelpWindow/Scroll_HelpContent/Viewport/Content");
                Assert.That(contentTransform, Is.Not.Null, "Falta Panel_HelpModal/Panel_HelpWindow/Scroll_HelpContent/Viewport/Content.");

                Transform objective = contentTransform.Find("Card_HelpObjective");
                Transform mechanics = contentTransform.Find("Card_HelpMechanics");
                Transform controls = contentTransform.Find("Card_HelpControls");
                Transform indicators = contentTransform.Find("Card_HelpIndicators");

                Assert.That(objective, Is.Not.Null, "Falta Card_HelpObjective en HelpModal Content.");
                Assert.That(mechanics, Is.Not.Null, "Falta Card_HelpMechanics en HelpModal Content.");
                Assert.That(controls, Is.Not.Null, "Falta Card_HelpControls en HelpModal Content.");
                Assert.That(indicators, Is.Not.Null, "Falta Card_HelpIndicators en HelpModal Content.");

                Assert.That(
                    objective.GetSiblingIndex(),
                    Is.LessThan(mechanics.GetSiblingIndex()),
                    "Card_HelpObjective debe preceder a Card_HelpMechanics.");
                Assert.That(
                    mechanics.GetSiblingIndex(),
                    Is.LessThan(controls.GetSiblingIndex()),
                    "Card_HelpMechanics debe preceder a Card_HelpControls.");
                Assert.That(
                    controls.GetSiblingIndex(),
                    Is.LessThan(indicators.GetSiblingIndex()),
                    "Card_HelpControls debe preceder a Card_HelpIndicators.");

                GameObject controlsHeaderGo = FindDescendantByName(controls.gameObject, "Text_ControlsHeader");
                Assert.That(controlsHeaderGo, Is.Not.Null, "Falta Text_ControlsHeader dentro de Card_HelpControls.");

                TMP_Text controlsHeaderText = controlsHeaderGo.GetComponent<TMP_Text>();
                Assert.That(controlsHeaderText, Is.Not.Null, "Text_ControlsHeader debe tener TMP_Text.");
                Assert.That(controlsHeaderText.text, Is.EqualTo("CONTROLES"), "Text_ControlsHeader debe mostrar 'CONTROLES'.");

                GameObject diagramControls = FindChildOrDescendant(controls.gameObject, "Diagram_Controls");
                Assert.That(diagramControls, Is.Not.Null, "Falta Diagram_Controls dentro de Card_HelpControls.");

                AssertAllNineControlsPresent(diagramControls);

                GameObject labelXGo = FindDescendantByName(diagramControls, "Label_X");
                Assert.That(labelXGo, Is.Not.Null, "Falta Label_X en Card_HelpControls/Diagram_Controls.");

                AssertControlsTabsAndGamepadDiagram(controls.gameObject, "CaceresCampusIntegrated/Card_HelpControls");

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Falta Ref_Trafico en CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo (activeSelf == false).");

                GameObject pauseTicket = FindObjectInScene(scene, "Card_PauseTicket");
                Assert.That(pauseTicket, Is.Not.Null, "Falta Card_PauseTicket en CaceresCampusIntegrated.");
                Assert.That(FindDescendantByName(pauseTicket, "TopStripe"), Is.Null, "Card_PauseTicket no debe contener TopStripe.");

                GameObject shiftSummaryTicket = FindObjectInScene(scene, "Card_ShiftSummaryTicket");
                Assert.That(shiftSummaryTicket, Is.Not.Null, "Falta Card_ShiftSummaryTicket en CaceresCampusIntegrated.");
                Assert.That(FindDescendantByName(shiftSummaryTicket, "TopStripe"), Is.Null, "Card_ShiftSummaryTicket no debe contener TopStripe.");
            });
        }

        private static void AssertTask039MainMenuStripesRemoved(Scene scene)
        {
            GameObject profilesScreen = FindObjectInScene(scene, "Panel_ProfilesScreen");
            if (profilesScreen != null)
            {
                for (int i = 0; i < 10; i++)
                {
                    GameObject slot = FindDescendantByName(profilesScreen, $"Card_ProfileSlot_{i}");
                    if (slot != null)
                    {
                        Assert.That(
                            FindDescendantByName(slot, "Stripe_CardTop"),
                            Is.Null,
                            $"Card_ProfileSlot_{i} no debe contener Stripe_CardTop.");
                    }
                }
            }

            GameObject annualCalendarModal = FindObjectInScene(scene, "Panel_AnnualCalendarModal");
            if (annualCalendarModal != null)
            {
                GameObject annualDetailStrip = FindChildOrDescendant(annualCalendarModal, "Panel_AnnualDetailStrip");
                if (annualDetailStrip != null)
                {
                    Assert.That(
                        FindDescendantByName(annualDetailStrip, "Stripe_AnnualDetail"),
                        Is.Null,
                        "Panel_AnnualDetailStrip no debe contener Stripe_AnnualDetail.");
                }
            }

            GameObject statsModal = FindObjectInScene(scene, "Panel_StatsModal");
            if (statsModal != null)
            {
                for (int i = 0; i < StatsKpiCardNames.Length; i++)
                {
                    GameObject kpiCard = FindDescendantByName(statsModal, StatsKpiCardNames[i]);
                    if (kpiCard != null)
                    {
                        Assert.That(
                            FindDescendantByName(kpiCard, "AccentStripe"),
                            Is.Null,
                            $"{StatsKpiCardNames[i]} no debe contener AccentStripe.");
                    }
                }
            }
        }

        private static void AssertAllNineControlsPresent(GameObject diagramControls)
        {
            for (int i = 0; i < RequiredKeyNames.Length; i++)
            {
                string keyName = RequiredKeyNames[i];
                GameObject keyGo = FindDescendantByName(diagramControls, keyName);
                Assert.That(keyGo, Is.Not.Null, $"Falta {keyName} dentro de Diagram_Controls.");
            }
        }

        private static void AssertControlsTabsAndGamepadDiagram(GameObject controlsCard, string contextLabel)
        {
            ControlsTabSwitcher switcher = controlsCard.GetComponent<ControlsTabSwitcher>();
            Assert.That(switcher, Is.Not.Null, $"Falta ControlsTabSwitcher en {contextLabel}.");

            Transform selector = controlsCard.transform.Find("Selector_ControlsTabs");
            Assert.That(selector, Is.Not.Null, $"Falta Selector_ControlsTabs en {contextLabel}.");

            Transform keyboardTabTf = selector.Find("Btn_TabKeyboard");
            Transform gamepadTabTf = selector.Find("Btn_TabGamepad");
            Assert.That(keyboardTabTf, Is.Not.Null, $"Falta Selector_ControlsTabs/Btn_TabKeyboard en {contextLabel}.");
            Assert.That(gamepadTabTf, Is.Not.Null, $"Falta Selector_ControlsTabs/Btn_TabGamepad en {contextLabel}.");
            Assert.That(keyboardTabTf.GetComponent<Button>(), Is.Not.Null, $"Btn_TabKeyboard debe tener Button en {contextLabel}.");
            Assert.That(gamepadTabTf.GetComponent<Button>(), Is.Not.Null, $"Btn_TabGamepad debe tener Button en {contextLabel}.");

            GameObject keyboardDiagram = FindChildOrDescendant(controlsCard, "Diagram_Controls");
            GameObject gamepadDiagram = FindChildOrDescendant(controlsCard, "Diagram_GamepadControls");
            Assert.That(keyboardDiagram, Is.Not.Null, $"Falta Diagram_Controls en {contextLabel}.");
            Assert.That(gamepadDiagram, Is.Not.Null, $"Falta Diagram_GamepadControls en {contextLabel}.");

            AssertAllNineControlsPresent(keyboardDiagram);

            GameObject silhouetteGo = FindDescendantByName(gamepadDiagram, "Image_GamepadSilhouette")
                ?? FindDescendantByName(gamepadDiagram, "Img_GamepadSilhouette");
            Assert.That(silhouetteGo, Is.Not.Null, $"Falta Image_GamepadSilhouette en {contextLabel}/Diagram_GamepadControls.");
            Image silhouetteImg = silhouetteGo.GetComponent<Image>();
            Assert.That(silhouetteImg, Is.Not.Null, $"Image_GamepadSilhouette debe tener Image en {contextLabel}.");
            Assert.That(silhouetteImg.sprite, Is.Not.Null, $"Image_GamepadSilhouette.sprite no debe ser null en {contextLabel}.");

            for (int i = 0; i < RequiredGamepadLabelNames.Length; i++)
            {
                string labelName = RequiredGamepadLabelNames[i];
                GameObject labelGo = FindDescendantByName(gamepadDiagram, labelName);
                Assert.That(labelGo, Is.Not.Null, $"Falta {labelName} en {contextLabel}/Diagram_GamepadControls.");
                TMP_Text tmp = labelGo.GetComponent<TMP_Text>();
                Assert.That(tmp, Is.Not.Null, $"{labelName} debe tener TMP_Text en {contextLabel}.");
                Assert.That(tmp.text, Is.Not.Empty, $"{labelName} no debe estar vacío en {contextLabel}.");
            }

            AssertGamepadLabelText(gamepadDiagram, "Label_DpadUp", "RECOLOCAR AUTOBÚS", contextLabel);
            AssertGamepadLabelText(gamepadDiagram, "Label_LeftStick", "VOLANTE DEL BUS", contextLabel);
            AssertGamepadLabelText(gamepadDiagram, "Label_RightStick", "CÁMARA", contextLabel);
            AssertGamepadLabelText(gamepadDiagram, "Label_DpadDown", "ZOOM", contextLabel);
            AssertGamepadLabelText(gamepadDiagram, "Label_Start", "MENÚ DE PAUSA (START)", contextLabel);

            switcher.SelectGamepadTab();
            Assert.That(switcher.IsGamepadTabActive, Is.True, $"SelectGamepadTab debe activar pestaña mando en {contextLabel}.");
            Assert.That(keyboardDiagram.activeSelf, Is.False, $"Diagram_Controls debe ocultarse en pestaña mando ({contextLabel}).");
            Assert.That(gamepadDiagram.activeSelf, Is.True, $"Diagram_GamepadControls debe mostrarse en pestaña mando ({contextLabel}).");

            switcher.SelectKeyboardTab();
            Assert.That(switcher.IsGamepadTabActive, Is.False, $"SelectKeyboardTab debe activar pestaña teclado en {contextLabel}.");
            Assert.That(keyboardDiagram.activeSelf, Is.True, $"Diagram_Controls debe mostrarse en pestaña teclado ({contextLabel}).");
            Assert.That(gamepadDiagram.activeSelf, Is.False, $"Diagram_GamepadControls debe ocultarse en pestaña teclado ({contextLabel}).");

            var inputFixture = new InputTestFixture();
            inputFixture.Setup();
            try
            {
                InputDeviceModeTracker.ResetForTest(overrideGamepadPresent: false);
                switcher.RefreshAutoSelection();
                Assert.That(switcher.IsGamepadTabActive, Is.False, $"Sin mando conectado, RefreshAutoSelection debe seleccionar TECLADO ({contextLabel}).");
                Assert.That(keyboardDiagram.activeSelf, Is.True);
                Assert.That(gamepadDiagram.activeSelf, Is.False);

                InputSystem.AddDevice<Gamepad>();
                InputDeviceModeTracker.ResetForTest();
                switcher.RefreshAutoSelection();
                Assert.That(switcher.IsGamepadTabActive, Is.True, $"Con mando conectado, RefreshAutoSelection debe seleccionar MANDO ({contextLabel}).");
                Assert.That(keyboardDiagram.activeSelf, Is.False);
                Assert.That(gamepadDiagram.activeSelf, Is.True);
            }
            finally
            {
                inputFixture.TearDown();
                InputDeviceModeTracker.ResetForTest();
                switcher.SelectKeyboardTab();
            }
        }

        private static void AssertGamepadLabelText(GameObject gamepadDiagram, string labelName, string expectedText, string contextLabel)
        {
            GameObject go = FindDescendantByName(gamepadDiagram, labelName);
            TMP_Text tmp = go != null ? go.GetComponent<TMP_Text>() : null;
            Assert.That(tmp, Is.Not.Null, $"Falta TMP_Text en {labelName} ({contextLabel}).");
            Assert.That(tmp.text, Is.EqualTo(expectedText), $"Texto inesperado en {labelName} ({contextLabel}).");
        }

        private static RectTransform GetRequiredRectTransform(GameObject root, string targetName)
        {
            GameObject go = FindDescendantByName(root, targetName);
            Assert.That(go, Is.Not.Null, $"Falta {targetName} dentro de {root.name}.");
            RectTransform rt = go.GetComponent<RectTransform>();
            Assert.That(rt, Is.Not.Null, $"{targetName} debe tener RectTransform.");
            return rt;
        }

        private static void AssertNoOverlap(RectTransform space, RectTransform a, RectTransform b)
        {
            Rect rectA = GetLocalRectInSpace(space, a);
            Rect rectB = GetLocalRectInSpace(space, b);

            bool overlapsX = rectA.xMin < rectB.xMax && rectA.xMax > rectB.xMin;
            bool overlapsY = rectA.yMin < rectB.yMax && rectA.yMax > rectB.yMin;

            Assert.That(
                overlapsX && overlapsY,
                Is.False,
                $"{a.name} ({rectA}) y {b.name} ({rectB}) no deben solaparse dentro de {space.name}.");
        }

        private static Rect GetLocalRectInSpace(RectTransform space, RectTransform target)
        {
            Vector3[] localCorners = new Vector3[4];
            target.GetLocalCorners(localCorners);

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < 4; i++)
            {
                Vector3 inSpace = space.InverseTransformPoint(target.TransformPoint(localCorners[i]));
                if (inSpace.x < minX) minX = inSpace.x;
                if (inSpace.y < minY) minY = inSpace.y;
                if (inSpace.x > maxX) maxX = inSpace.x;
                if (inSpace.y > maxY) maxY = inSpace.y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static void WithSceneAdditive(string scenePath, Action<Scene> assertions)
        {
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            bool wasAlreadyLoaded = existing.IsValid() && existing.isLoaded;
            Scene loaded = wasAlreadyLoaded
                ? existing
                : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                assertions(loaded);
            }
            finally
            {
                if (!wasAlreadyLoaded && loaded.IsValid() && loaded.isLoaded)
                {
                    EditorSceneManager.CloseScene(loaded, true);
                }
            }
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T component = roots[i].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static GameObject FindObjectInScene(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject found = FindDescendantByName(roots[i], objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static GameObject FindChildOrDescendant(GameObject parent, string childName)
        {
            Transform direct = parent.transform.Find(childName);
            return direct != null ? direct.gameObject : FindDescendantByName(parent, childName);
        }

        private static GameObject FindDescendantByName(GameObject root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            if (string.Equals(root.name, targetName, StringComparison.Ordinal))
            {
                return root;
            }

            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                GameObject match = FindDescendantByName(t.GetChild(i).gameObject, targetName);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }
    }
}
