using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Cerebro táctico puro de cada agente de tráfico: IDM, Pure Pursuit, adelantamientos,
    /// prioridades de rotonda/incorporación, anti-deadlock y LOD táctico.
    /// </summary>
    public sealed class TrafficAgentBrain
    {
        private const float RadToDeg = 57.2957795f;

        private readonly TrafficNetworkGraph _graph;
        private readonly TrafficPathEvaluator _pathEvaluator;
        private readonly TrafficRouteSelector _routeSelector;

        public TrafficAgentBrain(
            TrafficNetworkGraph graph,
            TrafficPathEvaluator pathEvaluator,
            TrafficRouteSelector routeSelector)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            _pathEvaluator = pathEvaluator ?? throw new ArgumentNullException(nameof(pathEvaluator));
            _routeSelector = routeSelector ?? throw new ArgumentNullException(nameof(routeSelector));
        }

        public TrafficDriveCommand EvaluateTick(
            TrafficVehicleState state,
            TrafficBusSnapshot bus,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            float deltaTime,
            int currentTick,
            bool evaluateTwoAxlePose = true)
        {
            if (state == null || state.Mode == TrafficAgentMode.Inactive)
            {
                return default;
            }

            if (tuning == null) tuning = TrafficSimulationTuning.Default;
            float dt = deltaTime > 0f ? deltaTime : 0.016f;

            float distToBus = bus.IsValid ? TrafficPoint3.DistanceXZ(state.Position, bus.Position) : 0f;
            TrafficLodTier lod = distToBus <= tuning.NearLodDistanceMeters
                ? TrafficLodTier.Near
                : (distToBus <= tuning.MediumLodDistanceMeters ? TrafficLodTier.Medium : TrafficLodTier.Far);

            if (state.Mode == TrafficAgentMode.DisabledByCollision)
            {
                state.CurrentSpeedMps = 0f;
                TrafficDriveCommand disabledCmd = TrafficDriveCommand.Disabled(state.Position, state.ForwardXZ, lod);
                state.CachedCommand = disabledCmd;
                return disabledCmd;
            }

            if (state.OvertakeCooldownSeconds > 0f)
            {
                state.OvertakeCooldownSeconds = Math.Max(0f, state.OvertakeCooldownSeconds - dt);
            }

            if (state.YieldIgnoreCooldownSeconds > 0f)
            {
                state.YieldIgnoreCooldownSeconds = Math.Max(0f, state.YieldIgnoreCooldownSeconds - dt);
            }

            // Avance de cambio de carril
            if (state.Mode == TrafficAgentMode.ChangingLane)
            {
                float duration = Math.Max(0.5f, tuning.LaneChangeDurationSeconds);
                state.LaneChangeProgress += dt / duration;
                if (state.LaneChangeProgress >= 1f)
                {
                    CompleteLaneChange(state, tuning);
                }
            }

            // Time-slicing táctico en LOD Medium (solo para planificación de ruta no crítica)
            bool runTactical = lod != TrafficLodTier.Medium ||
                               (currentTick - state.LastDecisionTick) >= tuning.MediumLodDecisionIntervalTicks ||
                               state.LastDecisionTick < 0;

            if (runTactical)
            {
                state.LastDecisionTick = currentTick;
            }

            if (lod != TrafficLodTier.Far || ShouldPlanRouteInFarLod(state))
            {
                PlanRouteAhead(state, occupancy, tuning, rng);
            }

            // Velocidad deseada por límite anticipado + curvatura (con time-slicing determinista por VehicleId y tick)
            bool evalCurveAndLimit = lod == TrafficLodTier.Near ||
                                     state.LastCurveAndLimitEvalTick < 0 ||
                                     (lod == TrafficLodTier.Medium
                                         ? (((currentTick + state.VehicleId) & 1) == 0 || (currentTick - state.LastCurveAndLimitEvalTick) >= 2)
                                         : (((currentTick + state.VehicleId) & 3) == 0 || (currentTick - state.LastCurveAndLimitEvalTick) >= 4));

            float anticipatedLimitMps;
            float maxCurvature;
            float anticipatedCurveSpeedMps;
            if (evalCurveAndLimit)
            {
                anticipatedLimitMps = _pathEvaluator.EvaluateAnticipatedSpeedLimitMps(
                    state,
                    tuning.SpeedLookaheadHorizonMeters,
                    tuning.ComfortDecelerationMps2,
                    tuning.MinRoundaboutSpeedLimitKmh);

                _pathEvaluator.EvaluateCurveLookahead(
                    state,
                    3f,
                    21f,
                    tuning.CurvatureAnticipationHorizonMeters,
                    tuning.MaxLateralAccelerationMps2,
                    tuning.FreeRoadDecelerationMps2,
                    out maxCurvature,
                    out anticipatedCurveSpeedMps,
                    3f);

                state.CachedAnticipatedLimitMps = anticipatedLimitMps;
                state.CachedMaxNearCurvature = maxCurvature;
                state.CachedAnticipatedCurveSpeedMps = anticipatedCurveSpeedMps;
                state.LastCurveAndLimitEvalTick = currentTick;
            }
            else
            {
                anticipatedLimitMps = state.CachedAnticipatedLimitMps;
                maxCurvature = state.CachedMaxNearCurvature;
                anticipatedCurveSpeedMps = state.CachedAnticipatedCurveSpeedMps;
            }

            bool hasHornUrge = state.HornUrgeRemainingSeconds > 0f;
            float speedFactor = hasHornUrge
                ? tuning.MaxSpeedFactor
                : Clamp(state.SpeedFactor, tuning.MinSpeedFactor, tuning.MaxSpeedFactor);
            float desiredSpeedMps = anticipatedLimitMps * speedFactor * tuning.EventSpeedScale;
            if (hasHornUrge)
            {
                desiredSpeedMps += tuning.HornUrgeSpeedBonusKmh / 3.6f;
            }

            if (maxCurvature > 1e-4f)
            {
                float curveLimitMps = (float)Math.Sqrt(tuning.MaxLateralAccelerationMps2 / maxCurvature);
                if (curveLimitMps < desiredSpeedMps)
                {
                    desiredSpeedMps = curveLimitMps;
                }
            }

            if (anticipatedCurveSpeedMps < desiredSpeedMps)
            {
                desiredSpeedMps = anticipatedCurveSpeedMps;
            }

            // Consulta de líder (extendida a 80 m / 3 saltos)
            TrafficLeaderQueryResult leader = occupancy != null
                ? occupancy.FindLeaderAhead(state, 80f, tuning.VehicleLengthMeters, tuning)
                : TrafficLeaderQueryResult.None;

            // Pre-posicionamiento en bifurcación 2c o evaluación de adelantamiento / cesión por claxon (solo Near/Medium)
            if (runTactical && lod != TrafficLodTier.Far && state.Mode == TrafficAgentMode.Driving)
            {
                bool startedHornYield = hasHornUrge &&
                                        state.ActiveTransition == null &&
                                        !(leader.HasLeader && leader.IsPedestrian) &&
                                        TryStartHornYieldLaneChange(state, leader, occupancy, tuning);

                if (!startedHornYield && !TryStartBifurcationPreposition(state, occupancy, tuning, rng))
                {
                    EvaluateOvertake(state, leader, desiredSpeedMps, occupancy, tuning, dt);
                }
            }
            else if (state.Mode == TrafficAgentMode.ChangingLane && state.LaneChangeProgress < 0.45f && occupancy != null)
            {
                // Aborto seguro si el carril destino se ocupa antes de comprometer la maniobra
                if (_pathEvaluator.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition targetLane) &&
                    _pathEvaluator.TryProjectPointToLane(targetLane, state.Position, out float projDist, out _, out _))
                {
                    if (!occupancy.IsAdjacentLaneClearForLaneChange(state, targetLane, projDist, tuning))
                    {
                        state.Mode = TrafficAgentMode.Driving;
                        state.CurrentLaneId = state.LaneChangeFromLaneId;
                        state.LaneChangeFromLaneId = null;
                        state.LaneChangeTargetLaneId = null;
                        state.LaneChangeProgress = 0f;
                        state.OvertakeCooldownSeconds = tuning.OvertakeCooldownSeconds;
                        state.HasLockedRouteDecision = false;
                        state.LockedTransitionLaneId = null;
                        state.InternalLeaderStuckTimerSeconds = 0f;
                    }
                }
            }

            // Evaluación de prioridades y anti-deadlock a 50 Hz para Near y Medium
            bool shouldYield = false;
            float distToYieldPoint = float.MaxValue;
            bool yieldBlockedByBus = false;
            if (lod != TrafficLodTier.Far)
            {
                if (state.YieldIgnoreCooldownSeconds <= 0f)
                {
                    shouldYield = EvaluateYieldPriority(state, occupancy, tuning, dt, out distToYieldPoint, out yieldBlockedByBus);
                    if (shouldYield &&
                        state.YieldingTimerSeconds >= tuning.YieldSafetyReleaseTimeoutSeconds &&
                        !yieldBlockedByBus &&
                        !(leader.HasLeader && leader.IsPedestrian))
                    {
                        shouldYield = false;
                        state.YieldingTimerSeconds = 0f;
                        state.YieldIgnoreCooldownSeconds = tuning.YieldIgnoreCooldownSeconds;
                        if (state.Mode == TrafficAgentMode.Yielding)
                        {
                            state.Mode = TrafficAgentMode.Driving;
                        }
                    }
                }
                else
                {
                    state.YieldingTimerSeconds = 0f;
                    if (state.Mode == TrafficAgentMode.Yielding)
                    {
                        state.Mode = TrafficAgentMode.Driving;
                    }
                }
            }

            if (state.HornUrgeRemainingSeconds > 0f && !(leader.HasLeader && leader.IsPedestrian) && !shouldYield)
            {
                state.HornUrgeRemainingSeconds = Math.Max(0f, state.HornUrgeRemainingSeconds - dt);
            }

            // Techo de velocidad por ceda el paso únicamente sobre desiredSpeedMps (sin bloque yieldDecel)
            float b = tuning.ComfortDecelerationMps2;
            float remainingYieldDist = float.MaxValue;
            if (shouldYield && state.YieldIgnoreCooldownSeconds <= 0f && distToYieldPoint > 0f)
            {
                float currentLaneLen = _pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition yieldLane)
                    ? yieldLane.TotalLengthMeters
                    : 20f;
                float effectiveSetback = 1.8f;
                if (state.PlannedTransition != null)
                {
                    if (state.PlannedTransition.Kind == TrafficTransitionKind.RoundaboutEntry)
                    {
                        effectiveSetback = Math.Min(tuning.RoundaboutStopLineSetbackMeters, currentLaneLen * 0.45f);
                    }
                    else if (state.PlannedTransition.Kind == TrafficTransitionKind.BranchEntry)
                    {
                        effectiveSetback = Math.Min(tuning.BranchEntryStopLineSetbackMeters, currentLaneLen * 0.45f);
                    }
                }

                remainingYieldDist = Math.Max(0f, distToYieldPoint - effectiveSetback);
                float yieldLimitMps = remainingYieldDist <= 0.35f
                    ? 0f
                    : (float)Math.Sqrt(2f * b * remainingYieldDist);
                if (yieldLimitMps < desiredSpeedMps)
                {
                    desiredSpeedMps = yieldLimitMps;
                }
            }

            // Modelo IDM
            float v = Math.Max(0f, state.CurrentSpeedMps);
            float v0 = Math.Max(1.0f, desiredSpeedMps);
            float effectiveFreeAccel = hasHornUrge
                ? tuning.ComfortAccelerationMps2 * tuning.HornUrgeAccelerationMultiplier
                : tuning.ComfortAccelerationMps2;
            float a = effectiveFreeAccel;

            float freeAccel;
            if (v <= v0)
            {
                float vRatio = v / v0;
                freeAccel = a * (1f - vRatio * vRatio * vRatio * vRatio);
                if (hasHornUrge && v < v0 - 0.15f)
                {
                    freeAccel = Math.Max(freeAccel, effectiveFreeAccel * 0.45f);
                }
            }
            else
            {
                freeAccel = -Clamp((v - v0) * 1.15f, 0.4f, tuning.FreeRoadDecelerationMps2);
            }

            float idmAccel = freeAccel;

            if (leader.HasLeader)
            {
                float s = Math.Max(0.25f, leader.NetDistanceMeters);
                float dv = v - leader.LeaderSpeedMps;
                float sqrtAb = (float)Math.Sqrt(Math.Max(0.01f, a * b));
                float sStar = tuning.MinFollowingGapMeters +
                              Math.Max(0f, v * tuning.DesiredTimeHeadwaySeconds + (v * dv) / (2f * sqrtAb));
                float interaction = (sStar / s);
                float leaderAccel = freeAccel - a * interaction * interaction;
                if (leaderAccel < idmAccel)
                {
                    idmAccel = leaderAccel;
                }

                // Suelo cinemático de parada (d_stop)
                float sMargin = leader.IsPedestrian
                    ? tuning.PedestrianStopMarginMeters
                    : (leader.LeaderSpeedMps < 1.0f ? 4.5f : tuning.MinFollowingGapMeters);
                float vLead = Math.Max(0f, leader.LeaderSpeedMps);
                float dvSq = Math.Max(0f, v * v - vLead * vLead);
                float dStop = dvSq / (2f * Math.Max(0.1f, b)) + sMargin;
                if (leader.NetDistanceMeters <= dStop && v > vLead)
                {
                    float denom = 2f * Math.Max(0.5f, leader.NetDistanceMeters - sMargin + 1.0f);
                    float aReq = Clamp(-dvSq / denom, -tuning.MaxEmergencyDecelerationMps2, 0f);
                    if (aReq < idmAccel)
                    {
                        idmAccel = aReq;
                    }
                }
            }

            idmAccel = Clamp(idmAccel, -tuning.MaxEmergencyDecelerationMps2, effectiveFreeAccel);
            float targetSpeedMps = Clamp(v + idmAccel * dt, 0f, v0 * 1.05f);
            if (shouldYield && state.YieldIgnoreCooldownSeconds <= 0f && distToYieldPoint > 0f)
            {
                if (remainingYieldDist <= 0.35f)
                {
                    targetSpeedMps = 0f;
                }
                else
                {
                    float yieldLimitMps = (float)Math.Sqrt(2f * b * remainingYieldDist);
                    if (targetSpeedMps > yieldLimitMps)
                    {
                        targetSpeedMps = yieldLimitMps;
                    }
                }
            }

            // Anti-deadlock interno en rotonda o transición activa
            bool inRoundaboutOrTransition = state.ActiveTransition != null ||
                                            (_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition curLaneDeadlock) &&
                                             (curLaneDeadlock.IsClosedLoop || _graph.GetLaneRole(curLaneDeadlock.LaneId) == TrafficLaneRole.Roundabout));
            if (inRoundaboutOrTransition &&
                state.PhysicalSpeedMps < 0.40f &&
                leader.HasLeader &&
                !leader.IsBus &&
                !leader.IsPedestrian &&
                !leader.IsDisabledObstacle &&
                leader.LeaderSpeedMps <= tuning.YieldBlockerSlowSpeedThresholdMps)
            {
                state.InternalLeaderStuckTimerSeconds += dt;
                if (state.InternalLeaderStuckTimerSeconds >= tuning.InternalDeadlockTimeoutSeconds &&
                    (state.VehicleId < leader.LeaderVehicleId ||
                     leader.NetDistanceMeters > 2.2f ||
                     state.InternalLeaderStuckTimerSeconds >= tuning.InternalDeadlockTimeoutSeconds * 1.5f))
                {
                    float cautiousSpeed = Math.Min(v0, 3.5f);
                    if (targetSpeedMps < cautiousSpeed)
                    {
                        targetSpeedMps = cautiousSpeed;
                        if (idmAccel < 1.8f) idmAccel = 1.8f;
                    }
                }
            }
            else if (state.PhysicalSpeedMps >= 1.2f || !leader.HasLeader || leader.LeaderSpeedMps >= 0.8f)
            {
                state.InternalLeaderStuckTimerSeconds = 0f;
            }

            // Pure Pursuit con lookahead suave multi-hop + guardia anti-órbita
            float lookaheadDist = Clamp(
                tuning.MinPurePursuitLookaheadMeters + 0.30f * targetSpeedMps,
                tuning.MinPurePursuitLookaheadMeters,
                tuning.MaxPurePursuitLookaheadMeters);
            if (maxCurvature > 0.035f)
            {
                float curveLookahead = Clamp(
                    tuning.MinPurePursuitLookaheadMeters + 1.8f - (maxCurvature - 0.035f) * 20f,
                    tuning.MinPurePursuitLookaheadMeters,
                    tuning.MinPurePursuitLookaheadMeters + 1.8f);
                if (curveLookahead < lookaheadDist)
                {
                    lookaheadDist = curveLookahead;
                }
            }

            TrafficLaneSample lookaheadSample = _pathEvaluator.SampleLookahead(state, lookaheadDist);
            TrafficPoint3 targetPoint = ComputeTargetLookaheadPoint(state, lookaheadSample, tuning);

            if (state.Mode != TrafficAgentMode.DisabledByCollision &&
                TrafficPoint3.DotXZ(state.ForwardXZ, targetPoint - state.Position) < 0.05f)
            {
                float extendedLookahead = lookaheadDist + tuning.MinPurePursuitLookaheadMeters;
                TrafficLaneSample extendedSample = _pathEvaluator.SampleLookahead(state, extendedLookahead);
                TrafficPoint3 extendedTarget = ComputeTargetLookaheadPoint(state, extendedSample, tuning);
                if (TrafficPoint3.DotXZ(state.ForwardXZ, extendedTarget - state.Position) >= 0.05f)
                {
                    targetPoint = extendedTarget;
                    lookaheadDist = extendedLookahead;
                }
            }

            float steerDeg = ComputePurePursuitSteerDegrees(state, targetPoint, lookaheadDist, tuning, dt);

            bool blockedByProtectedActor = (leader.HasLeader && (leader.IsBus || leader.IsPedestrian)) || yieldBlockedByBus;
            if (state.Mode == TrafficAgentMode.Driving && !blockedByProtectedActor && state.PhysicalSpeedMps < 0.35f)
            {
                state.StuckTimerSeconds += dt;
            }
            else if (state.PhysicalSpeedMps >= 0.5f)
            {
                state.StuckTimerSeconds = 0f;
            }

            if (state.BrakeLightHoldTimerSeconds > 0f)
            {
                state.BrakeLightHoldTimerSeconds = Math.Max(0f, state.BrakeLightHoldTimerSeconds - dt);
            }

            bool wantsBrakeOn = idmAccel <= tuning.BrakeLightOnAccelThreshold ||
                                (targetSpeedMps < 0.25f && (shouldYield || leader.HasLeader));
            if (wantsBrakeOn)
            {
                state.BrakeLightsActive = true;
                state.BrakeLightHoldTimerSeconds = tuning.BrakeLightMinHoldSeconds;
            }
            else if (state.BrakeLightsActive &&
                     state.BrakeLightHoldTimerSeconds <= 0f &&
                     idmAccel >= tuning.BrakeLightOffAccelThreshold)
            {
                state.BrakeLightsActive = false;
            }

            bool brakeLightsOn = state.BrakeLightsActive;
            TrafficTurnSignal turnSignal = ResolveTurnSignal(state, tuning);

            state.CurrentLateralOffsetMeters = state.OrganicLateralOffsetMeters;

            TrafficDriveCommand command;
            if (evaluateTwoAxlePose)
            {
                TrafficTwoAxlePose twoAxlePose = _pathEvaluator.EvaluateTwoAxlePose(
                    state,
                    tuning.WheelbaseMeters,
                    state.OrganicLateralOffsetMeters,
                    tuning.TwoAxleBoundarySmoothingMeters,
                    tuning.LaneChangeDurationSeconds);

                float commandSteerDeg = Clamp(
                    twoAxlePose.PreviewSteerAngleDegrees,
                    -tuning.MaxSteerAngleDegrees,
                    tuning.MaxSteerAngleDegrees);
                if (Math.Abs(commandSteerDeg) < 0.01f && Math.Abs(steerDeg) > 0.01f)
                {
                    commandSteerDeg = steerDeg;
                }

                state.CurrentSpeedMps = targetSpeedMps;
                state.CurrentSteerAngleDegrees = commandSteerDeg;

                command = new TrafficDriveCommand(
                    targetSpeedMps,
                    idmAccel,
                    targetPoint,
                    twoAxlePose.CenterPoint.Y,
                    commandSteerDeg,
                    brakeLightsOn,
                    turnSignal,
                    false,
                    lod,
                    twoAxlePose.CenterPoint,
                    twoAxlePose.ForwardXZ,
                    twoAxlePose.PitchDegrees,
                    twoAxlePose.RearAxlePoint,
                    twoAxlePose.FrontAxlePoint);
            }
            else
            {
                state.CurrentSpeedMps = targetSpeedMps;
                state.CurrentSteerAngleDegrees = steerDeg;

                command = new TrafficDriveCommand(
                    targetSpeedMps,
                    idmAccel,
                    targetPoint,
                    state.Position.Y,
                    steerDeg,
                    brakeLightsOn,
                    turnSignal,
                    false,
                    lod,
                    state.Position,
                    state.ForwardXZ,
                    0f);
            }

            state.CachedCommand = command;
            return command;
        }

        public void AdvanceVehicleAlongPath(
            TrafficVehicleState state,
            float distanceDeltaMeters,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng)
        {
            if (state == null ||
                state.Mode == TrafficAgentMode.Inactive ||
                state.Mode == TrafficAgentMode.DisabledByCollision)
            {
                return;
            }

            if (tuning == null) tuning = TrafficSimulationTuning.Default;
            float remaining = distanceDeltaMeters > 0f ? distanceDeltaMeters : 0f;

            int safetyIterations = 0;
            while (remaining >= 0f && safetyIterations++ < 4)
            {
                if (state.ActiveTransition != null)
                {
                    float trLen = _pathEvaluator.GetTransitionLengthMeters(state.ActiveTransition);
                    float nextTrDist = state.DistanceAlongTransitionMeters + remaining;
                    if (nextTrDist < trLen)
                    {
                        state.DistanceAlongTransitionMeters = nextTrDist;
                        TrafficLaneSample s = _pathEvaluator.SampleTransitionAtDistance(state.ActiveTransition, nextTrDist);
                        ApplySamplePose(state, s);
                        return;
                    }

                    remaining = nextTrDist - trLen;
                    EnterTransitionTargetLane(state, state.ActiveTransition, tuning, rng);
                    if (remaining <= 1e-4f)
                    {
                        return;
                    }
                    continue;
                }

                if (!_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition lane) || lane.Samples.Count < 2)
                {
                    return;
                }

                float nextDist = state.DistanceAlongLaneMeters + remaining;

                if (lane.IsClosedLoop)
                {
                    float wrapped = TrafficPathEvaluator.WrapDistance(nextDist, lane.TotalLengthMeters);
                    // Comprobar si cruzamos salida comprometida de rotonda
                    if (state.PendingRoundaboutExitTransition != null &&
                        string.Equals(state.PendingRoundaboutExitTransition.FromLaneId, lane.LaneId, StringComparison.Ordinal))
                    {
                        float trig = _pathEvaluator.GetTransitionTriggerDistance(lane, state.PendingRoundaboutExitTransition);
                        float fwdToTrig = TrafficPathEvaluator.CircularForwardDistance(state.DistanceAlongLaneMeters, trig, lane.TotalLengthMeters);
                        if (remaining >= fwdToTrig && fwdToTrig <= 35f)
                        {
                            remaining -= fwdToTrig;
                            TrafficLaneTransition exitTr = state.PendingRoundaboutExitTransition;
                            state.PendingRoundaboutExitTransition = null;
                            state.PlannedTransition = null;
                            state.ActiveTransition = exitTr;
                            state.DistanceAlongTransitionMeters = 0f;
                            continue;
                        }
                    }

                    state.DistanceAlongLaneMeters = wrapped;
                    TrafficLaneSample s = _pathEvaluator.SampleLaneAtDistance(lane, wrapped);
                    ApplySamplePose(state, s);
                    return;
                }

                // Carril abierto: comprobar si hay transición planificada antes del final
                TrafficLaneTransition planned = state.PlannedTransition;
                if (planned != null && string.Equals(planned.FromLaneId, lane.LaneId, StringComparison.Ordinal))
                {
                    float trig = _pathEvaluator.GetTransitionTriggerDistance(lane, planned);
                    if (nextDist >= trig)
                    {
                        float distUsed = Math.Max(0f, trig - state.DistanceAlongLaneMeters);
                        remaining = Math.Max(0f, remaining - distUsed);
                        state.PlannedTransition = null;
                        state.ActiveTransition = planned;
                        state.DistanceAlongTransitionMeters = 0f;
                        continue;
                    }
                }

                if (nextDist < lane.TotalLengthMeters)
                {
                    state.DistanceAlongLaneMeters = nextDist;
                    TrafficLaneSample s = _pathEvaluator.SampleLaneAtDistance(lane, nextDist);
                    ApplySamplePose(state, s);
                    return;
                }

                // Final de carril alcanzado: intentar transición saliente si existe
                TrafficLaneTransition fallback = _routeSelector.SelectNextTransition(lane, state, tuning, rng, null);
                if (fallback != null && fallback.Kind != TrafficTransitionKind.RoundaboutLoop)
                {
                    float distUsed = Math.Max(0f, lane.TotalLengthMeters - state.DistanceAlongLaneMeters);
                    remaining = Math.Max(0f, remaining - distUsed);
                    state.PlannedTransition = null;
                    state.ActiveTransition = fallback;
                    state.DistanceAlongTransitionMeters = 0f;
                    continue;
                }

                state.DistanceAlongLaneMeters = lane.TotalLengthMeters;
                TrafficLaneSample endSample = lane.Samples[lane.Samples.Count - 1];
                ApplySamplePose(state, endSample);
                state.ReachedExitSinkEnd = true;
                return;
            }
        }

        private void PlanRouteAhead(
            TrafficVehicleState state,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng)
        {
            if (state.ActiveTransition != null ||
                !_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition lane))
            {
                return;
            }

            if (lane.IsClosedLoop && state.PendingRoundaboutExitTransition == null)
            {
                state.PendingRoundaboutExitTransition = _routeSelector.SelectRoundaboutExit(lane, state.CurrentLaneId, tuning, rng, occupancy);
            }

            float distToEnd = lane.IsClosedLoop ? float.MaxValue : Math.Max(0f, lane.TotalLengthMeters - state.DistanceAlongLaneMeters);
            if (state.PlannedTransition == null && (distToEnd <= 45f || HasUpcomingBranch(lane, state.DistanceAlongLaneMeters, 45f)))
            {
                state.PlannedTransition = _routeSelector.SelectNextTransition(lane, state, tuning, rng, occupancy);
            }
            else if (!lane.IsClosedLoop &&
                     state.PlannedTransition != null &&
                     state.PlannedTransition.Kind != TrafficTransitionKind.BranchExit &&
                     (!state.HasLockedRouteDecision || distToEnd > 12f) &&
                     HasUpcomingUnevaluatedBranch(lane, state, 45f))
            {
                bool prevLocked = state.HasLockedRouteDecision;
                state.HasLockedRouteDecision = false;
                TrafficLaneTransition candidate = _routeSelector.SelectNextTransition(lane, state, tuning, rng, occupancy);
                if (candidate != null && candidate.Kind == TrafficTransitionKind.BranchExit)
                {
                    state.PlannedTransition = candidate;
                    state.HasLockedRouteDecision = true;
                    state.LockedTransitionLaneId = lane.LaneId;
                }
                else
                {
                    state.HasLockedRouteDecision = prevLocked;
                }
            }

            if (!lane.IsClosedLoop && state.PlannedTransition != null && distToEnd <= 40f)
            {
                state.HasLockedRouteDecision = true;
                state.LockedTransitionLaneId = lane.LaneId;
            }
        }

        private bool HasUpcomingUnevaluatedBranch(TrafficLaneDefinition lane, TrafficVehicleState state, float horizonMeters)
        {
            float maxEvaluatedDist = string.Equals(state.EvaluatedBranchLaneId, lane.LaneId, StringComparison.Ordinal)
                ? state.EvaluatedBranchMaxDistMeters
                : -1f;

            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(lane.LaneId);
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (tr.Kind != TrafficTransitionKind.BranchExit || !_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    continue;
                }

                float trig = _pathEvaluator.GetTransitionTriggerDistance(lane, tr);
                if (trig <= maxEvaluatedDist + 0.25f)
                {
                    continue;
                }

                if (trig >= state.DistanceAlongLaneMeters - 1.5f && trig - state.DistanceAlongLaneMeters <= horizonMeters)
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryStartBifurcationPreposition(
            TrafficVehicleState state,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng)
        {
            if (state.ActiveTransition != null ||
                state.OvertakeCooldownSeconds > 0f ||
                occupancy == null ||
                !_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane) ||
                currentLane.IsClosedLoop)
            {
                return false;
            }

            float remaining = Math.Max(0f, currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters);
            if (remaining >= tuning.BifurcationPrepositionBailoutMeters &&
                remaining <= tuning.BifurcationPrepositionStartMeters &&
                _pathEvaluator.TryDetectExclusiveBifurcationAhead(
                    currentLane,
                    remaining,
                    out TrafficLaneDefinition siblingLane,
                    out TrafficLaneRole currentExitRole,
                    out TrafficLaneRole siblingExitRole,
                    tuning.BifurcationPrepositionStartMeters))
            {
                bool currentIsMain = currentExitRole == TrafficLaneRole.MainRoad || currentExitRole == TrafficLaneRole.Roundabout;
                bool siblingIsMain = siblingExitRole == TrafficLaneRole.MainRoad || siblingExitRole == TrafficLaneRole.Roundabout;
                if (!currentIsMain && siblingIsMain &&
                    _pathEvaluator.TryProjectPointToLane(siblingLane, state.Position, out float targetDist, out _, out _) &&
                    occupancy.IsAdjacentLaneClearForLaneChange(state, siblingLane, targetDist, tuning))
                {
                    state.Mode = TrafficAgentMode.ChangingLane;
                    state.LaneChangeFromLaneId = state.CurrentLaneId;
                    state.LaneChangeTargetLaneId = siblingLane.LaneId;
                    state.LaneChangeProgress = 0f;
                    state.SlowLeaderTimerSeconds = 0f;
                    state.PlannedTransition = null;
                    state.HasLockedRouteDecision = false;
                    state.LockedTransitionLaneId = null;
                    return true;
                }
            }

            // Pre-posicionamiento suave L0 -> L1 entre 25 m y 75 m antes de un BranchExit en L1
            if (currentLane.LaneIndex == 0 &&
                currentLane.TotalLanesInTrajectory >= 2 &&
                rng != null &&
                tuning.AfluentePrepositionProbability > 0f &&
                _pathEvaluator.TryGetAdjacentLane(currentLane.LaneId, 1, out TrafficLaneDefinition rightLane) &&
                !string.Equals(state.LastEvaluatedBranchFromLaneId, rightLane.LaneId, StringComparison.Ordinal))
            {
                IReadOnlyList<TrafficLaneTransition> rightOutgoing = _graph.GetOutgoingTransitions(rightLane.LaneId);
                bool rightLaneContinuesMain = false;
                for (int i = 0; i < rightOutgoing.Count; i++)
                {
                    TrafficLaneTransition outTr = rightOutgoing[i];
                    if ((outTr.Kind == TrafficTransitionKind.Continuation ||
                         outTr.Kind == TrafficTransitionKind.Split ||
                         outTr.Kind == TrafficTransitionKind.Merge ||
                         outTr.Kind == TrafficTransitionKind.RoundaboutEntry) &&
                        _pathEvaluator.IsLaneNavigable(outTr.ToLaneId))
                    {
                        rightLaneContinuesMain = true;
                        break;
                    }
                }

                if (rightLaneContinuesMain)
                {
                    for (int i = 0; i < rightOutgoing.Count; i++)
                    {
                        TrafficLaneTransition tr = rightOutgoing[i];
                        if (tr.Kind != TrafficTransitionKind.BranchExit || !_pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                        {
                            continue;
                        }

                        TrafficLaneRole role = _graph.GetLaneRole(tr.ToLaneId);
                        bool isValidBranch = role == TrafficLaneRole.AfluenteTransitConnector ||
                                             (role == TrafficLaneRole.AfluenteExitSink && tuning.EnableAfluenteExits);
                        if (!isValidBranch)
                        {
                            continue;
                        }

                        float trigDist = _pathEvaluator.GetTransitionTriggerDistance(rightLane, tr);
                        float distAhead = trigDist - state.DistanceAlongLaneMeters;
                        if (distAhead >= 25f && distAhead <= 75f)
                        {
                            state.LastEvaluatedBranchFromLaneId = rightLane.LaneId;
                            if (rng.NextFloat() < tuning.AfluentePrepositionProbability &&
                                _pathEvaluator.TryProjectPointToLane(rightLane, state.Position, out float rightDist, out _, out _) &&
                                occupancy.IsAdjacentLaneClearForLaneChange(state, rightLane, rightDist, tuning))
                            {
                                state.Mode = TrafficAgentMode.ChangingLane;
                                state.LaneChangeFromLaneId = state.CurrentLaneId;
                                state.LaneChangeTargetLaneId = rightLane.LaneId;
                                state.LaneChangeProgress = 0f;
                                state.SlowLeaderTimerSeconds = 0f;
                                state.PlannedTransition = null;
                                state.HasLockedRouteDecision = false;
                                state.LockedTransitionLaneId = null;
                                return true;
                            }
                            break;
                        }
                    }
                }
            }

            return false;
        }

        private bool ShouldPlanRouteInFarLod(TrafficVehicleState state)
        {
            if (state.ActiveTransition != null ||
                !_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane))
            {
                return false;
            }

            if (!currentLane.IsClosedLoop && (currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters) < 50f)
            {
                return true;
            }

            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(currentLane.LaneId);
            for (int i = 0; i < outgoing.Count; i++)
            {
                TrafficLaneTransition tr = outgoing[i];
                if (_graph.GetLaneRole(tr.ToLaneId) == TrafficLaneRole.AfluenteTransitConnector &&
                    _pathEvaluator.IsLaneNavigable(tr.ToLaneId))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasUpcomingBranch(TrafficLaneDefinition lane, float currentDistance, float horizonMeters)
        {
            IReadOnlyList<TrafficLaneTransition> outgoing = _graph.GetOutgoingTransitions(lane.LaneId);
            for (int i = 0; i < outgoing.Count; i++)
            {
                if (outgoing[i].Kind == TrafficTransitionKind.BranchExit)
                {
                    float trig = _pathEvaluator.GetTransitionTriggerDistance(lane, outgoing[i]);
                    if (trig >= currentDistance && trig - currentDistance <= horizonMeters)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool TryStartHornYieldLaneChange(
            TrafficVehicleState state,
            TrafficLeaderQueryResult leader,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning)
        {
            if (occupancy == null || state.ActiveTransition != null || (leader.HasLeader && leader.IsPedestrian))
            {
                return false;
            }

            if (!_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane) ||
                currentLane.IsClosedLoop)
            {
                return false;
            }

            float distToEnd = Math.Max(0f, currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters);
            if (distToEnd < tuning.MinDistanceBeforeTransitionToStartOvertakeMeters)
            {
                return false;
            }

            if (TryStartLaneChangeToOffset(state, occupancy, tuning, 1))
            {
                return true;
            }

            return TryStartLaneChangeToOffset(state, occupancy, tuning, -1);
        }

        private bool TryStartLaneChangeToOffset(
            TrafficVehicleState state,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            int laneOffset)
        {
            if (_pathEvaluator.TryGetAdjacentLane(state.CurrentLaneId, laneOffset, out TrafficLaneDefinition targetLane) &&
                _pathEvaluator.TryProjectPointToLane(targetLane, state.Position, out float targetDist, out _, out _) &&
                occupancy.IsAdjacentLaneClearForLaneChange(state, targetLane, targetDist, tuning))
            {
                state.Mode = TrafficAgentMode.ChangingLane;
                state.LaneChangeFromLaneId = state.CurrentLaneId;
                state.LaneChangeTargetLaneId = targetLane.LaneId;
                state.LaneChangeProgress = 0f;
                state.SlowLeaderTimerSeconds = 0f;
                state.PlannedTransition = null;
                return true;
            }

            return false;
        }

        private void EvaluateOvertake(
            TrafficVehicleState state,
            TrafficLeaderQueryResult leader,
            float desiredSpeedMps,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            float dt)
        {
            if (!leader.HasLeader || leader.IsPedestrian || state.ActiveTransition != null || occupancy == null)
            {
                state.SlowLeaderTimerSeconds = 0f;
                return;
            }

            if (!_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane))
            {
                return;
            }

            if (!currentLane.IsClosedLoop)
            {
                float distToEnd = Math.Max(0f, currentLane.TotalLengthMeters - state.DistanceAlongLaneMeters);
                if (distToEnd < tuning.MinDistanceBeforeTransitionToStartOvertakeMeters)
                {
                    state.SlowLeaderTimerSeconds = 0f;
                    return;
                }
            }

            bool leaderIsStopped = leader.LeaderSpeedMps < 0.6f;
            bool leaderIsSlow = leaderIsStopped ||
                                (leader.LeaderSpeedMps < desiredSpeedMps * tuning.OvertakeSpeedRatioThreshold &&
                                 leader.NetDistanceMeters < 32f);

            if (!leaderIsSlow)
            {
                state.SlowLeaderTimerSeconds = 0f;
                return;
            }

            state.SlowLeaderTimerSeconds += dt;
            float requiredPatience = leaderIsStopped
                ? tuning.StoppedLeaderOvertakePatienceSeconds
                : tuning.OvertakePatienceSeconds;
            if (state.SlowLeaderTimerSeconds < requiredPatience || state.OvertakeCooldownSeconds > 0f)
            {
                return;
            }

            if (_pathEvaluator.TryGetAdjacentLane(state.CurrentLaneId, -1, out TrafficLaneDefinition leftLane) &&
                _pathEvaluator.TryProjectPointToLane(leftLane, state.Position, out float targetDist, out _, out _) &&
                occupancy.IsAdjacentLaneClearForLaneChange(state, leftLane, targetDist, tuning))
            {
                state.Mode = TrafficAgentMode.ChangingLane;
                state.LaneChangeFromLaneId = state.CurrentLaneId;
                state.LaneChangeTargetLaneId = leftLane.LaneId;
                state.LaneChangeProgress = 0f;
                state.SlowLeaderTimerSeconds = 0f;
                state.PlannedTransition = null;
            }
        }

        private void CompleteLaneChange(TrafficVehicleState state, TrafficSimulationTuning tuning)
        {
            if (!string.IsNullOrEmpty(state.LaneChangeTargetLaneId) &&
                _pathEvaluator.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition targetLane))
            {
                state.CurrentLaneId = targetLane.LaneId;
                if (_pathEvaluator.TryProjectPointToLane(targetLane, state.Position, out float projDist, out _, out _))
                {
                    state.DistanceAlongLaneMeters = projDist;
                }
            }

            state.Mode = TrafficAgentMode.Driving;
            state.LaneChangeFromLaneId = null;
            state.LaneChangeTargetLaneId = null;
            state.LaneChangeProgress = 0f;
            state.OvertakeCooldownSeconds = tuning.OvertakeCooldownSeconds;
            state.HasLockedRouteDecision = false;
            state.LockedTransitionLaneId = null;
            state.InternalLeaderStuckTimerSeconds = 0f;
            state.EvaluatedBranchLaneId = state.CurrentLaneId;
            state.EvaluatedBranchMaxDistMeters = -1f;
        }

        private bool EvaluateYieldPriority(
            TrafficVehicleState state,
            TrafficOccupancyIndex occupancy,
            TrafficSimulationTuning tuning,
            float dt,
            out float distToYieldPoint,
            out bool blockedByBus)
        {
            distToYieldPoint = float.MaxValue;
            blockedByBus = false;
            if (occupancy == null || state.ActiveTransition != null || state.PlannedTransition == null)
            {
                state.YieldingTimerSeconds = 0f;
                if (state.Mode == TrafficAgentMode.Yielding) state.Mode = TrafficAgentMode.Driving;
                return false;
            }

            TrafficLaneTransition tr = state.PlannedTransition;
            if (tr.Kind != TrafficTransitionKind.RoundaboutEntry &&
                tr.Kind != TrafficTransitionKind.BranchEntry &&
                tr.Kind != TrafficTransitionKind.Merge)
            {
                state.YieldingTimerSeconds = 0f;
                if (state.Mode == TrafficAgentMode.Yielding) state.Mode = TrafficAgentMode.Driving;
                return false;
            }

            if (!_pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane) ||
                !_pathEvaluator.TryGetLane(tr.ToLaneId, out TrafficLaneDefinition targetLane) ||
                targetLane.Samples.Count == 0)
            {
                return false;
            }

            float trigDist = _pathEvaluator.GetTransitionTriggerDistance(currentLane, tr);
            float distToTr = Math.Max(0f, trigDist - state.DistanceAlongLaneMeters);

            float approachHorizon;
            float lookback;
            if (tr.Kind == TrafficTransitionKind.RoundaboutEntry)
            {
                approachHorizon = tuning.RoundaboutYieldApproachMeters;
                lookback = tuning.RoundaboutConflictLookbackMeters;
            }
            else if (tr.Kind == TrafficTransitionKind.BranchEntry)
            {
                approachHorizon = tuning.BranchEntryYieldApproachMeters;
                lookback = tuning.BranchEntryConflictLookbackMeters;
            }
            else
            {
                approachHorizon = tuning.MergeConflictHorizonMeters;
                lookback = tuning.MergeConflictHorizonMeters;
            }

            if (distToTr > approachHorizon)
            {
                state.YieldingTimerSeconds = 0f;
                if (state.Mode == TrafficAgentMode.Yielding) state.Mode = TrafficAgentMode.Driving;
                return false;
            }

            bool occupied;
            int blockingVehicleId;
            bool blockerIsStopped;
            if (tr.Kind == TrafficTransitionKind.Merge)
            {
                float selfDistToMerge = distToTr + _pathEvaluator.GetTransitionLengthMeters(tr);
                occupied = occupancy.IsMergeSiblingOccupied(
                    currentLane.LaneId,
                    tr,
                    selfDistToMerge,
                    approachHorizon,
                    state.VehicleId,
                    out blockingVehicleId,
                    out blockedByBus,
                    out blockerIsStopped,
                    tuning.YieldBlockerSlowSpeedThresholdMps);
            }
            else if (tr.Kind == TrafficTransitionKind.RoundaboutEntry)
            {
                int toIdx = tr.ToSampleIndex < 0 ? 0 : (tr.ToSampleIndex >= targetLane.Samples.Count ? targetLane.Samples.Count - 1 : tr.ToSampleIndex);
                float conflictDist = targetLane.Samples[toIdx].DistanceAlongLaneMeters;

                bool ringOccupied = occupancy.IsConflictZoneOccupied(
                    targetLane.LaneId,
                    conflictDist,
                    lookback,
                    state.VehicleId,
                    out blockingVehicleId,
                    out blockedByBus,
                    out blockerIsStopped,
                    tuning.YieldBlockerSlowSpeedThresholdMps);

                float selfDistToEntry = distToTr + _pathEvaluator.GetTransitionLengthMeters(tr);
                bool sibOccupied = occupancy.IsMergeSiblingOccupied(
                    currentLane.LaneId,
                    tr,
                    selfDistToEntry,
                    approachHorizon,
                    state.VehicleId,
                    out int sibId,
                    out bool sibBus,
                    out bool sibStopped,
                    tuning.YieldBlockerSlowSpeedThresholdMps,
                    tuning.RoundaboutEntryConvergenceProximityMeters);

                occupied = ringOccupied || sibOccupied;
                if (sibOccupied && (!ringOccupied || (sibBus && !blockedByBus)))
                {
                    blockingVehicleId = sibId;
                    blockedByBus = sibBus;
                    blockerIsStopped = sibStopped;
                }
            }
            else
            {
                int toIdx = tr.ToSampleIndex < 0 ? 0 : (tr.ToSampleIndex >= targetLane.Samples.Count ? targetLane.Samples.Count - 1 : tr.ToSampleIndex);
                float conflictDist = targetLane.Samples[toIdx].DistanceAlongLaneMeters;

                occupied = occupancy.IsConflictZoneOccupied(
                    targetLane.LaneId,
                    conflictDist,
                    lookback,
                    state.VehicleId,
                    out blockingVehicleId,
                    out blockedByBus,
                    out blockerIsStopped,
                    tuning.YieldBlockerSlowSpeedThresholdMps);
            }

            if (!occupied)
            {
                state.YieldingTimerSeconds = 0f;
                if (state.Mode == TrafficAgentMode.Yielding) state.Mode = TrafficAgentMode.Driving;
                return false;
            }

            // Anti-deadlock: solo entre vehículos IA detenidos con desempate determinista por ID
            if (state.YieldingTimerSeconds >= tuning.DeadlockYieldTimeoutSeconds &&
                !blockedByBus &&
                blockingVehicleId > 0 &&
                blockerIsStopped &&
                blockingVehicleId > state.VehicleId)
            {
                state.YieldingTimerSeconds = 0f;
                state.YieldIgnoreCooldownSeconds = tuning.YieldIgnoreCooldownSeconds;
                if (state.Mode == TrafficAgentMode.Yielding) state.Mode = TrafficAgentMode.Driving;
                return false;
            }

            state.YieldingTimerSeconds += dt;
            if (state.Mode == TrafficAgentMode.Driving)
            {
                state.Mode = TrafficAgentMode.Yielding;
            }
            distToYieldPoint = distToTr;
            return true;
        }

        private void EnterTransitionTargetLane(
            TrafficVehicleState state,
            TrafficLaneTransition transition,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng)
        {
            state.ActiveTransition = null;
            state.DistanceAlongTransitionMeters = 0f;
            state.CurrentLaneId = transition.ToLaneId;
            state.LastCompletedTransition = transition;
            state.HasLockedRouteDecision = false;
            state.LockedTransitionLaneId = null;
            state.InternalLeaderStuckTimerSeconds = 0f;
            state.EvaluatedBranchLaneId = transition.ToLaneId;
            state.EvaluatedBranchMaxDistMeters = -1f;

            if (_pathEvaluator.TryGetLane(transition.ToLaneId, out TrafficLaneDefinition toLane) && toLane.Samples.Count > 0)
            {
                int toIdx = transition.ToSampleIndex < 0 ? 0 : (transition.ToSampleIndex >= toLane.Samples.Count ? toLane.Samples.Count - 1 : transition.ToSampleIndex);
                state.DistanceAlongLaneMeters = toLane.Samples[toIdx].DistanceAlongLaneMeters;
                ApplySamplePose(state, toLane.Samples[toIdx]);

                if (toLane.IsClosedLoop && transition.Kind == TrafficTransitionKind.RoundaboutEntry)
                {
                    state.PendingRoundaboutExitTransition = _routeSelector.SelectRoundaboutExit(toLane, transition.FromLaneId, tuning, rng);
                }
            }
        }

        private TrafficPoint3 ComputeTargetLookaheadPoint(
            TrafficVehicleState state,
            TrafficLaneSample lookaheadSample,
            TrafficSimulationTuning tuning)
        {
            TrafficPoint3 right = lookaheadSample.ForwardXZ.RightXZ();
            float lateralOffset = Clamp(state.OrganicLateralOffsetMeters, -tuning.MaxOrganicLateralOffsetMeters, tuning.MaxOrganicLateralOffsetMeters);

            if (state.Mode == TrafficAgentMode.ChangingLane &&
                _pathEvaluator.TryGetLane(state.LaneChangeFromLaneId, out TrafficLaneDefinition fromLane) &&
                _pathEvaluator.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition toLane))
            {
                float t = Clamp(state.LaneChangeProgress, 0f, 1f);
                float hermite = t * t * (3f - 2f * t);

                if (_pathEvaluator.TryProjectPointToLane(fromLane, lookaheadSample.Position, out float fromDist, out _, out _))
                {
                    TrafficLaneSample fromSample = _pathEvaluator.SampleLaneAtDistance(fromLane, fromDist);
                    TrafficPoint3 blended = TrafficPoint3.Lerp(fromSample.Position, lookaheadSample.Position, hermite);
                    return blended + right * lateralOffset;
                }
            }

            return lookaheadSample.Position + right * lateralOffset;
        }

        private static float ComputePurePursuitSteerDegrees(
            TrafficVehicleState state,
            TrafficPoint3 targetPoint,
            float lookaheadDist,
            TrafficSimulationTuning tuning,
            float dt)
        {
            TrafficPoint3 toTarget = new TrafficPoint3(
                targetPoint.X - state.Position.X,
                0f,
                targetPoint.Z - state.Position.Z).NormalizedXZ();

            if (toTarget.LengthSquared <= 1e-6f || state.ForwardXZ.LengthSquared <= 1e-6f)
            {
                return 0f;
            }

            float dot = Clamp(TrafficPoint3.DotXZ(state.ForwardXZ, toTarget), -1f, 1f);
            float cross = TrafficPoint3.CrossXZ(state.ForwardXZ, toTarget);
            float alpha = (float)Math.Atan2(-cross, dot);

            float ld = Math.Max(2.0f, lookaheadDist);
            float rawSteerRad = (float)Math.Atan2(2f * tuning.WheelbaseMeters * Math.Sin(alpha), ld);
            float rawSteerDeg = Clamp(rawSteerRad * RadToDeg, -tuning.MaxSteerAngleDegrees, tuning.MaxSteerAngleDegrees);

            float maxDelta = tuning.MaxSteerRateDegreesPerSecond * dt;
            float delta = Clamp(rawSteerDeg - state.CurrentSteerAngleDegrees, -maxDelta, maxDelta);
            return Clamp(state.CurrentSteerAngleDegrees + delta, -tuning.MaxSteerAngleDegrees, tuning.MaxSteerAngleDegrees);
        }

        private TrafficTurnSignal ResolveTurnSignal(TrafficVehicleState state, TrafficSimulationTuning tuning)
        {
            if (state.Mode == TrafficAgentMode.ChangingLane)
            {
                if (_pathEvaluator.TryGetLane(state.LaneChangeFromLaneId, out TrafficLaneDefinition fromLane) &&
                    _pathEvaluator.TryGetLane(state.LaneChangeTargetLaneId, out TrafficLaneDefinition targetLane))
                {
                    return targetLane.LaneIndex > fromLane.LaneIndex
                        ? TrafficTurnSignal.Right
                        : TrafficTurnSignal.Left;
                }

                return TrafficTurnSignal.Left;
            }

            if (state.ActiveTransition != null &&
                (state.ActiveTransition.Kind == TrafficTransitionKind.BranchExit ||
                 state.ActiveTransition.Kind == TrafficTransitionKind.RoundaboutExit))
            {
                return TrafficTurnSignal.Right;
            }

            float approachDist = tuning.TurnSignalApproachDistanceMeters;

            if (state.PlannedTransition != null &&
                (state.PlannedTransition.Kind == TrafficTransitionKind.BranchExit ||
                 state.PlannedTransition.Kind == TrafficTransitionKind.RoundaboutExit) &&
                _pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition currentLane))
            {
                float trigDist = _pathEvaluator.GetTransitionTriggerDistance(currentLane, state.PlannedTransition);
                float distToExit = currentLane.IsClosedLoop
                    ? TrafficPathEvaluator.CircularForwardDistance(state.DistanceAlongLaneMeters, trigDist, currentLane.TotalLengthMeters)
                    : Math.Max(0f, trigDist - state.DistanceAlongLaneMeters);
                if (distToExit <= approachDist)
                {
                    return TrafficTurnSignal.Right;
                }
            }

            if (state.PendingRoundaboutExitTransition != null &&
                state.ActiveTransition == null &&
                _pathEvaluator.TryGetLane(state.CurrentLaneId, out TrafficLaneDefinition loopLane))
            {
                float trigDist = _pathEvaluator.GetTransitionTriggerDistance(loopLane, state.PendingRoundaboutExitTransition);
                float distToExit = loopLane.IsClosedLoop
                    ? TrafficPathEvaluator.CircularForwardDistance(state.DistanceAlongLaneMeters, trigDist, loopLane.TotalLengthMeters)
                    : Math.Max(0f, trigDist - state.DistanceAlongLaneMeters);
                if (distToExit <= approachDist)
                {
                    return TrafficTurnSignal.Right;
                }
            }

            return TrafficTurnSignal.None;
        }

        private static void ApplySamplePose(TrafficVehicleState state, TrafficLaneSample sample)
        {
            TrafficPoint3 right = sample.ForwardXZ.RightXZ();
            state.Position = sample.Position + right * state.OrganicLateralOffsetMeters;
            if (sample.ForwardXZ.LengthSquared > 1e-6f)
            {
                state.ForwardXZ = sample.ForwardXZ;
            }
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
