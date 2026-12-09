using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta quirúrgica de limpieza de franjas decorativas verdes en UI sin reconstruir escenas.
    /// </summary>
    public static class UiDecorativeStripeCleanupTool
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
        private const string CampusScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";

        private static readonly HashSet<string> ProtectedStatsChildNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "ProgressBar_Track",
            "ProgressBar_Fill",
            "RepRangeBar_Track",
            "RepRangeBar_Current",
            "Marker_RepMin",
            "Marker_RepMax"
        };

        [Serializable]
        private sealed class SceneCleanupReport
        {
            public string scenePath;
            public bool saved;
            public int removedCount;
            public List<string> removedObjects = new List<string>();
        }

        [Serializable]
        private sealed class CleanupResult
        {
            public int totalRemovedCount;
            public SceneCleanupReport mainMenuScene = new SceneCleanupReport();
            public SceneCleanupReport caceresCampusIntegrated = new SceneCleanupReport();
        }

        /// <summary>
        /// Elimina quirúrgicamente las franjas decorativas solicitadas en MainMenuScene y CaceresCampusIntegrated.
        /// </summary>
        public static string RemoveRequestedDecorativeGreenStripes(string argsJson = null)
        {
            CleanupResult result = new CleanupResult
            {
                mainMenuScene = CleanupMainMenuScene(),
                caceresCampusIntegrated = CleanupCampusScene()
            };

            result.totalRemovedCount =
                result.mainMenuScene.removedCount +
                result.caceresCampusIntegrated.removedCount;

            return JsonUtility.ToJson(result, true);
        }

        private static SceneCleanupReport CleanupMainMenuScene()
        {
            SceneCleanupReport report = new SceneCleanupReport
            {
                scenePath = MainMenuScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

            // 1) Panel_ProfilesScreen -> Card_ProfileSlot_* -> Stripe_CardTop
            Transform profilesScreen = FindFirstInSceneByName(scene, "Panel_ProfilesScreen");
            if (profilesScreen != null)
            {
                List<Transform> profileCards = FindDescendantsByPrefix(profilesScreen, "Card_ProfileSlot_");
                foreach (Transform card in profileCards)
                {
                    RemoveDirectChildIfMatches(card, "Stripe_CardTop", report.removedObjects);
                }
            }

            // 2) Panel_AnnualCalendarModal/Panel_AnnualDetailStrip -> Stripe_AnnualDetail
            Transform annualModal = FindFirstInSceneByName(scene, "Panel_AnnualCalendarModal");
            if (annualModal != null)
            {
                Transform detailStrip = FindDescendantByPathOrName(annualModal, "Panel_AnnualDetailStrip");
                if (detailStrip != null)
                {
                    RemoveDirectChildIfMatches(detailStrip, "Stripe_AnnualDetail", report.removedObjects);
                }
            }

            // 3) Panel_StatsModal -> KPI_* -> AccentStripe (sin tocar barras ni marcadores protegidos)
            Transform statsModal = FindFirstInSceneByName(scene, "Panel_StatsModal");
            if (statsModal != null)
            {
                List<Transform> kpiCards = FindDescendantsByPrefix(statsModal, "KPI_");
                foreach (Transform kpiCard in kpiCards)
                {
                    RemoveDirectChildIfMatches(kpiCard, "AccentStripe", report.removedObjects, ProtectedStatsChildNames);
                }
            }

            report.removedCount = report.removedObjects.Count;
            if (report.removedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
            }

            return report;
        }

        private static SceneCleanupReport CleanupCampusScene()
        {
            SceneCleanupReport report = new SceneCleanupReport
            {
                scenePath = CampusScenePath
            };

            Scene scene = EditorSceneManager.OpenScene(CampusScenePath, OpenSceneMode.Single);

            // 1) Panel_PauseMenu/Card_PauseTicket -> TopStripe
            // 2) Panel_PauseMenu/Card_PauseSettings -> TopStripe
            Transform pauseMenu = FindFirstInSceneByName(scene, "Panel_PauseMenu");
            if (pauseMenu != null)
            {
                Transform pauseTicket = FindDescendantByPathOrName(pauseMenu, "Card_PauseTicket");
                if (pauseTicket != null)
                {
                    RemoveDirectChildIfMatches(pauseTicket, "TopStripe", report.removedObjects);
                }

                Transform pauseSettings = FindDescendantByPathOrName(pauseMenu, "Card_PauseSettings");
                if (pauseSettings != null)
                {
                    RemoveDirectChildIfMatches(pauseSettings, "TopStripe", report.removedObjects);
                }
            }

            // 3) Panel_ShiftSummary/Card_ShiftSummaryTicket -> TopStripe
            Transform shiftSummary = FindFirstInSceneByName(scene, "Panel_ShiftSummary");
            if (shiftSummary != null)
            {
                Transform summaryTicket = FindDescendantByPathOrName(shiftSummary, "Card_ShiftSummaryTicket");
                if (summaryTicket != null)
                {
                    RemoveDirectChildIfMatches(summaryTicket, "TopStripe", report.removedObjects);
                }
            }

            report.removedCount = report.removedObjects.Count;
            if (report.removedCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
            }

            return report;
        }

        private static void RemoveDirectChildIfMatches(
            Transform parent,
            string targetChildName,
            List<string> removedLog,
            HashSet<string> protectedNames = null)
        {
            if (parent == null || string.IsNullOrEmpty(targetChildName))
            {
                return;
            }

            if (protectedNames != null && protectedNames.Contains(targetChildName))
            {
                return;
            }

            // Iterar en inverso por si existieran múltiples hijos con el mismo nombre
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child == null) continue;

                if (protectedNames != null && protectedNames.Contains(child.name))
                {
                    continue;
                }

                if (string.Equals(child.name, targetChildName, StringComparison.Ordinal))
                {
                    string hierarchyPath = GetHierarchyPath(child);
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                    removedLog.Add(hierarchyPath);
                }
            }
        }

        private static Transform FindFirstInSceneByName(Scene scene, string targetName)
        {
            if (!scene.IsValid()) return null;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform match = FindInHierarchyByName(roots[i].transform, targetName);
                if (match != null) return match;
            }

            return null;
        }

        private static Transform FindInHierarchyByName(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.Ordinal))
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform match = FindInHierarchyByName(root.GetChild(i), targetName);
                if (match != null) return match;
            }

            return null;
        }

        private static Transform FindDescendantByPathOrName(Transform root, string relativePathOrName)
        {
            if (root == null) return null;

            Transform direct = root.Find(relativePathOrName);
            if (direct != null) return direct;

            return FindInHierarchyByName(root, relativePathOrName);
        }

        private static List<Transform> FindDescendantsByPrefix(Transform root, string prefix)
        {
            List<Transform> matches = new List<Transform>();
            if (root == null) return matches;

            CollectDescendantsByPrefix(root, prefix, matches);
            return matches;
        }

        private static void CollectDescendantsByPrefix(Transform current, string prefix, List<Transform> matches)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    matches.Add(child);
                }

                CollectDescendantsByPrefix(child, prefix, matches);
            }
        }

        private static string GetHierarchyPath(Transform target)
        {
            if (target == null) return string.Empty;

            Stack<string> segments = new Stack<string>();
            Transform current = target;
            while (current != null)
            {
                segments.Push(current.name);
                current = current.parent;
            }

            return string.Join("/", segments);
        }
    }
}
