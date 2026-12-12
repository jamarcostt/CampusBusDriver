using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Input;
using CampusBusDriver.Runtime.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusBusDriver.Runtime.Input
{
    /// <summary>
    /// Adaptador de entrada desacoplado para el autobús basado en el nuevo Input System de Unity.
    /// Provee lectura directa de teclado y gamepad con fallback seguro cuando no hay dispositivos físicos.
    /// </summary>
    [DisallowMultipleComponent]
    public class BusInputReader : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Si está activo, lee las entradas del hardware conectado en cada frame.")]
        [SerializeField] private bool _readHardwareInput = true;

        [Tooltip("Tecla asignada para alternar la apertura/cierre de puertas.")]
        [SerializeField] private Key _doorKey = Key.E;

        [Tooltip("Tecla asignada para el freno de mano.")]
        [SerializeField] private Key _handbrakeKey = Key.Space;

        [Tooltip("Tecla asignada para activar el claxon.")]
        [SerializeField] private Key _hornKey = Key.Q;

        [Tooltip("Tecla asignada para recolocar el autobús si queda atascado.")]
        [SerializeField] private Key _repositionKey = Key.R;

        [Tooltip("Tecla asignada para alternar el limitador de velocidad.")]
        [SerializeField] private Key _speedLimiterKey = Key.X;

        [Tooltip("Si está activo, invierte el sentido horizontal de la dirección leída del hardware.")]
        [SerializeField] private bool _invertSteering;

        private bool _lockedHoldHandbrake;

        private bool _useExplicitAssignment;
        private bool _allowKeyboardMouse = true;
        private int _assignedGamepadIndex = -1;
        private CoopPlayerSlot _playerSlot = CoopPlayerSlot.Player1;
        private Func<IReadOnlyList<Gamepad>> _gamepadsProvider;

        /// <summary>Indica si el último dispositivo de entrada con actividad real fue un gamepad.</summary>
        public static bool LastInputWasGamepad => InputDeviceModeTracker.IsGamepadActive;

        /// <summary>Indica si la asignación explícita de cooperativo está activa.</summary>
        public bool HasExplicitAssignment => _useExplicitAssignment;

        /// <summary>Franja de jugador asignada a este lector.</summary>
        public CoopPlayerSlot PlayerSlot => _playerSlot;

        /// <summary>Indica si este lector puede usar teclado y ratón.</summary>
        public bool AllowKeyboardMouse => _allowKeyboardMouse;

        /// <summary>Índice de mando asignado, o -1 si no tiene mando.</summary>
        public int AssignedGamepadIndex => _assignedGamepadIndex;

        /// <summary>Último modo de entrada con actividad real para este jugador.</summary>
        public InputDeviceMode LastActiveInputMode { get; private set; } = InputDeviceMode.KeyboardMouse;

        /// <summary>Evento emitido al cambiar el modo de entrada activo del jugador.</summary>
        public event Action<InputDeviceMode> OnPlayerInputModeChanged;

        /// <summary>
        /// Aplica una asignación explícita de dispositivos para un jugador cooperativo.
        /// </summary>
        public void ApplyCoopAssignment(CoopPlayerInputAssignment assignment)
        {
            _useExplicitAssignment = true;
            _playerSlot = assignment.Slot;
            _allowKeyboardMouse = assignment.AllowKeyboardMouse;
            _assignedGamepadIndex = assignment.GamepadIndex;
            LastActiveInputMode = assignment.AllowKeyboardMouse
                ? InputDeviceMode.KeyboardMouse
                : InputDeviceMode.Gamepad;
        }

        /// <summary>
        /// Limpia la asignación explícita y restaura el comportamiento individual previo.
        /// </summary>
        public void ClearCoopAssignment()
        {
            _useExplicitAssignment = false;
            _allowKeyboardMouse = true;
            _assignedGamepadIndex = -1;
            _playerSlot = CoopPlayerSlot.Player1;
            LastActiveInputMode = InputDeviceMode.KeyboardMouse;
        }

        /// <summary>Permite inyectar un proveedor de mandos en pruebas sin depender del hardware real.</summary>
        public void SetGamepadsProviderForTest(Func<IReadOnlyList<Gamepad>> provider)
        {
            _gamepadsProvider = provider;
        }

        /// <summary>
        /// Resuelve el mando asignado al jugador según el modo actual.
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

        private void SetLastActiveInputMode(InputDeviceMode mode)
        {
            if (LastActiveInputMode == mode)
            {
                return;
            }

            LastActiveInputMode = mode;
            OnPlayerInputModeChanged?.Invoke(mode);
        }

        /// <summary>Indica si la entrada del jugador está bloqueada (por ejemplo, durante el conteo regresivo inicial).</summary>
        public bool IsInputLocked { get; private set; }

        /// <summary>Aceleración en rango [0, 1].</summary>
        public float ThrottleInput { get; private set; }

        /// <summary>Freno o marcha atrás en rango [0, 1].</summary>
        public float BrakeInput { get; private set; }

        /// <summary>Dirección en rango [-1, 1] (-1 = izquierda, +1 = derecha).</summary>
        public float SteerInput { get; private set; }

        /// <summary>Indica si el freno de mano está activo.</summary>
        public bool HandbrakeInput { get; private set; }

        /// <summary>Controla si se lee activamente el hardware en Update().</summary>
        public bool ReadHardwareInput
        {
            get => _readHardwareInput;
            set => _readHardwareInput = value;
        }

        /// <summary>Tecla asignada para abrir o cerrar puertas.</summary>
        public Key DoorKey
        {
            get => _doorKey;
            set => _doorKey = value;
        }

        /// <summary>Tecla asignada para el freno de mano.</summary>
        public Key HandbrakeKey
        {
            get => _handbrakeKey;
            set => _handbrakeKey = value;
        }

        /// <summary>Tecla asignada para activar el claxon.</summary>
        public Key HornKey
        {
            get => _hornKey;
            set => _hornKey = value;
        }

        /// <summary>Tecla asignada para recolocar el autobús si queda atascado.</summary>
        public Key RepositionKey
        {
            get => _repositionKey;
            set => _repositionKey = value;
        }

        /// <summary>Tecla asignada para alternar el limitador de velocidad.</summary>
        public Key SpeedLimiterKey
        {
            get => _speedLimiterKey;
            set => _speedLimiterKey = value;
        }

        /// <summary>Indica si se invierte el sentido de la dirección leída del hardware.</summary>
        public bool InvertSteering
        {
            get => _invertSteering;
            set => _invertSteering = value;
        }

        /// <summary>Evento emitido al accionar el comando de apertura/cierre de puertas.</summary>
        public event Action OnToggleDoorsTriggered;

        /// <summary>Evento emitido al accionar el claxon.</summary>
        public event Action OnHornTriggered;

        /// <summary>Evento emitido al accionar la recolocación del autobús.</summary>
        public event Action OnRepositionTriggered;

        /// <summary>Evento emitido al alternar el limitador de velocidad.</summary>
        public event Action OnToggleSpeedLimiterTriggered;

        private void Update()
        {
            if (IsInputLocked || Time.timeScale <= 0f)
            {
                ThrottleInput = 0f;
                BrakeInput = 0f;
                SteerInput = 0f;
                HandbrakeInput = IsInputLocked && _lockedHoldHandbrake;
                return;
            }

            if (!_readHardwareInput)
            {
                return;
            }

            ReadHardwareInputs();
        }

        /// <summary>
        /// Bloquea o desbloquea la lectura de entrada del autobús.
        /// Cuando está bloqueado, anula aceleración, freno y dirección y mantiene opcionalmente el freno de mano.
        /// </summary>
        public void SetInputLocked(bool locked, bool holdHandbrake = false)
        {
            IsInputLocked = locked;
            _lockedHoldHandbrake = locked && holdHandbrake;

            if (locked)
            {
                ThrottleInput = 0f;
                BrakeInput = 0f;
                SteerInput = 0f;
                HandbrakeInput = holdHandbrake;
            }
            else
            {
                HandbrakeInput = false;
            }
        }

        private void ReadHardwareInputs()
        {
            float throttle = 0f;
            float brake = 0f;
            float kbSteer = 0f;
            float gpSteer = 0f;
            bool handbrake = false;
            bool toggleDoors = false;
            bool hornPressed = false;
            bool repositionPressed = false;
            bool toggleSpeedLimiter = false;
            bool keyboardActivity = false;
            bool gamepadActivity = false;

            bool keyboardAllowed = !_useExplicitAssignment || _allowKeyboardMouse;
            Keyboard keyboard = keyboardAllowed ? Keyboard.current : null;
            if (keyboard != null)
            {
                // Aceleración (W o Flecha Arriba)
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                {
                    throttle = 1f;
                }

                // Freno / marcha atrás (S o Flecha Abajo)
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                {
                    brake = 1f;
                }

                // Dirección (A/D o Flechas Izquierda/Derecha)
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                {
                    kbSteer -= 1f;
                }
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                {
                    kbSteer += 1f;
                }

                // Freno de mano (Space por defecto o tecla configurada)
                if (keyboard.spaceKey.isPressed || (_handbrakeKey != Key.None && keyboard[_handbrakeKey].isPressed))
                {
                    handbrake = true;
                }

                // Puertas (E por defecto o tecla configurada)
                if (keyboard.eKey.wasPressedThisFrame || (_doorKey != Key.None && keyboard[_doorKey].wasPressedThisFrame))
                {
                    toggleDoors = true;
                }

                // Claxon (Q por defecto o tecla configurada)
                if (keyboard.qKey.wasPressedThisFrame || (_hornKey != Key.None && keyboard[_hornKey].wasPressedThisFrame))
                {
                    hornPressed = true;
                }

                // Recolocación (R por defecto o tecla configurada)
                if (keyboard.rKey.wasPressedThisFrame || (_repositionKey != Key.None && keyboard[_repositionKey].wasPressedThisFrame))
                {
                    repositionPressed = true;
                }

                // Limitador de velocidad (X por defecto o tecla configurada)
                if (_speedLimiterKey != Key.None && keyboard[_speedLimiterKey].wasPressedThisFrame)
                {
                    toggleSpeedLimiter = true;
                }

                keyboardActivity =
                    keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ||
                    keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ||
                    keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ||
                    keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ||
                    keyboard.spaceKey.isPressed || (_handbrakeKey != Key.None && keyboard[_handbrakeKey].isPressed) ||
                    keyboard.eKey.wasPressedThisFrame || (_doorKey != Key.None && keyboard[_doorKey].wasPressedThisFrame) ||
                    keyboard.qKey.wasPressedThisFrame || (_hornKey != Key.None && keyboard[_hornKey].wasPressedThisFrame) ||
                    keyboard.rKey.wasPressedThisFrame || (_repositionKey != Key.None && keyboard[_repositionKey].wasPressedThisFrame) ||
                    (_speedLimiterKey != Key.None && keyboard[_speedLimiterKey].wasPressedThisFrame);
            }

            Gamepad gamepad = ResolveAssignedGamepad();
            if (gamepad != null)
            {
                bool suppressUiSharedButtons =
                    PauseMenuController.ClosedFrame == Time.frameCount ||
                    HelpPanelController.LastClosedFrame == Time.frameCount;

                // Gatillos para aceleración y freno con curva exponencial
                float padThrottle = GamepadInputConditioner.ApplyTriggerCurve(gamepad.rightTrigger.ReadValue());
                throttle = Mathf.Max(throttle, padThrottle);

                float padBrake = GamepadInputConditioner.ApplyTriggerCurve(gamepad.leftTrigger.ReadValue());
                brake = Mathf.Max(brake, padBrake);

                // Stick analógico izquierdo para dirección con deadzone y curva
                gpSteer = GamepadInputConditioner.ApplyStickAxisCurve(gamepad.leftStick.x.ReadValue());

                // Freno de mano (Botón Este)
                bool gpHandbrake = !suppressUiSharedButtons && gamepad.buttonEast.isPressed;
                if (gpHandbrake)
                {
                    handbrake = true;
                }

                // Limitador de velocidad (Botón Sur)
                bool gpSpeedLimiter = !suppressUiSharedButtons && gamepad.buttonSouth.wasPressedThisFrame;
                if (gpSpeedLimiter)
                {
                    toggleSpeedLimiter = true;
                }

                // Puertas (Botón Oeste)
                bool gpDoors = !suppressUiSharedButtons && gamepad.buttonWest.wasPressedThisFrame;
                if (gpDoors)
                {
                    toggleDoors = true;
                }

                // Claxon (Botón Norte)
                bool gpHorn = !suppressUiSharedButtons && gamepad.buttonNorth.wasPressedThisFrame;
                if (gpHorn)
                {
                    hornPressed = true;
                }

                // Recolocación (D-Pad Arriba)
                bool gpReposition = !suppressUiSharedButtons && gamepad.dpad.up.wasPressedThisFrame;
                if (gpReposition)
                {
                    repositionPressed = true;
                }

                gamepadActivity =
                    padThrottle > 0.05f || padBrake > 0.05f ||
                    Mathf.Abs(gpSteer) > 0.01f ||
                    gamepad.buttonEast.isPressed ||
                    gamepad.buttonSouth.wasPressedThisFrame ||
                    gamepad.buttonWest.wasPressedThisFrame ||
                    gamepad.buttonNorth.wasPressedThisFrame ||
                    gamepad.dpad.up.wasPressedThisFrame;
            }

            float steer = Mathf.Clamp(kbSteer + gpSteer, -1f, 1f);
            if (_invertSteering)
            {
                steer = -steer;
            }

            ThrottleInput = Mathf.Clamp01(throttle);
            BrakeInput = Mathf.Clamp01(brake);
            SteerInput = Mathf.Clamp(steer, -1f, 1f);
            HandbrakeInput = handbrake;

            if (toggleDoors)
            {
                TriggerToggleDoors();
            }

            if (hornPressed)
            {
                TriggerHorn();
            }

            if (repositionPressed)
            {
                TriggerReposition();
            }

            if (toggleSpeedLimiter)
            {
                TriggerToggleSpeedLimiter();
            }

            if (keyboardActivity)
            {
                SetLastActiveInputMode(InputDeviceMode.KeyboardMouse);
            }
            else if (gamepadActivity)
            {
                SetLastActiveInputMode(InputDeviceMode.Gamepad);
            }
        }

        /// <summary>
        /// Inyecta directamente valores de entrada simulados (útil para pruebas unitarias).
        /// </summary>
        public void SetDirectInputs(float throttle, float brake, float steer, bool handbrake)
        {
            ThrottleInput = Mathf.Clamp01(throttle);
            BrakeInput = Mathf.Clamp01(brake);
            SteerInput = Mathf.Clamp(steer, -1f, 1f);
            HandbrakeInput = handbrake;
        }

        /// <summary>
        /// Dispara manualmente el evento de alternar puertas.
        /// </summary>
        public void TriggerToggleDoors()
        {
            OnToggleDoorsTriggered?.Invoke();
        }

        /// <summary>
        /// Dispara manualmente el evento del claxon.
        /// </summary>
        public void TriggerHorn()
        {
            OnHornTriggered?.Invoke();
        }

        /// <summary>
        /// Dispara manualmente el evento de recolocación del autobús.
        /// </summary>
        public void TriggerReposition()
        {
            OnRepositionTriggered?.Invoke();
        }

        /// <summary>
        /// Dispara manualmente el evento de alternar el limitador de velocidad.
        /// </summary>
        public void TriggerToggleSpeedLimiter()
        {
            OnToggleSpeedLimiterTriggered?.Invoke();
        }
    }
}
