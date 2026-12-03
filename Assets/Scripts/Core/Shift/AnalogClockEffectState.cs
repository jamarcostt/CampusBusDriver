namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Estado inmutable de la animación de retroalimentación del reloj analógico.
    /// </summary>
    public readonly struct AnalogClockEffectState
    {
        /// <summary>Estado inactivo por defecto.</summary>
        public static AnalogClockEffectState Idle =>
            new AnalogClockEffectState(AnalogClockEffectKind.None, 0f, 1f, 0f);

        /// <summary>Efecto activo actualmente.</summary>
        public AnalogClockEffectKind ActiveEffect { get; }

        /// <summary>Progreso normalizado del efecto activo en [0, 1].</summary>
        public float NormalizedTime01 { get; }

        /// <summary>Escala uniforme resultante del efecto.</summary>
        public float Scale { get; }

        /// <summary>Desplazamiento angular en grados alrededor del eje Z.</summary>
        public float RotationOffsetDegrees { get; }

        /// <summary>Indica si hay un efecto reproduciéndose actualmente.</summary>
        public bool IsPlaying => ActiveEffect != AnalogClockEffectKind.None;

        /// <summary>
        /// Crea un estado de retroalimentación del reloj analógico.
        /// </summary>
        public AnalogClockEffectState(
            AnalogClockEffectKind activeEffect,
            float normalizedTime01,
            float scale,
            float rotationOffsetDegrees)
        {
            ActiveEffect = activeEffect;
            NormalizedTime01 = normalizedTime01;
            Scale = scale;
            RotationOffsetDegrees = rotationOffsetDegrees;
        }
    }
}
