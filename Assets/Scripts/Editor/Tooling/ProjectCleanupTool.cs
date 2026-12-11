using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Auditoría y limpieza segura de assets no referenciados en las escenas y recursos del proyecto.
    /// </summary>
    public static class ProjectCleanupTool
    {
        public static string CleanUnusedImportedAssets(string argsJson = null)
        {
            HashSet<string> usedPaths = CollectUsedDependencyPaths();

            string[] cleanableFolders =
            {
                "Assets/EmaceArt",
                "Assets/Imported/Environment/FastMesh",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess",
                "Assets/Imported/Environment/SimpleNaturePack",
                "Assets/Models"
            };

            int deletedFiles = 0;
            int deletedFolders = 0;
            long freedBytes = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string folder in cleanableFolders)
                {
                    if (!AssetDatabase.IsValidFolder(folder)) continue;

                    string[] guids = AssetDatabase.FindAssets("", new[] { folder });
                    List<string> toDelete = new List<string>();
                    foreach (string g in guids)
                    {
                        string p = AssetDatabase.GUIDToAssetPath(g);
                        if (AssetDatabase.IsValidFolder(p)) continue;
                        if (usedPaths.Contains(p)) continue;
                        toDelete.Add(p);
                    }

                    foreach (string p in toDelete)
                    {
                        if (File.Exists(p)) freedBytes += new FileInfo(p).Length;
                        if (AssetDatabase.DeleteAsset(p))
                        {
                            deletedFiles++;
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // Eliminar carpetas vacías de abajo hacia arriba dentro de las carpetas limpiadas
            foreach (string folder in cleanableFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                deletedFolders += DeleteEmptySubfolders(folder);
            }

            AssetDatabase.Refresh();

            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"success\",\"deletedFiles\":{0},\"deletedFolders\":{1},\"freedMB\":{2:F2}}}",
                deletedFiles, deletedFolders, freedBytes / (1024.0 * 1024.0));
        }

        private static HashSet<string> CollectUsedDependencyPaths()
        {
            List<string> roots = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                roots.Add(AssetDatabase.GUIDToAssetPath(guid));
            }
            foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets/Prefabs", "Assets/Settings" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!AssetDatabase.IsValidFolder(p)) roots.Add(p);
            }
            if (File.Exists("Assets/InputSystem_Actions.inputactions"))
            {
                roots.Add("Assets/InputSystem_Actions.inputactions");
            }

            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);
            return new HashSet<string>(deps, StringComparer.OrdinalIgnoreCase);
        }

        private static int DeleteEmptySubfolders(string folder)
        {
            int count = 0;
            string[] subs = AssetDatabase.GetSubFolders(folder);
            foreach (string sub in subs)
            {
                count += DeleteEmptySubfolders(sub);
            }

            if (AssetDatabase.GetSubFolders(folder).Length == 0 &&
                AssetDatabase.FindAssets("", new[] { folder }).Length == 0)
            {
                if (AssetDatabase.DeleteAsset(folder))
                {
                    count++;
                }
            }
            return count;
        }

        public static string AuditUnusedAssets(string argsJson = null)
        {
            // 1. Raíces de dependencias: todas las escenas + Assets/Prefabs + Assets/Settings + InputSystem
            List<string> roots = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                roots.Add(AssetDatabase.GUIDToAssetPath(guid));
            }
            foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets/Prefabs", "Assets/Settings" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!AssetDatabase.IsValidFolder(p)) roots.Add(p);
            }
            if (File.Exists("Assets/InputSystem_Actions.inputactions"))
            {
                roots.Add("Assets/InputSystem_Actions.inputactions");
            }

            // Dependencias recursivas reales en Unity
            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);
            HashSet<string> usedPaths = new HashSet<string>(deps, StringComparer.OrdinalIgnoreCase);

            // Carpetas de paquetes importados y tutoriales/modelos a auditar
            string[] candidateFolders =
            {
                "Assets/EmaceArt",
                "Assets/Imported/Environment/FastMesh",
                "Assets/Imported/Environment/Nature Low-Poly Pack By TexTheMess",
                "Assets/Imported/Environment/SimpleNaturePack",
                "Assets/TutorialInfo",
                "Assets/Models"
            };

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Dependency roots: {roots.Count}, total used dependencies: {usedPaths.Count}");

            foreach (string folder in candidateFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    sb.AppendLine($"Folder {folder}: not found");
                    continue;
                }

                string[] guids = AssetDatabase.FindAssets("", new[] { folder });
                int totalFiles = 0;
                int usedFiles = 0;
                int unusedFiles = 0;
                long unusedBytes = 0;

                foreach (string g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (AssetDatabase.IsValidFolder(p)) continue;
                    totalFiles++;
                    if (usedPaths.Contains(p))
                    {
                        usedFiles++;
                    }
                    else
                    {
                        unusedFiles++;
                        if (File.Exists(p)) unusedBytes += new FileInfo(p).Length;
                    }
                }

                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Folder {0}: total={1}, used={2}, unused={3}, unusedSize={4:F2} MB",
                    folder, totalFiles, usedFiles, unusedFiles, unusedBytes / (1024.0 * 1024.0)));
            }

            return sb.ToString();
        }
    }
}
