using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Pose instantánea sobre la trayectoria (centro de carril, tangente XZ y altura de superficie).
    /// </summary>
    public readonly struct TrafficPoseSample
    {
        public TrafficPoint3 PathCenterPoint { get; }
        public TrafficPoint3 PathForwardXZ { get; }
        public float TargetSurfaceY { get; }

        public TrafficPoseSample(TrafficPoint3 pathCenterPoint, TrafficPoint3 pathForwardXZ, float targetSurfaceY)
        {
            PathCenterPoint = pathCenterPoint;
            TrafficPoint3 normFwd = pathForwardXZ.NormalizedXZ();
            PathForwardXZ = normFwd.LengthSquared > 1e-6f ? normFwd : new TrafficPoint3(0f, 0f, 1f);
            TargetSurfaceY = targetSurfaceY;
        }
    }

    /// <summary>
    /// Pose autoritativa de dos ejes sobre la cadena vial para seguimiento cinemático sin derivas.
    /// </summary>
    public readonly struct TrafficTwoAxlePose
    {
        public TrafficPoint3 RearAxlePoint { get; }
        public TrafficPoint3 FrontAxlePoint { get; }
        public TrafficPoint3 CenterPoint { get; }
        public TrafficPoint3 ForwardXZ { get; }
        public float PitchDegrees { get; }
        public float PreviewSteerAngleDegrees { get; }
        public float LaneWidthMeters { get; }

        public TrafficTwoAxlePose(
            TrafficPoint3 rearAxlePoint,
            TrafficPoint3 frontAxlePoint,
            TrafficPoint3 centerPoint,
            TrafficPoint3 forwardXZ,
            float pitchDegrees,
            float previewSteerAngleDegrees,
            float laneWidthMeters)
        {
            RearAxlePoint = rearAxlePoint;
            FrontAxlePoint = frontAxlePoint;
            CenterPoint = centerPoint;
            TrafficPoint3 normFwd = forwardXZ.NormalizedXZ();
            ForwardXZ = normFwd.LengthSquared > 1e-6f ? normFwd : new TrafficPoint3(0f, 0f, 1f);
            PitchDegrees = pitchDegrees;
            PreviewSteerAngleDegrees = previewSteerAngleDegrees;
            LaneWidthMeters = laneWidthMeters > 0.1f ? laneWidthMeters : 3.5f;
        }
    }

    /// <summary>
    /// Evaluador geométrico y topológico puro sobre un <see cref="TrafficNetworkGraph"/>.
    /// Pre-indexa carriles hermanos por trayectoria y distancias acumuladas de conectores.
    /// </summary>
    public sealed class TrafficPathEvaluator
    {
        private const float KmhToMps = 1f / 3.6f;
        private const int MaxLookaheadHops = 4;

        private readonly TrafficNetworkGraph _graph;
        private readonly Dictionary<string, TrafficLaneDefinition[]> _lanesByTrajectory;
        private readonly Dictionary<TrafficLaneTransition, float[]> _transitionCumulativeDistances;
        private readonly Dictionary<TrafficLaneTransition, float> _transitionTotalLengths;

        public TrafficNetworkGraph Graph => _graph;

        public TrafficPathEvaluator(TrafficNetworkGraph graph)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));

            var grouped = new Dictionary<string, List<TrafficLaneDefinition>>(StringComparer.Ordinal);
            IReadOnlyList<TrafficLaneDefinition> allLanes = _graph.Lanes;
            for (int i = 0; i < allLanes.Count; i++)
            {
                TrafficLaneDefinition lane = allLanes[i];
                if (!grouped.TryGetValue(lane.TrajectoryId, out List<TrafficLaneDefinition> list))
                {
                    list = new List<TrafficLaneDefinition>(lane.TotalLanesInTrajectory);
                    grouped[lane.TrajectoryId] = list;
                }
                list.Add(lane);
            }

            _lanesByTrajectory = new Dictionary<string, TrafficLaneDefinition[]>(grouped.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<TrafficLaneDefinition>> kvp in grouped)
            {
                kvp.Value.Sort((a, b) => a.LaneIndex.CompareTo(b.LaneIndex));
                _lanesByTrajectory[kvp.Key] = kvp.Value.ToArray();
            }

            IReadOnlyList<TrafficLaneTransition> transitions = _graph.Transitions;
            _transitionCumulativeDistances = new Dictionary<TrafficLaneTransition, float[]>(transitions.Count);
            _transitionTotalLengths = new Dictionary<TrafficLaneTransition, float>(transitions.Count);

            for (int i = 0; i < transitions.Count; i++)
            {
                TrafficLaneTransition tr = transitions[i];
                IReadOnlyList<TrafficLaneSample> conn = tr.ConnectorSamples;
                if (conn != null && conn.Count >= 2)
                {
                    float[] cum = new float[conn.Count];
                    cum[0] = 0f;
                    float total = 0f;
                    for (int s = 1; s < conn.Count; s++)
                    {
                        total += TrafficPoint3.Distance(conn[s - 1].Position, conn[s].Position);
                        cum[s] = total;
                    }
                    _transitionCumulativeDistances[tr] = cum;
                    _transitionTotalLengths[tr] = tr.CurveLengthMeters > 0.01f ? tr.CurveLengthMeters : total;
                }
                else
                {
                    float fallbackLen = ComputeFallbackTransitionLength(tr);
                    _transitionCumulativeDistances[tr] = Array.Empty<float>();
                    _transitionTotalLengths[tr] = tr.CurveLengthMeters > 0.01f ? tr.CurveLengthMeters : fallbackLen;
                }
            }
        }

        public bool IsLaneNavigable(string laneId)
        {
            if (!_graph.TryGetLane(laneId, out TrafficLaneDefinition lane))
            {
                return false;
            }

            if (lane.Samples.Count < 2)
            {
                return false;
            }

            return _graph.GetLaneRole(laneId) != TrafficLaneRole.AfluenteDisconnected;
        }

        public bool TryGetLane(string laneId, out TrafficLaneDefinition lane)
        {
            return _graph.TryGetLane(laneId, out lane);
        }

        public bool TryGetAdjacentLane(string laneId, int laneIndexDelta, out TrafficLaneDefinition adjacentLane)
        {
            adjacentLane = null;
            if (laneIndexDelta == 0 || !_graph.TryGetLane(laneId, out TrafficLaneDefinition lane))
            {
                return false;
            }

            if (!_lanesByTrajectory.TryGetValue(lane.TrajectoryId, out TrafficLaneDefinition[] siblings))
            {
                return false;
            }

            int targetIndex = lane.LaneIndex + laneIndexDelta;
            for (int i = 0; i < siblings.Length; i++)
            {
                if (siblings[i].LaneIndex == targetIndex && siblings[i].Samples.Count >= 2)
                {
                    adjacentLane = siblings[i];
                    return true;
                }
            }

            return false;
        }

        public IReadOnlyList<TrafficLaneDefinition> GetTrajectoryLanes(string trajectoryId)
        {
            if (!string.IsNullOrEmpty(trajectoryId) && _lanesByTrajectory.TryGetValue(trajectoryId, out TrafficLaneDefinition[] lanes))
            {
                return lanes;
            }

            return Array.Empty<TrafficLaneDefinition>();
        }

        public bool TryDetectExclusiveBifurcationAhead(
            TrafficLaneDefinition currentLane,
            float remainingMeters,
            out TrafficLaneDefinition siblingLane,
            out TrafficLaneRole currentExitRole,
            out TrafficLaneRole siblingExitRole,
            float maxRangeMeters = 80f)
        {
            siblingLane = null;
            currentExitRole = TrafficLaneRole.MainRoad;
            siblingExitRole = TrafficLaneRole.MainRoad;

            if (currentLane == null ||
                currentLane.IsClosedLoop ||
                remainingMeters < 0f ||
                remainingMeters > maxRangeMeters ||
                _graph.GetLaneRole(currentLane.LaneId) != TrafficLaneRole.MainRoad)
            {
                return false;
            }

            if (!_lanesByTrajectory.TryGetValue(currentLane.TrajectoryId, out TrafficLaneDefinition[] siblings) ||
                siblings.Length < 2)
            {
                return false;
            }

            if (!TryGetExclusiveExitRole(currentLane, out currentExitRole))
            {
                return false;
            }

            for (int delta = -1; delta <= 1; delta += 2)
            {
                if (!TryGetAdjacentLane(currentLane.LaneId, delta, out TrafficLaneDefinition candidate))
                {
                    continue;
                }

                if (TryGetExclusiveExitRole(candidate, out TrafficLaneRole candExitRole) &&
                    candExitRole != currentExitRole)
                {
                    siblingLane = candidate;
                    siblingExitRole = candExitRole;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetExclusiveExitRole(TrafficLaneDefinition lane, out TrafficLaneRole exitRole)
        {
            exitRole = TrafficLaneRole.MainRoad;
            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(lane.LaneId);
            bool found = false;

            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (tr.Kind == TrafficTransitionKind.RoundaboutLoop || !IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                TrafficLaneRole role = _graph.GetLaneRole(tr.ToLaneId);
                if (!found)
                {
                    exitRole = role;
                    found = true;
                }
                else if (role != exitRole)
                {
                    return false;
                }
            }

            return found;
        }

        public float GetTransitionLengthMeters(TrafficLaneTransition transition)
        {
            if (transition == null)
            {
                return 0f;
            }

            if (_transitionTotalLengths.TryGetValue(transition, out float len))
            {
                return len;
            }

            return transition.CurveLengthMeters > 0.01f ? transition.CurveLengthMeters : ComputeFallbackTransitionLength(transition);
        }

        public TrafficLaneSample SampleLaneAtDistance(TrafficLaneDefinition lane, float distanceMeters)
        {
            if (lane == null || lane.Samples.Count == 0)
            {
                return default;
            }

            IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
            int count = samples.Count;
            if (count == 1)
            {
                return samples[0];
            }

            float totalLen = lane.TotalLengthMeters;
            if (totalLen <= 1e-4f)
            {
                return samples[0];
            }

            float d = distanceMeters;
            if (lane.IsClosedLoop)
            {
                d = WrapDistance(d, totalLen);
            }
            else
            {
                if (d <= 0f) return samples[0];
                if (d >= totalLen) return samples[count - 1];
            }

            // Búsqueda binaria sobre DistanceAlongLaneMeters
            int lo = 0;
            int hi = count - 1;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo + 1) >> 1);
                if (samples[mid].DistanceAlongLaneMeters <= d)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            TrafficLaneSample a = samples[lo];
            if (lo < count - 1)
            {
                TrafficLaneSample b = samples[lo + 1];
                float segLen = b.DistanceAlongLaneMeters - a.DistanceAlongLaneMeters;
                float t = segLen > 1e-5f ? (d - a.DistanceAlongLaneMeters) / segLen : 0f;
                return InterpolateSample(a, b, t, d);
            }

            if (lane.IsClosedLoop)
            {
                TrafficLaneSample b = samples[0];
                float segLen = totalLen - a.DistanceAlongLaneMeters;
                float t = segLen > 1e-5f ? (d - a.DistanceAlongLaneMeters) / segLen : 0f;
                return InterpolateSample(a, b, t, d);
            }

            return samples[count - 1];
        }

        public TrafficLaneSample SampleTransitionAtDistance(TrafficLaneTransition transition, float distanceMeters)
        {
            if (transition == null)
            {
                return default;
            }

            IReadOnlyList<TrafficLaneSample> conn = transition.ConnectorSamples;
            float totalLen = GetTransitionLengthMeters(transition);

            if (conn != null && conn.Count >= 2 && _transitionCumulativeDistances.TryGetValue(transition, out float[] cum) && cum.Length == conn.Count)
            {
                float cumTotal = cum[cum.Length - 1];
                if (cumTotal <= 1e-4f)
                {
                    return conn[0];
                }

                float scaledDist = totalLen > 1e-4f
                    ? Clamp(distanceMeters, 0f, totalLen) * (cumTotal / totalLen)
                    : Clamp(distanceMeters, 0f, cumTotal);

                int lo = 0;
                int hi = cum.Length - 1;
                while (lo < hi)
                {
                    int mid = lo + ((hi - lo + 1) >> 1);
                    if (cum[mid] <= scaledDist)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }

                if (lo >= cum.Length - 1)
                {
                    return conn[conn.Count - 1];
                }

                float segLen = cum[lo + 1] - cum[lo];
                float t = segLen > 1e-5f ? (scaledDist - cum[lo]) / segLen : 0f;
                return InterpolateSample(conn[lo], conn[lo + 1], t, distanceMeters);
            }

            // Fallback lineal entre FromSample y ToSample
            if (_graph.TryGetLane(transition.FromLaneId, out TrafficLaneDefinition fromLane) &&
                _graph.TryGetLane(transition.ToLaneId, out TrafficLaneDefinition toLane) &&
                fromLane.Samples.Count > 0 && toLane.Samples.Count > 0)
            {
                int fromIdx = ClampInt(transition.FromSampleIndex, 0, fromLane.Samples.Count - 1);
                int toIdx = ClampInt(transition.ToSampleIndex, 0, toLane.Samples.Count - 1);
                TrafficLaneSample a = fromLane.Samples[fromIdx];
                TrafficLaneSample b = toLane.Samples[toIdx];
                float t = totalLen > 1e-4f ? Clamp(distanceMeters / totalLen, 0f, 1f) : 1f;
                return InterpolateSample(a, b, t, distanceMeters);
            }

            return default;
        }

        public TrafficLaneSample SampleLookahead(TrafficVehicleState state, float lookaheadMeters)
        {
            return SampleLookaheadInternal(state, lookaheadMeters, out _);
        }

        public TrafficPoseSample SampleCurrentPose(TrafficVehicleState state)
        {
            if (state == null)
            {
                return new TrafficPoseSample(TrafficPoint3.Zero, new TrafficPoint3(0f, 0f, 1f), 0f);
            }

            TrafficLaneSample currentSample = SampleLookahead(state, 0f);
            TrafficPoint3 centerPoint = currentSample.Position;
            TrafficPoint3 forwardXZ = currentSample.ForwardXZ.NormalizedXZ();
            if (forwardXZ.LengthSquared <= 1e-6f)
            {
                forwardXZ = state.ForwardXZ;
            }

            if (state.Mode == TrafficAgentMode.ChangingLane &&
                _graph.TryGetLane(state.LaneChangeFromLaneId, out TrafficLaneDefinition fromLane) &&
                fromLane.Samples.Count >= 2 &&
                TryProjectPointToLane(fromLane, currentSample.Position, out float fromDist, out _, out _))
            {
                TrafficLaneSample fromSample = SampleLaneAtDistance(fromLane, fromDist);
                float t = Clamp(state.LaneChangeProgress, 0f, 1f);
                float hermite = t * t * (3f - 2f * t);
                centerPoint = TrafficPoint3.Lerp(fromSample.Position, currentSample.Position, hermite);
                TrafficPoint3 blendedFwd = TrafficPoint3.Lerp(fromSample.ForwardXZ, forwardXZ, hermite).NormalizedXZ();
                if (blendedFwd.LengthSquared > 1e-6f)
                {
                    forwardXZ = blendedFwd;
                }
            }

            return new TrafficPoseSample(centerPoint, forwardXZ, centerPoint.Y);
        }

        public float EvaluateRoadPitchDegrees(TrafficVehicleState state, float halfWheelbaseMeters = 1.34f)
        {
            if (state == null || halfWheelbaseMeters <= 0.1f)
            {
                return 0f;
            }

            TrafficLaneSample front = SampleSignedOffset(state, halfWheelbaseMeters);
            TrafficLaneSample rear = SampleSignedOffset(state, -halfWheelbaseMeters);
            float dy = front.Position.Y - rear.Position.Y;
            float pitchDeg = -(float)(Math.Atan2(dy, 2f * halfWheelbaseMeters) * (180.0 / Math.PI));
            return Clamp(pitchDeg, -18f, 18f);
        }

        public TrafficTwoAxlePose EvaluateTwoAxlePose(
            TrafficVehicleState state,
            float wheelbaseMeters,
            float lateralOffsetMeters,
            float boundarySmoothingMeters,
            float laneChangeDurationSeconds = 1.6f)
        {
            if (state == null)
            {
                var fwd = new TrafficPoint3(0f, 0f, 1f);
                return new TrafficTwoAxlePose(
                    TrafficPoint3.Zero,
                    fwd * 2.68f,
                    fwd * 1.34f,
                    fwd,
                    0f,
                    0f,
                    3.5f);
            }

            float halfWb = Math.Max(0.25f, wheelbaseMeters * 0.5f);
            float boundarySmoothWeight = boundarySmoothingMeters > 0.01f
                ? ComputeBoundarySmoothWeight(state, boundarySmoothingMeters)
                : 0f;

            TrafficLaneSample centerSample = SampleSignedOffset(state, 0f);
            float laneWidth = centerSample.LaneWidthMeters > 0.1f ? centerSample.LaneWidthMeters : 3.5f;
            float maxLat = Math.Max(0f, laneWidth * 0.5f - 0.90f - 0.10f);
            float clampedLat = Clamp(lateralOffsetMeters, -maxLat, maxLat);

            TrafficPoint3 rearAxle;
            TrafficPoint3 frontAxle;

            if (state.Mode == TrafficAgentMode.ChangingLane &&
                _graph.TryGetLane(state.LaneChangeFromLaneId, out TrafficLaneDefinition fromLane) &&
                fromLane.Samples.Count >= 2 &&
                _graph.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition targetLane) &&
                targetLane.Samples.Count >= 2)
            {
                float t = Clamp(state.LaneChangeProgress, 0f, 1f);
                float effectiveDuration = laneChangeDurationSeconds > 0.1f ? laneChangeDurationSeconds : 1.6f;
                float laneChangeLengthMeters = Math.Max(wheelbaseMeters * 2.2f, Math.Max(state.CurrentSpeedMps, 4.5f) * effectiveDuration);
                float halfAxleDeltaT = Clamp((wheelbaseMeters * 0.5f) / laneChangeLengthMeters, 0.05f, 0.25f);
                float tRear = Clamp(t - halfAxleDeltaT, 0f, 1f);
                float tFront = Clamp(t + halfAxleDeltaT, 0f, 1f);
                float hermiteRear = tRear * tRear * (3f - 2f * tRear);
                float hermiteFront = tFront * tFront * (3f - 2f * tFront);

                float fromCenterDist = state.DistanceAlongLaneMeters;
                if (TryProjectPointToLane(fromLane, centerSample.Position, out float projFrom, out _, out _))
                {
                    fromCenterDist = projFrom;
                }

                float toCenterDist = fromCenterDist;
                if (TryProjectPointToLane(targetLane, centerSample.Position, out float projTo, out _, out _))
                {
                    toCenterDist = projTo;
                }

                TrafficLaneSample fromRear = SampleLaneAtDistance(fromLane, fromCenterDist - halfWb);
                TrafficLaneSample fromFront = SampleLaneAtDistance(fromLane, fromCenterDist + halfWb);
                TrafficLaneSample toRear = SampleLaneAtDistance(targetLane, toCenterDist - halfWb);
                TrafficLaneSample toFront = SampleLaneAtDistance(targetLane, toCenterDist + halfWb);

                TrafficPoint3 fromRearPt = fromRear.Position + fromRear.ForwardXZ.RightXZ() * clampedLat;
                TrafficPoint3 fromFrontPt = fromFront.Position + fromFront.ForwardXZ.RightXZ() * clampedLat;
                TrafficPoint3 toRearPt = toRear.Position + toRear.ForwardXZ.RightXZ() * clampedLat;
                TrafficPoint3 toFrontPt = toFront.Position + toFront.ForwardXZ.RightXZ() * clampedLat;

                rearAxle = TrafficPoint3.Lerp(fromRearPt, toRearPt, hermiteRear);
                frontAxle = TrafficPoint3.Lerp(fromFrontPt, toFrontPt, hermiteFront);
                laneWidth = toRear.LaneWidthMeters > 0.1f ? toRear.LaneWidthMeters : laneWidth;
            }
            else
            {
                TrafficLaneSample rearSample = SampleAxleWithBoundarySmoothing(state, -halfWb, boundarySmoothWeight);
                TrafficLaneSample frontSample = SampleAxleWithBoundarySmoothing(state, halfWb, boundarySmoothWeight);

                TrafficPoint3 rearRight = rearSample.ForwardXZ.NormalizedXZ().RightXZ();
                TrafficPoint3 frontRight = frontSample.ForwardXZ.NormalizedXZ().RightXZ();

                rearAxle = rearSample.Position + rearRight * clampedLat;
                frontAxle = frontSample.Position + frontRight * clampedLat;
            }

            TrafficPoint3 axleDelta = frontAxle - rearAxle;
            TrafficPoint3 forwardXZ = axleDelta.LengthXZ > 1e-5f
                ? axleDelta.NormalizedXZ()
                : centerSample.ForwardXZ.NormalizedXZ();
            if (forwardXZ.LengthSquared <= 1e-6f)
            {
                forwardXZ = state.ForwardXZ.LengthSquared > 1e-6f ? state.ForwardXZ.NormalizedXZ() : new TrafficPoint3(0f, 0f, 1f);
            }

            TrafficPoint3 centerPoint = TrafficPoint3.Lerp(rearAxle, frontAxle, 0.5f);
            float dy = frontAxle.Y - rearAxle.Y;
            float pitchDeg = Clamp(-(float)(Math.Atan2(dy, 2f * halfWb) * (180.0 / Math.PI)), -18f, 18f);

            TrafficLaneSample previewSample = SampleLookahead(state, 3.5f);
            TrafficPoint3 previewFwd = previewSample.ForwardXZ.NormalizedXZ();
            float previewSteerDeg = 0f;
            if (previewFwd.LengthSquared > 1e-6f)
            {
                float dot = Clamp(TrafficPoint3.DotXZ(forwardXZ, previewFwd), -1f, 1f);
                float cross = TrafficPoint3.CrossXZ(forwardXZ, previewFwd);
                previewSteerDeg = (float)(Math.Atan2(-cross, dot) * (180.0 / Math.PI));
            }

            return new TrafficTwoAxlePose(
                rearAxle,
                frontAxle,
                centerPoint,
                forwardXZ,
                pitchDeg,
                previewSteerDeg,
                laneWidth);
        }

        public void SyncVehicleProgressToWorldPosition(TrafficVehicleState state, TrafficPoint3 worldPos)
        {
            if (state == null)
            {
                return;
            }

            if (state.ActiveTransition != null)
            {
                float trLen = GetTransitionLengthMeters(state.ActiveTransition);
                if (TryProjectPointToTransition(state.ActiveTransition, worldPos, out float projTrDist))
                {
                    float delta = Clamp(projTrDist - state.DistanceAlongTransitionMeters, -0.15f, 4.0f);
                    state.DistanceAlongTransitionMeters = Clamp(state.DistanceAlongTransitionMeters + delta, 0f, trLen);
                }
                return;
            }

            if (string.IsNullOrEmpty(state.CurrentLaneId) ||
                !_graph.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition lane) ||
                lane.Samples.Count < 2)
            {
                return;
            }

            if (!TryProjectPointToLane(lane, worldPos, out float projDist, out _, out _))
            {
                return;
            }

            if (lane.IsClosedLoop && lane.TotalLengthMeters > 1e-3f)
            {
                float totalLen = lane.TotalLengthMeters;
                float signedDelta = projDist - state.DistanceAlongLaneMeters;
                if (signedDelta > totalLen * 0.5f) signedDelta -= totalLen;
                else if (signedDelta < -totalLen * 0.5f) signedDelta += totalLen;

                signedDelta = Clamp(signedDelta, -0.15f, 4.0f);
                state.DistanceAlongLaneMeters = WrapDistance(state.DistanceAlongLaneMeters + signedDelta, totalLen);
            }
            else
            {
                float delta = Clamp(projDist - state.DistanceAlongLaneMeters, -0.15f, 4.0f);
                state.DistanceAlongLaneMeters = Clamp(state.DistanceAlongLaneMeters + delta, 0f, lane.TotalLengthMeters);
            }
        }

        private TrafficLaneSample SampleLookaheadInternal(TrafficVehicleState state, float lookaheadMeters, out bool isRoundaboutContext)
        {
            isRoundaboutContext = false;
            if (state == null)
            {
                return default;
            }

            float remaining = lookaheadMeters < 0f ? 0f : lookaheadMeters;

            // Si está en una transición activa
            if (state.ActiveTransition != null)
            {
                float trLen = GetTransitionLengthMeters(state.ActiveTransition);
                float trDist = state.DistanceAlongTransitionMeters + remaining;
                bool trRoundabout = IsRoundaboutTransition(state.ActiveTransition);
                if (trDist <= trLen)
                {
                    isRoundaboutContext = trRoundabout;
                    return SampleTransitionAtDistance(state.ActiveTransition, trDist);
                }

                remaining = trDist - trLen;
                if (!_graph.TryGetLane(state.ActiveTransition.ToLaneId, out TrafficLaneDefinition toLane) || toLane.Samples.Count == 0)
                {
                    isRoundaboutContext = trRoundabout;
                    return SampleTransitionAtDistance(state.ActiveTransition, trLen);
                }

                int toIdx = ClampInt(state.ActiveTransition.ToSampleIndex, 0, toLane.Samples.Count - 1);
                float startDist = toLane.Samples[toIdx].DistanceAlongLaneMeters;
                return SampleForwardFromLane(toLane, startDist, remaining, null, state.PendingRoundaboutExitTransition, 1, out isRoundaboutContext);
            }

            if (!_graph.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane) || currentLane.Samples.Count == 0)
            {
                return default;
            }

            // Si está cambiando de carril, el lookahead se evalúa sobre el carril destino
            if (state.Mode == TrafficAgentMode.ChangingLane &&
                !string.IsNullOrEmpty(state.LaneChangeTargetLaneId) &&
                _graph.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition targetLane) &&
                targetLane.Samples.Count >= 2)
            {
                float targetDist = state.DistanceAlongLaneMeters;
                if (TryProjectPointToLane(targetLane, state.Position, out float projDist, out _, out _))
                {
                    targetDist = projDist;
                }

                return SampleForwardFromLane(
                    targetLane,
                    targetDist,
                    remaining,
                    state.PlannedTransition,
                    state.PendingRoundaboutExitTransition,
                    0,
                    out isRoundaboutContext);
            }

            return SampleForwardFromLane(
                currentLane,
                state.DistanceAlongLaneMeters,
                remaining,
                state.PlannedTransition,
                state.PendingRoundaboutExitTransition,
                0,
                out isRoundaboutContext);
        }

        private TrafficLaneSample SampleForwardFromLane(
            TrafficLaneDefinition lane,
            float currentDistance,
            float remainingMeters,
            TrafficLaneTransition plannedTransition,
            TrafficLaneTransition pendingRoundaboutExit,
            int hopCount,
            out bool isRoundaboutContext)
        {
            isRoundaboutContext = IsRoundaboutLane(lane);
            if (lane == null || lane.Samples.Count == 0)
            {
                return default;
            }

            float targetDist = currentDistance + remainingMeters;

            // Comprobar si hay transición planificada antes del final del carril
            TrafficLaneTransition nextTr = ChooseLookaheadTransition(lane, currentDistance, plannedTransition, pendingRoundaboutExit);
            if (nextTr != null && hopCount < MaxLookaheadHops)
            {
                float triggerDist = GetTransitionTriggerDistance(lane, nextTr);
                bool passesTrigger = !lane.IsClosedLoop
                    ? (currentDistance <= triggerDist + 0.5f && targetDist >= triggerDist)
                    : DoesCircularSpanCross(currentDistance, remainingMeters, triggerDist, lane.TotalLengthMeters);

                if (passesTrigger)
                {
                    float distToTrigger = lane.IsClosedLoop
                        ? CircularForwardDistance(currentDistance, triggerDist, lane.TotalLengthMeters)
                        : Math.Max(0f, triggerDist - currentDistance);

                    float afterTrigger = remainingMeters - distToTrigger;
                    float trLen = GetTransitionLengthMeters(nextTr);
                    if (afterTrigger <= trLen)
                    {
                        isRoundaboutContext = isRoundaboutContext || IsRoundaboutTransition(nextTr);
                        return SampleTransitionAtDistance(nextTr, afterTrigger);
                    }

                    if (_graph.TryGetLane(nextTr.ToLaneId, out TrafficLaneDefinition nextLane) && nextLane.Samples.Count > 0)
                    {
                        int toIdx = ClampInt(nextTr.ToSampleIndex, 0, nextLane.Samples.Count - 1);
                        float nextStart = nextLane.Samples[toIdx].DistanceAlongLaneMeters;
                        return SampleForwardFromLane(
                            nextLane,
                            nextStart,
                            afterTrigger - trLen,
                            null,
                            pendingRoundaboutExit,
                            hopCount + 1,
                            out isRoundaboutContext);
                    }
                }
            }

            if (lane.IsClosedLoop)
            {
                return SampleLaneAtDistance(lane, targetDist);
            }

            if (targetDist <= lane.TotalLengthMeters)
            {
                return SampleLaneAtDistance(lane, targetDist);
            }

            return lane.Samples[lane.Samples.Count - 1];
        }

        private TrafficLaneTransition ChooseLookaheadTransition(
            TrafficLaneDefinition lane,
            float currentDistance,
            TrafficLaneTransition plannedTransition,
            TrafficLaneTransition pendingRoundaboutExit)
        {
            if (plannedTransition != null && string.Equals(plannedTransition.FromLaneId, lane.LaneId, StringComparison.Ordinal))
            {
                return plannedTransition;
            }

            if (pendingRoundaboutExit != null && string.Equals(pendingRoundaboutExit.FromLaneId, lane.LaneId, StringComparison.Ordinal))
            {
                return pendingRoundaboutExit;
            }

            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(lane.LaneId);
            if (outgoing.Count == 0)
            {
                return null;
            }

            if (lane.IsClosedLoop)
            {
                for (int i = 0; i < outgoing.Count; i++)
                {
                    if (outgoing[i].Kind == TrafficTransitionKind.RoundaboutLoop && IsLaneNavigable(outgoing[i].ToLaneId))
                    {
                        return outgoing[i];
                    }
                }
                return null;
            }

            TrafficLaneTransition best = null;
            float bestTrigger = float.MaxValue;
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (!IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                if (tr.Kind == TrafficTransitionKind.BranchExit)
                {
                    continue;
                }

                float trig = GetTransitionTriggerDistance(lane, tr);
                if (trig + 0.5f >= currentDistance && trig < bestTrigger)
                {
                    bestTrigger = trig;
                    best = tr;
                }
            }

            return best;
        }

        public float EstimateMaxCurvatureAhead(
            TrafficVehicleState state,
            float startOffsetMeters,
            float endOffsetMeters,
            float stepMeters = 3.0f)
        {
            if (state == null || endOffsetMeters <= startOffsetMeters)
            {
                return 0f;
            }

            float step = stepMeters > 0.5f ? stepMeters : 3.0f;
            float startD = Math.Max(3f, startOffsetMeters);
            float endD = Math.Min(21f, endOffsetMeters);
            if (endD < startD)
            {
                startD = startOffsetMeters;
                endD = endOffsetMeters;
            }

            const float halfWindow = 3.0f;
            float maxCurvature = 0f;

            for (float d = startD; d <= endD + 0.01f; d += step)
            {
                float d0 = Math.Max(0f, d - halfWindow);
                float d1 = d + halfWindow;
                float span = d1 - d0;
                if (span <= 0.5f)
                {
                    continue;
                }

                TrafficPoint3 fwd0 = SampleLookahead(state, d0).ForwardXZ.NormalizedXZ();
                TrafficPoint3 fwd1 = SampleLookahead(state, d1).ForwardXZ.NormalizedXZ();
                if (fwd0.LengthSquared <= 1e-6f || fwd1.LengthSquared <= 1e-6f)
                {
                    continue;
                }

                float dot = Clamp(TrafficPoint3.DotXZ(fwd0, fwd1), -1f, 1f);
                float angleRad = (float)Math.Acos(dot);
                float curvature = angleRad / span;
                if (curvature > maxCurvature)
                {
                    maxCurvature = curvature;
                }
            }

            return maxCurvature;
        }

        public float EvaluateAnticipatedCurveSpeedMps(
            TrafficVehicleState state,
            float horizonMeters,
            float maxLateralAccelMps2,
            float freeDecelMps2,
            float stepMeters = 3.0f)
        {
            if (state == null)
            {
                return float.MaxValue;
            }

            float step = stepMeters > 0.5f ? stepMeters : 3.0f;
            float horizon = horizonMeters > 0f ? horizonMeters : 45f;
            float latAccel = maxLateralAccelMps2 > 0.1f ? maxLateralAccelMps2 : 5.8f;
            float decel = freeDecelMps2 > 0.1f ? freeDecelMps2 : 2.4f;
            const float halfWindow = 3.0f;

            float minSafeSpeedMps = float.MaxValue;

            for (float d = step; d <= horizon + 0.01f; d += step)
            {
                float d0 = Math.Max(0f, d - halfWindow);
                float d1 = d + halfWindow;
                float span = d1 - d0;
                if (span <= 0.5f)
                {
                    continue;
                }

                TrafficPoint3 fwd0 = SampleLookahead(state, d0).ForwardXZ.NormalizedXZ();
                TrafficPoint3 fwd1 = SampleLookahead(state, d1).ForwardXZ.NormalizedXZ();
                if (fwd0.LengthSquared <= 1e-6f || fwd1.LengthSquared <= 1e-6f)
                {
                    continue;
                }

                float dot = Clamp(TrafficPoint3.DotXZ(fwd0, fwd1), -1f, 1f);
                float angleRad = (float)Math.Acos(dot);
                float curvature = angleRad / span;
                if (curvature <= 1e-4f)
                {
                    continue;
                }

                float curveSpeedSq = latAccel / curvature;
                float safeSpeedMps = (float)Math.Sqrt(curveSpeedSq + 2f * decel * d);
                if (safeSpeedMps < minSafeSpeedMps)
                {
                    minSafeSpeedMps = safeSpeedMps;
                }
            }

            return minSafeSpeedMps;
        }

        public void EvaluateCurveLookahead(
            TrafficVehicleState state,
            float nearStartMeters,
            float nearEndMeters,
            float horizonMeters,
            float maxLateralAccelMps2,
            float freeDecelMps2,
            out float maxNearCurvature,
            out float anticipatedCurveSpeedMps,
            float stepMeters = 3.0f)
        {
            maxNearCurvature = 0f;
            anticipatedCurveSpeedMps = float.MaxValue;
            if (state == null)
            {
                return;
            }

            float step = stepMeters > 0.5f ? stepMeters : 3.0f;
            float horizon = horizonMeters > 0f ? horizonMeters : 45f;
            float latAccel = maxLateralAccelMps2 > 0.1f ? maxLateralAccelMps2 : 5.8f;
            float decel = freeDecelMps2 > 0.1f ? freeDecelMps2 : 2.4f;
            float startD = Math.Max(3f, nearStartMeters);
            float endD = Math.Min(21f, nearEndMeters);
            if (endD < startD)
            {
                startD = nearStartMeters;
                endD = nearEndMeters;
            }

            const float halfWindow = 3.0f;
            float maxD = Math.Max(horizon, endD);

            if (Math.Abs(step - halfWindow) < 1e-4f)
            {
                // Sliding-window single-pass: cada SampleLookahead se evalúa una sola vez en d = 0, step, 2*step, ...
                TrafficPoint3 prevFwd = SampleLookahead(state, 0f).ForwardXZ.NormalizedXZ();
                TrafficPoint3 currFwd = SampleLookahead(state, step).ForwardXZ.NormalizedXZ();
                int stepCount = (int)Math.Floor((maxD + 0.01f) / step);

                for (int k = 1; k <= stepCount; k++)
                {
                    float d = k * step;
                    float d1 = d + halfWindow;
                    TrafficPoint3 nextFwd = SampleLookahead(state, d1).ForwardXZ.NormalizedXZ();

                    if (prevFwd.LengthSquared > 1e-6f && nextFwd.LengthSquared > 1e-6f)
                    {
                        float d0 = Math.Max(0f, d - halfWindow);
                        float span = d1 - d0;
                        if (span > 0.5f)
                        {
                            float dot = Clamp(TrafficPoint3.DotXZ(prevFwd, nextFwd), -1f, 1f);
                            float angleRad = (float)Math.Acos(dot);
                            float curvature = angleRad / span;

                            if (d >= startD - 0.01f && d <= endD + 0.01f && curvature > maxNearCurvature)
                            {
                                maxNearCurvature = curvature;
                            }

                            if (d <= horizon + 0.01f && curvature > 1e-4f)
                            {
                                float curveSpeedSq = latAccel / curvature;
                                float safeSpeedMps = (float)Math.Sqrt(curveSpeedSq + 2f * decel * d);
                                if (safeSpeedMps < anticipatedCurveSpeedMps)
                                {
                                    anticipatedCurveSpeedMps = safeSpeedMps;
                                }
                            }
                        }
                    }

                    prevFwd = currFwd;
                    currFwd = nextFwd;
                }

                return;
            }

            maxNearCurvature = EstimateMaxCurvatureAhead(state, nearStartMeters, nearEndMeters, step);
            anticipatedCurveSpeedMps = EvaluateAnticipatedCurveSpeedMps(state, horizon, latAccel, decel, step);
        }

        public float EvaluateAnticipatedSpeedLimitMps(
            TrafficVehicleState state,
            float horizonMeters,
            float comfortDecelMps2,
            float minRoundaboutSpeedLimitKmh = 50f)
        {
            if (state == null)
            {
                return 13.89f;
            }

            float decel = comfortDecelMps2 > 0.1f ? comfortDecelMps2 : 3.8f;
            float horizon = horizonMeters > 0f ? horizonMeters : 30f;

            TrafficLaneSample now = SampleLookaheadInternal(state, 0f, out bool nowRoundabout);
            float nowKmh = nowRoundabout ? Math.Max(now.SpeedLimitKmh, minRoundaboutSpeedLimitKmh) : now.SpeedLimitKmh;
            float minAllowedMps = Math.Max(2.5f, nowKmh * KmhToMps);

            const float step = 5f;
            for (float d = step; d <= horizon + 0.01f; d += step)
            {
                TrafficLaneSample ahead = SampleLookaheadInternal(state, d, out bool aheadRoundabout);
                float aheadKmh = aheadRoundabout ? Math.Max(ahead.SpeedLimitKmh, minRoundaboutSpeedLimitKmh) : ahead.SpeedLimitKmh;
                float futureMps = Math.Max(2.5f, aheadKmh * KmhToMps);
                float allowedFromHere = (float)Math.Sqrt(futureMps * futureMps + 2f * decel * d);
                if (allowedFromHere < minAllowedMps)
                {
                    minAllowedMps = allowedFromHere;
                }
            }

            return minAllowedMps;
        }

        public bool TryProjectPointToLane(
            TrafficLaneDefinition lane,
            TrafficPoint3 worldPos,
            out float distanceAlongLane,
            out float lateralSignedOffset,
            out float sqrDistXZ)
        {
            distanceAlongLane = 0f;
            lateralSignedOffset = 0f;
            sqrDistXZ = float.MaxValue;

            if (lane == null || lane.Samples.Count < 2)
            {
                return false;
            }

            IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
            int segCount = lane.IsClosedLoop ? samples.Count : samples.Count - 1;
            float bestSqrDist = float.MaxValue;
            float bestDistAlong = 0f;
            float bestLatOffset = 0f;

            for (int i = 0; i < segCount; i++)
            {
                TrafficLaneSample a = samples[i];
                TrafficLaneSample b = samples[(i + 1) % samples.Count];

                float ax = a.Position.X;
                float az = a.Position.Z;
                float bx = b.Position.X;
                float bz = b.Position.Z;

                float abx = bx - ax;
                float abz = bz - az;
                float abSqr = abx * abx + abz * abz;
                float t = 0f;
                if (abSqr > 1e-6f)
                {
                    float apx = worldPos.X - ax;
                    float apz = worldPos.Z - az;
                    t = Clamp((apx * abx + apz * abz) / abSqr, 0f, 1f);
                }

                float px = ax + abx * t;
                float pz = az + abz * t;
                float dx = worldPos.X - px;
                float dz = worldPos.Z - pz;
                float sqr = dx * dx + dz * dz;

                if (sqr < bestSqrDist)
                {
                    bestSqrDist = sqr;
                    float segLen = (i < samples.Count - 1)
                        ? (b.DistanceAlongLaneMeters - a.DistanceAlongLaneMeters)
                        : (lane.TotalLengthMeters - a.DistanceAlongLaneMeters);

                    bestDistAlong = a.DistanceAlongLaneMeters + Math.Max(0f, segLen) * t;

                    TrafficPoint3 segFwd = new TrafficPoint3(abx, 0f, abz).NormalizedXZ();
                    if (segFwd.LengthSquared <= 1e-6f)
                    {
                        segFwd = a.ForwardXZ;
                    }
                    TrafficPoint3 right = segFwd.RightXZ();
                    bestLatOffset = dx * right.X + dz * right.Z;
                }
            }

            distanceAlongLane = bestDistAlong;
            lateralSignedOffset = bestLatOffset;
            sqrDistXZ = bestSqrDist;
            return true;
        }

        public float GetTransitionTriggerDistance(TrafficLaneDefinition lane, TrafficLaneTransition transition)
        {
            if (lane == null || transition == null || lane.Samples.Count == 0)
            {
                return 0f;
            }

            int idx = ClampInt(transition.FromSampleIndex, 0, lane.Samples.Count - 1);
            return lane.Samples[idx].DistanceAlongLaneMeters;
        }

        public static float WrapDistance(float d, float totalLength)
        {
            if (totalLength <= 1e-4f)
            {
                return 0f;
            }

            float r = d % totalLength;
            return r < 0f ? r + totalLength : r;
        }

        public static float CircularForwardDistance(float fromDist, float toDist, float totalLength)
        {
            if (totalLength <= 1e-4f)
            {
                return 0f;
            }

            float a = WrapDistance(fromDist, totalLength);
            float b = WrapDistance(toDist, totalLength);
            return b >= a ? (b - a) : (totalLength - a + b);
        }

        private static bool IsRoundaboutLane(TrafficLaneDefinition lane)
        {
            return lane != null && (lane.IsClosedLoop || lane.Spec.Direction == TrafficDirectionKind.Rotonda);
        }

        private static bool IsRoundaboutTransition(TrafficLaneTransition tr)
        {
            return tr != null &&
                   (tr.Kind == TrafficTransitionKind.RoundaboutEntry ||
                    tr.Kind == TrafficTransitionKind.RoundaboutExit ||
                    tr.Kind == TrafficTransitionKind.RoundaboutLoop);
        }

        private float ComputeBoundarySmoothWeight(TrafficVehicleState state, float boundarySmoothingMeters)
        {
            if (state.ActiveTransition != null)
            {
                if (state.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutLoop)
                {
                    return 0f;
                }

                float trLen = GetTransitionLengthMeters(state.ActiveTransition);
                float minEdgeDist = Math.Min(state.DistanceAlongTransitionMeters, Math.Max(0f, trLen - state.DistanceAlongTransitionMeters));
                if (minEdgeDist <= boundarySmoothingMeters)
                {
                    return 1f;
                }

                return Clamp(1f - (minEdgeDist - boundarySmoothingMeters) / Math.Max(0.5f, boundarySmoothingMeters), 0f, 1f);
            }

            if (!_graph.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition lane) || lane.Samples.Count == 0)
            {
                return 0f;
            }

            if (!lane.IsClosedLoop && state.DistanceAlongLaneMeters <= boundarySmoothingMeters)
            {
                return Clamp(1f - state.DistanceAlongLaneMeters / boundarySmoothingMeters, 0f, 1f);
            }

            TrafficLaneTransition nextTr = ChooseLookaheadTransition(
                lane,
                state.DistanceAlongLaneMeters,
                state.PlannedTransition,
                state.PendingRoundaboutExitTransition);
            if (nextTr == null || nextTr.Kind == TrafficTransitionKind.RoundaboutLoop)
            {
                return 0f;
            }

            float trigDist = GetTransitionTriggerDistance(lane, nextTr);
            float distToTrig = lane.IsClosedLoop
                ? CircularForwardDistance(state.DistanceAlongLaneMeters, trigDist, lane.TotalLengthMeters)
                : Math.Abs(trigDist - state.DistanceAlongLaneMeters);
            if (distToTrig >= boundarySmoothingMeters)
            {
                return 0f;
            }

            return Clamp(1f - distToTrig / boundarySmoothingMeters, 0f, 1f);
        }

        private TrafficLaneSample SampleAxleWithBoundarySmoothing(TrafficVehicleState state, float offsetMeters, float smoothWeight)
        {
            TrafficLaneSample curr = SampleSignedOffset(state, offsetMeters);
            if (smoothWeight <= 1e-4f)
            {
                return curr;
            }

            TrafficLaneSample prev = SampleSignedOffset(state, offsetMeters - 1.5f);
            TrafficLaneSample next = SampleSignedOffset(state, offsetMeters + 1.5f);
            TrafficPoint3 avgPos = new TrafficPoint3(
                (prev.Position.X + curr.Position.X + next.Position.X) / 3f,
                curr.Position.Y,
                (prev.Position.Z + curr.Position.Z + next.Position.Z) / 3f);
            TrafficPoint3 smoothedPos = TrafficPoint3.Lerp(curr.Position, avgPos, smoothWeight);

            TrafficPoint3 tangent = next.Position - prev.Position;
            TrafficPoint3 avgFwd = tangent.LengthXZ > 1e-5f
                ? tangent.NormalizedXZ()
                : curr.ForwardXZ;
            TrafficPoint3 smoothedFwd = TrafficPoint3.Lerp(curr.ForwardXZ, avgFwd, smoothWeight);
            if (smoothedFwd.LengthXZ > 1e-5f)
            {
                smoothedFwd = smoothedFwd.NormalizedXZ();
            }
            else
            {
                smoothedFwd = curr.ForwardXZ;
            }

            return new TrafficLaneSample(
                curr.SampleIndex,
                smoothedPos,
                smoothedFwd,
                curr.LaneWidthMeters,
                curr.SpeedLimitKmh,
                curr.DistanceAlongLaneMeters);
        }

        private TrafficLaneSample SampleSignedOffset(TrafficVehicleState state, float offsetMeters)
        {
            if (offsetMeters >= 0f)
            {
                return SampleLookahead(state, offsetMeters);
            }

            if (state.ActiveTransition != null)
            {
                float d = state.DistanceAlongTransitionMeters + offsetMeters;
                if (d >= 0f)
                {
                    return SampleTransitionAtDistance(state.ActiveTransition, d);
                }

                if (_graph.TryGetLane(state.ActiveTransition.FromLaneId, out TrafficLaneDefinition fromLane) && fromLane.Samples.Count > 0)
                {
                    float trig = GetTransitionTriggerDistance(fromLane, state.ActiveTransition);
                    return SampleLaneAtDistance(fromLane, trig + d);
                }

                return SampleTransitionAtDistance(state.ActiveTransition, 0f);
            }

            if (_graph.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition lane) && lane.Samples.Count > 0)
            {
                float d = state.DistanceAlongLaneMeters + offsetMeters;
                if (!lane.IsClosedLoop &&
                    d < 0f &&
                    state.LastCompletedTransition != null &&
                    string.Equals(state.LastCompletedTransition.ToLaneId, state.CurrentLaneId, StringComparison.Ordinal))
                {
                    float trLen = GetTransitionLengthMeters(state.LastCompletedTransition);
                    float trDist = trLen + d;
                    if (trDist >= 0f)
                    {
                        return SampleTransitionAtDistance(state.LastCompletedTransition, trDist);
                    }

                    if (_graph.TryGetLane(state.LastCompletedTransition.FromLaneId, out TrafficLaneDefinition prevLane) && prevLane.Samples.Count > 0)
                    {
                        float trig = GetTransitionTriggerDistance(prevLane, state.LastCompletedTransition);
                        return SampleLaneAtDistance(prevLane, trig + trDist);
                    }
                }

                return SampleLaneAtDistance(lane, d);
            }

            return SampleLookahead(state, 0f);
        }

        private bool TryProjectPointToTransition(TrafficLaneTransition transition, TrafficPoint3 worldPos, out float distanceAlongTransition)
        {
            distanceAlongTransition = 0f;
            if (transition == null)
            {
                return false;
            }

            IReadOnlyList<TrafficLaneSample> conn = transition.ConnectorSamples;
            if (conn != null && conn.Count >= 2 && _transitionCumulativeDistances.TryGetValue(transition, out float[] cum) && cum.Length == conn.Count)
            {
                float cumTotal = cum[cum.Length - 1];
                float totalLen = GetTransitionLengthMeters(transition);
                float bestSqr = float.MaxValue;
                float bestCum = 0f;

                for (int i = 0; i < conn.Count - 1; i++)
                {
                    TrafficPoint3 a = conn[i].Position;
                    TrafficPoint3 b = conn[i + 1].Position;
                    float abx = b.X - a.X;
                    float abz = b.Z - a.Z;
                    float abSqr = abx * abx + abz * abz;
                    float t = abSqr > 1e-6f ? Clamp(((worldPos.X - a.X) * abx + (worldPos.Z - a.Z) * abz) / abSqr, 0f, 1f) : 0f;
                    float dx = worldPos.X - (a.X + abx * t);
                    float dz = worldPos.Z - (a.Z + abz * t);
                    float sqr = dx * dx + dz * dz;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestCum = cum[i] + (cum[i + 1] - cum[i]) * t;
                    }
                }

                distanceAlongTransition = cumTotal > 1e-4f ? bestCum * (totalLen / cumTotal) : 0f;
                return true;
            }

            return false;
        }

        private static bool DoesCircularSpanCross(float startDist, float spanMeters, float targetDist, float totalLength)
        {
            float fwd = CircularForwardDistance(startDist, targetDist, totalLength);
            return fwd <= spanMeters;
        }

        private float ComputeFallbackTransitionLength(TrafficLaneTransition tr)
        {
            if (tr != null &&
                _graph.TryGetLane(tr.FromLaneId, out TrafficLaneDefinition fromLane) &&
                _graph.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition toLane) &&
                fromLane.Samples.Count > 0 && toLane.Samples.Count > 0)
            {
                int f = ClampInt(tr.FromSampleIndex, 0, fromLane.Samples.Count - 1);
                int t = ClampInt(tr.ToSampleIndex, 0, toLane.Samples.Count - 1);
                return Math.Max(0.5f, TrafficPoint3.Distance(fromLane.Samples[f].Position, toLane.Samples[t].Position));
            }

            return Math.Max(0.5f, tr != null ? tr.DistanceMeters : 0.5f);
        }

        private static TrafficLaneSample InterpolateSample(TrafficLaneSample a, TrafficLaneSample b, float t, float distanceMeters)
        {
            float ct = Clamp(t, 0f, 1f);
            TrafficPoint3 pos = TrafficPoint3.Lerp(a.Position, b.Position, ct);
            TrafficPoint3 fwd = TrafficPoint3.Lerp(a.ForwardXZ, b.ForwardXZ, ct).NormalizedXZ();
            if (fwd.LengthSquared <= 1e-6f)
            {
                fwd = a.ForwardXZ;
            }

            float width = a.LaneWidthMeters + (b.LaneWidthMeters - a.LaneWidthMeters) * ct;
            float speed = a.SpeedLimitKmh + (b.SpeedLimitKmh - a.SpeedLimitKmh) * ct;
            return new TrafficLaneSample(a.SampleIndex, pos, fwd, width, speed, distanceMeters);
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static int ClampInt(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
