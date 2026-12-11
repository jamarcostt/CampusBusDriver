using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests unitarios de EditMode para los 3 indicadores circulares del HUD (INT-10, INT-11, JUG-27)
    /// y su scaffolding compartido en DrivingHudScaffoldBuilder.
    /// </summary>
    [TestFixture]
    public class DrivingHudIndicatorTests
    {
        private List<GameObject> _createdObjects;
        private List<UnityEngine.Object> _createdAssets;
        private bool _hadEventSystemBeforeTest;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
            _createdAssets = new List<UnityEngine.Object>();
            _hadEventSystemBeforeTest = UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();

            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();

            if (!_hadEventSystemBeforeTest)
            {
                EventSystem strayEventSystem = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
                if (strayEventSystem != null)
                {
                    UnityEngine.Object.DestroyImmediate(strayEventSystem.gameObject);
                }
            }
        }

        private (ShiftSessionController session, BusController bus, BusDoorController door) CreateSimulationRig()
        {
            GameObject busGo = new GameObject("TestBus_Indicators", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);

            BusController bus = busGo.AddComponent<BusController>();
            BusDoorController door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;

            GameObject sessionGo = new GameObject("TestSession_Indicators");
            _createdObjects.Add(sessionGo);
            ShiftSessionController session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.Initialize();

            return (session, bus, door);
        }

        private Image CreateImageObject(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go.GetComponent<Image>();
        }

        private TMP_Text CreateTextObject(string name, float fontSize = 18f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            return text;
        }

        private Sprite CreateDummySprite(string name)
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.name = name + "_Tex";
            _createdAssets.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            _createdAssets.Add(sprite);
            return sprite;
        }

        private static void SetPrivateObjectField(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"SerializedProperty '{propertyName}' no encontrada en {target.GetType().Name}.");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void DoorsIndicator_ReactsToDoorState_UpdatesBackgroundColorAndSprite()
        {
            var (session, bus, door) = CreateSimulationRig();
            GameObject hudGo = new GameObject("HUD_DoorsIndicator");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            Image doorsCircleBg = CreateImageObject("DoorsCircleBg");
            Image doorsStateIcon = CreateImageObject("DoorsStateIcon");
            Sprite doorsClosedSprite = CreateDummySprite("DoorsClosed");
            Sprite doorsOpenSprite = CreateDummySprite("DoorsOpen");

            SetPrivateObjectField(hud, "_doorsCircleBackground", doorsCircleBg);
            SetPrivateObjectField(hud, "_doorsStateIcon", doorsStateIcon);
            SetPrivateObjectField(hud, "_doorsClosedSprite", doorsClosedSprite);
            SetPrivateObjectField(hud, "_doorsOpenSprite", doorsOpenSprite);

            hud.SetReferences(session, bus, door, null, null, null, null, null);

            CampusUiThemeAsset theme = hud.Theme;

            // Estado inicial: puertas cerradas
            Assert.That(door.AreDoorsOpen, Is.False);
            Assert.That(doorsCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(doorsStateIcon.sprite, Is.EqualTo(doorsClosedSprite));

            // Abrir puertas reactivamente
            door.OpenDoors();
            Assert.That(door.AreDoorsOpen, Is.True);
            Assert.That(doorsCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(doorsStateIcon.sprite, Is.EqualTo(doorsOpenSprite));

            // Cerrar puertas reactivamente
            door.CloseDoors();
            Assert.That(door.AreDoorsOpen, Is.False);
            Assert.That(doorsCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(doorsStateIcon.sprite, Is.EqualTo(doorsClosedSprite));
        }

        [Test]
        public void StressIndicator_AppliesGreenYellowRedSnapshots_UpdatesColorSpriteTintAndRingFill()
        {
            var (session, bus, door) = CreateSimulationRig();
            GameObject hudGo = new GameObject("HUD_StressIndicator");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            Image stressCircleBg = CreateImageObject("StressCircleBg");
            Image stressRingFill = CreateImageObject("StressRingFill");
            stressRingFill.type = Image.Type.Filled;
            Image stressFaceIcon = CreateImageObject("StressFaceIcon");

            Sprite happySprite = CreateDummySprite("FaceHappy");
            Sprite neutralSprite = CreateDummySprite("FaceNeutral");
            Sprite stressedSprite = CreateDummySprite("FaceStressed");

            SetPrivateObjectField(hud, "_stressCircleBackground", stressCircleBg);
            SetPrivateObjectField(hud, "_stressRingFill", stressRingFill);
            SetPrivateObjectField(hud, "_stressFaceIcon", stressFaceIcon);
            SetPrivateObjectField(hud, "_faceHappySprite", happySprite);
            SetPrivateObjectField(hud, "_faceNeutralSprite", neutralSprite);
            SetPrivateObjectField(hud, "_faceStressedSprite", stressedSprite);

            hud.SetReferences(session, bus, door, null, null, null, null, null);

            CampusUiThemeAsset theme = hud.Theme;

            // Zona Green (inicial)
            Assert.That(session.Stress.Zone, Is.EqualTo(StressThresholdZone.Green));
            Assert.That(stressCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(stressFaceIcon.sprite, Is.EqualTo(happySprite));
            Assert.That(stressFaceIcon.color, Is.EqualTo(theme.TextOnDark));
            Assert.That(stressRingFill.fillAmount, Is.EqualTo(0f).Within(0.001f));

            // Transición a zona Yellow
            double yellowTarget = session.GameplayTuning.Stress.YellowThreshold + 5.0;
            session.Stress.ApplyIncrease(yellowTarget);
            Assert.That(session.Stress.Zone, Is.EqualTo(StressThresholdZone.Yellow));
            Assert.That(stressCircleBg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(stressFaceIcon.sprite, Is.EqualTo(neutralSprite));
            Assert.That(stressFaceIcon.color, Is.EqualTo(theme.TextOnDark));
            Assert.That(stressRingFill.fillAmount, Is.EqualTo((float)session.Stress.Normalized).Within(0.001f));

            // Transición a zona Red
            double deltaToRed = (session.GameplayTuning.Stress.RedThreshold - session.Stress.Value) + 5.0;
            session.Stress.ApplyIncrease(deltaToRed);
            Assert.That(session.Stress.Zone, Is.EqualTo(StressThresholdZone.Red));
            Assert.That(stressCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(stressFaceIcon.sprite, Is.EqualTo(stressedSprite));
            Assert.That(stressFaceIcon.color, Is.EqualTo(theme.TextOnDark));
            Assert.That(stressRingFill.fillAmount, Is.EqualTo((float)session.Stress.Normalized).Within(0.001f));
            Assert.That(stressRingFill.color, Is.EqualTo(theme.TextOnDark));

            // Alerta al alcanzar 100% de estrés -> contorno parpadea en SignalAmber
            session.Stress.ApplyIncrease(100.0);
            Assert.That(stressRingFill.fillAmount, Is.EqualTo(1f).Within(0.001f));
            Assert.That(stressRingFill.color.r, Is.EqualTo(theme.SignalAmber.r).Within(0.01f));
            Assert.That(stressRingFill.color.g, Is.EqualTo(theme.SignalAmber.g).Within(0.01f));
            Assert.That(stressRingFill.color.b, Is.EqualTo(theme.SignalAmber.b).Within(0.01f));

            // Al bajar por debajo del máximo -> vuelve a blanco sólido
            session.Stress.ApplyGoodStop();
            Assert.That(stressRingFill.color, Is.EqualTo(theme.TextOnDark));
        }

        [Test]
        public void PassengersIndicator_UpdateOccupancy_FormatsCountAndCapacityWithMinimumFontSize()
        {
            var (session, bus, door) = CreateSimulationRig();

            // Preparamos un PassengerLedger con 40 pasajeros esperando en la parada 0
            List<PassengerDestination> destinations = new List<PassengerDestination>(40);
            for (int i = 0; i < 40; i++)
            {
                destinations.Add(new PassengerDestination(0, 1));
            }
            PassengerSpawnPlan plan = new PassengerSpawnPlan(1, 20, destinations, 2);
            PassengerLedger ledger = new PassengerLedger(plan, session.GameplayTuning.Passengers);

            FieldInfo ledgerField = typeof(ShiftSessionController).GetField("_passengerLedger", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(ledgerField, Is.Not.Null, "No se encontró el campo _passengerLedger en ShiftSessionController.");
            ledgerField.SetValue(session, ledger);

            GameObject hudGo = new GameObject("HUD_PassengersIndicator");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            TMP_Text passengersCircleText = CreateTextObject("Text_OccupancyValue", 18f);
            Image passengersCircleBg = CreateImageObject("PassengersCircleBg");
            Image passengersAlertRing = CreateImageObject("PassengersAlertRing");
            passengersAlertRing.enabled = false;
            SetPrivateObjectField(hud, "_passengersCircleText", passengersCircleText);
            SetPrivateObjectField(hud, "_passengersCircleBackground", passengersCircleBg);
            SetPrivateObjectField(hud, "_passengersAlertRing", passengersAlertRing);

            hud.SetReferences(session, bus, door, null, null, null, null, null);
            CampusUiThemeAsset theme = hud.Theme;

            Assert.That(passengersCircleText.fontSize, Is.GreaterThanOrEqualTo(18f));
            Assert.That(passengersCircleText.text, Is.EqualTo("0/40"));
            Assert.That(passengersCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(passengersAlertRing.enabled, Is.False);

            // Suben 24 pasajeros (60% -> amarillo, sin alerta de lleno)
            for (int i = 0; i < 24; i++)
            {
                Assert.That(session.Passengers.BoardOne(0, doorsOpen: true), Is.True);
            }
            session.TriggerPassengersBoardedForTest(0, new BoardingResult(BoardingOutcome.Boarded, 24, 16));
            Assert.That(passengersCircleText.text, Is.EqualTo("24/40"));
            Assert.That(passengersCircleBg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(passengersAlertRing.enabled, Is.False);

            // Suben 10 más (34/40 = 85% -> rojo, sin alerta de lleno todavía)
            for (int i = 0; i < 10; i++)
            {
                Assert.That(session.Passengers.BoardOne(0, doorsOpen: true), Is.True);
            }
            session.TriggerPassengersBoardedForTest(0, new BoardingResult(BoardingOutcome.Boarded, 10, 6));
            Assert.That(passengersCircleText.text, Is.EqualTo("34/40"));
            Assert.That(passengersCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(passengersAlertRing.enabled, Is.False);

            // Suben los 6 restantes hasta aforo completo (40/40 -> rojo + contorno parpadeante amarillo)
            for (int i = 0; i < 6; i++)
            {
                Assert.That(session.Passengers.BoardOne(0, doorsOpen: true), Is.True);
            }
            session.TriggerPassengersBoardedForTest(0, new BoardingResult(BoardingOutcome.Boarded, 6, 0));
            Assert.That(passengersCircleText.text, Is.EqualTo("40/40"));
            Assert.That(passengersCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(passengersAlertRing.enabled, Is.True);
            Assert.That(passengersAlertRing.color.r, Is.EqualTo(theme.SignalAmber.r).Within(0.01f));

            // Al bajar 1 pasajero (< 40), deja de parpadear el contorno
            Assert.That(session.Passengers.AlightOne(1), Is.True);
            session.TriggerPassengersAlightedForTest(1, new AlightingResult(1, 39));
            Assert.That(passengersCircleText.text, Is.EqualTo("39/40"));
            Assert.That(passengersAlertRing.enabled, Is.False);
        }

        [Test]
        public void DoorsAlertRing_ActivatesAfterTenSecondsOpen_AndClearsOnClose()
        {
            var (session, bus, door) = CreateSimulationRig();
            GameObject hudGo = new GameObject("HUD_DoorsAlert");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            Image doorsCircleBg = CreateImageObject("DoorsCircleBg");
            Image doorsAlertRing = CreateImageObject("DoorsAlertRing");
            doorsAlertRing.enabled = false;
            SetPrivateObjectField(hud, "_doorsCircleBackground", doorsCircleBg);
            SetPrivateObjectField(hud, "_doorsAlertRing", doorsAlertRing);

            hud.SetReferences(session, bus, door, null, null, null, null, null);
            Assert.That(doorsAlertRing.enabled, Is.False);

            door.OpenDoors();
            Assert.That(doorsAlertRing.enabled, Is.False);

            FieldInfo openTimerField = typeof(DrivingHUDController).GetField("_doorsOpenDurationSeconds", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(openTimerField, Is.Not.Null);
            openTimerField.SetValue(hud, 10.5f);

            hud.RefreshAll();
            Assert.That(doorsAlertRing.enabled, Is.True);
            Assert.That(doorsAlertRing.color.r, Is.EqualTo(hud.Theme.SignalAmber.r).Within(0.01f));

            door.CloseDoors();
            Assert.That(doorsAlertRing.enabled, Is.False);
        }

        [Test]
        public void HornIndicator_ReactsToCooldownProgress_UpdatesBackgroundColorAndContourFill()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.StartShift();

            GameObject hudGo = new GameObject("HUD_HornIndicator");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            Image hornCircleBg = CreateImageObject("Img_HornCircleBg");
            Image hornContourFill = CreateImageObject("Img_HornContourFill");
            hornContourFill.type = Image.Type.Filled;
            Image hornIcon = CreateImageObject("Icon_Horn");
            GameObject hornKeyBadge = new GameObject("Badge_HornKey", typeof(RectTransform));
            _createdObjects.Add(hornKeyBadge);

            SetPrivateObjectField(hud, "_hornCircleBackground", hornCircleBg);
            SetPrivateObjectField(hud, "_hornContourFill", hornContourFill);
            SetPrivateObjectField(hud, "_hornIcon", hornIcon);
            SetPrivateObjectField(hud, "_hornKeyBadge", hornKeyBadge);

            hud.SetReferences(session, bus, door, null, null, null, null, null);
            CampusUiThemeAsset theme = hud.Theme;

            // Estado inicial listo: fondo BusGreenSoft y contorno 0
            Assert.That(session.Horn.IsReady, Is.True);
            Assert.That(hornCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(hornContourFill.fillAmount, Is.EqualTo(0f).Within(0.001f));

            // Al tocar el claxon: pasa inmediatamente a AlertRed y contorno 1.0
            Assert.That(session.TryTriggerHorn(), Is.True);
            Assert.That(session.Horn.IsReady, Is.False);
            Assert.That(hornCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(hornContourFill.fillAmount, Is.EqualTo(1f).Within(0.001f));

            // A mitad de enfriamiento (progress = 0.5, 15 s): fondo AlertRed y contorno 0.5
            session.Horn.Advance(15.0);
            Assert.That(session.Horn.CooldownProgress, Is.EqualTo(0.5).Within(0.001));
            Assert.That(hornCircleBg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(hornContourFill.fillAmount, Is.EqualTo(0.5f).Within(0.001f));

            // Al superar el 70% (21.5 s): fondo cambia a SignalAmber y contorno = 1 - progress
            session.Horn.Advance(6.5);
            Assert.That(session.Horn.CooldownProgress, Is.GreaterThanOrEqualTo(0.70));
            Assert.That(hornCircleBg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(hornContourFill.fillAmount, Is.EqualTo(1f - (float)session.Horn.CooldownProgress).Within(0.001f));

            // Al completar los 30 s: fondo vuelve a BusGreenSoft y contorno 0
            session.Horn.Advance(8.5);
            Assert.That(session.Horn.IsReady, Is.True);
            Assert.That(hornCircleBg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(hornContourFill.fillAmount, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void DrivingHudScaffoldBuilder_CreatesStatusIndicatorsAndPreservesHornBadge()
        {
            var (session, bus, door) = CreateSimulationRig();

            Type builderType = Type.GetType("CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder, Game.Editor");
            Assert.That(builderType, Is.Not.Null, "No se pudo resolver DrivingHudScaffoldBuilder en el ensamblado Game.Editor.");

            MethodInfo buildMethod = builderType.GetMethod("BuildHudAndEventSystem", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildMethod, Is.Not.Null, "No se encontró el método BuildHudAndEventSystem.");

            Canvas canvas = (Canvas)buildMethod.Invoke(null, new object[] { session, bus, door, null, "LÍNEA CAMPUS" });
            Assert.That(canvas, Is.Not.Null);
            _createdObjects.Add(canvas.gameObject);

            Transform panelStatusIndicators = canvas.transform.Find("Panel_StatusIndicators");
            Assert.That(panelStatusIndicators, Is.Not.Null, "Falta Panel_StatusIndicators en Canvas_HUD.");

            RectTransform panelRt = panelStatusIndicators.GetComponent<RectTransform>();
            Assert.That(panelRt.anchoredPosition.x, Is.EqualTo(24f).Within(0.01f));
            Assert.That(panelRt.anchoredPosition.y, Is.EqualTo(296f).Within(0.01f));

            Transform stressIndicator = panelStatusIndicators.Find("Indicator_Stress");
            Transform passengersIndicator = panelStatusIndicators.Find("Indicator_Passengers");
            Transform doorsIndicator = panelStatusIndicators.Find("Indicator_Doors");
            Transform hornIndicator = panelStatusIndicators.Find("Indicator_Horn");

            Assert.That(stressIndicator, Is.Not.Null, "Falta Indicator_Stress.");
            Assert.That(passengersIndicator, Is.Not.Null, "Falta Indicator_Passengers.");
            Assert.That(doorsIndicator, Is.Not.Null, "Falta Indicator_Doors.");
            Assert.That(hornIndicator, Is.Not.Null, "Falta Indicator_Horn.");

            Transform doorsKeyBadge = doorsIndicator.Find("Badge_DoorsKey");
            Assert.That(doorsKeyBadge, Is.Not.Null, "Falta Badge_DoorsKey dentro de Indicator_Doors.");
            TMP_Text doorsKeyText = doorsKeyBadge.GetComponentInChildren<TMP_Text>();
            Assert.That(doorsKeyText, Is.Not.Null);
            Assert.That(doorsKeyText.text, Is.EqualTo("E"));

            Transform hornKeyBadge = hornIndicator.Find("Badge_HornKey");
            Assert.That(hornKeyBadge, Is.Not.Null, "Falta Badge_HornKey dentro de Indicator_Horn.");

            Transform occupancyTextTf = passengersIndicator.Find("Text_OccupancyValue");
            Assert.That(occupancyTextTf, Is.Not.Null, "Falta Text_OccupancyValue dentro de Indicator_Passengers.");
            TMP_Text occupancyTmp = occupancyTextTf.GetComponent<TMP_Text>();
            Assert.That(occupancyTmp, Is.Not.Null);
            Assert.That(occupancyTmp.fontSize, Is.GreaterThanOrEqualTo(18f));

            Assert.That(canvas.transform.Find("Panel_HornBadge"), Is.Null, "Panel_HornBadge legado no debe existir en Canvas_HUD.");
            Assert.That(canvas.transform.Find("Panel_StressAndHorn"), Is.Null, "Panel_StressAndHorn legado no debe existir en Canvas_HUD.");

            DrivingHUDController hud = canvas.GetComponent<DrivingHUDController>();
            Assert.That(hud, Is.Not.Null);

            SerializedObject hudSo = new SerializedObject(hud);
            Assert.That(hudSo.FindProperty("_hornStatusText").objectReferenceValue, Is.Null, "_hornStatusText legado debe quedar null.");
            Assert.That(hudSo.FindProperty("_hornCircleBackground").objectReferenceValue, Is.Not.Null, "_hornCircleBackground debe estar enlazado.");
            Assert.That(hudSo.FindProperty("_hornContourFill").objectReferenceValue, Is.Not.Null, "_hornContourFill debe estar enlazado.");
            Assert.That(hudSo.FindProperty("_hornIcon").objectReferenceValue, Is.Not.Null, "_hornIcon debe estar enlazado.");
            Assert.That(hudSo.FindProperty("_hornKeyBadge").objectReferenceValue, Is.EqualTo(hornKeyBadge.gameObject), "_hornKeyBadge debe estar enlazado.");
            Assert.That(hudSo.FindProperty("_panelStatusIndicators").objectReferenceValue, Is.EqualTo(panelStatusIndicators.gameObject));
            Assert.That(hudSo.FindProperty("_passengersCircleText").objectReferenceValue, Is.EqualTo(occupancyTmp));
        }

        [Test]
        public void DrivingHudScaffoldBuilder_PlacesArcIndicatorsWithoutOverlap_AndCreatesSpeedLimiterAndClockTag()
        {
            var (session, bus, door) = CreateSimulationRig();

            Type builderType = Type.GetType("CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder, Game.Editor");
            Assert.That(builderType, Is.Not.Null);
            MethodInfo buildMethod = builderType.GetMethod("BuildHudAndEventSystem", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildMethod, Is.Not.Null);

            Canvas canvas = (Canvas)buildMethod.Invoke(null, new object[] { session, bus, door, null, "LÍNEA CAMPUS" });
            Assert.That(canvas, Is.Not.Null);
            _createdObjects.Add(canvas.gameObject);

            RectTransform panelRt = canvas.transform.Find("Panel_StatusIndicators").GetComponent<RectTransform>();
            RectTransform doorsRt = panelRt.Find("Indicator_Doors").GetComponent<RectTransform>();
            RectTransform hornRt = panelRt.Find("Indicator_Horn").GetComponent<RectTransform>();
            RectTransform limiterRt = panelRt.Find("Indicator_SpeedLimiter").GetComponent<RectTransform>();

            Vector2 panelOrigin = panelRt.anchoredPosition;
            Vector2 doorsCenter = panelOrigin + doorsRt.anchoredPosition + doorsRt.sizeDelta * 0.5f;
            Vector2 hornCenter = panelOrigin + hornRt.anchoredPosition + hornRt.sizeDelta * 0.5f;
            Vector2 limiterCenter = panelOrigin + limiterRt.anchoredPosition + limiterRt.sizeDelta * 0.5f;

            Assert.That(doorsCenter.x, Is.EqualTo(238f).Within(0.1f));
            Assert.That(doorsCenter.y, Is.EqualTo(338f).Within(0.1f));
            Assert.That(hornCenter.x, Is.EqualTo(322f).Within(0.1f));
            Assert.That(hornCenter.y, Is.EqualTo(322f).Within(0.1f));
            Assert.That(limiterCenter.x, Is.EqualTo(338f).Within(0.1f));
            Assert.That(limiterCenter.y, Is.EqualTo(238f).Within(0.1f));

            float radius = doorsRt.sizeDelta.x * 0.5f;
            Vector2 minimapCorner = new Vector2(284f, 284f);

            // Distancia ~16 px desde el borde del círculo al borde/esquina (284, 284) de Panel_Minimap
            Assert.That(Vector2.Distance(hornCenter, minimapCorner) - radius, Is.EqualTo(15.74f).Within(1.0f));
            Assert.That((limiterCenter.x - radius) - minimapCorner.x, Is.EqualTo(16f).Within(0.5f));
            Assert.That((doorsCenter.y - radius) - minimapCorner.y, Is.EqualTo(16f).Within(0.5f));

            // Sin solape entre círculos adyacentes
            float minCenterDistance = doorsRt.sizeDelta.x;
            Assert.That(Vector2.Distance(doorsCenter, hornCenter), Is.GreaterThanOrEqualTo(minCenterDistance));
            Assert.That(Vector2.Distance(hornCenter, limiterCenter), Is.GreaterThanOrEqualTo(minCenterDistance));

            // Badge "X" en Indicator_SpeedLimiter
            Transform keyBadge = limiterRt.Find("Badge_Key_X");
            Assert.That(keyBadge, Is.Not.Null, "Falta Badge_Key_X dentro de Indicator_SpeedLimiter.");
            TMP_Text keyText = keyBadge.GetComponentInChildren<TMP_Text>();
            Assert.That(keyText, Is.Not.Null);
            Assert.That(keyText.text, Is.EqualTo("X"));

            DrivingHUDController hud = canvas.GetComponentInChildren<DrivingHUDController>(true);
            Assert.That(hud, Is.Not.Null);
            hud.RefreshAll();

            // Etiqueta discreta Text_ClockScheduleRange bajo Panel_ShiftClock (hermana en Canvas_HUD)
            Transform shiftClock = canvas.transform.Find("Panel_ShiftClock");
            Assert.That(shiftClock, Is.Not.Null, "Falta Panel_ShiftClock en Canvas_HUD.");
            Transform scheduleTag = canvas.transform.Find("Panel_ClockScheduleTag");
            Assert.That(scheduleTag, Is.Not.Null, "Falta Panel_ClockScheduleTag en Canvas_HUD.");
            TMP_Text rangeText = scheduleTag.Find("Text_ClockScheduleRange")?.GetComponent<TMP_Text>();
            Assert.That(rangeText, Is.Not.Null, "Falta Text_ClockScheduleRange en Panel_ClockScheduleTag.");
            Assert.That(rangeText.text, Is.EqualTo(session.ActiveSchedule.FormatRange24h()));
            Assert.That(rangeText.text, Does.Match(@"^\d{2}:\d{2} - \d{2}:\d{2}$"));
        }

        [Test]
        public void SpeedLimiterIndicator_DefaultsGreenWithLimitValue_AndTogglesRedWithKeyXBadge()
        {
            var (session, bus, door) = CreateSimulationRig();
            BusInputReader inputReader = bus.gameObject.AddComponent<BusInputReader>();
            inputReader.ReadHardwareInput = false;
            session.SetInputReader(inputReader);
            session.Initialize();

            Type builderType = Type.GetType("CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder, Game.Editor");
            Assert.That(builderType, Is.Not.Null);
            MethodInfo buildMethod = builderType.GetMethod("BuildHudAndEventSystem", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildMethod, Is.Not.Null);

            Canvas canvas = (Canvas)buildMethod.Invoke(null, new object[] { session, bus, door, null, "LÍNEA CAMPUS" });
            _createdObjects.Add(canvas.gameObject);

            DrivingHUDController hud = canvas.GetComponent<DrivingHUDController>();
            hud.RefreshAll();
            CampusUiThemeAsset theme = hud.Theme;

            Transform limiterTf = canvas.transform.Find("Panel_StatusIndicators/Indicator_SpeedLimiter");
            Assert.That(limiterTf, Is.Not.Null);
            Image bgImage = limiterTf.Find("Img_SpeedLimiterBg")?.GetComponent<Image>();
            TMP_Text valueText = limiterTf.Find("Text_SpeedLimiterValue")?.GetComponent<TMP_Text>();
            TMP_Text badgeText = limiterTf.Find("Badge_Key_X/Text_SpeedLimiterKey")?.GetComponent<TMP_Text>();

            Assert.That(bgImage, Is.Not.Null);
            Assert.That(valueText, Is.Not.Null);
            Assert.That(badgeText, Is.Not.Null);

            // ON por defecto -> fondo verde y valor numérico del límite
            Assert.That(session.IsSpeedLimiterEnabled, Is.True);
            Assert.That(bgImage.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(valueText.text, Is.EqualTo(Mathf.RoundToInt(session.CurrentRoadSpeedLimitKmh).ToString()));
            Assert.That(badgeText.text, Is.EqualTo("X"));

            // Configuración de Text_SpeedLimiterValue para soportar hasta 3 dígitos ("100")
            Assert.That(valueText.enableAutoSizing, Is.True);
            Assert.That(valueText.fontSizeMin, Is.LessThanOrEqualTo(16f));
            Assert.That(valueText.rectTransform.sizeDelta.x, Is.EqualTo(48f).Within(0.01f));
            valueText.text = "100";
            valueText.ForceMeshUpdate();
            Assert.That(valueText.textInfo.characterCount, Is.EqualTo(3));

            // Alternar a OFF mediante TriggerToggleSpeedLimiter() -> fondo rojo y badge "X"
            inputReader.TriggerToggleSpeedLimiter();
            hud.RefreshAll();
            Assert.That(session.IsSpeedLimiterEnabled, Is.False);
            Assert.That(bgImage.color, Is.EqualTo(theme.AlertRed));
            Assert.That(badgeText.text, Is.EqualTo("X"));

            // Alternar de vuelta a ON mediante ToggleSpeedLimiter() -> fondo verde
            session.ToggleSpeedLimiter();
            hud.RefreshAll();
            Assert.That(session.IsSpeedLimiterEnabled, Is.True);
            Assert.That(bgImage.color, Is.EqualTo(theme.BusGreenSoft));
        }

        [Test]
        public void StopRequestedPilotAndBorder_ActivateTwoSecondsAfterLeavingStop_ClearInStop_AndReactivateOnNextLeg()
        {
            var (session, bus, door) = CreateSimulationRig();

            // Preparamos pasajeros a bordo con bajadas en parada 1 y parada 2
            var destinations = new List<PassengerDestination>
            {
                new PassengerDestination(0, 1),
                new PassengerDestination(0, 2)
            };
            var plan = new PassengerSpawnPlan(1, 20, destinations, 3);
            var ledger = new PassengerLedger(plan, session.GameplayTuning.Passengers);

            FieldInfo ledgerField = typeof(ShiftSessionController).GetField("_passengerLedger", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo secondsLeftField = typeof(ShiftSessionController).GetField("<SecondsSinceLeftStop>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo activeTriggerField = typeof(ShiftSessionController).GetField("_activeStopTrigger", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo lastPassedField = typeof(ShiftSessionController).GetField("_lastPassedStopIndex", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(ledgerField, Is.Not.Null);
            Assert.That(secondsLeftField, Is.Not.Null);
            Assert.That(activeTriggerField, Is.Not.Null);
            Assert.That(lastPassedField, Is.Not.Null);

            ledgerField.SetValue(session, ledger);
            Assert.That(session.Passengers.BoardOne(0, doorsOpen: true), Is.True);
            Assert.That(session.Passengers.BoardOne(0, doorsOpen: true), Is.True);
            lastPassedField.SetValue(session, 0);
            Assert.That(session.NextExpectedStopIndex, Is.EqualTo(1));

            GameObject hudGo = new GameObject("HUD_StopRequested");
            _createdObjects.Add(hudGo);
            DrivingHUDController hud = hudGo.AddComponent<DrivingHUDController>();

            Image nextStopBorder = CreateImageObject("Img_NextStopBorder");
            TMP_Text stopRequestedPilot = CreateTextObject("Text_StopRequestedPilot", 18f);
            hud.SetReferences(session, bus, door, null, null, null, null, null);
            hud.SetSpeedLimiterAndStopRequestReferences(null, null, null, nextStopBorder, stopRequestedPilot);

            CampusUiThemeAsset theme = hud.Theme;

            // 0..1.9 s tras salir de parada -> apagado
            secondsLeftField.SetValue(session, 0f);
            hud.RefreshAll();
            Assert.That(session.IsStopRequestedActive, Is.False);
            Assert.That(nextStopBorder.color, Is.EqualTo(theme.BorderGranite));
            Assert.That(stopRequestedPilot.text, Is.EqualTo("PARADA SOLICITADA"));
            Assert.That(stopRequestedPilot.color.a, Is.LessThan(0.5f));

            secondsLeftField.SetValue(session, 1.9f);
            hud.RefreshAll();
            Assert.That(session.IsStopRequestedActive, Is.False);
            Assert.That(nextStopBorder.color, Is.EqualTo(theme.BorderGranite));

            // >= 2.0 s tras salir de parada -> encendido en rojo fijo
            secondsLeftField.SetValue(session, 2.0f);
            hud.RefreshAll();
            Assert.That(session.IsStopRequestedActive, Is.True);
            Assert.That(nextStopBorder.color, Is.EqualTo(theme.AlertRed));
            Assert.That(stopRequestedPilot.color.r, Is.GreaterThan(0.9f));
            Assert.That(stopRequestedPilot.color.a, Is.EqualTo(1f).Within(0.01f));

            // Al entrar en la parada -> se apaga
            GameObject stopZoneGo = new GameObject("DummyStopTrigger");
            _createdObjects.Add(stopZoneGo);
            StopZoneTrigger dummyTrigger = stopZoneGo.AddComponent<StopZoneTrigger>();
            activeTriggerField.SetValue(session, dummyTrigger);
            hud.RefreshAll();
            Assert.That(session.IsBusInAnyStopZone, Is.True);
            Assert.That(session.IsStopRequestedActive, Is.False);
            Assert.That(nextStopBorder.color, Is.EqualTo(theme.BorderGranite));
            Assert.That(stopRequestedPilot.color.a, Is.LessThan(0.5f));

            // Baja el pasajero de parada 1, avanza a parada 2, sale de la zona y tras 2.0 s se reactiva para parada 2
            Assert.That(session.Passengers.AlightOne(1), Is.True);
            lastPassedField.SetValue(session, 1);
            Assert.That(session.NextExpectedStopIndex, Is.EqualTo(2));
            activeTriggerField.SetValue(session, null);
            secondsLeftField.SetValue(session, 1.5f);
            hud.RefreshAll();
            Assert.That(session.IsStopRequestedActive, Is.False);

            secondsLeftField.SetValue(session, 2.0f);
            hud.RefreshAll();
            Assert.That(session.IsStopRequestedActive, Is.True);
            Assert.That(nextStopBorder.color, Is.EqualTo(theme.AlertRed));
            Assert.That(stopRequestedPilot.color.a, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void DrivingHudScaffoldBuilder_CreatesShiftInfoPanelInTopLeftWithoutOverlap_BeforeModals()
        {
            var (session, bus, door) = CreateSimulationRig();

            Type builderType = Type.GetType("CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder, Game.Editor");
            Assert.That(builderType, Is.Not.Null);
            MethodInfo buildMethod = builderType.GetMethod("BuildHudAndEventSystem", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildMethod, Is.Not.Null);

            Canvas canvas = (Canvas)buildMethod.Invoke(null, new object[] { session, bus, door, null, "LÍNEA CAMPUS" });
            Assert.That(canvas, Is.Not.Null);
            _createdObjects.Add(canvas.gameObject);

            Transform shiftInfoTf = canvas.transform.Find("Panel_ShiftInfo");
            Assert.That(shiftInfoTf, Is.Not.Null, "Falta Panel_ShiftInfo en Canvas_HUD.");

            RectTransform shiftInfoRt = shiftInfoTf.GetComponent<RectTransform>();
            Assert.That(shiftInfoRt.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(shiftInfoRt.anchorMax, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(shiftInfoRt.pivot, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(shiftInfoRt.anchoredPosition, Is.EqualTo(new Vector2(30f, -40f)));
            Assert.That(shiftInfoRt.sizeDelta.x, Is.LessThanOrEqualTo(330f));

            Canvas subCanvas = shiftInfoTf.GetComponent<Canvas>();
            Assert.That(subCanvas, Is.Not.Null, "Panel_ShiftInfo debe tener su propio sub-Canvas.");
            Assert.That(subCanvas.overrideSorting, Is.False, "El sub-Canvas de Panel_ShiftInfo debe tener overrideSorting == false.");

            Transform pauseMenuTf = canvas.transform.Find("Panel_PauseMenu");
            Transform shiftSummaryTf = canvas.transform.Find("Panel_ShiftSummary");
            Assert.That(pauseMenuTf, Is.Not.Null);
            Assert.That(shiftSummaryTf, Is.Not.Null);
            Assert.That(shiftInfoTf.GetSiblingIndex(), Is.LessThan(pauseMenuTf.GetSiblingIndex()));
            Assert.That(shiftInfoTf.GetSiblingIndex(), Is.LessThan(shiftSummaryTf.GetSiblingIndex()));

            RectTransform nextStopRt = canvas.transform.Find("Panel_NextStopLed").GetComponent<RectTransform>();
            RectTransform statusRt = canvas.transform.Find("Panel_StatusIndicators").GetComponent<RectTransform>();

            Rect shiftInfoRect = ComputeReferenceRect1080p(shiftInfoRt);
            Rect nextStopRect = ComputeReferenceRect1080p(nextStopRt);
            Rect statusRect = ComputeReferenceRect1080p(statusRt);

            Assert.That(shiftInfoRect.Overlaps(nextStopRect), Is.False, "Panel_ShiftInfo no debe solapar Panel_NextStopLed.");
            Assert.That(shiftInfoRect.Overlaps(statusRect), Is.False, "Panel_ShiftInfo no debe solapar Panel_StatusIndicators.");

            Assert.That(shiftInfoTf.Find("Text_InfoPassengers")?.GetComponent<TMP_Text>(), Is.Not.Null);
            Assert.That(shiftInfoTf.Find("Text_InfoRemainingStops")?.GetComponent<TMP_Text>(), Is.Not.Null);
            Assert.That(shiftInfoTf.Find("Row_InfoReputation/Text_InfoReputationIndex")?.GetComponent<TMP_Text>(), Is.Not.Null);

            Image trendIcon = shiftInfoTf.Find("Row_InfoReputation/Icon_InfoReputationTrend")?.GetComponent<Image>();
            Assert.That(trendIcon, Is.Not.Null);
            Assert.That(trendIcon.rectTransform.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(trendIcon.enabled, Is.True);
            Assert.That(trendIcon.sprite, Is.Not.Null, "Icon_InfoReputationTrend debe tener asignado el sprite hud-trend-triangle.");
        }

        [Test]
        public void DrivingHudController_UpdatesShiftInfoPanelTextsAndTrendIcon_ForNeutralNegativeAndPositiveDelta()
        {
            var (session, bus, door) = CreateSimulationRig();
            session.Initialize(null, 42, 50.0, dailyEventId: "CAMPUS_EXAMS");
            session.StartShift();

            Type builderType = Type.GetType("CampusBusDriver.Editor.Scaffolding.DrivingHudScaffoldBuilder, Game.Editor");
            Assert.That(builderType, Is.Not.Null);
            MethodInfo buildMethod = builderType.GetMethod("BuildHudAndEventSystem", BindingFlags.Public | BindingFlags.Static);
            Assert.That(buildMethod, Is.Not.Null);

            Canvas canvas = (Canvas)buildMethod.Invoke(null, new object[] { session, bus, door, null, "LÍNEA CAMPUS" });
            Assert.That(canvas, Is.Not.Null);
            _createdObjects.Add(canvas.gameObject);

            DrivingHUDController hud = canvas.GetComponentInChildren<DrivingHUDController>(true);
            Assert.That(hud, Is.Not.Null);
            CampusUiThemeAsset theme = hud.Theme;

            Transform shiftInfoTf = canvas.transform.Find("Panel_ShiftInfo");
            TMP_Text passengersText = shiftInfoTf.Find("Text_InfoPassengers").GetComponent<TMP_Text>();
            TMP_Text remainingStopsText = shiftInfoTf.Find("Text_InfoRemainingStops").GetComponent<TMP_Text>();
            TMP_Text reputationIndexText = shiftInfoTf.Find("Row_InfoReputation/Text_InfoReputationIndex").GetComponent<TMP_Text>();
            Image trendIcon = shiftInfoTf.Find("Row_InfoReputation/Icon_InfoReputationTrend").GetComponent<Image>();

            // Estado neutro (0.0) -> icono siempre visible en blanco neutro
            hud.RefreshAll();
            Assert.That(passengersText.text, Is.EqualTo($"Pasajeros: 0 / {session.PassengerObjective}"));
            Assert.That(remainingStopsText.text, Is.EqualTo($"Paradas restantes: {session.RemainingStopsCount}"));
            Assert.That(reputationIndexText.text, Is.EqualTo("Índice de reputación: 0.0"));
            Assert.That(trendIcon.enabled, Is.True);
            Assert.That(trendIcon.color, Is.EqualTo(Color.white));
            Assert.That(trendIcon.rectTransform.localRotation.eulerAngles.z, Is.EqualTo(0f).Within(0.5f));

            // Estado negativo (colisión) -> texto sin signo y icono rojo apuntando abajo (180 deg)
            session.RecordCollision("Test HUD negative trend");
            hud.RefreshAll();
            Assert.That(reputationIndexText.text, Does.StartWith("Índice de reputación: "));
            Assert.That(reputationIndexText.text, Does.Not.Contain("-").And.Not.Contain("+"));
            Assert.That(trendIcon.enabled, Is.True);
            Assert.That(trendIcon.color, Is.EqualTo(theme.AlertRed));
            Assert.That(trendIcon.rectTransform.localRotation.eulerAngles.z, Is.EqualTo(180f).Within(0.5f));

            // Estado positivo (evento favorable sin colisiones) -> texto sin signo y icono verde apuntando arriba (0 deg)
            session.Initialize(null, 42, 50.0, dailyEventId: "FREE_TRANSIT");
            session.StartShift();
            hud.RefreshAll();
            Assert.That(reputationIndexText.text, Does.StartWith("Índice de reputación: "));
            Assert.That(reputationIndexText.text, Does.Not.Contain("-").And.Not.Contain("+"));
            Assert.That(trendIcon.enabled, Is.True);
            Assert.That(trendIcon.color, Is.EqualTo(theme.BusGreen));
            Assert.That(trendIcon.rectTransform.localRotation.eulerAngles.z, Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void SpeedoDialTexture_HasDarkNeutralLuminanceWithoutBlueDominance()
        {
            const string texturePath = "Assets/UI/Textures/Tex_Speedo_Dial.png";
            Assert.That(File.Exists(texturePath), Is.True, $"No existe la textura '{texturePath}'.");

            byte[] pngBytes = File.ReadAllBytes(texturePath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            _createdAssets.Add(tex);
            Assert.That(tex.LoadImage(pngBytes), Is.True, "No se pudo decodificar Tex_Speedo_Dial.png.");

            Color[] pixels = tex.GetPixels();
            int opaqueCount = 0;
            double luminanceSum = 0.0;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color p = pixels[i];
                if (p.a <= 0.1f)
                {
                    continue;
                }

                opaqueCount++;
                float lum = (0.2126f * p.r) + (0.7152f * p.g) + (0.0722f * p.b);
                luminanceSum += lum;
                Assert.That(Mathf.Abs(p.b - p.r), Is.LessThanOrEqualTo(0.03f), $"Dominancia azul detectada en Tex_Speedo_Dial.png (r={p.r:F3}, b={p.b:F3}).");
            }

            Assert.That(opaqueCount, Is.GreaterThan(0), "Tex_Speedo_Dial.png no tiene píxeles visibles.");
            double meanLuminance = luminanceSum / opaqueCount;
            Assert.That(meanLuminance, Is.LessThan(0.25), $"Luminancia media del dial demasiado alta: {meanLuminance:F3}");
        }

        [Test, Category("Scene")]
        public void CaceresCampusIntegratedScene_SpeedLimiterTextAndHudButtons_MatchExpectedSetup()
        {
            const string scenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
            Scene scene = OpenSceneForInspection(scenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                Transform limiterValueTf = FindTransformByPathInScene(scene, "Canvas_HUD/Panel_StatusIndicators/Indicator_SpeedLimiter/Text_SpeedLimiterValue");
                Assert.That(limiterValueTf, Is.Not.Null, "Falta Text_SpeedLimiterValue en CaceresCampusIntegrated.");
                TMP_Text valueText = limiterValueTf.GetComponent<TMP_Text>();
                Assert.That(valueText, Is.Not.Null);
                Assert.That(valueText.enableAutoSizing, Is.True);
                Assert.That(valueText.fontSizeMin, Is.LessThanOrEqualTo(16f));
                Assert.That(valueText.rectTransform.sizeDelta.x, Is.EqualTo(48f).Within(0.01f));
                valueText.text = "100";
                valueText.ForceMeshUpdate();
                Assert.That(valueText.textInfo.characterCount, Is.EqualTo(3));

                string[] hudButtonNames = { "Btn_Help", "Btn_Settings", "Btn_Restart" };
                for (int i = 0; i < hudButtonNames.Length; i++)
                {
                    GameObject btnGo = FindGameObjectInScene(scene, hudButtonNames[i]);
                    Assert.That(btnGo, Is.Not.Null, $"Falta '{hudButtonNames[i]}' en CaceresCampusIntegrated.");

                    UiButtonHoverAnimator hoverAnimator = btnGo.GetComponent<UiButtonHoverAnimator>();
                    Assert.That(hoverAnimator, Is.Not.Null, $"'{hudButtonNames[i]}' debe tener UiButtonHoverAnimator.");
                    Assert.That(hoverAnimator.enabled, Is.True, $"UiButtonHoverAnimator en '{hudButtonNames[i]}' debe estar habilitado.");
                    Assert.That(btnGo.GetComponent<ThemedButton>(), Is.Null, $"'{hudButtonNames[i]}' no debe tener ThemedButton.");

                    Outline outline = btnGo.GetComponent<Outline>();
                    Assert.That(outline, Is.Not.Null, $"'{hudButtonNames[i]}' debe preservar su componente Outline.");
                    Assert.That(outline.enabled, Is.True, $"Outline en '{hudButtonNames[i]}' debe estar habilitado.");
                }
            }
            finally
            {
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void CaceresCampusIntegratedScene_ShiftInfoReputationIndexText_HasSufficientHeightAndOverflow()
        {
            const string scenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
            Scene scene = OpenSceneForInspection(scenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                Transform repIndexTf = FindTransformByPathInScene(
                    scene,
                    "Canvas_HUD/Panel_ShiftInfo/Row_InfoReputation/Text_InfoReputationIndex");
                Assert.That(repIndexTf, Is.Not.Null, "Falta Text_InfoReputationIndex en Panel_ShiftInfo de CaceresCampusIntegrated.");

                TMP_Text repIndexText = repIndexTf.GetComponent<TMP_Text>();
                Assert.That(repIndexText, Is.Not.Null, "Text_InfoReputationIndex debe tener componente TMP_Text.");
                Assert.That(repIndexText.rectTransform.rect.height, Is.GreaterThanOrEqualTo(34f), "La altura de Text_InfoReputationIndex debe ser >= 34f.");
                Assert.That(repIndexText.extraPadding, Is.True, "Text_InfoReputationIndex debe tener extraPadding == true.");
                Assert.That(repIndexText.overflowMode, Is.EqualTo(TextOverflowModes.Overflow), "Text_InfoReputationIndex debe tener overflowMode == TextOverflowModes.Overflow.");
            }
            finally
            {
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void MainMenuScene_CalendarAndExitButtons_HaveEnabledHoverAnimatorAndNoThemedButton()
        {
            const string mainMenuPath = "Assets/Scenes/MainMenuScene.unity";
            Scene scene = OpenSceneForInspection(mainMenuPath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True);

                string[] buttonNames = { "Btn_OpenAnnualCalendar", "Btn_ExitToProfiles" };
                for (int i = 0; i < buttonNames.Length; i++)
                {
                    GameObject btnGo = FindGameObjectInScene(scene, buttonNames[i]);
                    Assert.That(btnGo, Is.Not.Null, $"Falta '{buttonNames[i]}' en MainMenuScene.");

                    UiButtonHoverAnimator hoverAnimator = btnGo.GetComponent<UiButtonHoverAnimator>();
                    Assert.That(hoverAnimator, Is.Not.Null, $"'{buttonNames[i]}' debe tener UiButtonHoverAnimator.");
                    Assert.That(hoverAnimator.enabled, Is.True, $"UiButtonHoverAnimator en '{buttonNames[i]}' debe estar habilitado.");
                    Assert.That(btnGo.GetComponent<ThemedButton>(), Is.Null, $"'{buttonNames[i]}' no debe tener ThemedButton.");
                }
            }
            finally
            {
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void IntegratedScene_SpeedLimiterHud_TracksBusRoadLimitAcrossRealNetworkLanes()
        {
            const string integratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
            Scene scene = OpenSceneForInspection(integratedScenePath, out bool openedByTest);
            Vector3 originalBusPos = Vector3.zero;
            Quaternion originalBusRot = Quaternion.identity;
            Transform busTransform = null;

            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "No se pudo abrir CaceresCampusIntegrated.unity.");

                ShiftSessionController session = FindComponentInScene<ShiftSessionController>(scene);
                BusController bus = FindComponentInScene<BusController>(scene);
                DrivingHUDController hud = FindComponentInScene<DrivingHUDController>(scene);

                Assert.That(session, Is.Not.Null, "Falta ShiftSessionController en CaceresCampusIntegrated.");
                Assert.That(bus, Is.Not.Null, "Falta BusController en CaceresCampusIntegrated.");
                Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en CaceresCampusIntegrated.");

                busTransform = bus.transform;
                originalBusPos = busTransform.position;
                originalBusRot = busTransform.rotation;

                SerializedObject hudSo = new SerializedObject(hud);
                TMP_Text speedLimiterValueText = hudSo.FindProperty("_speedLimiterValueText")?.objectReferenceValue as TMP_Text;
                Assert.That(speedLimiterValueText, Is.Not.Null, "_speedLimiterValueText debe estar enlazado en DrivingHUDController.");

                SerializedObject sessionSo = new SerializedObject(session);
                TrafficNetworkAsset trafficNetworkAsset = sessionSo.FindProperty("_trafficNetworkAsset")?.objectReferenceValue as TrafficNetworkAsset;
                Assert.That(trafficNetworkAsset, Is.Not.Null, "_trafficNetworkAsset debe estar enlazado en ShiftSessionController.");

                // Asegurar que _sessionController y _busController del HUD están enlazados en EditMode
                SetPrivateObjectField(hud, "_sessionController", session);
                SetPrivateObjectField(hud, "_busController", bus);

                session.Initialize(dailyEventId: "NONE");
                session.StartShift();
                hud.RefreshAll();

                // Verificación en la posición inicial del bus
                Assert.That(
                    bus.SpeedLimiterTargetKmh,
                    Is.EqualTo(session.CurrentRoadSpeedLimitKmh).Within(0.01f),
                    "BusController.SpeedLimiterTargetKmh debe coincidir con CurrentRoadSpeedLimitKmh en spawn.");
                Assert.That(
                    speedLimiterValueText.text,
                    Is.EqualTo(Mathf.RoundToInt(session.CurrentRoadSpeedLimitKmh).ToString()),
                    "Text_SpeedLimiterValue debe coincidir con el límite efectivo en la posición inicial del bus.");

                MethodInfo resolveMethod = typeof(ShiftSessionController).GetMethod(
                    "ResolveCurrentRoadSpeedLimit",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(resolveMethod, Is.Not.Null, "No se encontró ResolveCurrentRoadSpeedLimit en ShiftSessionController.");

                TrafficNetworkGraph graph = trafficNetworkAsset.ToCoreGraph();
                var localResolver = new BusRoadSpeedLimitResolver(
                    graph.Lanes,
                    fallbackSpeedLimitKmh: 50f,
                    busSpeedBonusKmh: BusRoadSpeedLimitResolver.DefaultBusSpeedBonusKmh);

                float[] targetBaseLimits = { 30f, 40f, 50f, 80f, 90f };
                foreach (float targetBase in targetBaseLimits)
                {
                    TrafficLaneSample? matchedSample = null;
                    for (int l = 0; l < graph.Lanes.Count && !matchedSample.HasValue; l++)
                    {
                        TrafficLaneDefinition lane = graph.Lanes[l];
                        if (lane.Samples == null || lane.Samples.Count == 0)
                        {
                            continue;
                        }

                        // Probar primero el punto medio del carril para evitar solapes en intersecciones
                        int midIdx = lane.Samples.Count / 2;
                        for (int offset = 0; offset < lane.Samples.Count; offset++)
                        {
                            int idx = (midIdx + offset) % lane.Samples.Count;
                            TrafficLaneSample candidate = lane.Samples[idx];
                            if (Mathf.Abs(candidate.SpeedLimitKmh - targetBase) > 0.1f)
                            {
                                continue;
                            }

                            Vector3 fwd = new Vector3(candidate.ForwardXZ.X, 0f, candidate.ForwardXZ.Z);
                            if (fwd.sqrMagnitude < 0.01f)
                            {
                                continue;
                            }
                            fwd.Normalize();

                            RoadSpeedLimitSample probe = localResolver.Resolve(
                                candidate.Position.X,
                                candidate.Position.Z,
                                fwd.x,
                                fwd.z,
                                dailyEventSpeedOffsetKmh: 0f,
                                previousBaseLimitKmh: 50f);

                            if (probe.MatchedRoadLane && Mathf.Abs(probe.BaseLimitKmh - targetBase) < 0.1f)
                            {
                                matchedSample = candidate;
                                break;
                            }
                        }
                    }

                    Assert.That(matchedSample.HasValue, Is.True, $"No se encontró muestra limpia de carril para {targetBase} km/h en CaceresTrafficNetwork.asset.");

                    TrafficLaneSample sample = matchedSample.Value;
                    Vector3 sampleFwd = new Vector3(sample.ForwardXZ.X, 0f, sample.ForwardXZ.Z).normalized;
                    busTransform.position = new Vector3(sample.Position.X, sample.Position.Y, sample.Position.Z);
                    busTransform.forward = sampleFwd;

                    resolveMethod.Invoke(session, null);
                    hud.RefreshAll();

                    string expectedText = Mathf.RoundToInt(targetBase + 5f).ToString();
                    Assert.That(
                        session.CurrentRoadSpeedLimitKmh,
                        Is.EqualTo(targetBase + 5f).Within(0.01f),
                        $"CurrentRoadSpeedLimitKmh incorrecto para carril base {targetBase} km/h.");
                    Assert.That(
                        bus.SpeedLimiterTargetKmh,
                        Is.EqualTo(session.CurrentRoadSpeedLimitKmh).Within(0.01f),
                        $"BusController.SpeedLimiterTargetKmh no coincide para carril base {targetBase} km/h.");
                    Assert.That(
                        speedLimiterValueText.text,
                        Is.EqualTo(expectedText),
                        $"Text_SpeedLimiterValue incorrecto para carril base {targetBase} km/h.");
                }
            }
            finally
            {
                if (!openedByTest && busTransform != null)
                {
                    busTransform.SetPositionAndRotation(originalBusPos, originalBusRot);
                }
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        [Test, Category("Scene")]
        public void CaceresCampusIntegratedScene_GamepadBadgesAndRepositionContainer_ArePresentAndWiredWithoutHelpPreviewBadges()
        {
            const string integratedScenePath = "Assets/Scenes/CaceresCampusIntegrated.unity";
            Scene scene = OpenSceneForInspection(integratedScenePath, out bool openedByTest);
            try
            {
                Assert.That(scene.IsValid() && scene.isLoaded, Is.True, "No se pudo abrir CaceresCampusIntegrated.unity.");

                Transform canvasTf = FindTransformByPathInScene(scene, "Canvas_HUD");
                Assert.That(canvasTf, Is.Not.Null, "Falta Canvas_HUD en CaceresCampusIntegrated.");

                DrivingHUDController hud = canvasTf.GetComponent<DrivingHUDController>() ?? FindComponentInScene<DrivingHUDController>(scene);
                Assert.That(hud, Is.Not.Null, "Falta DrivingHUDController en CaceresCampusIntegrated.");

                Transform doorsGamepadTf = FindTransformByPathInScene(scene, "Canvas_HUD/Panel_StatusIndicators/Indicator_Doors/Badge_DoorsGamepad");
                Transform hornGamepadTf = FindTransformByPathInScene(scene, "Canvas_HUD/Panel_StatusIndicators/Indicator_Horn/Badge_HornGamepad");
                Transform speedLimiterGamepadTf = FindTransformByPathInScene(scene, "Canvas_HUD/Panel_StatusIndicators/Indicator_SpeedLimiter/Badge_SpeedLimiterGamepad");
                Transform repositionGamepadTf = FindTransformByPathInScene(scene, "Canvas_HUD/Panel_RepositionNotification/Container_RepositionGamepad");

                Assert.That(doorsGamepadTf, Is.Not.Null, "Falta Badge_DoorsGamepad dentro de Canvas_HUD.");
                Assert.That(hornGamepadTf, Is.Not.Null, "Falta Badge_HornGamepad dentro de Canvas_HUD.");
                Assert.That(speedLimiterGamepadTf, Is.Not.Null, "Falta Badge_SpeedLimiterGamepad dentro de Canvas_HUD.");
                Assert.That(repositionGamepadTf, Is.Not.Null, "Falta Container_RepositionGamepad dentro de Canvas_HUD.");

                SerializedObject hudSo = new SerializedObject(hud);
                Assert.That(hudSo.FindProperty("_doorsGamepadBadge")?.objectReferenceValue, Is.EqualTo(doorsGamepadTf.gameObject), "_doorsGamepadBadge debe estar cableado a Badge_DoorsGamepad.");
                Assert.That(hudSo.FindProperty("_hornGamepadBadge")?.objectReferenceValue, Is.EqualTo(hornGamepadTf.gameObject), "_hornGamepadBadge debe estar cableado a Badge_HornGamepad.");
                Assert.That(hudSo.FindProperty("_speedLimiterGamepadBadge")?.objectReferenceValue, Is.EqualTo(speedLimiterGamepadTf.gameObject), "_speedLimiterGamepadBadge debe estar cableado a Badge_SpeedLimiterGamepad.");
                Assert.That(hudSo.FindProperty("_repositionGamepadContainer")?.objectReferenceValue, Is.EqualTo(repositionGamepadTf.gameObject), "_repositionGamepadContainer debe estar cableado a Container_RepositionGamepad.");

                Assert.That(hudSo.FindProperty("_doorsKeyBadge")?.objectReferenceValue, Is.Not.Null, "_doorsKeyBadge debe estar cableado en DrivingHUDController.");
                Assert.That(hudSo.FindProperty("_hornKeyBadge")?.objectReferenceValue, Is.Not.Null, "_hornKeyBadge debe estar cableado en DrivingHUDController.");
                Assert.That(hudSo.FindProperty("_speedLimiterKeyBadge")?.objectReferenceValue, Is.Not.Null, "_speedLimiterKeyBadge debe estar cableado en DrivingHUDController.");
                Assert.That(hudSo.FindProperty("_repositionPromptText")?.objectReferenceValue, Is.Not.Null, "_repositionPromptText debe estar cableado en DrivingHUDController.");

                GameObject cardHelpIndicators = FindGameObjectInScene(scene, "Card_HelpIndicators");
                Assert.That(cardHelpIndicators, Is.Not.Null, "Falta Card_HelpIndicators en CaceresCampusIntegrated.");

                string[] helpRowNames = { "Row_HelpDoors", "Row_HelpHorn", "Row_HelpSpeedLimiter" };
                for (int i = 0; i < helpRowNames.Length; i++)
                {
                    Transform rowTf = cardHelpIndicators.transform.Find(helpRowNames[i]);
                    Assert.That(rowTf, Is.Not.Null, $"Falta '{helpRowNames[i]}' dentro de Card_HelpIndicators.");

                    Transform[] rowChildren = rowTf.GetComponentsInChildren<Transform>(true);
                    for (int p = 0; p < rowChildren.Length; p++)
                    {
                        string childName = rowChildren[p].name;
                        Assert.That(
                            childName.StartsWith("Badge_", StringComparison.OrdinalIgnoreCase),
                            Is.False,
                            $"La fila de ayuda '{helpRowNames[i]}' no debe contener badges ('{childName}').");
                        Assert.That(
                            childName.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0,
                            Is.False,
                            $"La fila de ayuda '{helpRowNames[i]}' no debe contener elementos de gamepad ('{childName}').");
                    }
                }
            }
            finally
            {
                CloseSceneIfOpened(scene, openedByTest);
            }
        }

        [Test]
        public void DrivingHudController_OnModeChanged_TogglesKeyboardAndGamepadPromptsImmediatelyWithoutUpdate()
        {
            DrivingHUDController hud = null;
            MethodInfo onEnableMethod = typeof(DrivingHUDController).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo onDisableMethod = typeof(DrivingHUDController).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onEnableMethod, Is.Not.Null, "No se encontró OnEnable en DrivingHUDController.");
            Assert.That(onDisableMethod, Is.Not.Null, "No se encontró OnDisable en DrivingHUDController.");

            try
            {
                InputDeviceModeTracker.ResetForTest(overrideGamepadPresent: false);
                InputDeviceModeTracker.EnsureInitialized();
                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse, notify: false);

                GameObject hudGo = new GameObject("HUD_ModeToggleTest");
                _createdObjects.Add(hudGo);

                hud = hudGo.AddComponent<DrivingHUDController>();

                GameObject doorsKeyBadge = new GameObject("Badge_DoorsKey");
                GameObject hornKeyBadge = new GameObject("Badge_HornKey");
                GameObject speedLimiterKeyBadge = new GameObject("Badge_Key_X");
                TMP_Text repositionPromptText = CreateTextObject("Text_RepositionPrompt", 18f);

                GameObject doorsGamepadBadge = new GameObject("Badge_DoorsGamepad");
                GameObject hornGamepadBadge = new GameObject("Badge_HornGamepad");
                GameObject speedLimiterGamepadBadge = new GameObject("Badge_SpeedLimiterGamepad");
                GameObject repositionGamepadContainer = new GameObject("Container_RepositionGamepad");

                _createdObjects.Add(doorsKeyBadge);
                _createdObjects.Add(hornKeyBadge);
                _createdObjects.Add(speedLimiterKeyBadge);
                _createdObjects.Add(doorsGamepadBadge);
                _createdObjects.Add(hornGamepadBadge);
                _createdObjects.Add(speedLimiterGamepadBadge);
                _createdObjects.Add(repositionGamepadContainer);

                SetPrivateObjectField(hud, "_doorsKeyBadge", doorsKeyBadge);
                SetPrivateObjectField(hud, "_hornKeyBadge", hornKeyBadge);
                SetPrivateObjectField(hud, "_speedLimiterKeyBadge", speedLimiterKeyBadge);
                SetPrivateObjectField(hud, "_repositionPromptText", repositionPromptText);
                SetPrivateObjectField(hud, "_doorsGamepadBadge", doorsGamepadBadge);
                SetPrivateObjectField(hud, "_hornGamepadBadge", hornGamepadBadge);
                SetPrivateObjectField(hud, "_speedLimiterGamepadBadge", speedLimiterGamepadBadge);
                SetPrivateObjectField(hud, "_repositionGamepadContainer", repositionGamepadContainer);

                onEnableMethod.Invoke(hud, null);

                Assert.That(doorsKeyBadge.activeSelf, Is.True, "Estado inicial KeyboardMouse: Badge_DoorsKey debe estar activo.");
                Assert.That(hornKeyBadge.activeSelf, Is.True, "Estado inicial KeyboardMouse: Badge_HornKey debe estar activo.");
                Assert.That(speedLimiterKeyBadge.activeSelf, Is.True, "Estado inicial KeyboardMouse: Badge_Key_X debe estar activo.");
                Assert.That(repositionPromptText.gameObject.activeSelf, Is.True, "Estado inicial KeyboardMouse: Text_RepositionPrompt debe estar activo.");
                Assert.That(doorsGamepadBadge.activeSelf, Is.False, "Estado inicial KeyboardMouse: Badge_DoorsGamepad debe estar oculto.");
                Assert.That(hornGamepadBadge.activeSelf, Is.False, "Estado inicial KeyboardMouse: Badge_HornGamepad debe estar oculto.");
                Assert.That(speedLimiterGamepadBadge.activeSelf, Is.False, "Estado inicial KeyboardMouse: Badge_SpeedLimiterGamepad debe estar oculto.");
                Assert.That(repositionGamepadContainer.activeSelf, Is.False, "Estado inicial KeyboardMouse: Container_RepositionGamepad debe estar oculto.");

                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.Gamepad);

                Assert.That(doorsKeyBadge.activeSelf, Is.False, "Badge_DoorsKey debe ocultarse al cambiar a Gamepad.");
                Assert.That(hornKeyBadge.activeSelf, Is.False, "Badge_HornKey debe ocultarse al cambiar a Gamepad.");
                Assert.That(speedLimiterKeyBadge.activeSelf, Is.False, "Badge_Key_X debe ocultarse al cambiar a Gamepad.");
                Assert.That(repositionPromptText.gameObject.activeSelf, Is.False, "Text_RepositionPrompt debe ocultarse al cambiar a Gamepad.");
                Assert.That(doorsGamepadBadge.activeSelf, Is.True, "Badge_DoorsGamepad debe activarse al cambiar a Gamepad.");
                Assert.That(hornGamepadBadge.activeSelf, Is.True, "Badge_HornGamepad debe activarse al cambiar a Gamepad.");
                Assert.That(speedLimiterGamepadBadge.activeSelf, Is.True, "Badge_SpeedLimiterGamepad debe activarse al cambiar a Gamepad.");
                Assert.That(repositionGamepadContainer.activeSelf, Is.True, "Container_RepositionGamepad debe activarse al cambiar a Gamepad.");

                InputDeviceModeTracker.SetModeForTest(InputDeviceMode.KeyboardMouse);

                Assert.That(doorsKeyBadge.activeSelf, Is.True, "Badge_DoorsKey debe reactivarse al volver a KeyboardMouse.");
                Assert.That(hornKeyBadge.activeSelf, Is.True, "Badge_HornKey debe reactivarse al volver a KeyboardMouse.");
                Assert.That(speedLimiterKeyBadge.activeSelf, Is.True, "Badge_Key_X debe reactivarse al volver a KeyboardMouse.");
                Assert.That(repositionPromptText.gameObject.activeSelf, Is.True, "Text_RepositionPrompt debe reactivarse al volver a KeyboardMouse.");
                Assert.That(doorsGamepadBadge.activeSelf, Is.False, "Badge_DoorsGamepad debe ocultarse al volver a KeyboardMouse.");
                Assert.That(hornGamepadBadge.activeSelf, Is.False, "Badge_HornGamepad debe ocultarse al volver a KeyboardMouse.");
                Assert.That(speedLimiterGamepadBadge.activeSelf, Is.False, "Badge_SpeedLimiterGamepad debe ocultarse al volver a KeyboardMouse.");
                Assert.That(repositionGamepadContainer.activeSelf, Is.False, "Container_RepositionGamepad debe ocultarse al volver a KeyboardMouse.");
            }
            finally
            {
                if (hud != null)
                {
                    onDisableMethod.Invoke(hud, null);
                }
                InputDeviceModeTracker.ResetForTest();
            }
        }

        [Test]
        public void HudGamepadDpadUpIcon_HasAmberTopArmAndWhiteOtherArms()
        {
            const string iconPath = "Assets/UI/Icons/hud-gamepad-dpad-up.png";
            Assert.That(File.Exists(iconPath), Is.True, $"No existe el icono '{iconPath}'.");

            byte[] pngBytes = File.ReadAllBytes(iconPath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(tex.LoadImage(pngBytes), Is.True, $"No se pudo decodificar '{iconPath}'.");

                int w = tex.width;
                int h = tex.height;
                Color[] pixels = tex.GetPixels();

                int amberTopCount = 0;
                int whiteBottomCount = 0;
                int whiteLeftCount = 0;
                int whiteRightCount = 0;

                int xMinCenter = Mathf.FloorToInt(w * 0.35f);
                int xMaxCenter = Mathf.CeilToInt(w * 0.65f);
                int yMinCenter = Mathf.FloorToInt(h * 0.35f);
                int yMaxCenter = Mathf.CeilToInt(h * 0.65f);

                int topStartY = Mathf.FloorToInt(h * 0.65f);
                int bottomEndY = Mathf.CeilToInt(h * 0.35f);
                int leftEndX = Mathf.CeilToInt(w * 0.35f);
                int rightStartX = Mathf.FloorToInt(w * 0.65f);

                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        Color p = pixels[(y * w) + x];
                        if (p.a <= 0.5f)
                        {
                            continue;
                        }

                        bool isAmber = p.r > 0.85f && p.g > 0.55f && p.g < 0.75f && p.b < 0.25f;
                        bool isWhite = p.r > 0.9f && p.g > 0.9f && p.b > 0.9f;

                        if (x >= xMinCenter && x <= xMaxCenter && y >= topStartY && isAmber)
                        {
                            amberTopCount++;
                        }

                        if (x >= xMinCenter && x <= xMaxCenter && y <= bottomEndY && isWhite)
                        {
                            whiteBottomCount++;
                        }

                        if (y >= yMinCenter && y <= yMaxCenter && x <= leftEndX && isWhite)
                        {
                            whiteLeftCount++;
                        }

                        if (y >= yMinCenter && y <= yMaxCenter && x >= rightStartX && isWhite)
                        {
                            whiteRightCount++;
                        }
                    }
                }

                Assert.That(amberTopCount, Is.GreaterThan(0), "El brazo superior de hud-gamepad-dpad-up.png debe tener píxeles ámbar (#F5A623).");
                Assert.That(whiteBottomCount, Is.GreaterThan(0), "El brazo inferior de hud-gamepad-dpad-up.png debe tener píxeles blancos.");
                Assert.That(whiteLeftCount, Is.GreaterThan(0), "El brazo izquierdo de hud-gamepad-dpad-up.png debe tener píxeles blancos.");
                Assert.That(whiteRightCount, Is.GreaterThan(0), "El brazo derecho de hud-gamepad-dpad-up.png debe tener píxeles blancos.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T comp = roots[i].GetComponentInChildren<T>(true);
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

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

        private static GameObject FindGameObjectInScene(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int c = 0; c < children.Length; c++)
                {
                    if (children[c].name == objectName)
                    {
                        return children[c].gameObject;
                    }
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

        private static Rect ComputeReferenceRect1080p(RectTransform rt)
        {
            Vector2 anchorRef = new Vector2(rt.anchorMin.x * 1920f, rt.anchorMin.y * 1080f);
            Vector2 min = anchorRef + rt.anchoredPosition - Vector2.Scale(rt.pivot, rt.sizeDelta);
            return new Rect(min, rt.sizeDelta);
        }
    }
}
