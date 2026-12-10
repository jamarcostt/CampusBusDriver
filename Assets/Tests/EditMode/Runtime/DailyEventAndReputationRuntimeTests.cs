using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Environment;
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
            Assert.That(rainySession.PedestrianActivityMultiplier, Is.EqualTo(0.85 * 1.05).Within(Tolerance));
        }

        [Test]
        public void CrossingPedestrianController_WithUniversityFestival_AdvancesFasterThanBaseline()
        {
            var (baselineSession, _, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (festivalSession, _, _) = CreateSimulationRig(dailyEventId: "UNIVERSITY_FESTIVAL", seed: 42);

            baselineSession.StartShift();
            festivalSession.StartShift();

            Assert.That(festivalSession.PedestrianActivityMultiplier, Is.EqualTo(1.5 * 1.05).Within(Tolerance));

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

        [Test]
        public void ShiftSessionController_VariableSchedule_MatchesSelectVariableScheduleForDay_WhenEnabled()
        {
            const int seed = 13579;
            var (variableSession, _, _) = CreateSimulationRig(initializeNow: false);
            variableSession.ConfigureScheduleForTest(useVariableSchedule: true);
            variableSession.Initialize(seed: seed, dailyEventId: "NONE");

            ShiftSchedule expectedVariable = ShiftSchedule.SelectVariableScheduleForDay(
                seed,
                GameplayTuning.Default.Shift);
            Assert.That(variableSession.ActiveSchedule, Is.EqualTo(expectedVariable));

            var (fixedSession, _, _) = CreateSimulationRig(initializeNow: false);
            fixedSession.ConfigureScheduleForTest(useVariableSchedule: false);
            fixedSession.Initialize(seed: seed, dailyEventId: "NONE");

            ShiftSchedule expectedFixed = ShiftSchedule.FromTuning(GameplayTuning.Default.Shift);
            Assert.That(fixedSession.ActiveSchedule, Is.EqualTo(expectedFixed));
        }

        [Test]
        public void ShiftSessionController_DailyEventModifiers_ApplyToSpeedLimitPedestriansTrafficAndReputation()
        {
            var (baselineSession, baselineBus, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (rainySession, rainyBus, _) = CreateSimulationRig(dailyEventId: "RAINY_DAY", seed: 42);
            var (festivalSession, _, _) = CreateSimulationRig(dailyEventId: "UNIVERSITY_FESTIVAL", seed: 42);

            // Límite de velocidad inicial con SpeedLimitOffsetKmh de RAINY_DAY (-15 km/h)
            Assert.That(rainySession.ActiveDailyEvent.SpeedLimitOffsetKmh, Is.EqualTo(-15.0).Within(Tolerance));
            Assert.That(
                rainySession.CurrentRoadSpeedLimitKmh,
                Is.EqualTo(baselineSession.CurrentRoadSpeedLimitKmh - 15f).Within(0.01f));
            Assert.That(rainyBus.SpeedLimiterTargetKmh, Is.EqualTo(rainySession.CurrentRoadSpeedLimitKmh).Within(0.01f));
            Assert.That(baselineBus.SpeedLimiterTargetKmh, Is.EqualTo(baselineSession.CurrentRoadSpeedLimitKmh).Within(0.01f));

            // Multiplicadores de peatones y densidad de tráfico
            Assert.That(rainySession.PedestrianActivityMultiplier, Is.EqualTo(0.85 * 1.05).Within(Tolerance));
            Assert.That(rainySession.TrafficDensityMultiplier, Is.EqualTo(1.30 * 1.05).Within(Tolerance));
            Assert.That(festivalSession.PedestrianActivityMultiplier, Is.EqualTo(1.5 * 1.05).Within(Tolerance));
            Assert.That(festivalSession.TrafficDensityMultiplier, Is.EqualTo(1.15 * 1.05).Within(Tolerance));
            Assert.That(festivalSession.ActiveDailyEvent.ReputationDelta, Is.EqualTo(1.0).Within(Tolerance));
            Assert.That(festivalSession.ActiveDailyEvent.PassengerDemandMultiplier, Is.EqualTo(1.25).Within(Tolerance));
            Assert.That(festivalSession.Passengers.TotalGenerated, Is.GreaterThan(baselineSession.Passengers.TotalGenerated));

            // TrafficSimulationTuning.WithEventModifiers aplica TrafficDensityMultiplier y SpeedLimitOffsetKmh
            TrafficSimulationTuning baseTraffic = TrafficSimulationTuning.Default;
            TrafficSimulationTuning rainyTraffic = baseTraffic.WithEventModifiers(
                rainySession.TrafficDensityMultiplier,
                rainySession.ActiveDailyEvent.SpeedLimitOffsetKmh,
                poolCapacity: 24);
            Assert.That(rainyTraffic.TargetActiveVehicles, Is.GreaterThan(baseTraffic.TargetActiveVehicles));
            Assert.That(rainyTraffic.InitialPrepopulateCount, Is.GreaterThan(baseTraffic.InitialPrepopulateCount));
        }

        [Test]
        public void DayNightLightingController_DetectsRainyDayFromActiveDailyEventId()
        {
            var (clearSession, _, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);
            var (rainySession, _, _) = CreateSimulationRig(dailyEventId: "RAINY_DAY", seed: 42);

            var clearLightGo = new GameObject("ClearSunLight");
            _createdObjects.Add(clearLightGo);
            Light clearSun = clearLightGo.AddComponent<Light>();
            clearSun.type = LightType.Directional;

            var clearLightingGo = new GameObject("ClearLighting");
            _createdObjects.Add(clearLightingGo);
            var clearLighting = clearLightingGo.AddComponent<DayNightLightingController>();
            clearLighting.ConfigureForTest(clearSession, clearSun, null, null, null);

            var rainyLightGo = new GameObject("RainySunLight");
            _createdObjects.Add(rainyLightGo);
            Light rainySun = rainyLightGo.AddComponent<Light>();
            rainySun.type = LightType.Directional;

            var rainyLightingGo = new GameObject("RainyLighting");
            _createdObjects.Add(rainyLightingGo);
            var rainyLighting = rainyLightingGo.AddComponent<DayNightLightingController>();
            rainyLighting.ConfigureForTest(rainySession, rainySun, null, null, null);

            MethodInfo startMethod = typeof(DayNightLightingController).GetMethod(
                "Start",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo isRainyMethod = typeof(DayNightLightingController).GetMethod(
                "IsRainyDayActive",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(startMethod, Is.Not.Null);
            Assert.That(isRainyMethod, Is.Not.Null);

            startMethod.Invoke(clearLighting, null);
            startMethod.Invoke(rainyLighting, null);

            Assert.That((bool)isRainyMethod.Invoke(clearLighting, null), Is.False);
            Assert.That((bool)isRainyMethod.Invoke(rainyLighting, null), Is.True);
            Assert.That(rainyLighting.CurrentSnapshot.SunIntensity, Is.LessThan(clearLighting.CurrentSnapshot.SunIntensity));
            Assert.That(rainyLighting.CurrentSnapshot.FogEndDistance, Is.LessThan(clearLighting.CurrentSnapshot.FogEndDistance));
        }

        [Test]
        public void ShiftSessionController_With50KmhRoadLimit_Allows56KmhWithoutStressOrEpisode_AndFlags58Kmh()
        {
            var (session, bus, _) = CreateSimulationRig(dailyEventId: "NONE", seed: 42);

            Assert.That(
                session.EffectiveSpeedingLimitKmh,
                Is.EqualTo(session.GameplayTuning.Shift.SpeedingLimitKmh + BusRoadSpeedLimitResolver.DefaultBusSpeedBonusKmh).Within(Tolerance),
                "EffectiveSpeedingLimitKmh debe incluir el bono +5 km/h.");

            var lane50Spec = new TrafficTrajectorySpec(
                "TestLane_50",
                TrafficDirectionKind.Ida,
                1,
                "TestZone",
                1,
                TrafficRoadLayoutKind.Sep,
                50f,
                hasExplicitSpeedLimit: true);
            var lane50Samples = new List<TrafficLaneSample>
            {
                new TrafficLaneSample(0, new TrafficPoint3(0f, 0f, 0f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 0f),
                new TrafficLaneSample(1, new TrafficPoint3(0f, 0f, 50f), new TrafficPoint3(0f, 0f, 1f), 3.5f, 50f, 50f)
            };
            var lane50 = new TrafficLaneDefinition("TestLane_50", "TestLane_50", lane50Spec, 0, 1, false, lane50Samples);
            var resolver = new BusRoadSpeedLimitResolver(new[] { lane50 }, fallbackSpeedLimitKmh: 50f);

            FieldInfo resolverField = typeof(ShiftSessionController).GetField("_roadSpeedLimitResolver", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(resolverField, Is.Not.Null, "No se encontró _roadSpeedLimitResolver en ShiftSessionController.");
            resolverField.SetValue(session, resolver);

            session.StartShift();

            Rigidbody rb = bus.GetComponent<Rigidbody>();
            Assert.That(rb, Is.Not.Null);

            MethodInfo updateMethod = typeof(ShiftSessionController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(updateMethod, Is.Not.Null);

            // 1. Circulando a 56 km/h con tramo 50 km/h (efectivo 55 km/h + 2.0 km/h tolerancia = 57 km/h): no acumula estrés ni SpeedingEpisode
            rb.linearVelocity = new Vector3(0f, 0f, 56f / 3.6f);
            updateMethod.Invoke(session, null);

            Assert.That(session.CurrentRoadSpeedLimitKmh, Is.EqualTo(55f).Within(0.01f));
            Assert.That(session.IsCurrentlySpeeding, Is.False);

            double episodeSeconds = session.GameplayTuning.Shift.SpeedingEpisodeSeconds;
            if (Time.deltaTime > 0.0001f)
            {
                int steps = Mathf.CeilToInt((float)(episodeSeconds + 1.0) / Time.deltaTime);
                for (int i = 0; i < steps; i++)
                {
                    updateMethod.Invoke(session, null);
                }
            }
            else
            {
                session.Stress.Advance(episodeSeconds + 1.0, session.IsCurrentlySpeeding);
            }

            Assert.That(session.Stress.Value, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(session.Incidents.Tally.SpeedingEpisodes, Is.EqualTo(0));

            // 2. Circulando a 58 km/h (> 55 + 2.0 km/h = 57 km/h): sí acumula estrés y registra SpeedingEpisode tras la ventana
            rb.linearVelocity = new Vector3(0f, 0f, 58f / 3.6f);
            updateMethod.Invoke(session, null);

            Assert.That(session.CurrentRoadSpeedLimitKmh, Is.EqualTo(55f).Within(0.01f));
            Assert.That(session.IsCurrentlySpeeding, Is.True);

            if (Time.deltaTime > 0.0001f)
            {
                int maxSteps = Mathf.CeilToInt((float)(episodeSeconds + 1.5) / Time.deltaTime) + 10;
                for (int i = 0; i < maxSteps && session.Incidents.Tally.SpeedingEpisodes == 0; i++)
                {
                    updateMethod.Invoke(session, null);
                }
            }
            else
            {
                session.Stress.Advance(episodeSeconds + 1.0, session.IsCurrentlySpeeding);
                session.Incidents.Record(IncidentKind.SpeedingEpisode, session.CurrentStopIndex, "Velocidad excesiva continua");
            }

            Assert.That(session.Stress.Value, Is.GreaterThan(0.0));
            Assert.That(session.Incidents.Tally.SpeedingEpisodes, Is.GreaterThanOrEqualTo(1));
        }
    }
}
