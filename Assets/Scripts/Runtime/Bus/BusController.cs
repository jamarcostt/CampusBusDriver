using UnityEngine;
using CampusBusDriver.Core.Powertrain;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;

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

        [Header("Audio")]
        [Tooltip("Clip de sonido del claxon.")]
        [SerializeField] private AudioClip _hornClip;

        [Tooltip("Clip en bucle del motor al ralentí (en marcha sin acelerar).")]
        [SerializeField] private AudioClip _engineIdleClip;

        [Tooltip("Clip en bucle del motor acelerando.")]
        [SerializeField] private AudioClip _engineDriveClip;

        [Tooltip("Volumen del claxon.")]
        [SerializeField] [Range(0f, 1f)] private float _hornVolume = 0.85f;

        [Tooltip("Volumen base del motor.")]
        [SerializeField] [Range(0f, 1f)] private float _engineVolume = 0.85f;

        [Tooltip("Clip en bucle de derrape/frenada mientras el autobús frena en marcha.")]
        [SerializeField] private AudioClip _brakeSkidClip;

        [Tooltip("Clip de freno de mano al detenerse por completo tras frenar.")]
        [SerializeField] private AudioClip _handbrakeStopClip;

        [Tooltip("Volumen base del sonido de derrape al frenar.")]
        [SerializeField] [Range(0f, 1f)] private float _brakeSkidVolume = 1.0f;

        [Tooltip("Volumen base del sonido de freno de mano al detenerse.")]
        [SerializeField] [Range(0f, 1f)] private float _handbrakeStopVolume = 0.22f;

        [Header("Brake Lights")]
        [Tooltip("Renderers de las luces traseras de freno (Taillight_L, Taillight_R, RearHighBrakeLight).")]
        [SerializeField] private Renderer[] _brakeLightRenderers;

        private Rigidbody _rigidbody;
        private AutomaticTransmission _transmission;
        private readonly BusStuckDetector _stuckDetector = new BusStuckDetector();
        private float _steeringMultiplier = 1f;
        private float _topSpeedMultiplier = 1f;
        private float _accelerationMultiplier = 1f;
        private AudioSource _hornSource;
        private AudioSource _idleSource;
        private AudioSource _driveSource;
        private AudioSource _skidSource;
        private AudioSource _handbrakeSource;
        private BusInputReader _subscribedInputReader;
        private ShiftSessionController _subscribedSessionController;
        private float _smoothedEngineLoad;
        private int _lastAudioGear;
        private float _shiftDipTimer;
        private bool _useSessionHornSubscription = true;
        private float _audioStereoPan;
        private bool _useNonSpatialCoopAudio;
        private bool _isLanRemoteProximityAudio;
        private float _lanEngineMinDistance = 5f;
        private float _lanEngineMaxDistance = 45f;
        private float _lanHornMinDistance = 6f;
        private float _lanHornMaxDistance = 70f;
        private float _engineVolumeScale = 1f;
        private bool _wasAccelerating;
        private float _decelFeedbackTimer;
        private bool _wasBrakingWhileMoving;
        private bool _brakeLightsLit;
        private MaterialPropertyBlock _brakeLightPropBlock;
        private bool _isRemoteProxy;
        private bool _hasRemoteProxyState;
        private float _remoteSpeedKmh;
        private int _remoteGear;
        private bool _remoteBraking;
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Indica si el autobús actúa como proxy remoto (sin entrada ni motor locales).</summary>
        public bool IsRemoteProxy => _isRemoteProxy;

        /// <summary>Velocidad lineal actual del autobús expresada en km/h (Unity 6 linearVelocity).</summary>
        public float CurrentSpeedKmh => _isRemoteProxy && _hasRemoteProxyState
            ? _remoteSpeedKmh
            : (GetRigidbody() != null ? _rigidbody.linearVelocity.magnitude * 3.6f : 0f);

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
        public int CurrentGear => _isRemoteProxy && _hasRemoteProxyState
            ? _remoteGear
            : (Transmission != null ? _transmission.CurrentGearIndex : 0);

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
            set
            {
                if (_inputReader == value)
                {
                    return;
                }

                UnsubscribeHornInput();
                _inputReader = value;
                if (isActiveAndEnabled)
                {
                    SubscribeHornInput();
                }
            }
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

        /// <summary>
        /// Indica si el claxon se suscribe al evento de la sesión (modo individual) o al lector local (cooperativo).
        /// </summary>
        public bool UseSessionHornSubscription
        {
            get => _useSessionHornSubscription;
            set
            {
                if (_useSessionHornSubscription == value)
                {
                    return;
                }

                _useSessionHornSubscription = value;
                if (isActiveAndEnabled)
                {
                    UnsubscribeHornInput();
                    SubscribeHornInput();
                }
            }
        }

        /// <summary>Pan estéreo aplicado al audio del autobús en cooperativo.</summary>
        public float AudioStereoPan => _audioStereoPan;

        /// <summary>Indica si el audio cooperativo se reproduce sin espacialización.</summary>
        public bool UseNonSpatialCoopAudio => _useNonSpatialCoopAudio;

        /// <summary>Indica si el autobús usa audio 3D de proximidad para un proxy remoto LAN.</summary>
        public bool IsLanRemoteProximityAudio => _isLanRemoteProximityAudio;

        /// <summary>Indica si el limitador de velocidad electrónico está activo.</summary>
        public bool SpeedLimiterEnabled { get; set; } = true;

        /// <summary>Velocidad objetivo del limitador en km/h.</summary>
        public float SpeedLimiterTargetKmh { get; set; } = 95f;

        /// <summary>Último par motor calculado en ApplyDriveAndBraking (útil para telemetría y tests EditMode).</summary>
        public float LastAppliedMotorTorque { get; private set; }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            SubscribeHornInput();
        }

        private void OnDisable()
        {
            UnsubscribeHornInput();
            StopEngineAudio();
        }

        private void OnDestroy()
        {
            UnsubscribeHornInput();
        }

        private void Update()
        {
            UpdateEngineAudio();
            UpdateBrakingAudioAndLights();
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
            if (_isRemoteProxy)
            {
                return;
            }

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
            if (limiterActiveForForward && forwardSpeedKmh >= SpeedLimiterTargetKmh - 1.0f)
            {
                float throttleScale = Mathf.Clamp01((SpeedLimiterTargetKmh - forwardSpeedKmh) / 1.0f);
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
        /// Activa o desactiva el modo proxy remoto: sin entrada local, sin motor y con cuerpo cinematico.
        /// </summary>
        public void SetRemoteProxyMode(bool isRemoteProxy)
        {
            _isRemoteProxy = isRemoteProxy;

            Rigidbody rb = GetRigidbody();
            if (rb != null)
            {
                rb.isKinematic = isRemoteProxy;
                if (isRemoteProxy)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            if (_inputReader != null)
            {
                _inputReader.ReadHardwareInput = !isRemoteProxy;
            }

            if (isRemoteProxy)
            {
                ZeroWheelTorques();
                ConfigureCoopAudio(0f, false, 1f);
            }
            else
            {
                _hasRemoteProxyState = false;
            }
        }

        /// <summary>
        /// Aplica el estado visual, sonoro y de instrumentacion recibido para un autobus proxy remoto.
        /// </summary>
        public void ApplyRemoteProxyVisualState(
            float speedKmh,
            float steerAngle,
            byte gear,
            bool braking,
            bool speedLimiterEnabled)
        {
            _hasRemoteProxyState = true;
            _remoteSpeedKmh = Mathf.Max(0f, speedKmh);
            _remoteGear = gear > 127 ? (int)gear - 256 : gear;
            _remoteBraking = braking;
            SpeedLimiterEnabled = speedLimiterEnabled;

            if (_frontLeftWheel != null)
            {
                _frontLeftWheel.steerAngle = steerAngle;
            }

            if (_frontRightWheel != null)
            {
                _frontRightWheel.steerAngle = steerAngle;
            }

            if (Application.isPlaying)
            {
                ApplyBrakeLightsState(braking && _remoteSpeedKmh >= 1.2f);
            }
        }

        private void ZeroWheelTorques()
        {
            if (_frontLeftWheel != null) _frontLeftWheel.motorTorque = 0f;
            if (_frontRightWheel != null) _frontRightWheel.motorTorque = 0f;
            if (_rearLeftWheel != null) _rearLeftWheel.motorTorque = 0f;
            if (_rearRightWheel != null) _rearRightWheel.motorTorque = 0f;
        }

        private void SubscribeHornInput()
        {
            if (_useSessionHornSubscription)
            {
                ShiftSessionController session = FindAnyObjectByType<ShiftSessionController>();
                if (session != null)
                {
                    if (_subscribedSessionController == session && _subscribedInputReader == null)
                    {
                        return;
                    }

                    UnsubscribeHornInput();
                    session.OnHornTriggered += HandleHornTriggered;
                    _subscribedSessionController = session;
                    return;
                }
            }

            if (_inputReader == null)
            {
                UnsubscribeHornInput();
                return;
            }

            if (_subscribedInputReader == _inputReader && _subscribedSessionController == null)
            {
                return;
            }

            UnsubscribeHornInput();
            _inputReader.OnHornTriggered += HandleHornTriggered;
            _subscribedInputReader = _inputReader;
        }

        private void UnsubscribeHornInput()
        {
            if (_subscribedSessionController != null)
            {
                _subscribedSessionController.OnHornTriggered -= HandleHornTriggered;
                _subscribedSessionController = null;
            }

            if (_subscribedInputReader != null)
            {
                _subscribedInputReader.OnHornTriggered -= HandleHornTriggered;
                _subscribedInputReader = null;
            }
        }

        private void HandleHornTriggered()
        {
            PlayHornAudio();
        }

        /// <summary>
        /// Reproduce la bocina del autobús con su volumen efectivo actual.
        /// </summary>
        public void PlayHornAudio()
        {
            if (!Application.isPlaying || _hornClip == null)
            {
                return;
            }

            EnsureAudioSources();
            if (_hornSource != null)
            {
                _hornSource.PlayOneShot(_hornClip, _hornVolume * GetSfxVolumeScale());
            }
        }

        /// <summary>
        /// Configura el audio cooperativo: pan estéreo, mezcla sin espacialización y escala de volumen del motor.
        /// </summary>
        public void ConfigureCoopAudio(float stereoPan, bool useNonSpatialCoopMix, float engineVolumeScale = 0.78f)
        {
            _isLanRemoteProximityAudio = false;
            _audioStereoPan = Mathf.Clamp(stereoPan, -1f, 1f);
            _useNonSpatialCoopAudio = useNonSpatialCoopMix;
            _engineVolumeScale = float.IsNaN(engineVolumeScale) || float.IsInfinity(engineVolumeScale)
                ? 1f
                : Mathf.Max(0f, engineVolumeScale);

            EnsureAudioSources();
            ApplyCoopAudioToSources();
            ApplyRolloffToSources(AudioRolloffMode.Logarithmic);
        }

        /// <summary>
        /// Configura el audio 3D de proximidad del autobús remoto en red local.
        /// </summary>
        public void ConfigureLanRemoteProximityAudio(
            float engineMinDistance = 5f,
            float engineMaxDistance = 45f,
            float hornMinDistance = 6f,
            float hornMaxDistance = 70f)
        {
            _isLanRemoteProximityAudio = true;
            _useNonSpatialCoopAudio = false;
            _audioStereoPan = 0f;
            _engineVolumeScale = 1f;
            UseSessionHornSubscription = false;

            _lanEngineMinDistance = Mathf.Max(0f, engineMinDistance);
            _lanEngineMaxDistance = Mathf.Max(_lanEngineMinDistance, engineMaxDistance);
            _lanHornMinDistance = Mathf.Max(0f, hornMinDistance);
            _lanHornMaxDistance = Mathf.Max(_lanHornMinDistance, hornMaxDistance);

            EnsureAudioSources();
            ApplyLanRemoteProximityAudio();
        }

        private void ApplyLanRemoteProximityAudio()
        {
            if (!_isLanRemoteProximityAudio)
            {
                return;
            }

            ApplyProximitySource(_idleSource, _lanEngineMinDistance, _lanEngineMaxDistance);
            ApplyProximitySource(_driveSource, _lanEngineMinDistance, _lanEngineMaxDistance);
            ApplyProximitySource(_skidSource, _lanEngineMinDistance, _lanEngineMaxDistance);
            ApplyProximitySource(_handbrakeSource, _lanEngineMinDistance, _lanEngineMaxDistance);
            ApplyProximitySource(_hornSource, _lanHornMinDistance, _lanHornMaxDistance);
        }

        private static void ApplyProximitySource(AudioSource source, float minDistance, float maxDistance)
        {
            if (source == null)
            {
                return;
            }

            source.panStereo = 0f;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
        }

        private void ApplyRolloffToSources(AudioRolloffMode mode)
        {
            if (_hornSource != null) _hornSource.rolloffMode = mode;
            if (_idleSource != null) _idleSource.rolloffMode = mode;
            if (_driveSource != null) _driveSource.rolloffMode = mode;
            if (_skidSource != null) _skidSource.rolloffMode = mode;
            if (_handbrakeSource != null) _handbrakeSource.rolloffMode = mode;
        }

        private void ApplyCoopAudioToSources()
        {
            if (_isLanRemoteProximityAudio)
            {
                ApplyLanRemoteProximityAudio();
                return;
            }

            ApplyCoopAudioToSource(_hornSource, 0.35f);
            ApplyCoopAudioToSource(_idleSource, 0.5f);
            ApplyCoopAudioToSource(_driveSource, 0.5f);
            ApplyCoopAudioToSource(_skidSource, 0.4f);
            ApplyCoopAudioToSource(_handbrakeSource, 0.35f);
        }

        private void ApplyCoopAudioToSource(AudioSource source, float defaultSpatialBlend)
        {
            if (source == null)
            {
                return;
            }

            source.panStereo = _audioStereoPan;
            source.spatialBlend = _useNonSpatialCoopAudio ? 0f : defaultSpatialBlend;
        }

        private static float GetSfxVolumeScale()
        {
            return CareerManager.ActiveSfxVolume;
        }

        private void EnsureAudioSources()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_hornSource == null && _hornClip != null)
            {
                _hornSource = gameObject.AddComponent<AudioSource>();
                _hornSource.playOnAwake = false;
                _hornSource.loop = false;
                _hornSource.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.35f;
                _hornSource.panStereo = _audioStereoPan;
            }

            if (_idleSource == null && _engineIdleClip != null)
            {
                _idleSource = gameObject.AddComponent<AudioSource>();
                _idleSource.clip = _engineIdleClip;
                _idleSource.playOnAwake = false;
                _idleSource.loop = true;
                _idleSource.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.5f;
                _idleSource.panStereo = _audioStereoPan;
                _idleSource.volume = 0f;
            }

            if (_driveSource == null && _engineDriveClip != null)
            {
                _driveSource = gameObject.AddComponent<AudioSource>();
                _driveSource.clip = _engineDriveClip;
                _driveSource.playOnAwake = false;
                _driveSource.loop = true;
                _driveSource.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.5f;
                _driveSource.panStereo = _audioStereoPan;
                _driveSource.volume = 0f;
            }

            if (_skidSource == null && _brakeSkidClip != null)
            {
                _skidSource = gameObject.AddComponent<AudioSource>();
                _skidSource.clip = _brakeSkidClip;
                _skidSource.playOnAwake = false;
                _skidSource.loop = true;
                _skidSource.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.4f;
                _skidSource.panStereo = _audioStereoPan;
                _skidSource.volume = 0f;
            }

            if (_handbrakeSource == null && _handbrakeStopClip != null)
            {
                _handbrakeSource = gameObject.AddComponent<AudioSource>();
                _handbrakeSource.playOnAwake = false;
                _handbrakeSource.loop = false;
                _handbrakeSource.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.35f;
                _handbrakeSource.panStereo = _audioStereoPan;
            }

            ApplyCoopAudioToSources();
        }

        private void StopEngineAudio()
        {
            if (_idleSource != null && _idleSource.isPlaying)
            {
                _idleSource.Stop();
            }

            if (_driveSource != null && _driveSource.isPlaying)
            {
                _driveSource.Stop();
            }

            if (_skidSource != null && _skidSource.isPlaying)
            {
                _skidSource.Stop();
            }
        }

        private void UpdateEngineAudio()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_engineIdleClip == null && _engineDriveClip == null)
            {
                return;
            }

            EnsureAudioSources();

            if (Time.timeScale <= 0.001f)
            {
                if (_idleSource != null) _idleSource.volume = 0f;
                if (_driveSource != null) _driveSource.volume = 0f;
                return;
            }

            float targetLoad;
            if (_isRemoteProxy && _hasRemoteProxyState)
            {
                targetLoad = Mathf.Clamp01(Mathf.Abs(_remoteSpeedKmh) / 60f);
            }
            else
            {
                float throttle = _inputReader != null ? _inputReader.ThrottleInput : 0f;
                float brake = _inputReader != null ? _inputReader.BrakeInput : 0f;
                targetLoad = CurrentGear < 0 ? Mathf.Max(throttle, brake) : throttle;
            }

            bool isAcceleratingNow = targetLoad > 0.12f;
            if (_wasAccelerating && !isAcceleratingNow && CurrentSpeedKmh > 5f)
            {
                _decelFeedbackTimer = 0.65f;
            }
            _wasAccelerating = isAcceleratingNow;

            if (_decelFeedbackTimer > 0f)
            {
                _decelFeedbackTimer = Mathf.Max(0f, _decelFeedbackTimer - Time.deltaTime);
            }

            float loadRate = isAcceleratingNow ? 6.0f : 1.6f;
            _smoothedEngineLoad = Mathf.MoveTowards(_smoothedEngineLoad, targetLoad, Time.deltaTime * loadRate);

            float idleRpm = Transmission != null ? _transmission.Tuning.IdleRpm : 800f;
            float maxRpm = MaxRpm;
            float rpmNorm = Mathf.Clamp01((CurrentRpm - idleRpm) / Mathf.Max(1f, maxRpm - idleRpm));

            int gear = CurrentGear;
            if (_lastAudioGear != 0 && gear != _lastAudioGear && gear > 0)
            {
                _shiftDipTimer = 0.14f;
            }
            _lastAudioGear = gear;

            if (_shiftDipTimer > 0f)
            {
                _shiftDipTimer = Mathf.Max(0f, _shiftDipTimer - Time.deltaTime);
            }
            float shiftFactor = _shiftDipTimer > 0f ? 0.65f : 1f;
            float decelNorm = _decelFeedbackTimer / 0.65f;

            float sfxScale = GetSfxVolumeScale();

            if (_idleSource != null)
            {
                if (!_idleSource.isPlaying) _idleSource.Play();
                // Idle es ~8.2 dB mas fuerte en bruto que Drive; se atenua para que nunca supere a la aceleracion
                float idleGain = Mathf.Lerp(0.28f, 0.04f, Mathf.Max(_smoothedEngineLoad, decelNorm * 0.6f));
                _idleSource.volume = Mathf.Clamp01(_engineVolume * idleGain * sfxScale * _engineVolumeScale);
                _idleSource.pitch = Mathf.Lerp(_idleSource.pitch, Mathf.Lerp(0.95f, 1.12f, rpmNorm), Time.deltaTime * 8f);
            }

            if (_driveSource != null)
            {
                if (!_driveSource.isPlaying) _driveSource.Play();
                float accelPresence = Mathf.Clamp01(_smoothedEngineLoad * 0.90f + rpmNorm * 0.35f);
                float decelPresence = decelNorm * 0.52f;
                float drivePresence = Mathf.Max(accelPresence, decelPresence);
                _driveSource.volume = Mathf.Clamp01(_engineVolume * 1.65f * drivePresence * shiftFactor * sfxScale * _engineVolumeScale);

                float gearOffset = gear > 1 ? (gear - 1) * 0.035f : 0f;
                float engineBrakeDrop = _decelFeedbackTimer > 0f ? -0.18f * (1f - decelNorm) : 0f;
                float targetPitch = Mathf.Clamp(Mathf.Lerp(0.84f, 1.44f, rpmNorm) + gearOffset + engineBrakeDrop, 0.72f, 1.55f);
                _driveSource.pitch = Mathf.Lerp(_driveSource.pitch, targetPitch, Time.deltaTime * 10f);
            }
        }

        private void UpdateBrakingAudioAndLights()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (Time.timeScale <= 0.001f)
            {
                if (_skidSource != null && _skidSource.isPlaying)
                {
                    _skidSource.Stop();
                }
                return;
            }

            if (_isRemoteProxy && _hasRemoteProxyState)
            {
                ApplyBrakeLightsState(_remoteBraking && _remoteSpeedKmh >= 1.2f);
                EnsureAudioSources();
                if (_skidSource != null)
                {
                    bool proxyShouldPlaySkid = _remoteBraking && _remoteSpeedKmh > 18f;
                    if (proxyShouldPlaySkid && !_skidSource.isPlaying)
                    {
                        _skidSource.volume = _brakeSkidVolume * GetSfxVolumeScale() * 0.6f;
                        _skidSource.Play();
                    }
                    else if (!proxyShouldPlaySkid && _skidSource.isPlaying)
                    {
                        _skidSource.Stop();
                    }
                }
                return;
            }

            float brake = _inputReader != null ? _inputReader.BrakeInput : 0f;
            float throttle = _inputReader != null ? _inputReader.ThrottleInput : 0f;
            bool handbrake = _inputReader != null && _inputReader.HandbrakeInput;
            float forwardSpeedMs = GetRigidbody() != null ? Vector3.Dot(_rigidbody.linearVelocity, transform.forward) : 0f;

            bool isBrakingInput = handbrake ||
                                  (brake > 0.05f && forwardSpeedMs > 0.25f) ||
                                  (throttle > 0.05f && forwardSpeedMs < -0.25f);
            bool isMoving = CurrentSpeedKmh >= 1.2f;

            ApplyBrakeLightsState(isBrakingInput && isMoving);

            EnsureAudioSources();
            float sfxScale = GetSfxVolumeScale();

            if (isMoving && isBrakingInput)
            {
                _wasBrakingWhileMoving = true;
            }
            else
            {
                if (!isMoving && _wasBrakingWhileMoving)
                {
                    _wasBrakingWhileMoving = false;
                    if (_handbrakeSource != null && _handbrakeStopClip != null)
                    {
                        _handbrakeSource.PlayOneShot(_handbrakeStopClip, _handbrakeStopVolume * sfxScale);
                    }
                }
                else if (!isBrakingInput)
                {
                    _wasBrakingWhileMoving = false;
                }
            }

            bool shouldPlaySkid = isMoving && (handbrake || (brake >= 0.65f && CurrentSpeedKmh > 18f));
            if (shouldPlaySkid)
            {
                if (_skidSource != null)
                {
                    float skidIntensity = handbrake ? 1f : Mathf.InverseLerp(0.65f, 1f, brake);
                    _skidSource.volume = _brakeSkidVolume * sfxScale * skidIntensity;
                    if (!_skidSource.isPlaying && _skidSource.volume > 0.001f)
                    {
                        _skidSource.Play();
                    }
                }
            }
            else if (_skidSource != null && _skidSource.isPlaying)
            {
                _skidSource.Stop();
            }
        }

        private void ApplyBrakeLightsState(bool lit)
        {
            if (_brakeLightRenderers == null || _brakeLightRenderers.Length == 0)
            {
                ResolveBrakeLightRenderers();
            }

            if (_brakeLightRenderers == null || _brakeLightRenderers.Length == 0)
            {
                return;
            }

            if (_brakeLightPropBlock == null)
            {
                _brakeLightPropBlock = new MaterialPropertyBlock();
            }
            else if (_brakeLightsLit == lit)
            {
                return;
            }

            _brakeLightsLit = lit;
            Color baseCol = lit ? new Color(1.0f, 0.03f, 0.03f, 1f) : new Color(0.42f, 0.02f, 0.02f, 1f);
            Color emissionCol = lit ? new Color(2.2f, 0.01f, 0.01f, 1f) : new Color(0.30f, 0.005f, 0.005f, 1f);

            for (int i = 0; i < _brakeLightRenderers.Length; i++)
            {
                Renderer r = _brakeLightRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_brakeLightPropBlock);
                _brakeLightPropBlock.SetColor(BaseColorShaderId, baseCol);
                _brakeLightPropBlock.SetColor(ColorShaderId, baseCol);
                _brakeLightPropBlock.SetColor(EmissionColorShaderId, emissionCol);
                r.SetPropertyBlock(_brakeLightPropBlock);
            }
        }

        private void ResolveBrakeLightRenderers()
        {
            var found = new System.Collections.Generic.List<Renderer>(3);
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                string n = children[i].name;
                if (n == "Taillight_L" || n == "Taillight_R" || n == "RearHighBrakeLight")
                {
                    Renderer r = children[i].GetComponent<Renderer>();
                    if (r != null)
                    {
                        found.Add(r);
                    }
                }
            }
            _brakeLightRenderers = found.ToArray();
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
