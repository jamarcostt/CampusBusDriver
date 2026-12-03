using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica que CaceresCampusIntegrated es la escena jugable de produccion y
    /// que conserva los sistemas necesarios para el flujo de Pausa, Resumen y retorno al Garaje.
    /// </summary>
    [TestFixture]
    public sealed class CaceresIntegratedSceneTests
    {
        private const string ScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string MainMenuPath = "Assets/Scenes/MainMenuScene.unity";

        [Test]
        public void IntegratedScene_ContainsProductionSystemsAndHud()
        {
            Scene scene = OpenForInspection(ScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);
                Assert.That(FindInScene<ShiftSessionController>(scene), Is.Not.Null);
                Assert.That(FindInScene<PauseMenuController>(scene), Is.Not.Null);
                Assert.That(FindInScene<ShiftSummaryUI>(scene), Is.Not.Null);
                Assert.That(FindInScene<MinimapController>(scene), Is.Not.Null);

                Assert.That(
                    FindInScene<CareerManager>(scene),
                    Is.Null,
                    "La escena integrada debe depender del CareerManager persistente del menú.");

                GameObject canvas = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvas, Is.Not.Null, "Falta Canvas_HUD.");
                Assert.That(
                    canvas.GetComponentsInChildren<TMP_Text>(true).Length,
                    Is.GreaterThan(0),
                    "El HUD integrado debe usar TMP_Text.");
                Assert.That(
                    canvas.GetComponentsInChildren<Text>(true),
                    Is.Empty,
                    "El HUD integrado no debe contener textos legacy UnityEngine.UI.Text.");

                Assert.That(FindObjectInScene(scene, "Panel_PauseMenu"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Panel_ShiftSummary"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Btn_Abandon"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Btn_Help"), Is.Not.Null);
                Assert.That(FindObjectInScene(scene, "Panel_HelpModal"), Is.Not.Null);

                Assert.That(FindObjectInScene(scene, "Panel_StartPrompt"), Is.Null, "Panel_StartPrompt no debe existir en la escena integrada.");
                Assert.That(FindObjectInScene(scene, "Btn_StartShift"), Is.Null, "Btn_StartShift no debe existir en la escena integrada.");

                GameObject countdownPanel = FindObjectInScene(scene, "Panel_StartCountdown");
                Assert.That(countdownPanel, Is.Not.Null, "Falta 'Panel_StartCountdown' en Canvas_HUD.");
                GameObject countdownTextGo = FindDescendantByName(countdownPanel, "Text_CountdownValue");
                Assert.That(countdownTextGo, Is.Not.Null, "Falta 'Text_CountdownValue' en Panel_StartCountdown.");
                TMP_Text countdownText = countdownTextGo.GetComponent<TMP_Text>();
                Assert.That(countdownText, Is.Not.Null, "'Text_CountdownValue' debe tener TMP_Text.");

                StartShiftPromptUI startPrompt = FindInScene<StartShiftPromptUI>(scene);
                Assert.That(startPrompt, Is.Not.Null, "Falta StartShiftPromptUI en la escena integrada.");
                Assert.That(startPrompt.CountdownPanel, Is.EqualTo(countdownPanel), "StartShiftPromptUI.CountdownPanel debe apuntar a Panel_StartCountdown.");
                Assert.That(startPrompt.CountdownCanvasGroup, Is.Not.Null, "StartShiftPromptUI.CountdownCanvasGroup debe estar enlazado.");
                Assert.That(startPrompt.CountdownText, Is.EqualTo(countdownText), "StartShiftPromptUI.CountdownText debe apuntar a Text_CountdownValue.");
                Assert.That(startPrompt.BusInputReader, Is.Not.Null, "StartShiftPromptUI.BusInputReader debe estar enlazado.");
                Assert.That(startPrompt.StartButton, Is.Null, "StartShiftPromptUI.StartButton debe ser null.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_HelpModal_IsConfiguredWithCategoriesAndPreviewWidgets()
        {
            Scene scene = OpenForInspection(ScenePath, out bool openedByTest);
            try
            {
                GameObject btnHelp = FindObjectInScene(scene, "Btn_Help");
                Assert.That(btnHelp, Is.Not.Null, "Falta 'Btn_Help' en Panel_PauseMenu.");
                Assert.That(btnHelp.GetComponent<Button>(), Is.Not.Null, "'Btn_Help' debe tener componente Button.");

                GameObject helpModal = FindObjectInScene(scene, "Panel_HelpModal");
                Assert.That(helpModal, Is.Not.Null, "Falta 'Panel_HelpModal' en Canvas_HUD.");

                ScrollRect scrollRect = helpModal.GetComponentInChildren<ScrollRect>(true);
                Assert.That(scrollRect, Is.Not.Null, "'Panel_HelpModal' debe contener un ScrollRect.");

                HelpPanelController helpController = FindInScene<HelpPanelController>(scene);
                Assert.That(helpController, Is.Not.Null, "Falta HelpPanelController en la escena integrada.");

                var helpSo = new SerializedObject(helpController);
                Assert.That(helpSo.FindProperty("_helpPanel").objectReferenceValue, Is.EqualTo(helpModal));
                Assert.That(helpSo.FindProperty("_scrollRect").objectReferenceValue, Is.EqualTo(scrollRect));
                Assert.That(helpSo.FindProperty("_backButton").objectReferenceValue, Is.Not.Null);
                Assert.That(helpSo.FindProperty("_startShiftButton").objectReferenceValue, Is.Not.Null);
                Assert.That(helpSo.FindProperty("_footerContainer").objectReferenceValue, Is.Not.Null);
                Assert.That(helpSo.FindProperty("_dontShowAgainToggle").objectReferenceValue, Is.Not.Null);

                PauseMenuController pauseController = FindInScene<PauseMenuController>(scene);
                Assert.That(pauseController, Is.Not.Null);
                var pauseSo = new SerializedObject(pauseController);
                Assert.That(pauseSo.FindProperty("_helpButton").objectReferenceValue, Is.EqualTo(btnHelp.GetComponent<Button>()));
                Assert.That(pauseSo.FindProperty("_helpPanelController").objectReferenceValue, Is.EqualTo(helpController));

                StartShiftPromptUI startPrompt = FindInScene<StartShiftPromptUI>(scene);
                Assert.That(startPrompt, Is.Not.Null);
                var promptSo = new SerializedObject(startPrompt);
                Assert.That(promptSo.FindProperty("_helpPanelController").objectReferenceValue, Is.EqualTo(helpController));

                GameObject helpWindow = FindDescendantByName(helpModal, "Panel_HelpWindow");
                Assert.That(helpWindow, Is.Not.Null, "Falta 'Panel_HelpWindow' en Panel_HelpModal.");
                RectTransform helpWindowRt = helpWindow.GetComponent<RectTransform>();
                Assert.That(helpWindowRt, Is.Not.Null, "'Panel_HelpWindow' debe tener RectTransform.");
                Assert.That(helpWindowRt.sizeDelta.x, Is.LessThanOrEqualTo(1120f), "'Panel_HelpWindow' debe tener ancho <= 1120f.");

                CampusUiThemeAsset theme = helpController.Theme;
                Assert.That(theme, Is.Not.Null, "HelpPanelController debe resolver CampusUiThemeAsset.");

                GameObject titleLedGo = FindDescendantByName(helpModal, "Display_HelpTitleLed");
                Assert.That(titleLedGo, Is.Not.Null, "Falta 'Display_HelpTitleLed' en Panel_HelpModal.");
                LedDotMatrixDisplay titleLed = titleLedGo.GetComponent<LedDotMatrixDisplay>();
                Assert.That(titleLed, Is.Not.Null, "'Display_HelpTitleLed' debe tener componente LedDotMatrixDisplay.");

                TMP_Text titleText = FindDescendantByName(titleLedGo, "Text_HelpTitle")?.GetComponent<TMP_Text>();
                Assert.That(titleText, Is.Not.Null, "Falta 'Text_HelpTitle' dentro de 'Display_HelpTitleLed'.");
                Assert.That(titleText.text, Does.Contain("INFORMACIÓN"), "'Text_HelpTitle' debe contener 'INFORMACIÓN'.");
                Assert.That(titleText.alignment, Is.EqualTo(TextAlignmentOptions.Center), "'Text_HelpTitle' debe estar centrado.");
                Assert.That(titleText.font, Is.EqualTo(theme.LedMatrixFont), "'Text_HelpTitle' debe usar theme.LedMatrixFont.");

                GameObject objCard = FindDescendantByName(helpModal, "Card_HelpObjective");
                GameObject mechCard = FindDescendantByName(helpModal, "Card_HelpMechanics");
                GameObject indCard = FindDescendantByName(helpModal, "Card_HelpIndicators");
                Assert.That(objCard, Is.Not.Null, "Falta tarjeta 'Card_HelpObjective'.");
                Assert.That(mechCard, Is.Not.Null, "Falta tarjeta 'Card_HelpMechanics'.");
                Assert.That(indCard, Is.Not.Null, "Falta tarjeta 'Card_HelpIndicators'.");

                TMP_Text objHeader = FindDescendantByName(objCard, "Text_ObjectiveHeader")?.GetComponent<TMP_Text>();
                TMP_Text mechHeader = FindDescendantByName(mechCard, "Text_MechanicsHeader")?.GetComponent<TMP_Text>();
                TMP_Text indHeader = FindDescendantByName(indCard, "Text_IndicatorsHeader")?.GetComponent<TMP_Text>();
                Assert.That(objHeader?.text, Is.EqualTo("OBJETIVO DEL JUEGO"));
                Assert.That(mechHeader?.text, Is.EqualTo("MECÁNICAS BÁSICAS"));
                Assert.That(indHeader?.text, Is.EqualTo("INDICADORES"));

                Assert.That(objHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
                Assert.That(mechHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
                Assert.That(indHeader.GetComponent<ThemedLabel>()?.Tone, Is.EqualTo(LabelTone.DeepInk));
                Assert.That(objHeader.color, Is.EqualTo(theme.LedHousingDark));
                Assert.That(mechHeader.color, Is.EqualTo(theme.LedHousingDark));
                Assert.That(indHeader.color, Is.EqualTo(theme.LedHousingDark));

                Assert.That(FindDescendantByName(objCard, "Diagram_RouteLine"), Is.Null, "'Diagram_RouteLine' no debe existir en Card_HelpObjective.");
                Assert.That(FindDescendantByName(objCard, "Row_ObjectivePillars"), Is.Null, "'Row_ObjectivePillars' no debe existir en Card_HelpObjective.");

                GameObject goalsList = FindDescendantByName(objCard, "List_ObjectiveGoals");
                Assert.That(goalsList, Is.Not.Null, "Falta 'List_ObjectiveGoals' en Card_HelpObjective.");
                Assert.That(goalsList.transform.childCount, Is.EqualTo(3), "'List_ObjectiveGoals' debe tener 3 filas.");
                for (int i = 0; i < goalsList.transform.childCount; i++)
                {
                    Image[] rowImages = goalsList.transform.GetChild(i).GetComponentsInChildren<Image>(true);
                    bool hasAssignedIcon = false;
                    for (int j = 0; j < rowImages.Length; j++)
                    {
                        if (rowImages[j] != null && rowImages[j].sprite != null)
                        {
                            hasAssignedIcon = true;
                            break;
                        }
                    }
                    Assert.That(hasAssignedIcon, Is.True, $"La fila #{i} de 'List_ObjectiveGoals' debe tener un icono asignado.");
                }

                HudIndicatorPreviewWidget[] previewWidgets = helpModal.GetComponentsInChildren<HudIndicatorPreviewWidget>(true);
                Assert.That(previewWidgets.Length, Is.GreaterThanOrEqualTo(11), "Se esperaban al menos 11 HudIndicatorPreviewWidget en Panel_HelpModal.");

                for (int i = 0; i < previewWidgets.Length; i++)
                {
                    var widgetSo = new SerializedObject(previewWidgets[i]);
                    var bg = widgetSo.FindProperty("_circleBackground").objectReferenceValue as Image;
                    var icon = widgetSo.FindProperty("_icon").objectReferenceValue as Image;
                    var alertRing = widgetSo.FindProperty("_alertRing").objectReferenceValue as Image;
                    var ringFill = widgetSo.FindProperty("_ringFill").objectReferenceValue as Image;

                    Assert.That(bg, Is.Not.Null, $"HudIndicatorPreviewWidget '{previewWidgets[i].name}' requiere _circleBackground.");
                    Assert.That(bg.sprite, Is.Not.Null, $"_circleBackground de '{previewWidgets[i].name}' requiere sprite real.");
                    Assert.That(icon, Is.Not.Null, $"HudIndicatorPreviewWidget '{previewWidgets[i].name}' requiere _icon.");
                    Assert.That(icon.sprite, Is.Not.Null, $"_icon de '{previewWidgets[i].name}' requiere sprite real.");

                    if (alertRing != null)
                    {
                        Assert.That(alertRing.sprite, Is.Not.Null, $"_alertRing de '{previewWidgets[i].name}' requiere sprite real.");
                    }

                    if (ringFill != null)
                    {
                        Assert.That(ringFill.sprite, Is.Not.Null, $"_ringFill de '{previewWidgets[i].name}' requiere sprite real.");
                    }
                }

                Assert.That(helpModal.GetComponentsInChildren<Text>(true), Is.Empty, "Panel_HelpModal no debe contener UnityEngine.UI.Text legacy.");

                TMP_Text[] helpTexts = helpModal.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(helpTexts.Length, Is.GreaterThan(0));
                for (int i = 0; i < helpTexts.Length; i++)
                {
                    TMP_Text t = helpTexts[i];
                    Assert.That(t.fontSize, Is.GreaterThanOrEqualTo(18f), $"El TMP_Text '{t.gameObject.name}' en Panel_HelpModal tiene fontSize < 18f ({t.fontSize}).");
                    Assert.That(t.overflowMode, Is.Not.EqualTo(TextOverflowModes.Ellipsis), $"El TMP_Text '{t.gameObject.name}' en Panel_HelpModal no debe usar TextOverflowModes.Ellipsis.");
                }
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void MainMenu_TargetsIntegratedScene()
        {
            Scene scene = OpenForInspection(MainMenuPath, out bool openedByTest);
            try
            {
                MainMenuUIController controller = FindInScene<MainMenuUIController>(scene);
                Assert.That(controller, Is.Not.Null, "Falta MainMenuUIController.");

                var serialized = new SerializedObject(controller);
                SerializedProperty gameplayScene = serialized.FindProperty("_gameplaySceneName");
                Assert.That(gameplayScene, Is.Not.Null);
                Assert.That(gameplayScene.stringValue, Is.EqualTo("CaceresCampusIntegrated"));
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void BuildSettings_ContainsIntegratedSceneEnabled()
        {
            bool found = false;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null &&
                    scenes[i].enabled &&
                    string.Equals(scenes[i].path, ScenePath, System.StringComparison.Ordinal))
                {
                    found = true;
                    break;
                }
            }

            Assert.That(found, Is.True, "CaceresCampusIntegrated debe estar habilitada en EditorBuildSettings.");
        }

        private static Scene OpenForInspection(string path, out bool openedByTest)
        {
            openedByTest = false;
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                return scene;
            }

            openedByTest = true;
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static void CloseIfOpened(Scene scene, bool openedByTest)
        {
            if (openedByTest && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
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

        private static GameObject FindObjectInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root.name == name)
                {
                    return root;
                }

                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    if (transforms[j] != null && transforms[j].name == name)
                    {
                        return transforms[j].gameObject;
                    }
                }
            }

            return null;
        }

        private static GameObject FindDescendantByName(GameObject root, string name)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name == name)
                {
                    return transforms[i].gameObject;
                }
            }

            return null;
        }
    }
}
