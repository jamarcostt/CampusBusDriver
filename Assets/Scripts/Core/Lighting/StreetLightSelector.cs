using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Lighting
{
    /// <summary>
    /// Posición inmutable de una farola en coordenadas de mundo (X, Y, Z).
    /// </summary>
    public readonly struct LampPositionXZ
    {
        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public LampPositionXZ(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>
    /// Selector puro y sin asignaciones de memoria para las farolas más cercanas al autobús.
    /// </summary>
    public static class StreetLightSelector
    {
        private const int MaxStackSlots = 16;
        private const float ForwardBiasMeters = 8.0f;
        private const float ForwardDotThreshold = 0.2f;

        /// <summary>
        /// Selecciona hasta <paramref name="maxCount"/> farolas dentro de <paramref name="maxRadiusMeters"/>
        /// ordenadas por distancia efectiva ascendente (con sesgo frontal de -8 m).
        /// </summary>
        public static int SelectClosestLampIndices(
            IReadOnlyList<LampPositionXZ> lamps,
            float busX,
            float busZ,
            float busForwardX,
            float busForwardZ,
            float maxRadiusMeters,
            int maxCount,
            int[] selectedIndicesOut)
        {
            if (lamps == null || lamps.Count == 0 ||
                selectedIndicesOut == null || selectedIndicesOut.Length == 0 ||
                maxCount <= 0 || maxRadiusMeters <= 0f)
            {
                return 0;
            }

            int limit = Math.Min(maxCount, Math.Min(selectedIndicesOut.Length, MaxStackSlots));
            Span<float> bestScores = stackalloc float[limit];

            float fwdLenSq = (busForwardX * busForwardX) + (busForwardZ * busForwardZ);
            bool hasForward = fwdLenSq > 1e-6f;
            float fwdX = 0f;
            float fwdZ = 0f;
            if (hasForward)
            {
                float invLen = 1f / (float)Math.Sqrt(fwdLenSq);
                fwdX = busForwardX * invLen;
                fwdZ = busForwardZ * invLen;
            }

            float maxRadiusSq = maxRadiusMeters * maxRadiusMeters;
            int selectedCount = 0;

            for (int i = 0; i < lamps.Count; i++)
            {
                LampPositionXZ lamp = lamps[i];
                float dx = lamp.X - busX;
                float dz = lamp.Z - busZ;
                float distSq = (dx * dx) + (dz * dz);

                if (distSq > maxRadiusSq)
                {
                    continue;
                }

                float dist = (float)Math.Sqrt(distSq);
                float effectiveDist = dist;

                if (hasForward && dist > 1e-4f)
                {
                    float invDist = 1f / dist;
                    float dot = ((dx * invDist) * fwdX) + ((dz * invDist) * fwdZ);
                    if (dot > ForwardDotThreshold)
                    {
                        effectiveDist = Math.Max(0f, dist - ForwardBiasMeters);
                    }
                }

                if (selectedCount < limit || effectiveDist < bestScores[selectedCount - 1])
                {
                    int insertAt = selectedCount < limit ? selectedCount : limit - 1;
                    while (insertAt > 0 && effectiveDist < bestScores[insertAt - 1])
                    {
                        if (insertAt < limit)
                        {
                            bestScores[insertAt] = bestScores[insertAt - 1];
                            selectedIndicesOut[insertAt] = selectedIndicesOut[insertAt - 1];
                        }

                        insertAt--;
                    }

                    bestScores[insertAt] = effectiveDist;
                    selectedIndicesOut[insertAt] = i;

                    if (selectedCount < limit)
                    {
                        selectedCount++;
                    }
                }
            }

            return selectedCount;
        }
    }
}
