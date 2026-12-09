using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Compilador puro en C# de la red vial de tráfico.
    /// Orquesta remuestreo, filtrado de perfil transversal, cálculo de carriles y conexión de grafo.
    /// </summary>
    public sealed class TrafficNetworkCompilerCore
    {
        private readonly TrafficSplineResampler _resampler;
        private readonly RoadWidthProfileFilter _widthFilter;
        private readonly TrafficLaneLayoutCalculator _layoutCalculator;
        private readonly TrafficNetworkConnector _connector;

        public TrafficNetworkCompilerCore()
            : this(
                new TrafficSplineResampler(),
                new RoadWidthProfileFilter(),
                new TrafficLaneLayoutCalculator(),
                new TrafficNetworkConnector())
        {
        }

        public TrafficNetworkCompilerCore(
            TrafficSplineResampler resampler,
            RoadWidthProfileFilter widthFilter,
            TrafficLaneLayoutCalculator layoutCalculator,
            TrafficNetworkConnector connector)
        {
            _resampler = resampler ?? throw new ArgumentNullException(nameof(resampler));
            _widthFilter = widthFilter ?? throw new ArgumentNullException(nameof(widthFilter));
            _layoutCalculator = layoutCalculator ?? throw new ArgumentNullException(nameof(layoutCalculator));
            _connector = connector ?? throw new ArgumentNullException(nameof(connector));
        }

        public TrafficNetworkGraph Compile(
            IReadOnlyList<TrafficRawTrajectory> rawTrajectories,
            float resampleStepMeters = TrafficSplineResampler.DefaultStepMeters,
            IEnumerable<TrafficValidationDiagnostic> initialDiagnostics = null)
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();
            if (initialDiagnostics != null)
            {
                diagnostics.AddRange(initialDiagnostics);
            }

            if (rawTrajectories == null || rawTrajectories.Count == 0)
            {
                return new TrafficNetworkGraph(
                    Array.Empty<TrafficLaneDefinition>(),
                    Array.Empty<TrafficLaneTransition>(),
                    diagnostics);
            }

            var compiledLanes = new List<TrafficLaneDefinition>();

            for (int i = 0; i < rawTrajectories.Count; i++)
            {
                TrafficRawTrajectory raw = rawTrajectories[i];
                if (raw == null)
                {
                    continue;
                }

                CheckTrajectorySelfReversal(raw, diagnostics);

                IReadOnlyList<TrafficRoadCrossSection> crossSections;
                if (raw.CrossSections != null && raw.CrossSections.Count > 0)
                {
                    crossSections = _widthFilter.Filter(raw.CrossSections, raw.Spec, raw.TrajectoryId, diagnostics);
                }
                else
                {
                    IReadOnlyList<TrafficPoint3> resampled = _resampler.Resample(
                        raw.Points,
                        raw.Spec.IsClosedLoop,
                        resampleStepMeters);

                    if (resampled.Count < 2)
                    {
                        diagnostics.Add(new TrafficValidationDiagnostic(
                            TrafficDiagnosticSeverity.Warning,
                            "TRAFFIC_TRAJECTORY_TOO_SHORT",
                            raw.TrajectoryId,
                            "La trayectoria tiene menos de 2 puntos válidos tras el remuestreo y se omite."));
                        continue;
                    }

                    crossSections = BuildDefaultCrossSections(resampled, raw.Spec.IsClosedLoop);
                }

                int? pairedCompM = _layoutCalculator.FindPairedOppositeCompLaneCount(raw, rawTrajectories);
                IReadOnlyList<TrafficLaneDefinition> lanes = _layoutCalculator.CalculateLanes(raw, crossSections, pairedCompM);
                compiledLanes.AddRange(lanes);
            }

            compiledLanes = TrafficOppositeLaneSeparationPass.SeparateOverlappingOppositeLanes(compiledLanes);
            IReadOnlyList<TrafficLaneTransition> transitions = _connector.Connect(compiledLanes, diagnostics);
            ApplyEndpointTransitionSmoothing(compiledLanes, transitions);

            return new TrafficNetworkGraph(compiledLanes, transitions, diagnostics);
        }

        private void ApplyEndpointTransitionSmoothing(
            List<TrafficLaneDefinition> lanes,
            IReadOnlyList<TrafficLaneTransition> transitions)
        {
            var laneIndexById = new Dictionary<string, int>(lanes.Count, StringComparer.Ordinal);
            for (int i = 0; i < lanes.Count; i++)
            {
                laneIndexById[lanes[i].LaneId] = i;
            }

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.ConnectorSamples != null && tr.ConnectorSamples.Count > 0)
                {
                    continue;
                }

                if (tr.Kind != TrafficTransitionKind.Split && tr.Kind != TrafficTransitionKind.Merge)
                {
                    continue;
                }

                if (!laneIndexById.TryGetValue(tr.FromLaneId, out int fromIdx) ||
                    !laneIndexById.TryGetValue(tr.ToLaneId, out int toIdx))
                {
                    continue;
                }

                TrafficLaneDefinition fromLane = lanes[fromIdx];
                TrafficLaneDefinition toLane = lanes[toIdx];
                if (fromLane.Samples.Count < 2 || toLane.Samples.Count < 2)
                {
                    continue;
                }

                if (tr.Kind == TrafficTransitionKind.Split && toLane.TotalLanesInTrajectory > fromLane.TotalLanesInTrajectory)
                {
                    TrafficPoint3 anchor = fromLane.Samples[fromLane.Samples.Count - 1].Position;
                    lanes[toIdx] = _layoutCalculator.SmoothLaneEndpoint(toLane, anchor, atStart: true);
                }
                else if (tr.Kind == TrafficTransitionKind.Merge && fromLane.TotalLanesInTrajectory > toLane.TotalLanesInTrajectory)
                {
                    TrafficPoint3 anchor = toLane.Samples[0].Position;
                    lanes[fromIdx] = _layoutCalculator.SmoothLaneEndpoint(fromLane, anchor, atStart: false);
                }
            }
        }

        private static void CheckTrajectorySelfReversal(
            TrafficRawTrajectory raw,
            ICollection<TrafficValidationDiagnostic> diagnostics)
        {
            if (diagnostics == null || raw.Points == null || raw.Points.Count < 3)
            {
                return;
            }

            IReadOnlyList<TrafficPoint3> points = raw.Points;
            for (int i = 0; i <= points.Count - 3; i++)
            {
                TrafficPoint3 seg1 = (points[i + 1] - points[i]).NormalizedXZ();
                TrafficPoint3 seg2 = (points[i + 2] - points[i + 1]).NormalizedXZ();

                if (seg1.LengthXZ <= 1e-4f || seg2.LengthXZ <= 1e-4f)
                {
                    continue;
                }

                if (TrafficPoint3.DotXZ(seg1, seg2) < -0.5f)
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_TRAJECTORY_SELF_REVERSAL",
                        raw.TrajectoryId,
                        $"La trayectoria '{raw.TrajectoryId}' presenta una inversión brusca de sentido (DotXZ < -0.5) en el punto {i + 1}."));
                    break;
                }
            }
        }

        private static IReadOnlyList<TrafficRoadCrossSection> BuildDefaultCrossSections(
            IReadOnlyList<TrafficPoint3> points,
            bool isClosedLoop)
        {
            int count = points.Count;
            var sections = new TrafficRoadCrossSection[count];

            for (int i = 0; i < count; i++)
            {
                TrafficPoint3 curr = points[i];
                TrafficPoint3 next = isClosedLoop
                    ? points[(i + 1) % count]
                    : (i + 1 < count ? points[i + 1] : curr);
                TrafficPoint3 prev = isClosedLoop
                    ? points[(i - 1 + count) % count]
                    : (i > 0 ? points[i - 1] : curr);

                TrafficPoint3 forward = (next - prev).NormalizedXZ();
                if (forward.LengthXZ <= 1e-6f && i + 1 < count)
                {
                    forward = (next - curr).NormalizedXZ();
                }

                float halfDefaultWidth = TrafficLaneLayoutCalculator.ManualDefaultLaneWidthMeters * 0.5f;

                sections[i] = new TrafficRoadCrossSection(
                    i,
                    curr,
                    forward,
                    hasSurfaceHit: true,
                    surfaceY: curr.Y,
                    leftEdgeDistance: halfDefaultWidth,
                    rightEdgeDistance: halfDefaultWidth);
            }

            return sections;
        }
    }
}
