using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Tooling
{
    /// <summary>
    /// Herramienta de auditoría cuantitativa de rendimiento para CaceresCampusIntegrated.unity.
    /// Solo lectura: no modifica ni guarda la escena.
    /// </summary>
    public static class ScenePerformanceAuditTool
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string MinimapRtPath = "Assets/Settings/MinimapRT.renderTexture";
        private const string CampusStylizedLitPath = "Assets/Shaders/CampusStylizedLit.shader";

        [Serializable]
        private class ColliderBucket
        {
            public string name;
            public int total;
            public int activeEnabled;
            public int nonConvexMeshTotal;
            public int nonConvexMeshActive;
            public int convexMeshTotal;
            public int convexMeshActive;
            public int boxTotal;
            public int boxActive;
            public int capsuleTotal;
            public int capsuleActive;
            public int sphereTotal;
            public int sphereActive;
            public int otherTotal;
            public int otherActive;
        }

        [Serializable]
        private class RootBreakdown
        {
            public string name;
            public bool activeInHierarchy;
            public int totalGameObjects;
            public int activeGameObjects;
            public int activeMeshRenderers;
            public int shadowCasters;
            public long triangles;
            public int totalColliders;
            public int activeColliders;
        }

        [Serializable]
        private class ShaderUsageEntry
        {
            public string shaderName;
            public string assetPath;
            public int materialCount;
            public int rendererCount;
            public bool referencesCameraDepthTexture;
            public bool referencesCameraOpaqueTexture;
            public bool hasUnityPerMaterialCbuffer;
        }

        public static string AuditIntegratedScenePerformance(string argsJson = null)
        {
            Scene scene = SceneManager.GetSceneByPath(IntegratedScenePath);
            bool openedAdditively = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!File.Exists(IntegratedScenePath))
                {
                    return "{\"status\":\"error\",\"message\":\"No existe Assets/Scenes/CaceresCampusIntegrated.unity\"}";
                }

                scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Additive);
                openedAdditively = true;
            }

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();

                int totalGameObjects = 0;
                int activeGameObjects = 0;
                int activeMeshRenderers = 0;
                int shadowCastersCount = 0;
                long totalTriangles = 0;

                var globalColliders = new ColliderBucket { name = "SceneTotal" };
                var parkVegColliders = new ColliderBucket { name = "Park_Vegetation" };
                var parkGreenColliders = new ColliderBucket { name = "Park_CaceresGreenVegetation" };
                var stripeColliders = new ColliderBucket { name = "Stripe_*" };
                var waysHighwayColliders = new ColliderBucket { name = "Ways:highway*" };
                var baseColliders = new ColliderBucket { name = "Base-*" };

                var rootBreakdowns = new List<RootBreakdown>(roots.Length);
                var notableGroupNames = new[]
                {
                    "Caceres_Environment",
                    "Park_Vegetation",
                    "Park_CaceresGreenVegetation",
                    "Stops",
                    "TrafficManager",
                    "Crosswalks",
                    "PasosDeCebra"
                };
                var notableGroups = new Dictionary<string, RootBreakdown>(StringComparer.OrdinalIgnoreCase);

                var shaderMaterials = new Dictionary<Shader, HashSet<Material>>();
                var shaderRendererCount = new Dictionary<Shader, int>();

                Camera mainCamera = null;
                Camera minimapCamera = null;
                var volumes = new List<Volume>();

                for (int r = 0; r < roots.Length; r++)
                {
                    GameObject root = roots[r];
                    var rootSummary = new RootBreakdown
                    {
                        name = root.name,
                        activeInHierarchy = root.activeInHierarchy
                    };

                    TraverseHierarchy(
                        root.transform,
                        inParkVeg: false,
                        inParkGreen: false,
                        inWaysHighway: false,
                        inBase: false,
                        ref totalGameObjects,
                        ref activeGameObjects,
                        ref activeMeshRenderers,
                        ref shadowCastersCount,
                        ref totalTriangles,
                        rootSummary,
                        globalColliders,
                        parkVegColliders,
                        parkGreenColliders,
                        stripeColliders,
                        waysHighwayColliders,
                        baseColliders,
                        notableGroupNames,
                        notableGroups,
                        shaderMaterials,
                        shaderRendererCount,
                        ref mainCamera,
                        ref minimapCamera,
                        volumes);

                    rootBreakdowns.Add(rootSummary);
                }

                // Ordenar desglose de raíces por triángulos descendente
                rootBreakdowns.Sort((a, b) => b.triangles.CompareTo(a.triangles));

                // Shaders únicos
                var shaderEntries = new List<ShaderUsageEntry>(shaderMaterials.Count);
                var anyShaderUsesDepth = false;
                var anyShaderUsesOpaque = false;

                foreach (var kvp in shaderMaterials)
                {
                    Shader shader = kvp.Key;
                    string assetPath = AssetDatabase.GetAssetPath(shader);
                    bool usesDepth = false;
                    bool usesOpaque = false;
                    bool hasCbuffer = false;

                    if (!string.IsNullOrEmpty(assetPath) && File.Exists(assetPath))
                    {
                        string content = File.ReadAllText(assetPath);
                        usesDepth = content.Contains("_CameraDepthTexture");
                        usesOpaque = content.Contains("_CameraOpaqueTexture");
                        hasCbuffer = content.Contains("CBUFFER_START(UnityPerMaterial)");
                    }

                    if (usesDepth) anyShaderUsesDepth = true;
                    if (usesOpaque) anyShaderUsesOpaque = true;

                    shaderEntries.Add(new ShaderUsageEntry
                    {
                        shaderName = shader != null ? shader.name : "<null>",
                        assetPath = string.IsNullOrEmpty(assetPath) ? "<builtin>" : assetPath,
                        materialCount = kvp.Value.Count,
                        rendererCount = shaderRendererCount.TryGetValue(shader, out int rc) ? rc : 0,
                        referencesCameraDepthTexture = usesDepth,
                        referencesCameraOpaqueTexture = usesOpaque,
                        hasUnityPerMaterialCbuffer = hasCbuffer
                    });
                }

                shaderEntries.Sort((a, b) => b.rendererCount.CompareTo(a.rendererCount));

                // Verificación específica de Assets/Shaders/CampusStylizedLit.shader
                bool campusShaderExists = File.Exists(CampusStylizedLitPath);
                bool campusShaderHasCbuffer = false;
                bool campusShaderUsesDepth = false;
                bool campusShaderUsesOpaque = false;
                if (campusShaderExists)
                {
                    string campusContent = File.ReadAllText(CampusStylizedLitPath);
                    campusShaderHasCbuffer = campusContent.Contains("CBUFFER_START(UnityPerMaterial)");
                    campusShaderUsesDepth = campusContent.Contains("_CameraDepthTexture");
                    campusShaderUsesOpaque = campusContent.Contains("_CameraOpaqueTexture");
                }

                // URP Asset
                var pcRpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
                var currentRpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var activeRpAsset = pcRpAsset != null ? pcRpAsset : currentRpAsset;

                // Construir JSON estructurado manualmente para máxima claridad y sin pérdida de tipos
                var sb = new StringBuilder(8192);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append($"\"scenePath\":\"{EscapeJson(IntegratedScenePath)}\",");

                // 1. Totales de escena
                sb.Append("\"sceneTotals\":{");
                sb.Append($"\"totalGameObjects\":{totalGameObjects},");
                sb.Append($"\"activeGameObjects\":{activeGameObjects},");
                sb.Append($"\"activeMeshRenderers\":{activeMeshRenderers},");
                sb.Append($"\"shadowCastersCount\":{shadowCastersCount},");
                sb.Append($"\"estimatedTotalTriangles\":{totalTriangles},");
                sb.Append("\"rootBreakdowns\":[");
                for (int i = 0; i < rootBreakdowns.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    AppendRootBreakdown(sb, rootBreakdowns[i]);
                }
                sb.Append("],");
                sb.Append("\"notableSubtreeBreakdowns\":[");
                int notableIdx = 0;
                foreach (var kvp in notableGroups)
                {
                    if (notableIdx++ > 0) sb.Append(",");
                    AppendRootBreakdown(sb, kvp.Value);
                }
                sb.Append("]");
                sb.Append("},");

                // 2. Inventario de Collider
                sb.Append("\"colliders\":{");
                sb.Append("\"sceneTotal\":");
                AppendColliderBucket(sb, globalColliders);
                sb.Append(",\"byTargetGroup\":{");
                sb.Append("\"Park_Vegetation\":");
                AppendColliderBucket(sb, parkVegColliders);
                sb.Append(",\"Park_CaceresGreenVegetation\":");
                AppendColliderBucket(sb, parkGreenColliders);
                sb.Append(",\"Stripe_*\":");
                AppendColliderBucket(sb, stripeColliders);
                sb.Append(",\"Ways:highway*\":");
                AppendColliderBucket(sb, waysHighwayColliders);
                sb.Append(",\"Base-*\":");
                AppendColliderBucket(sb, baseColliders);
                sb.Append("}},");

                // 3. Cámaras y URP
                sb.Append("\"camerasAndUrp\":{");
                sb.Append("\"mainCamera\":");
                AppendCameraInfo(sb, mainCamera, includeTargetTexture: false);
                sb.Append(",\"minimapCamera\":");
                AppendCameraInfo(sb, minimapCamera, includeTargetTexture: true);
                sb.Append(",\"pcRpAsset\":");
                AppendUrpAssetInfo(sb, activeRpAsset, pcRpAsset != null ? PcRpAssetPath : "<GraphicsSettings.currentRenderPipeline>", currentRpAsset == pcRpAsset);
                sb.Append(",\"volumes\":[");
                for (int i = 0; i < volumes.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    AppendVolumeInfo(sb, volumes[i]);
                }
                sb.Append("]},");

                // 4. Shaders únicos
                sb.Append("\"shaders\":{");
                sb.Append($"\"uniqueShaderCount\":{shaderEntries.Count},");
                sb.Append($"\"anySceneShaderRequiresCameraDepthTexture\":{BoolStr(anyShaderUsesDepth)},");
                sb.Append($"\"anySceneShaderRequiresCameraOpaqueTexture\":{BoolStr(anyShaderUsesOpaque)},");
                sb.Append("\"campusStylizedLitCheck\":{");
                sb.Append($"\"path\":\"{EscapeJson(CampusStylizedLitPath)}\",");
                sb.Append($"\"exists\":{BoolStr(campusShaderExists)},");
                sb.Append($"\"declaresUnityPerMaterialCbuffer\":{BoolStr(campusShaderHasCbuffer)},");
                sb.Append($"\"referencesCameraDepthTexture\":{BoolStr(campusShaderUsesDepth)},");
                sb.Append($"\"referencesCameraOpaqueTexture\":{BoolStr(campusShaderUsesOpaque)}");
                sb.Append("},\"uniqueShaders\":[");
                for (int i = 0; i < shaderEntries.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    var se = shaderEntries[i];
                    sb.Append("{");
                    sb.Append($"\"shaderName\":\"{EscapeJson(se.shaderName)}\",");
                    sb.Append($"\"assetPath\":\"{EscapeJson(se.assetPath)}\",");
                    sb.Append($"\"materialCount\":{se.materialCount},");
                    sb.Append($"\"rendererCount\":{se.rendererCount},");
                    sb.Append($"\"referencesCameraDepthTexture\":{BoolStr(se.referencesCameraDepthTexture)},");
                    sb.Append($"\"referencesCameraOpaqueTexture\":{BoolStr(se.referencesCameraOpaqueTexture)},");
                    sb.Append($"\"hasUnityPerMaterialCbuffer\":{BoolStr(se.hasUnityPerMaterialCbuffer)}");
                    sb.Append("}");
                }
                sb.Append("]}");

                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        public static string ApplyPhase1SceneOptimizations(string argsJson = null)
        {
            Scene scene = SceneManager.GetSceneByPath(IntegratedScenePath);
            bool openedAdditively = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!File.Exists(IntegratedScenePath))
                {
                    return "{\"status\":\"error\",\"message\":\"No existe Assets/Scenes/CaceresCampusIntegrated.unity\"}";
                }

                scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Additive);
                openedAdditively = true;
            }

            try
            {
                int collidersRemoved = 0;
                int prefabsUnpacked = 0;
                int shadowCastersDisabled = 0;
                var instancingMaterials = new HashSet<Material>();
                Camera mainCamera = null;
                Camera minimapCamera = null;
                var volumes = new List<Volume>();
                bool refTraficoDeactivated = false;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    OptimizeHierarchy(
                        roots[r].transform,
                        inParkVeg: false,
                        inParkGreen: false,
                        inCrosswalkGroup: false,
                        inWaysHighway: false,
                        inBase: false,
                        inGoogleSat: false,
                        inProtected: false,
                        ref collidersRemoved,
                        ref prefabsUnpacked,
                        ref shadowCastersDisabled,
                        instancingMaterials,
                        ref mainCamera,
                        ref minimapCamera,
                        volumes,
                        ref refTraficoDeactivated);
                }

                // 3. Main Camera y MinimapCamera / MinimapRT
                bool mainCameraUpdated = false;
                if (mainCamera != null)
                {
                    mainCamera.farClipPlane = 1000f;
                    EditorUtility.SetDirty(mainCamera);
                    mainCameraUpdated = true;
                }

                bool minimapRtUpdated = false;
                RenderTexture minimapRt = AssetDatabase.LoadAssetAtPath<RenderTexture>(MinimapRtPath);
                if (minimapRt != null)
                {
                    minimapRt.Release();
                    minimapRt.width = 256;
                    minimapRt.height = 256;
                    minimapRt.useMipMap = false;
                    minimapRt.autoGenerateMips = false;
                    minimapRt.Create();
                    EditorUtility.SetDirty(minimapRt);
                    minimapRtUpdated = true;
                }

                bool minimapCameraUpdated = false;
                if (minimapCamera != null)
                {
                    minimapCamera.farClipPlane = 260f;
                    minimapCamera.enabled = false;
                    if (minimapRt != null)
                    {
                        minimapCamera.targetTexture = minimapRt;
                    }
                    EditorUtility.SetDirty(minimapCamera);

                    var uacd = minimapCamera.GetComponent<UniversalAdditionalCameraData>();
                    if (uacd == null)
                    {
                        uacd = minimapCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                    }
                    uacd.renderShadows = false;
                    uacd.renderPostProcessing = false;
                    uacd.requiresDepthOption = CameraOverrideOption.Off;
                    uacd.requiresColorOption = CameraOverrideOption.Off;
                    EditorUtility.SetDirty(uacd);
                    minimapCameraUpdated = true;
                }

                // 4. Ajustes URP (PC_RPAsset.asset y CaceresVolumeProfile)
                bool pcRpUpdated = false;
                var pcRpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
                if (pcRpAsset != null)
                {
                    pcRpAsset.useSRPBatcher = true;
                    pcRpAsset.shadowDistance = Mathf.Min(pcRpAsset.shadowDistance, 100f);
                    pcRpAsset.msaaSampleCount = Mathf.Min(pcRpAsset.msaaSampleCount, 2);
                    pcRpAsset.supportsCameraDepthTexture = false;
                    pcRpAsset.supportsCameraOpaqueTexture = false;
                    EditorUtility.SetDirty(pcRpAsset);
                    pcRpUpdated = true;
                }

                int volumeProfilesUpdated = 0;
                for (int i = 0; i < volumes.Count; i++)
                {
                    Volume vol = volumes[i];
                    if (vol == null || vol.sharedProfile == null) continue;
                    if (string.Equals(vol.gameObject.name, "Caceres_PostProcessVolume", StringComparison.Ordinal) ||
                        vol.sharedProfile.name.IndexOf("Caceres", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (vol.sharedProfile.TryGet<Bloom>(out var bloom))
                        {
                            bloom.highQualityFiltering.value = false;
                            EditorUtility.SetDirty(bloom);
                            EditorUtility.SetDirty(vol.sharedProfile);
                            volumeProfilesUpdated++;
                        }
                    }
                }

                // 6. Guardar escena y assets
                EditorSceneManager.MarkSceneDirty(scene);
                bool sceneSaved = EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                var sb = new StringBuilder(512);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append($"\"sceneSaved\":{BoolStr(sceneSaved)},");
                sb.Append($"\"collidersRemoved\":{collidersRemoved},");
                sb.Append($"\"prefabsUnpacked\":{prefabsUnpacked},");
                sb.Append($"\"shadowCastersDisabled\":{shadowCastersDisabled},");
                sb.Append($"\"instancingEnabledMaterials\":{instancingMaterials.Count},");
                sb.Append($"\"mainCameraUpdated\":{BoolStr(mainCameraUpdated)},");
                sb.Append($"\"minimapRtUpdated\":{BoolStr(minimapRtUpdated)},");
                sb.Append($"\"minimapCameraUpdated\":{BoolStr(minimapCameraUpdated)},");
                sb.Append($"\"pcRpAssetUpdated\":{BoolStr(pcRpUpdated)},");
                sb.Append($"\"volumeProfilesUpdated\":{volumeProfilesUpdated},");
                sb.Append($"\"refTraficoDeactivated\":{BoolStr(refTraficoDeactivated)}");
                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void OptimizeHierarchy(
            Transform tr,
            bool inParkVeg,
            bool inParkGreen,
            bool inCrosswalkGroup,
            bool inWaysHighway,
            bool inBase,
            bool inGoogleSat,
            bool inProtected,
            ref int collidersRemoved,
            ref int prefabsUnpacked,
            ref int shadowCastersDisabled,
            HashSet<Material> instancingMaterials,
            ref Camera mainCamera,
            ref Camera minimapCamera,
            List<Volume> volumes,
            ref bool refTraficoDeactivated)
        {
            GameObject go = tr.gameObject;
            string goName = go.name;

            if (string.Equals(goName, "Ref_Trafico", StringComparison.Ordinal) && go.activeSelf)
            {
                go.SetActive(false);
                refTraficoDeactivated = true;
            }

            bool nowInParkVeg = inParkVeg || string.Equals(goName, "Park_Vegetation", StringComparison.Ordinal);
            bool nowInParkGreen = inParkGreen || string.Equals(goName, "Park_CaceresGreenVegetation", StringComparison.Ordinal);
            bool nowInCrosswalkGroup = inCrosswalkGroup ||
                string.Equals(goName, "Crosswalks", StringComparison.OrdinalIgnoreCase) ||
                goName.StartsWith("PasoPeatones_", StringComparison.OrdinalIgnoreCase) ||
                goName.StartsWith("Crosswalk", StringComparison.OrdinalIgnoreCase);
            bool nowInWaysHighway = inWaysHighway || goName.StartsWith("Ways:highway", StringComparison.Ordinal);
            bool nowInBase = inBase || goName.StartsWith("Base-", StringComparison.Ordinal);
            bool nowInGoogleSat = inGoogleSat || string.Equals(goName, "EXPORT_GOOGLE_SAT_WM", StringComparison.Ordinal);
            bool isStripeUnderCrosswalk = nowInCrosswalkGroup && goName.StartsWith("Stripe_", StringComparison.Ordinal);

            bool nowInProtected = inProtected ||
                nowInWaysHighway ||
                nowInBase ||
                goName.StartsWith("Areas:highway", StringComparison.Ordinal) ||
                goName.IndexOf("CampusBus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.IndexOf("StopZoneTrigger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.IndexOf("CrossingPedestrianController", StringComparison.OrdinalIgnoreCase) >= 0 ||
                go.GetComponent("CrossingPedestrianController") != null ||
                go.GetComponent("StopZoneTrigger") != null ||
                go.GetComponent("BusController") != null;

            // 1. Poda segura de colliders en vegetación y rayas decorativas
            if ((nowInParkVeg || nowInParkGreen || isStripeUnderCrosswalk) && !nowInProtected)
            {
                Collider[] colliders = go.GetComponents<Collider>();
                for (int c = 0; c < colliders.Length; c++)
                {
                    Collider col = colliders[c];
                    if (col == null || col.isTrigger) continue;

                    int guard = 0;
                    while (PrefabUtility.IsPartOfPrefabInstance(go) && guard++ < 8)
                    {
                        GameObject prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                        if (prefabRoot == null) break;
                        PrefabUtility.UnpackPrefabInstance(prefabRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                        prefabsUnpacked++;
                    }

                    UnityEngine.Object.DestroyImmediate(col);
                    collidersRemoved++;
                }
            }

            // 2. Sombras desactivadas en suelo y rayas + 5. GPU Instancing en materiales de vegetación/parque
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (nowInWaysHighway || nowInBase || nowInGoogleSat || isStripeUnderCrosswalk)
                {
                    if (mr.shadowCastingMode != ShadowCastingMode.Off || !mr.receiveShadows)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        EditorUtility.SetDirty(mr);
                        shadowCastersDisabled++;
                    }
                }

                Material[] mats = mr.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;

                    bool isVegMaterial = nowInParkVeg || nowInParkGreen;
                    if (!isVegMaterial)
                    {
                        string matPath = AssetDatabase.GetAssetPath(mat);
                        if (!string.IsNullOrEmpty(matPath) &&
                            (matPath.IndexOf("FastMesh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             matPath.IndexOf("Nature Low-Poly Pack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             matPath.IndexOf("SimpleNaturePack", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            isVegMaterial = true;
                        }
                    }

                    if (isVegMaterial && !mat.enableInstancing)
                    {
                        mat.enableInstancing = true;
                        EditorUtility.SetDirty(mat);
                        instancingMaterials.Add(mat);
                    }
                }
            }

            // Cámaras y Volumes
            var cam = go.GetComponent<Camera>();
            if (cam != null)
            {
                if (go.CompareTag("MainCamera") || string.Equals(goName, "Main Camera", StringComparison.OrdinalIgnoreCase))
                {
                    if (mainCamera == null) mainCamera = cam;
                }
                else if (goName.IndexOf("Minimap", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (minimapCamera == null) minimapCamera = cam;
                }
            }

            var vol = go.GetComponent<Volume>();
            if (vol != null)
            {
                volumes.Add(vol);
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                OptimizeHierarchy(
                    tr.GetChild(i),
                    nowInParkVeg,
                    nowInParkGreen,
                    nowInCrosswalkGroup,
                    nowInWaysHighway,
                    nowInBase,
                    nowInGoogleSat,
                    nowInProtected,
                    ref collidersRemoved,
                    ref prefabsUnpacked,
                    ref shadowCastersDisabled,
                    instancingMaterials,
                    ref mainCamera,
                    ref minimapCamera,
                    volumes,
                    ref refTraficoDeactivated);
            }
        }

        private static void TraverseHierarchy(
            Transform tr,
            bool inParkVeg,
            bool inParkGreen,
            bool inWaysHighway,
            bool inBase,
            ref int totalGameObjects,
            ref int activeGameObjects,
            ref int activeMeshRenderers,
            ref int shadowCastersCount,
            ref long totalTriangles,
            RootBreakdown rootSummary,
            ColliderBucket globalColliders,
            ColliderBucket parkVegColliders,
            ColliderBucket parkGreenColliders,
            ColliderBucket stripeColliders,
            ColliderBucket waysHighwayColliders,
            ColliderBucket baseColliders,
            string[] notableGroupNames,
            Dictionary<string, RootBreakdown> notableGroups,
            Dictionary<Shader, HashSet<Material>> shaderMaterials,
            Dictionary<Shader, int> shaderRendererCount,
            ref Camera mainCamera,
            ref Camera minimapCamera,
            List<Volume> volumes)
        {
            GameObject go = tr.gameObject;
            string goName = go.name;
            bool isActive = go.activeInHierarchy;

            totalGameObjects++;
            rootSummary.totalGameObjects++;
            if (isActive)
            {
                activeGameObjects++;
                rootSummary.activeGameObjects++;
            }

            bool nowInParkVeg = inParkVeg || string.Equals(goName, "Park_Vegetation", StringComparison.Ordinal);
            bool nowInParkGreen = inParkGreen || string.Equals(goName, "Park_CaceresGreenVegetation", StringComparison.Ordinal);
            bool nowInWaysHighway = inWaysHighway || goName.StartsWith("Ways:highway", StringComparison.Ordinal);
            bool nowInBase = inBase || goName.StartsWith("Base-", StringComparison.Ordinal);
            bool isStripe = goName.StartsWith("Stripe_", StringComparison.Ordinal);

            // Detectar si este nodo es un subárbol notable (e.g., Park_Vegetation bajo Caceres_Environment)
            RootBreakdown notableGroup = null;
            for (int i = 0; i < notableGroupNames.Length; i++)
            {
                if (string.Equals(goName, notableGroupNames[i], StringComparison.OrdinalIgnoreCase) ||
                    (goName.IndexOf("Crosswalk", StringComparison.OrdinalIgnoreCase) >= 0 && tr.parent == null))
                {
                    if (!notableGroups.TryGetValue(goName, out notableGroup))
                    {
                        notableGroup = new RootBreakdown
                        {
                            name = goName,
                            activeInHierarchy = isActive
                        };
                        notableGroups[goName] = notableGroup;
                    }
                    break;
                }
            }

            // MeshRenderer + MeshFilter
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                bool mrActive = mr.enabled && isActive;
                if (mrActive)
                {
                    activeMeshRenderers++;
                    rootSummary.activeMeshRenderers++;

                    if (mr.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        shadowCastersCount++;
                        rootSummary.shadowCasters++;
                    }

                    var mf = go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        long tris = CountMeshTriangles(mf.sharedMesh);
                        totalTriangles += tris;
                        rootSummary.triangles += tris;
                    }
                }

                // Shaders usados (en renderers activos)
                if (mrActive)
                {
                    Material[] mats = mr.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null || mat.shader == null) continue;
                        if (!shaderMaterials.TryGetValue(mat.shader, out var matSet))
                        {
                            matSet = new HashSet<Material>();
                            shaderMaterials[mat.shader] = matSet;
                            shaderRendererCount[mat.shader] = 0;
                        }
                        matSet.Add(mat);
                        shaderRendererCount[mat.shader]++;
                    }
                }
            }

            // Colliders
            var colliders = go.GetComponents<Collider>();
            for (int c = 0; c < colliders.Length; c++)
            {
                Collider col = colliders[c];
                if (col == null) continue;

                bool colActive = col.enabled && isActive;
                rootSummary.totalColliders++;
                if (colActive) rootSummary.activeColliders++;

                RecordCollider(globalColliders, col, colActive);
                if (nowInParkVeg) RecordCollider(parkVegColliders, col, colActive);
                if (nowInParkGreen) RecordCollider(parkGreenColliders, col, colActive);
                if (isStripe) RecordCollider(stripeColliders, col, colActive);
                if (nowInWaysHighway) RecordCollider(waysHighwayColliders, col, colActive);
                if (nowInBase) RecordCollider(baseColliders, col, colActive);
            }

            // Cámaras
            var cam = go.GetComponent<Camera>();
            if (cam != null)
            {
                if (go.CompareTag("MainCamera") || string.Equals(goName, "Main Camera", StringComparison.OrdinalIgnoreCase))
                {
                    if (mainCamera == null) mainCamera = cam;
                }
                else if (goName.IndexOf("Minimap", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (minimapCamera == null) minimapCamera = cam;
                }
            }

            // Volumes
            var vol = go.GetComponent<Volume>();
            if (vol != null)
            {
                volumes.Add(vol);
            }

            // Capturar métricas antes/después para subárbol notable si es un nodo hijo
            int goBefore = totalGameObjects - 1;
            int activeGoBefore = activeGameObjects - (isActive ? 1 : 0);
            int mrBefore = activeMeshRenderers - (mr != null && mr.enabled && isActive ? 1 : 0);
            int scBefore = shadowCastersCount - (mr != null && mr.enabled && isActive && mr.shadowCastingMode != ShadowCastingMode.Off ? 1 : 0);
            long triBefore = totalTriangles;
            int colTotalBefore = globalColliders.total - colliders.Length;
            int colActiveBefore = globalColliders.activeEnabled;

            for (int i = 0; i < tr.childCount; i++)
            {
                TraverseHierarchy(
                    tr.GetChild(i),
                    nowInParkVeg,
                    nowInParkGreen,
                    nowInWaysHighway,
                    nowInBase,
                    ref totalGameObjects,
                    ref activeGameObjects,
                    ref activeMeshRenderers,
                    ref shadowCastersCount,
                    ref totalTriangles,
                    rootSummary,
                    globalColliders,
                    parkVegColliders,
                    parkGreenColliders,
                    stripeColliders,
                    waysHighwayColliders,
                    baseColliders,
                    notableGroupNames,
                    notableGroups,
                    shaderMaterials,
                    shaderRendererCount,
                    ref mainCamera,
                    ref minimapCamera,
                    volumes);
            }

            if (notableGroup != null)
            {
                notableGroup.totalGameObjects += totalGameObjects - goBefore;
                notableGroup.activeGameObjects += activeGameObjects - activeGoBefore;
                notableGroup.activeMeshRenderers += activeMeshRenderers - mrBefore;
                notableGroup.shadowCasters += shadowCastersCount - scBefore;
                notableGroup.triangles += totalTriangles - triBefore;
                notableGroup.totalColliders += globalColliders.total - colTotalBefore;
                notableGroup.activeColliders += globalColliders.activeEnabled - colActiveBefore;
            }
        }

        private static long CountMeshTriangles(Mesh mesh)
        {
            long tris = 0;
            int subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < subMeshCount; i++)
            {
                if (mesh.GetTopology(i) == MeshTopology.Triangles)
                {
                    tris += mesh.GetIndexCount(i) / 3;
                }
            }
            return tris;
        }

        private static void RecordCollider(ColliderBucket bucket, Collider col, bool isActive)
        {
            bucket.total++;
            if (isActive) bucket.activeEnabled++;

            if (col is MeshCollider mc)
            {
                if (mc.convex)
                {
                    bucket.convexMeshTotal++;
                    if (isActive) bucket.convexMeshActive++;
                }
                else
                {
                    bucket.nonConvexMeshTotal++;
                    if (isActive) bucket.nonConvexMeshActive++;
                }
            }
            else if (col is BoxCollider)
            {
                bucket.boxTotal++;
                if (isActive) bucket.boxActive++;
            }
            else if (col is CapsuleCollider)
            {
                bucket.capsuleTotal++;
                if (isActive) bucket.capsuleActive++;
            }
            else if (col is SphereCollider)
            {
                bucket.sphereTotal++;
                if (isActive) bucket.sphereActive++;
            }
            else
            {
                bucket.otherTotal++;
                if (isActive) bucket.otherActive++;
            }
        }

        private static void AppendRootBreakdown(StringBuilder sb, RootBreakdown rb)
        {
            sb.Append("{");
            sb.Append($"\"name\":\"{EscapeJson(rb.name)}\",");
            sb.Append($"\"activeInHierarchy\":{BoolStr(rb.activeInHierarchy)},");
            sb.Append($"\"totalGameObjects\":{rb.totalGameObjects},");
            sb.Append($"\"activeGameObjects\":{rb.activeGameObjects},");
            sb.Append($"\"activeMeshRenderers\":{rb.activeMeshRenderers},");
            sb.Append($"\"shadowCasters\":{rb.shadowCasters},");
            sb.Append($"\"triangles\":{rb.triangles},");
            sb.Append($"\"totalColliders\":{rb.totalColliders},");
            sb.Append($"\"activeColliders\":{rb.activeColliders}");
            sb.Append("}");
        }

        private static void AppendColliderBucket(StringBuilder sb, ColliderBucket b)
        {
            sb.Append("{");
            sb.Append($"\"total\":{b.total},");
            sb.Append($"\"activeEnabled\":{b.activeEnabled},");
            sb.Append($"\"nonConvexMeshColliders\":{{\"total\":{b.nonConvexMeshTotal},\"active\":{b.nonConvexMeshActive}}},");
            sb.Append($"\"convexMeshColliders\":{{\"total\":{b.convexMeshTotal},\"active\":{b.convexMeshActive}}},");
            sb.Append($"\"boxColliders\":{{\"total\":{b.boxTotal},\"active\":{b.boxActive}}},");
            sb.Append($"\"capsuleColliders\":{{\"total\":{b.capsuleTotal},\"active\":{b.capsuleActive}}},");
            sb.Append($"\"sphereColliders\":{{\"total\":{b.sphereTotal},\"active\":{b.sphereActive}}},");
            sb.Append($"\"otherColliders\":{{\"total\":{b.otherTotal},\"active\":{b.otherActive}}}");
            sb.Append("}");
        }

        private static void AppendCameraInfo(StringBuilder sb, Camera cam, bool includeTargetTexture)
        {
            if (cam == null)
            {
                sb.Append("{\"found\":false}");
                return;
            }

            float[] cullDistances = cam.layerCullDistances;
            int nonZeroCullCount = 0;
            if (cullDistances != null)
            {
                for (int i = 0; i < cullDistances.Length; i++)
                {
                    if (cullDistances[i] > 0f) nonZeroCullCount++;
                }
            }

            var uacd = cam.GetComponent<UniversalAdditionalCameraData>();

            sb.Append("{");
            sb.Append("\"found\":true,");
            sb.Append($"\"name\":\"{EscapeJson(cam.name)}\",");
            sb.Append($"\"enabled\":{BoolStr(cam.enabled)},");
            sb.Append($"\"activeInHierarchy\":{BoolStr(cam.gameObject.activeInHierarchy)},");
            sb.Append($"\"farClipPlane\":{cam.farClipPlane.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
            sb.Append($"\"useOcclusionCulling\":{BoolStr(cam.useOcclusionCulling)},");
            sb.Append($"\"allowMSAA\":{BoolStr(cam.allowMSAA)},");
            sb.Append($"\"layerCullDistancesNonZeroCount\":{nonZeroCullCount}");

            if (includeTargetTexture)
            {
                RenderTexture rt = cam.targetTexture;
                if (rt != null)
                {
                    sb.Append(",\"targetTexture\":{");
                    sb.Append($"\"name\":\"{EscapeJson(rt.name)}\",");
                    sb.Append($"\"width\":{rt.width},");
                    sb.Append($"\"height\":{rt.height},");
                    sb.Append($"\"useMipMap\":{BoolStr(rt.useMipMap)},");
                    sb.Append($"\"antiAliasing\":{rt.antiAliasing}");
                    sb.Append("}");
                }
                else
                {
                    sb.Append(",\"targetTexture\":null");
                }
            }

            if (uacd != null)
            {
                sb.Append(",\"urpAdditionalCameraData\":{");
                sb.Append($"\"renderShadows\":{BoolStr(uacd.renderShadows)},");
                sb.Append($"\"renderPostProcessing\":{BoolStr(uacd.renderPostProcessing)},");
                sb.Append($"\"requiresDepthOption\":\"{uacd.requiresDepthOption}\",");
                sb.Append($"\"requiresColorOption\":\"{uacd.requiresColorOption}\"");
                sb.Append("}");
            }
            else
            {
                sb.Append(",\"urpAdditionalCameraData\":null");
            }

            sb.Append("}");
        }

        private static void AppendUrpAssetInfo(StringBuilder sb, UniversalRenderPipelineAsset asset, string assetPath, bool isActivePipeline)
        {
            if (asset == null)
            {
                sb.Append("{\"found\":false}");
                return;
            }

            sb.Append("{");
            sb.Append("\"found\":true,");
            sb.Append($"\"name\":\"{EscapeJson(asset.name)}\",");
            sb.Append($"\"assetPath\":\"{EscapeJson(assetPath)}\",");
            sb.Append($"\"isActiveRenderPipeline\":{BoolStr(isActivePipeline)},");
            sb.Append($"\"useSRPBatcher\":{BoolStr(asset.useSRPBatcher)},");
            sb.Append($"\"supportsCameraDepthTexture\":{BoolStr(asset.supportsCameraDepthTexture)},");
            sb.Append($"\"supportsCameraOpaqueTexture\":{BoolStr(asset.supportsCameraOpaqueTexture)},");
            sb.Append($"\"shadowDistance\":{asset.shadowDistance.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
            sb.Append($"\"shadowCascadeCount\":{asset.shadowCascadeCount},");
            sb.Append($"\"msaaSampleCount\":{asset.msaaSampleCount}");
            sb.Append("}");
        }

        private static void AppendVolumeInfo(StringBuilder sb, Volume vol)
        {
            VolumeProfile profile = vol.sharedProfile;
            bool hasBloom = false;
            bool bloomActive = false;
            bool highQualityFiltering = false;
            bool hqfOverride = false;

            if (profile != null && profile.TryGet<Bloom>(out var bloom))
            {
                hasBloom = true;
                bloomActive = bloom.active;
                highQualityFiltering = bloom.highQualityFiltering.value;
                hqfOverride = bloom.highQualityFiltering.overrideState;
            }

            sb.Append("{");
            sb.Append($"\"gameObject\":\"{EscapeJson(vol.gameObject.name)}\",");
            sb.Append($"\"enabled\":{BoolStr(vol.enabled)},");
            sb.Append($"\"activeInHierarchy\":{BoolStr(vol.gameObject.activeInHierarchy)},");
            sb.Append($"\"isGlobal\":{BoolStr(vol.isGlobal)},");
            sb.Append($"\"profileName\":\"{(profile != null ? EscapeJson(profile.name) : "<null>")}\",");
            sb.Append($"\"hasBloom\":{BoolStr(hasBloom)},");
            sb.Append($"\"bloomActive\":{BoolStr(bloomActive)},");
            sb.Append($"\"bloomHighQualityFiltering\":{BoolStr(highQualityFiltering)},");
            sb.Append($"\"bloomHighQualityFilteringOverride\":{BoolStr(hqfOverride)}");
            sb.Append("}");
        }

        private static string BoolStr(bool value) => value ? "true" : "false";

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }
    }
}
