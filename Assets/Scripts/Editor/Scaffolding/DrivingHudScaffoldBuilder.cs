using System;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Constructor compartido del HUD de conducción (JUG-27), menú de pausa,
    /// resumen de jornada y aviso minimalista de inicio para todas las escenas de conducción.
    /// </summary>
    public static class DrivingHudScaffoldBuilder
    {
        public static Canvas BuildHudAndEventSystem(
            ShiftSessionController sessionController,
            BusController busController,
            BusDoorController busDoorController,
            CameraFollow cameraFollow,
            string startPromptLineTitle = "LÍNEA CAMPUS")
        {
            CampusUiThemeAsset theme = LoadOrCreateThemeAsset();

            GameObject canvasGo = new GameObject(
                "Canvas_HUD",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            CreateEventSystemIfNeeded();
            HudIconGenerator.EnsureIconsGenerated();

            // 1. Superior centro: Cartel LED de próxima parada
            BuildNextStopLedPanel(
                canvasGo.transform,
                theme,
                out TextMeshProUGUI nextStopHeaderText,
                out LedDotMatrixDisplay nextStopLedDisplay);

            // 2. Superior derecha: Ficha de papel con reloj y tiempo restante
            BuildShiftClockPanel(
                canvasGo.transform,
                theme,
                out TextMeshProUGUI clockText,
                out TextMeshProUGUI remainingClockText);

            // 3. Inferior izquierda (sobre el minimapa): 4 indicadores circulares (Estrés, Pasajeros, Puertas, Claxon)
            Sprite circleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleFile);
            Sprite ringSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleRingFile);
            Sprite doorsClosedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsClosedFile);
            Sprite doorsOpenSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsOpenFile);
            Sprite faceHappySprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceHappyFile);
            Sprite faceNeutralSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceNeutralFile);
            Sprite faceStressedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceStressedFile);
            Sprite passengerSprite = HudIconGenerator.LoadIcon(HudIconGenerator.PassengerFile);
            Sprite hornSprite = HudIconGenerator.LoadIcon(HudIconGenerator.HornFile);

            BuildCircularStatusIndicatorsPanel(
                canvasGo.transform,
                theme,
                circleSprite,
                ringSprite,
                doorsClosedSprite,
                faceHappySprite,
                passengerSprite,
                hornSprite,
                out GameObject panelStatusIndicators,
                out Image stressCircleBg,
                out Image stressRingFill,
                out Image stressFaceIcon,
                out Image passengersCircleBg,
                out Image passengersAlertRing,
                out Image passengersSilhouetteIcon,
                out TextMeshProUGUI passengersCircleText,
                out Image doorsCircleBg,
                out Image doorsAlertRing,
                out Image doorsStateIcon,
                out Image hornCircleBg,
                out Image hornContourFill,
                out Image hornIcon,
                out GameObject hornKeyBadge);

            // 5. Inferior derecha: Velocímetro radial de arco único + marcha compacta
            BuildArcSpeedometerPanel(
                canvasGo.transform,
                theme,
                out Image speedArcFill,
                out TextMeshProUGUI speedValueText,
                out TextMeshProUGUI speedUnitText,
                out TextMeshProUGUI gearText);

            // 5b. Centro-superior/medio: Notificación latente de recolocación (JUG-01)
            BuildRepositionNotificationPanel(
                canvasGo.transform,
                theme,
                out CanvasGroup repositionPromptGroup,
                out TextMeshProUGUI repositionPromptText);

            // Enlace del DrivingHUDController
            DrivingHUDController hudController = canvasGo.AddComponent<DrivingHUDController>();
            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("_theme").objectReferenceValue = theme;
            hudSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            hudSo.FindProperty("_busController").objectReferenceValue = busController;
            hudSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            hudSo.FindProperty("_speedometerText").objectReferenceValue = speedValueText;
            hudSo.FindProperty("_clockText").objectReferenceValue = clockText;
            hudSo.FindProperty("_occupancyText").objectReferenceValue = null;
            hudSo.FindProperty("_doorsStateText").objectReferenceValue = null;
            hudSo.FindProperty("_nextStopText").objectReferenceValue = null;
            hudSo.FindProperty("_stressBarFill").objectReferenceValue = null;
            hudSo.FindProperty("_stressText").objectReferenceValue = null;
            hudSo.FindProperty("_hornStatusText").objectReferenceValue = null;
            hudSo.FindProperty("_speedValueText").objectReferenceValue = speedValueText;
            hudSo.FindProperty("_speedUnitText").objectReferenceValue = speedUnitText;
            hudSo.FindProperty("_gearText").objectReferenceValue = gearText;
            hudSo.FindProperty("_speedArcFill").objectReferenceValue = speedArcFill;
            hudSo.FindProperty("_remainingClockText").objectReferenceValue = remainingClockText;
            hudSo.FindProperty("_nextStopHeaderText").objectReferenceValue = nextStopHeaderText;
            hudSo.FindProperty("_nextStopLedDisplay").objectReferenceValue = nextStopLedDisplay;
            hudSo.FindProperty("_doorIndicatorLight").objectReferenceValue = null;
            hudSo.FindProperty("_panelStatusIndicators").objectReferenceValue = panelStatusIndicators;
            hudSo.FindProperty("_passengersCircleBackground").objectReferenceValue = passengersCircleBg;
            hudSo.FindProperty("_passengersAlertRing").objectReferenceValue = passengersAlertRing;
            hudSo.FindProperty("_passengersCircleText").objectReferenceValue = passengersCircleText;
            hudSo.FindProperty("_passengersSilhouetteIcon").objectReferenceValue = passengersSilhouetteIcon;
            hudSo.FindProperty("_doorsCircleBackground").objectReferenceValue = doorsCircleBg;
            hudSo.FindProperty("_doorsAlertRing").objectReferenceValue = doorsAlertRing;
            hudSo.FindProperty("_doorsStateIcon").objectReferenceValue = doorsStateIcon;
            hudSo.FindProperty("_doorsClosedSprite").objectReferenceValue = doorsClosedSprite;
            hudSo.FindProperty("_doorsOpenSprite").objectReferenceValue = doorsOpenSprite;
            hudSo.FindProperty("_stressCircleBackground").objectReferenceValue = stressCircleBg;
            hudSo.FindProperty("_stressRingFill").objectReferenceValue = stressRingFill;
            hudSo.FindProperty("_stressFaceIcon").objectReferenceValue = stressFaceIcon;
            hudSo.FindProperty("_faceHappySprite").objectReferenceValue = faceHappySprite;
            hudSo.FindProperty("_faceNeutralSprite").objectReferenceValue = faceNeutralSprite;
            hudSo.FindProperty("_faceStressedSprite").objectReferenceValue = faceStressedSprite;
            hudSo.FindProperty("_hornCircleBackground").objectReferenceValue = hornCircleBg;
            hudSo.FindProperty("_hornContourFill").objectReferenceValue = hornContourFill;
            hudSo.FindProperty("_hornIcon").objectReferenceValue = hornIcon;
            hudSo.FindProperty("_hornKeyBadge").objectReferenceValue = hornKeyBadge;
            hudSo.FindProperty("_repositionPromptGroup").objectReferenceValue = repositionPromptGroup;
            hudSo.FindProperty("_repositionPromptText").objectReferenceValue = repositionPromptText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // 6. Modal Resumen de Jornada
            ShiftSummaryUI summaryUI = BuildShiftSummaryModal(
                canvasGo,
                theme,
                sessionController,
                cameraFollow);

            // 7. Modal Pausa
            PauseMenuController pauseController = BuildPauseMenuModal(
                canvasGo,
                theme,
                sessionController,
                summaryUI,
                cameraFollow);

            // 8. Prompt minimalista de inicio de jornada
            StartShiftPromptUI promptUI = BuildStartShiftPromptModal(
                canvasGo,
                theme,
                sessionController,
                cameraFollow,
                string.IsNullOrWhiteSpace(startPromptLineTitle) ? "LÍNEA CAMPUS" : startPromptLineTitle);

            SerializedObject pausePromptLinkSo = new SerializedObject(pauseController);
            pausePromptLinkSo.FindProperty("_startPromptUI").objectReferenceValue = promptUI;
            pausePromptLinkSo.ApplyModifiedPropertiesWithoutUndo();

            return canvas;
        }

        private static void BuildRepositionNotificationPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out CanvasGroup promptGroup,
            out TextMeshProUGUI promptText)
        {
            GameObject panelGo = CreateUiObject("Panel_RepositionNotification", parent);
            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 80f);
            rt.sizeDelta = new Vector2(1400f, 110f);

            promptGroup = panelGo.AddComponent<CanvasGroup>();
            promptGroup.blocksRaycasts = false;
            promptGroup.interactable = false;
            promptGroup.alpha = 0f;

            promptText = CreateThemedLabel(
                panelGo.transform,
                "Text_RepositionPrompt",
                "PULSA <color=#F5A623>R</color> PARA RECOLOCAR EL AUTOBÚS",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                56f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1400f, 110f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            promptText.overflowMode = TextOverflowModes.Overflow;
            promptText.raycastTarget = false;

            Outline outline = promptText.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(18, 17, 15, 255);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.useGraphicAlpha = true;

            panelGo.SetActive(false);
        }

        private static void CreateEventSystemIfNeeded()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            GameObject eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));
            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null)
            {
                eventSystemGo.AddComponent(inputModuleType);
            }
            else
            {
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }
        }

        private static void BuildNextStopLedPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI nextStopHeaderText,
            out LedDotMatrixDisplay nextStopLedDisplay)
        {
            GameObject panel = CreateUiObject("Panel_NextStopLed", parent);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -22f);
            rt.sizeDelta = new Vector2(700f, 108f);

            Image housingImg = panel.AddComponent<Image>();
            housingImg.raycastTarget = false;

            GameObject dotGridGo = CreateUiObject("DotGridOverlay", panel.transform);
            RectTransform dotGridRt = dotGridGo.GetComponent<RectTransform>();
            dotGridRt.anchorMin = Vector2.zero;
            dotGridRt.anchorMax = Vector2.one;
            dotGridRt.offsetMin = new Vector2(3f, 3f);
            dotGridRt.offsetMax = new Vector2(-3f, -3f);
            Image dotGridImg = dotGridGo.AddComponent<Image>();
            dotGridImg.raycastTarget = false;

            nextStopHeaderText = CreateThemedLabel(
                panel.transform,
                "Text_NextStopHeader",
                "PRÓXIMA PARADA",
                theme,
                TextRole.Label,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -10f),
                new Vector2(660f, 24f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject ledTextGo = CreateUiObject("Text_NextStopLed", panel.transform);
            RectTransform ledTextRt = ledTextGo.GetComponent<RectTransform>();
            ledTextRt.anchorMin = new Vector2(0.5f, 0f);
            ledTextRt.anchorMax = new Vector2(0.5f, 0f);
            ledTextRt.pivot = new Vector2(0.5f, 0f);
            ledTextRt.anchoredPosition = new Vector2(0f, 10f);
            ledTextRt.sizeDelta = new Vector2(660f, 56f);

            TextMeshProUGUI ledTmp = ledTextGo.AddComponent<TextMeshProUGUI>();
            ledTmp.alignment = TextAlignmentOptions.Center;
            ledTmp.textWrappingMode = TextWrappingModes.NoWrap;
            ledTmp.overflowMode = TextOverflowModes.Overflow;
            ledTmp.raycastTarget = false;

            nextStopLedDisplay = panel.AddComponent<LedDotMatrixDisplay>();
            nextStopLedDisplay.ConfigureReferences(theme, ledTmp, null, dotGridImg, 36f);
            nextStopLedDisplay.SetDisplayText("LC-01 CÁNOVAS");
            CampusUiTheme.ApplyHardShadow(panel, theme.HardShadowColor, theme.HardShadowOffset);
        }

        private static void BuildShiftClockPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI clockText,
            out TextMeshProUGUI remainingClockText)
        {
            GameObject cardGo = CreateUiObject("Panel_ShiftClock", parent);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(1f, 1f);
            cardRt.anchorMax = new Vector2(1f, 1f);
            cardRt.pivot = new Vector2(1f, 1f);
            cardRt.anchoredPosition = new Vector2(-24f, -22f);
            cardRt.sizeDelta = new Vector2(292f, 112f);

            Image bgImg = cardGo.AddComponent<Image>();
            bgImg.raycastTarget = false;

            GameObject stripeGo = CreateUiObject("TopStripe", cardGo.transform);
            RectTransform stripeRt = stripeGo.GetComponent<RectTransform>();
            stripeRt.anchorMin = new Vector2(0f, 1f);
            stripeRt.anchorMax = new Vector2(1f, 1f);
            stripeRt.pivot = new Vector2(0.5f, 1f);
            stripeRt.offsetMin = new Vector2(2f, -10f);
            stripeRt.offsetMax = new Vector2(-2f, -2f);
            Image stripeImg = stripeGo.AddComponent<Image>();
            stripeImg.raycastTarget = false;

            PaperCardWidget paperCard = cardGo.AddComponent<PaperCardWidget>();
            paperCard.ConfigureReferences(
                theme,
                stripeImg,
                null,
                null,
                null,
                null,
                null,
                showTopStripe: true,
                showSeal: false,
                useHardShadow: true);

            clockText = CreateThemedLabel(
                cardGo.transform,
                "Text_Clock",
                "09:00",
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                50f,
                TextAlignmentOptions.MidlineRight,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -12f),
                new Vector2(-40f, 54f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            remainingClockText = CreateThemedLabel(
                cardGo.transform,
                "Text_RemainingClock",
                "Restan 3 h 00 min",
                theme,
                TextRole.Body,
                LabelTone.MutedOnPaper,
                18f,
                TextAlignmentOptions.MidlineRight,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(-40f, 28f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
        }

        private static void BuildCircularStatusIndicatorsPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite doorsClosedSprite,
            Sprite faceHappySprite,
            Sprite passengerSprite,
            Sprite hornSprite,
            out GameObject panelStatusIndicators,
            out Image stressCircleBg,
            out Image stressRingFill,
            out Image stressFaceIcon,
            out Image passengersCircleBg,
            out Image passengersAlertRing,
            out Image passengersSilhouetteIcon,
            out TextMeshProUGUI passengersCircleText,
            out Image doorsCircleBg,
            out Image doorsAlertRing,
            out Image doorsStateIcon,
            out Image hornCircleBg,
            out Image hornContourFill,
            out Image hornIcon,
            out GameObject hornKeyBadge)
        {
            panelStatusIndicators = CreateUiObject("Panel_StatusIndicators", parent);
            RectTransform panelRt = panelStatusIndicators.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.zero;
            panelRt.pivot = Vector2.zero;
            panelRt.anchoredPosition = new Vector2(24f, 296f);
            panelRt.sizeDelta = new Vector2(344f, 84f);

            const float circleSize = 76f;
            const float yPos = 4f;
            Vector2 innerCircleInset = new Vector2(-6f, -6f);

            // 1. Indicador de Estrés (X = 0)
            GameObject stressGo = CreateUiObject("Indicator_Stress", panelStatusIndicators.transform);
            RectTransform stressRt = stressGo.GetComponent<RectTransform>();
            stressRt.anchorMin = Vector2.zero;
            stressRt.anchorMax = Vector2.zero;
            stressRt.pivot = Vector2.zero;
            stressRt.anchoredPosition = new Vector2(0f, yPos);
            stressRt.sizeDelta = new Vector2(circleSize, circleSize);

            CreateCircleImage("Shadow_Stress", stressGo.transform, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_StressRingTrack", stressGo.transform, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            GameObject ringFillGo = CreateUiObject("Img_StressRingFill", stressGo.transform);
            StretchFill(ringFillGo.GetComponent<RectTransform>());
            stressRingFill = ringFillGo.AddComponent<Image>();
            stressRingFill.sprite = ringSprite;
            stressRingFill.color = theme.TextOnDark;
            stressRingFill.type = Image.Type.Filled;
            stressRingFill.fillMethod = Image.FillMethod.Radial360;
            stressRingFill.fillOrigin = (int)Image.Origin360.Top;
            stressRingFill.fillClockwise = true;
            stressRingFill.fillAmount = 0f;
            stressRingFill.preserveAspect = true;
            stressRingFill.raycastTarget = false;

            stressCircleBg = CreateCircleImage("Img_StressCircleBg", stressGo.transform, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject faceGo = CreateUiObject("Icon_StressFace", stressGo.transform);
            RectTransform faceRt = faceGo.GetComponent<RectTransform>();
            faceRt.anchorMin = new Vector2(0.5f, 0.5f);
            faceRt.anchorMax = new Vector2(0.5f, 0.5f);
            faceRt.pivot = new Vector2(0.5f, 0.5f);
            faceRt.anchoredPosition = Vector2.zero;
            faceRt.sizeDelta = new Vector2(40f, 40f);
            stressFaceIcon = faceGo.AddComponent<Image>();
            stressFaceIcon.sprite = faceHappySprite;
            stressFaceIcon.color = theme.TextOnDark;
            stressFaceIcon.preserveAspect = true;
            stressFaceIcon.raycastTarget = false;

            // 2. Indicador de Pasajeros (X = 88)
            GameObject passengersGo = CreateUiObject("Indicator_Passengers", panelStatusIndicators.transform);
            RectTransform passengersRt = passengersGo.GetComponent<RectTransform>();
            passengersRt.anchorMin = Vector2.zero;
            passengersRt.anchorMax = Vector2.zero;
            passengersRt.pivot = Vector2.zero;
            passengersRt.anchoredPosition = new Vector2(88f, yPos);
            passengersRt.sizeDelta = new Vector2(circleSize, circleSize);

            CreateCircleImage("Shadow_Passengers", passengersGo.transform, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_PassengersBorder", passengersGo.transform, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            passengersAlertRing = CreateCircleImage("Img_PassengersAlertRing", passengersGo.transform, ringSprite, theme.SignalAmber, Vector2.zero, Vector2.zero);
            passengersAlertRing.enabled = false;

            passengersCircleBg = CreateCircleImage("Img_PassengersCircleBg", passengersGo.transform, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject paxIconGo = CreateUiObject("Icon_PassengerSilhouette", passengersGo.transform);
            RectTransform paxIconRt = paxIconGo.GetComponent<RectTransform>();
            paxIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            paxIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            paxIconRt.pivot = new Vector2(0.5f, 0.5f);
            paxIconRt.anchoredPosition = new Vector2(0f, 12f);
            paxIconRt.sizeDelta = new Vector2(28f, 28f);
            passengersSilhouetteIcon = paxIconGo.AddComponent<Image>();
            passengersSilhouetteIcon.sprite = passengerSprite;
            passengersSilhouetteIcon.color = theme.TextOnDark;
            passengersSilhouetteIcon.preserveAspect = true;
            passengersSilhouetteIcon.raycastTarget = false;

            passengersCircleText = CreateThemedLabel(
                passengersGo.transform,
                "Text_OccupancyValue",
                "0/40",
                theme,
                TextRole.Label,
                LabelTone.OnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -16f),
                new Vector2(68f, 24f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            passengersCircleText.overflowMode = TextOverflowModes.Overflow;

            // 3. Indicador de Puertas (X = 176)
            GameObject doorsGo = CreateUiObject("Indicator_Doors", panelStatusIndicators.transform);
            RectTransform doorsRt = doorsGo.GetComponent<RectTransform>();
            doorsRt.anchorMin = Vector2.zero;
            doorsRt.anchorMax = Vector2.zero;
            doorsRt.pivot = Vector2.zero;
            doorsRt.anchoredPosition = new Vector2(176f, yPos);
            doorsRt.sizeDelta = new Vector2(circleSize, circleSize);

            CreateCircleImage("Shadow_Doors", doorsGo.transform, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_DoorsBorder", doorsGo.transform, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            doorsAlertRing = CreateCircleImage("Img_DoorsAlertRing", doorsGo.transform, ringSprite, theme.SignalAmber, Vector2.zero, Vector2.zero);
            doorsAlertRing.enabled = false;

            doorsCircleBg = CreateCircleImage("Img_DoorsCircleBg", doorsGo.transform, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject doorsIconGo = CreateUiObject("Icon_DoubleDoors", doorsGo.transform);
            RectTransform doorsIconRt = doorsIconGo.GetComponent<RectTransform>();
            doorsIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            doorsIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            doorsIconRt.pivot = new Vector2(0.5f, 0.5f);
            doorsIconRt.anchoredPosition = Vector2.zero;
            doorsIconRt.sizeDelta = new Vector2(36f, 36f);
            doorsStateIcon = doorsIconGo.AddComponent<Image>();
            doorsStateIcon.sprite = doorsClosedSprite;
            doorsStateIcon.color = theme.TextOnDark;
            doorsStateIcon.preserveAspect = true;
            doorsStateIcon.raycastTarget = false;

            CreateCircleKeyBadge(doorsGo.transform, "Badge_DoorsKey", "Text_DoorsKey", "E", theme);

            // 4. Indicador de Claxon (X = 264)
            GameObject hornGo = CreateUiObject("Indicator_Horn", panelStatusIndicators.transform);
            RectTransform hornRt = hornGo.GetComponent<RectTransform>();
            hornRt.anchorMin = Vector2.zero;
            hornRt.anchorMax = Vector2.zero;
            hornRt.pivot = Vector2.zero;
            hornRt.anchoredPosition = new Vector2(264f, yPos);
            hornRt.sizeDelta = new Vector2(circleSize, circleSize);

            CreateCircleImage("Shadow_Horn", hornGo.transform, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_HornRingTrack", hornGo.transform, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            GameObject hornContourGo = CreateUiObject("Img_HornContourFill", hornGo.transform);
            StretchFill(hornContourGo.GetComponent<RectTransform>());
            hornContourFill = hornContourGo.AddComponent<Image>();
            hornContourFill.sprite = ringSprite;
            hornContourFill.color = theme.TextOnDark;
            hornContourFill.type = Image.Type.Filled;
            hornContourFill.fillMethod = Image.FillMethod.Radial360;
            hornContourFill.fillOrigin = (int)Image.Origin360.Top;
            hornContourFill.fillClockwise = true;
            hornContourFill.fillAmount = 0f;
            hornContourFill.preserveAspect = true;
            hornContourFill.raycastTarget = false;

            hornCircleBg = CreateCircleImage("Img_HornCircleBg", hornGo.transform, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject hornIconGo = CreateUiObject("Icon_Horn", hornGo.transform);
            RectTransform hornIconRt = hornIconGo.GetComponent<RectTransform>();
            hornIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            hornIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            hornIconRt.pivot = new Vector2(0.5f, 0.5f);
            hornIconRt.anchoredPosition = Vector2.zero;
            hornIconRt.sizeDelta = new Vector2(36f, 36f);
            hornIcon = hornIconGo.AddComponent<Image>();
            hornIcon.sprite = hornSprite;
            hornIcon.color = theme.TextOnDark;
            hornIcon.preserveAspect = true;
            hornIcon.raycastTarget = false;

            hornKeyBadge = CreateCircleKeyBadge(hornGo.transform, "Badge_HornKey", "Text_HornKey", "H", theme);
        }

        private static GameObject CreateCircleKeyBadge(
            Transform parent,
            string badgeName,
            string textName,
            string keyText,
            CampusUiThemeAsset theme)
        {
            GameObject keyBadge = CreateUiObject(badgeName, parent);
            RectTransform badgeRt = keyBadge.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(1f, 0f);
            badgeRt.anchorMax = new Vector2(1f, 0f);
            badgeRt.pivot = new Vector2(1f, 0f);
            badgeRt.anchoredPosition = new Vector2(2f, -2f);
            badgeRt.sizeDelta = new Vector2(22f, 22f);

            Image badgeImg = keyBadge.AddComponent<Image>();
            Sprite badgeSkin = theme.PanelSkin != null ? theme.PanelSkin : theme.CardSkin;
            CampusUiTheme.ApplyImageSkin(
                badgeImg,
                badgeSkin,
                theme.PaperSurface,
                badgeSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            badgeImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(keyBadge, theme.LedHousingDark, 1.5f);

            TextMeshProUGUI badgeLabel = CreateThemedLabel(
                keyBadge.transform,
                textName,
                keyText,
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            badgeLabel.overflowMode = TextOverflowModes.Overflow;
            return keyBadge;
        }

        private static Image CreateCircleImage(
            string name,
            Transform parent,
            Sprite sprite,
            Color color,
            Vector2 anchoredOffset,
            Vector2 sizeDeltaOffset)
        {
            GameObject go = CreateUiObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredOffset;
            rt.sizeDelta = sizeDeltaOffset;

            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static void BuildArcSpeedometerPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out Image speedArcFill,
            out TextMeshProUGUI speedValueText,
            out TextMeshProUGUI speedUnitText,
            out TextMeshProUGUI gearText)
        {
            GameObject panelGo = CreateUiObject("Panel_ArcSpeedometer", parent);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0f);
            panelRt.anchorMax = new Vector2(1f, 0f);
            panelRt.pivot = new Vector2(1f, 0f);
            panelRt.anchoredPosition = new Vector2(-24f, 22f);
            panelRt.sizeDelta = new Vector2(256f, 256f);

            GameObject dialGo = CreateUiObject("Img_SpeedoDial", panelGo.transform);
            StretchFill(dialGo.GetComponent<RectTransform>());
            Image dialImg = dialGo.AddComponent<Image>();
            dialImg.sprite = theme.SpeedoDialSprite;
            dialImg.color = Color.white;
            dialImg.preserveAspect = true;
            dialImg.raycastTarget = false;

            GameObject arcGo = CreateUiObject("Img_SpeedoArcFill", panelGo.transform);
            StretchFill(arcGo.GetComponent<RectTransform>());
            speedArcFill = arcGo.AddComponent<Image>();
            speedArcFill.sprite = theme.SpeedoArcSprite;
            speedArcFill.color = theme.SignalAmber;
            speedArcFill.type = Image.Type.Filled;
            speedArcFill.fillMethod = Image.FillMethod.Radial360;
            speedArcFill.fillOrigin = (int)Image.Origin360.Bottom;
            speedArcFill.fillClockwise = true;
            speedArcFill.fillAmount = DrivingHUDController.SpeedArcStartFill;
            speedArcFill.preserveAspect = true;
            speedArcFill.raycastTarget = false;

            speedValueText = CreateThemedLabel(
                panelGo.transform,
                "Text_SpeedValue",
                "0",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                60f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 16f),
                new Vector2(150f, 70f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            speedUnitText = CreateThemedLabel(
                panelGo.transform,
                "Text_SpeedUnit",
                "KM/H",
                theme,
                TextRole.Label,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -24f),
                new Vector2(100f, 26f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            GameObject gearBoxGo = CreateUiObject("Panel_GearBox", panelGo.transform);
            RectTransform gearBoxRt = gearBoxGo.GetComponent<RectTransform>();
            gearBoxRt.anchorMin = new Vector2(0.5f, 0.5f);
            gearBoxRt.anchorMax = new Vector2(0.5f, 0.5f);
            gearBoxRt.pivot = new Vector2(0.5f, 0.5f);
            gearBoxRt.anchoredPosition = new Vector2(0f, -72f);
            gearBoxRt.sizeDelta = new Vector2(96f, 60f);

            Image gearBoxImg = gearBoxGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                gearBoxImg,
                theme.LedHousingSkin != null ? theme.LedHousingSkin : theme.PanelSkin,
                theme.LedHousingDark,
                theme.LedHousingSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            gearBoxImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(gearBoxGo, theme.SignalAmber, theme.BorderThickness);

            CreateThemedLabel(
                gearBoxGo.transform,
                "Text_GearHeader",
                "MARCHA",
                theme,
                TextRole.Label,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -3f),
                new Vector2(88f, 22f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            gearText = CreateThemedLabel(
                gearBoxGo.transform,
                "Text_GearValue",
                "N",
                theme,
                TextRole.Title,
                LabelTone.Amber,
                26f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 3f),
                new Vector2(88f, 30f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
        }

        private static ShiftSummaryUI BuildShiftSummaryModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            CameraFollow cameraFollow)
        {
            // Overlay a pantalla completa sobre la escena de conduccion atenuada.
            GameObject summaryPanel = CreateUiObject("Panel_ShiftSummary", canvasGo.transform);
            RectTransform overlayRt = summaryPanel.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.pivot = new Vector2(0.5f, 0.5f);
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            Image overlayImage = summaryPanel.AddComponent<Image>();
            overlayImage.color = theme.ModalOverlay;
            overlayImage.raycastTarget = true;

            // Ticket grande de papel centrado con franja verde, borde y sombra dura.
            GameObject summaryTicket = CampusUiScaffoldKit.CreatePaperTicket(
                summaryPanel.transform,
                "Card_ShiftSummaryTicket",
                new Vector2(1000f, 700f),
                theme,
                out _);

            // Cabecera: titulo grande y sello girado de estado.
            TextMeshProUGUI summaryTitleText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_SummaryTitle",
                "RESUMEN DE JORNADA",
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                46f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -44f),
                new Vector2(640f, 70f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject statusStamp = CampusUiScaffoldKit.CreateRotatedStamp(
                summaryTicket.transform,
                "Stamp_ShiftStatus",
                "COMPLETADA",
                theme.BusGreen,
                -6f,
                theme);
            RectTransform statusStampRt = statusStamp.GetComponent<RectTransform>();
            statusStampRt.anchorMin = new Vector2(1f, 1f);
            statusStampRt.anchorMax = new Vector2(1f, 1f);
            statusStampRt.pivot = new Vector2(0.5f, 0.5f);
            statusStampRt.anchoredPosition = new Vector2(-108f, -98f);
            statusStampRt.sizeDelta = new Vector2(172f, 172f);

            TextMeshProUGUI statusStampText = statusStamp.GetComponentInChildren<TextMeshProUGUI>(true);
            Image statusStampRing = statusStamp.GetComponentInChildren<Image>(true);

            TextMeshProUGUI subtitleText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_SummarySubtitle",
                string.Empty,
                theme,
                TextRole.Label,
                LabelTone.MutedOnPaper,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -126f),
                new Vector2(760f, 28f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            // Columna izquierda: pasajeros e incidentes.
            CreateThemedLabel(
                summaryTicket.transform,
                "Text_PassengersHeader",
                "PASAJEROS TRANSPORTADOS",
                theme,
                TextRole.SectionHeader,
                LabelTone.MutedOnPaper,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -186f),
                new Vector2(440f, 28f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI passengersBigText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_PassengersBig",
                "0",
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                84f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -216f),
                new Vector2(220f, 100f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI passengersObjectiveText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_PassengersObjective",
                "/ 0",
                theme,
                TextRole.Title,
                LabelTone.MutedOnPaper,
                34f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(206f, -252f),
                new Vector2(170f, 50f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Image passengersBarFill = CreatePaperProgressBar(
                summaryTicket.transform,
                "Bar_Passengers",
                new Vector2(48f, -324f),
                new Vector2(436f, 14f),
                theme);

            CreateThemedLabel(
                summaryTicket.transform,
                "Text_IncidentsHeader",
                "INCIDENTES",
                theme,
                TextRole.SectionHeader,
                LabelTone.MutedOnPaper,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -378f),
                new Vector2(440f, 28f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TMP_Text mispositionedIncidentsText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_MispositionedStops",
                "Parada mal",
                new Vector2(48f, -418f),
                new Vector2(436f, 34f),
                theme,
                out _);

            TMP_Text collisionIncidentsText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_Collisions",
                "Choque",
                new Vector2(48f, -460f),
                new Vector2(436f, 34f),
                theme,
                out _);

            TMP_Text pedestrianIncidentsText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_PedestrianRunOvers",
                "Atropello",
                new Vector2(48f, -502f),
                new Vector2(436f, 34f),
                theme,
                out _);

            TMP_Text speedingIncidentsText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_SpeedingEpisodes",
                "Exceso de velocidad",
                new Vector2(48f, -544f),
                new Vector2(436f, 34f),
                theme,
                out _);

            // Columna derecha: reputacion y telemetria economica.
            CreateThemedLabel(
                summaryTicket.transform,
                "Text_ReputationHeader",
                "REPUTACIÓN",
                theme,
                TextRole.SectionHeader,
                LabelTone.MutedOnPaper,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(520f, -186f),
                new Vector2(432f, 28f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI reputationFromText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_ReputationFrom",
                "0.0",
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                56f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(520f, -216f),
                new Vector2(170f, 90f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreatePaperArrowIcon(
                summaryTicket.transform,
                "Icon_ReputationArrow",
                new Vector2(690f, -264f),
                new Vector2(52f, 36f),
                theme);

            TextMeshProUGUI reputationToText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_ReputationTo",
                "0.0",
                theme,
                TextRole.Title,
                LabelTone.Green,
                56f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(722f, -216f),
                new Vector2(200f, 90f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI reputationVariationText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_ReputationVariation",
                "Variación +0.0",
                theme,
                TextRole.Label,
                LabelTone.MutedOnPaper,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(520f, -304f),
                new Vector2(400f, 30f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            TMP_Text stressValueText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_FinalStress",
                "Estrés final",
                new Vector2(520f, -358f),
                new Vector2(432f, 34f),
                theme,
                out _);

            TMP_Text redZoneValueText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_RedZoneTime",
                "Tiempo en zona roja",
                new Vector2(520f, -402f),
                new Vector2(432f, 34f),
                theme,
                out _);

            TMP_Text earningsValueText = CampusUiScaffoldKit.CreateDottedLeader(
                summaryTicket.transform,
                "Row_Earnings",
                "Ingresos",
                new Vector2(520f, -446f),
                new Vector2(432f, 34f),
                theme,
                out _);
            earningsValueText.color = theme.BusGreen;

            // Pie: siguiente jornada y boton continuar.
            TextMeshProUGUI nextShiftText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_NextShift",
                string.Empty,
                theme,
                TextRole.Label,
                LabelTone.MutedOnPaper,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(48f, 50f),
                new Vector2(560f, 30f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            Button summaryContinueButton = CreateThemedButton(
                summaryTicket.transform,
                "Btn_Continue",
                "CONTINUAR",
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-48f, 40f),
                new Vector2(300f, 66f),
                ButtonRole.Primary,
                theme);

            // Textos-resumen heredados: se conservan enlazados y con su formateo original,
            // pero quedan ocultos en el ticket visual para no romper la compatibilidad.
            TextMeshProUGUI passengersSummaryText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_PassengersSummary",
                "Pasajeros transportados: 0 / 0 (NO ALCANZADO)\nNo transportados: 0 (En espera: 0, A bordo: 0)",
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -600f),
                new Vector2(2f, 2f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
            passengersSummaryText.gameObject.SetActive(false);

            TextMeshProUGUI incidentsSummaryText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_IncidentsSummary",
                "Choques: 0\nAtropellos: 0\nParadas saltadas: 0\nParadas mal posicionadas: 0\nArranques indebidos: 0\nExcesos de velocidad: 0\nTotal incidentes: 0",
                theme,
                TextRole.Body,
                LabelTone.MutedOnPaper,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -600f),
                new Vector2(2f, 2f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
            incidentsSummaryText.gameObject.SetActive(false);

            TextMeshProUGUI reputationSummaryText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_ReputationSummary",
                "Reputación inicial: 0.0\nVariación: +0.0 pts\nReputación final: 0.0",
                theme,
                TextRole.Data,
                LabelTone.Green,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -600f),
                new Vector2(2f, 2f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            reputationSummaryText.gameObject.SetActive(false);

            TextMeshProUGUI stressSummaryText = CreateThemedLabel(
                summaryTicket.transform,
                "Text_StressSummary",
                "Estrés final: 0.0 / 100 (Zona roja: 0.0 s)",
                theme,
                TextRole.Data,
                LabelTone.Amber,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(48f, -600f),
                new Vector2(2f, 2f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            stressSummaryText.gameObject.SetActive(false);

            ShiftSummaryUI summaryUI = canvasGo.AddComponent<ShiftSummaryUI>();
            SerializedObject summarySo = new SerializedObject(summaryUI);
            summarySo.FindProperty("_theme").objectReferenceValue = theme;
            summarySo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            summarySo.FindProperty("_summaryPanel").objectReferenceValue = summaryPanel;
            summarySo.FindProperty("_titleText").objectReferenceValue = summaryTitleText;
            summarySo.FindProperty("_passengersText").objectReferenceValue = passengersSummaryText;
            summarySo.FindProperty("_incidentsText").objectReferenceValue = incidentsSummaryText;
            summarySo.FindProperty("_reputationText").objectReferenceValue = reputationSummaryText;
            summarySo.FindProperty("_stressSummaryText").objectReferenceValue = stressSummaryText;
            summarySo.FindProperty("_statusStampText").objectReferenceValue = statusStampText;
            summarySo.FindProperty("_statusStampRing").objectReferenceValue = statusStampRing;
            summarySo.FindProperty("_subtitleText").objectReferenceValue = subtitleText;
            summarySo.FindProperty("_passengersBigText").objectReferenceValue = passengersBigText;
            summarySo.FindProperty("_passengersObjectiveText").objectReferenceValue = passengersObjectiveText;
            summarySo.FindProperty("_passengersBarFill").objectReferenceValue = passengersBarFill;
            summarySo.FindProperty("_mispositionedIncidentsText").objectReferenceValue = mispositionedIncidentsText;
            summarySo.FindProperty("_collisionIncidentsText").objectReferenceValue = collisionIncidentsText;
            summarySo.FindProperty("_pedestrianIncidentsText").objectReferenceValue = pedestrianIncidentsText;
            summarySo.FindProperty("_speedingIncidentsText").objectReferenceValue = speedingIncidentsText;
            summarySo.FindProperty("_reputationFromText").objectReferenceValue = reputationFromText;
            summarySo.FindProperty("_reputationToText").objectReferenceValue = reputationToText;
            summarySo.FindProperty("_reputationVariationText").objectReferenceValue = reputationVariationText;
            summarySo.FindProperty("_stressValueText").objectReferenceValue = stressValueText;
            summarySo.FindProperty("_redZoneValueText").objectReferenceValue = redZoneValueText;
            summarySo.FindProperty("_earningsValueText").objectReferenceValue = earningsValueText;
            summarySo.FindProperty("_nextShiftText").objectReferenceValue = nextShiftText;
            summarySo.FindProperty("_continueButton").objectReferenceValue = summaryContinueButton;
            summarySo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            summaryPanel.SetActive(false);

            return summaryUI;
        }

        private static Image CreatePaperProgressBar(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme)
        {
            GameObject track = CreateUiObject(name, parent);
            RectTransform trackRt = track.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 1f);
            trackRt.anchorMax = new Vector2(0f, 1f);
            trackRt.pivot = new Vector2(0f, 1f);
            trackRt.anchoredPosition = anchoredPosition;
            trackRt.sizeDelta = size;

            Image trackImage = track.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                trackImage,
                theme.PillSkin,
                theme.PaperBorder,
                theme.PillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            trackImage.raycastTarget = false;

            GameObject fillGo = CreateUiObject("Fill", track.transform);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(1f, 1f);
            fillRt.offsetMax = new Vector2(-1f, -1f);

            Image fill = fillGo.AddComponent<Image>();
            fill.sprite = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            fill.color = theme.BusGreen;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;
            return fill;
        }

        private static void CreatePaperArrowIcon(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme)
        {
            GameObject arrowGo = CreateUiObject(name, parent);
            RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0f, 1f);
            arrowRt.anchorMax = new Vector2(0f, 1f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = anchoredPosition;
            arrowRt.sizeDelta = size;
            arrowRt.localRotation = Quaternion.Euler(0f, 0f, 180f);

            Image arrow = arrowGo.AddComponent<Image>();
            arrow.sprite = LoadIconSprite("arrow-left.png");
            arrow.color = theme.InkMuted;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
        }

        private static PauseMenuController BuildPauseMenuModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            ShiftSummaryUI summaryUI,
            CameraFollow cameraFollow)
        {
            // Overlay a pantalla completa sobre la escena de conduccion atenuada.
            GameObject pausePanel = CreateUiObject("Panel_PauseMenu", canvasGo.transform);
            RectTransform overlayRt = pausePanel.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.pivot = new Vector2(0.5f, 0.5f);
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            Image overlayImage = pausePanel.AddComponent<Image>();
            overlayImage.color = theme.ModalOverlay;
            overlayImage.raycastTarget = true;

            // Ticket de papel centrado con franja verde superior, borde y sombra dura.
            GameObject pauseTicket = CampusUiScaffoldKit.CreatePaperTicket(
                pausePanel.transform,
                "Card_PauseTicket",
                new Vector2(480f, 620f),
                theme,
                out _);

            CreateThemedLabel(
                pauseTicket.transform,
                "Text_PauseKicker",
                "PARTE DE SERVICIO",
                theme,
                TextRole.Label,
                LabelTone.MutedOnPaper,
                18f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(32f, -38f),
                new Vector2(300f, 24f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                pauseTicket.transform,
                "Text_PauseTitle",
                "JUEGO EN PAUSA",
                theme,
                TextRole.Title,
                LabelTone.OnPaper,
                56f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(32f, -68f),
                new Vector2(300f, 150f),
                FontStyles.Bold,
                TextWrappingModes.Normal);

            GameObject pauseStamp = CampusUiScaffoldKit.CreateRotatedStamp(
                pauseTicket.transform,
                "Stamp_Pause",
                "EN PAUSA",
                theme.SignalAmber,
                -7f,
                theme);
            RectTransform stampRt = pauseStamp.GetComponent<RectTransform>();
            stampRt.anchorMin = new Vector2(1f, 1f);
            stampRt.anchorMax = new Vector2(1f, 1f);
            stampRt.pivot = new Vector2(0.5f, 0.5f);
            stampRt.anchoredPosition = new Vector2(-92f, -96f);
            stampRt.sizeDelta = new Vector2(176f, 176f);

            Sprite playIcon = LoadIconSprite("play.png");
            Sprite exitIcon = LoadIconSprite("sign-out.png");

            Button resumeButton = CreateThemedButton(
                pauseTicket.transform,
                "Btn_Resume",
                "REANUDAR",
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -286f),
                new Vector2(416f, 64f),
                ButtonRole.Primary,
                theme,
                playIcon,
                -78f);

            Button restartButton = CreatePaperOutlineButton(
                pauseTicket.transform,
                "Btn_Restart",
                "REINICIAR TURNO",
                null,
                LabelTone.OnPaper,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -368f),
                new Vector2(416f, 62f),
                0f,
                theme);

            Button abandonButton = CreatePaperOutlineButton(
                pauseTicket.transform,
                "Btn_Abandon",
                "ABANDONAR TURNO",
                exitIcon,
                LabelTone.Alert,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -448f),
                new Vector2(416f, 62f),
                -104f,
                theme);

            CreateThemedLabel(
                pauseTicket.transform,
                "Text_PauseHint",
                "Pulsa Escape o P para alternar la pausa",
                theme,
                TextRole.Body,
                LabelTone.MutedOnPaper,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Vector2(440f, 30f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            PauseMenuController pauseController = canvasGo.AddComponent<PauseMenuController>();
            SerializedObject pauseSo = new SerializedObject(pauseController);
            pauseSo.FindProperty("_theme").objectReferenceValue = theme;
            pauseSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            pauseSo.FindProperty("_pausePanel").objectReferenceValue = pausePanel;
            pauseSo.FindProperty("_resumeButton").objectReferenceValue = resumeButton;
            pauseSo.FindProperty("_restartButton").objectReferenceValue = restartButton;
            pauseSo.FindProperty("_abandonButton").objectReferenceValue = abandonButton;
            pauseSo.FindProperty("_summaryUI").objectReferenceValue = summaryUI;
            pauseSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();
            pausePanel.SetActive(false);

            return pauseController;
        }

        private static StartShiftPromptUI BuildStartShiftPromptModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            CameraFollow cameraFollow,
            string lineTitle)
        {
            GameObject promptPanel = CreateThemedPanel(
                canvasGo.transform,
                "Panel_StartPrompt",
                theme,
                PanelVariant.Panel,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(440f, 190f),
                raycastTarget: true);

            TextMeshProUGUI promptLineText = CreateThemedLabel(
                promptPanel.transform,
                "Text_PromptLine",
                lineTitle,
                theme,
                TextRole.Title,
                LabelTone.Amber,
                32f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -34f),
                new Vector2(400f, 48f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Button startButton = CreateThemedButton(
                promptPanel.transform,
                "Btn_StartShift",
                "Comenzar Jornada",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 32f),
                new Vector2(280f, 54f),
                ButtonRole.Primary,
                theme);

            StartShiftPromptUI promptUI = canvasGo.AddComponent<StartShiftPromptUI>();
            SerializedObject promptSo = new SerializedObject(promptUI);
            promptSo.FindProperty("_theme").objectReferenceValue = theme;
            promptSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            promptSo.FindProperty("_promptPanel").objectReferenceValue = promptPanel;
            promptSo.FindProperty("_promptText").objectReferenceValue = promptLineText;
            promptSo.FindProperty("_dailyEventText").objectReferenceValue = null;
            promptSo.FindProperty("_startButton").objectReferenceValue = startButton;
            promptSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            promptSo.FindProperty("_minimalistPrompt").boolValue = true;
            promptSo.ApplyModifiedPropertiesWithoutUndo();
            promptPanel.SetActive(true);

            return promptUI;
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(
                $"{CampusUiAssetPipeline.IconsRootDir}/{fileName}");
            if (direct != null)
            {
                return direct;
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(
                $"{CampusUiAssetPipeline.IconsRootDir}/Events/{fileName}");
        }

        private static CampusUiThemeAsset LoadOrCreateThemeAsset()
        {
            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            if (theme == null || theme.SpeedoDialSprite == null || theme.SpeedoArcSprite == null)
            {
                CampusUiAssetPipeline.RunPhase1AssetPipeline();
                theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            }

            return CampusUiThemeAsset.Resolve(theme);
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreateThemedPanel(
            Transform parent,
            string name,
            CampusUiThemeAsset theme,
            PanelVariant variant,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            bool raycastTarget = false)
        {
            GameObject panelGo = CreateUiObject(name, parent);
            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = panelGo.AddComponent<Image>();
            img.raycastTarget = raycastTarget;

            ThemedPanel themedPanel = panelGo.AddComponent<ThemedPanel>();
            themedPanel.Configure(theme, variant, useBorder: true, useHardShadow: true);
            return panelGo;
        }

        private static TextMeshProUGUI CreateThemedLabel(
            Transform parent,
            string name,
            string initialText,
            CampusUiThemeAsset theme,
            TextRole role,
            LabelTone tone,
            float sizeOverride,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            FontStyles fontStyle,
            TextWrappingModes wrapping)
        {
            GameObject textGo = CreateUiObject(name, parent);
            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.fontStyle = fontStyle;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrapping;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;

            ThemedLabel label = textGo.AddComponent<ThemedLabel>();
            label.Configure(theme, role, tone, sizeOverride);
            label.SetText(initialText);

            return tmp;
        }

        private static Button CreateThemedButton(
            Transform parent,
            string name,
            string labelText,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            ButtonRole role,
            CampusUiThemeAsset theme,
            Sprite icon = null,
            float iconOffsetX = 0f,
            float iconSize = 0f)
        {
            GameObject btnGo = CreateUiObject(name, parent);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = btnGo.AddComponent<Image>();
            img.raycastTarget = true;

            Button btn = btnGo.AddComponent<Button>();

            Image iconImage = null;
            if (icon != null)
            {
                float resolvedIconSize = iconSize > 0f
                    ? iconSize
                    : Mathf.Clamp(sizeDelta.y * 0.38f, 18f, 26f);
                GameObject iconGo = CreateUiObject("Icon", btnGo.transform);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(iconOffsetX, 0f);
                iconRt.sizeDelta = new Vector2(resolvedIconSize, resolvedIconSize);

                iconImage = iconGo.AddComponent<Image>();
                iconImage.sprite = icon;
                iconImage.color = theme.GetButtonForegroundColor(role);
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }

            GameObject labelGo = CreateUiObject("Label", btnGo.transform);
            StretchFill(labelGo.GetComponent<RectTransform>());
            TextMeshProUGUI labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.overflowMode = TextOverflowModes.Overflow;
            labelTmp.text = labelText;
            labelTmp.raycastTarget = false;

            ThemedButton themedButton = btnGo.AddComponent<ThemedButton>();
            themedButton.Configure(theme, role, labelTmp, iconImage);

            return btn;
        }

        /// <summary>
        /// Boton de contorno sobre papel (secundario o peligro) con etiqueta y icono tintados
        /// desde el tema. Mantiene el interior transparente y el borde de 2 px.
        /// </summary>
        private static Button CreatePaperOutlineButton(
            Transform parent,
            string name,
            string labelText,
            Sprite icon,
            LabelTone tone,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float iconOffsetX,
            CampusUiThemeAsset theme)
        {
            GameObject btnGo = CreateUiObject(name, parent);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Color accent = theme.GetLabelColor(tone);
            Sprite skin = theme.OutlineButtonSkin != null ? theme.OutlineButtonSkin : theme.ButtonSkin;

            Image img = btnGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                img,
                skin,
                Color.white,
                skin != null ? Image.Type.Sliced : Image.Type.Simple);
            img.raycastTarget = true;

            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            CampusUiTheme.ApplyBorder(btnGo, accent, 2f);
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = btn.colors;
            colors.normalColor = accent;
            colors.highlightedColor = Color.Lerp(accent, Color.white, 0.22f);
            colors.pressedColor = Color.Lerp(accent, Color.black, 0.20f);
            colors.selectedColor = accent;
            colors.disabledColor = theme.OffDutyGrey;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = theme.HoverTransitionSeconds;
            btn.colors = colors;

            if (icon != null)
            {
                GameObject iconGo = CreateUiObject("Icon", btnGo.transform);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(iconOffsetX, 0f);
                iconRt.sizeDelta = new Vector2(22f, 22f);

                Image iconImage = iconGo.AddComponent<Image>();
                iconImage.sprite = icon;
                iconImage.color = accent;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }

            CreateThemedLabel(
                btnGo.transform,
                "Label",
                labelText,
                theme,
                TextRole.Label,
                tone,
                22f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -4f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return btn;
        }

        /// <summary>
        /// Abre CaceresCampusIntegrated y captura el HUD en 1920x1080 y 1280x720 en _Capturas/.
        /// </summary>
        public static string CaptureCaceresHudScreenshots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            Canvas.ForceUpdateCanvases();
            EditorCaptureUtility.CaptureGameView("_Capturas/Fase3_HUD_Caceres_1080.png", 1920, 1080);
            EditorCaptureUtility.CaptureGameView("_Capturas/Fase3_HUD_Caceres_720.png", 1280, 720);
            return "Capturadas: _Capturas/Fase3_HUD_Caceres_1080.png y _Capturas/Fase3_HUD_Caceres_720.png";
        }

        /// <summary>
        /// Captura el menu de pausa de la Fase 4b en 1080p y 720p sobre CaceresCampusIntegrated.
        /// Abre el panel con <see cref="PauseMenuController.Pause"/> y lo cierra siempre en <c>finally</c>.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Pausa Screenshots")]
        public static string CapturePhase4bPausaScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4bPausa] No se pudo abrir la escena: {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            PauseMenuController pauseController = UnityEngine.Object.FindAnyObjectByType<PauseMenuController>();
            if (pauseController == null)
            {
                Debug.LogWarning("[CapturePhase4bPausa] No se encontro PauseMenuController en la escena.");
                return "{\"status\":\"error\",\"reason\":\"pause_controller_missing\"}";
            }

            StartShiftPromptUI startPrompt = UnityEngine.Object.FindAnyObjectByType<StartShiftPromptUI>();
            GameObject startPromptPanel = startPrompt != null ? startPrompt.PromptPanel : null;
            bool startPromptWasActive = startPromptPanel != null && startPromptPanel.activeSelf;
            if (startPromptPanel != null)
            {
                startPromptPanel.SetActive(false);
            }

            try
            {
                pauseController.Pause();
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Pausa_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Pausa_720.png", 1280, 720);
            }
            finally
            {
                try
                {
                    pauseController.Resume();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4bPausa] No se pudo reanudar la escena: {exception.Message}");
                }

                if (startPromptPanel != null && startPromptWasActive)
                {
                    startPromptPanel.SetActive(true);
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }

        /// <summary>
        /// Captura el resumen de jornada de la Fase 4b en 1080p y 720p sobre CaceresCampusIntegrated.
        /// Muestra un resumen completado de ejemplo y oculta el panel siempre en <c>finally</c>.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Phase 4b Resumen Screenshots")]
        public static string CapturePhase4bResumenScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CapturePhase4bResumen] No se pudo abrir la escena: {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            ShiftSummaryUI summaryUI = UnityEngine.Object.FindAnyObjectByType<ShiftSummaryUI>();
            if (summaryUI == null)
            {
                Debug.LogWarning("[CapturePhase4bResumen] No se encontro ShiftSummaryUI en la escena.");
                return "{\"status\":\"error\",\"reason\":\"summary_ui_missing\"}";
            }

            StartShiftPromptUI startPrompt = UnityEngine.Object.FindAnyObjectByType<StartShiftPromptUI>();
            GameObject startPromptPanel = startPrompt != null ? startPrompt.PromptPanel : null;
            bool startPromptWasActive = startPromptPanel != null && startPromptPanel.activeSelf;
            if (startPromptPanel != null)
            {
                startPromptPanel.SetActive(false);
            }

            try
            {
                var evaluation = new ReputationEvaluation(
                    passengerComponent: 12.0,
                    incidentComponent: -2.0,
                    rawDelta: 2.5,
                    clampedDelta: 2.5,
                    previousReputation: 50.0,
                    newReputation: 52.5);

                var passengerSummary = new ShiftPassengerSummary(
                    totalGenerated: 30,
                    objective: 30,
                    transported: 24,
                    notTransported: 6,
                    stillOnBoard: 0,
                    stillWaiting: 6,
                    objectiveMet: false);

                var tally = new IncidentTally(
                    mispositionedStops: 1,
                    improperDepartures: 0,
                    skippedStops: 0,
                    collisions: 0,
                    pedestrianRunOvers: 0,
                    speedingEpisodes: 2);

                summaryUI.ShowSummary(evaluation, passengerSummary, tally, abandoned: false);
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Resumen_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase4b_Resumen_720.png", 1280, 720);
            }
            finally
            {
                try
                {
                    if (summaryUI.SummaryPanel != null)
                    {
                        summaryUI.SummaryPanel.SetActive(false);
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CapturePhase4bResumen] No se pudo ocultar el resumen: {exception.Message}");
                }

                if (startPromptPanel != null && startPromptWasActive)
                {
                    startPromptPanel.SetActive(true);
                }
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
        }
    }
}
