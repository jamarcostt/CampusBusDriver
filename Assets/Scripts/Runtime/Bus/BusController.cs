using UnityEngine;
using CampusBusDriver.Core.Powertrain;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Input;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Controlador físico del autobús base (JUG-01).
    /// Gestiona la tracción, frenado, dirección mediante WheelColliders y limitación de velocidad.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class BusController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        [Tooltip("WheelCollider delantero izquierdo.")]
        [SerializeField] private WheelCollider _frontLeftWheel;

        [Tooltip("WheelCollider delantero derecho.")]
        [SerializeField] private WheelCollider _frontRightWheel;

        [Tooltip("WheelCollider trasero izquierdo.")]
        [SerializeField] private WheelCollider _rearLeftWheel;

        [Tooltip("WheelCollider trasero derecho.")]
        [SerializeField] private WheelCollider _rearRightWheel;

        [Header("Input Reference")]
        [Tooltip("Lector de entrada del autobús. Si es nulo se busca automáticamente en Awake.")]
        [SerializeField] private BusInputReader _inputReader;

        [Header("Physics & Powertrain")]
        [Tooltip("Torque máximo del motor en Nm aplicado a las ruedas motrices.")]
        [SerializeField] private float _motorTorque = 8500f;

        [Tooltip("Torque máximo aplicado en reversa en Nm por rueda motriz.")]
        [SerializeField] private float _reverseTorque = ReverseDriveConstants.DefaultReverseWheelTorqueNm;

        [Tooltip("Velocidad máxima permitida en marcha atrás en km/h.")]
        [SerializeField] private float _maxReverseSpeedKmh = ReverseDriveConstants.DefaultMaxReverseSpeedKmh;

        [Tooltip("Torque máximo de frenado de servicio en Nm por rueda (tecla S / pedal de freno).")]
        [SerializeField] private float _brakeTorque = 20000f;

        [Tooltip("Torque de freno de mano en Nm para parada de emergencia y retención en pendientes (tecla Espacio).")]
        [SerializeField] private float _handbrakeTorque = 30000f;

        [Tooltip("Ángulo máximo de giro en grados para las ruedas directrices.")]
        [SerializeField] private float _maxSteerAngle = 35f;

        [Tooltip("Velocidad máxima permitida en km/h.")]
        [SerializeField] private float _maxSpeedKmh = 110f;

        [Header("Center of Mass")]
        [Tooltip("Transform opcional cuyo localPosition define el centro de masas.")]
        [SerializeField] private Transform _centerOfMassTransform;

        [Tooltip("Offset del centro de masas cuando no se asigna Transform.")]
        [SerializeField] private Vector3 _centerOfMassOffset = new Vector3(0f, -0.5f, 0f);

        private Rigidbody _rigidbody;
        private AutomaticTransmission _transmission;
        private readonly BusStuckDetector _stuckDetector = new BusStuckDetector();
        private float _steeringMultiplier = 1f;
        private float _topSpeedMultiplier = 1f;
        private float _accelerationMultiplier = 1f;

        /// <summary>Velocidad lineal actual del autobús expresada en km/h (Unity 6 linearVelocity).</summary>
        public float CurrentSpeedKmh => GetRigidbody() != null ? _rigidbody.linearVelocity.magnitude * 3.6f : 0f;

        /// <summary>Indica si el autobús se encuentra prácticamente detenido (velocidad inferior a 1 km/h).</summary>
        public bool IsStopped => CurrentSpeedKmh < 1.0f;

        /// <summary>Indica si el autobús ha quedado atascado o volcado según el detector de dominio.</summary>
        public bool IsStuck => _stuckDetector.IsStuck;

        /// <summary>Motivo actual del atasco detectado por el sistema de dominio.</summary>
        public BusStuckReason StuckReason => _stuckDetector.Reason;

        /// <summary>Estado detallado actual del detector de atasco del autobús.</summary>
        public BusStuckState StuckState => _stuckDetector.CurrentState;

        /// <summary>Referencia al Rigidbody del autobús.</summary>
        public Rigidbody Rigidbody => GetRigidbody();

        /// <summary>Instancia de transmisión automática.</summary>
        public AutomaticTransmission Transmission
        {
            get
            {
                if (_transmission == null)
                {
                    _transmission = new AutomaticTransmission(TransmissionTuning.Default);
                }
                return _transmission;
            }
        }

        /// <summary>Marcha actual de la transmisión (1..5 en D, 0 en N, -1 en R).</summary>
        public int CurrentGear => Transmission != null ? _transmission.CurrentGearIndex : 0;

        /// <summary>Nombre de la marcha actual ("D1".."D5", "N", "R").</summary>
        public string CurrentGearName => Transmission != null ? _transmission.CurrentGearName : "N";

        /// <summary>RPM actuales calculadas del motor.</summary>
        public float CurrentRpm => Transmission != null ? _transmission.CurrentRpm : 800f;

        /// <summary>RPM máximas permitidas del motor.</summary>
        public float MaxRpm => Transmission != null ? _transmission.MaxRpm : 2500f;

        /// <summary>Lector de entradas asociado al controlador.</summary>
        public BusInputReader InputReader
        {
            get => _inputReader;
            set => _inputReader = value;
        }

        public WheelCollider FrontLeftWheel => _frontLeftWheel;
        public WheelCollider FrontRightWheel => _frontRightWheel;
        public WheelCollider RearLeftWheel => _rearLeftWheel;
        public WheelCollider RearRightWheel => _rearRightWheel;

        public float MotorTorque => _motorTorque;
        public float ReverseTorque => _reverseTorque;
        public float BrakeTorque => _brakeTorque;
        public float HandbrakeTorque => _handbrakeTorque;
        public float MaxSteerAngle => _maxSteerAngle;
        public float MaxSpeedKmh => _maxSpeedKmh;
        public float MaxReverseSpeedKmh => _maxReverseSpeedKmh;

        /// <summary>Multiplicador efectivo aplicado al ángulo máximo de dirección (ECO-05).</summary>
        public float SteeringMultiplier => _steeringMultiplier;

        /// <summary>Multiplicador efectivo aplicado a la velocidad máxima (ECO-06).</summary>
        public float TopSpeedMultiplier => _topSpeedMultiplier;

        /// <summary>Multiplicador efectivo aplicado al par de aceleración del motor (ECO-07).</summary>
        public float AccelerationMultiplier => _accelerationMultiplier;

        /// <summary>Ángulo máximo de dirección efectivo tras aplicar mejoras y carga.</summary>
        public float EffectiveMaxSteerAngle => _maxSteerAngle * _steeringMultiplier;

        /// <summary>Velocidad máxima efectiva en km/h tras aplicar mejoras y carga.</summary>
        public float EffectiveMaxSpeedKmh => _maxSpeedKmh * _topSpeedMultiplier;

        /// <summary>Torque máximo efectivo del motor en Nm tras aplicar mejoras.</summary>
        public float EffectiveMotorTorque => _motorTorque * _accelerationMultiplier;

        /// <summary>Indica si el limitador de velocidad electrónico está activo.</summary>
        public bool SpeedLimiterEnabled { get; set; } = true;

        /// <summary>Velocidad objetivo del limitador en km/h.</summary>
        public float SpeedLimiterTargetKmh { get; set; } = 90f;

        /// <summary>Último par motor calculado en ApplyDriveAndBraking (útil para telemetría y tests EditMode).</summary>
        public float LastAppliedMotorTorque { get; private set; }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnValidate()
        {
            SanitizeReverseSettings();
        }

        private void EnsureInitialized()
        {
            SanitizeReverseSettings();
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
            }

            if (_rigidbody != null)
            {
                _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                if (_centerOfMassTransform != null)
                {
                    _rigidbody.centerOfMass = _centerOfMassTransform.localPosition;
                }
                else
                {
                    _rigidbody.centerOfMass = _centerOfMassOffset;
                }
            }

            if (_inputReader == null)
            {
                _inputReader = GetComponent<BusInputReader>();
                if (_inputReader == null)
                {
                    _inputReader = FindAnyObjectByType<BusInputReader>();
                }
            }

            if (_transmission == null)
            {
                _transmission = new AutomaticTransmission(TransmissionTuning.Default);
            }
        }

        private void SanitizeReverseSettings()
        {
            _reverseTorque = ReverseDriveControl.SanitizeReverseWheelTorqueNm(_reverseTorque);
            if (float.IsNaN(_maxReverseSpeedKmh) || float.IsInfinity(_maxReverseSpeedKmh) || _maxReverseSpeedKmh <= 0.1f)
            {
                _maxReverseSpeedKmh = ReverseDriveConstants.DefaultMaxReverseSpeedKmh;
            }
        }

        private Rigidbody GetRigidbody()
        {
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
                if (_rigidbody != null)
                {
                    _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                }
            }
            return _rigidbody;
        }

        private void FixedUpdate()
        {
            ApplySteering();
            ApplyDriveAndBraking();

            float throttle = _inputReader != null ? _inputReader.ThrottleInput : 0f;
            float brake = _inputReader != null ? _inputReader.BrakeInput : 0f;

            bool frontLeftGrounded = _frontLeftWheel != null && _frontLeftWheel.isGrounded;
            bool frontRightGrounded = _frontRightWheel != null && _frontRightWheel.isGrounded;
            bool rearLeftGrounded = _rearLeftWheel != null && _rearLeftWheel.isGrounded;
            bool rearRightGrounded = _rearRightWheel != null && _rearRightWheel.isGrounded;

            int groundedCount =
                (frontLeftGrounded ? 1 : 0) +
                (frontRightGrounded ? 1 : 0) +
                (rearLeftGrounded ? 1 : 0) +
                (rearRightGrounded ? 1 : 0);
            bool driveWheelsGrounded = rearLeftGrounded || rearRightGrounded;
            float linearSpeedSqr = _rigidbody != null ? _rigidbody.linearVelocity.sqrMagnitude : 0f;

            _stuckDetector.Evaluate(
                Time.fixedDeltaTime,
                CurrentSpeedKmh,
                linearSpeedSqr,
                throttle,
                brake,
                Vector3.Dot(transform.up, Vector3.up),
                groundedCount,
                driveWheelsGrounded);
        }

        private void ApplySteering()
        {
            float steerInput = _inputReader != null ? _inputReader.SteerInput : 0f;
            float targetSteerAngle = steerInput * EffectiveMaxSteerAngle;

            if (_frontLeftWheel != null)
            {
                _frontLeftWheel.steerAngle = targetSteerAngle;
            }

            if (_frontRightWheel != null)
            {
                _frontRightWheel.steerAngle = targetSteerAngle;
            }
        }

        private void ApplyDriveAndBraking()
        {
            if (_transmission == null)
            {
                _transmission = new AutomaticTransmission(TransmissionTuning.Default);
            }

            float throttle = _inputReader != null ? _inputReader.ThrottleInput : 0f;
            float brake = _inputReader != null ? _inputReader.BrakeInput : 0f;
            bool handbrake = _inputReader != null && _inputReader.HandbrakeInput;

            // Clamp de velocidad máxima hacia adelante
            if (CurrentSpeedKmh >= EffectiveMaxSpeedKmh && throttle > 0f)
            {
                throttle = 0f;
            }

            // Determinar velocidad longitudinal en el eje hacia adelante (positivo = avance, negativo = retroceso)
            float forwardSpeedMs = GetRigidbody() != null ? Vector3.Dot(_rigidbody.linearVelocity, transform.forward) : 0f;
            float forwardSpeedKmh = forwardSpeedMs * 3.6f;
            float reverseSpeedKmh = -forwardSpeedKmh;

            // Limitador electrónico de velocidad en avance (sin afectar marcha atrás)
            bool limiterActiveForForward = SpeedLimiterEnabled && SpeedLimiterTargetKmh > 0f && forwardSpeedKmh > 0f;
            if (limiterActiveForForward && forwardSpeedKmh >= SpeedLimiterTargetKmh - 2.5f)
            {
                float throttleScale = Mathf.Clamp01((SpeedLimiterTargetKmh - forwardSpeedKmh) / 2.5f);
                throttle *= throttleScale;
            }

            // Desacoplamiento de RPM del patinaje de ruedas: velocidad sobre el suelo
            float groundWheelRpm = (Mathf.Abs(forwardSpeedMs) / (Mathf.PI * 1.0f)) * 60f;
            float simulationWheelRpm = groundWheelRpm;

            // Simulación de convertidor de par a baja velocidad (< 15 km/h):
            // con acelerador o pedal de reversa, el motor sube de vueltas elásticamente hasta ~1400 RPM
            bool isLaunching = CurrentSpeedKmh < 15f &&
                               (throttle > 0.05f || (brake > 0.05f && forwardSpeedMs <= ReverseDriveConstants.DirectionSwitchHysteresisSpeedMs));
            if (isLaunching)
            {
                float launchPedal = throttle > 0.05f ? throttle : brake;
                float converterRpm = Mathf.Lerp(_transmission.Tuning.IdleRpm, 1400f, launchPedal);
                float activeRatio = _transmission.CurrentMode == TransmissionMode.Reverse
                    ? _transmission.Tuning.ReverseRatio
                    : _transmission.Tuning.GetGearRatio(Mathf.Max(1, _transmission.CurrentGearIndex));
                float ratioProduct = activeRatio * _transmission.Tuning.DifferentialRatio;
                float converterEquivalentWheelRpm = ratioProduct > 0.0001f ? converterRpm / ratioProduct : 0f;
                simulationWheelRpm = Mathf.Max(groundWheelRpm, converterEquivalentWheelRpm);
            }

            float motorTorque = 0f;
            float rearBrakeTorque = 0f;
            float frontBrakeTorque = 0f;

            ContextualPedalAction pedalAction = ReverseDriveControl.ResolveContextualPedalAction(
                throttle,
                brake,
                handbrake,
                forwardSpeedMs);

            switch (pedalAction)
            {
                case ContextualPedalAction.Handbrake:
                {
                    // Freno de mano: precedencia absoluta sobre el par motor y retención en pendientes
                    _transmission.SetMode(IsStopped ? TransmissionMode.Neutral : _transmission.CurrentMode);
                    _transmission.Update(Time.fixedDeltaTime, simulationWheelRpm);

                    rearBrakeTorque = _handbrakeTorque;
                    frontBrakeTorque = _brakeTorque;
                    motorTorque = 0f;

                    // Asistencia moderada de retención de emergencia a velocidades medias/altas (> 20 km/h)
                    if (forwardSpeedMs > 3f && GetRigidbody() != null)
                    {
                        float speedFactor = Mathf.Clamp01((forwardSpeedMs - 3f) / 20f);
                        float emergencyForce = speedFactor * 16000f;
                        _rigidbody.AddForce(-transform.forward * emergencyForce, ForceMode.Force);
                    }
                    break;
                }

                case ContextualPedalAction.ReverseDrive:
                {
                    // Marcha atrás contextual con limitador progresivo de velocidad
                    _transmission.SetReverse();
                    _transmission.Update(Time.fixedDeltaTime, simulationWheelRpm);

                    rearBrakeTorque = 0f;
                    frontBrakeTorque = 0f;

                    float powerRetention = _transmission.IsShifting ? _transmission.Tuning.ShiftPowerRetention : 1.0f;
                    motorTorque = ReverseDriveControl.ComputeReverseMotorTorque(
                        brake,
                        _reverseTorque * _accelerationMultiplier,
                        reverseSpeedKmh,
                        _maxReverseSpeedKmh,
                        ReverseDriveConstants.ReverseSpeedTaperWindowKmh,
                        powerRetention);
                    break;
                }

                case ContextualPedalAction.ServiceBrake:
                {
                    _transmission.SetMode(TransmissionMode.Drive);
                    _transmission.Update(Time.fixedDeltaTime, simulationWheelRpm);

                    bool brakingFromReverse = forwardSpeedMs < -ReverseDriveConstants.DirectionSwitchHysteresisSpeedMs && throttle > 0.05f;
                    float brakePedal = brakingFromReverse ? throttle : brake;
                    float appliedBrake = brakePedal * _brakeTorque;
                    rearBrakeTorque = appliedBrake;
                    frontBrakeTorque = appliedBrake;
                    motorTorque = 0f;

                    // Asistencia moderada y progresiva de retardador a velocidades medias/altas (> 25 km/h)
                    if (!brakingFromReverse && forwardSpeedMs > 3f && GetRigidbody() != null)
                    {
                        float speedFactor = Mathf.Clamp01((forwardSpeedMs - 3f) / 22f);
                        float retarderForce = brake * (speedFactor * 12000f);
                        _rigidbody.AddForce(-transform.forward * retarderForce, ForceMode.Force);
                    }
                    break;
                }

                case ContextualPedalAction.ForwardDrive:
                {
                    // Tracción trasera hacia adelante con escalado equilibrado de par por marcha
                    _transmission.SetMode(TransmissionMode.Drive);
                    _transmission.Update(Time.fixedDeltaTime, simulationWheelRpm);

                    rearBrakeTorque = 0f;
                    frontBrakeTorque = 0f;

                    float gearScale = GetGearTorqueScale(_transmission.CurrentGearIndex);
                    float powerRetention = _transmission.IsShifting ? _transmission.Tuning.ShiftPowerRetention : 1.0f;
                    motorTorque = throttle * EffectiveMotorTorque * gearScale * powerRetention;
                    break;
                }

                case ContextualPedalAction.Coast:
                default:
                {
                    // Sin entradas: rodar libre sin torque de freno ni motor
                    _transmission.Update(Time.fixedDeltaTime, simulationWheelRpm);

                    motorTorque = 0f;
                    rearBrakeTorque = 0f;
                    frontBrakeTorque = 0f;
                    break;
                }
            }

            // Retención suave proporcional del limitador cuando se supera el objetivo (p. ej. bajada con inercia)
            if (limiterActiveForForward &&
                forwardSpeedKmh > SpeedLimiterTargetKmh + 0.5f &&
                (pedalAction == ContextualPedalAction.ForwardDrive || pedalAction == ContextualPedalAction.Coast))
            {
                float overspeed = forwardSpeedKmh - SpeedLimiterTargetKmh;
                float limiterBrakeTorque = Mathf.Clamp(overspeed * 300f, 0f, _brakeTorque * 0.35f);
                rearBrakeTorque = Mathf.Max(rearBrakeTorque, limiterBrakeTorque);
                motorTorque = 0f;
            }

            // Aplicación a ruedas delanteras
            LastAppliedMotorTorque = motorTorque;
            if (_frontLeftWheel != null)
            {
                _frontLeftWheel.motorTorque = 0f;
                _frontLeftWheel.brakeTorque = frontBrakeTorque;
            }

            if (_frontRightWheel != null)
            {
                _frontRightWheel.motorTorque = 0f;
                _frontRightWheel.brakeTorque = frontBrakeTorque;
            }

            // Aplicación a ruedas traseras
            if (_rearLeftWheel != null)
            {
                _rearLeftWheel.motorTorque = motorTorque;
                _rearLeftWheel.brakeTorque = rearBrakeTorque;
            }

            if (_rearRightWheel != null)
            {
                _rearRightWheel.motorTorque = motorTorque;
                _rearRightWheel.brakeTorque = rearBrakeTorque;
            }
        }

        private static float GetGearTorqueScale(int gearIndex)
        {
            switch (gearIndex)
            {
                case 1: return 1.25f;
                case 2: return 1.15f;
                case 3: return 1.05f;
                case 4: return 0.95f;
                case 5: return 0.90f;
                case -1: return 1.00f;
                default: return 1.00f;
            }
        }

        /// <summary>
        /// Aplica multiplicadores físicos de mejoras mecánicas manteniendo límites mínimos seguros (>= 0.1f).
        /// </summary>
        public void ApplyUpgradeModifiers(
            float steeringMultiplier,
            float topSpeedMultiplier,
            float accelerationMultiplier)
        {
            _steeringMultiplier = SanitizeModifier(steeringMultiplier);
            _topSpeedMultiplier = SanitizeModifier(topSpeedMultiplier);
            _accelerationMultiplier = SanitizeModifier(accelerationMultiplier);
        }

        private static float SanitizeModifier(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 1f;
            }

            return Mathf.Max(0.1f, value);
        }

        /// <summary>
        /// Teletransporta el autobús a una pose segura, anula inercias y torques residuales
        /// y reinicia el detector de atasco.
        /// </summary>
        public void TeleportAndResetPhysics(Vector3 targetPosition, Quaternion targetRotation)
        {
            transform.SetPositionAndRotation(targetPosition, targetRotation);

            Rigidbody rb = GetRigidbody();
            if (rb != null)
            {
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = targetPosition;
                rb.rotation = targetRotation;
            }

            ResetWheelCollider(_frontLeftWheel);
            ResetWheelCollider(_frontRightWheel);
            ResetWheelCollider(_rearLeftWheel);
            ResetWheelCollider(_rearRightWheel);

            Physics.SyncTransforms();
            _stuckDetector.Reset();
        }

        private static void ResetWheelCollider(WheelCollider wheel)
        {
            if (wheel == null)
            {
                return;
            }

            wheel.motorTorque = 0f;
            wheel.brakeTorque = 0f;
            wheel.steerAngle = 0f;
        }

        /// <summary>
        /// Permite enlazar las 4 ruedas en tiempo de ejecución o desde tests.
        /// </summary>
        public void ConfigureWheels(
            WheelCollider frontLeft,
            WheelCollider frontRight,
            WheelCollider rearLeft,
            WheelCollider rearRight)
        {
            _frontLeftWheel = frontLeft;
            _frontRightWheel = frontRight;
            _rearLeftWheel = rearLeft;
            _rearRightWheel = rearRight;
        }
    }
}
