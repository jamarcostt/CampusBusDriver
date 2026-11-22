using System;

namespace CampusBusDriver.Core.Powertrain
{
    /// <summary>
    /// Configuración inmutable de la transmisión automática.
    /// Completamente desacoplada del motor de Unity (Core puro, noEngineReferences: true).
    /// </summary>
    public readonly struct TransmissionTuning : IEquatable<TransmissionTuning>
    {
        private static readonly float[] DefaultForwardGears = { 3.4f, 2.1f, 1.4f, 1.2f, 0.75f };

        private readonly float[] _forwardGears;

        /// <summary>Ratios de transmisión para las marchas hacia adelante (1..5).</summary>
        public float[] ForwardGears => (float[])(_forwardGears ?? DefaultForwardGears).Clone();

        /// <summary>Ratio de la marcha atrás.</summary>
        public float ReverseRatio { get; }

        /// <summary>Ratio del diferencial final.</summary>
        public float DifferentialRatio { get; }

        /// <summary>RPM mínimas de ralentí del motor.</summary>
        public float IdleRpm { get; }

        /// <summary>RPM máximas permitidas del motor.</summary>
        public float MaxRpm { get; }

        /// <summary>RPM a partir de las cuales se inicia un cambio ascendente (upshift).</summary>
        public float UpshiftRpm { get; }

        /// <summary>RPM por debajo de las cuales se inicia un cambio descendente (downshift).</summary>
        public float DownshiftRpm { get; }

        /// <summary>Duración en segundos de la transición de cambio de marcha.</summary>
        public float ShiftDuration { get; }

        /// <summary>Eficiencia mecánica de la transmisión (0.0 a 1.0).</summary>
        public float Efficiency { get; }

        /// <summary>Tiempo de guarda mínimo en segundos entre cambios consecutivos (anti-hunting).</summary>
        public float ShiftCooldown { get; }

        /// <summary>Porcentaje de par transmitido durante el cambio (power-shift continuo).</summary>
        public float ShiftPowerRetention { get; }

        /// <summary>
        /// Crea una nueva configuración de transmisión automática con todos los parámetros especificados.
        /// </summary>
        public TransmissionTuning(
            float[] forwardGears = null,
            float reverseRatio = 3.2f,
            float differentialRatio = 4.5f,
            float idleRpm = 800f,
            float maxRpm = 2500f,
            float upshiftRpm = 2200f,
            float downshiftRpm = 1000f,
            float shiftDuration = 0.2f,
            float efficiency = 0.9f,
            float shiftCooldown = 1.5f,
            float shiftPowerRetention = 0.65f)
        {
            _forwardGears = forwardGears != null ? (float[])forwardGears.Clone() : (float[])DefaultForwardGears.Clone();
            ReverseRatio = reverseRatio;
            DifferentialRatio = differentialRatio;
            IdleRpm = idleRpm;
            MaxRpm = maxRpm;
            UpshiftRpm = upshiftRpm;
            DownshiftRpm = downshiftRpm;
            ShiftDuration = shiftDuration;
            Efficiency = efficiency;
            ShiftCooldown = shiftCooldown;
            ShiftPowerRetention = shiftPowerRetention;
        }

        /// <summary>
        /// Configuración por defecto estándar para autobuses urbanos según especificación.
        /// </summary>
        public static TransmissionTuning Default => new TransmissionTuning(
            DefaultForwardGears,
            reverseRatio: 3.2f,
            differentialRatio: 4.5f,
            idleRpm: 800f,
            maxRpm: 2500f,
            upshiftRpm: 2200f,
            downshiftRpm: 1000f,
            shiftDuration: 0.2f,
            efficiency: 0.9f,
            shiftCooldown: 1.5f,
            shiftPowerRetention: 0.65f);

        /// <summary>
        /// Devuelve el ratio para marchas hacia adelante 1..5, o 0 si está fuera de rango.
        /// </summary>
        public float GetGearRatio(int gearIndex)
        {
            float[] gears = _forwardGears ?? DefaultForwardGears;
            if (gearIndex >= 1 && gearIndex <= gears.Length)
            {
                return gears[gearIndex - 1];
            }

            return 0f;
        }

        public bool Equals(TransmissionTuning other)
        {
            return ReverseRatio.Equals(other.ReverseRatio) &&
                   DifferentialRatio.Equals(other.DifferentialRatio) &&
                   IdleRpm.Equals(other.IdleRpm) &&
                   MaxRpm.Equals(other.MaxRpm) &&
                   UpshiftRpm.Equals(other.UpshiftRpm) &&
                   DownshiftRpm.Equals(other.DownshiftRpm) &&
                   ShiftDuration.Equals(other.ShiftDuration) &&
                   Efficiency.Equals(other.Efficiency) &&
                   ShiftCooldown.Equals(other.ShiftCooldown) &&
                   ShiftPowerRetention.Equals(other.ShiftPowerRetention);
        }

        public override bool Equals(object obj) => obj is TransmissionTuning other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = ReverseRatio.GetHashCode();
                hash = (hash * 397) ^ DifferentialRatio.GetHashCode();
                hash = (hash * 397) ^ IdleRpm.GetHashCode();
                hash = (hash * 397) ^ MaxRpm.GetHashCode();
                hash = (hash * 397) ^ UpshiftRpm.GetHashCode();
                hash = (hash * 397) ^ DownshiftRpm.GetHashCode();
                hash = (hash * 397) ^ ShiftDuration.GetHashCode();
                hash = (hash * 397) ^ Efficiency.GetHashCode();
                hash = (hash * 397) ^ ShiftCooldown.GetHashCode();
                hash = (hash * 397) ^ ShiftPowerRetention.GetHashCode();
                return hash;
            }
        }
    }
}
