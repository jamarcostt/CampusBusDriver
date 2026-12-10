using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Tuning;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas unitarias de EditMode para NPCs low-poly, pasajeros en parada y peatones en cruce (JUG-15, JUG-16, ECO-13).
    /// </summary>
    [TestFixture]
    public sealed class NpcAndPedestrianRuntimeTests
    {
        private const string CaceresScenePath = "Assets/Scenes/CaceresCampusScene.unity";
        private const double Tolerance = 1e-9;

        private List<Object> _createdObjects;
        private Scene _openedScene;
        private bool _openedByTest;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();
            _openedScene = default;
            _openedByTest = false;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            if (_openedByTest && _openedScene.IsValid() && _openedScene.isLoaded)
            {
                EditorSceneManager.CloseScene(_openedScene, true);
            }

            _openedScene = default;
            _openedByTest = false;
        }

        private (ShiftSessionController session, BusController bus, BusDoorController door) CreateSimulationRig()
        {
            var busGo = new GameObject("TestBus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);

            var rb = busGo.GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = false;

            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;

            var sessionGo = new GameObject("TestSession");
            _createdObjects.Add(sessionGo);
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.Initialize();

            return (session, bus, door);
        }

        [Test]
        public void LowPolyNpcVisual_CreateBasicLowPolyNpc_HasHeadAndTorsoWithoutLegsAndFloats()
        {
            GameObject npc = LowPolyNpcVisual.CreateBasicLowPolyNpc("TestNpc", null, null, null, Color.cyan);
            _createdObjects.Add(npc);

            LowPolyNpcVisual visual = npc.GetComponent<LowPolyNpcVisual>();
            Assert.That(visual, Is.Not.Null);
            Assert.That(visual.BodyPivot, Is.Not.Null);
            Assert.That(visual.TorsoRenderer, Is.Not.Null);
            Assert.That(visual.HeadRenderer, Is.Not.Null);
            Assert.That(visual.BodyPivot.childCount, Is.EqualTo(2));
            Assert.That(visual.BodyPivot.Find("Torso"), Is.Not.Null);
            Assert.That(visual.BodyPivot.Find("Head"), Is.Not.Null);
            Assert.That(npc.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(visual.BodyPivot.localPosition.y, Is.GreaterThan(0f));

            visual.SetMoving(true);
            visual.UpdateVisual(0.25f);
            Assert.That(visual.BodyPivot.localPosition.y, Is.GreaterThan(0f));
            Assert.That(visual.BodyPivot.localRotation, Is.Not.EqualTo(Quaternion.identity));

            visual.SetKnockedDown(true);
            visual.UpdateVisual(0.016f);
            Assert.That(visual.IsKnockedDown, Is.True);
            Assert.That(visual.BodyPivot.localPosition.y, Is.EqualTo(0.15f).Within(1e-4f));
            Assert.That(Quaternion.Angle(visual.BodyPivot.localRotation, Quaternion.Euler(85f, 0f, 0f)), Is.LessThan(0.1f));
        }

        [Test]
        public void StopPassengerVisualizer_PopulatesWaitingQueue_AndAnimatesBoardAndAlight()
        {
            var (session, bus, _) = CreateSimulationRig();
            bus.transform.position = new Vector3(0f, 0f, 10f);

            var stopGo = new GameObject("TestStop0", typeof(BoxCollider));
            _createdObjects.Add(stopGo);
            stopGo.transform.position = Vector3.zero;
            var trigger = stopGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", stopGo.transform);

            var visualizerGo = new GameObject("StopPassengerVisualizer");
            _createdObjects.Add(visualizerGo);
            var visualizer = visualizerGo.AddComponent<StopPassengerVisualizer>();
            visualizer.SetReferences(session, bus);
            visualizer.InitializeVisuals();

            int expectedWaiting = session.Passengers.WaitingCountAt(0);
            Assert.That(visualizer.IsPopulated, Is.True);
            Assert.That(expectedWaiting, Is.GreaterThan(0));
            Assert.That(visualizer.GetWaitingVisualCount(0), Is.EqualTo(expectedWaiting));

            session.TriggerPassengersBoardedForTest(0, new BoardingResult(BoardingOutcome.Boarded, 1, expectedWaiting - 1));
            Assert.That(visualizer.GetWaitingVisualCount(0), Is.EqualTo(expectedWaiting - 1));
            Assert.That(visualizer.ActiveTransitNpcCount, Is.EqualTo(1));

            session.TriggerPassengersAlightedForTest(0, new AlightingResult(1, 0));
            Assert.That(visualizer.ActiveTransitNpcCount, Is.EqualTo(2));

            visualizer.UpdateTransits(1.0f);
            Assert.That(visualizer.ActiveTransitNpcCount, Is.EqualTo(2));

            visualizer.UpdateTransits(5000.0f);
            Assert.That(visualizer.ActiveTransitNpcCount, Is.EqualTo(0));
        }

        [Test]
        public void CrossingPedestrianController_HandleBusContact_RecordsRunOverAndStressOnlyWhenCrossingFast()
        {
            var (session, bus, _) = CreateSimulationRig();
            session.StartShift();

            GameObject pedGo = LowPolyNpcVisual.CreateBasicLowPolyNpc("TestPedestrian", null, null, null, Color.red);
            _createdObjects.Add(pedGo);
            var controller = pedGo.AddComponent<CrossingPedestrianController>();
            controller.Configure(session, new Vector3(-3.5f, 0f, 0f), new Vector3(3.5f, 0f, 0f), startAtOppositeCurb: false);

            Rigidbody busRb = bus.GetComponent<Rigidbody>();
            busRb.linearVelocity = new Vector3(0f, 0f, 20f / 3.6f);

            // Mientras espera en el bordillo no se registra atropello.
            Assert.That(controller.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.WaitingAtCurb));
            Assert.That(controller.HandleBusContact(bus), Is.False);
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(0));

            // Avanza hasta la fase Crossing.
            controller.AdvanceStep(1.5f);
            controller.AdvanceStep(0.5f);
            Assert.That(controller.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

            // Con autobús por debajo del umbral (< 3 km/h) no se registra atropello.
            busRb.linearVelocity = new Vector3(0f, 0f, 2f / 3.6f);
            Assert.That(controller.HandleBusContact(bus), Is.False);
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(0));

            // Con autobús a >= 3 km/h sí se registra atropello (+30 estrés).
            busRb.linearVelocity = new Vector3(0f, 0f, 20f / 3.6f);
            Assert.That(controller.HandleBusContact(bus), Is.True);
            Assert.That(controller.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.KnockedDown));
            Assert.That(controller.Visual.IsKnockedDown, Is.True);
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(session.CurrentStress, Is.EqualTo(30.0).Within(Tolerance));

            // Un segundo contacto inmediato durante KnockedDown queda bloqueado.
            Assert.That(controller.HandleBusContact(bus), Is.False);
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(session.CurrentStress, Is.EqualTo(30.0).Within(Tolerance));
        }

        [Test]
        public void CrosswalkZone_SpawnPedestrians_CreatesLowPolyCrossingControllers()
        {
            var crosswalkGo = new GameObject("TestCrosswalk");
            _createdObjects.Add(crosswalkGo);

            var crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
            crosswalk.Configure(
                new Vector3(-4f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                useLocalOffsets: true,
                pedestrianCount: 2,
                startAtOppositeCurb: false);
            crosswalk.ConfigureWaves(useWaves: false);

            crosswalk.SpawnPedestrians();

            Assert.That(crosswalk.SpawnedPedestrians.Count, Is.EqualTo(2));
            for (int i = 0; i < crosswalk.SpawnedPedestrians.Count; i++)
            {
                CrossingPedestrianController ped = crosswalk.SpawnedPedestrians[i];
                Assert.That(ped, Is.Not.Null);
                Assert.That(ped.Model, Is.Not.Null);
                Assert.That(ped.Visual, Is.Not.Null);
                Assert.That(ped.Visual.BodyPivot, Is.Not.Null);
                Assert.That(ped.Visual.BodyPivot.childCount, Is.EqualTo(2));
                Assert.That(ped.GetComponent<CapsuleCollider>().isTrigger, Is.True);
            }

            Assert.That(crosswalk.SpawnedPedestrians[0].Model.Progress01, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(crosswalk.SpawnedPedestrians[1].Model.Progress01, Is.EqualTo(1.0).Within(Tolerance));
        }

        [Test]
        public void CrosswalkZone_WaveMode_PreallocatesThreePooledPedestrians_RunsOneShotWaveAndDeactivatesOnCompletion()
        {
            var crosswalkGo = new GameObject("TestWaveCrosswalk");
            _createdObjects.Add(crosswalkGo);

            var crosswalk = crosswalkGo.AddComponent<CrosswalkZone>();
            crosswalk.Configure(
                new Vector3(-4f, 0f, 0f),
                new Vector3(4f, 0f, 0f),
                useLocalOffsets: true,
                pedestrianCount: 1,
                startAtOppositeCurb: false);
            crosswalk.ConfigureWaves(
                useWaves: true,
                minWaveSize: 1,
                maxWaveSize: 3,
                useFixedSeed: true,
                seed: 2028);

            crosswalk.SpawnPedestrians();

            Assert.That(crosswalk.UseWaves, Is.True);
            Assert.That(crosswalk.SpawnedPedestrians.Count, Is.EqualTo(3));
            Assert.That(crosswalk.ActivePedestrianCount, Is.EqualTo(0));
            Assert.That(crosswalk.IsWaveActive, Is.False);
            for (int i = 0; i < crosswalk.SpawnedPedestrians.Count; i++)
            {
                Assert.That(crosswalk.SpawnedPedestrians[i].gameObject.activeSelf, Is.False);
            }

            crosswalk.TriggerWaveNowForTest(waveSize: 2, forceStartAtOppositeCurb: false);

            Assert.That(crosswalk.SpawnedPedestrians.Count, Is.EqualTo(3), "No debe instanciar nuevos peatones al lanzar la oleada.");
            Assert.That(crosswalk.IsWaveActive, Is.True);
            Assert.That(crosswalk.ActivePedestrianCount, Is.EqualTo(2));

            int activeGameObjects = 0;
            for (int i = 0; i < crosswalk.SpawnedPedestrians.Count; i++)
            {
                if (crosswalk.SpawnedPedestrians[i].gameObject.activeSelf)
                {
                    activeGameObjects++;
                }
            }
            Assert.That(activeGameObjects, Is.EqualTo(2));

            for (int step = 0; step < 200 && crosswalk.IsWaveActive; step++)
            {
                crosswalk.AdvanceWaveStep(0.1f);
            }

            Assert.That(crosswalk.IsWaveActive, Is.False);
            Assert.That(crosswalk.ActivePedestrianCount, Is.EqualTo(0));
            Assert.That(crosswalk.SpawnedPedestrians.Count, Is.EqualTo(3));
            for (int i = 0; i < crosswalk.SpawnedPedestrians.Count; i++)
            {
                Assert.That(crosswalk.SpawnedPedestrians[i].gameObject.activeSelf, Is.False);
            }
        }

        [Test]
        public void TuningProfile_MapsPedestrianTuningToGameplayTuning()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();
            _createdObjects.Add(profile);

            Assert.That(profile.CrossingSpeedMetersPerSecond, Is.EqualTo(1.4).Within(Tolerance));
            Assert.That(profile.WaitAtCurbSeconds, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(profile.MinRunOverSpeedKmh, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(profile.RunOverCooldownSeconds, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(profile.PassengerWalkSpeedMetersPerSecond, Is.EqualTo(1.6).Within(Tolerance));

            GameplayTuning tuning = profile.ToGameplayTuning();
            Assert.That(tuning.Pedestrians.CrossingSpeedMetersPerSecond, Is.EqualTo(1.4).Within(Tolerance));
            Assert.That(tuning.Pedestrians.WaitAtCurbSeconds, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(tuning.Pedestrians.MinRunOverSpeedKmh, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Pedestrians.RunOverCooldownSeconds, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(tuning.Pedestrians.PassengerWalkSpeedMetersPerSecond, Is.EqualTo(1.6).Within(Tolerance));
        }

        [Test, Category("Scene")]
        public void CaceresCampusScene_ContainsStopPassengerVisualizerAndFourCrosswalks()
        {
            Assert.That(File.Exists(CaceresScenePath), Is.True, $"Debe existir la escena '{CaceresScenePath}'.");

            Scene existing = SceneManager.GetSceneByPath(CaceresScenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                _openedScene = existing;
                _openedByTest = false;
            }
            else
            {
                _openedScene = EditorSceneManager.OpenScene(CaceresScenePath, OpenSceneMode.Additive);
                _openedByTest = true;
            }

            Assert.That(_openedScene.IsValid() && _openedScene.isLoaded, Is.True);

            StopPassengerVisualizer visualizer = null;
            var crosswalks = new List<CrosswalkZone>();
            GameObject[] roots = _openedScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (visualizer == null)
                {
                    visualizer = roots[i].GetComponentInChildren<StopPassengerVisualizer>(true);
                }

                crosswalks.AddRange(roots[i].GetComponentsInChildren<CrosswalkZone>(true));
            }

            Assert.That(visualizer, Is.Not.Null, "La escena debe contener StopPassengerVisualizer.");
            Assert.That(crosswalks.Count, Is.EqualTo(4), "La escena debe contener 4 CrosswalkZones.");
        }
    }
}
