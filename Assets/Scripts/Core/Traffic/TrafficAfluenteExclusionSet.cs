using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Corredor espacial de una trayectoria afluente usado para evitar que el escaneo transversal
    /// de una vía principal invada la calzada de calles secundarias conectadas.
    /// </summary>
    public sealed class TrafficAfluenteCorridor
    {
        private readonly TrafficPoint3[] _points;

        public string TrajectoryId { get; }
        public IReadOnlyList<TrafficPoint3> Points => _points;
        public float MinX { get; }
        public float MaxX { get; }
        public float MinY { get; }
        public float MaxY { get; }
        public float MinZ { get; }
        public float MaxZ { get; }

        public TrafficAfluenteCorridor(string trajectoryId, IReadOnlyList<TrafficPoint3> points)
        {
            TrajectoryId = trajectoryId ?? string.Empty;
            if (points == null || points.Count == 0)
            {
                _points = Array.Empty<TrafficPoint3>();
                MinX = MaxX = MinY = MaxY = MinZ = MaxZ = 0f;
            }
            else
            {
                _points = new TrafficPoint3[points.Count];
                float minX = float.PositiveInfinity;
                float maxX = float.NegativeInfinity;
                float minY = float.PositiveInfinity;
                float maxY = float.NegativeInfinity;
                float minZ = float.PositiveInfinity;
                float maxZ = float.NegativeInfinity;

                for (int i = 0; i < points.Count; i++)
                {
                    TrafficPoint3 p = points[i];
                    _points[i] = p;
                    if (p.X < minX) minX = p.X;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.Y > maxY) maxY = p.Y;
                    if (p.Z < minZ) minZ = p.Z;
                    if (p.Z > maxZ) maxZ = p.Z;
                }

                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
                MinZ = minZ;
                MaxZ = maxZ;
            }
        }
    }

    /// <summary>
    /// Conjunto de exclusión espacial por frontera Voronoi para reclamar puntos transversales
    /// pertenecientes a trayectorias afluentes y proteger el núcleo de la vía principal.
    /// </summary>
    public sealed class TrafficAfluenteExclusionSet
    {
        public const float DefaultMinProtectedMainHalfWidthMeters = 1.6f;
        public const float DefaultAfluenteCoreRadiusMeters = 2.2f;
        public const float DefaultMaxVerticalSeparationMeters = 4.5f;
        private const float EndpointProtectionLengthMeters = 2.0f;
        private const float EndpointVoronoiFactor = 0.85f;

        private readonly TrafficAfluenteCorridor[] _corridors;
        private readonly float _minProtectedMainHalfWidthMeters;
        private readonly float _afluenteCoreRadiusMeters;
        private readonly float _maxVerticalSeparationMeters;

        public static TrafficAfluenteExclusionSet Empty { get; } =
            new TrafficAfluenteExclusionSet(Array.Empty<TrafficAfluenteCorridor>());

        public bool IsEmpty => _corridors.Length == 0;

        public TrafficAfluenteExclusionSet(
            IEnumerable<TrafficAfluenteCorridor> corridors,
            float minProtectedMainHalfWidthMeters = DefaultMinProtectedMainHalfWidthMeters,
            float afluenteCoreRadiusMeters = DefaultAfluenteCoreRadiusMeters,
            float maxVerticalSeparationMeters = DefaultMaxVerticalSeparationMeters)
        {
            if (corridors == null)
            {
                _corridors = Array.Empty<TrafficAfluenteCorridor>();
            }
            else
            {
                var list = new List<TrafficAfluenteCorridor>();
                foreach (TrafficAfluenteCorridor corridor in corridors)
                {
                    if (corridor != null && corridor.Points.Count > 0)
                    {
                        list.Add(corridor);
                    }
                }
                _corridors = list.ToArray();
            }

            _minProtectedMainHalfWidthMeters = Math.Max(0f, minProtectedMainHalfWidthMeters);
            _afluenteCoreRadiusMeters = Math.Max(0f, afluenteCoreRadiusMeters);
            _maxVerticalSeparationMeters = Math.Max(0f, maxVerticalSeparationMeters);
        }

        public bool IsPointClaimedByAfluente(
            TrafficPoint3 probePoint,
            TrafficPoint3 mainCenterPoint,
            float lateralDistanceFromMain,
            out float distanceToAfluente)
        {
            distanceToAfluente = float.PositiveInfinity;

            if (IsEmpty || lateralDistanceFromMain < _minProtectedMainHalfWidthMeters)
            {
                return false;
            }

            bool claimed = false;
            float maxBoundRadius = Math.Max(lateralDistanceFromMain, _afluenteCoreRadiusMeters) + 1.0f;

            for (int i = 0; i < _corridors.Length; i++)
            {
                TrafficAfluenteCorridor corridor = _corridors[i];
                if (probePoint.X < corridor.MinX - maxBoundRadius ||
                    probePoint.X > corridor.MaxX + maxBoundRadius ||
                    probePoint.Z < corridor.MinZ - maxBoundRadius ||
                    probePoint.Z > corridor.MaxZ + maxBoundRadius ||
                    mainCenterPoint.Y < corridor.MinY - _maxVerticalSeparationMeters ||
                    mainCenterPoint.Y > corridor.MaxY + _maxVerticalSeparationMeters)
                {
                    continue;
                }

                if (!TryMeasureClosestToCorridor(
                        corridor.Points,
                        probePoint,
                        out float corridorDistXZ,
                        out float closestY,
                        out float distFromEndpoint))
                {
                    continue;
                }

                if (Math.Abs(closestY - mainCenterPoint.Y) > _maxVerticalSeparationMeters)
                {
                    continue;
                }

                if (corridorDistXZ < distanceToAfluente)
                {
                    distanceToAfluente = corridorDistXZ;
                }

                bool corridorClaims = distFromEndpoint <= EndpointProtectionLengthMeters
                    ? corridorDistXZ < lateralDistanceFromMain * EndpointVoronoiFactor
                    : (corridorDistXZ < lateralDistanceFromMain || corridorDistXZ <= _afluenteCoreRadiusMeters);

                if (corridorClaims)
                {
                    claimed = true;
                }
            }

            return claimed;
        }

        private static bool TryMeasureClosestToCorridor(
            IReadOnlyList<TrafficPoint3> points,
            TrafficPoint3 probePoint,
            out float bestDistanceXZ,
            out float closestY,
            out float distanceFromNearestEndpoint)
        {
            bestDistanceXZ = float.PositiveInfinity;
            closestY = 0f;
            distanceFromNearestEndpoint = 0f;

            int count = points.Count;
            if (count == 0)
            {
                return false;
            }

            if (count == 1)
            {
                bestDistanceXZ = TrafficPoint3.DistanceXZ(probePoint, points[0]);
                closestY = points[0].Y;
                distanceFromNearestEndpoint = 0f;
                return true;
            }

            float totalLength = 0f;
            float bestAlong = 0f;
            float cumulative = 0f;

            for (int i = 0; i < count - 1; i++)
            {
                TrafficPoint3 a = points[i];
                TrafficPoint3 b = points[i + 1];
                float abX = b.X - a.X;
                float abZ = b.Z - a.Z;
                float segLenSq = abX * abX + abZ * abZ;
                float segLen = (float)Math.Sqrt(segLenSq);

                float t = 0f;
                if (segLenSq > 1e-6f)
                {
                    float apX = probePoint.X - a.X;
                    float apZ = probePoint.Z - a.Z;
                    t = (apX * abX + apZ * abZ) / segLenSq;
                    if (t < 0f) t = 0f;
                    else if (t > 1f) t = 1f;
                }

                float cx = a.X + abX * t;
                float cz = a.Z + abZ * t;
                float dx = probePoint.X - cx;
                float dz = probePoint.Z - cz;
                float distXZ = (float)Math.Sqrt(dx * dx + dz * dz);

                if (distXZ < bestDistanceXZ)
                {
                    bestDistanceXZ = distXZ;
                    closestY = a.Y + (b.Y - a.Y) * t;
                    bestAlong = cumulative + segLen * t;
                }

                cumulative += segLen;
            }

            totalLength = cumulative;
            distanceFromNearestEndpoint = Math.Min(bestAlong, Math.Max(0f, totalLength - bestAlong));
            return true;
        }
    }
}
