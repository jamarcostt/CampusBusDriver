using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Editor.Traffic
{
    /// <summary>
    /// Muestreador de calzada en escena Unity para proyectar trayectorias sobre el asfalto real
    /// y medir anchuras laterales y dobles calzadas (_Dual).
    /// </summary>
    public sealed class TrafficRoadSurfaceSampler
    {
        public const float LateralStepMeters = 0.25f;
        public const float MaxLateralSearchMeters = 18.0f;
        public const float MicroJointToleranceMeters = 0.35f;
        public const float DualGapMinMeters = 0.40f;
        public const float DualGapMaxMeters = 2.80f;

        private const float RaycastStartHeightOffset = 40f;
        private const float RaycastDistance = 120f;
        private const float MaxVerticalDeltaMeters = 6.0f;
        private const float MinSurfaceNormalY = 0.5f;

        private struct LateralTrackBand
        {
            public bool Found;
            public float InnerDist;
            public float OuterDist;
            public float AverageY;
        }

        public TrafficRawTrajectory SampleTrajectory(
            string trajectoryId,
            TrafficTrajectorySpec spec,
            IReadOnlyList<TrafficPoint3> rawPoints,
            Scene scene,
            Transform refTraficoRoot,
            float resampleStepMeters = TrafficSplineResampler.DefaultStepMeters,
            TrafficAfluenteExclusionSet afluenteExclusion = null,
            TrafficOppositeDirectionExclusionSet oppositeExclusion = null)
        {
            if (string.IsNullOrWhiteSpace(trajectoryId))
            {
                throw new ArgumentException("El identificador de trayectoria no puede estar vacío.", nameof(trajectoryId));
            }

            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            var resampler = new TrafficSplineResampler();
            IReadOnlyList<TrafficPoint3> resampled = resampler.Resample(rawPoints, spec.IsClosedLoop, resampleStepMeters);
            if (resampled.Count < 2)
            {
                return new TrafficRawTrajectory(trajectoryId, spec, resampled);
            }

            PhysicsScene physicsScene = scene.GetPhysicsScene();
            int count = resampled.Count;
            var crossSections = new TrafficRoadCrossSection[count];

            int dualCount = 0;
            float sumLeftOffset = 0f;
            float sumLeftWidth = 0f;
            float sumRightOffset = 0f;
            float sumRightWidth = 0f;

            for (int i = 0; i < count; i++)
            {
                TrafficPoint3 curr = resampled[i];
                TrafficPoint3 next = spec.IsClosedLoop
                    ? resampled[(i + 1) % count]
                    : (i + 1 < count ? resampled[i + 1] : curr);
                TrafficPoint3 prev = spec.IsClosedLoop
                    ? resampled[(i - 1 + count) % count]
                    : (i > 0 ? resampled[i - 1] : curr);

                TrafficPoint3 forward = (next - prev).NormalizedXZ();
                if (forward.LengthXZ <= 1e-6f && i + 1 < count)
                {
                    forward = (next - curr).NormalizedXZ();
                }

                TrafficPoint3 right = forward.RightXZ();

                bool centerHit = TrySampleRoadVertical(physicsScene, curr, curr.Y, refTraficoRoot, out float centerY);
                float refY = centerHit ? centerY : curr.Y;

                if (spec.LayoutKind == TrafficRoadLayoutKind.Manual)
                {
                    float manualHalfWidth = TrafficLaneLayoutCalculator.ManualDefaultLaneWidthMeters * 0.5f;
                    crossSections[i] = new TrafficRoadCrossSection(i, curr, forward, centerHit, refY, manualHalfWidth, manualHalfWidth);
                    continue;
                }

                int maxSteps = Mathf.RoundToInt(MaxLateralSearchMeters / LateralStepMeters);
                bool[] leftHits = new bool[maxSteps + 1];
                float[] leftYs = new float[maxSteps + 1];
                bool[] rightHits = new bool[maxSteps + 1];
                float[] rightYs = new float[maxSteps + 1];

                leftHits[0] = centerHit;
                leftYs[0] = refY;
                rightHits[0] = centerHit;
                rightYs[0] = refY;

                bool checkAfluenteExclusion = spec.Direction != TrafficDirectionKind.Afluente &&
                                              afluenteExclusion != null &&
                                              !afluenteExclusion.IsEmpty;
                bool checkOppositeExclusion = (spec.Direction == TrafficDirectionKind.Ida ||
                                               spec.Direction == TrafficDirectionKind.Vuelta) &&
                                              (spec.LayoutKind == TrafficRoadLayoutKind.Sep ||
                                               spec.LayoutKind == TrafficRoadLayoutKind.Dual) &&
                                              oppositeExclusion != null &&
                                              !oppositeExclusion.IsEmpty;
                var centerPoint = new TrafficPoint3(curr.X, refY, curr.Z);

                for (int s = 1; s <= maxSteps; s++)
                {
                    float dist = s * LateralStepMeters;
                    var leftPt = new TrafficPoint3(curr.X - right.X * dist, refY, curr.Z - right.Z * dist);
                    if (checkAfluenteExclusion &&
                        afluenteExclusion.IsPointClaimedByAfluente(leftPt, centerPoint, dist, out _))
                    {
                        leftHits[s] = false;
                        break;
                    }

                    if (checkOppositeExclusion &&
                        oppositeExclusion.IsPointClaimedByOpposite(spec.Direction, forward, leftPt, centerPoint, dist, out _))
                    {
                        leftHits[s] = false;
                        break;
                    }

                    leftHits[s] = TrySampleRoadVertical(physicsScene, leftPt, refY, refTraficoRoot, out leftYs[s]);
                }

                for (int s = 1; s <= maxSteps; s++)
                {
                    float dist = s * LateralStepMeters;
                    var rightPt = new TrafficPoint3(curr.X + right.X * dist, refY, curr.Z + right.Z * dist);
                    if (checkAfluenteExclusion &&
                        afluenteExclusion.IsPointClaimedByAfluente(rightPt, centerPoint, dist, out _))
                    {
                        rightHits[s] = false;
                        break;
                    }

                    if (checkOppositeExclusion &&
                        oppositeExclusion.IsPointClaimedByOpposite(spec.Direction, forward, rightPt, centerPoint, dist, out _))
                    {
                        rightHits[s] = false;
                        break;
                    }

                    rightHits[s] = TrySampleRoadVertical(physicsScene, rightPt, refY, refTraficoRoot, out rightYs[s]);
                }

                bool hasSurfaceHit = centerHit;
                float surfaceY = refY;
                float leftEdgeDist = 0f;
                float rightEdgeDist = 0f;

                if (centerHit)
                {
                    leftEdgeDist = MeasureContiguousEdgeFromCenter(leftHits);
                    rightEdgeDist = MeasureContiguousEdgeFromCenter(rightHits);

                    if (spec.LayoutKind == TrafficRoadLayoutKind.Dual)
                    {
                        if (TryDetectDualWithCenterHit(
                            leftHits, leftYs, rightHits, rightYs, leftEdgeDist, rightEdgeDist,
                            out float lOff, out float lW, out float rOff, out float rW))
                        {
                            dualCount++;
                            sumLeftOffset += lOff;
                            sumLeftWidth += lW;
                            sumRightOffset += rOff;
                            sumRightWidth += rW;
                        }
                    }
                }
                else
                {
                    LateralTrackBand leftBand = FindFirstLateralBand(leftHits, leftYs);
                    LateralTrackBand rightBand = FindFirstLateralBand(rightHits, rightYs);

                    if (leftBand.Found && rightBand.Found)
                    {
                        float medianGap = leftBand.InnerDist + rightBand.InnerDist;
                        bool isValidDualGap = medianGap >= DualGapMinMeters && medianGap <= DualGapMaxMeters;
                        if (isValidDualGap || spec.LayoutKind == TrafficRoadLayoutKind.Dual)
                        {
                            hasSurfaceHit = true;
                            surfaceY = (leftBand.AverageY + rightBand.AverageY) * 0.5f;
                            leftEdgeDist = leftBand.OuterDist;
                            rightEdgeDist = rightBand.OuterDist;

                            dualCount++;
                            sumLeftOffset += -((leftBand.InnerDist + leftBand.OuterDist) * 0.5f);
                            sumLeftWidth += Mathf.Max(1.5f, leftBand.OuterDist - leftBand.InnerDist);
                            sumRightOffset += (rightBand.InnerDist + rightBand.OuterDist) * 0.5f;
                            sumRightWidth += Mathf.Max(1.5f, rightBand.OuterDist - rightBand.InnerDist);
                        }
                    }
                }

                crossSections[i] = new TrafficRoadCrossSection(
                    i,
                    curr,
                    forward,
                    hasSurfaceHit,
                    surfaceY,
                    leftEdgeDist,
                    rightEdgeDist);
            }

            bool hasDualTracks = dualCount > 0 &&
                (spec.LayoutKind == TrafficRoadLayoutKind.Dual || dualCount >= Mathf.Max(1, count / 4));

            float avgLeftOffset = dualCount > 0 ? sumLeftOffset / dualCount : 0f;
            float avgLeftWidth = dualCount > 0 ? sumLeftWidth / dualCount : 3.2f;
            float avgRightOffset = dualCount > 0 ? sumRightOffset / dualCount : 0f;
            float avgRightWidth = dualCount > 0 ? sumRightWidth / dualCount : 3.2f;

            return new TrafficRawTrajectory(
                trajectoryId,
                spec,
                resampled,
                crossSections,
                hasDualTracks,
                avgLeftOffset,
                avgLeftWidth,
                avgRightOffset,
                avgRightWidth);
        }

        /// <summary>
        /// Determina si un Collider pertenece a la calzada asfaltada válida, excluyendo Ref_Trafico,
        /// triggers, autobús, paradas, pasos de peatones y elementos no viales.
        /// </summary>
        public static bool IsRoadCollider(Collider collider, Transform refTraficoRoot)
        {
            if (collider == null || collider.isTrigger)
            {
                return false;
            }

            Transform current = collider.transform;
            while (current != null)
            {
                if (refTraficoRoot != null && current == refTraficoRoot)
                {
                    return false;
                }

                string nodeName = current.name;
                if (string.Equals(nodeName, "Ref_Trafico", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "CampusBus", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "Stops", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "Crosswalks", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "Col_Stops", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "NonLC_Stops", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(nodeName, "Row_MispositionedStops", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                current = current.parent;
            }

            if (collider.name.StartsWith("Ways:highway", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            MeshRenderer mr = collider.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material[] mats = mr.sharedMaterials;
                if (mats != null)
                {
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material mat = mats[i];
                        if (mat != null && mat.name.StartsWith("Mat_Caceres_Asphalt", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static readonly RaycastHit[] SharedRaycastBuffer = new RaycastHit[16];

        private static bool TrySampleRoadVertical(
            PhysicsScene physicsScene,
            TrafficPoint3 point,
            float referenceY,
            Transform refTraficoRoot,
            out float hitY)
        {
            var origin = new Vector3(point.X, referenceY + RaycastStartHeightOffset, point.Z);
            if (physicsScene.IsValid())
            {
                int hitCount = physicsScene.Raycast(origin, Vector3.down, SharedRaycastBuffer, RaycastDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                return TryPickBestRoadHit(SharedRaycastBuffer, hitCount, referenceY, refTraficoRoot, out hitY);
            }

            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, RaycastDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return TryPickBestRoadHit(hits, hits.Length, referenceY, refTraficoRoot, out hitY);
        }

        private static bool TryPickBestRoadHit(
            RaycastHit[] hits,
            int hitCount,
            float referenceY,
            Transform refTraficoRoot,
            out float hitY)
        {
            bool found = false;
            float bestDelta = float.MaxValue;
            hitY = referenceY;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.normal.y < MinSurfaceNormalY)
                {
                    continue;
                }

                if (!IsRoadCollider(hit.collider, refTraficoRoot))
                {
                    continue;
                }

                float delta = Mathf.Abs(hit.point.y - referenceY);
                if (delta > MaxVerticalDeltaMeters)
                {
                    continue;
                }

                if (!found || delta < bestDelta)
                {
                    found = true;
                    bestDelta = delta;
                    hitY = hit.point.y;
                }
            }

            return found;
        }

        private static float MeasureContiguousEdgeFromCenter(bool[] hits)
        {
            float lastHitDist = 0f;
            float gap = 0f;

            for (int s = 1; s < hits.Length; s++)
            {
                if (hits[s])
                {
                    lastHitDist = s * LateralStepMeters;
                    gap = 0f;
                }
                else
                {
                    gap += LateralStepMeters;
                    if (gap > MicroJointToleranceMeters)
                    {
                        break;
                    }
                }
            }

            return lastHitDist;
        }

        private static LateralTrackBand FindFirstLateralBand(bool[] hits, float[] ys)
        {
            int startIdx = -1;
            for (int s = 1; s < hits.Length; s++)
            {
                if (hits[s])
                {
                    startIdx = s;
                    break;
                }
            }

            if (startIdx < 0)
            {
                return default;
            }

            int endIdx = startIdx;
            float gap = 0f;
            float sumY = 0f;
            int yCount = 0;

            for (int s = startIdx; s < hits.Length; s++)
            {
                if (hits[s])
                {
                    endIdx = s;
                    gap = 0f;
                    sumY += ys[s];
                    yCount++;
                }
                else
                {
                    gap += LateralStepMeters;
                    if (gap > MicroJointToleranceMeters)
                    {
                        break;
                    }
                }
            }

            return new LateralTrackBand
            {
                Found = true,
                InnerDist = startIdx * LateralStepMeters,
                OuterDist = endIdx * LateralStepMeters,
                AverageY = yCount > 0 ? sumY / yCount : 0f
            };
        }

        private static bool TryDetectDualWithCenterHit(
            bool[] leftHits,
            float[] leftYs,
            bool[] rightHits,
            float[] rightYs,
            float leftContiguousEdge,
            float rightContiguousEdge,
            out float leftOffset,
            out float leftWidth,
            out float rightOffset,
            out float rightWidth)
        {
            leftOffset = 0f;
            leftWidth = 3.2f;
            rightOffset = 0f;
            rightWidth = 3.2f;

            // Si el centro cayó sobre una de las dos pistas, buscamos la otra pista tras un hueco 0.40..2.8m
            if (TryFindSecondaryBand(rightHits, rightContiguousEdge, out float rInner, out float rOuter))
            {
                leftOffset = (rightContiguousEdge - leftContiguousEdge) * 0.5f;
                leftWidth = Mathf.Max(1.5f, leftContiguousEdge + rightContiguousEdge);
                rightOffset = (rInner + rOuter) * 0.5f;
                rightWidth = Mathf.Max(1.5f, rOuter - rInner);
                return true;
            }

            if (TryFindSecondaryBand(leftHits, leftContiguousEdge, out float lInner, out float lOuter))
            {
                leftOffset = -((lInner + lOuter) * 0.5f);
                leftWidth = Mathf.Max(1.5f, lOuter - lInner);
                rightOffset = (rightContiguousEdge - leftContiguousEdge) * 0.5f;
                rightWidth = Mathf.Max(1.5f, leftContiguousEdge + rightContiguousEdge);
                return true;
            }

            return false;
        }

        private static bool TryFindSecondaryBand(bool[] hits, float primaryOuterDist, out float innerDist, out float outerDist)
        {
            innerDist = 0f;
            outerDist = 0f;

            int startSearch = Mathf.RoundToInt((primaryOuterDist + DualGapMinMeters) / LateralStepMeters);
            int maxGapStep = Mathf.RoundToInt((primaryOuterDist + DualGapMaxMeters) / LateralStepMeters);

            int bandStart = -1;
            for (int s = Mathf.Max(1, startSearch); s <= Mathf.Min(hits.Length - 1, maxGapStep); s++)
            {
                if (hits[s])
                {
                    bandStart = s;
                    break;
                }
            }

            if (bandStart < 0)
            {
                return false;
            }

            int bandEnd = bandStart;
            float gap = 0f;
            for (int s = bandStart; s < hits.Length; s++)
            {
                if (hits[s])
                {
                    bandEnd = s;
                    gap = 0f;
                }
                else
                {
                    gap += LateralStepMeters;
                    if (gap > MicroJointToleranceMeters)
                    {
                        break;
                    }
                }
            }

            innerDist = bandStart * LateralStepMeters;
            outerDist = bandEnd * LateralStepMeters;
            return outerDist > innerDist;
        }
    }
}
