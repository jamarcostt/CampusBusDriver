using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    [TestFixture]
    public class SessionRuntimeTests
    {
        private List<GameObject> _createdObjects;
        private GameObject _busGo;
        private BusController _busController;
        private BusDoorController _doorController;
        private BusOccupancyDynamics _occupancyDynamics;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();

            _busGo = new GameObject("TestBus");
            _createdObjects.Add(_busGo);

            _busGo.AddComponent<BoxCollider>();
            _busGo.AddComponent<Rigidbody>();
            _busController = _busGo.AddComponent<BusController>();
            _busController.InputReader = _busGo.AddComponent<BusInputReader>();
            _doorController = _busGo.AddComponent<BusDoorController>();
            _doorController.DoorTransitionDuration = 0f;
            _occupancyDynamics = _busGo.AddComponent<BusOccupancyDynamics>();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private GameObject CreateGameObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        [Test]
        public void ShiftSessionController_InitializesCoreSubsystems()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();

            session.Initialize(null, seed: 100, initialReputation: 60.0);

            Assert.That(session.Clock, Is.Not.Null);
            Assert.That(session.Clock.State, Is.EqualTo(ShiftClockState.NotStarted));
            Assert.That(session.Clock.CurrentGameTime.Hours, Is.EqualTo(9));

            Assert.That(session.Passengers, Is.Not.Null);
            Assert.That(session.Passengers.TotalGenerated, Is.GreaterThan(0));
            Assert.That(session.Passengers.Objective, Is.GreaterThan(0));
            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(0));

            Assert.That(session.Route, Is.Not.Null);
            Assert.That(session.Route.StopCount, Is.EqualTo(22));

            Assert.That(session.Incidents, Is.Not.Null);
            Assert.That(session.Incidents.Count, Is.EqualTo(0));

            Assert.That(session.CurrentReputation, Is.EqualTo(60.0));
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(session.IsShiftFinished, Is.False);
            Assert.That(session.CurrentStopIndex, Is.EqualTo(-1));
        }

        [Test]
        public void ShiftSessionController_StartShift_TransitionsClockToRunning()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);

            bool startedEventFired = false;
            session.OnShiftStarted += snapshot => startedEventFired = true;

            session.StartShift();

            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(session.Clock.State, Is.EqualTo(ShiftClockState.Running));
            Assert.That(startedEventFired, Is.True);
        }

        [Test]
        public void StopZoneTrigger_ConfiguresAndEvaluatesCurbDistance()
        {
            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = new Vector3(0f, 0f, 10f);

            var zoneGo = CreateGameObject("StopZone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, curbTolerance: 2.0f);

            Assert.That(trigger.StopIndex, Is.EqualTo(0));
            Assert.That(trigger.StopId, Is.EqualTo("LC-01"));
            Assert.That(trigger.StopName, Is.EqualTo("Cánovas"));
            Assert.That(trigger.CurbMarker, Is.EqualTo(curbGo.transform));

            // A 1 metro de distancia en Z -> Cumple tolerancia (<= 2.0m)
            bool near = trigger.EvaluateNearCurb(new Vector3(0f, 0f, 11f));
            Assert.That(near, Is.True);

            // A 3 metros de distancia en Z -> No cumple tolerancia
            bool far = trigger.EvaluateNearCurb(new Vector3(0f, 0f, 13f));
            Assert.That(far, Is.False);
        }

        [Test]
        public void StopZoneTrigger_WithLongCurbCollider_EvaluatesNearCurbAlongEntireStopLength()
        {
            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = new Vector3(0f, 0f, 10f);
            var curbCol = curbGo.AddComponent<BoxCollider>();
            curbCol.size = new Vector3(18f, 0.3f, 0.6f);

            var zoneGo = CreateGameObject("StopZone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, curbTolerance: 2.0f, curbCol);

            // Borde de la acera más cercano está en Z = 9.7m (10 - 0.3)
            // A 1.0m del bordillo en Z (Z = 8.7m):
            // 1. Inicio de la parada (X = -8m): debe ser TRUE
            Assert.That(trigger.EvaluateNearCurb(new Vector3(-8f, 0f, 8.7f)), Is.True);

            // 2. Centro de la parada (X = 0m): debe ser TRUE
            Assert.That(trigger.EvaluateNearCurb(new Vector3(0f, 0f, 8.7f)), Is.True);

            // 3. Final de la parada (X = +8m): debe ser TRUE
            Assert.That(trigger.EvaluateNearCurb(new Vector3(8f, 0f, 8.7f)), Is.True);

            // 4. Lejos lateralmente de la acera (Z = 5.0m, a 4.7m del bordillo): debe ser FALSE
            Assert.That(trigger.EvaluateNearCurb(new Vector3(0f, 0f, 5.0f)), Is.False);
        }

        [Test]
        public void StopZoneTrigger_EvaluateWithBusTransform_MeasuresFromRightEdge()
        {
            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = new Vector3(0f, 0f, 10f);
            var curbCol = curbGo.AddComponent<BoxCollider>();
            curbCol.size = new Vector3(18f, 0.3f, 0.6f);

            var zoneGo = CreateGameObject("StopZone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, curbTolerance: 2.0f, curbCol, busWidth: 2.5f);

            // Autobús orientado hacia +X (rotation = Euler(0, 90, 0)) -> forward = +X, right = -Z
            _busGo.transform.position = new Vector3(5f, 0f, 11.5f);
            _busGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            // Lateral derecho apunta a -Z: 11.5 - (2.5 * 0.5) = 10.25m
            // Superficie de la acera está entre Z = 9.7 y 10.3
            // Distancia del lateral derecho a la acera es prácticamente 0 -> debe ser TRUE
            Assert.That(trigger.EvaluateNearCurb(_busGo.transform), Is.True);
        }

        [Test]
        public void ShiftSessionController_StopVisitGood_WhenBusStoppedNearCurbAndDoorsOpened()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = new Vector3(0f, 0f, 10f);
            var curbCol = curbGo.AddComponent<BoxCollider>();
            curbCol.size = new Vector3(18f, 0.3f, 0.6f);

            var zoneGo = CreateGameObject("StopZone");
            var zoneCol = zoneGo.AddComponent<BoxCollider>();
            zoneCol.size = new Vector3(18f, 4f, 6f);
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, curbTolerance: 2.0f, curbCol, busWidth: 2.5f);
            session.RegisterStopTrigger(trigger);

            // Bus detenido en X = -6m (hacia el inicio de la parada de 18m), bien arrimado a la acera
            _busGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            _busGo.transform.position = new Vector3(-6f, 0f, 11.5f); // lateral derecho en Z = 10.25m

            trigger.SimulateEnter(_busController);

            // Abrir puertas para intercambiar pasajeros
            _doorController.OpenDoors();
            Assert.That(_doorController.AreDoorsOpen, Is.True);

            // Cerrar puertas antes de salir
            _doorController.CloseDoors();
            Assert.That(_doorController.AreDoorsOpen, Is.False);

            StopVisitResult receivedResult = default;
            session.OnStopVisitCompleted += r => receivedResult = r;

            trigger.SimulateExit(_busController);

            Assert.That(receivedResult.Verdicts.HasFlag(StopVerdicts.Good), Is.True, "La parada debió ser calificada como Good");
            Assert.That(receivedResult.Verdicts.HasFlag(StopVerdicts.Mispositioned), Is.False, "La parada NO debió ser calificada como Mispositioned");
            Assert.That(session.Incidents.Tally.MispositionedStops, Is.EqualTo(0));
        }

        [Test]
        public void ShiftSessionController_BusEntersAndExitsStop_EvaluatesStopCycle()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;

            var zoneGo = CreateGameObject("Zone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger);

            // 1. Entrada a parada
            trigger.SimulateEnter(_busController);
            Assert.That(session.CurrentStopIndex, Is.EqualTo(0));
            Assert.That(session.ActiveStopTrigger, Is.EqualTo(trigger));
            Assert.That(session.StopEvaluation.IsTracking, Is.True);

            // 2. Permanencia detenido junto a la acera
            trigger.SimulateStay(_busController, nearCurb: true);

            // 3. Salida de parada
            StopVisitResult receivedResult = default;
            session.OnStopVisitCompleted += r => receivedResult = r;

            trigger.SimulateExit(_busController);

            Assert.That(session.CurrentStopIndex, Is.EqualTo(-1));
            Assert.That(session.ActiveStopTrigger, Is.Null);
            Assert.That(session.StopEvaluation.IsTracking, Is.False);
            Assert.That(receivedResult.StopIndex, Is.EqualTo(0));
        }

        [Test]
        public void ShiftSessionController_DoorsOpenInStop_ExchangesPassengersAndUpdatesDynamics()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;

            var zoneGo = CreateGameObject("Zone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger);

            int waitingBefore = session.Passengers.WaitingCountAt(0);
            Assert.That(waitingBefore, Is.GreaterThan(0));

            // Bus entra en la parada
            trigger.SimulateEnter(_busController);
            trigger.SimulateStay(_busController, nearCurb: true);

            int boardedCount = 0;
            session.OnPassengersBoarded += (idx, res) => boardedCount = res.BoardedCount;

            // Abrir puertas mediante DoorController y procesar intercambio en lote
            _doorController.OpenDoors();
            session.ProcessPassengerExchange();

            Assert.That(_doorController.AreDoorsOpen, Is.True);
            Assert.That(boardedCount, Is.GreaterThan(0));
            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(boardedCount));
            Assert.That(_occupancyDynamics.CurrentPassengerCount, Is.EqualTo(boardedCount));
            Assert.That(_occupancyDynamics.CurrentMass, Is.GreaterThan(9000f));
            Assert.That(session.Passengers.WaitingCountAt(0), Is.EqualTo(0));
        }

        [Test]
        public void ShiftSessionController_DoorsOpenOutsideStop_RecordsMispositionedIncident()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetDoorController(_doorController);

            Assert.That(session.CurrentStopIndex, Is.EqualTo(-1));
            Assert.That(session.Incidents.Count, Is.EqualTo(0));

            // Abrir puertas en plena marcha fuera de parada
            _doorController.OpenDoors();

            Assert.That(session.Incidents.Count, Is.EqualTo(1));
            Assert.That(session.Incidents.Tally.MispositionedStops, Is.EqualTo(1));
        }

        [Test]
        public void ShiftSessionController_ClockAdvanceToEnd_FinishesShiftAndEvaluatesReputation()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.StartShift();

            ReputationEvaluation receivedEvaluation = default;
            session.OnShiftFinished += eval => receivedEvaluation = eval;

            // Avanzar el reloj el equivalente completo de la jornada según el ritmo configurado
            double fullShiftRealSeconds = session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond;
            session.Clock.Advance(fullShiftRealSeconds);

            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.Clock.State, Is.EqualTo(ShiftClockState.Finished));
            Assert.That(receivedEvaluation.PreviousReputation, Is.EqualTo(50.0));
            Assert.That(session.FinalEvaluation, Is.Not.Null);
            Assert.That(session.CurrentReputation, Is.EqualTo(session.FinalEvaluation.NewReputation));
        }

        [Test]
        public void ShiftSessionController_AbandonShift_AppliesPenalty()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);

            session.AbandonShift();

            // Penalización por abandono por defecto es 5.0 -> 50.0 - 5.0 = 45.0
            Assert.That(session.CurrentReputation, Is.EqualTo(45.0));
        }

        [Test]
        public void CameraFollow_FollowsTargetPositionAndRotation()
        {
            var targetGo = CreateGameObject("TargetBus");
            targetGo.transform.position = new Vector3(10f, 0f, 20f);
            targetGo.transform.rotation = Quaternion.identity;

            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();
            follow.Target = targetGo.transform;
            follow.Offset = new Vector3(0f, 4.5f, -9f);

            follow.SnapToTarget();

            Vector3 expectedPos = targetGo.transform.position + new Vector3(0f, 4.5f, -9f);
            Assert.That(camGo.transform.position.x, Is.EqualTo(expectedPos.x).Within(0.01f));
            Assert.That(camGo.transform.position.y, Is.EqualTo(expectedPos.y).Within(0.01f));
            Assert.That(camGo.transform.position.z, Is.EqualTo(expectedPos.z).Within(0.01f));

            // Tras mover el objetivo, UpdateTransform interpola hacia la nueva posición
            targetGo.transform.position = new Vector3(20f, 0f, 20f);
            follow.UpdateTransform(0.5f);

            Assert.That(camGo.transform.position.x, Is.GreaterThan(10f));
        }

        [Test]
        public void CameraFollow_WhenMenuOpen_IgnoresOrbitAndZoom()
        {
            var targetGo = CreateGameObject("TargetBus");
            targetGo.transform.position = Vector3.zero;

            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();
            follow.Target = targetGo.transform;
            follow.SnapToTarget();

            Assert.That(follow.IsMenuOpen, Is.False);
            Assert.That(follow.IsInMenu, Is.False);

            // Al abrir el menú
            follow.IsMenuOpen = true;

            Assert.That(follow.IsMenuOpen, Is.True);
            Assert.That(follow.IsInMenu, Is.True);
            Assert.That(follow.IsRecentering, Is.True);
        }

        [Test]
        public void CameraFollow_RecenterSmooth_ApproximatesYawPitchDistanceWithUnscaledDeltaTime()
        {
            var targetGo = CreateGameObject("TargetBus");
            targetGo.transform.position = Vector3.zero;
            targetGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();
            follow.Target = targetGo.transform;
            follow.SnapToTarget();

            float initialDefaultYaw = follow.DefaultYaw;
            float initialDefaultPitch = follow.DefaultPitch;
            float initialDefaultDist = follow.DefaultDistance;

            // Desviamos arbitrariamente la rotación orbital y zoom
            follow.SetOrbit(yaw: 180f, pitch: 50f, distance: 18f);

            Assert.That(follow.Yaw, Is.EqualTo(180f));
            Assert.That(follow.Pitch, Is.EqualTo(50f));
            Assert.That(follow.CurrentDistance, Is.EqualTo(18f));

            // Activamos recentrado suave de 1 segundo
            follow.RecenterSmooth(1.0f);
            Assert.That(follow.IsRecentering, Is.True);

            // Simulamos un primer paso de tiempo desacoplado (unscaledDeltaTime = 0.2s)
            follow.UpdateRecenter(0.2f);

            // Debe aproximarse al Yaw trasero (90° del vehículo), al Pitch inicial y a la distancia inicial
            float deltaAngleAfterStep = Mathf.Abs(Mathf.DeltaAngle(follow.Yaw, 90f));
            Assert.That(deltaAngleAfterStep, Is.LessThan(90f), "El Yaw debe haberse acercado a 90°");
            Assert.That(follow.Pitch, Is.LessThan(50f), "El Pitch debe haber descendido hacia DefaultPitch");
            Assert.That(follow.CurrentDistance, Is.LessThan(18f), "La distancia debe haber disminuido hacia DefaultDistance");

            // Simulamos los pasos restantes hasta completar el recentrado
            for (int i = 0; i < 20; i++)
            {
                follow.UpdateRecenter(0.2f);
            }

            Assert.That(follow.IsRecentering, Is.False, "El recentrado debe haber concluido");
            Assert.That(follow.Yaw, Is.EqualTo(90f).Within(0.1f));
            Assert.That(follow.Pitch, Is.EqualTo(initialDefaultPitch).Within(0.1f));
            Assert.That(follow.CurrentDistance, Is.EqualTo(initialDefaultDist).Within(0.05f));
        }

        [Test]
        public void PauseMenuController_PauseAndResume_NotifiesCameraFollowMenuState()
        {
            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();

            var pauseGo = CreateGameObject("TestPause");
            var pauseController = pauseGo.AddComponent<PauseMenuController>();
            var panel = CreateGameObject("PausePanel");
            panel.SetActive(false);

            pauseController.SetReferences(
                sessionController: null,
                pausePanel: panel,
                resumeButton: null,
                restartButton: null,
                abandonButton: null,
                summaryUI: null,
                startPromptUI: null,
                cameraFollow: follow);

            Assert.That(follow.IsMenuOpen, Is.False);

            // Pausar juego
            pauseController.Pause();

            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(follow.IsMenuOpen, Is.True);
            Assert.That(follow.IsRecentering, Is.True);

            // Reanudar juego
            pauseController.Resume();

            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(follow.IsMenuOpen, Is.False);
        }

        [Test]
        public void StartShiftPromptUI_CountdownGo_ClearsCameraFollowMenuState()
        {
            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();

            var promptGo = CreateGameObject("TestPrompt");
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();
            var countdownPanel = CreateGameObject("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();

            promptUI.SetReferences(
                sessionController: null,
                promptPanel: null,
                promptText: null,
                startButton: null,
                cameraFollow: follow,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownGroup);

            promptUI.BeginCountdownForTest();
            Assert.That(follow.IsMenuOpen, Is.True);
            Assert.That(promptUI.HasStarted, Is.False);

            for (int i = 0; i < 41; i++)
            {
                promptUI.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(follow.IsMenuOpen, Is.False);
        }

        [Test]
        public void ShiftSummaryUI_ShowSummary_NotifiesCameraFollowMenuState()
        {
            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();

            var summaryGo = CreateGameObject("TestSummary");
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();
            var panel = CreateGameObject("SummaryPanel");

            summaryUI.SetReferences(
                sessionController: null,
                summaryPanel: panel,
                titleText: null,
                passengersText: null,
                incidentsText: null,
                reputationText: null,
                continueButton: null,
                cameraFollow: follow);

            Assert.That(follow.IsMenuOpen, Is.False);

            summaryUI.ShowSummary(default, default, default);

            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(follow.IsMenuOpen, Is.True);
            Assert.That(follow.IsRecentering, Is.True);
        }

        [Test]
        public void StopZoneTrigger_ExitGrace_QuickExitAndReentry_KeepsStopVisitActive()
        {
            var triggerGo = CreateGameObject("TestStopZone");
            var trigger = triggerGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(
                stopIndex: 0,
                stopId: "LC-01",
                stopName: "Cánovas",
                exitGraceSeconds: 2.0f,
                immediateExitSpeedKmh: 15.0f);

            bool enteredFired = false;
            bool exitedFired = false;
            trigger.OnBusEntered += (tr, bus) => enteredFired = true;
            trigger.OnBusExited += (tr, bus) => exitedFired = true;

            // 1. Autobús entra en la zona de parada
            trigger.SimulateEnter(_busController);

            Assert.That(enteredFired, Is.True);
            Assert.That(trigger.IsBusInside, Is.True);
            Assert.That(trigger.IsExitPending, Is.False);
            Assert.That(exitedFired, Is.False);

            // 2. Pérdida momentánea de contacto (maniobra de aproximación / recolocación)
            trigger.SimulateStartExitGrace(_busController);

            Assert.That(trigger.IsBusInside, Is.True, "La parada sigue activa durante el periodo de gracia");
            Assert.That(trigger.IsExitPending, Is.True, "El periodo de gracia de salida debe estar pendiente");
            Assert.That(exitedFired, Is.False, "NO debe disparar OnBusExited prematuramente");

            // 3. Pasa 1 segundo (aún dentro de los 2 segundos de gracia)
            trigger.UpdateExitGrace(1.0f);

            Assert.That(trigger.IsBusInside, Is.True);
            Assert.That(trigger.IsExitPending, Is.True);
            Assert.That(exitedFired, Is.False);

            // 4. El autobús vuelve a hacer contacto (reentrada antes de que expire la gracia)
            trigger.SimulateEnter(_busController);

            Assert.That(trigger.IsBusInside, Is.True);
            Assert.That(trigger.IsExitPending, Is.False, "La reentrada debe cancelar la gracia pendiente");
            Assert.That(exitedFired, Is.False, "La visita nunca debió darse por finalizada");

            // 5. Salida definitiva: se inicia la gracia y se agota el tiempo restante
            trigger.SimulateStartExitGrace(_busController);
            trigger.UpdateExitGrace(2.5f);

            Assert.That(trigger.IsExitPending, Is.False);
            Assert.That(trigger.IsBusInside, Is.False);
            Assert.That(exitedFired, Is.True, "Tras expirar la gracia completa, debe confirmarse la salida");
        }

        [Test]
        public void StopZoneTrigger_ExitGrace_SpeedingAway_ConfirmsImmediateExit()
        {
            var triggerGo = CreateGameObject("TestStopZone");
            var trigger = triggerGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(
                stopIndex: 0,
                stopId: "LC-01",
                stopName: "Cánovas",
                exitGraceSeconds: 2.0f,
                immediateExitSpeedKmh: 15.0f);

            bool exitedFired = false;
            trigger.OnBusExited += (tr, bus) => exitedFired = true;

            trigger.SimulateEnter(_busController);
            trigger.SimulateStartExitGrace(_busController);

            Assert.That(trigger.IsExitPending, Is.True);
            Assert.That(exitedFired, Is.False);

            // Si el autobús acelera alejándose a 20 km/h (> 15 km/h), confirmamos salida de inmediato
            _busController.Rigidbody.linearVelocity = _busController.transform.forward * (20f / 3.6f);
            trigger.UpdateExitGrace(0.05f);

            Assert.That(trigger.IsExitPending, Is.False);
            Assert.That(trigger.IsBusInside, Is.False);
            Assert.That(exitedFired, Is.True);
        }

        [Test]
        public void StopEvaluationService_StoppedOrDoorsOpened_NeverMarksStopAsSkipped()
        {
            var tuning = CampusBusDriver.Core.Tuning.StopTuning.Default;
            var service = new CampusBusDriver.Core.Stops.StopEvaluationService(tuning);

            // Caso A: El autobús registró velocidad de parada (< 2.0 km/h) pero no abrió puertas
            service.EnterStop(0, waitingPassengers: true, passengersForStop: false);
            service.UpdateInsideZone(speedKmh: 1.5, nearCurb: true, doorsOpen: false, passengersAlighting: false);
            var resultA = service.ExitStop();

            Assert.That(resultA.Has(CampusBusDriver.Core.Stops.StopVerdicts.Skipped), Is.False,
                "No debe marcarse como Skipped si registró velocidad de parada (< 2.0 km/h)");

            // Caso B: El autobús abrió puertas en zona aunque no cumpliera el umbral de detención estricto
            service.EnterStop(1, waitingPassengers: true, passengersForStop: false);
            service.UpdateInsideZone(speedKmh: 4.0, nearCurb: false, doorsOpen: true, passengersAlighting: false);
            var resultB = service.ExitStop();

            Assert.That(resultB.Has(CampusBusDriver.Core.Stops.StopVerdicts.Skipped), Is.False,
                "No debe marcarse como Skipped si abrió puertas durante la visita");
        }

        [Test]
        public void CameraFollow_CancelsRecenter_WhenMenuClosedOrViaCancelRecenter()
        {
            var targetGo = CreateGameObject("TargetBus");
            var camGo = CreateGameObject("TestCamera");
            var follow = camGo.AddComponent<CameraFollow>();
            follow.Target = targetGo.transform;
            follow.SnapToTarget();

            follow.RecenterSmooth(1.0f);
            Assert.That(follow.IsRecentering, Is.True);

            // Cancelar recentrado explícitamente
            follow.CancelRecenter();
            Assert.That(follow.IsRecentering, Is.False);

            // Al cerrar menú con IsMenuOpen = false
            follow.IsMenuOpen = true;
            Assert.That(follow.IsRecentering, Is.True);

            follow.IsMenuOpen = false;
            Assert.That(follow.IsRecentering, Is.False, "Cerrar el menú debe cancelar inmediatamente el recentrado");
        }

        [Test]
        public void ShiftSessionController_MovingBus_DoesNotExchangePassengers()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;

            var zoneGo = CreateGameObject("Zone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger);

            int initialWaiting = session.Passengers.WaitingCountAt(0);
            Assert.That(initialWaiting, Is.GreaterThan(0));

            // Bus en marcha dentro de la zona (> 1.0 km/h)
            _busController.Rigidbody.linearVelocity = _busController.transform.forward * (10f / 3.6f);
            Assert.That(_busController.CurrentSpeedKmh, Is.GreaterThan(1.0f));

            trigger.SimulateEnter(_busController);
            _doorController.OpenDoors();

            Assert.That(session.CanExchangePassengers, Is.False, "No debe permitir intercambio con el bus en marcha");

            // Intentar intercambio en lote y paso temporal en Update
            session.ProcessPassengerExchange();
            session.UpdatePassengerExchange(2.0f);

            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(0), "Ningún pasajero debe embarcar con el autobús en marcha");
            Assert.That(session.Passengers.WaitingCountAt(0), Is.EqualTo(initialWaiting));
        }

        [Test]
        public void ShiftSessionController_StoppedBus_ExchangesPassengersGranularlyWithTimers()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;

            var zoneGo = CreateGameObject("Zone");
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger);

            // Bus completamente detenido en parada (0 km/h)
            _busController.Rigidbody.linearVelocity = Vector3.zero;
            Assert.That(_busController.CurrentSpeedKmh, Is.LessThanOrEqualTo(1.0f));

            trigger.SimulateEnter(_busController);
            _doorController.OpenDoors();

            Assert.That(session.CanExchangePassengers, Is.True);

            int waitingStart = session.Passengers.WaitingCountAt(0);
            Assert.That(waitingStart, Is.GreaterThan(0));

            // Paso de 0.2s (menor que el intervalo de subida)
            session.UpdatePassengerExchange(0.2f);
            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(0), "No debe haber subido aún con t < intervalo");

            // Paso adicional de 0.35s (acumulado 0.55s >= intervalo de subida)
            session.UpdatePassengerExchange(0.35f);
            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(1), "Debe haber subido exactamente 1 pasajero");
            Assert.That(session.Passengers.WaitingCountAt(0), Is.EqualTo(waitingStart - 1));
        }

        [Test]
        public void ShiftSession_InitialLC01Departure_DoesNotEndShiftEarly()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;
            var zoneGo = CreateGameObject("Zone_0");
            zoneGo.AddComponent<BoxCollider>();
            var trigger0 = zoneGo.AddComponent<StopZoneTrigger>();
            trigger0.Configure(0, "LC-01", "Plaza de América", curbGo.transform, 2.0f);
            session.RegisterStopTrigger(trigger0);

            session.StartShift();
            _busController.Rigidbody.linearVelocity = Vector3.zero;

            trigger0.SimulateEnter(_busController);
            _doorController.OpenDoors();
            session.ProcessPassengerExchange();
            _doorController.CloseDoors();
            trigger0.SimulateExit(_busController);

            Assert.That(session.IsReturnLegActive, Is.False);
            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(session.IsShiftFinished, Is.False);
            Assert.That(session.Clock.State, Is.EqualTo(ShiftClockState.Running));
        }

        [Test]
        public void ShiftSession_CompletingReturnAtLC01_EndsShiftEarlyWithoutBoardingAndAwardsTimeBonus()
        {
            var sessionGo = CreateGameObject("TestSession");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;
            var triggers = new StopZoneTrigger[session.Route.StopCount];
            for (int i = 0; i < session.Route.StopCount; i++)
            {
                var zoneGo = CreateGameObject($"Zone_{i}");
                zoneGo.AddComponent<BoxCollider>();
                var trigger = zoneGo.AddComponent<StopZoneTrigger>();
                var stop = session.Route.Stops[i];
                trigger.Configure(i, stop.Id, stop.DisplayName, curbGo.transform, 2.0f);
                session.RegisterStopTrigger(trigger);
                triggers[i] = trigger;
            }

            session.StartShift();
            _busController.Rigidbody.linearVelocity = Vector3.zero;

            // Recorrido por paradas 0..21 para alcanzar el objetivo y activar la vuelta sin vaciar LC-01 al inicio.
            int initialWaitingAtLC01 = session.Passengers.WaitingCountAt(0);
            Assert.That(initialWaitingAtLC01, Is.GreaterThan(0));

            triggers[0].SimulateEnter(_busController);
            triggers[0].SimulateExit(_busController);

            for (int i = 1; i < triggers.Length; i++)
            {
                triggers[i].SimulateEnter(_busController);
                _doorController.OpenDoors();
                session.ProcessPassengerExchange();
                _doorController.CloseDoors();
                triggers[i].SimulateExit(_busController);
            }

            Assert.That(session.IsReturnLegActive, Is.True);
            Assert.That(session.Passengers.IsObjectiveMet, Is.True);
            Assert.That(session.IsShiftFinished, Is.False);

            // Cierre de vuelta en cabecera LC-01: baja a todos los restantes, no embarca a los que esperan y termina anticipadamente.
            triggers[0].SimulateEnter(_busController);
            _doorController.OpenDoors();
            session.ProcessPassengerExchange();
            session.UpdatePassengerExchange(1.1f);

            Assert.That(session.Passengers.OnBoardCount, Is.EqualTo(0));
            Assert.That(session.Passengers.WaitingCountAt(0), Is.EqualTo(initialWaitingAtLC01));
            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.Clock.State, Is.EqualTo(ShiftClockState.Finished));
            Assert.That(session.Clock.RemainingGameMinutes, Is.GreaterThan(0.0));
            Assert.That(session.FinalEvaluation.TimeBonusComponent, Is.GreaterThan(0.0));
            Assert.That(session.FinalEvaluation.TimeBonusComponent, Is.LessThanOrEqualTo(3.0));
        }

        [Test]
        public void ShiftSession_ExposesLivePassengersRemainingStopsAndReputationDelta()
        {
            var sessionGo = CreateGameObject("TestSession_LiveMetrics");
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.Initialize(null, 42, 50.0);
            session.SetBusController(_busController);
            session.SetDoorController(_doorController);
            session.SetOccupancyDynamics(_occupancyDynamics);

            var curbGo = CreateGameObject("Curb");
            curbGo.transform.position = Vector3.zero;
            var triggers = new StopZoneTrigger[session.Route.StopCount];
            for (int i = 0; i < session.Route.StopCount; i++)
            {
                var zoneGo = CreateGameObject($"Zone_{i}");
                zoneGo.AddComponent<BoxCollider>();
                var trigger = zoneGo.AddComponent<StopZoneTrigger>();
                var stop = session.Route.Stops[i];
                trigger.Configure(i, stop.Id, stop.DisplayName, curbGo.transform, 2.0f);
                session.RegisterStopTrigger(trigger);
                triggers[i] = trigger;
            }

            session.StartShift();
            _busController.Rigidbody.linearVelocity = Vector3.zero;

            int totalStops = session.TotalRouteStopsCount;
            Assert.That(totalStops, Is.EqualTo(session.Route.StopCount));
            Assert.That(session.PassengerObjective, Is.EqualTo(session.Passengers.Objective));
            Assert.That(session.PassengerObjective, Is.GreaterThan(0));
            Assert.That(session.TotalPassengersTransported, Is.EqualTo(0));
            Assert.That(session.RemainingStopsCount, Is.EqualTo(totalStops));

            double initialDelta = session.LiveReputationDelta;
            Assert.That(initialDelta, Is.EqualTo(session.ActiveDailyEvent.ReputationDelta).Within(0.001));

            // Colisión en ruta -> LiveReputationDelta cae inmediatamente
            session.RecordCollision("Test live delta drop");
            double deltaAfterCollision = session.LiveReputationDelta;
            Assert.That(deltaAfterCollision, Is.LessThan(initialDelta));

            // Ida: recorrer paradas 0..20 (deja 2 paradas restantes antes de la última parada de ida y vuelta LC-01)
            triggers[0].SimulateEnter(_busController);
            triggers[0].SimulateExit(_busController);
            for (int i = 1; i < triggers.Length - 1; i++)
            {
                triggers[i].SimulateEnter(_busController);
                _doorController.OpenDoors();
                session.ProcessPassengerExchange();
                _doorController.CloseDoors();
                triggers[i].SimulateExit(_busController);
            }

            Assert.That(session.TotalPassengersTransported, Is.EqualTo(session.Passengers.TotalTransported));
            Assert.That(session.TotalPassengersTransported, Is.GreaterThan(0));
            Assert.That(session.IsReturnLegActive, Is.True);
            Assert.That(session.RemainingStopsCount, Is.EqualTo(2));

            // Última parada de ida -> activa la vuelta hacia LC-01 (RemainingStopsCount == 1)
            int lastIndex = triggers.Length - 1;
            triggers[lastIndex].SimulateEnter(_busController);
            _doorController.OpenDoors();
            session.ProcessPassengerExchange();
            _doorController.CloseDoors();
            triggers[lastIndex].SimulateExit(_busController);

            Assert.That(session.IsReturnLegActive, Is.True);
            Assert.That(session.RemainingStopsCount, Is.EqualTo(1));

            // Cierre en cabecera LC-01 -> RemainingStopsCount == 0 y bonus positivo aplicado al LiveReputationDelta
            triggers[0].SimulateEnter(_busController);
            _doorController.OpenDoors();
            session.ProcessPassengerExchange();
            session.UpdatePassengerExchange(1.1f);

            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.RemainingStopsCount, Is.EqualTo(0));
            Assert.That(session.LiveReputationDelta, Is.GreaterThan(deltaAfterCollision));
        }
    }
}
