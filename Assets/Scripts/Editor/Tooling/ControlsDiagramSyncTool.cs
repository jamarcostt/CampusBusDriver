using System;
using System.Collections.Generic;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta quirúrgica para sincronizar únicamente los diagramas de controles
    /// en MainMenuScene y CaceresCampusIntegrated sin reconstruir las escenas ni el HUD.
    /// </summary>
    public static class ControlsDiagramSyncTool
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CampusScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";
        private const string HelpContentRelativePath = "Panel_HelpWindow/Scroll_HelpContent/Viewport/Content";

        [Serializable]
        private sealed class MainMenuReport
        {
            public string scenePath;
            public bool foundPanelSettingsModal;
            public bool foundCardSettingsControls;
            public int removedOldDiagrams;
            public bool createdDiagram;
            public bool hasKeyX;
            public bool hasGamepadDiagram;
            public bool hasTabSwitcher;
            public bool saved;
        }

        [Serializable]
        private sealed class CampusHelpReport
        {
            public string scenePath;
            public bool foundHelpContent;
            public int cardHelpMechanicsIndex = -1;
            public int cardHelpControlsIndex = -1;
            public int cardHelpIndicatorsIndex = -1;
            public bool hasKeyX;
            public bool hasGamepadDiagram;
            public bool hasTabSwitcher;
            public bool saved;
        }

        [Serializable]
        private sealed class SyncResult
        {
            public bool hasGamepadSilhouetteSprite;
            public MainMenuReport mainMenuScene = new MainMenuReport();
            public CampusHelpReport caceresCampusIntegrated = new CampusHelpReport();
        }

        [Serializable]
        private sealed class MainSettingsGamepadReport
        {
            public string scenePath;
            public bool foundCardSettingsGame;
            public bool updatedHeight428;
            public bool renamedMouseSensitivityLabel;
            public bool createdGamepadSensitivityRow;
            public bool wiredControllerFields;
            public bool preservedMenuMusicClip;
            public bool saved;
        }

        [Serializable]
        private sealed class PauseSettingsGamepadReport
        {
            public string scenePath;
            public string status;
            public bool foundCardPauseSettings;
            public bool sizeIs560x628;
            public bool hasMouseRow;
            public bool hasGamepadRow;
            public bool hasInverseSteeringRow;
            public bool hasBackButtonHoverAnimator;
            public bool noTopStripe;
            public bool preservedPauseOpenClip;
            public bool preservedRefTraficoInactive;
        }

        [Serializable]
        private sealed class PauseAndMainSettingsSyncResult
        {
            public MainSettingsGamepadReport mainMenuScene = new MainSettingsGamepadReport();
            public PauseSettingsGamepadReport caceresCampusIntegrated = new PauseSettingsGamepadReport();
        }

        /// <summary>
        /// Actualiza quirúrgicamente los diagramas de teclado + mando y selector de pestañas
        /// en <c>MainMenuScene</c> y <c>CaceresCampusIntegrated</c>.
        /// </summary>
        public static string SyncControlsDiagramsInScenes(string argsJson = null)
        {
            CampusUiThemeAsset theme = ResolveTheme();
            Sprite gamepadSilhouette = ResolveOrGenerateGamepadSilhouette();

            SyncResult result = new SyncResult
            {
                hasGamepadSilhouetteSprite = gamepadSilhouette != null,
                mainMenuScene = SyncMainMenuScene(theme, gamepadSilhouette),
                caceresCampusIntegrated = SyncCampusScene(theme)
            };

            return JsonUtility.ToJson(result, true);
        }

        /// <summary>
        /// Aplica quirúrgicamente los ajustes de sensibilidad de mando y dirección inversa
        /// en <c>Card_SettingsGame</c> (<c>MainMenuScene.unity</c>) y <c>Card_PauseSettings</c>
        /// (<c>CaceresCampusIntegrated.unity</c>), preservando clips, tráfico y occlusion culling.
        /// </summary>
        public static string SyncPauseAndMainSettingsGamepadUi(string argsJson = null)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            var result = new PauseAndMainSettingsSyncResult
            {
                mainMenuScene = SyncMainMenuSettingsGameCard(theme),
                caceresCampusIntegrated = SyncCampusPauseSettingsCard()
            };

            return JsonUtility.ToJson(result, true);
        }

        private static Sprite ResolveOrGenerateGamepadSilhouette()
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CampusUiAssetPipeline.GamepadSilhouettePath);
            if (sprite == null)
            {
                sprite = CampusUiAssetPipeline.GenerateAndImportGamepadSilhouetteSprite();
            }

            return sprite;
        }

        private static CampusUiThemeAsset ResolveTheme()
        {
            CampusUiThemeAsset asset = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            return CampusUiThemeAsset.Resolve(asset);
        }

        private static MainMenuReport SyncMainMenuScene(CampusUiThemeAsset theme, Sprite gamepadSilhouette)
        {
            MainMenuReport report = new MainMenuReport
            {
                scenePath = MainMenuScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Transform settingsModal = FindFirstInSceneByName(scene, "Panel_SettingsModal");
            report.foundPanelSettingsModal = settingsModal != null;

            if (settingsModal == null)
            {
                return report;
            }

            Transform controlsCard = FindDescendantByName(settingsModal, "Card_SettingsControls");
            report.foundCardSettingsControls = controlsCard != null;

            if (controlsCard == null)
            {
                return report;
            }

            Sprite keycapSkin = ResolveKeycapSkin(theme, controlsCard);

            for (int i = controlsCard.childCount - 1; i >= 0; i--)
            {
                Transform child = controlsCard.GetChild(i);
                if (child != null && (child.name == "Diagram_Controls" || child.name == "Diagram_GamepadControls" || child.name == "Selector_ControlsTabs"))
                {
                    report.removedOldDiagrams++;
                }
            }

            ControlsTabSwitcher switcher = CampusUiScaffoldKit.AttachControlsTabsAndDiagrams(
                controlsCard.gameObject,
                theme,
                keycapSkin,
                gamepadSilhouette);

            Transform diagram = controlsCard.Find("Diagram_Controls");
            Transform gamepadDiagram = controlsCard.Find("Diagram_GamepadControls");
            report.createdDiagram = diagram != null;
            report.hasKeyX = diagram != null && FindDescendantByName(diagram, "Key_X") != null;
            report.hasGamepadDiagram = gamepadDiagram != null;
            report.hasTabSwitcher = switcher != null;

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);
            return report;
        }

        private static CampusHelpReport SyncCampusScene(CampusUiThemeAsset theme)
        {
            CampusHelpReport report = new CampusHelpReport
            {
                scenePath = CampusScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(CampusScenePath, OpenSceneMode.Single);
            Transform helpModal = FindFirstInSceneByName(scene, "Panel_HelpModal");
            Transform content = helpModal != null ? helpModal.Find(HelpContentRelativePath) : null;
            if (content == null && helpModal != null)
            {
                content = FindDescendantByName(helpModal, "Content");
            }

            report.foundHelpContent = content != null;
            if (content == null)
            {
                return report;
            }

            GameObject card = DrivingHudScaffoldBuilder.EnsureHelpControlsCardInContent(content, theme);

            Transform mechanicsCard = content.Find("Card_HelpMechanics");
            Transform controlsCard = card != null ? card.transform : content.Find("Card_HelpControls");
            Transform indicatorsCard = content.Find("Card_HelpIndicators");

            report.cardHelpMechanicsIndex = mechanicsCard != null ? mechanicsCard.GetSiblingIndex() : -1;
            report.cardHelpControlsIndex = controlsCard != null ? controlsCard.GetSiblingIndex() : -1;
            report.cardHelpIndicatorsIndex = indicatorsCard != null ? indicatorsCard.GetSiblingIndex() : -1;
            report.hasKeyX = controlsCard != null && FindDescendantByName(controlsCard, "Key_X") != null;
            report.hasGamepadDiagram = controlsCard != null && controlsCard.Find("Diagram_GamepadControls") != null;
            report.hasTabSwitcher = controlsCard != null && controlsCard.GetComponent<ControlsTabSwitcher>() != null;

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);
            return report;
        }

        [Serializable]
        private sealed class SliderSpacingCardReport
        {
            public string scenePath;
            public bool foundCard;
            public int updatedSliderRows;
            public bool saved;
        }

        [Serializable]
        private sealed class SliderSpacingSyncResult
        {
            public string silhouetteStatus;
            public SliderSpacingCardReport mainMenuScene = new SliderSpacingCardReport();
            public SliderSpacingCardReport caceresCampusIntegrated = new SliderSpacingCardReport();
        }

        /// <summary>
        /// Regenera la silueta del mando y sincroniza quirúrgicamente el espaciado de
        /// Text_Label, Slider y Text_Value en Card_SettingsGame y Card_PauseSettings.
        /// </summary>
        public static void SyncSettingsSliderLabelSpacingInScenes(string argsJson = null)
        {
            string silhouetteStatus = CampusUiAssetPipeline.RegenerateGamepadSilhouetteOnly();
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(
                AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath));

            var result = new SliderSpacingSyncResult
            {
                silhouetteStatus = silhouetteStatus,
                mainMenuScene = SyncMainMenuSliderSpacing(theme),
                caceresCampusIntegrated = SyncCampusPauseSliderSpacing(theme)
            };

            Debug.Log("[ControlsDiagramSyncTool] SyncSettingsSliderLabelSpacingInScenes: " + JsonUtility.ToJson(result, true));
        }

        private static SliderSpacingCardReport SyncMainMenuSliderSpacing(CampusUiThemeAsset theme)
        {
            var report = new SliderSpacingCardReport { scenePath = MainMenuScenePath };
            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Transform settingsModal = FindFirstInSceneByName(scene, "Panel_SettingsModal");
            Transform gameCard = settingsModal != null ? FindDescendantByName(settingsModal, "Card_SettingsGame") : null;
            report.foundCard = gameCard != null;
            if (gameCard == null)
            {
                return report;
            }

            report.updatedSliderRows = ApplySliderRowSpacingInCard(gameCard, theme);
            if (report.updatedSliderRows > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
            }

            return report;
        }

        private static SliderSpacingCardReport SyncCampusPauseSliderSpacing(CampusUiThemeAsset theme)
        {
            var report = new SliderSpacingCardReport { scenePath = CampusScenePath };
            Scene scene = EditorSceneManager.OpenScene(CampusScenePath, OpenSceneMode.Single);
            PauseMenuController pm = Object.FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
            Transform pausePanel = pm != null && pm.PausePanel != null ? pm.PausePanel.transform : null;
            Transform settingsCard = pausePanel != null
                ? pausePanel.Find("Card_PauseSettings")
                : FindFirstInSceneByName(scene, "Card_PauseSettings");

            report.foundCard = settingsCard != null;
            if (settingsCard == null)
            {
                return report;
            }

            report.updatedSliderRows = ApplySliderRowSpacingInCard(settingsCard, theme);
            if (report.updatedSliderRows > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
            }

            return report;
        }

        private static int ApplySliderRowSpacingInCard(Transform card, CampusUiThemeAsset theme)
        {
            if (card == null)
            {
                return 0;
            }

            Slider[] sliders = card.GetComponentsInChildren<Slider>(true);
            int updated = 0;

            foreach (Slider slider in sliders)
            {
                if (slider == null)
                {
                    continue;
                }

                Transform row = slider.transform.parent;
                if (row == null)
                {
                    continue;
                }

                RectTransform rowRt = row as RectTransform;
                float rowWidth = rowRt != null && rowRt.sizeDelta.x > 0f
                    ? rowRt.sizeDelta.x
                    : (rowRt != null ? rowRt.rect.width : 0f);
                float rowHeight = rowRt != null && rowRt.sizeDelta.y > 0f
                    ? rowRt.sizeDelta.y
                    : (rowRt != null && rowRt.rect.height > 0f ? rowRt.rect.height : 64f);

                if (rowWidth <= 0f)
                {
                    continue;
                }

                TMP_Text labelTmp = row.Find("Text_Label")?.GetComponent<TMP_Text>();
                TMP_Text valueTmp = row.Find("Text_Value")?.GetComponent<TMP_Text>();
                RectTransform sliderRt = slider.GetComponent<RectTransform>();
                RectTransform valueRt = valueTmp != null ? valueTmp.rectTransform : null;

                CampusUiScaffoldKit.ApplySettingSliderRowLayout(
                    rowWidth,
                    rowHeight,
                    theme,
                    labelTmp,
                    sliderRt,
                    valueRt);

                EditorUtility.SetDirty(row.gameObject);
                if (labelTmp != null) EditorUtility.SetDirty(labelTmp);
                if (valueTmp != null) EditorUtility.SetDirty(valueTmp);
                if (sliderRt != null) EditorUtility.SetDirty(sliderRt);
                updated++;
            }

            return updated;
        }

        private static MainSettingsGamepadReport SyncMainMenuSettingsGameCard(CampusUiThemeAsset theme)
        {
            var report = new MainSettingsGamepadReport
            {
                scenePath = MainMenuScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            Transform settingsModal = FindFirstInSceneByName(scene, "Panel_SettingsModal");
            Transform gameCard = settingsModal != null ? FindDescendantByName(settingsModal, "Card_SettingsGame") : null;
            report.foundCardSettingsGame = gameCard != null;
            if (gameCard == null)
            {
                return report;
            }

            RectTransform gameCardRt = gameCard.GetComponent<RectTransform>();
            if (gameCardRt != null)
            {
                gameCardRt.sizeDelta = new Vector2(982f, 428f);
            }
            LayoutElement gameLayout = gameCard.GetComponent<LayoutElement>();
            if (gameLayout != null)
            {
                gameLayout.minHeight = 428f;
                gameLayout.preferredHeight = 428f;
            }
            report.updatedHeight428 = true;

            Transform mouseRow = gameCard.Find("Slider_CameraSensitivity");
            if (mouseRow != null)
            {
                Transform labelTf = mouseRow.Find("Text_Label");
                TMP_Text labelTmp = labelTf != null ? labelTf.GetComponent<TMP_Text>() : null;
                if (labelTmp != null)
                {
                    labelTmp.text = "Sensibilidad Cámara (Ratón)";
                    report.renamedMouseSensitivityLabel = true;
                }
            }

            Transform existingGamepadRow = gameCard.Find("Slider_GamepadCameraSensitivity");
            if (existingGamepadRow != null)
            {
                Object.DestroyImmediate(existingGamepadRow.gameObject);
            }

            Slider gamepadSensSlider = CampusUiScaffoldKit.CreateSettingSliderRow(
                gameCard,
                "Slider_GamepadCameraSensitivity",
                "Sensibilidad Cámara (Mando)",
                0.25f,
                3.0f,
                false,
                new Vector2(20f, -126f),
                new Vector2(944f, 64f),
                theme,
                out _,
                out TMP_Text gamepadSensValText);
            report.createdGamepadSensitivityRow = gamepadSensSlider != null && gamepadSensValText != null;

            SetTopLeftAnchoredPos(gameCard.Find("Slider_QualityLevel"), new Vector2(20f, -194f));
            SetTopLeftAnchoredPos(gameCard.Find("Toggle_InvertSteering"), new Vector2(20f, -262f));
            SetTopLeftAnchoredPos(gameCard.Find("Toggle_FullScreen"), new Vector2(20f, -330f));

            MainMenuUIController menuController = Object.FindFirstObjectByType<MainMenuUIController>(FindObjectsInactive.Include);
            if (menuController != null)
            {
                SerializedObject so = new SerializedObject(menuController);
                so.FindProperty("_gamepadCameraSensitivitySlider").objectReferenceValue = gamepadSensSlider;
                so.FindProperty("_gamepadCameraSensitivityValueText").objectReferenceValue = gamepadSensValText;
                report.preservedMenuMusicClip = so.FindProperty("_menuMusicClip").objectReferenceValue != null;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(menuController);
                report.wiredControllerFields = true;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);
            return report;
        }

        private static PauseSettingsGamepadReport SyncCampusPauseSettingsCard()
        {
            string status = PalmAndRoadGapsTool.SetupPauseSettingsAndPopAudio();
            Scene scene = SceneManager.GetActiveScene();
            PauseMenuController pm = Object.FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
            Transform pausePanel = pm != null && pm.PausePanel != null ? pm.PausePanel.transform : null;
            Transform settingsCard = pausePanel != null ? pausePanel.Find("Card_PauseSettings") : null;
            RectTransform settingsRt = settingsCard as RectTransform;
            Transform btnBack = settingsCard != null ? settingsCard.Find("Btn_SettingsBack") : null;
            Transform refTrafico = FindFirstInSceneByName(scene, "Ref_Trafico");

            bool preservedPauseOpen = false;
            if (pm != null)
            {
                SerializedObject so = new SerializedObject(pm);
                preservedPauseOpen = so.FindProperty("_pauseOpenClip").objectReferenceValue != null;
            }

            return new PauseSettingsGamepadReport
            {
                scenePath = CampusScenePath,
                status = status,
                foundCardPauseSettings = settingsCard != null,
                sizeIs560x628 = settingsRt != null && Mathf.Approximately(settingsRt.sizeDelta.x, 560f) && Mathf.Approximately(settingsRt.sizeDelta.y, 628f),
                hasMouseRow = settingsCard != null && settingsCard.Find("Row_MouseCameraSensitivity") != null,
                hasGamepadRow = settingsCard != null && settingsCard.Find("Row_GamepadCameraSensitivity") != null,
                hasInverseSteeringRow = settingsCard != null && settingsCard.Find("Row_InverseSteering") != null,
                hasBackButtonHoverAnimator = btnBack != null && btnBack.GetComponent<UiButtonHoverAnimator>() != null,
                noTopStripe = settingsCard != null && settingsCard.Find("TopStripe") == null,
                preservedPauseOpenClip = preservedPauseOpen,
                preservedRefTraficoInactive = refTrafico == null || !refTrafico.gameObject.activeSelf
            };
        }

        private static void SetTopLeftAnchoredPos(Transform tf, Vector2 anchoredPos)
        {
            if (tf is RectTransform rt)
            {
                rt.anchoredPosition = anchoredPos;
            }
        }

        private static Sprite ResolveKeycapSkin(CampusUiThemeAsset theme, Transform controlsCard)
        {
            if (theme != null)
            {
                if (theme.CardSkin != null)
                {
                    return theme.CardSkin;
                }

                if (theme.PillSkin != null)
                {
                    return theme.PillSkin;
                }
            }

            if (controlsCard != null)
            {
                Transform existingDiagram = controlsCard.Find("Diagram_Controls");
                if (existingDiagram != null)
                {
                    Image[] images = existingDiagram.GetComponentsInChildren<Image>(true);
                    foreach (Image img in images)
                    {
                        if (img != null && img.sprite != null && img.gameObject.name.StartsWith("Key_", StringComparison.Ordinal))
                        {
                            return img.sprite;
                        }
                    }
                }
            }

            string[] spriteGuids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/UI" });
            foreach (string guid in spriteGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.IndexOf("keycap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("card", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Sprite loaded = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
            }

            return null;
        }

        private static Transform FindFirstInSceneByName(Scene scene, string objectName)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots)
            {
                if (root == null)
                {
                    continue;
                }

                Transform match = FindDescendantByName(root.transform, objectName);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            Queue<Transform> queue = new Queue<Transform>();
            queue.Enqueue(root);

            while (queue.Count > 0)
            {
                Transform current = queue.Dequeue();
                if (current.name == targetName)
                {
                    return current;
                }

                for (int i = 0; i < current.childCount; i++)
                {
                    queue.Enqueue(current.GetChild(i));
                }
            }

            return null;
        }
    }
}
