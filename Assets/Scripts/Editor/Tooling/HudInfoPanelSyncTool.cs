using System;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Runtime.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta quirúrgica para sincronizar <c>Panel_ShiftInfo</c> en <c>Canvas_HUD</c>
    /// dentro de <c>CaceresCampusIntegrated.unity</c> sin reconstruir la escena ni alterar audio/tráfico/culling.
    /// </summary>
    public static class HudInfoPanelSyncTool
    {
        private const string CampusScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string ThemeAssetPath = "Assets/UI/Theme/CampusUiTheme.asset";

        [Serializable]
        private sealed class SyncReport
        {
            public string scenePath;
            public bool foundCanvasHud;
            public bool foundHudController;
            public bool createdPanelShiftInfo;
            public int panelSiblingIndex = -1;
            public int hudChildCount;
            public bool trendIconAssigned;
            public bool wiredShiftInfoFields;
            public bool saved;
        }

        /// <summary>
        /// Abre <c>CaceresCampusIntegrated.unity</c>, crea/actualiza <c>Panel_ShiftInfo</c>
        /// en <c>Canvas_HUD</c>, conecta las referencias en <see cref="DrivingHUDController"/> y guarda la escena.
        /// </summary>
        public static string SyncShiftInfoPanelInIntegratedScene(string argsJson = null)
        {
            SyncReport report = new SyncReport
            {
                scenePath = CampusScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(CampusScenePath, OpenSceneMode.Single);
            Transform canvasHud = FindInSceneByName(scene, "Canvas_HUD");
            report.foundCanvasHud = canvasHud != null;

            if (canvasHud == null)
            {
                return JsonUtility.ToJson(report, true);
            }

            CampusUiThemeAsset themeAsset = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(ThemeAssetPath);
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(themeAsset);

            GameObject panelGo = DrivingHudScaffoldBuilder.EnsureShiftInfoPanelInHud(canvasHud, theme);
            report.createdPanelShiftInfo = panelGo != null;
            report.hudChildCount = canvasHud.childCount;
            if (panelGo != null)
            {
                report.panelSiblingIndex = panelGo.transform.GetSiblingIndex();
            }

            report.trendIconAssigned = HudIconGenerator.LoadIcon(HudIconGenerator.TrendTriangleFile) != null;

            DrivingHUDController hudController = canvasHud.GetComponent<DrivingHUDController>();
            report.foundHudController = hudController != null;
            if (hudController != null)
            {
                SerializedObject hudSo = new SerializedObject(hudController);
                report.wiredShiftInfoFields =
                    hudSo.FindProperty("_shiftInfoPanel").objectReferenceValue != null &&
                    hudSo.FindProperty("_infoPassengersValueText").objectReferenceValue != null &&
                    hudSo.FindProperty("_infoRemainingStopsValueText").objectReferenceValue != null &&
                    hudSo.FindProperty("_infoReputationIndexValueText").objectReferenceValue != null &&
                    hudSo.FindProperty("_infoReputationTrendIcon").objectReferenceValue != null;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            report.saved = EditorSceneManager.SaveScene(scene);

            return JsonUtility.ToJson(report, true);
        }

        private static Transform FindInSceneByName(Scene scene, string objectName)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindDescendantByName(roots[i].transform, objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindDescendantByName(Transform root, string objectName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == objectName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendantByName(root.GetChild(i), objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
