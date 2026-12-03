using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Estado visual evaluado para un paso del conteo regresivo.
    /// </summary>
    public readonly struct CountdownVisualState
    {
        /// <summary>Escala uniforme aplicada al texto del paso actual.</summary>
        public float Scale { get; }

        /// <summary>Opacidad normalizada [0, 1] del texto del paso actual.</summary>
        public float Alpha { get; }

        /// <summary>
        /// Crea un estado visual con escala y opacidad.
        /// </summary>
        public CountdownVisualState(float scale, float alpha)
        {
            Scale = scale;
            Alpha = alpha;
        }
    }

    /// <summary>
    /// Evaluador puro de la curva de animación (escala y alfa) de cada paso del conteo regresivo.
    /// </summary>
    public static class CountdownAnimationEvaluator
    {
        private const float EntryEnd = 0.38f;
        private const float AlphaFadeInEnd = 0.14f;
        private const float EntryPeakTime = 0.22f;
        private const float PulseEnd = 0.78f;

        private const float InitialScale = 0.22f;
        private const float DigitOvershootScale = 1.28f;
        private const float GoOvershootScale = 1.36f;
        private const float DigitPulseAmplitude = 0.055f;
        private const float GoPulseAmplitude = 0.075f;
        private const float DigitExitScale = 0.88f;
        private const float GoExitScale = 1.14f;

        /// <summary>
        /// Evalúa escala y alfa a partir del progreso normalizado [0, 1] del paso actual.
        /// </summary>
        public static CountdownVisualState Evaluate(float stepProgress01, bool isGoStep)
        {
            float t = Clamp01(stepProgress01);

            if (t <= EntryEnd)
            {
                float alpha = t <= AlphaFadeInEnd
                    ? SmoothStep(t / AlphaFadeInEnd)
                    : 1.0f;

                float peakScale = isGoStep ? GoOvershootScale : DigitOvershootScale;
                float scale;
                if (t <= EntryPeakTime)
                {
                    float u = t / EntryPeakTime;
                    float easeOut = 1.0f - (1.0f - u) * (1.0f - u);
                    scale = InitialScale + (peakScale - InitialScale) * easeOut;
                }
                else
                {
                    float u = (t - EntryPeakTime) / (EntryEnd - EntryPeakTime);
                    scale = peakScale + (1.0f - peakScale) * SmoothStep(u);
                }

                return new CountdownVisualState(scale, alpha);
            }

            if (t <= PulseEnd)
            {
                float u = (t - EntryEnd) / (PulseEnd - EntryEnd);
                float phase = u * MathF.PI * 2.0f;
                float amplitude = isGoStep ? GoPulseAmplitude : DigitPulseAmplitude;
                float scale = 1.0f + MathF.Sin(phase) * amplitude;
                return new CountdownVisualState(scale, 1.0f);
            }

            float exitU = (t - PulseEnd) / (1.0f - PulseEnd);
            float smoothExit = SmoothStep(exitU);
            float targetScale = isGoStep ? GoExitScale : DigitExitScale;
            float exitScale = 1.0f + (targetScale - 1.0f) * smoothExit;
            float exitAlpha = 1.0f - smoothExit;

            return new CountdownVisualState(exitScale, exitAlpha);
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0.0f)
            {
                return 0.0f;
            }

            return value >= 1.0f ? 1.0f : value;
        }

        private static float SmoothStep(float u)
        {
            float clamped = Clamp01(u);
            return clamped * clamped * (3.0f - 2.0f * clamped);
        }
    }
}
