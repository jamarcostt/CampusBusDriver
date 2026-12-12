using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Validacion end-to-end del modo Jornada Cooperativa. Cubre el flujo Menu -> Carrera ->
    /// Rig -> Sesion -> HUD -> Resumen, el ciclo con tiempo extra e infracciones, el retorno
    /// a individual y la pausa con dueno exclusivo tras desconectar su mando. El ultimo test
    /// usa la escena real integrada para comprobar orden de capas y el ticket de resumen.
    /// </summary>
    [TestFixture]
    public sealed class CoopEndToEndIntegrationTests
    {
        private const string IntegratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
        private const float Tolerance = 1e-4f;

        private static readonly string[] CoopRuntimePanelNames =
        {
            "Divider_CoopSplitScreen",
            "Panel_NextStop_P1",
            "Panel_NextStop_P2",
            "Panel_Speedometer_P2",
            "Panel_StatusIndicators_P2",
            "Panel_Minimap_P2",
            "Panel_RepositionNotification_P2"
        };

        private InputTestFixture _inputFixture;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private readonly List<Object> _createdAssets = new List<Object>();
        private readonly List<Gamepad> _createdGamepads = new List<Gamepad>();
        private readonly List<Scene> _openedScenes = new List<Scene>();
        private readonly List<string> _tempDirectories = new List<string>();
        private CoopRuntimeRig _rig;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();

            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            CleanupCoopRig();

            for (int i = _openedScenes.Count - 1; i >= 0; i--)
            {
                Scene scene = _openedScenes[i];
                if (scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            _openedScenes.Clear();

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = _createdAssets.Count - 1; i >= 0; i--)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();

            for (int i = 0; i < _createdGamepads.Count; i++)
            {
                Gamepad gamepad = _createdGamepads[i];
                if (gamepad != null && gamepad.added)
                {
                    InputSystem.RemoveDevice(gamepad);
                }
            }
            _createdGamepads.Clear();

            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                if (Directory.Exists(_tempDirectories[i]))
                {
                    Directory.Delete(_tempDirectories[i], recursive: true);
                }
            }
            _tempDirectories.Clear();

            InputDeviceModeTracker.ResetForTest();
            PauseMenuController.ResetClosedFrameForTest();
            HelpPanelController.ResetClosedFrameForTest();
            _inputFixture.TearDown();
        }

        // ------------------------------------------------------------------
        // Caso 1: Menu -> Carrera -> Rig -> Sesion -> HUD -> Resumen
        // ------------------------------------------------------------------

        [Test]
        public void FullFlow_MenuSelectsCoop_CareerPendingMode_RigSessionHudAndSummaryStayConsistent()
        {
            CareerManager careerManager = CreateCareerManager("E2E_Career");
            MainMenuUIController menu = CreateCoopMenuFlow(careerManager, out CareerState career);

            Assert.That(menu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));
            Assert.That(careerManager.PendingPlayMode, Is.EqualTo(SessionPlayMode.Cooperative),
                "StartNextShift debe propagar el modo cooperativo al CareerManager.");

            CoopSessionFixture coop = CreateCoopSession("FullFlow", career, gamepadCount: 1);
            ShiftSessionController session = coop.Session;
            session.StartShift();

            Assert.That(session.IsCooperativeMode, Is.True);
            Assert.That(session.CoopRoute, Is.Not.Null);
            Assert.That(session.CoopPassengers, Is.Not.Null);
            Assert.That(session.IsShiftActive, Is.True);

            SyntheticHud hud = CreateSyntheticHud(session);
            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.True);
            Assert.That(hud.Hud.IsCoopLayoutActive, Is.True);

            hud.Hud.RefreshAll();

            Assert.That(hud.InfoRemainingStops.text,
                Is.EqualTo("Paradas restantes: P1: 22 | P2: 22"));
            Assert.That(hud.Hud.CoopNextStopP1Text, Is.Not.Null);
            Assert.That(hud.Hud.CoopNextStopP2Text, Is.Not.Null);

            int p1Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1);
            int p2Next = session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player2);
            Assert.That(p1Next, Is.Not.EqualTo(p2Next),
                "Los jugadores deben partir de paradas distintas para que los codigos cortos difieran.");

            string p1Code = session.Route.GetStop(p1Next).Id;
            string p2Code = session.Route.GetStop(p2Next).Id;
            Assert.That(p1Code, Does.StartWith("LC-"));
            Assert.That(p2Code, Does.StartWith("LC-"));
            Assert.That(p1Code, Is.Not.EqualTo(p2Code));
            Assert.That(hud.Hud.CoopNextStopP1Text.text, Is.EqualTo(p1Code));
            Assert.That(hud.Hud.CoopNextStopP2Text.text, Is.EqualTo(p2Code));

            // Resumen cooperativo oculto mientras la jornada sigue en curso.
            ShiftSummaryUI summary = CreateSummary(
                session,
                coop.Player1Camera,
                out TMP_Text passengersText,
                out _,
                out TMP_Text coopBreakdownText);
            coopBreakdownText.gameObject.SetActive(true);

            Assert.That(session.HasCoopBreakdown, Is.False);
            summary.UpdateCoopBreakdownDisplay();

            Assert.That(summary.IsVisible, Is.False);
            Assert.That(coopBreakdownText.gameObject.activeSelf, Is.False,
                "Sin desglose cooperativo el ticket no debe mostrar el bloque P1/P2.");
            Assert.That(passengersText.text, Does.Not.Contain("P1:"));
        }

        // ------------------------------------------------------------------
        // Caso 2: ciclo completo con tiempo extra, infracciones, calendario y ticket
        // ------------------------------------------------------------------

        [Test]
        public void CoopShift_ExtraTimeIncidentCalendarAndFinalTicket_BuildCombinedBreakdown()
        {
            var career = new CareerState("e2e_coop_shift", "Conductor E2E");
            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(0));

            CoopSessionFixture coop = CreateCoopSession("ExtraTime", career, gamepadCount: 2);
            ShiftSessionController session = coop.Session;
            session.StartShift();

            // Pasajeros regulares para ambos jugadores antes del cierre de ciclo de P1.
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player1, 2), Is.EqualTo(2));
            Assert.That(TransportPassengers(session, CoopPlayerSlot.Player2, 1), Is.EqualTo(1));
            Assert.That(session.CoopPassengers.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1),
                Is.EqualTo(0));

            ICoopBusRouteProgress player1 = session.CoopRoute.GetProgress(CoopPlayerSlot.Player1);
            AdvancePrimaryCycle(player1);

            Assert.That(session.HasPlayerCompletedPrimaryCycle(CoopPlayerSlot.Player1), Is.True);
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player1), Is.True);
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player2), Is.False);
            Assert.That(session.IsShiftActive, Is.True,
                "El turno debe seguir activo mientras P2 no cierre su ciclo.");
            Assert.That(session.RemainingStopsDisplayText, Is.EqualTo("P1: 0 | P2: 22"));

            int incidentsBefore = GetPlayerIncidents(session, CoopPlayerSlot.Player1);
            int collisionsBefore = session.Incidents.Tally.Collisions;
            session.RecordCollisionForPlayer(CoopPlayerSlot.Player1, "Colision en tiempo extra");

            Assert.That(GetPlayerIncidents(session, CoopPlayerSlot.Player1),
                Is.EqualTo(incidentsBefore + 1),
                "La infraccion de P1 debe sumar a su contador de incidentes.");
            Assert.That(session.Incidents.Tally.Collisions,
                Is.EqualTo(collisionsBefore + 1),
                "La infraccion debe quedar en el log compartido.");
            Assert.That(session.IsShiftActive, Is.True);

            Assert.That(EnsureExtraTimePassengerTransported(session, CoopPlayerSlot.Player1), Is.True,
                "Debe poder generarse al menos un pasajero de tiempo extra para P1.");
            Assert.That(session.CoopPassengers.GetExtraTimeTransportedFor(CoopPlayerSlot.Player1),
                Is.GreaterThan(0));

            // P2 cierra su ciclo en LC-13 (indice 12, su parada de inicio).
            ICoopBusRouteProgress player2 = session.CoopRoute.GetProgress(CoopPlayerSlot.Player2);
            Assert.That(player2.StartStopIndex, Is.EqualTo(12));
            AdvancePrimaryCycle(player2);

            Assert.That(session.HasPlayerCompletedPrimaryCycle(CoopPlayerSlot.Player2), Is.True);
            Assert.That(session.IsPlayerInExtraTime(CoopPlayerSlot.Player2), Is.True);
            Assert.That(session.IsShiftActive, Is.True);

            // Cierre formal de la jornada por reloj.
            double fullShiftRealSeconds =
                session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond;
            session.Clock.Advance(fullShiftRealSeconds + 1.0);

            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.HasCoopBreakdown, Is.True);
            Assert.That(career.Calendar.TotalShiftsCompleted, Is.EqualTo(1),
                "Una jornada completada debe avanzar exactamente un dia del calendario.");

            CoopShiftBreakdown breakdown = session.LastCoopBreakdown;
            Assert.That(breakdown.IsCooperative, Is.True);
            Assert.That(breakdown.Objective, Is.EqualTo(session.PassengerObjective));
            Assert.That(breakdown.TotalTransported, Is.EqualTo(session.TotalPassengersTransported));
            Assert.That(breakdown.TotalTransported, Is.GreaterThan(0));
            Assert.That(breakdown.Player1.IncidentsCount, Is.EqualTo(1));
            Assert.That(breakdown.Player2.IncidentsCount, Is.EqualTo(0));
            Assert.That(breakdown.Player1.ExtraTimePassengers, Is.GreaterThan(0),
                "El desglose de P1 debe incluir el sufijo +extra.");
            Assert.That(breakdown.Player1.TransportedPassengers,
                Is.EqualTo(session.CoopPassengers.GetTransportedFor(CoopPlayerSlot.Player1)));
            Assert.That(breakdown.Player2.TransportedPassengers,
                Is.EqualTo(session.CoopPassengers.GetTransportedFor(CoopPlayerSlot.Player2)));

            ShiftSummaryUI summary = CreateSummary(
                session,
                coop.Player1Camera,
                out TMP_Text passengersText,
                out TMP_Text passengersBigText,
                out TMP_Text coopBreakdownText);

            InvokePrivate(summary, "HandleShiftFinished", session.FinalEvaluation);

            Assert.That(summary.IsVisible, Is.True);
            Assert.That(passengersBigText.text,
                Is.EqualTo(breakdown.TotalTransported.ToString(CultureInfo.InvariantCulture)));
            Assert.That(passengersText.text, Does.StartWith(
                $"Pasajeros transportados: {breakdown.TotalTransported} / {breakdown.Objective}"));
            Assert.That(passengersText.text, Does.Not.StartWith("Pasajeros transportados: 0 /"),
                "El ticket cooperativo no debe reutilizar el ledger individual a cero.");

            string expectedP1 = FormatCoopLine("P1", breakdown.Player1);
            string expectedP2 = FormatCoopLine("P2", breakdown.Player2);
            Assert.That(coopBreakdownText.gameObject.activeSelf, Is.True);
            Assert.That(coopBreakdownText.text, Does.Contain(expectedP1));
            Assert.That(coopBreakdownText.text, Does.Contain(expectedP2));
            Assert.That(coopBreakdownText.text, Does.Contain("(+0 extra)"),
                "P2 no transporto pasajeros de tiempo extra.");
            Assert.That(coopBreakdownText.text, Does.Contain("1 inc."),
                "El ticket debe reflejar el incidente en tiempo extra de P1.");
        }

        // ------------------------------------------------------------------
        // Caso 3: aislamiento individual tras una jornada cooperativa
        // ------------------------------------------------------------------

        [Test]
        public void AfterCoopSession_SinglePlayerSessionHasNoCoopArtifacts()
        {
            var career = new CareerState("e2e_isolation", "Conductor E2E");
            CoopSessionFixture coop = CreateCoopSession("IsolationCoop", career, gamepadCount: 2);
            Assert.That(GameObject.Find("Bus_P2"), Is.Not.Null);
            Assert.That(GameObject.Find("Main Camera P2"), Is.Not.Null);

            // Se elimina el rig cooperativo como haria el cierre de la escena de conduccion.
            CleanupCoopRig();
            Assert.That(GameObject.Find("Bus_P2"), Is.Null, "No debe sobrevivir el autobus de P2.");
            Assert.That(GameObject.Find("Main Camera P2"), Is.Null, "No debe sobrevivir la camara de P2.");

            SessionPlayMode sanitized = CoopInputAssignmentResolver.SanitizeRequestedMode(
                SessionPlayMode.Cooperative,
                connectedGamepadCount: 0);
            Assert.That(sanitized, Is.EqualTo(SessionPlayMode.SinglePlayer));

            SinglePlayerFixture single = CreateSinglePlayerSession("IsolationSingle");
            CoopRuntimeRig singleRig = Track(new GameObject("CoopRuntimeRig_IsolationSingle"))
                .AddComponent<CoopRuntimeRig>();
            bool coopActivated = singleRig.InitializeForSession(
                single.Session,
                sanitized,
                () => Array.Empty<Gamepad>());

            Assert.That(coopActivated, Is.False);
            Assert.That(singleRig.IsCooperative, Is.False);
            Assert.That(singleRig.Player2Bus, Is.Null);
            Assert.That(singleRig.Player2Camera, Is.Null);
            Assert.That(GameObject.Find("Bus_P2"), Is.Null);
            Assert.That(GameObject.Find("Main Camera P2"), Is.Null);

            SyntheticHud hud = CreateSyntheticHud(single.Session);
            Assert.That(hud.Hud.TrySetupCoopHudLayout(), Is.False);
            Assert.That(GameObject.Find("Divider_CoopSplitScreen"), Is.Null,
                "Una sesion individual no debe crear el divisor de pantalla dividida.");

            var minimapGo = Track(new GameObject("Minimap_Isolation", typeof(RectTransform)));
            MinimapController minimap = minimapGo.AddComponent<MinimapController>();
            Assert.That(minimap.IsCoopMode, Is.False);

            ShiftSummaryUI summary = CreateSummary(
                single.Session,
                single.CameraFollow,
                out _,
                out _,
                out TMP_Text coopBreakdownText);
            coopBreakdownText.gameObject.SetActive(true);
            summary.UpdateCoopBreakdownDisplay();
            Assert.That(coopBreakdownText.gameObject.activeSelf, Is.False,
                "En individual el ticket nunca debe mostrar el bloque cooperativo.");
        }

        // ------------------------------------------------------------------
        // Caso 4: pausa con dueno exclusivo y desconexion del mando
        // ------------------------------------------------------------------

        [Test]
        public void CoopPause_Player2OwnerExcludesPlayer1_AndReleasedOnOwnerDisconnect()
        {
            var pads = new List<Gamepad>
            {
                AddGamepad("Pad_E2E_Pause_A"),
                AddGamepad("Pad_E2E_Pause_B")
            };

            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(2);
            Assert.That(plan.Player2.GamepadIndex, Is.EqualTo(1));

            PauseMenuController pause = CreatePauseRig(out GameObject pausePanel, out _);
            CameraFollow player1Camera = CreateCameraFollow("E2E_Pause_Camera_P1");
            CameraFollow player2Camera = CreateCameraFollow("E2E_Pause_Camera_P2");
            BusInputReader player1Input = CreateBusInputReader("E2E_Pause_Input_P1");
            BusInputReader player2Input = CreateBusInputReader("E2E_Pause_Input_P2");

            player1Input.ApplyCoopAssignment(plan.Player1);
            player2Input.ApplyCoopAssignment(plan.Player2);

            pause.SetGamepadsProviderForTest(() => pads);
            pause.ConfigureCoopParticipants(plan, player2Camera, player2Input);

            var serialized = new SerializedObject(pause);
            serialized.FindProperty("_cameraFollow").objectReferenceValue = player1Camera;
            serialized.FindProperty("_busInputReader").objectReferenceValue = player1Input;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EventSystem eventSystem = CreateEventSystemWithUiModule(out InputSystemUIInputModule module);
            FieldInfo uiModuleField = typeof(PauseMenuController).GetField(
                "_uiInputModule",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(uiModuleField, Is.Not.Null);
            uiModuleField.SetValue(pause, module);

            module.actionsAsset.devices =
                new ReadOnlyArray<InputDevice>(new InputDevice[] { pads[0], pads[1] });

            try
            {
                pause.PauseForOwner(CoopPlayerSlot.Player2);

                Assert.That(pause.IsPaused, Is.True);
                Assert.That(pause.IsCoopPauseActive, Is.True);
                Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));
                Assert.That(pausePanel.activeSelf, Is.True);
                Assert.That(player1Camera.IsMenuOpen, Is.True);
                Assert.That(player2Camera.IsMenuOpen, Is.True);
                Assert.That(Time.timeScale, Is.EqualTo(0f));
                Assert.That(module.actionsAsset.devices.HasValue, Is.True);
                Assert.That(module.actionsAsset.devices.Value.Count, Is.EqualTo(1),
                    "La restriccion UI debe dejar solo el mando del dueno P2.");
                Assert.That(module.actionsAsset.devices.Value[0], Is.SameAs(pads[1]));

                // P1 no puede cerrar la pausa de P2.
                QueuePressed(pads[1], pads[0], pads[0], GamepadButton.Start);
                InvokePauseUpdate(pause);
                Assert.That(pause.IsPaused, Is.True);
                Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));

                QueuePressed(pads[1], pads[0], pads[0], GamepadButton.East);
                InvokePauseUpdate(pause);
                Assert.That(pause.IsPaused, Is.True);
                Assert.That(pause.ActivePauseOwner, Is.EqualTo(CoopPlayerSlot.Player2));

                // Desconexion del mando de P2: el dueno desaparece y la UI se libera sin soft-lock.
                InputSystem.QueueStateEvent(pads[0], new GamepadState());
                InputSystem.Update();
                pads.RemoveAt(1);
                InputSystem.RemoveDevice(_createdGamepads[1]);
                InvokePauseUpdate(pause);

                Assert.That(pause.IsPaused, Is.True, "La pausa debe permanecer abierta.");
                Assert.That((bool)GetPrivateField(pause, "_coopOwnerInputReleased"), Is.True,
                    "Al perder el mando del dueno debe liberarse la restriccion de entrada.");
                Assert.That(module.actionsAsset.devices.HasValue, Is.False,
                    "La restriccion UI debe restaurarse tras la desconexion.");

                pause.Resume();

                Assert.That(pause.IsPaused, Is.False);
                Assert.That(pause.ActivePauseOwner, Is.Null);
                Assert.That(pausePanel.activeSelf, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(player1Camera.IsMenuOpen, Is.False);
                Assert.That(player2Camera.IsMenuOpen, Is.False);
            }
            finally
            {
                MethodInfo onDisable = typeof(EventSystem).GetMethod(
                    "OnDisable",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                onDisable?.Invoke(eventSystem, null);
            }
        }

        // ------------------------------------------------------------------
        // Caso 5: escena real, orden de capas y ticket real
        // ------------------------------------------------------------------

        [Test, Category("Scene")]
        public void IntegratedScene_CoopLayeringAndSummaryTicket_KeepRuntimePanelsBelowModals()
        {
            Scene scene = OpenSceneForInspection(IntegratedScenePath, out bool openedByTest);
            DrivingHUDController hud = null;
            Transform canvasTransform = null;
            ShiftSummaryUI summary = null;
            Object originalSummarySession = null;
            Object originalSummaryBreakdown = null;
            TMP_Text createdBreakdownText = null;
            bool headerActive = false;
            bool ledActive = false;
            bool pilotActive = false;
            bool borderActive = false;

            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True,
                    "No se pudo abrir CaceresCampusIntegrated para la validacion de capas.");

                canvasTransform = FindTransformByPathInScene(scene, "Canvas_HUD");
                Assert.That(canvasTransform, Is.Not.Null, "Falta Canvas_HUD.");
                hud = canvasTransform.GetComponent<DrivingHUDController>();
                Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en Canvas_HUD.");

                Transform pauseTransform = canvasTransform.Find("Panel_PauseMenu");
                Transform helpTransform = canvasTransform.Find("Panel_HelpModal");
                Transform summaryTransform = canvasTransform.Find("Panel_ShiftSummary");
                Assert.That(pauseTransform, Is.Not.Null,
                    "Panel_PauseMenu debe ser hijo directo de Canvas_HUD para el orden de capas.");
                Assert.That(helpTransform, Is.Not.Null,
                    "Panel_HelpModal debe ser hijo directo de Canvas_HUD.");
                Assert.That(summaryTransform, Is.Not.Null,
                    "Panel_ShiftSummary debe ser hijo directo de Canvas_HUD.");

                // Estado original del HUD antes de inyectar la sesion cooperativa sintetica.
                headerActive = hud.NextStopHeaderText != null && hud.NextStopHeaderText.gameObject.activeSelf;
                ledActive = hud.NextStopLedDisplay != null && hud.NextStopLedDisplay.gameObject.activeSelf;
                TMP_Text pilot = GetPrivateFieldIfExists(hud, "_stopRequestedPilotText") as TMP_Text;
                pilotActive = pilot != null && pilot.gameObject.activeSelf;
                Image border = GetPrivateFieldIfExists(hud, "_nextStopBorderImage") as Image;
                borderActive = border != null && border.gameObject.activeSelf;

                CleanupHudCoopLayout(hud, canvasTransform);

                var career = new CareerState("e2e_scene_layers", "Conductor E2E");
                CoopSessionFixture coop = CreateCoopSession("SceneLayers", career, gamepadCount: 2);

                SetSerializedField(hud, "_sessionController", coop.Session);
                SetSerializedField(hud, "_busController", coop.Player1Bus);
                SetSerializedField(hud, "_doorController", coop.Session.DoorController);

                Assert.DoesNotThrow(() => hud.TrySetupCoopHudLayout(),
                    "TrySetupCoopHudLayout no debe lanzar con la jerarquia real.");
                Assert.That(hud.IsCoopLayoutActive, Is.True,
                    "La sesion cooperativa debe activar el layout de pantalla dividida.");

                int firstModalIndex = Math.Min(
                    pauseTransform.GetSiblingIndex(),
                    Math.Min(helpTransform.GetSiblingIndex(), summaryTransform.GetSiblingIndex()));

                for (int i = 0; i < CoopRuntimePanelNames.Length; i++)
                {
                    Transform panel = canvasTransform.Find(CoopRuntimePanelNames[i]);
                    Assert.That(panel, Is.Not.Null,
                        $"Falta {CoopRuntimePanelNames[i]} tras construir el layout cooperativo.");
                    Assert.That(panel.GetSiblingIndex(), Is.LessThan(firstModalIndex),
                        $"{CoopRuntimePanelNames[i]} debe quedar estrictamente antes de los modales.");
                }

                // Ticket real: el desglose debe caber en Card_ShiftSummaryTicket sin solaparse.
                summary = FindComponentInScene<ShiftSummaryUI>(scene);
                Assert.That(summary, Is.Not.Null, "Falta ShiftSummaryUI en la escena integrada.");
                Transform ticket = FindDeepChild(canvasTransform, "Card_ShiftSummaryTicket");
                Assert.That(ticket, Is.Not.Null, "Falta Card_ShiftSummaryTicket en el resumen.");
                RectTransform ticketRect = ticket as RectTransform;
                Assert.That(ticketRect, Is.Not.Null);

                var summarySerialized = new SerializedObject(summary);
                SerializedProperty sessionProperty = summarySerialized.FindProperty("_sessionController");
                SerializedProperty breakdownProperty = summarySerialized.FindProperty("_coopBreakdownText");
                Assert.That(sessionProperty, Is.Not.Null);
                Assert.That(breakdownProperty, Is.Not.Null);
                originalSummarySession = sessionProperty.objectReferenceValue;
                originalSummaryBreakdown = breakdownProperty.objectReferenceValue;

                SeedCoopBreakdown(coop.Session, 3, 1, 1, 2, 0, 0);

                sessionProperty.objectReferenceValue = coop.Session;
                summarySerialized.ApplyModifiedPropertiesWithoutUndo();

                bool breakdownExisted = summary.CoopBreakdownText != null;
                summary.UpdateCoopBreakdownDisplay();
                TMP_Text breakdownText = summary.CoopBreakdownText;
                Assert.That(breakdownText, Is.Not.Null,
                    "Debe existir Text_CoopBreakdown al mostrar un resumen cooperativo.");

                if (!breakdownExisted)
                {
                    createdBreakdownText = breakdownText;
                }

                RectTransform breakdownRect = breakdownText.rectTransform;
                Assert.That(breakdownRect.parent, Is.SameAs(ticket),
                    "Text_CoopBreakdown debe quedar dentro de Card_ShiftSummaryTicket.");

                Bounds textBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                    ticketRect,
                    breakdownRect);
                Rect ticketLocalRect = ticketRect.rect;
                Assert.That(textBounds.min.x, Is.GreaterThanOrEqualTo(ticketLocalRect.xMin - Tolerance),
                    "Text_CoopBreakdown desborda el ticket por la izquierda.");
                Assert.That(textBounds.max.x, Is.LessThanOrEqualTo(ticketLocalRect.xMax + Tolerance),
                    "Text_CoopBreakdown desborda el ticket por la derecha.");
                Assert.That(textBounds.min.y, Is.GreaterThanOrEqualTo(ticketLocalRect.yMin - Tolerance),
                    "Text_CoopBreakdown desborda el ticket por abajo.");
                Assert.That(textBounds.max.y, Is.LessThanOrEqualTo(ticketLocalRect.yMax + Tolerance),
                    "Text_CoopBreakdown desborda el ticket por arriba.");

                AssertNoOverlapWithTicketContent(ticketRect, breakdownRect, breakdownText);
            }
            finally
            {
                if (createdBreakdownText != null)
                {
                    Object.DestroyImmediate(createdBreakdownText.gameObject);
                }

                if (summary != null)
                {
                    var summarySerialized = new SerializedObject(summary);
                    SerializedProperty sessionProperty = summarySerialized.FindProperty("_sessionController");
                    SerializedProperty breakdownProperty = summarySerialized.FindProperty("_coopBreakdownText");
                    if (sessionProperty != null)
                    {
                        sessionProperty.objectReferenceValue = originalSummarySession;
                    }
                    if (breakdownProperty != null && createdBreakdownText != null)
                    {
                        breakdownProperty.objectReferenceValue = originalSummaryBreakdown;
                    }
                    summarySerialized.ApplyModifiedPropertiesWithoutUndo();
                }

                if (hud != null && canvasTransform != null)
                {
                    RestoreOriginalNextStopState(hud, headerActive, ledActive, pilotActive, borderActive);
                    CleanupHudCoopLayout(hud, canvasTransform);
                }

                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        // ------------------------------------------------------------------
        // Helpers de menu y carrera
        // ------------------------------------------------------------------

        private CareerManager CreateCareerManager(string name)
        {
            string tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "CampusBusDriver_CoopE2E_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            _tempDirectories.Add(tempDirectory);

            var go = Track(new GameObject(name));
            var manager = go.AddComponent<CareerManager>();
            manager.Initialize(new JsonSaveGameRepository(tempDirectory));
            return manager;
        }

        private MainMenuUIController CreateCoopMenuFlow(CareerManager careerManager, out CareerState career)
        {
            var menuGo = Track(new GameObject("MainMenuUIController_CoopE2E"));
            MainMenuUIController menu = menuGo.AddComponent<MainMenuUIController>();

            GameObject hubPanel = CreateUiObject("Panel_GameHub", null);

            var playShiftGo = new GameObject("Btn_PlayShift", typeof(RectTransform), typeof(Image), typeof(Button));
            playShiftGo.transform.SetParent(hubPanel.transform, false);
            Button playShiftButton = playShiftGo.GetComponent<Button>();

            var playTitleGo = new GameObject("Text_PlayShiftTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            playTitleGo.transform.SetParent(playShiftGo.transform, false);

            var toggleGo = new GameObject(
                "Btn_ToggleCoopMode",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline),
                typeof(Button));
            toggleGo.transform.SetParent(hubPanel.transform, false);

            var toggleIconGo = new GameObject("Icon_ToggleCoopMode", typeof(RectTransform), typeof(Image));
            toggleIconGo.transform.SetParent(toggleGo.transform, false);

            var serialized = new SerializedObject(menu);
            serialized.FindProperty("_playShiftButton").objectReferenceValue = playShiftButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            menu.SetSectionPanels(null, hubPanel, null, null, null, null);
            menu.SetReferences(careerManager, gameplaySceneName: string.Empty);
            menu.SetConnectedGamepadCountProviderForTest(() => 1);
            menu.RefreshCoopModeUi();

            Assert.That(menu.IsCoopAvailable, Is.True);
            menu.ToggleCoopMode();
            Assert.That(menu.SelectedPlayMode, Is.EqualTo(SessionPlayMode.Cooperative));

            career = menu.CreateAndSelectProfile("Conductor Cooperativo E2E");
            Assert.That(career, Is.Not.Null);
            Assert.That(careerManager.HasActiveCareer, Is.True);

            menu.StartNextShift();
            return menu;
        }

        // ------------------------------------------------------------------
        // Helpers de sesion y rig
        // ------------------------------------------------------------------

        private CoopSessionFixture CreateCoopSession(string suffix, CareerState career, int gamepadCount)
        {
            var busGo = Track(new GameObject("Bus_P1_" + suffix));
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

            var cameraGo = Track(new GameObject("Main Camera " + suffix));
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            var sessionGo = Track(new GameObject("Session_" + suffix));
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            session.Initialize(seed: 42, dailyEventId: "NONE", careerState: career);

            SetPrivateField(session, "_cameraFollow", cameraFollow);

            var pads = new List<Gamepad>(gamepadCount);
            for (int i = 0; i < gamepadCount; i++)
            {
                pads.Add(AddGamepad("Pad_" + suffix + "_" + i));
            }

            var rigGo = Track(new GameObject("CoopRuntimeRig_" + suffix));
            var rig = rigGo.AddComponent<CoopRuntimeRig>();
            _rig = rig;
            List<Gamepad> padsForProvider = pads;
            bool coop = rig.InitializeForSession(
                session,
                SessionPlayMode.Cooperative,
                () => padsForProvider);
            Assert.That(coop, Is.True, "El rig debe activar la cooperacion con los mandos indicados.");

            session.ActivateCooperativeModeForTest(rig);
            Assert.That(session.IsCooperativeMode, Is.True);
            Assert.That(rig.Player2Bus, Is.Not.Null);
            Assert.That(rig.Player2Camera, Is.Not.Null);

            return new CoopSessionFixture
            {
                Session = session,
                Rig = rig,
                Player1Bus = bus,
                Player2Bus = rig.Player2Bus,
                Player1Camera = cameraFollow,
                Player2Camera = rig.Player2Camera
            };
        }

        private SinglePlayerFixture CreateSinglePlayerSession(string suffix)
        {
            var busGo = Track(new GameObject("Bus_Single_" + suffix));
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

            var cameraGo = Track(new GameObject("Main Camera Single_" + suffix));
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<UnityEngine.Camera>();
            cameraGo.AddComponent<AudioListener>();
            CameraFollow cameraFollow = cameraGo.AddComponent<CameraFollow>();
            cameraFollow.Target = bus.transform;

            var sessionGo = Track(new GameObject("Session_Single_" + suffix));
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);
            session.SetInputReader(input);
            session.SetCollisionMonitor(collision);
            session.SetCosmeticsVisualizer(cosmetics);
            session.Initialize(seed: 7, dailyEventId: "NONE");

            SetPrivateField(session, "_cameraFollow", cameraFollow);

            return new SinglePlayerFixture
            {
                Session = session,
                Bus = bus,
                CameraFollow = cameraFollow
            };
        }

        private void CleanupCoopRig()
        {
            if (_rig == null)
            {
                return;
            }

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

        private static void AdvancePrimaryCycle(ICoopBusRouteProgress progress)
        {
            Assert.That(progress, Is.Not.Null);
            for (int i = 0; i < progress.StopCount; i++)
            {
                int next = (progress.LastVisitedStopIndex + 1) % progress.StopCount;
                progress.AdvanceToStop(next);
            }
        }

        private static int TransportPassengers(
            ShiftSessionController session,
            CoopPlayerSlot slot,
            int count)
        {
            int transported = 0;
            int stopCount = session.Route.StopCount;

            for (int origin = 0; origin < stopCount && transported < count; origin++)
            {
                while (transported < count && session.GetWaitingCountAt(origin) > 0)
                {
                    if (!session.CoopPassengers.BoardOne(slot, origin))
                    {
                        break;
                    }

                    int destination = FindOnBoardStop(session, slot);
                    Assert.That(destination, Is.GreaterThanOrEqualTo(0));
                    Assert.That(session.CoopPassengers.AlightOne(slot, destination), Is.True);
                    transported++;
                }
            }

            return transported;
        }

        private static bool EnsureExtraTimePassengerTransported(
            ShiftSessionController session,
            CoopPlayerSlot slot)
        {
            CoopStopReplenishEvent lastEvent = default;
            Action<CoopStopReplenishEvent> handler = evt => lastEvent = evt;
            session.OnCoopStopWaveReplenished += handler;

            try
            {
                for (int stop = 0; stop < session.Route.StopCount; stop++)
                {
                    DrainStop(session, slot, stop);
                    lastEvent = default;
                    if (!session.CoopPassengers.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: true))
                    {
                        continue;
                    }

                    if (lastEvent.IsExtraTimeWave)
                    {
                        DrainStop(session, slot, stop);
                        return session.CoopPassengers.GetExtraTimeTransportedFor(slot) > 0;
                    }

                    // La reserva de la segunda oleada se ha movido a la cola activa: se consume
                    // y se vuelve a intentar para obtener una oleada de tiempo extra.
                    DrainStop(session, slot, stop);
                    lastEvent = default;
                    if (session.CoopPassengers.TryReplenishStopAfterDeparture(stop, allowExtraTimeWave: true) &&
                        lastEvent.IsExtraTimeWave)
                    {
                        DrainStop(session, slot, stop);
                        return session.CoopPassengers.GetExtraTimeTransportedFor(slot) > 0;
                    }
                }
            }
            finally
            {
                session.OnCoopStopWaveReplenished -= handler;
            }

            return false;
        }

        private static void DrainStop(ShiftSessionController session, CoopPlayerSlot slot, int stopIndex)
        {
            int safety = 0;
            while (session.GetWaitingCountAt(stopIndex) > 0 && safety++ < 512)
            {
                if (!session.CoopPassengers.BoardOne(slot, stopIndex))
                {
                    return;
                }

                int destination = FindOnBoardStop(session, slot);
                if (destination < 0 ||
                    !session.CoopPassengers.AlightOne(slot, destination))
                {
                    return;
                }
            }
        }

        private static int FindOnBoardStop(ShiftSessionController session, CoopPlayerSlot slot)
        {
            for (int i = 0; i < session.Route.StopCount; i++)
            {
                if (session.CoopPassengers.OnBoardForStop(slot, i) > 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int GetPlayerIncidents(ShiftSessionController session, CoopPlayerSlot slot)
        {
            string stateFieldName = slot == CoopPlayerSlot.Player1 ? "_player1State" : "_player2State";
            object state = GetPrivateField(session, stateFieldName);
            Assert.That(state, Is.Not.Null);
            FieldInfo field = state.GetType().GetField(
                "IncidentsCount",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(field, Is.Not.Null);
            return (int)field.GetValue(state);
        }

        private static string FormatCoopLine(string tag, CoopPlayerShiftStats stats)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}: {1} pas. (+{2} extra) \u00B7 {3} inc.",
                tag,
                stats.TransportedPassengers,
                stats.ExtraTimePassengers,
                stats.IncidentsCount);
        }

        // ------------------------------------------------------------------
        // Helpers de HUD sintetico y resumen
        // ------------------------------------------------------------------

        private SyntheticHud CreateSyntheticHud(ShiftSessionController session)
        {
            var root = Track(new GameObject("Canvas_HUD_E2E", typeof(RectTransform)));
            DrivingHUDController hud = root.AddComponent<DrivingHUDController>();

            GameObject statusPanel = CreateUiObject("Panel_StatusIndicators", root.transform);
            string[] indicatorNames =
            {
                "Indicator_Stress",
                "Indicator_Passengers",
                "Indicator_Doors",
                "Indicator_Horn",
                "Indicator_SpeedLimiter"
            };
            for (int i = 0; i < indicatorNames.Length; i++)
            {
                CreateUiObject(indicatorNames[i], statusPanel.transform);
            }

            CreateUiText("Text_OccupancyValue", statusPanel.transform.Find("Indicator_Passengers"), 18f);
            CreateUiText("Text_SpeedLimiterValue", statusPanel.transform.Find("Indicator_SpeedLimiter"), 18f);

            GameObject speedPanel = CreateUiObject("Panel_ArcSpeedometer", root.transform);
            CreateUiText("Text_SpeedValue", speedPanel.transform, 48f);
            CreateUiText("Text_SpeedUnit", speedPanel.transform, 18f, "KM/H");
            CreateUiText("Text_GearValue", speedPanel.transform, 18f);
            CreateUiImage("Img_SpeedoArcFill", speedPanel.transform);

            GameObject repositionPanel = CreateUiObject("Panel_RepositionNotification", root.transform);
            CanvasGroup repositionGroup = repositionPanel.AddComponent<CanvasGroup>();

            GameObject shiftInfo = CreateUiObject("Panel_ShiftInfo", root.transform);
            TMP_Text infoPassengers = CreateUiText("Text_InfoPassengers", shiftInfo.transform, 18f);
            TMP_Text infoRemainingStops = CreateUiText("Text_InfoRemainingStops", shiftInfo.transform, 18f);

            TMP_Text nextStopHeader = CreateUiText("Text_NextStopHeader", root.transform, 18f, "PROXIMA PARADA");
            TMP_Text stopRequestedPilot = CreateUiText("Text_StopRequestedPilot", root.transform, 18f, "PARADA SOLICITADA");

            SetSerializedField(hud, "_sessionController", session);
            SetSerializedField(hud, "_busController", session.BusController);
            SetSerializedField(hud, "_panelStatusIndicators", statusPanel);
            SetSerializedField(hud, "_repositionPromptGroup", repositionGroup);
            SetSerializedField(hud, "_infoPassengersValueText", infoPassengers);
            SetSerializedField(hud, "_infoRemainingStopsValueText", infoRemainingStops);
            SetSerializedField(hud, "_nextStopHeaderText", nextStopHeader);
            SetSerializedField(hud, "_stopRequestedPilotText", stopRequestedPilot);

            return new SyntheticHud
            {
                Root = root,
                Hud = hud,
                InfoPassengers = infoPassengers,
                InfoRemainingStops = infoRemainingStops
            };
        }

        private ShiftSummaryUI CreateSummary(
            ShiftSessionController session,
            CameraFollow player1Camera,
            out TMP_Text passengersText,
            out TMP_Text passengersBigText,
            out TMP_Text coopBreakdownText)
        {
            var summaryGo = Track(new GameObject("ShiftSummary_E2E"));
            ShiftSummaryUI summary = summaryGo.AddComponent<ShiftSummaryUI>();

            GameObject panel = Track(new GameObject("Panel_ShiftSummary_E2E", typeof(RectTransform)));
            panel.SetActive(false);
            GameObject ticket = CreateUiObject("Card_ShiftSummaryTicket", panel.transform);

            passengersText = CreateUiText("Text_Passengers", ticket.transform, 18f, string.Empty);
            passengersBigText = CreateUiText("Text_PassengersBig", ticket.transform, 48f, string.Empty);
            coopBreakdownText = CreateUiText("Text_CoopBreakdown", ticket.transform, 18f, string.Empty);

            summary.SetReferences(session, panel, null, passengersText, null, null, null, player1Camera);
            SetSerializedField(summary, "_passengersBigText", passengersBigText);
            SetSerializedField(summary, "_coopBreakdownText", coopBreakdownText);
            SetSerializedField(summary, "_continueSceneName", "CoopE2E_NonexistentScene");

            return summary;
        }

        private static void SeedCoopBreakdown(
            ShiftSessionController session,
            int p1Transported,
            int p1Extra,
            int p1Incidents,
            int p2Transported,
            int p2Extra,
            int p2Incidents)
        {
            var player1 = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player1,
                p1Transported,
                p1Extra,
                p1Incidents,
                completedPrimaryCycle: true,
                remainingStops: 0);
            var player2 = new CoopPlayerShiftStats(
                CoopPlayerSlot.Player2,
                p2Transported,
                p2Extra,
                p2Incidents,
                completedPrimaryCycle: true,
                remainingStops: 0);

            var breakdown = new CoopShiftBreakdown(true, player1, player2, session.PassengerObjective);
            SetPrivateField(session, "_lastCoopBreakdown", breakdown);
            SetPrivateField(session, "_hasCoopBreakdown", true);

            Assert.That(session.HasCoopBreakdown, Is.True);
            Assert.That(session.LastCoopBreakdown.IsCooperative, Is.True);
        }

        // ------------------------------------------------------------------
        // Helpers de pausa
        // ------------------------------------------------------------------

        private PauseMenuController CreatePauseRig(out GameObject pausePanel, out GameObject pauseCard)
        {
            var root = Track(new GameObject("Pause_Root_E2E"));

            pausePanel = CreateUiObject("Panel_PauseMenu", root.transform);
            pauseCard = CreateUiObject("Card_Pause", pausePanel.transform);
            GameObject settingsPanel = CreateUiObject("Panel_Settings", root.transform);
            settingsPanel.SetActive(false);

            Button resumeButton = CreateButton("Btn_Resume", pauseCard.transform);
            Button restartButton = CreateButton("Btn_Restart", pauseCard.transform);
            Button abandonButton = CreateButton("Btn_Abandon", pauseCard.transform);

            PauseMenuController controller = root.AddComponent<PauseMenuController>();
            controller.SetReferences(null, pausePanel, resumeButton, restartButton, abandonButton, null);

            var serialized = new SerializedObject(controller);
            serialized.FindProperty("_pauseCardRoot").objectReferenceValue = pauseCard;
            serialized.FindProperty("_settingsPanel").objectReferenceValue = settingsPanel;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return controller;
        }

        private EventSystem CreateEventSystemWithUiModule(out InputSystemUIInputModule module)
        {
            var eventSystemGo = Track(new GameObject(
                "EventSystem_CoopE2E",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule)));
            var eventSystem = eventSystemGo.GetComponent<EventSystem>();
            module = eventSystemGo.GetComponent<InputSystemUIInputModule>();

            MethodInfo onEnable = typeof(EventSystem).GetMethod(
                "OnEnable",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onEnable, Is.Not.Null);
            onEnable.Invoke(eventSystem, null);
            EventSystem.current = eventSystem;

            module.AssignDefaultActions();
            Assert.That(module.actionsAsset, Is.Not.Null);

            // En EditMode currentInputModule no se resuelve solo: se inyecta en la cache del
            // EventSystem para que PauseMenuController pueda restringir los dispositivos de UI.
            FieldInfo currentInputModuleField = typeof(EventSystem).GetFields(
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .FirstOrDefault(field => typeof(BaseInputModule).IsAssignableFrom(field.FieldType));
            Assert.That(currentInputModuleField, Is.Not.Null);
            currentInputModuleField.SetValue(eventSystem, module);

            return eventSystem;
        }

        private static void InvokePauseUpdate(PauseMenuController pause)
        {
            MethodInfo update = typeof(PauseMenuController).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(update, Is.Not.Null);
            update.Invoke(pause, null);
        }

        private static void QueuePressed(
            Gamepad neutralOne,
            Gamepad neutralTwo,
            Gamepad pressed,
            GamepadButton button)
        {
            InputSystem.QueueStateEvent(neutralOne, new GamepadState());
            if (neutralTwo != null)
            {
                InputSystem.QueueStateEvent(neutralTwo, new GamepadState());
            }
            InputSystem.QueueStateEvent(pressed, new GamepadState().WithButton(button, true));
            InputSystem.Update();
        }

        // ------------------------------------------------------------------
        // Helpers de escena
        // ------------------------------------------------------------------

        private static Scene OpenSceneForInspection(string path, out bool openedByTest)
        {
            openedByTest = false;
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                return scene;
            }

            openedByTest = true;
            return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static void CloseSceneIfOpened(Scene scene, bool openedByTest)
        {
            if (openedByTest && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T component = roots[i].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static Transform FindTransformByPathInScene(Scene scene, string hierarchyPath)
        {
            string[] parts = hierarchyPath.Split('/');
            if (parts.Length == 0)
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            Transform current = null;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == parts[0])
                {
                    current = roots[i].transform;
                    break;
                }
            }

            for (int p = 1; p < parts.Length && current != null; p++)
            {
                current = current.Find(parts[p]);
            }

            return current;
        }

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static void CleanupHudCoopLayout(DrivingHUDController hud, Transform canvasTransform)
        {
            for (int i = 0; i < CoopRuntimePanelNames.Length; i++)
            {
                Transform panel = canvasTransform.Find(CoopRuntimePanelNames[i]);
                if (panel != null)
                {
                    Object.DestroyImmediate(panel.gameObject);
                }
            }

            if (GetPrivateFieldIfExists(hud, "_coopP2MinimapCamera") is UnityEngine.Camera minimapCamera &&
                minimapCamera != null)
            {
                Object.DestroyImmediate(minimapCamera.gameObject);
            }

            if (GetPrivateFieldIfExists(hud, "_coopP2RenderTexture") is RenderTexture renderTexture &&
                renderTexture != null)
            {
                renderTexture.Release();
                Object.DestroyImmediate(renderTexture);
            }

            SetPrivateFieldIfExists(hud, "_isCoopLayoutActive", false);
            SetPrivateFieldIfExists(hud, "_coopDividerObject", null);
            SetPrivateFieldIfExists(hud, "_coopNextStopP1Text", null);
            SetPrivateFieldIfExists(hud, "_coopNextStopP2Text", null);
            SetPrivateFieldIfExists(hud, "_coopNextStopP1Border", null);
            SetPrivateFieldIfExists(hud, "_coopNextStopP2Border", null);
            SetPrivateFieldIfExists(hud, "_coopP1Set", null);
            SetPrivateFieldIfExists(hud, "_coopP2Set", null);
            SetPrivateFieldIfExists(hud, "_player2SpeedValueText", null);
            SetPrivateFieldIfExists(hud, "_player2GearText", null);
            SetPrivateFieldIfExists(hud, "_player2PassengersCircleText", null);
            SetPrivateFieldIfExists(hud, "_player2MinimapController", null);
            SetPrivateFieldIfExists(hud, "_player2RepositionPromptGroup", null);
            SetPrivateFieldIfExists(hud, "_coopP1Minimap", null);
            SetPrivateFieldIfExists(hud, "_coopP2Minimap", null);
            SetPrivateFieldIfExists(hud, "_coopP1RepositionGroup", null);
            SetPrivateFieldIfExists(hud, "_coopP2RepositionGroup", null);
            SetPrivateFieldIfExists(hud, "_coopP1SpeedPanel", null);
            SetPrivateFieldIfExists(hud, "_coopP2SpeedPanel", null);
            SetPrivateFieldIfExists(hud, "_coopP2StatusPanel", null);
            SetPrivateFieldIfExists(hud, "_coopP2MinimapCamera", null);
            SetPrivateFieldIfExists(hud, "_coopP2RenderTexture", null);
            SetPrivateFieldIfExists(hud, "_lastCoopNextStopP1", int.MinValue);
            SetPrivateFieldIfExists(hud, "_lastCoopNextStopP2", int.MinValue);
        }

        private static void RestoreOriginalNextStopState(
            DrivingHUDController hud,
            bool headerActive,
            bool ledActive,
            bool pilotActive,
            bool borderActive)
        {
            if (hud.NextStopHeaderText != null)
            {
                hud.NextStopHeaderText.gameObject.SetActive(headerActive);
            }

            if (hud.NextStopLedDisplay != null)
            {
                hud.NextStopLedDisplay.gameObject.SetActive(ledActive);
            }

            if (GetPrivateFieldIfExists(hud, "_stopRequestedPilotText") is TMP_Text pilot)
            {
                pilot.gameObject.SetActive(pilotActive);
            }

            if (GetPrivateFieldIfExists(hud, "_nextStopBorderImage") is Image border)
            {
                border.gameObject.SetActive(borderActive);
            }
        }

        private static void AssertNoOverlapWithTicketContent(
            RectTransform ticketRect,
            RectTransform breakdownRect,
            TMP_Text breakdownText)
        {
            Bounds breakdownBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                ticketRect,
                breakdownRect);

            TMP_Text[] texts = ticketRect.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text == null || text == breakdownText || text.transform.IsChildOf(breakdownRect))
                {
                    continue;
                }

                AssertNoOverlap(ticketRect, breakdownBounds, text.rectTransform, text.name);
            }

            Button[] buttons = ticketRect.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                if (button == null || button.transform.IsChildOf(breakdownRect))
                {
                    continue;
                }

                AssertNoOverlap(
                    ticketRect,
                    breakdownBounds,
                    button.GetComponent<RectTransform>(),
                    button.name);
            }
        }

        private static void AssertNoOverlap(
            RectTransform ticketRect,
            Bounds breakdownBounds,
            RectTransform other,
            string label)
        {
            if (other == null || other == ticketRect)
            {
                return;
            }

            Bounds otherBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                ticketRect,
                other);
            if (otherBounds.size.x <= 0f || otherBounds.size.y <= 0f)
            {
                return;
            }

            string parentName = other.parent != null ? other.parent.name : "?";
            Assert.That(breakdownBounds.Intersects(otherBounds), Is.False,
                $"Text_CoopBreakdown {FormatBounds(breakdownBounds)} se solapa con '{label}' " +
                $"hijo de '{parentName}' {FormatBounds(otherBounds)} " +
                $"(activeSelf={other.gameObject.activeSelf}, " +
                $"parentActiveSelf={other.parent != null && other.parent.gameObject.activeSelf}, " +
                $"activeInHierarchy={other.gameObject.activeInHierarchy}) dentro de Card_ShiftSummaryTicket.");
        }

        private static string FormatBounds(Bounds bounds)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "[x:{0:F1}..{1:F1}, y:{2:F1}..{3:F1}]",
                bounds.min.x,
                bounds.max.x,
                bounds.min.y,
                bounds.max.y);
        }

        // ------------------------------------------------------------------
        // Helpers de UI sintetica
        // ------------------------------------------------------------------

        private GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                Track(go);
            }

            return go;
        }

        private TMP_Text CreateUiText(string name, Transform parent, float fontSize, string text = null)
        {
            GameObject go = CreateUiObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            if (text != null)
            {
                tmp.text = text;
            }

            return tmp;
        }

        private Image CreateUiImage(string name, Transform parent)
        {
            GameObject go = CreateUiObject(name, parent);
            return go.AddComponent<Image>();
        }

        private Button CreateButton(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }

        private CameraFollow CreateCameraFollow(string name)
        {
            var go = Track(new GameObject(name));
            return go.AddComponent<CameraFollow>();
        }

        private BusInputReader CreateBusInputReader(string name)
        {
            var go = Track(new GameObject(name));
            var reader = go.AddComponent<BusInputReader>();
            reader.ReadHardwareInput = false;
            return reader;
        }

        private Gamepad AddGamepad(string name)
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            _createdGamepads.Add(gamepad);
            return gamepad;
        }

        private GameObject Track(GameObject go)
        {
            _createdObjects.Add(go);
            return go;
        }

        // ------------------------------------------------------------------
        // Helpers de reflexion / serializacion
        // ------------------------------------------------------------------

        private static object GetPrivateField(object target, string fieldName)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"No se encontro el campo '{fieldName}' en {target.GetType().Name}.");
            return field.GetValue(target);
        }

        private static object GetPrivateFieldIfExists(object target, string fieldName)
        {
            if (target == null)
            {
                return null;
            }

            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.GetValue(target);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Assert.That(target, Is.Not.Null);
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"No se encontro el campo '{fieldName}' en {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void SetPrivateFieldIfExists(object target, string fieldName, object value)
        {
            if (target == null)
            {
                return;
            }

            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            Assert.That(target, Is.Not.Null);
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"No se encontro el metodo '{methodName}' en {target.GetType().Name}.");
            method.Invoke(target, args);
        }

        private static void SetSerializedField(Object target, string fieldName, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            Assert.That(property, Is.Not.Null,
                $"No se encontro la propiedad serializada '{fieldName}' en {target.GetType().Name}.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedField(Object target, string fieldName, string value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(fieldName);
            Assert.That(property, Is.Not.Null,
                $"No se encontro la propiedad serializada '{fieldName}' en {target.GetType().Name}.");
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // Tipos auxiliares
        // ------------------------------------------------------------------

        private sealed class CoopSessionFixture
        {
            public ShiftSessionController Session;
            public CoopRuntimeRig Rig;
            public BusController Player1Bus;
            public BusController Player2Bus;
            public CameraFollow Player1Camera;
            public CameraFollow Player2Camera;
        }

        private sealed class SinglePlayerFixture
        {
            public ShiftSessionController Session;
            public BusController Bus;
            public CameraFollow CameraFollow;
        }

        private sealed class SyntheticHud
        {
            public GameObject Root;
            public DrivingHUDController Hud;
            public TMP_Text InfoPassengers;
            public TMP_Text InfoRemainingStops;
        }
    }
}
