using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Help;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Powertrain;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stops;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests unitarios de EditMode para los controladores de UI y HUD (INT-01, INT-03, INT-10, INT-12, JUG-08).
    /// </summary>
    [TestFixture]
    public class UIRuntimeTests
    {
        private List<GameObject> _createdObjects;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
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

        private TMP_Text CreateTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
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

        private Image CreateImageObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go.GetComponent<Image>();
        }

        private LedDotMatrixDisplay CreateLedDisplayObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LedDotMatrixDisplay));
            _createdObjects.Add(go);
            var displayText = CreateTextObject(name + "_Text");
            displayText.transform.SetParent(go.transform, false);
            var led = go.GetComponent<LedDotMatrixDisplay>();
            led.ConfigureReferences(null, displayText);
            return led;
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

            Assert.That(hud.SpeedometerText.text, Does.Contain("0 km/h").And.Contain("[N]").And.Not.Contain("RPM"));
            Assert.That(hud.ClockText.text, Does.Contain("15:00"));
            Assert.That(hud.ClockText.text, Does.Contain("Restante:"));
            Assert.That(hud.OccupancyText.text, Does.Contain("Pasajeros: 0 / 40"));
            Assert.That(hud.DoorsStateText.text, Does.Contain("Puertas: CERRADAS"));
            Assert.That(hud.NextStopText.text, Does.Contain("Próxima parada: LC-01 Plaza de América (parada taxis)"));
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
        public void StartShiftPromptUI_CountdownSequence_ShowsDigitsThenStartsSessionAndHidesOverlay()
        {
            var (session, _, _) = CreateSimulationRig();

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            var countdownPanel = CreatePanelObject("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            var countdownText = CreateTextObject("Text_CountdownValue");
            countdownText.transform.SetParent(countdownPanel.transform, false);

            promptUI.SetReferences(
                session,
                null,
                null,
                null,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownGroup,
                countdownText: countdownText);

            promptUI.BeginCountdownForTest();

            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(session.IsShiftActive, Is.False);

            // 1.0 s carga + 3.0 s ("3", "2", "1") -> entra en "¡YA!"
            for (int i = 0; i < 41; i++)
            {
                promptUI.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(countdownPanel.activeSelf, Is.True);
            Assert.That(countdownText.text, Is.EqualTo("¡YA!"));

            // Terminar "¡YA!" -> oculta el overlay
            for (int i = 0; i < 9; i++)
            {
                promptUI.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(countdownGroup.alpha, Is.EqualTo(0f).Within(1e-4f));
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

            Assert.That(hud.SpeedometerText.text, Does.Contain("0 km/h").And.Contain("[N]").And.Not.Contain("RPM"));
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

            var countdownPanel = CreatePanelObject("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            var countdownText = CreateTextObject("Text_CountdownValue");

            promptUI.SetReferences(
                session,
                null,
                null,
                null,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownGroup,
                countdownText: countdownText);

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
            var countdownPanel = CreatePanelObject("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            var countdownText = CreateTextObject("Text_CountdownValue");
            promptUI.SetReferences(
                session,
                null,
                null,
                null,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownGroup,
                countdownText: countdownText);

            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();
            var pausePanel = CreatePanelObject("PausePanel");
            pauseController.SetReferences(session, pausePanel, null, null, null, null, promptUI);
            pausePanel.SetActive(false);

            promptUI.BeginCountdownForTest();
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(pauseController.StartPromptUI, Is.SameAs(promptUI));

            // Bloqueado antes de "¡YA!"
            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(pausePanel.activeSelf, Is.False);

            // Avanzar hasta "¡YA!"
            for (int i = 0; i < 41; i++)
            {
                promptUI.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(promptUI.HasStarted, Is.True);

            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.True);
        }

        [Test]
        public void DrivingHUDController_SetHudVisualReferences_FormatsSpeedometerArcClockLedAndDoors()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.StartShift();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var clockText = CreateTextObject("ClockText");
            var speedValueText = CreateTextObject("SpeedValueText");
            var speedUnitText = CreateTextObject("SpeedUnitText");
            var gearText = CreateTextObject("GearText");
            var speedArcFill = CreateImageObject("SpeedArcFill");
            speedArcFill.type = Image.Type.Filled;
            var remainingClockText = CreateTextObject("RemainingClockText");
            var nextStopHeaderText = CreateTextObject("NextStopHeaderText");
            var nextStopLedDisplay = CreateLedDisplayObject("NextStopLedDisplay");
            var doorIndicatorLight = CreateImageObject("DoorIndicatorLight");

            hud.SetReferences(session, bus, door, null, clockText, null, null, null);
            hud.SetHudVisualReferences(
                speedValueText,
                speedUnitText,
                gearText,
                speedArcFill,
                remainingClockText,
                nextStopHeaderText,
                nextStopLedDisplay,
                doorIndicatorLight);

            Assert.That(DrivingHUDController.SpeedArcStartFill, Is.EqualTo(1f / 6f).Within(1e-5f));
            Assert.That(DrivingHUDController.SpeedArcEndFill, Is.EqualTo(5f / 6f).Within(1e-5f));

            Assert.That(hud.SpeedValueText, Is.SameAs(speedValueText));
            Assert.That(hud.SpeedUnitText, Is.SameAs(speedUnitText));
            Assert.That(hud.GearText, Is.SameAs(gearText));
            Assert.That(hud.SpeedArcFill, Is.SameAs(speedArcFill));
            Assert.That(hud.RemainingClockText, Is.SameAs(remainingClockText));
            Assert.That(hud.NextStopHeaderText, Is.SameAs(nextStopHeaderText));
            Assert.That(hud.NextStopLedDisplay, Is.SameAs(nextStopLedDisplay));
            Assert.That(hud.DoorIndicatorLight, Is.SameAs(doorIndicatorLight));

            // Velocímetro sin RPM + arco en reposo
            Assert.That(hud.SpeedValueText.text, Is.EqualTo("0").And.Not.Contain("RPM"));
            Assert.That(hud.SpeedUnitText.text, Is.EqualTo("KM/H"));
            Assert.That(hud.GearText.text, Is.EqualTo("N"));
            Assert.That(
                hud.SpeedArcFill.fillAmount,
                Is.InRange(DrivingHUDController.SpeedArcStartFill, DrivingHUDController.SpeedArcEndFill));
            Assert.That(hud.SpeedArcFill.fillAmount, Is.EqualTo(DrivingHUDController.SpeedArcStartFill).Within(1e-4f));

            // Reloj principal ("HH:mm") y tiempo restante separado ("Restan X h YY min" / "Restan YY min")
            Assert.That(hud.ClockText.text, Is.EqualTo("15:00"));
            Assert.That(hud.RemainingClockText.text, Is.EqualTo("Restan 3 h 00 min"));

            double gameMinutesPerRealSecond = session.GameplayTuning.Shift.GameMinutesPerRealSecond;
            session.Clock.Advance(12.0 / gameMinutesPerRealSecond);
            Assert.That(hud.ClockText.text, Is.EqualTo("15:12"));
            Assert.That(hud.RemainingClockText.text, Is.EqualTo("Restan 2 h 48 min"));

            session.Clock.Advance(123.0 / gameMinutesPerRealSecond);
            Assert.That(hud.ClockText.text, Is.EqualTo("17:15"));
            Assert.That(hud.RemainingClockText.text, Is.EqualTo("Restan 45 min"));

            // Display LED de próxima parada en mayúsculas
            var esCulture = CultureInfo.GetCultureInfo("es-ES");
            Assert.That(hud.NextStopHeaderText.text, Is.EqualTo("PRÓXIMA PARADA"));
            Assert.That(hud.NextStopLedDisplay.CurrentText, Does.Contain("LC-01").And.Contain("PLAZA DE AMÉRICA (PARADA TAXIS)"));
            Assert.That(hud.NextStopLedDisplay.CurrentText, Is.EqualTo(hud.NextStopLedDisplay.CurrentText.ToUpper(esCulture)));

            var stopGo = new GameObject("StopZone", typeof(BoxCollider));
            _createdObjects.Add(stopGo);
            var trigger = stopGo.AddComponent<StopZoneTrigger>();
            trigger.Configure(0, "LC-01", "Cánovas", stopGo.transform);
            session.RegisterStopTrigger(trigger);
            trigger.SimulateEnter(bus);
            hud.RefreshAll();

            Assert.That(hud.NextStopHeaderText.text, Is.EqualTo("EN PARADA"));
            Assert.That(hud.NextStopLedDisplay.CurrentText, Does.Contain("LC-01").And.Contain("PLAZA DE AMÉRICA (PARADA TAXIS)"));
            Assert.That(hud.NextStopLedDisplay.CurrentText, Is.EqualTo(hud.NextStopLedDisplay.CurrentText.ToUpper(esCulture)));

            // Luz indicadora de puertas: colores distintos entre cerradas y abiertas
            Color closedColor = hud.DoorIndicatorLight.color;
            Assert.That(closedColor, Is.EqualTo(hud.Theme.BusGreenSoft));

            door.OpenDoors();
            Color openColor = hud.DoorIndicatorLight.color;
            Assert.That(openColor, Is.EqualTo(hud.Theme.SignalAmber));
            Assert.That(openColor, Is.Not.EqualTo(closedColor));

            door.CloseDoors();
            Assert.That(hud.DoorIndicatorLight.color, Is.EqualTo(closedColor));
        }

        [Test]
        public void DrivingHUDController_VisualSpeedAndGear_UpdatesArcFillAndCompactGears()
        {
            var (session, bus, door) = CreateSimulationRig();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var speedValueText = CreateTextObject("SpeedValueText");
            var speedUnitText = CreateTextObject("SpeedUnitText");
            var gearText = CreateTextObject("GearText");
            var speedArcFill = CreateImageObject("SpeedArcFill");
            speedArcFill.type = Image.Type.Filled;

            hud.SetReferences(session, bus, door, null, null, null, null, null);
            hud.SetHudVisualReferences(
                speedValueText,
                speedUnitText,
                gearText,
                speedArcFill,
                null,
                null,
                null,
                null);

            // Drive (D1 -> "1") a 54 km/h (15 m/s)
            bus.Transmission.SetMode(TransmissionMode.Drive);
            bus.Rigidbody.linearVelocity = new Vector3(0f, 0f, 15f);
            hud.RefreshAll();

            float expectedT = Mathf.Clamp01(54f / bus.EffectiveMaxSpeedKmh);
            float expectedFill = Mathf.Lerp(
                DrivingHUDController.SpeedArcStartFill,
                DrivingHUDController.SpeedArcEndFill,
                expectedT);

            Assert.That(hud.GearText.text, Is.EqualTo("1"));
            Assert.That(hud.SpeedValueText.text, Is.EqualTo("54").And.Not.Contain("RPM"));
            Assert.That(
                hud.SpeedArcFill.fillAmount,
                Is.InRange(DrivingHUDController.SpeedArcStartFill, DrivingHUDController.SpeedArcEndFill));
            Assert.That(hud.SpeedArcFill.fillAmount, Is.EqualTo(expectedFill).Within(1e-3f));

            // Reverse ("R") a 18 km/h (-5 m/s)
            bus.Transmission.SetMode(TransmissionMode.Reverse);
            bus.Rigidbody.linearVelocity = new Vector3(0f, 0f, -5f);
            hud.RefreshAll();

            Assert.That(hud.GearText.text, Is.EqualTo("R"));
            Assert.That(hud.SpeedValueText.text, Is.EqualTo("18"));

            // Clamping por encima de velocidad máxima -> SpeedArcEndFill
            bus.Transmission.SetMode(TransmissionMode.Drive);
            bus.Rigidbody.linearVelocity = new Vector3(0f, 0f, 40f);
            hud.RefreshAll();

            Assert.That(hud.SpeedArcFill.fillAmount, Is.EqualTo(DrivingHUDController.SpeedArcEndFill).Within(1e-4f));
        }

        [Test]
        public void DrivingHUDController_VisualWidgetsWithoutControllers_FormatsFallbackGracefully()
        {
            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var clockText = CreateTextObject("ClockText");
            var speedValueText = CreateTextObject("SpeedValueText");
            var speedUnitText = CreateTextObject("SpeedUnitText");
            var gearText = CreateTextObject("GearText");
            var speedArcFill = CreateImageObject("SpeedArcFill");
            speedArcFill.type = Image.Type.Filled;
            var remainingClockText = CreateTextObject("RemainingClockText");
            var nextStopHeaderText = CreateTextObject("NextStopHeaderText");
            var nextStopLedDisplay = CreateLedDisplayObject("NextStopLedDisplay");
            var doorIndicatorLight = CreateImageObject("DoorIndicatorLight");

            hud.SetReferences(null, null, null, null, clockText, null, null, null);
            hud.SetHudVisualReferences(
                speedValueText,
                speedUnitText,
                gearText,
                speedArcFill,
                remainingClockText,
                nextStopHeaderText,
                nextStopLedDisplay,
                doorIndicatorLight);

            var esCulture = CultureInfo.GetCultureInfo("es-ES");
            Assert.That(hud.SpeedValueText.text, Is.EqualTo("0").And.Not.Contain("RPM"));
            Assert.That(hud.SpeedUnitText.text, Is.EqualTo("KM/H"));
            Assert.That(hud.GearText.text, Is.EqualTo("N"));
            Assert.That(hud.SpeedArcFill.fillAmount, Is.EqualTo(DrivingHUDController.SpeedArcStartFill).Within(1e-4f));
            Assert.That(hud.ClockText.text, Is.EqualTo("--:--"));
            Assert.That(hud.RemainingClockText.text, Is.Not.Null.And.Not.Empty);
            Assert.That(hud.NextStopHeaderText.text, Is.Not.Null.And.Not.Empty);
            Assert.That(hud.NextStopLedDisplay.CurrentText, Is.Not.Null.And.Not.Empty);
            Assert.That(hud.NextStopLedDisplay.CurrentText, Is.EqualTo(hud.NextStopLedDisplay.CurrentText.ToUpper(esCulture)));
            Assert.That(hud.DoorIndicatorLight.color, Is.EqualTo(hud.Theme.BusGreenSoft));
        }

        [Test]
        public void StartShiftPromptUI_CountdownWithoutDailyEventText_StartsShiftWithoutExceptions()
        {
            var (session, _, _) = CreateSimulationRig();

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            var countdownPanel = CreatePanelObject("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            var countdownText = CreateTextObject("Text_CountdownValue");

            Assert.DoesNotThrow(() =>
            {
                promptUI.SetReferences(
                    session,
                    null,
                    null,
                    null,
                    countdownPanel: countdownPanel,
                    countdownCanvasGroup: countdownGroup,
                    countdownText: countdownText);
                promptUI.RefreshDailyEventDisplay();
            });

            Assert.DoesNotThrow(() => promptUI.BeginCountdownForTest());

            Assert.That(promptUI.DailyEventText, Is.Null);
            Assert.That(promptUI.CountdownPanel, Is.SameAs(countdownPanel));
            Assert.That(promptUI.CountdownText, Is.SameAs(countdownText));
            Assert.That(promptUI.StartButton, Is.Null);
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(session.IsShiftActive, Is.False);

            Assert.DoesNotThrow(() =>
            {
                for (int i = 0; i < 41; i++)
                {
                    promptUI.AdvanceCountdownForTest(0.10f);
                }
            });

            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);
        }

        [Test]
        public void PauseMenuController_OpenHelpAndReturnFromHelp_PreservesPauseStateAndTogglesPanels()
        {
            var (session, _, _) = CreateSimulationRig();

            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();

            var pausePanel = CreatePanelObject("PausePanel");
            var resumeBtn = CreateButtonObject("ResumeBtn");
            var restartBtn = CreateButtonObject("RestartBtn");
            var abandonBtn = CreateButtonObject("AbandonBtn");
            var helpBtn = CreateButtonObject("HelpBtn");

            var helpGo = new GameObject("HelpController");
            _createdObjects.Add(helpGo);
            var helpController = helpGo.AddComponent<HelpPanelController>();
            var helpPanel = CreatePanelObject("HelpPanel");
            var backBtn = CreateButtonObject("HelpBackBtn");
            var startFromHelpBtn = CreateButtonObject("HelpStartShiftBtn");
            var footer = CreatePanelObject("HelpFooter");
            var toggleGo = new GameObject("DontShowToggle", typeof(RectTransform), typeof(Toggle));
            _createdObjects.Add(toggleGo);
            var dontShowToggle = toggleGo.GetComponent<Toggle>();

            helpController.SetReferences(
                helpPanel,
                null,
                backBtn,
                startFromHelpBtn,
                footer,
                dontShowToggle,
                null,
                new InMemorySaveGameRepository());

            pauseController.SetReferences(
                session,
                pausePanel,
                resumeBtn,
                restartBtn,
                abandonBtn,
                null,
                null,
                null,
                helpBtn,
                helpController);

            pauseController.Pause();
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            helpBtn.onClick.Invoke();

            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.False);
            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(helpController.CurrentSnapshot.Mode, Is.EqualTo(HelpPanelMode.PauseMenu));
            Assert.That(helpPanel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            backBtn.onClick.Invoke();

            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(helpPanel.activeSelf, Is.False);
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
        }

        [Test]
        public void PauseMenuController_TogglePause_WhileHelpIsOpen_IsIgnored()
        {
            var pauseGo = new GameObject("PauseController");
            _createdObjects.Add(pauseGo);
            var pauseController = pauseGo.AddComponent<PauseMenuController>();

            var pausePanel = CreatePanelObject("PausePanel");
            var helpBtn = CreateButtonObject("HelpBtn");

            var helpGo = new GameObject("HelpController");
            _createdObjects.Add(helpGo);
            var helpController = helpGo.AddComponent<HelpPanelController>();
            var helpPanel = CreatePanelObject("HelpPanel");
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repo.SaveSettings(settings);

            helpController.SetReferences(helpPanel, null, null, null, null, null, null, repo);
            pauseController.SetReferences(null, pausePanel, null, null, null, null, null, null, helpBtn, helpController);

            // Caso 1: Ayuda abierta desde Pausa -> TogglePause no debe reanudar ni cerrar ayuda
            pauseController.Pause();
            pauseController.OpenHelp();
            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            pauseController.TogglePause();
            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(pauseController.IsPaused, Is.True);
            Assert.That(pausePanel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            helpController.ForceCloseSilently();
            pauseController.Resume();

            // Caso 2: Ayuda abierta en ShiftStart -> TogglePause no debe pausar
            Assert.That(helpController.TryOpenAtShiftStart(), Is.True);
            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(pauseController.IsPaused, Is.False);

            pauseController.TogglePause();
            Assert.That(pauseController.IsPaused, Is.False);
            Assert.That(pausePanel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void DrivingHUDController_SetAnalogClockReference_UpdatesAnalogWidgetAlongsideDigitalClock()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.StartShift();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();

            var clockText = CreateTextObject("ClockText");
            var remainingClockText = CreateTextObject("RemainingClockText");

            var clockRoot = new GameObject("Panel_ShiftClock", typeof(RectTransform), typeof(AnalogShiftClockWidget));
            _createdObjects.Add(clockRoot);
            var remainingSector = CreateImageObject("Img_ShiftRemainingSector");
            remainingSector.type = Image.Type.Filled;
            remainingSector.fillMethod = Image.FillMethod.Radial360;
            remainingSector.fillOrigin = (int)Image.Origin360.Top;
            remainingSector.fillClockwise = true;
            var elapsedSector = CreateImageObject("Img_ShiftElapsedSector");
            elapsedSector.type = Image.Type.Filled;
            elapsedSector.fillMethod = Image.FillMethod.Radial360;
            elapsedSector.fillOrigin = (int)Image.Origin360.Top;
            elapsedSector.fillClockwise = true;
            var hand = CreateImageObject("Hand_ShiftMinute").rectTransform;

            var analogClock = clockRoot.GetComponent<AnalogShiftClockWidget>();
            analogClock.ConfigureReferences(null, null, remainingSector, elapsedSector, null, null, null, null, hand, null);

            hud.SetReferences(session, bus, door, null, clockText, null, null, null);
            hud.SetHudVisualReferences(null, null, null, null, remainingClockText, null, null, null);
            hud.SetAnalogClockReference(analogClock);

            Assert.That(hud.AnalogShiftClock, Is.SameAs(analogClock));
            Assert.That(clockText.text, Is.EqualTo("15:00"));
            Assert.That(remainingSector.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(elapsedSector.fillAmount, Is.EqualTo(0.0f).Within(1e-4f));

            session.Clock.Advance(600.0); // 90 min de juego (50%)

            Assert.That(clockText.text, Is.EqualTo("16:30"));
            Assert.That(remainingClockText.text, Is.EqualTo("Restan 1 h 30 min"));
            Assert.That(remainingSector.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(elapsedSector.fillAmount, Is.EqualTo(0.125f).Within(1e-4f));
        }
    }
}
