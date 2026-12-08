using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Filtra perfiles transversales de calzada eliminando huecos (!HasSurfaceHit), picos/ensanchamientos
    /// no sostenidos, estrangulamientos cortos y excesos sobre el techo físico por carril,
    /// interpolando linealmente cada borde y la altura de superficie por separado.
    /// </summary>
    public sealed class RoadWidthProfileFilter
    {
        public const float JumpThresholdMeters = 1.5f;
        public const float MaxInterpolatedZoneMeters = 25.0f;
        public const float MinEffectiveWidthMeters = 2.6f;
        public const float MinSustainedWideningMeters = 22.0f;
        public const float MaxWidthPerLaneMeters = 4.8f;
        public const float MaxWidthExtraAllowanceMeters = 2.5f;
        private const float MinSustainedNarrowingMeters = 12.0f;

        public IReadOnlyList<TrafficRoadCrossSection> Filter(
            IReadOnlyList<TrafficRoadCrossSection> rawSections,
            string trajectoryId,
            ICollection<TrafficValidationDiagnostic> diagnostics = null)
        {
            return Filter(rawSections, null, trajectoryId, diagnostics);
        }

        public IReadOnlyList<TrafficRoadCrossSection> Filter(
            IReadOnlyList<TrafficRoadCrossSection> rawSections,
            TrafficTrajectorySpec spec,
            string trajectoryId,
            ICollection<TrafficValidationDiagnostic> diagnostics = null)
        {
            if (rawSections == null || rawSections.Count == 0)
            {
                return Array.Empty<TrafficRoadCrossSection>();
            }

            int count = rawSections.Count;
            if (!HasAnySurfaceHit(rawSections))
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_WIDTH_NO_SURFACE", trajectoryId,
                    "Ninguna muestra transversal obtuvo impacto de superficie estable.");
                return CopySections(rawSections);
            }

            if (spec != null && spec.LayoutKind == TrafficRoadLayoutKind.Manual)
            {
                TrafficRoadCrossSection[] manualResult = RepairManualSurfaceYOnly(rawSections);
                ReportLongInterpolations(rawSections, manualResult, trajectoryId, diagnostics);
                ValidateEffectiveWidths(manualResult, trajectoryId, diagnostics);
                return manualResult;
            }

            float maxTotalWidth = ComputeMaxTotalWidth(spec);
            float totalLength = MeasurePolylineLength(rawSections, 0, count - 1);
            float sustainedWideningMeters = Math.Min(MinSustainedWideningMeters, Math.Max(10f, totalLength * 0.45f));

            ComputeEdgeMedians(rawSections, maxTotalWidth, out float medianLeft, out float medianRight);

            bool[] leftStable = ClassifyEdgeStability(rawSections, isLeft: true, medianLeft, maxTotalWidth, sustainedWideningMeters);
            bool[] rightStable = ClassifyEdgeStability(rawSections, isLeft: false, medianRight, maxTotalWidth, sustainedWideningMeters);
            bool[] surfaceStable = ClassifySurfaceYStability(rawSections);

            float[] repairedLeft = InterpolateScalarChannel(rawSections, leftStable, s => s.LeftEdgeDistance, medianLeft);
            float[] repairedRight = InterpolateScalarChannel(rawSections, rightStable, s => s.RightEdgeDistance, medianRight);
            float[] repairedY = InterpolateScalarChannel(rawSections, surfaceStable, s => s.SurfaceY, 0f);

            var result = new TrafficRoadCrossSection[count];
            for (int i = 0; i < count; i++)
            {
                bool interpolated = !leftStable[i] || !rightStable[i] || !surfaceStable[i];
                result[i] = interpolated
                    ? rawSections[i].WithRepairedValues(repairedY[i], repairedLeft[i], repairedRight[i], isInterpolated: true)
                    : rawSections[i];
            }

            ReportLongInterpolations(rawSections, result, trajectoryId, diagnostics);
            ValidateEffectiveWidths(result, trajectoryId, diagnostics);
            return result;
        }

        private static bool HasAnySurfaceHit(IReadOnlyList<TrafficRoadCrossSection> sections)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].HasSurfaceHit)
                {
                    return true;
                }
            }

            return false;
        }

        private static TrafficRoadCrossSection[] CopySections(IReadOnlyList<TrafficRoadCrossSection> sections)
        {
            var copy = new TrafficRoadCrossSection[sections.Count];
            for (int i = 0; i < sections.Count; i++)
            {
                copy[i] = sections[i];
            }

            return copy;
        }

        private static TrafficRoadCrossSection[] RepairManualSurfaceYOnly(IReadOnlyList<TrafficRoadCrossSection> rawSections)
        {
            int count = rawSections.Count;
            bool[] surfaceStable = new bool[count];
            for (int i = 0; i < count; i++)
            {
                surfaceStable[i] = rawSections[i].HasSurfaceHit;
            }

            float[] repairedY = InterpolateScalarChannel(rawSections, surfaceStable, s => s.SurfaceY, 0f);
            var result = new TrafficRoadCrossSection[count];

            for (int i = 0; i < count; i++)
            {
                TrafficRoadCrossSection s = rawSections[i];
                result[i] = s.HasSurfaceHit
                    ? s
                    : s.WithRepairedValues(repairedY[i], s.LeftEdgeDistance, s.RightEdgeDistance, isInterpolated: true);
            }

            return result;
        }

        private static float ComputeMaxTotalWidth(TrafficTrajectorySpec spec)
        {
            if (spec == null || spec.LayoutKind == TrafficRoadLayoutKind.Manual)
            {
                return float.PositiveInfinity;
            }

            int effectiveLanes = spec.LayoutKind == TrafficRoadLayoutKind.Comp
                ? spec.LaneCount * 2
                : spec.LaneCount;

            return effectiveLanes * MaxWidthPerLaneMeters + MaxWidthExtraAllowanceMeters;
        }

        private static void ComputeEdgeMedians(
            IReadOnlyList<TrafficRoadCrossSection> sections,
            float maxTotalWidth,
            out float medianLeft,
            out float medianRight)
        {
            var allLeft = new List<float>(sections.Count);
            var allRight = new List<float>(sections.Count);
            var cappedLeft = new List<float>(sections.Count);
            var cappedRight = new List<float>(sections.Count);

            for (int i = 0; i < sections.Count; i++)
            {
                TrafficRoadCrossSection s = sections[i];
                if (!s.HasSurfaceHit)
                {
                    continue;
                }

                allLeft.Add(s.LeftEdgeDistance);
                allRight.Add(s.RightEdgeDistance);

                if (s.TotalWidth <= maxTotalWidth)
                {
                    cappedLeft.Add(s.LeftEdgeDistance);
                    cappedRight.Add(s.RightEdgeDistance);
                }
            }

            bool useCapped = cappedLeft.Count > 0 && cappedLeft.Count * 4 >= allLeft.Count;
            medianLeft = ComputeMedian(useCapped ? cappedLeft : allLeft);
            medianRight = ComputeMedian(useCapped ? cappedRight : allRight);
        }

        private static float ComputeMedian(List<float> values)
        {
            if (values == null || values.Count == 0)
            {
                return 0f;
            }

            values.Sort();
            int mid = values.Count / 2;
            if ((values.Count & 1) == 1)
            {
                return values[mid];
            }

            return (values[mid - 1] + values[mid]) * 0.5f;
        }

        private static bool[] ClassifyEdgeStability(
            IReadOnlyList<TrafficRoadCrossSection> sections,
            bool isLeft,
            float median,
            float maxTotalWidth,
            float sustainedWideningMeters)
        {
            int count = sections.Count;
            bool[] stable = new bool[count];
            int lastStable = -1;

            for (int i = 0; i < count; i++)
            {
                TrafficRoadCrossSection curr = sections[i];
                float currEdge = isLeft ? curr.LeftEdgeDistance : curr.RightEdgeDistance;

                if (IsSampleEdgeInvalid(curr, currEdge, median, maxTotalWidth))
                {
                    stable[i] = false;
                    continue;
                }

                float refEdge = lastStable >= 0
                    ? (isLeft ? sections[lastStable].LeftEdgeDistance : sections[lastStable].RightEdgeDistance)
                    : median;

                if (Math.Abs(currEdge - refEdge) <= JumpThresholdMeters)
                {
                    stable[i] = true;
                    lastStable = i;
                    continue;
                }

                bool isWidening = currEdge > refEdge;
                int runEnd = i;
                for (int k = i + 1; k < count; k++)
                {
                    TrafficRoadCrossSection next = sections[k];
                    float nextEdge = isLeft ? next.LeftEdgeDistance : next.RightEdgeDistance;
                    if (IsSampleEdgeInvalid(next, nextEdge, median, maxTotalWidth))
                    {
                        break;
                    }

                    bool sameSide = isWidening
                        ? nextEdge > refEdge + JumpThresholdMeters
                        : nextEdge < refEdge - JumpThresholdMeters;

                    if (!sameSide)
                    {
                        break;
                    }

                    runEnd = k;
                }

                float runLength = MeasurePolylineLength(sections, i, runEnd);
                float minRequiredLength = isWidening ? sustainedWideningMeters : MinSustainedNarrowingMeters;

                if (runLength >= minRequiredLength)
                {
                    stable[i] = true;
                    lastStable = i;
                }
                else
                {
                    for (int k = i; k <= runEnd; k++)
                    {
                        stable[k] = false;
                    }
                    i = runEnd;
                }
            }

            return stable;
        }

        private static bool IsSampleEdgeInvalid(
            TrafficRoadCrossSection section,
            float edgeValue,
            float medianEdge,
            float maxTotalWidth)
        {
            if (!section.HasSurfaceHit)
            {
                return true;
            }

            if (section.TotalWidth > maxTotalWidth)
            {
                return edgeValue > medianEdge || edgeValue > maxTotalWidth * 0.5f;
            }

            return false;
        }

        private static bool[] ClassifySurfaceYStability(IReadOnlyList<TrafficRoadCrossSection> sections)
        {
            int count = sections.Count;
            bool[] stable = new bool[count];
            int lastStable = -1;

            for (int i = 0; i < count; i++)
            {
                TrafficRoadCrossSection curr = sections[i];
                if (!curr.HasSurfaceHit)
                {
                    stable[i] = false;
                    continue;
                }

                if (lastStable < 0)
                {
                    stable[i] = true;
                    lastStable = i;
                    continue;
                }

                if (Math.Abs(sections[lastStable].SurfaceY - curr.SurfaceY) <= JumpThresholdMeters)
                {
                    stable[i] = true;
                    lastStable = i;
                    continue;
                }

                bool sustainedNewLevel = false;
                if (i + 1 < count && sections[i + 1].HasSurfaceHit)
                {
                    TrafficRoadCrossSection next = sections[i + 1];
                    if (Math.Abs(curr.SurfaceY - next.SurfaceY) <= JumpThresholdMeters &&
                        Math.Abs(sections[lastStable].SurfaceY - next.SurfaceY) > JumpThresholdMeters)
                    {
                        sustainedNewLevel = true;
                    }
                }

                stable[i] = sustainedNewLevel;
                if (sustainedNewLevel)
                {
                    lastStable = i;
                }
            }

            return stable;
        }

        private static float[] InterpolateScalarChannel(
            IReadOnlyList<TrafficRoadCrossSection> source,
            bool[] isStable,
            Func<TrafficRoadCrossSection, float> selector,
            float fallbackValue)
        {
            int count = source.Count;
            var values = new float[count];

            int firstStable = -1;
            for (int i = 0; i < count; i++)
            {
                if (isStable[i])
                {
                    firstStable = i;
                }
                values[i] = selector(source[i]);
            }

            if (firstStable < 0)
            {
                for (int i = 0; i < count; i++)
                {
                    values[i] = fallbackValue;
                }
                return values;
            }

            int idx = 0;
            while (idx < count)
            {
                if (isStable[idx])
                {
                    idx++;
                    continue;
                }

                int rangeStart = idx;
                while (idx < count && !isStable[idx])
                {
                    idx++;
                }
                int rangeEnd = idx - 1;

                int prevStable = rangeStart - 1;
                int nextStable = idx < count ? idx : -1;

                if (prevStable >= 0 && nextStable >= 0)
                {
                    float aVal = selector(source[prevStable]);
                    float bVal = selector(source[nextStable]);
                    float totalSpan = TrafficPoint3.DistanceXZ(source[prevStable].CenterPoint, source[nextStable].CenterPoint);
                    int indexSpan = nextStable - prevStable;

                    float cumulativeDist = 0f;
                    TrafficPoint3 prevPt = source[prevStable].CenterPoint;

                    for (int i = rangeStart; i <= rangeEnd; i++)
                    {
                        cumulativeDist += TrafficPoint3.DistanceXZ(prevPt, source[i].CenterPoint);
                        prevPt = source[i].CenterPoint;

                        float t = totalSpan > 1e-4f
                            ? Math.Max(0f, Math.Min(1f, cumulativeDist / totalSpan))
                            : (i - prevStable) / (float)indexSpan;

                        values[i] = aVal + (bVal - aVal) * t;
                    }
                }
                else
                {
                    int anchorIdx = prevStable >= 0 ? prevStable : nextStable;
                    float anchorVal = selector(source[anchorIdx]);
                    for (int i = rangeStart; i <= rangeEnd; i++)
                    {
                        values[i] = anchorVal;
                    }
                }
            }

            return values;
        }

        private static void ReportLongInterpolations(
            IReadOnlyList<TrafficRoadCrossSection> rawSections,
            TrafficRoadCrossSection[] result,
            string trajectoryId,
            ICollection<TrafficValidationDiagnostic> diagnostics)
        {
            if (diagnostics == null)
            {
                return;
            }

            int count = result.Length;
            int idx = 0;
            while (idx < count)
            {
                if (!result[idx].IsInterpolated)
                {
                    idx++;
                    continue;
                }

                int rangeStart = idx;
                while (idx < count && result[idx].IsInterpolated)
                {
                    idx++;
                }
                int rangeEnd = idx - 1;

                int from = rangeStart > 0 ? rangeStart - 1 : rangeStart;
                int to = idx < count ? idx : rangeEnd;
                float zoneLength = MeasurePolylineLength(rawSections, from, to);

                if (zoneLength > MaxInterpolatedZoneMeters)
                {
                    AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_WIDTH_LONG_INTERPOLATION", trajectoryId,
                        $"Zona interpolada de {zoneLength:0.0} m supera el umbral de {MaxInterpolatedZoneMeters:0.0} m (muestras {rangeStart}..{rangeEnd}).");
                }
            }
        }

        private static float MeasurePolylineLength(
            IReadOnlyList<TrafficRoadCrossSection> sections,
            int fromIndex,
            int toIndex)
        {
            if (toIndex <= fromIndex)
            {
                return 0f;
            }

            float length = 0f;
            for (int i = fromIndex + 1; i <= toIndex; i++)
            {
                length += TrafficPoint3.DistanceXZ(sections[i - 1].CenterPoint, sections[i].CenterPoint);
            }
            return length;
        }

        private static void ValidateEffectiveWidths(
            TrafficRoadCrossSection[] sections,
            string trajectoryId,
            ICollection<TrafficValidationDiagnostic> diagnostics)
        {
            float minWidth = float.MaxValue;
            int minIndex = -1;

            for (int i = 0; i < sections.Length; i++)
            {
                float width = sections[i].TotalWidth;
                if (width < minWidth)
                {
                    minWidth = width;
                    minIndex = i;
                }
            }

            if (minIndex >= 0 && minWidth < MinEffectiveWidthMeters)
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_WIDTH_TOO_NARROW", trajectoryId,
                    $"Ancho efectivo mínimo de {minWidth:0.00} m (< {MinEffectiveWidthMeters:0.0} m) en la muestra {minIndex}.");
            }
        }

        private static void AddDiagnostic(
            ICollection<TrafficValidationDiagnostic> diagnostics,
            TrafficDiagnosticSeverity severity,
            string code,
            string trajectoryId,
            string message)
        {
            diagnostics?.Add(new TrafficValidationDiagnostic(severity, code, trajectoryId, message));
        }
    }
}
