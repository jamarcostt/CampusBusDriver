using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Help;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Tests unitarios de EditMode para <see cref="HelpPanelController"/>, su integración con
    /// <see cref="StartShiftPromptUI"/> y <see cref="HudIndicatorPreviewWidget"/>.
    /// </summary>
    [TestFixture]
    public class HelpPanelRuntimeTests
    {
        private List<GameObject> _createdObjects;
        private List<Object> _createdAssets;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
            _createdAssets = new List<Object>();
            Time.timeScale = 1f;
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

            for (int i = 0; i < _createdAssets.Count; i++)
            {
                if (_createdAssets[i] != null)
                {
                    Object.DestroyImmediate(_createdAssets[i]);
                }
            }
            _createdAssets.Clear();
        }

        private GameObject CreatePanel(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            return go;
        }

        private Button CreateButton(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            return go.GetComponent<Button>();
        }

        private Toggle CreateToggle(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            var toggle = go.GetComponent<Toggle>();
            toggle.isOn = false;
            return toggle;
        }

        private TMP_Text CreateText(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Image CreateImage(string name, Sprite sprite = null, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            _createdObjects.Add(go);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        private Sprite CreateDummySprite()
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            _createdAssets.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            _createdAssets.Add(sprite);
            return sprite;
        }

        private ScrollRect CreateScrollableHierarchy(out GameObject canvasGo)
        {
            canvasGo = new GameObject("HelpTestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _createdObjects.Add(canvasGo);

            var scrollGo = new GameObject("Scroll_HelpContent", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(canvasGo.transform, false);
            _createdObjects.Add(scrollGo);

            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.sizeDelta = new Vector2(600f, 300f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            _createdObjects.Add(viewportGo);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.sizeDelta = Vector2.zero;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _createdObjects.Add(contentGo);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, 1200f);

            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRt;
            scrollRect.content = contentRt;
            scrollRect.vertical = true;
            scrollRect.horizontal = false;

            Canvas.ForceUpdateCanvases();
            return scrollRect;
        }

        private HelpPanelController CreateHelpControllerRig(
            ISaveGameRepository repository,
            out GameObject helpPanel,
            out ScrollRect scrollRect,
            out Button backButton,
            out Button startShiftButton,
            out GameObject footerContainer,
            out Toggle dontShowAgainToggle)
        {
            scrollRect = CreateScrollableHierarchy(out GameObject canvasGo);

            helpPanel = CreatePanel("Panel_HelpModal", canvasGo.transform);
            scrollRect.transform.SetParent(helpPanel.transform, false);
            backButton = CreateButton("Btn_HelpBack", helpPanel.transform);
            footerContainer = CreatePanel("Footer_Help", helpPanel.transform);
            dontShowAgainToggle = CreateToggle("Toggle_DontShowAgain", footerContainer.transform);
            startShiftButton = CreateButton("Btn_StartShiftFromHelp", helpPanel.transform);

            var controllerGo = new GameObject("HelpController");
            _createdObjects.Add(controllerGo);
            var controller = controllerGo.AddComponent<HelpPanelController>();
            controller.SetReferences(
                helpPanel,
                scrollRect,
                backButton,
                startShiftButton,
                footerContainer,
                dontShowAgainToggle,
                careerManager: null,
                fallbackRepository: repository);

            return controller;
        }

        private ShiftSessionController CreateSessionRig()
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
            return session;
        }

        [Test]
        public void HelpPanelController_OpenFromPause_HidesTogglePreservesTimeScaleAndReturnsToPauseMenu()
        {
            var repo = new InMemorySaveGameRepository();
            HelpPanelController helpController = CreateHelpControllerRig(
                repo,
                out GameObject helpPanel,
                out _,
                out Button backButton,
                out Button startShiftButton,
                out GameObject footerContainer,
                out Toggle dontShowAgainToggle);

            int closedToPauseCount = 0;
            int closedToStartCount = 0;
            helpController.OnClosedToPauseMenu += () => closedToPauseCount++;
            helpController.OnClosedToStartShift += () => closedToStartCount++;

            Time.timeScale = 0f;
            helpController.OpenFromPause();

            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(helpController.CurrentSnapshot.Mode, Is.EqualTo(HelpPanelMode.PauseMenu));
            Assert.That(helpPanel.activeSelf, Is.True);
            Assert.That(backButton.gameObject.activeSelf, Is.True);
            Assert.That(startShiftButton.gameObject.activeSelf, Is.False);
            Assert.That(footerContainer.activeSelf, Is.False);
            Assert.That(dontShowAgainToggle.gameObject.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            HelpCloseResult closeResult = helpController.CloseHelp();

            Assert.That(closeResult.WasOpen, Is.True);
            Assert.That(closeResult.ShouldReturnToPauseMenu, Is.True);
            Assert.That(closeResult.ShouldStartShift, Is.False);
            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(helpPanel.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(closedToPauseCount, Is.EqualTo(1));
            Assert.That(closedToStartCount, Is.EqualTo(0));
        }

        [Test]
        public void StartShiftPromptUI_StartShift_WhenHideHelpIsFalse_OpensHelpAndDelaysCountdownUntilClosed()
        {
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repo.SaveSettings(settings);

            ShiftSessionController session = CreateSessionRig();
            HelpPanelController helpController = CreateHelpControllerRig(
                repo,
                out GameObject helpPanel,
                out _,
                out Button backButton,
                out Button startShiftButton,
                out GameObject footerContainer,
                out Toggle dontShowAgainToggle);

            var promptGo = new GameObject("StartPromptUI");
            _createdObjects.Add(promptGo);
            var promptUI = promptGo.AddComponent<StartShiftPromptUI>();
            GameObject countdownPanel = CreatePanel("Panel_StartCountdown");
            var countdownGroup = countdownPanel.AddComponent<CanvasGroup>();
            TMP_Text countdownText = CreateText("Text_CountdownValue", countdownPanel.transform);
            promptUI.SetReferences(
                session,
                null,
                null,
                null,
                null,
                null,
                helpController,
                null,
                countdownPanel,
                countdownGroup,
                countdownText);

            promptUI.BeginCountdownForTest();

            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(helpController.CurrentSnapshot.Mode, Is.EqualTo(HelpPanelMode.ShiftStart));
            Assert.That(helpPanel.activeSelf, Is.True);
            Assert.That(backButton.gameObject.activeSelf, Is.False);
            Assert.That(startShiftButton.gameObject.activeSelf, Is.True);
            Assert.That(footerContainer.activeSelf, Is.True);
            Assert.That(dontShowAgainToggle.gameObject.activeSelf, Is.True);

            startShiftButton.onClick.Invoke();

            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(helpPanel.activeSelf, Is.False);
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(repo.LoadSettings().HideShiftStartHelp, Is.False);

            // 1.0 s carga + 3.0 s ("3", "2", "1") -> entra en "¡YA!"
            for (int i = 0; i < 41; i++)
            {
                promptUI.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(countdownText.text, Is.EqualTo("¡YA!"));
        }

        [Test]
        public void HelpPanelController_DontShowAgainCheckedInShiftStart_PersistsAndSkipsHelpOnNextShift()
        {
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repo.SaveSettings(settings);

            // Primera jornada: abre ayuda, marca "No volver a mostrar nunca" y cierra para iniciar conteo regresivo
            ShiftSessionController session1 = CreateSessionRig();
            HelpPanelController help1 = CreateHelpControllerRig(
                repo,
                out _,
                out _,
                out _,
                out Button startShiftBtn1,
                out _,
                out Toggle dontShowToggle1);

            var promptGo1 = new GameObject("StartPromptUI_1");
            _createdObjects.Add(promptGo1);
            var prompt1 = promptGo1.AddComponent<StartShiftPromptUI>();
            GameObject countdownPanel1 = CreatePanel("Panel_StartCountdown_1");
            var countdownGroup1 = countdownPanel1.AddComponent<CanvasGroup>();
            TMP_Text countdownText1 = CreateText("Text_CountdownValue_1", countdownPanel1.transform);
            prompt1.SetReferences(
                session1,
                null,
                null,
                null,
                null,
                null,
                help1,
                null,
                countdownPanel1,
                countdownGroup1,
                countdownText1);

            prompt1.BeginCountdownForTest();
            Assert.That(help1.IsVisible, Is.True);
            Assert.That(prompt1.HasStarted, Is.False);

            dontShowToggle1.isOn = true;
            startShiftBtn1.onClick.Invoke();

            Assert.That(help1.IsVisible, Is.False);
            Assert.That(repo.LoadSettings().HideShiftStartHelp, Is.True);

            for (int i = 0; i < 41; i++)
            {
                prompt1.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(prompt1.HasStarted, Is.True);
            Assert.That(session1.IsShiftActive, Is.True);

            // Segunda jornada con el mismo repositorio: no vuelve a abrir ayuda automáticamente
            ShiftSessionController session2 = CreateSessionRig();
            HelpPanelController help2 = CreateHelpControllerRig(
                repo,
                out GameObject helpPanel2,
                out _,
                out _,
                out _,
                out _,
                out _);

            var promptGo2 = new GameObject("StartPromptUI_2");
            _createdObjects.Add(promptGo2);
            var prompt2 = promptGo2.AddComponent<StartShiftPromptUI>();
            GameObject countdownPanel2 = CreatePanel("Panel_StartCountdown_2");
            var countdownGroup2 = countdownPanel2.AddComponent<CanvasGroup>();
            TMP_Text countdownText2 = CreateText("Text_CountdownValue_2", countdownPanel2.transform);
            prompt2.SetReferences(
                session2,
                null,
                null,
                null,
                null,
                null,
                help2,
                null,
                countdownPanel2,
                countdownGroup2,
                countdownText2);

            prompt2.BeginCountdownForTest();

            Assert.That(help2.IsVisible, Is.False);
            Assert.That(helpPanel2.activeSelf, Is.False);
            Assert.That(prompt2.HasStarted, Is.False);

            for (int i = 0; i < 41; i++)
            {
                prompt2.AdvanceCountdownForTest(0.10f);
            }

            Assert.That(prompt2.HasStarted, Is.True);
            Assert.That(session2.IsShiftActive, Is.True);
        }

        [Test]
        public void HelpPanelController_Open_ResetsScrollRectVerticalNormalizedPositionToTop()
        {
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repo.SaveSettings(settings);

            HelpPanelController helpController = CreateHelpControllerRig(
                repo,
                out _,
                out ScrollRect scrollRect,
                out _,
                out _,
                out _,
                out _);

            scrollRect.verticalNormalizedPosition = 0.25f;
            Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(0.25f).Within(1e-3f));

            helpController.OpenFromPause();
            Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(1f).Within(1e-4f));

            helpController.CloseHelp();

            scrollRect.verticalNormalizedPosition = 0.1f;
            bool opened = helpController.TryOpenAtShiftStart();
            Assert.That(opened, Is.True);
            Assert.That(scrollRect.verticalNormalizedPosition, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void HelpPanelController_OpenModes_ApplyCompactAndFooterLayoutHeightsAndScrollMargins()
        {
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = false;
            repo.SaveSettings(settings);

            HelpPanelController helpController = CreateHelpControllerRig(
                repo,
                out GameObject helpPanel,
                out ScrollRect scrollRect,
                out _,
                out _,
                out _,
                out _);

            RectTransform windowRect = CreatePanel("Panel_HelpWindow", helpPanel.transform).GetComponent<RectTransform>();
            windowRect.sizeDelta = new Vector2(1080f, 700f);

            RectTransform scrollRt = scrollRect.GetComponent<RectTransform>();
            scrollRt.offsetMin = new Vector2(20f, 50f);

            const float heightWithFooter = 740f;
            const float heightWithoutFooter = 668f;
            const float scrollBottomWithFooter = 88f;
            const float scrollBottomWithoutFooter = 20f;

            helpController.SetReferences(
                helpPanel,
                scrollRect,
                helpController.BackButton,
                helpController.StartShiftButton,
                helpPanel.transform.Find("Footer_Help").gameObject,
                helpController.DontShowAgainToggle,
                careerManager: null,
                fallbackRepository: repo,
                windowRect: windowRect,
                windowHeightWithFooter: heightWithFooter,
                windowHeightWithoutFooter: heightWithoutFooter,
                scrollBottomWithFooter: scrollBottomWithFooter,
                scrollBottomWithoutFooter: scrollBottomWithoutFooter);

            bool openedShiftStart = helpController.TryOpenAtShiftStart();
            Assert.That(openedShiftStart, Is.True);
            Assert.That(windowRect.sizeDelta.y, Is.EqualTo(heightWithFooter).Within(1e-3f));
            Assert.That(scrollRt.offsetMin.y, Is.EqualTo(scrollBottomWithFooter).Within(1e-3f));

            // Cambio consecutivo ShiftStart -> PauseMenu en la misma sesión
            helpController.CloseHelp();
            helpController.OpenFromPause();
            Assert.That(windowRect.sizeDelta.y, Is.EqualTo(heightWithoutFooter).Within(1e-3f));
            Assert.That(scrollRt.offsetMin.y, Is.EqualTo(scrollBottomWithoutFooter).Within(1e-3f));

            helpController.CloseHelp();
            Assert.That(helpController.TryOpenAtShiftStart(), Is.True);
            Assert.That(windowRect.sizeDelta.y, Is.EqualTo(heightWithFooter).Within(1e-3f));
            Assert.That(scrollRt.offsetMin.y, Is.EqualTo(scrollBottomWithFooter).Within(1e-3f));
        }

        [Test]
        public void HudIndicatorPreviewWidget_EvaluateHornCooldownProgress_IsMonotonicWithEaseInOut()
        {
            Assert.That(HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(1f), Is.EqualTo(1f).Within(1e-6f));

            float previous = HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0f);
            for (int i = 1; i <= 100; i++)
            {
                float t = i / 100f;
                float current = HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(t);
                Assert.That(current, Is.GreaterThanOrEqualTo(previous), $"La curva debe ser monótona en t={t:0.00}.");
                previous = current;
            }

            float startDelta = HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0.10f)
                             - HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0.00f);
            float midDelta = HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0.55f)
                           - HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0.45f);
            float endDelta = HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(1.00f)
                           - HudIndicatorPreviewWidget.EvaluateHornCooldownProgress(0.90f);

            Assert.That(startDelta, Is.LessThan(midDelta));
            Assert.That(endDelta, Is.LessThan(midDelta));
        }

        [Test]
        public void HudIndicatorPreviewWidget_Configure_AppliesExpectedColorsSpritesFillAndTextForAllStates()
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(null);
            Sprite circleSprite = CreateDummySprite();
            Sprite ringSprite = CreateDummySprite();
            Sprite iconSprite = CreateDummySprite();

            HudIndicatorPreviewWidget CreateWidget(
                out Image circleBg,
                out Image alertRing,
                out Image ringFill,
                out Image icon,
                out TMP_Text valueText)
            {
                var go = new GameObject("PreviewWidget");
                _createdObjects.Add(go);
                circleBg = CreateImage("CircleBg", circleSprite, go.transform);
                alertRing = CreateImage("AlertRing", ringSprite, go.transform);
                ringFill = CreateImage("RingFill", ringSprite, go.transform);
                ringFill.type = Image.Type.Filled;
                icon = CreateImage("Icon", iconSprite, go.transform);
                valueText = CreateText("ValueText", go.transform);
                return go.AddComponent<HudIndicatorPreviewWidget>();
            }

            // 1. Stress states
            var widget = CreateWidget(out var bg, out var alert, out var fill, out var icon, out var val);
            widget.Configure(theme, HudIndicatorPreviewKind.StressLow, bg, alert, fill, icon);
            Assert.That(bg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(fill.fillAmount, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(fill.color, Is.EqualTo(theme.TextOnDark));
            Assert.That(alert.enabled, Is.False);
            Assert.That(icon.color, Is.EqualTo(theme.TextOnDark));
            Assert.That(bg.sprite, Is.SameAs(circleSprite));
            Assert.That(fill.sprite, Is.SameAs(ringSprite));
            Assert.That(icon.sprite, Is.SameAs(iconSprite));

            widget.Configure(theme, HudIndicatorPreviewKind.StressMedium, bg, alert, fill, icon);
            Assert.That(bg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(fill.fillAmount, Is.EqualTo(0.60f).Within(1e-4f));
            Assert.That(alert.enabled, Is.False);

            widget.Configure(theme, HudIndicatorPreviewKind.StressHigh, bg, alert, fill, icon);
            Assert.That(bg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(fill.fillAmount, Is.EqualTo(1.0f).Within(1e-4f));
            Assert.That(fill.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(alert.enabled, Is.False);

            // 2. Passengers states (3 tones)
            widget.Configure(theme, HudIndicatorPreviewKind.PassengersEmpty, bg, alert, null, icon, val);
            Assert.That(bg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(alert.enabled, Is.False);
            Assert.That(val.text, Is.EqualTo("0/40"));

            widget.Configure(theme, HudIndicatorPreviewKind.PassengersHalf, bg, alert, null, icon, val);
            Assert.That(bg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(alert.enabled, Is.False);
            Assert.That(val.text, Is.EqualTo("24/40"));

            widget.Configure(theme, HudIndicatorPreviewKind.PassengersFull, bg, alert, null, icon, val);
            Assert.That(bg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(alert.enabled, Is.True);
            Assert.That(alert.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(val.text, Is.EqualTo("40/40"));

            // 3. Doors states (including DoorsOpenMoving with yellow alert ring)
            widget.Configure(theme, HudIndicatorPreviewKind.DoorsClosed, bg, alert, null, icon);
            Assert.That(bg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(alert.enabled, Is.False);

            widget.Configure(theme, HudIndicatorPreviewKind.DoorsOpen, bg, alert, null, icon);
            Assert.That(bg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(alert.enabled, Is.False);

            widget.Configure(theme, HudIndicatorPreviewKind.DoorsOpenMoving, bg, alert, null, icon);
            Assert.That(bg.color, Is.EqualTo(theme.AlertRed));
            Assert.That(alert.enabled, Is.True);
            Assert.That(alert.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(alert.sprite, Is.SameAs(ringSprite));

            // 4. Horn states
            widget.Configure(theme, HudIndicatorPreviewKind.HornReady, bg, alert, fill, icon);
            Assert.That(bg.color, Is.EqualTo(theme.BusGreenSoft));
            Assert.That(fill.fillAmount, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(alert.enabled, Is.False);

            widget.Configure(theme, HudIndicatorPreviewKind.HornCooldown, bg, alert, fill, icon);
            Assert.That(bg.color, Is.EqualTo(theme.SignalAmber));
            Assert.That(fill.fillAmount, Is.EqualTo(0.45f).Within(1e-4f));
            Assert.That(alert.enabled, Is.False);
        }
    }
}
