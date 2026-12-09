using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Resultado inmutable de la consulta del límite de velocidad de la vía en una posición y orientación dadas.
    /// </summary>
    public readonly struct RoadSpeedLimitSample
    {
        public float BaseLimitKmh { get; }
        public float EffectiveRoadLimitKmh { get; }
        public float EffectiveLimitKmh { get; }
        public bool MatchedRoadLane { get; }

        public RoadSpeedLimitSample(float baseLimitKmh, float effectiveLimitKmh, bool matchedRoadLane)
            : this(baseLimitKmh, baseLimitKmh, effectiveLimitKmh, matchedRoadLane)
        {
        }

        public RoadSpeedLimitSample(
            float baseLimitKmh,
            float effectiveRoadLimitKmh,
            float effectiveLimitKmh,
            bool matchedRoadLane)
        {
            BaseLimitKmh = baseLimitKmh;
            EffectiveRoadLimitKmh = effectiveRoadLimitKmh;
            EffectiveLimitKmh = effectiveLimitKmh;
            MatchedRoadLane = matchedRoadLane;
        }
    }

    /// <summary>
    /// Resuelve en tiempo constante/zero-alloc el límite de velocidad de la vía más cercana y alineada
    /// a partir de las muestras compiladas de <see cref="TrafficLaneDefinition"/>.
    /// </summary>
    public sealed class BusRoadSpeedLimitResolver
    {
        public const float MinEffectiveSpeedLimitKmh = 30f;
        public const float DefaultBusSpeedBonusKmh = 5f;

        private const float AlignedSearchRadiusMeters = 14f;
        private const float AlignedSearchRadiusSq = AlignedSearchRadiusMeters * AlignedSearchRadiusMeters;
        private const float FallbackSearchRadiusMeters = 22f;
        private const float FallbackSearchRadiusSq = FallbackSearchRadiusMeters * FallbackSearchRadiusMeters;
        private const float MinForwardAlignmentDot = 0.25f;

        private readonly struct LaneBoundsEntry
        {
            public readonly TrafficLaneDefinition Lane;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public LaneBoundsEntry(TrafficLaneDefinition lane, float minX, float maxX, float minZ, float maxZ)
            {
                Lane = lane;
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }
        }

        private readonly LaneBoundsEntry[] _lanes;
        private readonly float _fallbackSpeedLimitKmh;
        private readonly float _busSpeedBonusKmh;

        public float BusSpeedBonusKmh => _busSpeedBonusKmh;

        public static float ComputeEffectiveBusLimitKmh(
            float rawRoadLimitKmh,
            float dailyEventSpeedOffsetKmh,
            float busSpeedBonusKmh = DefaultBusSpeedBonusKmh)
        {
            float sanitizedBonus = IsValidNonNegative(busSpeedBonusKmh) ? busSpeedBonusKmh : DefaultBusSpeedBonusKmh;
            float roadEffective = Math.Max(MinEffectiveSpeedLimitKmh, rawRoadLimitKmh + dailyEventSpeedOffsetKmh);
            return roadEffective + sanitizedBonus;
        }

        public BusRoadSpeedLimitResolver(
            IReadOnlyList<TrafficLaneDefinition> lanes,
            float fallbackSpeedLimitKmh = 50f,
            float busSpeedBonusKmh = DefaultBusSpeedBonusKmh)
        {
            _fallbackSpeedLimitKmh = IsValidPositive(fallbackSpeedLimitKmh) ? fallbackSpeedLimitKmh : 50f;
            _busSpeedBonusKmh = IsValidNonNegative(busSpeedBonusKmh) ? busSpeedBonusKmh : DefaultBusSpeedBonusKmh;

            if (lanes == null || lanes.Count == 0)
            {
                _lanes = Array.Empty<LaneBoundsEntry>();
                return;
            }

            var entries = new List<LaneBoundsEntry>(lanes.Count);
            for (int i = 0; i < lanes.Count; i++)
            {
                TrafficLaneDefinition lane = lanes[i];
                if (lane == null || lane.Samples == null || lane.Samples.Count == 0)
                {
                    continue;
                }

                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                float minX = float.MaxValue;
                float maxX = float.MinValue;
                float minZ = float.MaxValue;
                float maxZ = float.MinValue;

                for (int s = 0; s < samples.Count; s++)
                {
                    TrafficPoint3 pos = samples[s].Position;
                    if (pos.X < minX) minX = pos.X;
                    if (pos.X > maxX) maxX = pos.X;
                    if (pos.Z < minZ) minZ = pos.Z;
                    if (pos.Z > maxZ) maxZ = pos.Z;
                }

                entries.Add(new LaneBoundsEntry(lane, minX, maxX, minZ, maxZ));
            }

            _lanes = entries.ToArray();
        }

        public RoadSpeedLimitSample Resolve(
            float posX,
            float posZ,
            float forwardX,
            float forwardZ,
            float dailyEventSpeedOffsetKmh,
            float previousBaseLimitKmh)
        {
            float fwdLenSq = (forwardX * forwardX) + (forwardZ * forwardZ);
            bool hasValidForward = fwdLenSq > 1e-6f;
            float normFwdX = 0f;
            float normFwdZ = 0f;
            if (hasValidForward)
            {
                float invLen = 1f / (float)Math.Sqrt(fwdLenSq);
                normFwdX = forwardX * invLen;
                normFwdZ = forwardZ * invLen;
            }

            float bestAlignedDistSq = float.MaxValue;
            float bestAlignedLimit = 0f;
            bool foundAligned = false;

            float bestFallbackDistSq = float.MaxValue;
            float bestFallbackLimit = 0f;
            bool foundFallback = false;

            for (int i = 0; i < _lanes.Length; i++)
            {
                LaneBoundsEntry entry = _lanes[i];
                if (posX < entry.MinX - FallbackSearchRadiusMeters ||
                    posX > entry.MaxX + FallbackSearchRadiusMeters ||
                    posZ < entry.MinZ - FallbackSearchRadiusMeters ||
                    posZ > entry.MaxZ + FallbackSearchRadiusMeters)
                {
                    continue;
                }

                bool insideAlignedAabb =
                    hasValidForward &&
                    posX >= entry.MinX - AlignedSearchRadiusMeters &&
                    posX <= entry.MaxX + AlignedSearchRadiusMeters &&
                    posZ >= entry.MinZ - AlignedSearchRadiusMeters &&
                    posZ <= entry.MaxZ + AlignedSearchRadiusMeters;

                TrafficLaneDefinition lane = entry.Lane;
                IReadOnlyList<TrafficLaneSample> samples = lane.Samples;
                float laneFallbackLimit = IsValidPositive(lane.Spec.SpeedLimitKmh)
                    ? lane.Spec.SpeedLimitKmh
                    : _fallbackSpeedLimitKmh;

                for (int s = 0; s < samples.Count; s++)
                {
                    TrafficLaneSample sample = samples[s];
                    float dx = sample.Position.X - posX;
                    float dz = sample.Position.Z - posZ;
                    float distSq = (dx * dx) + (dz * dz);

                    if (distSq > FallbackSearchRadiusSq)
                    {
                        continue;
                    }

                    float sampleLimit = IsValidPositive(sample.SpeedLimitKmh) ? sample.SpeedLimitKmh : laneFallbackLimit;

                    if (distSq < bestFallbackDistSq)
                    {
                        bestFallbackDistSq = distSq;
                        bestFallbackLimit = sampleLimit;
                        foundFallback = true;
                    }

                    if (insideAlignedAabb && distSq <= AlignedSearchRadiusSq && distSq < bestAlignedDistSq)
                    {
                        float dot = (normFwdX * sample.ForwardXZ.X) + (normFwdZ * sample.ForwardXZ.Z);
                        if (dot >= MinForwardAlignmentDot)
                        {
                            bestAlignedDistSq = distSq;
                            bestAlignedLimit = sampleLimit;
                            foundAligned = true;
                        }
                    }
                }
            }

            float baseLimitKmh;
            bool matched;
            if (foundAligned)
            {
                baseLimitKmh = bestAlignedLimit;
                matched = true;
            }
            else if (foundFallback)
            {
                baseLimitKmh = bestFallbackLimit;
                matched = true;
            }
            else
            {
                baseLimitKmh = IsValidPositive(previousBaseLimitKmh) ? previousBaseLimitKmh : _fallbackSpeedLimitKmh;
                matched = false;
            }

            float roadEffective = Math.Max(MinEffectiveSpeedLimitKmh, baseLimitKmh + dailyEventSpeedOffsetKmh);
            float effective = ComputeEffectiveBusLimitKmh(baseLimitKmh, dailyEventSpeedOffsetKmh, _busSpeedBonusKmh);
            return new RoadSpeedLimitSample(baseLimitKmh, roadEffective, effective, matched);
        }

        private static bool IsValidPositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsValidNonNegative(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
