using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Corredor espacial dirigido de una trayectoria usado para evitar que el escaneo transversal
    /// de una vía invada la calzada de sentido opuesto.
    /// </summary>
    public sealed class TrafficDirectedCorridor
    {
        private readonly TrafficPoint3[] _points;

        public string TrajectoryId { get; }
        public TrafficDirectionKind Direction { get; }
        public IReadOnlyList<TrafficPoint3> Points => _points;
        public float MinX { get; }
        public float MaxX { get; }
        public float MinY { get; }
        public float MaxY { get; }
        public float MinZ { get; }
        public float MaxZ { get; }

        public TrafficDirectedCorridor(
            string trajectoryId,
            TrafficDirectionKind direction,
            IReadOnlyList<TrafficPoint3> points)
        {
            TrajectoryId = trajectoryId ?? string.Empty;
            Direction = direction;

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
    /// pertenecientes al sentido opuesto (Ida vs Vuelta) y proteger el núcleo de la vía propia.
    /// </summary>
    public sealed class TrafficOppositeDirectionExclusionSet
    {
        public const float DefaultMinProtectedOwnHalfWidthMeters = 1.5f;
        public const float DefaultCenterlineBufferMeters = 0.25f;
        public const float DefaultMaxVerticalSeparationMeters = 4.5f;
        public const float DefaultOppositeHeadingDotThreshold = -0.35f;

        private readonly TrafficDirectedCorridor[] _corridors;
        private readonly float _minProtectedOwnHalfWidthMeters;
        private readonly float _centerlineBufferMeters;
        private readonly float _maxVerticalSeparationMeters;
        private readonly float _oppositeHeadingDotThreshold;

        public static TrafficOppositeDirectionExclusionSet Empty { get; } =
            new TrafficOppositeDirectionExclusionSet(Array.Empty<TrafficDirectedCorridor>());

        public bool IsEmpty => _corridors.Length == 0;

        public TrafficOppositeDirectionExclusionSet(
            IEnumerable<TrafficDirectedCorridor> corridors,
            float minProtectedOwnHalfWidthMeters = DefaultMinProtectedOwnHalfWidthMeters,
            float centerlineBufferMeters = DefaultCenterlineBufferMeters,
            float maxVerticalSeparationMeters = DefaultMaxVerticalSeparationMeters,
            float oppositeHeadingDotThreshold = DefaultOppositeHeadingDotThreshold)
        {
            if (corridors == null)
            {
                _corridors = Array.Empty<TrafficDirectedCorridor>();
            }
            else
            {
                var list = new List<TrafficDirectedCorridor>();
                foreach (TrafficDirectedCorridor corridor in corridors)
                {
                    if (corridor != null && corridor.Points.Count >= 2)
                    {
                        list.Add(corridor);
                    }
                }

                _corridors = list.ToArray();
            }

            _minProtectedOwnHalfWidthMeters = Math.Max(0f, minProtectedOwnHalfWidthMeters);
            _centerlineBufferMeters = Math.Max(0f, centerlineBufferMeters);
            _maxVerticalSeparationMeters = Math.Max(0f, maxVerticalSeparationMeters);
            _oppositeHeadingDotThreshold = oppositeHeadingDotThreshold;
        }

        public bool IsPointClaimedByOpposite(
            TrafficDirectionKind ownDirection,
            TrafficPoint3 ownForwardXZ,
            TrafficPoint3 probePoint,
            TrafficPoint3 ownCenterPoint,
            float lateralDistanceFromOwn,
            out float distanceToOpposite)
        {
            distanceToOpposite = float.PositiveInfinity;

            if (IsEmpty || lateralDistanceFromOwn < _minProtectedOwnHalfWidthMeters)
            {
                return false;
            }

            if (ownDirection != TrafficDirectionKind.Ida && ownDirection != TrafficDirectionKind.Vuelta)
            {
                return false;
            }

            TrafficPoint3 ownFwd = ownForwardXZ.NormalizedXZ();
            if (ownFwd.LengthXZ <= 1e-6f)
            {
                return false;
            }

            TrafficDirectionKind expectedOpposite = ownDirection == TrafficDirectionKind.Ida
                ? TrafficDirectionKind.Vuelta
                : TrafficDirectionKind.Ida;

            bool claimed = false;
            float maxBoundRadius = lateralDistanceFromOwn + _centerlineBufferMeters + 1.0f;

            for (int i = 0; i < _corridors.Length; i++)
            {
                TrafficDirectedCorridor corridor = _corridors[i];
                if (corridor.Direction != expectedOpposite)
                {
                    continue;
                }

                if (probePoint.X < corridor.MinX - maxBoundRadius ||
                    probePoint.X > corridor.MaxX + maxBoundRadius ||
                    probePoint.Z < corridor.MinZ - maxBoundRadius ||
                    probePoint.Z > corridor.MaxZ + maxBoundRadius ||
                    ownCenterPoint.Y < corridor.MinY - _maxVerticalSeparationMeters ||
                    ownCenterPoint.Y > corridor.MaxY + _maxVerticalSeparationMeters)
                {
                    continue;
                }

                if (!TryMeasureClosestToCorridor(
                        corridor.Points,
                        probePoint,
                        out float corridorDistXZ,
                        out float closestY,
                        out TrafficPoint3 corridorTangentXZ))
                {
                    continue;
                }

                if (Math.Abs(closestY - ownCenterPoint.Y) > _maxVerticalSeparationMeters)
                {
                    continue;
                }

                if (corridorTangentXZ.LengthXZ <= 1e-6f ||
                    TrafficPoint3.DotXZ(ownFwd, corridorTangentXZ) >= _oppositeHeadingDotThreshold)
                {
                    continue;
                }

                if (corridorDistXZ < distanceToOpposite)
                {
                    distanceToOpposite = corridorDistXZ;
                }

                if (corridorDistXZ - _centerlineBufferMeters < lateralDistanceFromOwn)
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
            out TrafficPoint3 bestTangentXZ)
        {
            bestDistanceXZ = float.PositiveInfinity;
            closestY = 0f;
            bestTangentXZ = TrafficPoint3.Zero;

            int count = points.Count;
            if (count < 2)
            {
                return false;
            }

            for (int i = 0; i < count - 1; i++)
            {
                TrafficPoint3 a = points[i];
                TrafficPoint3 b = points[i + 1];
                float abX = b.X - a.X;
                float abZ = b.Z - a.Z;
                float segLenSq = abX * abX + abZ * abZ;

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
                    bestTangentXZ = (b - a).NormalizedXZ();
                }
            }

            return bestDistanceXZ < float.PositiveInfinity;
        }
    }
}
