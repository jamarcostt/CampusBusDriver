using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Construye curvas de transición cúbicas de Bézier en XZ mediante intersección de tangentes
    /// o tiradores simétricos positivos, remuestreadas por longitud de arco uniforme.
    /// </summary>
    public static class TrafficTransitionCurveBuilder
    {
        public const float DefaultStepMeters = 1.75f;
        public const float MinTransitionLaneWidthMeters = 2.4f;
        public const float MaxTransitionWidthRatio = 1.25f;

        private const float ShortDistanceThresholdMeters = 0.35f;
        private const int ArcLengthTableSamples = 64;
        private const float ParallelTangentCrossThreshold = 0.15f;
        private const float CornerHandleRatio = 0.62f;
        private const float MaxConnectorCurvaturePeak = 1f / 6.0f;
        private const float MaxSegmentAngleChangeCos = 0.92718385f; // cos(22 deg)
        private const int PositionSmoothingPasses = 3;
        private const float MinCornerParameterMeters = 0.25f;
        private const float MaxCornerChordMultiplier = 2.2f;

        public static IReadOnlyList<TrafficLaneSample> Build(
            TrafficLaneSample fromSample,
            TrafficLaneSample toSample,
            TrafficTransitionKind kind,
            out float curveLengthMeters,
            float stepMeters = DefaultStepMeters)
        {
            if (stepMeters <= 0.1f)
            {
                stepMeters = DefaultStepMeters;
            }

            ResolveSanitizedEndpointWidths(
                fromSample.LaneWidthMeters,
                toSample.LaneWidthMeters,
                kind,
                out float fromWidth,
                out float toWidth);

            TrafficPoint3 p0 = fromSample.Position;
            TrafficPoint3 p1 = toSample.Position;
            float chordXZ = TrafficPoint3.DistanceXZ(p0, p1);

            if (chordXZ < ShortDistanceThresholdMeters)
            {
                curveLengthMeters = TrafficPoint3.Distance(p0, p1);
                return new[]
                {
                    new TrafficLaneSample(
                        0,
                        fromSample.Position,
                        fromSample.ForwardXZ,
                        fromWidth,
                        fromSample.SpeedLimitKmh,
                        0f),
                    new TrafficLaneSample(
                        1,
                        toSample.Position,
                        toSample.ForwardXZ,
                        toWidth,
                        toSample.SpeedLimitKmh,
                        curveLengthMeters)
                };
            }

            TrafficPoint3 chordDir = (p1 - p0).NormalizedXZ();
            TrafficPoint3 t0 = fromSample.ForwardXZ.LengthXZ > 1e-6f ? fromSample.ForwardXZ.NormalizedXZ() : chordDir;
            TrafficPoint3 t1 = toSample.ForwardXZ.LengthXZ > 1e-6f ? toSample.ForwardXZ.NormalizedXZ() : chordDir;

            ComputeBezierControlPointsXZ(p0, p1, t0, t1, chordXZ, out TrafficPoint3 c1, out TrafficPoint3 c2);

            var uTable = new float[ArcLengthTableSamples + 1];
            var arcTable = new float[ArcLengthTableSamples + 1];
            TrafficPoint3 prevPt = EvaluateBezierXZ(p0, c1, c2, p1, 0f);
            arcTable[0] = 0f;
            uTable[0] = 0f;

            for (int i = 1; i <= ArcLengthTableSamples; i++)
            {
                float u = (float)i / ArcLengthTableSamples;
                uTable[i] = u;
                TrafficPoint3 pt = EvaluateBezierXZ(p0, c1, c2, p1, u);
                arcTable[i] = arcTable[i - 1] + TrafficPoint3.DistanceXZ(prevPt, pt);
                prevPt = pt;
            }

            float totalArcXZ = arcTable[ArcLengthTableSamples];
            if (totalArcXZ <= 1e-5f)
            {
                curveLengthMeters = TrafficPoint3.Distance(p0, p1);
                return new[]
                {
                    new TrafficLaneSample(0, p0, t0, fromWidth, fromSample.SpeedLimitKmh, 0f),
                    new TrafficLaneSample(1, p1, t1, toWidth, toSample.SpeedLimitKmh, curveLengthMeters)
                };
            }

            int intervals = Math.Max(1, (int)Math.Ceiling(totalArcXZ / stepMeters));
            int sampleCount = intervals + 1;

            float alignmentDot = Clamp(TrafficPoint3.DotXZ(t0, t1), -1f, 1f);
            float lateralOffset = Math.Abs(TrafficPoint3.CrossXZ(p1 - p0, t0));
            bool isCurvedJoint = kind != TrafficTransitionKind.Continuation || alignmentDot < 0.998f || lateralOffset > 0.15f;
            if (isCurvedJoint && sampleCount < 4)
            {
                sampleCount = 4;
            }

            float speedLimitKmh = Math.Min(fromSample.SpeedLimitKmh, toSample.SpeedLimitKmh);
            var samples = new TrafficLaneSample[sampleCount];
            float accumulatedDist = 0f;
            TrafficPoint3 previousPosition = p0;

            for (int i = 0; i < sampleCount; i++)
            {
                float sNorm = (float)i / (sampleCount - 1);
                float targetArc = sNorm * totalArcXZ;
                float u = InterpolateUForArcLength(uTable, arcTable, targetArc);

                TrafficPoint3 posXZ = i == 0
                    ? p0
                    : (i == sampleCount - 1 ? p1 : EvaluateBezierXZ(p0, c1, c2, p1, u));

                float smoothT = sNorm * sNorm * (3f - 2f * sNorm);
                float y = p0.Y + (p1.Y - p0.Y) * smoothT;
                var position = new TrafficPoint3(posXZ.X, y, posXZ.Z);

                TrafficPoint3 forwardXZ;
                if (i == 0)
                {
                    forwardXZ = t0;
                }
                else if (i == sampleCount - 1)
                {
                    forwardXZ = t1;
                }
                else
                {
                    TrafficPoint3 derivative = EvaluateBezierDerivativeXZ(p0, c1, c2, p1, u);
                    forwardXZ = derivative.LengthXZ > 1e-5f
                        ? derivative.NormalizedXZ()
                        : TrafficPoint3.Lerp(t0, t1, sNorm).NormalizedXZ();
                }

                float width = Math.Max(
                    MinTransitionLaneWidthMeters,
                    fromWidth + (toWidth - fromWidth) * smoothT);

                if (i > 0)
                {
                    accumulatedDist += TrafficPoint3.Distance(previousPosition, position);
                }

                samples[i] = new TrafficLaneSample(
                    i,
                    position,
                    forwardXZ,
                    width,
                    speedLimitKmh,
                    accumulatedDist);

                previousPosition = position;
            }

            SmoothHighCurvatureTangentsIfNeeded(samples);

            curveLengthMeters = samples.Length > 0 ? samples[samples.Length - 1].DistanceAlongLaneMeters : accumulatedDist;
            return samples;
        }

        public static IReadOnlyList<IReadOnlyList<TrafficLaneSample>> BuildParallelCarriagewayCurves(
            IReadOnlyList<TrafficLaneSample> roadLaneEndpoints,
            TrafficLaneSample roundaboutSample,
            bool isEntryToRoundabout,
            out float[] curveLengthsMeters,
            float stepMeters = DefaultStepMeters)
        {
            if (roadLaneEndpoints == null || roadLaneEndpoints.Count == 0)
            {
                curveLengthsMeters = Array.Empty<float>();
                return Array.Empty<IReadOnlyList<TrafficLaneSample>>();
            }

            if (stepMeters <= 0.1f)
            {
                stepMeters = DefaultStepMeters;
            }

            int laneCount = roadLaneEndpoints.Count;
            TrafficTransitionKind kind = isEntryToRoundabout
                ? TrafficTransitionKind.RoundaboutEntry
                : TrafficTransitionKind.RoundaboutExit;

            if (laneCount == 1)
            {
                TrafficLaneSample singleFrom = isEntryToRoundabout ? roadLaneEndpoints[0] : roundaboutSample;
                TrafficLaneSample singleTo = isEntryToRoundabout ? roundaboutSample : roadLaneEndpoints[0];
                IReadOnlyList<TrafficLaneSample> singleCurve = Build(singleFrom, singleTo, kind, out float singleLen, stepMeters);
                curveLengthsMeters = new[] { singleLen };
                return new[] { singleCurve };
            }

            TrafficPoint3 sumPos = TrafficPoint3.Zero;
            TrafficPoint3 sumFwd = TrafficPoint3.Zero;
            float sumSpeed = 0f;

            for (int k = 0; k < laneCount; k++)
            {
                TrafficLaneSample ep = roadLaneEndpoints[k];
                sumPos += ep.Position;
                if (ep.ForwardXZ.LengthXZ > 1e-6f)
                {
                    sumFwd += ep.ForwardXZ.NormalizedXZ();
                }
                sumSpeed += ep.SpeedLimitKmh;
            }

            TrafficPoint3 roadCenterPos = sumPos / laneCount;
            TrafficPoint3 roadAvgForward = sumFwd.LengthXZ > 1e-6f
                ? sumFwd.NormalizedXZ()
                : roadLaneEndpoints[0].ForwardXZ.NormalizedXZ();
            TrafficPoint3 roadRight = roadAvgForward.RightXZ();

            var centerRoadSample = new TrafficLaneSample(
                0,
                roadCenterPos,
                roadAvgForward,
                MinTransitionLaneWidthMeters,
                sumSpeed / laneCount,
                0f);

            TrafficLaneSample fromCenter = isEntryToRoundabout ? centerRoadSample : roundaboutSample;
            TrafficLaneSample toCenter = isEntryToRoundabout ? roundaboutSample : centerRoadSample;
            IReadOnlyList<TrafficLaneSample> centerCurve = Build(fromCenter, toCenter, kind, out _, stepMeters);

            var curves = new IReadOnlyList<TrafficLaneSample>[laneCount];
            curveLengthsMeters = new float[laneCount];

            for (int k = 0; k < laneCount; k++)
            {
                TrafficLaneSample roadEp = roadLaneEndpoints[k];
                float lateralOffset = TrafficPoint3.DotXZ(roadEp.Position - roadCenterPos, roadRight);
                float laneWidth = Math.Max(MinTransitionLaneWidthMeters, roadEp.LaneWidthMeters);
                float speedLimitKmh = Math.Min(roadEp.SpeedLimitKmh, roundaboutSample.SpeedLimitKmh);

                curves[k] = BuildOffsetLaneCurve(
                    centerCurve,
                    roadEp,
                    roundaboutSample,
                    isEntryToRoundabout,
                    kind,
                    lateralOffset,
                    laneWidth,
                    speedLimitKmh,
                    stepMeters,
                    out curveLengthsMeters[k]);
            }

            return curves;
        }

        private static IReadOnlyList<TrafficLaneSample> BuildOffsetLaneCurve(
            IReadOnlyList<TrafficLaneSample> centerCurve,
            TrafficLaneSample roadEp,
            TrafficLaneSample roundaboutSample,
            bool isEntryToRoundabout,
            TrafficTransitionKind kind,
            float lateralOffset,
            float laneWidth,
            float speedLimitKmh,
            float stepMeters,
            out float curveLengthMeters)
        {
            int count = centerCurve.Count;
            var positions = new TrafficPoint3[count];
            float startY = isEntryToRoundabout ? roadEp.Position.Y : roundaboutSample.Position.Y;
            float endY = isEntryToRoundabout ? roundaboutSample.Position.Y : roadEp.Position.Y;

            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? (float)i / (count - 1) : (isEntryToRoundabout ? 0f : 1f);
                float smoothT = t * t * (3f - 2f * t);
                float y = startY + (endY - startY) * smoothT;

                float offsetWeight = isEntryToRoundabout
                    ? (1f - 0.65f * smoothT)
                    : smoothT;
                float modulatedOffset = lateralOffset * offsetWeight;

                TrafficLaneSample c = centerCurve[i];
                TrafficPoint3 cFwd = c.ForwardXZ.LengthXZ > 1e-6f ? c.ForwardXZ.NormalizedXZ() : new TrafficPoint3(0f, 0f, 1f);
                TrafficPoint3 cRight = cFwd.RightXZ();
                positions[i] = new TrafficPoint3(
                    c.Position.X + cRight.X * modulatedOffset,
                    y,
                    c.Position.Z + cRight.Z * modulatedOffset);
            }

            TrafficPoint3 roadFwd = roadEp.ForwardXZ.LengthXZ > 1e-6f
                ? roadEp.ForwardXZ.NormalizedXZ()
                : centerCurve[isEntryToRoundabout ? 0 : count - 1].ForwardXZ.NormalizedXZ();
            TrafficPoint3 rbStartEndFwd = centerCurve[isEntryToRoundabout ? count - 1 : 0].ForwardXZ.LengthXZ > 1e-6f
                ? centerCurve[isEntryToRoundabout ? count - 1 : 0].ForwardXZ.NormalizedXZ()
                : new TrafficPoint3(0f, 0f, 1f);
            TrafficPoint3 startFwd = isEntryToRoundabout ? roadFwd : rbStartEndFwd;
            TrafficPoint3 endFwd = isEntryToRoundabout ? rbStartEndFwd : roadFwd;

            TrafficLaneSample[] laneSamples = BuildSamplesFromPositions(
                positions,
                startFwd,
                endFwd,
                laneWidth,
                speedLimitKmh,
                out curveLengthMeters);

            if (!HasTangentInversion(laneSamples))
            {
                return laneSamples;
            }

            // Si la curva interior se invierte por radio menor que el desplazamiento lateral,
            // regeneramos la curva Bezier directa hacia el anclaje desplazado en la rotonda.
            TrafficPoint3 rbFwd = roundaboutSample.ForwardXZ.LengthXZ > 1e-6f
                ? roundaboutSample.ForwardXZ.NormalizedXZ()
                : endFwd;
            TrafficPoint3 rbRight = rbFwd.RightXZ();
            float rbOffsetWeight = isEntryToRoundabout ? 0.35f : 0f;
            var offsetRbPos = new TrafficPoint3(
                roundaboutSample.Position.X + rbRight.X * (lateralOffset * rbOffsetWeight),
                roundaboutSample.Position.Y,
                roundaboutSample.Position.Z + rbRight.Z * (lateralOffset * rbOffsetWeight));

            var offsetRbSample = new TrafficLaneSample(
                roundaboutSample.SampleIndex,
                offsetRbPos,
                rbFwd,
                laneWidth,
                roundaboutSample.SpeedLimitKmh,
                roundaboutSample.DistanceAlongLaneMeters);

            var exactWidthRoadSample = new TrafficLaneSample(
                roadEp.SampleIndex,
                roadEp.Position,
                roadEp.ForwardXZ.LengthXZ > 1e-6f ? roadEp.ForwardXZ.NormalizedXZ() : startFwd,
                laneWidth,
                roadEp.SpeedLimitKmh,
                roadEp.DistanceAlongLaneMeters);

            TrafficLaneSample directFrom = isEntryToRoundabout ? exactWidthRoadSample : offsetRbSample;
            TrafficLaneSample directTo = isEntryToRoundabout ? offsetRbSample : exactWidthRoadSample;
            IReadOnlyList<TrafficLaneSample> directCurve = Build(directFrom, directTo, kind, out curveLengthMeters, stepMeters);

            var directPositions = new TrafficPoint3[directCurve.Count];
            for (int i = 0; i < directCurve.Count; i++)
            {
                directPositions[i] = directCurve[i].Position;
            }

            if (HasTangentInversion(directCurve) && directPositions.Length > 2)
            {
                for (int pass = 0; pass < 4; pass++)
                {
                    for (int i = 1; i < directPositions.Length - 1; i++)
                    {
                        directPositions[i] = new TrafficPoint3(
                            (directPositions[i - 1].X + 2f * directPositions[i].X + directPositions[i + 1].X) * 0.25f,
                            directPositions[i].Y,
                            (directPositions[i - 1].Z + 2f * directPositions[i].Z + directPositions[i + 1].Z) * 0.25f);
                    }
                }
            }

            return BuildSamplesFromPositions(
                directPositions,
                directFrom.ForwardXZ.LengthXZ > 1e-6f ? directFrom.ForwardXZ.NormalizedXZ() : startFwd,
                directTo.ForwardXZ.LengthXZ > 1e-6f ? directTo.ForwardXZ.NormalizedXZ() : endFwd,
                laneWidth,
                speedLimitKmh,
                out curveLengthMeters);
        }

        private static TrafficLaneSample[] BuildSamplesFromPositions(
            TrafficPoint3[] positions,
            TrafficPoint3 startFwd,
            TrafficPoint3 endFwd,
            float laneWidth,
            float speedLimitKmh,
            out float totalLength)
        {
            int count = positions.Length;
            var samples = new TrafficLaneSample[count];
            float accumulated = 0f;

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    accumulated += TrafficPoint3.Distance(positions[i - 1], positions[i]);
                }

                TrafficPoint3 fwd;
                if (i == 0)
                {
                    fwd = startFwd;
                }
                else if (i == count - 1)
                {
                    fwd = endFwd;
                }
                else
                {
                    TrafficPoint3 tangent = positions[i + 1] - positions[i - 1];
                    if (tangent.LengthXZ <= 1e-5f)
                    {
                        tangent = positions[i + 1] - positions[i];
                    }

                    fwd = tangent.LengthXZ > 1e-5f
                        ? tangent.NormalizedXZ()
                        : TrafficPoint3.Lerp(startFwd, endFwd, (float)i / (count - 1)).NormalizedXZ();
                }

                samples[i] = new TrafficLaneSample(
                    i,
                    positions[i],
                    fwd,
                    laneWidth,
                    speedLimitKmh,
                    accumulated);
            }

            totalLength = accumulated;
            SmoothHighCurvatureTangentsIfNeeded(samples);
            if (samples.Length > 0)
            {
                totalLength = samples[samples.Length - 1].DistanceAlongLaneMeters;
            }
            return samples;
        }

        private static void SmoothHighCurvatureTangentsIfNeeded(TrafficLaneSample[] samples)
        {
            if (samples == null || samples.Length < 3)
            {
                return;
            }

            bool exceedsAngleThreshold = false;
            bool hasCurvaturePeak = false;
            for (int i = 0; i < samples.Length - 1; i++)
            {
                float dot = Clamp(TrafficPoint3.DotXZ(samples[i].ForwardXZ, samples[i + 1].ForwardXZ), -1f, 1f);
                if (dot < MaxSegmentAngleChangeCos)
                {
                    exceedsAngleThreshold = true;
                    break;
                }

                if (i > 0)
                {
                    TrafficPoint3 prevSeg = samples[i].Position - samples[i - 1].Position;
                    TrafficPoint3 nextSeg = samples[i + 1].Position - samples[i].Position;
                    if (prevSeg.LengthXZ > 1e-4f && nextSeg.LengthXZ > 1e-4f)
                    {
                        float segDot = Clamp(TrafficPoint3.DotXZ(prevSeg.NormalizedXZ(), nextSeg.NormalizedXZ()), -1f, 1f);
                        if (segDot < MaxSegmentAngleChangeCos)
                        {
                            exceedsAngleThreshold = true;
                            break;
                        }
                    }
                }

                float ds = TrafficPoint3.DistanceXZ(samples[i].Position, samples[i + 1].Position);
                if (ds > 1e-4f)
                {
                    float dAngle = (float)Math.Acos(dot);
                    if (dAngle / ds > MaxConnectorCurvaturePeak)
                    {
                        hasCurvaturePeak = true;
                    }
                }
            }

            if (!exceedsAngleThreshold && !hasCurvaturePeak)
            {
                return;
            }

            if (exceedsAngleThreshold)
            {
                var pos = new TrafficPoint3[samples.Length];
                var nextPos = new TrafficPoint3[samples.Length];
                for (int i = 0; i < samples.Length; i++)
                {
                    pos[i] = samples[i].Position;
                }

                for (int pass = 0; pass < PositionSmoothingPasses; pass++)
                {
                    nextPos[0] = pos[0];
                    nextPos[samples.Length - 1] = pos[samples.Length - 1];
                    for (int i = 1; i < samples.Length - 1; i++)
                    {
                        nextPos[i] = new TrafficPoint3(
                            0.25f * pos[i - 1].X + 0.50f * pos[i].X + 0.25f * pos[i + 1].X,
                            0.25f * pos[i - 1].Y + 0.50f * pos[i].Y + 0.25f * pos[i + 1].Y,
                            0.25f * pos[i - 1].Z + 0.50f * pos[i].Z + 0.25f * pos[i + 1].Z);
                    }

                    TrafficPoint3[] tmp = pos;
                    pos = nextPos;
                    nextPos = tmp;
                }

                float accumulated = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    if (i > 0)
                    {
                        accumulated += TrafficPoint3.Distance(pos[i - 1], pos[i]);
                    }

                    TrafficPoint3 fwd;
                    if (i == 0 || i == samples.Length - 1)
                    {
                        fwd = samples[i].ForwardXZ;
                    }
                    else
                    {
                        TrafficPoint3 tangent = pos[i + 1] - pos[i - 1];
                        if (tangent.LengthXZ <= 1e-5f)
                        {
                            tangent = pos[i + 1] - pos[i];
                        }

                        fwd = tangent.LengthXZ > 1e-5f ? tangent.NormalizedXZ() : samples[i].ForwardXZ;
                    }

                    TrafficLaneSample s = samples[i];
                    samples[i] = new TrafficLaneSample(
                        s.SampleIndex,
                        pos[i],
                        fwd,
                        s.LaneWidthMeters,
                        s.SpeedLimitKmh,
                        accumulated);
                }
            }

            var originalForwards = new TrafficPoint3[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                originalForwards[i] = samples[i].ForwardXZ;
            }

            for (int i = 1; i < samples.Length - 1; i++)
            {
                TrafficPoint3 blended = originalForwards[i - 1] + originalForwards[i] * 2f + originalForwards[i + 1];
                TrafficPoint3 smoothedFwd = blended.LengthXZ > 1e-5f
                    ? blended.NormalizedXZ()
                    : originalForwards[i];

                TrafficLaneSample s = samples[i];
                samples[i] = new TrafficLaneSample(
                    s.SampleIndex,
                    s.Position,
                    smoothedFwd,
                    s.LaneWidthMeters,
                    s.SpeedLimitKmh,
                    s.DistanceAlongLaneMeters);
            }
        }

        private static bool HasTangentInversion(IReadOnlyList<TrafficLaneSample> samples)
        {
            for (int i = 0; i < samples.Count - 1; i++)
            {
                TrafficLaneSample curr = samples[i];
                TrafficLaneSample next = samples[i + 1];

                if (curr.ForwardXZ.LengthXZ <= 0.99f || next.ForwardXZ.LengthXZ <= 0.99f)
                {
                    return true;
                }

                if (TrafficPoint3.DotXZ(curr.ForwardXZ, next.ForwardXZ) < 0f)
                {
                    return true;
                }

                TrafficPoint3 seg = next.Position - curr.Position;
                if (seg.LengthXZ > 1e-4f && TrafficPoint3.DotXZ(seg.NormalizedXZ(), curr.ForwardXZ) < 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ComputeBezierControlPointsXZ(
            TrafficPoint3 p0,
            TrafficPoint3 p1,
            TrafficPoint3 t0,
            TrafficPoint3 t1,
            float chordXZ,
            out TrafficPoint3 c1,
            out TrafficPoint3 c2)
        {
            float cross = TrafficPoint3.CrossXZ(t0, t1);
            if (Math.Abs(cross) >= ParallelTangentCrossThreshold)
            {
                TrafficPoint3 d = p1 - p0;
                float s = TrafficPoint3.CrossXZ(d, t1) / cross;
                float t = TrafficPoint3.CrossXZ(t0, d) / cross;
                float maxCornerParam = chordXZ * MaxCornerChordMultiplier;

                if (s > MinCornerParameterMeters &&
                    t > MinCornerParameterMeters &&
                    s <= maxCornerParam &&
                    t <= maxCornerParam)
                {
                    float h1 = Clamp(s * CornerHandleRatio, chordXZ * 0.30f, maxCornerParam * CornerHandleRatio);
                    float h2 = Clamp(t * CornerHandleRatio, chordXZ * 0.30f, maxCornerParam * CornerHandleRatio);
                    c1 = new TrafficPoint3(p0.X + t0.X * h1, 0f, p0.Z + t0.Z * h1);
                    c2 = new TrafficPoint3(p1.X - t1.X * h2, 0f, p1.Z - t1.Z * h2);
                    return;
                }
            }

            float alignmentDot = Clamp(TrafficPoint3.DotXZ(t0, t1), -1f, 1f);
            float turnRatio = Clamp((1f - alignmentDot) * 0.5f, 0f, 1f);
            float handleLength = Clamp(chordXZ * (0.32f + 0.23f * turnRatio), chordXZ * 0.30f, chordXZ * 0.55f);

            c1 = new TrafficPoint3(p0.X + t0.X * handleLength, 0f, p0.Z + t0.Z * handleLength);
            c2 = new TrafficPoint3(p1.X - t1.X * handleLength, 0f, p1.Z - t1.Z * handleLength);
        }

        private static void ResolveSanitizedEndpointWidths(
            float rawFromWidth,
            float rawToWidth,
            TrafficTransitionKind kind,
            out float fromWidth,
            out float toWidth)
        {
            fromWidth = Math.Max(MinTransitionLaneWidthMeters, rawFromWidth);
            toWidth = Math.Max(MinTransitionLaneWidthMeters, rawToWidth);

            if (kind == TrafficTransitionKind.RoundaboutEntry)
            {
                toWidth = fromWidth;
                return;
            }

            if (kind == TrafficTransitionKind.RoundaboutExit)
            {
                fromWidth = toWidth;
                return;
            }

            if (kind == TrafficTransitionKind.BranchExit ||
                kind == TrafficTransitionKind.BranchEntry)
            {
                float maxAllowedWidth = Math.Max(
                    MinTransitionLaneWidthMeters,
                    Math.Min(fromWidth, toWidth) * MaxTransitionWidthRatio);
                fromWidth = Math.Min(fromWidth, maxAllowedWidth);
                toWidth = Math.Min(toWidth, maxAllowedWidth);
            }
        }

        private static TrafficPoint3 EvaluateBezierXZ(
            TrafficPoint3 p0,
            TrafficPoint3 c1,
            TrafficPoint3 c2,
            TrafficPoint3 p1,
            float u)
        {
            float oneMinusU = 1f - u;
            float oneMinusU2 = oneMinusU * oneMinusU;
            float u2 = u * u;

            float b0 = oneMinusU2 * oneMinusU;
            float b1 = 3f * oneMinusU2 * u;
            float b2 = 3f * oneMinusU * u2;
            float b3 = u2 * u;

            float x = b0 * p0.X + b1 * c1.X + b2 * c2.X + b3 * p1.X;
            float z = b0 * p0.Z + b1 * c1.Z + b2 * c2.Z + b3 * p1.Z;
            return new TrafficPoint3(x, 0f, z);
        }

        private static TrafficPoint3 EvaluateBezierDerivativeXZ(
            TrafficPoint3 p0,
            TrafficPoint3 c1,
            TrafficPoint3 c2,
            TrafficPoint3 p1,
            float u)
        {
            float oneMinusU = 1f - u;
            float d0 = 3f * oneMinusU * oneMinusU;
            float d1 = 6f * oneMinusU * u;
            float d2 = 3f * u * u;

            float x = d0 * (c1.X - p0.X) + d1 * (c2.X - c1.X) + d2 * (p1.X - c2.X);
            float z = d0 * (c1.Z - p0.Z) + d1 * (c2.Z - c1.Z) + d2 * (p1.Z - c2.Z);
            return new TrafficPoint3(x, 0f, z);
        }

        private static float InterpolateUForArcLength(float[] uTable, float[] arcTable, float targetArc)
        {
            int last = arcTable.Length - 1;
            if (targetArc <= 0f)
            {
                return 0f;
            }

            if (targetArc >= arcTable[last])
            {
                return 1f;
            }

            int low = 0;
            int high = last;
            while (low + 1 < high)
            {
                int mid = (low + high) >> 1;
                if (arcTable[mid] <= targetArc)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            float segLen = arcTable[high] - arcTable[low];
            if (segLen <= 1e-6f)
            {
                return uTable[low];
            }

            float t = (targetArc - arcTable[low]) / segLen;
            return uTable[low] + (uTable[high] - uTable[low]) * t;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
