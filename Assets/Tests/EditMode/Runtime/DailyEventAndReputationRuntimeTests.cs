using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas de integración en EditMode para eventos diarios y motor de reputación de 4 componentes (JUG-09, JUG-10, REP-04, REP-07, REP-08).
    /// </summary>
    [TestFixture]
    public sealed class DailyEventAndReputationRuntimeTests
    {
        private const double Tolerance = 1e-6;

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

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        private TMP_Text CreateTmpTextObject(string name)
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

        private (ShiftSessionController session, BusController bus, BusDoorController door) CreateSimulationRig(
            string dailyEventId = "NONE",
            int seed = 42,
            bool initializeNow = true)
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

            if (initializeNow)
            {
                session.Initialize(seed: seed, dailyEventId: dailyEventId);
            }

            return (session, bus, door);
        }

        [Test]
        public void ShiftSessionController_InitializeWithFreeTransit_EmitsEventAndIncreasesPassengerDemand()
        {
            var (baselineSession, _, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (eventSession, _, _) = CreateSimulationRig(initializeNow: false);

            DailyEventDefinition emittedEvent = null;
            int emitCount = 0;
            eventSession.OnDailyEventSelected += ev =>
            {
                emittedEvent = ev;
                emitCount++;
            };

            eventSession.Initialize(seed: 42, dailyEventId: "FREE_TRANSIT");

            Assert.That(emitCount, Is.EqualTo(1));
            Assert.That(emittedEvent, Is.Not.Null);
            Assert.That(emittedEvent.Id, Is.EqualTo("FREE_TRANSIT"));
            Assert.That(eventSession.ActiveDailyEvent.Id, Is.EqualTo("FREE_TRANSIT"));
            Assert.That(eventSession.Passengers.TotalGenerated, Is.GreaterThan(baselineSession.Passengers.TotalGenerated));
            Assert.That(eventSession.Passengers.Objective, Is.GreaterThan(baselineSession.Passengers.Objective));
        }

        [Test]
        public void ShiftSessionController_InitializeWithRainyDay_ReducesSpeedLimitAndPedestrianActivity()
        {
            var (baselineSession, _, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (rainySession, _, _) = CreateSimulationRig(dailyEventId: "RAINY_DAY", seed: 42);

            Assert.That(rainySession.ActiveDailyEvent.Id, Is.EqualTo("RAINY_DAY"));
            Assert.That(
                rainySession.EffectiveSpeedingLimitKmh,
                Is.EqualTo(baselineSession.EffectiveSpeedingLimitKmh - 15.0).Within(Tolerance));
            Assert.That(rainySession.PedestrianActivityMultiplier, Is.EqualTo(0.85).Within(Tolerance));
        }

        [Test]
        public void CrossingPedestrianController_WithUniversityFestival_AdvancesFasterThanBaseline()
        {
            var (baselineSession, _, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (festivalSession, _, _) = CreateSimulationRig(dailyEventId: "UNIVERSITY_FESTIVAL", seed: 42);

            baselineSession.StartShift();
            festivalSession.StartShift();

            Assert.That(festivalSession.PedestrianActivityMultiplier, Is.EqualTo(1.5).Within(Tolerance));

            GameObject normalPedGo = LowPolyNpcVisual.CreateBasicLowPolyNpc("NormalPedestrian", null, null, null, Color.white);
            _createdObjects.Add(normalPedGo);
            var normalPed = normalPedGo.AddComponent<CrossingPedestrianController>();
            normalPed.Configure(baselineSession, new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 0f));

            GameObject festivalPedGo = LowPolyNpcVisual.CreateBasicLowPolyNpc("FestivalPedestrian", null, null, null, Color.yellow);
            _createdObjects.Add(festivalPedGo);
            var festivalPed = festivalPedGo.AddComponent<CrossingPedestrianController>();
            festivalPed.Configure(festivalSession, new Vector3(-4f, 0f, 0f), new Vector3(4f, 0f, 0f));

            // Primer paso para superar WaitingAtCurb (1.5 s) en ambos modelos.
            normalPed.AdvanceStep(1.5f);
            festivalPed.AdvanceStep(1.5f);

            // Segundo paso ya en fase Crossing para comparar el desplazamiento efectivo.
            normalPed.AdvanceStep(1.0f);
            festivalPed.AdvanceStep(1.0f);

            Assert.That(festivalPed.Model.Progress01, Is.GreaterThan(normalPed.Model.Progress01));
            Assert.That(festivalPed.Model.Progress01, Is.EqualTo(normalPed.Model.Progress01 * 1.5).Within(1e-5));
        }

        [Test]
        public void ShiftSessionController_OnShiftFinishedWithRedZoneStressAndDailyEvent_PopulatesAllFourReputationComponents()
        {
            var (session, _, _) = CreateSimulationRig(dailyEventId: "FREE_TRANSIT", seed: 42);
            session.StartShift();

            // Tres atropellos llevan el estrés a 90 (zona roja) y generan incidentes reales.
            session.RecordPedestrianRunOver("Atropello de prueba 1");
            session.RecordPedestrianRunOver("Atropello de prueba 2");
            session.RecordPedestrianRunOver("Atropello de prueba 3");
            Assert.That(session.CurrentStressZone, Is.EqualTo(StressThresholdZone.Red));

            // Acumular 4 segundos reales en zona roja.
            session.Stress.Advance(4.0, isSpeeding: false);
            Assert.That(session.RedZoneStressSeconds, Is.EqualTo(4.0).Within(Tolerance));

            ReputationEvaluation finishedEval = default;
            bool finishedFired = false;
            session.OnShiftFinished += eval =>
            {
                finishedFired = true;
                finishedEval = eval;
            };

            // Completar la jornada según la duración y el ritmo de reloj configurados.
            double fullShiftRealSeconds = (session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond) + 20.0;
            session.Clock.Advance(fullShiftRealSeconds);

            Assert.That(finishedFired, Is.True);
            Assert.That(session.IsShiftFinished, Is.True);
            Assert.That(session.FinalEvaluation.PassengerComponent, Is.LessThan(0.0));
            Assert.That(session.FinalEvaluation.IncidentComponent, Is.LessThan(0.0));
            Assert.That(session.FinalEvaluation.StressComponent, Is.LessThan(0.0));
            Assert.That(session.FinalEvaluation.DailyEventComponent, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(finishedEval.DailyEventComponent, Is.EqualTo(session.FinalEvaluation.DailyEventComponent).Within(Tolerance));
        }

        [Test]
        public void StartShiftPromptUI_DisplaysDailyEventInDedicatedTextOrAppendsToPromptTextWhenNull()
        {
            var (session, _, _) = CreateSimulationRig(dailyEventId: "RAINY_DAY", seed: 42);

            var promptGo = new GameObject("PromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();

            var panel = CreatePanelObject("PromptPanel");
            var promptText = CreateTmpTextObject("PromptText");
            var dailyEventText = CreateTmpTextObject("DailyEventText");
            var startBtn = CreateButtonObject("StartBtn");

            // 1. Con _dailyEventText asignado: muestra el evento ahí y conserva limpio el prompt base.
            promptUI.SetReferences(session, panel, promptText, startBtn, dailyEventText: dailyEventText);

            Assert.That(dailyEventText.text, Does.Contain(session.ActiveDailyEvent.Title));
            Assert.That(dailyEventText.text, Does.Contain(session.ActiveDailyEvent.Description));
            Assert.That(promptText.text, Does.Contain("LÍNEA CAMPUS"));
            Assert.That(promptText.text, Does.Not.Contain(session.ActiveDailyEvent.Title));

            // 2. Sin _dailyEventText: adjunta título y descripción directamente en _promptText.
            promptUI.SetDailyEventText(null);

            Assert.That(promptText.text, Does.Contain("LÍNEA CAMPUS"));
            Assert.That(promptText.text, Does.Contain(session.ActiveDailyEvent.Title));
            Assert.That(promptText.text, Does.Contain(session.ActiveDailyEvent.Description));
        }

        [Test]
        public void ShiftSummaryUI_ShowSummary_IncludesAllFourReputationComponentsAndUpdatesDailyEventText()
        {
            var (session, _, _) = CreateSimulationRig(dailyEventId: "UNIVERSITY_FESTIVAL", seed: 42);

            var summaryGo = new GameObject("SummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();

            var summaryPanel = CreatePanelObject("SummaryPanel");
            var summaryTitle = CreateTmpTextObject("SummaryTitle");
            var summaryPassengers = CreateTmpTextObject("SummaryPassengers");
            var summaryIncidents = CreateTmpTextObject("SummaryIncidents");
            var summaryReputation = CreateTmpTextObject("SummaryReputation");
            var summaryDailyEvent = CreateTmpTextObject("SummaryDailyEvent");
            var summaryContinueBtn = CreateButtonObject("ContinueBtn");

            summaryUI.SetReferences(
                session,
                summaryPanel,
                summaryTitle,
                summaryPassengers,
                summaryIncidents,
                summaryReputation,
                summaryContinueBtn);
            summaryUI.SetDailyEventText(summaryDailyEvent);

            var eval = new ReputationEvaluation(
                passengerComponent: 6.0,
                incidentComponent: -2.0,
                stressComponent: -1.5,
                dailyEventComponent: 1.0,
                rawDelta: 3.5,
                clampedDelta: 3.5,
                previousReputation: 50.0,
                newReputation: 53.5);

            var passengerSummary = new ShiftPassengerSummary(
                totalGenerated: 100,
                objective: 75,
                transported: 90,
                notTransported: 10,
                stillOnBoard: 2,
                stillWaiting: 8,
                objectiveMet: true);

            var tally = new IncidentTally(
                mispositionedStops: 0,
                improperDepartures: 0,
                skippedStops: 0,
                collisions: 1,
                pedestrianRunOvers: 0,
                speedingEpisodes: 0);

            summaryUI.ShowSummary(eval, passengerSummary, tally, abandoned: false);

            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(summaryReputation.text, Does.Contain("Pasajeros: +6.0 pts"));
            Assert.That(summaryReputation.text, Does.Contain("Incidentes: -2.0 pts"));
            Assert.That(summaryReputation.text, Does.Contain("Estrés: -1.5 pts"));
            Assert.That(summaryReputation.text, Does.Contain("Evento del día"));
            Assert.That(summaryReputation.text, Does.Contain("+1.0 pts"));
            Assert.That(summaryDailyEvent.text, Does.Contain(session.ActiveDailyEvent.Title));
            Assert.That(summaryDailyEvent.text, Does.Contain("+1.0 pts"));
        }
    }
}
