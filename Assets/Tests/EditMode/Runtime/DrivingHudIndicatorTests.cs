using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;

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
    }
}
