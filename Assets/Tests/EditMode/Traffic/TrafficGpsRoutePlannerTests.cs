using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    public sealed class TrafficGpsRoutePlannerTests
    {
        private readonly TrafficGpsRoutePlanner _planner = new TrafficGpsRoutePlanner();

        [Test]
        public void TryFindRoute_FollowsSingleLaneForward()
        {
            TrafficLaneDefinition lane = BuildStraightLane(
                "L1",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 50f),
                new TrafficPoint3(0f, 0f, 100f));

            var graph = new TrafficNetworkGraph(new[] { lane }, null, null);
            var waypoints = new List<TrafficPoint3>();

            bool ok = _planner.TryFindRoute(
                graph,
                new TrafficPoint3(0f, 0f, 5f),
                new TrafficPoint3(0f, 0f, 1f),
                new TrafficPoint3(0f, 0f, 95f),
                waypoints);

            Assert.IsTrue(ok);
            Assert.GreaterOrEqual(waypoints.Count, 3);
            Assert.Less(waypoints[0].Z, waypoints[waypoints.Count - 1].Z);
        }

        [Test]
        public void TryFindRoute_RespectsOneWayDirection_DetoursThroughConnectingLane()
        {
            // Carril A: va de Z=0 a Z=100 (sentido +Z).
            // Carril B: vuelve de Z=100 a Z=0 en X=20 (sentido -Z), conectando de vuelta a A cerca de Z=0.
            TrafficLaneDefinition laneA = BuildStraightLane(
                "A",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 50f),
                new TrafficPoint3(0f, 0f, 100f));

            TrafficLaneDefinition laneB = BuildStraightLane(
                "B",
                TrafficDirectionKind.Vuelta,
                isClosedLoop: false,
                new TrafficPoint3(20f, 0f, 100f),
                new TrafficPoint3(20f, 0f, 50f),
                new TrafficPoint3(20f, 0f, 0f));

            var trAB = new TrafficLaneTransition("A", 2, "B", 0, TrafficTransitionKind.Continuation, 20f, 0f);
            var trBA = new TrafficLaneTransition("B", 2, "A", 0, TrafficTransitionKind.Continuation, 20f, 0f);

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { trAB, trBA }, null);
            var waypoints = new List<TrafficPoint3>();

            // Inicio en Z=50 sobre A; objetivo detrás en Z=10 sobre A: debe avanzar a 100, tomar B y volver a A.
            bool ok = _planner.TryFindRoute(
                graph,
                new TrafficPoint3(0f, 0f, 50f),
                new TrafficPoint3(0f, 0f, 1f),
                new TrafficPoint3(0f, 0f, 10f),
                waypoints);

            Assert.IsTrue(ok);
            bool passedThroughReturnLane = false;
            for (int i = 0; i < waypoints.Count; i++)
            {
                if (waypoints[i].X > 15f)
                {
                    passedThroughReturnLane = true;
                    break;
                }
            }

            Assert.IsTrue(passedThroughReturnLane, "El GPS debe rodear por B respetando el sentido único de A.");
        }

        [Test]
        public void TryFindRoute_ClosedLoopRoundabout_WrapsAroundToExit()
        {
            TrafficLaneDefinition roundabout = BuildStraightLane(
                "R1",
                TrafficDirectionKind.Rotonda,
                isClosedLoop: true,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(10f, 0f, 10f),
                new TrafficPoint3(0f, 0f, 20f),
                new TrafficPoint3(-10f, 0f, 10f));

            TrafficLaneDefinition exitLane = BuildStraightLane(
                "E1",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(12f, 0f, 10f),
                new TrafficPoint3(40f, 0f, 10f));

            var trExit = new TrafficLaneTransition("R1", 1, "E1", 0, TrafficTransitionKind.RoundaboutExit, 4f, 0.9f);
            var graph = new TrafficNetworkGraph(new[] { roundabout, exitLane }, new[] { trExit }, null);
            var waypoints = new List<TrafficPoint3>();

            // Entra en muestra 2 (detrás de la salida en muestra 1) y debe dar la vuelta por la rotonda cerrada.
            bool ok = _planner.TryFindRoute(
                graph,
                new TrafficPoint3(0f, 0f, 20f),
                new TrafficPoint3(-1f, 0f, 0f),
                new TrafficPoint3(40f, 0f, 10f),
                waypoints);

            Assert.IsTrue(ok);
            Assert.GreaterOrEqual(waypoints.Count, 4);
        }

        [Test]
        public void TryFindRoute_DisconnectedTarget_ReturnsFalse()
        {
            TrafficLaneDefinition laneA = BuildStraightLane(
                "A",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 50f));

            TrafficLaneDefinition laneB = BuildStraightLane(
                "B",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(500f, 0f, 0f),
                new TrafficPoint3(500f, 0f, 50f));

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, null, null);
            var waypoints = new List<TrafficPoint3>();

            bool ok = _planner.TryFindRoute(
                graph,
                new TrafficPoint3(0f, 0f, 5f),
                new TrafficPoint3(0f, 0f, 1f),
                new TrafficPoint3(500f, 0f, 45f),
                waypoints);

            Assert.IsFalse(ok);
            Assert.AreEqual(0, waypoints.Count);
        }

        [Test]
        public void TryFindRoute_AlreadyNearGoalOnOneWayLane_DoesNotDetour()
        {
            TrafficLaneDefinition laneA = BuildStraightLane(
                "A",
                TrafficDirectionKind.Ida,
                isClosedLoop: false,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 50f),
                new TrafficPoint3(0f, 0f, 100f));

            TrafficLaneDefinition laneB = BuildStraightLane(
                "B",
                TrafficDirectionKind.Vuelta,
                isClosedLoop: false,
                new TrafficPoint3(20f, 0f, 100f),
                new TrafficPoint3(20f, 0f, 50f),
                new TrafficPoint3(20f, 0f, 0f));

            var trAB = new TrafficLaneTransition("A", 2, "B", 0, TrafficTransitionKind.Continuation, 20f, 0f);
            var trBA = new TrafficLaneTransition("B", 2, "A", 0, TrafficTransitionKind.Continuation, 20f, 0f);
            var graph = new TrafficNetworkGraph(new[] { laneA, laneB }, new[] { trAB, trBA }, null);
            var waypoints = new List<TrafficPoint3>();

            // Autobús ligeramente pasado (Z=53) respecto al centro de la parada (Z=50): dentro del umbral de llegada.
            bool ok = _planner.TryFindRoute(
                graph,
                new TrafficPoint3(0f, 0f, 53f),
                new TrafficPoint3(0f, 0f, 1f),
                new TrafficPoint3(0f, 0f, 50f),
                waypoints);

            Assert.IsTrue(ok);
            for (int i = 0; i < waypoints.Count; i++)
            {
                Assert.Less(waypoints[i].X, 5f, "No debe rodear por el carril B si ya está sobre la parada.");
            }
        }

        [Test]
        public void TryFindRoute_RepeatedTargetUsesGoalCacheAndProducesDeterministicOptimalRoute()
        {
            // Grafo con dos rutas hacia D:
            // Ruta óptima: A (Z: 0->50) -> C (X: 0, Z: 50->100) -> D (X: 0, Z: 100->150)
            // Ruta larga:  A (Z: 0->50) -> B (X: 60, Z: 50->100) -> D (X: 0, Z: 100->150)
            TrafficLaneDefinition laneA = BuildStraightLane(
                "A", TrafficDirectionKind.Ida, false,
                new TrafficPoint3(0f, 0f, 0f),
                new TrafficPoint3(0f, 0f, 25f),
                new TrafficPoint3(0f, 0f, 50f));

            TrafficLaneDefinition laneC = BuildStraightLane(
                "C", TrafficDirectionKind.Ida, false,
                new TrafficPoint3(0f, 0f, 52f),
                new TrafficPoint3(0f, 0f, 75f),
                new TrafficPoint3(0f, 0f, 98f));

            TrafficLaneDefinition laneB = BuildStraightLane(
                "B", TrafficDirectionKind.Ida, false,
                new TrafficPoint3(60f, 0f, 52f),
                new TrafficPoint3(60f, 0f, 75f),
                new TrafficPoint3(60f, 0f, 98f));

            TrafficLaneDefinition laneD = BuildStraightLane(
                "D", TrafficDirectionKind.Ida, false,
                new TrafficPoint3(0f, 0f, 100f),
                new TrafficPoint3(0f, 0f, 125f),
                new TrafficPoint3(0f, 0f, 150f));

            var transitions = new[]
            {
                new TrafficLaneTransition("A", 2, "C", 0, TrafficTransitionKind.Continuation, 2f, 1f),
                new TrafficLaneTransition("C", 2, "D", 0, TrafficTransitionKind.Continuation, 2f, 1f),
                new TrafficLaneTransition("A", 2, "B", 0, TrafficTransitionKind.Continuation, 60.03f, 0.4f),
                new TrafficLaneTransition("B", 2, "D", 0, TrafficTransitionKind.Continuation, 60.03f, 0.4f)
            };

            var graph = new TrafficNetworkGraph(new[] { laneA, laneB, laneC, laneD }, transitions, null);
            var target = new TrafficPoint3(0f, 0f, 145f);
            var firstWaypoints = new List<TrafficPoint3>();
            var secondWaypoints = new List<TrafficPoint3>();

            bool firstOk = _planner.TryFindRoute(graph, new TrafficPoint3(0f, 0f, 5f), new TrafficPoint3(0f, 0f, 1f), target, firstWaypoints);
            bool secondOk = _planner.TryFindRoute(graph, new TrafficPoint3(0f, 0f, 5f), new TrafficPoint3(0f, 0f, 1f), target, secondWaypoints);

            Assert.IsTrue(firstOk);
            Assert.IsTrue(secondOk);
            Assert.AreEqual(firstWaypoints.Count, secondWaypoints.Count, "La ruta con caché de parada destino debe ser determinista.");
            for (int i = 0; i < firstWaypoints.Count; i++)
            {
                Assert.AreEqual(firstWaypoints[i].X, secondWaypoints[i].X, 0.001f);
                Assert.AreEqual(firstWaypoints[i].Z, secondWaypoints[i].Z, 0.001f);
                Assert.Less(firstWaypoints[i].X, 10f, "El heap/A* debe elegir la ruta óptima directa por C y no el desvío por B.");
            }

            // Tercera consulta desde otro inicio hacia el mismo destino cacheado
            var thirdWaypoints = new List<TrafficPoint3>();
            bool thirdOk = _planner.TryFindRoute(graph, new TrafficPoint3(0f, 0f, 25f), new TrafficPoint3(0f, 0f, 1f), target, thirdWaypoints);
            Assert.IsTrue(thirdOk);
            Assert.GreaterOrEqual(thirdWaypoints.Count, 3);
            for (int i = 0; i < thirdWaypoints.Count; i++)
            {
                Assert.Less(thirdWaypoints[i].X, 10f);
            }
        }

        private static TrafficLaneDefinition BuildStraightLane(
            string laneId,
            TrafficDirectionKind direction,
            bool isClosedLoop,
            params TrafficPoint3[] points)
        {
            var spec = new TrafficTrajectorySpec(
                laneId,
                direction,
                1,
                "TestZone",
                1,
                TrafficRoadLayoutKind.Comp,
                50f,
                true);

            var samples = new List<TrafficLaneSample>(points.Length);
            float dist = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                if (i > 0)
                {
                    float dx = points[i].X - points[i - 1].X;
                    float dz = points[i].Z - points[i - 1].Z;
                    dist += (float)System.Math.Sqrt(dx * dx + dz * dz);
                }

                TrafficPoint3 fwd = i < points.Length - 1
                    ? (points[i + 1] - points[i]).NormalizedXZ()
                    : (points[i] - points[i - 1]).NormalizedXZ();

                samples.Add(new TrafficLaneSample(i, points[i], fwd, 3.5f, 50f, dist));
            }

            return new TrafficLaneDefinition(laneId, laneId, spec, 0, 1, isClosedLoop, samples);
        }
    }
}
