using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Ancla de escena que expone el grafo compilado de la red vial y dibuja sus Gizmos de diagnóstico.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrafficNetworkSceneAnchor : MonoBehaviour
    {
        private const float ArrowSpacingMeters = 18f;
        private const float GizmoHeightOffset = 0.25f;

        [SerializeField] private TrafficNetworkAsset _networkAsset;
        [Header("Gizmos")]
        [SerializeField] private bool _showLanes = true;
        [SerializeField] private bool _showAfluentes = true;
        [SerializeField] private bool _showWidths = true;
        [SerializeField] private bool _showArrows = true;
        [SerializeField] private bool _showTransitions = true;
        [SerializeField] private bool _showTransitionNodes = true;
        [SerializeField] private bool _showWarnings = true;
        [SerializeField] private bool _showSpeedLabels = false;

        private TrafficNetworkGraph _cachedGraph;
        private TrafficNetworkAsset _cachedForAsset;

        public TrafficNetworkAsset NetworkAsset => _networkAsset;
        public bool ShowLanes => _showLanes;
        public bool ShowAfluentes => _showAfluentes;
        public bool ShowWidths => _showWidths;
        public bool ShowArrows => _showArrows;
        public bool ShowTransitions => _showTransitions;
        public bool ShowTransitionNodes => _showTransitionNodes;
        public bool ShowWarnings => _showWarnings;
        public bool ShowSpeedLabels => _showSpeedLabels;

        public TrafficNetworkGraph GetOrBuildGraph()
        {
            if (_cachedGraph != null && ReferenceEquals(_cachedForAsset, _networkAsset))
            {
                return _cachedGraph;
            }

            _cachedForAsset = _networkAsset;
            _cachedGraph = _networkAsset != null
                ? _networkAsset.ToCoreGraph()
                : new TrafficNetworkGraph(null, null, null);
            return _cachedGraph;
        }

        public void SetNetworkAsset(TrafficNetworkAsset asset)
        {
            _networkAsset = asset;
            _cachedGraph = null;
            _cachedForAsset = null;
        }

        public void InvalidateCache()
        {
            _cachedGraph = null;
            _cachedForAsset = null;
        }

        private void OnValidate()
        {
            _cachedGraph = null;
            _cachedForAsset = null;
        }

        private void OnDrawGizmos()
        {
            if (_networkAsset == null)
            {
                return;
            }

            TrafficNetworkGraph graph = GetOrBuildGraph();
            if (graph == null || graph.Lanes.Count == 0)
            {
                return;
            }

            if (_showLanes || _showWidths || _showArrows)
            {
                DrawLanes(graph);
            }

            if (_showTransitions)
            {
                DrawTransitions(graph);
            }

            if (_showWarnings)
            {
                DrawWarnings(graph);
            }
        }

        private void DrawLanes(TrafficNetworkGraph graph)
        {
            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (!_showAfluentes && lane.Spec.Direction == TrafficDirectionKind.Afluente)
                {
                    continue;
                }

                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                if (samples == null || samples.Count < 2)
                {
                    continue;
                }

                Color baseColor = GetDirectionColor(lane.Spec.Direction);
                Color widthColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0.35f);

                float nextArrowDistance = ArrowSpacingMeters * 0.5f;

                int segmentCount = lane.IsClosedLoop ? samples.Count : samples.Count - 1;
                for (int s = 0; s < segmentCount; s++)
                {
                    TrafficLaneSample a = samples[s];
                    TrafficLaneSample b = samples[(s + 1) % samples.Count];

                    Vector3 posA = ToVector3(a.Position) + Vector3.up * GizmoHeightOffset;
                    Vector3 posB = ToVector3(b.Position) + Vector3.up * GizmoHeightOffset;

                    if (_showLanes)
                    {
                        Gizmos.color = baseColor;
                        Gizmos.DrawLine(posA, posB);
                    }

                    if (_showWidths)
                    {
                        Vector3 rightA = ToRightVector3(a.ForwardXZ);
                        Vector3 rightB = ToRightVector3(b.ForwardXZ);
                        float halfA = a.LaneWidthMeters * 0.5f;
                        float halfB = b.LaneWidthMeters * 0.5f;

                        Gizmos.color = widthColor;
                        Gizmos.DrawLine(posA - rightA * halfA, posB - rightB * halfB);
                        Gizmos.DrawLine(posA + rightA * halfA, posB + rightB * halfB);
                    }

                    if (_showArrows && a.DistanceAlongLaneMeters >= nextArrowDistance)
                    {
                        DrawArrowHead(posA, ToVector3(a.ForwardXZ), baseColor);
                        nextArrowDistance = a.DistanceAlongLaneMeters + ArrowSpacingMeters;
                    }
                }

                if (lane.Spec.Direction == TrafficDirectionKind.Afluente)
                {
                    DrawAfluenteRoleMarker(graph, lane, samples);
                }
            }
        }

        private static void DrawAfluenteRoleMarker(
            TrafficNetworkGraph graph,
            TrafficLaneDefinition lane,
            IReadOnlyList<TrafficLaneSample> samples)
        {
            TrafficLaneRole role = graph.GetLaneRole(lane.LaneId);
            if (role == TrafficLaneRole.AfluenteExitSink)
            {
                Vector3 endPos = ToVector3(samples[samples.Count - 1].Position) + Vector3.up * (GizmoHeightOffset + 0.1f);
                Gizmos.color = new Color(1f, 0.38f, 0.15f, 0.95f);
                Gizmos.DrawSphere(endPos, 0.45f);
            }
            else if (role == TrafficLaneRole.AfluenteEntrySource)
            {
                Vector3 startPos = ToVector3(samples[0].Position) + Vector3.up * (GizmoHeightOffset + 0.1f);
                Gizmos.color = new Color(0.45f, 1f, 0.45f, 0.95f);
                Gizmos.DrawSphere(startPos, 0.45f);
            }
        }

        private readonly struct TransitionGroupKey : IEquatable<TransitionGroupKey>
        {
            public readonly TrafficTransitionKind Kind;
            public readonly string FromTrajectoryId;
            public readonly string ToTrajectoryId;

            public TransitionGroupKey(TrafficTransitionKind kind, string fromTrajectoryId, string toTrajectoryId)
            {
                Kind = kind;
                FromTrajectoryId = fromTrajectoryId;
                ToTrajectoryId = toTrajectoryId;
            }

            public bool Equals(TransitionGroupKey other)
            {
                return Kind == other.Kind &&
                       string.Equals(FromTrajectoryId, other.FromTrajectoryId, StringComparison.Ordinal) &&
                       string.Equals(ToTrajectoryId, other.ToTrajectoryId, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is TransitionGroupKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)Kind;
                    hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(FromTrajectoryId ?? string.Empty);
                    hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(ToTrajectoryId ?? string.Empty);
                    return hash;
                }
            }
        }

        private readonly struct TransitionDrawItem
        {
            public readonly TrafficLaneTransition Transition;
            public readonly TrafficLaneDefinition FromLane;
            public readonly TrafficLaneDefinition ToLane;

            public TransitionDrawItem(
                TrafficLaneTransition transition,
                TrafficLaneDefinition fromLane,
                TrafficLaneDefinition toLane)
            {
                Transition = transition;
                FromLane = fromLane;
                ToLane = toLane;
            }
        }

        private void DrawTransitions(TrafficNetworkGraph graph)
        {
            IReadOnlyList<TrafficLaneTransition> transitions = graph.Transitions;
            Dictionary<TransitionGroupKey, List<TransitionDrawItem>> grouped = null;

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (!graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane) ||
                    !graph.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition toLane))
                {
                    continue;
                }

                if (!_showAfluentes &&
                    (fromLane.Spec.Direction == TrafficDirectionKind.Afluente ||
                     toLane.Spec.Direction == TrafficDirectionKind.Afluente))
                {
                    continue;
                }

                if (tr.FromSampleIndex < 0 || tr.FromSampleIndex >= fromLane.Samples.Count ||
                    tr.ToSampleIndex < 0 || tr.ToSampleIndex >= toLane.Samples.Count)
                {
                    continue;
                }

                var item = new TransitionDrawItem(tr, fromLane, toLane);
                if (!IsGroupedTransitionKind(tr.Kind))
                {
                    DrawSingleTransition(item, drawLeftEdge: true, drawRightEdge: true);
                    continue;
                }

                grouped ??= new Dictionary<TransitionGroupKey, List<TransitionDrawItem>>();
                var key = new TransitionGroupKey(tr.Kind, fromLane.TrajectoryId, toLane.TrajectoryId);
                if (!grouped.TryGetValue(key, out List<TransitionDrawItem> list))
                {
                    list = new List<TransitionDrawItem>(2);
                    grouped.Add(key, list);
                }

                list.Add(item);
            }

            if (grouped == null)
            {
                return;
            }

            foreach (KeyValuePair<TransitionGroupKey, List<TransitionDrawItem>> pair in grouped)
            {
                List<TransitionDrawItem> list = pair.Value;
                if (list.Count == 1)
                {
                    DrawSingleTransition(list[0], drawLeftEdge: true, drawRightEdge: true);
                    continue;
                }

                int leftmostIndex = 0;
                int rightmostIndex = 0;
                for (int i = 1; i < list.Count; i++)
                {
                    if (CompareTransitionLaneOrder(list[i], list[leftmostIndex]) < 0)
                    {
                        leftmostIndex = i;
                    }

                    if (CompareTransitionLaneOrder(list[i], list[rightmostIndex]) > 0)
                    {
                        rightmostIndex = i;
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    DrawSingleTransition(
                        list[i],
                        drawLeftEdge: i == leftmostIndex,
                        drawRightEdge: i == rightmostIndex);
                }
            }
        }

        private static bool IsGroupedTransitionKind(TrafficTransitionKind kind)
        {
            return kind == TrafficTransitionKind.Split ||
                   kind == TrafficTransitionKind.Merge ||
                   kind == TrafficTransitionKind.RoundaboutEntry ||
                   kind == TrafficTransitionKind.RoundaboutExit;
        }

        private static int CompareTransitionLaneOrder(TransitionDrawItem a, TransitionDrawItem b)
        {
            bool useFromPrimaryA = a.FromLane.TotalLanesInTrajectory > a.ToLane.TotalLanesInTrajectory;
            int aPrimary = useFromPrimaryA ? a.FromLane.LaneIndex : a.ToLane.LaneIndex;
            int aSecondary = useFromPrimaryA ? a.ToLane.LaneIndex : a.FromLane.LaneIndex;

            bool useFromPrimaryB = b.FromLane.TotalLanesInTrajectory > b.ToLane.TotalLanesInTrajectory;
            int bPrimary = useFromPrimaryB ? b.FromLane.LaneIndex : b.ToLane.LaneIndex;
            int bSecondary = useFromPrimaryB ? b.ToLane.LaneIndex : b.FromLane.LaneIndex;

            int cmp = aPrimary.CompareTo(bPrimary);
            return cmp != 0 ? cmp : aSecondary.CompareTo(bSecondary);
        }

        private void DrawSingleTransition(TransitionDrawItem item, bool drawLeftEdge, bool drawRightEdge)
        {
            TrafficLaneTransition tr = item.Transition;
            Vector3 fromPos = ToVector3(item.FromLane.Samples[tr.FromSampleIndex].Position) + Vector3.up * (GizmoHeightOffset + 0.1f);
            Vector3 toPos = ToVector3(item.ToLane.Samples[tr.ToSampleIndex].Position) + Vector3.up * (GizmoHeightOffset + 0.1f);

            Color transitionColor = GetTransitionColor(tr.Kind);
            IReadOnlyList<TrafficLaneSample> connectorSamples = tr.ConnectorSamples;

            if (connectorSamples != null && connectorSamples.Count >= 2)
            {
                DrawCurvedTransition(connectorSamples, tr.CurveLengthMeters, transitionColor, drawLeftEdge, drawRightEdge);
            }
            else
            {
                Gizmos.color = transitionColor;
                Gizmos.DrawLine(fromPos, toPos);
            }

            if (_showTransitionNodes)
            {
                Gizmos.color = transitionColor;
                Gizmos.DrawSphere(fromPos, 0.26f);
                Gizmos.DrawSphere(toPos, 0.26f);
            }
        }

        private void DrawCurvedTransition(
            IReadOnlyList<TrafficLaneSample> samples,
            float curveLengthMeters,
            Color transitionColor,
            bool drawLeftEdge,
            bool drawRightEdge)
        {
            float curveHeight = GizmoHeightOffset + 0.04f;
            Color widthColor = new Color(transitionColor.r, transitionColor.g, transitionColor.b, 0.35f);
            bool useSpacedArrows = curveLengthMeters > ArrowSpacingMeters;
            float nextArrowDistance = ArrowSpacingMeters * 0.5f;
            bool drewArrow = false;

            for (int s = 0; s < samples.Count - 1; s++)
            {
                TrafficLaneSample a = samples[s];
                TrafficLaneSample b = samples[s + 1];

                Vector3 posA = ToVector3(a.Position) + Vector3.up * curveHeight;
                Vector3 posB = ToVector3(b.Position) + Vector3.up * curveHeight;

                Gizmos.color = transitionColor;
                Gizmos.DrawLine(posA, posB);

                if (_showWidths && (drawLeftEdge || drawRightEdge))
                {
                    Vector3 rightA = ToRightVector3(a.ForwardXZ);
                    Vector3 rightB = ToRightVector3(b.ForwardXZ);
                    float halfA = a.LaneWidthMeters * 0.5f;
                    float halfB = b.LaneWidthMeters * 0.5f;

                    Gizmos.color = widthColor;
                    if (drawLeftEdge)
                    {
                        Gizmos.DrawLine(posA - rightA * halfA, posB - rightB * halfB);
                    }

                    if (drawRightEdge)
                    {
                        Gizmos.DrawLine(posA + rightA * halfA, posB + rightB * halfB);
                    }
                }

                if (_showArrows && useSpacedArrows && a.DistanceAlongLaneMeters >= nextArrowDistance)
                {
                    DrawArrowHead(posA, ToVector3(a.ForwardXZ), transitionColor);
                    nextArrowDistance = a.DistanceAlongLaneMeters + ArrowSpacingMeters;
                    drewArrow = true;
                }
            }

            if (_showArrows && !drewArrow)
            {
                TrafficLaneSample mid = samples[samples.Count / 2];
                Vector3 midPos = ToVector3(mid.Position) + Vector3.up * curveHeight;
                DrawArrowHead(midPos, ToVector3(mid.ForwardXZ), transitionColor);
            }
        }

        private void DrawWarnings(TrafficNetworkGraph graph)
        {
            IReadOnlyList<TrafficValidationDiagnostic> diagnostics = graph.Diagnostics;
            if (diagnostics == null || diagnostics.Count == 0)
            {
                return;
            }

            var warnedTrajectories = new Dictionary<string, TrafficDiagnosticSeverity>(StringComparer.Ordinal);
            for (int i = 0; i < diagnostics.Count; i++)
            {
                TrafficValidationDiagnostic diag = diagnostics[i];
                if (diag.Severity == TrafficDiagnosticSeverity.Info || string.IsNullOrEmpty(diag.TrajectoryId))
                {
                    continue;
                }

                if (!warnedTrajectories.TryGetValue(diag.TrajectoryId, out TrafficDiagnosticSeverity existing) ||
                    diag.Severity > existing)
                {
                    warnedTrajectories[diag.TrajectoryId] = diag.Severity;
                }
            }

            if (warnedTrajectories.Count == 0)
            {
                return;
            }

            var drawn = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<TrafficLaneDefinition> lanes = graph.Lanes;
            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (!_showAfluentes && lane.Spec.Direction == TrafficDirectionKind.Afluente)
                {
                    continue;
                }

                if (lane.Samples.Count == 0 || !drawn.Add(lane.TrajectoryId))
                {
                    continue;
                }

                if (!warnedTrajectories.TryGetValue(lane.TrajectoryId, out TrafficDiagnosticSeverity severity))
                {
                    continue;
                }

                TrafficLaneSample midSample = lane.Samples[lane.Samples.Count / 2];
                Vector3 markerPos = ToVector3(midSample.Position) + Vector3.up * 2.0f;

                Gizmos.color = severity == TrafficDiagnosticSeverity.Error
                    ? new Color(1f, 0.15f, 0.15f, 0.95f)
                    : new Color(1f, 0.88f, 0.12f, 0.95f);
                Gizmos.DrawWireSphere(markerPos, 1.4f);
            }
        }

        private static void DrawArrowHead(Vector3 position, Vector3 forwardXZ, Color color)
        {
            Vector3 fwd = new Vector3(forwardXZ.x, 0f, forwardXZ.z);
            if (fwd.sqrMagnitude <= 1e-5f)
            {
                return;
            }

            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 tip = position + fwd * 1.1f;
            Vector3 leftWing = position - fwd * 0.6f - right * 0.7f;
            Vector3 rightWing = position - fwd * 0.6f + right * 0.7f;

            Gizmos.color = color;
            Gizmos.DrawLine(tip, leftWing);
            Gizmos.DrawLine(tip, rightWing);
        }

        public static Color GetDirectionColor(TrafficDirectionKind direction)
        {
            switch (direction)
            {
                case TrafficDirectionKind.Ida:
                    return new Color(0.18f, 0.55f, 1.0f, 0.95f);
                case TrafficDirectionKind.Vuelta:
                    return new Color(0.95f, 0.22f, 0.22f, 0.95f);
                case TrafficDirectionKind.Rotonda:
                    return new Color(1.0f, 0.58f, 0.10f, 0.95f);
                case TrafficDirectionKind.Afluente:
                    return new Color(0.18f, 0.85f, 0.35f, 0.95f);
                default:
                    return Color.white;
            }
        }

        private static Color GetTransitionColor(TrafficTransitionKind kind)
        {
            switch (kind)
            {
                case TrafficTransitionKind.Continuation:
                    return new Color(0.20f, 0.95f, 0.45f, 0.95f);
                case TrafficTransitionKind.Split:
                case TrafficTransitionKind.Merge:
                    return new Color(1.0f, 0.90f, 0.20f, 0.95f);
                case TrafficTransitionKind.RoundaboutEntry:
                case TrafficTransitionKind.RoundaboutExit:
                case TrafficTransitionKind.RoundaboutLoop:
                    return new Color(1.0f, 0.45f, 0.85f, 0.95f);
                case TrafficTransitionKind.BranchExit:
                case TrafficTransitionKind.BranchEntry:
                    return new Color(0.15f, 0.90f, 0.95f, 0.95f);
                default:
                    return Color.cyan;
            }
        }

        private static Vector3 ToVector3(TrafficPoint3 p) => new Vector3(p.X, p.Y, p.Z);

        private static Vector3 ToRightVector3(TrafficPoint3 forwardXZ)
        {
            TrafficPoint3 right = forwardXZ.RightXZ();
            return new Vector3(right.X, 0f, right.Z);
        }
    }
}
