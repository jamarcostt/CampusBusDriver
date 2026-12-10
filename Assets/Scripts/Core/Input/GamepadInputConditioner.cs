using System;

namespace CampusBusDriver.Core.Input
{
    /// <summary>
    /// Utilidades puras de acondicionamiento de entrada para gamepad (curvas no lineales,
    /// zonas muertas axiales/radiales y ticks discretos de zoom orbital).
    /// </summary>
    public static class GamepadInputConditioner
    {
        /// <summary>
        /// Aplica una zona muerta y curva exponencial a un gatillo analógico en rango [0, 1].
        /// </summary>
        public static float ApplyTriggerCurve(float rawValue, float deadzone = 0.05f, float exponent = 1.35f)
        {
            if (float.IsNaN(rawValue) || float.IsInfinity(rawValue))
            {
                return 0f;
            }

            float clamped = Clamp(rawValue, 0f, 1f);
            float safeDeadzone = Clamp(deadzone, 0f, 0.99f);
            if (clamped <= safeDeadzone)
            {
                return 0f;
            }

            float safeExponent = SanitizeExponent(exponent, 1.35f);
            float normalized = (clamped - safeDeadzone) / (1f - safeDeadzone);
            return Clamp((float)Math.Pow(normalized, safeExponent), 0f, 1f);
        }

        /// <summary>
        /// Aplica una zona muerta y curva exponencial simétrica a un eje de stick en rango [-1, 1].
        /// </summary>
        public static float ApplyStickAxisCurve(float rawAxis, float deadzone = 0.14f, float exponent = 1.35f)
        {
            if (float.IsNaN(rawAxis) || float.IsInfinity(rawAxis))
            {
                return 0f;
            }

            float sign = rawAxis < 0f ? -1f : 1f;
            float abs = Clamp(Math.Abs(rawAxis), 0f, 1f);
            float safeDeadzone = Clamp(deadzone, 0f, 0.99f);
            if (abs <= safeDeadzone)
            {
                return 0f;
            }

            float safeExponent = SanitizeExponent(exponent, 1.35f);
            float normalized = (abs - safeDeadzone) / (1f - safeDeadzone);
            float curved = Clamp((float)Math.Pow(normalized, safeExponent), 0f, 1f);
            return sign * curved;
        }

        /// <summary>
        /// Aplica zona muerta radial y curva exponencial con valores por defecto (deadzone = 0.15, exponent = 1.5).
        /// </summary>
        public static void ApplyRadialDeadzone(float x, float y, out float outX, out float outY)
        {
            ApplyRadialDeadzone(x, y, 0.15f, 1.5f, out outX, out outY);
        }

        /// <summary>
        /// Aplica zona muerta radial y curva exponencial a un stick 2D preservando la dirección.
        /// </summary>
        public static void ApplyRadialDeadzone(
            float x,
            float y,
            float deadzone,
            float exponent,
            out float outX,
            out float outY)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                outX = 0f;
                outY = 0f;
                return;
            }

            float magnitude = (float)Math.Sqrt((x * x) + (y * y));
            float safeDeadzone = Clamp(deadzone, 0f, 0.99f);
            if (magnitude <= safeDeadzone || magnitude <= 0f)
            {
                outX = 0f;
                outY = 0f;
                return;
            }

            float clampedMagnitude = magnitude > 1f ? 1f : magnitude;
            float safeExponent = SanitizeExponent(exponent, 1.5f);
            float normalized = (clampedMagnitude - safeDeadzone) / (1f - safeDeadzone);
            float curvedMagnitude = Clamp((float)Math.Pow(normalized, safeExponent), 0f, 1f);
            float scale = curvedMagnitude / magnitude;

            outX = x * scale;
            outY = y * scale;
        }

        /// <summary>
        /// Calcula la distancia de cámara correspondiente a un tick discreto de zoom entre
        /// <paramref name="defaultDistance"/> y <paramref name="maxDistance"/>.
        /// </summary>
        public static float ComputeZoomTickDistance(
            int tickIndex,
            float defaultDistance,
            float maxDistance,
            int tickCount = 4)
        {
            if (tickCount <= 1)
            {
                return defaultDistance;
            }

            int clampedIndex = tickIndex < 0 ? 0 : (tickIndex >= tickCount ? tickCount - 1 : tickIndex);
            float safeMax = maxDistance < defaultDistance ? defaultDistance : maxDistance;
            float t = (float)clampedIndex / (tickCount - 1);
            return defaultDistance + ((safeMax - defaultDistance) * t);
        }

        /// <summary>
        /// Avanza cíclicamente al siguiente índice de tick de zoom.
        /// </summary>
        public static int NextZoomTick(int currentTick, int tickCount = 4)
        {
            if (tickCount <= 1)
            {
                return 0;
            }

            int normalized = ((currentTick % tickCount) + tickCount) % tickCount;
            return (normalized + 1) % tickCount;
        }

        /// <summary>
        /// Encuentra el índice de tick de zoom más cercano a <paramref name="currentDistance"/>.
        /// </summary>
        public static int FindNearestZoomTick(
            float currentDistance,
            float defaultDistance,
            float maxDistance,
            int tickCount = 4)
        {
            if (tickCount <= 1 || float.IsNaN(currentDistance) || float.IsInfinity(currentDistance))
            {
                return 0;
            }

            int bestIndex = 0;
            float bestDiff = Math.Abs(currentDistance - ComputeZoomTickDistance(0, defaultDistance, maxDistance, tickCount));

            for (int i = 1; i < tickCount; i++)
            {
                float candidate = ComputeZoomTickDistance(i, defaultDistance, maxDistance, tickCount);
                float diff = Math.Abs(currentDistance - candidate);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static float SanitizeExponent(float exponent, float fallback)
        {
            if (float.IsNaN(exponent) || float.IsInfinity(exponent) || exponent <= 0f)
            {
                return fallback;
            }

            return exponent;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
