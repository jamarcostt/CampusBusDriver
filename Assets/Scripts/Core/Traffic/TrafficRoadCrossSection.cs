namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Sección transversal de calzada medida en un punto muestreado de una trayectoria.
    /// </summary>
    public readonly struct TrafficRoadCrossSection
    {
        public int SampleIndex { get; }
        public TrafficPoint3 CenterPoint { get; }
        public TrafficPoint3 ForwardXZ { get; }
        public bool HasSurfaceHit { get; }
        public float SurfaceY { get; }
        public float LeftEdgeDistance { get; }
        public float RightEdgeDistance { get; }
        public bool IsInterpolated { get; }

        public float TotalWidth => LeftEdgeDistance + RightEdgeDistance;

        public TrafficRoadCrossSection(
            int sampleIndex,
            TrafficPoint3 centerPoint,
            TrafficPoint3 forwardXZ,
            bool hasSurfaceHit,
            float surfaceY,
            float leftEdgeDistance,
            float rightEdgeDistance,
            bool isInterpolated = false)
        {
            SampleIndex = sampleIndex;
            CenterPoint = centerPoint;
            ForwardXZ = forwardXZ.NormalizedXZ();
            HasSurfaceHit = hasSurfaceHit;
            SurfaceY = surfaceY;
            LeftEdgeDistance = leftEdgeDistance < 0f ? 0f : leftEdgeDistance;
            RightEdgeDistance = rightEdgeDistance < 0f ? 0f : rightEdgeDistance;
            IsInterpolated = isInterpolated;
        }

        public TrafficRoadCrossSection WithRepairedValues(
            float surfaceY,
            float leftEdgeDistance,
            float rightEdgeDistance,
            bool isInterpolated)
        {
            return new TrafficRoadCrossSection(
                SampleIndex,
                CenterPoint,
                ForwardXZ,
                true,
                surfaceY,
                leftEdgeDistance,
                rightEdgeDistance,
                isInterpolated);
        }
    }
}
