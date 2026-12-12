using System;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Pedestrians;
using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Agente físico/visual de un vehículo de tráfico en escena: ejecuta las órdenes de conducción
    /// del núcleo puro sobre su <see cref="Rigidbody"/> y transiciona a siniestrado ante impactos fuertes.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class TrafficVehicleAgent : MonoBehaviour
    {
        public const float SedanMassKg = 1350f;
        public const float DisableImpactMinSpeedMps = 1.2f;
        public const float DisabledVehicleImpactMinSpeedMps = 3.5f;
        public const float DisabledLinearDamping = 0.65f;
        public const float DisabledAngularDamping = 0.95f;
        public const float LaunchBaseSpeedMps = 2.5f;
        public const float LaunchImpactSpeedScale = 1.15f;
        public const float LaunchMinSpeedMps = 3.8f;
        public const float LaunchMaxSpeedMps = 19.0f;
        public const float RearEndSeparationBonusMps = 3.0f;
        public const float LaunchMinUpwardSpeedMps = 0.6f;
        public const float LaunchUpwardImpactScale = 0.14f;
        public const float LaunchMaxUpwardSpeedMps = 2.6f;
        public const float MaxLaunchSpinRadPerSec = 5.0f;
        public const float MaxLaunchTiltRadPerSec = 1.2f;
        public const float GlanceOffMinLateralRatio = 0.30f;
        public const float RePushMinImpactSpeedMps = 1.0f;
        public const float RePushCooldownSeconds = 0.25f;
        public const float RePushBaseSpeedMps = 2.0f;
        public const float RePushImpactSpeedScale = 0.70f;
        public const float RePushMinSpeedMps = 2.8f;
        public const float RePushMaxSpeedMps = 11.0f;
        public const float RePushGlanceOffLateralRatio = 0.45f;
        public const float RePushMaxUpwardSpeedMps = 1.1f;
        public const float RePushMaxSpinRadPerSec = 3.0f;
        public const float LanSmoothingSeconds = 0.10f;
        public const float LanMaxExtrapolationSeconds = 0.22f;
        public const float LanSnapDistanceSq = 144f;
        public const float LanLocalImpactGraceSeconds = 0.55f;
        public static readonly Vector3 CenterOfMassOffset = new Vector3(0f, 0.35f, 0f);
        public static readonly Vector3 DrivingColliderCenter = new Vector3(0f, 0.80f, 0f);
        public static readonly Vector3 DrivingColliderSize = new Vector3(1.76f, 1.26f, 4.30f);
        public static readonly Vector3 DisabledColliderCenter = new Vector3(0f, 0.74f, 0f);
        public static readonly Vector3 DisabledColliderSize = new Vector3(1.80f, 1.38f, 4.35f);

        private static readonly RaycastHit[] _groundHits = new RaycastHit[16];

        private Rigidbody _rigidbody;
        private BoxCollider _boxCollider;
        private TrafficSedanVisual _visual;
        private float _smoothedRearY;
        private float _smoothedFrontY;
        private float _smoothedYawDegrees;
        private float _smoothedPitchDegrees;
        private bool _hasSmoothedGround;
        private bool _isFirstDriveTickAfterSpawn;
        private int _rearSpikeRejectCount;
        private int _frontSpikeRejectCount;
        private int _midRangeGroundSampleTickCounter;
        private int _farGroundSampleTickCounter;
        private float _lastRePushTime = float.NegativeInfinity;

        private bool _hasLanReplicatedPose;
        private Vector3 _lanTargetPosition;
        private Quaternion _lanTargetRotation = Quaternion.identity;
        private float _lanTargetSpeedMps;
        private float _lanExtrapolatedSeconds;
        private bool _lanBraking;
        private bool _lanDisabled;
        private TrafficTurnSignal _lanSignal;

        private int _lanPoolIndex = -1;
        private bool _isLanReplicatedClientAgent;
        private bool _isInLanLocalImpactGrace;
        private float _lanLocalImpactGraceRemaining;
        private Action<LanTrafficImpactEvent> _onLanClientImpactDetected;

        public TrafficVehicleState State { get; } = new TrafficVehicleState();
        public Rigidbody Rigidbody => EnsureComponents() ? _rigidbody : null;
        public BoxCollider BoxCollider => EnsureComponents() ? _boxCollider : null;
        public TrafficSedanVisual Visual => EnsureComponents() ? _visual : null;

        /// <summary>Indice del pool LAN asignado por el host (-1 si no aplica).</summary>
        public int LanPoolIndex => _lanPoolIndex;

        /// <summary>Indica si el agente es un proxy replicado en el cliente LAN.</summary>
        public bool IsLanReplicatedClientAgent => _isLanReplicatedClientAgent;

        /// <summary>Indica si el agente esta resolviendo localmente un impacto reciente.</summary>
        public bool IsInLanLocalImpactGrace => _isInLanLocalImpactGrace;

        public event Action<TrafficVehicleAgent> OnVehicleDisabledByCollision;

        private void Awake()
        {
            EnsureComponents();
            ConfigureRigidbodyDefaults();
        }

        /// <summary>
        /// Marca el agente como proxy replicado del cliente y registra el canal de impactos.
        /// </summary>
        public void ConfigureLanClientReplicationIdentity(
            int poolIndex,
            Action<LanTrafficImpactEvent> onImpactDetected)
        {
            _lanPoolIndex = poolIndex;
            _onLanClientImpactDetected = onImpactDetected;
            _isLanReplicatedClientAgent = true;
        }

        /// <summary>
        /// Activa el agente desde el pool en la posición, orientación y carril indicados.
        /// </summary>
        public void ActivateFromPool(int vehicleId, TrafficSpawnCandidate candidate)
        {
            EnsureComponents();
            ConfigureRigidbodyDefaults();

            if (_boxCollider != null)
            {
                _boxCollider.center = DrivingColliderCenter;
                _boxCollider.size = DrivingColliderSize;
            }

            Vector3 forward = new Vector3(candidate.ForwardXZ.X, 0f, candidate.ForwardXZ.Z);
            if (forward.sqrMagnitude <= 1e-6f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            Vector3 rawSpawnPos = new Vector3(candidate.Position.X, candidate.Position.Y, candidate.Position.Z);
            float wheelbase = TrafficSimulationTuning.Default.WheelbaseMeters;
            float halfWheelbase = wheelbase * 0.5f;
            float rearY = SampleGroundHeightY(
                rawSpawnPos - forward * halfWheelbase,
                candidate.Position.Y);
            float frontY = SampleGroundHeightY(
                rawSpawnPos + forward * halfWheelbase,
                candidate.Position.Y);

            Vector3 spawnPos = new Vector3(rawSpawnPos.x, (rearY + frontY) * 0.5f, rawSpawnPos.z);
            float spawnPitch = Mathf.Clamp(-Mathf.Atan2(frontY - rearY, wheelbase) * Mathf.Rad2Deg, -18f, 18f);
            float spawnYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            Quaternion spawnRot = Quaternion.Euler(spawnPitch, spawnYaw, 0f);

            _smoothedRearY = rearY;
            _smoothedFrontY = frontY;
            _smoothedYawDegrees = spawnYaw;
            _smoothedPitchDegrees = spawnPitch;
            _hasSmoothedGround = true;
            _isFirstDriveTickAfterSpawn = true;
            _rearSpikeRejectCount = 0;
            _frontSpikeRejectCount = 0;
            _midRangeGroundSampleTickCounter = 0;
            _farGroundSampleTickCounter = 0;
            _lastRePushTime = float.NegativeInfinity;

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int drivingLayer))
            {
                TrafficLayerNames.SetLayerRecursively(gameObject, drivingLayer);
            }

            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = false;
                _rigidbody.linearDamping = 0f;
                _rigidbody.angularDamping = 0.05f;
                _rigidbody.constraints = RigidbodyConstraints.None;
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.position = spawnPos;
                _rigidbody.rotation = spawnRot;
            }

            transform.SetPositionAndRotation(spawnPos, spawnRot);

            float initialSpeed = Mathf.Max(0f, candidate.SpeedLimitMps * candidate.SpeedFactor);
            State.ResetForSpawn(
                vehicleId,
                candidate.LaneId,
                candidate.DistanceAlongLaneMeters,
                new TrafficPoint3(spawnPos.x, spawnPos.y, spawnPos.z),
                new TrafficPoint3(forward.x, 0f, forward.z),
                initialSpeed,
                candidate.SpeedFactor,
                candidate.OrganicLateralOffsetMeters,
                candidate.ColorIndex);
            State.EvaluatedBranchMaxDistMeters = -1f;
            State.YieldIgnoreCooldownSeconds = 0f;
            State.CurrentLateralOffsetMeters = State.OrganicLateralOffsetMeters;

            _visual?.ResetVisualState();
            _visual?.ApplyColorIndex(candidate.ColorIndex);
            _visual?.UpdateVisuals(initialSpeed, 0f, false, TrafficTurnSignal.None, TrafficLodTier.Near, 0f, 0f);
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Detiene el agente y lo devuelve al pool inactivo.
        /// </summary>
        public void DeactivateToPool()
        {
            EnsureComponents();

            if (_rigidbody != null && !_rigidbody.isKinematic)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }

            _hasSmoothedGround = false;
            _isFirstDriveTickAfterSpawn = false;
            _smoothedPitchDegrees = 0f;
            _smoothedYawDegrees = 0f;
            _smoothedRearY = 0f;
            _smoothedFrontY = 0f;
            _rearSpikeRejectCount = 0;
            _frontSpikeRejectCount = 0;
            _midRangeGroundSampleTickCounter = 0;
            _farGroundSampleTickCounter = 0;
            _lastRePushTime = float.NegativeInfinity;

            _hasLanReplicatedPose = false;
            _lanTargetPosition = Vector3.zero;
            _lanTargetRotation = Quaternion.identity;
            _lanTargetSpeedMps = 0f;
            _lanExtrapolatedSeconds = 0f;
            _lanBraking = false;
            _lanDisabled = false;
            _lanSignal = TrafficTurnSignal.None;

            _isInLanLocalImpactGrace = false;
            _lanLocalImpactGraceRemaining = 0f;
            _isLanReplicatedClientAgent = false;
            _lanPoolIndex = -1;
            _onLanClientImpactDetected = null;

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int drivingLayer))
            {
                TrafficLayerNames.SetLayerRecursively(gameObject, drivingLayer);
            }

            State.Deactivate();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Aplica una pose replicada por red local: actualiza objetivos y, si ya habia pose previa, la interpola.
        /// </summary>
        public void ApplyReplicatedLanPose(LanTrafficVehiclePose pose, float fixedDeltaTime)
        {
            bool hadPose = _hasLanReplicatedPose;
            PushReplicatedLanPose(pose);

            if (hadPose)
            {
                StepLanReplication(fixedDeltaTime);
            }
        }

        /// <summary>
        /// Calcula la velocidad lineal de seguimiento del proxy replicado respetando el eje vertical real.
        /// </summary>
        internal static Vector3 ComputeLanReplicationLinearVelocity(
            Vector3 currentPosition,
            Vector3 targetPosition,
            float fixedDeltaTime,
            float targetSpeedMps,
            bool isDisabled)
        {
            float safeDt = Mathf.Max(fixedDeltaTime, LanSmoothingSeconds);
            Vector3 delta = targetPosition - currentPosition;
            Vector3 velXZ = Vector3.ClampMagnitude(
                new Vector3(delta.x, 0f, delta.z) / safeDt,
                Mathf.Max(30f, targetSpeedMps * 2.5f + 12f));
            float limitY = Mathf.Max(12f, targetSpeedMps * 0.6f + 6f);
            float vy = isDisabled
                ? Mathf.Clamp(delta.y / safeDt, -20f, 20f)
                : Mathf.Clamp(delta.y / safeDt, -limitY, limitY);
            return new Vector3(velXZ.x, vy, velXZ.z);
        }

        /// <summary>
        /// Registra una nueva pose objetivo replicada por el host y activa el agente como proxy cinematico.
        /// </summary>
        public void PushReplicatedLanPose(LanTrafficVehiclePose pose)
        {
            EnsureComponents();

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            bool disabled = (pose.ActiveFlags & 0x10) != 0;
            bool braking = (pose.ActiveFlags & 0x02) != 0;
            bool signalLeft = (pose.ActiveFlags & 0x04) != 0;
            bool signalRight = (pose.ActiveFlags & 0x08) != 0;
            int colorIndex = (pose.ActiveFlags >> 5) & 0x07;
            State.ColorIndex = colorIndex;

            _lanDisabled = disabled;
            _lanBraking = braking;
            _lanSignal = disabled
                ? TrafficTurnSignal.Hazard
                : signalLeft
                    ? TrafficTurnSignal.Left
                    : signalRight
                        ? TrafficTurnSignal.Right
                        : TrafficTurnSignal.None;

            State.Mode = disabled
                ? TrafficAgentMode.DisabledByCollision
                : TrafficAgentMode.Driving;

            if (_isInLanLocalImpactGrace && !disabled)
            {
                return;
            }

            if (disabled)
            {
                _isInLanLocalImpactGrace = false;
                _lanLocalImpactGraceRemaining = 0f;
            }

            if (!_hasLanReplicatedPose)
            {
                _visual?.ResetVisualState();

                if (!disabled)
                {
                    if (_boxCollider != null)
                    {
                        _boxCollider.center = DrivingColliderCenter;
                        _boxCollider.size = DrivingColliderSize;
                    }

                    if (_rigidbody != null)
                    {
                        _rigidbody.linearDamping = 0f;
                        _rigidbody.angularDamping = 0.05f;
                        _rigidbody.constraints = RigidbodyConstraints.None;
                    }

                    if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int drivingLayer))
                    {
                        TrafficLayerNames.SetLayerRecursively(gameObject, drivingLayer);
                    }
                }
            }

            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = disabled;
                _rigidbody.mass = SedanMassKg;
                _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            }

            Vector3 targetPosition = new Vector3(pose.PosX, pose.PosY, pose.PosZ);
            Quaternion targetRotation = Quaternion.Euler(pose.PitchDeg, pose.YawDeg, 0f);
            float speedMps = Mathf.Max(0f, pose.SpeedMps);

            Vector3 currentPosition = _rigidbody != null ? _rigidbody.position : transform.position;
            bool shouldSnap = !_hasLanReplicatedPose ||
                              (targetPosition - currentPosition).sqrMagnitude > LanSnapDistanceSq;

            _lanTargetPosition = targetPosition;
            _lanTargetRotation = targetRotation;
            _lanTargetSpeedMps = speedMps;
            _lanExtrapolatedSeconds = 0f;

            if (shouldSnap)
            {
                if (_rigidbody != null)
                {
                    _rigidbody.position = targetPosition;
                    _rigidbody.rotation = targetRotation;
                    _rigidbody.linearVelocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                }

                transform.SetPositionAndRotation(targetPosition, targetRotation);
            }

            Vector3 forward = targetRotation * Vector3.forward;
            State.Position = new TrafficPoint3(targetPosition.x, targetPosition.y, targetPosition.z);
            State.ForwardXZ = new TrafficPoint3(forward.x, 0f, forward.z);
            State.CurrentSpeedMps = speedMps;
            State.PhysicalSpeedMps = speedMps;
            State.BrakeLightsActive = braking;

            if (_visual != null && (!_hasLanReplicatedPose || _visual.AppliedColorIndex != colorIndex))
            {
                _visual.ApplyColorIndex(colorIndex);
            }

            _hasLanReplicatedPose = true;
        }

        /// <summary>
        /// Avanza la interpolacion del proxy replicado aplicando extrapolacion acotada por velocidad.
        /// </summary>
        public void StepLanReplication(float fixedDeltaTime)
        {
            if (!_hasLanReplicatedPose)
            {
                return;
            }

            EnsureComponents();

            float dt = fixedDeltaTime > 0f ? fixedDeltaTime : Time.fixedDeltaTime;

            if (_isInLanLocalImpactGrace)
            {
                _lanLocalImpactGraceRemaining = Mathf.Max(0f, _lanLocalImpactGraceRemaining - dt);
                if (_lanLocalImpactGraceRemaining <= 0f)
                {
                    _isInLanLocalImpactGrace = false;
                }

                if (_rigidbody != null)
                {
                    _rigidbody.isKinematic = false;
                    _rigidbody.useGravity = _lanDisabled;
                }

                SyncStateFromTransform();
                _visual?.UpdateVisuals(
                    _rigidbody != null ? _rigidbody.linearVelocity.magnitude : State.CurrentSpeedMps,
                    0f,
                    true,
                    TrafficTurnSignal.Hazard,
                    TrafficLodTier.Near,
                    dt,
                    0f);
                return;
            }

            Vector3 targetPosition = _lanTargetPosition;
            if (!_lanDisabled &&
                _lanTargetSpeedMps > 0.25f &&
                _lanExtrapolatedSeconds < LanMaxExtrapolationSeconds)
            {
                float remaining = Mathf.Min(LanMaxExtrapolationSeconds - _lanExtrapolatedSeconds, dt);
                if (remaining > 0f)
                {
                    targetPosition += _lanTargetRotation * Vector3.forward * (_lanTargetSpeedMps * remaining);
                    _lanExtrapolatedSeconds += remaining;
                }
            }

            bool usePhysics = Application.isPlaying && _rigidbody != null && !_rigidbody.isKinematic;
            if (usePhysics)
            {
                if ((targetPosition - _rigidbody.position).sqrMagnitude > LanSnapDistanceSq)
                {
                    _rigidbody.position = targetPosition;
                    _rigidbody.rotation = _lanTargetRotation;
                    _rigidbody.linearVelocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                    transform.SetPositionAndRotation(targetPosition, _lanTargetRotation);
                }
                else
                {
                    _rigidbody.linearVelocity = ComputeLanReplicationLinearVelocity(
                        _rigidbody.position,
                        targetPosition,
                        dt,
                        _lanTargetSpeedMps,
                        _lanDisabled);
                    _rigidbody.angularVelocity *= 0.5f;

                    float rotationAlpha = dt > 0f
                        ? Mathf.Clamp01(dt / Mathf.Max(LanSmoothingSeconds, 1e-4f))
                        : 1f;
                    _rigidbody.MoveRotation(Quaternion.Slerp(_rigidbody.rotation, _lanTargetRotation, rotationAlpha));
                }
            }
            else if (Application.isPlaying)
            {
                float rotationAlpha = dt > 0f
                    ? Mathf.Clamp01(dt / Mathf.Max(LanSmoothingSeconds, 1e-4f))
                    : 1f;
                Quaternion nextRotation = Quaternion.Slerp(transform.rotation, _lanTargetRotation, rotationAlpha);
                transform.SetPositionAndRotation(targetPosition, nextRotation);
            }
            else
            {
                transform.SetPositionAndRotation(targetPosition, _lanTargetRotation);
            }

            Vector3 forward = _lanTargetRotation * Vector3.forward;
            Vector3 currentPosition = _rigidbody != null ? _rigidbody.position : transform.position;
            State.Position = new TrafficPoint3(currentPosition.x, currentPosition.y, currentPosition.z);
            State.ForwardXZ = new TrafficPoint3(forward.x, 0f, forward.z);
            State.CurrentSpeedMps = _lanTargetSpeedMps;
            State.PhysicalSpeedMps = _lanTargetSpeedMps;
            State.BrakeLightsActive = _lanBraking;

            _visual?.UpdateVisuals(
                _lanTargetSpeedMps,
                0f,
                _lanBraking || _lanDisabled,
                _lanSignal,
                TrafficLodTier.Near,
                dt,
                0f);
        }

        /// <summary>
        /// Sobrecarga retrocompatible que delega en <see cref="ApplyDriveStep(TrafficDriveCommand, TrafficAgentBrain, TrafficSimulationTuning, ITrafficRandom, float, float, TrafficPathEvaluator)"/>.
        /// </summary>
        public void ApplyDriveStep(
            TrafficDriveCommand command,
            TrafficAgentBrain brain,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            float fixedDeltaTime,
            float distanceToBusMeters)
        {
            ApplyDriveStep(command, brain, tuning, rng, fixedDeltaTime, distanceToBusMeters, pathEvaluator: null);
        }

        /// <summary>
        /// Aplica el paso físico/visual de conducción o mantiene sincronizado el estado si está siniestrado.
        /// </summary>
        public void ApplyDriveStep(
            TrafficDriveCommand command,
            TrafficAgentBrain brain,
            TrafficSimulationTuning tuning,
            ITrafficRandom rng,
            float fixedDeltaTime,
            float distanceToBusMeters,
            TrafficPathEvaluator pathEvaluator)
        {
            if (State.Mode == TrafficAgentMode.Inactive)
            {
                return;
            }

            EnsureComponents();
            if (tuning == null) tuning = TrafficSimulationTuning.Default;
            float dt = fixedDeltaTime > 0f ? fixedDeltaTime : Time.fixedDeltaTime;

            if (State.Mode == TrafficAgentMode.DisabledByCollision)
            {
                SyncStateFromTransform();
                float rbSpeed = _rigidbody != null ? _rigidbody.linearVelocity.magnitude : 0f;
                State.PhysicalSpeedMps = rbSpeed;
                _visual?.UpdateVisuals(
                    rbSpeed,
                    0f,
                    true,
                    TrafficTurnSignal.Hazard,
                    command.LodTier,
                    dt,
                    distanceToBusMeters);
                return;
            }

            float currentSpeed = Mathf.Max(0f, State.CurrentSpeedMps);
            float desiredAccel = dt > 1e-5f ? (command.TargetSpeedMps - currentSpeed) / dt : 0f;
            float maxAccel = State.HornUrgeRemainingSeconds > 0f
                ? tuning.ComfortAccelerationMps2 * tuning.HornUrgeAccelerationMultiplier
                : tuning.ComfortAccelerationMps2;
            float clampedAccel = Mathf.Clamp(
                desiredAccel,
                -Mathf.Max(0.1f, tuning.MaxEmergencyDecelerationMps2),
                Mathf.Max(0.1f, maxAccel));
            float nextSpeed = Mathf.Max(0f, currentSpeed + clampedAccel * dt);

            brain?.AdvanceVehicleAlongPath(State, nextSpeed * dt, tuning, rng);

            TrafficTwoAxlePose pose = pathEvaluator != null
                ? pathEvaluator.EvaluateTwoAxlePose(
                    State,
                    tuning.WheelbaseMeters,
                    State.CurrentLateralOffsetMeters,
                    tuning.TwoAxleBoundarySmoothingMeters)
                : FallbackPose(command, tuning.WheelbaseMeters);

            float rawRearY;
            float rawFrontY;
            bool sampleGround;
            if (_isFirstDriveTickAfterSpawn || distanceToBusMeters <= 45f)
            {
                sampleGround = true;
            }
            else if (distanceToBusMeters <= 140f)
            {
                sampleGround = (_midRangeGroundSampleTickCounter++ & 1) == 0;
            }
            else
            {
                sampleGround = (_farGroundSampleTickCounter++ % 6) == 0;
            }
            if (sampleGround)
            {
                rawRearY = SampleGroundHeightY(
                    new Vector3(pose.RearAxlePoint.X, pose.RearAxlePoint.Y, pose.RearAxlePoint.Z),
                    pose.RearAxlePoint.Y,
                    _smoothedRearY,
                    _hasSmoothedGround,
                    tuning.MaxGroundStepSpikeMeters,
                    tuning.GroundSurfaceMinNormalY,
                    tuning.GroundMaxSplineDeviationMeters,
                    tuning.MaxConsecutiveGroundSpikeRejects,
                    ref _rearSpikeRejectCount);
                rawFrontY = SampleGroundHeightY(
                    new Vector3(pose.FrontAxlePoint.X, pose.FrontAxlePoint.Y, pose.FrontAxlePoint.Z),
                    pose.FrontAxlePoint.Y,
                    _smoothedFrontY,
                    _hasSmoothedGround,
                    tuning.MaxGroundStepSpikeMeters,
                    tuning.GroundSurfaceMinNormalY,
                    tuning.GroundMaxSplineDeviationMeters,
                    tuning.MaxConsecutiveGroundSpikeRejects,
                    ref _frontSpikeRejectCount);
            }
            else
            {
                rawRearY = pose.RearAxlePoint.Y;
                rawFrontY = pose.FrontAxlePoint.Y;
                _rearSpikeRejectCount = 0;
                _frontSpikeRejectCount = 0;
            }

            if (_hasSmoothedGround && !_isFirstDriveTickAfterSpawn)
            {
                float suspAlpha = 1f - Mathf.Exp(-tuning.SuspensionSmoothingFrequencyHz * dt);
                float maxAxleSpeed = Mathf.Max(tuning.MaxAxleVerticalSpeedMps, nextSpeed * 0.25f);
                float maxAxleStep = maxAxleSpeed * dt;
                float rearDelta = Mathf.Clamp((rawRearY - _smoothedRearY) * suspAlpha, -maxAxleStep, maxAxleStep);
                float frontDelta = Mathf.Clamp((rawFrontY - _smoothedFrontY) * suspAlpha, -maxAxleStep, maxAxleStep);
                _smoothedRearY += rearDelta;
                _smoothedFrontY += frontDelta;
            }
            else
            {
                _smoothedRearY = rawRearY;
                _smoothedFrontY = rawFrontY;
                _hasSmoothedGround = true;
            }

            float wheelbase = Mathf.Max(0.5f, tuning.WheelbaseMeters);
            float targetCenterY = 0.5f * (_smoothedRearY + _smoothedFrontY);
            float resolvedPitch = Mathf.Clamp(
                -Mathf.Atan2(_smoothedFrontY - _smoothedRearY, wheelbase) * Mathf.Rad2Deg,
                -18f,
                18f);

            if (_rigidbody != null)
            {
                Vector3 currentPos = _rigidbody.position;
                if (_isFirstDriveTickAfterSpawn)
                {
                    currentPos = new Vector3(currentPos.x, targetCenterY, currentPos.z);
                    _rigidbody.position = currentPos;
                }

                Vector2 targetXZ = new Vector2(pose.CenterPoint.X, pose.CenterPoint.Z);
                Vector2 currentXZ = new Vector2(currentPos.x, currentPos.z);
                Vector2 followVelXZ = dt > 1e-5f ? (targetXZ - currentXZ) / dt : Vector2.zero;
                followVelXZ = Vector2.ClampMagnitude(followVelXZ, Mathf.Max(nextSpeed + 4.0f, 12.0f));

                float maxVertFollow = Mathf.Max(tuning.MaxVerticalFollowSpeedMps, nextSpeed * 0.30f);
                float desiredVy = _isFirstDriveTickAfterSpawn
                    ? 0f
                    : Mathf.Clamp(
                        (targetCenterY - currentPos.y) * tuning.VerticalFollowGain,
                        -maxVertFollow,
                        maxVertFollow);

                _rigidbody.linearVelocity = new Vector3(followVelXZ.x, desiredVy, followVelXZ.y);

                TrafficPoint3 resolvedForward = pose.ForwardXZ;
                float targetYaw = Mathf.Atan2(resolvedForward.X, resolvedForward.Z) * Mathf.Rad2Deg;
                if (_isFirstDriveTickAfterSpawn)
                {
                    _smoothedYawDegrees = targetYaw;
                    _smoothedPitchDegrees = resolvedPitch;
                }
                else
                {
                    float yawAlpha = tuning.YawSmoothingTimeSeconds <= 0.001f
                        ? 1f
                        : 1f - Mathf.Exp(-dt / tuning.YawSmoothingTimeSeconds);
                    float yawDelta = Mathf.DeltaAngle(_smoothedYawDegrees, targetYaw) * yawAlpha;
                    float maxYawStep = tuning.MaxYawRateDegreesPerSecond * dt;
                    _smoothedYawDegrees += Mathf.Clamp(yawDelta, -maxYawStep, maxYawStep);
                    _smoothedPitchDegrees = Mathf.MoveTowardsAngle(_smoothedPitchDegrees, resolvedPitch, 32f * dt);
                }

                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.MoveRotation(Quaternion.Euler(_smoothedPitchDegrees, _smoothedYawDegrees, 0f));
            }

            _isFirstDriveTickAfterSpawn = false;

            State.Position = pose.CenterPoint;
            State.ForwardXZ = pose.ForwardXZ;
            State.CurrentSpeedMps = nextSpeed;
            State.PhysicalSpeedMps = nextSpeed;
            State.CurrentSteerAngleDegrees = pose.PreviewSteerAngleDegrees;

            _visual?.UpdateVisuals(
                nextSpeed,
                pose.PreviewSteerAngleDegrees,
                command.BrakeLightsOn,
                command.TurnSignal,
                command.LodTier,
                dt,
                distanceToBusMeters);
        }

        /// <summary>
        /// Calcula de forma determinista las velocidades lineal y angular de proyección tras un impacto.
        /// </summary>
        public static void ComputeKnockbackVelocities(
            float impactSpeedMps,
            Vector3 contactNormal,
            Vector3 contactPoint,
            Vector3 sedanPosition,
            Vector3 sedanWorldCenterOfMass,
            Vector3 sedanForwardXZ,
            Vector3 busPosition,
            Vector3 busForwardXZ,
            Vector3 busVelocity,
            bool isRePush,
            out Vector3 linearVelocity,
            out Vector3 angularVelocity)
        {
            Vector3 awayNormalXZ = new Vector3(contactNormal.x, 0f, contactNormal.z);
            Vector3 busToSedanXZ = new Vector3(sedanPosition.x - busPosition.x, 0f, sedanPosition.z - busPosition.z);
            if (Vector3.Dot(awayNormalXZ, busToSedanXZ) < 0f)
            {
                awayNormalXZ = -awayNormalXZ;
            }

            Vector3 busVelXZ = new Vector3(busVelocity.x, 0f, busVelocity.z);
            if (awayNormalXZ.sqrMagnitude > 1e-4f)
            {
                awayNormalXZ.Normalize();
            }
            else if (busToSedanXZ.sqrMagnitude > 1e-4f)
            {
                awayNormalXZ = busToSedanXZ.normalized;
            }
            else
            {
                Vector3 fallbackFwd = new Vector3(sedanForwardXZ.x, 0f, sedanForwardXZ.z);
                awayNormalXZ = fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
            }

            Vector3 dirXZ = awayNormalXZ;
            if (busVelXZ.magnitude > 0.5f)
            {
                Vector3 blended = 0.65f * awayNormalXZ + 0.35f * busVelXZ.normalized;
                if (blended.sqrMagnitude > 1e-4f)
                {
                    dirXZ = blended.normalized;
                }
            }

            Vector3 busFwdXZ = new Vector3(busForwardXZ.x, 0f, busForwardXZ.z);
            if (busFwdXZ.sqrMagnitude <= 1e-4f)
            {
                busFwdXZ = busVelXZ.sqrMagnitude > 1e-4f ? busVelXZ : dirXZ;
            }
            busFwdXZ.Normalize();

            Vector3 busRight = Vector3.Cross(Vector3.up, busFwdXZ);
            busRight = busRight.sqrMagnitude > 1e-6f ? busRight.normalized : Vector3.right;

            float minLateralRatio = isRePush ? RePushGlanceOffLateralRatio : GlanceOffMinLateralRatio;
            if (Mathf.Abs(Vector3.Dot(dirXZ, busRight)) < minLateralRatio)
            {
                float sideDot = Vector3.Dot(sedanPosition - busPosition, busRight);
                if (Mathf.Abs(sideDot) < 0.05f)
                {
                    sideDot = Vector3.Dot(contactPoint - busPosition, busRight);
                }

                float sideSign = Mathf.Abs(sideDot) < 0.01f ? 1f : Mathf.Sign(sideDot);
                dirXZ = (dirXZ + busRight * (sideSign * minLateralRatio)).normalized;
            }

            float launchSpeed;
            float upwardSpeed;
            if (!isRePush)
            {
                launchSpeed = Mathf.Clamp(
                    LaunchBaseSpeedMps + impactSpeedMps * LaunchImpactSpeedScale,
                    LaunchMinSpeedMps,
                    LaunchMaxSpeedMps);
                float busAlongLaunch = Vector3.Dot(busVelXZ, dirXZ);
                if (busAlongLaunch > 0f)
                {
                    launchSpeed = Mathf.Clamp(
                        Mathf.Max(launchSpeed, busAlongLaunch + RearEndSeparationBonusMps),
                        LaunchMinSpeedMps,
                        LaunchMaxSpeedMps);
                }

                upwardSpeed = Mathf.Clamp(
                    LaunchMinUpwardSpeedMps + impactSpeedMps * LaunchUpwardImpactScale,
                    LaunchMinUpwardSpeedMps,
                    LaunchMaxUpwardSpeedMps);
            }
            else
            {
                launchSpeed = Mathf.Clamp(
                    RePushBaseSpeedMps + impactSpeedMps * RePushImpactSpeedScale,
                    RePushMinSpeedMps,
                    RePushMaxSpeedMps);
                float busAlongLaunch = Vector3.Dot(busVelXZ, dirXZ);
                if (busAlongLaunch > 0f)
                {
                    launchSpeed = Mathf.Clamp(
                        Mathf.Max(launchSpeed, busAlongLaunch + 1.8f),
                        RePushMinSpeedMps,
                        RePushMaxSpeedMps);
                }

                upwardSpeed = Mathf.Clamp(
                    0.35f + impactSpeedMps * 0.08f,
                    0.35f,
                    RePushMaxUpwardSpeedMps);
            }

            linearVelocity = dirXZ * launchSpeed + Vector3.up * upwardSpeed;

            Vector3 leverArm = contactPoint - sedanWorldCenterOfMass;
            Vector3 torque = Vector3.Cross(leverArm, dirXZ * launchSpeed);
            float maxSpin = isRePush ? RePushMaxSpinRadPerSec : MaxLaunchSpinRadPerSec;
            float yawSpin = Mathf.Clamp(torque.y * 0.32f, -maxSpin, maxSpin);
            float tiltX = Mathf.Clamp(torque.x * 0.08f, -MaxLaunchTiltRadPerSec, MaxLaunchTiltRadPerSec);
            float tiltZ = Mathf.Clamp(torque.z * 0.08f, -MaxLaunchTiltRadPerSec, MaxLaunchTiltRadPerSec);
            angularVelocity = new Vector3(tiltX, yawSpin, tiltZ);
        }

        /// <summary>
        /// Sobrecarga retrocompatible que fuerza la transición a estado siniestrado por colisión.
        /// </summary>
        public void TriggerDisabledByCollision(float impactSpeedMps)
        {
            Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fwd.sqrMagnitude <= 1e-6f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd.Normalize();
            }

            TriggerDisabledByCollision(
                impactSpeedMps,
                fwd,
                transform.position,
                transform.position - fwd,
                fwd,
                Vector3.zero);
        }

        /// <summary>
        /// Fuerza la transición a estado siniestrado por colisión, activando física libre, proyección balística y luces de emergencia.
        /// </summary>
        public void TriggerDisabledByCollision(
            float impactSpeedMps,
            Vector3 contactNormal,
            Vector3 contactPoint,
            Vector3 busPosition,
            Vector3 busForwardXZ,
            Vector3 busVelocity)
        {
            if (State.Mode == TrafficAgentMode.Inactive || State.Mode == TrafficAgentMode.DisabledByCollision)
            {
                return;
            }

            EnsureComponents();
            State.Mode = TrafficAgentMode.DisabledByCollision;
            State.CurrentSpeedMps = 0f;

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDisabled, out int disabledLayer))
            {
                TrafficLayerNames.SetLayerRecursively(gameObject, disabledLayer);
            }

            if (_boxCollider != null)
            {
                _boxCollider.center = DisabledColliderCenter;
                _boxCollider.size = DisabledColliderSize;
            }

            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                _rigidbody.constraints = RigidbodyConstraints.None;
                _rigidbody.linearDamping = DisabledLinearDamping;
                _rigidbody.angularDamping = DisabledAngularDamping;
                _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                ComputeKnockbackVelocities(
                    impactSpeedMps,
                    contactNormal,
                    contactPoint,
                    transform.position,
                    _rigidbody.worldCenterOfMass,
                    transform.forward,
                    busPosition,
                    busForwardXZ,
                    busVelocity,
                    isRePush: false,
                    out Vector3 launchVel,
                    out Vector3 launchAngVel);

                _rigidbody.linearVelocity = launchVel;
                _rigidbody.angularVelocity = launchAngVel;
            }

            _lastRePushTime = Time.time;
            _visual?.UpdateVisuals(0f, 0f, true, TrafficTurnSignal.Hazard, TrafficLodTier.Near, 0f, 0f);
            OnVehicleDisabledByCollision?.Invoke(this);
        }

        /// <summary>
        /// Aplica un re-empuje físico si el vehículo ya está siniestrado y respeta el enfriamiento.
        /// </summary>
        public bool TryApplyDisabledRePush(
            float impactSpeedMps,
            Vector3 contactNormal,
            Vector3 contactPoint,
            Vector3 busPosition,
            Vector3 busForwardXZ,
            Vector3 busVelocity,
            float currentTimeSeconds)
        {
            if (State.Mode != TrafficAgentMode.DisabledByCollision)
            {
                return false;
            }

            if (impactSpeedMps < RePushMinImpactSpeedMps)
            {
                return false;
            }

            if (currentTimeSeconds - _lastRePushTime < RePushCooldownSeconds)
            {
                return false;
            }

            EnsureComponents();
            if (_rigidbody == null)
            {
                return false;
            }

            ComputeKnockbackVelocities(
                impactSpeedMps,
                contactNormal,
                contactPoint,
                transform.position,
                _rigidbody.worldCenterOfMass,
                transform.forward,
                busPosition,
                busForwardXZ,
                busVelocity,
                isRePush: true,
                out Vector3 rePushVel,
                out Vector3 rePushAngVel);

            _rigidbody.linearVelocity = rePushVel;
            _rigidbody.angularVelocity = rePushAngVel;
            _lastRePushTime = currentTimeSeconds;
            return true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (State.Mode == TrafficAgentMode.Inactive)
            {
                return;
            }

            if (collision == null || collision.collider == null || collision.collider.isTrigger)
            {
                return;
            }

            if (collision.gameObject == gameObject || collision.transform.IsChildOf(transform))
            {
                return;
            }

            BusController bus = collision.collider.GetComponentInParent<BusController>();

            if (!_isLanReplicatedClientAgent)
            {
                if (bus != null && bus.IsRemoteProxy)
                {
                    return;
                }

                HandleLocalCollision(collision, bus);
                return;
            }

            HandleLanClientReplicatedCollision(collision, bus);
        }

        private void HandleLocalCollision(Collision collision, BusController bus)
        {
            ComputeContact(collision, out Vector3 avgNormal, out Vector3 avgPoint, out float impactSpeed);
            int contactCount = collision.contactCount;
            bool isBusImpact = bus != null ||
                               string.Equals(collision.gameObject.name, "CampusBus", StringComparison.OrdinalIgnoreCase);

            Vector3 busPos = bus != null ? bus.transform.position : collision.transform.position;
            Vector3 busFwdXZ = bus != null ? bus.transform.forward : collision.transform.forward;
            Vector3 busVel = bus != null && bus.Rigidbody != null
                ? bus.Rigidbody.linearVelocity
                : (collision.rigidbody != null ? collision.rigidbody.linearVelocity : Vector3.zero);

            if (State.Mode == TrafficAgentMode.DisabledByCollision)
            {
                if (isBusImpact)
                {
                    TryApplyDisabledRePush(impactSpeed, avgNormal, avgPoint, busPos, busFwdXZ, busVel, Time.time);
                }

                return;
            }

            if (isBusImpact && impactSpeed >= DisableImpactMinSpeedMps)
            {
                float maxNormalImpact = GetMaxNormalImpact(collision, contactCount);
                if (maxNormalImpact >= 0.9f || impactSpeed >= 2.2f)
                {
                    TriggerDisabledByCollision(impactSpeed, avgNormal, avgPoint, busPos, busFwdXZ, busVel);
                }

                return;
            }

            TrafficVehicleAgent otherAgent = collision.collider.GetComponentInParent<TrafficVehicleAgent>();
            if (otherAgent != null &&
                otherAgent != this &&
                otherAgent.State.Mode == TrafficAgentMode.DisabledByCollision &&
                impactSpeed >= DisabledVehicleImpactMinSpeedMps)
            {
                Vector3 otherVel = collision.rigidbody != null ? collision.rigidbody.linearVelocity : Vector3.zero;
                TriggerDisabledByCollision(
                    impactSpeed,
                    avgNormal,
                    avgPoint,
                    otherAgent.transform.position,
                    otherAgent.transform.forward,
                    otherVel);
            }
        }

        private void HandleLanClientReplicatedCollision(Collision collision, BusController bus)
        {
            if (bus == null || bus.IsRemoteProxy || LanPoolIndex < 0)
            {
                return;
            }

            ComputeContact(collision, out Vector3 avgNormal, out Vector3 avgPoint, out float impactSpeed);
            int contactCount = collision.contactCount;
            Vector3 busPos = bus.transform.position;
            Vector3 busFwdXZ = bus.transform.forward;
            Vector3 busVel = bus.Rigidbody != null
                ? bus.Rigidbody.linearVelocity
                : (collision.rigidbody != null ? collision.rigidbody.linearVelocity : Vector3.zero);

            if (State.Mode == TrafficAgentMode.DisabledByCollision)
            {
                bool rePushed = TryApplyDisabledRePush(
                    impactSpeed,
                    avgNormal,
                    avgPoint,
                    busPos,
                    busFwdXZ,
                    busVel,
                    Time.time);
                if (rePushed)
                {
                    EnterLanLocalImpactGrace();
                    EmitLanClientImpact(true, impactSpeed, avgNormal, avgPoint, busPos, busFwdXZ, busVel);
                }

                return;
            }

            if (impactSpeed >= DisableImpactMinSpeedMps)
            {
                float maxNormalImpact = GetMaxNormalImpact(collision, contactCount);
                if (maxNormalImpact >= 0.9f || impactSpeed >= 2.2f)
                {
                    TriggerDisabledByCollisionFromData(
                        impactSpeed,
                        avgNormal,
                        avgPoint,
                        busPos,
                        busFwdXZ,
                        busVel);
                    EnterLanLocalImpactGrace();
                    EmitLanClientImpact(false, impactSpeed, avgNormal, avgPoint, busPos, busFwdXZ, busVel);
                }
            }
        }

        private void ComputeContact(
            Collision collision,
            out Vector3 avgNormal,
            out Vector3 avgPoint,
            out float impactSpeed)
        {
            int contactCount = collision.contactCount;
            avgNormal = Vector3.zero;
            avgPoint = Vector3.zero;
            if (contactCount > 0)
            {
                for (int i = 0; i < contactCount; i++)
                {
                    ContactPoint cp = collision.GetContact(i);
                    avgNormal += cp.normal;
                    avgPoint += cp.point;
                }

                avgNormal /= contactCount;
                avgPoint /= contactCount;
            }
            else
            {
                avgNormal = transform.position - collision.transform.position;
                avgPoint = transform.position;
            }

            impactSpeed = collision.relativeVelocity.magnitude;
        }

        private static float GetMaxNormalImpact(Collision collision, int contactCount)
        {
            float maxNormalImpact = 0f;
            for (int i = 0; i < contactCount; i++)
            {
                float normalImpact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(i).normal));
                if (normalImpact > maxNormalImpact)
                {
                    maxNormalImpact = normalImpact;
                }
            }

            return maxNormalImpact;
        }

        /// <summary>Aplica localmente en el host un impacto detectado por el cliente.</summary>
        public void ApplyLanClientImpactOnHost(LanTrafficImpactEvent impact)
        {
            if (State.Mode == TrafficAgentMode.Inactive)
            {
                return;
            }

            EnsureComponents();

            Vector3 contactNormal = new Vector3(impact.ContactNormalX, impact.ContactNormalY, impact.ContactNormalZ);
            Vector3 contactPoint = new Vector3(impact.ContactPointX, impact.ContactPointY, impact.ContactPointZ);
            Vector3 busPos = new Vector3(impact.BusPosX, impact.BusPosY, impact.BusPosZ);
            Vector3 busFwd = new Vector3(impact.BusForwardX, 0f, impact.BusForwardZ);
            Vector3 busVel = new Vector3(impact.BusVelX, impact.BusVelY, impact.BusVelZ);

            if (impact.IsRePush || State.Mode == TrafficAgentMode.DisabledByCollision)
            {
                TryApplyDisabledRePush(
                    impact.ImpactSpeedMps,
                    contactNormal,
                    contactPoint,
                    busPos,
                    busFwd,
                    busVel,
                    Time.time);
                return;
            }

            if (impact.ImpactSpeedMps >= DisableImpactMinSpeedMps)
            {
                TriggerDisabledByCollisionFromData(
                    impact.ImpactSpeedMps,
                    contactNormal,
                    contactPoint,
                    busPos,
                    busFwd,
                    busVel);
            }
        }

        private void TriggerDisabledByCollisionFromData(
            float impactSpeedMps,
            Vector3 contactNormal,
            Vector3 contactPoint,
            Vector3 busPosition,
            Vector3 busForwardXZ,
            Vector3 busVelocity)
        {
            TriggerDisabledByCollision(
                impactSpeedMps,
                contactNormal,
                contactPoint,
                busPosition,
                busForwardXZ,
                busVelocity);
        }

        private void EnterLanLocalImpactGrace()
        {
            _isInLanLocalImpactGrace = true;
            _lanLocalImpactGraceRemaining = LanLocalImpactGraceSeconds;
        }

        private void EmitLanClientImpact(
            bool isRePush,
            float impactSpeed,
            Vector3 contactNormal,
            Vector3 contactPoint,
            Vector3 busPos,
            Vector3 busFwd,
            Vector3 busVel)
        {
            if (_onLanClientImpactDetected == null || LanPoolIndex < 0)
            {
                return;
            }

            _onLanClientImpactDetected(new LanTrafficImpactEvent(
                (byte)Mathf.Clamp(LanPoolIndex, 0, byte.MaxValue),
                isRePush,
                impactSpeed,
                contactNormal.x,
                contactNormal.y,
                contactNormal.z,
                contactPoint.x,
                contactPoint.y,
                contactPoint.z,
                busPos.x,
                busPos.y,
                busPos.z,
                busFwd.x,
                busFwd.z,
                busVel.x,
                busVel.y,
                busVel.z));
        }

        private bool EnsureComponents()
        {
            if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody>();
            if (_boxCollider == null) _boxCollider = GetComponent<BoxCollider>();
            if (_visual == null) _visual = GetComponent<TrafficSedanVisual>();
            return _rigidbody != null;
        }

        private void ConfigureRigidbodyDefaults()
        {
            if (_rigidbody == null) return;

            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _rigidbody.mass = SedanMassKg;
            _rigidbody.centerOfMass = CenterOfMassOffset;
        }

        private void SyncStateFromTransform()
        {
            Vector3 pos = transform.position;
            Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fwd.sqrMagnitude <= 1e-6f)
            {
                fwd = Vector3.forward;
            }
            else
            {
                fwd.Normalize();
            }

            State.Position = new TrafficPoint3(pos.x, pos.y, pos.z);
            State.ForwardXZ = new TrafficPoint3(fwd.x, 0f, fwd.z);
        }

        private float SampleGroundHeightY(Vector3 worldPos, float referenceSurfaceY)
        {
            int unusedRejects = 0;
            return SampleGroundHeightY(
                worldPos,
                referenceSurfaceY,
                referenceSurfaceY,
                hasPreviousAxleY: false,
                maxSpikeMeters: 1.0f,
                minNormalY: 0.55f,
                maxSplineDeviationMeters: 0.45f,
                maxConsecutiveRejects: 2,
                ref unusedRejects);
        }

        private float SampleGroundHeightY(
            Vector3 worldPos,
            float referenceSurfaceY,
            float previousAxleY,
            bool hasPreviousAxleY,
            float maxSpikeMeters,
            float minNormalY,
            float maxSplineDeviationMeters,
            int maxConsecutiveRejects,
            ref int consecutiveRejects)
        {
            float rayStartY = Mathf.Max(worldPos.y, referenceSurfaceY) + 3.5f;
            Vector3 origin = new Vector3(worldPos.x, rayStartY, worldPos.z);
            int roadMask = TrafficLayerNames.GetRoadSurfaceMaskOrDefault();
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                _groundHits,
                9.0f,
                roadMask,
                QueryTriggerInteraction.Ignore);
            if (hitCount == 0 && roadMask != Physics.DefaultRaycastLayers)
            {
                hitCount = Physics.RaycastNonAlloc(
                    origin,
                    Vector3.down,
                    _groundHits,
                    9.0f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
            }

            bool smoothedDriftedFromSpline = hasPreviousAxleY &&
                                             Mathf.Abs(previousAxleY - referenceSurfaceY) > maxSplineDeviationMeters;
            float compareY = (hasPreviousAxleY && !smoothedDriftedFromSpline) ? previousAxleY : referenceSurfaceY;
            float bestDeltaToTargetY = float.MaxValue;
            float bestY = referenceSurfaceY;
            bool found = false;

            bool hasRoadSurfaceLayer = TrafficLayerNames.TryGetLayer(TrafficLayerNames.RoadSurface, out int roadSurfaceLayer);
            bool hasTrafficDrivingLayer = TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int trafficDrivingLayer);
            bool hasTrafficDisabledLayer = TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDisabled, out int trafficDisabledLayer);
            bool hasBusLayer = TrafficLayerNames.TryGetLayer(TrafficLayerNames.Bus, out int busLayer);
            bool hasPedestrianLayer = TrafficLayerNames.TryGetLayer(TrafficLayerNames.Pedestrian, out int pedestrianLayer);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _groundHits[i];
                if (hit.normal.y < minNormalY) continue;

                Collider col = hit.collider;
                if (col == null || col.isTrigger) continue;
                if (col.gameObject == gameObject || col.transform.IsChildOf(transform)) continue;

                int colLayer = col.gameObject.layer;
                if (!hasRoadSurfaceLayer || colLayer != roadSurfaceLayer)
                {
                    if ((hasTrafficDrivingLayer && colLayer == trafficDrivingLayer) ||
                        (hasTrafficDisabledLayer && colLayer == trafficDisabledLayer) ||
                        (hasBusLayer && colLayer == busLayer) ||
                        (hasPedestrianLayer && colLayer == pedestrianLayer))
                    {
                        continue;
                    }

                    if (col.GetComponentInParent<TrafficVehicleAgent>() != null) continue;
                    if (col.GetComponentInParent<BusController>() != null) continue;
                    if (col.GetComponentInParent<CrossingPedestrianController>() != null) continue;
                }

                if (Mathf.Abs(hit.point.y - referenceSurfaceY) > 3.0f) continue;

                float deltaToTargetY = Mathf.Abs(hit.point.y - compareY);
                if (deltaToTargetY < bestDeltaToTargetY)
                {
                    bestDeltaToTargetY = deltaToTargetY;
                    bestY = hit.point.y;
                    found = true;
                }
            }

            if (found)
            {
                if (hasPreviousAxleY &&
                    !smoothedDriftedFromSpline &&
                    Mathf.Abs(bestY - previousAxleY) > maxSpikeMeters &&
                    Mathf.Abs(bestY - referenceSurfaceY) > maxSpikeMeters)
                {
                    consecutiveRejects++;
                    if (consecutiveRejects <= maxConsecutiveRejects)
                    {
                        return previousAxleY;
                    }

                    consecutiveRejects = 0;
                    return bestY;
                }

                consecutiveRejects = 0;
                return bestY;
            }

            consecutiveRejects = 0;
            return referenceSurfaceY;
        }

        private TrafficTwoAxlePose FallbackPose(TrafficDriveCommand command, float wheelbaseMeters)
        {
            TrafficPoint3 fwd = command.PathForwardXZ.LengthSquared > 1e-6f
                ? command.PathForwardXZ.NormalizedXZ()
                : State.ForwardXZ.NormalizedXZ();
            if (fwd.LengthSquared <= 1e-6f)
            {
                fwd = new TrafficPoint3(0f, 0f, 1f);
            }

            TrafficPoint3 center = command.PathCenterPoint.LengthSquared > 1e-6f
                ? command.PathCenterPoint
                : State.Position;
            float halfWheelbase = Mathf.Max(0.5f, wheelbaseMeters) * 0.5f;
            return new TrafficTwoAxlePose(
                center - fwd * halfWheelbase,
                center + fwd * halfWheelbase,
                center,
                fwd,
                command.TargetPitchDegrees,
                command.SteerAngleDegrees,
                3.5f);
        }
    }
}
