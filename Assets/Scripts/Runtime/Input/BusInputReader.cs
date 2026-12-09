using System;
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
        [SerializeField] private Key _hornKey = Key.H;

        [Tooltip("Tecla asignada para recolocar el autobús si queda atascado.")]
        [SerializeField] private Key _repositionKey = Key.R;

        [Tooltip("Tecla asignada para alternar el limitador de velocidad.")]
        [SerializeField] private Key _speedLimiterKey = Key.X;

        [Tooltip("Si está activo, invierte el sentido horizontal de la dirección leída del hardware.")]
        [SerializeField] private bool _invertSteering;

        private bool _lockedHoldHandbrake;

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
            if (IsInputLocked)
            {
                ThrottleInput = 0f;
                BrakeInput = 0f;
                SteerInput = 0f;
                HandbrakeInput = _lockedHoldHandbrake;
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
            float steer = 0f;
            bool handbrake = false;
            bool toggleDoors = false;
            bool hornPressed = false;
            bool repositionPressed = false;
            bool toggleSpeedLimiter = false;

            Keyboard keyboard = Keyboard.current;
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
                float kbSteer = 0f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                {
                    kbSteer -= 1f;
                }
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                {
                    kbSteer += 1f;
                }
                steer = kbSteer;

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

                // Claxon (H por defecto o tecla configurada)
                if (keyboard.hKey.wasPressedThisFrame || (_hornKey != Key.None && keyboard[_hornKey].wasPressedThisFrame))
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
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                // Gatillos para aceleración y freno
                float padThrottle = gamepad.rightTrigger.ReadValue();
                if (padThrottle > throttle)
                {
                    throttle = padThrottle;
                }

                float padBrake = gamepad.leftTrigger.ReadValue();
                if (padBrake > brake)
                {
                    brake = padBrake;
                }

                // Stick analógico o D-Pad para dirección
                float padSteer = gamepad.leftStick.x.ReadValue();
                if (Mathf.Abs(padSteer) < 0.1f)
                {
                    padSteer = gamepad.dpad.x.ReadValue();
                }

                if (Mathf.Abs(padSteer) > Mathf.Abs(steer))
                {
                    steer = padSteer;
                }

                // Freno de mano (Botón Sur / Gatillo Izquierdo Superior)
                if (gamepad.buttonSouth.isPressed || gamepad.leftShoulder.isPressed)
                {
                    handbrake = true;
                }

                // Puertas (Botón Norte / Botón Oeste)
                if (gamepad.buttonNorth.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame)
                {
                    toggleDoors = true;
                }

                // Claxon (Botón Este)
                if (gamepad.buttonEast.wasPressedThisFrame)
                {
                    hornPressed = true;
                }

                // Recolocación (Botón Select)
                if (gamepad.selectButton.wasPressedThisFrame)
                {
                    repositionPressed = true;
                }
            }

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
