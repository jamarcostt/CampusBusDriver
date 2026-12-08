using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Conecta carriles compilados formando el grafo vial (continuaciones, splits, merges y rotondas)
    /// y valida la conectividad y sentido de giro en España (antihorario en rotondas).
    /// </summary>
    public sealed class TrafficNetworkConnector
    {
        public const float MaxSegmentConnectionDistanceMeters = 16.0f;
        public const float MaxLaneCountChangeConnectionDistanceMeters = 18.0f;
        public const float MaxAlignedSegmentConnectionDistanceMeters = 24.0f;
        public const float MinSegmentAlignmentDotXZ = 0.0f;
        public const float MaxOverlapRecoveryDistanceXZMeters = 6.5f;
        public const float MinOverlapRecoveryDotXZ = 0.45f;
        public const float MaxRoundaboutConnectionDistanceMeters = 22.0f;
        public const float MinRoundaboutAlignmentDotXZ = -0.15f;
        public const float MaxBranchConnectionDistanceMeters = 12.0f;
        public const float MinBranchAlignmentDotXZ = -0.25f;
        public const float MaxContiguousAfluenteDistanceMeters = 4.0f;
        public const float MinContiguousAfluenteDotXZ = 0.65f;
        private const float BifurcationMouthToleranceMeters = 6.0f;
        private const float MaxRoundaboutRefineArcMeters = 12.0f;
        private const float MaxRoundaboutRefinePerimeterRatio = 0.25f;
        private const float MinSplitMergeRampLengthMeters = 8.0f;
        private const float MaxBifurcationAfluenteDistanceMeters = 35.0f;
        private const float MinBifurcationAlignmentDotXZ = 0.5f;
        private const float AfluenteArbitrationMainBonusMeters = 3.0f;
        private const float AfluenteArbitrationRoundaboutEndpointProximityMeters = 10.0f;

        public IReadOnlyList<TrafficLaneTransition> Connect(
            IReadOnlyList<TrafficLaneDefinition> lanes,
            ICollection<TrafficValidationDiagnostic> diagnostics = null)
        {
            if (lanes == null || lanes.Count == 0)
            {
                return Array.Empty<TrafficLaneTransition>();
            }

            var transitions = new List<TrafficLaneTransition>();
            var roundaboutLanes = new List<TrafficLaneDefinition>();
            var mainRoadLanes = new List<TrafficLaneDefinition>();
            var afluenteLanes = new List<TrafficLaneDefinition>();
            var checkedRoundaboutTrajectories = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (lane.Samples.Count == 0)
                {
                    continue;
                }

                if (lane.Spec.Direction == TrafficDirectionKind.Rotonda || lane.IsClosedLoop)
                {
                    roundaboutLanes.Add(lane);
                    AddRoundaboutLoopTransition(lane, transitions);

                    if (checkedRoundaboutTrajectories.Add(lane.TrajectoryId))
                    {
                        ValidateRoundaboutCounterClockwise(lane, diagnostics);
                    }
                }
                else if (lane.Spec.Direction == TrafficDirectionKind.Afluente)
                {
                    afluenteLanes.Add(lane);
                }
                else
                {
                    mainRoadLanes.Add(lane);
                }
            }

            var mainGroups = BuildTrajectoryGroups(mainRoadLanes);
            var trajectoryHasOutgoingRoundabout = new HashSet<string>(StringComparer.Ordinal);
            var trajectoryHasIncomingRoundabout = new HashSet<string>(StringComparer.Ordinal);
            var resolvedOutgoingMainTrajectories = new HashSet<string>(StringComparer.Ordinal);
            var resolvedIncomingMainTrajectories = new HashSet<string>(StringComparer.Ordinal);
            var resolvedIncomingAfluenteLaneIds = new HashSet<string>(StringComparer.Ordinal);

            // 1. Conectar trayectorias principales con rotondas primero (anti-bypass).
            ConnectMainTrajectoriesWithRoundabouts(
                mainGroups,
                roundaboutLanes,
                trajectoryHasOutgoingRoundabout,
                trajectoryHasIncomingRoundabout,
                transitions);

            // 2. Detectar bifurcaciones 2c -> (MainRoad 1c + Afluente 1c) en bocas finales.
            ConnectEndOfRoadBifurcationsWithAfluentes(
                mainGroups,
                afluenteLanes,
                roundaboutLanes,
                trajectoryHasOutgoingRoundabout,
                trajectoryHasIncomingRoundabout,
                resolvedOutgoingMainTrajectories,
                resolvedIncomingMainTrajectories,
                resolvedIncomingAfluenteLaneIds,
                transitions);

            // 3. Conectar carreteras del mismo sentido por trayectoria (prohibiendo bypass sobre rotondas).
            ConnectSameDirectionRoadTrajectories(
                mainGroups,
                roundaboutLanes,
                trajectoryHasOutgoingRoundabout,
                trajectoryHasIncomingRoundabout,
                resolvedOutgoingMainTrajectories,
                resolvedIncomingMainTrajectories,
                transitions);

            // 4. Cierre cíclico Vuelta -> Ida a nivel de trayectoria.
            ConnectCyclicReturnToStart(
                mainGroups,
                roundaboutLanes,
                transitions);

            // 5. Arbitraje de afluentes (Roundabout vs MainRoad) para extremos libres.
            ConnectAfluentesArbitrated(
                afluenteLanes,
                mainRoadLanes,
                roundaboutLanes,
                resolvedIncomingAfluenteLaneIds,
                transitions);

            // 6. Afluentes contiguos.
            ConnectContiguousAfluentes(afluenteLanes, transitions);
            ValidateConnectivityDiagnostics(mainRoadLanes, afluenteLanes, roundaboutLanes, transitions, diagnostics);

            return transitions;
        }

        private static void AddRoundaboutLoopTransition(
            TrafficLaneDefinition lane,
            ICollection<TrafficLaneTransition> transitions)
        {
            int count = lane.Samples.Count;
            if (count < 2)
            {
                return;
            }

            TrafficLaneSample last = lane.Samples[count - 1];
            TrafficLaneSample first = lane.Samples[0];
            float dist = TrafficPoint3.Distance(last.Position, first.Position);
            float dot = TrafficPoint3.DotXZ(last.ForwardXZ, first.ForwardXZ);

            transitions.Add(CreateTransition(
                lane,
                count - 1,
                lane,
                0,
                TrafficTransitionKind.RoundaboutLoop,
                dist,
                dot));
        }

        private static void ValidateRoundaboutCounterClockwise(
            TrafficLaneDefinition lane,
            ICollection<TrafficValidationDiagnostic> diagnostics)
        {
            if (lane.Samples.Count < 3)
            {
                return;
            }

            // Fórmula del área con signo en XZ de Unity (+X derecha, +Z adelante):
            // > 0 indica sentido antihorario (correcto en España); < 0 indica sentido horario.
            double signedArea2 = 0.0;
            int n = lane.Samples.Count;
            for (int i = 0; i < n; i++)
            {
                TrafficPoint3 a = lane.Samples[i].Position;
                TrafficPoint3 b = lane.Samples[(i + 1) % n].Position;
                signedArea2 += (double)a.X * b.Z - (double)a.Z * b.X;
            }

            if (signedArea2 < 0.0)
            {
                diagnostics?.Add(new TrafficValidationDiagnostic(
                    TrafficDiagnosticSeverity.Warning,
                    "TRAFFIC_ROUNDABOUT_CLOCKWISE",
                    lane.TrajectoryId,
                    "La rotonda gira en sentido horario en XZ; en España debe circular en sentido antihorario."));
            }
        }

        private sealed class TrajectoryLaneGroup
        {
            public string TrajectoryId { get; }
            public TrafficDirectionKind Direction { get; }
            public IReadOnlyList<TrafficLaneDefinition> Lanes { get; }
            public TrafficPoint3 StartCenterPos { get; }
            public TrafficPoint3 StartAvgForwardXZ { get; }
            public TrafficPoint3 EndCenterPos { get; }
            public TrafficPoint3 EndAvgForwardXZ { get; }
            public int LaneCount => Lanes.Count;

            public TrajectoryLaneGroup(
                string trajectoryId,
                TrafficDirectionKind direction,
                IReadOnlyList<TrafficLaneDefinition> lanes,
                TrafficPoint3 startCenterPos,
                TrafficPoint3 startAvgForwardXZ,
                TrafficPoint3 endCenterPos,
                TrafficPoint3 endAvgForwardXZ)
            {
                TrajectoryId = trajectoryId;
                Direction = direction;
                Lanes = lanes;
                StartCenterPos = startCenterPos;
                StartAvgForwardXZ = startAvgForwardXZ;
                EndCenterPos = endCenterPos;
                EndAvgForwardXZ = endAvgForwardXZ;
            }
        }

        private readonly struct TrajectorySuccessorCandidate
        {
            public TrajectoryLaneGroup GroupB { get; }
            public float Distance { get; }
            public float DistanceXZ { get; }
            public float Dot { get; }
            public float Score { get; }
            public bool IsSlightOverlap { get; }

            public TrajectorySuccessorCandidate(
                TrajectoryLaneGroup groupB,
                float distance,
                float distanceXZ,
                float dot,
                float score,
                bool isSlightOverlap)
            {
                GroupB = groupB;
                Distance = distance;
                DistanceXZ = distanceXZ;
                Dot = dot;
                Score = score;
                IsSlightOverlap = isSlightOverlap;
            }
        }

        private static IReadOnlyList<TrajectoryLaneGroup> BuildTrajectoryGroups(
            IReadOnlyList<TrafficLaneDefinition> lanes)
        {
            if (lanes == null || lanes.Count == 0)
            {
                return Array.Empty<TrajectoryLaneGroup>();
            }

            var grouped = new Dictionary<string, List<TrafficLaneDefinition>>(StringComparer.Ordinal);
            var orderedIds = new List<string>();

            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (lane.Samples.Count == 0)
                {
                    continue;
                }

                if (!grouped.TryGetValue(lane.TrajectoryId, out List<TrafficLaneDefinition> list))
                {
                    list = new List<TrafficLaneDefinition>();
                    grouped[lane.TrajectoryId] = list;
                    orderedIds.Add(lane.TrajectoryId);
                }

                list.Add(lane);
            }

            var result = new List<TrajectoryLaneGroup>(orderedIds.Count);
            for (int i = 0; i < orderedIds.Count; i++)
            {
                string trajectoryId = orderedIds[i];
                List<TrafficLaneDefinition> laneList = grouped[trajectoryId];
                laneList.Sort((a, b) => a.LaneIndex.CompareTo(b.LaneIndex));

                TrafficPoint3 startPosSum = TrafficPoint3.Zero;
                TrafficPoint3 startFwdSum = TrafficPoint3.Zero;
                TrafficPoint3 endPosSum = TrafficPoint3.Zero;
                TrafficPoint3 endFwdSum = TrafficPoint3.Zero;

                for (int k = 0; k < laneList.Count; k++)
                {
                    TrafficLaneDefinition lane = laneList[k];
                    TrafficLaneSample first = lane.Samples[0];
                    TrafficLaneSample last = lane.Samples[lane.Samples.Count - 1];

                    startPosSum += first.Position;
                    if (first.ForwardXZ.LengthXZ > 1e-6f)
                    {
                        startFwdSum += first.ForwardXZ.NormalizedXZ();
                    }

                    endPosSum += last.Position;
                    if (last.ForwardXZ.LengthXZ > 1e-6f)
                    {
                        endFwdSum += last.ForwardXZ.NormalizedXZ();
                    }
                }

                int count = laneList.Count;
                TrafficPoint3 startCenter = startPosSum / count;
                TrafficPoint3 startAvgFwd = startFwdSum.LengthXZ > 1e-6f
                    ? startFwdSum.NormalizedXZ()
                    : laneList[0].Samples[0].ForwardXZ.NormalizedXZ();

                TrafficPoint3 endCenter = endPosSum / count;
                TrafficPoint3 endAvgFwd = endFwdSum.LengthXZ > 1e-6f
                    ? endFwdSum.NormalizedXZ()
                    : laneList[0].Samples[laneList[0].Samples.Count - 1].ForwardXZ.NormalizedXZ();

                result.Add(new TrajectoryLaneGroup(
                    trajectoryId,
                    laneList[0].Spec.Direction,
                    laneList,
                    startCenter,
                    startAvgFwd,
                    endCenter,
                    endAvgFwd));
            }

            return result;
        }

        private static void ConnectMainTrajectoriesWithRoundabouts(
            IReadOnlyList<TrajectoryLaneGroup> mainGroups,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            HashSet<string> trajectoryHasOutgoingRoundabout,
            HashSet<string> trajectoryHasIncomingRoundabout,
            ICollection<TrafficLaneTransition> transitions)
        {
            if (roundaboutLanes.Count == 0 || mainGroups.Count == 0)
            {
                return;
            }

            for (int i = 0; i < mainGroups.Count; i++)
            {
                TrajectoryLaneGroup group = mainGroups[i];

                // Entrada a rotonda desde el extremo final de la trayectoria.
                if (TryFindBestRoundaboutSample(
                    group.EndCenterPos,
                    group.EndAvgForwardXZ,
                    isEntry: true,
                    roundaboutLanes,
                    out TrafficLaneDefinition entryRbLane,
                    out int entrySampleIdx,
                    out _,
                    out _))
                {
                    entrySampleIdx = RefineRoundaboutEntrySampleIndex(
                        entryRbLane,
                        entrySampleIdx,
                        group.EndCenterPos,
                        group.EndAvgForwardXZ);

                    TrafficLaneSample entryRbSample = entryRbLane.Samples[entrySampleIdx];
                    trajectoryHasOutgoingRoundabout.Add(group.TrajectoryId);

                    if (group.LaneCount == 1)
                    {
                        TrafficLaneDefinition road = group.Lanes[0];
                        int lastIdx = road.Samples.Count - 1;
                        TrafficLaneSample roadEnd = road.Samples[lastIdx];
                        float dist = TrafficPoint3.Distance(roadEnd.Position, entryRbSample.Position);
                        float dot = TrafficPoint3.DotXZ(roadEnd.ForwardXZ, entryRbSample.ForwardXZ);

                        transitions.Add(CreateTransition(
                            road,
                            lastIdx,
                            entryRbLane,
                            entrySampleIdx,
                            TrafficTransitionKind.RoundaboutEntry,
                            dist,
                            dot));
                    }
                    else
                    {
                        var roadEndSamples = new TrafficLaneSample[group.LaneCount];
                        for (int k = 0; k < group.LaneCount; k++)
                        {
                            TrafficLaneDefinition lane = group.Lanes[k];
                            roadEndSamples[k] = lane.Samples[lane.Samples.Count - 1];
                        }

                        IReadOnlyList<IReadOnlyList<TrafficLaneSample>> parallelCurves =
                            TrafficTransitionCurveBuilder.BuildParallelCarriagewayCurves(
                                roadEndSamples,
                                entryRbSample,
                                isEntryToRoundabout: true,
                                out float[] curveLengths);

                        for (int k = 0; k < group.LaneCount; k++)
                        {
                            TrafficLaneDefinition lane = group.Lanes[k];
                            int lastIdx = lane.Samples.Count - 1;
                            TrafficLaneSample roadEnd = lane.Samples[lastIdx];
                            float dist = TrafficPoint3.Distance(roadEnd.Position, entryRbSample.Position);
                            float dot = TrafficPoint3.DotXZ(roadEnd.ForwardXZ, entryRbSample.ForwardXZ);

                            transitions.Add(new TrafficLaneTransition(
                                lane.LaneId,
                                lastIdx,
                                entryRbLane.LaneId,
                                entrySampleIdx,
                                TrafficTransitionKind.RoundaboutEntry,
                                dist,
                                dot,
                                parallelCurves[k],
                                curveLengths[k]));
                        }
                    }
                }

                // Salida de rotonda hacia el extremo inicial de la trayectoria.
                if (TryFindBestRoundaboutSample(
                    group.StartCenterPos,
                    group.StartAvgForwardXZ,
                    isEntry: false,
                    roundaboutLanes,
                    out TrafficLaneDefinition exitRbLane,
                    out int exitSampleIdx,
                    out _,
                    out _))
                {
                    exitSampleIdx = RefineRoundaboutExitSampleIndex(
                        exitRbLane,
                        exitSampleIdx,
                        group.StartCenterPos,
                        group.StartAvgForwardXZ);

                    TrafficLaneSample exitRbSample = exitRbLane.Samples[exitSampleIdx];
                    trajectoryHasIncomingRoundabout.Add(group.TrajectoryId);

                    if (group.LaneCount == 1)
                    {
                        TrafficLaneDefinition road = group.Lanes[0];
                        TrafficLaneSample roadStart = road.Samples[0];
                        float dist = TrafficPoint3.Distance(exitRbSample.Position, roadStart.Position);
                        float dot = TrafficPoint3.DotXZ(exitRbSample.ForwardXZ, roadStart.ForwardXZ);

                        transitions.Add(CreateTransition(
                            exitRbLane,
                            exitSampleIdx,
                            road,
                            0,
                            TrafficTransitionKind.RoundaboutExit,
                            dist,
                            dot));
                    }
                    else
                    {
                        var roadStartSamples = new TrafficLaneSample[group.LaneCount];
                        for (int k = 0; k < group.LaneCount; k++)
                        {
                            roadStartSamples[k] = group.Lanes[k].Samples[0];
                        }

                        IReadOnlyList<IReadOnlyList<TrafficLaneSample>> parallelCurves =
                            TrafficTransitionCurveBuilder.BuildParallelCarriagewayCurves(
                                roadStartSamples,
                                exitRbSample,
                                isEntryToRoundabout: false,
                                out float[] curveLengths);

                        for (int k = 0; k < group.LaneCount; k++)
                        {
                            TrafficLaneDefinition lane = group.Lanes[k];
                            TrafficLaneSample roadStart = lane.Samples[0];
                            float dist = TrafficPoint3.Distance(exitRbSample.Position, roadStart.Position);
                            float dot = TrafficPoint3.DotXZ(exitRbSample.ForwardXZ, roadStart.ForwardXZ);

                            transitions.Add(new TrafficLaneTransition(
                                exitRbLane.LaneId,
                                exitSampleIdx,
                                lane.LaneId,
                                0,
                                TrafficTransitionKind.RoundaboutExit,
                                dist,
                                dot,
                                parallelCurves[k],
                                curveLengths[k]));
                        }
                    }
                }
            }
        }

        private static void ConnectEndOfRoadBifurcationsWithAfluentes(
            IReadOnlyList<TrajectoryLaneGroup> mainGroups,
            IReadOnlyList<TrafficLaneDefinition> afluenteLanes,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            HashSet<string> trajectoryHasOutgoingRoundabout,
            HashSet<string> trajectoryHasIncomingRoundabout,
            HashSet<string> resolvedOutgoingMainTrajectories,
            HashSet<string> resolvedIncomingMainTrajectories,
            HashSet<string> resolvedIncomingAfluenteLaneIds,
            ICollection<TrafficLaneTransition> transitions)
        {
            if (mainGroups.Count == 0 || afluenteLanes.Count == 0)
            {
                return;
            }

            for (int i = 0; i < mainGroups.Count; i++)
            {
                TrajectoryLaneGroup groupA = mainGroups[i];
                if (groupA.LaneCount != 2 ||
                    trajectoryHasOutgoingRoundabout.Contains(groupA.TrajectoryId) ||
                    resolvedOutgoingMainTrajectories.Contains(groupA.TrajectoryId))
                {
                    continue;
                }

                // Buscar mejor continuación MainRoad 1c alineada hacia delante.
                TrajectoryLaneGroup bestMain1c = null;
                float bestMainScore = float.MaxValue;

                for (int j = 0; j < mainGroups.Count; j++)
                {
                    if (i == j) continue;
                    TrajectoryLaneGroup groupB = mainGroups[j];
                    if (groupB.LaneCount != 1 ||
                        groupB.Direction != groupA.Direction ||
                        string.Equals(groupA.TrajectoryId, groupB.TrajectoryId, StringComparison.Ordinal) ||
                        trajectoryHasIncomingRoundabout.Contains(groupB.TrajectoryId) ||
                        resolvedIncomingMainTrajectories.Contains(groupB.TrajectoryId))
                    {
                        continue;
                    }

                    float dot = TrafficPoint3.DotXZ(groupA.EndAvgForwardXZ, groupB.StartAvgForwardXZ);
                    if (dot < MinBifurcationAlignmentDotXZ)
                    {
                        continue;
                    }

                    float dist = TrafficPoint3.Distance(groupA.EndCenterPos, groupB.StartCenterPos);
                    if (dist > MaxAlignedSegmentConnectionDistanceMeters)
                    {
                        continue;
                    }

                    float fwdProj = TrafficPoint3.DotXZ(groupB.StartCenterPos - groupA.EndCenterPos, groupA.EndAvgForwardXZ);
                    if (fwdProj < -2.0f)
                    {
                        continue;
                    }

                    if (DoesSegmentCrossRoundabout(groupA.EndCenterPos, groupB.StartCenterPos, roundaboutLanes))
                    {
                        continue;
                    }

                    float score = dist + (1f - Math.Min(1f, dot)) * 3.0f;
                    if (score < bestMainScore)
                    {
                        bestMainScore = score;
                        bestMain1c = groupB;
                    }
                }

                if (bestMain1c == null)
                {
                    continue;
                }

                TrafficPoint3 originRight = groupA.EndAvgForwardXZ.RightXZ();
                float latMain = TrafficPoint3.DotXZ(bestMain1c.StartCenterPos - groupA.EndCenterPos, originRight);

                // Buscar mejor Afluente 1c alineado hacia delante en esa boca (hasta 35 m).
                TrafficLaneDefinition bestAfluente = null;
                float bestAflScore = float.MaxValue;

                for (int a = 0; a < afluenteLanes.Count; a++)
                {
                    TrafficLaneDefinition afl = afluenteLanes[a];
                    if (afl.Samples.Count == 0 ||
                        afl.TotalLanesInTrajectory != 1 ||
                        resolvedIncomingAfluenteLaneIds.Contains(afl.LaneId))
                    {
                        continue;
                    }

                    TrafficLaneSample aflStart = afl.Samples[0];
                    float dot = TrafficPoint3.DotXZ(groupA.EndAvgForwardXZ, aflStart.ForwardXZ);
                    if (dot < MinBifurcationAlignmentDotXZ)
                    {
                        continue;
                    }

                    float dist = TrafficPoint3.Distance(groupA.EndCenterPos, aflStart.Position);
                    if (dist > MaxBifurcationAfluenteDistanceMeters)
                    {
                        continue;
                    }

                    float fwdProj = TrafficPoint3.DotXZ(aflStart.Position - groupA.EndCenterPos, groupA.EndAvgForwardXZ);
                    if (fwdProj < 0f)
                    {
                        continue;
                    }

                    if (DoesSegmentCrossRoundabout(groupA.EndCenterPos, aflStart.Position, roundaboutLanes))
                    {
                        continue;
                    }

                    float latAfl = TrafficPoint3.DotXZ(aflStart.Position - groupA.EndCenterPos, originRight);
                    if (Math.Abs(latAfl - latMain) < 1.5f)
                    {
                        continue;
                    }

                    float score = dist + (1f - Math.Min(1f, dot)) * 3.0f;
                    if (score < bestAflScore)
                    {
                        bestAflScore = score;
                        bestAfluente = afl;
                    }
                }

                if (bestAfluente == null)
                {
                    continue;
                }

                TrafficLaneDefinition lane0 = groupA.Lanes[0];
                TrafficLaneDefinition lane1 = groupA.Lanes[1];
                TrafficLaneDefinition mainDest = bestMain1c.Lanes[0];
                float latBestAfl = TrafficPoint3.DotXZ(bestAfluente.Samples[0].Position - groupA.EndCenterPos, originRight);

                if (latMain <= latBestAfl)
                {
                    // L0 -> MainRoad (izquierda), L1 -> Afluente (derecha)
                    EmitBifurcationBranch(lane0, mainDest, TrafficTransitionKind.Merge, transitions);
                    EmitBifurcationBranch(lane1, bestAfluente, TrafficTransitionKind.BranchExit, transitions);
                }
                else
                {
                    // L0 -> Afluente (izquierda), L1 -> MainRoad (derecha)
                    EmitBifurcationBranch(lane0, bestAfluente, TrafficTransitionKind.BranchExit, transitions);
                    EmitBifurcationBranch(lane1, mainDest, TrafficTransitionKind.Merge, transitions);
                }

                resolvedOutgoingMainTrajectories.Add(groupA.TrajectoryId);
                resolvedIncomingMainTrajectories.Add(bestMain1c.TrajectoryId);
                resolvedIncomingAfluenteLaneIds.Add(bestAfluente.LaneId);
            }
        }

        private static void EmitBifurcationBranch(
            TrafficLaneDefinition fromLane,
            TrafficLaneDefinition toLane,
            TrafficTransitionKind kind,
            ICollection<TrafficLaneTransition> transitions)
        {
            if (fromLane == null || toLane == null || fromLane.Samples.Count == 0 || toLane.Samples.Count == 0)
            {
                return;
            }

            int defaultFromIdx = fromLane.Samples.Count - 1;
            int defaultToIdx = 0;
            int fromIdx = defaultFromIdx;
            int toIdx = defaultToIdx;

            TrafficLaneSample defaultFrom = fromLane.Samples[defaultFromIdx];
            TrafficLaneSample defaultTo = toLane.Samples[defaultToIdx];
            float lateralShift = Math.Abs(TrafficPoint3.DotXZ(defaultTo.Position - defaultFrom.Position, defaultFrom.ForwardXZ.RightXZ()));
            float minRamp = ComputeScaledRampMeters(fromLane, toLane, lateralShift);
            EnsureMinimumRampLength(fromLane, ref fromIdx, toLane, ref toIdx, minRamp, transitions);

            TrafficLaneSample fromSample = fromLane.Samples[fromIdx];
            TrafficLaneSample toSample = toLane.Samples[toIdx];
            TrafficPoint3 delta = toSample.Position - fromSample.Position;

            // Verificar que la retirada/adelanto no provoque doblez hacia atrás en curvas cerradas
            if (delta.LengthXZ > 1e-4f)
            {
                TrafficPoint3 chordDir = delta.NormalizedXZ();
                if (TrafficPoint3.DotXZ(chordDir, fromSample.ForwardXZ) <= 0f ||
                    TrafficPoint3.DotXZ(chordDir, toSample.ForwardXZ) <= 0f)
                {
                    fromIdx = defaultFromIdx;
                    toIdx = defaultToIdx;
                    fromSample = fromLane.Samples[fromIdx];
                    toSample = toLane.Samples[toIdx];
                }
            }

            float dist = TrafficPoint3.Distance(fromSample.Position, toSample.Position);
            float dot = TrafficPoint3.DotXZ(fromSample.ForwardXZ, toSample.ForwardXZ);

            transitions.Add(CreateTransition(
                fromLane,
                fromIdx,
                toLane,
                toIdx,
                kind,
                dist,
                dot));
        }

        private static void ConnectSameDirectionRoadTrajectories(
            IReadOnlyList<TrajectoryLaneGroup> mainGroups,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            HashSet<string> trajectoryHasOutgoingRoundabout,
            HashSet<string> trajectoryHasIncomingRoundabout,
            HashSet<string> resolvedOutgoingMainTrajectories,
            HashSet<string> resolvedIncomingMainTrajectories,
            ICollection<TrafficLaneTransition> transitions)
        {
            for (int i = 0; i < mainGroups.Count; i++)
            {
                TrajectoryLaneGroup groupA = mainGroups[i];
                if (trajectoryHasOutgoingRoundabout.Contains(groupA.TrajectoryId) ||
                    resolvedOutgoingMainTrajectories.Contains(groupA.TrajectoryId))
                {
                    continue;
                }

                var candidates = new List<TrajectorySuccessorCandidate>();

                for (int j = 0; j < mainGroups.Count; j++)
                {
                    if (i == j) continue;
                    TrajectoryLaneGroup groupB = mainGroups[j];

                    if (string.Equals(groupA.TrajectoryId, groupB.TrajectoryId, StringComparison.Ordinal) ||
                        groupA.Direction != groupB.Direction ||
                        trajectoryHasIncomingRoundabout.Contains(groupB.TrajectoryId) ||
                        resolvedIncomingMainTrajectories.Contains(groupB.TrajectoryId))
                    {
                        continue;
                    }

                    if (DoesSegmentCrossRoundabout(groupA.EndCenterPos, groupB.StartCenterPos, roundaboutLanes))
                    {
                        continue;
                    }

                    if (TryBuildTrajectorySuccessorCandidate(groupA, groupB, out TrajectorySuccessorCandidate cand))
                    {
                        candidates.Add(cand);
                    }
                }

                EmitBestTrajectorySuccessors(groupA, candidates, transitions);
            }
        }

        private static void ConnectCyclicReturnToStart(
            IReadOnlyList<TrajectoryLaneGroup> mainGroups,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            IList<TrafficLaneTransition> transitions)
        {
            var hasOutgoing = new HashSet<string>(StringComparer.Ordinal);
            var hasIncoming = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.Kind != TrafficTransitionKind.RoundaboutLoop)
                {
                    hasOutgoing.Add(tr.FromLaneId);
                    hasIncoming.Add(tr.ToLaneId);
                }
            }

            for (int i = 0; i < mainGroups.Count; i++)
            {
                TrajectoryLaneGroup groupA = mainGroups[i];
                if (groupA.Direction != TrafficDirectionKind.Vuelta)
                {
                    continue;
                }

                bool anyLaneOpenOut = false;
                for (int k = 0; k < groupA.LaneCount; k++)
                {
                    if (!hasOutgoing.Contains(groupA.Lanes[k].LaneId))
                    {
                        anyLaneOpenOut = true;
                        break;
                    }
                }

                if (!anyLaneOpenOut)
                {
                    continue;
                }

                var candidates = new List<TrajectorySuccessorCandidate>();

                for (int j = 0; j < mainGroups.Count; j++)
                {
                    if (i == j) continue;
                    TrajectoryLaneGroup groupB = mainGroups[j];
                    if (groupB.Direction != TrafficDirectionKind.Ida ||
                        string.Equals(groupA.TrajectoryId, groupB.TrajectoryId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bool anyLaneOpenIn = false;
                    for (int k = 0; k < groupB.LaneCount; k++)
                    {
                        if (!hasIncoming.Contains(groupB.Lanes[k].LaneId))
                        {
                            anyLaneOpenIn = true;
                            break;
                        }
                    }

                    if (!anyLaneOpenIn)
                    {
                        continue;
                    }

                    if (DoesSegmentCrossRoundabout(groupA.EndCenterPos, groupB.StartCenterPos, roundaboutLanes))
                    {
                        continue;
                    }

                    if (TryBuildTrajectorySuccessorCandidate(groupA, groupB, out TrajectorySuccessorCandidate cand))
                    {
                        candidates.Add(cand);
                    }
                }

                EmitBestTrajectorySuccessors(groupA, candidates, transitions);
            }
        }

        private static bool TryBuildTrajectorySuccessorCandidate(
            TrajectoryLaneGroup groupA,
            TrajectoryLaneGroup groupB,
            out TrajectorySuccessorCandidate candidate)
        {
            candidate = default;

            float dist = TrafficPoint3.Distance(groupA.EndCenterPos, groupB.StartCenterPos);
            float dot = TrafficPoint3.DotXZ(groupA.EndAvgForwardXZ, groupB.StartAvgForwardXZ);
            if (dot < MinSegmentAlignmentDotXZ)
            {
                return false;
            }

            float distXZ = TrafficPoint3.DistanceXZ(groupA.EndCenterPos, groupB.StartCenterPos);
            float chordDot = 1.0f;
            if (distXZ > 1.5f)
            {
                TrafficPoint3 chordXZ = (groupB.StartCenterPos - groupA.EndCenterPos).NormalizedXZ();
                chordDot = Math.Min(
                    TrafficPoint3.DotXZ(groupA.EndAvgForwardXZ, chordXZ),
                    TrafficPoint3.DotXZ(chordXZ, groupB.StartAvgForwardXZ));
            }

            bool isSlightOverlap = distXZ <= MaxOverlapRecoveryDistanceXZMeters &&
                                   dot >= MinOverlapRecoveryDotXZ &&
                                   chordDot < 0f;

            if (distXZ > 1.5f && !isSlightOverlap && chordDot < -0.15f)
            {
                return false;
            }

            float maxDist = groupA.LaneCount != groupB.LaneCount
                ? MaxLaneCountChangeConnectionDistanceMeters
                : MaxSegmentConnectionDistanceMeters;

            if (dot >= 0.70f && chordDot >= 0.70f)
            {
                maxDist = Math.Max(maxDist, MaxAlignedSegmentConnectionDistanceMeters);
            }

            if (dist > maxDist)
            {
                return false;
            }

            float clampedDot = Math.Max(-1f, Math.Min(1f, dot));
            float score = distXZ + (1f - clampedDot) * 3.0f;
            candidate = new TrajectorySuccessorCandidate(groupB, dist, distXZ, dot, score, isSlightOverlap);
            return true;
        }

        private static void EmitBestTrajectorySuccessors(
            TrajectoryLaneGroup groupA,
            List<TrajectorySuccessorCandidate> candidates,
            ICollection<TrafficLaneTransition> transitions)
        {
            if (candidates.Count == 0)
            {
                return;
            }

            TrajectorySuccessorCandidate best = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i].Score < best.Score)
                {
                    best = candidates[i];
                }
            }

            // Detectar bifurcación 2c -> dos 1c dentro de la tolerancia de boca.
            if (groupA.LaneCount == 2 && best.GroupB.LaneCount == 1)
            {
                TrajectorySuccessorCandidate? second1c = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    TrajectorySuccessorCandidate cand = candidates[i];
                    if (string.Equals(cand.GroupB.TrajectoryId, best.GroupB.TrajectoryId, StringComparison.Ordinal) ||
                        cand.GroupB.LaneCount != 1)
                    {
                        continue;
                    }

                    if (TrafficPoint3.DistanceXZ(cand.GroupB.StartCenterPos, best.GroupB.StartCenterPos) <= BifurcationMouthToleranceMeters)
                    {
                        if (!second1c.HasValue || cand.Score < second1c.Value.Score)
                        {
                            second1c = cand;
                        }
                    }
                }

                if (second1c.HasValue)
                {
                    TrafficPoint3 originRight = groupA.EndAvgForwardXZ.RightXZ();
                    float lat1 = TrafficPoint3.DotXZ(best.GroupB.StartCenterPos - groupA.EndCenterPos, originRight);
                    float lat2 = TrafficPoint3.DotXZ(second1c.Value.GroupB.StartCenterPos - groupA.EndCenterPos, originRight);

                    TrajectorySuccessorCandidate leftCand = lat1 <= lat2 ? best : second1c.Value;
                    TrajectorySuccessorCandidate rightCand = lat1 <= lat2 ? second1c.Value : best;

                    ConnectLanePairWithAdjustments(groupA.Lanes[0], leftCand.GroupB.Lanes[0], leftCand.IsSlightOverlap, leftCand.DistanceXZ, TrafficTransitionKind.Merge, enforceMinRamp: false, transitions);
                    ConnectLanePairWithAdjustments(groupA.Lanes[1], rightCand.GroupB.Lanes[0], rightCand.IsSlightOverlap, rightCand.DistanceXZ, TrafficTransitionKind.Merge, enforceMinRamp: false, transitions);
                    return;
                }
            }

            ConnectTrajectoryPair(groupA, best.GroupB, best.IsSlightOverlap, best.DistanceXZ, transitions);
        }

        private static void ConnectTrajectoryPair(
            TrajectoryLaneGroup groupA,
            TrajectoryLaneGroup groupB,
            bool isSlightOverlap,
            float centerDistXZ,
            ICollection<TrafficLaneTransition> transitions)
        {
            int n = groupA.LaneCount;
            int m = groupB.LaneCount;
            TrafficTransitionKind kind = ClassifyRoadTransition(n, m);

            if (n == m)
            {
                for (int k = 0; k < n; k++)
                {
                    ConnectLanePairWithAdjustments(
                        groupA.Lanes[k],
                        groupB.Lanes[k],
                        isSlightOverlap,
                        centerDistXZ,
                        kind,
                        enforceMinRamp: false,
                        transitions);
                }
                return;
            }

            if (n == 1 && m >= 2)
            {
                TrafficLaneDefinition laneA = groupA.Lanes[0];
                for (int k = 0; k < m; k++)
                {
                    ConnectLanePairWithAdjustments(
                        laneA,
                        groupB.Lanes[k],
                        isSlightOverlap,
                        centerDistXZ,
                        TrafficTransitionKind.Split,
                        enforceMinRamp: true,
                        transitions);
                }
                return;
            }

            if (n == 2 && m == 1)
            {
                TrafficLaneDefinition dest = groupB.Lanes[0];
                TrafficPoint3 destStart = dest.Samples[0].Position;
                TrafficLaneDefinition lane0 = groupA.Lanes[0];
                TrafficLaneDefinition lane1 = groupA.Lanes[1];

                float dist0 = TrafficPoint3.DistanceXZ(lane0.Samples[lane0.Samples.Count - 1].Position, destStart);
                float dist1 = TrafficPoint3.DistanceXZ(lane1.Samples[lane1.Samples.Count - 1].Position, destStart);

                TrafficLaneDefinition primaryLane = dist0 <= dist1 ? lane0 : lane1;
                TrafficLaneDefinition secondaryLane = dist0 <= dist1 ? lane1 : lane0;

                ConnectLanePairWithAdjustments(
                    primaryLane,
                    dest,
                    isSlightOverlap,
                    centerDistXZ,
                    TrafficTransitionKind.Merge,
                    enforceMinRamp: false,
                    transitions);

                ConnectLanePairWithAdjustments(
                    secondaryLane,
                    dest,
                    isSlightOverlap: false,
                    centerDistXZ,
                    TrafficTransitionKind.Merge,
                    enforceMinRamp: true,
                    transitions);
                return;
            }

            // Fallback general para otras combinaciones N != M sin dejar carriles huérfanos.
            int maxCount = Math.Max(n, m);
            for (int k = 0; k < maxCount; k++)
            {
                int idxA = Math.Min(n - 1, k);
                int idxB = Math.Min(m - 1, k);
                ConnectLanePairWithAdjustments(
                    groupA.Lanes[idxA],
                    groupB.Lanes[idxB],
                    isSlightOverlap,
                    centerDistXZ,
                    kind,
                    enforceMinRamp: true,
                    transitions);
            }
        }

        private static void ConnectLanePairWithAdjustments(
            TrafficLaneDefinition laneA,
            TrafficLaneDefinition laneB,
            bool isSlightOverlap,
            float centerDistXZ,
            TrafficTransitionKind kind,
            bool enforceMinRamp,
            ICollection<TrafficLaneTransition> transitions)
        {
            int fromIdx = laneA.Samples.Count - 1;
            int toIdx = 0;
            TrafficLaneSample lastA = laneA.Samples[fromIdx];
            TrafficLaneSample firstB = laneB.Samples[toIdx];

            TrafficPoint3 delta = firstB.Position - lastA.Position;
            float lateralOffset = Math.Abs(TrafficPoint3.DotXZ(delta, lastA.ForwardXZ.RightXZ()));
            float laneDistXZ = TrafficPoint3.DistanceXZ(lastA.Position, firstB.Position);

            if (isSlightOverlap || (lateralOffset > 0.75f && Math.Min(centerDistXZ, laneDistXZ) < 4.0f))
            {
                fromIdx = PullBackSampleIndex(laneA, fromIdx, 2.5f, 4.5f);
                toIdx = AdvanceSampleIndex(laneB, toIdx, 2.5f, 4.5f);
            }

            float preDot = TrafficPoint3.DotXZ(laneA.Samples[fromIdx].ForwardXZ, laneB.Samples[toIdx].ForwardXZ);
            bool isMergeOrSplit = kind == TrafficTransitionKind.Merge || kind == TrafficTransitionKind.Split;
            bool needsAngleRamp = (kind == TrafficTransitionKind.Continuation || isMergeOrSplit) &&
                                  preDot < 0.94f;
            bool needsLateralRamp = lateralOffset > 0.75f;

            if (enforceMinRamp || needsAngleRamp || needsLateralRamp)
            {
                float lateralShift = Math.Abs(TrafficPoint3.DotXZ(laneB.Samples[toIdx].Position - laneA.Samples[fromIdx].Position, laneA.Samples[fromIdx].ForwardXZ.RightXZ()));
                float minRamp = (isMergeOrSplit || needsLateralRamp)
                    ? ComputeScaledRampMeters(laneA, laneB, lateralShift)
                    : MinSplitMergeRampLengthMeters;
                EnsureMinimumRampLength(laneA, ref fromIdx, laneB, ref toIdx, minRamp, transitions);
            }

            TrafficLaneSample effectiveFrom = laneA.Samples[fromIdx];
            TrafficLaneSample effectiveTo = laneB.Samples[toIdx];
            float effectiveDist = TrafficPoint3.Distance(effectiveFrom.Position, effectiveTo.Position);
            float effectiveDot = TrafficPoint3.DotXZ(effectiveFrom.ForwardXZ, effectiveTo.ForwardXZ);

            transitions.Add(CreateTransition(
                laneA,
                fromIdx,
                laneB,
                toIdx,
                kind,
                effectiveDist,
                effectiveDot));
        }

        private static float ComputeScaledRampMeters(
            TrafficLaneDefinition laneA,
            TrafficLaneDefinition laneB,
            float lateralShiftMeters)
        {
            float minRamp = Math.Max(10.0f, Math.Min(20.0f, lateralShiftMeters * 5.0f));
            float available = Math.Max(0f, laneA.TotalLengthMeters + laneB.TotalLengthMeters - 1.0f);
            return Math.Min(minRamp, available);
        }

        private static void EnsureMinimumRampLength(
            TrafficLaneDefinition laneA,
            ref int fromIdx,
            TrafficLaneDefinition laneB,
            ref int toIdx,
            float minRampMeters,
            IEnumerable<TrafficLaneTransition> existingTransitions = null)
        {
            int maxAllowedToIdx = laneB.Samples.Count - 1;
            if (existingTransitions != null)
            {
                int minBranchExitFromIdx = int.MaxValue;
                foreach (TrafficLaneTransition tr in existingTransitions)
                {
                    if (tr.Kind == TrafficTransitionKind.BranchExit &&
                        string.Equals(tr.FromLaneId, laneB.LaneId, StringComparison.Ordinal) &&
                        tr.FromSampleIndex < minBranchExitFromIdx)
                    {
                        minBranchExitFromIdx = tr.FromSampleIndex;
                    }
                }

                if (minBranchExitFromIdx < int.MaxValue)
                {
                    int margin = minBranchExitFromIdx >= 2 ? 2 : 1;
                    maxAllowedToIdx = Math.Max(0, minBranchExitFromIdx - margin);
                    if (toIdx > maxAllowedToIdx)
                    {
                        toIdx = maxAllowedToIdx;
                    }
                }
            }

            float currentDist = TrafficPoint3.Distance(
                laneA.Samples[fromIdx].Position,
                laneB.Samples[toIdx].Position);

            if (currentDist >= minRampMeters)
            {
                return;
            }

            float deficit = minRampMeters - currentDist;
            float halfDeficit = deficit * 0.5f;

            int candidateFrom = PullBackSampleIndex(laneA, fromIdx, halfDeficit, deficit + 2.0f);
            int candidateTo = Math.Min(maxAllowedToIdx, AdvanceSampleIndex(laneB, toIdx, halfDeficit, deficit + 2.0f));

            float newDist = TrafficPoint3.Distance(
                laneA.Samples[candidateFrom].Position,
                laneB.Samples[candidateTo].Position);

            if (newDist < minRampMeters)
            {
                float remaining = minRampMeters - newDist;
                candidateFrom = PullBackSampleIndex(laneA, candidateFrom, remaining, remaining + 2.0f);
                newDist = TrafficPoint3.Distance(
                    laneA.Samples[candidateFrom].Position,
                    laneB.Samples[candidateTo].Position);

                if (newDist < minRampMeters)
                {
                    remaining = minRampMeters - newDist;
                    candidateTo = Math.Min(maxAllowedToIdx, AdvanceSampleIndex(laneB, candidateTo, remaining, remaining + 2.0f));
                }
            }

            fromIdx = candidateFrom;
            toIdx = candidateTo;
        }

        private static bool DoesSegmentCrossRoundabout(
            TrafficPoint3 pA,
            TrafficPoint3 pB,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes)
        {
            if (roundaboutLanes == null || roundaboutLanes.Count == 0)
            {
                return false;
            }

            float segLenXZ = TrafficPoint3.DistanceXZ(pA, pB);
            if (segLenXZ <= 4.0f)
            {
                return false;
            }

            float dx = pB.X - pA.X;
            float dz = pB.Z - pA.Z;
            float lenSq = dx * dx + dz * dz;
            if (lenSq <= 1e-6f)
            {
                return false;
            }

            for (int r = 0; r < roundaboutLanes.Count; r++)
            {
                IReadOnlyList<TrafficLaneSample> samples = roundaboutLanes[r].Samples;
                if (samples.Count < 3)
                {
                    continue;
                }

                float sumX = 0f;
                float sumZ = 0f;
                for (int s = 0; s < samples.Count; s++)
                {
                    sumX += samples[s].Position.X;
                    sumZ += samples[s].Position.Z;
                }

                float cx = sumX / samples.Count;
                float cz = sumZ / samples.Count;

                float radiusSum = 0f;
                for (int s = 0; s < samples.Count; s++)
                {
                    float rx = samples[s].Position.X - cx;
                    float rz = samples[s].Position.Z - cz;
                    radiusSum += (float)Math.Sqrt(rx * rx + rz * rz);
                }

                float avgRadius = radiusSum / samples.Count;
                float t = ((cx - pA.X) * dx + (cz - pA.Z) * dz) / lenSq;
                if (t <= 0.05f || t >= 0.95f)
                {
                    continue;
                }

                float qx = pA.X + t * dx;
                float qz = pA.Z + t * dz;
                float distToCenter = (float)Math.Sqrt((qx - cx) * (qx - cx) + (qz - cz) * (qz - cz));

                if (distToCenter <= avgRadius + 2.5f)
                {
                    return true;
                }
            }

            return false;
        }

        private readonly struct RoadSuccessorCandidate
        {
            public TrafficLaneDefinition LaneB { get; }
            public float Distance { get; }
            public float DistanceXZ { get; }
            public float Dot { get; }
            public float Score { get; }
            public bool IsSlightOverlap { get; }

            public RoadSuccessorCandidate(
                TrafficLaneDefinition laneB,
                float distance,
                float distanceXZ,
                float dot,
                float score,
                bool isSlightOverlap)
            {
                LaneB = laneB;
                Distance = distance;
                DistanceXZ = distanceXZ;
                Dot = dot;
                Score = score;
                IsSlightOverlap = isSlightOverlap;
            }
        }

        private static void AddCandidateByTrajectory(
            Dictionary<string, List<RoadSuccessorCandidate>> candidatesByTrajectory,
            string trajectoryId,
            RoadSuccessorCandidate candidate)
        {
            if (!candidatesByTrajectory.TryGetValue(trajectoryId, out List<RoadSuccessorCandidate> list))
            {
                list = new List<RoadSuccessorCandidate>();
                candidatesByTrajectory[trajectoryId] = list;
            }

            list.Add(candidate);
        }

        private static void EmitBestRoadSuccessorTransitions(
            TrafficLaneDefinition laneA,
            int defaultFromIdx,
            TrafficLaneSample lastA,
            Dictionary<string, List<RoadSuccessorCandidate>> candidatesByTrajectory,
            ICollection<TrafficLaneTransition> transitions)
        {
            if (candidatesByTrajectory.Count == 0)
            {
                return;
            }

            string bestTrajectoryId = null;
            float bestTrajectoryScore = float.MaxValue;
            TrafficPoint3 bestMouthPos = TrafficPoint3.Zero;

            foreach (KeyValuePair<string, List<RoadSuccessorCandidate>> kvp in candidatesByTrajectory)
            {
                List<RoadSuccessorCandidate> group = kvp.Value;
                for (int k = 0; k < group.Count; k++)
                {
                    if (group[k].Score < bestTrajectoryScore)
                    {
                        bestTrajectoryScore = group[k].Score;
                        bestTrajectoryId = kvp.Key;
                        bestMouthPos = group[k].LaneB.Samples[0].Position;
                    }
                }
            }

            foreach (KeyValuePair<string, List<RoadSuccessorCandidate>> kvp in candidatesByTrajectory)
            {
                List<RoadSuccessorCandidate> group = kvp.Value;
                bool isBestGroup = string.Equals(kvp.Key, bestTrajectoryId, StringComparison.Ordinal);
                if (!isBestGroup)
                {
                    bool withinMouthTolerance = false;
                    for (int k = 0; k < group.Count; k++)
                    {
                        if (TrafficPoint3.DistanceXZ(group[k].LaneB.Samples[0].Position, bestMouthPos) <= BifurcationMouthToleranceMeters)
                        {
                            withinMouthTolerance = true;
                            break;
                        }
                    }

                    if (!withinMouthTolerance)
                    {
                        continue;
                    }
                }

                for (int k = 0; k < group.Count; k++)
                {
                    RoadSuccessorCandidate cand = group[k];
                    int fromIdx = defaultFromIdx;
                    int toIdx = 0;

                    TrafficLaneSample candFirstB = cand.LaneB.Samples[0];
                    TrafficPoint3 delta = candFirstB.Position - lastA.Position;
                    float lateralOffset = Math.Abs(TrafficPoint3.DotXZ(delta, lastA.ForwardXZ.RightXZ()));

                    if (cand.IsSlightOverlap || (lateralOffset > 0.75f && cand.DistanceXZ < 4.0f))
                    {
                        fromIdx = PullBackSampleIndex(laneA, fromIdx, 2.5f, 4.5f);
                        toIdx = AdvanceSampleIndex(cand.LaneB, toIdx, 2.5f, 4.5f);
                    }

                    TrafficLaneSample effectiveFrom = laneA.Samples[fromIdx];
                    TrafficLaneSample effectiveTo = cand.LaneB.Samples[toIdx];
                    float effectiveDist = TrafficPoint3.Distance(effectiveFrom.Position, effectiveTo.Position);
                    float effectiveDot = TrafficPoint3.DotXZ(effectiveFrom.ForwardXZ, effectiveTo.ForwardXZ);

                    TrafficTransitionKind kind = ClassifyRoadTransition(laneA.TotalLanesInTrajectory, cand.LaneB.TotalLanesInTrajectory);
                    transitions.Add(CreateTransition(
                        laneA,
                        fromIdx,
                        cand.LaneB,
                        toIdx,
                        kind,
                        effectiveDist,
                        effectiveDot));
                }
            }
        }

        private static bool ShouldConnectLanePair(TrafficLaneDefinition laneA, TrafficLaneDefinition laneB)
        {
            int countA = laneA.TotalLanesInTrajectory;
            int countB = laneB.TotalLanesInTrajectory;

            if (countA == countB)
            {
                return laneA.LaneIndex == laneB.LaneIndex;
            }

            if (countA == 1 || countB == 1)
            {
                return true;
            }

            int mappedB = Math.Min(countB - 1, laneA.LaneIndex);
            return laneB.LaneIndex == mappedB;
        }

        private static TrafficTransitionKind ClassifyRoadTransition(int fromTotalLanes, int toTotalLanes)
        {
            if (fromTotalLanes < toTotalLanes)
            {
                return TrafficTransitionKind.Split;
            }

            if (fromTotalLanes > toTotalLanes)
            {
                return TrafficTransitionKind.Merge;
            }

            return TrafficTransitionKind.Continuation;
        }

        private static bool TryFindBestRoundaboutSample(
            TrafficPoint3 roadPos,
            TrafficPoint3 roadForwardXZ,
            bool isEntry,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            out TrafficLaneDefinition bestLane,
            out int bestSampleIndex,
            out float bestDistance,
            out float bestDot)
        {
            bestLane = null;
            bestSampleIndex = -1;
            bestDistance = 0f;
            bestDot = 0f;
            float bestScore = float.MaxValue;

            for (int r = 0; r < roundaboutLanes.Count; r++)
            {
                TrafficLaneDefinition rbLane = roundaboutLanes[r];
                for (int s = 0; s < rbLane.Samples.Count; s++)
                {
                    TrafficLaneSample rbSample = rbLane.Samples[s];
                    float dist = TrafficPoint3.Distance(roadPos, rbSample.Position);
                    if (dist > MaxRoundaboutConnectionDistanceMeters)
                    {
                        continue;
                    }

                    float dot = isEntry
                        ? TrafficPoint3.DotXZ(roadForwardXZ, rbSample.ForwardXZ)
                        : TrafficPoint3.DotXZ(rbSample.ForwardXZ, roadForwardXZ);

                    if (dot <= MinRoundaboutAlignmentDotXZ)
                    {
                        continue;
                    }

                    float clampedDot = Math.Max(-1f, Math.Min(1f, dot));
                    float score = dist + (1f - clampedDot) * 2.5f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestDistance = dist;
                        bestDot = dot;
                        bestLane = rbLane;
                        bestSampleIndex = s;
                    }
                }
            }

            return bestLane != null;
        }

        private static void ConnectAfluentesArbitrated(
            IReadOnlyList<TrafficLaneDefinition> afluenteLanes,
            IReadOnlyList<TrafficLaneDefinition> mainRoadLanes,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            HashSet<string> resolvedIncomingAfluenteLaneIds,
            IList<TrafficLaneTransition> transitions)
        {
            if (afluenteLanes.Count == 0)
            {
                return;
            }

            var hasIncomingAtStart = new HashSet<string>(resolvedIncomingAfluenteLaneIds, StringComparer.Ordinal);
            var hasOutgoingAtEnd = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.Kind == TrafficTransitionKind.RoundaboutLoop)
                {
                    continue;
                }

                hasIncomingAtStart.Add(tr.ToLaneId);
                hasOutgoingAtEnd.Add(tr.FromLaneId);
            }

            for (int i = 0; i < afluenteLanes.Count; i++)
            {
                TrafficLaneDefinition afluente = afluenteLanes[i];
                if (afluente.Samples.Count == 0) continue;

                // Extremo inicial del afluente: salida desde rotonda o desde vía principal.
                if (!hasIncomingAtStart.Contains(afluente.LaneId))
                {
                    TrafficLaneSample afluenteStart = afluente.Samples[0];

                    TrafficLaneDefinition rbLane = null;
                    int rbIdx = -1;
                    float rbDist = float.MaxValue;
                    bool hasRb = roundaboutLanes.Count > 0 && TryFindBestRoundaboutSample(
                        afluenteStart.Position,
                        afluenteStart.ForwardXZ,
                        isEntry: false,
                        roundaboutLanes,
                        out rbLane,
                        out rbIdx,
                        out rbDist,
                        out _);

                    TrafficLaneDefinition mainLane = null;
                    int mainIdx = -1;
                    float mainDist = float.MaxValue;
                    bool hasMain = mainRoadLanes.Count > 0 && TryFindBestMainRoadBranchSample(
                        afluenteStart.Position,
                        afluenteStart.ForwardXZ,
                        isBranchExit: true,
                        mainRoadLanes,
                        out mainLane,
                        out mainIdx,
                        out mainDist,
                        out _);

                    if (hasMain || hasRb)
                    {
                        bool chooseMain = ChooseMainRoadOverRoundabout(
                            hasMain,
                            hasRb,
                            mainLane,
                            mainIdx,
                            mainDist,
                            rbLane,
                            rbDist);

                        if (chooseMain)
                        {
                            mainIdx = RefineBranchExitSampleIndex(
                                mainLane,
                                mainIdx,
                                afluenteStart.Position,
                                afluenteStart.ForwardXZ,
                                transitions);

                            TrafficLaneSample mainSample = mainLane.Samples[mainIdx];
                            float dist = TrafficPoint3.Distance(mainSample.Position, afluenteStart.Position);
                            float dot = TrafficPoint3.DotXZ(mainSample.ForwardXZ, afluenteStart.ForwardXZ);

                            transitions.Add(CreateTransition(
                                mainLane,
                                mainIdx,
                                afluente,
                                0,
                                TrafficTransitionKind.BranchExit,
                                dist,
                                dot));
                        }
                        else
                        {
                            rbIdx = RefineRoundaboutExitSampleIndex(
                                rbLane,
                                rbIdx,
                                afluenteStart.Position,
                                afluenteStart.ForwardXZ);

                            TrafficLaneSample rbSample = rbLane.Samples[rbIdx];
                            float dist = TrafficPoint3.Distance(rbSample.Position, afluenteStart.Position);
                            float dot = TrafficPoint3.DotXZ(rbSample.ForwardXZ, afluenteStart.ForwardXZ);

                            transitions.Add(CreateTransition(
                                rbLane,
                                rbIdx,
                                afluente,
                                0,
                                TrafficTransitionKind.RoundaboutExit,
                                dist,
                                dot));
                        }
                    }
                }

                // Extremo final del afluente: entrada hacia rotonda o hacia vía principal.
                if (!hasOutgoingAtEnd.Contains(afluente.LaneId))
                {
                    int lastIdx = afluente.Samples.Count - 1;
                    TrafficLaneSample afluenteEnd = afluente.Samples[lastIdx];

                    TrafficLaneDefinition rbLane = null;
                    int rbIdx = -1;
                    float rbDist = float.MaxValue;
                    bool hasRb = roundaboutLanes.Count > 0 && TryFindBestRoundaboutSample(
                        afluenteEnd.Position,
                        afluenteEnd.ForwardXZ,
                        isEntry: true,
                        roundaboutLanes,
                        out rbLane,
                        out rbIdx,
                        out rbDist,
                        out _);

                    TrafficLaneDefinition mainLane = null;
                    int mainIdx = -1;
                    float mainDist = float.MaxValue;
                    bool hasMain = mainRoadLanes.Count > 0 && TryFindBestMainRoadBranchSample(
                        afluenteEnd.Position,
                        afluenteEnd.ForwardXZ,
                        isBranchExit: false,
                        mainRoadLanes,
                        out mainLane,
                        out mainIdx,
                        out mainDist,
                        out _);

                    if (hasMain || hasRb)
                    {
                        bool chooseMain = ChooseMainRoadOverRoundabout(
                            hasMain,
                            hasRb,
                            mainLane,
                            mainIdx,
                            mainDist,
                            rbLane,
                            rbDist);

                        if (chooseMain)
                        {
                            mainIdx = RefineBranchEntrySampleIndex(
                                mainLane,
                                mainIdx,
                                afluenteEnd.Position,
                                afluenteEnd.ForwardXZ);

                            TrafficLaneSample mainSample = mainLane.Samples[mainIdx];
                            float dist = TrafficPoint3.Distance(afluenteEnd.Position, mainSample.Position);
                            float dot = TrafficPoint3.DotXZ(afluenteEnd.ForwardXZ, mainSample.ForwardXZ);

                            transitions.Add(CreateTransition(
                                afluente,
                                lastIdx,
                                mainLane,
                                mainIdx,
                                TrafficTransitionKind.BranchEntry,
                                dist,
                                dot));
                        }
                        else
                        {
                            rbIdx = RefineRoundaboutEntrySampleIndex(
                                rbLane,
                                rbIdx,
                                afluenteEnd.Position,
                                afluenteEnd.ForwardXZ);

                            TrafficLaneSample rbSample = rbLane.Samples[rbIdx];
                            float dist = TrafficPoint3.Distance(afluenteEnd.Position, rbSample.Position);
                            float dot = TrafficPoint3.DotXZ(afluenteEnd.ForwardXZ, rbSample.ForwardXZ);

                            transitions.Add(CreateTransition(
                                afluente,
                                lastIdx,
                                rbLane,
                                rbIdx,
                                TrafficTransitionKind.RoundaboutEntry,
                                dist,
                                dot));
                        }
                    }
                }
            }
        }

        private static bool ChooseMainRoadOverRoundabout(
            bool hasMain,
            bool hasRb,
            TrafficLaneDefinition mainLane,
            int mainIdx,
            float mainDist,
            TrafficLaneDefinition rbLane,
            float rbDist)
        {
            if (hasMain && !hasRb)
            {
                return true;
            }

            if (!hasMain)
            {
                return false;
            }

            TrafficLaneSample mainSample = mainLane.Samples[mainIdx];
            if (IsMainSampleNearRoundaboutEndpoint(
                    mainLane,
                    mainSample,
                    rbLane,
                    AfluenteArbitrationRoundaboutEndpointProximityMeters) &&
                rbDist <= 14.0f)
            {
                return false;
            }

            if (mainDist + AfluenteArbitrationMainBonusMeters < rbDist)
            {
                return true;
            }

            return mainDist <= rbDist;
        }

        private static void ConnectContiguousAfluentes(
            IReadOnlyList<TrafficLaneDefinition> afluenteLanes,
            IList<TrafficLaneTransition> transitions)
        {
            if (afluenteLanes.Count < 2)
            {
                return;
            }

            var hasOutgoingAtEnd = new HashSet<string>(StringComparer.Ordinal);
            var hasIncomingAtStart = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.Kind == TrafficTransitionKind.RoundaboutLoop)
                {
                    continue;
                }

                hasOutgoingAtEnd.Add(tr.FromLaneId);
                hasIncomingAtStart.Add(tr.ToLaneId);
            }

            for (int i = 0; i < afluenteLanes.Count; i++)
            {
                TrafficLaneDefinition laneA = afluenteLanes[i];
                if (laneA.Samples.Count == 0 || hasOutgoingAtEnd.Contains(laneA.LaneId))
                {
                    continue;
                }

                int lastIdxA = laneA.Samples.Count - 1;
                TrafficLaneSample lastA = laneA.Samples[lastIdxA];
                var candidatesByTrajectory = new Dictionary<string, List<RoadSuccessorCandidate>>(StringComparer.Ordinal);

                for (int j = 0; j < afluenteLanes.Count; j++)
                {
                    if (i == j) continue;
                    TrafficLaneDefinition laneB = afluenteLanes[j];
                    if (laneB.Samples.Count == 0 || hasIncomingAtStart.Contains(laneB.LaneId))
                    {
                        continue;
                    }

                    if (string.Equals(laneA.TrajectoryId, laneB.TrajectoryId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!ShouldConnectLanePair(laneA, laneB))
                    {
                        continue;
                    }

                    TrafficLaneSample firstB = laneB.Samples[0];
                    float dist = TrafficPoint3.Distance(lastA.Position, firstB.Position);
                    if (dist > MaxContiguousAfluenteDistanceMeters)
                    {
                        continue;
                    }

                    float dot = TrafficPoint3.DotXZ(lastA.ForwardXZ, firstB.ForwardXZ);
                    if (dot < MinContiguousAfluenteDotXZ)
                    {
                        continue;
                    }

                    float distXZ = TrafficPoint3.DistanceXZ(lastA.Position, firstB.Position);
                    if (distXZ > 1.0f)
                    {
                        TrafficPoint3 chordXZ = (firstB.Position - lastA.Position).NormalizedXZ();
                        if (TrafficPoint3.DotXZ(lastA.ForwardXZ, chordXZ) < 0.15f ||
                            TrafficPoint3.DotXZ(chordXZ, firstB.ForwardXZ) < 0.15f)
                        {
                            continue;
                        }
                    }

                    float clampedDot = Math.Max(-1f, Math.Min(1f, dot));
                    float score = distXZ + (1f - clampedDot) * 3.0f;
                    AddCandidateByTrajectory(
                        candidatesByTrajectory,
                        laneB.TrajectoryId,
                        new RoadSuccessorCandidate(laneB, dist, distXZ, dot, score, isSlightOverlap: false));
                }

                EmitBestRoadSuccessorTransitions(laneA, lastIdxA, lastA, candidatesByTrajectory, transitions);
            }
        }

        private static bool IsNearRoundaboutLane(
            TrafficPoint3 position,
            TrafficLaneDefinition rbLane,
            float maxDistanceMeters)
        {
            if (rbLane == null || rbLane.Samples.Count == 0)
            {
                return false;
            }

            IReadOnlyList<TrafficLaneSample> samples = rbLane.Samples;
            for (int s = 0; s < samples.Count; s++)
            {
                if (TrafficPoint3.Distance(position, samples[s].Position) <= maxDistanceMeters)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsMainSampleNearRoundaboutEndpoint(
            TrafficLaneDefinition mainLane,
            TrafficLaneSample mainSample,
            TrafficLaneDefinition rbLane,
            float endpointProximityMeters)
        {
            if (mainLane.Samples.Count == 0 || rbLane == null || rbLane.Samples.Count == 0)
            {
                return false;
            }

            if (mainSample.DistanceAlongLaneMeters <= endpointProximityMeters &&
                IsNearRoundaboutLane(mainLane.Samples[0].Position, rbLane, MaxRoundaboutConnectionDistanceMeters))
            {
                return true;
            }

            float distToEnd = mainLane.TotalLengthMeters - mainSample.DistanceAlongLaneMeters;
            if (distToEnd <= endpointProximityMeters &&
                IsNearRoundaboutLane(mainLane.Samples[mainLane.Samples.Count - 1].Position, rbLane, MaxRoundaboutConnectionDistanceMeters))
            {
                return true;
            }

            return false;
        }

        private static bool TryFindBestMainRoadBranchSample(
            TrafficPoint3 afluentePos,
            TrafficPoint3 afluenteForwardXZ,
            bool isBranchExit,
            IReadOnlyList<TrafficLaneDefinition> mainRoadLanes,
            out TrafficLaneDefinition bestLane,
            out int bestSampleIndex,
            out float bestDistance,
            out float bestDot)
        {
            bestLane = null;
            bestSampleIndex = -1;
            bestDistance = 0f;
            bestDot = 0f;
            float bestScore = float.MaxValue;

            for (int m = 0; m < mainRoadLanes.Count; m++)
            {
                TrafficLaneDefinition mainLane = mainRoadLanes[m];
                for (int s = 0; s < mainLane.Samples.Count; s++)
                {
                    TrafficLaneSample mainSample = mainLane.Samples[s];
                    float dist = TrafficPoint3.Distance(mainSample.Position, afluentePos);
                    if (dist > MaxBranchConnectionDistanceMeters)
                    {
                        continue;
                    }

                    float dot = isBranchExit
                        ? TrafficPoint3.DotXZ(mainSample.ForwardXZ, afluenteForwardXZ)
                        : TrafficPoint3.DotXZ(afluenteForwardXZ, mainSample.ForwardXZ);

                    if (dot < MinBranchAlignmentDotXZ)
                    {
                        continue;
                    }

                    TrafficPoint3 toAfluente = (afluentePos - mainSample.Position).NormalizedXZ();
                    float lateralSign = TrafficPoint3.DotXZ(toAfluente, mainSample.ForwardXZ.RightXZ());

                    // En calles _Comp, el sentido contrario circula por la izquierda: evitar cruzarlo.
                    if (mainLane.Spec.LayoutKind == TrafficRoadLayoutKind.Comp && lateralSign < -0.15f)
                    {
                        continue;
                    }

                    int expectedLaneIndex = lateralSign >= 0f
                        ? mainLane.TotalLanesInTrajectory - 1
                        : 0;
                    float lanePenalty = Math.Abs(mainLane.LaneIndex - expectedLaneIndex) * 1.5f;
                    float score = dist + lanePenalty;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestLane = mainLane;
                        bestSampleIndex = s;
                        bestDistance = dist;
                        bestDot = dot;
                    }
                }
            }

            return bestLane != null;
        }

        private static void ValidateConnectivityDiagnostics(
            IReadOnlyList<TrafficLaneDefinition> mainRoadLanes,
            IReadOnlyList<TrafficLaneDefinition> afluenteLanes,
            IReadOnlyList<TrafficLaneDefinition> roundaboutLanes,
            IReadOnlyList<TrafficLaneTransition> transitions,
            ICollection<TrafficValidationDiagnostic> diagnostics)
        {
            if (diagnostics == null)
            {
                return;
            }

            var hasIncoming = new HashSet<string>(StringComparer.Ordinal);
            var hasOutgoing = new HashSet<string>(StringComparer.Ordinal);
            var rbHasEntry = new HashSet<string>(StringComparer.Ordinal);
            var rbHasExit = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                if (tr.Kind != TrafficTransitionKind.RoundaboutLoop)
                {
                    hasOutgoing.Add(tr.FromLaneId);
                    hasIncoming.Add(tr.ToLaneId);
                }

                if (tr.Kind == TrafficTransitionKind.RoundaboutEntry)
                {
                    rbHasEntry.Add(tr.ToLaneId);
                }
                else if (tr.Kind == TrafficTransitionKind.RoundaboutExit)
                {
                    rbHasExit.Add(tr.FromLaneId);
                }
            }

            for (int i = 0; i < mainRoadLanes.Count; i++)
            {
                TrafficLaneDefinition lane = mainRoadLanes[i];
                if (!hasIncoming.Contains(lane.LaneId))
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_LANE_NO_INCOMING",
                        lane.TrajectoryId,
                        $"El carril '{lane.LaneId}' no tiene conexión entrante."));
                }

                if (!hasOutgoing.Contains(lane.LaneId))
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_LANE_NO_OUTGOING",
                        lane.TrajectoryId,
                        $"El carril '{lane.LaneId}' no tiene conexión saliente."));
                }
            }

            for (int i = 0; i < afluenteLanes.Count; i++)
            {
                TrafficLaneDefinition lane = afluenteLanes[i];
                if (!hasIncoming.Contains(lane.LaneId) && !hasOutgoing.Contains(lane.LaneId))
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_AFLUENTE_DISCONNECTED",
                        lane.TrajectoryId,
                        $"El afluente '{lane.LaneId}' no tiene ninguna conexión entrante ni saliente."));
                }
            }

            var rbTrajectories = new Dictionary<string, (bool hasEntry, bool hasExit)>(StringComparer.Ordinal);
            for (int i = 0; i < roundaboutLanes.Count; i++)
            {
                TrafficLaneDefinition rb = roundaboutLanes[i];
                if (!rbTrajectories.TryGetValue(rb.TrajectoryId, out (bool hasEntry, bool hasExit) state))
                {
                    state = (false, false);
                }

                if (rbHasEntry.Contains(rb.LaneId)) state.hasEntry = true;
                if (rbHasExit.Contains(rb.LaneId)) state.hasExit = true;
                rbTrajectories[rb.TrajectoryId] = state;
            }

            foreach (KeyValuePair<string, (bool hasEntry, bool hasExit)> kvp in rbTrajectories)
            {
                if (!kvp.Value.hasEntry)
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_ROUNDABOUT_NO_ENTRY",
                        kvp.Key,
                        $"La rotonda '{kvp.Key}' no tiene ninguna entrada conectada."));
                }

                if (!kvp.Value.hasExit)
                {
                    diagnostics.Add(new TrafficValidationDiagnostic(
                        TrafficDiagnosticSeverity.Warning,
                        "TRAFFIC_ROUNDABOUT_NO_EXIT",
                        kvp.Key,
                        $"La rotonda '{kvp.Key}' no tiene ninguna salida conectada."));
                }
            }
        }

        private static TrafficLaneTransition CreateTransition(
            TrafficLaneDefinition fromLane,
            int fromSampleIndex,
            TrafficLaneDefinition toLane,
            int toSampleIndex,
            TrafficTransitionKind kind,
            float distanceMeters,
            float alignmentDotXZ)
        {
            IReadOnlyList<TrafficLaneSample> connectorSamples = TrafficTransitionCurveBuilder.Build(
                fromLane.Samples[fromSampleIndex],
                toLane.Samples[toSampleIndex],
                kind,
                out float curveLengthMeters);

            return new TrafficLaneTransition(
                fromLane.LaneId,
                fromSampleIndex,
                toLane.LaneId,
                toSampleIndex,
                kind,
                distanceMeters,
                alignmentDotXZ,
                connectorSamples,
                curveLengthMeters);
        }

        private static int PullBackSampleIndex(
            TrafficLaneDefinition lane,
            int startIndex,
            float minBackMeters,
            float maxBackMeters)
        {
            float baseDist = lane.Samples[startIndex].DistanceAlongLaneMeters;
            int bestIdx = startIndex;

            for (int idx = startIndex - 1; idx >= 0; idx--)
            {
                float backDist = baseDist - lane.Samples[idx].DistanceAlongLaneMeters;
                if (backDist > maxBackMeters)
                {
                    break;
                }

                bestIdx = idx;
                if (backDist >= minBackMeters)
                {
                    break;
                }
            }

            return bestIdx;
        }

        private static int AdvanceSampleIndex(
            TrafficLaneDefinition lane,
            int startIndex,
            float minForwardMeters,
            float maxForwardMeters)
        {
            float baseDist = lane.Samples[startIndex].DistanceAlongLaneMeters;
            int bestIdx = startIndex;

            for (int idx = startIndex + 1; idx < lane.Samples.Count; idx++)
            {
                float fwdDist = lane.Samples[idx].DistanceAlongLaneMeters - baseDist;
                if (fwdDist > maxForwardMeters)
                {
                    break;
                }

                bestIdx = idx;
                if (fwdDist >= minForwardMeters)
                {
                    break;
                }
            }

            return bestIdx;
        }

        private static int RefineBranchExitSampleIndex(
            TrafficLaneDefinition mainLane,
            int startIndex,
            TrafficPoint3 afluenteStartPos,
            TrafficPoint3 afluenteStartForwardXZ,
            IEnumerable<TrafficLaneTransition> existingTransitions = null)
        {
            int minAllowedFromIndex = 0;
            if (existingTransitions != null && mainLane.Samples.Count >= 2)
            {
                int maxIncomingToSampleIndex = -1;
                foreach (TrafficLaneTransition tr in existingTransitions)
                {
                    if (tr.Kind != TrafficTransitionKind.RoundaboutLoop &&
                        string.Equals(tr.ToLaneId, mainLane.LaneId, StringComparison.Ordinal) &&
                        tr.ToSampleIndex > maxIncomingToSampleIndex)
                    {
                        maxIncomingToSampleIndex = tr.ToSampleIndex;
                    }
                }

                if (maxIncomingToSampleIndex >= 0)
                {
                    minAllowedFromIndex = Math.Min(maxIncomingToSampleIndex + 1, mainLane.Samples.Count - 2);
                }
            }

            float baseDist = mainLane.Samples[startIndex].DistanceAlongLaneMeters;
            int bestIdx = Math.Min(Math.Max(startIndex, minAllowedFromIndex), mainLane.Samples.Count - 1);
            float bestScore = float.MaxValue;
            TrafficPoint3 trendBackRayDir = (-afluenteStartForwardXZ).NormalizedXZ();

            for (int idx = startIndex - 1; idx >= minAllowedFromIndex; idx--)
            {
                float backDist = baseDist - mainLane.Samples[idx].DistanceAlongLaneMeters;
                if (backDist > 12.0f)
                {
                    break;
                }

                if (backDist < 5.0f)
                {
                    continue;
                }

                TrafficLaneSample candidate = mainLane.Samples[idx];
                TrafficPoint3 chordXZ = (afluenteStartPos - candidate.Position).NormalizedXZ();
                float chordDot = TrafficPoint3.DotXZ(candidate.ForwardXZ, chordXZ);
                if (chordDot < 0.15f)
                {
                    continue;
                }

                float rayPerpDist = DistanceToRayXZ(afluenteStartPos, trendBackRayDir, candidate.Position);
                float score = rayPerpDist + (1f - chordDot) * 4.0f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = idx;
                }
            }

            return bestIdx;
        }

        private static int RefineBranchEntrySampleIndex(
            TrafficLaneDefinition mainLane,
            int startIndex,
            TrafficPoint3 afluenteEndPos,
            TrafficPoint3 afluenteEndForwardXZ)
        {
            float baseDist = mainLane.Samples[startIndex].DistanceAlongLaneMeters;
            int bestIdx = startIndex;
            float bestScore = float.MaxValue;
            TrafficPoint3 trendFwdRayDir = afluenteEndForwardXZ.NormalizedXZ();

            for (int idx = startIndex + 1; idx < mainLane.Samples.Count; idx++)
            {
                float fwdDist = mainLane.Samples[idx].DistanceAlongLaneMeters - baseDist;
                if (fwdDist > 12.0f)
                {
                    break;
                }

                if (fwdDist < 5.0f)
                {
                    continue;
                }

                TrafficLaneSample candidate = mainLane.Samples[idx];
                TrafficPoint3 chordXZ = (candidate.Position - afluenteEndPos).NormalizedXZ();
                float chordDot = TrafficPoint3.DotXZ(chordXZ, candidate.ForwardXZ);
                if (chordDot < 0.15f)
                {
                    continue;
                }

                float rayPerpDist = DistanceToRayXZ(afluenteEndPos, trendFwdRayDir, candidate.Position);
                float score = rayPerpDist + (1f - chordDot) * 4.0f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = idx;
                }
            }

            return bestIdx;
        }

        private static int RefineRoundaboutEntrySampleIndex(
            TrafficLaneDefinition rbLane,
            int startIndex,
            TrafficPoint3 roadEndPos,
            TrafficPoint3 roadEndForwardXZ)
        {
            int count = rbLane.Samples.Count;
            if (count < 3)
            {
                return startIndex;
            }

            float maxArc = Math.Min(MaxRoundaboutRefineArcMeters, rbLane.TotalLengthMeters * MaxRoundaboutRefinePerimeterRatio);
            if (maxArc < 2.0f)
            {
                return startIndex;
            }

            float arc = 0f;
            TrafficPoint3 prevPos = rbLane.Samples[startIndex].Position;
            int bestIdx = startIndex;
            float bestScore = float.MaxValue;
            TrafficPoint3 entryRayDir = roadEndForwardXZ.NormalizedXZ();

            for (int step = 1; step < count; step++)
            {
                int idx = (startIndex + step) % count;
                TrafficLaneSample candidate = rbLane.Samples[idx];
                arc += TrafficPoint3.Distance(prevPos, candidate.Position);
                prevPos = candidate.Position;

                if (arc > maxArc)
                {
                    break;
                }

                if (arc < 2.0f)
                {
                    continue;
                }

                TrafficPoint3 chordXZ = (candidate.Position - roadEndPos).NormalizedXZ();
                float roadDot = TrafficPoint3.DotXZ(roadEndForwardXZ, chordXZ);
                float rbDot = TrafficPoint3.DotXZ(chordXZ, candidate.ForwardXZ);
                if (roadDot >= 0.25f && rbDot >= 0.25f)
                {
                    float rayPerpDist = DistanceToRayXZ(roadEndPos, entryRayDir, candidate.Position);
                    float score = rayPerpDist + (2.0f - roadDot - rbDot) * 3.0f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIdx = idx;
                    }
                }
            }

            return bestIdx;
        }

        private static int RefineRoundaboutExitSampleIndex(
            TrafficLaneDefinition rbLane,
            int startIndex,
            TrafficPoint3 roadStartPos,
            TrafficPoint3 roadStartForwardXZ)
        {
            int count = rbLane.Samples.Count;
            if (count < 3)
            {
                return startIndex;
            }

            float maxArc = Math.Min(MaxRoundaboutRefineArcMeters, rbLane.TotalLengthMeters * MaxRoundaboutRefinePerimeterRatio);
            if (maxArc < 2.0f)
            {
                return startIndex;
            }

            float arc = 0f;
            TrafficPoint3 prevPos = rbLane.Samples[startIndex].Position;
            int bestIdx = startIndex;
            float bestScore = float.MaxValue;
            TrafficPoint3 exitBackRayDir = (-roadStartForwardXZ).NormalizedXZ();

            for (int step = 1; step < count; step++)
            {
                int idx = (startIndex - step + count) % count;
                TrafficLaneSample candidate = rbLane.Samples[idx];
                arc += TrafficPoint3.Distance(prevPos, candidate.Position);
                prevPos = candidate.Position;

                if (arc > maxArc)
                {
                    break;
                }

                if (arc < 2.0f)
                {
                    continue;
                }

                TrafficPoint3 chordXZ = (roadStartPos - candidate.Position).NormalizedXZ();
                float rbDot = TrafficPoint3.DotXZ(candidate.ForwardXZ, chordXZ);
                float roadDot = TrafficPoint3.DotXZ(chordXZ, roadStartForwardXZ);
                if (rbDot >= 0.25f && roadDot >= 0.25f)
                {
                    float rayPerpDist = DistanceToRayXZ(roadStartPos, exitBackRayDir, candidate.Position);
                    float score = rayPerpDist + (2.0f - rbDot - roadDot) * 3.0f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIdx = idx;
                    }
                }
            }

            return bestIdx;
        }

        private static float DistanceToRayXZ(
            TrafficPoint3 rayOrigin,
            TrafficPoint3 rayDirXZ,
            TrafficPoint3 point)
        {
            if (rayDirXZ.LengthXZ <= 1e-6f)
            {
                return TrafficPoint3.DistanceXZ(rayOrigin, point);
            }

            TrafficPoint3 toPoint = point - rayOrigin;
            float proj = Math.Max(0f, TrafficPoint3.DotXZ(toPoint, rayDirXZ));
            float closestX = rayOrigin.X + rayDirXZ.X * proj;
            float closestZ = rayOrigin.Z + rayDirXZ.Z * proj;
            float dx = point.X - closestX;
            float dz = point.Z - closestZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
