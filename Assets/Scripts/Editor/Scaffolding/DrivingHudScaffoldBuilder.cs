using System;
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

            // 1. Superior izquierda: Estrés y Claxon
            BuildStressAndHornPanel(
                canvasGo.transform,
                theme,
                out Image stressBarFill,
                out TextMeshProUGUI stressText,
                out TextMeshProUGUI hornStatusText);

            // 2. Superior centro: Cartel LED de próxima parada
            BuildNextStopLedPanel(
                canvasGo.transform,
                theme,
                out TextMeshProUGUI nextStopHeaderText,
                out LedDotMatrixDisplay nextStopLedDisplay);

            // 3. Superior derecha: Ficha de papel con reloj y tiempo restante
            BuildShiftClockPanel(
                canvasGo.transform,
                theme,
                out TextMeshProUGUI clockText,
                out TextMeshProUGUI remainingClockText);

            // 4. Inferior izquierda: Pasajeros y piloto de puertas
            BuildPassengersAndDoorsPanel(
                canvasGo.transform,
                theme,
                out TextMeshProUGUI occupancyText,
                out Image doorIndicatorLight,
                out TextMeshProUGUI doorsStateText);

            // 5. Inferior derecha: Velocímetro radial de arco único + marcha compacta
            BuildArcSpeedometerPanel(
                canvasGo.transform,
                theme,
                out Image speedArcFill,
                out TextMeshProUGUI speedValueText,
                out TextMeshProUGUI speedUnitText,
                out TextMeshProUGUI gearText);

            // Enlace del DrivingHUDController
            DrivingHUDController hudController = canvasGo.AddComponent<DrivingHUDController>();
            SerializedObject hudSo = new SerializedObject(hudController);
            hudSo.FindProperty("_theme").objectReferenceValue = theme;
            hudSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            hudSo.FindProperty("_busController").objectReferenceValue = busController;
            hudSo.FindProperty("_doorController").objectReferenceValue = busDoorController;
            hudSo.FindProperty("_speedometerText").objectReferenceValue = speedValueText;
            hudSo.FindProperty("_clockText").objectReferenceValue = clockText;
            hudSo.FindProperty("_occupancyText").objectReferenceValue = occupancyText;
            hudSo.FindProperty("_doorsStateText").objectReferenceValue = doorsStateText;
            hudSo.FindProperty("_nextStopText").objectReferenceValue = null;
            hudSo.FindProperty("_stressBarFill").objectReferenceValue = stressBarFill;
            hudSo.FindProperty("_stressText").objectReferenceValue = stressText;
            hudSo.FindProperty("_hornStatusText").objectReferenceValue = hornStatusText;
            hudSo.FindProperty("_speedValueText").objectReferenceValue = speedValueText;
            hudSo.FindProperty("_speedUnitText").objectReferenceValue = speedUnitText;
            hudSo.FindProperty("_gearText").objectReferenceValue = gearText;
            hudSo.FindProperty("_speedArcFill").objectReferenceValue = speedArcFill;
            hudSo.FindProperty("_remainingClockText").objectReferenceValue = remainingClockText;
            hudSo.FindProperty("_nextStopHeaderText").objectReferenceValue = nextStopHeaderText;
            hudSo.FindProperty("_nextStopLedDisplay").objectReferenceValue = nextStopLedDisplay;
            hudSo.FindProperty("_doorIndicatorLight").objectReferenceValue = doorIndicatorLight;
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

        private static void BuildStressAndHornPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out Image stressBarFill,
            out TextMeshProUGUI stressText,
            out TextMeshProUGUI hornStatusText)
        {
            GameObject panel = CreateThemedPanel(
                parent,
                "Panel_StressAndHorn",
                theme,
                PanelVariant.Panel,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -22f),
                new Vector2(360f, 104f));

            stressText = CreateThemedLabel(
                panel.transform,
                "Text_Stress",
                "Estrés: 0 %",
                theme,
                TextRole.Label,
                LabelTone.OnDark,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -12f),
                new Vector2(328f, 28f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject barBgGo = CreateUiObject("StressBar_Background", panel.transform);
            RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0f, 1f);
            barBgRt.anchorMax = new Vector2(0f, 1f);
            barBgRt.pivot = new Vector2(0f, 1f);
            barBgRt.anchoredPosition = new Vector2(16f, -46f);
            barBgRt.sizeDelta = new Vector2(328f, 12f);

            Image barBgImg = barBgGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                barBgImg,
                theme.LedHousingSkin != null ? theme.LedHousingSkin : theme.PanelSkin,
                Color.Lerp(theme.ProgressTrackBackground, theme.BorderGranite, 0.45f),
                theme.LedHousingSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            barBgImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(barBgGo, theme.BorderGranite, 1f);

            GameObject barFillGo = CreateUiObject("StressBar_Fill", barBgGo.transform);
            RectTransform barFillRt = barFillGo.GetComponent<RectTransform>();
            barFillRt.anchorMin = Vector2.zero;
            barFillRt.anchorMax = Vector2.one;
            barFillRt.offsetMin = new Vector2(1f, 1f);
            barFillRt.offsetMax = new Vector2(-1f, -1f);

            stressBarFill = barFillGo.AddComponent<Image>();
            stressBarFill.sprite = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            stressBarFill.color = theme.StressZoneGreen;
            stressBarFill.type = Image.Type.Filled;
            stressBarFill.fillMethod = Image.FillMethod.Horizontal;
            stressBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            stressBarFill.fillAmount = 0f;
            stressBarFill.raycastTarget = false;

            hornStatusText = CreateThemedLabel(
                panel.transform,
                "Text_HornStatus",
                "Claxon [H]: LISTO",
                theme,
                TextRole.Body,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(16f, -66f),
                new Vector2(328f, 26f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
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

        private static void BuildPassengersAndDoorsPanel(
            Transform parent,
            CampusUiThemeAsset theme,
            out TextMeshProUGUI occupancyText,
            out Image doorIndicatorLight,
            out TextMeshProUGUI doorsStateText)
        {
            GameObject panel = CreateThemedPanel(
                parent,
                "Panel_PassengersAndDoors",
                theme,
                PanelVariant.Panel,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(24f, 22f),
                new Vector2(430f, 104f));

            occupancyText = CreateThemedLabel(
                panel.transform,
                "Text_Occupancy",
                "Pasajeros: 0 / 40",
                theme,
                TextRole.Data,
                LabelTone.OnDark,
                22f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(18f, -14f),
                new Vector2(394f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject lightGo = CreateUiObject("Img_DoorIndicatorLight", panel.transform);
            RectTransform lightRt = lightGo.GetComponent<RectTransform>();
            lightRt.anchorMin = new Vector2(0f, 0f);
            lightRt.anchorMax = new Vector2(0f, 0f);
            lightRt.pivot = new Vector2(0f, 0f);
            lightRt.anchoredPosition = new Vector2(18f, 18f);
            lightRt.sizeDelta = new Vector2(18f, 18f);

            doorIndicatorLight = lightGo.AddComponent<Image>();
            doorIndicatorLight.sprite = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            doorIndicatorLight.type = Image.Type.Simple;
            doorIndicatorLight.preserveAspect = true;
            doorIndicatorLight.color = theme.BusGreenSoft;
            doorIndicatorLight.raycastTarget = false;

            doorsStateText = CreateThemedLabel(
                panel.transform,
                "Text_DoorsState",
                "Puertas: CERRADAS",
                theme,
                TextRole.Body,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(46f, 13f),
                new Vector2(366f, 28f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);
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
            GameObject summaryPanel = CreateThemedPanel(
                canvasGo.transform,
                "Panel_ShiftSummary",
                theme,
                PanelVariant.Panel,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 640f),
                raycastTarget: true);

            TextMeshProUGUI summaryTitleText = CreateThemedLabel(
                summaryPanel.transform,
                "Text_SummaryTitle",
                "RESUMEN DE JORNADA",
                theme,
                TextRole.Title,
                LabelTone.Amber,
                30f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -36f),
                new Vector2(700f, 50f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TextMeshProUGUI passengersSummaryText = CreateThemedLabel(
                summaryPanel.transform,
                "Text_PassengersSummary",
                "Pasajeros transportados: 0 / 0 (NO ALCANZADO)\nNo transportados: 0 (En espera: 0, A bordo: 0)",
                theme,
                TextRole.Body,
                LabelTone.OnDark,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -104f),
                new Vector2(700f, 70f),
                FontStyles.Normal,
                TextWrappingModes.Normal);

            TextMeshProUGUI incidentsSummaryText = CreateThemedLabel(
                summaryPanel.transform,
                "Text_IncidentsSummary",
                "Choques: 0\nAtropellos: 0\nParadas saltadas: 0\nParadas mal posicionadas: 0\nArranques indebidos: 0\nExcesos de velocidad: 0\nTotal incidentes: 0",
                theme,
                TextRole.Body,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -192f),
                new Vector2(700f, 175f),
                FontStyles.Normal,
                TextWrappingModes.Normal);

            TextMeshProUGUI reputationSummaryText = CreateThemedLabel(
                summaryPanel.transform,
                "Text_ReputationSummary",
                "Reputación inicial: 50.0\nVariación: +0.0 pts\nReputación final: 50.0",
                theme,
                TextRole.Data,
                LabelTone.Green,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -382f),
                new Vector2(700f, 82f),
                FontStyles.Bold,
                TextWrappingModes.Normal);

            TextMeshProUGUI stressSummaryText = CreateThemedLabel(
                summaryPanel.transform,
                "Text_StressSummary",
                "Estrés final: 0.0 / 100 (Zona roja: 0.0 s)",
                theme,
                TextRole.Data,
                LabelTone.Amber,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -476f),
                new Vector2(700f, 40f),
                FontStyles.Bold,
                TextWrappingModes.Normal);

            Button summaryContinueButton = CreateThemedButton(
                summaryPanel.transform,
                "Btn_Continue",
                "Continuar / Reiniciar",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 40f),
                new Vector2(280f, 52f),
                ButtonRole.Primary,
                theme);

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
            summarySo.FindProperty("_continueButton").objectReferenceValue = summaryContinueButton;
            summarySo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            summaryPanel.SetActive(false);

            return summaryUI;
        }

        private static PauseMenuController BuildPauseMenuModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            ShiftSummaryUI summaryUI,
            CameraFollow cameraFollow)
        {
            GameObject pausePanel = CreateThemedPanel(
                canvasGo.transform,
                "Panel_PauseMenu",
                theme,
                PanelVariant.Panel,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(480f, 420f),
                raycastTarget: true);

            CreateThemedLabel(
                pausePanel.transform,
                "Text_PauseTitle",
                "JUEGO EN PAUSA",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                32f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -38f),
                new Vector2(440f, 50f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Button resumeButton = CreateThemedButton(
                pausePanel.transform,
                "Btn_Resume",
                "Reanudar",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 52f),
                new Vector2(280f, 52f),
                ButtonRole.Primary,
                theme);

            Button restartButton = CreateThemedButton(
                pausePanel.transform,
                "Btn_Restart",
                "Reiniciar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f),
                new Vector2(280f, 52f),
                ButtonRole.Secondary,
                theme);

            Button abandonButton = CreateThemedButton(
                pausePanel.transform,
                "Btn_Abandon",
                "Abandonar Turno",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -88f),
                new Vector2(280f, 52f),
                ButtonRole.Danger,
                theme);

            CreateThemedLabel(
                pausePanel.transform,
                "Text_PauseHint",
                "Pulsa Escape o P para alternar la pausa",
                theme,
                TextRole.Body,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(440f, 34f),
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
            CampusUiThemeAsset theme)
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
            themedButton.Configure(theme, role, labelTmp, null);

            return btn;
        }

        /// <summary>
        /// Abre CaceresCampusScene y captura el HUD en 1920x1080 y 1280x720 en _Capturas/.
        /// </summary>
        public static string CaptureCaceresHudScreenshots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusScene.unity", OpenSceneMode.Single);
            Canvas.ForceUpdateCanvases();
            EditorCaptureUtility.CaptureGameView("_Capturas/Fase3_HUD_Caceres_1080.png", 1920, 1080);
            EditorCaptureUtility.CaptureGameView("_Capturas/Fase3_HUD_Caceres_720.png", 1280, 720);
            return "Capturadas: _Capturas/Fase3_HUD_Caceres_1080.png y _Capturas/Fase3_HUD_Caceres_720.png";
        }
    }
}
