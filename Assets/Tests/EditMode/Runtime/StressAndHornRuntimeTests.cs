using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Tuning;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas unitarias de EditMode para la integración Runtime y UI de estrés, claxon y tuning (EST-01..07, JUG-03, ECO-13).
    /// </summary>
    [TestFixture]
    public sealed class StressAndHornRuntimeTests
    {
        private const double Tolerance = 1e-9;

        private static readonly Color ExpectedGreenColor = new Color32(0x4E, 0x9A, 0x6E, 255);
        private static readonly Color ExpectedYellowColor = new Color32(0xF5, 0xA6, 0x23, 255);
        private static readonly Color ExpectedRedColor = new Color32(0xC9, 0x3B, 0x3B, 255);

        private List<Object> _createdObjects;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();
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

        private TMP_Text CreateTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Image CreateImageObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go.GetComponent<Image>();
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
        public void BusInputReader_TriggerHorn_InvokesOnHornTriggered()
        {
            var inputGo = new GameObject("BusInput");
            _createdObjects.Add(inputGo);

            var inputReader = inputGo.AddComponent<BusInputReader>();
            inputReader.ReadHardwareInput = false;

            int triggerCount = 0;
            inputReader.OnHornTriggered += () => triggerCount++;

            inputReader.TriggerHorn();
            Assert.That(triggerCount, Is.EqualTo(1));

            inputReader.TriggerHorn();
            Assert.That(triggerCount, Is.EqualTo(2));
        }

        [Test]
        public void BusCollisionMonitor_SimulateCollisionForTest_InvokesOnObstacleCollision_AndRespectsCooldown()
        {
            var busGo = new GameObject("CollisionBus", typeof(Rigidbody));
            _createdObjects.Add(busGo);

            var monitor = busGo.AddComponent<BusCollisionMonitor>();
            Assert.That(monitor.CollisionCooldownSeconds, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(monitor.MinImpactSpeedMs, Is.EqualTo(1.2f).Within(1e-5f));

            monitor.CollisionCooldownSeconds = -3f;
            monitor.MinImpactSpeedMs = -2f;
            Assert.That(monitor.CollisionCooldownSeconds, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(monitor.MinImpactSpeedMs, Is.EqualTo(0f).Within(1e-5f));

            monitor.CollisionCooldownSeconds = 1.5f;
            monitor.MinImpactSpeedMs = 1.2f;

            var descriptions = new List<string>();
            monitor.OnObstacleCollision += desc => descriptions.Add(desc);

            monitor.SimulateCollisionForTest("Farola");
            monitor.SimulateCollisionForTest("   ");

            Assert.That(descriptions, Is.EqualTo(new[] { "Colisión con Farola", "Colisión con Obstáculo" }));
        }

        [Test]
        public void ShiftSessionController_HornAndCollisionAndRunOver_UpdateStressAndIncidents()
        {
            var (session, _, _) = CreateSimulationRig();

            // Antes de iniciar el turno el claxon no debe activarse.
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(session.TryTriggerHorn(), Is.False);
            Assert.That(session.CurrentStress, Is.EqualTo(0.0).Within(Tolerance));

            session.StartShift();
            Assert.That(session.IsShiftActive, Is.True);

            int hornEvents = 0;
            session.OnHornTriggered += () => hornEvents++;

            // Primer claxon: éxito, +4 estrés, entra en cooldown.
            Assert.That(session.TryTriggerHorn(), Is.True);
            Assert.That(hornEvents, Is.EqualTo(1));
            Assert.That(session.Horn.IsReady, Is.False);
            Assert.That(session.CurrentStress, Is.EqualTo(4.0).Within(Tolerance));

            // Segundo claxon inmediato bloqueado por cooldown.
            Assert.That(session.TryTriggerHorn(), Is.False);
            Assert.That(hornEvents, Is.EqualTo(1));
            Assert.That(session.CurrentStress, Is.EqualTo(4.0).Within(Tolerance));

            // Colisión: registra incidente Collision y suma +10 estrés (4 -> 14).
            session.RecordCollision("Choque test");
            Assert.That(session.Incidents.Tally.Collisions, Is.EqualTo(1));
            Assert.That(session.CurrentStress, Is.EqualTo(14.0).Within(Tolerance));

            // Atropello: registra incidente PedestrianRunOver y suma +30 estrés (14 -> 44).
            session.RecordPedestrianRunOver("Atropello test");
            Assert.That(session.Incidents.Tally.PedestrianRunOvers, Is.EqualTo(1));
            Assert.That(session.CurrentStress, Is.EqualTo(44.0).Within(Tolerance));
            Assert.That(session.CurrentStressZone, Is.EqualTo(StressThresholdZone.Green));
        }

        [Test]
        public void DrivingHUDController_UpdatesStressBarColorThresholds_AndHornStatus()
        {
            InputDeviceModeTracker.ResetForTest(overrideGamepadPresent: false);
            try
            {
                var (session, bus, door) = CreateSimulationRig();
                session.StartShift();

                var hudGo = new GameObject("HUD");
                _createdObjects.Add(hudGo);
                var hud = hudGo.AddComponent<DrivingHUDController>();

                var stressBarFill = CreateImageObject("StressBarFill");
                var stressText = CreateTextObject("StressText");
                var hornStatusText = CreateTextObject("HornStatusText");
                var hornCooldownFill = CreateImageObject("HornCooldownFill");

                hud.SetReferences(session, bus, door, null, null, null, null, null);
                hud.SetStressAndHornReferences(stressBarFill, stressText, hornStatusText, hornCooldownFill);

                // Estado inicial: zona verde (0 %) y claxon listo.
                Assert.That(stressBarFill.fillAmount, Is.EqualTo(0f).Within(1e-5f));
                Assert.That(stressBarFill.color, Is.EqualTo(ExpectedGreenColor));
                Assert.That(stressText.text, Is.EqualTo("Estrés: 0 %"));
                Assert.That(hornStatusText.text, Is.EqualTo("Claxon [Q]: LISTO"));
                Assert.That(hornCooldownFill.fillAmount, Is.EqualTo(1f).Within(1e-5f));

                // Claxon: sube a 4 % (sigue en verde) y muestra cooldown en segundos.
                Assert.That(session.TryTriggerHorn(), Is.True);
                Assert.That(stressBarFill.fillAmount, Is.EqualTo(0.04f).Within(1e-5f));
                Assert.That(stressBarFill.color, Is.EqualTo(ExpectedGreenColor));
                Assert.That(stressText.text, Is.EqualTo("Estrés: 4 %"));
                Assert.That(hornStatusText.text, Is.EqualTo("Claxon [Q]: 30.0s"));
                Assert.That(hornCooldownFill.fillAmount, Is.EqualTo(0f).Within(1e-5f));

                session.Horn.Advance(15.0);
                Assert.That(hornStatusText.text, Is.EqualTo("Claxon [Q]: 15.0s"));
                Assert.That(hornCooldownFill.fillAmount, Is.EqualTo(0.5f).Within(1e-5f));

                session.Horn.Advance(15.0);
                Assert.That(hornStatusText.text, Is.EqualTo("Claxon [Q]: LISTO"));
                Assert.That(hornCooldownFill.fillAmount, Is.EqualTo(1f).Within(1e-5f));

                // Zona amarilla (>= 50 %): +10 choque (14) + 30 atropello (44) + 10 choque (54).
                session.RecordCollision();
                session.RecordPedestrianRunOver();
                session.RecordCollision();
                Assert.That(stressBarFill.fillAmount, Is.EqualTo(0.54f).Within(1e-5f));
                Assert.That(stressBarFill.color, Is.EqualTo(ExpectedYellowColor));
                Assert.That(stressText.text, Is.EqualTo("Estrés: 54 %"));

                // Zona roja (>= 80 %): +30 atropello (84).
                session.RecordPedestrianRunOver();
                Assert.That(stressBarFill.fillAmount, Is.EqualTo(0.84f).Within(1e-5f));
                Assert.That(stressBarFill.color, Is.EqualTo(ExpectedRedColor));
                Assert.That(stressText.text, Is.EqualTo("Estrés: 84 %"));
            }
            finally
            {
                InputDeviceModeTracker.ResetForTest();
            }
        }

        [Test]
        public void ShiftSummaryUI_UpdatesStressSummaryText_WhenBound()
        {
            var (session, _, _) = CreateSimulationRig();
            session.StartShift();

            // Lleva el estrés a zona roja y acumula segundos reales en zona roja.
            session.RecordPedestrianRunOver();
            session.RecordPedestrianRunOver();
            session.RecordPedestrianRunOver();
            session.Stress.Advance(2.0, isSpeeding: true);

            var summaryGo = new GameObject("ShiftSummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUi = summaryGo.AddComponent<ShiftSummaryUI>();

            var panel = CreatePanelObject("SummaryPanel");
            var titleText = CreateTextObject("TitleText");
            var passengersText = CreateTextObject("PassengersText");
            var incidentsText = CreateTextObject("IncidentsText");
            var reputationText = CreateTextObject("ReputationText");
            var stressSummaryText = CreateTextObject("StressSummaryText");
            var continueButton = CreateButtonObject("ContinueButton");

            summaryUi.SetReferences(
                session,
                panel,
                titleText,
                passengersText,
                incidentsText,
                reputationText,
                continueButton);
            summaryUi.SetStressSummaryText(stressSummaryText);

            var evaluation = new ReputationEvaluation(3.0, 0.0, 3.0, 3.0, 50.0, 53.0);
            var passengerSummary = new ShiftPassengerSummary(20, 15, 18, 2, 0, 2, true);
            var tally = session.Incidents.Tally;

            summaryUi.ShowSummary(evaluation, passengerSummary, tally);

            Assert.That(summaryUi.IsVisible, Is.True);
            Assert.That(stressSummaryText.text, Does.StartWith("Estrés final:"));
            Assert.That(stressSummaryText.text, Does.Contain("91.6 / 100"));
            Assert.That(stressSummaryText.text, Does.Contain("Zona roja: 2.0 s"));
        }

        [Test]
        public void TuningProfile_MapsStressAndHornTuningToGameplayTuning()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();
            _createdObjects.Add(profile);

            Assert.That(profile.MinStress, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(profile.MaxStress, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(profile.YellowThreshold, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(profile.RedThreshold, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(profile.HornIncrease, Is.EqualTo(4.0).Within(Tolerance));
            Assert.That(profile.SpeedingIncreasePerSecond, Is.EqualTo(0.8).Within(Tolerance));
            Assert.That(profile.CollisionIncrease, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(profile.PedestrianRunOverIncrease, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(profile.ComfortReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(profile.MaxComfortLevel, Is.EqualTo(5));
            Assert.That(profile.GoodStopReduction, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(profile.CleanTimeReductionPerSecond, Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(profile.RedZoneReputationPenaltyPerSecond, Is.EqualTo(0.03).Within(Tolerance));

            Assert.That(profile.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(profile.CooldownReductionPerLevel, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(profile.MinCooldownSeconds, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(profile.MaxHornUpgradeLevel, Is.EqualTo(5));

            GameplayTuning tuning = profile.ToGameplayTuning();
            Assert.That(tuning.Stress.MinStress, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(tuning.Stress.MaxStress, Is.EqualTo(100.0).Within(Tolerance));
            Assert.That(tuning.Stress.YellowThreshold, Is.EqualTo(50.0).Within(Tolerance));
            Assert.That(tuning.Stress.RedThreshold, Is.EqualTo(80.0).Within(Tolerance));
            Assert.That(tuning.Stress.HornIncrease, Is.EqualTo(4.0).Within(Tolerance));
            Assert.That(tuning.Stress.SpeedingIncreasePerSecond, Is.EqualTo(0.8).Within(Tolerance));
            Assert.That(tuning.Stress.CollisionIncrease, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(tuning.Stress.PedestrianRunOverIncrease, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(tuning.Stress.ComfortReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(tuning.Stress.MaxComfortLevel, Is.EqualTo(5));
            Assert.That(tuning.Stress.GoodStopReduction, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(tuning.Stress.CleanTimeReductionPerSecond, Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(tuning.Stress.RedZoneReputationPenaltyPerSecond, Is.EqualTo(0.03).Within(Tolerance));

            Assert.That(tuning.Horn.BaseCooldownSeconds, Is.EqualTo(30.0).Within(Tolerance));
            Assert.That(tuning.Horn.CooldownReductionPerLevel, Is.EqualTo(3.0).Within(Tolerance));
            Assert.That(tuning.Horn.MinCooldownSeconds, Is.EqualTo(10.0).Within(Tolerance));
            Assert.That(tuning.Horn.MaxHornUpgradeLevel, Is.EqualTo(5));
        }
    }
}
