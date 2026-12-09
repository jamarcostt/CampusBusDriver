using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Runtime.Traffic;
using UnityEditor;
using UnityEngine;

namespace CampusBusDriver.Editor.Traffic
{
    /// <summary>
    /// Inspector personalizado y overlay de Scene View para TrafficNetworkSceneAnchor.
    /// </summary>
    [CustomEditor(typeof(TrafficNetworkSceneAnchor))]
    public sealed class TrafficNetworkSceneAnchorEditor : UnityEditor.Editor
    {
        private SerializedProperty _networkAssetProp;
        private SerializedProperty _showLanesProp;
        private SerializedProperty _showAfluentesProp;
        private SerializedProperty _showWidthsProp;
        private SerializedProperty _showArrowsProp;
        private SerializedProperty _showTransitionsProp;
        private SerializedProperty _showTransitionNodesProp;
        private SerializedProperty _showWarningsProp;
        private SerializedProperty _showSpeedLabelsProp;

        private bool _showDiagnosticsFoldout = true;

        private void OnEnable()
        {
            _networkAssetProp = serializedObject.FindProperty("_networkAsset");
            _showLanesProp = serializedObject.FindProperty("_showLanes");
            _showAfluentesProp = serializedObject.FindProperty("_showAfluentes");
            _showWidthsProp = serializedObject.FindProperty("_showWidths");
            _showArrowsProp = serializedObject.FindProperty("_showArrows");
            _showTransitionsProp = serializedObject.FindProperty("_showTransitions");
            _showTransitionNodesProp = serializedObject.FindProperty("_showTransitionNodes");
            _showWarningsProp = serializedObject.FindProperty("_showWarnings");
            _showSpeedLabelsProp = serializedObject.FindProperty("_showSpeedLabels");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_networkAssetProp, new GUIContent("Network Asset"));

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Gizmos de Red Vial", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_showLanesProp, new GUIContent("Mostrar Carriles"));
            EditorGUILayout.PropertyField(_showAfluentesProp, new GUIContent("Mostrar Afluentes"));
            EditorGUILayout.PropertyField(_showWidthsProp, new GUIContent("Mostrar Anchuras"));
            EditorGUILayout.PropertyField(_showArrowsProp, new GUIContent("Mostrar Flechas"));
            EditorGUILayout.PropertyField(_showTransitionsProp, new GUIContent("Mostrar Transiciones"));
            EditorGUILayout.PropertyField(_showTransitionNodesProp, new GUIContent("Mostrar Nodos de Enlace"));
            EditorGUILayout.PropertyField(_showWarningsProp, new GUIContent("Mostrar Alertas"));
            EditorGUILayout.PropertyField(_showSpeedLabelsProp, new GUIContent("Etiquetas de Velocidad"));

            serializedObject.ApplyModifiedProperties();

            var anchor = (TrafficNetworkSceneAnchor)target;
            TrafficNetworkGraph graph = anchor.GetOrBuildGraph();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Métricas de Red", EditorStyles.boldLabel);
            if (anchor.NetworkAsset == null || graph == null)
            {
                EditorGUILayout.HelpBox("No hay TrafficNetworkAsset asignado.", MessageType.Info);
            }
            else
            {
                float totalLength = 0f;
                int mainLanes = 0;
                int mainLanesWithoutIncoming = 0;
                int mainLanesWithoutOutgoing = 0;
                int roundaboutLanes = 0;
                int afluenteLanes = 0;
                int afluenteTransit = 0;
                int afluenteExitSink = 0;
                int afluenteEntrySource = 0;
                int afluenteDisconnected = 0;
                for (int i = 0; i < graph.Lanes.Count; i++)
                {
                    TrafficLaneDefinition lane = graph.Lanes[i];
                    totalLength += lane.TotalLengthMeters;
                    switch (lane.Spec.Direction)
                    {
                        case TrafficDirectionKind.Ida:
                        case TrafficDirectionKind.Vuelta:
                            mainLanes++;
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
                            roundaboutLanes++;
                            break;
                        case TrafficDirectionKind.Afluente:
                            afluenteLanes++;
                            switch (graph.GetLaneRole(lane.LaneId))
                            {
                                case TrafficLaneRole.AfluenteTransitConnector:
                                    afluenteTransit++;
                                    break;
                                case TrafficLaneRole.AfluenteExitSink:
                                    afluenteExitSink++;
                                    break;
                                case TrafficLaneRole.AfluenteEntrySource:
                                    afluenteEntrySource++;
                                    break;
                                case TrafficLaneRole.AfluenteDisconnected:
                                    afluenteDisconnected++;
                                    break;
                            }
                            break;
                    }
                }

                int branchTransitions = 0;
                int curvedTransitions = 0;
                for (int i = 0; i < graph.Transitions.Count; i++)
                {
                    TrafficLaneTransition tr = graph.Transitions[i];
                    if (tr.Kind == TrafficTransitionKind.BranchExit || tr.Kind == TrafficTransitionKind.BranchEntry)
                    {
                        branchTransitions++;
                    }
                    if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count >= 2)
                    {
                        curvedTransitions++;
                    }
                }

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Carriles Totales", graph.Lanes.Count.ToString());
                EditorGUILayout.LabelField("  Principales / Rotondas / Afluentes", $"{mainLanes} / {roundaboutLanes} / {afluenteLanes}");
                EditorGUILayout.LabelField("  Principales sin Entrada / Salida", $"{mainLanesWithoutIncoming} / {mainLanesWithoutOutgoing}");
                EditorGUILayout.LabelField("  Afluentes (Tránsito / Salidas/Despawn)", $"{afluenteTransit} / {afluenteExitSink}");
                EditorGUILayout.LabelField("  Afluentes (Entradas/Spawn / Desconectados)", $"{afluenteEntrySource} / {afluenteDisconnected}");
                EditorGUILayout.LabelField("Transiciones (Ramal / Curvas)", $"{graph.Transitions.Count} ({branchTransitions} / {curvedTransitions})");
                EditorGUILayout.LabelField("Longitud Total", $"{totalLength:0.0} m");
                EditorGUILayout.LabelField("Alertas (Warn / Error)", $"{graph.WarningCount} / {graph.ErrorCount}");
                EditorGUILayout.EndVertical();

                if (graph.Diagnostics.Count > 0)
                {
                    _showDiagnosticsFoldout = EditorGUILayout.Foldout(_showDiagnosticsFoldout, $"Diagnósticos ({graph.Diagnostics.Count})", true);
                    if (_showDiagnosticsFoldout)
                    {
                        int maxShown = Mathf.Min(25, graph.Diagnostics.Count);
                        for (int i = 0; i < maxShown; i++)
                        {
                            TrafficValidationDiagnostic diag = graph.Diagnostics[i];
                            MessageType msgType = diag.Severity == TrafficDiagnosticSeverity.Error
                                ? MessageType.Error
                                : (diag.Severity == TrafficDiagnosticSeverity.Warning ? MessageType.Warning : MessageType.Info);

                            string prefix = string.IsNullOrEmpty(diag.TrajectoryId) ? diag.Code : $"{diag.TrajectoryId} [{diag.Code}]";
                            EditorGUILayout.HelpBox($"{prefix}: {diag.Message}", msgType);
                        }

                        if (graph.Diagnostics.Count > maxShown)
                        {
                            EditorGUILayout.LabelField($"... y {graph.Diagnostics.Count - maxShown} diagnósticos más.", EditorStyles.miniLabel);
                        }
                    }
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Recompilar Red Vial", GUILayout.Height(28f)))
            {
                TrafficNetworkCompilerTool.CompileTrafficNetworkInIntegratedScene();
                anchor.InvalidateCache();
                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Mostrar / Ocultar Ref_Trafico", GUILayout.Height(28f)))
            {
                TrafficNetworkCompilerTool.ToggleRefTraficoVisibility();
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();

            if (AssetDatabase.LoadAssetAtPath<Material>(TrafficNetworkCompilerTool.RefAfluenteMaterialPath) == null)
            {
                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Crear Material Verde Afluente", GUILayout.Height(24f)))
                {
                    TrafficNetworkCompilerTool.EnsureRefMaterials();
                }
            }
        }

        private void OnSceneGUI()
        {
            var anchor = (TrafficNetworkSceneAnchor)target;
            if (!anchor.ShowSpeedLabels)
            {
                return;
            }

            TrafficNetworkGraph graph = anchor.GetOrBuildGraph();
            if (graph == null || graph.Lanes.Count == 0)
            {
                return;
            }

            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (lane.Samples.Count == 0)
                {
                    continue;
                }

                TrafficLaneSample mid = lane.Samples[lane.Samples.Count / 2];
                var worldPos = new Vector3(mid.Position.X, mid.Position.Y + 1.4f, mid.Position.Z);
                string label = $"{lane.LaneId}_{lane.Spec.SpeedLimitKmh:0}kmh";
                Handles.Label(worldPos, label);
            }
        }
    }
}
