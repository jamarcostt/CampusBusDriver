using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests unitarios de EditMode para AnalogShiftClockWidget y su integración reactiva con DrivingHUDController.
    /// </summary>
    [TestFixture]
    public sealed class AnalogShiftClockRuntimeTests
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
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        private Image CreateImage(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            return go.GetComponent<Image>();
        }

        private RectTransform CreateRectTransform(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            return go.GetComponent<RectTransform>();
        }

        private TMP_Text CreateText(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private AnalogShiftClockWidget CreateClockWidget()
        {
            var root = new GameObject("Panel_ShiftClock", typeof(RectTransform), typeof(AnalogShiftClockWidget));
            _createdObjects.Add(root);

            RectTransform animRoot = new GameObject("Clock_AnimRoot", typeof(RectTransform)).GetComponent<RectTransform>();
            _createdObjects.Add(animRoot.gameObject);
            animRoot.SetParent(root.transform, false);

            Image dialBg = CreateImage("Img_ClockDialBg", animRoot);
            Image remainingSector = CreateImage("Img_ShiftRemainingSector", animRoot);
            remainingSector.type = Image.Type.Filled;
            remainingSector.fillMethod = Image.FillMethod.Radial360;
            remainingSector.fillOrigin = (int)Image.Origin360.Top;
            remainingSector.fillClockwise = true;

            Image elapsedSector = CreateImage("Img_ShiftElapsedSector", animRoot);
            elapsedSector.type = Image.Type.Filled;
            elapsedSector.fillMethod = Image.FillMethod.Radial360;
            elapsedSector.fillOrigin = (int)Image.Origin360.Top;
            elapsedSector.fillClockwise = true;

            Image ticks = CreateImage("Img_ClockTicks", animRoot);
            Image bezel = CreateImage("Img_ClockBezel", animRoot);
            RectTransform startMarker = CreateRectTransform("Marker_ShiftStart", animRoot);
            RectTransform endMarker = CreateRectTransform("Marker_ShiftEnd", animRoot);
            RectTransform hourHand = CreateRectTransform("Hand_ShiftHour", animRoot);
            RectTransform minuteHand = CreateRectTransform("Hand_ShiftMinute", animRoot);
            Image pivot = CreateImage("Img_ClockPivot", animRoot);

            AnalogShiftClockWidget widget = root.GetComponent<AnalogShiftClockWidget>();
            widget.ConfigureReferences(
                null,
                dialBg,
                remainingSector,
                elapsedSector,
                ticks,
                bezel,
                startMarker,
                endMarker,
                hourHand,
                pivot,
                minuteHand,
                animRoot);

            return widget;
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

        private static void AssertAngleMod360(float actualEulerZ, float expectedDegrees, string label)
        {
            float delta = Mathf.Abs(Mathf.DeltaAngle(actualEulerZ, expectedDegrees));
            Assert.That(
                delta,
                Is.LessThanOrEqualTo(1e-3f),
                $"{label}: se esperaba ángulo Z equivalente a {expectedDegrees}° (mod 360), pero fue {actualEulerZ}°.");
        }

        [Test]
        public void AnalogShiftClockWidget_ApplySnapshot_UpdatesSectorsMarkersAndHandAt0_50_And100Percent()
        {
            AnalogShiftClockWidget widget = CreateClockWidget();
            ShiftSchedule schedule = ShiftSchedule.FromTuning(ShiftTuning.Default); // 09:00 - 12:00 (180 min)

            // 0% (09:00 -> 0 min transcurridos)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 0.0));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.0f).Within(1e-4f));
            AssertAngleMod360(widget.RemainingSectorImage.rectTransform.localEulerAngles.z, -270f, "RemainingSector 0%");
            AssertAngleMod360(widget.ElapsedSectorImage.rectTransform.localEulerAngles.z, -270f, "ElapsedSector 0%");
            AssertAngleMod360(widget.StartMarkerTransform.localEulerAngles.z, -270f, "StartMarker 0%");
            AssertAngleMod360(widget.EndMarkerTransform.localEulerAngles.z, 0f, "EndMarker 0%");
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -270f, "Hand 0%");

            // 50% (10:30 -> 90 min transcurridos)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 90.0));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.125f).Within(1e-4f));
            AssertAngleMod360(widget.RemainingSectorImage.rectTransform.localEulerAngles.z, -270f, "RemainingSector 50%");
            AssertAngleMod360(widget.ElapsedSectorImage.rectTransform.localEulerAngles.z, -270f, "ElapsedSector 50%");
            AssertAngleMod360(widget.StartMarkerTransform.localEulerAngles.z, -270f, "StartMarker 50%");
            AssertAngleMod360(widget.EndMarkerTransform.localEulerAngles.z, 0f, "EndMarker 50%");
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -315f, "Hand 50%");

            // 100% (12:00 -> 180 min transcurridos)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 180.0));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            AssertAngleMod360(widget.RemainingSectorImage.rectTransform.localEulerAngles.z, -270f, "RemainingSector 100%");
            AssertAngleMod360(widget.ElapsedSectorImage.rectTransform.localEulerAngles.z, -270f, "ElapsedSector 100%");
            AssertAngleMod360(widget.StartMarkerTransform.localEulerAngles.z, -270f, "StartMarker 100%");
            AssertAngleMod360(widget.EndMarkerTransform.localEulerAngles.z, 0f, "EndMarker 100%");
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, 0f, "Hand 100%");
        }

        [Test]
        public void DrivingHUDController_ReactiveClockIntegration_AdvancesAnalogWidgetWithShiftClock()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.StartShift();

            Assert.That(
                session.GameplayTuning.Shift.GameMinutesPerRealSecond,
                Is.EqualTo(0.15).Within(1e-6),
                "La tasa por defecto debe ser 0.15 min de juego por segundo real.");

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();
            TMP_Text clockText = CreateText("ClockText");
            TMP_Text remainingText = CreateText("RemainingClockText");
            AnalogShiftClockWidget widget = CreateClockWidget();

            hud.SetReferences(session, bus, door, null, clockText, null, null, null);
            hud.SetHudVisualReferences(null, null, null, null, remainingText, null, null, null);
            hud.SetAnalogClockReference(widget);

            // Estado inicial (15:00, 0%)
            Assert.That(hud.AnalogShiftClock, Is.SameAs(widget));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.0f).Within(1e-4f));
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -90f, "Hand inicial");

            // 600 s reales * 0.15 = 90 min de juego (16:30, 50% del turno)
            session.Clock.Advance(600.0);

            Assert.That(clockText.text, Is.EqualTo("16:30"));
            Assert.That(remainingText.text, Is.EqualTo("Restan 1 h 30 min"));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.125f).Within(1e-4f));
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -135f, "Hand 50%");

            // Otros 600 s reales = 180 min de juego acumulados (18:00, 100% del turno)
            session.Clock.Advance(600.0);

            Assert.That(clockText.text, Is.EqualTo("18:00"));
            Assert.That(remainingText.text, Is.EqualTo("Restan 0 min"));
            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -180f, "Hand 100%");
        }

        [Test]
        public void DrivingHUDController_WithoutSessionController_AppliesFallback0900To1200WithoutExceptions()
        {
            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();
            TMP_Text clockText = CreateText("ClockText");
            AnalogShiftClockWidget widget = CreateClockWidget();

            Assert.DoesNotThrow(() =>
            {
                hud.SetReferences(null, null, null, null, clockText, null, null, null);
                hud.SetAnalogClockReference(widget);
                hud.RefreshAll();
            });

            Assert.That(widget.RemainingSectorImage.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(widget.ElapsedSectorImage.fillAmount, Is.EqualTo(0.0f).Within(1e-4f));
            AssertAngleMod360(widget.RemainingSectorImage.rectTransform.localEulerAngles.z, -270f, "Fallback RemainingSector");
            AssertAngleMod360(widget.ElapsedSectorImage.rectTransform.localEulerAngles.z, -270f, "Fallback ElapsedSector");
            AssertAngleMod360(widget.StartMarkerTransform.localEulerAngles.z, -270f, "Fallback StartMarker");
            AssertAngleMod360(widget.EndMarkerTransform.localEulerAngles.z, 0f, "Fallback EndMarker");
            AssertAngleMod360(widget.HandTransform.localEulerAngles.z, -270f, "Fallback Hand");
        }

        [Test]
        public void AnalogShiftClockWidget_ApplySnapshot_UpdatesHourAndMinuteHandsSimultaneously()
        {
            AnalogShiftClockWidget widget = CreateClockWidget();
            ShiftSchedule schedule = ShiftSchedule.FromTuning(ShiftTuning.Default); // 09:00 - 12:00

            // 09:00 (0 min)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 0.0));
            AssertAngleMod360(widget.HourHandTransform.localEulerAngles.z, -270f, "HourHand 09:00");
            AssertAngleMod360(widget.MinuteHandTransform.localEulerAngles.z, 0f, "MinuteHand 09:00");

            // 09:15 (15 min)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 15.0));
            AssertAngleMod360(widget.HourHandTransform.localEulerAngles.z, -277.5f, "HourHand 09:15");
            AssertAngleMod360(widget.MinuteHandTransform.localEulerAngles.z, -90f, "MinuteHand 09:15");

            // 10:30 (90 min)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 90.0));
            AssertAngleMod360(widget.HourHandTransform.localEulerAngles.z, -315f, "HourHand 10:30");
            AssertAngleMod360(widget.MinuteHandTransform.localEulerAngles.z, -180f, "MinuteHand 10:30");

            // 12:00 (180 min)
            widget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 180.0));
            AssertAngleMod360(widget.HourHandTransform.localEulerAngles.z, 0f, "HourHand 12:00");
            AssertAngleMod360(widget.MinuteHandTransform.localEulerAngles.z, 0f, "MinuteHand 12:00");
        }

        [Test]
        public void AnalogShiftClockWidget_ThemeColors_BothHandsUseTextMutedOnDarkDistinctFromTicksTextOnDark()
        {
            AnalogShiftClockWidget widget = CreateClockWidget();
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);

            Image hourHandImage = widget.HourHandTransform.GetComponent<Image>();
            Image minuteHandImage = widget.MinuteHandTransform.GetComponent<Image>();
            Image ticksImage = widget.AnimationRoot.Find("Img_ClockTicks").GetComponent<Image>();

            Assert.That(theme.TextMutedOnDark, Is.Not.EqualTo(theme.TextOnDark), "TextMutedOnDark debe diferir de TextOnDark.");
            Assert.That(hourHandImage.color, Is.EqualTo(theme.TextMutedOnDark), "HourHand debe usar theme.TextMutedOnDark.");
            Assert.That(minuteHandImage.color, Is.EqualTo(theme.TextMutedOnDark), "MinuteHand debe usar theme.TextMutedOnDark.");
            Assert.That(ticksImage.color, Is.EqualTo(theme.TextOnDark), "Img_ClockTicks debe usar theme.TextOnDark.");
        }

        [Test]
        public void DrivingHUDController_HourlyPulseAndFinalHourWiggle_TriggerAndResetOnAnimationRoot()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.StartShift();

            var hudGo = new GameObject("HUD");
            _createdObjects.Add(hudGo);
            var hud = hudGo.AddComponent<DrivingHUDController>();
            TMP_Text clockText = CreateText("ClockText");
            TMP_Text remainingText = CreateText("RemainingClockText");
            AnalogShiftClockWidget widget = CreateClockWidget();

            hud.SetReferences(session, bus, door, null, clockText, null, null, null);
            hud.SetHudVisualReferences(null, null, null, null, remainingText, null, null, null);
            hud.SetAnalogClockReference(widget);

            Assert.That(widget.CurrentEffectState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(widget.AnimationRoot.localScale.x, Is.EqualTo(1.0f).Within(1e-4f));
            AssertAngleMod360(widget.AnimationRoot.localEulerAngles.z, 0f, "Inicial AnimationRoot");

            // +400 s reales = +60 min juego -> 16:00 (HourlyPulse)
            session.Clock.Advance(400.0);
            Assert.That(clockText.text, Is.EqualTo("16:00"));
            Assert.That(widget.CurrentEffectState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.HourlyPulse));

            widget.AdvanceEffect(AnalogClockFeedbackTracker.DefaultPulseDurationSeconds * 0.5f);
            Assert.That(widget.AnimationRoot.localScale.x, Is.GreaterThan(1.0f), "HourlyPulse debe escalar AnimationRoot > 1.0f.");

            widget.AdvanceEffect(AnalogClockFeedbackTracker.DefaultPulseDurationSeconds);
            Assert.That(widget.CurrentEffectState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            Assert.That(widget.AnimationRoot.localScale.x, Is.EqualTo(1.0f).Within(1e-4f), "HourlyPulse debe volver a escala 1.0f al terminar.");

            // +400 s reales = +120 min juego -> 17:00, queda 1 hora (FinalHourWiggle)
            session.Clock.Advance(400.0);
            Assert.That(clockText.text, Is.EqualTo("17:00"));
            Assert.That(widget.CurrentEffectState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.FinalHourWiggle));

            widget.AdvanceEffect(0.05f);
            float wiggleAngle = Mathf.Abs(Mathf.DeltaAngle(widget.AnimationRoot.localEulerAngles.z, 0f));
            Assert.That(wiggleAngle, Is.GreaterThan(0.1f), "FinalHourWiggle debe aplicar rotación Z no nula en AnimationRoot.");

            widget.AdvanceEffect(AnalogClockFeedbackTracker.DefaultWiggleDurationSeconds);
            Assert.That(widget.CurrentEffectState.ActiveEffect, Is.EqualTo(AnalogClockEffectKind.None));
            AssertAngleMod360(widget.AnimationRoot.localEulerAngles.z, 0f, "FinalHourWiggle terminado");
            Assert.That(widget.AnimationRoot.localScale.x, Is.EqualTo(1.0f).Within(1e-4f), "FinalHourWiggle debe volver a escala 1.0f al terminar.");
        }
    }
}
