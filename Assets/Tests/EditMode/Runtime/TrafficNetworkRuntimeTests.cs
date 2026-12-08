using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Runtime.Traffic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public sealed class TrafficNetworkRuntimeTests
    {
        [Test]
        public void TrafficNetworkAsset_ApplyFromCoreGraph_RoundTripsLanesSamplesTransitionsAndDiagnostics()
        {
            var idaSpec = new TrafficTrajectorySpec(
                "Tra_Ida_01_Campus_2_Sep_50",
                TrafficDirectionKind.Ida,
                1,
                "Campus",
                2,
                TrafficRoadLayoutKind.Sep,
                50f,
                true);

            var rotondaSpec = new TrafficTrajectorySpec(
                "Tra_Rotonda_02_Glorieta_1_Comp_30",
                TrafficDirectionKind.Rotonda,
                2,
                "Glorieta",
                1,
                TrafficRoadLayoutKind.Comp,
                30f,
                true);

            var lane1Samples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(0f, 1f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(0f, 1f, 10f), new TrafficPoint3(0f, 0f, 1f), 3.6f, 50f, 10f)
            };

            var lane2Samples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(0f, 1f, 12f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(5f, 1f, 17f), new TrafficPoint3(0f, 0f, -1f), 4.0f, 30f, 7.07f),
                new TrafficLaneSample(2, new TrafficPoint3(0f, 1f, 22f), new TrafficPoint3(-1f, 0f, 0f), 4.0f, 30f, 14.14f)
            };

            var lane1 = new TrafficLaneDefinition(
                "Tra_Ida_01_Campus_L0",
                "Tra_Ida_01_Campus",
                idaSpec,
                0,
                2,
                false,
                lane1Samples);

            var lane2 = new TrafficLaneDefinition(
                "Tra_Rotonda_02_Glorieta_L0",
                "Tra_Rotonda_02_Glorieta",
                rotondaSpec,
                0,
                1,
                true,
                lane2Samples);

            var transitions = new[]
            {
                new TrafficLaneTransition(
                    lane1.LaneId,
                    1,
                    lane2.LaneId,
                    0,
                    TrafficTransitionKind.RoundaboutEntry,
                    2.0f,
                    0.85f)
            };

            var diagnostics = new[]
            {
                new TrafficValidationDiagnostic(
                    TrafficDiagnosticSeverity.Warning,
                    "TRAFFIC_WIDTH_CLAMPED",
                    "Tra_Ida_01_Campus",
                    "Anchura ajustada por perfil.")
            };

            var sourceGraph = new TrafficNetworkGraph(
                new[] { lane1, lane2 },
                transitions,
                diagnostics);

            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            try
            {
                asset.ApplyFromCoreGraph(sourceGraph);
                TrafficNetworkGraph roundTripped = asset.ToCoreGraph();

                Assert.That(roundTripped, Is.Not.Null);
                Assert.That(roundTripped.Lanes.Count, Is.EqualTo(2));
                Assert.That(roundTripped.Transitions.Count, Is.EqualTo(1));
                Assert.That(roundTripped.Diagnostics.Count, Is.EqualTo(1));

                AssertLaneEquals(lane1, roundTripped.Lanes[0]);
                AssertLaneEquals(lane2, roundTripped.Lanes[1]);

                TrafficLaneTransition rtTransition = roundTripped.Transitions[0];
                Assert.That(rtTransition.FromLaneId, Is.EqualTo(lane1.LaneId));
                Assert.That(rtTransition.FromSampleIndex, Is.EqualTo(1));
                Assert.That(rtTransition.ToLaneId, Is.EqualTo(lane2.LaneId));
                Assert.That(rtTransition.ToSampleIndex, Is.EqualTo(0));
                Assert.That(rtTransition.Kind, Is.EqualTo(TrafficTransitionKind.RoundaboutEntry));
                Assert.That(rtTransition.DistanceMeters, Is.EqualTo(2.0f).Within(0.001f));
                Assert.That(rtTransition.AlignmentDotXZ, Is.EqualTo(0.85f).Within(0.001f));

                TrafficValidationDiagnostic rtDiag = roundTripped.Diagnostics[0];
                Assert.That(rtDiag.Severity, Is.EqualTo(TrafficDiagnosticSeverity.Warning));
                Assert.That(rtDiag.Code, Is.EqualTo("TRAFFIC_WIDTH_CLAMPED"));
                Assert.That(rtDiag.TrajectoryId, Is.EqualTo("Tra_Ida_01_Campus"));
                Assert.That(rtDiag.Message, Is.EqualTo("Anchura ajustada por perfil."));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TrafficNetworkSceneAnchor_GetOrBuildGraph_ResolvesAssignedAsset()
        {
            var spec = new TrafficTrajectorySpec(
                "Tra_Vuelta_01_Centro_1_Sep_40",
                TrafficDirectionKind.Vuelta,
                1,
                "Centro",
                1,
                TrafficRoadLayoutKind.Sep,
                40f,
                true);

            var lane = new TrafficLaneDefinition(
                "Tra_Vuelta_01_Centro_L0",
                "Tra_Vuelta_01_Centro",
                spec,
                0,
                1,
                false,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 40f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 40f, 10f)
                });

            var graph = new TrafficNetworkGraph(new[] { lane }, null, null);
            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            var host = new GameObject("Test_TrafficAnchor");

            try
            {
                asset.ApplyFromCoreGraph(graph);
                TrafficNetworkSceneAnchor anchor = host.AddComponent<TrafficNetworkSceneAnchor>();
                anchor.SetNetworkAsset(asset);

                Assert.That(anchor.NetworkAsset, Is.EqualTo(asset));

                TrafficNetworkGraph resolved = anchor.GetOrBuildGraph();
                Assert.That(resolved, Is.Not.Null);
                Assert.That(resolved.Lanes.Count, Is.EqualTo(1));
                Assert.That(resolved.Lanes[0].LaneId, Is.EqualTo(lane.LaneId));
                Assert.That(resolved.Lanes[0].Spec.Direction, Is.EqualTo(TrafficDirectionKind.Vuelta));
                Assert.That(anchor.GetOrBuildGraph(), Is.SameAs(resolved));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TrafficNetworkSceneAnchor_GetOrBuildGraph_WhenAssetIsNull_ReturnsEmptyGraphWithoutException()
        {
            var host = new GameObject("Test_TrafficAnchor_Null");
            try
            {
                TrafficNetworkSceneAnchor anchor = host.AddComponent<TrafficNetworkSceneAnchor>();
                Assert.That(anchor.NetworkAsset, Is.Null);

                TrafficNetworkGraph resolved = null;
                Assert.DoesNotThrow(() => resolved = anchor.GetOrBuildGraph());
                Assert.That(resolved, Is.Not.Null);
                Assert.That(resolved.Lanes, Is.Empty);
                Assert.That(resolved.Transitions, Is.Empty);
                Assert.That(resolved.Diagnostics, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TrafficNetworkAsset_ApplyFromCoreGraph_RoundTripsAfluenteLanesAndBranchTransitions()
        {
            var idaSpec = new TrafficTrajectorySpec(
                "Tra_Ida_01_Campus_1_Sep_50",
                TrafficDirectionKind.Ida,
                1,
                "Campus",
                1,
                TrafficRoadLayoutKind.Sep,
                50f,
                true);

            var afluenteSpec = new TrafficTrajectorySpec(
                "Tra_Afluente_02_Acceso_1_Sep_30",
                TrafficDirectionKind.Afluente,
                2,
                "Acceso",
                1,
                TrafficRoadLayoutKind.Sep,
                30f,
                true);

            var vueltaSpec = new TrafficTrajectorySpec(
                "Tra_Vuelta_03_Campus_1_Sep_50",
                TrafficDirectionKind.Vuelta,
                3,
                "Campus",
                1,
                TrafficRoadLayoutKind.Sep,
                50f,
                true);

            var idaLane = new TrafficLaneDefinition(
                "Tra_Ida_01_Campus_L0",
                "Tra_Ida_01_Campus",
                idaSpec,
                0,
                1,
                false,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(0f, 0f, 20f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 20f)
                });

            var afluenteLane = new TrafficLaneDefinition(
                "Tra_Afluente_02_Acceso_L0",
                "Tra_Afluente_02_Acceso",
                afluenteSpec,
                0,
                1,
                false,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(1.5f, 0f, 22f), new TrafficPoint3(0.707f, 0f, 0.707f), 3.2f, 30f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(12f, 0f, 32.5f), new TrafficPoint3(0.707f, 0f, 0.707f), 3.2f, 30f, 14.85f)
                });

            var vueltaLane = new TrafficLaneDefinition(
                "Tra_Vuelta_03_Campus_L0",
                "Tra_Vuelta_03_Campus",
                vueltaSpec,
                0,
                1,
                false,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(14f, 0f, 34f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(14f, 0f, 54f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 20f)
                });

            var branchExit = new TrafficLaneTransition(
                idaLane.LaneId,
                1,
                afluenteLane.LaneId,
                0,
                TrafficTransitionKind.BranchExit,
                2.5f,
                0.707f);

            var branchEntry = new TrafficLaneTransition(
                afluenteLane.LaneId,
                1,
                vueltaLane.LaneId,
                0,
                TrafficTransitionKind.BranchEntry,
                2.5f,
                0.707f);

            var sourceGraph = new TrafficNetworkGraph(
                new[] { idaLane, afluenteLane, vueltaLane },
                new[] { branchExit, branchEntry },
                null);

            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            try
            {
                asset.ApplyFromCoreGraph(sourceGraph);
                TrafficNetworkGraph roundTripped = asset.ToCoreGraph();

                Assert.That(roundTripped, Is.Not.Null);
                Assert.That(roundTripped.Lanes.Count, Is.EqualTo(3));
                Assert.That(roundTripped.Transitions.Count, Is.EqualTo(2));
                Assert.That(roundTripped.Diagnostics, Is.Empty);

                AssertLaneEquals(idaLane, roundTripped.Lanes[0]);
                AssertLaneEquals(afluenteLane, roundTripped.Lanes[1]);
                AssertLaneEquals(vueltaLane, roundTripped.Lanes[2]);

                AssertTransitionEquals(branchExit, roundTripped.Transitions[0]);
                AssertTransitionEquals(branchEntry, roundTripped.Transitions[1]);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TrafficNetworkAsset_ApplyFromCoreGraph_RoundTripsTransitionConnectorSamplesAndCurveLength()
        {
            var idaSpec = new TrafficTrajectorySpec(
                "Tra_Ida_01_Campus_1_Sep_50",
                TrafficDirectionKind.Ida,
                1,
                "Campus",
                1,
                TrafficRoadLayoutKind.Sep,
                50f,
                true);

            var rotondaSpec = new TrafficTrajectorySpec(
                "Tra_Rotonda_02_Glorieta_1_Comp_30",
                TrafficDirectionKind.Rotonda,
                2,
                "Glorieta",
                1,
                TrafficRoadLayoutKind.Comp,
                30f,
                true);

            var lane1 = new TrafficLaneDefinition(
                "Tra_Ida_01_Campus_L0",
                "Tra_Ida_01_Campus",
                idaSpec,
                0,
                1,
                false,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 10f)
                });

            var lane2 = new TrafficLaneDefinition(
                "Tra_Rotonda_02_Glorieta_L0",
                "Tra_Rotonda_02_Glorieta",
                rotondaSpec,
                0,
                1,
                true,
                new[]
                {
                    new TrafficLaneSample(0, new TrafficPoint3(4f, 0f, 14f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 0f),
                    new TrafficLaneSample(1, new TrafficPoint3(8f, 0f, 10f), new TrafficPoint3(0f, 0f, -1f), 4.0f, 30f, 6.28f)
                });

            var connectorSamples = new[]
            {
                new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 10f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(1.5f, 0f, 12.8f), new TrafficPoint3(0.707f, 0f, 0.707f), 3.75f, 40f, 3.18f),
                new TrafficLaneSample(2, new TrafficPoint3(4f, 0f, 14f), new TrafficPoint3(1f, 0f, 0f), 4.0f, 30f, 6.36f)
            };

            var transition = new TrafficLaneTransition(
                lane1.LaneId,
                1,
                lane2.LaneId,
                0,
                TrafficTransitionKind.RoundaboutEntry,
                5.657f,
                0.0f,
                connectorSamples,
                6.36f);

            var sourceGraph = new TrafficNetworkGraph(
                new[] { lane1, lane2 },
                new[] { transition },
                null);

            TrafficNetworkAsset asset = ScriptableObject.CreateInstance<TrafficNetworkAsset>();
            try
            {
                asset.ApplyFromCoreGraph(sourceGraph);
                TrafficNetworkGraph roundTripped = asset.ToCoreGraph();

                Assert.That(roundTripped, Is.Not.Null);
                Assert.That(roundTripped.Transitions.Count, Is.EqualTo(1));

                TrafficLaneTransition rtTransition = roundTripped.Transitions[0];
                AssertTransitionEquals(transition, rtTransition);
                Assert.That(rtTransition.CurveLengthMeters, Is.EqualTo(6.36f).Within(0.001f));
                Assert.That(rtTransition.ConnectorSamples.Count, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TrafficNetworkSceneAnchor_ShowAfluentes_DefaultsToTrueAndIsModifiable()
        {
            var host = new GameObject("Test_TrafficAnchor_ShowAfluentes");
            try
            {
                TrafficNetworkSceneAnchor anchor = host.AddComponent<TrafficNetworkSceneAnchor>();
                Assert.That(anchor.ShowAfluentes, Is.True);

                var serializedAnchor = new SerializedObject(anchor);
                SerializedProperty showAfluentesProp = serializedAnchor.FindProperty("_showAfluentes");
                Assert.That(showAfluentesProp, Is.Not.Null);

                showAfluentesProp.boolValue = false;
                serializedAnchor.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(anchor.ShowAfluentes, Is.False);

                showAfluentesProp.boolValue = true;
                serializedAnchor.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(anchor.ShowAfluentes, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static void AssertTransitionEquals(TrafficLaneTransition expected, TrafficLaneTransition actual)
        {
            Assert.That(actual.FromLaneId, Is.EqualTo(expected.FromLaneId));
            Assert.That(actual.FromSampleIndex, Is.EqualTo(expected.FromSampleIndex));
            Assert.That(actual.ToLaneId, Is.EqualTo(expected.ToLaneId));
            Assert.That(actual.ToSampleIndex, Is.EqualTo(expected.ToSampleIndex));
            Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
            Assert.That(actual.DistanceMeters, Is.EqualTo(expected.DistanceMeters).Within(0.001f));
            Assert.That(actual.AlignmentDotXZ, Is.EqualTo(expected.AlignmentDotXZ).Within(0.001f));
            Assert.That(actual.CurveLengthMeters, Is.EqualTo(expected.CurveLengthMeters).Within(0.001f));

            int expectedCount = expected.ConnectorSamples != null ? expected.ConnectorSamples.Count : 0;
            Assert.That(actual.ConnectorSamples, Is.Not.Null);
            Assert.That(actual.ConnectorSamples.Count, Is.EqualTo(expectedCount));

            for (int i = 0; i < expectedCount; i++)
            {
                AssertSampleEquals(expected.ConnectorSamples[i], actual.ConnectorSamples[i]);
            }
        }

        private static void AssertLaneEquals(TrafficLaneDefinition expected, TrafficLaneDefinition actual)
        {
            Assert.That(actual.LaneId, Is.EqualTo(expected.LaneId));
            Assert.That(actual.TrajectoryId, Is.EqualTo(expected.TrajectoryId));
            Assert.That(actual.Spec.RawName, Is.EqualTo(expected.Spec.RawName));
            Assert.That(actual.Spec.Direction, Is.EqualTo(expected.Spec.Direction));
            Assert.That(actual.Spec.OrderNumber, Is.EqualTo(expected.Spec.OrderNumber));
            Assert.That(actual.Spec.ZoneName, Is.EqualTo(expected.Spec.ZoneName));
            Assert.That(actual.Spec.LaneCount, Is.EqualTo(expected.Spec.LaneCount));
            Assert.That(actual.Spec.LayoutKind, Is.EqualTo(expected.Spec.LayoutKind));
            Assert.That(actual.Spec.SpeedLimitKmh, Is.EqualTo(expected.Spec.SpeedLimitKmh).Within(0.001f));
            Assert.That(actual.Spec.HasExplicitSpeedLimit, Is.EqualTo(expected.Spec.HasExplicitSpeedLimit));
            Assert.That(actual.LaneIndex, Is.EqualTo(expected.LaneIndex));
            Assert.That(actual.TotalLanesInTrajectory, Is.EqualTo(expected.TotalLanesInTrajectory));
            Assert.That(actual.IsClosedLoop, Is.EqualTo(expected.IsClosedLoop));
            Assert.That(actual.TotalLengthMeters, Is.EqualTo(expected.TotalLengthMeters).Within(0.001f));
            Assert.That(actual.Samples.Count, Is.EqualTo(expected.Samples.Count));

            for (int i = 0; i < expected.Samples.Count; i++)
            {
                AssertSampleEquals(expected.Samples[i], actual.Samples[i]);
            }
        }

        private static void AssertSampleEquals(TrafficLaneSample expSample, TrafficLaneSample actSample)
        {
            Assert.That(actSample.SampleIndex, Is.EqualTo(expSample.SampleIndex));
            Assert.That(actSample.Position.X, Is.EqualTo(expSample.Position.X).Within(0.001f));
            Assert.That(actSample.Position.Y, Is.EqualTo(expSample.Position.Y).Within(0.001f));
            Assert.That(actSample.Position.Z, Is.EqualTo(expSample.Position.Z).Within(0.001f));
            Assert.That(actSample.ForwardXZ.X, Is.EqualTo(expSample.ForwardXZ.X).Within(0.001f));
            Assert.That(actSample.ForwardXZ.Y, Is.EqualTo(expSample.ForwardXZ.Y).Within(0.001f));
            Assert.That(actSample.ForwardXZ.Z, Is.EqualTo(expSample.ForwardXZ.Z).Within(0.001f));
            Assert.That(actSample.LaneWidthMeters, Is.EqualTo(expSample.LaneWidthMeters).Within(0.001f));
            Assert.That(actSample.SpeedLimitKmh, Is.EqualTo(expSample.SpeedLimitKmh).Within(0.001f));
            Assert.That(actSample.DistanceAlongLaneMeters, Is.EqualTo(expSample.DistanceAlongLaneMeters).Within(0.001f));
        }
    }
}
