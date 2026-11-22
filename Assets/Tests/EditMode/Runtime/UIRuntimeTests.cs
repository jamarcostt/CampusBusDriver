using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests unitarios de EditMode para los controladores de UI y HUD (INT-01, INT-03, INT-10, INT-12, JUG-08).
    /// </summary>
    [TestFixture]
    public class UIRuntimeTests
    {
        private List<GameObject> _createdObjects;
        private Font _testFont;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();

            _testFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_testFont == null)
            {
                _testFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private Text CreateTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            _createdObjects.Add(go);
            var text = go.GetComponent<Text>();
            text.font = _testFont;
            return text;
        }

        private Button CreateButtonObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            _createdObjects.Add(go);
            return go.GetComponent<Button>();
        }

        private GameObject CreatePanelObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go;
        }

        private (ShiftSessionController session, BusController bus, BusDoorController door) CreateSimulationRig()
        {
            var busGo = new GameObject("TestBus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);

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
        public void DrivingHUDController_RefreshAll_FormatsAllMetricsCorrectly()
        {
            var (session, bus, door) = CreateSimulationRig();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var speedText = CreateTextObject("SpeedText");
            var clockText = CreateTextObject("ClockText");
            var occupancyText = CreateTextObject("OccupancyText");
            var doorsText = CreateTextObject("DoorsText");
            var nextStopText = CreateTextObject("NextStopText");

            hud.SetReferences(session, bus, door, speedText, clockText, occupancyText, doorsText, nextStopText);

            Assert.That(hud.SpeedometerText.text, Does.Contain("0 km/h").And.Contain("RPM"));
            Assert.That(hud.ClockText.text, Does.Contain("09:00"));
            Assert.That(hud.ClockText.text, Does.Contain("Restante:"));
            Assert.That(hud.OccupancyText.text, Does.Contain("Pasajeros: 0 / 40"));
            Assert.That(hud.DoorsStateText.text, Does.Contain("Puertas: CERRADAS"));
            Assert.That(hud.NextStopText.text, Does.Contain("Próxima parada: LC-01 Cánovas"));
        }

        [Test]
        public void DrivingHUDController_DoorToggle_UpdatesDoorsTextReactively()
        {
            var (session, bus, door) = CreateSimulationRig();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var doorsText = CreateTextObject("DoorsText");
            hud.SetReferences(session, bus, door, null, null, null, doorsText, null);

            Assert.That(doorsText.text, Does.Contain("CERRADAS"));

            door.ToggleDoors();
            Assert.That(doorsText.text, Does.Contain("ABIERTAS"));

            door.ToggleDoors();
            Assert.That(doorsText.text, Does.Contain("CERRADAS"));
        }

        [Test]
        public void DrivingHUDController_DisplaysDifferentialPassengerCounter_WhenDoorsOpenInStop()
        {
            var (session, bus, door) = CreateSimulationRig();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var occupancyText = CreateTextObject("OccupancyText");
            hud.SetReferences(session, bus, door, null, null, occupancyText, null, null);

            var stopGo = new GameObject("StopZone", typeof(BoxCollider));
            _createdObjects.Add(stopGo);
            var trigger = stopGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", stopGo.transform);
            session.RegisterStopTrigger(trigger);

            // 1. Con puertas cerradas fuera de parada: formato estándar sin diferencial
            Assert.That(occupancyText.text, Is.EqualTo("Pasajeros: 0 / 40"));
            Assert.That(hud.BoardedThisStop, Is.EqualTo(0));
            Assert.That(hud.AlightedThisStop, Is.EqualTo(0));

            // Simular entrada a parada: mientras las puertas sigan cerradas, no muestra diferencial
            trigger.SimulateEnter(bus);
            Assert.That(session.CurrentStopIndex, Is.EqualTo(0));
            Assert.That(occupancyText.text, Is.EqualTo("Pasajeros: 0 / 40"));

            // 2. Abrir puertas en parada: se activa la visualización del diferencial (+0 / -0)
            door.OpenDoors();
            Assert.That(door.AreDoorsOpen, Is.True);
            Assert.That(occupancyText.text, Is.EqualTo("Pasajeros: 0 / 40 (+0 / -0)"));

            // 3. Simular eventos de pasajeros: +2 suben, -1 baja
            session.TriggerPassengersBoardedForTest(0, new BoardingResult(BoardingOutcome.Boarded, 2, 5));
            Assert.That(hud.BoardedThisStop, Is.EqualTo(2));
            Assert.That(occupancyText.text, Does.Contain("(+2 / -0)"));

            session.TriggerPassengersAlightedForTest(0, new AlightingResult(1, 1));
            Assert.That(hud.AlightedThisStop, Is.EqualTo(1));
            Assert.That(occupancyText.text, Does.Contain("(+2 / -1)"));

            // 4. Cerrar puertas: el diferencial se oculta de nuevo
            door.CloseDoors();
            Assert.That(door.AreDoorsOpen, Is.False);
            Assert.That(occupancyText.text, Does.Not.Contain("(+"));

            // 5. Volver a abrir puertas en la misma parada: reaparece el acumulado
            door.OpenDoors();
            Assert.That(occupancyText.text, Does.Contain("(+2 / -1)"));

            // 6. Completar visita de parada: se resetean los contadores locales
            session.TriggerStopVisitCompletedForTest(new StopVisitResult(0, StopVerdicts.Good));
            Assert.That(hud.BoardedThisStop, Is.EqualTo(0));
            Assert.That(hud.AlightedThisStop, Is.EqualTo(0));
            Assert.That(occupancyText.text, Does.Contain("(+0 / -0)"));

            // Al cerrar puertas tras completar parada: vuelve a formato limpio
            door.CloseDoors();
            Assert.That(occupancyText.text, Is.EqualTo("Pasajeros: 0 / 40"));
        }

        [Test]
        public void PauseMenuController_PauseAndResume_TogglesPanelAndModifiesTimeScale()
        {
            var (session, _, _) = CreateSimulationRig();

            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();

            var panel = CreatePanelObject("PausePanel");
            var resumeBtn = CreateButtonObject("ResumeBtn");
            var restartBtn = CreateButtonObject("RestartBtn");
            var abandonBtn = CreateButtonObject("AbandonBtn");

            pauseController.SetReferences(session, panel, resumeBtn, restartBtn, abandonBtn, null);
            panel.SetActive(false);

            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            pauseController.Pause();
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            pauseController.Resume();
            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void PauseMenuController_Abandon_RestoresTimeScaleAndTriggersAbandonmentPenalty()
        {
            var (session, _, _) = CreateSimulationRig();

            var summaryGo = new GameObject("SummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();

            var summaryPanel = CreatePanelObject("SummaryPanel");
            var summaryTitle = CreateTextObject("SummaryTitle");
            var summaryPassengers = CreateTextObject("SummaryPassengers");
            var summaryIncidents = CreateTextObject("SummaryIncidents");
            var summaryReputation = CreateTextObject("SummaryReputation");
            var summaryContinueBtn = CreateButtonObject("ContinueBtn");

            summaryUI.SetReferences(session, summaryPanel, summaryTitle, summaryPassengers, summaryIncidents, summaryReputation, summaryContinueBtn);

            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();

            var pausePanel = CreatePanelObject("PausePanel");
            var resumeBtn = CreateButtonObject("ResumeBtn");
            var restartBtn = CreateButtonObject("RestartBtn");
            var abandonBtn = CreateButtonObject("AbandonBtn");

            pauseController.SetReferences(session, pausePanel, resumeBtn, restartBtn, abandonBtn, summaryUI);

            pauseController.Pause();
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            double repBefore = session.CurrentReputation;
            pauseController.Abandon();

            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(pausePanel.activeSelf, Is.False);
            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(summaryTitle.text, Does.Contain("JORNADA ABANDONADA"));
            Assert.That(session.CurrentReputation, Is.LessThan(repBefore));
        }

        [Test]
        public void ShiftSummaryUI_ShowSummary_PopulatesAllTextElementsCorrectly()
        {
            var (session, _, _) = CreateSimulationRig();

            var summaryGo = new GameObject("SummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();

            var summaryPanel = CreatePanelObject("SummaryPanel");
            var summaryTitle = CreateTextObject("SummaryTitle");
            var summaryPassengers = CreateTextObject("SummaryPassengers");
            var summaryIncidents = CreateTextObject("SummaryIncidents");
            var summaryReputation = CreateTextObject("SummaryReputation");
            var summaryContinueBtn = CreateButtonObject("ContinueBtn");

            summaryUI.SetReferences(session, summaryPanel, summaryTitle, summaryPassengers, summaryIncidents, summaryReputation, summaryContinueBtn);

            var eval = new ReputationEvaluation(
                passengerComponent: 12.0,
                incidentComponent: -4.0,
                rawDelta: 8.0,
                clampedDelta: 8.0,
                previousReputation: 50.0,
                newReputation: 58.0);

            var passengerSummary = new ShiftPassengerSummary(
                totalGenerated: 100,
                objective: 75,
                transported: 82,
                notTransported: 18,
                stillOnBoard: 4,
                stillWaiting: 14,
                objectiveMet: true);

            var tally = new IncidentTally(
                mispositionedStops: 1,
                improperDepartures: 0,
                skippedStops: 0,
                collisions: 2,
                pedestrianRunOvers: 0,
                speedingEpisodes: 1);

            summaryUI.ShowSummary(eval, passengerSummary, tally, abandoned: false);

            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(summaryTitle.text, Does.Contain("RESUMEN DE JORNADA"));
            Assert.That(summaryPassengers.text, Does.Contain("82 / 75 (CUMPLIDO)"));
            Assert.That(summaryPassengers.text, Does.Contain("No transportados: 18"));
            Assert.That(summaryIncidents.text, Does.Contain("Choques: 2"));
            Assert.That(summaryIncidents.text, Does.Contain("Paradas mal posicionadas: 1"));
            Assert.That(summaryIncidents.text, Does.Contain("Excesos de velocidad: 1"));
            Assert.That(summaryIncidents.text, Does.Contain("Total incidentes: 4"));
            Assert.That(summaryReputation.text, Does.Contain("Reputación inicial: 50.0"));
            Assert.That(summaryReputation.text, Does.Contain("Variación: +8.0 pts"));
            Assert.That(summaryReputation.text, Does.Contain("Reputación final: 58.0"));
        }

        [Test]
        public void StartShiftPromptUI_StartShift_HidesPanelAndStartsSession()
        {
            var (session, _, _) = CreateSimulationRig();

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            var panel = CreatePanelObject("PromptPanel");
            var promptText = CreateTextObject("PromptText");
            var startBtn = CreateButtonObject("StartBtn");

            promptUI.SetReferences(session, panel, promptText, startBtn);

            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(promptText.text, Does.Contain("LÍNEA CAMPUS"));
            Assert.That(session.IsShiftActive, Is.False);

            promptUI.StartShift();

            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(session.IsShiftActive, Is.True);
        }

        [Test]
        public void PauseMenuController_TogglePause_AlternatesStateAndTimescale()
        {
            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();

            var panel = CreatePanelObject("PausePanel");
            pauseController.SetReferences(null, panel, null, null, null, null);
            panel.SetActive(false);

            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void DrivingHUDController_WithoutControllers_FormatsFallbackGracefully()
        {
            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var speedText = CreateTextObject("SpeedText");
            var clockText = CreateTextObject("ClockText");
            var occupancyText = CreateTextObject("OccupancyText");
            var doorsText = CreateTextObject("DoorsText");
            var nextStopText = CreateTextObject("NextStopText");

            hud.SetReferences(null, null, null, speedText, clockText, occupancyText, doorsText, nextStopText);

            Assert.That(hud.SpeedometerText.text, Does.Contain("0 km/h").And.Contain("RPM"));
            Assert.That(hud.ClockText.text, Is.EqualTo("--:-- | Restante: --"));
            Assert.That(hud.OccupancyText.text, Is.EqualTo("Pasajeros: 0 / 40"));
            Assert.That(hud.DoorsStateText.text, Is.EqualTo("Puertas: CERRADAS"));
            Assert.That(hud.NextStopText.text, Is.EqualTo("Línea: Sin datos"));
        }

        [Test]
        public void StartShiftPromptUI_SubsequentStart_IsIdempotent()
        {
            var (session, _, _) = CreateSimulationRig();

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            var panel = CreatePanelObject("PromptPanel");
            var promptText = CreateTextObject("PromptText");
            var startBtn = CreateButtonObject("StartBtn");

            promptUI.SetReferences(session, panel, promptText, startBtn);

            promptUI.StartShift();
            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);

            // Segunda llamada no debe arrojar excepción ni reiniciar
            Assert.DoesNotThrow(() => promptUI.StartShift());
            Assert.That(promptUI.HasStarted, Is.True);
        }

        [Test]
        public void PauseMenuController_WithStartPromptActive_BlocksPauseUntilStarted()
        {
            var (session, _, _) = CreateSimulationRig();

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();
            var promptPanel = CreatePanelObject("PromptPanel");
            var promptText = CreateTextObject("PromptText");
            var startBtn = CreateButtonObject("StartBtn");
            promptUI.SetReferences(session, promptPanel, promptText, startBtn);

            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();
            var pausePanel = CreatePanelObject("PausePanel");
            pauseController.SetReferences(session, pausePanel, null, null, null, null, promptUI);

            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(pauseController.StartPromptUI, Is.SameAs(promptUI));

            // Simular inicio del turno
            promptUI.StartShift();
            Assert.That(promptUI.HasStarted, Is.True);

            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.True);
        }
    }
}
