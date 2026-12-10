using System;

namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Parámetros calibrados e inmutables para la simulación pura de tráfico rodado.
    /// </summary>
    public sealed class TrafficSimulationTuning
    {
        public static TrafficSimulationTuning Default { get; } = new TrafficSimulationTuning();

        // Pool y densidad
        public int MaxActiveVehicles { get; }
        public int TargetActiveVehicles { get; }
        public int InitialPrepopulateCount { get; }
        public int ColorPaletteCount { get; }

        // Anillo de spawn
        public float MainRoadMinSpawnDistanceMeters { get; }
        public float MainRoadMaxSpawnDistanceMeters { get; }
        public float MainRoadExclusionRadiusMeters { get; }
        public float InitialPrepopulateMinDistanceMeters { get; }
        public float AfluenteEntryMinDistanceMeters { get; }
        public float AfluenteEntryMaxDistanceMeters { get; }
        public float MinInterVehicleSpawnSpacingMeters { get; }
        public float PreferOutOfViewSpawnRadiusMeters { get; }

        // Despawn
        public float MaxDespawnDistanceMeters { get; }
        public float BehindBusDespawnDistanceMeters { get; }
        public float DisabledDespawnDistanceMeters { get; }
        public float StuckDespawnSeconds { get; }
        public float RepositionClearRadiusMeters { get; }

        // Afluentes opcionales
        public bool EnableAfluenteSpawning { get; }
        public float AfluenteSpawnProbability { get; }
        public bool EnableAfluenteExits { get; }
        public float AfluenteExitProbability { get; }
        public float MainRoadRouteWeight { get; }

        // Velocidades y confort
        public float MinSpeedFactor { get; }
        public float MaxSpeedFactor { get; }
        public float SpeedLookaheadHorizonMeters { get; }
        public float ComfortAccelerationMps2 { get; }
        public float ComfortDecelerationMps2 { get; }
        public float MaxEmergencyDecelerationMps2 { get; }
        public float MaxLateralAccelerationMps2 { get; }
        public float MinRoundaboutSpeedLimitKmh { get; }
        public float FreeRoadDecelerationMps2 { get; }

        // IDM y dimensiones sedán
        public float VehicleLengthMeters { get; }
        public float VehicleWidthMeters { get; }
        public float MinFollowingGapMeters { get; }
        public float DesiredTimeHeadwaySeconds { get; }
        public float MinTurningRadiusMeters { get; }
        public float WheelbaseMeters { get; }
        public float MaxSteerAngleDegrees { get; }
        public float MaxSteerRateDegreesPerSecond { get; }
        public float MaxOrganicLateralOffsetMeters { get; }
        public float CrossTrackCorrectionGain { get; }
        public float MaxLateralCorrectionSpeedMps { get; }

        // Adelantamientos
        public float OvertakeSpeedRatioThreshold { get; }
        public float OvertakePatienceSeconds { get; }
        public float StoppedLeaderOvertakePatienceSeconds { get; }
        public float OvertakeCooldownSeconds { get; }
        public float LaneChangeDurationSeconds { get; }
        public float AdjacentLaneRearClearanceMeters { get; }
        public float AdjacentLaneFrontClearanceMeters { get; }
        public float MinDistanceBeforeTransitionToStartOvertakeMeters { get; }

        // Prioridades y anti-deadlock
        public float RoundaboutYieldApproachMeters { get; }
        public float RoundaboutConflictLookbackMeters { get; }
        public float BranchEntryYieldApproachMeters { get; }
        public float BranchEntryConflictLookbackMeters { get; }
        public float MergeConflictHorizonMeters { get; }
        public float DeadlockYieldTimeoutSeconds { get; }

        // Señalización y luces
        public float TurnSignalApproachDistanceMeters { get; }
        public float BrakeLightOnAccelThreshold { get; }
        public float BrakeLightOffAccelThreshold { get; }
        public float BrakeLightMinHoldSeconds { get; }

        // LOD
        public float NearLodDistanceMeters { get; }
        public float MediumLodDistanceMeters { get; }
        public int MediumLodDecisionIntervalTicks { get; }

        // Modificadores de evento diario
        public float EventSpeedScale { get; }

        // Afluentes de tránsito, reparto bidireccional, anti-deadlock, Pure Pursuit y pre-posicionamiento
        public float AfluenteTransitConnectorProbability { get; }
        public float OppositeDirectionSpawnProbability { get; }
        public float MaxOppositeDirectionShare { get; }
        public float RoundaboutSpatialConeDistanceMeters { get; }
        public float InternalDeadlockTimeoutSeconds { get; }
        public float MinPurePursuitLookaheadMeters { get; }
        public float MaxPurePursuitLookaheadMeters { get; }
        public float BifurcationPrepositionStartMeters { get; }
        public float BifurcationPrepositionBailoutMeters { get; }
        public float CurvatureAnticipationHorizonMeters { get; }
        public float YieldBlockerSlowSpeedThresholdMps { get; }
        public float YieldSafetyReleaseTimeoutSeconds { get; }
        public float StanleyCrossTrackGain { get; }
        public float OffRoadRecoveryThresholdMeters { get; }
        public float OffRoadStuckDespawnSeconds { get; }

        // Seguimiento de dos ejes, cono de emergencia IA, cooldown anti-deadlock y pre-posicionamiento afluente
        public float YieldIgnoreCooldownSeconds { get; }
        public float TwoAxleBoundarySmoothingMeters { get; }
        public float AiEmergencyConeDistanceMeters { get; }
        public float AiEmergencyConeHalfWidthMeters { get; }
        public float AiEmergencyConeMinDotXZ { get; }
        public float AfluentePrepositionProbability { get; }

        // Convergencia en entradas de rotonda y suavizado visual/cinemático (EXT-17 / TEC-01)
        public float RoundaboutEntryConvergenceProximityMeters { get; }
        public float YawSmoothingTimeSeconds { get; }
        public float MaxYawRateDegreesPerSecond { get; }
        public float SuspensionSmoothingFrequencyHz { get; }
        public float MaxAxleVerticalSpeedMps { get; }
        public float VerticalFollowGain { get; }
        public float MaxVerticalFollowSpeedMps { get; }
        public float MaxGroundStepSpikeMeters { get; }
        public float RoundaboutStopLineSetbackMeters { get; }
        public float BranchEntryStopLineSetbackMeters { get; }
        public float PedestrianPreWarnSeconds { get; }
        public float PedestrianStopMarginMeters { get; }
        public float PedestrianSpatialConeDistanceMeters { get; }
        public int MaxConsecutiveGroundSpikeRejects { get; }
        public float GroundSurfaceMinNormalY { get; }
        public float GroundMaxSplineDeviationMeters { get; }
        public float PedestrianObstacleRadiusMeters { get; }
        public float PedestrianTrajectoryLookaheadStep1Meters { get; }
        public float PedestrianTrajectoryLookaheadStep2Meters { get; }
        public float PedestrianWaitingLookaheadMeters { get; }
        public float PedestrianConeLateralMarginMeters { get; }

        // Claxon y urgencia de despeje
        public float HornUrgeDurationSeconds { get; }
        public float HornUrgeAccelerationMultiplier { get; }
        public float HornMinRangeMeters { get; }
        public float HornMaxRangeMeters { get; }
        public float HornSpeedRangeSeconds { get; }
        public float HornUrgeSpeedBonusKmh { get; }

        public TrafficSimulationTuning(
            int maxActiveVehicles = 17,
            int targetActiveVehicles = 13,
            int initialPrepopulateCount = 9,
            int colorPaletteCount = 8,
            float mainRoadMinSpawnDistanceMeters = 65f,
            float mainRoadMaxSpawnDistanceMeters = 210f,
            float mainRoadExclusionRadiusMeters = 55f,
            float initialPrepopulateMinDistanceMeters = 45f,
            float afluenteEntryMinDistanceMeters = 35f,
            float afluenteEntryMaxDistanceMeters = 130f,
            float minInterVehicleSpawnSpacingMeters = 28f,
            float preferOutOfViewSpawnRadiusMeters = 120f,
            float maxDespawnDistanceMeters = 250f,
            float behindBusDespawnDistanceMeters = 110f,
            float disabledDespawnDistanceMeters = 130f,
            float stuckDespawnSeconds = 25f,
            float repositionClearRadiusMeters = 15f,
            bool enableAfluenteSpawning = true,
            float afluenteSpawnProbability = 0.35f,
            bool enableAfluenteExits = true,
            float afluenteExitProbability = 0.30f,
            float mainRoadRouteWeight = 0.80f,
            float minSpeedFactor = 0.50f,
            float maxSpeedFactor = 1.00f,
            float speedLookaheadHorizonMeters = 30f,
            float comfortAccelerationMps2 = 3.0f,
            float comfortDecelerationMps2 = 3.8f,
            float maxEmergencyDecelerationMps2 = 8.5f,
            float maxLateralAccelerationMps2 = 5.8f,
            float vehicleLengthMeters = 4.35f,
            float vehicleWidthMeters = 1.80f,
            float minFollowingGapMeters = 3.5f,
            float desiredTimeHeadwaySeconds = 1.4f,
            float minTurningRadiusMeters = 5.5f,
            float wheelbaseMeters = 2.68f,
            float maxSteerAngleDegrees = 42f,
            float maxSteerRateDegreesPerSecond = 260f,
            float maxOrganicLateralOffsetMeters = 0.04f,
            float overtakeSpeedRatioThreshold = 0.85f,
            float overtakePatienceSeconds = 0.85f,
            float overtakeCooldownSeconds = 4.0f,
            float laneChangeDurationSeconds = 2.4f,
            float adjacentLaneRearClearanceMeters = 14f,
            float adjacentLaneFrontClearanceMeters = 20f,
            float minDistanceBeforeTransitionToStartOvertakeMeters = 25f,
            float roundaboutYieldApproachMeters = 25.0f,
            float roundaboutConflictLookbackMeters = 16f,
            float branchEntryYieldApproachMeters = 18.0f,
            float branchEntryConflictLookbackMeters = 16f,
            float mergeConflictHorizonMeters = 20f,
            float deadlockYieldTimeoutSeconds = 2.0f,
            float nearLodDistanceMeters = 85f,
            float mediumLodDistanceMeters = 170f,
            int mediumLodDecisionIntervalTicks = 3,
            float minRoundaboutSpeedLimitKmh = 50f,
            float freeRoadDecelerationMps2 = 2.4f,
            float crossTrackCorrectionGain = 2.8f,
            float maxLateralCorrectionSpeedMps = 3.2f,
            float stoppedLeaderOvertakePatienceSeconds = 0.25f,
            float turnSignalApproachDistanceMeters = 18f,
            float brakeLightOnAccelThreshold = -1.1f,
            float brakeLightOffAccelThreshold = -0.35f,
            float brakeLightMinHoldSeconds = 0.25f,
            float eventSpeedScale = 1.0f,
            float afluenteTransitConnectorProbability = 0.40f,
            float oppositeDirectionSpawnProbability = 0.22f,
            float maxOppositeDirectionShare = 0.25f,
            float roundaboutSpatialConeDistanceMeters = 11.0f,
            float internalDeadlockTimeoutSeconds = 2.5f,
            float minPurePursuitLookaheadMeters = 4.2f,
            float maxPurePursuitLookaheadMeters = 10.5f,
            float bifurcationPrepositionStartMeters = 80f,
            float bifurcationPrepositionBailoutMeters = 22f,
            float curvatureAnticipationHorizonMeters = 45f,
            float yieldBlockerSlowSpeedThresholdMps = 0.8f,
            float yieldSafetyReleaseTimeoutSeconds = 3.5f,
            float stanleyCrossTrackGain = 2.1f,
            float offRoadRecoveryThresholdMeters = 1.25f,
            float offRoadStuckDespawnSeconds = 6.0f,
            float yieldIgnoreCooldownSeconds = 3.0f,
            float twoAxleBoundarySmoothingMeters = 2.75f,
            float aiEmergencyConeDistanceMeters = 6.5f,
            float aiEmergencyConeHalfWidthMeters = 1.05f,
            float aiEmergencyConeMinDotXZ = 0.75f,
            float afluentePrepositionProbability = 0.30f,
            float roundaboutEntryConvergenceProximityMeters = 10.0f,
            float yawSmoothingTimeSeconds = 0.015f,
            float maxYawRateDegreesPerSecond = 450f,
            float suspensionSmoothingFrequencyHz = 14.0f,
            float maxAxleVerticalSpeedMps = 2.5f,
            float verticalFollowGain = 18.0f,
            float maxVerticalFollowSpeedMps = 2.5f,
            float maxGroundStepSpikeMeters = 0.18f,
            float roundaboutStopLineSetbackMeters = 4.0f,
            float branchEntryStopLineSetbackMeters = 3.2f,
            float pedestrianPreWarnSeconds = 0.6f,
            float pedestrianStopMarginMeters = 5.5f,
            float pedestrianSpatialConeDistanceMeters = 40.0f,
            int maxConsecutiveGroundSpikeRejects = 2,
            float groundSurfaceMinNormalY = 0.55f,
            float groundMaxSplineDeviationMeters = 0.45f,
            float pedestrianObstacleRadiusMeters = 0.80f,
            float pedestrianTrajectoryLookaheadStep1Meters = 1.4f,
            float pedestrianTrajectoryLookaheadStep2Meters = 2.8f,
            float pedestrianWaitingLookaheadMeters = 1.2f,
            float pedestrianConeLateralMarginMeters = 1.05f,
            float hornUrgeDurationSeconds = 9.0f,
            float hornUrgeAccelerationMultiplier = 1.45f,
            float hornMinRangeMeters = 22f,
            float hornMaxRangeMeters = 75f,
            float hornSpeedRangeSeconds = 2.6f,
            float hornUrgeSpeedBonusKmh = 5.0f)
        {
            MaxActiveVehicles = maxActiveVehicles;
            TargetActiveVehicles = targetActiveVehicles;
            InitialPrepopulateCount = initialPrepopulateCount;
            ColorPaletteCount = colorPaletteCount;
            MainRoadMinSpawnDistanceMeters = mainRoadMinSpawnDistanceMeters;
            MainRoadMaxSpawnDistanceMeters = mainRoadMaxSpawnDistanceMeters;
            MainRoadExclusionRadiusMeters = mainRoadExclusionRadiusMeters;
            InitialPrepopulateMinDistanceMeters = initialPrepopulateMinDistanceMeters;
            AfluenteEntryMinDistanceMeters = afluenteEntryMinDistanceMeters;
            AfluenteEntryMaxDistanceMeters = afluenteEntryMaxDistanceMeters;
            MinInterVehicleSpawnSpacingMeters = minInterVehicleSpawnSpacingMeters;
            PreferOutOfViewSpawnRadiusMeters = preferOutOfViewSpawnRadiusMeters;
            MaxDespawnDistanceMeters = maxDespawnDistanceMeters;
            BehindBusDespawnDistanceMeters = behindBusDespawnDistanceMeters;
            DisabledDespawnDistanceMeters = disabledDespawnDistanceMeters;
            StuckDespawnSeconds = stuckDespawnSeconds;
            RepositionClearRadiusMeters = repositionClearRadiusMeters;
            EnableAfluenteSpawning = enableAfluenteSpawning;
            AfluenteSpawnProbability = afluenteSpawnProbability;
            EnableAfluenteExits = enableAfluenteExits;
            AfluenteExitProbability = afluenteExitProbability;
            MainRoadRouteWeight = mainRoadRouteWeight;
            MinSpeedFactor = minSpeedFactor;
            MaxSpeedFactor = maxSpeedFactor;
            SpeedLookaheadHorizonMeters = speedLookaheadHorizonMeters;
            ComfortAccelerationMps2 = comfortAccelerationMps2;
            ComfortDecelerationMps2 = comfortDecelerationMps2;
            MaxEmergencyDecelerationMps2 = maxEmergencyDecelerationMps2;
            MaxLateralAccelerationMps2 = maxLateralAccelerationMps2;
            VehicleLengthMeters = vehicleLengthMeters;
            VehicleWidthMeters = vehicleWidthMeters;
            MinFollowingGapMeters = minFollowingGapMeters;
            DesiredTimeHeadwaySeconds = desiredTimeHeadwaySeconds;
            MinTurningRadiusMeters = minTurningRadiusMeters;
            WheelbaseMeters = wheelbaseMeters;
            MaxSteerAngleDegrees = maxSteerAngleDegrees;
            MaxSteerRateDegreesPerSecond = maxSteerRateDegreesPerSecond;
            MaxOrganicLateralOffsetMeters = maxOrganicLateralOffsetMeters;
            OvertakeSpeedRatioThreshold = overtakeSpeedRatioThreshold;
            OvertakePatienceSeconds = overtakePatienceSeconds;
            OvertakeCooldownSeconds = overtakeCooldownSeconds;
            LaneChangeDurationSeconds = laneChangeDurationSeconds;
            AdjacentLaneRearClearanceMeters = adjacentLaneRearClearanceMeters;
            AdjacentLaneFrontClearanceMeters = adjacentLaneFrontClearanceMeters;
            MinDistanceBeforeTransitionToStartOvertakeMeters = minDistanceBeforeTransitionToStartOvertakeMeters;
            RoundaboutYieldApproachMeters = roundaboutYieldApproachMeters;
            RoundaboutConflictLookbackMeters = roundaboutConflictLookbackMeters;
            BranchEntryYieldApproachMeters = branchEntryYieldApproachMeters;
            BranchEntryConflictLookbackMeters = branchEntryConflictLookbackMeters;
            MergeConflictHorizonMeters = mergeConflictHorizonMeters;
            DeadlockYieldTimeoutSeconds = deadlockYieldTimeoutSeconds;
            NearLodDistanceMeters = nearLodDistanceMeters;
            MediumLodDistanceMeters = mediumLodDistanceMeters;
            MediumLodDecisionIntervalTicks = mediumLodDecisionIntervalTicks < 1 ? 1 : mediumLodDecisionIntervalTicks;
            MinRoundaboutSpeedLimitKmh = minRoundaboutSpeedLimitKmh;
            FreeRoadDecelerationMps2 = freeRoadDecelerationMps2;
            CrossTrackCorrectionGain = crossTrackCorrectionGain;
            MaxLateralCorrectionSpeedMps = maxLateralCorrectionSpeedMps;
            StoppedLeaderOvertakePatienceSeconds = stoppedLeaderOvertakePatienceSeconds;
            TurnSignalApproachDistanceMeters = turnSignalApproachDistanceMeters;
            BrakeLightOnAccelThreshold = brakeLightOnAccelThreshold;
            BrakeLightOffAccelThreshold = brakeLightOffAccelThreshold;
            BrakeLightMinHoldSeconds = brakeLightMinHoldSeconds;
            EventSpeedScale = eventSpeedScale < 0.5f ? 0.5f : (eventSpeedScale > 1.2f ? 1.2f : eventSpeedScale);
            AfluenteTransitConnectorProbability = afluenteTransitConnectorProbability;
            OppositeDirectionSpawnProbability = oppositeDirectionSpawnProbability;
            MaxOppositeDirectionShare = maxOppositeDirectionShare;
            RoundaboutSpatialConeDistanceMeters = roundaboutSpatialConeDistanceMeters;
            InternalDeadlockTimeoutSeconds = internalDeadlockTimeoutSeconds;
            MinPurePursuitLookaheadMeters = minPurePursuitLookaheadMeters;
            MaxPurePursuitLookaheadMeters = Math.Max(minPurePursuitLookaheadMeters, maxPurePursuitLookaheadMeters);
            BifurcationPrepositionStartMeters = bifurcationPrepositionStartMeters;
            BifurcationPrepositionBailoutMeters = bifurcationPrepositionBailoutMeters;
            CurvatureAnticipationHorizonMeters = curvatureAnticipationHorizonMeters;
            YieldBlockerSlowSpeedThresholdMps = yieldBlockerSlowSpeedThresholdMps;
            YieldSafetyReleaseTimeoutSeconds = yieldSafetyReleaseTimeoutSeconds;
            StanleyCrossTrackGain = stanleyCrossTrackGain;
            OffRoadRecoveryThresholdMeters = offRoadRecoveryThresholdMeters;
            OffRoadStuckDespawnSeconds = offRoadStuckDespawnSeconds;
            YieldIgnoreCooldownSeconds = yieldIgnoreCooldownSeconds < 0f ? 0f : yieldIgnoreCooldownSeconds;
            TwoAxleBoundarySmoothingMeters = twoAxleBoundarySmoothingMeters < 0f ? 0f : twoAxleBoundarySmoothingMeters;
            AiEmergencyConeDistanceMeters = aiEmergencyConeDistanceMeters < 1f ? 1f : aiEmergencyConeDistanceMeters;
            AiEmergencyConeHalfWidthMeters = aiEmergencyConeHalfWidthMeters < 0.2f ? 0.2f : aiEmergencyConeHalfWidthMeters;
            AiEmergencyConeMinDotXZ = aiEmergencyConeMinDotXZ;
            AfluentePrepositionProbability = afluentePrepositionProbability < 0f ? 0f : (afluentePrepositionProbability > 1f ? 1f : afluentePrepositionProbability);
            RoundaboutEntryConvergenceProximityMeters = roundaboutEntryConvergenceProximityMeters < 0f ? 0f : roundaboutEntryConvergenceProximityMeters;
            YawSmoothingTimeSeconds = yawSmoothingTimeSeconds < 0f ? 0f : yawSmoothingTimeSeconds;
            MaxYawRateDegreesPerSecond = maxYawRateDegreesPerSecond < 1f ? 1f : maxYawRateDegreesPerSecond;
            SuspensionSmoothingFrequencyHz = suspensionSmoothingFrequencyHz < 0.1f ? 0.1f : suspensionSmoothingFrequencyHz;
            MaxAxleVerticalSpeedMps = maxAxleVerticalSpeedMps < 0.1f ? 0.1f : maxAxleVerticalSpeedMps;
            VerticalFollowGain = verticalFollowGain < 0f ? 0f : verticalFollowGain;
            MaxVerticalFollowSpeedMps = maxVerticalFollowSpeedMps < 0.1f ? 0.1f : maxVerticalFollowSpeedMps;
            MaxGroundStepSpikeMeters = maxGroundStepSpikeMeters < 0.01f ? 0.01f : maxGroundStepSpikeMeters;
            RoundaboutStopLineSetbackMeters = roundaboutStopLineSetbackMeters < 0f ? 0f : roundaboutStopLineSetbackMeters;
            BranchEntryStopLineSetbackMeters = branchEntryStopLineSetbackMeters < 0f ? 0f : branchEntryStopLineSetbackMeters;
            PedestrianPreWarnSeconds = pedestrianPreWarnSeconds < 0f ? 0f : pedestrianPreWarnSeconds;
            PedestrianStopMarginMeters = pedestrianStopMarginMeters < 0f ? 0f : pedestrianStopMarginMeters;
            PedestrianSpatialConeDistanceMeters = pedestrianSpatialConeDistanceMeters < 1f ? 1f : pedestrianSpatialConeDistanceMeters;
            MaxConsecutiveGroundSpikeRejects = maxConsecutiveGroundSpikeRejects < 0 ? 0 : maxConsecutiveGroundSpikeRejects;
            GroundSurfaceMinNormalY = groundSurfaceMinNormalY < 0f ? 0f : (groundSurfaceMinNormalY > 1f ? 1f : groundSurfaceMinNormalY);
            GroundMaxSplineDeviationMeters = groundMaxSplineDeviationMeters < 0.05f ? 0.05f : groundMaxSplineDeviationMeters;
            PedestrianObstacleRadiusMeters = pedestrianObstacleRadiusMeters < 0.1f ? 0.1f : pedestrianObstacleRadiusMeters;
            PedestrianTrajectoryLookaheadStep1Meters = pedestrianTrajectoryLookaheadStep1Meters < 0f ? 0f : pedestrianTrajectoryLookaheadStep1Meters;
            PedestrianTrajectoryLookaheadStep2Meters = pedestrianTrajectoryLookaheadStep2Meters < 0f ? 0f : pedestrianTrajectoryLookaheadStep2Meters;
            PedestrianWaitingLookaheadMeters = pedestrianWaitingLookaheadMeters < 0f ? 0f : pedestrianWaitingLookaheadMeters;
            PedestrianConeLateralMarginMeters = pedestrianConeLateralMarginMeters < 0.2f ? 0.2f : pedestrianConeLateralMarginMeters;
            HornUrgeDurationSeconds = hornUrgeDurationSeconds < 0f ? 0f : hornUrgeDurationSeconds;
            HornUrgeAccelerationMultiplier = hornUrgeAccelerationMultiplier < 1f ? 1f : hornUrgeAccelerationMultiplier;
            HornMinRangeMeters = hornMinRangeMeters < 1f ? 1f : hornMinRangeMeters;
            HornMaxRangeMeters = Math.Max(HornMinRangeMeters, hornMaxRangeMeters);
            HornSpeedRangeSeconds = hornSpeedRangeSeconds < 0f ? 0f : hornSpeedRangeSeconds;
            HornUrgeSpeedBonusKmh = hornUrgeSpeedBonusKmh < 0f ? 0f : hornUrgeSpeedBonusKmh;
        }

        public TrafficSimulationTuning WithEventModifiers(
            double trafficDensityMultiplier,
            double speedLimitOffsetKmh,
            int poolCapacity)
        {
            int scaledTarget = Math.Max(4, Math.Min(Math.Max(4, poolCapacity), (int)Math.Round(TargetActiveVehicles * trafficDensityMultiplier)));
            int scaledMax = Math.Max(scaledTarget, Math.Min(Math.Max(scaledTarget, poolCapacity), Math.Max(MaxActiveVehicles, scaledTarget + 2)));
            int scaledPrepop = Math.Max(2, Math.Min(scaledTarget, (int)Math.Round(InitialPrepopulateCount * trafficDensityMultiplier)));
            float speedScale = speedLimitOffsetKmh < 0.0
                ? Math.Max(0.75f, Math.Min(1.0f, 1.0f + (float)(speedLimitOffsetKmh / 100.0)))
                : 1.0f;

            return new TrafficSimulationTuning(
                maxActiveVehicles: scaledMax,
                targetActiveVehicles: scaledTarget,
                initialPrepopulateCount: scaledPrepop,
                colorPaletteCount: ColorPaletteCount,
                mainRoadMinSpawnDistanceMeters: MainRoadMinSpawnDistanceMeters,
                mainRoadMaxSpawnDistanceMeters: MainRoadMaxSpawnDistanceMeters,
                mainRoadExclusionRadiusMeters: MainRoadExclusionRadiusMeters,
                initialPrepopulateMinDistanceMeters: InitialPrepopulateMinDistanceMeters,
                afluenteEntryMinDistanceMeters: AfluenteEntryMinDistanceMeters,
                afluenteEntryMaxDistanceMeters: AfluenteEntryMaxDistanceMeters,
                minInterVehicleSpawnSpacingMeters: MinInterVehicleSpawnSpacingMeters,
                preferOutOfViewSpawnRadiusMeters: PreferOutOfViewSpawnRadiusMeters,
                maxDespawnDistanceMeters: MaxDespawnDistanceMeters,
                behindBusDespawnDistanceMeters: BehindBusDespawnDistanceMeters,
                disabledDespawnDistanceMeters: DisabledDespawnDistanceMeters,
                stuckDespawnSeconds: StuckDespawnSeconds,
                repositionClearRadiusMeters: RepositionClearRadiusMeters,
                enableAfluenteSpawning: EnableAfluenteSpawning,
                afluenteSpawnProbability: AfluenteSpawnProbability,
                enableAfluenteExits: EnableAfluenteExits,
                afluenteExitProbability: AfluenteExitProbability,
                mainRoadRouteWeight: MainRoadRouteWeight,
                minSpeedFactor: MinSpeedFactor,
                maxSpeedFactor: MaxSpeedFactor,
                speedLookaheadHorizonMeters: SpeedLookaheadHorizonMeters,
                comfortAccelerationMps2: ComfortAccelerationMps2,
                comfortDecelerationMps2: ComfortDecelerationMps2,
                maxEmergencyDecelerationMps2: MaxEmergencyDecelerationMps2,
                maxLateralAccelerationMps2: MaxLateralAccelerationMps2,
                vehicleLengthMeters: VehicleLengthMeters,
                vehicleWidthMeters: VehicleWidthMeters,
                minFollowingGapMeters: MinFollowingGapMeters,
                desiredTimeHeadwaySeconds: DesiredTimeHeadwaySeconds,
                minTurningRadiusMeters: MinTurningRadiusMeters,
                wheelbaseMeters: WheelbaseMeters,
                maxSteerAngleDegrees: MaxSteerAngleDegrees,
                maxSteerRateDegreesPerSecond: MaxSteerRateDegreesPerSecond,
                maxOrganicLateralOffsetMeters: MaxOrganicLateralOffsetMeters,
                overtakeSpeedRatioThreshold: OvertakeSpeedRatioThreshold,
                overtakePatienceSeconds: OvertakePatienceSeconds,
                overtakeCooldownSeconds: OvertakeCooldownSeconds,
                laneChangeDurationSeconds: LaneChangeDurationSeconds,
                adjacentLaneRearClearanceMeters: AdjacentLaneRearClearanceMeters,
                adjacentLaneFrontClearanceMeters: AdjacentLaneFrontClearanceMeters,
                minDistanceBeforeTransitionToStartOvertakeMeters: MinDistanceBeforeTransitionToStartOvertakeMeters,
                roundaboutYieldApproachMeters: RoundaboutYieldApproachMeters,
                roundaboutConflictLookbackMeters: RoundaboutConflictLookbackMeters,
                branchEntryYieldApproachMeters: BranchEntryYieldApproachMeters,
                branchEntryConflictLookbackMeters: BranchEntryConflictLookbackMeters,
                mergeConflictHorizonMeters: MergeConflictHorizonMeters,
                deadlockYieldTimeoutSeconds: DeadlockYieldTimeoutSeconds,
                nearLodDistanceMeters: NearLodDistanceMeters,
                mediumLodDistanceMeters: MediumLodDistanceMeters,
                mediumLodDecisionIntervalTicks: MediumLodDecisionIntervalTicks,
                minRoundaboutSpeedLimitKmh: MinRoundaboutSpeedLimitKmh,
                freeRoadDecelerationMps2: FreeRoadDecelerationMps2,
                crossTrackCorrectionGain: CrossTrackCorrectionGain,
                maxLateralCorrectionSpeedMps: MaxLateralCorrectionSpeedMps,
                stoppedLeaderOvertakePatienceSeconds: StoppedLeaderOvertakePatienceSeconds,
                turnSignalApproachDistanceMeters: TurnSignalApproachDistanceMeters,
                brakeLightOnAccelThreshold: BrakeLightOnAccelThreshold,
                brakeLightOffAccelThreshold: BrakeLightOffAccelThreshold,
                brakeLightMinHoldSeconds: BrakeLightMinHoldSeconds,
                eventSpeedScale: speedScale,
                afluenteTransitConnectorProbability: AfluenteTransitConnectorProbability,
                oppositeDirectionSpawnProbability: OppositeDirectionSpawnProbability,
                maxOppositeDirectionShare: MaxOppositeDirectionShare,
                roundaboutSpatialConeDistanceMeters: RoundaboutSpatialConeDistanceMeters,
                internalDeadlockTimeoutSeconds: InternalDeadlockTimeoutSeconds,
                minPurePursuitLookaheadMeters: MinPurePursuitLookaheadMeters,
                maxPurePursuitLookaheadMeters: MaxPurePursuitLookaheadMeters,
                bifurcationPrepositionStartMeters: BifurcationPrepositionStartMeters,
                bifurcationPrepositionBailoutMeters: BifurcationPrepositionBailoutMeters,
                curvatureAnticipationHorizonMeters: CurvatureAnticipationHorizonMeters,
                yieldBlockerSlowSpeedThresholdMps: YieldBlockerSlowSpeedThresholdMps,
                yieldSafetyReleaseTimeoutSeconds: YieldSafetyReleaseTimeoutSeconds,
                stanleyCrossTrackGain: StanleyCrossTrackGain,
                offRoadRecoveryThresholdMeters: OffRoadRecoveryThresholdMeters,
                offRoadStuckDespawnSeconds: OffRoadStuckDespawnSeconds,
                yieldIgnoreCooldownSeconds: YieldIgnoreCooldownSeconds,
                twoAxleBoundarySmoothingMeters: TwoAxleBoundarySmoothingMeters,
                aiEmergencyConeDistanceMeters: AiEmergencyConeDistanceMeters,
                aiEmergencyConeHalfWidthMeters: AiEmergencyConeHalfWidthMeters,
                aiEmergencyConeMinDotXZ: AiEmergencyConeMinDotXZ,
                afluentePrepositionProbability: AfluentePrepositionProbability,
                roundaboutEntryConvergenceProximityMeters: RoundaboutEntryConvergenceProximityMeters,
                yawSmoothingTimeSeconds: YawSmoothingTimeSeconds,
                maxYawRateDegreesPerSecond: MaxYawRateDegreesPerSecond,
                suspensionSmoothingFrequencyHz: SuspensionSmoothingFrequencyHz,
                maxAxleVerticalSpeedMps: MaxAxleVerticalSpeedMps,
                verticalFollowGain: VerticalFollowGain,
                maxVerticalFollowSpeedMps: MaxVerticalFollowSpeedMps,
                maxGroundStepSpikeMeters: MaxGroundStepSpikeMeters,
                roundaboutStopLineSetbackMeters: RoundaboutStopLineSetbackMeters,
                branchEntryStopLineSetbackMeters: BranchEntryStopLineSetbackMeters,
                pedestrianPreWarnSeconds: PedestrianPreWarnSeconds,
                pedestrianStopMarginMeters: PedestrianStopMarginMeters,
                pedestrianSpatialConeDistanceMeters: PedestrianSpatialConeDistanceMeters,
                maxConsecutiveGroundSpikeRejects: MaxConsecutiveGroundSpikeRejects,
                groundSurfaceMinNormalY: GroundSurfaceMinNormalY,
                groundMaxSplineDeviationMeters: GroundMaxSplineDeviationMeters,
                pedestrianObstacleRadiusMeters: PedestrianObstacleRadiusMeters,
                pedestrianTrajectoryLookaheadStep1Meters: PedestrianTrajectoryLookaheadStep1Meters,
                pedestrianTrajectoryLookaheadStep2Meters: PedestrianTrajectoryLookaheadStep2Meters,
                pedestrianWaitingLookaheadMeters: PedestrianWaitingLookaheadMeters,
                pedestrianConeLateralMarginMeters: PedestrianConeLateralMarginMeters,
                hornUrgeDurationSeconds: HornUrgeDurationSeconds,
                hornUrgeAccelerationMultiplier: HornUrgeAccelerationMultiplier,
                hornMinRangeMeters: HornMinRangeMeters,
                hornMaxRangeMeters: HornMaxRangeMeters,
                hornSpeedRangeSeconds: HornSpeedRangeSeconds,
                hornUrgeSpeedBonusKmh: HornUrgeSpeedBonusKmh);
        }
    }
}
