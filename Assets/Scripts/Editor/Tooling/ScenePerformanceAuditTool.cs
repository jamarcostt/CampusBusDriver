using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CampusBusDriver.Editor.Scaffolding;
using CampusBusDriver.Editor.Traffic;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Environment;
using CampusBusDriver.Runtime.Traffic;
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
        private const string CampusStylizedLitPath = "Assets/Materials/Shaders/CampusStylizedLit.shader";
        private const string TrafficNetworkAssetPath = "Assets/Data/Traffic/CaceresTrafficNetwork.asset";
        private const string OptimizedModelsDir = "Assets/Models/Optimized/CaceresIntegrated";
        private const float PlayableCorridorRadiusMeters = 40f;
        private const float SpatialCombineCellSizeMeters = 150f;
        private const int MaxCombinedChunkVertices = 60000;

        private static readonly string[] RequiredTrafficLayers =
        {
            TrafficLayerNames.RoadSurface,
            TrafficLayerNames.TrafficDriving,
            TrafficLayerNames.TrafficDisabled,
            TrafficLayerNames.Bus,
            TrafficLayerNames.Pedestrian,
            TrafficLayerNames.DecorSmall
        };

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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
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
                int stripeCombinedCount = 0;
                int staticCombinedCount = 0;
                var collidersByLayer = new Dictionary<int, ColliderBucket>();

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
                        collidersByLayer,
                        ref stripeCombinedCount,
                        ref staticCombinedCount,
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
                sb.Append("},\"byLayer\":{");
                int layerIdx = 0;
                foreach (var kvp in collidersByLayer)
                {
                    if (layerIdx++ > 0) sb.Append(",");
                    string layerName = LayerMask.LayerToName(kvp.Key);
                    if (string.IsNullOrEmpty(layerName)) layerName = $"Layer_{kvp.Key}";
                    sb.Append($"\"{EscapeJson(layerName)}\":");
                    AppendColliderBucket(sb, kvp.Value);
                }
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
                sb.Append("]},");

                // 5. Fase 2: Capas, TrafficSedan LODGroup, Occlusion Culling y mallas combinadas
                int registeredRequiredLayers = 0;
                sb.Append("\"phase2Metrics\":{");
                sb.Append("\"requiredLayers\":{");
                for (int i = 0; i < RequiredTrafficLayers.Length; i++)
                {
                    if (i > 0) sb.Append(",");
                    string lName = RequiredTrafficLayers[i];
                    int lIndex = LayerMask.NameToLayer(lName);
                    if (lIndex >= 0) registeredRequiredLayers++;
                    sb.Append($"\"{EscapeJson(lName)}\":{lIndex}");
                }
                sb.Append("},");
                sb.Append($"\"registeredRequiredLayersCount\":{registeredRequiredLayers},");
                sb.Append($"\"totalNamedLayersCount\":{CountNamedLayers()},");

                GameObject sedanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrafficSedanPrefabBuilder.SedanPrefabPath);
                LODGroup sedanLod = sedanPrefab != null ? sedanPrefab.GetComponent<LODGroup>() : null;
                sb.Append("\"trafficSedanPrefab\":{");
                sb.Append($"\"exists\":{BoolStr(sedanPrefab != null)},");
                sb.Append($"\"hasLodGroup\":{BoolStr(sedanLod != null)},");
                if (sedanLod != null)
                {
                    LOD[] lods = sedanLod.GetLODs();
                    sb.Append($"\"lodCount\":{lods.Length},");
                    sb.Append("\"lods\":[");
                    for (int i = 0; i < lods.Length; i++)
                    {
                        if (i > 0) sb.Append(",");
                        int rCount = lods[i].renderers != null ? lods[i].renderers.Length : 0;
                        sb.Append($"{{\"level\":{i},\"screenRelativeTransitionHeight\":{lods[i].screenRelativeTransitionHeight.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"rendererCount\":{rCount}}}");
                    }
                    sb.Append("]");
                }
                else
                {
                    sb.Append("\"lodCount\":0,\"lods\":[]");
                }
                sb.Append("},");

                sb.Append($"\"umbraDataSize\":{StaticOcclusionCulling.umbraDataSize},");
                sb.Append("\"combinedMeshes\":{");
                sb.Append($"\"stripeCombinedCount\":{stripeCombinedCount},");
                sb.Append($"\"staticCombinedCount\":{staticCombinedCount}");
                sb.Append("}");
                sb.Append("}");

                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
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
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        public static string ApplyPhase2SceneOptimizations(string argsJson = null)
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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
            }

            try
            {
                // 1. Registro de capas en TagManager y LayerCollisionMatrix
                int layersRegisteredNow = EnsureRequiredLayersRegistered();
                ConfigureLayerCollisionMatrix();

                int roadSurfaceLayer = LayerMask.NameToLayer(TrafficLayerNames.RoadSurface);
                int busLayer = LayerMask.NameToLayer(TrafficLayerNames.Bus);
                int pedestrianLayer = LayerMask.NameToLayer(TrafficLayerNames.Pedestrian);
                int decorSmallLayer = LayerMask.NameToLayer(TrafficLayerNames.DecorSmall);

                // 2. Regenerar TrafficSedan.prefab con LODGroup, mallas combinadas y materiales compartidos
                TrafficVehicleAgent sedanPrefab = TrafficSedanPrefabBuilder.BuildOrUpdateSedanPrefab();
                bool sedanPrefabBuilt = sedanPrefab != null;

                // 3. Recopilar corredor jugable (40 m)
                List<Vector2> corridorPoints = CollectPlayableCorridorPoints(scene);
                Dictionary<long, List<Vector2>> corridorGrid = BuildSpatialPointGrid(corridorPoints, PlayableCorridorRadiusMeters);

                // 4. Asignación de capas, poda de MeshCollider > 40 m, StaticEditorFlags y cámaras
                int collidersPruned = 0;
                int prefabsUnpacked = 0;
                int roadSurfaceAssigned = 0;
                int busAssigned = 0;
                int pedestrianAssigned = 0;
                int decorSmallAssigned = 0;
                int occluderStaticAssigned = 0;
                int occludeeStaticAssigned = 0;
                bool refTraficoDeactivated = false;
                Camera mainCamera = null;
                Camera minimapCamera = null;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    ApplyPhase2HierarchyPass(
                        roots[r].transform,
                        inRoadSurface: false,
                        inBuilding: false,
                        inParkVeg: false,
                        inParkGreen: false,
                        inCrosswalks: false,
                        inStops: false,
                        inTraffic: false,
                        inBusRoot: false,
                        inPedestrianRoot: false,
                        roadSurfaceLayer,
                        busLayer,
                        pedestrianLayer,
                        decorSmallLayer,
                        corridorGrid,
                        ref collidersPruned,
                        ref prefabsUnpacked,
                        ref roadSurfaceAssigned,
                        ref busAssigned,
                        ref pedestrianAssigned,
                        ref decorSmallAssigned,
                        ref occluderStaticAssigned,
                        ref occludeeStaticAssigned,
                        ref refTraficoDeactivated,
                        ref mainCamera,
                        ref minimapCamera);
                }

                // 5. Combinación espacial 150x150 m
                EnsureFolderExists(OptimizedModelsDir);
                int stripeCombinedCreated = CombineCrosswalkStripes(scene, decorSmallLayer);
                int staticDecorCombinedCreated = CombineStaticDecorProps(scene, decorSmallLayer);

                // 7. Main Camera y MinimapCamera
                bool mainCameraUpdated = false;
                bool layerCullApplied = false;
                if (mainCamera != null)
                {
                    mainCamera.useOcclusionCulling = true;
                    EditorUtility.SetDirty(mainCamera);
                    mainCameraUpdated = true;

                    CameraFollow cameraFollow = mainCamera.GetComponent<CameraFollow>();
                    if (cameraFollow != null)
                    {
                        cameraFollow.ApplyLayerCullDistances();
                        EditorUtility.SetDirty(cameraFollow);
                        layerCullApplied = true;
                    }
                }

                bool minimapCameraUpdated = false;
                if (minimapCamera != null)
                {
                    int mask = minimapCamera.cullingMask;
                    if (decorSmallLayer >= 0) mask &= ~(1 << decorSmallLayer);
                    if (pedestrianLayer >= 0) mask &= ~(1 << pedestrianLayer);
                    minimapCamera.cullingMask = mask;
                    EditorUtility.SetDirty(minimapCamera);
                    minimapCameraUpdated = true;
                }

                // 8. Horneado de Occlusion Culling
                SceneManager.SetActiveScene(scene);
                int umbraDataSize = StaticOcclusionCulling.umbraDataSize;
                bool hasOcclusionAsset = File.Exists("Assets/Scenes/CaceresCampusIntegrated/OcclusionCullingData.asset");
                bool occlusionComputed = umbraDataSize > 0 || hasOcclusionAsset;

                // 9. Guardar escena y assets
                EditorSceneManager.MarkSceneDirty(scene);
                bool sceneSaved = EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                var sb = new StringBuilder(1024);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append($"\"sceneSaved\":{BoolStr(sceneSaved)},");
                sb.Append($"\"layersRegisteredNow\":{layersRegisteredNow},");
                sb.Append($"\"sedanPrefabBuilt\":{BoolStr(sedanPrefabBuilt)},");
                sb.Append($"\"corridorSamplePoints\":{corridorPoints.Count},");
                sb.Append($"\"collidersPruned\":{collidersPruned},");
                sb.Append($"\"prefabsUnpacked\":{prefabsUnpacked},");
                sb.Append($"\"roadSurfaceAssigned\":{roadSurfaceAssigned},");
                sb.Append($"\"busAssigned\":{busAssigned},");
                sb.Append($"\"pedestrianAssigned\":{pedestrianAssigned},");
                sb.Append($"\"decorSmallAssigned\":{decorSmallAssigned},");
                sb.Append($"\"occluderStaticAssigned\":{occluderStaticAssigned},");
                sb.Append($"\"occludeeStaticAssigned\":{occludeeStaticAssigned},");
                sb.Append($"\"stripeCombinedCreated\":{stripeCombinedCreated},");
                sb.Append($"\"staticDecorCombinedCreated\":{staticDecorCombinedCreated},");
                sb.Append($"\"mainCameraUpdated\":{BoolStr(mainCameraUpdated)},");
                sb.Append($"\"layerCullApplied\":{BoolStr(layerCullApplied)},");
                sb.Append($"\"minimapCameraUpdated\":{BoolStr(minimapCameraUpdated)},");
                sb.Append($"\"refTraficoDeactivated\":{BoolStr(refTraficoDeactivated)},");
                sb.Append($"\"occlusionComputed\":{BoolStr(occlusionComputed)},");
                sb.Append($"\"umbraDataSize\":{umbraDataSize}");
                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static int CountNamedLayers()
        {
            int count = 0;
            for (int i = 0; i < 32; i++)
            {
                if (!string.IsNullOrEmpty(LayerMask.LayerToName(i)))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Auditoría de solo lectura de la malla satelital EXPORT_GOOGLE_SAT_WM:
        /// geometría, bounds en mundo, altura, arista máxima y colliders actuales.
        /// Sirve para decidir entre BoxCollider (plano) o chunks MeshCollider (relieve).
        /// </summary>
        public static string AuditGoogleSatSurface(string argsJson = null)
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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
            }

            try
            {
                GameObject sat = FindGameObjectByName(scene, "EXPORT_GOOGLE_SAT_WM");
                if (sat == null)
                {
                    return "{\"status\":\"ok\",\"exists\":false}";
                }

                MeshFilter mf = sat.GetComponent<MeshFilter>();
                MeshRenderer mr = sat.GetComponent<MeshRenderer>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                bool meshReadable = mesh != null && mesh.isReadable;

                int vertexCount = mesh != null ? mesh.vertexCount : 0;
                int triangleCount = 0;
                if (meshReadable)
                {
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        triangleCount += (int)(mesh.GetIndexCount(s) / 3);
                    }
                }

                Bounds worldBounds;
                if (mr != null)
                {
                    worldBounds = mr.bounds;
                }
                else if (mesh != null)
                {
                    worldBounds = TransformBoundsToWorld(mesh.bounds, sat.transform);
                }
                else
                {
                    worldBounds = new Bounds(sat.transform.position, Vector3.zero);
                }

                float maxEdge = meshReadable ? ComputeMaxTriangleEdgeWorld(mesh, sat.transform) : -1f;

                bool containerExists = false;
                for (int i = 0; i < sat.transform.childCount; i++)
                {
                    if (sat.transform.GetChild(i).name.StartsWith("EXPORT_GOOGLE_SAT_WM_Colliders", StringComparison.Ordinal))
                    {
                        containerExists = true;
                        break;
                    }
                }

                Vector3 lossy = sat.transform.lossyScale;
                var sb = new StringBuilder(1024);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append("\"exists\":true,");
                sb.Append($"\"activeInHierarchy\":{BoolStr(sat.activeInHierarchy)},");
                sb.Append($"\"activeSelf\":{BoolStr(sat.activeSelf)},");
                sb.Append($"\"layer\":{sat.layer},");
                sb.Append($"\"layerName\":\"{EscapeJson(LayerMask.LayerToName(sat.layer))}\",");
                sb.Append($"\"childCount\":{sat.transform.childCount},");
                sb.Append($"\"position\":[{F(sat.transform.position.x)},{F(sat.transform.position.y)},{F(sat.transform.position.z)}],");
                sb.Append($"\"lossyScale\":[{F(lossy.x)},{F(lossy.y)},{F(lossy.z)}],");
                sb.Append("\"mesh\":{");
                sb.Append($"\"exists\":{BoolStr(mesh != null)},");
                sb.Append($"\"readable\":{BoolStr(meshReadable)},");
                sb.Append($"\"vertexCount\":{vertexCount},");
                sb.Append($"\"triangleCount\":{triangleCount},");
                sb.Append($"\"subMeshCount\":{(mesh != null ? mesh.subMeshCount : 0)}");
                sb.Append("},");
                sb.Append("\"worldBounds\":{");
                sb.Append($"\"center\":[{F(worldBounds.center.x)},{F(worldBounds.center.y)},{F(worldBounds.center.z)}],");
                sb.Append($"\"size\":[{F(worldBounds.size.x)},{F(worldBounds.size.y)},{F(worldBounds.size.z)}],");
                sb.Append($"\"minY\":{F(worldBounds.min.y)},");
                sb.Append($"\"maxY\":{F(worldBounds.max.y)}");
                sb.Append("},");
                sb.Append($"\"boundsSizeY\":{F(worldBounds.size.y)},");
                sb.Append($"\"maxTriangleEdgeMeters\":{F(maxEdge)},");
                sb.Append($"\"isLikelyFlat\":{BoolStr(worldBounds.size.y < 0.25f)},");
                sb.Append($"\"collidersContainerExists\":{BoolStr(containerExists)},");
                sb.Append("\"colliders\":[");
                Collider[] colliders = sat.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider c = colliders[i];
                    if (c == null) continue;
                    if (i > 0) sb.Append(",");
                    sb.Append("{");
                    sb.Append($"\"gameObject\":\"{EscapeJson(c.gameObject.name)}\",");
                    sb.Append($"\"type\":\"{EscapeJson(c.GetType().Name)}\",");
                    sb.Append($"\"enabled\":{BoolStr(c.enabled)},");
                    sb.Append($"\"isTrigger\":{BoolStr(c.isTrigger)},");
                    sb.Append($"\"layer\":{c.gameObject.layer}");
                    sb.Append("}");
                }
                sb.Append("]");

                // Rango de altura de las calzadas Ways:highway* para comparar cotas.
                float highwayMinY = float.MaxValue;
                float highwayMaxY = float.MinValue;
                int highwaySamples = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    CollectHighwayYBounds(roots[r].transform, ref highwayMinY, ref highwayMaxY, ref highwaySamples);
                }
                if (highwaySamples > 0)
                {
                    sb.Append($",\"highwayYRange\":{{\"minY\":{F(highwayMinY)},\"maxY\":{F(highwayMaxY)},\"samples\":{highwaySamples}}}");
                }

                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// Aplica un soporte físico de mínima coste a EXPORT_GOOGLE_SAT_WM.
        /// Plano: BoxCollider de 2 m de grosor. Relieve: chunks MeshCollider 120x120 m
        /// restringidos al corredor jugable de 80 m con aristas subdivididas &lt;= 250 m.
        /// Idempotente: elimina colliders y contenedores previos antes de regenerar.
        /// </summary>
        public static string ApplyOptimizedGoogleSatCollider(string argsJson = null)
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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
            }

            string googleSatModelPath = null;
            bool googleSatOriginalReadable = false;
            bool googleSatImporterTouched = false;

            try
            {
                GameObject sat = FindGameObjectByName(scene, "EXPORT_GOOGLE_SAT_WM");
                if (sat == null)
                {
                    return "{\"status\":\"error\",\"message\":\"EXPORT_GOOGLE_SAT_WM no encontrado\"}";
                }

                MeshFilter mf = sat.GetComponent<MeshFilter>();
                MeshRenderer mr = sat.GetComponent<MeshRenderer>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                bool meshReadable = mesh != null && mesh.isReadable;

                Bounds worldBounds;
                if (mr != null)
                {
                    worldBounds = mr.bounds;
                }
                else if (mesh != null)
                {
                    worldBounds = TransformBoundsToWorld(mesh.bounds, sat.transform);
                }
                else
                {
                    worldBounds = new Bounds(sat.transform.position, Vector3.zero);
                }

                int removedColliders = 0;
                Collider[] existing = sat.GetComponents<Collider>();
                for (int i = existing.Length - 1; i >= 0; i--)
                {
                    if (existing[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(existing[i]);
                        removedColliders++;
                    }
                }

                int removedContainers = 0;
                for (int i = sat.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = sat.transform.GetChild(i);
                    if (child.name.StartsWith("EXPORT_GOOGLE_SAT_WM_Colliders", StringComparison.Ordinal))
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                        removedContainers++;
                    }
                }

                GameObject container = new GameObject("EXPORT_GOOGLE_SAT_WM_Colliders");
                container.layer = 0;
                container.transform.SetParent(sat.transform, false);
                container.transform.position = Vector3.zero;
                container.transform.rotation = Quaternion.identity;
                Vector3 parentLossy = sat.transform.lossyScale;
                container.transform.localScale = new Vector3(
                    SafeInverse(parentLossy.x),
                    SafeInverse(parentLossy.y),
                    SafeInverse(parentLossy.z));

                bool isRelief = worldBounds.size.y >= 0.25f;
                bool bottomFloorFallback = false;
                int chunksCreated = 0;
                string mode;

                if (isRelief && !meshReadable)
                {
                    // El FBX del mapa suele venir con Read/Write desactivado. Para poder
                    // trocear la malla en chunks de colisión se activa temporalmente y se
                    // restaura al finalizar (en el bloque finally).
                    mesh = EnsureGoogleSatMeshReadable(
                        sat,
                        out googleSatModelPath,
                        out googleSatOriginalReadable,
                        out googleSatImporterTouched);
                    meshReadable = mesh != null && mesh.isReadable;
                    if (!meshReadable)
                    {
                        bottomFloorFallback = true;
                    }
                }

                if (isRelief && meshReadable)
                {
                    mode = "MeshColliderChunks";
                    EnsureFolderExists(OptimizedModelsDir);
                    chunksCreated = BuildGoogleSatCollisionChunks(sat, mesh, container.transform);
                }
                else
                {
                    mode = isRelief ? "BoxColliderBottomFallback" : "BoxCollider";
                    BoxCollider box = container.AddComponent<BoxCollider>();
                    box.isTrigger = false;
                    float topY = isRelief ? worldBounds.min.y : worldBounds.max.y;
                    float bottomY = topY - 2f;
                    box.center = new Vector3(worldBounds.center.x, (topY + bottomY) * 0.5f, worldBounds.center.z);
                    box.size = new Vector3(Mathf.Max(worldBounds.size.x, 0.01f), 2f, Mathf.Max(worldBounds.size.z, 0.01f));
                    EditorUtility.SetDirty(box);
                }

                EditorUtility.SetDirty(container);
                EditorUtility.SetDirty(sat);
                EditorSceneManager.MarkSceneDirty(scene);
                bool sceneSaved = EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                var sb = new StringBuilder(512);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append($"\"mode\":\"{mode}\",");
                sb.Append($"\"sceneSaved\":{BoolStr(sceneSaved)},");
                sb.Append($"\"removedColliders\":{removedColliders},");
                sb.Append($"\"removedContainers\":{removedContainers},");
                sb.Append($"\"chunksCreated\":{chunksCreated},");
                sb.Append($"\"boundsSizeY\":{F(worldBounds.size.y)},");
                sb.Append($"\"meshReadable\":{BoolStr(meshReadable)},");
                sb.Append($"\"bottomFloorFallback\":{BoolStr(bottomFloorFallback)},");
                sb.Append($"\"containerLayer\":{container.layer}");
                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (googleSatImporterTouched)
                {
                    RestoreGoogleSatMeshReadable(googleSatModelPath, googleSatOriginalReadable);
                }
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static Mesh EnsureGoogleSatMeshReadable(
            GameObject sat,
            out string modelPath,
            out bool originalIsReadable,
            out bool importerTouched)
        {
            modelPath = null;
            originalIsReadable = false;
            importerTouched = false;

            MeshFilter mf = sat.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.isReadable)
            {
                return mesh;
            }

            modelPath = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(modelPath))
            {
                return mesh;
            }

            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                return mesh;
            }

            originalIsReadable = importer.isReadable;
            if (!originalIsReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                importerTouched = true;
            }

            mf = sat.GetComponent<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        private static void RestoreGoogleSatMeshReadable(string modelPath, bool originalIsReadable)
        {
            if (string.IsNullOrEmpty(modelPath))
            {
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            if (importer.isReadable != originalIsReadable)
            {
                importer.isReadable = originalIsReadable;
                importer.SaveAndReimport();
            }
        }

        private static int BuildGoogleSatCollisionChunks(GameObject sat, Mesh mesh, Transform container)
        {
            const float cellSize = 120f;
            const float corridorRadius = 80f;
            const float maxEdgeMeters = 250f;

            List<Vector2> corridorPoints = CollectPlayableCorridorPoints(sat.scene);
            Dictionary<long, List<Vector2>> corridorGrid = BuildSpatialPointGrid(corridorPoints, corridorRadius);

            Vector3[] worldVertices = mesh.vertices;
            Matrix4x4 localToWorld = sat.transform.localToWorldMatrix;
            for (int i = 0; i < worldVertices.Length; i++)
            {
                worldVertices[i] = localToWorld.MultiplyPoint3x4(worldVertices[i]);
            }

            var chunks = new Dictionary<long, GoogleSatCollisionChunk>();
            float maxEdgeSq = maxEdgeMeters * maxEdgeMeters;

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] indices = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    Vector3 a = worldVertices[indices[i]];
                    Vector3 b = worldVertices[indices[i + 1]];
                    Vector3 c = worldVertices[indices[i + 2]];
                    SubdivideAndEmitGoogleSatTriangle(a, b, c, 0, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
                }
            }

            int created = 0;
            foreach (var kvp in chunks)
            {
                GoogleSatCollisionChunk chunk = kvp.Value;
                if (chunk.Indices.Count < 3) continue;

                long key = kvp.Key;
                int cx = (int)(key >> 32);
                int cz = (int)(key & 0xFFFFFFFF);
                string chunkName = $"EXPORT_GOOGLE_SAT_WM_Col_{cx}_{cz}";
                string assetPath = $"{OptimizedModelsDir}/{chunkName}.asset";

                Mesh collisionMesh = new Mesh { name = chunkName };
                collisionMesh.indexFormat = chunk.Indices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                collisionMesh.SetVertices(chunk.Vertices);
                collisionMesh.SetTriangles(chunk.Indices, 0);
                collisionMesh.RecalculateBounds();

                Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (existingMesh != null)
                {
                    EditorUtility.CopySerialized(collisionMesh, existingMesh);
                    existingMesh.name = chunkName;
                    UnityEngine.Object.DestroyImmediate(collisionMesh);
                    EditorUtility.SetDirty(existingMesh);
                    collisionMesh = existingMesh;
                }
                else
                {
                    AssetDatabase.CreateAsset(collisionMesh, assetPath);
                }

                GameObject colGo = new GameObject(chunkName);
                colGo.layer = 0;
                colGo.transform.SetParent(container, false);
                colGo.transform.position = Vector3.zero;
                colGo.transform.rotation = Quaternion.identity;

                MeshCollider mc = colGo.AddComponent<MeshCollider>();
                mc.sharedMesh = collisionMesh;
                mc.convex = false;
                mc.isTrigger = false;
                EditorUtility.SetDirty(colGo);
                created++;
            }

            return created;
        }

        private class GoogleSatCollisionChunk
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(256);
            public readonly List<int> Indices = new List<int>(512);
        }

        private static void SubdivideAndEmitGoogleSatTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            int depth,
            float maxEdgeSq,
            Dictionary<long, List<Vector2>> corridorGrid,
            float corridorRadius,
            float cellSize,
            Dictionary<long, GoogleSatCollisionChunk> chunks)
        {
            float ab = (a - b).sqrMagnitude;
            float bc = (b - c).sqrMagnitude;
            float ca = (c - a).sqrMagnitude;
            float longest = Mathf.Max(ab, Mathf.Max(bc, ca));

            if (longest <= maxEdgeSq || depth >= 12)
            {
                EmitGoogleSatTriangle(a, b, c, corridorGrid, corridorRadius, cellSize, chunks);
                return;
            }

            if (ab >= bc && ab >= ca)
            {
                Vector3 m = (a + b) * 0.5f;
                SubdivideAndEmitGoogleSatTriangle(a, m, c, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
                SubdivideAndEmitGoogleSatTriangle(m, b, c, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
            }
            else if (bc >= ab && bc >= ca)
            {
                Vector3 m = (b + c) * 0.5f;
                SubdivideAndEmitGoogleSatTriangle(a, b, m, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
                SubdivideAndEmitGoogleSatTriangle(a, m, c, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
            }
            else
            {
                Vector3 m = (c + a) * 0.5f;
                SubdivideAndEmitGoogleSatTriangle(a, b, m, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
                SubdivideAndEmitGoogleSatTriangle(b, c, m, depth + 1, maxEdgeSq, corridorGrid, corridorRadius, cellSize, chunks);
            }
        }

        private static void EmitGoogleSatTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Dictionary<long, List<Vector2>> corridorGrid,
            float corridorRadius,
            float cellSize,
            Dictionary<long, GoogleSatCollisionChunk> chunks)
        {
            Vector3 centroid = (a + b + c) / 3f;
            var xz = new Vector2(centroid.x, centroid.z);
            bool withinCorridor =
                IsWithinDistanceXZ(xz, corridorGrid, corridorRadius) ||
                IsWithinDistanceXZ(new Vector2(a.x, a.z), corridorGrid, corridorRadius) ||
                IsWithinDistanceXZ(new Vector2(b.x, b.z), corridorGrid, corridorRadius) ||
                IsWithinDistanceXZ(new Vector2(c.x, c.z), corridorGrid, corridorRadius);
            if (!withinCorridor)
            {
                return;
            }

            int cx = Mathf.FloorToInt(centroid.x / cellSize);
            int cz = Mathf.FloorToInt(centroid.z / cellSize);
            long key = PackCellKey(cx, cz);

            if (!chunks.TryGetValue(key, out GoogleSatCollisionChunk chunk))
            {
                chunk = new GoogleSatCollisionChunk();
                chunks[key] = chunk;
            }

            int baseIndex = chunk.Vertices.Count;
            chunk.Vertices.Add(a);
            chunk.Vertices.Add(b);
            chunk.Vertices.Add(c);
            chunk.Indices.Add(baseIndex);
            chunk.Indices.Add(baseIndex + 1);
            chunk.Indices.Add(baseIndex + 2);
        }

        private static GameObject FindGameObjectByName(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform found = FindTransformByNameRecursive(roots[r].transform, name);
                if (found != null)
                {
                    return found.gameObject;
                }
            }
            return null;
        }

        private static Transform FindTransformByNameRecursive(Transform tr, string name)
        {
            if (tr == null) return null;
            if (string.Equals(tr.name, name, StringComparison.Ordinal)) return tr;
            for (int i = 0; i < tr.childCount; i++)
            {
                Transform found = FindTransformByNameRecursive(tr.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static Bounds TransformBoundsToWorld(Bounds localBounds, Transform tr)
        {
            Vector3 center = tr.TransformPoint(localBounds.center);
            Vector3 extents = localBounds.extents;
            Vector3 axisX = tr.TransformVector(new Vector3(extents.x, 0f, 0f));
            Vector3 axisY = tr.TransformVector(new Vector3(0f, extents.y, 0f));
            Vector3 axisZ = tr.TransformVector(new Vector3(0f, 0f, extents.z));
            Vector3 worldExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));
            return new Bounds(center, worldExtents * 2f);
        }

        private static float ComputeMaxTriangleEdgeWorld(Mesh mesh, Transform tr)
        {
            if (mesh == null || mesh.vertexCount == 0) return 0f;

            Vector3[] vertices = mesh.vertices;
            Matrix4x4 localToWorld = tr.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = localToWorld.MultiplyPoint3x4(vertices[i]);
            }

            float maxEdge = 0f;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] indices = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]];
                    Vector3 b = vertices[indices[i + 1]];
                    Vector3 c = vertices[indices[i + 2]];
                    float e1 = (a - b).sqrMagnitude;
                    float e2 = (b - c).sqrMagnitude;
                    float e3 = (c - a).sqrMagnitude;
                    float longest = Mathf.Max(e1, Mathf.Max(e2, e3));
                    if (longest > maxEdge * maxEdge)
                    {
                        maxEdge = Mathf.Sqrt(longest);
                    }
                }
            }

            return maxEdge;
        }

        private static void CollectHighwayYBounds(Transform tr, ref float minY, ref float maxY, ref int samples)
        {
            if (tr == null) return;
            if (tr.name.StartsWith("Ways:highway", StringComparison.Ordinal))
            {
                Renderer renderer = tr.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Bounds b = renderer.bounds;
                    minY = Mathf.Min(minY, b.min.y);
                    maxY = Mathf.Max(maxY, b.max.y);
                    samples++;
                }
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                CollectHighwayYBounds(tr.GetChild(i), ref minY, ref maxY, ref samples);
            }
        }

        private static float SafeInverse(float value)
        {
            return Mathf.Abs(value) < 0.0001f ? 1f : 1f / value;
        }

        private static string F(float value)
        {
            return value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static int EnsureRequiredLayersRegistered()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return 0;

            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray) return 0;

            int registeredNow = 0;
            for (int i = 0; i < RequiredTrafficLayers.Length; i++)
            {
                string targetLayer = RequiredTrafficLayers[i];
                bool exists = false;
                for (int slot = 0; slot < layersProp.arraySize; slot++)
                {
                    if (string.Equals(layersProp.GetArrayElementAtIndex(slot).stringValue, targetLayer, StringComparison.Ordinal))
                    {
                        exists = true;
                        break;
                    }
                }

                if (exists) continue;

                for (int slot = 8; slot < Mathf.Min(32, layersProp.arraySize); slot++)
                {
                    SerializedProperty prop = layersProp.GetArrayElementAtIndex(slot);
                    if (string.IsNullOrEmpty(prop.stringValue))
                    {
                        prop.stringValue = targetLayer;
                        registeredNow++;
                        break;
                    }
                }
            }

            if (registeredNow > 0)
            {
                tagManager.ApplyModifiedProperties();
            }

            return registeredNow;
        }

        private static void ConfigureLayerCollisionMatrix()
        {
            const int defaultLayer = 0;
            int roadSurface = LayerMask.NameToLayer(TrafficLayerNames.RoadSurface);
            int trafficDriving = LayerMask.NameToLayer(TrafficLayerNames.TrafficDriving);
            int trafficDisabled = LayerMask.NameToLayer(TrafficLayerNames.TrafficDisabled);
            int bus = LayerMask.NameToLayer(TrafficLayerNames.Bus);
            int pedestrian = LayerMask.NameToLayer(TrafficLayerNames.Pedestrian);
            int decorSmall = LayerMask.NameToLayer(TrafficLayerNames.DecorSmall);

            if (trafficDriving >= 0)
            {
                Physics.IgnoreLayerCollision(trafficDriving, trafficDriving, true);
                if (pedestrian >= 0) Physics.IgnoreLayerCollision(trafficDriving, pedestrian, true);
            }

            if (decorSmall >= 0)
            {
                if (trafficDriving >= 0) Physics.IgnoreLayerCollision(decorSmall, trafficDriving, true);
                if (trafficDisabled >= 0) Physics.IgnoreLayerCollision(decorSmall, trafficDisabled, true);
                if (bus >= 0) Physics.IgnoreLayerCollision(decorSmall, bus, true);
                if (pedestrian >= 0) Physics.IgnoreLayerCollision(decorSmall, pedestrian, true);
            }

            if (bus >= 0)
            {
                Physics.IgnoreLayerCollision(bus, defaultLayer, false);
                if (roadSurface >= 0) Physics.IgnoreLayerCollision(bus, roadSurface, false);
                if (trafficDriving >= 0) Physics.IgnoreLayerCollision(bus, trafficDriving, false);
                if (trafficDisabled >= 0) Physics.IgnoreLayerCollision(bus, trafficDisabled, false);
                if (pedestrian >= 0) Physics.IgnoreLayerCollision(bus, pedestrian, false);
            }

            if (trafficDisabled >= 0)
            {
                Physics.IgnoreLayerCollision(trafficDisabled, defaultLayer, false);
                if (roadSurface >= 0) Physics.IgnoreLayerCollision(trafficDisabled, roadSurface, false);
                if (trafficDriving >= 0) Physics.IgnoreLayerCollision(trafficDisabled, trafficDriving, false);
                Physics.IgnoreLayerCollision(trafficDisabled, trafficDisabled, false);
                if (bus >= 0) Physics.IgnoreLayerCollision(trafficDisabled, bus, false);
            }
        }

        private static List<Vector2> CollectPlayableCorridorPoints(Scene scene)
        {
            var points = new List<Vector2>(4096);

            TrafficNetworkAsset network = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(TrafficNetworkAssetPath);
            if (network != null)
            {
                IReadOnlyList<TrafficNetworkAsset.SerializedTrafficLane> lanes = network.Lanes;
                for (int i = 0; i < lanes.Count; i++)
                {
                    var samples = lanes[i]?.samples;
                    if (samples == null) continue;
                    for (int s = 0; s < samples.Length; s++)
                    {
                        Vector3 p = samples[s].position;
                        points.Add(new Vector2(p.x, p.z));
                    }
                }

                IReadOnlyList<TrafficNetworkAsset.SerializedTrafficTransition> transitions = network.Transitions;
                for (int i = 0; i < transitions.Count; i++)
                {
                    var samples = transitions[i]?.connectorSamples;
                    if (samples == null) continue;
                    for (int s = 0; s < samples.Length; s++)
                    {
                        Vector3 p = samples[s].position;
                        points.Add(new Vector2(p.x, p.z));
                    }
                }
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                CollectSceneCorridorAnchors(roots[r].transform, points);
            }

            return points;
        }

        private static void CollectSceneCorridorAnchors(Transform tr, List<Vector2> points)
        {
            GameObject go = tr.gameObject;
            string goName = go.name;
            if (go.GetComponent("StopZoneTrigger") != null ||
                go.GetComponent("CrosswalkZone") != null ||
                go.GetComponent("BusController") != null ||
                goName.IndexOf("CampusBus", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Vector3 p = tr.position;
                points.Add(new Vector2(p.x, p.z));
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                CollectSceneCorridorAnchors(tr.GetChild(i), points);
            }
        }

        private static Dictionary<long, List<Vector2>> BuildSpatialPointGrid(List<Vector2> points, float cellSize)
        {
            var grid = new Dictionary<long, List<Vector2>>(points.Count / 2 + 16);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i];
                int cx = Mathf.FloorToInt(p.x / cellSize);
                int cz = Mathf.FloorToInt(p.y / cellSize);
                long key = PackCellKey(cx, cz);
                if (!grid.TryGetValue(key, out List<Vector2> bucket))
                {
                    bucket = new List<Vector2>(8);
                    grid[key] = bucket;
                }
                bucket.Add(p);
            }
            return grid;
        }

        private static long PackCellKey(int cx, int cz)
        {
            return ((long)cx << 32) ^ (uint)cz;
        }

        private static bool IsWithinDistanceXZ(Vector2 point, Dictionary<long, List<Vector2>> grid, float maxDistance)
        {
            if (grid == null || grid.Count == 0) return true;

            float maxDistSq = maxDistance * maxDistance;
            int cx = Mathf.FloorToInt(point.x / maxDistance);
            int cz = Mathf.FloorToInt(point.y / maxDistance);

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!grid.TryGetValue(PackCellKey(cx + dx, cz + dz), out List<Vector2> bucket))
                    {
                        continue;
                    }

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        Vector2 diff = bucket[i] - point;
                        if (diff.sqrMagnitude <= maxDistSq)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static void ApplyPhase2HierarchyPass(
            Transform tr,
            bool inRoadSurface,
            bool inBuilding,
            bool inParkVeg,
            bool inParkGreen,
            bool inCrosswalks,
            bool inStops,
            bool inTraffic,
            bool inBusRoot,
            bool inPedestrianRoot,
            int roadSurfaceLayer,
            int busLayer,
            int pedestrianLayer,
            int decorSmallLayer,
            Dictionary<long, List<Vector2>> corridorGrid,
            ref int collidersPruned,
            ref int prefabsUnpacked,
            ref int roadSurfaceAssigned,
            ref int busAssigned,
            ref int pedestrianAssigned,
            ref int decorSmallAssigned,
            ref int occluderStaticAssigned,
            ref int occludeeStaticAssigned,
            ref bool refTraficoDeactivated,
            ref Camera mainCamera,
            ref Camera minimapCamera)
        {
            GameObject go = tr.gameObject;
            string goName = go.name;

            if (string.Equals(goName, "Ref_Trafico", StringComparison.Ordinal) && go.activeSelf)
            {
                go.SetActive(false);
                refTraficoDeactivated = true;
            }

            bool isStopZone = go.GetComponent("StopZoneTrigger") != null ||
                              goName.IndexOf("StopZoneTrigger", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isCrosswalkZone = go.GetComponent("CrosswalkZone") != null ||
                                   goName.IndexOf("CrosswalkZone", StringComparison.OrdinalIgnoreCase) >= 0;

            bool nowInRoadSurface = inRoadSurface ||
                goName.StartsWith("Ways:highway", StringComparison.Ordinal) ||
                goName.StartsWith("Areas:highway", StringComparison.Ordinal) ||
                goName.StartsWith("Base-", StringComparison.Ordinal);

            bool nowInBuilding = inBuilding ||
                goName.StartsWith("Ways:building", StringComparison.Ordinal) ||
                goName.StartsWith("Buildings", StringComparison.OrdinalIgnoreCase);

            bool nowInParkVeg = inParkVeg || string.Equals(goName, "Park_Vegetation", StringComparison.Ordinal);
            bool nowInParkGreen = inParkGreen || string.Equals(goName, "Park_CaceresGreenVegetation", StringComparison.Ordinal);
            bool nowInCrosswalks = inCrosswalks ||
                string.Equals(goName, "Crosswalks", StringComparison.OrdinalIgnoreCase) ||
                goName.StartsWith("PasoPeatones_", StringComparison.OrdinalIgnoreCase);
            bool nowInStops = inStops || string.Equals(goName, "Stops", StringComparison.OrdinalIgnoreCase) || isStopZone;
            bool nowInTraffic = inTraffic ||
                string.Equals(goName, "TrafficManager", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(goName, "Traffic", StringComparison.OrdinalIgnoreCase) ||
                go.GetComponent<TrafficVehicleAgent>() != null;
            bool nowInBusRoot = inBusRoot ||
                goName.IndexOf("CampusBus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                go.GetComponent("BusController") != null;
            bool nowInPedestrianRoot = inPedestrianRoot ||
                go.GetComponent("CrossingPedestrianController") != null ||
                goName.IndexOf("CrossingPedestrian", StringComparison.OrdinalIgnoreCase) >= 0;

            bool isStripe = nowInCrosswalks &&
                (goName.StartsWith("Stripe_", StringComparison.Ordinal) || goName.StartsWith("Stripe_Combined_", StringComparison.Ordinal));
            bool isStaticCombinedDecor = goName.StartsWith("StaticCombined_", StringComparison.Ordinal);

            // Asignación de capas
            if (isStopZone)
            {
                if (go.layer != 0)
                {
                    go.layer = 0;
                    EditorUtility.SetDirty(go);
                }
            }
            else if (nowInBusRoot && busLayer >= 0)
            {
                if (go.layer != busLayer)
                {
                    go.layer = busLayer;
                    EditorUtility.SetDirty(go);
                    busAssigned++;
                }
            }
            else if (nowInPedestrianRoot && pedestrianLayer >= 0)
            {
                if (go.layer != pedestrianLayer)
                {
                    go.layer = pedestrianLayer;
                    EditorUtility.SetDirty(go);
                    pedestrianAssigned++;
                }
            }
            else if (nowInRoadSurface && roadSurfaceLayer >= 0)
            {
                if (go.layer != roadSurfaceLayer)
                {
                    go.layer = roadSurfaceLayer;
                    EditorUtility.SetDirty(go);
                    roadSurfaceAssigned++;
                }
            }
            else if ((nowInParkVeg || nowInParkGreen || isStripe || isStaticCombinedDecor) && decorSmallLayer >= 0)
            {
                if (go.layer != decorSmallLayer)
                {
                    go.layer = decorSmallLayer;
                    EditorUtility.SetDirty(go);
                    decorSmallAssigned++;
                }
            }

            // Poda de MeshCollider > 40 m fuera de RoadSurface, Stops, Bus, Traffic, Crosswalks.
            // El soporte físico optimizado del mapa satelital (EXPORT_GOOGLE_SAT_WM y sus
            // contenedores/chunks EXPORT_GOOGLE_SAT_WM_Colliders / EXPORT_GOOGLE_SAT_WM_Col_*)
            // debe quedar intacto frente a futuras pasadas de optimización.
            bool isGoogleSatProtection =
                goName.StartsWith("EXPORT_GOOGLE_SAT_WM", StringComparison.Ordinal);
            bool isProtectedColliderGroup = isGoogleSatProtection ||
                nowInRoadSurface || nowInStops || nowInBusRoot || nowInTraffic || nowInCrosswalks || nowInPedestrianRoot || isCrosswalkZone;
            if (!isProtectedColliderGroup)
            {
                MeshCollider[] meshColliders = go.GetComponents<MeshCollider>();
                for (int c = 0; c < meshColliders.Length; c++)
                {
                    MeshCollider mc = meshColliders[c];
                    if (mc == null || mc.isTrigger) continue;

                    Bounds b = mc.bounds;
                    Vector2 checkPos = b.size.sqrMagnitude > 0.0001f
                        ? new Vector2(b.center.x, b.center.z)
                        : new Vector2(tr.position.x, tr.position.z);

                    if (!IsWithinDistanceXZ(checkPos, corridorGrid, PlayableCorridorRadiusMeters))
                    {
                        UnpackPrefabIfNeeded(go, ref prefabsUnpacked);
                        UnityEngine.Object.DestroyImmediate(mc);
                        collidersPruned++;
                    }
                }
            }

            // StaticEditorFlags
            if (go.GetComponent<MeshRenderer>() != null && !nowInBusRoot && !nowInTraffic && !nowInPedestrianRoot)
            {
                if (nowInBuilding || nowInRoadSurface)
                {
                    StaticEditorFlags targetFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
                    if (GameObjectUtility.GetStaticEditorFlags(go) != targetFlags)
                    {
                        GameObjectUtility.SetStaticEditorFlags(go, targetFlags);
                        EditorUtility.SetDirty(go);
                        occluderStaticAssigned++;
                    }
                }
                else if (nowInParkVeg || nowInParkGreen || isStripe || isStaticCombinedDecor || go.layer == decorSmallLayer)
                {
                    StaticEditorFlags targetFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                    if (GameObjectUtility.GetStaticEditorFlags(go) != targetFlags)
                    {
                        GameObjectUtility.SetStaticEditorFlags(go, targetFlags);
                        EditorUtility.SetDirty(go);
                        occludeeStaticAssigned++;
                    }
                }
            }

            // Cámaras
            Camera cam = go.GetComponent<Camera>();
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

            for (int i = 0; i < tr.childCount; i++)
            {
                ApplyPhase2HierarchyPass(
                    tr.GetChild(i),
                    nowInRoadSurface,
                    nowInBuilding,
                    nowInParkVeg,
                    nowInParkGreen,
                    nowInCrosswalks,
                    nowInStops,
                    nowInTraffic,
                    nowInBusRoot,
                    nowInPedestrianRoot,
                    roadSurfaceLayer,
                    busLayer,
                    pedestrianLayer,
                    decorSmallLayer,
                    corridorGrid,
                    ref collidersPruned,
                    ref prefabsUnpacked,
                    ref roadSurfaceAssigned,
                    ref busAssigned,
                    ref pedestrianAssigned,
                    ref decorSmallAssigned,
                    ref occluderStaticAssigned,
                    ref occludeeStaticAssigned,
                    ref refTraficoDeactivated,
                    ref mainCamera,
                    ref minimapCamera);
            }
        }

        private static void UnpackPrefabIfNeeded(GameObject go, ref int prefabsUnpacked)
        {
            int guard = 0;
            while (PrefabUtility.IsPartOfPrefabInstance(go) && guard++ < 8)
            {
                GameObject prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                if (prefabRoot == null) break;
                PrefabUtility.UnpackPrefabInstance(prefabRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                prefabsUnpacked++;
            }
        }

        private struct CombineEntry
        {
            public Mesh Mesh;
            public int SubMeshIndex;
            public Matrix4x4 Matrix;
            public GameObject SourceGo;
        }

        private struct SpatialCellMatKey : IEquatable<SpatialCellMatKey>
        {
            public int CellX;
            public int CellZ;
            public Material Material;
            public ShadowCastingMode ShadowMode;

            public bool Equals(SpatialCellMatKey other)
            {
                return CellX == other.CellX &&
                       CellZ == other.CellZ &&
                       ReferenceEquals(Material, other.Material) &&
                       ShadowMode == other.ShadowMode;
            }

            public override bool Equals(object obj) => obj is SpatialCellMatKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = CellX * 397 ^ CellZ;
                    h = (h * 397) ^ (Material != null ? Material.GetHashCode() : 0);
                    h = (h * 397) ^ (int)ShadowMode;
                    return h;
                }
            }
        }

        private static int CombineCrosswalkStripes(Scene scene, int decorSmallLayer)
        {
            GameObject crosswalksRoot = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(roots[i].name, "Crosswalks", StringComparison.OrdinalIgnoreCase))
                {
                    crosswalksRoot = roots[i];
                    break;
                }
            }

            if (crosswalksRoot == null)
            {
                return 0;
            }

            var sources = new List<GameObject>(256);
            CollectActiveStripes(crosswalksRoot.transform, sources);
            if (sources.Count == 0)
            {
                return CountExistingNamedChildren(crosswalksRoot.transform, "Stripe_Combined_");
            }

            // Limpiar combinaciones previas si estamos regenerando desde los Stripe_* activos
            for (int i = crosswalksRoot.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = crosswalksRoot.transform.GetChild(i);
                if (child.name.StartsWith("Stripe_Combined_", StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            var buckets = new Dictionary<SpatialCellMatKey, List<CombineEntry>>();
            var materialOrder = new Dictionary<Material, int>();

            for (int i = 0; i < sources.Count; i++)
            {
                GameObject go = sources[i];
                MeshFilter mf = go.GetComponent<MeshFilter>();
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                if (mf.sharedMesh.vertexCount == 0) continue;

                Material mat = mr.sharedMaterial;
                if (!materialOrder.ContainsKey(mat))
                {
                    materialOrder[mat] = materialOrder.Count;
                }

                Vector3 pos = go.transform.position;
                var key = new SpatialCellMatKey
                {
                    CellX = Mathf.FloorToInt(pos.x / SpatialCombineCellSizeMeters),
                    CellZ = Mathf.FloorToInt(pos.z / SpatialCombineCellSizeMeters),
                    Material = mat,
                    ShadowMode = ShadowCastingMode.Off
                };

                if (!buckets.TryGetValue(key, out List<CombineEntry> list))
                {
                    list = new List<CombineEntry>(16);
                    buckets[key] = list;
                }

                list.Add(new CombineEntry
                {
                    Mesh = mf.sharedMesh,
                    SubMeshIndex = 0,
                    Matrix = go.transform.localToWorldMatrix,
                    SourceGo = go
                });
            }

            int createdCount = 0;
            foreach (var kvp in buckets)
            {
                SpatialCellMatKey key = kvp.Key;
                int matIdx = materialOrder[key.Material];
                string baseName = $"Stripe_Combined_Cell_{key.CellX}_{key.CellZ}_{matIdx}";

                createdCount += CreateCombinedChunks(
                    crosswalksRoot.transform,
                    baseName,
                    kvp.Value,
                    key.Material,
                    decorSmallLayer >= 0 ? decorSmallLayer : 0,
                    ShadowCastingMode.Off,
                    receiveShadows: true,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

                for (int i = 0; i < kvp.Value.Count; i++)
                {
                    kvp.Value[i].SourceGo.SetActive(false);
                    EditorUtility.SetDirty(kvp.Value[i].SourceGo);
                }
            }

            return createdCount;
        }

        private static void CollectActiveStripes(Transform tr, List<GameObject> results)
        {
            GameObject go = tr.gameObject;
            if (!go.activeInHierarchy) return;

            if (go.name.StartsWith("Stripe_", StringComparison.Ordinal) &&
                !go.name.StartsWith("Stripe_Combined_", StringComparison.Ordinal) &&
                go.GetComponent("CrosswalkZone") == null &&
                !string.Equals(go.name, "StartCurbPoint", StringComparison.Ordinal) &&
                !string.Equals(go.name, "EndCurbPoint", StringComparison.Ordinal))
            {
                results.Add(go);
                return;
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                CollectActiveStripes(tr.GetChild(i), results);
            }
        }

        private static int CombineStaticDecorProps(Scene scene, int decorSmallLayer)
        {
            GameObject existingRoot = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(roots[i].name, "StaticCombined_Decor", StringComparison.Ordinal))
                {
                    existingRoot = roots[i];
                    break;
                }
            }

            var sources = new List<GameObject>(1024);
            for (int i = 0; i < roots.Length; i++)
            {
                CollectEligibleDecorProps(roots[i].transform, inExcludedRoot: false, sources);
            }

            if (sources.Count == 0)
            {
                return existingRoot != null ? existingRoot.transform.childCount : 0;
            }

            if (existingRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(existingRoot);
            }

            GameObject combinedRoot = new GameObject("StaticCombined_Decor");
            if (decorSmallLayer >= 0) combinedRoot.layer = decorSmallLayer;

            var buckets = new Dictionary<SpatialCellMatKey, List<CombineEntry>>();
            var materialOrder = new Dictionary<Material, int>();

            for (int i = 0; i < sources.Count; i++)
            {
                GameObject go = sources[i];
                MeshFilter mf = go.GetComponent<MeshFilter>();
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null) continue;

                Mesh mesh = mf.sharedMesh;
                if (mesh.vertexCount == 0 || mesh.subMeshCount == 0) continue;

                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                int subCount = Mathf.Min(mesh.subMeshCount, mats.Length);
                Vector3 pos = go.transform.position;
                int cellX = Mathf.FloorToInt(pos.x / SpatialCombineCellSizeMeters);
                int cellZ = Mathf.FloorToInt(pos.z / SpatialCombineCellSizeMeters);

                for (int s = 0; s < subCount; s++)
                {
                    Material mat = mats[s];
                    if (mat == null) continue;

                    if (!materialOrder.ContainsKey(mat))
                    {
                        materialOrder[mat] = materialOrder.Count;
                    }

                    var key = new SpatialCellMatKey
                    {
                        CellX = cellX,
                        CellZ = cellZ,
                        Material = mat,
                        ShadowMode = mr.shadowCastingMode
                    };

                    if (!buckets.TryGetValue(key, out List<CombineEntry> list))
                    {
                        list = new List<CombineEntry>(16);
                        buckets[key] = list;
                    }

                    list.Add(new CombineEntry
                    {
                        Mesh = mesh,
                        SubMeshIndex = s,
                        Matrix = go.transform.localToWorldMatrix,
                        SourceGo = go
                    });
                }
            }

            int createdCount = 0;
            foreach (var kvp in buckets)
            {
                if (kvp.Value.Count < 2) continue;

                SpatialCellMatKey key = kvp.Key;
                int matIdx = materialOrder[key.Material];
                string baseName = $"StaticCombined_Cell_{key.CellX}_{key.CellZ}_{matIdx}";

                createdCount += CreateCombinedChunks(
                    combinedRoot.transform,
                    baseName,
                    kvp.Value,
                    key.Material,
                    decorSmallLayer >= 0 ? decorSmallLayer : 0,
                    key.ShadowMode,
                    receiveShadows: true,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

                for (int i = 0; i < kvp.Value.Count; i++)
                {
                    GameObject srcGo = kvp.Value[i].SourceGo;
                    if (srcGo.transform.childCount == 0)
                    {
                        srcGo.SetActive(false);
                    }
                    else
                    {
                        MeshRenderer srcMr = srcGo.GetComponent<MeshRenderer>();
                        if (srcMr != null) srcMr.enabled = false;
                    }
                    EditorUtility.SetDirty(srcGo);
                }
            }

            return createdCount;
        }

        private static void CollectEligibleDecorProps(Transform tr, bool inExcludedRoot, List<GameObject> results)
        {
            GameObject go = tr.gameObject;
            if (!go.activeInHierarchy) return;

            string goName = go.name;
            bool nowExcluded = inExcludedRoot ||
                goName.StartsWith("Ways:highway", StringComparison.Ordinal) ||
                goName.StartsWith("Areas:highway", StringComparison.Ordinal) ||
                goName.StartsWith("Ways:building", StringComparison.Ordinal) ||
                goName.StartsWith("Buildings", StringComparison.OrdinalIgnoreCase) ||
                goName.StartsWith("Base-", StringComparison.Ordinal) ||
                goName.StartsWith("EXPORT_GOOGLE_SAT_WM", StringComparison.Ordinal) ||
                string.Equals(goName, "Crosswalks", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(goName, "Stops", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(goName, "TrafficManager", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(goName, "StaticCombined_Decor", StringComparison.Ordinal) ||
                string.Equals(goName, "Ref_Trafico", StringComparison.Ordinal) ||
                goName.IndexOf("CampusBus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                go.GetComponent<LODGroup>() != null;

            if (!nowExcluded && go.GetComponent<LODGroup>() == null)
            {
                MeshFilter mf = go.GetComponent<MeshFilter>();
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mf != null && mr != null && mr.enabled && mf.sharedMesh != null && mf.sharedMesh.vertexCount <= 10000)
                {
                    Collider col = go.GetComponent<Collider>();
                    bool hasActiveCollider = col != null && col.enabled;
                    if (!hasActiveCollider && !HasCustomRuntimeScript(go))
                    {
                        results.Add(go);
                    }
                }
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                CollectEligibleDecorProps(tr.GetChild(i), nowExcluded, results);
            }
        }

        private static bool HasCustomRuntimeScript(GameObject go)
        {
            MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null)
                {
                    return true;
                }
            }
            return false;
        }

        private static int CreateCombinedChunks(
            Transform parent,
            string baseName,
            List<CombineEntry> entries,
            Material material,
            int layer,
            ShadowCastingMode shadowMode,
            bool receiveShadows,
            StaticEditorFlags staticFlags)
        {
            int created = 0;
            int chunkIndex = 0;
            var currentChunk = new List<CombineInstance>(entries.Count);
            int currentVerts = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                CombineEntry entry = entries[i];
                int verts = entry.Mesh.vertexCount;
                if (currentChunk.Count > 0 && currentVerts + verts > MaxCombinedChunkVertices)
                {
                    SaveAndInstantiateCombinedChunk(parent, $"{baseName}_p{chunkIndex++}", currentChunk, material, layer, shadowMode, receiveShadows, staticFlags);
                    created++;
                    currentChunk.Clear();
                    currentVerts = 0;
                }

                currentChunk.Add(new CombineInstance
                {
                    mesh = entry.Mesh,
                    subMeshIndex = entry.SubMeshIndex,
                    transform = entry.Matrix
                });
                currentVerts += verts;
            }

            if (currentChunk.Count > 0)
            {
                string chunkName = chunkIndex == 0 ? baseName : $"{baseName}_p{chunkIndex}";
                SaveAndInstantiateCombinedChunk(parent, chunkName, currentChunk, material, layer, shadowMode, receiveShadows, staticFlags);
                created++;
            }

            return created;
        }

        private static void SaveAndInstantiateCombinedChunk(
            Transform parent,
            string chunkName,
            List<CombineInstance> combines,
            Material material,
            int layer,
            ShadowCastingMode shadowMode,
            bool receiveShadows,
            StaticEditorFlags staticFlags)
        {
            Mesh combinedMesh = new Mesh { name = chunkName };
            combinedMesh.indexFormat = IndexFormat.UInt16;
            combinedMesh.CombineMeshes(combines.ToArray(), mergeSubMeshes: true, useMatrices: true);
            combinedMesh.Optimize();

            string assetPath = $"{OptimizedModelsDir}/{chunkName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(combinedMesh, existing);
                existing.name = chunkName;
                UnityEngine.Object.DestroyImmediate(combinedMesh);
                EditorUtility.SetDirty(existing);
                combinedMesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(combinedMesh, assetPath);
            }

            GameObject go = new GameObject(chunkName);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            GameObjectUtility.SetStaticEditorFlags(go, staticFlags);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = combinedMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = shadowMode;
            mr.receiveShadows = receiveShadows;
        }

        private static int CountExistingNamedChildren(Transform parent, string prefix)
        {
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    count++;
                }
            }
            return count;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath)) return;
            string normalized = folderPath.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(normalized)) return;

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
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
            Dictionary<int, ColliderBucket> collidersByLayer,
            ref int stripeCombinedCount,
            ref int staticCombinedCount,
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

            if (isActive)
            {
                if (goName.StartsWith("Stripe_Combined_", StringComparison.Ordinal))
                {
                    stripeCombinedCount++;
                }
                else if (goName.StartsWith("StaticCombined_", StringComparison.Ordinal) && go.GetComponent<MeshFilter>() != null)
                {
                    staticCombinedCount++;
                }
            }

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

                int layer = go.layer;
                if (!collidersByLayer.TryGetValue(layer, out ColliderBucket layerBucket))
                {
                    layerBucket = new ColliderBucket { name = LayerMask.LayerToName(layer) };
                    collidersByLayer[layer] = layerBucket;
                }
                RecordCollider(layerBucket, col, colActive);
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
                    collidersByLayer,
                    ref stripeCombinedCount,
                    ref staticCombinedCount,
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

        private class LampGroupStats
        {
            public string key;
            public int total;
            public int active;
            public int inactive;
            public int within35mAll;
            public int within35mActive;
            public int boundsSamples;
            public double sumMaxY;
            public double sumCenterY;
            public int minMeshFilters = int.MaxValue;
            public int maxMeshFilters;
            public int sumMeshFilters;
            public int minMaterials = int.MaxValue;
            public int maxMaterials;
            public int sumMaterials;
            public int singleMaterialCount;
            public int multiMaterialCount;
            public readonly HashSet<string> materialNames = new HashSet<string>(StringComparer.Ordinal);
        }

        private class PrefixStats
        {
            public int total;
            public int active;
            public int inactive;
        }

        public static string AuditTask037LightingAndSceneBloat(string argsJson = null)
        {
            const string shaderPath = "Assets/Materials/Shaders/CampusStylizedLit.shader";
            const string rendererPath = "Assets/Settings/PC_Renderer.asset";

            // 1. Auditoría de CampusStylizedLit.shader y materiales StylizedFlatLit
            bool shaderExists = File.Exists(shaderPath);
            string shaderText = shaderExists ? File.ReadAllText(shaderPath) : string.Empty;
            bool hasAdditionalLights = shaderText.Contains("_ADDITIONAL_LIGHTS", StringComparison.Ordinal);
            bool hasForwardPlus = shaderText.Contains("_FORWARD_PLUS", StringComparison.Ordinal);
            bool hasGetAdditionalLightsCount = shaderText.Contains("GetAdditionalLightsCount", StringComparison.Ordinal);
            bool hasGetAdditionalLight = shaderText.Contains("GetAdditionalLight", StringComparison.Ordinal);
            bool hasUnityPerMaterialCbuffer = shaderText.Contains("CBUFFER_START(UnityPerMaterial)", StringComparison.Ordinal);

            string[] matGuids = AssetDatabase.FindAssets("t:Material");
            int stylizedFlatLitCount = 0;
            int shadowTintCount = 0;
            Vector4 minTint = new Vector4(float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue);
            Vector4 maxTint = new Vector4(float.MinValue, float.MinValue, float.MinValue, float.MinValue);
            var shadowTintSamples = new List<string>(16);

            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                if (!string.Equals(mat.shader.name, "CampusBusDriver/StylizedFlatLit", StringComparison.Ordinal)) continue;

                stylizedFlatLitCount++;
                if (mat.HasProperty("_ShadowTint"))
                {
                    Color c = mat.GetColor("_ShadowTint");
                    shadowTintCount++;
                    minTint.x = Mathf.Min(minTint.x, c.r);
                    minTint.y = Mathf.Min(minTint.y, c.g);
                    minTint.z = Mathf.Min(minTint.z, c.b);
                    minTint.w = Mathf.Min(minTint.w, c.a);
                    maxTint.x = Mathf.Max(maxTint.x, c.r);
                    maxTint.y = Mathf.Max(maxTint.y, c.g);
                    maxTint.z = Mathf.Max(maxTint.z, c.b);
                    maxTint.w = Mathf.Max(maxTint.w, c.a);

                    if (shadowTintSamples.Count < 12)
                    {
                        shadowTintSamples.Add(
                            $"{{\"name\":\"{EscapeJson(mat.name)}\",\"path\":\"{EscapeJson(path)}\"," +
                            $"\"rgba\":[{c.r.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}," +
                            $"{c.g.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}," +
                            $"{c.b.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}," +
                            $"{c.a.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}]}}");
                    }
                }
            }

            // 2. Auditoría URP (PC_RPAsset.asset y PC_Renderer.asset)
            var pcRpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
            string additionalLightsMode = "unknown";
            int maxAdditionalLightsCount = -1;
            float shadowDistance = -1f;
            int msaaSampleCount = -1;
            bool useSRPBatcher = false;

            if (pcRpAsset != null)
            {
                additionalLightsMode = pcRpAsset.additionalLightsRenderingMode.ToString();
                maxAdditionalLightsCount = pcRpAsset.maxAdditionalLightsCount;
                shadowDistance = pcRpAsset.shadowDistance;
                msaaSampleCount = pcRpAsset.msaaSampleCount;
                useSRPBatcher = pcRpAsset.useSRPBatcher;
            }

            var rendererAsset = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            string renderingModeStr = "unknown";
            int renderingModeRaw = -1;
            if (rendererAsset != null)
            {
                var so = new SerializedObject(rendererAsset);
                SerializedProperty modeProp = so.FindProperty("m_RenderingMode");
                if (modeProp != null)
                {
                    renderingModeRaw = modeProp.intValue;
                    renderingModeStr = ((RenderingMode)renderingModeRaw).ToString();
                }
            }

            // 3 y 4. Desglose de escena + Inventario de farolas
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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
            }

            try
            {
                List<Vector2> corridorPoints = CollectPlayableCorridorPoints(scene);
                Dictionary<long, List<Vector2>> corridorGrid = BuildSpatialPointGrid(corridorPoints, 35f);

                int totalGameObjects = 0;
                int activeGameObjects = 0;
                int inactiveGameObjects = 0;

                var rootCounts = new List<string>();
                var prefixMap = new Dictionary<string, PrefixStats>(StringComparer.Ordinal)
                {
                    { "StaticCombined_", new PrefixStats() },
                    { "Stripe_Combined_", new PrefixStats() },
                    { "Park_", new PrefixStats() },
                    { "Crosswalks", new PrefixStats() }
                };
                var parkRootsDetail = new List<string>();

                var lampGroups = new Dictionary<string, LampGroupStats>(StringComparer.Ordinal);
                int totalLamps = 0;
                int activeLamps = 0;
                int lampsWithin35mAll = 0;
                int lampsWithin35mActive = 0;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    GameObject root = roots[r];
                    int rTotal = 0;
                    int rActive = 0;
                    int rInactive = 0;

                    TraverseTask037GameObjects(root.transform, ref rTotal, ref rActive, ref rInactive, prefixMap);

                    totalGameObjects += rTotal;
                    activeGameObjects += rActive;
                    inactiveGameObjects += rInactive;

                    rootCounts.Add(
                        $"{{\"name\":\"{EscapeJson(root.name)}\",\"activeSelf\":{BoolStr(root.activeSelf)}," +
                        $"\"total\":{rTotal},\"active\":{rActive},\"inactive\":{rInactive}}}");

                    if (root.name.StartsWith("Park_", StringComparison.Ordinal))
                    {
                        parkRootsDetail.Add(
                            $"{{\"name\":\"{EscapeJson(root.name)}\",\"activeSelf\":{BoolStr(root.activeSelf)}," +
                            $"\"total\":{rTotal},\"active\":{rActive},\"inactive\":{rInactive}}}");
                    }

                    bool isParkStreetlightsRoot = root.name.IndexOf("Park_Streetlights", StringComparison.OrdinalIgnoreCase) >= 0;
                    TraverseTask037Lamps(
                        root.transform,
                        isParkStreetlightsRoot,
                        corridorGrid,
                        lampGroups,
                        ref totalLamps,
                        ref activeLamps,
                        ref lampsWithin35mAll,
                        ref lampsWithin35mActive);
                }

                var sb = new StringBuilder(4096);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");

                // Shader block
                sb.Append("\"shader\":{");
                sb.Append($"\"path\":\"{EscapeJson(shaderPath)}\",");
                sb.Append($"\"exists\":{BoolStr(shaderExists)},");
                sb.Append($"\"hasAdditionalLights\":{BoolStr(hasAdditionalLights)},");
                sb.Append($"\"hasForwardPlus\":{BoolStr(hasForwardPlus)},");
                sb.Append($"\"hasGetAdditionalLightsCount\":{BoolStr(hasGetAdditionalLightsCount)},");
                sb.Append($"\"hasGetAdditionalLight\":{BoolStr(hasGetAdditionalLight)},");
                sb.Append($"\"hasUnityPerMaterialCbuffer\":{BoolStr(hasUnityPerMaterialCbuffer)},");
                sb.Append($"\"stylizedFlatLitMaterialCount\":{stylizedFlatLitCount},");
                sb.Append($"\"shadowTintMaterialCount\":{shadowTintCount},");
                if (shadowTintCount > 0)
                {
                    sb.Append($"\"shadowTintMin\":[{minTint.x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{minTint.y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{minTint.z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{minTint.w.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}],");
                    sb.Append($"\"shadowTintMax\":[{maxTint.x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{maxTint.y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{maxTint.z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},{maxTint.w.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}],");
                }
                else
                {
                    sb.Append("\"shadowTintMin\":null,\"shadowTintMax\":null,");
                }
                sb.Append("\"shadowTintSamples\":[");
                for (int i = 0; i < shadowTintSamples.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(shadowTintSamples[i]);
                }
                sb.Append("]},");

                // URP block
                sb.Append("\"urp\":{");
                sb.Append($"\"rpAssetFound\":{BoolStr(pcRpAsset != null)},");
                sb.Append($"\"additionalLightsRenderingMode\":\"{EscapeJson(additionalLightsMode)}\",");
                sb.Append($"\"maxAdditionalLightsCount\":{maxAdditionalLightsCount},");
                sb.Append($"\"shadowDistance\":{shadowDistance.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
                sb.Append($"\"msaaSampleCount\":{msaaSampleCount},");
                sb.Append($"\"useSRPBatcher\":{BoolStr(useSRPBatcher)},");
                sb.Append($"\"rendererAssetFound\":{BoolStr(rendererAsset != null)},");
                sb.Append($"\"renderingMode\":\"{EscapeJson(renderingModeStr)}\",");
                sb.Append($"\"renderingModeRaw\":{renderingModeRaw}");
                sb.Append("},");

                // Scene GameObject breakdown
                sb.Append("\"sceneObjects\":{");
                sb.Append($"\"totalGameObjects\":{totalGameObjects},");
                sb.Append($"\"activeGameObjects\":{activeGameObjects},");
                sb.Append($"\"inactiveGameObjects\":{inactiveGameObjects},");
                sb.Append("\"prefixes\":{");
                bool firstPrefix = true;
                foreach (var kvp in prefixMap)
                {
                    if (!firstPrefix) sb.Append(",");
                    firstPrefix = false;
                    sb.Append($"\"{EscapeJson(kvp.Key)}\":{{\"total\":{kvp.Value.total},\"active\":{kvp.Value.active},\"inactive\":{kvp.Value.inactive}}}");
                }
                sb.Append("},");
                sb.Append("\"parkRoots\":[");
                for (int i = 0; i < parkRootsDetail.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(parkRootsDetail[i]);
                }
                sb.Append("],");
                sb.Append("\"roots\":[");
                for (int i = 0; i < rootCounts.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(rootCounts[i]);
                }
                sb.Append("]},");

                // Lamps inventory
                sb.Append("\"lamps\":{");
                sb.Append($"\"corridorAnchorCount\":{corridorPoints.Count},");
                sb.Append($"\"totalLamps\":{totalLamps},");
                sb.Append($"\"activeLamps\":{activeLamps},");
                sb.Append($"\"inactiveLamps\":{totalLamps - activeLamps},");
                sb.Append($"\"within35mAll\":{lampsWithin35mAll},");
                sb.Append($"\"within35mActive\":{lampsWithin35mActive},");
                sb.Append("\"groups\":[");
                bool firstGroup = true;
                foreach (var kvp in lampGroups)
                {
                    if (!firstGroup) sb.Append(",");
                    firstGroup = false;
                    LampGroupStats g = kvp.Value;
                    double avgMaxY = g.boundsSamples > 0 ? g.sumMaxY / g.boundsSamples : 0.0;
                    double avgCenterY = g.boundsSamples > 0 ? g.sumCenterY / g.boundsSamples : 0.0;
                    double avgMf = g.total > 0 ? (double)g.sumMeshFilters / g.total : 0.0;
                    double avgMat = g.total > 0 ? (double)g.sumMaterials / g.total : 0.0;
                    int minMf = g.minMeshFilters == int.MaxValue ? 0 : g.minMeshFilters;
                    int minMat = g.minMaterials == int.MaxValue ? 0 : g.minMaterials;

                    sb.Append("{");
                    sb.Append($"\"name\":\"{EscapeJson(g.key)}\",");
                    sb.Append($"\"total\":{g.total},");
                    sb.Append($"\"active\":{g.active},");
                    sb.Append($"\"inactive\":{g.inactive},");
                    sb.Append($"\"within35mAll\":{g.within35mAll},");
                    sb.Append($"\"within35mActive\":{g.within35mActive},");
                    sb.Append($"\"avgBoundsMaxY\":{avgMaxY.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.Append($"\"avgBoundsCenterY\":{avgCenterY.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},");
                    sb.Append($"\"meshFiltersPerLamp\":{{\"min\":{minMf},\"max\":{g.maxMeshFilters},\"avg\":{avgMf.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}}},");
                    sb.Append($"\"materialsPerLamp\":{{\"min\":{minMat},\"max\":{g.maxMaterials},\"avg\":{avgMat.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}}},");
                    sb.Append($"\"singleMaterialCount\":{g.singleMaterialCount},");
                    sb.Append($"\"multiMaterialCount\":{g.multiMaterialCount},");
                    sb.Append("\"materialNames\":[");
                    bool firstMat = true;
                    foreach (string mName in g.materialNames)
                    {
                        if (!firstMat) sb.Append(",");
                        firstMat = false;
                        sb.Append($"\"{EscapeJson(mName)}\"");
                    }
                    sb.Append("]}");
                }
                sb.Append("]}");

                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void TraverseTask037GameObjects(
            Transform tr,
            ref int total,
            ref int active,
            ref int inactive,
            Dictionary<string, PrefixStats> prefixMap)
        {
            GameObject go = tr.gameObject;
            bool isActive = go.activeInHierarchy;

            total++;
            if (isActive) active++;
            else inactive++;

            string name = go.name;
            foreach (var kvp in prefixMap)
            {
                string prefix = kvp.Key;
                bool match = prefix == "Crosswalks"
                    ? string.Equals(name, "Crosswalks", StringComparison.Ordinal) || name.StartsWith("Crosswalk", StringComparison.Ordinal)
                    : name.StartsWith(prefix, StringComparison.Ordinal);

                if (match)
                {
                    kvp.Value.total++;
                    if (isActive) kvp.Value.active++;
                    else kvp.Value.inactive++;
                }
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                TraverseTask037GameObjects(tr.GetChild(i), ref total, ref active, ref inactive, prefixMap);
            }
        }

        private static void TraverseTask037Lamps(
            Transform tr,
            bool insideParkStreetlights,
            Dictionary<long, List<Vector2>> corridorGrid,
            Dictionary<string, LampGroupStats> lampGroups,
            ref int totalLamps,
            ref int activeLamps,
            ref int lampsWithin35mAll,
            ref int lampsWithin35mActive)
        {
            GameObject go = tr.gameObject;
            string name = go.name;
            bool nowInsideParkStreetlights = insideParkStreetlights || name.IndexOf("Park_Streetlights", StringComparison.OrdinalIgnoreCase) >= 0;

            UnityEngine.Object prefabSource = PrefabUtility.GetCorrespondingObjectFromSource(go);
            string prefabName = prefabSource != null ? prefabSource.name : string.Empty;
            bool isPrefabRoot = PrefabUtility.IsAnyPrefabInstanceRoot(go);

            bool nameContainsLamp = name.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    prefabName.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0;

            bool isCombined = name.StartsWith("StaticCombined_", StringComparison.Ordinal) ||
                              name.StartsWith("Stripe_Combined_", StringComparison.Ordinal);

            bool treatAsLampUnit = false;
            if (!isCombined && name.IndexOf("Park_Streetlights", StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (nameContainsLamp && (isPrefabRoot || tr.parent == null || tr.parent.name.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    treatAsLampUnit = true;
                }
                else if (insideParkStreetlights && (isPrefabRoot || (tr.parent != null && tr.parent.name.IndexOf("Park_Streetlights", StringComparison.OrdinalIgnoreCase) >= 0)))
                {
                    treatAsLampUnit = true;
                }
            }

            if (treatAsLampUnit)
            {
                string groupKey = !string.IsNullOrEmpty(prefabName) ? prefabName : StripCloneOrIndexSuffix(name);
                if (!lampGroups.TryGetValue(groupKey, out LampGroupStats stats))
                {
                    stats = new LampGroupStats { key = groupKey };
                    lampGroups[groupKey] = stats;
                }

                bool isActive = go.activeInHierarchy;
                totalLamps++;
                stats.total++;
                if (isActive)
                {
                    activeLamps++;
                    stats.active++;
                }
                else
                {
                    stats.inactive++;
                }

                Vector2 posXZ = new Vector2(tr.position.x, tr.position.z);
                bool near35 = IsWithinDistanceXZ(posXZ, corridorGrid, 35f);
                if (near35)
                {
                    lampsWithin35mAll++;
                    stats.within35mAll++;
                    if (isActive)
                    {
                        lampsWithin35mActive++;
                        stats.within35mActive++;
                    }
                }

                MeshFilter[] meshFilters = go.GetComponentsInChildren<MeshFilter>(true);
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);

                int mfCount = meshFilters != null ? meshFilters.Length : 0;
                stats.sumMeshFilters += mfCount;
                stats.minMeshFilters = Mathf.Min(stats.minMeshFilters, mfCount);
                stats.maxMeshFilters = Mathf.Max(stats.maxMeshFilters, mfCount);

                var distinctMats = new HashSet<Material>();
                bool hasBounds = false;
                Bounds combinedBounds = default;

                if (renderers != null)
                {
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Renderer rend = renderers[r];
                        if (rend == null) continue;

                        Material[] mats = rend.sharedMaterials;
                        if (mats != null)
                        {
                            for (int m = 0; m < mats.Length; m++)
                            {
                                if (mats[m] != null)
                                {
                                    distinctMats.Add(mats[m]);
                                    stats.materialNames.Add(mats[m].name);
                                }
                            }
                        }

                        if (rend.enabled && rend.gameObject.activeInHierarchy)
                        {
                            if (!hasBounds)
                            {
                                combinedBounds = rend.bounds;
                                hasBounds = true;
                            }
                            else
                            {
                                combinedBounds.Encapsulate(rend.bounds);
                            }
                        }
                    }
                }

                if (!hasBounds && meshFilters != null)
                {
                    for (int f = 0; f < meshFilters.Length; f++)
                    {
                        MeshFilter mf = meshFilters[f];
                        if (mf == null || mf.sharedMesh == null) continue;
                        Bounds localBounds = mf.sharedMesh.bounds;
                        Vector3 worldCenter = mf.transform.TransformPoint(localBounds.center);
                        Vector3 worldSize = Vector3.Scale(localBounds.size, mf.transform.lossyScale);
                        worldSize = new Vector3(Mathf.Abs(worldSize.x), Mathf.Abs(worldSize.y), Mathf.Abs(worldSize.z));
                        Bounds wb = new Bounds(worldCenter, worldSize);
                        if (!hasBounds)
                        {
                            combinedBounds = wb;
                            hasBounds = true;
                        }
                        else
                        {
                            combinedBounds.Encapsulate(wb);
                        }
                    }
                }

                if (hasBounds)
                {
                    stats.boundsSamples++;
                    stats.sumMaxY += combinedBounds.max.y;
                    stats.sumCenterY += combinedBounds.center.y;
                }

                int matCount = distinctMats.Count;
                stats.sumMaterials += matCount;
                stats.minMaterials = Mathf.Min(stats.minMaterials, matCount);
                stats.maxMaterials = Mathf.Max(stats.maxMaterials, matCount);
                if (matCount <= 1) stats.singleMaterialCount++;
                else stats.multiMaterialCount++;

                return;
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                TraverseTask037Lamps(
                    tr.GetChild(i),
                    nowInsideParkStreetlights,
                    corridorGrid,
                    lampGroups,
                    ref totalLamps,
                    ref activeLamps,
                    ref lampsWithin35mAll,
                    ref lampsWithin35mActive);
            }
        }

        private static string StripCloneOrIndexSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            int idx = name.IndexOf(" (", StringComparison.Ordinal);
            if (idx > 0) return name.Substring(0, idx);
            return name;
        }

        public static string ApplyPhase3SceneBloatCleanupAndLightingSetup(string argsJson = null)
        {
            // 1. URP (Assets/Settings/PC_RPAsset.asset): m_AdditionalLightsMaxCount = 8
            var pcRpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
            int previousMaxAdditionalLights = -1;
            int updatedMaxAdditionalLights = -1;
            string additionalLightsMode = "unknown";
            bool useSrpBatcher = false;

            if (pcRpAsset != null)
            {
                previousMaxAdditionalLights = pcRpAsset.maxAdditionalLightsCount;
                var rpSo = new SerializedObject(pcRpAsset);
                SerializedProperty maxLightsProp = rpSo.FindProperty("m_AdditionalLightsPerObjectLimit") ?? rpSo.FindProperty("m_AdditionalLightsMaxCount");
                if (maxLightsProp != null)
                {
                    maxLightsProp.intValue = 8;
                }

                SerializedProperty modeProp = rpSo.FindProperty("m_AdditionalLightsRenderingMode");
                if (modeProp != null)
                {
                    modeProp.intValue = (int)LightRenderingMode.PerPixel;
                }

                SerializedProperty srpProp = rpSo.FindProperty("m_UseSRPBatcher");
                if (srpProp != null)
                {
                    srpProp.boolValue = true;
                }

                rpSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pcRpAsset);

                updatedMaxAdditionalLights = pcRpAsset.maxAdditionalLightsCount;
                additionalLightsMode = pcRpAsset.additionalLightsRenderingMode.ToString();
                useSrpBatcher = pcRpAsset.useSRPBatcher;
            }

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

            Scene previousActiveScene = SceneManager.GetActiveScene();
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(scene);
            }

            try
            {
                EnsureFolderExists(OptimizedModelsDir);

                // 2. Saneamiento de hijos inactivos redundantes
                int deletedFromCrosswalks = 0;
                int deletedFromParkRoots = 0;
                int deletedFromBrickWalls = 0;

                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    GameObject root = roots[r];
                    if (root == null || IsPhase3ProtectedRoot(root.name))
                    {
                        continue;
                    }

                    if (string.Equals(root.name, "Crosswalks", StringComparison.Ordinal))
                    {
                        deletedFromCrosswalks += PruneInactiveRedundantChildren(root.transform, onlyStripes: true);
                    }
                    else if (root.name.StartsWith("Park_", StringComparison.Ordinal))
                    {
                        deletedFromParkRoots += PruneInactiveRedundantChildren(root.transform, onlyStripes: false);
                    }
                    else if (string.Equals(root.name, "World_BrickWalls", StringComparison.Ordinal))
                    {
                        deletedFromBrickWalls += PruneInactiveRedundantChildren(root.transform, onlyStripes: false);
                    }
                }

                // 3. Sistema híbrido de farolas (StreetLightPoolController)
                Material lampEmissiveMat = CampusVisualEnvironmentFactory.EnsureStreetLampEmissiveMaterial();
                Material groundGlowMat = CampusVisualEnvironmentFactory.EnsureStreetLampGroundGlowMaterial();

                int roadSurfaceLayer = LayerMask.NameToLayer(TrafficLayerNames.RoadSurface);
                int decorSmallLayer = LayerMask.NameToLayer(TrafficLayerNames.DecorSmall);
                int groundGlowLayer = decorSmallLayer >= 0 ? decorSmallLayer : 0;
                int roadMask = roadSurfaceLayer >= 0 ? (1 << roadSurfaceLayer) : Physics.DefaultRaycastLayers;

                const float lampCorridorRadiusMeters = 30f;
                List<Vector2> corridorPoints = CollectPlayableCorridorPoints(scene);
                Dictionary<long, List<Vector2>> corridorGrid = BuildSpatialPointGrid(corridorPoints, lampCorridorRadiusMeters);

                var lampWorldPositions = new List<Vector3>(128);
                var glowCells = new Dictionary<long, List<CombineInstance>>(32);
                var tempQuadMeshes = new List<Mesh>(128);

                int lampsProcessed = 0;
                int luminaireMaterialsReplaced = 0;
                int lampsWithin30m = 0;

                roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    ProcessStreetLampsRecursive(
                        roots[r].transform,
                        lampEmissiveMat,
                        corridorGrid,
                        lampCorridorRadiusMeters,
                        roadMask,
                        lampWorldPositions,
                        glowCells,
                        tempQuadMeshes,
                        ref lampsProcessed,
                        ref luminaireMaterialsReplaced,
                        ref lampsWithin30m);
                }

                // Eliminar contenedor previo StreetLamp_GroundGlows si existe para idempotencia
                GameObject existingGlowContainer = FindRootByName(scene, "StreetLamp_GroundGlows");
                if (existingGlowContainer != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingGlowContainer);
                }

                GameObject groundGlowContainer = new GameObject("StreetLamp_GroundGlows");
                SceneManager.MoveGameObjectToScene(groundGlowContainer, scene);
                groundGlowContainer.layer = groundGlowLayer;

                int glowChunksCreated = 0;
                foreach (KeyValuePair<long, List<CombineInstance>> kvp in glowCells)
                {
                    if (kvp.Value == null || kvp.Value.Count == 0) continue;

                    int cellX = (int)(kvp.Key >> 32);
                    int cellZ = (int)(kvp.Key & 0xFFFFFFFFL);
                    string chunkName = $"StreetLampGlow_Cell_{cellX}_{cellZ}";

                    SaveAndInstantiateCombinedChunk(
                        groundGlowContainer.transform,
                        chunkName,
                        kvp.Value,
                        groundGlowMat,
                        groundGlowLayer,
                        ShadowCastingMode.Off,
                        receiveShadows: false,
                        StaticEditorFlags.BatchingStatic);
                    glowChunksCreated++;
                }

                for (int i = 0; i < tempQuadMeshes.Count; i++)
                {
                    if (tempQuadMeshes[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(tempQuadMeshes[i]);
                    }
                }
                tempQuadMeshes.Clear();

                groundGlowContainer.SetActive(false);
                EditorUtility.SetDirty(groundGlowContainer);

                GameObject busGo = FindRootByName(scene, "CampusBus");
                Transform busTransform = busGo != null ? busGo.transform : null;

                GameObject lightingGo = FindRootByName(scene, "DayNightLighting");
                if (lightingGo == null)
                {
                    lightingGo = new GameObject("DayNightLighting");
                    SceneManager.MoveGameObjectToScene(lightingGo, scene);
                }

                StreetLightPoolController streetLightPool = lightingGo.GetComponentInChildren<StreetLightPoolController>(true);
                if (streetLightPool == null)
                {
                    Transform poolChild = lightingGo.transform.Find("StreetLightPool");
                    GameObject poolGo = poolChild != null ? poolChild.gameObject : new GameObject("StreetLightPool");
                    if (poolChild == null)
                    {
                        poolGo.transform.SetParent(lightingGo.transform, false);
                    }
                    streetLightPool = poolGo.AddComponent<StreetLightPoolController>();
                }

                streetLightPool.ConfigureSerializedForEditor(
                    lampWorldPositions.ToArray(),
                    busTransform,
                    lampEmissiveMat,
                    groundGlowMat,
                    groundGlowContainer);
                streetLightPool.EnsurePoolCreated();
                streetLightPool.SetNightFactor(0f);
                EditorUtility.SetDirty(streetLightPool);

                DayNightLightingController dayNight = lightingGo.GetComponent<DayNightLightingController>();
                if (dayNight != null)
                {
                    var dnSo = new SerializedObject(dayNight);
                    dnSo.FindProperty("_streetLightPool").objectReferenceValue = streetLightPool;
                    dnSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(dayNight);
                }

                // 4. Actualizar BusHeadlightsController en CampusBus
                bool headlightsUpdated = false;
                if (busGo != null)
                {
                    BusHeadlightsController headlights = busGo.GetComponent<BusHeadlightsController>();
                    if (headlights != null)
                    {
                        headlights.EnsureHeadlightsCreated();
                        headlights.SetNightFactor(0f);
                        EditorUtility.SetDirty(headlights);
                        if (headlights.LeftSpotLight != null) EditorUtility.SetDirty(headlights.LeftSpotLight);
                        if (headlights.RightSpotLight != null) EditorUtility.SetDirty(headlights.RightSpotLight);
                        headlightsUpdated = true;
                    }
                }

                // 5. Re-hornear Occlusion Culling con Ref_Trafico inactivo
                GameObject refTrafico = FindRootByName(scene, "Ref_Trafico");
                bool refTraficoDeactivated = false;
                if (refTrafico != null && refTrafico.activeSelf)
                {
                    refTrafico.SetActive(false);
                    EditorUtility.SetDirty(refTrafico);
                    refTraficoDeactivated = true;
                }

                SceneManager.SetActiveScene(scene);
                int umbraDataSize = StaticOcclusionCulling.umbraDataSize;
                bool hasOcclusionAsset = File.Exists("Assets/Scenes/CaceresCampusIntegrated/OcclusionCullingData.asset");
                bool occlusionComputed = umbraDataSize > 0 || hasOcclusionAsset;

                EditorSceneManager.MarkSceneDirty(scene);
                bool sceneSaved = EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                var sb = new StringBuilder(1024);
                sb.Append("{");
                sb.Append("\"status\":\"ok\",");
                sb.Append($"\"sceneSaved\":{BoolStr(sceneSaved)},");
                sb.Append($"\"previousMaxAdditionalLights\":{previousMaxAdditionalLights},");
                sb.Append($"\"updatedMaxAdditionalLights\":{updatedMaxAdditionalLights},");
                sb.Append($"\"additionalLightsMode\":\"{EscapeJson(additionalLightsMode)}\",");
                sb.Append($"\"useSRPBatcher\":{BoolStr(useSrpBatcher)},");
                sb.Append($"\"deletedFromCrosswalks\":{deletedFromCrosswalks},");
                sb.Append($"\"deletedFromParkRoots\":{deletedFromParkRoots},");
                sb.Append($"\"deletedFromBrickWalls\":{deletedFromBrickWalls},");
                sb.Append($"\"totalDeletedInactive\":{deletedFromCrosswalks + deletedFromParkRoots + deletedFromBrickWalls},");
                sb.Append($"\"lampsProcessed\":{lampsProcessed},");
                sb.Append($"\"luminaireMaterialsReplaced\":{luminaireMaterialsReplaced},");
                sb.Append($"\"lampsWithin30m\":{lampsWithin30m},");
                sb.Append($"\"registeredLampPositions\":{lampWorldPositions.Count},");
                sb.Append($"\"glowChunksCreated\":{glowChunksCreated},");
                sb.Append($"\"headlightsUpdated\":{BoolStr(headlightsUpdated)},");
                sb.Append($"\"refTraficoDeactivated\":{BoolStr(refTraficoDeactivated)},");
                sb.Append($"\"occlusionComputed\":{BoolStr(occlusionComputed)},");
                sb.Append($"\"umbraDataSize\":{umbraDataSize}");
                sb.Append("}");
                return sb.ToString();
            }
            finally
            {
                if (openedAdditively && previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (openedAdditively && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static bool IsPhase3ProtectedRoot(string rootName)
        {
            return string.Equals(rootName, "Ref_Trafico", StringComparison.Ordinal) ||
                   string.Equals(rootName, "Canvas_HUD", StringComparison.Ordinal) ||
                   string.Equals(rootName, "Stops", StringComparison.Ordinal) ||
                   string.Equals(rootName, "NonLC_Stops", StringComparison.Ordinal) ||
                   string.Equals(rootName, "TrafficManager", StringComparison.Ordinal) ||
                   string.Equals(rootName, "CampusBus", StringComparison.Ordinal) ||
                   string.Equals(rootName, "DayNightLighting", StringComparison.Ordinal);
        }

        private static bool IsProtectedCrosswalkNode(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("CrosswalkZone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("StartCurbPoint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("EndCurbPoint", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasAnyActiveDescendantOrSelf(Transform tr)
        {
            if (tr.gameObject.activeSelf) return true;
            for (int i = 0; i < tr.childCount; i++)
            {
                if (HasAnyActiveDescendantOrSelf(tr.GetChild(i))) return true;
            }
            return false;
        }

        private static int CountHierarchyObjects(Transform tr)
        {
            int count = 1;
            for (int i = 0; i < tr.childCount; i++)
            {
                count += CountHierarchyObjects(tr.GetChild(i));
            }
            return count;
        }

        private static int PruneInactiveRedundantChildren(Transform parent, bool onlyStripes)
        {
            int deleted = 0;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                GameObject go = child.gameObject;

                if (onlyStripes)
                {
                    if (IsProtectedCrosswalkNode(go.name))
                    {
                        continue;
                    }

                    if (!go.activeSelf &&
                        go.name.StartsWith("Stripe_", StringComparison.Ordinal) &&
                        !go.name.StartsWith("Stripe_Combined_", StringComparison.Ordinal) &&
                        go.GetComponent<MeshRenderer>() != null &&
                        !HasAnyActiveDescendantOrSelf(child))
                    {
                        deleted += CountHierarchyObjects(child);
                        UnityEngine.Object.DestroyImmediate(go);
                        continue;
                    }

                    deleted += PruneInactiveRedundantChildren(child, onlyStripes: true);
                }
                else
                {
                    if (!go.activeSelf &&
                        !HasAnyActiveDescendantOrSelf(child) &&
                        go.GetComponentInChildren<MeshRenderer>(true) != null)
                    {
                        deleted += CountHierarchyObjects(child);
                        UnityEngine.Object.DestroyImmediate(go);
                        continue;
                    }

                    deleted += PruneInactiveRedundantChildren(child, onlyStripes: false);
                }
            }

            return deleted;
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && string.Equals(roots[i].name, name, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }
            return null;
        }

        private static void ProcessStreetLampsRecursive(
            Transform tr,
            Material lampEmissiveMat,
            Dictionary<long, List<Vector2>> corridorGrid,
            float corridorRadiusMeters,
            int roadMask,
            List<Vector3> lampWorldPositions,
            Dictionary<long, List<CombineInstance>> glowCells,
            List<Mesh> tempQuadMeshes,
            ref int lampsProcessed,
            ref int luminaireMaterialsReplaced,
            ref int lampsWithin30m)
        {
            GameObject go = tr.gameObject;
            string cleanName = StripCloneOrIndexSuffix(go.name);
            bool isLampNode =
                cleanName.StartsWith("Park-Lamp7", StringComparison.OrdinalIgnoreCase) &&
                (cleanName.Length == "Park-Lamp7".Length || cleanName["Park-Lamp7".Length] == '_') ||
                cleanName.StartsWith("Park-Lamp2", StringComparison.OrdinalIgnoreCase) &&
                (cleanName.Length == "Park-Lamp2".Length || cleanName["Park-Lamp2".Length] == '_');

            if (isLampNode)
            {
                if (!go.activeInHierarchy)
                {
                    return;
                }

                lampsProcessed++;

                MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
                bool hasBounds = false;
                Bounds combinedBounds = default;

                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null) continue;

                    Material[] mats = mr.sharedMaterials;
                    bool matChanged = false;
                    if (mats != null)
                    {
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Material mat = mats[m];
                            if (mat == null) continue;
                            if (mat.name.IndexOf("Full_White", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                mat == lampEmissiveMat)
                            {
                                if (mats[m] != lampEmissiveMat)
                                {
                                    mats[m] = lampEmissiveMat;
                                    matChanged = true;
                                    luminaireMaterialsReplaced++;
                                }
                            }
                        }

                        if (matChanged)
                        {
                            mr.sharedMaterials = mats;
                            EditorUtility.SetDirty(mr);
                        }
                    }

                    if (mr.enabled && mr.gameObject.activeInHierarchy)
                    {
                        if (!hasBounds)
                        {
                            combinedBounds = mr.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            combinedBounds.Encapsulate(mr.bounds);
                        }
                    }
                }

                if (!hasBounds)
                {
                    return;
                }

                Vector2 posXZ = new Vector2(combinedBounds.center.x, combinedBounds.center.z);
                if (IsWithinDistanceXZ(posXZ, corridorGrid, corridorRadiusMeters))
                {
                    lampsWithin30m++;

                    Vector3 luminairePos = new Vector3(
                        combinedBounds.center.x,
                        combinedBounds.max.y - 0.35f,
                        combinedBounds.center.z);
                    lampWorldPositions.Add(luminairePos);

                    float groundY = combinedBounds.min.y;
                    Vector3 rayOrigin = new Vector3(combinedBounds.center.x, combinedBounds.min.y + 2.0f, combinedBounds.center.z);
                    if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 8.0f, roadMask, QueryTriggerInteraction.Ignore))
                    {
                        groundY = hit.point.y;
                    }

                    Vector3 glowCenter = new Vector3(combinedBounds.center.x, groundY + 0.04f, combinedBounds.center.z);
                    Mesh quadMesh = CreateHorizontalQuadMesh(10f, 10f);
                    tempQuadMeshes.Add(quadMesh);

                    int cellX = Mathf.FloorToInt(glowCenter.x / SpatialCombineCellSizeMeters);
                    int cellZ = Mathf.FloorToInt(glowCenter.z / SpatialCombineCellSizeMeters);
                    long cellKey = (((long)cellX) << 32) | (uint)cellZ;
                    if (!glowCells.TryGetValue(cellKey, out List<CombineInstance> list))
                    {
                        list = new List<CombineInstance>(16);
                        glowCells[cellKey] = list;
                    }

                    list.Add(new CombineInstance
                    {
                        mesh = quadMesh,
                        transform = Matrix4x4.TRS(glowCenter, Quaternion.identity, Vector3.one)
                    });
                }

                return;
            }

            for (int i = 0; i < tr.childCount; i++)
            {
                ProcessStreetLampsRecursive(
                    tr.GetChild(i),
                    lampEmissiveMat,
                    corridorGrid,
                    corridorRadiusMeters,
                    roadMask,
                    lampWorldPositions,
                    glowCells,
                    tempQuadMeshes,
                    ref lampsProcessed,
                    ref luminaireMaterialsReplaced,
                    ref lampsWithin30m);
            }
        }

        private static Mesh CreateHorizontalQuadMesh(float width, float depth)
        {
            float hx = width * 0.5f;
            float hz = depth * 0.5f;
            Mesh mesh = new Mesh { name = "StreetLampGroundGlowQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(hx, 0f, -hz),
                new Vector3(hx, 0f, hz),
                new Vector3(-hx, 0f, hz)
            };
            mesh.normals = new[]
            {
                Vector3.up,
                Vector3.up,
                Vector3.up,
                Vector3.up
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return mesh;
        }
    }
}
