using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Input;
using CampusBusDriver.Runtime.Traffic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusBusDriver.Runtime.Camera
{
    /// <summary>
    /// Cámara orbital en tercera persona con pivote centrado permanente en el autobús (GRA-02).
    /// Garantiza matemáticamente que el vehículo esté siempre en el centro de la pantalla
    /// y permite orbitar 360° con el ratón y hacer zoom con la rueda.
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraFollow : MonoBehaviour
    {
        [Header("Target & Center Pivot")]
        [Tooltip("Transform del autobús u objetivo a seguir.")]
        [SerializeField] private Transform _target;

        [Tooltip("Punto focal fijo en el autobús. (0, 1.8, 0) apunta al centro visual de la carrocería.")]
        [SerializeField] private Vector3 _lookOffset = new Vector3(0f, 1.8f, 0f);

        [Tooltip("Desplazamiento base relativo al objetivo (usado para inicializar distancia y altura).")]
        [SerializeField] private Vector3 _offset = new Vector3(0f, 4.5f, -9f);

        [Header("Orbit Controls (Mouse)")]
        [Tooltip("Sensibilidad horizontal (Yaw) del ratón en grados.")]
        [SerializeField] private float _mouseSensitivityX = 1.5f;

        [Tooltip("Sensibilidad vertical (Pitch) del ratón en grados.")]
        [SerializeField] private float _mouseSensitivityY = 1.5f;

        [Tooltip("Ángulo vertical mínimo (Pitch) en grados (evita atravesar el asfalto).")]
        [SerializeField] private float _minPitch = -5f;

        [Tooltip("Ángulo vertical máximo (Pitch) en grados.")]
        [SerializeField] private float _maxPitch = 80f;

        [Tooltip("Si está activo, sólo orbita mientras se mantenga pulsado el botón derecho del ratón.")]
        [SerializeField] private bool _requireRightClickToOrbit = false;

        [Header("Orbit Controls (Gamepad)")]
        [Tooltip("Velocidad horizontal (Yaw) de órbita con el stick derecho en grados/segundo.")]
        [SerializeField] private float _gamepadOrbitSpeedX = 135f;

        [Tooltip("Velocidad vertical (Pitch) de órbita con el stick derecho en grados/segundo.")]
        [SerializeField] private float _gamepadOrbitSpeedY = 95f;

        [Tooltip("Cantidad de niveles discretos de zoom al ciclar con el mando.")]
        [SerializeField, Min(2)] private int _gamepadZoomTickCount = 4;

        [Header("Zoom Controls (Scroll Wheel)")]
        [Tooltip("Sensibilidad de zoom con la rueda del ratón.")]
        [SerializeField] private float _zoomSensitivity = 1.5f;

        [Tooltip("Distancia mínima permitida al pivote en metros.")]
        [SerializeField] private float _minDistance = 4.0f;

        [Tooltip("Distancia máxima permitida al pivote en metros.")]
        [SerializeField] private float _maxDistance = 22.0f;

        [Header("Position Smoothing")]
        [Tooltip("Velocidad de seguimiento de posición hacia el pivote.")]
        [SerializeField] private float _smoothSpeed = 15f;

        [Tooltip("Velocidad de amortiguación vertical del pivote para absorber baches de suspensión sin introducir lag horizontal (0 = seguimiento vertical rígido).")]
        [SerializeField] private float _verticalSmoothSpeed = 14f;

        [Tooltip("Desviación vertical máxima en metros permitida al suavizado del pivote antes de acotar.")]
        [SerializeField] private float _maxVerticalPivotLag = 0.20f;

        [Tooltip("Salto vertical mínimo en metros que se interpreta como teletransporte para enganchar inmediatamente el pivote.")]
        [SerializeField] private float _teleportSnapThreshold = 2.0f;

        [Header("Performance Culling")]
        [SerializeField] private bool _applyLayerCullDistances = true;
        [SerializeField, Min(0f)] private float _decorSmallCullDistance = 170f;
        [SerializeField, Min(0f)] private float _pedestrianCullDistance = 150f;
        [SerializeField, Min(0f)] private float _trafficCullDistance = 260f;

        private float _yaw = 0f;
        private float _pitch = 16.7f;
        private float _targetDistance = 9.39f;
        private float _currentDistance = 9.39f;
        private bool _initialized;
        private float _smoothedPivotY;
        private bool _hasSmoothedPivotY;

        private float _defaultYaw = 0f;
        private float _defaultPitch = 16.7f;
        private float _defaultDistance = 9.39f;

        private bool _isMenuOpen = false;
        private bool _isRecentering = false;
        private float _recenterDuration = 1.0f;
        private float _sensitivityMultiplier = 1f;
        private float _gamepadSensitivityMultiplier = 1.0f;
        private int _currentGamepadZoomTick;

        private bool _useExplicitAssignment;
        private bool _allowKeyboardMouse = true;
        private int _assignedGamepadIndex = -1;
        private Func<IReadOnlyList<Gamepad>> _gamepadsProvider;

        /// <summary>Indica si la asignación explícita de cooperativo está activa.</summary>
        public bool HasExplicitAssignment => _useExplicitAssignment;

        /// <summary>Indica si esta cámara puede usar teclado y ratón.</summary>
        public bool AllowKeyboardMouse => _allowKeyboardMouse;

        /// <summary>Índice de mando asignado, o -1 si no tiene mando.</summary>
        public int AssignedGamepadIndex => _assignedGamepadIndex;

        /// <summary>
        /// Aplica una asignación explícita de dispositivos para un jugador cooperativo.
        /// </summary>
        public void ApplyCoopAssignment(CoopPlayerInputAssignment assignment)
        {
            _useExplicitAssignment = true;
            _allowKeyboardMouse = assignment.AllowKeyboardMouse;
            _assignedGamepadIndex = assignment.GamepadIndex;
        }

        /// <summary>
        /// Limpia la asignación explícita y restaura el comportamiento individual previo.
        /// </summary>
        public void ClearCoopAssignment()
        {
            _useExplicitAssignment = false;
            _allowKeyboardMouse = true;
            _assignedGamepadIndex = -1;
        }

        /// <summary>Permite inyectar un proveedor de mandos en pruebas sin depender del hardware real.</summary>
        public void SetGamepadsProviderForTest(Func<IReadOnlyList<Gamepad>> provider)
        {
            _gamepadsProvider = provider;
        }

        /// <summary>
        /// Resuelve el mando asignado a esta cámara según el modo actual.
        /// </summary>
        public Gamepad ResolveAssignedGamepad()
        {
            if (!_useExplicitAssignment)
            {
                return Gamepad.current;
            }

            if (_assignedGamepadIndex < 0)
            {
                return null;
            }

            IReadOnlyList<Gamepad> provided = _gamepadsProvider?.Invoke();
            if (provided != null && _assignedGamepadIndex < provided.Count)
            {
                return provided[_assignedGamepadIndex];
            }

            if (_assignedGamepadIndex < Gamepad.all.Count)
            {
                return Gamepad.all[_assignedGamepadIndex];
            }

            return null;
        }

        /// <summary>
        /// Aplica un viewport de pantalla dividida y, opcionalmente, desactiva el AudioListener
        /// y la etiqueta MainCamera de la cámara para evitar duplicados en el segundo canal.
        /// </summary>
        public void ConfigureSplitScreenViewport(Rect viewportRect, bool disableAudioListener)
        {
            UnityEngine.Camera targetCamera = GetComponent<UnityEngine.Camera>();
            if (targetCamera != null)
            {
                targetCamera.rect = viewportRect;
            }

            if (!disableAudioListener)
            {
                return;
            }

            AudioListener[] listeners = GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null)
                {
                    listeners[i].enabled = false;
                }
            }

            gameObject.tag = "Untagged";
        }

        /// <summary>Indica si un menú o panel de interfaz se encuentra actualmente abierto.</summary>
        public bool IsMenuOpen
        {
            get => _isMenuOpen;
            set
            {
                _isMenuOpen = value;
                if (_isMenuOpen)
                {
                    RecenterSmooth();
                }
                else
                {
                    _isRecentering = false;
                }
            }
        }

        /// <summary>
        /// Cancela inmediatamente cualquier recentrado activo.
        /// </summary>
        public void CancelRecenter() => _isRecentering = false;

        /// <summary>Indica si el juego se encuentra en estado de menú (explícito o por pausa Time.timeScale == 0).</summary>
        public bool IsInMenu => _isMenuOpen || Time.timeScale == 0f;

        /// <summary>Indica si el recentrado cinemático suave está actualmente en progreso.</summary>
        public bool IsRecentering => _isRecentering;

        /// <summary>Yaw de referencia inicial derivado del offset de diseño.</summary>
        public float DefaultYaw => _defaultYaw;

        /// <summary>Pitch de referencia inicial derivado del offset de diseño.</summary>
        public float DefaultPitch => _defaultPitch;

        /// <summary>Distancia de referencia inicial derivada del offset de diseño.</summary>
        public float DefaultDistance => _defaultDistance;

        /// <summary>Transform del objetivo seguido.</summary>
        public Transform Target
        {
            get => _target;
            set
            {
                _target = value;
                _hasSmoothedPivotY = false;
                if (_target != null)
                {
                    EffectivePivot = _target.position + _lookOffset;
                    if (!_initialized)
                    {
                        InitializeFromOffset();
                    }
                }
            }
        }

        /// <summary>Offset del punto focal respecto a la raíz del objetivo (garantía de centrado).</summary>
        public Vector3 LookOffset
        {
            get => _lookOffset;
            set
            {
                _lookOffset = value;
                InitializeFromOffset();
            }
        }

        /// <summary>Desplazamiento base relativo al objetivo.</summary>
        public Vector3 Offset
        {
            get => _offset;
            set
            {
                _offset = value;
                InitializeFromOffset();
            }
        }

        public float MouseSensitivityX
        {
            get => _mouseSensitivityX;
            set => _mouseSensitivityX = value;
        }

        public float MouseSensitivityY
        {
            get => _mouseSensitivityY;
            set => _mouseSensitivityY = value;
        }

        /// <summary>Multiplicador global de sensibilidad de órbita en rango [0.25, 3.0].</summary>
        public float SensitivityMultiplier => _sensitivityMultiplier;

        /// <summary>Multiplicador de sensibilidad de órbita con gamepad en rango [0.25, 3.0].</summary>
        public float GamepadSensitivityMultiplier => _gamepadSensitivityMultiplier;

        /// <summary>Índice actual del tick de zoom discreto para gamepad.</summary>
        public int CurrentGamepadZoomTick => _currentGamepadZoomTick;

        /// <summary>
        /// Aplica un multiplicador global de sensibilidad de órbita acotado al rango [0.25, 3.0].
        /// </summary>
        public void ApplySensitivityMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier))
            {
                _sensitivityMultiplier = 1f;
                return;
            }

            _sensitivityMultiplier = Mathf.Clamp(multiplier, 0.25f, 3.0f);
        }

        /// <summary>
        /// Aplica un multiplicador de sensibilidad de órbita para gamepad acotado al rango [0.25, 3.0].
        /// </summary>
        public void ApplyGamepadSensitivityMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier))
            {
                _gamepadSensitivityMultiplier = 1.0f;
                return;
            }

            _gamepadSensitivityMultiplier = Mathf.Clamp(multiplier, 0.25f, 3.0f);
        }

        /// <summary>
        /// Cicla al siguiente nivel discreto de zoom para gamepad.
        /// </summary>
        public void CycleGamepadZoomTick()
        {
            _currentGamepadZoomTick = GamepadInputConditioner.NextZoomTick(
                _currentGamepadZoomTick,
                _gamepadZoomTickCount);

            float nextDistance = GamepadInputConditioner.ComputeZoomTickDistance(
                _currentGamepadZoomTick,
                _defaultDistance,
                _maxDistance,
                _gamepadZoomTickCount);

            _targetDistance = Mathf.Clamp(nextDistance, _minDistance, _maxDistance);
            _isRecentering = false;
        }

        public float ZoomSensitivity
        {
            get => _zoomSensitivity;
            set => _zoomSensitivity = value;
        }

        public float MinDistance
        {
            get => _minDistance;
            set => _minDistance = Mathf.Max(0.5f, value);
        }

        public float MaxDistance
        {
            get => _maxDistance;
            set => _maxDistance = Mathf.Max(_minDistance, value);
        }

        public float SmoothSpeed
        {
            get => _smoothSpeed;
            set => _smoothSpeed = Mathf.Max(0f, value);
        }

        public float VerticalSmoothSpeed
        {
            get => _verticalSmoothSpeed;
            set => _verticalSmoothSpeed = Mathf.Max(0f, value);
        }

        public float MaxVerticalPivotLag
        {
            get => _maxVerticalPivotLag;
            set => _maxVerticalPivotLag = Mathf.Max(0f, value);
        }

        /// <summary>Pivote efectivo utilizado actualmente para posicionar y orientar la cámara.</summary>
        public Vector3 EffectivePivot { get; private set; }

        /// <summary>Ángulo horizontal actual de órbita (Yaw en grados).</summary>
        public float Yaw => _yaw;

        /// <summary>Ángulo vertical actual de órbita (Pitch en grados).</summary>
        public float Pitch => _pitch;

        /// <summary>Distancia actual de la cámara al pivote central del autobús.</summary>
        public float CurrentDistance => _currentDistance;

        /// <summary>Distancia objetivo calculada para el zoom orbital.</summary>
        public float TargetDistance => _targetDistance;

        private void Awake()
        {
            InitializeFromOffset();
            ApplyLayerCullDistances();
        }

        private void OnEnable()
        {
            ApplyLayerCullDistances();
        }

        /// <summary>
        /// Configura las distancias esféricas de culling por capa en la cámara adjunta.
        /// </summary>
        public void ApplyLayerCullDistances()
        {
            if (!_applyLayerCullDistances)
            {
                return;
            }

            UnityEngine.Camera cam = GetComponent<UnityEngine.Camera>();
            if (cam == null)
            {
                return;
            }

            float[] distances = new float[32];
            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.DecorSmall, out int decorSmallLayer))
            {
                distances[decorSmallLayer] = _decorSmallCullDistance;
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.Pedestrian, out int pedestrianLayer))
            {
                distances[pedestrianLayer] = _pedestrianCullDistance;
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int trafficDrivingLayer))
            {
                distances[trafficDrivingLayer] = _trafficCullDistance;
            }

            if (TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDisabled, out int trafficDisabledLayer))
            {
                distances[trafficDisabledLayer] = _trafficCullDistance;
            }

            cam.layerCullDistances = distances;
            cam.layerCullSpherical = true;
        }

        private void InitializeFromOffset()
        {
            Vector3 diff = _offset - _lookOffset;
            float horizontalDistance = Mathf.Sqrt(diff.x * diff.x + diff.z * diff.z);
            _targetDistance = Mathf.Clamp(diff.magnitude, _minDistance, _maxDistance);
            _currentDistance = _targetDistance;

            if (horizontalDistance > 0.001f || Mathf.Abs(diff.y) > 0.001f)
            {
                _pitch = Mathf.Clamp(Mathf.Atan2(diff.y, horizontalDistance) * Mathf.Rad2Deg, _minPitch, _maxPitch);
                _yaw = Mathf.Atan2(diff.x, -diff.z) * Mathf.Rad2Deg;
            }

            _defaultDistance = _targetDistance;
            _defaultPitch = _pitch;
            _defaultYaw = _yaw;

            _hasSmoothedPivotY = false;
            if (_target != null)
            {
                EffectivePivot = _target.position + _lookOffset;
            }

            _initialized = true;
        }

        private static float ComputeExponentialFactor(float rate, float deltaTime)
        {
            if (deltaTime <= 0f || rate <= 0f)
            {
                return 0f;
            }

            return 1f - Mathf.Exp(-rate * deltaTime);
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            HandleInput();

            float unscaledDt = Time.unscaledDeltaTime;
            if (_isRecentering)
            {
                UpdateRecenter(unscaledDt);
            }

            // Si estamos en menú o recentrando, aplicamos unscaledDeltaTime para que la interpolación
            // fluya suavemente incluso con el juego en pausa (Time.timeScale == 0).
            float dt = (IsInMenu || _isRecentering) ? unscaledDt : Time.deltaTime;
            UpdateTransform(dt);
        }

        private void HandleInput()
        {
            // Si cualquier menú está abierto o Time.timeScale == 0, se ignora completamente el input de cámara
            if (IsInMenu)
            {
                return;
            }

            bool mouseAllowed = !_useExplicitAssignment || _allowKeyboardMouse;
            Mouse mouse = mouseAllowed ? Mouse.current : null;
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                Vector2 scroll = mouse.scroll.ReadValue();
                bool hasMouseMovement = delta.sqrMagnitude > 0.0001f;
                bool hasScroll = Mathf.Abs(scroll.y) > 0.001f;
                bool hasRightClick = mouse.rightButton.isPressed;

                // Prioridad absoluta al control manual: si el jugador mueve el ratón, hace clic o zoom,
                // cancela de inmediato el recentrado automático
                if (hasMouseMovement || hasScroll || hasRightClick)
                {
                    _isRecentering = false;
                }

                // 1. Órbita con el ratón
                bool canOrbit = !_requireRightClickToOrbit || hasRightClick;
                if (canOrbit && hasMouseMovement)
                {
                    _yaw += delta.x * _mouseSensitivityX * _sensitivityMultiplier * 0.1f;
                    _pitch -= delta.y * _mouseSensitivityY * _sensitivityMultiplier * 0.1f;
                    _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
                }

                // 2. Zoom con la rueda del ratón
                if (hasScroll)
                {
                    float scrollDelta = Mathf.Sign(scroll.y) * _zoomSensitivity;
                    _targetDistance = Mathf.Clamp(_targetDistance - scrollDelta, _minDistance, _maxDistance);
                    _currentGamepadZoomTick = GamepadInputConditioner.FindNearestZoomTick(
                        _targetDistance,
                        _defaultDistance,
                        _maxDistance,
                        _gamepadZoomTickCount);
                }
            }

            Gamepad gamepad = ResolveAssignedGamepad();
            if (gamepad != null)
            {
                Vector2 rightStick = gamepad.rightStick.ReadValue();
                GamepadInputConditioner.ApplyRadialDeadzone(
                    rightStick.x,
                    rightStick.y,
                    out float stickX,
                    out float stickY);

                if (Mathf.Abs(stickX) > 0.0001f || Mathf.Abs(stickY) > 0.0001f)
                {
                    _isRecentering = false;
                    float dt = Time.unscaledDeltaTime;
                    _yaw += stickX * _gamepadOrbitSpeedX * _gamepadSensitivityMultiplier * dt;
                    _pitch -= stickY * _gamepadOrbitSpeedY * _gamepadSensitivityMultiplier * dt;
                    _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
                }

                if (gamepad.dpad.down.wasPressedThisFrame)
                {
                    CycleGamepadZoomTick();
                }
            }
        }

        /// <summary>
        /// Activa el recentrado suave cinemático hacia la vista trasera centrada del vehículo.
        /// </summary>
        /// <param name="duration">Duración estimada del recentrado en segundos (tiempo real unscaled).</param>
        public void RecenterSmooth(float duration = 1.0f)
        {
            _recenterDuration = Mathf.Max(0.05f, duration);
            _currentGamepadZoomTick = 0;
            _isRecentering = true;
        }

        /// <summary>
        /// Avanza un paso de interpolación de recentrado suave utilizando delta time desacoplado de la escala temporal.
        /// Interpola Yaw hacia la trasera del vehículo (_target.eulerAngles.y o _defaultYaw),
        /// Pitch hacia _defaultPitch y distancia hacia _defaultDistance.
        /// </summary>
        /// <param name="unscaledDt">Delta time sin escalar (ej. Time.unscaledDeltaTime).</param>
        public void UpdateRecenter(float unscaledDt)
        {
            if (!_isRecentering)
            {
                return;
            }

            float targetYaw = _target != null ? _target.eulerAngles.y : _defaultYaw;
            float smoothRate = _recenterDuration > 0.001f ? (5.0f / _recenterDuration) : 5.0f;
            float step = unscaledDt >= _recenterDuration
                ? 1f
                : ComputeExponentialFactor(smoothRate, Mathf.Max(0f, unscaledDt));

            _yaw = Mathf.LerpAngle(_yaw, targetYaw, step);
            _pitch = Mathf.Lerp(_pitch, _defaultPitch, step);
            _targetDistance = Mathf.Lerp(_targetDistance, _defaultDistance, step);
            _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, step);

            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, targetYaw)) < 0.1f &&
                Mathf.Abs(_pitch - _defaultPitch) < 0.1f &&
                Mathf.Abs(_targetDistance - _defaultDistance) < 0.05f)
            {
                _yaw = targetYaw;
                _pitch = _defaultPitch;
                _targetDistance = _defaultDistance;
                _currentDistance = _defaultDistance;
                _isRecentering = false;
            }
        }

        /// <summary>
        /// Inyecta directamente rotación orbital y distancia.
        /// </summary>
        public void SetOrbit(float yaw, float pitch, float distance)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, _minPitch, _maxPitch);
            _targetDistance = Mathf.Clamp(distance, _minDistance, _maxDistance);
            _currentDistance = _targetDistance;
        }

        /// <summary>
        /// Actualiza la posición orbital y orienta la cámara DIRECTAMENTE al pivote del autobús.
        /// Garantiza que el vehículo permanezca matemáticamente centrado en pantalla.
        /// </summary>
        public void UpdateTransform(float deltaTime)
        {
            if (_target == null)
            {
                return;
            }

            if (!_initialized)
            {
                InitializeFromOffset();
            }

            // 1. Pivote objetivo en el autobús
            Vector3 targetPivot = _target.position + _lookOffset;

            // 2. Zoom exponencial independiente del framerate
            if (deltaTime > 0f && _smoothSpeed > 0f)
            {
                float zoomAlpha = ComputeExponentialFactor(_smoothSpeed, deltaTime);
                _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, zoomAlpha);
            }
            else
            {
                _currentDistance = _targetDistance;
            }

            // 3. Pivote efectivo con XZ exacto y suavizado vertical acotado
            if (deltaTime <= 0f ||
                _verticalSmoothSpeed <= 0f ||
                !_hasSmoothedPivotY ||
                Mathf.Abs(targetPivot.y - _smoothedPivotY) >= _teleportSnapThreshold)
            {
                _smoothedPivotY = targetPivot.y;
                _hasSmoothedPivotY = true;
            }
            else
            {
                float verticalAlpha = ComputeExponentialFactor(_verticalSmoothSpeed, deltaTime);
                _smoothedPivotY = Mathf.Lerp(_smoothedPivotY, targetPivot.y, verticalAlpha);
                if (_maxVerticalPivotLag > 0f)
                {
                    _smoothedPivotY = Mathf.Clamp(
                        _smoothedPivotY,
                        targetPivot.y - _maxVerticalPivotLag,
                        targetPivot.y + _maxVerticalPivotLag);
                }
            }

            Vector3 effectivePivot = new Vector3(targetPivot.x, _smoothedPivotY, targetPivot.z);
            EffectivePivot = effectivePivot;

            // 4. Posicionamiento directo sobre la esfera orbital (sin lag horizontal en espacio mundo)
            Quaternion orbitRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = effectivePivot - (orbitRotation * Vector3.forward * _currentDistance);

            // 5. GARANTÍA DE CENTRADO PERMANENTE: La cámara mira siempre directamente al pivote efectivo
            transform.LookAt(effectivePivot);
        }

        /// <summary>
        /// Posiciona y orienta instantáneamente la cámara sin ninguna interpolación.
        /// </summary>
        public void SnapToTarget()
        {
            _hasSmoothedPivotY = false;
            _isRecentering = false;
            if (_target != null)
            {
                _yaw = _target.eulerAngles.y;
            }
            UpdateTransform(0f);
        }
    }
}
