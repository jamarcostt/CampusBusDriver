using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficNetworkConnectorTests
    {
        private TrafficNetworkConnector _connector;

        [SetUp]
        public void SetUp()
        {
            _connector = new TrafficNetworkConnector();
        }

        [Test]
        public void Connect_RoundaboutCounterClockwise_CreatesRoundaboutLoopWithoutClockwiseWarning()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);
            var diagnostics = new List<TrafficValidationDiagnostic>();

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb }, diagnostics);

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutLoop &&
                     t.FromLaneId == rb.LaneId &&
                     t.ToLaneId == rb.LaneId &&
                     t.FromSampleIndex == rb.Samples.Count - 1 &&
                     t.ToSampleIndex == 0));
            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_ROUNDABOUT_CLOCKWISE"));
        }

        [Test]
        public void Connect_RoundaboutClockwise_EmitsClockwiseWarning()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Mal_1c_Manual_25kmh", clockwise: true);
            var diagnostics = new List<TrafficValidationDiagnostic>();

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb }, diagnostics);

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(t => t.Kind == TrafficTransitionKind.RoundaboutLoop));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_ROUNDABOUT_CLOCKWISE"));
        }

        [Test]
        public void Connect_ContinuationSplitAndMerge_CreatesExpectedTransitions()
        {
            TrafficLaneDefinition segA = CreateStraightLane("Ida_01_A_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0, 1, 0f, 20f);
            TrafficLaneDefinition segB = CreateStraightLane("Ida_02_B_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0, 1, 22f, 40f);
            TrafficLaneDefinition segC0 = CreateStraightLane("Ida_03_C_2c_Sep_40kmh", TrafficDirectionKind.Ida, 0, 2, 42f, 60f);
            TrafficLaneDefinition segC1 = CreateStraightLane("Ida_03_C_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1, 2, 42f, 60f);
            TrafficLaneDefinition segD = CreateStraightLane("Ida_04_D_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0, 1, 62f, 80f);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { segA, segB, segC0, segC1, segD });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == segA.LaneId && t.ToLaneId == segB.LaneId && t.Kind == TrafficTransitionKind.Continuation));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == segB.LaneId && t.ToLaneId == segC0.LaneId && t.Kind == TrafficTransitionKind.Split));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == segB.LaneId && t.ToLaneId == segC1.LaneId && t.Kind == TrafficTransitionKind.Split));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == segC0.LaneId && t.ToLaneId == segD.LaneId && t.Kind == TrafficTransitionKind.Merge));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == segC1.LaneId && t.ToLaneId == segD.LaneId && t.Kind == TrafficTransitionKind.Merge));
        }

        [Test]
        public void Connect_RoundaboutEntryAndExitWithin14Meters_ConnectsToRoundabout()
        {
            // Counter-clockwise roundabout centered at (0,0,0) with radius 10:
            // At (10, 0, 0) forward is (0, 0, 1).
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);

            // Entry lane ends at (10, 0, -10) heading +Z -> distance to (10, 0, 0) is 10 m (<= 14 m), dot = 1.0
            TrafficLaneDefinition entry = CreateStraightLaneAtX("Ida_01_Entry_1c_Sep_40kmh", TrafficDirectionKind.Ida, 10f, -30f, -10f);

            // Exit lane starts at (10, 0, 10) heading +Z -> distance to (10, 0, 0) is 10 m (<= 14 m), dot = 1.0
            TrafficLaneDefinition exit = CreateStraightLaneAtX("Ida_02_Exit_1c_Sep_40kmh", TrafficDirectionKind.Ida, 10f, 10f, 30f);

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, entry, exit }, diagnostics);

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == entry.LaneId &&
                     t.ToLaneId == rb.LaneId &&
                     t.DistanceMeters <= TrafficNetworkConnector.MaxRoundaboutConnectionDistanceMeters));

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb.LaneId &&
                     t.ToLaneId == exit.LaneId &&
                     t.DistanceMeters <= TrafficNetworkConnector.MaxRoundaboutConnectionDistanceMeters));

            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_ROUNDABOUT_NO_ENTRY" || d.Code == "TRAFFIC_ROUNDABOUT_NO_EXIT"));
        }

        [Test]
        public void Connect_DisconnectedLanesAndIsolatedRoundabout_EmitsConnectivityDiagnostics()
        {
            TrafficLaneDefinition isolatedRoad = CreateStraightLane("Ida_99_Isolated_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0, 1, 200f, 220f);
            TrafficLaneDefinition isolatedRb = CreateRoundaboutLane("Rotonda_Isolated_1c_Manual_25kmh", clockwise: false);
            var diagnostics = new List<TrafficValidationDiagnostic>();

            _connector.Connect(new[] { isolatedRoad, isolatedRb }, diagnostics);

            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_LANE_NO_INCOMING" && d.TrajectoryId == isolatedRoad.TrajectoryId));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_LANE_NO_OUTGOING" && d.TrajectoryId == isolatedRoad.TrajectoryId));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_ROUNDABOUT_NO_ENTRY" && d.TrajectoryId == isolatedRb.TrajectoryId));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_ROUNDABOUT_NO_EXIT" && d.TrajectoryId == isolatedRb.TrajectoryId));
        }

        [Test]
        public void Connect_BranchExitFromIntermediateMainSample_SelectsRightLaneOnTwoLaneRoad()
        {
            TrafficLaneDefinition leftLane = CreateMultiSampleStraightLane("Ida_01_Avda_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 0f, 30f, 4, 0, 2);
            TrafficLaneDefinition rightLane = CreateMultiSampleStraightLane("Ida_01_Avda_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 0f, 30f, 4, 1, 2);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_01_Derecha_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(4.0f, 0f, 20f),
                new TrafficPoint3(24.0f, 0f, 20f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { leftLane, rightLane, afluente });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchExit &&
                     t.FromLaneId == rightLane.LaneId &&
                     t.FromSampleIndex <= 2 &&
                     t.ToLaneId == afluente.LaneId &&
                     t.ToSampleIndex == 0));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchExit && t.FromLaneId == leftLane.LaneId));
        }

        [Test]
        public void Connect_BranchEntryToIntermediateMainSample_ConnectsToRightLane()
        {
            TrafficLaneDefinition leftLane = CreateMultiSampleStraightLane("Ida_01_Avda_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 0f, 30f, 4, 0, 2);
            TrafficLaneDefinition rightLane = CreateMultiSampleStraightLane("Ida_01_Avda_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 0f, 30f, 4, 1, 2);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_02_Incorp_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(24.0f, 0f, 20f),
                new TrafficPoint3(4.0f, 0f, 20f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { leftLane, rightLane, afluente });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchEntry &&
                     t.FromLaneId == afluente.LaneId &&
                     t.FromSampleIndex == 1 &&
                     t.ToLaneId == rightLane.LaneId &&
                     t.ToSampleIndex >= 2));
        }

        [Test]
        public void Connect_AfluenteWithRoundabout_CreatesRoundaboutEntryAndExit()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);
            TrafficLaneDefinition afluenteEntry = CreateStraightLaneAtX("Afluente_01_Entrada_1c_Manual_30kmh", TrafficDirectionKind.Afluente, 10f, -30f, -10f);
            TrafficLaneDefinition afluenteExit = CreateStraightLaneAtX("Afluente_02_Salida_1c_Manual_30kmh", TrafficDirectionKind.Afluente, 10f, 10f, 30f);

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, afluenteEntry, afluenteExit }, diagnostics);

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == afluenteEntry.LaneId &&
                     t.ToLaneId == rb.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb.LaneId &&
                     t.ToLaneId == afluenteExit.LaneId));
            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_AFLUENTE_DISCONNECTED" ||
                     d.Code == "TRAFFIC_ROUNDABOUT_NO_ENTRY" ||
                     d.Code == "TRAFFIC_ROUNDABOUT_NO_EXIT"));
        }

        [Test]
        public void Connect_AfluenteOpenEndsAndIsolatedAfluente_EmitsOnlyDisconnectedWarningForIsolated()
        {
            TrafficLaneDefinition mainRoad = CreateMultiSampleStraightLane("Ida_01_Main_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0f, 0f, 30f, 4, 0, 1);
            TrafficLaneDefinition connectedExitOnly = CreateDirectionalLane(
                "Afluente_01_SalidaAbierta_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(4.0f, 0f, 10f),
                new TrafficPoint3(24.0f, 0f, 10f));
            TrafficLaneDefinition connectedEntryOnly = CreateDirectionalLane(
                "Afluente_02_EntradaAbierta_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(24.0f, 0f, 20f),
                new TrafficPoint3(4.0f, 0f, 20f));
            TrafficLaneDefinition isolatedAfluente = CreateDirectionalLane(
                "Afluente_99_Aislado_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(500f, 0f, 500f),
                new TrafficPoint3(520f, 0f, 500f));

            var diagnostics = new List<TrafficValidationDiagnostic>();
            _connector.Connect(new[] { mainRoad, connectedExitOnly, connectedEntryOnly, isolatedAfluente }, diagnostics);

            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => (d.Code == "TRAFFIC_LANE_NO_INCOMING" || d.Code == "TRAFFIC_LANE_NO_OUTGOING") &&
                     (d.TrajectoryId == connectedExitOnly.TrajectoryId ||
                      d.TrajectoryId == connectedEntryOnly.TrajectoryId ||
                      d.TrajectoryId == isolatedAfluente.TrajectoryId)));

            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_AFLUENTE_DISCONNECTED" &&
                     (d.TrajectoryId == connectedExitOnly.TrajectoryId ||
                      d.TrajectoryId == connectedEntryOnly.TrajectoryId)));

            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning &&
                     d.Code == "TRAFFIC_AFLUENTE_DISCONNECTED" &&
                     d.TrajectoryId == isolatedAfluente.TrajectoryId));
        }

        [Test]
        public void Connect_AfluenteFromVueltaToRoundabout_CreatesBranchExitAndRoundaboutEntryWithoutSpuriousBranchEntry()
        {
            TrafficLaneDefinition vuelta = CreateMultiSampleStraightLane(
                "Vuelta_01_Bajada_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                6f,
                -60f,
                -30f,
                4,
                0,
                1);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_11_SubidaCampus_1c_Sep_70kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(10f, 0f, -40f),
                new TrafficPoint3(10f, 0f, -10f));
            TrafficLaneDefinition ida = CreateMultiSampleStraightLane(
                "Ida_01_Boca_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                12f,
                -10f,
                20f,
                4,
                0,
                1);
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);

            var lanes = new[] { vuelta, afluente, ida, rb };
            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(lanes, diagnostics);
            var graph = new TrafficNetworkGraph(lanes, transitions, diagnostics);

            IReadOnlyList<TrafficLaneTransition> incoming = graph.GetIncomingTransitions(afluente.LaneId);
            IReadOnlyList<TrafficLaneTransition> outgoing = graph.GetOutgoingTransitions(afluente.LaneId);

            Assert.That(incoming.Count, Is.EqualTo(1));
            Assert.That(incoming[0].Kind, Is.EqualTo(TrafficTransitionKind.BranchExit));
            Assert.That(incoming[0].FromLaneId, Is.EqualTo(vuelta.LaneId));

            Assert.That(outgoing.Count, Is.EqualTo(1));
            Assert.That(outgoing[0].Kind, Is.EqualTo(TrafficTransitionKind.RoundaboutEntry));
            Assert.That(outgoing[0].ToLaneId, Is.EqualTo(rb.LaneId));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchEntry &&
                     t.FromLaneId == afluente.LaneId &&
                     t.ToLaneId == ida.LaneId));

            Assert.That(graph.GetLaneRole(afluente.LaneId), Is.EqualTo(TrafficLaneRole.AfluenteTransitConnector));
            Assert.That(graph.CanDespawnAtLaneEnd(afluente.LaneId), Is.False);
            Assert.That(graph.CanSpawnAtLaneStart(afluente.LaneId), Is.False);
        }

        [Test]
        public void Connect_AfluenteDeadEndExitAndEntry_ClassifyAsExitSinkAndEntrySource()
        {
            TrafficLaneDefinition mainRoad = CreateMultiSampleStraightLane("Ida_01_Main_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0f, 0f, 30f, 4, 0, 1);
            TrafficLaneDefinition exitSink = CreateDirectionalLane(
                "Afluente_01_SalidaSink_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(4.0f, 0f, 10f),
                new TrafficPoint3(24.0f, 0f, 10f));
            TrafficLaneDefinition entrySource = CreateDirectionalLane(
                "Afluente_02_EntradaSource_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(24.0f, 0f, 20f),
                new TrafficPoint3(4.0f, 0f, 20f));

            var lanes = new[] { mainRoad, exitSink, entrySource };
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(lanes);
            var graph = new TrafficNetworkGraph(lanes, transitions, null);

            Assert.That(graph.GetLaneRole(exitSink.LaneId), Is.EqualTo(TrafficLaneRole.AfluenteExitSink));
            Assert.That(graph.CanDespawnAtLaneEnd(exitSink.LaneId), Is.True);
            Assert.That(graph.CanSpawnAtLaneStart(exitSink.LaneId), Is.False);

            Assert.That(graph.GetLaneRole(entrySource.LaneId), Is.EqualTo(TrafficLaneRole.AfluenteEntrySource));
            Assert.That(graph.CanSpawnAtLaneStart(entrySource.LaneId), Is.True);
            Assert.That(graph.CanDespawnAtLaneEnd(entrySource.LaneId), Is.False);
        }

        [Test]
        public void Connect_AfluenteRadialApproachToRoundabout_ConnectsRoundaboutEntry()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_03_Radial_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(35f, 0f, 0.5f),
                new TrafficPoint3(15f, 0f, 0f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, afluente });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == afluente.LaneId &&
                     t.ToLaneId == rb.LaneId &&
                     t.AlignmentDotXZ >= -0.05f &&
                     t.AlignmentDotXZ <= 0.05f));
        }

        [Test]
        public void Connect_SameDirectionSegmentsSeparatedBy11Meters_1cSepTo2cComp_CreatesSplitWithSmoothConnectorSamples()
        {
            TrafficLaneDefinition segA = CreateStraightLaneAtX(
                "Ida_01_A_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                20f,
                laneIndex: 0,
                totalLanes: 1,
                layoutKind: TrafficRoadLayoutKind.Sep);
            TrafficLaneDefinition segB0 = CreateStraightLaneAtX(
                "Ida_02_B_2c_Comp_40kmh",
                TrafficDirectionKind.Ida,
                -1.75f,
                31f,
                51f,
                laneIndex: 0,
                totalLanes: 2,
                layoutKind: TrafficRoadLayoutKind.Comp);
            TrafficLaneDefinition segB1 = CreateStraightLaneAtX(
                "Ida_02_B_2c_Comp_40kmh",
                TrafficDirectionKind.Ida,
                1.75f,
                31f,
                51f,
                laneIndex: 1,
                totalLanes: 2,
                layoutKind: TrafficRoadLayoutKind.Comp);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { segA, segB0, segB1 });

            var splits = new List<TrafficLaneTransition>();
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].Kind == TrafficTransitionKind.Split &&
                    transitions[i].FromLaneId == segA.LaneId)
                {
                    splits.Add(transitions[i]);
                }
            }

            Assert.That(splits.Count, Is.EqualTo(2));
            for (int i = 0; i < splits.Count; i++)
            {
                TrafficLaneTransition split = splits[i];
                Assert.That(split.DistanceMeters, Is.GreaterThanOrEqualTo(11f));
                Assert.That(split.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
                AssertNoTangentInversion(split.ConnectorSamples);
            }
        }

        [Test]
        public void Connect_IdaAndVueltaSeparatedBy2Meters_NeverConnects()
        {
            TrafficLaneDefinition ida = CreateStraightLaneAtX(
                "Ida_01_Tramo_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                20f);
            TrafficLaneDefinition vuelta = CreateStraightLaneAtX(
                "Vuelta_01_Tramo_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                0f,
                22f,
                42f);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { ida, vuelta });

            Assert.That(transitions, Is.Empty);
        }

        [Test]
        public void Connect_TerminalVueltaToInitialIdaAlignedForward_ClosesCycleWithCurvedTransition()
        {
            TrafficLaneDefinition vuelta = CreateStraightLaneAtX(
                "Vuelta_99_Final_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                0f,
                0f,
                20f);
            TrafficLaneDefinition ida = CreateStraightLaneAtX(
                "Ida_01_Inicio_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                2f,
                26f,
                46f);

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { vuelta, ida }, diagnostics);

            TrafficLaneTransition cyclic = FindSingleTransition(transitions, TrafficTransitionKind.Continuation);
            Assert.That(cyclic.FromLaneId, Is.EqualTo(vuelta.LaneId));
            Assert.That(cyclic.ToLaneId, Is.EqualTo(ida.LaneId));
            Assert.That(cyclic.ConnectorSamples, Is.Not.Null);
            Assert.That(cyclic.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(
                TrafficPoint3.DotXZ(cyclic.ConnectorSamples[0].ForwardXZ, vuelta.Samples[vuelta.Samples.Count - 1].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(
                TrafficPoint3.DotXZ(cyclic.ConnectorSamples[cyclic.ConnectorSamples.Count - 1].ForwardXZ, ida.Samples[0].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            AssertNoTangentInversion(cyclic.ConnectorSamples);

            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.TrajectoryId == vuelta.TrajectoryId && d.Code == "TRAFFIC_LANE_NO_OUTGOING"));
            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.TrajectoryId == ida.TrajectoryId && d.Code == "TRAFFIC_LANE_NO_INCOMING"));
        }

        [Test]
        public void Connect_OppositeHeadingVueltaAndIda_NeverConnects()
        {
            TrafficLaneDefinition vuelta = CreateDirectionalLane(
                "Vuelta_01_Opuesta_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 20f));
            TrafficLaneDefinition ida = CreateDirectionalLane(
                "Ida_01_Opuesta_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                new TrafficPoint3(0f, 0f, 22f),
                new TrafficPoint3(0f, 0f, 2f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { vuelta, ida });

            Assert.That(transitions, Is.Empty);
        }

        [Test]
        public void Connect_NonTerminalVueltaAlreadyConnected_DoesNotCrossConnectToIda()
        {
            TrafficLaneDefinition vuelta1 = CreateStraightLaneAtX(
                "Vuelta_01_A_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                0f,
                0f,
                20f);
            TrafficLaneDefinition vuelta2 = CreateStraightLaneAtX(
                "Vuelta_02_B_1c_Sep_40kmh",
                TrafficDirectionKind.Vuelta,
                0f,
                24f,
                44f);
            TrafficLaneDefinition idaNear = CreateStraightLaneAtX(
                "Ida_01_Cercana_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                2f,
                22f,
                42f);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { vuelta1, vuelta2, idaNear });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.Continuation &&
                     t.FromLaneId == vuelta1.LaneId &&
                     t.ToLaneId == vuelta2.LaneId));
            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == vuelta1.LaneId && t.ToLaneId == idaNear.LaneId));
            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => t.ToLaneId == idaNear.LaneId));
        }

        [Test]
        public void Connect_Perpendicular90DegreeBranchExit_PullsBackFromSampleIndexAndPointsChordForward()
        {
            TrafficLaneDefinition mainRoad = CreateMultiSampleStraightLane(
                "Ida_01_Avda_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                30f,
                16,
                0,
                1);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_01_Salida90_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(4f, 0f, 20f),
                new TrafficPoint3(24f, 0f, 20f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { mainRoad, afluente });

            TrafficLaneTransition branchExit = FindSingleTransition(transitions, TrafficTransitionKind.BranchExit);
            Assert.That(branchExit.FromLaneId, Is.EqualTo(mainRoad.LaneId));
            Assert.That(branchExit.ToLaneId, Is.EqualTo(afluente.LaneId));
            Assert.That(branchExit.FromSampleIndex, Is.LessThan(10));

            TrafficLaneSample mainSample = mainRoad.Samples[branchExit.FromSampleIndex];
            TrafficPoint3 chordXZ = (afluente.Samples[0].Position - mainSample.Position).NormalizedXZ();
            Assert.That(TrafficPoint3.DotXZ(mainSample.ForwardXZ, chordXZ), Is.GreaterThan(0.15f));
            Assert.That(branchExit.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            AssertNoTangentInversion(branchExit.ConnectorSamples);
        }

        [Test]
        public void Connect_Perpendicular90DegreeBranchEntry_AdvancesToSampleIndexAndMergesSmoothly()
        {
            TrafficLaneDefinition mainRoad = CreateMultiSampleStraightLane(
                "Ida_01_Avda_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                30f,
                16,
                0,
                1);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_02_Entrada90_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(24f, 0f, 10f),
                new TrafficPoint3(4f, 0f, 10f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { mainRoad, afluente });

            TrafficLaneTransition branchEntry = FindSingleTransition(transitions, TrafficTransitionKind.BranchEntry);
            Assert.That(branchEntry.FromLaneId, Is.EqualTo(afluente.LaneId));
            Assert.That(branchEntry.ToLaneId, Is.EqualTo(mainRoad.LaneId));
            Assert.That(branchEntry.ToSampleIndex, Is.GreaterThan(5));

            Assert.That(branchEntry.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            AssertNoTangentInversion(branchEntry.ConnectorSamples);
            int last = branchEntry.ConnectorSamples.Count - 1;
            Assert.That(
                TrafficPoint3.DotXZ(
                    branchEntry.ConnectorSamples[last].ForwardXZ,
                    mainRoad.Samples[branchEntry.ToSampleIndex].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
        }

        [Test]
        public void Connect_RoundaboutEntryAndExit_GenerateAtLeast4ConnectorSamplesWithAlignedTangents()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_Campus_1c_Manual_25kmh", clockwise: false);
            TrafficLaneDefinition entry = CreateStraightLaneAtX("Ida_01_Entry_1c_Sep_40kmh", TrafficDirectionKind.Ida, 10f, -30f, -10f);
            TrafficLaneDefinition exit = CreateStraightLaneAtX("Ida_02_Exit_1c_Sep_40kmh", TrafficDirectionKind.Ida, 10f, 10f, 30f);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, entry, exit });

            TrafficLaneTransition rbEntry = FindSingleTransition(transitions, TrafficTransitionKind.RoundaboutEntry);
            TrafficLaneTransition rbExit = FindSingleTransition(transitions, TrafficTransitionKind.RoundaboutExit);

            Assert.That(rbEntry.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(
                TrafficPoint3.DotXZ(rbEntry.ConnectorSamples[0].ForwardXZ, entry.Samples[entry.Samples.Count - 1].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(
                TrafficPoint3.DotXZ(
                    rbEntry.ConnectorSamples[rbEntry.ConnectorSamples.Count - 1].ForwardXZ,
                    rb.Samples[rbEntry.ToSampleIndex].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            AssertNoTangentInversion(rbEntry.ConnectorSamples);

            Assert.That(rbExit.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(
                TrafficPoint3.DotXZ(rbExit.ConnectorSamples[0].ForwardXZ, rb.Samples[rbExit.FromSampleIndex].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(
                TrafficPoint3.DotXZ(
                    rbExit.ConnectorSamples[rbExit.ConnectorSamples.Count - 1].ForwardXZ,
                    exit.Samples[0].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            AssertNoTangentInversion(rbExit.ConnectorSamples);
        }

        [Test]
        public void Connect_IdaAfluenteAndRoundabout_ConnectsViaRoundaboutWithoutDirectIdaToAfluenteBypass()
        {
            TrafficLaneDefinition rb = CreateDenseRoundaboutLane("Rotonda_02_Campus_1c_Manual_25kmh", radiusMeters: 10f, sampleCount: 24);
            TrafficLaneDefinition ida = CreateMultiSampleStraightLane(
                "Ida_01_Avda_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                10f,
                -30f,
                -10f,
                10,
                0,
                1);
            TrafficLaneDefinition afluente = CreateDirectionalLane(
                "Afluente_01A_Salida_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(12f, 0f, -4f),
                new TrafficPoint3(12f, 0f, 16f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, ida, afluente });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == ida.LaneId &&
                     t.ToLaneId == rb.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb.LaneId &&
                     t.ToLaneId == afluente.LaneId));
            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == ida.LaneId && t.ToLaneId == afluente.LaneId));
        }

        [Test]
        public void Connect_TwoAfluentesAtRoundabout_ConnectIndependentlyToRoundaboutNeverToEachOther()
        {
            TrafficLaneDefinition rb = CreateDenseRoundaboutLane("Rotonda_02_Campus_1c_Manual_25kmh", radiusMeters: 10f, sampleCount: 24);
            TrafficLaneDefinition afluenteD = CreateDirectionalLane(
                "Afluente_01D_Entrada_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(10f, 0f, -25f),
                new TrafficPoint3(10f, 0f, -10f));
            TrafficLaneDefinition afluenteF = CreateDirectionalLane(
                "Afluente_01F_Salida_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(10f, 0f, -7f),
                new TrafficPoint3(10f, 0f, 12f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, afluenteD, afluenteF });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == afluenteD.LaneId &&
                     t.ToLaneId == rb.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb.LaneId &&
                     t.ToLaneId == afluenteF.LaneId));
            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == afluenteD.LaneId && t.ToLaneId == afluenteF.LaneId) ||
                     (t.FromLaneId == afluenteF.LaneId && t.ToLaneId == afluenteD.LaneId)));
        }

        [Test]
        public void Connect_TwoAfluentesAtMainRoad_ConnectIndependentlyToMainRoadNeverToEachOther()
        {
            TrafficLaneDefinition ida = CreateMultiSampleStraightLane(
                "Ida_03_Avda_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                40f,
                20,
                0,
                1);
            TrafficLaneDefinition afluenteD = CreateDirectionalLane(
                "Afluente_02D_Entrada_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(20f, 0f, 12f),
                new TrafficPoint3(3f, 0f, 12f));
            TrafficLaneDefinition afluenteE = CreateDirectionalLane(
                "Afluente_02E_Salida_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(3f, 0f, 15f),
                new TrafficPoint3(20f, 0f, 15f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { ida, afluenteD, afluenteE });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchEntry &&
                     t.FromLaneId == afluenteD.LaneId &&
                     t.ToLaneId == ida.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchExit &&
                     t.FromLaneId == ida.LaneId &&
                     t.ToLaneId == afluenteE.LaneId));
            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == afluenteD.LaneId && t.ToLaneId == afluenteE.LaneId) ||
                     (t.FromLaneId == afluenteE.LaneId && t.ToLaneId == afluenteD.LaneId)));
        }

        [Test]
        public void Connect_ContiguousSameDirectionWithLateralOverlap_ConnectsForwardWithoutRejection()
        {
            TrafficLaneDefinition segA = CreateMultiSampleStraightLane(
                "Ida_04_TramoA_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                0f,
                0f,
                20f,
                11,
                0,
                1);
            TrafficLaneDefinition segB = CreateMultiSampleStraightLane(
                "Ida_05_TramoB_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                1.5f,
                18.5f,
                38.5f,
                11,
                0,
                1);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { segA, segB });

            TrafficLaneTransition continuation = FindSingleTransition(transitions, TrafficTransitionKind.Continuation);
            Assert.That(continuation.FromLaneId, Is.EqualTo(segA.LaneId));
            Assert.That(continuation.ToLaneId, Is.EqualTo(segB.LaneId));
            Assert.That(continuation.FromSampleIndex, Is.LessThan(segA.Samples.Count - 1));
            Assert.That(continuation.ToSampleIndex, Is.GreaterThan(0));
            Assert.That(continuation.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            AssertNoTangentInversion(continuation.ConnectorSamples);
        }

        [Test]
        public void Connect_RadialRoundaboutExitAndEntry_ConnectsSmoothlyAlongRoadTrend()
        {
            TrafficLaneDefinition rb = CreateDenseRoundaboutLane("Rotonda_03_Radial_1c_Manual_25kmh", radiusMeters: 10f, sampleCount: 24);
            TrafficLaneDefinition radialEntry = CreateDirectionalLane(
                "Ida_10_RadialEntry_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                new TrafficPoint3(49f, 0f, 0f),
                new TrafficPoint3(29f, 0f, 0f));
            TrafficLaneDefinition radialExit = CreateDirectionalLane(
                "Ida_11_RadialExit_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                new TrafficPoint3(29f, 0f, 0f),
                new TrafficPoint3(49f, 0f, 0f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, radialEntry, radialExit });

            TrafficLaneTransition rbEntry = FindSingleTransition(transitions, TrafficTransitionKind.RoundaboutEntry);
            TrafficLaneTransition rbExit = FindSingleTransition(transitions, TrafficTransitionKind.RoundaboutExit);

            Assert.That(rbEntry.FromLaneId, Is.EqualTo(radialEntry.LaneId));
            Assert.That(rbEntry.ToLaneId, Is.EqualTo(rb.LaneId));
            Assert.That(rbEntry.DistanceMeters, Is.LessThanOrEqualTo(TrafficNetworkConnector.MaxRoundaboutConnectionDistanceMeters));
            Assert.That(rbEntry.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(
                TrafficPoint3.DotXZ(rbEntry.ConnectorSamples[0].ForwardXZ, radialEntry.Samples[radialEntry.Samples.Count - 1].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(
                TrafficPoint3.DotXZ(rbEntry.ConnectorSamples[rbEntry.ConnectorSamples.Count - 1].ForwardXZ, rb.Samples[rbEntry.ToSampleIndex].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            AssertNoTangentInversion(rbEntry.ConnectorSamples);

            Assert.That(rbExit.FromLaneId, Is.EqualTo(rb.LaneId));
            Assert.That(rbExit.ToLaneId, Is.EqualTo(radialExit.LaneId));
            Assert.That(rbExit.DistanceMeters, Is.LessThanOrEqualTo(TrafficNetworkConnector.MaxRoundaboutConnectionDistanceMeters));
            Assert.That(rbExit.ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(
                TrafficPoint3.DotXZ(rbExit.ConnectorSamples[0].ForwardXZ, rb.Samples[rbExit.FromSampleIndex].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(
                TrafficPoint3.DotXZ(rbExit.ConnectorSamples[rbExit.ConnectorSamples.Count - 1].ForwardXZ, radialExit.Samples[0].ForwardXZ),
                Is.GreaterThanOrEqualTo(0.99f));
            AssertNoTangentInversion(rbExit.ConnectorSamples);
        }

        [Test]
        public void Connect_AfluenteMuchCloserToMainRoadThanRoundabout_ConnectsToMainRoadNotRoundabout()
        {
            TrafficLaneDefinition rb = CreateRoundaboutLane("Rotonda_02_Campus_1c_Manual_25kmh", clockwise: false);
            TrafficLaneDefinition ida03 = CreateMultiSampleStraightLane(
                "Ida_03_Avda_1c_Sep_40kmh",
                TrafficDirectionKind.Ida,
                x: 37f,
                startZ: -20f,
                endZ: 20f,
                sampleCount: 5,
                laneIndex: 0,
                totalLanes: 1);
            TrafficLaneDefinition afluente01J = CreateDirectionalLane(
                "Afluente_01J_Incorp_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(30f, 0f, -25f),
                new TrafficPoint3(30f, 0f, -3f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, ida03, afluente01J });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.BranchEntry &&
                     t.FromLaneId == afluente01J.LaneId &&
                     t.ToLaneId == ida03.LaneId));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == afluente01J.LaneId && t.ToLaneId == rb.LaneId) ||
                     (t.FromLaneId == rb.LaneId && t.ToLaneId == afluente01J.LaneId)));
        }

        [Test]
        public void Connect_AlignedIdaSegmentsAcrossRoundabout_ConnectsViaRoundaboutNeverDirectBypass()
        {
            TrafficLaneDefinition rb17 = CreateDenseRoundaboutLane("Rotonda_17_Campus_1c_Manual_25kmh", radiusMeters: 10f, sampleCount: 16);

            TrafficLaneDefinition ida16L0 = CreateStraightLaneAtX("Ida_16_Entrada_2c_Sep_40kmh", TrafficDirectionKind.Ida, 8.25f, -30f, -10f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida16L1 = CreateStraightLaneAtX("Ida_16_Entrada_2c_Sep_40kmh", TrafficDirectionKind.Ida, 11.75f, -30f, -10f, laneIndex: 1, totalLanes: 2);

            TrafficLaneDefinition ida18L0 = CreateStraightLaneAtX("Ida_18_Salida_2c_Sep_40kmh", TrafficDirectionKind.Ida, 8.25f, 10f, 30f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida18L1 = CreateStraightLaneAtX("Ida_18_Salida_2c_Sep_40kmh", TrafficDirectionKind.Ida, 11.75f, 10f, 30f, laneIndex: 1, totalLanes: 2);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb17, ida16L0, ida16L1, ida18L0, ida18L1 });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == ida16L0.LaneId &&
                     t.ToLaneId == rb17.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutEntry &&
                     t.FromLaneId == ida16L1.LaneId &&
                     t.ToLaneId == rb17.LaneId));

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb17.LaneId &&
                     t.ToLaneId == ida18L0.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.RoundaboutExit &&
                     t.FromLaneId == rb17.LaneId &&
                     t.ToLaneId == ida18L1.LaneId));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == ida16L0.LaneId || t.FromLaneId == ida16L1.LaneId) &&
                     (t.ToLaneId == ida18L0.LaneId || t.ToLaneId == ida18L1.LaneId)));
        }

        [Test]
        public void Connect_TwoLaneToTwoLaneWhereOneLaneSlightlyExceedsThreshold_ConnectsBothLanesL0ToL0AndL1ToL1()
        {
            TrafficLaneDefinition segAL0 = CreateStraightLaneAtX("Ida_01_A_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 0f, 20f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition segAL1 = CreateStraightLaneAtX("Ida_01_A_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 0f, 20f, laneIndex: 1, totalLanes: 2);

            // L0 gap = 15.0 m (<= 16 m); L1 gap = 16.8 m (ligeramente > 16 m)
            TrafficLaneDefinition segBL0 = CreateStraightLaneAtX("Ida_02_B_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 35.0f, 55.0f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition segBL1 = CreateStraightLaneAtX("Ida_02_B_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 36.8f, 56.8f, laneIndex: 1, totalLanes: 2);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { segAL0, segAL1, segBL0, segBL1 });

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.Continuation &&
                     t.FromLaneId == segAL0.LaneId &&
                     t.ToLaneId == segBL0.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.Continuation &&
                     t.FromLaneId == segAL1.LaneId &&
                     t.ToLaneId == segBL1.LaneId));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == segAL0.LaneId && t.ToLaneId == segBL1.LaneId) ||
                     (t.FromLaneId == segAL1.LaneId && t.ToLaneId == segBL0.LaneId)));
        }

        [Test]
        public void Connect_TwoLaneRoadEndingAtOneLaneMainAndOneLaneAfluente_SplitsIndependentlyBySide()
        {
            TrafficLaneDefinition vuelta23L0 = CreateStraightLaneAtX("Vuelta_23_Bif_2c_Sep_40kmh", TrafficDirectionKind.Vuelta, -1.75f, 0f, 30f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition vuelta23L1 = CreateStraightLaneAtX("Vuelta_23_Bif_2c_Sep_40kmh", TrafficDirectionKind.Vuelta, 1.75f, 0f, 30f, laneIndex: 1, totalLanes: 2);

            TrafficLaneDefinition vuelta24 = CreateStraightLaneAtX("Vuelta_24_Main_1c_Sep_40kmh", TrafficDirectionKind.Vuelta, -3.0f, 38f, 68f, laneIndex: 0, totalLanes: 1);
            TrafficLaneDefinition afluente09 = CreateDirectionalLane(
                "Afluente_09_Desvio_1c_Manual_30kmh",
                TrafficDirectionKind.Afluente,
                new TrafficPoint3(4.0f, 0f, 38f),
                new TrafficPoint3(12.0f, 0f, 65f));

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { vuelta23L0, vuelta23L1, vuelta24, afluente09 });

            int outgoingL0 = 0;
            int outgoingL1 = 0;
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].FromLaneId == vuelta23L0.LaneId)
                {
                    outgoingL0++;
                }
                else if (transitions[i].FromLaneId == vuelta23L1.LaneId)
                {
                    outgoingL1++;
                }
            }

            Assert.That(outgoingL0, Is.EqualTo(1));
            Assert.That(outgoingL1, Is.EqualTo(1));

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == vuelta23L0.LaneId && t.ToLaneId == vuelta24.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.FromLaneId == vuelta23L1.LaneId && t.ToLaneId == afluente09.LaneId));

            Assert.That(transitions, Has.None.Matches<TrafficLaneTransition>(
                t => (t.FromLaneId == vuelta23L0.LaneId && t.ToLaneId == afluente09.LaneId) ||
                     (t.FromLaneId == vuelta23L1.LaneId && t.ToLaneId == vuelta24.LaneId)));
        }

        [Test]
        public void Connect_OneLaneToTwoLane_CreatesProgressiveSplitToBothDestinationLanes()
        {
            TrafficLaneDefinition ida01 = CreateStraightLaneAtX("Ida_01_Uno_1c_Sep_40kmh", TrafficDirectionKind.Ida, 0f, 0f, 20f, laneIndex: 0, totalLanes: 1);
            TrafficLaneDefinition ida02L0 = CreateStraightLaneAtX("Ida_02_Dos_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 32f, 52f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida02L1 = CreateStraightLaneAtX("Ida_02_Dos_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 32f, 52f, laneIndex: 1, totalLanes: 2);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { ida01, ida02L0, ida02L1 });

            var splits = new List<TrafficLaneTransition>();
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].Kind == TrafficTransitionKind.Split && transitions[i].FromLaneId == ida01.LaneId)
                {
                    splits.Add(transitions[i]);
                }
            }

            Assert.That(splits.Count, Is.EqualTo(2));
            Assert.That(splits, Has.Some.Matches<TrafficLaneTransition>(t => t.ToLaneId == ida02L0.LaneId));
            Assert.That(splits, Has.Some.Matches<TrafficLaneTransition>(t => t.ToLaneId == ida02L1.LaneId));
            for (int i = 0; i < splits.Count; i++)
            {
                Assert.That(splits[i].ConnectorSamples.Count, Is.GreaterThanOrEqualTo(4));
                AssertNoTangentInversion(splits[i].ConnectorSamples);
            }
        }

        [Test]
        public void Connect_TwoLaneToOneLaneSingleTarget_AlignsClosestLaneAndConnectsBothWithoutOrphan()
        {
            TrafficLaneDefinition ida01L0 = CreateStraightLaneAtX("Ida_01_Dos_2c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 0f, 20f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida01L1 = CreateStraightLaneAtX("Ida_01_Dos_2c_Sep_40kmh", TrafficDirectionKind.Ida, 1.75f, 0f, 20f, laneIndex: 1, totalLanes: 2);
            TrafficLaneDefinition ida02 = CreateStraightLaneAtX("Ida_02_Uno_1c_Sep_40kmh", TrafficDirectionKind.Ida, -1.75f, 32f, 52f, laneIndex: 0, totalLanes: 1);

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { ida01L0, ida01L1, ida02 }, diagnostics);

            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.Merge &&
                     t.FromLaneId == ida01L0.LaneId &&
                     t.ToLaneId == ida02.LaneId));
            Assert.That(transitions, Has.Some.Matches<TrafficLaneTransition>(
                t => t.Kind == TrafficTransitionKind.Merge &&
                     t.FromLaneId == ida01L1.LaneId &&
                     t.ToLaneId == ida02.LaneId));
            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_LANE_NO_OUTGOING" &&
                     (d.TrajectoryId == ida01L0.TrajectoryId || d.TrajectoryId == ida01L1.TrajectoryId)));
        }

        [Test]
        public void Connect_TwoLaneRoadWithRoundabout_CreatesParallelTransitionsForBothLanesPreservingRoadFormat()
        {
            TrafficLaneDefinition rb = CreateDenseRoundaboutLane("Rotonda_01_Campus_1c_Manual_25kmh", radiusMeters: 10f, sampleCount: 16);

            TrafficLaneDefinition ida01L0 = CreateStraightLaneAtXWithWidth("Ida_01_Ent_2c_Sep_40kmh", TrafficDirectionKind.Ida, 8.0f, -32f, -12f, laneWidthMeters: 3.8f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida01L1 = CreateStraightLaneAtXWithWidth("Ida_01_Ent_2c_Sep_40kmh", TrafficDirectionKind.Ida, 12.0f, -32f, -12f, laneWidthMeters: 4.2f, laneIndex: 1, totalLanes: 2);

            TrafficLaneDefinition ida02L0 = CreateStraightLaneAtXWithWidth("Ida_02_Sal_2c_Sep_40kmh", TrafficDirectionKind.Ida, 8.0f, 12f, 32f, laneWidthMeters: 3.7f, laneIndex: 0, totalLanes: 2);
            TrafficLaneDefinition ida02L1 = CreateStraightLaneAtXWithWidth("Ida_02_Sal_2c_Sep_40kmh", TrafficDirectionKind.Ida, 12.0f, 12f, 32f, laneWidthMeters: 4.1f, laneIndex: 1, totalLanes: 2);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { rb, ida01L0, ida01L1, ida02L0, ida02L1 });

            TrafficLaneTransition entry0 = FindTransition(transitions, TrafficTransitionKind.RoundaboutEntry, ida01L0.LaneId, rb.LaneId);
            TrafficLaneTransition entry1 = FindTransition(transitions, TrafficTransitionKind.RoundaboutEntry, ida01L1.LaneId, rb.LaneId);
            TrafficLaneTransition exit0 = FindTransition(transitions, TrafficTransitionKind.RoundaboutExit, rb.LaneId, ida02L0.LaneId);
            TrafficLaneTransition exit1 = FindTransition(transitions, TrafficTransitionKind.RoundaboutExit, rb.LaneId, ida02L1.LaneId);

            AssertAllSamplesHaveWidthAndNoInversion(entry0.ConnectorSamples, 3.8f);
            AssertAllSamplesHaveWidthAndNoInversion(entry1.ConnectorSamples, 4.2f);
            AssertAllSamplesHaveWidthAndNoInversion(exit0.ConnectorSamples, 3.7f);
            AssertAllSamplesHaveWidthAndNoInversion(exit1.ConnectorSamples, 4.1f);
        }

        private static TrafficLaneTransition FindTransition(
            IReadOnlyList<TrafficLaneTransition> transitions,
            TrafficTransitionKind kind,
            string fromLaneId,
            string toLaneId)
        {
            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition t = transitions[i];
                if (t.Kind == kind && t.FromLaneId == fromLaneId && t.ToLaneId == toLaneId)
                {
                    return t;
                }
            }

            Assert.Fail($"No se encontró transición {kind} de {fromLaneId} a {toLaneId}.");
            return null;
        }

        private static void AssertAllSamplesHaveWidthAndNoInversion(IReadOnlyList<TrafficLaneSample> samples, float expectedWidth)
        {
            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(4));
            for (int i = 0; i < samples.Count; i++)
            {
                Assert.That(samples[i].LaneWidthMeters, Is.EqualTo(expectedWidth).Within(1e-4f));
            }
            AssertNoTangentInversion(samples);
        }

        private static TrafficLaneDefinition CreateStraightLaneAtXWithWidth(
            string trajectoryId,
            TrafficDirectionKind direction,
            float x,
            float startZ,
            float endZ,
            float laneWidthMeters,
            int laneIndex,
            int totalLanes)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, direction, 1, "Test", totalLanes, TrafficRoadLayoutKind.Sep, 40f, true);
            var samples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(x, 0f, startZ), new TrafficPoint3(0f, 0f, 1f), laneWidthMeters, 40f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(x, 0f, endZ), new TrafficPoint3(0f, 0f, 1f), laneWidthMeters, 40f, endZ - startZ)
            };

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L{laneIndex}",
                trajectoryId,
                spec,
                laneIndex,
                totalLanes,
                isClosedLoop: false,
                samples);
        }

        private static TrafficLaneTransition FindSingleTransition(
            IReadOnlyList<TrafficLaneTransition> transitions,
            TrafficTransitionKind kind)
        {
            TrafficLaneTransition match = null;
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].Kind == kind)
                {
                    Assert.That(match, Is.Null, $"Se esperaba una sola transición de tipo {kind}.");
                    match = transitions[i];
                }
            }

            Assert.That(match, Is.Not.Null, $"No se encontró transición de tipo {kind}.");
            return match;
        }

        private static void AssertNoTangentInversion(IReadOnlyList<TrafficLaneSample> samples)
        {
            for (int i = 1; i < samples.Count; i++)
            {
                Assert.That(
                    TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i - 1].ForwardXZ),
                    Is.GreaterThanOrEqualTo(0f),
                    $"Inversión de tangente en muestra {i}.");
            }
        }

        private static TrafficLaneDefinition CreateMultiSampleStraightLane(
            string trajectoryId,
            TrafficDirectionKind direction,
            float x,
            float startZ,
            float endZ,
            int sampleCount,
            int laneIndex,
            int totalLanes)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, direction, 1, "Test", totalLanes, TrafficRoadLayoutKind.Sep, 40f, true);
            var samples = new TrafficLaneSample[sampleCount];
            float step = (endZ - startZ) / (sampleCount - 1);
            for (int i = 0; i < sampleCount; i++)
            {
                float z = startZ + i * step;
                samples[i] = new TrafficLaneSample(i, new TrafficPoint3(x, 0f, z), new TrafficPoint3(0f, 0f, 1f), 3.2f, 40f, z - startZ);
            }

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L{laneIndex}",
                trajectoryId,
                spec,
                laneIndex,
                totalLanes,
                isClosedLoop: false,
                samples);
        }

        private static TrafficLaneDefinition CreateDirectionalLane(
            string trajectoryId,
            TrafficDirectionKind direction,
            TrafficPoint3 start,
            TrafficPoint3 end)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, direction, 1, "Test", 1, TrafficRoadLayoutKind.Manual, 30f, true);
            TrafficPoint3 forward = (end - start).NormalizedXZ();
            float length = TrafficPoint3.Distance(start, end);
            var samples = new[]
            {
                new TrafficLaneSample(0, start, forward, 3.2f, 30f, 0f),
                new TrafficLaneSample(1, end, forward, 3.2f, 30f, length)
            };

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L0",
                trajectoryId,
                spec,
                laneIndex: 0,
                totalLanesInTrajectory: 1,
                isClosedLoop: false,
                samples);
        }

        private static TrafficLaneDefinition CreateStraightLane(
            string trajectoryId,
            TrafficDirectionKind direction,
            int laneIndex,
            int totalLanes,
            float startZ,
            float endZ)
        {
            return CreateStraightLaneAtX(trajectoryId, direction, 0f, startZ, endZ, laneIndex, totalLanes);
        }

        private static TrafficLaneDefinition CreateStraightLaneAtX(
            string trajectoryId,
            TrafficDirectionKind direction,
            float x,
            float startZ,
            float endZ,
            int laneIndex = 0,
            int totalLanes = 1,
            TrafficRoadLayoutKind layoutKind = TrafficRoadLayoutKind.Sep)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, direction, 1, "Test", totalLanes, layoutKind, 40f, true);
            var samples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(x, 0f, startZ), new TrafficPoint3(0f, 0f, 1f), 3.2f, 40f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(x, 0f, endZ), new TrafficPoint3(0f, 0f, 1f), 3.2f, 40f, endZ - startZ)
            };

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L{laneIndex}",
                trajectoryId,
                spec,
                laneIndex,
                totalLanes,
                isClosedLoop: false,
                samples);
        }

        private static TrafficLaneDefinition CreateRoundaboutLane(string trajectoryId, bool clockwise)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, TrafficDirectionKind.Rotonda, 0, "Campus", 1, TrafficRoadLayoutKind.Manual, 25f, true);
            TrafficLaneSample[] samples = clockwise
                ? new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(1f, 0f, 0f), 3.2f, 25f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(10f, 0f, 0f), new TrafficPoint3(0f, 0f, -1f), 3.2f, 25f, 14.14f),
                    new TrafficLaneSample(2, new TrafficPoint3(0f, 0f, -10f), new TrafficPoint3(-1f, 0f, 0f), 3.2f, 25f, 28.28f),
                    new TrafficLaneSample(3, new TrafficPoint3(-10f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.2f, 25f, 42.42f)
                }
                : new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, -10f), new TrafficPoint3(1f, 0f, 0f), 3.2f, 25f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(10f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.2f, 25f, 14.14f),
                    new TrafficLaneSample(2, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(-1f, 0f, 0f), 3.2f, 25f, 28.28f),
                    new TrafficLaneSample(3, new TrafficPoint3(-10f, 0f, 0f), new TrafficPoint3(0f, 0f, -1f), 3.2f, 25f, 42.42f)
                };

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L0",
                trajectoryId,
                spec,
                laneIndex: 0,
                totalLanesInTrajectory: 1,
                isClosedLoop: true,
                samples);
        }

        private static TrafficLaneDefinition CreateDenseRoundaboutLane(string trajectoryId, float radiusMeters, int sampleCount)
        {
            var spec = new TrafficTrajectorySpec(trajectoryId, TrafficDirectionKind.Rotonda, 0, "Campus", 1, TrafficRoadLayoutKind.Manual, 25f, true);
            var samples = new TrafficLaneSample[sampleCount];
            float stepArc = (float)(2.0 * Math.PI * radiusMeters / sampleCount);

            for (int i = 0; i < sampleCount; i++)
            {
                double angle = 2.0 * Math.PI * i / sampleCount;
                float x = (float)(Math.Cos(angle) * radiusMeters);
                float z = (float)(Math.Sin(angle) * radiusMeters);
                float fx = (float)-Math.Sin(angle);
                float fz = (float)Math.Cos(angle);

                samples[i] = new TrafficLaneSample(
                    i,
                    new TrafficPoint3(x, 0f, z),
                    new TrafficPoint3(fx, 0f, fz),
                    3.2f,
                    25f,
                    i * stepArc);
            }

            return new TrafficLaneDefinition(
                $"{trajectoryId}_L0",
                trajectoryId,
                spec,
                laneIndex: 0,
                totalLanesInTrajectory: 1,
                isClosedLoop: true,
                samples);
        }

        [Test]
        public void Connect_TwoLaneBifurcationToMain1cAndAfluente1c_EnforcesMinimumRampAndNoOverlapOrBacktracking()
        {
            // Vuelta_23 (2c): L0 en x=-1.6, L1 en x=1.6, z=0..40m (paso 2m)
            TrafficLaneDefinition v23L0 = CreateMultiSampleStraightLane("Vuelta_23_Bif_2c_Sep_50kmh", TrafficDirectionKind.Vuelta, -1.6f, 0f, 40f, 21, 0, 2);
            TrafficLaneDefinition v23L1 = CreateMultiSampleStraightLane("Vuelta_23_Bif_2c_Sep_50kmh", TrafficDirectionKind.Vuelta, 1.6f, 0f, 40f, 21, 1, 2);

            // Vuelta_24 (1c): x=-1.6, z=41..81m (paso 2m, solo 1m de hueco respecto a Vuelta_23)
            TrafficLaneDefinition v24 = CreateMultiSampleStraightLane("Vuelta_24_Cont_1c_Sep_50kmh", TrafficDirectionKind.Vuelta, -1.6f, 41f, 81f, 21, 0, 1);

            // Afluente_09 (1c): x=2.2, z=41..81m (paso 2m, bifurcación a la derecha)
            TrafficLaneDefinition afl09 = CreateMultiSampleStraightLane("Afluente_09_Sal_1c_Sep_40kmh", TrafficDirectionKind.Afluente, 2.2f, 41f, 81f, 21, 0, 1);

            var diagnostics = new List<TrafficValidationDiagnostic>();
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { v23L0, v23L1, v24, afl09 }, diagnostics);

            TrafficLaneTransition mainTr = null;
            TrafficLaneTransition branchTr = null;
            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.FromLaneId == v23L0.LaneId && tr.ToLaneId == v24.LaneId) mainTr = tr;
                if (tr.FromLaneId == v23L1.LaneId && tr.ToLaneId == afl09.LaneId) branchTr = tr;
            }

            Assert.That(mainTr, Is.Not.Null, "Vuelta_23 L0 debe conectar con Vuelta_24.");
            Assert.That(branchTr, Is.Not.Null, "Vuelta_23 L1 debe conectar con Afluente_09.");
            Assert.That(mainTr.Kind, Is.EqualTo(TrafficTransitionKind.Merge));
            Assert.That(branchTr.Kind, Is.EqualTo(TrafficTransitionKind.BranchExit));

            // Rampa mínima >= 8.0m en ambos enlaces
            Assert.That(mainTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(8.0f - 0.1f), "Rampa principal debe cumplir mínimo 8m.");
            Assert.That(branchTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(8.0f - 0.1f), "Rampa BranchExit debe cumplir mínimo 8m.");

            // Sin quiebros ni dobleces hacia atrás en ambos conectores
            AssertNoBacktrackingOrKinks(mainTr.ConnectorSamples, "Vuelta_23_L0->Vuelta_24");
            AssertNoBacktrackingOrKinks(branchTr.ConnectorSamples, "Vuelta_23_L1->Afluente_09");

            // Ausencia de superposición entre las dos ramas
            for (int i = 0; i < mainTr.ConnectorSamples.Count; i++)
            {
                for (int j = 0; j < branchTr.ConnectorSamples.Count; j++)
                {
                    float distXZ = TrafficPoint3.DistanceXZ(mainTr.ConnectorSamples[i].Position, branchTr.ConnectorSamples[j].Position);
                    Assert.That(distXZ, Is.GreaterThan(1.0f), "Las ramas Vuelta_24 y Afluente_09 no deben superponerse.");
                }
            }
        }

        [Test]
        public void Connect_LargeLateralShiftMergeOrBranch_ScalesRampProportionallyAtLeast10MetersWithoutKinks()
        {
            // Dos carriles con desplazamiento lateral de ~3.5 m y separación longitudinal inicial de 1 m:
            // la rampa debe escalar proporcionalmente (min 10 m, hasta 20 m) sin quiebros.
            TrafficLaneDefinition laneA = CreateMultiSampleStraightLane(
                "Ida_10_Ramp_1c_Sep_50kmh", TrafficDirectionKind.Ida, 0f, 0f, 50f, 26, 0, 1);
            TrafficLaneDefinition laneB = CreateMultiSampleStraightLane(
                "Ida_11_Ramp_1c_Sep_50kmh", TrafficDirectionKind.Ida, 3.5f, 51f, 101f, 26, 0, 1);

            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(new[] { laneA, laneB });

            TrafficLaneTransition contTr = null;
            for (int i = 0; i < transitions.Count; i++)
            {
                if (transitions[i].FromLaneId == laneA.LaneId && transitions[i].ToLaneId == laneB.LaneId)
                {
                    contTr = transitions[i];
                    break;
                }
            }

            Assert.That(contTr, Is.Not.Null);
            Assert.That(contTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(9.5f),
                "La rampa con desplazamiento lateral debe tener al menos ~10 m.");
            Assert.That(contTr.CurveLengthMeters, Is.GreaterThanOrEqualTo(16.0f),
                "Con 3.5 m de desplazamiento lateral (5x = 17.5 m), la rampa debe escalar proporcionalmente por encima de 10 m.");
            AssertNoBacktrackingOrKinks(contTr.ConnectorSamples, "LargeLateralShift_Ramp");
        }

        private static void AssertNoBacktrackingOrKinks(IReadOnlyList<TrafficLaneSample> samples, string label)
        {
            Assert.That(samples, Is.Not.Null, $"{label}: conector sin muestras.");
            Assert.That(samples.Count, Is.GreaterThanOrEqualTo(2), $"{label}: conector sin muestras.");
            for (int i = 1; i < samples.Count; i++)
            {
                float dot = TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i - 1].ForwardXZ);
                Assert.That(dot, Is.GreaterThan(0.80f), $"{label}: quiebro detectado entre muestra {i - 1} y {i} (dot={dot:F3}).");
                float step = TrafficPoint3.DistanceXZ(samples[i].Position, samples[i - 1].Position);
                Assert.That(step, Is.GreaterThan(0.05f), $"{label}: muestra duplicada o retroceso en {i}.");
            }
        }
    }
}
