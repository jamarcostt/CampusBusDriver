using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusBusDriver.Runtime.Input
{
    /// <summary>
    /// Modo de dispositivo de entrada activo para la UI y la simulación.
    /// </summary>
    public enum InputDeviceMode
    {
        KeyboardMouse = 0,
        Gamepad = 1
    }

    /// <summary>
    /// Rastrea de forma centralizada y sin asignaciones (zero-GC) el dispositivo de entrada activo
    /// entre teclado/ratón y gamepad, emitiendo eventos solo ante transiciones reales.
    /// </summary>
    public static class InputDeviceModeTracker
    {
        private const float TriggerThreshold = 0.12f;
        private const float StickSqrThreshold = 0.04f;
        private const float ScrollThreshold = 0.001f;
        private const float MouseDeltaSqrThreshold = 16f;
        private const float MouseAccumulatedDistanceThreshold = 24f;
        private const float MouseResetIdleSeconds = 0.25f;

        private static bool _initialized;
        private static bool? _overrideGamepadPresent;
        private static float _accumulatedMouseDistance;
        private static float _lastMouseMoveTime;

        /// <summary>Evento emitido únicamente cuando cambia el modo de entrada activo.</summary>
        public static event Action<InputDeviceMode> OnModeChanged;

        /// <summary>Modo de dispositivo activo actualmente.</summary>
        public static InputDeviceMode CurrentMode { get; private set; }

        /// <summary>Indica si el modo activo actual es Gamepad.</summary>
        public static bool IsGamepadActive => CurrentMode == InputDeviceMode.Gamepad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateOnSubsystemRegistration()
        {
            if (_initialized)
            {
                InputSystem.onDeviceChange -= HandleDeviceChange;
                InputSystem.onAfterUpdate -= HandleAfterInputUpdate;
                _initialized = false;
            }

            OnModeChanged = null;
            _overrideGamepadPresent = null;
            _accumulatedMouseDistance = 0f;
            _lastMouseMoveTime = 0f;
            CurrentMode = InputDeviceMode.KeyboardMouse;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            InputSystem.onDeviceChange -= HandleDeviceChange;
            InputSystem.onDeviceChange += HandleDeviceChange;
            InputSystem.onAfterUpdate -= HandleAfterInputUpdate;
            InputSystem.onAfterUpdate += HandleAfterInputUpdate;

            _initialized = true;
            _accumulatedMouseDistance = 0f;
            _lastMouseMoveTime = 0f;
            CurrentMode = IsGamepadPresent() ? InputDeviceMode.Gamepad : InputDeviceMode.KeyboardMouse;
        }

        /// <summary>Fuerza el modo de entrada en tests unitarios, opcionalmente notificando el cambio.</summary>
        public static void SetModeForTest(InputDeviceMode mode, bool notify = true)
        {
            SetModeInternal(mode, notify);
        }

        /// <summary>Ejecuta manualmente un ciclo de evaluación de entrada para tests EditMode.</summary>
        public static void PollOnceForTest()
        {
            HandleAfterInputUpdate();
        }

        /// <summary>Reinicia el estado interno del tracker para tests unitarios.</summary>
        public static void ResetForTest(bool? overrideGamepadPresent = null)
        {
            _overrideGamepadPresent = overrideGamepadPresent;
            _accumulatedMouseDistance = 0f;
            _lastMouseMoveTime = 0f;
            CurrentMode = IsGamepadPresent() ? InputDeviceMode.Gamepad : InputDeviceMode.KeyboardMouse;
        }

        private static bool IsGamepadPresent()
        {
            return _overrideGamepadPresent ?? (Gamepad.current != null);
        }

        private static void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad))
            {
                return;
            }

            if ((change == InputDeviceChange.Removed ||
                 change == InputDeviceChange.Disconnected ||
                 change == InputDeviceChange.Disabled) &&
                CurrentMode == InputDeviceMode.Gamepad &&
                !IsGamepadPresent())
            {
                SetModeInternal(InputDeviceMode.KeyboardMouse, notify: true);
            }
        }

        private static void HandleAfterInputUpdate()
        {
            if (CurrentMode == InputDeviceMode.KeyboardMouse)
            {
                Gamepad gp = Gamepad.current;
                if (gp == null)
                {
                    return;
                }

                if (HasMeaningfulGamepadInput(gp))
                {
                    SetModeInternal(InputDeviceMode.Gamepad, notify: true);
                }

                return;
            }

            if (!IsGamepadPresent())
            {
                SetModeInternal(InputDeviceMode.KeyboardMouse, notify: true);
                return;
            }

            if (HasMeaningfulKeyboardOrMouseInput())
            {
                SetModeInternal(InputDeviceMode.KeyboardMouse, notify: true);
            }
        }

        private static bool HasMeaningfulGamepadInput(Gamepad gp)
        {
            return gp.dpad.up.wasPressedThisFrame ||
                   gp.dpad.down.wasPressedThisFrame ||
                   gp.dpad.left.wasPressedThisFrame ||
                   gp.dpad.right.wasPressedThisFrame ||
                   gp.buttonSouth.wasPressedThisFrame ||
                   gp.buttonEast.wasPressedThisFrame ||
                   gp.buttonWest.wasPressedThisFrame ||
                   gp.buttonNorth.wasPressedThisFrame ||
                   gp.leftShoulder.wasPressedThisFrame ||
                   gp.rightShoulder.wasPressedThisFrame ||
                   gp.startButton.wasPressedThisFrame ||
                   gp.selectButton.wasPressedThisFrame ||
                   gp.leftTrigger.ReadValue() > TriggerThreshold ||
                   gp.rightTrigger.ReadValue() > TriggerThreshold ||
                   gp.leftStick.ReadValue().sqrMagnitude > StickSqrThreshold ||
                   gp.rightStick.ReadValue().sqrMagnitude > StickSqrThreshold;
        }

        private static bool HasMeaningfulKeyboardOrMouseInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }

            if (mouse.leftButton.wasPressedThisFrame ||
                mouse.rightButton.wasPressedThisFrame ||
                mouse.middleButton.wasPressedThisFrame)
            {
                return true;
            }

            if (Mathf.Abs(mouse.scroll.ReadValue().y) > ScrollThreshold)
            {
                return true;
            }

            float now = Time.unscaledTime;
            if (now - _lastMouseMoveTime > MouseResetIdleSeconds)
            {
                _accumulatedMouseDistance = 0f;
            }

            Vector2 delta = mouse.delta.ReadValue();
            float sqrMagnitude = delta.sqrMagnitude;
            if (sqrMagnitude >= MouseDeltaSqrThreshold)
            {
                _lastMouseMoveTime = now;
                _accumulatedMouseDistance += Mathf.Sqrt(sqrMagnitude);
                if (_accumulatedMouseDistance >= MouseAccumulatedDistanceThreshold)
                {
                    _accumulatedMouseDistance = 0f;
                    return true;
                }
            }

            return false;
        }

        private static void SetModeInternal(InputDeviceMode newMode, bool notify)
        {
            if (CurrentMode == newMode)
            {
                return;
            }

            CurrentMode = newMode;
            _accumulatedMouseDistance = 0f;
            _lastMouseMoveTime = 0f;

            if (notify)
            {
                OnModeChanged?.Invoke(newMode);
            }
        }
    }
}
