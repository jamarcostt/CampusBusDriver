using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Runtime.Traffic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Traffic
{
    /// <summary>
    /// Herramienta de Editor para validar Ref_Trafico y compilar la red vial en CaceresCampusIntegrated.unity.
    /// </summary>
    public static class TrafficNetworkCompilerTool
    {
        public const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        public const string NetworkAssetPath = "Assets/Data/Traffic/CaceresTrafficNetwork.asset";
        public const string RefTraficoObjectName = "Ref_Trafico";
        public const string TrafficNetworkObjectName = "TrafficNetwork";
        public const string RefMaterialsFolder = "Assets/TrafficRef";
        public const string RefIdaMaterialPath = "Assets/TrafficRef/Mat_Ref_Ida.mat";
        public const string RefVueltaMaterialPath = "Assets/TrafficRef/Mat_Ref_Vuelta.mat";
        public const string RefAfluenteMaterialPath = "Assets/TrafficRef/Mat_Ref_Afluente.mat";

        [Serializable]
        private sealed class ParsedTrajectorySummary
        {
            public string name;
            public string direction;
            public int orderNumber;
            public string zoneName;
            public int laneCount;
            public string layoutKind;
            public float speedLimitKmh;
            public int pointCount;
        }

        [Serializable]
        private sealed class DiagnosticSummary
        {
            public string severity;
            public string code;
            public string trajectoryId;
            public string message;
        }

        [Serializable]
        private sealed class ValidationReport
        {
            public string status;
            public string scenePath;
            public bool refTraficoFound;
            public bool refTraficoActive;
            public int trajectoryCount;
            public int refTraficoColliderCount;
            public int warningCount;
            public int errorCount;
            public ParsedTrajectorySummary[] trajectories;
            public DiagnosticSummary[] diagnostics;
        }

        [Serializable]
        public sealed class AfluenteSummary
        {
            public string laneId;
            public string layoutKind;
            public float speedLimitKmh;
            public string role;
            public string[] incomingFrom;
            public string[] outgoingTo;
        }

        [Serializable]
        private sealed class CompilationReport
        {
            public string status;
            public string scenePath;
            public string assetPath;
            public int trajectoryCount;
            public int laneCount;
            public int mainLaneCount;
            public int roundaboutLaneCount;
            public int afluenteLaneCount;
            public int afluenteExitSinkCount;
            public int afluenteEntrySourceCount;
            public int afluenteTransitConnectorCount;
            public int afluenteDisconnectedCount;
            public int transitionCount;
            public int branchTransitionCount;
            public int curvedTransitionCount;
            public int mainLanesWithoutIncoming;
            public int mainLanesWithoutOutgoing;
            public float totalLengthMeters;
            public int diagnosticCount;
            public int warningCount;
            public int errorCount;
            public bool refTraficoActive;
            public int refTraficoColliderCount;
            public AfluenteSummary[] afluentes;
            public DiagnosticSummary[] diagnostics;
        }

        [MenuItem("CampusBusDriver/Traffic/Validate Ref_Trafico")]
        public static void ValidateFromMenu()
        {
            string json = ValidateRefTraficoInIntegratedScene();
            Debug.Log($"[TrafficNetworkCompilerTool] Validación: {json}");
        }

        [MenuItem("CampusBusDriver/Traffic/Compile Traffic Network")]
        public static void CompileFromMenu()
        {
            string json = CompileTrafficNetworkInIntegratedScene();
            Debug.Log($"[TrafficNetworkCompilerTool] Compilación: {json}");
        }

        [MenuItem("CampusBusDriver/Traffic/Toggle Ref_Trafico Visibility")]
        public static void ToggleRefTraficoVisibility()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject refTrafico = FindObjectInScene(scene, RefTraficoObjectName);
            if (refTrafico == null)
            {
                Debug.LogWarning($"[TrafficNetworkCompilerTool] No se encontró '{RefTraficoObjectName}' en la escena activa.");
                return;
            }

            Undo.RecordObject(refTrafico, "Toggle Ref_Trafico Visibility");
            refTrafico.SetActive(!refTrafico.activeSelf);
            EditorUtility.SetDirty(refTrafico);
        }

        [MenuItem("CampusBusDriver/Traffic/Ensure Ref Materials")]
        public static void EnsureRefMaterials()
        {
            EnsureFolderExists(RefMaterialsFolder);

            bool createdAny = false;
            createdAny |= EnsureRefMaterial(RefIdaMaterialPath, new Color(0.18f, 0.55f, 1.0f, 1f));
            createdAny |= EnsureRefMaterial(RefVueltaMaterialPath, new Color(0.95f, 0.22f, 0.22f, 1f));
            createdAny |= EnsureRefMaterial(RefAfluenteMaterialPath, new Color(0.18f, 0.85f, 0.35f, 1f));

            if (createdAny)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        private static bool EnsureRefMaterial(string assetPath, Color color)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
            {
                return false;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            AssetDatabase.CreateAsset(mat, assetPath);
            return true;
        }

        /// <summary>
        /// Valida Ref_Trafico en CaceresCampusIntegrated.unity sin modificar la escena.
        /// </summary>
        public static string ValidateRefTraficoInIntegratedScene(string argsJson = null)
        {
            _ = argsJson;
            Scene scene = EnsureIntegratedSceneLoaded(out bool openedAdditively);
            try
            {
                GameObject refTrafico = FindObjectInScene(scene, RefTraficoObjectName);
                if (refTrafico == null)
                {
                    return JsonUtility.ToJson(new ValidationReport
                    {
                        status = "error",
                        scenePath = IntegratedScenePath,
                        refTraficoFound = false,
                        refTraficoActive = false,
                        trajectoryCount = 0,
                        refTraficoColliderCount = 0,
                        warningCount = 0,
                        errorCount = 1,
                        trajectories = Array.Empty<ParsedTrajectorySummary>(),
                        diagnostics = new[]
                        {
                            new DiagnosticSummary
                            {
                                severity = TrafficDiagnosticSeverity.Error.ToString(),
                                code = "TRAFFIC_REF_NOT_FOUND",
                                trajectoryId = string.Empty,
                                message = $"No se encontró '{RefTraficoObjectName}' en '{IntegratedScenePath}'."
                            }
                        }
                    }, true);
                }

                int colliderCount = refTrafico.GetComponentsInChildren<Collider>(true).Length;
                var parser = new TrafficTrajectoryNameParser();
                var diagnostics = new List<TrafficValidationDiagnostic>();
                var summaries = new List<ParsedTrajectorySummary>();

                if (colliderCount > 0)
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_REF_COLLIDERS",
                        RefTraficoObjectName,
                        $"Se detectaron {colliderCount} Colliders dentro de {RefTraficoObjectName}; serán filtrados durante el muestreo."));
                }

                Transform rootTransform = refTrafico.transform;
                for (int i = 0; i < rootTransform.childCount; i++)
                {
                    Transform trajTransform = rootTransform.GetChild(i);
                    TrafficTrajectorySpec spec = parser.Parse(trajTransform.name, diagnostics);
                    int pointCount = trajTransform.childCount;

                    if (pointCount < 2)
                    {
                        diagnostics.Add(new TrafficValidationDiagnostic(
                            TrafficDiagnosticSeverity.Warning,
                            "TRAFFIC_TRAJECTORY_FEW_POINTS",
                            trajTransform.name,
                            $"La trayectoria '{trajTransform.name}' solo tiene {pointCount} puntos hijos."));
                    }

                    summaries.Add(new ParsedTrajectorySummary
                    {
                        name = trajTransform.name,
                        direction = spec.Direction.ToString(),
                        orderNumber = spec.OrderNumber,
                        zoneName = spec.ZoneName,
                        laneCount = spec.LaneCount,
                        layoutKind = spec.LayoutKind.ToString(),
                        speedLimitKmh = spec.SpeedLimitKmh,
                        pointCount = pointCount
                    });
                }

                CountDiagnostics(diagnostics, out int warnings, out int errors);

                return JsonUtility.ToJson(new ValidationReport
                {
                    status = errors > 0 ? "error" : "success",
                    scenePath = IntegratedScenePath,
                    refTraficoFound = true,
                    refTraficoActive = refTrafico.activeSelf,
                    trajectoryCount = summaries.Count,
                    refTraficoColliderCount = colliderCount,
                    warningCount = warnings,
                    errorCount = errors,
                    trajectories = summaries.ToArray(),
                    diagnostics = ConvertDiagnostics(diagnostics)
                }, true);
            }
            finally
            {
                if (openedAdditively && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// Compila Ref_Trafico -> TrafficRoadSurfaceSampler -> TrafficNetworkCompilerCore,
        /// guarda CaceresTrafficNetwork.asset, enlaza TrafficNetworkSceneAnchor y desactiva Ref_Trafico.
        /// </summary>
        public static string CompileTrafficNetworkInIntegratedScene(string argsJson = null)
        {
            _ = argsJson;
            Scene scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, IntegratedScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            }

            GameObject refTrafico = FindObjectInScene(scene, RefTraficoObjectName);
            if (refTrafico == null)
            {
                throw new InvalidOperationException($"No se encontró '{RefTraficoObjectName}' en '{IntegratedScenePath}'.");
            }

            Physics.SyncTransforms();

            var parser = new TrafficTrajectoryNameParser();
            var sampler = new TrafficRoadSurfaceSampler();
            var compiler = new TrafficNetworkCompilerCore();
            var initialDiagnostics = new List<TrafficValidationDiagnostic>();
            var rawTrajectories = new List<TrafficRawTrajectory>();

            Transform refRoot = refTrafico.transform;
            var parsedEntries = new List<(string Name, TrafficTrajectorySpec Spec, List<TrafficPoint3> Points)>(refRoot.childCount);
            for (int i = 0; i < refRoot.childCount; i++)
            {
                Transform trajTransform = refRoot.GetChild(i);
                TrafficTrajectorySpec spec = parser.Parse(trajTransform.name, initialDiagnostics);

                var points = new List<TrafficPoint3>(trajTransform.childCount);
                for (int p = 0; p < trajTransform.childCount; p++)
                {
                    Vector3 pos = trajTransform.GetChild(p).position;
                    points.Add(new TrafficPoint3(pos.x, pos.y, pos.z));
                }

                parsedEntries.Add((trajTransform.name, spec, points));
            }

            var sampledByIndex = new TrafficRawTrajectory[parsedEntries.Count];
            var afluenteCorridors = new List<TrafficAfluenteCorridor>();
            var oppositeCorridors = new List<TrafficDirectedCorridor>();
            var preResampler = new TrafficSplineResampler();

            for (int i = 0; i < parsedEntries.Count; i++)
            {
                var entry = parsedEntries[i];
                if (entry.Spec.Direction == TrafficDirectionKind.Ida ||
                    entry.Spec.Direction == TrafficDirectionKind.Vuelta)
                {
                    IReadOnlyList<TrafficPoint3> resampled = preResampler.Resample(
                        entry.Points,
                        entry.Spec.IsClosedLoop,
                        TrafficSplineResampler.DefaultStepMeters);
                    if (resampled.Count >= 2)
                    {
                        oppositeCorridors.Add(new TrafficDirectedCorridor(
                            entry.Name,
                            entry.Spec.Direction,
                            resampled));
                    }

                    continue;
                }

                if (entry.Spec.Direction != TrafficDirectionKind.Afluente)
                {
                    continue;
                }

                TrafficRawTrajectory sampled = sampler.SampleTrajectory(
                    entry.Name,
                    entry.Spec,
                    entry.Points,
                    scene,
                    refRoot);

                sampledByIndex[i] = sampled;
                if (sampled.Points.Count > 0)
                {
                    afluenteCorridors.Add(new TrafficAfluenteCorridor(entry.Name, sampled.Points));
                }
            }

            var afluenteExclusion = new TrafficAfluenteExclusionSet(afluenteCorridors);
            var oppositeExclusion = new TrafficOppositeDirectionExclusionSet(oppositeCorridors);

            for (int i = 0; i < parsedEntries.Count; i++)
            {
                if (sampledByIndex[i] != null)
                {
                    continue;
                }

                var entry = parsedEntries[i];
                bool useExclusion = (entry.Spec.Direction == TrafficDirectionKind.Ida ||
                                     entry.Spec.Direction == TrafficDirectionKind.Vuelta) &&
                                    entry.Spec.LayoutKind != TrafficRoadLayoutKind.Manual;

                sampledByIndex[i] = sampler.SampleTrajectory(
                    entry.Name,
                    entry.Spec,
                    entry.Points,
                    scene,
                    refRoot,
                    TrafficSplineResampler.DefaultStepMeters,
                    useExclusion ? afluenteExclusion : null,
                    useExclusion ? oppositeExclusion : null);
            }

            rawTrajectories.AddRange(sampledByIndex);

            TrafficNetworkGraph graph = compiler.Compile(
                rawTrajectories,
                TrafficSplineResampler.DefaultStepMeters,
                initialDiagnostics);

            TrafficNetworkAsset asset = LoadOrCreateNetworkAsset();
            asset.ApplyFromCoreGraph(graph);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            TrafficNetworkSceneAnchor anchor = GetOrCreateSceneAnchor(scene);
            anchor.SetNetworkAsset(asset);
            anchor.InvalidateCache();
            EditorUtility.SetDirty(anchor);

            refTrafico.SetActive(false);
            EditorUtility.SetDirty(refTrafico);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            int refTraficoColliderCount = refTrafico.GetComponentsInChildren<Collider>(true).Length;

            float totalLength = 0f;
            int mainLaneCount = 0;
            int mainLanesWithoutIncoming = 0;
            int mainLanesWithoutOutgoing = 0;
            int roundaboutLaneCount = 0;
            int afluenteLaneCount = 0;
            int afluenteExitSinkCount = 0;
            int afluenteEntrySourceCount = 0;
            int afluenteTransitConnectorCount = 0;
            int afluenteDisconnectedCount = 0;
            var afluenteSummaries = new List<AfluenteSummary>();
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                totalLength += lane.TotalLengthMeters;
                switch (lane.Spec.Direction)
                {
                    case TrafficDirectionKind.Ida:
                    case TrafficDirectionKind.Vuelta:
                        mainLaneCount++;
                        if (graph.GetIncomingTransitions(lane.LaneId).Count == 0)
                        {
                            mainLanesWithoutIncoming++;
                        }
                        if (graph.GetOutgoingTransitions(lane.LaneId).Count == 0)
                        {
                            mainLanesWithoutOutgoing++;
                        }
                        break;
                    case TrafficDirectionKind.Rotonda:
                        roundaboutLaneCount++;
                        break;
                    case TrafficDirectionKind.Afluente:
                        afluenteLaneCount++;
                        TrafficLaneRole role = graph.GetLaneRole(lane.LaneId);
                        switch (role)
                        {
                            case TrafficLaneRole.AfluenteExitSink:
                                afluenteExitSinkCount++;
                                break;
                            case TrafficLaneRole.AfluenteEntrySource:
                                afluenteEntrySourceCount++;
                                break;
                            case TrafficLaneRole.AfluenteTransitConnector:
                                afluenteTransitConnectorCount++;
                                break;
                            case TrafficLaneRole.AfluenteDisconnected:
                                afluenteDisconnectedCount++;
                                break;
                        }

                        afluenteSummaries.Add(new AfluenteSummary
                        {
                            laneId = lane.LaneId,
                            layoutKind = lane.Spec.LayoutKind.ToString(),
                            speedLimitKmh = lane.Spec.SpeedLimitKmh,
                            role = role.ToString(),
                            incomingFrom = ExtractTransitionLaneIds(graph.GetIncomingTransitions(lane.LaneId), useFromLaneId: true),
                            outgoingTo = ExtractTransitionLaneIds(graph.GetOutgoingTransitions(lane.LaneId), useFromLaneId: false)
                        });
                        break;
                }
            }

            int branchTransitionCount = 0;
            int curvedTransitionCount = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (tr.Kind == TrafficTransitionKind.BranchExit || tr.Kind == TrafficTransitionKind.BranchEntry)
                {
                    branchTransitionCount++;
                }
                if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count >= 2)
                {
                    curvedTransitionCount++;
                }
            }

            return JsonUtility.ToJson(new CompilationReport
            {
                status = graph.ErrorCount > 0 ? "error" : "success",
                scenePath = IntegratedScenePath,
                assetPath = NetworkAssetPath,
                trajectoryCount = rawTrajectories.Count,
                laneCount = graph.Lanes.Count,
                mainLaneCount = mainLaneCount,
                roundaboutLaneCount = roundaboutLaneCount,
                afluenteLaneCount = afluenteLaneCount,
                afluenteExitSinkCount = afluenteExitSinkCount,
                afluenteEntrySourceCount = afluenteEntrySourceCount,
                afluenteTransitConnectorCount = afluenteTransitConnectorCount,
                afluenteDisconnectedCount = afluenteDisconnectedCount,
                transitionCount = graph.Transitions.Count,
                branchTransitionCount = branchTransitionCount,
                curvedTransitionCount = curvedTransitionCount,
                mainLanesWithoutIncoming = mainLanesWithoutIncoming,
                mainLanesWithoutOutgoing = mainLanesWithoutOutgoing,
                totalLengthMeters = totalLength,
                diagnosticCount = graph.Diagnostics.Count,
                warningCount = graph.WarningCount,
                errorCount = graph.ErrorCount,
                refTraficoActive = refTrafico.activeSelf,
                refTraficoColliderCount = refTraficoColliderCount,
                afluentes = afluenteSummaries.ToArray(),
                diagnostics = ConvertDiagnostics(graph.Diagnostics)
            }, true);
        }

        private static Scene EnsureIntegratedSceneLoaded(out bool openedAdditively)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && string.Equals(activeScene.path, IntegratedScenePath, StringComparison.OrdinalIgnoreCase))
            {
                openedAdditively = false;
                return activeScene;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.IsValid() && string.Equals(loaded.path, IntegratedScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    openedAdditively = false;
                    return loaded;
                }
            }

            openedAdditively = true;
            return EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Additive);
        }

        private static GameObject FindObjectInScene(Scene scene, string objectName)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject found = FindRecursive(roots[i].transform, objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static GameObject FindRecursive(Transform current, string targetName)
        {
            if (string.Equals(current.name, targetName, StringComparison.Ordinal))
            {
                return current.gameObject;
            }

            for (int i = 0; i < current.childCount; i++)
            {
                GameObject found = FindRecursive(current.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static TrafficNetworkAsset LoadOrCreateNetworkAsset()
        {
            EnsureFolderExists("Assets/Data");
            EnsureFolderExists("Assets/Data/Traffic");

            TrafficNetworkAsset existing = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(NetworkAssetPath);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            AssetDatabase.CreateAsset(created, NetworkAssetPath);
            return created;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int lastSlash = folderPath.LastIndexOf('/');
            if (lastSlash <= 0)
            {
                return;
            }

            string parent = folderPath.Substring(0, lastSlash);
            string name = folderPath.Substring(lastSlash + 1);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static TrafficNetworkSceneAnchor GetOrCreateSceneAnchor(Scene scene)
        {
            GameObject existingGo = FindObjectInScene(scene, TrafficNetworkObjectName);
            if (existingGo != null)
            {
                TrafficNetworkSceneAnchor existingAnchor = existingGo.GetComponent<TrafficNetworkSceneAnchor>();
                if (existingAnchor == null)
                {
                    existingAnchor = existingGo.AddComponent<TrafficNetworkSceneAnchor>();
                }
                return existingAnchor;
            }

            var anchorGo = new GameObject(TrafficNetworkObjectName);
            SceneManager.MoveGameObjectToScene(anchorGo, scene);
            return anchorGo.AddComponent<TrafficNetworkSceneAnchor>();
        }

        private static void CountDiagnostics(
            IReadOnlyList<TrafficValidationDiagnostic> diagnostics,
            out int warnings,
            out int errors)
        {
            warnings = 0;
            errors = 0;
            for (int i = 0; i < diagnostics.Count; i++)
            {
                if (diagnostics[i].Severity == TrafficDiagnosticSeverity.Warning) warnings++;
                else if (diagnostics[i].Severity == TrafficDiagnosticSeverity.Error) errors++;
            }
        }

        private static string[] ExtractTransitionLaneIds(
            IReadOnlyList<TrafficLaneTransition> transitions,
            bool useFromLaneId)
        {
            if (transitions == null || transitions.Count == 0)
            {
                return Array.Empty<string>();
            }

            var ids = new string[transitions.Count];
            for (int i = 0; i < transitions.Count; i++)
            {
                ids[i] = useFromLaneId ? transitions[i].FromLaneId : transitions[i].ToLaneId;
            }
            return ids;
        }

        private static DiagnosticSummary[] ConvertDiagnostics(IReadOnlyList<TrafficValidationDiagnostic> diagnostics)
        {
            var result = new DiagnosticSummary[diagnostics.Count];
            for (int i = 0; i < diagnostics.Count; i++)
            {
                TrafficValidationDiagnostic d = diagnostics[i];
                result[i] = new DiagnosticSummary
                {
                    severity = d.Severity.ToString(),
                    code = d.Code,
                    trajectoryId = d.TrajectoryId,
                    message = d.Message
                };
            }
            return result;
        }

        public static string AuditSpecificJunctionsInIntegratedScene(string argsJson = null)
        {
            Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, IntegratedScenePath, StringComparison.OrdinalIgnoreCase))
            {
                if (Application.isPlaying)
                {
                    return $"{{\"status\":\"error\",\"message\":\"Unity está en Play Mode con otra escena ({scene.path}).\"}}";
                }
                scene = EditorSceneManager.OpenScene(IntegratedScenePath, OpenSceneMode.Single);
            }
            GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
            if (refTrafico == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se encontró Ref_Trafico.\"}";
            }

            var sb = new System.Text.StringBuilder();
            string[] prefixes =
            {
                "Ida_01", "Rotonda_02", "Afluente_01A", "Afluente_01D", "Afluente_01F", "Afluente_01J",
                "Afluente_02D", "Afluente_02E", "Ida_03", "Ida_06", "Ida_07B", "Ida_07C",
                "Ida_16", "Rotonda_17", "Ida_18",
                "Rotonda_21", "Vuelta_22", "Rotonda_19", "Vuelta_23", "Vuelta_24", "Afluente_09",
                "Rotonda_10", "Vuelta_28", "Vuelta_30"
            };

            var rawPointsByName = new Dictionary<string, List<TrafficPoint3>>(StringComparer.OrdinalIgnoreCase);
            var parser = new TrafficTrajectoryNameParser();
            sb.AppendLine("=== TRAJECTORIES IN REF_TRAFICO ===");
            for (int i = 0; i < refTrafico.transform.childCount; i++)
            {
                Transform child = refTrafico.transform.GetChild(i);
                var pts = new List<TrafficPoint3>();
                for (int j = 0; j < child.childCount; j++)
                {
                    Vector3 p = child.GetChild(j).position;
                    pts.Add(new TrafficPoint3(p.x, p.y, p.z));
                }
                rawPointsByName[child.name] = pts;

                bool match = false;
                for (int pIdx = 0; pIdx < prefixes.Length; pIdx++)
                {
                    if (child.name.StartsWith(prefixes[pIdx], StringComparison.OrdinalIgnoreCase))
                    {
                        match = true;
                        break;
                    }
                }

                // Check self-reversals in raw points
                int selfReversals = 0;
                for (int k = 1; k + 1 < pts.Count; k++)
                {
                    TrafficPoint3 d1 = (pts[k] - pts[k - 1]).NormalizedXZ();
                    TrafficPoint3 d2 = (pts[k + 1] - pts[k]).NormalizedXZ();
                    if (d1.LengthXZ > 0.1f && d2.LengthXZ > 0.1f && TrafficPoint3.DotXZ(d1, d2) < -0.5f)
                    {
                        selfReversals++;
                    }
                }

                if (match || selfReversals > 0)
                {
                    TrafficTrajectorySpec spec = parser.Parse(child.name, new List<TrafficValidationDiagnostic>());
                    TrafficPoint3 startP = pts.Count > 0 ? pts[0] : default;
                    TrafficPoint3 endP = pts.Count > 0 ? pts[pts.Count - 1] : default;
                    TrafficPoint3 startFwd = pts.Count > 1 ? (pts[1] - pts[0]).NormalizedXZ() : default;
                    TrafficPoint3 endFwd = pts.Count > 1 ? (pts[pts.Count - 1] - pts[pts.Count - 2]).NormalizedXZ() : default;
                    sb.AppendLine($"  {child.name} | pts={pts.Count} | layout={spec.LayoutKind} | lanes={spec.LaneCount} | spd={spec.SpeedLimitKmh} | rev={selfReversals} | start=({startP.X:F1},{startP.Z:F1}) fwd=({startFwd.X:F2},{startFwd.Z:F2}) | end=({endP.X:F1},{endP.Z:F1}) fwd=({endFwd.X:F2},{endFwd.Z:F2})");
                }
            }

            TrafficNetworkAsset asset = LoadOrCreateNetworkAsset();
            TrafficNetworkGraph graph = asset.ToCoreGraph();
            sb.AppendLine("=== CURRENT GRAPH TRANSITIONS FOR KEY TRAJECTORIES ===");
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                for (int pIdx = 0; pIdx < prefixes.Length; pIdx++)
                {
                    if (lane.TrajectoryId.StartsWith(prefixes[pIdx], StringComparison.OrdinalIgnoreCase))
                    {
                        string inc = string.Join(", ", ExtractTransitionLaneIds(graph.GetIncomingTransitions(lane.LaneId), true));
                        string outg = string.Join(", ", ExtractTransitionLaneIds(graph.GetOutgoingTransitions(lane.LaneId), false));
                        float w0 = lane.Samples.Count > 0 ? lane.Samples[0].LaneWidthMeters : 0f;
                        sb.AppendLine($"  {lane.LaneId} | len={lane.TotalLengthMeters:F1}m w0={w0:F2}m | in=[{inc}] | out=[{outg}]");
                        break;
                    }
                }
            }

            string[][] pairs =
            {
                new[] { "Ida_07B", "Ida_07C" },
                new[] { "Vuelta_30", "Vuelta_30B" },
                new[] { "Vuelta_30B", "Vuelta_30C" },
                new[] { "Rotonda_21", "Vuelta_22" },
                new[] { "Vuelta_22", "Rotonda_19" },
                new[] { "Rotonda_10", "Vuelta_28" },
                new[] { "Rotonda_02", "Afluente_01A" },
                new[] { "Afluente_01J", "Ida_03" },
                new[] { "Ida_03", "Afluente_01J" },
                new[] { "Afluente_01J", "Rotonda_02" },
                new[] { "Rotonda_02", "Afluente_01J" },
                new[] { "Ida_16", "Ida_18" },
                new[] { "Ida_16", "Rotonda_17" },
                new[] { "Rotonda_17", "Ida_18" },
                new[] { "Vuelta_23", "Vuelta_24" },
                new[] { "Vuelta_23", "Afluente_09" },
                new[] { "Afluente_09", "Vuelta_23" }
            };
            sb.AppendLine("=== RAW END-TO-START / ROUNDABOUT DISTANCES ===");
            foreach (string[] pair in pairs)
            {
                string aName = FindFirstKeyByPrefix(rawPointsByName.Keys, pair[0]);
                string bName = FindFirstKeyByPrefix(rawPointsByName.Keys, pair[1]);
                if (aName != null && bName != null && rawPointsByName[aName].Count >= 2 && rawPointsByName[bName].Count >= 2)
                {
                    List<TrafficPoint3> pa = rawPointsByName[aName];
                    List<TrafficPoint3> pb = rawPointsByName[bName];
                    float minDist = MinDistanceBetweenPolylinesXZ(pa, pb);
                    float endToStart = TrafficPoint3.DistanceXZ(pa[pa.Count - 1], pb[0]);
                    float startToMinB = MinDistancePointToPolylineXZ(pa[0], pb);
                    float endToMinB = MinDistancePointToPolylineXZ(pa[pa.Count - 1], pb);
                    TrafficPoint3 fA = (pa[pa.Count - 1] - pa[pa.Count - 2]).NormalizedXZ();
                    TrafficPoint3 fB = (pb[1] - pb[0]).NormalizedXZ();
                    float dot = TrafficPoint3.DotXZ(fA, fB);
                    sb.AppendLine($"  {aName} -> {bName} | endToStart={endToStart:F2}m | startToMinB={startToMinB:F2}m | endToMinB={endToMinB:F2}m | minAny={minDist:F2}m | dot={dot:F2}");
                }
            }

            // Specific audit: Ida_16 -> Ida_18 direct transition check
            sb.AppendLine("=== SPECIFIC CHECK: IDA_16 -> IDA_18 DIRECT TRANSITION ===");
            bool hasDirectIda16ToIda18 = false;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (tr.FromLaneId.StartsWith("Ida_16", StringComparison.OrdinalIgnoreCase) &&
                    tr.ToLaneId.StartsWith("Ida_18", StringComparison.OrdinalIgnoreCase))
                {
                    hasDirectIda16ToIda18 = true;
                    sb.AppendLine($"  DIRECT: {tr.FromLaneId} -> {tr.ToLaneId} | kind={tr.Kind} | dist={tr.DistanceMeters:F2}m | curveLen={tr.CurveLengthMeters:F2}m | dot={tr.AlignmentDotXZ:F2}");
                }
            }
            if (!hasDirectIda16ToIda18)
            {
                sb.AppendLine("  NO direct transition Ida_16* -> Ida_18* in current graph.");
            }

            // Specific audit: Vuelta_23 end vs Vuelta_24 start & Afluente_09 start (left/right relative to Vuelta_23 end ForwardXZ)
            sb.AppendLine("=== SPECIFIC CHECK: VUELTA_23 END -> VUELTA_24 / AFLUENTE_09 LATERAL ===");
            string v23Name = FindFirstKeyByPrefix(rawPointsByName.Keys, "Vuelta_23");
            string v24Name = FindFirstKeyByPrefix(rawPointsByName.Keys, "Vuelta_24");
            string af09Name = FindFirstKeyByPrefix(rawPointsByName.Keys, "Afluente_09");
            if (v23Name != null && rawPointsByName[v23Name].Count >= 2)
            {
                List<TrafficPoint3> pv23 = rawPointsByName[v23Name];
                TrafficPoint3 v23End = pv23[pv23.Count - 1];
                TrafficPoint3 v23EndFwd = (pv23[pv23.Count - 1] - pv23[pv23.Count - 2]).NormalizedXZ();
                TrafficPoint3 v23EndRight = v23EndFwd.RightXZ();
                sb.AppendLine($"  {v23Name} end=({v23End.X:F2},{v23End.Z:F2}) endFwd=({v23EndFwd.X:F3},{v23EndFwd.Z:F3}) endRight=({v23EndRight.X:F3},{v23EndRight.Z:F3})");

                AppendLateralTarget(sb, "Vuelta_24", v24Name, rawPointsByName, v23End, v23EndFwd, v23EndRight);
                AppendLateralTarget(sb, "Afluente_09", af09Name, rawPointsByName, v23End, v23EndFwd, v23EndRight);
            }

            // Specific audit: All 2c (TotalLanesInTrajectory >= 2) trajectories with lane disparity in CaceresTrafficNetwork.asset
            sb.AppendLine("=== 2C+ TRAJECTORIES WITH LANE DISPARITY IN CURRENT ASSET ===");
            var lanesByTraj = new Dictionary<string, List<TrafficLaneDefinition>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (lane.TotalLanesInTrajectory < 2) continue;
                if (!lanesByTraj.TryGetValue(lane.TrajectoryId, out List<TrafficLaneDefinition> list))
                {
                    list = new List<TrafficLaneDefinition>();
                    lanesByTraj[lane.TrajectoryId] = list;
                }
                list.Add(lane);
            }

            int disparityCount = 0;
            foreach (KeyValuePair<string, List<TrafficLaneDefinition>> kvp in lanesByTraj)
            {
                List<TrafficLaneDefinition> lanes = kvp.Value;
                if (lanes.Count < 2) continue;
                int minIn = int.MaxValue, maxIn = int.MinValue;
                int minOut = int.MaxValue, maxOut = int.MinValue;
                for (int i = 0; i < lanes.Count; i++)
                {
                    int inCount = graph.GetIncomingTransitions(lanes[i].LaneId).Count;
                    int outCount = graph.GetOutgoingTransitions(lanes[i].LaneId).Count;
                    if (inCount < minIn) minIn = inCount;
                    if (inCount > maxIn) maxIn = inCount;
                    if (outCount < minOut) minOut = outCount;
                    if (outCount > maxOut) maxOut = outCount;
                }

                if (minIn != maxIn || minOut != maxOut)
                {
                    disparityCount++;
                    sb.AppendLine($"  DISPARITY [{kvp.Key}] (lanes={lanes.Count}, in={minIn}..{maxIn}, out={minOut}..{maxOut}):");
                    for (int i = 0; i < lanes.Count; i++)
                    {
                        TrafficLaneDefinition l = lanes[i];
                        string inc = string.Join(", ", ExtractTransitionLaneIds(graph.GetIncomingTransitions(l.LaneId), true));
                        string outg = string.Join(", ", ExtractTransitionLaneIds(graph.GetOutgoingTransitions(l.LaneId), false));
                        sb.AppendLine($"    {l.LaneId} (idx={l.LaneIndex}) | in=[{inc}] | out=[{outg}]");
                    }
                }
            }
            sb.AppendLine($"  Total 2c+ trajectories with disparity: {disparityCount} / {lanesByTraj.Count}");

            return sb.ToString();
        }

        private static string FindFirstKeyByPrefix(IEnumerable<string> keys, string prefix)
        {
            foreach (string k in keys)
            {
                if (k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return k;
                }
            }
            return null;
        }

        private static float MinDistanceBetweenPolylinesXZ(List<TrafficPoint3> pa, List<TrafficPoint3> pb)
        {
            float minDist = float.MaxValue;
            for (int ia = 0; ia < pa.Count; ia++)
            {
                for (int ib = 0; ib < pb.Count; ib++)
                {
                    minDist = Mathf.Min(minDist, TrafficPoint3.DistanceXZ(pa[ia], pb[ib]));
                }
            }
            return minDist;
        }

        private static float MinDistancePointToPolylineXZ(TrafficPoint3 pt, List<TrafficPoint3> poly)
        {
            float minDist = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                minDist = Mathf.Min(minDist, TrafficPoint3.DistanceXZ(pt, poly[i]));
            }
            return minDist;
        }

        private static void AppendLateralTarget(
            System.Text.StringBuilder sb,
            string label,
            string key,
            Dictionary<string, List<TrafficPoint3>> rawPointsByName,
            TrafficPoint3 originPos,
            TrafficPoint3 originFwd,
            TrafficPoint3 originRight)
        {
            if (key == null || !rawPointsByName.TryGetValue(key, out List<TrafficPoint3> pts) || pts.Count < 2)
            {
                sb.AppendLine($"  {label}: NOT FOUND");
                return;
            }
            TrafficPoint3 startP = pts[0];
            TrafficPoint3 endP = pts[pts.Count - 1];
            TrafficPoint3 startFwd = (pts[1] - pts[0]).NormalizedXZ();
            TrafficPoint3 toStart = startP - originPos;
            float distStart = TrafficPoint3.DistanceXZ(originPos, startP);
            float lateralStart = TrafficPoint3.DotXZ(toStart, originRight);
            float forwardStart = TrafficPoint3.DotXZ(toStart, originFwd);
            float dotHeading = TrafficPoint3.DotXZ(originFwd, startFwd);
            string side = lateralStart >= 0f ? "RIGHT" : "LEFT";
            sb.AppendLine($"  {key} start=({startP.X:F2},{startP.Z:F2}) startFwd=({startFwd.X:F3},{startFwd.Z:F3}) | distFromV23End={distStart:F2}m | lateral={lateralStart:F2}m ({side}) | fwdProj={forwardStart:F2}m | headingDot={dotHeading:F3} | end=({endP.X:F2},{endP.Z:F2})");
        }

        public static string AuditTask024JunctionsInIntegratedScene(string argsJson = null)
        {
            TrafficNetworkAsset asset = LoadOrCreateNetworkAsset();
            if (asset == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se pudo cargar CaceresTrafficNetwork.asset.\"}";
            }

            TrafficNetworkGraph graph = asset.ToCoreGraph();
            var sb = new System.Text.StringBuilder();

            // 1. Rotonda_02 -> Ida_03 (L0 y L1)
            sb.AppendLine("=== 1. ROTONDA_02 -> IDA_03 ===");
            int r02Count = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!tr.FromLaneId.StartsWith("Rotonda_02", StringComparison.OrdinalIgnoreCase) ||
                    !tr.ToLaneId.StartsWith("Ida_03", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                r02Count++;
                graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane);
                graph.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition toLane);

                string connStartStr = "N/A";
                string connEndStr = "N/A";
                string latStr = "N/A";
                if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count > 0)
                {
                    TrafficPoint3 cStart = tr.ConnectorSamples[0].Position;
                    TrafficPoint3 cEnd = tr.ConnectorSamples[tr.ConnectorSamples.Count - 1].Position;
                    connStartStr = $"({cStart.X:F2},{cStart.Y:F2},{cStart.Z:F2})";
                    connEndStr = $"({cEnd.X:F2},{cEnd.Y:F2},{cEnd.Z:F2})";
                    if (fromLane != null && tr.FromSampleIndex >= 0 && tr.FromSampleIndex < fromLane.Samples.Count)
                    {
                        TrafficLaneSample ringPt = fromLane.Samples[tr.FromSampleIndex];
                        TrafficPoint3 delta = cStart - ringPt.Position;
                        float lat = TrafficPoint3.DotXZ(delta, ringPt.ForwardXZ.RightXZ());
                        float distXZ = TrafficPoint3.DistanceXZ(cStart, ringPt.Position);
                        latStr = $"lat={lat:F3}m distXZ={distXZ:F3}m (ringIdx={tr.FromSampleIndex} ringPos=({ringPt.Position.X:F2},{ringPt.Position.Z:F2}))";
                    }
                }

                EstimateMaxCurvatureXZ(tr.ConnectorSamples, out float maxCurv, out float minRadius, out float maxAngleDeg);
                string radStr = float.IsInfinity(minRadius) ? "inf" : $"{minRadius:F2}m";
                int sampleCount = tr.ConnectorSamples != null ? tr.ConnectorSamples.Count : 0;
                sb.AppendLine($"  {tr.FromLaneId}[{tr.FromSampleIndex}] -> {tr.ToLaneId}[{tr.ToSampleIndex}] | kind={tr.Kind} | curveLen={tr.CurveLengthMeters:F2}m | directDist={tr.DistanceMeters:F2}m | dot={tr.AlignmentDotXZ:F3} | samples={sampleCount} | maxCurv={maxCurv:F4} rad/m (minR={radStr}, maxSegAngle={maxAngleDeg:F2}deg)");
                sb.AppendLine($"    connStart={connStartStr} | connEnd={connEndStr} | {latStr}");
            }
            if (r02Count == 0)
            {
                sb.AppendLine("  (none)");
            }

            // 2. Ida_03 -> Ida_04
            sb.AppendLine("=== 2. IDA_03 -> IDA_04 ===");
            AppendLaneSpeedSummary(sb, graph, "Ida_03");
            AppendLaneSpeedSummary(sb, graph, "Ida_04");
            int i03To04Count = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!tr.FromLaneId.StartsWith("Ida_03", StringComparison.OrdinalIgnoreCase) ||
                    !tr.ToLaneId.StartsWith("Ida_04", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                i03To04Count++;
                EstimateMaxCurvatureXZ(tr.ConnectorSamples, out float maxCurv, out float minRadius, out float maxAngleDeg);
                string radStr = float.IsInfinity(minRadius) ? "inf" : $"{minRadius:F2}m";
                int sampleCount = tr.ConnectorSamples != null ? tr.ConnectorSamples.Count : 0;
                sb.AppendLine($"  {tr.FromLaneId}[{tr.FromSampleIndex}] -> {tr.ToLaneId}[{tr.ToSampleIndex}] | kind={tr.Kind} | curveLen={tr.CurveLengthMeters:F2}m | directDist={tr.DistanceMeters:F2}m | dot={tr.AlignmentDotXZ:F3} | samples={sampleCount} | maxCurv={maxCurv:F4} rad/m (minR={radStr}, maxSegAngle={maxAngleDeg:F2}deg)");
            }
            if (i03To04Count == 0)
            {
                sb.AppendLine("  (none)");
            }

            // 3. Ida_03 -> Afluente_02E & all BranchExit of Ida_03
            sb.AppendLine("=== 3. IDA_03 BRANCH_EXIT & AFLUENTE_02E ===");
            var ida03Branches = new List<TrafficLaneTransition>();
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!tr.FromLaneId.StartsWith("Ida_03", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (tr.Kind == TrafficTransitionKind.BranchExit ||
                    tr.ToLaneId.StartsWith("Afluente_02E", StringComparison.OrdinalIgnoreCase))
                {
                    ida03Branches.Add(tr);
                }
            }
            ida03Branches.Sort((a, b) =>
            {
                int cmp = a.FromSampleIndex.CompareTo(b.FromSampleIndex);
                if (cmp != 0) return cmp;
                cmp = string.Compare(a.FromLaneId, b.FromLaneId, StringComparison.OrdinalIgnoreCase);
                return cmp != 0 ? cmp : string.Compare(a.ToLaneId, b.ToLaneId, StringComparison.OrdinalIgnoreCase);
            });

            if (ida03Branches.Count == 0)
            {
                sb.AppendLine("  (none)");
            }
            else
            {
                for (int i = 0; i < ida03Branches.Count; i++)
                {
                    TrafficLaneTransition tr = ida03Branches[i];
                    graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane);
                    float distFromStart = 0f;
                    float distToEnd = 0f;
                    if (fromLane != null && tr.FromSampleIndex >= 0 && tr.FromSampleIndex < fromLane.Samples.Count)
                    {
                        distFromStart = fromLane.Samples[tr.FromSampleIndex].DistanceAlongLaneMeters;
                        distToEnd = fromLane.TotalLengthMeters - distFromStart;
                    }
                    TrafficLaneRole destRole = graph.GetLaneRole(tr.ToLaneId);
                    sb.AppendLine($"  {tr.FromLaneId} | fromIdx={tr.FromSampleIndex} | distFromStart={distFromStart:F2}m | distToEnd={distToEnd:F2}m | -> {tr.ToLaneId}[{tr.ToSampleIndex}] | kind={tr.Kind} | destRole={destRole} | curveLen={tr.CurveLengthMeters:F2}m | dot={tr.AlignmentDotXZ:F3}");
                }
            }

            // 4. Vuelta_30* + Afluente_15A + Afluente_15B
            sb.AppendLine("=== 4. VUELTA_30* + AFLUENTE_15A + AFLUENTE_15B ===");
            var v30RelatedLanes = new List<TrafficLaneDefinition>();
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (IsVuelta30Group(lane.LaneId))
                {
                    v30RelatedLanes.Add(lane);
                    TrafficPoint3 pStart = lane.Samples.Count > 0 ? lane.Samples[0].Position : default;
                    TrafficPoint3 pEnd = lane.Samples.Count > 0 ? lane.Samples[lane.Samples.Count - 1].Position : default;
                    sb.AppendLine($"  LANE {lane.LaneId} | role={graph.GetLaneRole(lane.LaneId)} | len={lane.TotalLengthMeters:F2}m | samples={lane.Samples.Count} | start=({pStart.X:F2},{pStart.Z:F2}) | end=({pEnd.X:F2},{pEnd.Z:F2})");
                }
            }

            sb.AppendLine("  --- Transitions ---");
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!IsVuelta30Group(tr.FromLaneId) && !IsVuelta30Group(tr.ToLaneId))
                {
                    continue;
                }

                string fromDistInfo = FormatSampleDistanceInfo(graph, tr.FromLaneId, tr.FromSampleIndex);
                string toDistInfo = FormatSampleDistanceInfo(graph, tr.ToLaneId, tr.ToSampleIndex);
                TrafficLaneRole fromRole = graph.GetLaneRole(tr.FromLaneId);
                TrafficLaneRole toRole = graph.GetLaneRole(tr.ToLaneId);
                sb.AppendLine($"  {tr.FromLaneId} ({fromRole}) [{tr.FromSampleIndex}: {fromDistInfo}] -> {tr.ToLaneId} ({toRole}) [{tr.ToSampleIndex}: {toDistInfo}] | kind={tr.Kind} | directDist={tr.DistanceMeters:F2}m | curveLen={tr.CurveLengthMeters:F2}m | dot={tr.AlignmentDotXZ:F3}");
            }

            sb.AppendLine("  --- Mouth Distances ---");
            AppendMouthDistances(sb, v30RelatedLanes);

            return sb.ToString();
        }

        private static bool IsVuelta30Group(string id)
        {
            return id.StartsWith("Vuelta_30", StringComparison.OrdinalIgnoreCase) ||
                   id.StartsWith("Afluente_15A", StringComparison.OrdinalIgnoreCase) ||
                   id.StartsWith("Afluente_15B", StringComparison.OrdinalIgnoreCase);
        }

        private static string FormatSampleDistanceInfo(TrafficNetworkGraph graph, string laneId, int sampleIndex)
        {
            if (!graph.TryGetLane(laneId, out TrafficLaneDefinition lane) ||
                sampleIndex < 0 ||
                sampleIndex >= lane.Samples.Count)
            {
                return "N/A";
            }

            float fromStart = lane.Samples[sampleIndex].DistanceAlongLaneMeters;
            float toEnd = lane.TotalLengthMeters - fromStart;
            return $"s={fromStart:F2}m, toEnd={toEnd:F2}m";
        }

        private static void AppendLaneSpeedSummary(System.Text.StringBuilder sb, TrafficNetworkGraph graph, string prefix)
        {
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (!lane.LaneId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                float s0 = lane.Samples.Count > 0 ? lane.Samples[0].SpeedLimitKmh : 0f;
                sb.AppendLine($"  LANE {lane.LaneId} | specSpd={lane.Spec.SpeedLimitKmh:F1} km/h | sample0Spd={s0:F1} km/h | len={lane.TotalLengthMeters:F2}m | samples={lane.Samples.Count}");
            }
        }

        private static void EstimateMaxCurvatureXZ(
            IReadOnlyList<TrafficLaneSample> samples,
            out float maxCurvatureRadPerMeter,
            out float minRadiusMeters,
            out float maxSegAngleDeg)
        {
            maxCurvatureRadPerMeter = 0f;
            maxSegAngleDeg = 0f;
            if (samples == null || samples.Count < 3)
            {
                minRadiusMeters = float.PositiveInfinity;
                return;
            }

            for (int i = 1; i + 1 < samples.Count; i++)
            {
                TrafficPoint3 v1 = samples[i].Position - samples[i - 1].Position;
                TrafficPoint3 v2 = samples[i + 1].Position - samples[i].Position;
                float len1 = v1.LengthXZ;
                float len2 = v2.LengthXZ;
                if (len1 < 1e-4f || len2 < 1e-4f)
                {
                    continue;
                }

                TrafficPoint3 d1 = v1.NormalizedXZ();
                TrafficPoint3 d2 = v2.NormalizedXZ();
                float dot = Mathf.Clamp(TrafficPoint3.DotXZ(d1, d2), -1f, 1f);
                float angleRad = Mathf.Acos(dot);
                float ds = 0.5f * (len1 + len2);
                if (ds > 1e-4f)
                {
                    float curv = angleRad / ds;
                    if (curv > maxCurvatureRadPerMeter)
                    {
                        maxCurvatureRadPerMeter = curv;
                    }
                }

                float angleDeg = angleRad * Mathf.Rad2Deg;
                if (angleDeg > maxSegAngleDeg)
                {
                    maxSegAngleDeg = angleDeg;
                }
            }

            minRadiusMeters = maxCurvatureRadPerMeter > 1e-4f
                ? 1f / maxCurvatureRadPerMeter
                : float.PositiveInfinity;
        }

        private static void AppendMouthDistances(System.Text.StringBuilder sb, List<TrafficLaneDefinition> lanes)
        {
            for (int i = 0; i < lanes.Count; i++)
            {
                for (int j = i + 1; j < lanes.Count; j++)
                {
                    TrafficLaneDefinition a = lanes[i];
                    TrafficLaneDefinition b = lanes[j];
                    if (a.Samples.Count == 0 || b.Samples.Count == 0)
                    {
                        continue;
                    }

                    bool isAfluentePair =
                        (a.LaneId.StartsWith("Afluente_15", StringComparison.OrdinalIgnoreCase) &&
                         b.LaneId.StartsWith("Afluente_15", StringComparison.OrdinalIgnoreCase)) ||
                        (a.LaneId.StartsWith("Afluente_15", StringComparison.OrdinalIgnoreCase) !=
                         b.LaneId.StartsWith("Afluente_15", StringComparison.OrdinalIgnoreCase));
                    if (!isAfluentePair)
                    {
                        continue;
                    }

                    TrafficPoint3 aStart = a.Samples[0].Position;
                    TrafficPoint3 aEnd = a.Samples[a.Samples.Count - 1].Position;
                    TrafficPoint3 bStart = b.Samples[0].Position;
                    TrafficPoint3 bEnd = b.Samples[b.Samples.Count - 1].Position;
                    float ss = TrafficPoint3.DistanceXZ(aStart, bStart);
                    float se = TrafficPoint3.DistanceXZ(aStart, bEnd);
                    float es = TrafficPoint3.DistanceXZ(aEnd, bStart);
                    float ee = TrafficPoint3.DistanceXZ(aEnd, bEnd);
                    sb.AppendLine($"  {a.LaneId} <-> {b.LaneId} | start-start={ss:F2}m | start-end={se:F2}m | end-start={es:F2}m | end-end={ee:F2}m");
                }
            }
        }

        public static string AuditAllTransitionsAndGeometryInIntegratedScene()
        {
            TrafficNetworkAsset asset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(NetworkAssetPath);
            if (asset == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se pudo cargar CaceresTrafficNetwork.asset.\"}";
            }

            TrafficNetworkGraph graph = asset.ToCoreGraph();
            var sb = new System.Text.StringBuilder();

            var tightCurvature = new List<string>();
            var kinksOrVerticalJumps = new List<string>();
            var shortRamps = new List<string>();

            int totalTransitions = graph.Transitions.Count;
            int nonLoopTransitions = 0;

            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (tr.Kind == TrafficTransitionKind.RoundaboutLoop)
                {
                    continue;
                }

                nonLoopTransitions++;
                ComputeTransitionMetrics(
                    graph,
                    tr,
                    out float minRadius,
                    out float maxAngleDeg,
                    out float maxAbsDeltaY,
                    out float lateralShift);

                if (minRadius < 5.5f)
                {
                    string radStr = float.IsInfinity(minRadius) ? "inf" : $"{minRadius:F2}m";
                    tightCurvature.Add($"  {tr.FromLaneId} -> {tr.ToLaneId} ({tr.Kind}) | curveLen={tr.CurveLengthMeters:F2}m | minRadius={radStr} | maxSegAngle={maxAngleDeg:F2}deg");
                }

                if (maxAngleDeg > 25f || maxAbsDeltaY > 0.35f)
                {
                    int sampleCount = tr.ConnectorSamples != null ? tr.ConnectorSamples.Count : 0;
                    kinksOrVerticalJumps.Add($"  {tr.FromLaneId} -> {tr.ToLaneId} ({tr.Kind}) | maxSegAngle={maxAngleDeg:F2}deg | maxAbsDeltaY={maxAbsDeltaY:F3}m | curveLen={tr.CurveLengthMeters:F2}m | samples={sampleCount}");
                }

                if (tr.Kind == TrafficTransitionKind.Merge || tr.Kind == TrafficTransitionKind.Split)
                {
                    float minRequiredLen = Mathf.Max(10f, lateralShift * 4.5f);
                    if (tr.CurveLengthMeters < minRequiredLen)
                    {
                        shortRamps.Add($"  {tr.FromLaneId} -> {tr.ToLaneId} ({tr.Kind}) | curveLen={tr.CurveLengthMeters:F2}m | lateralShift={lateralShift:F2}m | requiredMinLen={minRequiredLen:F2}m");
                    }
                }
            }

            sb.AppendLine("=== AUDIT GLOBAL DE GEOMETRIA Y ENLACES (CaceresTrafficNetwork.asset) ===");
            sb.AppendLine($"Lanes: {graph.Lanes.Count} | Transitions total: {totalTransitions} | Non-loop: {nonLoopTransitions}");
            sb.AppendLine($"Anomalias: tightCurvature(<5.5m)={tightCurvature.Count} | kinks(>25deg)/verticalJumps(>0.35m)={kinksOrVerticalJumps.Count} | shortMergeSplitRamps={shortRamps.Count}");
            sb.AppendLine();

            sb.AppendLine($"=== 1. CURVATURA CERRADA (minRadius < 5.5 m) [{tightCurvature.Count}] ===");
            AppendLinesOrNone(sb, tightCurvature);
            sb.AppendLine();

            sb.AppendLine($"=== 2. QUIEBROS ANGULARES (> 25 deg) O SALTOS VERTICALES (maxAbsDeltaY > 0.35 m) [{kinksOrVerticalJumps.Count}] ===");
            AppendLinesOrNone(sb, kinksOrVerticalJumps);
            sb.AppendLine();

            sb.AppendLine($"=== 3. RAMPAS MERGE/SPLIT CORTAS (< max(10m, lateralShift*4.5)) [{shortRamps.Count}] ===");
            AppendLinesOrNone(sb, shortRamps);
            sb.AppendLine();

            sb.AppendLine("=== 4. FICHAS DETALLADAS DE CRUCES CRITICOS ===");

            AppendCriticalPairCard(sb, graph, "4.1 Rotonda_02 -> Ida_03 (L0 y L1)", "Rotonda_02", "Ida_03");
            AppendCriticalPairCard(sb, graph, "4.2 Ida_03 -> Ida_04", "Ida_03", "Ida_04");
            AppendCriticalPairCard(sb, graph, "4.3 Ida_03 -> Afluente_02E", "Ida_03", "Afluente_02E");

            sb.AppendLine("--- 4.4 Vuelta_23 -> Vuelta_24 / Afluente_09 ---");
            AppendLanePrefixInfo(sb, graph, "Vuelta_23");
            AppendLanePrefixInfo(sb, graph, "Vuelta_24");
            AppendLanePrefixInfo(sb, graph, "Afluente_09");
            AppendTransitionsMatching(sb, graph, tr =>
                tr.FromLaneId.StartsWith("Vuelta_23", StringComparison.OrdinalIgnoreCase) &&
                (tr.ToLaneId.StartsWith("Vuelta_24", StringComparison.OrdinalIgnoreCase) ||
                 tr.ToLaneId.StartsWith("Afluente_09", StringComparison.OrdinalIgnoreCase)));
            sb.AppendLine();

            sb.AppendLine("--- 4.5 Vuelta_30* + Afluente_15A/15B ---");
            AppendLaneGroupInfo(sb, graph, id => IsVuelta30Group(id));
            AppendTransitionsMatching(sb, graph, tr =>
                IsVuelta30Group(tr.FromLaneId) || IsVuelta30Group(tr.ToLaneId));
            sb.AppendLine();

            sb.AppendLine("--- 4.6 Vuelta_27 -> Afluente_11 -> Rotonda_10 ---");
            AppendLanePrefixInfo(sb, graph, "Vuelta_27");
            AppendLanePrefixInfo(sb, graph, "Afluente_11");
            AppendLanePrefixInfo(sb, graph, "Rotonda_10");
            AppendTransitionsMatching(sb, graph, tr =>
                (tr.FromLaneId.StartsWith("Vuelta_27", StringComparison.OrdinalIgnoreCase) &&
                 (tr.ToLaneId.StartsWith("Afluente_11", StringComparison.OrdinalIgnoreCase) ||
                  tr.ToLaneId.StartsWith("Rotonda_10", StringComparison.OrdinalIgnoreCase))) ||
                (tr.FromLaneId.StartsWith("Afluente_11", StringComparison.OrdinalIgnoreCase) &&
                 tr.ToLaneId.StartsWith("Rotonda_10", StringComparison.OrdinalIgnoreCase)) ||
                (tr.FromLaneId.StartsWith("Vuelta_27", StringComparison.OrdinalIgnoreCase) &&
                 tr.ToLaneId.StartsWith("Vuelta_28", StringComparison.OrdinalIgnoreCase)));
            sb.AppendLine();

            sb.AppendLine("--- 4.7 RotondaCampus1 (Rotonda_15 / Rotonda_17 / Rotonda_19 / *Campus1*) ---");
            var campus1LaneIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (IsCampus1RoundaboutLane(lane))
                {
                    campus1LaneIds.Add(lane.LaneId);
                    AppendSingleLaneInfo(sb, graph, lane);
                }
            }
            if (campus1LaneIds.Count == 0)
            {
                sb.AppendLine("  (no matching lanes)");
            }
            AppendTransitionsMatching(sb, graph, tr =>
                tr.Kind != TrafficTransitionKind.RoundaboutLoop &&
                (campus1LaneIds.Contains(tr.FromLaneId) || campus1LaneIds.Contains(tr.ToLaneId)));

            return sb.ToString();
        }

        private static bool IsCampus1RoundaboutLane(TrafficLaneDefinition lane)
        {
            if (lane == null)
            {
                return false;
            }

            string id = lane.LaneId ?? string.Empty;
            string zone = lane.Spec != null ? (lane.Spec.ZoneName ?? string.Empty) : string.Empty;
            string raw = lane.Spec != null ? (lane.Spec.RawName ?? string.Empty) : string.Empty;

            return id.StartsWith("Rotonda_15", StringComparison.OrdinalIgnoreCase) ||
                   id.StartsWith("Rotonda_17", StringComparison.OrdinalIgnoreCase) ||
                   id.StartsWith("Rotonda_19", StringComparison.OrdinalIgnoreCase) ||
                   id.IndexOf("Campus1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   zone.IndexOf("Campus1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   raw.IndexOf("Campus1", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ComputeTransitionMetrics(
            TrafficNetworkGraph graph,
            TrafficLaneTransition tr,
            out float minRadius,
            out float maxAngleDeg,
            out float maxAbsDeltaY,
            out float lateralShift)
        {
            EstimateMaxCurvatureXZ(tr.ConnectorSamples, out _, out minRadius, out maxAngleDeg);

            maxAbsDeltaY = 0f;
            if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count > 1)
            {
                for (int k = 1; k < tr.ConnectorSamples.Count; k++)
                {
                    float dy = Mathf.Abs(tr.ConnectorSamples[k].Position.Y - tr.ConnectorSamples[k - 1].Position.Y);
                    if (dy > maxAbsDeltaY)
                    {
                        maxAbsDeltaY = dy;
                    }
                }
            }

            lateralShift = 0f;
            bool hasOrigin = graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane) &&
                             tr.FromSampleIndex >= 0 &&
                             tr.FromSampleIndex < fromLane.Samples.Count;
            bool hasDest = graph.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition toLane) &&
                           tr.ToSampleIndex >= 0 &&
                           tr.ToSampleIndex < toLane.Samples.Count;

            if (hasOrigin && hasDest)
            {
                TrafficLaneSample origin = fromLane.Samples[tr.FromSampleIndex];
                TrafficLaneSample dest = toLane.Samples[tr.ToSampleIndex];
                TrafficPoint3 delta = dest.Position - origin.Position;
                lateralShift = Mathf.Abs(TrafficPoint3.DotXZ(delta, origin.ForwardXZ.RightXZ()));
            }
            else if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count >= 2)
            {
                TrafficLaneSample origin = tr.ConnectorSamples[0];
                TrafficLaneSample dest = tr.ConnectorSamples[tr.ConnectorSamples.Count - 1];
                TrafficPoint3 delta = dest.Position - origin.Position;
                lateralShift = Mathf.Abs(TrafficPoint3.DotXZ(delta, origin.ForwardXZ.RightXZ()));
            }
        }

        private static void AppendLinesOrNone(System.Text.StringBuilder sb, List<string> lines)
        {
            if (lines.Count == 0)
            {
                sb.AppendLine("  (none)");
                return;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                sb.AppendLine(lines[i]);
            }
        }

        private static void AppendCriticalPairCard(
            System.Text.StringBuilder sb,
            TrafficNetworkGraph graph,
            string title,
            string fromPrefix,
            string toPrefix)
        {
            sb.AppendLine($"--- {title} ---");
            AppendLanePrefixInfo(sb, graph, fromPrefix);
            AppendLanePrefixInfo(sb, graph, toPrefix);
            AppendTransitionsMatching(sb, graph, tr =>
                tr.FromLaneId.StartsWith(fromPrefix, StringComparison.OrdinalIgnoreCase) &&
                tr.ToLaneId.StartsWith(toPrefix, StringComparison.OrdinalIgnoreCase));
            sb.AppendLine();
        }

        private static void AppendLanePrefixInfo(System.Text.StringBuilder sb, TrafficNetworkGraph graph, string prefix)
        {
            AppendLaneGroupInfo(sb, graph, id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        private static void AppendLaneGroupInfo(System.Text.StringBuilder sb, TrafficNetworkGraph graph, Func<string, bool> predicate)
        {
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (predicate(lane.LaneId))
                {
                    AppendSingleLaneInfo(sb, graph, lane);
                }
            }
        }

        private static void AppendSingleLaneInfo(System.Text.StringBuilder sb, TrafficNetworkGraph graph, TrafficLaneDefinition lane)
        {
            TrafficPoint3 pStart = lane.Samples.Count > 0 ? lane.Samples[0].Position : default;
            TrafficPoint3 pEnd = lane.Samples.Count > 0 ? lane.Samples[lane.Samples.Count - 1].Position : default;
            string zone = lane.Spec != null ? lane.Spec.ZoneName : string.Empty;
            float speed = lane.Spec != null ? lane.Spec.SpeedLimitKmh : 0f;
            sb.AppendLine($"  LANE {lane.LaneId} | zone={zone} | role={graph.GetLaneRole(lane.LaneId)} | spd={speed:F0}km/h | len={lane.TotalLengthMeters:F2}m | samples={lane.Samples.Count} | start=({pStart.X:F2},{pStart.Y:F2},{pStart.Z:F2}) | end=({pEnd.X:F2},{pEnd.Y:F2},{pEnd.Z:F2})");
        }

        private static void AppendTransitionsMatching(
            System.Text.StringBuilder sb,
            TrafficNetworkGraph graph,
            Func<TrafficLaneTransition, bool> predicate)
        {
            int count = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!predicate(tr))
                {
                    continue;
                }

                count++;
                ComputeTransitionMetrics(
                    graph,
                    tr,
                    out float minRadius,
                    out float maxAngleDeg,
                    out float maxAbsDeltaY,
                    out float lateralShift);

                string radStr = float.IsInfinity(minRadius) ? "inf" : $"{minRadius:F2}m";
                int sampleCount = tr.ConnectorSamples != null ? tr.ConnectorSamples.Count : 0;
                string fromDistInfo = FormatSampleDistanceInfo(graph, tr.FromLaneId, tr.FromSampleIndex);
                string toDistInfo = FormatSampleDistanceInfo(graph, tr.ToLaneId, tr.ToSampleIndex);
                sb.AppendLine($"  TR {tr.FromLaneId}[{tr.FromSampleIndex}: {fromDistInfo}] -> {tr.ToLaneId}[{tr.ToSampleIndex}: {toDistInfo}] | kind={tr.Kind} | curveLen={tr.CurveLengthMeters:F2}m | directDist={tr.DistanceMeters:F2}m | dot={tr.AlignmentDotXZ:F3} | latShift={lateralShift:F2}m | minR={radStr} | maxAngle={maxAngleDeg:F2}deg | maxDY={maxAbsDeltaY:F3}m | samples={sampleCount}");
            }

            if (count == 0)
            {
                sb.AppendLine("  (no matching transitions)");
            }
        }

        public static string AuditTask027HotspotsInIntegratedScene()
        {
            TrafficNetworkAsset asset = AssetDatabase.LoadAssetAtPath<TrafficNetworkAsset>(NetworkAssetPath);
            if (asset == null)
            {
                return "{\"status\":\"error\",\"message\":\"No se pudo cargar CaceresTrafficNetwork.asset.\"}";
            }

            TrafficNetworkGraph graph = asset.ToCoreGraph();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== AUDIT HOTSPOTS ===");
            sb.AppendLine();

            // 1. TrafficLaneDefinition cuyo TrajectoryId contenga Vuelta_27
            sb.AppendLine("--- 1. LANES (TrajectoryId contains 'Vuelta_27') ---");
            int vuelta27LaneCount = 0;
            for (int i = 0; i < graph.Lanes.Count; i++)
            {
                TrafficLaneDefinition lane = graph.Lanes[i];
                if (lane.TrajectoryId.IndexOf("Vuelta_27", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    vuelta27LaneCount++;
                    sb.AppendLine($"  LaneId={lane.LaneId} | TrajectoryId={lane.TrajectoryId} | LaneIndex={lane.LaneIndex} | TotalLengthMeters={lane.TotalLengthMeters:F4} | Samples.Count={lane.Samples.Count}");
                }
            }
            if (vuelta27LaneCount == 0)
            {
                sb.AppendLine("  (none)");
            }
            sb.AppendLine();

            // 2. Transiciones entrantes hacia Vuelta_27*
            sb.AppendLine("--- 2. INCOMING TRANSITIONS TO Vuelta_27* ---");
            var incomingToVuelta27ByTargetLane = new Dictionary<string, List<(string FromLaneId, int ToSampleIndex, float LandingDist)>>(StringComparer.OrdinalIgnoreCase);
            int incomingCount = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!tr.ToLaneId.StartsWith("Vuelta_27", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                incomingCount++;
                float landingDist = float.NaN;
                if (graph.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition toLane) &&
                    tr.ToSampleIndex >= 0 &&
                    tr.ToSampleIndex < toLane.Samples.Count)
                {
                    landingDist = toLane.Samples[tr.ToSampleIndex].DistanceAlongLaneMeters;
                }

                if (!incomingToVuelta27ByTargetLane.TryGetValue(tr.ToLaneId, out var list))
                {
                    list = new List<(string, int, float)>();
                    incomingToVuelta27ByTargetLane[tr.ToLaneId] = list;
                }
                list.Add((tr.FromLaneId, tr.ToSampleIndex, landingDist));

                string landingStr = float.IsNaN(landingDist) ? "N/A" : $"{landingDist:F4}m";
                sb.AppendLine($"  FromLaneId={tr.FromLaneId} -> ToLaneId={tr.ToLaneId} | Kind={tr.Kind} | FromSampleIndex={tr.FromSampleIndex} | ToSampleIndex={tr.ToSampleIndex} | landingDist={landingStr}");
            }
            if (incomingCount == 0)
            {
                sb.AppendLine("  (none)");
            }
            sb.AppendLine();

            // 3. Transicion BranchExit hacia Afluente_11*
            sb.AppendLine("--- 3. BRANCHEXIT TRANSITIONS TO Afluente_11* ---");
            int branchExitCount = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (tr.Kind != TrafficTransitionKind.BranchExit ||
                    !tr.ToLaneId.StartsWith("Afluente_11", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                branchExitCount++;
                float trigDist = float.NaN;
                if (graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane) &&
                    tr.FromSampleIndex >= 0 &&
                    tr.FromSampleIndex < fromLane.Samples.Count)
                {
                    trigDist = fromLane.Samples[tr.FromSampleIndex].DistanceAlongLaneMeters;
                }

                string trigStr = float.IsNaN(trigDist) ? "N/A" : $"{trigDist:F4}m";
                sb.AppendLine($"  FromLaneId={tr.FromLaneId} | FromSampleIndex={tr.FromSampleIndex} | trigDist={trigStr} | ToLaneId={tr.ToLaneId}");

                if (incomingToVuelta27ByTargetLane.TryGetValue(tr.FromLaneId, out var incomingList) && incomingList.Count > 0)
                {
                    for (int j = 0; j < incomingList.Count; j++)
                    {
                        var inc = incomingList[j];
                        string diffStr = (!float.IsNaN(trigDist) && !float.IsNaN(inc.LandingDist))
                            ? $"{(trigDist - inc.LandingDist):F4}m"
                            : "N/A";
                        string landStr = float.IsNaN(inc.LandingDist) ? "N/A" : $"{inc.LandingDist:F4}m";
                        sb.AppendLine($"    vs incoming {inc.FromLaneId} -> {tr.FromLaneId}[ToSampleIndex={inc.ToSampleIndex}, landingDist={landStr}]: trigDist - landingDist = {diffStr}");
                    }
                }
                else
                {
                    sb.AppendLine($"    (no incoming transitions found into {tr.FromLaneId})");
                }
            }
            if (branchExitCount == 0)
            {
                sb.AppendLine("  (none)");
            }
            sb.AppendLine();

            // 4. Valores serializados de TrafficSimulationManager en CaceresCampusIntegrated.unity
            sb.AppendLine("--- 4. TrafficSimulationManager SERIALIZED VALUES (CaceresCampusIntegrated.unity) ---");
            bool openedAdditively = false;
            Scene scene = default;
            try
            {
                scene = EnsureIntegratedSceneLoaded(out openedAdditively);
                TrafficSimulationManager manager = null;
                if (scene.IsValid())
                {
                    GameObject[] roots = scene.GetRootGameObjects();
                    for (int i = 0; i < roots.Length && manager == null; i++)
                    {
                        manager = roots[i].GetComponentInChildren<TrafficSimulationManager>(true);
                    }
                }

                if (manager == null)
                {
                    sb.AppendLine("  ERROR: TrafficSimulationManager not found in CaceresCampusIntegrated.unity");
                }
                else
                {
                    var so = new SerializedObject(manager);
                    SerializedProperty propAfluente = so.FindProperty("_afluenteTransitConnectorProbability");
                    SerializedProperty propOppositeSpawn = so.FindProperty("_oppositeDirectionSpawnProbability");
                    SerializedProperty propOppositeMax = so.FindProperty("_maxOppositeDirectionShare");

                    string vAfluente = propAfluente != null ? propAfluente.floatValue.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "MISSING";
                    string vOppSpawn = propOppositeSpawn != null ? propOppositeSpawn.floatValue.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "MISSING";
                    string vOppMax = propOppositeMax != null ? propOppositeMax.floatValue.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "MISSING";

                    sb.AppendLine($"  GameObject={manager.gameObject.name}");
                    sb.AppendLine($"  _afluenteTransitConnectorProbability = {vAfluente}");
                    sb.AppendLine($"  _oppositeDirectionSpawnProbability = {vOppSpawn}");
                    sb.AppendLine($"  _maxOppositeDirectionShare = {vOppMax}");
                }
            }
            finally
            {
                if (openedAdditively && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            sb.AppendLine();

            // 5. Transiciones salientes de Vuelta_23*
            sb.AppendLine("--- 5. OUTGOING TRANSITIONS FROM Vuelta_23* ---");
            int outgoingV23Count = 0;
            for (int i = 0; i < graph.Transitions.Count; i++)
            {
                TrafficLaneTransition tr = graph.Transitions[i];
                if (!tr.FromLaneId.StartsWith("Vuelta_23", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                outgoingV23Count++;
                sb.AppendLine($"  FromLaneId={tr.FromLaneId} -> ToLaneId={tr.ToLaneId} | Kind={tr.Kind} | FromSampleIndex={tr.FromSampleIndex} | ToSampleIndex={tr.ToSampleIndex}");
            }
            if (outgoingV23Count == 0)
            {
                sb.AppendLine("  (none)");
            }

            return sb.ToString();
        }
    }
}
