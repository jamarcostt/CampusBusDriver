namespace CampusBusDriver.Core.Traffic.Simulation
{
    /// <summary>
    /// Orden de conducción inmutable generada por la IA para el adaptador visual/físico en Runtime.
    /// </summary>
    public readonly struct TrafficDriveCommand
    {
        public float TargetSpeedMps { get; }
        public float AccelerationMps2 { get; }
        public TrafficPoint3 TargetLookaheadPoint { get; }
        public float TargetSurfaceY { get; }
        public float SteerAngleDegrees { get; }
        public bool BrakeLightsOn { get; }
        public TrafficTurnSignal TurnSignal { get; }
        public bool HazardLightsOn { get; }
        public TrafficLodTier LodTier { get; }
        public TrafficPoint3 PathCenterPoint { get; }
        public TrafficPoint3 PathForwardXZ { get; }
        public float TargetPitchDegrees { get; }
        public TrafficPoint3 RearAxlePoint { get; }
        public TrafficPoint3 FrontAxlePoint { get; }

        public TrafficDriveCommand(
            float targetSpeedMps,
            float accelerationMps2,
            TrafficPoint3 targetLookaheadPoint,
            float targetSurfaceY,
            float steerAngleDegrees,
            bool brakeLightsOn,
            TrafficTurnSignal turnSignal,
            bool hazardLightsOn,
            TrafficLodTier lodTier)
            : this(
                targetSpeedMps,
                accelerationMps2,
                targetLookaheadPoint,
                targetSurfaceY,
                steerAngleDegrees,
                brakeLightsOn,
                turnSignal,
                hazardLightsOn,
                lodTier,
                targetLookaheadPoint,
                new TrafficPoint3(0f, 0f, 1f),
                0f)
        {
        }

        public TrafficDriveCommand(
            float targetSpeedMps,
            float accelerationMps2,
            TrafficPoint3 targetLookaheadPoint,
            float targetSurfaceY,
            float steerAngleDegrees,
            bool brakeLightsOn,
            TrafficTurnSignal turnSignal,
            bool hazardLightsOn,
            TrafficLodTier lodTier,
            TrafficPoint3 pathCenterPoint,
            TrafficPoint3 pathForwardXZ,
            float targetPitchDegrees,
            TrafficPoint3? rearAxlePoint = null,
            TrafficPoint3? frontAxlePoint = null)
        {
            TargetSpeedMps = targetSpeedMps < 0f ? 0f : targetSpeedMps;
            AccelerationMps2 = accelerationMps2;
            TargetLookaheadPoint = targetLookaheadPoint;
            TargetSurfaceY = targetSurfaceY;
            SteerAngleDegrees = steerAngleDegrees;
            BrakeLightsOn = brakeLightsOn;
            TurnSignal = turnSignal;
            HazardLightsOn = hazardLightsOn;
            LodTier = lodTier;
            PathCenterPoint = pathCenterPoint;
            TrafficPoint3 normFwd = pathForwardXZ.NormalizedXZ();
            PathForwardXZ = normFwd.LengthSquared > 1e-6f ? normFwd : new TrafficPoint3(0f, 0f, 1f);
            TargetPitchDegrees = targetPitchDegrees;
            RearAxlePoint = rearAxlePoint ?? (pathCenterPoint - PathForwardXZ * 1.34f);
            FrontAxlePoint = frontAxlePoint ?? (pathCenterPoint + PathForwardXZ * 1.34f);
        }

        public static TrafficDriveCommand Disabled(
            TrafficPoint3 position,
            TrafficPoint3 forwardXZ,
            TrafficLodTier lodTier = TrafficLodTier.Near)
        {
            TrafficPoint3 norm = forwardXZ.NormalizedXZ();
            if (norm.LengthSquared <= 1e-6f)
            {
                norm = new TrafficPoint3(0f, 0f, 1f);
            }

            return new TrafficDriveCommand(
                targetSpeedMps: 0f,
                accelerationMps2: 0f,
                targetLookaheadPoint: position + norm * 4f,
                targetSurfaceY: position.Y,
                steerAngleDegrees: 0f,
                brakeLightsOn: true,
                turnSignal: TrafficTurnSignal.Hazard,
                hazardLightsOn: true,
                lodTier: lodTier,
                pathCenterPoint: position,
                pathForwardXZ: norm,
                targetPitchDegrees: 0f,
                rearAxlePoint: position - norm * 1.34f,
                frontAxlePoint: position + norm * 1.34f);
        }
    }
}
