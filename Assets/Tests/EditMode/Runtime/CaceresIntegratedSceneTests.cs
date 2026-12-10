using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Environment;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Verifica que CaceresCampusIntegrated es la escena jugable de produccion y
    /// que conserva los sistemas necesarios para el flujo de Pausa, Resumen y retorno al Garaje.
    /// </summary>
    [TestFixture, Category("Scene")]
    public sealed class CaceresIntegratedSceneTests
    {
        private const string ScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const string MainMenuPath = "Assets/Scenes/MainMenuScene.unity";

        private Scene _integratedScene;
        private bool _integratedOpenedByFixture;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _integratedScene = OpenForInspection(ScenePath, out _integratedOpenedByFixture);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            CloseIfOpened(_integratedScene, _integratedOpenedByFixture);
            _integratedScene = default;
            _integratedOpenedByFixture = false;
        }

        [Test]
        public void IntegratedScene_ContainsProductionSystemsAndHud()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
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

                AssertIntegratedAnalogShiftClockAndSiblingOrder(scene, canvas);
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_ContainsCompiledTrafficNetworkAnchorAndInactiveRefTrafico()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                TrafficNetworkSceneAnchor anchor = FindInScene<TrafficNetworkSceneAnchor>(scene);
                Assert.That(anchor, Is.Not.Null, "Falta TrafficNetworkSceneAnchor en CaceresCampusIntegrated.");
                Assert.That(anchor.NetworkAsset, Is.Not.Null, "TrafficNetworkSceneAnchor.NetworkAsset no puede ser null.");

                TrafficNetworkGraph graph = anchor.GetOrBuildGraph();
                Assert.That(graph, Is.Not.Null, "GetOrBuildGraph() devolvió null.");
                Assert.That(graph.Lanes.Count, Is.GreaterThan(0), "El grafo compilado debe contener carriles.");
                Assert.That(graph.Transitions.Count, Is.GreaterThan(0), "El grafo compilado debe contener transiciones.");

                bool hasIda = false;
                bool hasVuelta = false;
                bool hasRotonda = false;
                bool hasAfluente = false;
                TrafficLaneDefinition subidaCampusAfluente = null;
                var lanesById = new System.Collections.Generic.Dictionary<string, TrafficLaneDefinition>(System.StringComparer.Ordinal);

                for (int i = 0; i < graph.Lanes.Count; i++)
                {
                    TrafficLaneDefinition lane = graph.Lanes[i];
                    lanesById[lane.LaneId] = lane;
                    Assert.That(lane.Spec.SpeedLimitKmh, Is.GreaterThan(0f), $"El carril '{lane.LaneId}' debe tener SpeedLimitKmh > 0.");
                    Assert.That(lane.Samples.Count, Is.GreaterThan(0), $"El carril '{lane.LaneId}' debe tener Samples.Count > 0.");

                    switch (lane.Spec.Direction)
                    {
                        case TrafficDirectionKind.Ida:
                            hasIda = true;
                            break;
                        case TrafficDirectionKind.Vuelta:
                            hasVuelta = true;
                            break;
                        case TrafficDirectionKind.Rotonda:
                            hasRotonda = true;
                            break;
                        case TrafficDirectionKind.Afluente:
                            hasAfluente = true;
                            if (string.Equals(lane.TrajectoryId, "Afluente_11_SubidaCampus_1c_Sep_70kmh", System.StringComparison.OrdinalIgnoreCase))
                            {
                                subidaCampusAfluente = lane;
                            }
                            break;
                    }
                }

                Assert.That(hasIda, Is.True, "El grafo de tráfico debe incluir carriles de sentido Ida.");
                Assert.That(hasVuelta, Is.True, "El grafo de tráfico debe incluir carriles de sentido Vuelta.");
                Assert.That(hasRotonda, Is.True, "El grafo de tráfico debe incluir carriles de sentido Rotonda.");
                Assert.That(hasAfluente, Is.True, "El grafo de tráfico debe incluir carriles de tipo Afluente.");

                Assert.That(subidaCampusAfluente, Is.Not.Null, "Debe existir el carril 'Afluente_11_SubidaCampus_1c_Sep_70kmh' en el grafo compilado.");
                Assert.That(
                    graph.GetLaneRole(subidaCampusAfluente.LaneId),
                    Is.EqualTo(TrafficLaneRole.AfluenteTransitConnector),
                    "Afluente_11_SubidaCampus_1c_Sep_70kmh debe clasificarse como AfluenteTransitConnector.");
                Assert.That(
                    graph.CanDespawnAtLaneEnd(subidaCampusAfluente.LaneId),
                    Is.False,
                    "Afluente_11_SubidaCampus_1c_Sep_70kmh no debe permitir despawn al final.");
                Assert.That(
                    graph.GetOutgoingTransitions(subidaCampusAfluente.LaneId),
                    Has.Some.Matches<TrafficLaneTransition>(t => t.Kind == TrafficTransitionKind.RoundaboutEntry),
                    "Afluente_11_SubidaCampus_1c_Sep_70kmh debe tener transición RoundaboutEntry saliente.");

                bool hasBranchTransition = false;
                bool hasCyclicVueltaToIdaTransition = false;
                for (int i = 0; i < graph.Transitions.Count; i++)
                {
                    TrafficLaneTransition t = graph.Transitions[i];
                    if (t.Kind == TrafficTransitionKind.BranchExit || t.Kind == TrafficTransitionKind.BranchEntry)
                    {
                        hasBranchTransition = true;
                    }

                    if (lanesById.TryGetValue(t.FromLaneId, out TrafficLaneDefinition fromLane) &&
                        lanesById.TryGetValue(t.ToLaneId, out TrafficLaneDefinition toLane) &&
                        fromLane.Spec.Direction == TrafficDirectionKind.Vuelta &&
                        toLane.Spec.Direction == TrafficDirectionKind.Ida &&
                        t.ConnectorSamples != null &&
                        t.ConnectorSamples.Count >= 2)
                    {
                        hasCyclicVueltaToIdaTransition = true;
                    }

                    if (t.Kind != TrafficTransitionKind.RoundaboutLoop)
                    {
                        Assert.That(
                            t.ConnectorSamples,
                            Is.Not.Null,
                            $"La transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) debe tener ConnectorSamples != null.");
                        Assert.That(
                            t.ConnectorSamples.Count,
                            Is.GreaterThanOrEqualTo(2),
                            $"La transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) debe tener ConnectorSamples.Count >= 2.");
                        Assert.That(
                            t.CurveLengthMeters,
                            Is.GreaterThanOrEqualTo(0f),
                            $"La transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) debe tener CurveLengthMeters >= 0f.");

                        float endpointDistance = TrafficPoint3.Distance(
                            t.ConnectorSamples[0].Position,
                            t.ConnectorSamples[t.ConnectorSamples.Count - 1].Position);
                        if (endpointDistance > 0.1f)
                        {
                            Assert.That(
                                t.CurveLengthMeters,
                                Is.GreaterThan(0f),
                                $"La transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) tiene distancia entre extremos {endpointDistance:F2}m > 0.1f y debe tener CurveLengthMeters > 0f.");
                        }

                        for (int s = 0; s < t.ConnectorSamples.Count; s++)
                        {
                            TrafficLaneSample sample = t.ConnectorSamples[s];
                            Assert.That(
                                sample.ForwardXZ.LengthXZ,
                                Is.GreaterThan(0.99f),
                                $"La muestra #{sample.SampleIndex} de la transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) debe tener ForwardXZ normalizado (LengthXZ > 0.99f, actual: {sample.ForwardXZ.LengthXZ:F4}).");
                            Assert.That(
                                sample.LaneWidthMeters,
                                Is.GreaterThanOrEqualTo(2.4f),
                                $"La muestra #{sample.SampleIndex} de la transición '{t.FromLaneId}' -> '{t.ToLaneId}' ({t.Kind}) debe tener LaneWidthMeters >= 2.4f (actual: {sample.LaneWidthMeters:F2}).");
                        }
                    }
                }
                Assert.That(hasBranchTransition, Is.True, "El grafo debe incluir transiciones BranchExit o BranchEntry para los afluentes.");
                Assert.That(
                    hasCyclicVueltaToIdaTransition,
                    Is.True,
                    "El grafo compilado de CaceresTrafficNetwork.asset debe contener al menos una transición cíclica Vuelta -> Ida con ConnectorSamples.Count >= 2.");

                AssertTransitionExists(graph, "Ida_01_PlazaAmerica_1c_Manual_40kmh_L0", "Rotonda_02_Cruz_1c_Manual_40kmh_L0");
                AssertTransitionExists(graph, "Rotonda_02_Cruz_1c_Manual_40kmh_L0", "Afluente_01A_Cruz_1c_Manual_30kmh_L0");
                AssertTransitionExists(graph, "Afluente_01D_Cruz_1c_Manual_30kmh_L0", "Rotonda_02_Cruz_1c_Manual_40kmh_L0");
                AssertTransitionExists(graph, "Rotonda_02_Cruz_1c_Manual_40kmh_L0", "Afluente_01F_Cruz_1c_Manual_30kmh_L0");
                AssertTransitionExists(graph, "Afluente_02D_IdaCanovas_1c_Sep_30kmh_L0", "Ida_03_Canovas_2c_Sep_70kmh_L1");
                AssertTransitionExists(graph, "Ida_03_Canovas_2c_Sep_70kmh_L1", "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L0");
                AssertTransitionExists(graph, "Ida_07B_CuestaToros_2c_Comp_80kmh_L0", "Ida_07C_CuestaToro_2c_Sep_80kmh_L0");
                AssertTransitionExists(graph, "Rotonda_10_Civil_1c_Manual_70kmh_L0", "Vuelta_28_Diocesano_2c_Sep_90kmh_L0");
                AssertTransitionExists(graph, "Vuelta_30_Principe_2c_Sep_80kmh_L0", "Vuelta_30B_CuestaToros_2c_Comp_80kmh_L0");
                AssertTransitionExists(graph, "Vuelta_30B_CuestaToros_2c_Comp_80kmh_L0", "Vuelta_30C_Principe_2c_Sep_80kmh_L0");

                AssertTransitionAbsent(graph, "Ida_01_PlazaAmerica_1c_Manual_40kmh_L0", "Afluente_01A_Cruz_1c_Manual_30kmh_L0");
                AssertTransitionAbsent(graph, "Afluente_01D_Cruz_1c_Manual_30kmh_L0", "Afluente_01F_Cruz_1c_Manual_30kmh_L0");
                AssertTransitionAbsent(graph, "Afluente_01F_Cruz_1c_Manual_30kmh_L0", "Afluente_01D_Cruz_1c_Manual_30kmh_L0");
                AssertTransitionAbsent(graph, "Afluente_02D_IdaCanovas_1c_Sep_30kmh_L0", "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L0");
                AssertTransitionAbsent(graph, "Afluente_02D_IdaCanovas_1c_Sep_30kmh_L0", "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L1");

                if (lanesById.TryGetValue("Ida_06_Toros_2c_sep_80kmh_L0", out TrafficLaneDefinition ida06L0) &&
                    lanesById.TryGetValue("Vuelta_30C_Principe_2c_Sep_80kmh_L0", out TrafficLaneDefinition vuelta30cL0))
                {
                    float minClearance = float.MaxValue;
                    for (int a = 0; a < ida06L0.Samples.Count; a++)
                    {
                        TrafficLaneSample sa = ida06L0.Samples[a];
                        for (int b = 0; b < vuelta30cL0.Samples.Count; b++)
                        {
                            TrafficLaneSample sb = vuelta30cL0.Samples[b];
                            float dx = sa.Position.X - sb.Position.X;
                            float dz = sa.Position.Z - sb.Position.Z;
                            float distXZ = UnityEngine.Mathf.Sqrt(dx * dx + dz * dz);
                            float clearance = distXZ - 0.5f * (sa.LaneWidthMeters + sb.LaneWidthMeters);
                            if (clearance < minClearance)
                            {
                                minClearance = clearance;
                            }
                        }
                    }

                    Assert.That(
                        minClearance,
                        Is.GreaterThanOrEqualTo(-0.05f),
                        $"Los carriles izquierdos Ida_06_L0 y Vuelta_30C_L0 no deben solaparse (clearance mínimo XZ: {minClearance:F2}m).");
                }

                // Arbitraje Afluente_01J -> Ida_03 (sin Rotonda_02)
                AssertTransitionExists(graph, "Afluente_01J_Cruz_1c_Manual_30kmh_L0", "Ida_03_Canovas_2c_Sep_70kmh_L1");
                AssertTransitionAbsent(graph, "Afluente_01J_Cruz_1c_Manual_30kmh_L0", "Rotonda_02_Cruz_1c_Manual_40kmh_L0");

                // Anti-bypass Ida_16 -> Rotonda_17 -> Ida_18 en ambos carriles
                AssertTransitionExists(graph, "Ida_16_Veterinaria_2c_Sep_70kmh_L0", "Rotonda_17_Campus3_1c_Manual_50kmh_L0");
                AssertTransitionExists(graph, "Ida_16_Veterinaria_2c_Sep_70kmh_L1", "Rotonda_17_Campus3_1c_Manual_50kmh_L0");
                AssertTransitionExists(graph, "Rotonda_17_Campus3_1c_Manual_50kmh_L0", "Ida_18_Politecnica_2c_Dual_90kmh_L0");
                AssertTransitionExists(graph, "Rotonda_17_Campus3_1c_Manual_50kmh_L0", "Ida_18_Politecnica_2c_Dual_90kmh_L1");
                AssertTransitionAbsent(graph, "Ida_16_Veterinaria_2c_Sep_70kmh_L0", "Ida_18_Politecnica_2c_Dual_90kmh_L0");
                AssertTransitionAbsent(graph, "Ida_16_Veterinaria_2c_Sep_70kmh_L1", "Ida_18_Politecnica_2c_Dual_90kmh_L1");

                // Bifurcación Vuelta_23 (2c) -> Vuelta_24 (1c) + Afluente_09 (1c)
                AssertTransitionExists(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L0", "Vuelta_24_SalidaPolitecnica_1c_Sep_90kmh_L0");
                AssertTransitionExists(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L1", "Afluente_09_SalidaCampus_1c_Manual_30kmh_L0");
                AssertTransitionAbsent(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L1", "Vuelta_24_SalidaPolitecnica_1c_Sep_90kmh_L0");
                AssertTransitionAbsent(graph, "Vuelta_24_SalidaPolitecnica_1c_Sep_90kmh_L0", "Afluente_09_SalidaCampus_1c_Manual_30kmh_L0");

                // Rotonda_21 -> Vuelta_22 (L0 y L1) -> Rotonda_19
                AssertTransitionExists(graph, "Rotonda_21_Campus5_1c_Manual_40kmh_L0", "Vuelta_22_Derecho_2c_Dual_90kmh_L0");
                AssertTransitionExists(graph, "Rotonda_21_Campus5_1c_Manual_40kmh_L0", "Vuelta_22_Derecho_2c_Dual_90kmh_L1");
                AssertTransitionExists(graph, "Vuelta_22_Derecho_2c_Dual_90kmh_L0", "Rotonda_19_Campus4_1c_Manual_50kmh_L0");
                AssertTransitionExists(graph, "Vuelta_22_Derecho_2c_Dual_90kmh_L1", "Rotonda_19_Campus4_1c_Manual_50kmh_L0");

                // Invariante anti-carriles-huérfanos en vías MainRoad >= 2c y anchura Manual == 4.0 m
                var mainLanesByTrajectory = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<TrafficLaneDefinition>>(System.StringComparer.OrdinalIgnoreCase);
                foreach (TrafficLaneDefinition lane in graph.Lanes)
                {
                    if (lane.Spec.LayoutKind == TrafficRoadLayoutKind.Manual)
                    {
                        for (int s = 0; s < lane.Samples.Count; s++)
                        {
                            Assert.That(
                                lane.Samples[s].LaneWidthMeters,
                                Is.EqualTo(TrafficLaneLayoutCalculator.ManualDefaultLaneWidthMeters).Within(0.01f),
                                $"El carril Manual '{lane.LaneId}' debe tener anchura {TrafficLaneLayoutCalculator.ManualDefaultLaneWidthMeters:F1}m.");
                        }
                    }

                    if ((lane.Spec.Direction == TrafficDirectionKind.Ida || lane.Spec.Direction == TrafficDirectionKind.Vuelta) &&
                        lane.TotalLanesInTrajectory >= 2)
                    {
                        if (!mainLanesByTrajectory.TryGetValue(lane.TrajectoryId, out var group))
                        {
                            group = new System.Collections.Generic.List<TrafficLaneDefinition>();
                            mainLanesByTrajectory[lane.TrajectoryId] = group;
                        }
                        group.Add(lane);
                    }
                }

                foreach (var kv in mainLanesByTrajectory)
                {
                    bool anyIn = false;
                    bool allIn = true;
                    bool anyOut = false;
                    bool allOut = true;
                    foreach (TrafficLaneDefinition lane in kv.Value)
                    {
                        bool hasIn = graph.GetIncomingTransitions(lane.LaneId).Count > 0;
                        bool hasOut = graph.GetOutgoingTransitions(lane.LaneId).Count > 0;
                        anyIn |= hasIn;
                        allIn &= hasIn;
                        anyOut |= hasOut;
                        allOut &= hasOut;
                    }

                    Assert.That(anyIn == allIn, Is.True, $"La trayectoria 2c+ '{kv.Key}' tiene disparidad de entrada entre sus carriles.");
                    Assert.That(anyOut == allOut, Is.True, $"La trayectoria 2c+ '{kv.Key}' tiene disparidad de salida entre sus carriles.");
                }

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Debe existir 'Ref_Trafico' en la jerarquía de CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "'Ref_Trafico' debe permanecer inactivo (activeSelf == false) en la escena integrada.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_HelpModal_IsConfiguredWithCategoriesAndPreviewWidgets()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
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

        [Test]
        public void IntegratedScene_ContainsConfiguredTrafficSimulationManagerAndIntactSystems()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                TrafficSimulationManager trafficManager = FindInScene<TrafficSimulationManager>(scene);
                Assert.That(trafficManager, Is.Not.Null, "Falta TrafficSimulationManager en CaceresCampusIntegrated.");

                ShiftSessionController sessionController = FindInScene<ShiftSessionController>(scene);
                Assert.That(sessionController, Is.Not.Null, "ShiftSessionController debe permanecer en la escena integrada.");

                var so = new SerializedObject(trafficManager);
                Assert.That(so.FindProperty("_networkAnchor").objectReferenceValue, Is.Not.Null, "TrafficSimulationManager._networkAnchor debe estar enlazado.");
                Assert.That(so.FindProperty("_busController").objectReferenceValue, Is.Not.Null, "TrafficSimulationManager._busController debe estar enlazado.");
                Assert.That(so.FindProperty("_sessionController").objectReferenceValue, Is.EqualTo(sessionController), "TrafficSimulationManager._sessionController debe estar enlazado al ShiftSessionController de la escena.");
                Assert.That(so.FindProperty("_sedanPrefab").objectReferenceValue, Is.Not.Null, "TrafficSimulationManager._sedanPrefab debe estar enlazado.");
                Assert.That(so.FindProperty("_poolContainer").objectReferenceValue, Is.Not.Null, "TrafficSimulationManager._poolContainer debe estar enlazado.");
                Assert.That(so.FindProperty("_poolCapacity").intValue, Is.GreaterThanOrEqualTo(32), "TrafficSimulationManager._poolCapacity debe ser >= 32.");

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Falta el contenedor Ref_Trafico en CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo en la escena integrada.");

                Assert.That(FindInScene<MinimapController>(scene), Is.Not.Null, "MinimapController debe permanecer en la escena integrada.");
                Assert.That(FindObjectInScene(scene, "Canvas_HUD"), Is.Not.Null, "Canvas_HUD debe permanecer en la escena integrada.");
                Assert.That(FindInScene<StartShiftPromptUI>(scene), Is.Not.Null, "StartShiftPromptUI debe permanecer en la escena integrada.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        private static void AssertIntegratedAnalogShiftClockAndSiblingOrder(Scene scene, GameObject canvas)
        {
            DrivingHUDController hud = FindInScene<DrivingHUDController>(scene);
            Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en la escena integrada.");
            Assert.That(hud.AnalogShiftClock, Is.Not.Null, "DrivingHUDController.AnalogShiftClock debe estar enlazado en la escena integrada.");

            Transform shiftClockTransform = canvas.transform.Find("Panel_ShiftClock");
            Assert.That(shiftClockTransform, Is.Not.Null, "Falta 'Panel_ShiftClock' en Canvas_HUD de la escena integrada.");

            GameObject shiftClockGo = shiftClockTransform.gameObject;
            Assert.That(
                hud.AnalogShiftClock,
                Is.EqualTo(shiftClockGo.GetComponent<AnalogShiftClockWidget>()),
                "DrivingHUDController.AnalogShiftClock debe apuntar al AnalogShiftClockWidget de Panel_ShiftClock.");

            RectTransform shiftClockRt = shiftClockGo.GetComponent<RectTransform>();
            Assert.That(shiftClockRt, Is.Not.Null, "'Panel_ShiftClock' debe tener RectTransform.");
            Assert.That(
                shiftClockRt.sizeDelta.x,
                Is.InRange(200f, 230f),
                $"'Panel_ShiftClock' debe tener sizeDelta.x entre 200f y 230f (actual: {shiftClockRt.sizeDelta.x}).");

            GameObject animRootGo = FindDescendantByName(shiftClockGo, "Clock_AnimRoot");
            Assert.That(animRootGo, Is.Not.Null, "Falta 'Clock_AnimRoot' en Panel_ShiftClock.");
            RectTransform animRootRt = animRootGo.GetComponent<RectTransform>();
            Assert.That(animRootRt, Is.Not.Null, "'Clock_AnimRoot' requiere RectTransform.");
            Assert.That(
                animRootRt.pivot,
                Is.EqualTo(new Vector2(0.5f, 0.5f)),
                "'Clock_AnimRoot' debe tener pivot == (0.5f, 0.5f).");

            string[] sectorNames = { "Img_ShiftRemainingSector", "Img_ShiftElapsedSector" };
            for (int i = 0; i < sectorNames.Length; i++)
            {
                GameObject sectorGo = FindDescendantByName(shiftClockGo, sectorNames[i]);
                Assert.That(sectorGo, Is.Not.Null, $"Falta '{sectorNames[i]}' en Panel_ShiftClock.");
                Image sectorImg = sectorGo.GetComponent<Image>();
                Assert.That(sectorImg, Is.Not.Null, $"'{sectorNames[i]}' requiere Image.");
                Assert.That(sectorImg.type, Is.EqualTo(Image.Type.Filled), $"'{sectorNames[i]}' debe ser Image.Type.Filled.");
                Assert.That(sectorImg.fillMethod, Is.EqualTo(Image.FillMethod.Radial360), $"'{sectorNames[i]}' debe usar Radial360.");
                Assert.That(sectorImg.fillOrigin, Is.EqualTo((int)Image.Origin360.Top), $"'{sectorNames[i]}' debe usar Origin360.Top.");
                Assert.That(sectorImg.fillClockwise, Is.True, $"'{sectorNames[i]}' debe tener fillClockwise == true.");
            }

            GameObject startMarkerGo = FindDescendantByName(shiftClockGo, "Marker_ShiftStart");
            GameObject endMarkerGo = FindDescendantByName(shiftClockGo, "Marker_ShiftEnd");
            GameObject bezelGo = FindDescendantByName(shiftClockGo, "Img_ClockBezel");
            Assert.That(startMarkerGo, Is.Not.Null, "Falta 'Marker_ShiftStart' en Panel_ShiftClock.");
            Assert.That(endMarkerGo, Is.Not.Null, "Falta 'Marker_ShiftEnd' en Panel_ShiftClock.");
            Assert.That(bezelGo, Is.Not.Null, "Falta 'Img_ClockBezel' en Panel_ShiftClock.");
            Assert.That(
                startMarkerGo.transform.GetSiblingIndex(),
                Is.GreaterThan(bezelGo.transform.GetSiblingIndex()),
                "'Marker_ShiftStart' debe renderizarse por encima de 'Img_ClockBezel'.");
            Assert.That(
                endMarkerGo.transform.GetSiblingIndex(),
                Is.GreaterThan(bezelGo.transform.GetSiblingIndex()),
                "'Marker_ShiftEnd' debe renderizarse por encima de 'Img_ClockBezel'.");

            CampusUiThemeAsset theme = hud.Theme ?? CampusUiThemeAsset.Resolve(null);
            GameObject hourHandGo = FindDescendantByName(shiftClockGo, "Hand_ShiftHour");
            GameObject minuteHandGo = FindDescendantByName(shiftClockGo, "Hand_ShiftMinute");
            Assert.That(hourHandGo, Is.Not.Null, "Falta 'Hand_ShiftHour' en Panel_ShiftClock.");
            Assert.That(minuteHandGo, Is.Not.Null, "Falta 'Hand_ShiftMinute' en Panel_ShiftClock.");

            Image hourHandImg = hourHandGo.GetComponent<Image>();
            Image minuteHandImg = minuteHandGo.GetComponent<Image>();
            Assert.That(hourHandImg, Is.Not.Null, "'Hand_ShiftHour' requiere Image.");
            Assert.That(minuteHandImg, Is.Not.Null, "'Hand_ShiftMinute' requiere Image.");
            Assert.That(hourHandImg.sprite, Is.Not.Null, "'Hand_ShiftHour' requiere sprite real.");
            Assert.That(minuteHandImg.sprite, Is.Not.Null, "'Hand_ShiftMinute' requiere sprite real.");
            Assert.That(hourHandImg.sprite.name, Is.EqualTo("hud-clock-hour-hand"), "'Hand_ShiftHour' debe usar 'hud-clock-hour-hand'.");
            Assert.That(minuteHandImg.sprite.name, Is.EqualTo("hud-clock-minute-hand"), "'Hand_ShiftMinute' debe usar 'hud-clock-minute-hand'.");
            Assert.That(hourHandImg.sprite, Is.Not.EqualTo(minuteHandImg.sprite), "Las manecillas horaria y minutera deben usar sprites distintos.");
            Assert.That(hourHandImg.color, Is.EqualTo(theme.TextMutedOnDark), "'Hand_ShiftHour' debe usar theme.TextMutedOnDark.");
            Assert.That(minuteHandImg.color, Is.EqualTo(theme.TextMutedOnDark), "'Hand_ShiftMinute' debe usar theme.TextMutedOnDark.");

            GameObject ticksGo = FindDescendantByName(shiftClockGo, "Img_ClockTicks");
            Assert.That(ticksGo, Is.Not.Null, "Falta 'Img_ClockTicks' en Panel_ShiftClock.");
            Image ticksImg = ticksGo.GetComponent<Image>();
            Assert.That(ticksImg, Is.Not.Null, "'Img_ClockTicks' requiere Image.");
            Assert.That(ticksImg.sprite, Is.Not.Null, "'Img_ClockTicks' requiere sprite real asignado.");

            string[] cardinals = { "12", "3", "6", "9" };
            for (int i = 0; i < cardinals.Length; i++)
            {
                string cardinal = cardinals[i];
                GameObject cardinalGo = FindDescendantByName(shiftClockGo, $"Text_Cardinal_{cardinal}");
                Assert.That(cardinalGo, Is.Not.Null, $"Falta 'Text_Cardinal_{cardinal}' en Panel_ShiftClock.");
                TMP_Text cardinalText = cardinalGo.GetComponent<TMP_Text>();
                Assert.That(cardinalText, Is.Not.Null, $"'Text_Cardinal_{cardinal}' requiere TMP_Text.");
                Assert.That(cardinalText.text, Is.EqualTo(cardinal), $"'Text_Cardinal_{cardinal}' debe mostrar '{cardinal}'.");
                Assert.That(cardinalText.fontSize, Is.GreaterThanOrEqualTo(18f), $"'Text_Cardinal_{cardinal}' debe tener fontSize >= 18f.");
                Assert.That(cardinalText.overflowMode, Is.Not.EqualTo(TextOverflowModes.Ellipsis), $"'Text_Cardinal_{cardinal}' no debe usar TextOverflowModes.Ellipsis.");
            }

            int clockSiblingIndex = shiftClockTransform.GetSiblingIndex();
            string[] overlayPanelNames =
            {
                "Panel_PauseMenu",
                "Panel_HelpModal",
                "Panel_ShiftSummary",
                "Panel_StartCountdown"
            };

            for (int i = 0; i < overlayPanelNames.Length; i++)
            {
                GameObject overlayGo = FindObjectInScene(scene, overlayPanelNames[i]);
                Assert.That(overlayGo, Is.Not.Null, $"Falta '{overlayPanelNames[i]}' en la escena integrada.");
                Assert.That(
                    clockSiblingIndex,
                    Is.LessThan(overlayGo.transform.GetSiblingIndex()),
                    $"Panel_ShiftClock (sibling {clockSiblingIndex}) debe quedar por debajo de {overlayPanelNames[i]} (sibling {overlayGo.transform.GetSiblingIndex()}).");
            }
        }

        [Test]
        public void CaceresTrafficNetworkAsset_Afluente11BranchExitSelectable_AndVuelta23HasSmoothNonOverlappingRamps()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                TrafficNetworkSceneAnchor anchor = FindInScene<TrafficNetworkSceneAnchor>(scene);
                Assert.That(anchor, Is.Not.Null);
                TrafficNetworkGraph graph = anchor.GetOrBuildGraph();
                Assert.That(graph, Is.Not.Null);

                // 1. Verificar BranchExit hacia Afluente_11 seleccionable por TrafficRouteSelector
                TrafficLaneTransition afluente11Branch = null;
                for (int i = 0; i < graph.Transitions.Count; i++)
                {
                    TrafficLaneTransition tr = graph.Transitions[i];
                    if (tr.Kind == TrafficTransitionKind.BranchExit &&
                        tr.ToLaneId.StartsWith("Afluente_11", System.StringComparison.OrdinalIgnoreCase))
                    {
                        afluente11Branch = tr;
                        break;
                    }
                }

                Assert.That(afluente11Branch, Is.Not.Null, "Debe existir una transición BranchExit hacia Afluente_11 en CaceresTrafficNetwork.asset.");
                Assert.That(graph.TryGetLane(afluente11Branch.FromLaneId, out TrafficLaneDefinition fromLane), Is.True);

                var evaluator = new TrafficPathEvaluator(graph);
                var selector = new TrafficRouteSelector(graph, evaluator);
                float trigDist = evaluator.GetTransitionTriggerDistance(fromLane, afluente11Branch);
                float testDist = System.Math.Max(0f, trigDist - 15f);
                var state = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.SpawnStateOnLane(
                    1, evaluator, fromLane, testDist, initialSpeedMps: 10f);
                var tuning = new TrafficSimulationTuning(enableAfluenteExits: false, afluenteTransitConnectorProbability: 1.0f);
                var rng = new SeededTrafficRandom(77);

                TrafficLaneTransition chosen = selector.SelectNextTransition(fromLane, state, tuning, rng);
                Assert.That(chosen, Is.Not.Null);
                Assert.That(chosen.ToLaneId, Is.EqualTo(afluente11Branch.ToLaneId),
                    "TrafficRouteSelector debe poder seleccionar BranchExit hacia Afluente_11 incluso con EnableAfluenteExits == false.");

                // 2. Verificar rampas suaves sin superposición en Vuelta_23 (2c) -> Vuelta_24 (1c) + Afluente_09 (1c)
                TrafficLaneTransition v23MainTr = FindTransition(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L0", "Vuelta_24_SalidaPolitecnica_1c_Sep_90kmh_L0");
                TrafficLaneTransition v23BranchTr = FindTransition(graph, "Vuelta_23_Politecnica_2c_Sep_90kmh_L1", "Afluente_09_SalidaCampus_1c_Manual_30kmh_L0");

                Assert.That(v23MainTr, Is.Not.Null, "Falta transición Vuelta_23_L0 -> Vuelta_24_L0.");
                Assert.That(v23BranchTr, Is.Not.Null, "Falta transición Vuelta_23_L1 -> Afluente_09_L0.");
                Assert.That(v23MainTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(6.0f));
                Assert.That(v23BranchTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(6.0f));
                Assert.That(v23MainTr.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(2));
                Assert.That(v23BranchTr.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(2));

                for (int i = 1; i < v23MainTr.ConnectorSamples.Count; i++)
                {
                    Assert.That(TrafficPoint3.DotXZ(v23MainTr.ConnectorSamples[i].ForwardXZ, v23MainTr.ConnectorSamples[i - 1].ForwardXZ), Is.GreaterThan(0.80f));
                }
                for (int i = 1; i < v23BranchTr.ConnectorSamples.Count; i++)
                {
                    Assert.That(TrafficPoint3.DotXZ(v23BranchTr.ConnectorSamples[i].ForwardXZ, v23BranchTr.ConnectorSamples[i - 1].ForwardXZ), Is.GreaterThan(0.80f));
                }

                for (int i = 0; i < v23MainTr.ConnectorSamples.Count; i++)
                {
                    for (int j = 0; j < v23BranchTr.ConnectorSamples.Count; j++)
                    {
                        float distXZ = TrafficPoint3.DistanceXZ(v23MainTr.ConnectorSamples[i].Position, v23BranchTr.ConnectorSamples[j].Position);
                        Assert.That(distXZ, Is.GreaterThan(0.5f), "Las rampas de Vuelta_23 hacia Vuelta_24 y Afluente_09 no deben superponerse.");
                    }
                }
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void CaceresIntegrated_Rotonda02ExitAligned_Ida03ToAfluente02ESelectable_AndTrafficManagerDefaultsUpdated()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                TrafficNetworkSceneAnchor anchor = FindInScene<TrafficNetworkSceneAnchor>(scene);
                Assert.That(anchor, Is.Not.Null);
                TrafficNetworkGraph graph = anchor.GetOrBuildGraph();
                Assert.That(graph, Is.Not.Null);

                // 1. Rotonda_02 -> Ida_03_L0 arranca sin desplazamiento lateral abrupto en ConnectorSamples[0] (<= 0.5 m respecto al anillo)
                TrafficLaneTransition rot02ToIda03L0 = FindTransition(graph, "Rotonda_02_Cruz_1c_Manual_40kmh_L0", "Ida_03_Canovas_2c_Sep_70kmh_L0");
                Assert.That(rot02ToIda03L0, Is.Not.Null, "Falta transición Rotonda_02 -> Ida_03_L0.");
                Assert.That(graph.TryGetLane(rot02ToIda03L0.FromLaneId, out TrafficLaneDefinition rot02Lane), Is.True);
                int fromIdx = System.Math.Clamp(rot02ToIda03L0.FromSampleIndex, 0, rot02Lane.Samples.Count - 1);
                float startOffsetFromRing = TrafficPoint3.DistanceXZ(
                    rot02ToIda03L0.ConnectorSamples[0].Position,
                    rot02Lane.Samples[fromIdx].Position);
                Assert.That(startOffsetFromRing, Is.LessThanOrEqualTo(0.5f),
                    $"Rotonda_02 -> Ida_03_L0 no debe tener salto lateral abrupto en ConnectorSamples[0] (distancia al anillo={startOffsetFromRing:F2}m).");

                // 2. Ida_03 -> Afluente_02E es seleccionable incluso con Ida_03 -> Ida_04 dentro de 45 m
                TrafficLaneTransition ida03ToAfl02E = FindTransition(graph, "Ida_03_Canovas_2c_Sep_70kmh_L1", "Afluente_02E_IdaCanovas_2c_Sep_30kmh_L0");
                Assert.That(ida03ToAfl02E, Is.Not.Null, "Falta transición Ida_03_L1 -> Afluente_02E.");
                Assert.That(graph.TryGetLane("Ida_03_Canovas_2c_Sep_70kmh_L1", out TrafficLaneDefinition ida03L1), Is.True);

                TrafficLaneTransition ida03EndTr = null;
                var outgoing = graph.GetOutgoingTransitions(ida03L1.LaneId);
                for (int i = 0; i < outgoing.Count; i++)
                {
                    if (outgoing[i].ToLaneId.StartsWith("Ida_04", System.StringComparison.OrdinalIgnoreCase))
                    {
                        ida03EndTr = outgoing[i];
                        break;
                    }
                }
                Assert.That(ida03EndTr, Is.Not.Null, "Falta transición de Ida_03_L1 hacia Ida_04.");

                var evaluator = new TrafficPathEvaluator(graph);
                var selector = new TrafficRouteSelector(graph, evaluator);
                var brain = new TrafficAgentBrain(graph, evaluator, selector);
                var occupancy = new TrafficOccupancyIndex(graph, evaluator);

                float trigDist = evaluator.GetTransitionTriggerDistance(ida03L1, ida03ToAfl02E);
                float startDist = System.Math.Max(0f, trigDist - 15f);
                var state = CampusBusDriver.Tests.EditMode.Traffic.Simulation.TrafficSimulationTestHelpers.SpawnStateOnLane(
                    1, evaluator, ida03L1, startDist, initialSpeedMps: 10f);
                state.PlannedTransition = ida03EndTr;
                state.HasLockedRouteDecision = false;

                var tuning = new TrafficSimulationTuning(
                    enableAfluenteExits: true,
                    afluenteExitProbability: 1.0f,
                    afluenteTransitConnectorProbability: 1.0f);
                brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, new SeededTrafficRandom(7), 0.05f, 0);
                Assert.That(state.PlannedTransition?.ToLaneId, Does.StartWith("Afluente_02E_IdaCanovas_2c_Sep_30kmh_"),
                    $"Ida_03 -> Afluente_02E debe ser seleccionable por PlanRouteAhead incluso con Ida_03 -> Ida_04 dentro de 45 m (trigDist={trigDist:F1}m, total={ida03L1.TotalLengthMeters:F1}m, startDist={startDist:F1}m).");

                // 3. TrafficManager en CaceresCampusIntegrated.unity tiene los nuevos valores calibrados
                TrafficSimulationManager trafficManager = FindInScene<TrafficSimulationManager>(scene);
                Assert.That(trafficManager, Is.Not.Null, "Falta TrafficSimulationManager en CaceresCampusIntegrated.");
                var so = new SerializedObject(trafficManager);
                Assert.That(so.FindProperty("_targetActiveVehicles").intValue, Is.EqualTo(13));
                Assert.That(so.FindProperty("_maxActiveVehicles").intValue, Is.EqualTo(17));
                Assert.That(so.FindProperty("_initialPrepopulateCount").intValue, Is.EqualTo(9));
                Assert.That(so.FindProperty("_afluenteExitProbability").floatValue, Is.EqualTo(0.30f).Within(1e-4f));
                Assert.That(so.FindProperty("_poolCapacity").intValue, Is.GreaterThanOrEqualTo(32));
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        private static TrafficLaneTransition FindTransition(TrafficNetworkGraph graph, string fromLaneId, string toLaneId)
        {
            var outgoing = graph.GetOutgoingTransitions(fromLaneId);
            for (int i = 0; i < outgoing.Count; i++)
            {
                if (string.Equals(outgoing[i].ToLaneId, toLaneId, System.StringComparison.OrdinalIgnoreCase))
                {
                    return outgoing[i];
                }
            }
            return null;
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

        private static void AssertTransitionExists(TrafficNetworkGraph graph, string fromLaneId, string toLaneId)
        {
            var outgoing = graph.GetOutgoingTransitions(fromLaneId);
            bool found = false;
            for (int i = 0; i < outgoing.Count; i++)
            {
                if (string.Equals(outgoing[i].ToLaneId, toLaneId, System.StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }

            Assert.That(found, Is.True, $"Debe existir transición '{fromLaneId}' -> '{toLaneId}'.");
        }

        private static void AssertTransitionAbsent(TrafficNetworkGraph graph, string fromLaneId, string toLaneId)
        {
            var outgoing = graph.GetOutgoingTransitions(fromLaneId);
            bool found = false;
            for (int i = 0; i < outgoing.Count; i++)
            {
                if (string.Equals(outgoing[i].ToLaneId, toLaneId, System.StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }

            Assert.That(found, Is.False, $"No debe existir transición directa '{fromLaneId}' -> '{toLaneId}'.");
        }

        [Test]
        public void IntegratedScene_TrafficManagerAfluenteProbabilityAndVuelta27LandingBeforeAfluente11Trigger()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                TrafficSimulationManager manager = FindInScene<TrafficSimulationManager>(scene);
                Assert.That(manager, Is.Not.Null, "Falta TrafficSimulationManager en CaceresCampusIntegrated.");

                SerializedObject so = new SerializedObject(manager);
                SerializedProperty probProp = so.FindProperty("_afluenteTransitConnectorProbability");
                Assert.That(probProp, Is.Not.Null);
                Assert.That(probProp.floatValue, Is.GreaterThanOrEqualTo(0.35f),
                    "_afluenteTransitConnectorProbability debe ser >= 0.35f en CaceresCampusIntegrated.");

                TrafficNetworkSceneAnchor anchor = FindInScene<TrafficNetworkSceneAnchor>(scene);
                Assert.That(anchor, Is.Not.Null);
                TrafficNetworkGraph graph = anchor.GetOrBuildGraph();

                TrafficLaneDefinition v27 = null;
                for (int i = 0; i < graph.Lanes.Count; i++)
                {
                    if (graph.Lanes[i].LaneId.StartsWith("Vuelta_27_Civil_1c_Sep_90kmh_L0", System.StringComparison.Ordinal))
                    {
                        v27 = graph.Lanes[i];
                        break;
                    }
                }
                Assert.That(v27, Is.Not.Null, "Debe existir Vuelta_27_Civil_1c_Sep_90kmh_L0.");

                TrafficLaneTransition incomingToV27 = null;
                for (int i = 0; i < graph.Transitions.Count; i++)
                {
                    if (string.Equals(graph.Transitions[i].ToLaneId, v27.LaneId, System.StringComparison.Ordinal))
                    {
                        incomingToV27 = graph.Transitions[i];
                        break;
                    }
                }
                Assert.That(incomingToV27, Is.Not.Null, "Debe existir una transición entrante a Vuelta_27.");

                TrafficLaneTransition v27ToAfluente11 = null;
                var outgoing = graph.GetOutgoingTransitions(v27.LaneId);
                for (int i = 0; i < outgoing.Count; i++)
                {
                    if (outgoing[i].ToLaneId.StartsWith("Afluente_11_", System.StringComparison.Ordinal))
                    {
                        v27ToAfluente11 = outgoing[i];
                        break;
                    }
                }
                Assert.That(v27ToAfluente11, Is.Not.Null, "Debe existir transición Vuelta_27 -> Afluente_11.");

                float incomingLandingDist = v27.Samples[incomingToV27.ToSampleIndex].DistanceAlongLaneMeters;
                float afluente11TriggerDist = v27.Samples[v27ToAfluente11.FromSampleIndex].DistanceAlongLaneMeters;

                Assert.That(incomingLandingDist, Is.LessThan(afluente11TriggerDist),
                    $"El punto de aterrizaje entrante en Vuelta_27 ({incomingLandingDist:F1}m) debe quedar antes del trigger de Afluente_11 ({afluente11TriggerDist:F1}m).");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_CrosswalkZonesHaveWavesEnabled()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                var crosswalks = new System.Collections.Generic.List<CrosswalkZone>();
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    crosswalks.AddRange(roots[i].GetComponentsInChildren<CrosswalkZone>(true));
                }

                Assert.That(crosswalks.Count, Is.GreaterThan(0), "Debe existir al menos un CrosswalkZone en CaceresCampusIntegrated.");
                for (int i = 0; i < crosswalks.Count; i++)
                {
                    Assert.That(
                        crosswalks[i].UseWaves,
                        Is.True,
                        $"El CrosswalkZone '{crosswalks[i].gameObject.name}' en CaceresCampusIntegrated debe tener UseWaves == true.");
                }
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_CampusBusHasInterpolateRigidbody_AndCameraFollowTargetsBus()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                GameObject busGo = FindObjectInScene(scene, "CampusBus");
                Assert.That(busGo, Is.Not.Null, "Falta 'CampusBus' en CaceresCampusIntegrated.");

                Rigidbody busRb = busGo.GetComponent<Rigidbody>();
                Assert.That(busRb, Is.Not.Null, "'CampusBus' debe tener un componente Rigidbody.");
                Assert.That(
                    busRb.interpolation,
                    Is.EqualTo(RigidbodyInterpolation.Interpolate),
                    "El Rigidbody de 'CampusBus' debe tener interpolation == RigidbodyInterpolation.Interpolate.");

                GameObject mainCamGo = FindObjectInScene(scene, "Main Camera");
                Assert.That(mainCamGo, Is.Not.Null, "Falta 'Main Camera' en CaceresCampusIntegrated.");

                CameraFollow cameraFollow = mainCamGo.GetComponent<CameraFollow>();
                Assert.That(cameraFollow, Is.Not.Null, "'Main Camera' debe tener un componente CameraFollow.");
                Assert.That(
                    cameraFollow.Target,
                    Is.EqualTo(busGo.transform),
                    "CameraFollow.Target en 'Main Camera' debe apuntar al Transform de 'CampusBus'.");
                Assert.That(
                    cameraFollow.SmoothSpeed,
                    Is.GreaterThan(0f),
                    "CameraFollow._smoothSpeed debe ser > 0f en CaceresCampusIntegrated.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_HasSpeedLimiterHudStopRequestPilotClockTag_AndTrafficNetworkLinked()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                ShiftSessionController session = FindInScene<ShiftSessionController>(scene);
                Assert.That(session, Is.Not.Null, "Falta ShiftSessionController en CaceresCampusIntegrated.");

                SerializedObject sessionSo = new SerializedObject(session);
                SerializedProperty trafficNetProp = sessionSo.FindProperty("_trafficNetworkAsset");
                Assert.That(trafficNetProp, Is.Not.Null, "No se encontró _trafficNetworkAsset en ShiftSessionController.");
                Assert.That(trafficNetProp.objectReferenceValue, Is.Not.Null,
                    "ShiftSessionController._trafficNetworkAsset debe estar enlazado en CaceresCampusIntegrated.");

                GameObject canvas = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvas, Is.Not.Null, "Falta Canvas_HUD en CaceresCampusIntegrated.");

                Assert.That(FindDescendantByName(canvas, "Indicator_SpeedLimiter"), Is.Not.Null,
                    "Falta 'Indicator_SpeedLimiter' en Canvas_HUD.");
                Assert.That(FindDescendantByName(canvas, "Panel_ClockScheduleTag"), Is.Not.Null,
                    "Falta 'Panel_ClockScheduleTag' en Canvas_HUD.");
                Assert.That(FindDescendantByName(canvas, "Text_StopRequestedPilot"), Is.Not.Null,
                    "Falta 'Text_StopRequestedPilot' en Canvas_HUD.");
                Assert.That(FindDescendantByName(canvas, "Img_NextStopBorder"), Is.Not.Null,
                    "Falta 'Img_NextStopBorder' en Canvas_HUD.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_ContainsDayNightLightingAndBusHeadlights_ConfiguredWithoutSpotShadows()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                DayNightLightingController lightingController = FindInScene<DayNightLightingController>(scene);
                Assert.That(lightingController, Is.Not.Null, "Falta DayNightLightingController en CaceresCampusIntegrated.");

                ShiftSessionController sessionController = FindInScene<ShiftSessionController>(scene);
                Assert.That(sessionController, Is.Not.Null, "Falta ShiftSessionController en CaceresCampusIntegrated.");

                GameObject busGo = FindObjectInScene(scene, "CampusBus");
                Assert.That(busGo, Is.Not.Null, "Falta 'CampusBus' en CaceresCampusIntegrated.");

                BusHeadlightsController headlights = busGo.GetComponent<BusHeadlightsController>();
                Assert.That(headlights, Is.Not.Null, "'CampusBus' debe tener componente BusHeadlightsController.");
                Assert.That(headlights.LeftSpotLight, Is.Not.Null, "BusHeadlightsController.LeftSpotLight debe estar asignado.");
                Assert.That(headlights.RightSpotLight, Is.Not.Null, "BusHeadlightsController.RightSpotLight debe estar asignado.");
                Assert.That(headlights.LeftSpotLight.type, Is.EqualTo(LightType.Spot));
                Assert.That(headlights.RightSpotLight.type, Is.EqualTo(LightType.Spot));
                Assert.That(headlights.LeftSpotLight.shadows, Is.EqualTo(LightShadows.None), "LeftSpotLight debe tener LightShadows.None.");
                Assert.That(headlights.RightSpotLight.shadows, Is.EqualTo(LightShadows.None), "RightSpotLight debe tener LightShadows.None.");
                Assert.That(headlights.LeftSpotLight.enabled, Is.False, "LeftSpotLight debe estar apagado por defecto en la escena.");
                Assert.That(headlights.RightSpotLight.enabled, Is.False, "RightSpotLight debe estar apagado por defecto en la escena.");

                var lightingSo = new SerializedObject(lightingController);
                Assert.That(lightingSo.FindProperty("_sessionController").objectReferenceValue, Is.EqualTo(sessionController),
                    "DayNightLightingController._sessionController debe estar enlazado al ShiftSessionController de la escena.");
                Light sunLight = lightingSo.FindProperty("_sunLight").objectReferenceValue as Light;
                Assert.That(sunLight, Is.Not.Null, "DayNightLightingController._sunLight debe estar enlazado.");
                Assert.That(sunLight.type, Is.EqualTo(LightType.Directional), "DayNightLightingController._sunLight debe ser Directional.");
                Assert.That(lightingSo.FindProperty("_skyboxTemplateMaterial").objectReferenceValue, Is.Not.Null,
                    "DayNightLightingController._skyboxTemplateMaterial debe estar enlazado.");
                Assert.That(lightingSo.FindProperty("_globalVolume").objectReferenceValue, Is.Not.Null,
                    "DayNightLightingController._globalVolume debe estar enlazado.");
                Assert.That(lightingSo.FindProperty("_busHeadlights").objectReferenceValue, Is.EqualTo(headlights),
                    "DayNightLightingController._busHeadlights debe apuntar al BusHeadlightsController de CampusBus.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void IntegratedScene_HasShiftInfoPanelWiredToHud_AndPreservesRefTraficoAndAnnouncementClips()
        {
            Scene scene = _integratedScene;
            const bool openedByTest = false;
            try
            {
                GameObject canvas = FindObjectInScene(scene, "Canvas_HUD");
                Assert.That(canvas, Is.Not.Null, "Falta Canvas_HUD en CaceresCampusIntegrated.");

                DrivingHUDController hud = FindInScene<DrivingHUDController>(scene);
                Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en CaceresCampusIntegrated.");

                GameObject shiftInfoGo = FindDescendantByName(canvas, "Panel_ShiftInfo");
                Assert.That(shiftInfoGo, Is.Not.Null, "Falta Panel_ShiftInfo en Canvas_HUD.");

                RectTransform shiftInfoRt = shiftInfoGo.GetComponent<RectTransform>();
                Assert.That(shiftInfoRt, Is.Not.Null);
                Assert.That(shiftInfoRt.anchoredPosition, Is.EqualTo(new Vector2(30f, -40f)));
                Assert.That(shiftInfoRt.sizeDelta.x, Is.LessThanOrEqualTo(330f));

                Canvas subCanvas = shiftInfoGo.GetComponent<Canvas>();
                Assert.That(subCanvas, Is.Not.Null, "Panel_ShiftInfo debe tener su propio sub-Canvas.");
                Assert.That(subCanvas.overrideSorting, Is.False, "Panel_ShiftInfo sub-Canvas debe tener overrideSorting == false.");

                GameObject pauseMenuGo = FindDescendantByName(canvas, "Panel_PauseMenu");
                GameObject shiftSummaryGo = FindDescendantByName(canvas, "Panel_ShiftSummary");
                Assert.That(pauseMenuGo, Is.Not.Null, "Falta Panel_PauseMenu en Canvas_HUD.");
                Assert.That(shiftSummaryGo, Is.Not.Null, "Falta Panel_ShiftSummary en Canvas_HUD.");
                Assert.That(shiftInfoGo.transform.GetSiblingIndex(), Is.LessThan(pauseMenuGo.transform.GetSiblingIndex()),
                    "Panel_ShiftInfo debe ser hermano anterior a Panel_PauseMenu.");
                Assert.That(shiftInfoGo.transform.GetSiblingIndex(), Is.LessThan(shiftSummaryGo.transform.GetSiblingIndex()),
                    "Panel_ShiftInfo debe ser hermano anterior a Panel_ShiftSummary.");

                GameObject passengersGo = FindDescendantByName(shiftInfoGo, "Text_InfoPassengers");
                GameObject remainingGo = FindDescendantByName(shiftInfoGo, "Text_InfoRemainingStops");
                GameObject repRowGo = FindDescendantByName(shiftInfoGo, "Row_InfoReputation");
                Assert.That(repRowGo, Is.Not.Null, "Falta Row_InfoReputation en Panel_ShiftInfo.");
                GameObject repIndexGo = FindDescendantByName(repRowGo, "Text_InfoReputationIndex");
                GameObject trendIconGo = FindDescendantByName(repRowGo, "Icon_InfoReputationTrend");
                Assert.That(passengersGo, Is.Not.Null);
                Assert.That(remainingGo, Is.Not.Null);
                Assert.That(repIndexGo, Is.Not.Null);
                Assert.That(trendIconGo, Is.Not.Null);

                UnityEngine.UI.Image trendImage = trendIconGo.GetComponent<UnityEngine.UI.Image>();
                Assert.That(trendImage, Is.Not.Null);
                Assert.That(trendImage.rectTransform.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
                Assert.That(trendImage.enabled, Is.True);
                Assert.That(trendImage.sprite, Is.Not.Null);
                string spritePath = AssetDatabase.GetAssetPath(trendImage.sprite);
                Assert.That(spritePath, Does.EndWith("hud-trend-triangle.png"),
                    "Icon_InfoReputationTrend debe tener asignado hud-trend-triangle.png.");

                SerializedObject hudSo = new SerializedObject(hud);
                Assert.That(hudSo.FindProperty("_shiftInfoPanel").objectReferenceValue, Is.EqualTo(shiftInfoGo));
                Assert.That(hudSo.FindProperty("_infoPassengersValueText").objectReferenceValue, Is.EqualTo(passengersGo.GetComponent<TMPro.TMP_Text>()));
                Assert.That(hudSo.FindProperty("_infoRemainingStopsValueText").objectReferenceValue, Is.EqualTo(remainingGo.GetComponent<TMPro.TMP_Text>()));
                Assert.That(hudSo.FindProperty("_infoReputationIndexValueText").objectReferenceValue, Is.EqualTo(repIndexGo.GetComponent<TMPro.TMP_Text>()));
                Assert.That(hudSo.FindProperty("_infoReputationTrendIcon").objectReferenceValue, Is.EqualTo(trendImage));

                SerializedProperty clipsProp = hudSo.FindProperty("_nextStopAnnouncementClips");
                Assert.That(clipsProp, Is.Not.Null);
                Assert.That(clipsProp.arraySize, Is.EqualTo(22), "Debe preservar los 22 clips en _nextStopAnnouncementClips.");
                for (int i = 0; i < clipsProp.arraySize; i++)
                {
                    Assert.That(clipsProp.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null,
                        $"Clip de anuncio de parada {i} debe permanecer asignado.");
                }

                GameObject refTrafico = FindObjectInScene(scene, "Ref_Trafico");
                Assert.That(refTrafico, Is.Not.Null, "Falta el contenedor Ref_Trafico en CaceresCampusIntegrated.");
                Assert.That(refTrafico.activeSelf, Is.False, "Ref_Trafico debe permanecer inactivo en la escena integrada.");
            }
            finally
            {
                CloseIfOpened(scene, openedByTest);
            }
        }
    }
}
