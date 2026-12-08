using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Calcula la geometría de carriles a partir de secciones transversales filtradas y el tipo de vía
    /// (_Sep, _Comp, _Dual, _Manual), incluyendo suavizado lateral en cambios de número de carriles.
    /// </summary>
    public sealed class TrafficLaneLayoutCalculator
    {
        public const float EdgeMarginMeters = 0.35f;
        public const float ManualDefaultLaneWidthMeters = 4.0f;
        public const float DefaultTransitionSmoothingMeters = 12.5f;
        public const float OppositeCompPairingMaxDistanceMeters = 14.0f;
        public const int CenterlineSmoothingPasses = 2;
        public const float MaxCenterlineSmoothingLateralShiftMeters = 0.35f;

        public IReadOnlyList<TrafficLaneDefinition> CalculateLanes(
            TrafficRawTrajectory trajectory,
            IReadOnlyList<TrafficRoadCrossSection> crossSections,
            int? pairedOppositeCompLaneCount = null)
        {
            if (trajectory is null)
            {
                throw new ArgumentNullException(nameof(trajectory));
            }

            if (crossSections == null || crossSections.Count == 0)
            {
                return Array.Empty<TrafficLaneDefinition>();
            }

            TrafficTrajectorySpec spec = trajectory.Spec;
            TrafficRoadLayoutKind effectiveLayout = spec.LayoutKind;
            int laneCount = spec.LaneCount;

            if (effectiveLayout == TrafficRoadLayoutKind.Dual && !trajectory.HasDualTracks)
            {
                effectiveLayout = TrafficRoadLayoutKind.Sep;
                laneCount = 2;
            }

            var samplesPerLane = new TrafficLaneSample[laneCount][];
            for (int k = 0; k < laneCount; k++)
            {
                samplesPerLane[k] = new TrafficLaneSample[crossSections.Count];
            }

            float[] cumulativeDistances = new float[laneCount];

            for (int s = 0; s < crossSections.Count; s++)
            {
                TrafficRoadCrossSection cs = crossSections[s];
                TrafficPoint3 forward = cs.ForwardXZ;
                TrafficPoint3 right = forward.RightXZ();
                float y = cs.HasSurfaceHit ? cs.SurfaceY : cs.CenterPoint.Y;

                for (int k = 0; k < laneCount; k++)
                {
                    ComputeLaneOffsetAndWidth(
                        trajectory,
                        effectiveLayout,
                        laneCount,
                        k,
                        cs,
                        pairedOppositeCompLaneCount,
                        out float lateralOffset,
                        out float laneWidth);

                    var pos = new TrafficPoint3(
                        cs.CenterPoint.X + right.X * lateralOffset,
                        y,
                        cs.CenterPoint.Z + right.Z * lateralOffset);

                    if (s > 0)
                    {
                        cumulativeDistances[k] += TrafficPoint3.Distance(samplesPerLane[k][s - 1].Position, pos);
                    }

                    samplesPerLane[k][s] = new TrafficLaneSample(
                        s,
                        pos,
                        forward,
                        laneWidth,
                        spec.SpeedLimitKmh,
                        cumulativeDistances[k]);
                }
            }

            var lanes = new TrafficLaneDefinition[laneCount];
            for (int k = 0; k < laneCount; k++)
            {
                if (effectiveLayout != TrafficRoadLayoutKind.Manual && samplesPerLane[k].Length >= 5)
                {
                    SmoothLaneCenterlineXZ(samplesPerLane[k], spec.IsClosedLoop);
                }

                string laneId = $"{trajectory.TrajectoryId}_L{k}";
                lanes[k] = new TrafficLaneDefinition(
                    laneId,
                    trajectory.TrajectoryId,
                    spec,
                    k,
                    laneCount,
                    spec.IsClosedLoop,
                    samplesPerLane[k]);
            }

            return lanes;
        }

        /// <summary>
        /// Busca una trayectoria _Comp de sentido opuesto emparejada espacialmente para repartir
        /// proporcionalmente el ancho útil N / (N + M).
        /// </summary>
        public int? FindPairedOppositeCompLaneCount(
            TrafficRawTrajectory target,
            IReadOnlyList<TrafficRawTrajectory> allTrajectories)
        {
            if (target is null || allTrajectories == null || target.Spec.LayoutKind != TrafficRoadLayoutKind.Comp)
            {
                return null;
            }

            if (target.Spec.Direction == TrafficDirectionKind.Rotonda || target.Points.Count < 2)
            {
                return null;
            }

            TrafficDirectionKind expectedOpposite = target.Spec.Direction == TrafficDirectionKind.Ida
                ? TrafficDirectionKind.Vuelta
                : TrafficDirectionKind.Ida;

            TrafficPoint3 targetMid = target.Points[target.Points.Count / 2];
            TrafficPoint3 targetDir = (target.Points[target.Points.Count - 1] - target.Points[0]).NormalizedXZ();

            float bestDist = OppositeCompPairingMaxDistanceMeters;
            int? bestM = null;

            for (int i = 0; i < allTrajectories.Count; i++)
            {
                TrafficRawTrajectory candidate = allTrajectories[i];
                if (ReferenceEquals(candidate, target))
                {
                    continue;
                }

                if (candidate.Spec.LayoutKind != TrafficRoadLayoutKind.Comp ||
                    candidate.Spec.Direction != expectedOpposite ||
                    candidate.Points.Count < 2)
                {
                    continue;
                }

                TrafficPoint3 candMid = candidate.Points[candidate.Points.Count / 2];
                float dist = TrafficPoint3.DistanceXZ(targetMid, candMid);
                if (dist > bestDist)
                {
                    continue;
                }

                TrafficPoint3 candDir = (candidate.Points[candidate.Points.Count - 1] - candidate.Points[0]).NormalizedXZ();
                if (TrafficPoint3.DotXZ(targetDir, candDir) < -0.35f)
                {
                    bestDist = dist;
                    bestM = candidate.Spec.LaneCount;
                }
            }

            return bestM;
        }

        /// <summary>
        /// Suaviza lateralmente el extremo de un carril en ~10-15 m cuando enlaza con otro carril
        /// cuyo número de carriles es distinto.
        /// </summary>
        public TrafficLaneDefinition SmoothLaneEndpoint(
            TrafficLaneDefinition lane,
            TrafficPoint3 targetEndpointPosition,
            bool atStart,
            float smoothingDistanceMeters = DefaultTransitionSmoothingMeters)
        {
            if (lane is null || lane.Samples.Count < 2 || smoothingDistanceMeters <= 0.1f)
            {
                return lane;
            }

            int count = lane.Samples.Count;
            var updated = new TrafficLaneSample[count];
            for (int i = 0; i < count; i++)
            {
                updated[i] = lane.Samples[i];
            }

            TrafficPoint3 anchorPos = atStart ? lane.Samples[0].Position : lane.Samples[count - 1].Position;
            TrafficPoint3 delta = targetEndpointPosition - anchorPos;
            float totalLen = lane.TotalLengthMeters;

            for (int i = 0; i < count; i++)
            {
                TrafficLaneSample sample = lane.Samples[i];
                float distFromEdge = atStart
                    ? sample.DistanceAlongLaneMeters
                    : totalLen - sample.DistanceAlongLaneMeters;

                if (distFromEdge >= smoothingDistanceMeters)
                {
                    continue;
                }

                float u = 1f - Math.Max(0f, Math.Min(1f, distFromEdge / smoothingDistanceMeters));
                float smooth = u * u * (3f - 2f * u);

                var shiftedPos = new TrafficPoint3(
                    sample.Position.X + delta.X * smooth,
                    sample.Position.Y,
                    sample.Position.Z + delta.Z * smooth);

                updated[i] = new TrafficLaneSample(
                    sample.SampleIndex,
                    shiftedPos,
                    sample.ForwardXZ,
                    sample.LaneWidthMeters,
                    sample.SpeedLimitKmh,
                    sample.DistanceAlongLaneMeters);
            }

            return new TrafficLaneDefinition(
                lane.LaneId,
                lane.TrajectoryId,
                lane.Spec,
                lane.LaneIndex,
                lane.TotalLanesInTrajectory,
                lane.IsClosedLoop,
                updated);
        }

        private static void SmoothLaneCenterlineXZ(TrafficLaneSample[] samples, bool isClosedLoop)
        {
            int count = samples.Length;
            if (count < 5)
            {
                return;
            }

            float[] origX = new float[count];
            float[] origZ = new float[count];
            float[] currX = new float[count];
            float[] currZ = new float[count];
            float[] nextX = new float[count];
            float[] nextZ = new float[count];
            float[] maxShift = new float[count];

            for (int i = 0; i < count; i++)
            {
                TrafficPoint3 pos = samples[i].Position;
                origX[i] = pos.X;
                origZ[i] = pos.Z;
                currX[i] = pos.X;
                currZ[i] = pos.Z;
                nextX[i] = pos.X;
                nextZ[i] = pos.Z;

                float maxSafeHalfShift = Math.Max(0.05f, (samples[i].LaneWidthMeters - 2.2f) * 0.5f);
                maxShift[i] = Math.Min(MaxCenterlineSmoothingLateralShiftMeters, maxSafeHalfShift);
            }

            for (int pass = 0; pass < CenterlineSmoothingPasses; pass++)
            {
                int start = isClosedLoop ? 0 : 1;
                int end = isClosedLoop ? count - 1 : count - 2;

                if (!isClosedLoop)
                {
                    nextX[0] = currX[0];
                    nextZ[0] = currZ[0];
                    nextX[count - 1] = currX[count - 1];
                    nextZ[count - 1] = currZ[count - 1];
                }

                for (int i = start; i <= end; i++)
                {
                    int prev = isClosedLoop ? (i - 1 + count) % count : i - 1;
                    int next = isClosedLoop ? (i + 1) % count : i + 1;

                    float px = 0.25f * currX[prev] + 0.50f * currX[i] + 0.25f * currX[next];
                    float pz = 0.25f * currZ[prev] + 0.50f * currZ[i] + 0.25f * currZ[next];

                    float dx = px - origX[i];
                    float dz = pz - origZ[i];
                    float distSq = dx * dx + dz * dz;
                    float limit = maxShift[i];
                    if (distSq > limit * limit && distSq > 1e-12f)
                    {
                        float scale = limit / (float)Math.Sqrt(distSq);
                        px = origX[i] + dx * scale;
                        pz = origZ[i] + dz * scale;
                    }

                    nextX[i] = px;
                    nextZ[i] = pz;
                }

                float[] tmpX = currX;
                currX = nextX;
                nextX = tmpX;

                float[] tmpZ = currZ;
                currZ = nextZ;
                nextZ = tmpZ;
            }

            for (int i = 0; i < count; i++)
            {
                TrafficLaneSample s = samples[i];
                var smoothedPos = new TrafficPoint3(currX[i], s.Position.Y, currZ[i]);
                samples[i] = new TrafficLaneSample(
                    s.SampleIndex,
                    smoothedPos,
                    s.ForwardXZ,
                    s.LaneWidthMeters,
                    s.SpeedLimitKmh,
                    s.DistanceAlongLaneMeters);
            }

            float cumulativeDist = 0f;
            for (int i = 0; i < count; i++)
            {
                TrafficLaneSample s = samples[i];
                if (i > 0)
                {
                    cumulativeDist += TrafficPoint3.Distance(samples[i - 1].Position, s.Position);
                }

                TrafficPoint3 chord;
                if (isClosedLoop)
                {
                    int prev = (i - 1 + count) % count;
                    int next = (i + 1) % count;
                    chord = (samples[next].Position - samples[prev].Position).NormalizedXZ();
                }
                else if (i == 0)
                {
                    chord = (samples[1].Position - samples[0].Position).NormalizedXZ();
                }
                else if (i == count - 1)
                {
                    chord = (samples[count - 1].Position - samples[count - 2].Position).NormalizedXZ();
                }
                else
                {
                    chord = (samples[i + 1].Position - samples[i - 1].Position).NormalizedXZ();
                }

                TrafficPoint3 forward = s.ForwardXZ;
                if (chord.LengthXZ > 1e-6f &&
                    (forward.LengthXZ <= 1e-6f || TrafficPoint3.DotXZ(chord, forward) > 0f))
                {
                    forward = chord;
                }

                samples[i] = new TrafficLaneSample(
                    s.SampleIndex,
                    s.Position,
                    forward,
                    s.LaneWidthMeters,
                    s.SpeedLimitKmh,
                    cumulativeDist);
            }
        }

        private static void ComputeLaneOffsetAndWidth(
            TrafficRawTrajectory trajectory,
            TrafficRoadLayoutKind effectiveLayout,
            int laneCount,
            int laneIndex,
            TrafficRoadCrossSection cs,
            int? pairedOppositeCompLaneCount,
            out float lateralOffset,
            out float laneWidth)
        {
            float usableWidth = Math.Max(0f, cs.TotalWidth - 2f * EdgeMarginMeters);
            float leftUsableEdge = -cs.LeftEdgeDistance + EdgeMarginMeters;
            float rightUsableEdge = cs.RightEdgeDistance - EdgeMarginMeters;

            switch (effectiveLayout)
            {
                case TrafficRoadLayoutKind.Sep:
                {
                    if (usableWidth > 0f)
                    {
                        float t = (laneIndex + 0.5f) / laneCount;
                        lateralOffset = leftUsableEdge + t * usableWidth;
                        laneWidth = usableWidth / laneCount;
                    }
                    else
                    {
                        lateralOffset = 0f;
                        laneWidth = ManualDefaultLaneWidthMeters;
                    }
                    break;
                }

                case TrafficRoadLayoutKind.Comp:
                {
                    float share = pairedOppositeCompLaneCount.HasValue && pairedOppositeCompLaneCount.Value > 0
                        ? laneCount / (float)(laneCount + pairedOppositeCompLaneCount.Value)
                        : 0.5f;

                    float myWidth = usableWidth * share;
                    float myLeftEdge = rightUsableEdge - myWidth;

                    if (myWidth > 0f)
                    {
                        float t = (laneIndex + 0.5f) / laneCount;
                        lateralOffset = myLeftEdge + t * myWidth;
                        laneWidth = myWidth / laneCount;
                    }
                    else
                    {
                        lateralOffset = 0f;
                        laneWidth = ManualDefaultLaneWidthMeters;
                    }
                    break;
                }

                case TrafficRoadLayoutKind.Dual:
                {
                    if (laneCount == 1)
                    {
                        lateralOffset = trajectory.RightTrackCenterOffset;
                        laneWidth = trajectory.RightTrackWidth;
                    }
                    else if (laneCount == 2)
                    {
                        if (laneIndex == 0)
                        {
                            lateralOffset = trajectory.LeftTrackCenterOffset;
                            laneWidth = trajectory.LeftTrackWidth;
                        }
                        else
                        {
                            lateralOffset = trajectory.RightTrackCenterOffset;
                            laneWidth = trajectory.RightTrackWidth;
                        }
                    }
                    else
                    {
                        float t = laneIndex / (float)(laneCount - 1);
                        lateralOffset = trajectory.LeftTrackCenterOffset +
                                        (trajectory.RightTrackCenterOffset - trajectory.LeftTrackCenterOffset) * t;
                        laneWidth = (trajectory.LeftTrackWidth + trajectory.RightTrackWidth) * 0.5f;
                    }
                    break;
                }

                case TrafficRoadLayoutKind.Manual:
                default:
                {
                    lateralOffset = 0f;
                    laneWidth = ManualDefaultLaneWidthMeters;
                    break;
                }
            }
        }
    }
}
