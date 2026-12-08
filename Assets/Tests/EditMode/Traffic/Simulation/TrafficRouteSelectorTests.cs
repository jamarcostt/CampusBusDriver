using System;
using NUnit.Framework;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    public sealed class TrafficRouteSelectorTests
    {
        [Test]
        public void SelectNextTransition_MainRoadPrevalenceOverAfluenteExitSink_AndZeroExitsWhenDisabled()
        {
            TrafficLaneDefinition mainIn = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_In", "T_MainIn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f);

            TrafficLaneDefinition mainOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Out", "T_MainOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 65f), new TrafficPoint3(0f, 0f, 1f), 60f);

            TrafficLaneDefinition afluenteSink = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Sink", "T_AflSink", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 40f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition contTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, mainOut, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, 6, afluenteSink, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { mainIn, mainOut, afluenteSink },
                new[] { contTr, branchTr },
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole("Afl_Sink"), Is.EqualTo(TrafficLaneRole.AfluenteExitSink));

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(42);

            var enabledTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0.20f);
            int mainCount = 0;
            int exitCount = 0;

            for (int i = 0; i < 200; i++)
            {
                TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(i + 1, evaluator, mainIn, 20f);
                TrafficLaneTransition chosen = selector.SelectNextTransition(mainIn, state, enabledTuning, rng);
                Assert.That(chosen, Is.Not.Null);
                if (chosen.ToLaneId == "Main_Out") mainCount++;
                else if (chosen.ToLaneId == "Afl_Sink") exitCount++;
            }

            Assert.That(mainCount, Is.GreaterThan(exitCount));
            Assert.That(mainCount, Is.GreaterThan(120));
            Assert.That(exitCount, Is.GreaterThan(10));

            // Con EnableAfluenteExits == false -> 0% desvíos
            var disabledTuning = new TrafficSimulationTuning(enableAfluenteExits: false, afluenteExitProbability: 0.20f);
            for (int i = 0; i < 100; i++)
            {
                TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(i + 1000, evaluator, mainIn, 20f);
                TrafficLaneTransition chosen = selector.SelectNextTransition(mainIn, state, disabledTuning, rng);
                Assert.That(chosen, Is.Not.Null);
                Assert.That(chosen.ToLaneId, Is.EqualTo("Main_Out"));
            }
        }

        [Test]
        public void SelectRoundaboutExit_SupportsIdaVueltaAndAfluente_AndFollowsLoopUntilChosenExit()
        {
            TrafficLaneDefinition rotonda = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rot_0", "T_Rot", TrafficPoint3.Zero, 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficLaneDefinition idaOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_Out", "T_IdaOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 28f), new TrafficPoint3(0f, 0f, 1f), 60f);

            TrafficLaneDefinition vueltaOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_Out", "T_VueltaOut", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, -28f), new TrafficPoint3(0f, 0f, -1f), 60f);

            TrafficLaneDefinition afluenteOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Out", "T_AflOut", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(28f, 0f, 0f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition loopTr = new TrafficLaneTransition(
                rotonda.LaneId, rotonda.Samples.Count - 1, rotonda.LaneId, 0, TrafficTransitionKind.RoundaboutLoop, 1f, 1f);
            TrafficLaneTransition exitIda = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 9, idaOut, 0, TrafficTransitionKind.RoundaboutExit);
            TrafficLaneTransition exitVuelta = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 27, vueltaOut, 0, TrafficTransitionKind.RoundaboutExit);
            TrafficLaneTransition exitAfluente = TrafficSimulationTestHelpers.CreateTransition(
                rotonda, 0, afluenteOut, 0, TrafficTransitionKind.RoundaboutExit);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda, idaOut, vueltaOut, afluenteOut },
                new[] { loopTr, exitIda, exitVuelta, exitAfluente },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(123);

            var enabledTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0.25f, mainRoadRouteWeight: 0.80f);
            int idaCount = 0, vueltaCount = 0, aflCount = 0;

            for (int i = 0; i < 200; i++)
            {
                TrafficLaneTransition chosen = selector.SelectRoundaboutExit(rotonda, "Ida_In", enabledTuning, rng);
                Assert.That(chosen, Is.Not.Null);
                if (chosen.ToLaneId == "Ida_Out") idaCount++;
                else if (chosen.ToLaneId == "Vuelta_Out") vueltaCount++;
                else if (chosen.ToLaneId == "Afl_Out") aflCount++;
            }

            Assert.That(idaCount, Is.GreaterThan(0));
            Assert.That(vueltaCount, Is.GreaterThan(0));
            Assert.That(aflCount, Is.GreaterThan(0));

            // Deshabilitado -> nunca elige afluente
            var disabledTuning = new TrafficSimulationTuning(enableAfluenteExits: false);
            for (int i = 0; i < 100; i++)
            {
                TrafficLaneTransition chosen = selector.SelectRoundaboutExit(rotonda, "Ida_In", disabledTuning, rng);
                Assert.That(chosen.ToLaneId, Is.Not.EqualTo("Afl_Out"));
            }

            // Seguir RoundaboutLoop cuando la salida elegida (Vuelta en muestra 27) está lejos (> 35 m)
            float exitVueltaDist = rotonda.Samples[27].DistanceAlongLaneMeters;
            TrafficVehicleState stateFarFromExit = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, rotonda, 5f);
            stateFarFromExit.PendingRoundaboutExitTransition = exitVuelta;

            TrafficLaneTransition nextFar = selector.SelectNextTransition(rotonda, stateFarFromExit, enabledTuning, rng);
            Assert.That(nextFar.Kind, Is.EqualTo(TrafficTransitionKind.RoundaboutLoop));

            // Cuando está próximo (<= 35 m), toma la salida elegida
            float nearDist = Math.Max(0f, exitVueltaDist - 15f);
            TrafficVehicleState stateNearExit = TrafficSimulationTestHelpers.SpawnStateOnLane(2, evaluator, rotonda, nearDist);
            stateNearExit.PendingRoundaboutExitTransition = exitVuelta;

            TrafficLaneTransition nextNear = selector.SelectNextTransition(rotonda, stateNearExit, enabledTuning, rng);
            Assert.That(nextNear, Is.SameAs(exitVuelta));
        }

        [Test]
        public void SelectNextTransition_AfluenteTransitConnector_ContinuesToExitWithoutDespawning()
        {
            TrafficLaneDefinition mainIn = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_In", "T_MainIn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 40f);
            TrafficLaneDefinition connector = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Transit", "T_AflTransit", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(0f, 0f, 45f), new TrafficPoint3(0f, 0f, 1f), 40f);
            TrafficLaneDefinition mainOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Out", "T_MainOut", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 90f), new TrafficPoint3(0f, 0f, 1f), 40f);

            TrafficLaneTransition inTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, connector, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition outTr = TrafficSimulationTestHelpers.CreateTransition(
                connector, connector.Samples.Count - 1, mainOut, 0, TrafficTransitionKind.BranchEntry);

            var graph = new TrafficNetworkGraph(
                new[] { mainIn, connector, mainOut },
                new[] { inTr, outTr },
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole("Afl_Transit"), Is.EqualTo(TrafficLaneRole.AfluenteTransitConnector));
            Assert.That(graph.CanDespawnAtLaneEnd("Afl_Transit"), Is.False);

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(7);
            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, connector, 25f);

            TrafficLaneTransition next = selector.SelectNextTransition(connector, state, TrafficSimulationTuning.Default, rng);
            Assert.That(next, Is.SameAs(outTr));
            Assert.That(next.ToLaneId, Is.EqualTo("Main_Out"));
        }

        [Test]
        public void SelectNextTransition_AfluenteTransitConnector_SelectedViaBranchExitEvenWhenEnableAfluenteExitsIsFalse()
        {
            TrafficLaneDefinition mainIn = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_In", "T_MainIn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition mainOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Out", "T_MainOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 65f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition afluente11 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_11_SubidaCampus_1c_Sep_70kmh_L0", "Afluente_11_SubidaCampus_1c_Sep_70kmh", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(6f, 0f, 45f), new TrafficPoint3(1f, 0f, 0f), 50f);
            TrafficLaneDefinition vueltaOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_Out", "T_VueltaOut", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(60f, 0f, 45f), new TrafficPoint3(0f, 0f, -1f), 50f);

            TrafficLaneTransition contTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, mainOut, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition branchTransitTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, 8, afluente11, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition entryOutTr = TrafficSimulationTestHelpers.CreateTransition(
                afluente11, afluente11.Samples.Count - 1, vueltaOut, 0, TrafficTransitionKind.BranchEntry);

            var graph = new TrafficNetworkGraph(
                new[] { mainIn, mainOut, afluente11, vueltaOut },
                new[] { contTr, branchTransitTr, entryOutTr },
                Array.Empty<TrafficValidationDiagnostic>());

            Assert.That(graph.GetLaneRole(afluente11.LaneId), Is.EqualTo(TrafficLaneRole.AfluenteTransitConnector));

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(55);
            var tuning = new TrafficSimulationTuning(enableAfluenteExits: false, afluenteTransitConnectorProbability: 0.35f);

            int transitSelected = 0;
            for (int i = 0; i < 200; i++)
            {
                TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(i + 1, evaluator, mainIn, 20f);
                TrafficLaneTransition chosen = selector.SelectNextTransition(mainIn, state, tuning, rng);
                Assert.That(chosen, Is.Not.Null);
                if (chosen.ToLaneId == afluente11.LaneId)
                {
                    transitSelected++;
                }
            }

            Assert.That(transitSelected, Is.GreaterThan(30),
                "AfluenteTransitConnector debe poder seleccionarse vía BranchExit aunque EnableAfluenteExits == false.");
        }

        [Test]
        public void SelectNextTransition_MandatorySingleBranchExit_AlwaysTakesBranchExitNeverNull()
        {
            TrafficLaneDefinition vuelta23 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_23_L1", "Vuelta_23", TrafficDirectionKind.Vuelta, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition afluente09 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_09_L0", "Afluente_09", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 62f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition mandatoryBranch = TrafficSimulationTestHelpers.CreateTransition(
                vuelta23, vuelta23.Samples.Count - 1, afluente09, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { vuelta23, afluente09 },
                new[] { mandatoryBranch },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(99);
            var tuning = new TrafficSimulationTuning(enableAfluenteExits: false, afluenteExitProbability: 0f);

            for (int i = 0; i < 100; i++)
            {
                TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(i + 1, evaluator, vuelta23, 50f);
                TrafficLaneTransition chosen = selector.SelectNextTransition(vuelta23, state, tuning, rng);
                Assert.That(chosen, Is.SameAs(mandatoryBranch), "Si la única salida es BranchExit, debe tomarse el 100% de las veces.");
            }
        }

        [Test]
        public void SelectNextTransition_WithinLast40Meters_FreezesBranchDecisionPerJunction()
        {
            TrafficLaneDefinition mainIn = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_In", "T_MainIn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 80f);
            TrafficLaneDefinition mainOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Out", "T_MainOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 85f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition aflSink = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_Sink", "T_AflSink", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(6f, 0f, 80f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition contTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, mainOut, 0, TrafficTransitionKind.Continuation);
            TrafficLaneTransition branchTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, aflSink, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { mainIn, mainOut, aflSink },
                new[] { contTr, branchTr },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            // Probabilidad 0 en primera evaluación -> decide Main_Out y marca la bifurcación como evaluada
            var rng = new SeededTrafficRandom(1);
            var firstEvalTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0f);
            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, mainIn, 45f); // 35m antes del final (<= 40m)

            TrafficLaneTransition first = selector.SelectNextTransition(mainIn, state, firstEvalTuning, rng);
            Assert.That(first, Is.SameAs(contTr));

            // Aunque avancemos dentro de los últimos 40m y subamos la probabilidad a 1.0, la decisión ya quedó congelada
            var alwaysExitTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 1.0f);
            for (float d = 48f; d <= 78f; d += 5f)
            {
                state.DistanceAlongLaneMeters = d;
                TrafficLaneTransition subsequent = selector.SelectNextTransition(mainIn, state, alwaysExitTuning, rng);
                Assert.That(subsequent, Is.SameAs(contTr), $"La decisión debe seguir congelada en d={d}m.");
            }
        }

        [Test]
        public void SelectNextTransition_TwoBranchExitsOnSameLane_EvaluatesSecondAfterRejectingFirst()
        {
            TrafficLaneDefinition mainIn = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_In", "T_MainIn", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f);
            TrafficLaneDefinition mainOut = TrafficSimulationTestHelpers.CreateStraightLane(
                "Main_Out", "T_MainOut", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition aflFirst = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_20m", "T_Afl20", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 20f), new TrafficPoint3(1f, 0f, 0f), 40f);
            TrafficLaneDefinition aflSecond = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afl_55m", "T_Afl55", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 55f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition contTr = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, mainIn.Samples.Count - 1, mainOut, 0, TrafficTransitionKind.Continuation);
            // Sample 4 -> 20m, Sample 11 -> 55m
            TrafficLaneTransition branch1 = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, 4, aflFirst, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition branch2 = TrafficSimulationTestHelpers.CreateTransition(
                mainIn, 11, aflSecond, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { mainIn, mainOut, aflFirst, aflSecond },
                new[] { contTr, branch1, branch2 },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(77);

            // Rechaza la primera bifurcación (20m) estando en d=10m
            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, mainIn, 10f);
            var rejectTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0f);
            TrafficLaneTransition firstEval = selector.SelectNextTransition(mainIn, state, rejectTuning, rng);
            Assert.That(firstEval, Is.SameAs(contTr));
            Assert.That(state.LastEvaluatedBranchSampleIndex, Is.EqualTo(4));

            // Avanza pasado el primer BranchExit (d=30m) y con probabilidad 1.0 evalúa y selecciona el segundo (55m)
            state.DistanceAlongLaneMeters = 30f;
            var acceptTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 1.0f);
            TrafficLaneTransition secondEval = selector.SelectNextTransition(mainIn, state, acceptTuning, rng);
            Assert.That(secondEval, Is.SameAs(branch2), "Tras rechazar el primer BranchExit (20m), el segundo (55m) debe seguir siendo evaluado y seleccionado.");
        }

        [Test]
        public void PlanRouteAhead_BranchExitWithinLast45Meters_ReEvaluatesAndSelectsAfluenteEvenWhenEndTransitionPlanned()
        {
            TrafficLaneDefinition ida03 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_L1", "Ida_03", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(3.5f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 100f, sampleStepMeters: 5f);
            TrafficLaneDefinition ida04 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_04_L0", "Ida_04", TrafficDirectionKind.Ida, 0, 1,
                new TrafficPoint3(0f, 0f, 105f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition afluente02E = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_02E_L0", "Afluente_02E", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(8f, 0f, 80f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition mergeTo04 = TrafficSimulationTestHelpers.CreateTransition(
                ida03, ida03.Samples.Count - 1, ida04, 0, TrafficTransitionKind.Merge);
            // BranchExit en muestra 16 -> 80m (dentro de los últimos 45m del carril de 100m)
            TrafficLaneTransition branch02E = TrafficSimulationTestHelpers.CreateTransition(
                ida03, 16, afluente02E, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { ida03, ida04, afluente02E },
                new[] { mergeTo04, branch02E },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var brain = new TrafficAgentBrain(graph, evaluator, selector);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);

            int branchChosenCount = 0;
            var tuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0.30f);

            for (int i = 0; i < 200; i++)
            {
                TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(i + 1, evaluator, ida03, 62f);
                // PlannedTransition ya poblado con la transición de fin de carril (Ida_03 -> Ida_04)
                state.PlannedTransition = mergeTo04;
                state.HasLockedRouteDecision = false;

                brain.EvaluateTick(state, TrafficBusSnapshot.Invalid, occupancy, tuning, new SeededTrafficRandom(i + 1), 0.05f, 0);
                if (state.PlannedTransition == branch02E)
                {
                    branchChosenCount++;
                }
            }

            Assert.That(branchChosenCount, Is.InRange(35, 90),
                $"PlanRouteAhead debe evaluar Afluente_02E dentro de los últimos 45m según AfluenteExitProbability=0.30 aunque PlannedTransition ya apuntara a Ida_04 (seleccionado {branchChosenCount}/200).");
        }

        [Test]
        public void SelectNextTransition_ThreeSequentialBranchExits_AdvancesEvaluatedBranchMaxDistMonotonicallyWithoutPingPong()
        {
            TrafficLaneDefinition vuelta30C = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_30C_L1", "Vuelta_30C", TrafficDirectionKind.Vuelta, 1, 2,
                new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 140f, sampleStepMeters: 5f);
            TrafficLaneDefinition vuelta31 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Vuelta_31_L0", "Vuelta_31", TrafficDirectionKind.Vuelta, 0, 1,
                new TrafficPoint3(0f, 0f, 145f), new TrafficPoint3(0f, 0f, 1f), 50f);

            TrafficLaneDefinition afl15A = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_15A_L0", "Afluente_15A", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 25f), new TrafficPoint3(1f, 0f, 0f), 40f);
            TrafficLaneDefinition afl15B = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_15B_L0", "Afluente_15B", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 65f), new TrafficPoint3(1f, 0f, 0f), 40f);
            TrafficLaneDefinition afl15C = TrafficSimulationTestHelpers.CreateStraightLane(
                "Afluente_15C_L0", "Afluente_15C", TrafficDirectionKind.Afluente, 0, 1,
                new TrafficPoint3(5f, 0f, 105f), new TrafficPoint3(1f, 0f, 0f), 40f);

            TrafficLaneTransition contTr = TrafficSimulationTestHelpers.CreateTransition(
                vuelta30C, vuelta30C.Samples.Count - 1, vuelta31, 0, TrafficTransitionKind.Continuation);
            // Muestras 5 (25 m), 13 (65 m), 21 (105 m)
            TrafficLaneTransition brA = TrafficSimulationTestHelpers.CreateTransition(vuelta30C, 5, afl15A, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition brB = TrafficSimulationTestHelpers.CreateTransition(vuelta30C, 13, afl15B, 0, TrafficTransitionKind.BranchExit);
            TrafficLaneTransition brC = TrafficSimulationTestHelpers.CreateTransition(vuelta30C, 21, afl15C, 0, TrafficTransitionKind.BranchExit);

            var graph = new TrafficNetworkGraph(
                new[] { vuelta30C, vuelta31, afl15A, afl15B, afl15C },
                new[] { contTr, brA, brB, brC },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var rng = new SeededTrafficRandom(303);

            TrafficVehicleState state = TrafficSimulationTestHelpers.SpawnStateOnLane(1, evaluator, vuelta30C, 5f);
            var rejectTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 0f);

            // Evalúa y rechaza 15A (25 m)
            TrafficLaneTransition t1 = selector.SelectNextTransition(vuelta30C, state, rejectTuning, rng);
            Assert.That(t1, Is.SameAs(contTr));
            Assert.That(state.EvaluatedBranchLaneId, Is.EqualTo(vuelta30C.LaneId));
            Assert.That(state.EvaluatedBranchMaxDistMeters, Is.EqualTo(25f).Within(0.1f));

            // Repetir en la misma zona (10m) incluso con prob=1.0 no debe re-evaluar 15A (sin ping-pong)
            var acceptTuning = new TrafficSimulationTuning(enableAfluenteExits: true, afluenteExitProbability: 1.0f);
            state.DistanceAlongLaneMeters = 10f;
            TrafficLaneTransition t1Repeat = selector.SelectNextTransition(vuelta30C, state, acceptTuning, rng);
            Assert.That(t1Repeat, Is.SameAs(contTr));
            Assert.That(state.EvaluatedBranchMaxDistMeters, Is.EqualTo(25f).Within(0.1f));

            // Avanza a 30m (en horizonte de 15B=65m) y rechaza 15B
            state.DistanceAlongLaneMeters = 30f;
            TrafficLaneTransition t2 = selector.SelectNextTransition(vuelta30C, state, rejectTuning, rng);
            Assert.That(t2, Is.SameAs(contTr));
            Assert.That(state.EvaluatedBranchMaxDistMeters, Is.EqualTo(65f).Within(0.1f));

            // Avanza a 70m (en horizonte de 15C=105m) y acepta 15C
            state.DistanceAlongLaneMeters = 70f;
            TrafficLaneTransition t3 = selector.SelectNextTransition(vuelta30C, state, acceptTuning, rng);
            Assert.That(t3, Is.SameAs(brC));
            Assert.That(state.EvaluatedBranchMaxDistMeters, Is.EqualTo(105f).Within(0.1f));
        }

        [Test]
        public void SelectRoundaboutExit_TwoLaneExitIda03_BalancesAcrossBothLanesAndPrefersClearLane()
        {
            TrafficLaneDefinition rotonda02 = TrafficSimulationTestHelpers.CreateCircularRoundaboutLane(
                "Rotonda_02", "Rotonda_02_T", TrafficPoint3.Zero, 25f, sampleCount: 36, speedLimitKmh: 30f);

            TrafficLaneDefinition ida03L0 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_2c_L0", "Ida_03_2c", TrafficDirectionKind.Ida, 0, 2,
                new TrafficPoint3(-1.75f, 0f, 28f), new TrafficPoint3(0f, 0f, 1f), 60f);
            TrafficLaneDefinition ida03L1 = TrafficSimulationTestHelpers.CreateStraightLane(
                "Ida_03_2c_L1", "Ida_03_2c", TrafficDirectionKind.Ida, 1, 2,
                new TrafficPoint3(1.75f, 0f, 28f), new TrafficPoint3(0f, 0f, 1f), 60f);

            TrafficLaneTransition loopTr = new TrafficLaneTransition(
                rotonda02.LaneId, rotonda02.Samples.Count - 1, rotonda02.LaneId, 0, TrafficTransitionKind.RoundaboutLoop, 1f, 1f);
            TrafficLaneTransition exitL0 = TrafficSimulationTestHelpers.CreateTransition(
                rotonda02, 9, ida03L0, 0, TrafficTransitionKind.RoundaboutExit);
            TrafficLaneTransition exitL1 = TrafficSimulationTestHelpers.CreateTransition(
                rotonda02, 9, ida03L1, 0, TrafficTransitionKind.RoundaboutExit);

            var graph = new TrafficNetworkGraph(
                new[] { rotonda02, ida03L0, ida03L1 },
                new[] { loopTr, exitL0, exitL1 },
                Array.Empty<TrafficValidationDiagnostic>());

            var evaluator = new TrafficPathEvaluator(graph);
            var selector = new TrafficRouteSelector(graph, evaluator);
            var occupancy = new TrafficOccupancyIndex(graph, evaluator);
            var rng = new SeededTrafficRandom(404);
            var tuning = TrafficSimulationTuning.Default;

            int l0Count = 0;
            int l1Count = 0;
            for (int i = 0; i < 120; i++)
            {
                TrafficLaneTransition chosen = selector.SelectRoundaboutExit(rotonda02, "Ida_02", tuning, rng, occupancy);
                Assert.That(chosen, Is.Not.Null);
                if (chosen.ToLaneId == ida03L0.LaneId) l0Count++;
                else if (chosen.ToLaneId == ida03L1.LaneId) l1Count++;
            }

            Assert.That(l0Count, Is.GreaterThan(25), "Debe repartirse tráfico hacia Ida_03 L0.");
            Assert.That(l1Count, Is.GreaterThan(25), "Debe repartirse tráfico hacia Ida_03 L1.");

            // Si L0 tiene ocupación cercana al inicio y L1 está libre, debe preferir L1
            TrafficVehicleState blockerOnL0 = TrafficSimulationTestHelpers.SpawnStateOnLane(99, evaluator, ida03L0, 5f);
            occupancy.Rebuild(new[] { blockerOnL0 }, TrafficBusSnapshot.Invalid);

            int l1PreferredCount = 0;
            for (int i = 0; i < 40; i++)
            {
                TrafficLaneTransition chosen = selector.SelectRoundaboutExit(rotonda02, "Ida_02", tuning, rng, occupancy);
                if (chosen.ToLaneId == ida03L1.LaneId) l1PreferredCount++;
            }

            Assert.That(l1PreferredCount, Is.EqualTo(40),
                "Cuando L0 tiene un vehículo cerca de la entrada y L1 está libre, el balanceo debe elegir L1.");
        }
    }
}
