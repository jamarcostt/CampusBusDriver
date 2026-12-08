using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;

namespace CampusBusDriver.Tests.EditMode.Traffic.Simulation
{
    internal static class TrafficSimulationTestHelpers
    {
        public static TrafficLaneDefinition CreateStraightLane(
            string laneId,
            string trajectoryId,
            TrafficDirectionKind direction,
            int laneIndex,
            int totalLanes,
            TrafficPoint3 startPos,
            TrafficPoint3 forwardXZ,
            float lengthMeters,
            float sampleStepMeters = 5f,
            float speedLimitKmh = 50f,
            float laneWidthMeters = 3.5f,
            TrafficRoadLayoutKind layoutKind = TrafficRoadLayoutKind.Sep)
        {
            TrafficPoint3 fwd = forwardXZ.NormalizedXZ();
            if (fwd.LengthSquared <= 1e-6f)
            {
                fwd = new TrafficPoint3(0f, 0f, 1f);
            }

            int steps = Math.Max(1, (int)Math.Ceiling(lengthMeters / sampleStepMeters));
            var samples = new List<TrafficLaneSample>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                float d = Math.Min(lengthMeters, i * sampleStepMeters);
                TrafficPoint3 pos = startPos + fwd * d;
                samples.Add(new TrafficLaneSample(i, pos, fwd, laneWidthMeters, speedLimitKmh, d));
            }

            var spec = new TrafficTrajectorySpec(
                trajectoryId,
                direction,
                1,
                "TestZone",
                totalLanes,
                layoutKind,
                speedLimitKmh,
                true);

            return new TrafficLaneDefinition(
                laneId,
                trajectoryId,
                spec,
                laneIndex,
                totalLanes,
                false,
                samples);
        }

        public static TrafficLaneDefinition CreateCircularRoundaboutLane(
            string laneId,
            string trajectoryId,
            TrafficPoint3 center,
            float radiusMeters,
            int sampleCount = 36,
            float speedLimitKmh = 30f,
            float laneWidthMeters = 4.0f)
        {
            var samples = new List<TrafficLaneSample>(sampleCount);
            float circumference = 2f * (float)Math.PI * radiusMeters;
            float segLen = circumference / sampleCount;

            // Sentido antihorario en XZ visto desde arriba: ángulo crece, posición (cos a, 0, sin a) * R
            // Tangente: (-sin a, 0, cos a)
            for (int i = 0; i < sampleCount; i++)
            {
                float angle = (2f * (float)Math.PI * i) / sampleCount;
                float cos = (float)Math.Cos(angle);
                float sin = (float)Math.Sin(angle);

                var pos = new TrafficPoint3(
                    center.X + cos * radiusMeters,
                    center.Y,
                    center.Z + sin * radiusMeters);

                var fwd = new TrafficPoint3(-sin, 0f, cos).NormalizedXZ();
                samples.Add(new TrafficLaneSample(i, pos, fwd, laneWidthMeters, speedLimitKmh, i * segLen));
            }

            var spec = new TrafficTrajectorySpec(
                trajectoryId,
                TrafficDirectionKind.Rotonda,
                1,
                "RotondaTest",
                1,
                TrafficRoadLayoutKind.Manual,
                speedLimitKmh,
                true);

            return new TrafficLaneDefinition(
                laneId,
                trajectoryId,
                spec,
                0,
                1,
                true,
                samples);
        }

        public static TrafficLaneTransition CreateTransition(
            TrafficLaneDefinition fromLane,
            int fromSampleIndex,
            TrafficLaneDefinition toLane,
            int toSampleIndex,
            TrafficTransitionKind kind,
            int connectorCount = 5)
        {
            TrafficLaneSample a = fromLane.Samples[fromSampleIndex];
            TrafficLaneSample b = toLane.Samples[toSampleIndex];
            float dist = TrafficPoint3.Distance(a.Position, b.Position);
            float dot = TrafficPoint3.DotXZ(a.ForwardXZ, b.ForwardXZ);

            var connector = new List<TrafficLaneSample>(connectorCount);
            float totalCurveLen = 0f;
            TrafficPoint3 prevPos = a.Position;

            for (int i = 0; i < connectorCount; i++)
            {
                float t = connectorCount > 1 ? (float)i / (connectorCount - 1) : 1f;
                TrafficPoint3 pos = TrafficPoint3.Lerp(a.Position, b.Position, t);
                TrafficPoint3 fwd = TrafficPoint3.Lerp(a.ForwardXZ, b.ForwardXZ, t).NormalizedXZ();
                if (fwd.LengthSquared <= 1e-6f) fwd = a.ForwardXZ;
                if (i > 0)
                {
                    totalCurveLen += TrafficPoint3.Distance(prevPos, pos);
                }
                prevPos = pos;
                float speed = a.SpeedLimitKmh + (b.SpeedLimitKmh - a.SpeedLimitKmh) * t;
                connector.Add(new TrafficLaneSample(i, pos, fwd, a.LaneWidthMeters, speed, totalCurveLen));
            }

            return new TrafficLaneTransition(
                fromLane.LaneId,
                fromSampleIndex,
                toLane.LaneId,
                toSampleIndex,
                kind,
                dist,
                dot,
                connector,
                Math.Max(0.5f, totalCurveLen));
        }

        public static TrafficVehicleState SpawnStateOnLane(
            int vehicleId,
            TrafficPathEvaluator evaluator,
            TrafficLaneDefinition lane,
            float distanceAlongLane,
            float initialSpeedMps = 10f,
            float speedFactor = 1f)
        {
            TrafficLaneSample sample = evaluator.SampleLaneAtDistance(lane, distanceAlongLane);
            var state = new TrafficVehicleState(vehicleId);
            state.ResetForSpawn(
                vehicleId,
                lane.LaneId,
                distanceAlongLane,
                sample.Position,
                sample.ForwardXZ,
                initialSpeedMps,
                speedFactor,
                0f,
                0);
            return state;
        }
    }
}
