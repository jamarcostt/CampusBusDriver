using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas unitarias de EditMode para el conteo regresivo de inicio de jornada (3-2-1-¡YA!),
    /// su coordinación con HelpPanelController, BusInputReader, CameraFollow y PauseMenuController.
    /// </summary>
    [TestFixture]
    public sealed class StartShiftCountdownRuntimeTests
    {
        private List<GameObject> _createdObjects;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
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

        private HelpPanelController CreateHelpController(
            bool hideShiftStartHelp,
            out GameObject helpPanel,
            out Button startShiftButton)
        {
            var repo = new InMemorySaveGameRepository();
            SaveSettingsData settings = SaveSettingsData.CreateDefault();
            settings.HideShiftStartHelp = hideShiftStartHelp;
            repo.SaveSettings(settings);

            var canvasGo = new GameObject("HelpCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _createdObjects.Add(canvasGo);

            helpPanel = CreatePanel("Panel_HelpModal", canvasGo.transform);

            var scrollGo = new GameObject("Scroll_HelpContent", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(helpPanel.transform, false);
            _createdObjects.Add(scrollGo);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            _createdObjects.Add(viewportGo);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _createdObjects.Add(contentGo);

            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportGo.GetComponent<RectTransform>();
            scrollRect.content = contentGo.GetComponent<RectTransform>();

            Button backButton = CreateButton("Btn_HelpBack", helpPanel.transform);
            GameObject footer = CreatePanel("Footer_Help", helpPanel.transform);
            Toggle toggle = CreateToggle("Toggle_DontShowAgain", footer.transform);
            startShiftButton = CreateButton("Btn_StartShiftFromHelp", helpPanel.transform);

            var helpGo = new GameObject("HelpPanelController");
            _createdObjects.Add(helpGo);
            var controller = helpGo.AddComponent<HelpPanelController>();
            controller.SetReferences(
                helpPanel,
                scrollRect,
                backButton,
                startShiftButton,
                footer,
                toggle,
                careerManager: null,
                fallbackRepository: repo);

            return controller;
        }

        private void CreateCountdownRig(
            bool hideShiftStartHelp,
            out StartShiftPromptUI promptUI,
            out ShiftSessionController session,
            out BusInputReader busInputReader,
            out CameraFollow cameraFollow,
            out HelpPanelController helpController,
            out GameObject helpPanel,
            out Button helpStartShiftButton,
            out GameObject countdownPanel,
            out CanvasGroup countdownCanvasGroup,
            out TMP_Text countdownText,
            out PauseMenuController pauseController,
            out GameObject pausePanel)
        {
            var busGo = new GameObject("TestBus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);
            var bus = busGo.AddComponent<BusController>();
            busInputReader = busGo.AddComponent<BusInputReader>();
            bus.InputReader = busInputReader;
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;

            var sessionGo = new GameObject("TestSession");
            _createdObjects.Add(sessionGo);
            session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.Initialize();

            var camGo = new GameObject("TestCamera");
            _createdObjects.Add(camGo);
            cameraFollow = camGo.AddComponent<CameraFollow>();

            helpController = CreateHelpController(
                hideShiftStartHelp,
                out helpPanel,
                out helpStartShiftButton);

            countdownPanel = CreatePanel("Panel_StartCountdown");
            countdownCanvasGroup = countdownPanel.AddComponent<CanvasGroup>();
            countdownText = CreateText("Text_CountdownValue", countdownPanel.transform);

            var promptGo = new GameObject("StartShiftPromptUI");
            _createdObjects.Add(promptGo);
            promptUI = promptGo.AddComponent<StartShiftPromptUI>();
            promptUI.SetReferences(
                sessionController: session,
                promptPanel: null,
                promptText: null,
                startButton: null,
                cameraFollow: cameraFollow,
                dailyEventText: null,
                helpPanelController: helpController,
                busInputReader: busInputReader,
                countdownPanel: countdownPanel,
                countdownCanvasGroup: countdownCanvasGroup,
                countdownText: countdownText);

            var pauseGo = new GameObject("PauseMenuController");
            _createdObjects.Add(pauseGo);
            pauseController = pauseGo.AddComponent<PauseMenuController>();
            pausePanel = CreatePanel("Panel_PauseMenu");
            pausePanel.SetActive(false);
            pauseController.SetReferences(
                sessionController: session,
                pausePanel: pausePanel,
                resumeButton: null,
                restartButton: null,
                abandonButton: null,
                summaryUI: null,
                startPromptUI: promptUI,
                cameraFollow: cameraFollow,
                helpButton: null,
                helpPanelController: helpController);
        }

        private static ShiftStartCountdownSnapshot AdvanceBySeconds(
            StartShiftPromptUI promptUI,
            float totalSeconds,
            float stepSeconds = 0.05f)
        {
            ShiftStartCountdownSnapshot last = promptUI.AdvanceCountdownForTest(0f);
            float remaining = totalSeconds;
            while (remaining > 0.0001f)
            {
                float dt = Mathf.Min(stepSeconds, remaining);
                last = promptUI.AdvanceCountdownForTest(dt);
                remaining -= dt;
            }

            return last;
        }

        [Test]
        public void Countdown_WhenHideHelpIsTrue_WaitsLoadDelayThenRuns321GoAndUnlocksBus()
        {
            CreateCountdownRig(
                hideShiftStartHelp: true,
                out StartShiftPromptUI promptUI,
                out ShiftSessionController session,
                out BusInputReader busInputReader,
                out CameraFollow cameraFollow,
                out HelpPanelController helpController,
                out GameObject helpPanel,
                out _,
                out GameObject countdownPanel,
                out CanvasGroup countdownCanvasGroup,
                out TMP_Text countdownText,
                out _,
                out _);

            promptUI.BeginCountdownForTest();

            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(helpPanel.activeSelf, Is.False);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(promptUI.IsCountdownVisible, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);
            Assert.That(cameraFollow.IsMenuOpen, Is.True);

            // Antes de completar 1.0 s sigue oculto
            AdvanceBySeconds(promptUI, 0.90f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(promptUI.IsCountdownVisible, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);

            // Al cumplir 1.0 s muestra "3"
            AdvanceBySeconds(promptUI, 0.15f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(countdownText.text, Is.EqualTo("3"));
            Assert.That(countdownPanel.activeSelf, Is.True);
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            // Paso a "2"
            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("2"));
            Assert.That(countdownText.text, Is.EqualTo("2"));
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            // Paso a "1"
            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("1"));
            Assert.That(countdownText.text, Is.EqualTo("1"));
            Assert.That(promptUI.HasStarted, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            // Paso a "¡YA!" -> arranca la jornada y desbloquea el autobús
            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("¡YA!"));
            Assert.That(countdownText.text, Is.EqualTo("¡YA!"));
            Assert.That(countdownPanel.activeSelf, Is.True);
            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(busInputReader.IsInputLocked, Is.False);
            Assert.That(cameraFollow.IsMenuOpen, Is.False);

            // Al terminar "¡YA!" (0.80 s) el overlay se oculta
            AdvanceBySeconds(promptUI, 0.85f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.Completed));
            Assert.That(promptUI.IsCountdownVisible, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(countdownCanvasGroup.alpha, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Countdown_WhenHideHelpIsFalse_WaitsHelpCloseEvenAfterFiveSecondsThenRuns321Go()
        {
            CreateCountdownRig(
                hideShiftStartHelp: false,
                out StartShiftPromptUI promptUI,
                out ShiftSessionController session,
                out BusInputReader busInputReader,
                out CameraFollow cameraFollow,
                out HelpPanelController helpController,
                out GameObject helpPanel,
                out Button helpStartShiftButton,
                out GameObject countdownPanel,
                out _,
                out TMP_Text countdownText,
                out _,
                out _);

            promptUI.BeginCountdownForTest();

            Assert.That(helpController.IsVisible, Is.True);
            Assert.That(helpPanel.activeSelf, Is.True);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);
            Assert.That(session.IsShiftActive, Is.False);

            // Aunque pasen 5 s con la ayuda abierta, el conteo no arranca ni se desbloquea el bus
            AdvanceBySeconds(promptUI, 5.0f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            Assert.That(promptUI.IsCountdownVisible, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(promptUI.HasStarted, Is.False);

            // Al cerrar Información (ya superado el 1.0 s de carga) comienza directamente en "3"
            helpStartShiftButton.onClick.Invoke();
            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(countdownText.text, Is.EqualTo("3"));
            Assert.That(countdownPanel.activeSelf, Is.True);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("2"));
            Assert.That(session.IsShiftActive, Is.False);

            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("1"));
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            // Solo al entrar en "¡YA!" arranca la jornada y desbloquea el bus
            AdvanceBySeconds(promptUI, 1.0f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("¡YA!"));
            Assert.That(promptUI.HasStarted, Is.True);
            Assert.That(session.IsShiftActive, Is.True);
            Assert.That(busInputReader.IsInputLocked, Is.False);
            Assert.That(cameraFollow.IsMenuOpen, Is.False);
        }

        [Test]
        public void Countdown_WhenHelpClosedBeforeOneSecond_WaitsRemainingLoadDelayBeforeShowingThree()
        {
            CreateCountdownRig(
                hideShiftStartHelp: false,
                out StartShiftPromptUI promptUI,
                out ShiftSessionController session,
                out BusInputReader busInputReader,
                out _,
                out HelpPanelController helpController,
                out _,
                out Button helpStartShiftButton,
                out GameObject countdownPanel,
                out _,
                out TMP_Text countdownText,
                out _,
                out _);

            promptUI.BeginCountdownForTest();
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));

            // Cierre ultrarrápido a los 0.30 s desde carga
            AdvanceBySeconds(promptUI, 0.30f);
            helpStartShiftButton.onClick.Invoke();

            Assert.That(helpController.IsVisible, Is.False);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(promptUI.IsCountdownVisible, Is.False);
            Assert.That(countdownPanel.activeSelf, Is.False);

            // A los 0.90 s acumulados sigue esperando el resto del segundo inicial
            AdvanceBySeconds(promptUI, 0.60f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            Assert.That(countdownPanel.activeSelf, Is.False);
            Assert.That(session.IsShiftActive, Is.False);
            Assert.That(busInputReader.IsInputLocked, Is.True);

            // Al superar 1.0 s acumulado aparece "3"
            AdvanceBySeconds(promptUI, 0.15f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(countdownText.text, Is.EqualTo("3"));
            Assert.That(countdownPanel.activeSelf, Is.True);
        }

        [Test]
        public void PauseMenuController_TogglePause_BlockedDuringWaitAnd321_AndUnblockedAtGo()
        {
            // Parte A: con ayuda inicial (WaitingForHelp -> WaitingLoadDelay -> 3-2-1)
            CreateCountdownRig(
                hideShiftStartHelp: false,
                out StartShiftPromptUI promptWithHelp,
                out _,
                out _,
                out _,
                out _,
                out _,
                out Button helpStartShiftButton,
                out _,
                out _,
                out _,
                out PauseMenuController pauseWithHelp,
                out GameObject pausePanelWithHelp);

            promptWithHelp.BeginCountdownForTest();

            // 1. Bloqueado en WaitingForHelp
            Assert.That(promptWithHelp.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingForHelp));
            pauseWithHelp.TogglePause();
            Assert.That(pauseWithHelp.IsPaused, Is.False);
            Assert.That(pausePanelWithHelp.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // 2. Cierre rápido -> bloqueado en WaitingLoadDelay
            AdvanceBySeconds(promptWithHelp, 0.20f);
            helpStartShiftButton.onClick.Invoke();
            Assert.That(promptWithHelp.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            pauseWithHelp.TogglePause();
            Assert.That(pauseWithHelp.IsPaused, Is.False);
            Assert.That(pausePanelWithHelp.activeSelf, Is.False);

            // 3. Bloqueado en "3", "2" y "1"
            AdvanceBySeconds(promptWithHelp, 0.85f);
            Assert.That(promptWithHelp.CurrentDisplayText, Is.EqualTo("3"));
            pauseWithHelp.TogglePause();
            Assert.That(pauseWithHelp.IsPaused, Is.False);

            AdvanceBySeconds(promptWithHelp, 1.0f);
            Assert.That(promptWithHelp.CurrentDisplayText, Is.EqualTo("2"));
            pauseWithHelp.TogglePause();
            Assert.That(pauseWithHelp.IsPaused, Is.False);

            AdvanceBySeconds(promptWithHelp, 1.0f);
            Assert.That(promptWithHelp.CurrentDisplayText, Is.EqualTo("1"));
            pauseWithHelp.TogglePause();
            Assert.That(pauseWithHelp.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // Parte B: sin ayuda inicial (WaitingLoadDelay -> 3-2-1 -> ¡YA! desbloqueado;
            // en EditMode Time.frameCount no avanza entre pasos, por eso se verifica el desbloqueo sin ClosedThisFrame)
            CreateCountdownRig(
                hideShiftStartHelp: true,
                out StartShiftPromptUI promptNoHelp,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out PauseMenuController pauseNoHelp,
                out GameObject pausePanelNoHelp);

            promptNoHelp.BeginCountdownForTest();
            Assert.That(promptNoHelp.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.WaitingLoadDelay));
            pauseNoHelp.TogglePause();
            Assert.That(pauseNoHelp.IsPaused, Is.False);

            AdvanceBySeconds(promptNoHelp, 1.05f);
            Assert.That(promptNoHelp.CurrentDisplayText, Is.EqualTo("3"));
            pauseNoHelp.TogglePause();
            Assert.That(pauseNoHelp.IsPaused, Is.False);

            // 4. Desbloqueado al entrar en "¡YA!"
            AdvanceBySeconds(promptNoHelp, 3.0f);
            Assert.That(promptNoHelp.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.ShowingGo));
            Assert.That(promptNoHelp.HasStarted, Is.True);

            pauseNoHelp.TogglePause();
            Assert.That(pauseNoHelp.IsPaused, Is.True);
            Assert.That(pausePanelNoHelp.activeSelf, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            pauseNoHelp.TogglePause();
            Assert.That(pauseNoHelp.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Countdown_VisualScaleOvershootPulseCanvasGroupAlpha_AndDoesNotMutateSharedFontMaterial()
        {
            CreateCountdownRig(
                hideShiftStartHelp: true,
                out StartShiftPromptUI promptUI,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out _,
                out CanvasGroup countdownCanvasGroup,
                out TMP_Text countdownText,
                out _,
                out _);

            TMP_FontAsset fontAsset = promptUI.Theme != null && promptUI.Theme.LedMatrixFont != null
                ? promptUI.Theme.LedMatrixFont
                : TMP_Settings.defaultFontAsset;
            Assert.That(fontAsset, Is.Not.Null, "Se requiere un TMP_FontAsset válido para verificar fontSharedMaterial.");

            countdownText.font = fontAsset;
            Material sharedBefore = fontAsset.material;
            Assert.That(sharedBefore, Is.Not.Null);
            float sharedOutlineBefore = sharedBefore.GetFloat(ShaderUtilities.ID_OutlineWidth);

            promptUI.BeginCountdownForTest();

            // Entrar en "3" con progreso exacto ~0.22 (pico de overshoot)
            AdvanceBySeconds(promptUI, 1.22f, 0.02f);
            Assert.That(promptUI.CurrentPhase, Is.EqualTo(ShiftStartCountdownPhase.CountingDown));
            Assert.That(promptUI.CurrentDisplayText, Is.EqualTo("3"));
            Assert.That(countdownText.transform.localScale.x, Is.GreaterThan(1.15f), "Debe existir overshoot de escala > 1 al entrar el dígito.");
            Assert.That(countdownCanvasGroup.alpha, Is.EqualTo(1f).Within(1e-4f));

            // Fase de pulso: un punto > 1.0 y otro < 1.0
            AdvanceBySeconds(promptUI, 0.26f, 0.02f); // ~0.48 s dentro de "3"
            float pulseHigh = countdownText.transform.localScale.x;
            Assert.That(pulseHigh, Is.GreaterThan(1.0f));
            Assert.That(countdownCanvasGroup.alpha, Is.EqualTo(1f).Within(1e-4f));

            AdvanceBySeconds(promptUI, 0.20f, 0.02f); // ~0.68 s dentro de "3"
            float pulseLow = countdownText.transform.localScale.x;
            Assert.That(pulseLow, Is.LessThan(1.0f));
            Assert.That(countdownCanvasGroup.alpha, Is.EqualTo(1f).Within(1e-4f));

            // Fase de salida (fade-out): opacidad < 1
            AdvanceBySeconds(promptUI, 0.22f, 0.02f); // ~0.90 s dentro de "3"
            Assert.That(countdownCanvasGroup.alpha, Is.LessThan(1.0f).And.GreaterThan(0f));

            // Verificar que fontSharedMaterial de la fuente no fue mutado
            Assert.That(fontAsset.material, Is.SameAs(sharedBefore));
            Assert.That(sharedBefore.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(sharedOutlineBefore).Within(1e-5f));
            Assert.That(countdownText.fontMaterial, Is.Not.SameAs(sharedBefore));
            Assert.That(countdownText.fontMaterial.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(0.25f).Within(1e-5f));
        }
    }
}
