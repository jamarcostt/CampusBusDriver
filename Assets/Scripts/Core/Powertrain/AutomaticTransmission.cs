using System;

namespace CampusBusDriver.Core.Powertrain
{
    /// <summary>
    /// Modo de operación de la transmisión automática.
    /// </summary>
    public enum TransmissionMode
    {
        Reverse,
        Neutral,
        Drive
    }

    /// <summary>
    /// Simulación de transmisión automática desacoplada del motor Unity (Core puro, noEngineReferences: true).
    /// Gestiona marchas secuenciales (D1..D5, N, R), cálculo de RPM del motor a partir de la velocidad de ruedas
    /// y transferencia de torque efectivo según ratio, diferencial y eficiencia.
    /// </summary>
    public sealed class AutomaticTransmission
    {
        private readonly TransmissionTuning _tuning;
        private int _targetGearIndex;
        private float _cooldownTimer;

        /// <summary>Evento notificado al cambiar el modo de la transmisión.</summary>
        public event Action<TransmissionMode> ModeChanged;

        /// <summary>Evento notificado al cambiar la marcha actual.</summary>
        public event Action<int> GearChanged;

        /// <summary>Evento notificado al iniciar o finalizar una transición de marcha.</summary>
        public event Action<bool> ShiftingStateChanged;

        /// <summary>Modo actual de la transmisión (Reverse, Neutral, Drive).</summary>
        public TransmissionMode CurrentMode { get; private set; }

        /// <summary>
        /// Índice de la marcha actual:
        /// 1..5 en Drive, 0 en Neutral, -1 en Reverse.
        /// </summary>
        public int CurrentGearIndex { get; private set; }

        /// <summary>Marcha objetivo hacia la que se está realizando la transición si IsShifting es true.</summary>
        public int TargetGearIndex => _targetGearIndex;

        /// <summary>
        /// Nombre legible de la marcha actual ("D1".."D5", "N", "R").
        /// </summary>
        public string CurrentGearName
        {
            get
            {
                if (CurrentMode == TransmissionMode.Neutral)
                {
                    return "N";
                }

                if (CurrentMode == TransmissionMode.Reverse)
                {
                    return "R";
                }

                switch (CurrentGearIndex)
                {
                    case 1: return "D1";
                    case 2: return "D2";
                    case 3: return "D3";
                    case 4: return "D4";
                    case 5: return "D5";
                    default: return $"D{CurrentGearIndex}";
                }
            }
        }

        /// <summary>RPM actuales calculadas del motor.</summary>
        public float CurrentRpm { get; private set; }

        /// <summary>RPM máximas permitidas del motor.</summary>
        public float MaxRpm => _tuning.MaxRpm;

        /// <summary>RPM mínimas de ralentí del motor.</summary>
        public float IdleRpm => _tuning.IdleRpm;

        /// <summary>Indica si la transmisión está actualmente realizando una transición de cambio de marcha.</summary>
        public bool IsShifting { get; private set; }

        /// <summary>Tiempo restante en segundos para completar el cambio de marcha en curso.</summary>
        public float ShiftTimer { get; private set; }

        /// <summary>Tiempo restante de guarda (anti-hunting) tras un cambio de marcha antes de permitir otro.</summary>
        public float CooldownTimer => _cooldownTimer;

        /// <summary>Configuración inmutable de la transmisión.</summary>
        public TransmissionTuning Tuning => _tuning;

        /// <summary>
        /// Inicializa una nueva instancia de la transmisión automática.
        /// Por defecto arranca en punto muerto (Neutral) con los parámetros estándar de TransmissionTuning.
        /// </summary>
        /// <param name="tuning">Configuración opcional de transmisión (usa TransmissionTuning.Default si se omite).</param>
        public AutomaticTransmission(TransmissionTuning? tuning = null)
        {
            TransmissionTuning resolvedTuning = tuning ?? TransmissionTuning.Default;
            if (resolvedTuning.MaxRpm <= 0f)
            {
                resolvedTuning = TransmissionTuning.Default;
            }

            _tuning = resolvedTuning;
            CurrentRpm = _tuning.IdleRpm;
            CurrentMode = TransmissionMode.Neutral;
            CurrentGearIndex = 0;
            _targetGearIndex = 0;
            IsShifting = false;
            ShiftTimer = 0f;
            _cooldownTimer = 0f;
        }

        /// <summary>
        /// Cambia el modo de la transmisión (Reverse, Neutral, Drive).
        /// Si se conmuta a Drive, se selecciona la primera marcha (D1).
        /// Cancela cualquier cambio de marcha en curso y resetea el tiempo de enfriamiento.
        /// </summary>
        public void SetMode(TransmissionMode mode)
        {
            if (CurrentMode == mode)
            {
                return;
            }

            CurrentMode = mode;
            int previousGear = CurrentGearIndex;
            bool wasShifting = IsShifting;

            IsShifting = false;
            ShiftTimer = 0f;
            _cooldownTimer = 0f;

            switch (mode)
            {
                case TransmissionMode.Drive:
                    CurrentGearIndex = 1;
                    _targetGearIndex = 1;
                    break;
                case TransmissionMode.Reverse:
                    CurrentGearIndex = -1;
                    _targetGearIndex = -1;
                    break;
                case TransmissionMode.Neutral:
                default:
                    CurrentGearIndex = 0;
                    _targetGearIndex = 0;
                    break;
            }

            ModeChanged?.Invoke(CurrentMode);

            if (wasShifting)
            {
                ShiftingStateChanged?.Invoke(false);
            }

            if (previousGear != CurrentGearIndex)
            {
                GearChanged?.Invoke(CurrentGearIndex);
            }
        }

        /// <summary>
        /// Conmuta directamente la transmisión a marcha atrás (Reverse, marcha -1, indicador "R").
        /// </summary>
        public void SetReverse()
        {
            SetMode(TransmissionMode.Reverse);
        }

        /// <summary>
        /// Actualiza la simulación de la transmisión en cada tick del juego.
        /// </summary>
        /// <param name="deltaTime">Tiempo transcurrido en segundos.</param>
        /// <param name="wheelRpm">Velocidad angular de las ruedas motrices en RPM.</param>
        public void Update(float deltaTime, float wheelRpm)
        {
            // 1. Manejo del temporizador de cambio de marcha y tiempo de guarda (anti-hunting)
            bool finishedShiftThisTick = false;
            if (IsShifting)
            {
                if (ShiftTimer <= deltaTime)
                {
                    float remainingDelta = deltaTime - ShiftTimer;
                    ShiftTimer = 0f;
                    IsShifting = false;
                    CurrentGearIndex = _targetGearIndex;
                    _cooldownTimer = Math.Max(0f, _tuning.ShiftCooldown - remainingDelta);
                    finishedShiftThisTick = true;

                    ShiftingStateChanged?.Invoke(false);
                    GearChanged?.Invoke(CurrentGearIndex);
                }
                else
                {
                    ShiftTimer -= deltaTime;
                }
            }
            else if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= deltaTime;
                if (_cooldownTimer < 0f)
                {
                    _cooldownTimer = 0f;
                }
            }

            // 2. Calcula las RPM del motor:
            // rpm = Clamp(Math.Abs(wheelRpm) * gearRatio * DifferentialRatio, IdleRpm, MaxRpm)
            float gearRatio;
            switch (CurrentMode)
            {
                case TransmissionMode.Drive:
                    gearRatio = _tuning.GetGearRatio(CurrentGearIndex);
                    break;
                case TransmissionMode.Reverse:
                    gearRatio = _tuning.ReverseRatio;
                    break;
                case TransmissionMode.Neutral:
                default:
                    gearRatio = 0f;
                    break;
            }

            float rawRpm = (float)Math.Abs(wheelRpm) * gearRatio * _tuning.DifferentialRatio;
            CurrentRpm = Clamp(rawRpm, _tuning.IdleRpm, _tuning.MaxRpm);

            // 3. En Drive, no IsShifting, no recién cambiado en este tick y fuera de tiempo de guarda (anti-hunting):
            // - Si CurrentRpm >= UpshiftRpm y CurrentGearIndex < 5: inicia cambio hacia CurrentGearIndex + 1.
            // - Si CurrentRpm <= DownshiftRpm y CurrentGearIndex > 1: inicia cambio hacia CurrentGearIndex - 1.
            if (CurrentMode == TransmissionMode.Drive && !IsShifting && !finishedShiftThisTick && _cooldownTimer <= 0f)
            {
                if (CurrentRpm >= _tuning.UpshiftRpm && CurrentGearIndex < 5)
                {
                    StartShift(CurrentGearIndex + 1);
                }
                else if (CurrentRpm <= _tuning.DownshiftRpm && CurrentGearIndex > 1)
                {
                    StartShift(CurrentGearIndex - 1);
                }
            }
        }

        /// <summary>
        /// Devuelve el torque efectivo transmitido al eje motor.
        /// Si está en punto muerto devuelve 0f.
        /// Si está realizando un cambio de marcha entrega un par continuo con retención parcial (power-shift).
        /// En caso normal devuelve engineTorque * gearRatio * DifferentialRatio * Efficiency.
        /// </summary>
        public float GetEffectiveTorque(float engineTorque)
        {
            if (CurrentMode == TransmissionMode.Neutral)
            {
                return 0f;
            }

            float gearRatio = CurrentMode == TransmissionMode.Drive
                ? _tuning.GetGearRatio(CurrentGearIndex)
                : _tuning.ReverseRatio;

            float baseTorque = engineTorque * gearRatio * _tuning.DifferentialRatio * _tuning.Efficiency;

            if (IsShifting)
            {
                return baseTorque * _tuning.ShiftPowerRetention;
            }

            return baseTorque;
        }

        private void StartShift(int targetGear)
        {
            _targetGearIndex = targetGear;

            if (_tuning.ShiftDuration <= 0f)
            {
                CurrentGearIndex = targetGear;
                IsShifting = false;
                ShiftTimer = 0f;
                _cooldownTimer = _tuning.ShiftCooldown;
                GearChanged?.Invoke(CurrentGearIndex);
            }
            else
            {
                IsShifting = true;
                ShiftTimer = _tuning.ShiftDuration;
                ShiftingStateChanged?.Invoke(true);
            }
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
