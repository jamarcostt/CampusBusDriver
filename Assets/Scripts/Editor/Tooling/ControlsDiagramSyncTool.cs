using System;
using System.Collections.Generic;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.UI;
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
            public bool saved;
        }

        [Serializable]
        private sealed class SyncResult
        {
            public MainMenuReport mainMenuScene = new MainMenuReport();
            public CampusHelpReport caceresCampusIntegrated = new CampusHelpReport();
        }

        /// <summary>
        /// Actualiza quirúrgicamente <c>Diagram_Controls</c> en <c>MainMenuScene</c>
        /// y <c>Card_HelpControls</c> en <c>CaceresCampusIntegrated</c>.
        /// </summary>
        public static string SyncControlsDiagramsInScenes(string argsJson = null)
        {
            CampusUiThemeAsset theme = ResolveTheme();

            SyncResult result = new SyncResult
            {
                mainMenuScene = SyncMainMenuScene(theme),
                caceresCampusIntegrated = SyncCampusScene(theme)
            };

            return JsonUtility.ToJson(result, true);
        }

        private static CampusUiThemeAsset ResolveTheme()
        {
            CampusUiThemeAsset asset = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            return CampusUiThemeAsset.Resolve(asset);
        }

        private static MainMenuReport SyncMainMenuScene(CampusUiThemeAsset theme)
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
                if (child != null && child.name == "Diagram_Controls")
                {
                    Object.DestroyImmediate(child.gameObject);
                    report.removedOldDiagrams++;
                }
            }

            GameObject diagram = CampusUiScaffoldKit.CreateControlsDiagram(controlsCard, theme, keycapSkin);
            report.createdDiagram = diagram != null;
            report.hasKeyX = diagram != null && FindDescendantByName(diagram.transform, "Key_X") != null;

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

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);
            return report;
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
