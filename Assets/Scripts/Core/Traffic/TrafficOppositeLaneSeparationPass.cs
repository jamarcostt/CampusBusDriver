using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Post-proceso geométrico que separa carriles de sentidos opuestos (Ida vs Vuelta) cuando
    /// sus bordes izquierdos invaden el carril contrario, desplazando y redimensionando
    /// proporcionalmente todos los carriles de cada trayectoria hacia su borde derecho.
    /// </summary>
    public static class TrafficOppositeLaneSeparationPass
    {
        public const float DefaultMinOppositeClearanceMeters = 0.30f;
        public const float DefaultMinSeparatedLaneWidthMeters = 2.40f;
        public const float DefaultMaxVerticalSeparationMeters = 4.5f;
        private const float OppositeHeadingDotThreshold = -0.50f;
        private const float TransitionSmoothingMeters = 6.0f;

        private sealed class TrajectoryLaneGroup
        {
            public string TrajectoryId { get; }
            public TrafficDirectionKind Direction { get; }
            public List<TrafficLaneDefinition> Lanes { get; } = new List<TrafficLaneDefinition>();
            public List<int> OutputIndices { get; } = new List<int>();
            public TrafficLaneDefinition LeftmostLane { get; set; }
            public TrafficLaneDefinition RightmostLane { get; set; }

            public TrajectoryLaneGroup(string trajectoryId, TrafficDirectionKind direction)
            {
                TrajectoryId = trajectoryId;
                Direction = direction;
            }
        }

        public static List<TrafficLaneDefinition> SeparateOverlappingOppositeLanes(
            IReadOnlyList<TrafficLaneDefinition> lanes)
        {
            if (lanes == null || lanes.Count == 0)
            {
                return new List<TrafficLaneDefinition>();
            }

            var result = new List<TrafficLaneDefinition>(lanes.Count);
            var groupsByTrajectory = new Dictionary<string, TrajectoryLaneGroup>(StringComparer.Ordinal);
            var idaGroups = new List<TrajectoryLaneGroup>();
            var vueltaGroups = new List<TrajectoryLaneGroup>();

            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                result.Add(lane);

                if (lane == null || lane.Samples.Count == 0)
                {
                    continue;
                }

                TrafficDirectionKind dir = lane.Spec.Direction;
                if (dir != TrafficDirectionKind.Ida && dir != TrafficDirectionKind.Vuelta)
                {
                    continue;
                }

                if (!groupsByTrajectory.TryGetValue(lane.TrajectoryId, out TrajectoryLaneGroup group))
                {
                    group = new TrajectoryLaneGroup(lane.TrajectoryId, dir);
                    groupsByTrajectory[lane.TrajectoryId] = group;

                    if (dir == TrafficDirectionKind.Ida)
                    {
                        idaGroups.Add(group);
                    }
                    else
                    {
                        vueltaGroups.Add(group);
                    }
                }

                group.Lanes.Add(lane);
                group.OutputIndices.Add(i);
            }

            if (idaGroups.Count == 0 || vueltaGroups.Count == 0)
            {
                return result;
            }

            PrepareGroups(idaGroups);
            PrepareGroups(vueltaGroups);

            var shiftsByTrajectory = new Dictionary<string, float[]>(StringComparer.Ordinal);
            ComputeRequiredShifts(idaGroups, vueltaGroups, shiftsByTrajectory);
            ComputeRequiredShifts(vueltaGroups, idaGroups, shiftsByTrajectory);

            ApplyShifts(idaGroups, shiftsByTrajectory, result);
            ApplyShifts(vueltaGroups, shiftsByTrajectory, result);

            return result;
        }

        private static void PrepareGroups(List<TrajectoryLaneGroup> groups)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                TrajectoryLaneGroup group = groups[i];
                TrafficLaneDefinition leftmost = group.Lanes[0];
                TrafficLaneDefinition rightmost = group.Lanes[0];

                for (int k = 1; k < group.Lanes.Count; k++)
                {
                    TrafficLaneDefinition candidate = group.Lanes[k];
                    if (candidate.LaneIndex < leftmost.LaneIndex)
                    {
                        leftmost = candidate;
                    }

                    if (candidate.LaneIndex > rightmost.LaneIndex)
                    {
                        rightmost = candidate;
                    }
                }

                group.LeftmostLane = leftmost;
                group.RightmostLane = rightmost;
            }
        }

        private static void ComputeRequiredShifts(
            List<TrajectoryLaneGroup> sourceGroups,
            List<TrajectoryLaneGroup> oppositeGroups,
            Dictionary<string, float[]> shiftsByTrajectory)
        {
            for (int i = 0; i < sourceGroups.Count; i++)
            {
                TrajectoryLaneGroup srcGroup = sourceGroups[i];
                TrafficLaneDefinition srcLeft = srcGroup.LeftmostLane;
                if (srcLeft == null || srcLeft.Samples.Count == 0)
                {
                    continue;
                }

                int sampleCount = srcLeft.Samples.Count;
                float[] shifts = new float[sampleCount];
                bool hasAnyShift = false;

                for (int s = 0; s < sampleCount; s++)
                {
                    TrafficLaneSample sampleA = srcLeft.Samples[s];
                    TrafficPoint3 fwdA = sampleA.ForwardXZ;
                    if (fwdA.LengthXZ <= 1e-6f)
                    {
                        continue;
                    }

                    TrafficPoint3 rightA = fwdA.RightXZ();
                    TrafficPoint3 leftEdgeA = sampleA.Position - rightA * (sampleA.LaneWidthMeters * 0.5f);

                    for (int j = 0; j < oppositeGroups.Count; j++)
                    {
                        TrafficLaneDefinition oppLeft = oppositeGroups[j].LeftmostLane;
                        if (oppLeft == null || oppLeft.Samples.Count == 0)
                        {
                            continue;
                        }

                        if (!TryFindClosestOppositeSample(
                                sampleA.Position,
                                fwdA,
                                rightA,
                                sampleA.LaneWidthMeters,
                                oppLeft,
                                out TrafficPoint3 oppPos,
                                out TrafficPoint3 oppFwd,
                                out float oppWidth))
                        {
                            continue;
                        }

                        TrafficPoint3 rightB = oppFwd.RightXZ();
                        TrafficPoint3 leftEdgeB = oppPos - rightB * (oppWidth * 0.5f);

                        float clearance = TrafficPoint3.DotXZ(leftEdgeA - leftEdgeB, rightA);
                        if (clearance < DefaultMinOppositeClearanceMeters)
                        {
                            TrafficPoint3 dividerMid = (leftEdgeA + leftEdgeB) * 0.5f;
                            TrafficPoint3 targetLeftA = dividerMid + rightA * (DefaultMinOppositeClearanceMeters * 0.5f);
                            float neededShift = TrafficPoint3.DotXZ(targetLeftA - leftEdgeA, rightA);

                            if (neededShift > shifts[s])
                            {
                                shifts[s] = neededShift;
                                hasAnyShift = true;
                            }
                        }
                    }
                }

                if (hasAnyShift)
                {
                    SmoothShiftProfile(srcLeft.Samples, shifts);
                    shiftsByTrajectory[srcGroup.TrajectoryId] = shifts;
                }
            }
        }

        private static bool TryFindClosestOppositeSample(
            TrafficPoint3 posA,
            TrafficPoint3 fwdA,
            TrafficPoint3 rightA,
            float widthA,
            TrafficLaneDefinition oppLeft,
            out TrafficPoint3 bestPos,
            out TrafficPoint3 bestFwd,
            out float bestWidth)
        {
            bestPos = TrafficPoint3.Zero;
            bestFwd = TrafficPoint3.Zero;
            bestWidth = 0f;

            float bestDistSq = float.MaxValue;
            IReadOnlyList<TrafficLaneSample> oppSamples = oppLeft.Samples;

            for (int k = 0; k < oppSamples.Count; k++)
            {
                TrafficLaneSample sampleB = oppSamples[k];
                if (Math.Abs(posA.Y - sampleB.Position.Y) > DefaultMaxVerticalSeparationMeters)
                {
                    continue;
                }

                float dx = posA.X - sampleB.Position.X;
                float dz = posA.Z - sampleB.Position.Z;
                float distSq = dx * dx + dz * dz;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestPos = sampleB.Position;
                    bestFwd = sampleB.ForwardXZ;
                    bestWidth = sampleB.LaneWidthMeters;
                }
            }

            if (bestDistSq == float.MaxValue || bestFwd.LengthXZ <= 1e-6f)
            {
                return false;
            }

            if (TrafficPoint3.DotXZ(fwdA, bestFwd) >= OppositeHeadingDotThreshold)
            {
                return false;
            }

            float maxProximity = (widthA + bestWidth) * 0.5f + DefaultMinOppositeClearanceMeters + 4.0f;
            if (bestDistSq > maxProximity * maxProximity)
            {
                return false;
            }

            float signedCenterSeparation = TrafficPoint3.DotXZ(posA - bestPos, rightA);
            if (signedCenterSeparation < -(widthA + bestWidth) * 0.5f)
            {
                return false;
            }

            return true;
        }

        private static void SmoothShiftProfile(IReadOnlyList<TrafficLaneSample> samples, float[] shifts)
        {
            int count = shifts.Length;
            if (count < 2)
            {
                return;
            }

            var smoothed = new float[count];
            Array.Copy(shifts, smoothed, count);

            // Propagar rampa suave desde los extremos de tramos solapados para evitar saltos bruscos.
            for (int i = 0; i < count; i++)
            {
                if (shifts[i] <= 1e-4f)
                {
                    continue;
                }

                float baseDist = samples[i].DistanceAlongLaneMeters;
                float sourceShift = shifts[i];

                for (int j = i - 1; j >= 0; j--)
                {
                    float dist = baseDist - samples[j].DistanceAlongLaneMeters;
                    if (dist >= TransitionSmoothingMeters)
                    {
                        break;
                    }

                    float u = 1f - dist / TransitionSmoothingMeters;
                    float ramp = sourceShift * (u * u * (3f - 2f * u));
                    if (ramp > smoothed[j])
                    {
                        smoothed[j] = ramp;
                    }
                }

                for (int j = i + 1; j < count; j++)
                {
                    float dist = samples[j].DistanceAlongLaneMeters - baseDist;
                    if (dist >= TransitionSmoothingMeters)
                    {
                        break;
                    }

                    float u = 1f - dist / TransitionSmoothingMeters;
                    float ramp = sourceShift * (u * u * (3f - 2f * u));
                    if (ramp > smoothed[j])
                    {
                        smoothed[j] = ramp;
                    }
                }
            }

            Array.Copy(smoothed, shifts, count);
        }

        private static void ApplyShifts(
            List<TrajectoryLaneGroup> groups,
            Dictionary<string, float[]> shiftsByTrajectory,
            List<TrafficLaneDefinition> output)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                TrajectoryLaneGroup group = groups[i];
                if (!shiftsByTrajectory.TryGetValue(group.TrajectoryId, out float[] shifts))
                {
                    continue;
                }

                TrafficLaneDefinition leftmost = group.LeftmostLane;
                TrafficLaneDefinition rightmost = group.RightmostLane;
                int sampleCount = leftmost.Samples.Count;
                int laneCount = group.Lanes.Count;

                var updatedSamplesPerLane = new TrafficLaneSample[laneCount][];
                for (int k = 0; k < laneCount; k++)
                {
                    updatedSamplesPerLane[k] = new TrafficLaneSample[group.Lanes[k].Samples.Count];
                }

                float[] cumulativeDistances = new float[laneCount];

                for (int s = 0; s < sampleCount; s++)
                {
                    float shift = shifts[s];
                    TrafficLaneSample leftSample = leftmost.Samples[s];
                    TrafficLaneSample rightSample = rightmost.Samples[s];

                    TrafficPoint3 fwd = leftSample.ForwardXZ;
                    TrafficPoint3 right = fwd.RightXZ();

                    TrafficPoint3 oldLeftEdge = leftSample.Position - right * (leftSample.LaneWidthMeters * 0.5f);
                    TrafficPoint3 oldRightEdge = rightSample.Position + right * (rightSample.LaneWidthMeters * 0.5f);
                    float oldTotalWidth = TrafficPoint3.DotXZ(oldRightEdge - oldLeftEdge, right);

                    if (shift <= 1e-4f || oldTotalWidth <= 1e-4f || fwd.LengthXZ <= 1e-6f)
                    {
                        for (int k = 0; k < laneCount; k++)
                        {
                            TrafficLaneSample orig = group.Lanes[k].Samples[s];
                            if (s > 0)
                            {
                                cumulativeDistances[k] += TrafficPoint3.Distance(
                                    updatedSamplesPerLane[k][s - 1].Position,
                                    orig.Position);
                            }

                            updatedSamplesPerLane[k][s] = new TrafficLaneSample(
                                orig.SampleIndex,
                                orig.Position,
                                orig.ForwardXZ,
                                orig.LaneWidthMeters,
                                orig.SpeedLimitKmh,
                                cumulativeDistances[k]);
                        }

                        continue;
                    }

                    float minTotalWidth = laneCount * DefaultMinSeparatedLaneWidthMeters;
                    float newTotalWidth;
                    if (oldTotalWidth >= minTotalWidth)
                    {
                        newTotalWidth = Math.Max(minTotalWidth, oldTotalWidth - shift);
                    }
                    else
                    {
                        newTotalWidth = oldTotalWidth;
                    }

                    float scale = newTotalWidth / oldTotalWidth;

                    for (int k = 0; k < laneCount; k++)
                    {
                        TrafficLaneSample orig = group.Lanes[k].Samples[s];
                        float oldOffsetFromRight = TrafficPoint3.DotXZ(oldRightEdge - orig.Position, right);
                        float newOffsetFromRight = oldOffsetFromRight * scale;

                        var newPos = new TrafficPoint3(
                            oldRightEdge.X - right.X * newOffsetFromRight,
                            orig.Position.Y,
                            oldRightEdge.Z - right.Z * newOffsetFromRight);

                        float newWidth = oldTotalWidth >= minTotalWidth
                            ? Math.Max(DefaultMinSeparatedLaneWidthMeters, orig.LaneWidthMeters * scale)
                            : orig.LaneWidthMeters;

                        if (s > 0)
                        {
                            cumulativeDistances[k] += TrafficPoint3.Distance(
                                updatedSamplesPerLane[k][s - 1].Position,
                                newPos);
                        }

                        updatedSamplesPerLane[k][s] = new TrafficLaneSample(
                            orig.SampleIndex,
                            newPos,
                            orig.ForwardXZ,
                            newWidth,
                            orig.SpeedLimitKmh,
                            cumulativeDistances[k]);
                    }
                }

                for (int k = 0; k < laneCount; k++)
                {
                    TrafficLaneDefinition origLane = group.Lanes[k];
                    int outIdx = group.OutputIndices[k];
                    output[outIdx] = new TrafficLaneDefinition(
                        origLane.LaneId,
                        origLane.TrajectoryId,
                        origLane.Spec,
                        origLane.LaneIndex,
                        origLane.TotalLanesInTrajectory,
                        origLane.IsClosedLoop,
                        updatedSamplesPerLane[k]);
                }
            }
        }
    }
}
