namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Estado mutable reutilizable de un agente de tráfico gestionado desde pool.
    /// </summary>
    public sealed class TrafficVehicleState
    {
        public int VehicleId { get; private set; }
        public TrafficAgentMode Mode { get; set; }

        public string CurrentLaneId { get; set; }
        public float DistanceAlongLaneMeters { get; set; }

        public TrafficLaneTransition ActiveTransition { get; set; }
        public float DistanceAlongTransitionMeters { get; set; }
        public TrafficLaneTransition PlannedTransition { get; set; }
        public TrafficLaneTransition PendingRoundaboutExitTransition { get; set; }
        public bool ReachedExitSinkEnd { get; set; }

        public string LaneChangeFromLaneId { get; set; }
        public string LaneChangeTargetLaneId { get; set; }
        public float LaneChangeProgress { get; set; }

        public float OrganicLateralOffsetMeters { get; set; }
        public float SpeedFactor { get; set; }
        public float CurrentSpeedMps { get; set; }
        public float CurrentSteerAngleDegrees { get; set; }

        public TrafficPoint3 Position { get; set; }
        public TrafficPoint3 ForwardXZ { get; set; }
        public int ColorIndex { get; set; }

        public float SlowLeaderTimerSeconds { get; set; }
        public float OvertakeCooldownSeconds { get; set; }
        public float YieldingTimerSeconds { get; set; }
        public float StuckTimerSeconds { get; set; }
        public int LastDecisionTick { get; set; }

        public bool BrakeLightsActive { get; set; }
        public float BrakeLightHoldTimerSeconds { get; set; }
        public float PhysicalSpeedMps { get; set; }
        public float StuckRecoveryCooldownSeconds { get; set; }

        public string LastEvaluatedBranchFromLaneId { get; set; }
        public int LastEvaluatedBranchSampleIndex { get; set; }

        public bool HasLockedRouteDecision { get; set; }
        public string LockedTransitionLaneId { get; set; }
        public float InternalLeaderStuckTimerSeconds { get; set; }
        public float OffRoadStuckTimerSeconds { get; set; }
        public float LastCrossTrackErrorMeters { get; set; }

        public string EvaluatedBranchLaneId { get; set; }
        public float EvaluatedBranchMaxDistMeters { get; set; }
        public float YieldIgnoreCooldownSeconds { get; set; }
        public float CurrentLateralOffsetMeters { get; set; }
        public TrafficLaneTransition LastCompletedTransition { get; set; }
        public float HornUrgeRemainingSeconds { get; set; }

        public TrafficDriveCommand CachedCommand { get; set; }

        public float CachedAnticipatedLimitMps { get; set; }
        public float CachedMaxNearCurvature { get; set; }
        public float CachedAnticipatedCurveSpeedMps { get; set; }
        public int LastCurveAndLimitEvalTick { get; set; }

        public bool IsDisabledObstacle => Mode == TrafficAgentMode.DisabledByCollision;

        public TrafficVehicleState(int vehicleId = 0)
        {
            VehicleId = vehicleId;
            Mode = TrafficAgentMode.Inactive;
            ForwardXZ = new TrafficPoint3(0f, 0f, 1f);
            LastEvaluatedBranchSampleIndex = -1;
            EvaluatedBranchMaxDistMeters = -1f;
            LastDecisionTick = -100;
            LastCurveAndLimitEvalTick = -100;
            CachedAnticipatedLimitMps = 13.89f;
            CachedMaxNearCurvature = 0f;
            CachedAnticipatedCurveSpeedMps = float.MaxValue;
        }

        public void ResetForSpawn(
            int vehicleId,
            string laneId,
            float distanceAlongLaneMeters,
            TrafficPoint3 position,
            TrafficPoint3 forwardXZ,
            float initialSpeedMps,
            float speedFactor,
            float organicLateralOffsetMeters,
            int colorIndex)
        {
            VehicleId = vehicleId;
            Mode = TrafficAgentMode.Driving;

            CurrentLaneId = laneId;
            DistanceAlongLaneMeters = distanceAlongLaneMeters < 0f ? 0f : distanceAlongLaneMeters;

            ActiveTransition = null;
            DistanceAlongTransitionMeters = 0f;
            LastCompletedTransition = null;
            PlannedTransition = null;
            PendingRoundaboutExitTransition = null;
            ReachedExitSinkEnd = false;

            LaneChangeFromLaneId = null;
            LaneChangeTargetLaneId = null;
            LaneChangeProgress = 0f;

            OrganicLateralOffsetMeters = organicLateralOffsetMeters;
            SpeedFactor = speedFactor;
            CurrentSpeedMps = initialSpeedMps < 0f ? 0f : initialSpeedMps;
            CurrentSteerAngleDegrees = 0f;

            Position = position;
            TrafficPoint3 normFwd = forwardXZ.NormalizedXZ();
            ForwardXZ = normFwd.LengthSquared > 1e-6f ? normFwd : new TrafficPoint3(0f, 0f, 1f);
            ColorIndex = colorIndex;

            SlowLeaderTimerSeconds = 0f;
            OvertakeCooldownSeconds = 0f;
            YieldingTimerSeconds = 0f;
            StuckTimerSeconds = 0f;
            LastDecisionTick = -100;
            LastCurveAndLimitEvalTick = -100;
            CachedAnticipatedLimitMps = initialSpeedMps > 0f ? initialSpeedMps : 13.89f;
            CachedMaxNearCurvature = 0f;
            CachedAnticipatedCurveSpeedMps = float.MaxValue;

            BrakeLightsActive = false;
            BrakeLightHoldTimerSeconds = 0f;
            PhysicalSpeedMps = CurrentSpeedMps;
            StuckRecoveryCooldownSeconds = 0f;

            LastEvaluatedBranchFromLaneId = null;
            LastEvaluatedBranchSampleIndex = -1;

            HasLockedRouteDecision = false;
            LockedTransitionLaneId = null;
            InternalLeaderStuckTimerSeconds = 0f;
            OffRoadStuckTimerSeconds = 0f;
            LastCrossTrackErrorMeters = 0f;

            EvaluatedBranchLaneId = null;
            EvaluatedBranchMaxDistMeters = -1f;
            YieldIgnoreCooldownSeconds = 0f;
            CurrentLateralOffsetMeters = organicLateralOffsetMeters;
            HornUrgeRemainingSeconds = 0f;

            CachedCommand = new TrafficDriveCommand(
                CurrentSpeedMps,
                0f,
                Position + ForwardXZ * 6f,
                Position.Y,
                0f,
                false,
                TrafficTurnSignal.None,
                false,
                TrafficLodTier.Near,
                Position,
                ForwardXZ,
                0f);
        }

        public void Deactivate()
        {
            Mode = TrafficAgentMode.Inactive;
            CurrentLaneId = null;
            DistanceAlongLaneMeters = 0f;
            ActiveTransition = null;
            DistanceAlongTransitionMeters = 0f;
            LastCompletedTransition = null;
            PlannedTransition = null;
            PendingRoundaboutExitTransition = null;
            ReachedExitSinkEnd = false;
            LaneChangeFromLaneId = null;
            LaneChangeTargetLaneId = null;
            LaneChangeProgress = 0f;
            CurrentSpeedMps = 0f;
            CurrentSteerAngleDegrees = 0f;
            SlowLeaderTimerSeconds = 0f;
            OvertakeCooldownSeconds = 0f;
            YieldingTimerSeconds = 0f;
            StuckTimerSeconds = 0f;
            BrakeLightsActive = false;
            BrakeLightHoldTimerSeconds = 0f;
            PhysicalSpeedMps = 0f;
            StuckRecoveryCooldownSeconds = 0f;
            LastEvaluatedBranchFromLaneId = null;
            LastEvaluatedBranchSampleIndex = -1;
            HasLockedRouteDecision = false;
            LockedTransitionLaneId = null;
            InternalLeaderStuckTimerSeconds = 0f;
            OffRoadStuckTimerSeconds = 0f;
            LastCrossTrackErrorMeters = 0f;
            EvaluatedBranchLaneId = null;
            EvaluatedBranchMaxDistMeters = -1f;
            YieldIgnoreCooldownSeconds = 0f;
            CurrentLateralOffsetMeters = 0f;
            LastCompletedTransition = null;
            HornUrgeRemainingSeconds = 0f;
            LastCurveAndLimitEvalTick = -100;
            CachedAnticipatedLimitMps = 0f;
            CachedMaxNearCurvature = 0f;
            CachedAnticipatedCurveSpeedMps = float.MaxValue;
        }
    }
}
