using System;
using System.Collections.Generic;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Passengers;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica la superficie cooperativa de mundo: trigger de parada multi-autobus, reaplicado de
    /// asignaciones del rig, sesion cooperativa (objetivo, pasajeros, oleadas, culling dual y tiempo
    /// extra) y atribucion de atropellos/claxon a P2. No carga escenas ni usa categorias lentas.
    /// </summary>
    [TestFixture]
    public sealed class CoopSessionAndWorldRuntimeTests
    {
        private InputTestFixture _inputFixture;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Gamepad> _createdGamepads = new List<Gamepad>();
        private CoopRuntimeRig _rig;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();

            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_rig != null)
            {
                DetachRigDeviceChange(_rig);

                if (_rig.Player2Camera != null)
                {
                    _rig.Player2Camera.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Camera.gameObject);
                }

                if (_rig.Player2Bus != null)
                {
                    _rig.Player2Bus.gameObject.SetActive(false);
                    Object.DestroyImmediate(_rig.Player2Bus.gameObject);
                }

                _rig = null;
            }

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = _createdGamepads.Count - 1; i >= 0; i--)
            {
                if (_createdGamepads[i] != null && _createdGamepads[i].added)
                {
                    InputSystem.RemoveDevice(_createdGamepads[i]);
                }
            }
            _createdGamepads.Clear();

            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            _inputFixture.TearDown();
        }

        private static void DetachRigDeviceChange(CoopRuntimeRig rig)
        {
            MethodInfo handler = typeof(CoopRuntimeRig).GetMethod(
                "HandleInputDeviceChange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (handler == null)
            {
                return;
            }

            var action = (Action<InputDevice, InputDeviceChange>)Delegate.CreateDelegate(
                typeof(Action<InputDevice, InputDeviceChange>),
                rig,
                handler,
                throwOnBindFailure: false);
            if (action != null)
            {
                InputSystem.onDeviceChange -= action;
            }
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            _createdGamepads.Add(gamepad);
            return gamepad;
        }

        private GameObject CreateGo(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private BusController CreateBareBus(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            go.AddComponent<BoxCollider>();
            go.AddComponent<Rigidbody>();
            return go.AddComponent<BusController>();
        }

        private ShiftSessionController CreateCoopSession(
            out CoopRuntimeRig rig,
            out List<Gamepad> pads,
            int gamepadCount = 2)
        {
            var busGo = new GameObject("Bus_P1_CoopWorld");
            _createdObjects.Add(busGo);
            busGo.AddComponent<BoxCollider>();
            busGo.AddComponent<Rigidbody>();

            var input = busGo.AddComponent<BusInputReader>();
            input.ReadHardwareInput = false;
            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();
            var collision = busGo.AddComponent<BusCollisionMonitor>();
            var cosmetics = busGo.AddComponent<BusCosmeticsVisualizer>();
            bus.InputReader = input;
            door.SetBusController(bus);
            door.SetInputReader(input);
            occupancy.SetBusController(bus);

            var cameraGo = new GameObject("Main Camera CoopWorld");
            _createdObjects.Add(cameraGo);
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            var sessionGo = new GameObject("Session_CoopWorld");
            _createdObjects.Add(sessionGo);
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            session.Initialize(seed: 42, dailyEventId: "NONE");

            pads = new List<Gamepad>(gamepadCount);
            for (int i = 0; i < gamepadCount; i++)
            {
                pads.Add(AddGamepad("Pad_CoopWorld_" + i));
            }

            var rigGo = new GameObject("CoopRuntimeRig_CoopWorld");
            _createdObjects.Add(rigGo);
            rig = rigGo.AddComponent<CoopRuntimeRig>();
            _rig = rig;
            List<Gamepad> padsForProvider = pads;
            bool coop = rig.InitializeForSession(session, SessionPlayMode.Cooperative, () => padsForProvider);
            Assert.That(coop, Is.True, "El rig debe activar el modo cooperativo con mandos disponibles.");

            session.ActivateCooperativeModeForTest(rig);
            return session;
        }

        private static void AdvancePrimaryCycle(ICoopBusRouteProgress progress)
        {
            Assert.That(progress, Is.Not.Null);
            for (int i = 0; i < progress.StopCount; i++)
            {
                int next = (progress.LastVisitedStopIndex + 1) % progress.StopCount;
                progress.AdvanceToStop(next);
            }
        }

        // ------------------------------------------------------------------
        // StopZoneTrigger multi-autobus
        // ------------------------------------------------------------------

        [Test]
        public void StopZoneTrigger_TracksTwoBusesIndependently_AndRaisesPerBusEvents()
        {
            var zoneGo = new GameObject("StopZone_MultiBus");
            _createdObjects.Add(zoneGo);
            zoneGo.AddComponent<BoxCollider>();
            var trigger = zoneGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(3, "LC-04", "Multi", exitGraceSeconds: 2f, immediateExitSpeedKmh: 15f);

            BusController bus1 = CreateBareBus("MultiBus_1");
            BusController bus2 = CreateBareBus("MultiBus_2");

            var entered = new List<BusController>();
            var exited = new List<BusController>();
            trigger.OnBusEntered += (tr, bus) => entered.Add(bus);
            trigger.OnBusExited += (tr, bus) => exited.Add(bus);

            trigger.SimulateEnter(bus1);
            trigger.SimulateEnter(bus2);

            Assert.That(trigger.ActiveBusCount, Is.EqualTo(2));
            Assert.That(trigger.IsBusCurrentlyInside(bus1), Is.True);
            Assert.That(trigger.IsBusCurrentlyInside(bus2), Is.True);
            Assert.That(trigger.CurrentBus, Is.SameAs(bus1), "CurrentBus debe permanecer estable en el primer ocupante.");
            Assert.That(entered, Is.EquivalentTo(new[] { bus1, bus2 }));

            trigger.SimulateStartExitGrace(bus1);
            Assert.That(trigger.IsExitPending, Is.True, "La gracia de salida de bus1 debe quedar pendiente.");
            trigger.SimulateExit(bus1);

            Assert.That(trigger.IsBusCurrentlyInside(bus1), Is.False);
            Assert.That(trigger.IsBusCurrentlyInside(bus2), Is.True, "La salida de bus1 no debe afectar a bus2.");
            Assert.That(trigger.ActiveBusCount, Is.EqualTo(1));
            Assert.That(trigger.CurrentBus, Is.SameAs(bus2));
            Assert.That(exited, Is.EquivalentTo(new[] { bus1 }));

            // Repeticion inversa: reentra bus1 y sale bus2.
            trigger.SimulateEnter(bus1);
            Assert.That(trigger.ActiveBusCount, Is.EqualTo(2));

            trigger.SimulateStartExitGrace(bus2);
            trigger.SimulateExit(bus2);

            Assert.That(trigger.IsBusCurrentlyInside(bus1), Is.True, "La salida de bus2 no debe afectar a bus1.");
            Assert.That(trigger.IsBusCurrentlyInside(bus2), Is.False);
            Assert.That(trigger.ActiveBusCount, Is.EqualTo(1));
            Assert.That(trigger.CurrentBus, Is.SameAs(bus1));
            Assert.That(exited, Is.EquivalentTo(new[] { bus1, bus2 }));
        }

        // ------------------------------------------------------------------
        // CoopRuntimeRig: reaplicado de asignaciones sin respawn
        // ------------------------------------------------------------------

        [Test]
        public void CoopRuntimeRig_ReapplyAssignments_ForwardsP2ToPauseMenu_AndKeepsSamePlayer2Identity()
        {
            var pauseGo = new GameObject("Pause_CoopRigFix");
            _createdObjects.Add(pauseGo);
            var pause = pauseGo.AddComponent<PauseMenuController>();

            ShiftSessionController session = CreateCoopSession(out CoopRuntimeRig rig, out List<Gamepad> pads);

            FieldInfo cameraField = typeof(PauseMenuController).GetField(
                "_secondaryCameraFollow",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo inputField = typeof(PauseMenuController).GetField(
                "_secondaryInputReader",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(cameraField, Is.Not.Null, "Debe existir PauseMenuController._secondaryCameraFollow.");
            Assert.That(inputField, Is.Not.Null, "Debe existir PauseMenuController._secondaryInputReader.");

            Assert.That(cameraField.GetValue(pause), Is.SameAs(rig.Player2Camera),
                "La pausa debe recibir la camara de P2.");
            Assert.That(inputField.GetValue(pause), Is.SameAs(rig.Player2Input),
                "La pausa debe recibir el lector de entrada de P2.");
            Assert.That(pause.IsCoopPauseActive, Is.True);
            Assert.That(rig.Player2Input.HasExplicitAssignment, Is.True);
            Assert.That(rig.Player2Input.PlayerSlot, Is.EqualTo(CoopPlayerSlot.Player2));

            BusController player2Before = rig.Player2Bus;
            BusInputReader player2InputBefore = rig.Player2Input;
            Assert.That(player2Before, Is.Not.Null);

            rig.ReapplyInputAssignments();

            Assert.That(rig.Player2Bus, Is.SameAs(player2Before), "Reapply no debe destruir ni respawnear el autobus de P2.");
            Assert.That(rig.Player2Input, Is.SameAs(player2InputBefore), "Reapply no debe recrear el lector de P2.");
            Assert.That(rig.Player2Input.HasExplicitAssignment, Is.True);
            Assert.That(cameraField.GetValue(pause), Is.SameAs(rig.Player2Camera));

            // Simula la notificacion de cambio de dispositivo del InputSystem sobre el handler privado.
            MethodInfo handler = typeof(CoopRuntimeRig).GetMethod(
                "HandleInputDeviceChange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(handler, Is.Not.Null);
            handler.Invoke(rig, new object[] { pads[0], InputDeviceChange.Added });

            Assert.That(rig.Player2Bus, Is.SameAs(player2Before), "El cambio de dispositivo no debe respawnear el autobus de P2.");
            Assert.That(rig.Player2Input.HasExplicitAssignment, Is.True);
            Assert.That(session.CoopRig, Is.SameAs(rig));
        }

        // ------------------------------------------------------------------
        // ShiftSessionController: objetivo, etiqueta y pasajeros independientes
        // ------------------------------------------------------------------

        [Test]
        public void CooperativeMode_DoublesObjective_AndExposesPerPlayerRemainingStops()
        {
            ShiftSessionController session = CreateCoopSession(out _, out _);

            Assert.That(session.IsCooperativeMode, Is.True);
            Assert.That(session.RemainingStopsDisplayText, Is.EqualTo("P1: 22 | P2: 22"));

            PassengerSpawnPlan expectedWave = PassengerSpawnPlanner.Create(
                session.Route,
                session.GameplayTuning.Passengers,
                session.DaySeed,
                session.ActiveDailyEvent.PassengerDemandMultiplier * session.ActiveScheduleModifiers.PassengerDemandMultiplier,
                outboundEndStopIndex: 12);

            Assert.That(session.PassengerObjective, Is.EqualTo(expectedWave.Objective * 2),
                "El objetivo cooperativo debe ser el doble del plan de la primera oleada.");
            Assert.That(session.GetPlayerRemainingStops(CoopPlayerSlot.Player1), Is.EqualTo(22));
            Assert.That(session.GetPlayerRemainingStops(CoopPlayerSlot.Player2), Is.EqualTo(22));
            Assert.That(session.HasPlayerCompletedPrimaryCycle(CoopPlayerSlot.Player1), Is.False);
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player1), Is.False);
        }

        [Test]
        public void CoopPassengers_OnBoardAndWaitingPerPlayer_DoNotCrossTalk()
        {
            ShiftSessionController session = CreateCoopSession(out _, out _);

            int stopIndex = FindStopWithWaiting(session);
            int waitingBefore = session.GetWaitingCountAt(stopIndex);
            Assert.That(waitingBefore, Is.GreaterThan(0));

            int p1Before = session.GetPlayerOnBoardCount(CoopPlayerSlot.Player1);
            int p2Before = session.GetPlayerOnBoardCount(CoopPlayerSlot.Player2);

            Assert.That(session.CoopPassengers.BoardOne(CoopPlayerSlot.Player1, stopIndex), Is.True);
            Assert.That(session.GetPlayerOnBoardCount(CoopPlayerSlot.Player1), Is.EqualTo(p1Before + 1));
            Assert.That(session.GetPlayerOnBoardCount(CoopPlayerSlot.Player2), Is.EqualTo(p2Before));
            Assert.That(session.GetWaitingCountAt(stopIndex), Is.EqualTo(waitingBefore - 1));

            Assert.That(session.CoopPassengers.BoardOne(CoopPlayerSlot.Player2, stopIndex), Is.True);
            Assert.That(session.GetPlayerOnBoardCount(CoopPlayerSlot.Player1), Is.EqualTo(p1Before + 1),
                "El embarque de P2 no debe incrementar los pasajeros de P1.");
            Assert.That(session.GetPlayerOnBoardCount(CoopPlayerSlot.Player2), Is.EqualTo(p2Before + 1));
            Assert.That(session.GetWaitingCountAt(stopIndex), Is.EqualTo(waitingBefore - 2));
        }

        [Test]
        public void CoopStopWaveReplenish_AfterDrainingStop_ForwardsEventAndUpdatesWaiting()
        {
            ShiftSessionController session = CreateCoopSession(out _, out _);

            int stopIndex = FindStopWithWaiting(session);
            while (session.GetWaitingCountAt(stopIndex) > 0)
            {
                Assert.That(
                    session.CoopPassengers.BoardOne(CoopPlayerSlot.Player1, stopIndex),
                    Is.True,
                    "El drenaje debe poder vaciar la cola activa de la parada.");
            }

            CoopStopReplenishEvent captured = default;
            bool fired = false;
            session.OnCoopStopWaveReplenished += evt =>
            {
                captured = evt;
                fired = true;
            };

            bool replenished = session.CoopPassengers.TryReplenishStopAfterDeparture(stopIndex, allowExtraTimeWave: true);

            Assert.That(replenished, Is.True, "La parada vaciada debe reponer una oleada (reserva o tiempo extra).");
            Assert.That(fired, Is.True, "El evento cooperativo debe llegar por OnCoopStopWaveReplenished.");
            Assert.That(captured.StopIndex, Is.EqualTo(stopIndex));
            Assert.That(captured.AddedCount, Is.GreaterThan(0));
            Assert.That(session.GetWaitingCountAt(stopIndex), Is.EqualTo(captured.NewWaitingCount));
        }

        // ------------------------------------------------------------------
        // Culling dual: parada cerca de P2 y lejos de P1 sigue visible
        // ------------------------------------------------------------------

        [Test]
        public void StopCulling_KeepsStopVisibleNearPlayer2_EvenWhenFarFromPlayer1()
        {
            ShiftSessionController session = CreateCoopSession(out CoopRuntimeRig rig, out _);

            int nearIndex = FindStopWithWaiting(session);
            int farIndex = FindStopWithWaiting(session, exclude: nearIndex);
            Assert.That(farIndex, Is.Not.EqualTo(nearIndex));

            session.BusController.transform.position = Vector3.zero;
            rig.Player2Bus.transform.position = new Vector3(0f, 0f, 400f);

            var nearGo = new GameObject("StopTrigger_NearP2");
            _createdObjects.Add(nearGo);
            nearGo.AddComponent<BoxCollider>();
            var nearTrigger = nearGo.AddComponent<StopZoneTrigger>();
            nearGo.transform.position = new Vector3(0f, 0f, 410f);
            nearTrigger.Configure(nearIndex, "LC-N", "Near");

            var farGo = new GameObject("StopTrigger_FarBoth");
            _createdObjects.Add(farGo);
            farGo.AddComponent<BoxCollider>();
            var farTrigger = farGo.AddComponent<StopZoneTrigger>();
            farGo.transform.position = new Vector3(0f, 0f, -400f);
            farTrigger.Configure(farIndex, "LC-F", "Far");

            var visualizerGo = new GameObject("StopPassengerVisualizer_CoopWorld");
            _createdObjects.Add(visualizerGo);
            var visualizer = visualizerGo.AddComponent<StopPassengerVisualizer>();
            visualizer.SetReferences(session, session.BusController);
            visualizer.InitializeVisuals();

            MethodInfo updateCulling = typeof(StopPassengerVisualizer).GetMethod(
                "UpdateStopCulling",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(updateCulling, Is.Not.Null);
            updateCulling.Invoke(visualizer, null);

            Assert.That(visualizer.GetWaitingVisualCount(nearIndex), Is.GreaterThan(0),
                "Una parada a 10 m de P2 (y a 410 m de P1) debe seguir visible.");
            Assert.That(visualizer.GetWaitingVisualCount(farIndex), Is.EqualTo(0),
                "Una parada a mas de 135 m de ambos autobuses debe quedar oculta.");
        }

        // ------------------------------------------------------------------
        // Tiempo extra: P1 cierra su ciclo, el turno sigue y P1 acumula incidentes
        // ------------------------------------------------------------------

        [Test]
        public void CooperativeExtraTime_Player1CompletesCycle_ShiftStaysActive_AndFinalBreakdownTracksIncidents()
        {
            ShiftSessionController session = CreateCoopSession(out _, out _);
            session.StartShift();
            Assert.That(session.IsShiftActive, Is.True);

            ICoopBusRouteProgress player1 = session.CoopRoute.GetProgress(CoopPlayerSlot.Player1);
            AdvancePrimaryCycle(player1);

            Assert.That(session.HasPlayerCompletedPrimaryCycle(CoopPlayerSlot.Player1), Is.True);
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player1), Is.True,
                "P1 debe quedar en tiempo extra al cerrar su ciclo primario.");
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player2), Is.False);
            Assert.That(session.IsShiftActive, Is.True, "El turno sigue activo mientras P2 no cierre su ciclo.");
            Assert.That(session.RemainingStopsDisplayText, Is.EqualTo("P1: 0 | P2: 22"));

            double stressBefore = session.GetPlayerStress(CoopPlayerSlot.Player1);
            session.RecordCollisionForPlayer(CoopPlayerSlot.Player1, "Colision en tiempo extra");
            session.RecordPedestrianRunOverForBus(session.GetPlayerBus(CoopPlayerSlot.Player1), "Atropello en tiempo extra");

            Assert.That(session.GetPlayerStress(CoopPlayerSlot.Player1), Is.GreaterThan(stressBefore),
                "P1 debe seguir acumulando eventos e incidentes durante su tiempo extra.");
            Assert.That(session.IsShiftActive, Is.True);

            ICoopBusRouteProgress player2 = session.CoopRoute.GetProgress(CoopPlayerSlot.Player2);
            AdvancePrimaryCycle(player2);
            Assert.That(session.HasPlayerCompletedPrimaryCycle(CoopPlayerSlot.Player2), Is.True);

            // Cierre formal del turno (equivalente publico a CompleteCoopPlayerCycle -> CompleteEarly).
            double fullShiftRealSeconds =
                session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond;
            session.Clock.Advance(fullShiftRealSeconds + 1.0);

            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.HasCoopBreakdown, Is.True);

            CoopShiftBreakdown breakdown = session.LastCoopBreakdown;
            Assert.That(breakdown.IsCooperative, Is.True);
            Assert.That(breakdown.Player1.CompletedPrimaryCycle, Is.True);
            Assert.That(breakdown.Player2.CompletedPrimaryCycle, Is.True);
            Assert.That(breakdown.Player1.IncidentsCount, Is.GreaterThanOrEqualTo(2),
                "El desglose de P1 debe recoger colision y atropello registrados en tiempo extra.");
            Assert.That(breakdown.Objective, Is.EqualTo(session.PassengerObjective));
            Assert.That(breakdown.TotalIncidents, Is.GreaterThanOrEqualTo(breakdown.Player1.IncidentsCount));
        }

        // ------------------------------------------------------------------
        // Atropello y oleada de cebra atribuidos a P2
        // ------------------------------------------------------------------

        [Test]
        public void CrosswalkRunOver_AttributesToPlayer2_AndZoneActivationUsesPlayer2Distance()
        {
            ShiftSessionController session = CreateCoopSession(out CoopRuntimeRig rig, out _);
            session.StartShift();

            BusController player2Bus = rig.Player2Bus;
            Assert.That(player2Bus, Is.Not.Null);

            var pedGo = new GameObject("Pedestrian_CoopWorld");
            _createdObjects.Add(pedGo);
            var pedestrian = pedGo.AddComponent<CrossingPedestrianController>();
            pedestrian.Configure(session, new Vector3(-3f, 0f, 0f), new Vector3(3f, 0f, 0f));

            for (int i = 0; i < 200 && pedestrian.CurrentPhase != PedestrianCrossingPhase.Crossing; i++)
            {
                pedestrian.AdvanceStep(0.1f);
            }
            Assert.That(pedestrian.CurrentPhase, Is.EqualTo(PedestrianCrossingPhase.Crossing));

            double p1StressBefore = session.GetPlayerStress(CoopPlayerSlot.Player1);
            double p2StressBefore = session.GetPlayerStress(CoopPlayerSlot.Player2);

            player2Bus.Rigidbody.linearVelocity = player2Bus.transform.forward * (40f / 3.6f);
            bool runOver = pedestrian.HandleBusContact(player2Bus);

            Assert.That(runOver, Is.True, "El contacto de P2 a 40 km/h debe registrar atropello.");
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(session.GetPlayerStress(CoopPlayerSlot.Player2), Is.GreaterThan(p2StressBefore),
                "El atropello debe atribuirse a P2.");
            Assert.That(session.GetPlayerStress(CoopPlayerSlot.Player1), Is.EqualTo(p1StressBefore),
                "El atropello no debe afectar al estres de P1.");

            // Activacion de oleada: zona cerca de P2 (a 50 m) y lejos de P1 (a 450 m).
            session.BusController.transform.position = Vector3.zero;
            player2Bus.transform.position = new Vector3(0f, 0f, 400f);

            var zoneGo = new GameObject("CrosswalkZone_CoopWorld");
            _createdObjects.Add(zoneGo);
            var zone = zoneGo.AddComponent<CrosswalkZone>();
            zone.Configure(
                startCurbPoint: new Vector3(-3f, 0f, 0f),
                endCurbPoint: new Vector3(3f, 0f, 0f),
                useLocalOffsets: true,
                pedestrianCount: 1,
                sessionController: session);
            zone.WaveActivationDistanceMeters = 100f;
            zoneGo.transform.position = new Vector3(0f, 0f, 350f);

            MethodInfo isAnyBusNear = typeof(CrosswalkZone).GetMethod(
                "IsAnyBusWithinWaveActivationDistance",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(isAnyBusNear, Is.Not.Null);

            bool nearP2 = (bool)isAnyBusNear.Invoke(zone, null);
            Assert.That(nearP2, Is.True, "La zona debe activarse si solo P2 esta dentro del radio.");

            zoneGo.transform.position = new Vector3(0f, 0f, -800f);
            bool farFromBoth = (bool)isAnyBusNear.Invoke(zone, null);
            Assert.That(farFromBoth, Is.False, "La zona no debe activarse si ningun autobus esta cerca.");
        }

        private static int FindStopWithWaiting(ShiftSessionController session, int exclude = -1)
        {
            int stopCount = session.Route != null ? session.Route.StopCount : 22;
            for (int i = 0; i < stopCount; i++)
            {
                if (i == exclude)
                {
                    continue;
                }

                if (session.GetWaitingCountAt(i) > 0)
                {
                    return i;
                }
            }

            Assert.Fail("No se encontro ninguna parada con pasajeros en espera.");
            return -1;
        }
    }
}
