using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Limpia duplicados consecutivos y remuestrea trayectorias mediante spline Catmull-Rom centrípeta
    /// a paso uniforme en longitud de arco.
    /// </summary>
    public sealed class TrafficSplineResampler
    {
        public const float DefaultDuplicateThresholdMeters = 0.25f;
        public const float DefaultStepMeters = 2.5f;
        private const int SubstepsPerSegment = 24;

        private readonly struct ArcEntry
        {
            public float Distance { get; }
            public TrafficPoint3 Point { get; }

            public ArcEntry(float distance, TrafficPoint3 point)
            {
                Distance = distance;
                Point = point;
            }
        }

        public IReadOnlyList<TrafficPoint3> Resample(
            IReadOnlyList<TrafficPoint3> rawPoints,
            bool isClosedLoop,
            float stepMeters = DefaultStepMeters,
            float duplicateThresholdMeters = DefaultDuplicateThresholdMeters)
        {
            if (rawPoints == null || rawPoints.Count == 0)
            {
                return Array.Empty<TrafficPoint3>();
            }

            float dupThreshold = duplicateThresholdMeters > 0f ? duplicateThresholdMeters : DefaultDuplicateThresholdMeters;
            List<TrafficPoint3> cleaned = RemoveConsecutiveDuplicates(rawPoints, isClosedLoop, dupThreshold);

            if (cleaned.Count < 2)
            {
                return cleaned.ToArray();
            }

            List<ArcEntry> arcTable = BuildCentripetalArcTable(cleaned, isClosedLoop);
            float totalLength = arcTable[arcTable.Count - 1].Distance;
            if (totalLength <= 1e-4f)
            {
                return new[] { cleaned[0] };
            }

            float step = stepMeters > 0.1f ? stepMeters : DefaultStepMeters;
            int sampleCount = Math.Max(1, (int)Math.Round(totalLength / step));
            float actualStep = totalLength / sampleCount;

            if (isClosedLoop)
            {
                var result = new TrafficPoint3[sampleCount];
                for (int i = 0; i < sampleCount; i++)
                {
                    result[i] = SampleArcTable(arcTable, i * actualStep);
                }
                return result;
            }
            else
            {
                var result = new TrafficPoint3[sampleCount + 1];
                for (int i = 0; i < sampleCount; i++)
                {
                    result[i] = SampleArcTable(arcTable, i * actualStep);
                }
                result[sampleCount] = cleaned[cleaned.Count - 1];
                return result;
            }
        }

        private static List<TrafficPoint3> RemoveConsecutiveDuplicates(
            IReadOnlyList<TrafficPoint3> rawPoints,
            bool isClosedLoop,
            float thresholdMeters)
        {
            var result = new List<TrafficPoint3>(rawPoints.Count) { rawPoints[0] };

            for (int i = 1; i < rawPoints.Count; i++)
            {
                if (TrafficPoint3.Distance(result[result.Count - 1], rawPoints[i]) >= thresholdMeters)
                {
                    result.Add(rawPoints[i]);
                }
            }

            if (isClosedLoop && result.Count > 2)
            {
                if (TrafficPoint3.Distance(result[result.Count - 1], result[0]) < thresholdMeters)
                {
                    result.RemoveAt(result.Count - 1);
                }
            }

            return result;
        }

        private static List<ArcEntry> BuildCentripetalArcTable(IReadOnlyList<TrafficPoint3> points, bool isClosedLoop)
        {
            int n = points.Count;
            int segmentCount = isClosedLoop ? n : n - 1;
            var table = new List<ArcEntry>(segmentCount * SubstepsPerSegment + 1)
            {
                new ArcEntry(0f, points[0])
            };

            float accumulated = 0f;
            TrafficPoint3 prev = points[0];

            for (int i = 0; i < segmentCount; i++)
            {
                TrafficPoint3 p1 = points[i];
                TrafficPoint3 p2 = points[(i + 1) % n];

                TrafficPoint3 p0;
                if (i > 0)
                {
                    p0 = points[i - 1];
                }
                else if (isClosedLoop)
                {
                    p0 = points[n - 1];
                }
                else
                {
                    p0 = p1 + (p1 - p2);
                }

                TrafficPoint3 p3;
                if (i + 2 < n)
                {
                    p3 = points[i + 2];
                }
                else if (isClosedLoop)
                {
                    p3 = points[(i + 2) % n];
                }
                else
                {
                    p3 = p2 + (p2 - p1);
                }

                for (int s = 1; s <= SubstepsPerSegment; s++)
                {
                    float u = s / (float)SubstepsPerSegment;
                    TrafficPoint3 pt = EvaluateCentripetalCatmullRom(p0, p1, p2, p3, u);
                    accumulated += TrafficPoint3.Distance(prev, pt);
                    table.Add(new ArcEntry(accumulated, pt));
                    prev = pt;
                }
            }

            return table;
        }

        private static TrafficPoint3 EvaluateCentripetalCatmullRom(
            TrafficPoint3 p0,
            TrafficPoint3 p1,
            TrafficPoint3 p2,
            TrafficPoint3 p3,
            float u)
        {
            const float alpha = 0.5f;
            float t0 = 0f;
            float t1 = t0 + KnotInterval(p0, p1, alpha);
            float t2 = t1 + KnotInterval(p1, p2, alpha);
            float t3 = t2 + KnotInterval(p2, p3, alpha);

            float t = t1 + (t2 - t1) * u;

            TrafficPoint3 a1 = LerpTime(p0, p1, t0, t1, t);
            TrafficPoint3 a2 = LerpTime(p1, p2, t1, t2, t);
            TrafficPoint3 a3 = LerpTime(p2, p3, t2, t3, t);

            TrafficPoint3 b1 = LerpTime(a1, a2, t0, t2, t);
            TrafficPoint3 b2 = LerpTime(a2, a3, t1, t3, t);

            return LerpTime(b1, b2, t1, t2, t);
        }

        private static float KnotInterval(TrafficPoint3 a, TrafficPoint3 b, float alpha)
        {
            float dist = TrafficPoint3.Distance(a, b);
            return (float)Math.Pow(Math.Max(dist, 1e-4f), alpha);
        }

        private static TrafficPoint3 LerpTime(TrafficPoint3 a, TrafficPoint3 b, float ta, float tb, float t)
        {
            float span = tb - ta;
            if (Math.Abs(span) < 1e-6f)
            {
                return a;
            }

            float factor = (t - ta) / span;
            return a + (b - a) * factor;
        }

        private static TrafficPoint3 SampleArcTable(IReadOnlyList<ArcEntry> table, float targetDistance)
        {
            if (targetDistance <= 0f)
            {
                return table[0].Point;
            }

            int last = table.Count - 1;
            if (targetDistance >= table[last].Distance)
            {
                return table[last].Point;
            }

            int low = 0;
            int high = last;
            while (low + 1 < high)
            {
                int mid = (low + high) >> 1;
                if (table[mid].Distance <= targetDistance)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            ArcEntry a = table[low];
            ArcEntry b = table[high];
            float span = b.Distance - a.Distance;
            float t = span > 1e-6f ? (targetDistance - a.Distance) / span : 0f;
            return TrafficPoint3.Lerp(a.Point, b.Point, t);
        }
    }
}
