using System;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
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
                out LedDotMatrixDisplay nextStopLedDisplay,
                out Image nextStopBorderImage,
                out TextMeshProUGUI stopRequestedPilotText);

            // 2. Superior derecha: Reloj analógico de jornada + etiqueta discreta de franja horaria
            AnalogShiftClockWidget analogShiftClock = BuildShiftClockPanel(
                canvasGo.transform,
                theme);
            TextMeshProUGUI clockScheduleRangeText = BuildClockScheduleTagPanel(
                canvasGo.transform,
                theme);

            // 3. Inferior izquierda (arco alrededor del minimapa): Estrés, Pasajeros, Puertas, Claxon y Limitador
            Sprite circleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleFile);
            Sprite ringSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleRingFile);
            Sprite doorsClosedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsClosedFile);
            Sprite doorsOpenSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsOpenFile);
            Sprite faceHappySprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceHappyFile);
            Sprite faceNeutralSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceNeutralFile);
            Sprite faceStressedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceStressedFile);
            Sprite passengerSprite = HudIconGenerator.LoadIcon(HudIconGenerator.PassengerFile);
            Sprite hornSprite = HudIconGenerator.LoadIcon(HudIconGenerator.HornFile);
            Sprite speedLimiterSprite = HudIconGenerator.LoadIcon(HudIconGenerator.SpeedLimiterFile);

            BuildCircularStatusIndicatorsPanel(
                canvasGo.transform,
                theme,
                circleSprite,
                ringSprite,
                doorsClosedSprite,
                faceHappySprite,
                passengerSprite,
                hornSprite,
                speedLimiterSprite,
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
                out GameObject hornKeyBadge,
                out Image speedLimiterBg,
                out Image speedLimiterAlertRing,
                out TextMeshProUGUI speedLimiterValueText);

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
            hudSo.FindProperty("_clockText").objectReferenceValue = null;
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
            hudSo.FindProperty("_remainingClockText").objectReferenceValue = null;
            hudSo.FindProperty("_analogShiftClock").objectReferenceValue = analogShiftClock;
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
            hudSo.FindProperty("_speedLimiterBgImage").objectReferenceValue = speedLimiterBg;
            hudSo.FindProperty("_speedLimiterAlertRingImage").objectReferenceValue = speedLimiterAlertRing;
            hudSo.FindProperty("_speedLimiterValueText").objectReferenceValue = speedLimiterValueText;
            hudSo.FindProperty("_nextStopBorderImage").objectReferenceValue = nextStopBorderImage;
            hudSo.FindProperty("_stopRequestedPilotText").objectReferenceValue = stopRequestedPilotText;
            hudSo.FindProperty("_clockScheduleRangeText").objectReferenceValue = clockScheduleRangeText;
            hudSo.FindProperty("_repositionPromptGroup").objectReferenceValue = repositionPromptGroup;
            hudSo.FindProperty("_repositionPromptText").objectReferenceValue = repositionPromptText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // 5c. Superior izquierda: Panel flotante de información de turno (Pasajeros, Paradas restantes, Índice de reputación)
            EnsureShiftInfoPanelInHud(canvasGo.transform, theme);
            EnsureGamepadHudPromptsInHud(canvasGo.transform, theme);

            // 6. Modal Resumen de Jornada
            ShiftSummaryUI summaryUI = BuildShiftSummaryModal(
                canvasGo,
                theme,
                sessionController,
                cameraFollow);

            // 7. Modal de Ayuda
            HelpPanelController helpController = BuildHelpModal(
                canvasGo,
                theme);

            // 8. Modal Pausa
            PauseMenuController pauseController = BuildPauseMenuModal(
                canvasGo,
                theme,
                sessionController,
                summaryUI,
                cameraFollow,
                helpController);

            // 9. Overlay de conteo regresivo 3-2-1-¡YA! al inicio de jornada
            BusInputReader busInputReader = busController != null
                ? busController.GetComponent<BusInputReader>()
                : null;
            if (busInputReader == null)
            {
                busInputReader = UnityEngine.Object.FindAnyObjectByType<BusInputReader>();
            }

            StartShiftPromptUI promptUI = BuildStartCountdownOverlay(
                canvasGo,
                theme,
                sessionController,
                cameraFollow,
                helpController,
                busInputReader);

            SerializedObject pausePromptLinkSo = new SerializedObject(pauseController);
            pausePromptLinkSo.FindProperty("_startPromptUI").objectReferenceValue = promptUI;
            pausePromptLinkSo.ApplyModifiedPropertiesWithoutUndo();

            return canvas;
        }

        /// <summary>
        /// Crea o reconstruye <c>Panel_ShiftInfo</c> en la esquina superior izquierda de <paramref name="hudRoot"/>,
        /// lo posiciona antes de los modales y lo conecta con <see cref="DrivingHUDController"/>.
        /// </summary>
        public static GameObject EnsureShiftInfoPanelInHud(Transform hudRoot, CampusUiThemeAsset theme)
        {
            if (hudRoot == null)
            {
                return null;
            }

            CampusUiThemeAsset resolved = theme != null ? theme : LoadOrCreateThemeAsset();
            HudIconGenerator.EnsureIconsGenerated(forceRegenerate: false);

            for (int i = hudRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = hudRoot.GetChild(i);
                if (child != null && child.name == "Panel_ShiftInfo")
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            GameObject panelGo = CreateUiObject("Panel_ShiftInfo", hudRoot);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(30f, -40f);
            panelRt.sizeDelta = new Vector2(320f, 104f);

            Canvas panelCanvas = panelGo.AddComponent<Canvas>();
            panelCanvas.overrideSorting = false;

            int firstModalIndex = FindFirstModalSiblingIndex(hudRoot);
            if (firstModalIndex >= 0)
            {
                panelGo.transform.SetSiblingIndex(firstModalIndex);
            }

            Color shadowColor = new Color(0f, 0f, 0f, 0.72f);

            TextMeshProUGUI passengersText = CreateShiftInfoLabel(
                panelGo.transform,
                "Text_InfoPassengers",
                "Pasajeros: 0 / 0",
                resolved,
                TextRole.Title,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0f),
                new Vector2(320f, 34f),
                26f,
                FontStyles.Bold,
                shadowColor);

            TextMeshProUGUI remainingStopsText = CreateShiftInfoLabel(
                panelGo.transform,
                "Text_InfoRemainingStops",
                "Paradas restantes: 22",
                resolved,
                TextRole.Body,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, -34f),
                new Vector2(320f, 28f),
                19f,
                FontStyles.Normal,
                shadowColor);

            GameObject reputationRowGo = CreateUiObject("Row_InfoReputation", panelGo.transform);
            RectTransform reputationRowRt = reputationRowGo.GetComponent<RectTransform>();
            reputationRowRt.anchorMin = new Vector2(0f, 1f);
            reputationRowRt.anchorMax = new Vector2(0f, 1f);
            reputationRowRt.pivot = new Vector2(0f, 1f);
            reputationRowRt.anchoredPosition = new Vector2(0f, -64f);
            reputationRowRt.sizeDelta = new Vector2(320f, 34f);

            GameObject trendIconGo = CreateUiObject("Icon_InfoReputationTrend", reputationRowGo.transform);
            RectTransform trendRt = trendIconGo.GetComponent<RectTransform>();
            trendRt.anchorMin = new Vector2(0f, 0.5f);
            trendRt.anchorMax = new Vector2(0f, 0.5f);
            trendRt.pivot = new Vector2(0.5f, 0.5f);
            trendRt.anchoredPosition = new Vector2(6.5f, 0f);
            trendRt.sizeDelta = new Vector2(13f, 13f);

            Image trendIcon = trendIconGo.AddComponent<Image>();
            trendIcon.sprite = HudIconGenerator.LoadIcon(HudIconGenerator.TrendTriangleFile);
            trendIcon.color = Color.white;
            trendIcon.enabled = true;
            trendIcon.preserveAspect = true;
            trendIcon.raycastTarget = false;
            ApplyUiShadow(trendIconGo, shadowColor, new Vector2(1.5f, -1.5f));

            TextMeshProUGUI reputationIndexText = CreateShiftInfoLabel(
                reputationRowGo.transform,
                "Text_InfoReputationIndex",
                "Índice de reputación: 0.0",
                resolved,
                TextRole.Body,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(22f, 0f),
                new Vector2(298f, 34f),
                19f,
                FontStyles.Normal,
                shadowColor);

            DrivingHUDController hudController = hudRoot.GetComponent<DrivingHUDController>();
            if (hudController != null)
            {
                SerializedObject hudSo = new SerializedObject(hudController);
                hudSo.FindProperty("_shiftInfoPanel").objectReferenceValue = panelGo;
                hudSo.FindProperty("_infoPassengersValueText").objectReferenceValue = passengersText;
                hudSo.FindProperty("_infoRemainingStopsValueText").objectReferenceValue = remainingStopsText;
                hudSo.FindProperty("_infoReputationIndexValueText").objectReferenceValue = reputationIndexText;
                hudSo.FindProperty("_infoReputationTrendIcon").objectReferenceValue = trendIcon;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hudController);
            }

            EditorUtility.SetDirty(panelGo);
            return panelGo;
        }

        private static int FindFirstModalSiblingIndex(Transform hudRoot)
        {
            for (int i = 0; i < hudRoot.childCount; i++)
            {
                string childName = hudRoot.GetChild(i).name;
                if (childName == "Panel_PauseMenu" ||
                    childName == "Panel_HelpModal" ||
                    childName == "Panel_ShiftSummary" ||
                    childName == "Panel_Countdown" ||
                    childName == "Panel_StartCountdown")
                {
                    return i;
                }
            }

            return -1;
        }

        private static TextMeshProUGUI CreateShiftInfoLabel(
            Transform parent,
            string name,
            string initialText,
            CampusUiThemeAsset theme,
            TextRole role,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float fontSize,
            FontStyles fontStyle,
            Color shadowColor)
        {
            TextMeshProUGUI tmp = CreateThemedLabel(
                parent,
                name,
                initialText,
                theme,
                role,
                LabelTone.OnDark,
                fontSize,
                TextAlignmentOptions.MidlineLeft,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta,
                fontStyle,
                TextWrappingModes.NoWrap);

            tmp.color = theme.TextOnDark;
            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.extraPadding = true;
            tmp.margin = new Vector4(2f, 2f, 0f, 2f);

            ApplyUiShadow(tmp.gameObject, shadowColor, new Vector2(2f, -2f));
            return tmp;
        }

        private static void ApplyUiShadow(GameObject target, Color color, Vector2 distance)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
            shadow.useGraphicAlpha = true;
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

            Canvas panelCanvas = panelGo.AddComponent<Canvas>();
            panelCanvas.overrideSorting = false;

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

            HudIconGenerator.EnsureIconsGenerated();
            Sprite dpadUpSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadDpadUpFile);
            CreateOrReplaceRepositionGamepadContainer(panelGo.transform, theme, dpadUpSprite);

            panelGo.SetActive(false);
        }

        private static GameObject CreateOrReplaceRepositionGamepadContainer(
            Transform panelTransform,
            CampusUiThemeAsset theme,
            Sprite dpadUpSprite)
        {
            RemoveExistingChildrenByName(panelTransform, "Container_RepositionGamepad");

            GameObject containerGo = CreateUiObject("Container_RepositionGamepad", panelTransform);
            RectTransform containerRt = containerGo.GetComponent<RectTransform>();
            containerRt.anchorMin = new Vector2(0.5f, 0.5f);
            containerRt.anchorMax = new Vector2(0.5f, 0.5f);
            containerRt.pivot = new Vector2(0.5f, 0.5f);
            containerRt.anchoredPosition = Vector2.zero;
            containerRt.sizeDelta = Vector2.zero;

            HorizontalLayoutGroup layout = containerGo.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 18f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter containerFitter = containerGo.AddComponent<ContentSizeFitter>();
            containerFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            containerFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateRepositionGamepadLabel(containerGo.transform, "Text_RepositionGamepadPrefix", "PULSA", theme);

            GameObject iconGo = CreateUiObject("Icon_RepositionGamepadDpadUp", containerGo.transform);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            iconRt.sizeDelta = new Vector2(64f, 64f);

            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = dpadUpSprite;
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            ApplyUiShadow(iconGo, new Color(0f, 0f, 0f, 0.72f), new Vector2(2f, -2f));

            CreateRepositionGamepadLabel(containerGo.transform, "Text_RepositionGamepadSuffix", "PARA RECOLOCAR EL AUTOBÚS", theme);

            containerGo.SetActive(false);
            return containerGo;
        }

        private static TextMeshProUGUI CreateRepositionGamepadLabel(
            Transform parent,
            string objectName,
            string text,
            CampusUiThemeAsset theme)
        {
            TextMeshProUGUI label = CreateThemedLabel(
                parent,
                objectName,
                text,
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                56f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            ContentSizeFitter fitter = label.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Outline outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(18, 17, 15, 255);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.useGraphicAlpha = true;

            return label;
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
            out LedDotMatrixDisplay nextStopLedDisplay,
            out Image nextStopBorderImage,
            out TextMeshProUGUI stopRequestedPilotText)
        {
            GameObject panel = CreateUiObject("Panel_NextStopLed", parent);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -22f);
            rt.sizeDelta = new Vector2(1060f, 134f);

            Image housingImg = panel.AddComponent<Image>();
            housingImg.raycastTarget = false;

            GameObject borderGo = CreateUiObject("Img_NextStopBorder", panel.transform);
            RectTransform borderRt = borderGo.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;
            nextStopBorderImage = borderGo.AddComponent<Image>();
            nextStopBorderImage.color = theme.BorderGranite;
            nextStopBorderImage.raycastTarget = false;

            GameObject innerBgGo = CreateUiObject("Img_NextStopInnerBg", panel.transform);
            RectTransform innerBgRt = innerBgGo.GetComponent<RectTransform>();
            innerBgRt.anchorMin = Vector2.zero;
            innerBgRt.anchorMax = Vector2.one;
            innerBgRt.offsetMin = new Vector2(3.5f, 3.5f);
            innerBgRt.offsetMax = new Vector2(-3.5f, -3.5f);
            Image innerBgImg = innerBgGo.AddComponent<Image>();
            innerBgImg.color = theme.LedHousingDark;
            innerBgImg.raycastTarget = false;

            GameObject dotGridGo = CreateUiObject("DotGridOverlay", panel.transform);
            RectTransform dotGridRt = dotGridGo.GetComponent<RectTransform>();
            dotGridRt.anchorMin = Vector2.zero;
            dotGridRt.anchorMax = Vector2.one;
            dotGridRt.offsetMin = new Vector2(3.5f, 3.5f);
            dotGridRt.offsetMax = new Vector2(-3.5f, -3.5f);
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
                new Vector2(1020f, 24f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            GameObject ledTextGo = CreateUiObject("Text_NextStopLed", panel.transform);
            RectTransform ledTextRt = ledTextGo.GetComponent<RectTransform>();
            ledTextRt.anchorMin = new Vector2(0.5f, 1f);
            ledTextRt.anchorMax = new Vector2(0.5f, 1f);
            ledTextRt.pivot = new Vector2(0.5f, 1f);
            ledTextRt.anchoredPosition = new Vector2(0f, -38f);
            ledTextRt.sizeDelta = new Vector2(1020f, 54f);

            TextMeshProUGUI ledTmp = ledTextGo.AddComponent<TextMeshProUGUI>();
            ledTmp.alignment = TextAlignmentOptions.Center;
            ledTmp.textWrappingMode = TextWrappingModes.NoWrap;
            ledTmp.overflowMode = TextOverflowModes.Overflow;
            ledTmp.raycastTarget = false;

            stopRequestedPilotText = CreateThemedLabel(
                panel.transform,
                "Text_StopRequestedPilot",
                "PARADA SOLICITADA",
                theme,
                TextRole.Label,
                LabelTone.MutedOnDark,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 8f),
                new Vector2(1020f, 26f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            stopRequestedPilotText.color = new Color(0.38f, 0.36f, 0.34f, 0.35f);
            stopRequestedPilotText.raycastTarget = false;

            nextStopLedDisplay = panel.AddComponent<LedDotMatrixDisplay>();
            nextStopLedDisplay.ConfigureReferences(theme, ledTmp, null, dotGridImg, 36f);
            nextStopLedDisplay.SetDisplayText("LC-01 CÁNOVAS");
            CampusUiTheme.ApplyHardShadow(panel, theme.HardShadowColor, theme.HardShadowOffset);
        }

        private static TextMeshProUGUI BuildClockScheduleTagPanel(
            Transform parent,
            CampusUiThemeAsset theme)
        {
            GameObject tagPanel = CreateUiObject("Panel_ClockScheduleTag", parent);
            RectTransform rt = tagPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(-130f, -238f);
            rt.sizeDelta = new Vector2(156f, 28f);

            Image pillImg = tagPanel.AddComponent<Image>();
            Sprite pillSkin = theme.PanelSkin != null ? theme.PanelSkin : theme.CardSkin;
            CampusUiTheme.ApplyImageSkin(
                pillImg,
                pillSkin,
                theme.LedHousingDark,
                pillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            pillImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(tagPanel, theme.BorderGranite, 1.5f);

            TextMeshProUGUI rangeText = CreateThemedLabel(
                tagPanel.transform,
                "Text_ClockScheduleRange",
                "09:00 - 12:00",
                theme,
                TextRole.Label,
                LabelTone.OnDark,
                18f,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            rangeText.overflowMode = TextOverflowModes.Overflow;
            rangeText.raycastTarget = false;
            return rangeText;
        }

        public static AnalogShiftClockWidget BuildShiftClockPanel(
            Transform parent,
            CampusUiThemeAsset theme)
        {
            theme = CampusUiThemeAsset.Resolve(theme);
            HudIconGenerator.EnsureIconsGenerated();

            Sprite dialSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockDialFile);
            Sprite ticksSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockTicksFile);
            Sprite bezelSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockBezelFile);
            Sprite sectorSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockSectorFile);
            Sprite markerLineSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockMarkerLineFile);
            Sprite hourHandSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockHourHandFile);
            Sprite minuteHandSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockMinuteHandFile);
            Sprite pivotSprite = HudIconGenerator.LoadIcon(HudIconGenerator.ClockPivotFile);

            GameObject panelGo = CreateUiObject("Panel_ShiftClock", parent);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 1f);
            panelRt.anchorMax = new Vector2(1f, 1f);
            panelRt.pivot = new Vector2(1f, 1f);
            panelRt.anchoredPosition = new Vector2(-24f, -20f);
            panelRt.sizeDelta = new Vector2(212f, 212f);

            Canvas panelCanvas = panelGo.AddComponent<Canvas>();
            panelCanvas.overrideSorting = false;

            GameObject animRootGo = CreateUiObject("Clock_AnimRoot", panelGo.transform);
            RectTransform animRootRt = animRootGo.GetComponent<RectTransform>();
            animRootRt.anchorMin = Vector2.zero;
            animRootRt.anchorMax = Vector2.one;
            animRootRt.pivot = new Vector2(0.5f, 0.5f);
            animRootRt.offsetMin = Vector2.zero;
            animRootRt.offsetMax = Vector2.zero;

            // 1) Shadow_Clock
            Image shadowImg = CreateFullStretchClockLayer(
                animRootRt,
                "Shadow_Clock",
                dialSprite,
                theme.HardShadowColor,
                theme.HardShadowOffset);

            // 2) Img_ClockDialBg
            Image dialBgImg = CreateFullStretchClockLayer(
                animRootRt,
                "Img_ClockDialBg",
                dialSprite,
                theme.SurfaceBase,
                Vector2.zero);

            // 3) Img_ShiftRemainingSector (verde, cubre toda la jornada debajo del rojo)
            Image remainingSectorImg = CreateFullStretchClockLayer(
                animRootRt,
                "Img_ShiftRemainingSector",
                sectorSprite,
                theme.BusGreen,
                Vector2.zero);
            remainingSectorImg.type = Image.Type.Filled;
            remainingSectorImg.fillMethod = Image.FillMethod.Radial360;
            remainingSectorImg.fillOrigin = (int)Image.Origin360.Top;
            remainingSectorImg.fillClockwise = true;
            remainingSectorImg.fillAmount = 0.25f;

            // 4) Img_ShiftElapsedSector (rojo, cubre el tiempo transcurrido encima del verde)
            Image elapsedSectorImg = CreateFullStretchClockLayer(
                animRootRt,
                "Img_ShiftElapsedSector",
                sectorSprite,
                theme.AlertRed,
                Vector2.zero);
            elapsedSectorImg.type = Image.Type.Filled;
            elapsedSectorImg.fillMethod = Image.FillMethod.Radial360;
            elapsedSectorImg.fillOrigin = (int)Image.Origin360.Top;
            elapsedSectorImg.fillClockwise = true;
            elapsedSectorImg.fillAmount = 0f;

            // 5) Img_ClockTicks
            Image ticksImg = CreateFullStretchClockLayer(
                animRootRt,
                "Img_ClockTicks",
                ticksSprite,
                theme.TextOnDark,
                Vector2.zero);

            // 6) Text_Cardinal_12, Text_Cardinal_3, Text_Cardinal_6, Text_Cardinal_9
            CreateClockCardinalLabel(animRootRt, "Text_Cardinal_12", "12", theme, new Vector2(0f, 62f));
            CreateClockCardinalLabel(animRootRt, "Text_Cardinal_3", "3", theme, new Vector2(62f, 0f));
            CreateClockCardinalLabel(animRootRt, "Text_Cardinal_6", "6", theme, new Vector2(0f, -62f));
            CreateClockCardinalLabel(animRootRt, "Text_Cardinal_9", "9", theme, new Vector2(-62f, 0f));

            // 7) Img_ClockBezel
            Image bezelImg = CreateFullStretchClockLayer(
                animRootRt,
                "Img_ClockBezel",
                bezelSprite,
                theme.LedHousingDark,
                Vector2.zero);

            // 8) Marker_ShiftStart, Marker_ShiftEnd (por encima del bisel)
            Image startMarkerImg = CreateFullStretchClockLayer(
                animRootRt,
                "Marker_ShiftStart",
                markerLineSprite,
                theme.SignalAmber,
                Vector2.zero);
            Image endMarkerImg = CreateFullStretchClockLayer(
                animRootRt,
                "Marker_ShiftEnd",
                markerLineSprite,
                theme.SignalAmber,
                Vector2.zero);

            // 9) Hand_ShiftHour
            Image hourHandImg = CreateFullStretchClockLayer(
                animRootRt,
                "Hand_ShiftHour",
                hourHandSprite,
                theme.TextMutedOnDark,
                Vector2.zero);

            // 10) Hand_ShiftMinute
            Image minuteHandImg = CreateFullStretchClockLayer(
                animRootRt,
                "Hand_ShiftMinute",
                minuteHandSprite,
                theme.TextMutedOnDark,
                Vector2.zero);

            // 11) Img_ClockPivot (anillo central hueco de 20x20 px)
            GameObject pivotGo = CreateUiObject("Img_ClockPivot", animRootRt);
            RectTransform pivotRt = pivotGo.GetComponent<RectTransform>();
            pivotRt.anchorMin = new Vector2(0.5f, 0.5f);
            pivotRt.anchorMax = new Vector2(0.5f, 0.5f);
            pivotRt.pivot = new Vector2(0.5f, 0.5f);
            pivotRt.anchoredPosition = Vector2.zero;
            pivotRt.sizeDelta = new Vector2(20f, 20f);
            Image pivotImg = pivotGo.AddComponent<Image>();
            pivotImg.sprite = pivotSprite;
            pivotImg.color = theme.TextMutedOnDark;
            pivotImg.raycastTarget = false;

            AnalogShiftClockWidget widget = panelGo.AddComponent<AnalogShiftClockWidget>();
            widget.ConfigureReferences(
                theme,
                dialBgImg,
                remainingSectorImg,
                elapsedSectorImg,
                ticksImg,
                bezelImg,
                startMarkerImg.rectTransform,
                endMarkerImg.rectTransform,
                hourHandImg.rectTransform,
                pivotImg,
                minuteHandImg.rectTransform,
                animRootRt);

            widget.ApplySnapshot(AnalogClockCalculator.EvaluateFallback(ShiftSchedule.FromTuning(ShiftTuning.Default)));
            return widget;
        }

        private static Image CreateFullStretchClockLayer(
            Transform parent,
            string name,
            Sprite sprite,
            Color color,
            Vector2 offset)
        {
            GameObject layerGo = CreateUiObject(name, parent);
            RectTransform rt = layerGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offset;
            rt.offsetMax = offset;

            Image img = layerGo.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static void CreateClockCardinalLabel(
            Transform parent,
            string name,
            string text,
            CampusUiThemeAsset theme,
            Vector2 anchoredPosition)
        {
            TextMeshProUGUI label = CreateThemedLabel(
                parent,
                name,
                text,
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                22f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                anchoredPosition,
                new Vector2(32f, 26f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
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
            Sprite speedLimiterSprite,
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
            out GameObject hornKeyBadge,
            out Image speedLimiterBg,
            out Image speedLimiterAlertRing,
            out TextMeshProUGUI speedLimiterValueText)
        {
            panelStatusIndicators = CreateUiObject("Panel_StatusIndicators", parent);
            Canvas statusSubCanvas = panelStatusIndicators.AddComponent<Canvas>();
            statusSubCanvas.overrideSorting = false;
            statusSubCanvas.pixelPerfect = false;
            RectTransform panelRt = panelStatusIndicators.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.zero;
            panelRt.pivot = Vector2.zero;
            panelRt.anchoredPosition = new Vector2(24f, 296f);
            panelRt.sizeDelta = new Vector2(344f, 84f);

            const float circleSize = 76f;
            const float yPos = 4f;

            // 1. Indicador de Estrés (X = 0)
            GameObject stressGo = CreateUiObject("Indicator_Stress", panelStatusIndicators.transform);
            RectTransform stressRt = stressGo.GetComponent<RectTransform>();
            stressRt.anchorMin = Vector2.zero;
            stressRt.anchorMax = Vector2.zero;
            stressRt.pivot = Vector2.zero;
            stressRt.anchoredPosition = new Vector2(0f, yPos);
            stressRt.sizeDelta = new Vector2(circleSize, circleSize);
            CreateStressIndicatorVisual(
                stressGo.transform,
                theme,
                circleSprite,
                ringSprite,
                faceHappySprite,
                out stressCircleBg,
                out stressRingFill,
                out stressFaceIcon);

            // 2. Indicador de Pasajeros (X = 88)
            GameObject passengersGo = CreateUiObject("Indicator_Passengers", panelStatusIndicators.transform);
            RectTransform passengersRt = passengersGo.GetComponent<RectTransform>();
            passengersRt.anchorMin = Vector2.zero;
            passengersRt.anchorMax = Vector2.zero;
            passengersRt.pivot = Vector2.zero;
            passengersRt.anchoredPosition = new Vector2(88f, yPos);
            passengersRt.sizeDelta = new Vector2(circleSize, circleSize);
            CreatePassengersIndicatorVisual(
                passengersGo.transform,
                theme,
                circleSprite,
                ringSprite,
                passengerSprite,
                out passengersCircleBg,
                out passengersAlertRing,
                out passengersSilhouetteIcon,
                out passengersCircleText);

            // 3. Indicador de Puertas (X = 176)
            GameObject doorsGo = CreateUiObject("Indicator_Doors", panelStatusIndicators.transform);
            RectTransform doorsRt = doorsGo.GetComponent<RectTransform>();
            doorsRt.anchorMin = Vector2.zero;
            doorsRt.anchorMax = Vector2.zero;
            doorsRt.pivot = Vector2.zero;
            doorsRt.anchoredPosition = new Vector2(176f, yPos);
            doorsRt.sizeDelta = new Vector2(circleSize, circleSize);
            CreateDoorsIndicatorVisual(
                doorsGo.transform,
                theme,
                circleSprite,
                ringSprite,
                doorsClosedSprite,
                includeKeyBadge: true,
                out doorsCircleBg,
                out doorsAlertRing,
                out doorsStateIcon);

            // 4. Indicador de Claxon (centro pantalla: 322, 322 => local: 260, -12)
            GameObject hornGo = CreateUiObject("Indicator_Horn", panelStatusIndicators.transform);
            RectTransform hornRt = hornGo.GetComponent<RectTransform>();
            hornRt.anchorMin = Vector2.zero;
            hornRt.anchorMax = Vector2.zero;
            hornRt.pivot = Vector2.zero;
            hornRt.anchoredPosition = new Vector2(260f, -12f);
            hornRt.sizeDelta = new Vector2(circleSize, circleSize);
            CreateHornIndicatorVisual(
                hornGo.transform,
                theme,
                circleSprite,
                ringSprite,
                hornSprite,
                includeKeyBadge: true,
                out hornCircleBg,
                out hornContourFill,
                out hornIcon,
                out hornKeyBadge);

            // 5. Indicador de Limitador de Velocidad (centro pantalla: 338, 238 => local: 276, -96)
            GameObject limiterGo = CreateUiObject("Indicator_SpeedLimiter", panelStatusIndicators.transform);
            RectTransform limiterRt = limiterGo.GetComponent<RectTransform>();
            limiterRt.anchorMin = Vector2.zero;
            limiterRt.anchorMax = Vector2.zero;
            limiterRt.pivot = Vector2.zero;
            limiterRt.anchoredPosition = new Vector2(276f, -96f);
            limiterRt.sizeDelta = new Vector2(circleSize, circleSize);
            CreateSpeedLimiterIndicatorVisual(
                limiterGo.transform,
                theme,
                circleSprite,
                ringSprite,
                speedLimiterSprite,
                includeKeyBadge: true,
                out speedLimiterBg,
                out speedLimiterAlertRing,
                out speedLimiterValueText);
        }

        private static void CreateStressIndicatorVisual(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite faceSprite,
            out Image circleBg,
            out Image ringFill,
            out Image faceIcon)
        {
            Vector2 innerCircleInset = new Vector2(-6f, -6f);
            CreateCircleImage("Shadow_Stress", parent, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_StressRingTrack", parent, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            GameObject ringFillGo = CreateUiObject("Img_StressRingFill", parent);
            StretchFill(ringFillGo.GetComponent<RectTransform>());
            ringFill = ringFillGo.AddComponent<Image>();
            ringFill.sprite = ringSprite;
            ringFill.color = theme.TextOnDark;
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.fillAmount = 0f;
            ringFill.preserveAspect = true;
            ringFill.raycastTarget = false;

            circleBg = CreateCircleImage("Img_StressCircleBg", parent, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject faceGo = CreateUiObject("Icon_StressFace", parent);
            RectTransform faceRt = faceGo.GetComponent<RectTransform>();
            faceRt.anchorMin = new Vector2(0.5f, 0.5f);
            faceRt.anchorMax = new Vector2(0.5f, 0.5f);
            faceRt.pivot = new Vector2(0.5f, 0.5f);
            faceRt.anchoredPosition = Vector2.zero;
            faceRt.sizeDelta = new Vector2(40f, 40f);
            faceIcon = faceGo.AddComponent<Image>();
            faceIcon.sprite = faceSprite;
            faceIcon.color = theme.TextOnDark;
            faceIcon.preserveAspect = true;
            faceIcon.raycastTarget = false;
        }

        private static void CreatePassengersIndicatorVisual(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite passengerSprite,
            out Image circleBg,
            out Image alertRing,
            out Image silhouetteIcon,
            out TextMeshProUGUI valueText)
        {
            Vector2 innerCircleInset = new Vector2(-6f, -6f);
            CreateCircleImage("Shadow_Passengers", parent, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_PassengersBorder", parent, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            alertRing = CreateCircleImage("Img_PassengersAlertRing", parent, ringSprite, theme.SignalAmber, Vector2.zero, Vector2.zero);
            alertRing.enabled = false;

            circleBg = CreateCircleImage("Img_PassengersCircleBg", parent, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject paxIconGo = CreateUiObject("Icon_PassengerSilhouette", parent);
            RectTransform paxIconRt = paxIconGo.GetComponent<RectTransform>();
            paxIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            paxIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            paxIconRt.pivot = new Vector2(0.5f, 0.5f);
            paxIconRt.anchoredPosition = new Vector2(0f, 12f);
            paxIconRt.sizeDelta = new Vector2(28f, 28f);
            silhouetteIcon = paxIconGo.AddComponent<Image>();
            silhouetteIcon.sprite = passengerSprite;
            silhouetteIcon.color = theme.TextOnDark;
            silhouetteIcon.preserveAspect = true;
            silhouetteIcon.raycastTarget = false;

            valueText = CreateThemedLabel(
                parent,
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
            valueText.overflowMode = TextOverflowModes.Overflow;
        }

        private static void CreateDoorsIndicatorVisual(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite doorsSprite,
            bool includeKeyBadge,
            out Image circleBg,
            out Image alertRing,
            out Image stateIcon)
        {
            Vector2 innerCircleInset = new Vector2(-6f, -6f);
            CreateCircleImage("Shadow_Doors", parent, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_DoorsBorder", parent, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            alertRing = CreateCircleImage("Img_DoorsAlertRing", parent, ringSprite, theme.SignalAmber, Vector2.zero, Vector2.zero);
            alertRing.enabled = false;

            circleBg = CreateCircleImage("Img_DoorsCircleBg", parent, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject doorsIconGo = CreateUiObject("Icon_DoubleDoors", parent);
            RectTransform doorsIconRt = doorsIconGo.GetComponent<RectTransform>();
            doorsIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            doorsIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            doorsIconRt.pivot = new Vector2(0.5f, 0.5f);
            doorsIconRt.anchoredPosition = Vector2.zero;
            doorsIconRt.sizeDelta = new Vector2(36f, 36f);
            stateIcon = doorsIconGo.AddComponent<Image>();
            stateIcon.sprite = doorsSprite;
            stateIcon.color = theme.TextOnDark;
            stateIcon.preserveAspect = true;
            stateIcon.raycastTarget = false;

            if (includeKeyBadge)
            {
                CreateCircleKeyBadge(parent, "Badge_DoorsKey", "Text_DoorsKey", "E", theme);
                Sprite gamepadSquareSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadSquareFile);
                CreateCircleGamepadBadge(parent, "Badge_DoorsGamepad", circleSprite, gamepadSquareSprite, theme);
            }
        }

        private static void CreateHornIndicatorVisual(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite hornSprite,
            bool includeKeyBadge,
            out Image circleBg,
            out Image contourFill,
            out Image hornIcon,
            out GameObject keyBadge)
        {
            Vector2 innerCircleInset = new Vector2(-6f, -6f);
            CreateCircleImage("Shadow_Horn", parent, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_HornRingTrack", parent, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            GameObject hornContourGo = CreateUiObject("Img_HornContourFill", parent);
            StretchFill(hornContourGo.GetComponent<RectTransform>());
            contourFill = hornContourGo.AddComponent<Image>();
            contourFill.sprite = ringSprite;
            contourFill.color = theme.TextOnDark;
            contourFill.type = Image.Type.Filled;
            contourFill.fillMethod = Image.FillMethod.Radial360;
            contourFill.fillOrigin = (int)Image.Origin360.Top;
            contourFill.fillClockwise = true;
            contourFill.fillAmount = 0f;
            contourFill.preserveAspect = true;
            contourFill.raycastTarget = false;

            circleBg = CreateCircleImage("Img_HornCircleBg", parent, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject hornIconGo = CreateUiObject("Icon_Horn", parent);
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

            keyBadge = includeKeyBadge
                ? CreateCircleKeyBadge(parent, "Badge_HornKey", "Text_HornKey", "Q", theme)
                : null;

            if (includeKeyBadge)
            {
                Sprite gamepadTriangleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadTriangleFile);
                CreateCircleGamepadBadge(parent, "Badge_HornGamepad", circleSprite, gamepadTriangleSprite, theme);
            }
        }

        private static void CreateSpeedLimiterIndicatorVisual(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite speedLimiterSprite,
            bool includeKeyBadge,
            out Image circleBg,
            out Image alertRing,
            out TextMeshProUGUI valueText)
        {
            Vector2 innerCircleInset = new Vector2(-6f, -6f);
            CreateCircleImage("Shadow_SpeedLimiter", parent, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_SpeedLimiterBorder", parent, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);

            alertRing = CreateCircleImage("Img_SpeedLimiterAlertRing", parent, ringSprite, theme.SignalAmber, Vector2.zero, Vector2.zero);
            alertRing.enabled = false;

            circleBg = CreateCircleImage("Img_SpeedLimiterBg", parent, circleSprite, theme.BusGreenSoft, Vector2.zero, innerCircleInset);

            GameObject iconGo = CreateUiObject("Img_SpeedLimiterIcon", parent);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 2f);
            iconRt.sizeDelta = new Vector2(54f, 54f);
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = speedLimiterSprite;
            iconImg.color = theme.TextOnDark;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            valueText = CreateThemedLabel(
                parent,
                "Text_SpeedLimiterValue",
                "50",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                24f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -2f),
                new Vector2(48f, 28f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);
            valueText.enableAutoSizing = true;
            valueText.fontSizeMin = 15f;
            valueText.fontSizeMax = 24f;
            valueText.textWrappingMode = TextWrappingModes.NoWrap;
            valueText.overflowMode = TextOverflowModes.Overflow;
            valueText.raycastTarget = false;

            if (includeKeyBadge)
            {
                CreateCircleKeyBadge(parent, "Badge_Key_X", "Text_SpeedLimiterKey", "X", theme);
                Sprite gamepadCrossSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadCrossFile);
                CreateCircleGamepadBadge(parent, "Badge_SpeedLimiterGamepad", circleSprite, gamepadCrossSprite, theme);
            }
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

        private static GameObject CreateCircleGamepadBadge(
            Transform parent,
            string badgeName,
            Sprite circleSprite,
            Sprite symbolSprite,
            CampusUiThemeAsset theme)
        {
            RemoveExistingChildrenByName(parent, badgeName);

            GameObject badgeGo = CreateUiObject(badgeName, parent);
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(1f, 0f);
            badgeRt.anchorMax = new Vector2(1f, 0f);
            badgeRt.pivot = new Vector2(1f, 0f);
            badgeRt.anchoredPosition = new Vector2(5f, -4f);
            badgeRt.sizeDelta = new Vector2(28f, 28f);

            CreateCircleImage("Shadow", badgeGo.transform, circleSprite, theme.HardShadowColor, new Vector2(2f, -2f), Vector2.zero);
            CreateCircleImage("Img_Border", badgeGo.transform, circleSprite, theme.LedHousingDark, Vector2.zero, Vector2.zero);
            CreateCircleImage("Img_Fill", badgeGo.transform, circleSprite, theme.PaperSurface, Vector2.zero, new Vector2(-5f, -5f));

            GameObject symbolGo = CreateUiObject("Icon_Symbol", badgeGo.transform);
            RectTransform symbolRt = symbolGo.GetComponent<RectTransform>();
            symbolRt.anchorMin = new Vector2(0.5f, 0.5f);
            symbolRt.anchorMax = new Vector2(0.5f, 0.5f);
            symbolRt.pivot = new Vector2(0.5f, 0.5f);
            symbolRt.anchoredPosition = Vector2.zero;
            symbolRt.sizeDelta = new Vector2(15f, 15f);

            Image symbolImg = symbolGo.AddComponent<Image>();
            symbolImg.sprite = symbolSprite;
            symbolImg.color = theme.LedHousingDark;
            symbolImg.preserveAspect = true;
            symbolImg.raycastTarget = false;

            badgeGo.SetActive(false);
            return badgeGo;
        }

        private static void RemoveExistingChildrenByName(Transform parent, string childName)
        {
            if (parent == null)
            {
                return;
            }

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != null && child.name == childName)
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        /// <summary>
        /// Inyecta o actualiza de forma idempotente los prompts visuales de gamepad en un Canvas_HUD existente
        /// y serializa todas las referencias de teclado/gamepad en <see cref="DrivingHUDController"/>.
        /// </summary>
        public static void EnsureGamepadHudPromptsInHud(Transform hudRoot, CampusUiThemeAsset theme)
        {
            if (hudRoot == null)
            {
                return;
            }

            CampusUiThemeAsset resolvedTheme = theme != null ? theme : LoadOrCreateThemeAsset();
            HudIconGenerator.EnsureIconsGenerated();

            Sprite circleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleFile);
            Sprite gamepadSquareSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadSquareFile);
            Sprite gamepadTriangleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadTriangleFile);
            Sprite gamepadCrossSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadCrossFile);
            Sprite gamepadDpadUpSprite = HudIconGenerator.LoadIcon(HudIconGenerator.GamepadDpadUpFile);

            Transform statusPanel = hudRoot.Find("Panel_StatusIndicators");
            GameObject doorsKeyBadge = null;
            GameObject hornKeyBadge = null;
            GameObject speedLimiterKeyBadge = null;
            GameObject doorsGamepadBadge = null;
            GameObject hornGamepadBadge = null;
            GameObject speedLimiterGamepadBadge = null;

            if (statusPanel != null)
            {
                Transform doorsIndicator = statusPanel.Find("Indicator_Doors");
                if (doorsIndicator != null)
                {
                    doorsKeyBadge = doorsIndicator.Find("Badge_DoorsKey")?.gameObject;
                    doorsGamepadBadge = CreateCircleGamepadBadge(
                        doorsIndicator,
                        "Badge_DoorsGamepad",
                        circleSprite,
                        gamepadSquareSprite,
                        resolvedTheme);
                }

                Transform hornIndicator = statusPanel.Find("Indicator_Horn");
                if (hornIndicator != null)
                {
                    hornKeyBadge = hornIndicator.Find("Badge_HornKey")?.gameObject;
                    hornGamepadBadge = CreateCircleGamepadBadge(
                        hornIndicator,
                        "Badge_HornGamepad",
                        circleSprite,
                        gamepadTriangleSprite,
                        resolvedTheme);
                }

                Transform speedLimiterIndicator = statusPanel.Find("Indicator_SpeedLimiter");
                if (speedLimiterIndicator != null)
                {
                    speedLimiterKeyBadge = speedLimiterIndicator.Find("Badge_Key_X")?.gameObject;
                    speedLimiterGamepadBadge = CreateCircleGamepadBadge(
                        speedLimiterIndicator,
                        "Badge_SpeedLimiterGamepad",
                        circleSprite,
                        gamepadCrossSprite,
                        resolvedTheme);
                }
            }

            GameObject repositionGamepadContainer = null;
            Transform repositionPanel = hudRoot.Find("Panel_RepositionNotification");
            if (repositionPanel != null)
            {
                repositionGamepadContainer = CreateOrReplaceRepositionGamepadContainer(
                    repositionPanel,
                    resolvedTheme,
                    gamepadDpadUpSprite);
            }

            DrivingHUDController hudController = hudRoot.GetComponent<DrivingHUDController>();
            if (hudController != null)
            {
                SerializedObject hudSo = new SerializedObject(hudController);
                hudSo.FindProperty("_doorsKeyBadge").objectReferenceValue = doorsKeyBadge;
                hudSo.FindProperty("_hornKeyBadge").objectReferenceValue = hornKeyBadge;
                hudSo.FindProperty("_speedLimiterKeyBadge").objectReferenceValue = speedLimiterKeyBadge;
                hudSo.FindProperty("_doorsGamepadBadge").objectReferenceValue = doorsGamepadBadge;
                hudSo.FindProperty("_hornGamepadBadge").objectReferenceValue = hornGamepadBadge;
                hudSo.FindProperty("_speedLimiterGamepadBadge").objectReferenceValue = speedLimiterGamepadBadge;
                hudSo.FindProperty("_repositionGamepadContainer").objectReferenceValue = repositionGamepadContainer;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hudController);
            }

            EditorUtility.SetDirty(hudRoot.gameObject);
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
            Canvas speedoSubCanvas = panelGo.AddComponent<Canvas>();
            speedoSubCanvas.overrideSorting = false;
            speedoSubCanvas.pixelPerfect = false;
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
                out _,
                includeTopStripe: false);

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

        public static PauseMenuController BuildPauseMenuModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            ShiftSummaryUI summaryUI,
            CameraFollow cameraFollow,
            HelpPanelController helpController = null)
        {
            theme = theme != null ? theme : LoadOrCreateThemeAsset();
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
                new Vector2(480f, 678f),
                theme,
                out _,
                includeTopStripe: false);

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
                new Vector2(0f, -266f),
                new Vector2(416f, 64f),
                ButtonRole.Primary,
                theme,
                playIcon,
                -78f);

            Button helpButton = CreatePaperOutlineButton(
                pauseTicket.transform,
                "Btn_Help",
                "INFORMACIÓN",
                null,
                LabelTone.Amber,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -346f),
                new Vector2(416f, 62f),
                0f,
                theme);

            Button restartButton = CreatePaperOutlineButton(
                pauseTicket.transform,
                "Btn_Restart",
                "REINICIAR TURNO",
                null,
                LabelTone.OnPaper,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -424f),
                new Vector2(416f, 62f),
                0f,
                theme);

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            UiButtonHoverAnimator helpHoverAnim = helpButton.GetComponent<UiButtonHoverAnimator>()
                ?? helpButton.gameObject.AddComponent<UiButtonHoverAnimator>();
            helpHoverAnim.Configure(resolved);

            UiButtonHoverAnimator restartHoverAnim = restartButton.GetComponent<UiButtonHoverAnimator>()
                ?? restartButton.gameObject.AddComponent<UiButtonHoverAnimator>();
            restartHoverAnim.Configure(resolved);

            Button abandonButton = CreatePaperOutlineButton(
                pauseTicket.transform,
                "Btn_Abandon",
                "ABANDONAR TURNO",
                exitIcon,
                LabelTone.Alert,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -502f),
                new Vector2(416f, 62f),
                -104f,
                theme);
            UiButtonHoverAnimator abandonHoverAnim = abandonButton.GetComponent<UiButtonHoverAnimator>()
                ?? abandonButton.gameObject.AddComponent<UiButtonHoverAnimator>();
            abandonHoverAnim.Configure(resolved);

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

            PauseMenuController pauseController = canvasGo.GetComponent<PauseMenuController>();
            if (pauseController == null)
            {
                pauseController = canvasGo.AddComponent<PauseMenuController>();
            }

            SerializedObject pauseSo = new SerializedObject(pauseController);
            pauseSo.FindProperty("_theme").objectReferenceValue = theme;
            pauseSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            pauseSo.FindProperty("_pausePanel").objectReferenceValue = pausePanel;
            pauseSo.FindProperty("_resumeButton").objectReferenceValue = resumeButton;
            pauseSo.FindProperty("_helpButton").objectReferenceValue = helpButton;
            pauseSo.FindProperty("_restartButton").objectReferenceValue = restartButton;
            pauseSo.FindProperty("_abandonButton").objectReferenceValue = abandonButton;
            pauseSo.FindProperty("_summaryUI").objectReferenceValue = summaryUI;
            pauseSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            pauseSo.FindProperty("_helpPanelController").objectReferenceValue = helpController;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();
            pausePanel.SetActive(false);

            return pauseController;
        }

        public static StartShiftPromptUI BuildStartCountdownOverlay(
            GameObject canvasGo,
            CampusUiThemeAsset theme,
            ShiftSessionController sessionController,
            CameraFollow cameraFollow,
            HelpPanelController helpController = null,
            BusInputReader busInputReader = null)
        {
            theme = CampusUiThemeAsset.Resolve(theme);

            GameObject countdownPanel = CreateUiObject("Panel_StartCountdown", canvasGo.transform);
            RectTransform rt = countdownPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            rt.sizeDelta = new Vector2(640f, 240f);

            CanvasGroup countdownCanvasGroup = countdownPanel.AddComponent<CanvasGroup>();
            countdownCanvasGroup.blocksRaycasts = false;
            countdownCanvasGroup.interactable = false;
            countdownCanvasGroup.alpha = 0f;

            TextMeshProUGUI countdownText = CreateThemedLabel(
                countdownPanel.transform,
                "Text_CountdownValue",
                "3",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                144f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(640f, 240f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            countdownText.overflowMode = TextOverflowModes.Overflow;
            countdownText.raycastTarget = false;

            Outline outline = countdownText.gameObject.AddComponent<Outline>();
            outline.effectColor = theme.LedHousingDark;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.useGraphicAlpha = true;

            countdownPanel.SetActive(false);

            if (busInputReader == null)
            {
                busInputReader = UnityEngine.Object.FindAnyObjectByType<BusInputReader>();
            }

            StartShiftPromptUI promptUI = canvasGo.GetComponent<StartShiftPromptUI>();
            if (promptUI == null)
            {
                promptUI = canvasGo.AddComponent<StartShiftPromptUI>();
            }

            SerializedObject promptSo = new SerializedObject(promptUI);
            promptSo.FindProperty("_theme").objectReferenceValue = theme;
            promptSo.FindProperty("_sessionController").objectReferenceValue = sessionController;
            promptSo.FindProperty("_cameraFollow").objectReferenceValue = cameraFollow;
            promptSo.FindProperty("_helpPanelController").objectReferenceValue = helpController;
            promptSo.FindProperty("_busInputReader").objectReferenceValue = busInputReader;
            promptSo.FindProperty("_countdownPanel").objectReferenceValue = countdownPanel;
            promptSo.FindProperty("_countdownCanvasGroup").objectReferenceValue = countdownCanvasGroup;
            promptSo.FindProperty("_countdownText").objectReferenceValue = countdownText;
            promptSo.FindProperty("_promptPanel").objectReferenceValue = countdownPanel;
            promptSo.FindProperty("_promptText").objectReferenceValue = countdownText;
            promptSo.FindProperty("_dailyEventText").objectReferenceValue = null;
            promptSo.FindProperty("_startButton").objectReferenceValue = null;
            promptSo.FindProperty("_minimalistPrompt").boolValue = true;
            promptSo.ApplyModifiedPropertiesWithoutUndo();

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

            UiButtonHoverAnimator hoverAnim = btnGo.GetComponent<UiButtonHoverAnimator>()
                ?? btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnim.Configure(CampusUiThemeAsset.Resolve(theme));

            return btn;
        }

        /// <summary>
        /// Abre CaceresCampusIntegrated y captura el overlay de conteo regresivo ("3" y "¡YA!")
        /// en 1920x1080 y 1280x720 dentro de _Capturas/.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Start Countdown Screenshots")]
        public static string CaptureStartCountdownScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CaptureStartCountdown] No se pudo abrir la escena: {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            StartShiftPromptUI promptUI = UnityEngine.Object.FindAnyObjectByType<StartShiftPromptUI>();
            if (promptUI == null || promptUI.CountdownPanel == null || promptUI.CountdownText == null)
            {
                Debug.LogWarning("[CaptureStartCountdown] No se encontró StartShiftPromptUI con Panel_StartCountdown en la escena.");
                return "{\"status\":\"error\",\"reason\":\"countdown_overlay_missing\"}";
            }

            CampusUiThemeAsset theme = promptUI.Theme;
            GameObject panel = promptUI.CountdownPanel;
            CanvasGroup canvasGroup = promptUI.CountdownCanvasGroup;
            TMP_Text text = promptUI.CountdownText;

            bool wasActive = panel.activeSelf;
            float prevAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
            string prevText = text.text;
            Color prevColor = text.color;
            Vector3 prevScale = text.transform.localScale;

            try
            {
                panel.SetActive(true);
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                }
                text.transform.localScale = Vector3.one;

                text.text = "3";
                text.color = theme.TextOnDark;
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Countdown_3_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Countdown_3_720.png", 1280, 720);

                text.text = "¡YA!";
                text.color = theme.SignalAmber;
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Countdown_YA_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Countdown_YA_720.png", 1280, 720);
            }
            finally
            {
                text.text = prevText;
                text.color = prevColor;
                text.transform.localScale = prevScale;
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = prevAlpha;
                }
                panel.SetActive(wasActive);
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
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
        /// Captura el reloj analógico de jornada en estados 0% (09:00), 25% (09:45), 50% (10:30) y 100% (12:00)
        /// en 1920x1080 y 1280x720 sobre CaceresCampusIntegrated.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Analog Clock Screenshots")]
        public static string CaptureAnalogClockScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CaptureAnalogClock] No se pudo abrir la escena: {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            AnalogShiftClockWidget clockWidget = UnityEngine.Object.FindAnyObjectByType<AnalogShiftClockWidget>();
            if (clockWidget == null)
            {
                Debug.LogWarning("[CaptureAnalogClock] No se encontró AnalogShiftClockWidget en la escena.");
                return "{\"status\":\"error\",\"reason\":\"analog_clock_missing\"}";
            }

            AnalogClockSnapshot previousSnapshot = clockWidget.CurrentSnapshot;
            ShiftSchedule schedule = ShiftSchedule.FromTuning(ShiftTuning.Default);

            try
            {
                clockWidget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, 0.0));
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_00_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_00_720.png", 1280, 720);

                clockWidget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, schedule.DurationGameMinutes * 0.25));
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_25_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_25_720.png", 1280, 720);

                clockWidget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, schedule.DurationGameMinutes * 0.5));
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_50_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_50_720.png", 1280, 720);

                clockWidget.ApplySnapshot(AnalogClockCalculator.Evaluate(schedule, schedule.DurationGameMinutes));
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_100_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Reloj_100_720.png", 1280, 720);
            }
            finally
            {
                clockWidget.ApplySnapshot(previousSnapshot);
            }

            return "{\"status\":\"success\",\"folder\":\"_Capturas\"}";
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

        public static HelpPanelController BuildHelpModal(
            GameObject canvasGo,
            CampusUiThemeAsset theme)
        {
            CampusUiThemeAsset resolved = theme != null ? theme : LoadOrCreateThemeAsset();
            HudIconGenerator.EnsureIconsGenerated();

            GameObject helpModal = CreateUiObject("Panel_HelpModal", canvasGo.transform);
            RectTransform overlayRt = helpModal.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.pivot = new Vector2(0.5f, 0.5f);
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            Image overlayImage = helpModal.AddComponent<Image>();
            overlayImage.color = resolved.ModalOverlay;
            overlayImage.raycastTarget = true;

            GameObject window = CreateThemedPanel(
                helpModal.transform,
                "Panel_HelpWindow",
                resolved,
                PanelVariant.Panel,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1080f, 740f),
                raycastTarget: true);
            RectTransform windowRt = window.GetComponent<RectTransform>();

            // Cabecera
            GameObject headerBar = CreateUiObject("Panel_HelpHeader", window.transform);
            RectTransform headerRt = headerBar.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 72f);

            Image headerImg = headerBar.AddComponent<Image>();
            headerImg.color = resolved.ModalHeaderOverlay;
            headerImg.raycastTarget = false;

            Sprite backIcon = LoadIconSprite("arrow-left.png");
            Button backButton = CampusUiScaffoldKit.CreateCircularBackButton(
                headerBar.transform,
                "Btn_HelpBack",
                backIcon,
                resolved,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(24f, 0f),
                new Vector2(46f, 46f),
                22f);
            backButton.navigation = new Navigation { mode = Navigation.Mode.None };

            GameObject titleLedGo = CreateUiObject("Display_HelpTitleLed", headerBar.transform);
            RectTransform titleLedRt = titleLedGo.GetComponent<RectTransform>();
            titleLedRt.anchorMin = new Vector2(0.5f, 0.5f);
            titleLedRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleLedRt.pivot = new Vector2(0.5f, 0.5f);
            titleLedRt.anchoredPosition = Vector2.zero;
            titleLedRt.sizeDelta = new Vector2(340f, 52f);

            Image titleLedHousing = titleLedGo.AddComponent<Image>();
            titleLedHousing.raycastTarget = false;

            GameObject titleDotGridGo = CreateUiObject("DotGridOverlay", titleLedGo.transform);
            RectTransform titleDotGridRt = titleDotGridGo.GetComponent<RectTransform>();
            titleDotGridRt.anchorMin = Vector2.zero;
            titleDotGridRt.anchorMax = Vector2.one;
            titleDotGridRt.offsetMin = new Vector2(3f, 3f);
            titleDotGridRt.offsetMax = new Vector2(-3f, -3f);
            Image titleDotGridImg = titleDotGridGo.AddComponent<Image>();
            titleDotGridImg.raycastTarget = false;

            GameObject titleTextGo = CreateUiObject("Text_HelpTitle", titleLedGo.transform);
            RectTransform titleTextRt = titleTextGo.GetComponent<RectTransform>();
            titleTextRt.anchorMin = Vector2.zero;
            titleTextRt.anchorMax = Vector2.one;
            titleTextRt.offsetMin = new Vector2(8f, 2f);
            titleTextRt.offsetMax = new Vector2(-8f, -2f);

            TextMeshProUGUI titleLedTmp = titleTextGo.AddComponent<TextMeshProUGUI>();
            titleLedTmp.alignment = TextAlignmentOptions.Center;
            titleLedTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleLedTmp.overflowMode = TextOverflowModes.Overflow;
            titleLedTmp.raycastTarget = false;

            LedDotMatrixDisplay titleLedDisplay = titleLedGo.AddComponent<LedDotMatrixDisplay>();
            titleLedDisplay.ConfigureReferences(resolved, titleLedTmp, null, titleDotGridImg, 34f);
            titleLedDisplay.SetDisplayText("INFORMACIÓN");

            // Contenido con scroll
            GameObject scrollGo = CampusUiScaffoldKit.CreateVerticalScrollContent(
                window.transform,
                "Scroll_HelpContent",
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 88f),
                new Vector2(-20f, -84f),
                resolved,
                out RectTransform contentRt);

            ScrollRect scrollRect = scrollGo.GetComponent<ScrollRect>();

            BuildHelpObjectiveCard(contentRt, resolved);
            BuildHelpMechanicsCard(contentRt, resolved);
            BuildHelpShiftFeaturesCard(contentRt, resolved);
            BuildHelpControlsCard(contentRt, resolved);
            BuildHelpIndicatorsCard(contentRt, resolved);

            // Pie de modo inicio de jornada (Toggle + Comenzar Jornada)
            GameObject footer = CreateUiObject("Panel_HelpFooter", window.transform);
            RectTransform footerRt = footer.GetComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.anchoredPosition = Vector2.zero;
            footerRt.sizeDelta = new Vector2(0f, 82f);

            Image footerBg = footer.AddComponent<Image>();
            footerBg.color = resolved.ModalHeaderOverlay;
            footerBg.raycastTarget = false;

            Toggle dontShowToggle = CreateHelpFooterToggle(
                footer.transform,
                "Toggle_DontShowAgain",
                "NO VOLVER A MOSTRAR NUNCA",
                resolved);

            Sprite playIcon = LoadIconSprite("play.png");
            Button startShiftButton = CreateThemedButton(
                footer.transform,
                "Btn_StartShiftFromHelp",
                "COMENZAR JORNADA",
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f),
                new Vector2(360f, 54f),
                ButtonRole.Primary,
                resolved,
                playIcon,
                -142f);

            HelpPanelController helpController = canvasGo.GetComponent<HelpPanelController>();
            if (helpController == null)
            {
                helpController = canvasGo.AddComponent<HelpPanelController>();
            }

            SerializedObject helpSo = new SerializedObject(helpController);
            helpSo.FindProperty("_theme").objectReferenceValue = resolved;
            helpSo.FindProperty("_helpPanel").objectReferenceValue = helpModal;
            helpSo.FindProperty("_windowRect").objectReferenceValue = windowRt;
            helpSo.FindProperty("_scrollRect").objectReferenceValue = scrollRect;
            helpSo.FindProperty("_backButton").objectReferenceValue = backButton;
            helpSo.FindProperty("_startShiftButton").objectReferenceValue = startShiftButton;
            helpSo.FindProperty("_footerContainer").objectReferenceValue = footer;
            helpSo.FindProperty("_dontShowAgainToggle").objectReferenceValue = dontShowToggle;
            helpSo.FindProperty("_windowHeightWithFooter").floatValue = 740f;
            helpSo.FindProperty("_windowHeightWithoutFooter").floatValue = 668f;
            helpSo.FindProperty("_scrollBottomWithFooter").floatValue = 88f;
            helpSo.FindProperty("_scrollBottomWithoutFooter").floatValue = 20f;
            helpSo.ApplyModifiedPropertiesWithoutUndo();

            helpModal.SetActive(false);
            return helpController;
        }

        private static GameObject CreatePlainPaperHelpCard(
            Transform parent,
            string name,
            float height,
            CampusUiThemeAsset theme)
        {
            GameObject card = CampusUiScaffoldKit.CreatePaperSurface(
                parent,
                name,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, height),
                theme);

            LayoutElement layout = card.AddComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;

            Image bg = card.GetComponent<Image>();
            if (bg != null)
            {
                bg.raycastTarget = false;
            }

            return card;
        }

        private static void BuildHelpObjectiveCard(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreatePlainPaperHelpCard(parent, "Card_HelpObjective", 210f, theme);

            CreateThemedLabel(
                card.transform,
                "Text_ObjectiveHeader",
                "OBJETIVO DEL JUEGO",
                theme,
                TextRole.SectionHeader,
                LabelTone.DeepInk,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(560f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                card.transform,
                "Text_ObjectiveBody",
                "Conduce la Línea Campus entre Cánovas y el Campus Universitario dentro del horario asignado. Recoge y deja pasajeros, respeta a los peatones y mantén la calma para acabar con la mejor reputación.",
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                19f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -64f),
                new Vector2(516f, 126f),
                FontStyles.Normal,
                TextWrappingModes.Normal);

            GameObject goalsList = CreateUiObject("List_ObjectiveGoals", card.transform);
            RectTransform goalsRt = goalsList.GetComponent<RectTransform>();
            goalsRt.anchorMin = new Vector2(1f, 0.5f);
            goalsRt.anchorMax = new Vector2(1f, 0.5f);
            goalsRt.pivot = new Vector2(1f, 0.5f);
            goalsRt.anchoredPosition = new Vector2(-24f, 0f);
            goalsRt.sizeDelta = new Vector2(430f, 126f);

            (string iconFile, Color iconColor, string label)[] goalItems =
            {
                ("clock.png", theme.BusGreenSoft, "Cumple el horario"),
                ("users.png", theme.SignalAmber, "Transporta pasajeros"),
                ("warning.png", theme.AlertRed, "Evita accidentes")
            };

            for (int i = 0; i < goalItems.Length; i++)
            {
                GameObject rowGo = CreateUiObject($"Row_ObjectiveGoal_{i}", goalsList.transform);
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0f, 1f);
                rowRt.anchorMax = new Vector2(1f, 1f);
                rowRt.pivot = new Vector2(0f, 1f);
                rowRt.anchoredPosition = new Vector2(0f, -i * 44f);
                rowRt.sizeDelta = new Vector2(0f, 38f);

                GameObject iconGo = CreateUiObject($"Icon_Goal_{i}", rowGo.transform);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0f, 0.5f);
                iconRt.anchorMax = new Vector2(0f, 0.5f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(28f, 28f);
                Image iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = LoadIconSprite(goalItems[i].iconFile);
                iconImg.color = goalItems[i].iconColor;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                CreateThemedLabel(
                    rowGo.transform,
                    $"Text_GoalLabel_{i}",
                    goalItems[i].label,
                    theme,
                    TextRole.Body,
                    LabelTone.OnPaper,
                    20f,
                    TextAlignmentOptions.MidlineLeft,
                    new Vector2(0f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(42f, 0f),
                    new Vector2(-42f, 38f),
                    FontStyles.Underline,
                    TextWrappingModes.NoWrap);
            }
        }

        private static void BuildHelpMechanicsCard(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreatePlainPaperHelpCard(parent, "Card_HelpMechanics", 248f, theme);

            CreateThemedLabel(
                card.transform,
                "Text_MechanicsHeader",
                "MECÁNICAS BÁSICAS",
                theme,
                TextRole.SectionHeader,
                LabelTone.DeepInk,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(560f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            BuildMechanicsColumn(
                card.transform,
                "Col_Time",
                24f,
                LoadIconSprite("clock.png"),
                theme.OchreAccent,
                "TIEMPO",
                "La jornada tiene un tiempo límite asignado. El reloj corre mientras conduces; si se agota, el turno termina.",
                theme);

            BuildMechanicsColumn(
                card.transform,
                "Col_Stops",
                356f,
                LoadIconSprite("bus.png"),
                theme.OchreAccent,
                "PARADAS Y PASAJEROS",
                "Para junto al bordillo, abre las puertas (E) y deja subir y bajar a los pasajeros. Una parada mal hecha cuenta como incidente.",
                theme);

            BuildMechanicsColumn(
                card.transform,
                "Col_Pedestrians",
                688f,
                LoadIconSprite("users.png"),
                theme.OchreAccent,
                "PEATONES",
                "En los pasos de cebra cruzan peatones. Frena y cede el paso: atropellar es un incidente grave.",
                theme);
        }

        public static void EnsureShiftFeaturesHelpCard(Transform contentRoot, CampusUiThemeAsset theme)
        {
            if (contentRoot == null) return;
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            Transform existing = contentRoot.Find("Card_HelpShiftFeatures");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject card = BuildHelpShiftFeaturesCard(contentRoot, resolved);
            Transform mechanicsTf = contentRoot.Find("Card_HelpMechanics");
            if (mechanicsTf != null && card != null)
            {
                card.transform.SetSiblingIndex(mechanicsTf.GetSiblingIndex() + 1);
            }
        }

        private static GameObject BuildHelpShiftFeaturesCard(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreatePlainPaperHelpCard(parent, "Card_HelpShiftFeatures", 216f, theme);

            CreateThemedLabel(
                card.transform,
                "Text_ShiftFeaturesHeader",
                "CARACTERÍSTICAS DE JORNADA",
                theme,
                TextRole.SectionHeader,
                LabelTone.DeepInk,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(640f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                card.transform,
                "Text_ShiftEventTitle",
                CampusBusDriver.Core.Events.DailyEventDefinition.None.Title,
                theme,
                TextRole.Label,
                LabelTone.OnPaper,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -62f),
                new Vector2(820f, 30f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            TMP_Text bodyText = CreateThemedLabel(
                card.transform,
                "Text_ShiftEventBody",
                CampusBusDriver.Core.Events.DailyEventExplanationFormatter.GetNumberedExplanation(
                    CampusBusDriver.Core.Events.DailyEventDefinition.None),
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                19f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -100f),
                new Vector2(900f, 100f),
                FontStyles.Normal,
                TextWrappingModes.Normal);
            bodyText.lineSpacing = 5f;

            return card;
        }

        private static void BuildMechanicsColumn(
            Transform parent,
            string name,
            float xPos,
            Sprite icon,
            Color iconColor,
            string title,
            string body,
            CampusUiThemeAsset theme)
        {
            GameObject col = CreateUiObject(name, parent);
            RectTransform rt = col.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(xPos, -68f);
            rt.sizeDelta = new Vector2(310f, 166f);

            GameObject iconGo = CreateUiObject("Icon", col.transform);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 1f);
            iconRt.anchorMax = new Vector2(0f, 1f);
            iconRt.pivot = new Vector2(0f, 1f);
            iconRt.anchoredPosition = new Vector2(0f, -4f);
            iconRt.sizeDelta = new Vector2(40f, 40f);
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = icon;
            iconImg.color = iconColor;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            CreateThemedLabel(
                col.transform,
                "Text_Title",
                title,
                theme,
                TextRole.SectionHeader,
                LabelTone.OnPaper,
                19f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(52f, -2f),
                new Vector2(258f, 30f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                col.transform,
                "Text_Body",
                body,
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(52f, -34f),
                new Vector2(258f, 132f),
                FontStyles.Normal,
                TextWrappingModes.Normal);
        }

        /// <summary>
        /// Garantiza de forma idempotente la presencia y orden de <c>Card_HelpControls</c>
        /// dentro del contenido con scroll del modal de ayuda.
        /// </summary>
        public static GameObject EnsureHelpControlsCardInContent(
            Transform helpScrollContent,
            CampusUiThemeAsset theme)
        {
            if (helpScrollContent == null)
            {
                return null;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            for (int i = helpScrollContent.childCount - 1; i >= 0; i--)
            {
                Transform child = helpScrollContent.GetChild(i);
                if (child != null && child.name == "Card_HelpControls")
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            GameObject card = BuildHelpControlsCard(helpScrollContent, resolved);

            Transform mechanicsCard = helpScrollContent.Find("Card_HelpMechanics");
            Transform indicatorsCard = helpScrollContent.Find("Card_HelpIndicators");
            if (mechanicsCard != null)
            {
                card.transform.SetSiblingIndex(mechanicsCard.GetSiblingIndex() + 1);
            }
            else if (indicatorsCard != null)
            {
                card.transform.SetSiblingIndex(indicatorsCard.GetSiblingIndex());
            }

            return card;
        }

        private static GameObject BuildHelpControlsCard(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreatePlainPaperHelpCard(parent, "Card_HelpControls", 456f, theme);

            CreateThemedLabel(
                card.transform,
                "Text_ControlsHeader",
                "CONTROLES",
                theme,
                TextRole.SectionHeader,
                LabelTone.DeepInk,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(560f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            Sprite keycapSkin = theme.CardSkin != null ? theme.CardSkin : theme.PillSkin;
            Sprite gamepadSilhouette = AssetDatabase.LoadAssetAtPath<Sprite>(CampusUiAssetPipeline.GamepadSilhouettePath)
                ?? CampusUiAssetPipeline.GenerateAndImportGamepadSilhouetteSprite();
            CampusUiScaffoldKit.AttachControlsTabsAndDiagrams(card, theme, keycapSkin, gamepadSilhouette);
            return card;
        }

        private static void BuildHelpIndicatorsCard(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreatePlainPaperHelpCard(parent, "Card_HelpIndicators", 1018f, theme);

            CreateThemedLabel(
                card.transform,
                "Text_IndicatorsHeader",
                "INDICADORES",
                theme,
                TextRole.SectionHeader,
                LabelTone.DeepInk,
                24f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(560f, 34f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                card.transform,
                "Text_IndicatorsSubtitle",
                "Los cuatro círculos sobre el minimapa resumen el estado del autobús.",
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -54f),
                new Vector2(820f, 28f),
                FontStyles.Normal,
                TextWrappingModes.NoWrap);

            Sprite circleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleFile);
            Sprite ringSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleRingFile);
            Sprite faceHappySprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceHappyFile);
            Sprite faceNeutralSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceNeutralFile);
            Sprite faceStressedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.FaceStressedFile);
            Sprite passengerSprite = HudIconGenerator.LoadIcon(HudIconGenerator.PassengerFile);
            Sprite doorsClosedSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsClosedFile);
            Sprite doorsOpenSprite = HudIconGenerator.LoadIcon(HudIconGenerator.DoorsOpenFile);
            Sprite hornSprite = HudIconGenerator.LoadIcon(HudIconGenerator.HornFile);
            Sprite speedLimiterSprite = HudIconGenerator.LoadIcon(HudIconGenerator.SpeedLimiterFile);

            // Fila 1: Estrés
            GameObject stressRow = CreateIndicatorHelpRow(
                card.transform,
                "Row_HelpStress",
                -94f,
                "ESTRÉS",
                "Mide tu tensión de 0 a 100 en el anillo. Sube con incidentes y conducción brusca, y baja con conducción tranquila.",
                includeDivider: true,
                theme);
            AddStressPreviewItem(stressRow.transform, 274f, HudIndicatorPreviewKind.StressLow, "VERDE · BAJO", "Calma. Sin penalización.", circleSprite, ringSprite, faceHappySprite, theme);
            AddStressPreviewItem(stressRow.transform, 512f, HudIndicatorPreviewKind.StressMedium, "AMARILLO · MEDIO", "Tensión. La reputación empieza a resentirse.", circleSprite, ringSprite, faceNeutralSprite, theme);
            AddStressPreviewItem(stressRow.transform, 750f, HudIndicatorPreviewKind.StressHigh, "ROJO · ALTO", "Estrés alto. Cada segundo en zona roja resta reputación.", circleSprite, ringSprite, faceStressedSprite, theme);

            // Fila 2: Pasajeros
            GameObject paxRow = CreateIndicatorHelpRow(
                card.transform,
                "Row_HelpPassengers",
                -284f,
                "PASAJEROS",
                "Pasajeros a bordo sobre la capacidad (40). Cambia de color según ocupación.",
                includeDivider: true,
                theme);
            AddPassengersPreviewItem(paxRow.transform, 274f, HudIndicatorPreviewKind.PassengersEmpty, "BAJA", "Verde. Sin pasajeros no hay ingresos en ruta.", circleSprite, ringSprite, passengerSprite, theme);
            AddPassengersPreviewItem(paxRow.transform, 512f, HudIndicatorPreviewKind.PassengersHalf, "MEDIA", "Ámbar. Cada pasajero suma al objetivo del turno.", circleSprite, ringSprite, passengerSprite, theme);
            AddPassengersPreviewItem(paxRow.transform, 750f, HudIndicatorPreviewKind.PassengersFull, "ALTA", "Rojo. Al llenarse parpadea el anillo ámbar.", circleSprite, ringSprite, passengerSprite, theme);

            // Fila 3: Puertas
            GameObject doorsRow = CreateIndicatorHelpRow(
                card.transform,
                "Row_HelpDoors",
                -474f,
                "PUERTAS",
                "Indica si las puertas están cerradas o abiertas. Se abren y cierran con E.",
                includeDivider: true,
                theme);
            AddDoorsPreviewItem(doorsRow.transform, 274f, HudIndicatorPreviewKind.DoorsClosed, "CERRADAS", "Puedes circular con normalidad.", circleSprite, ringSprite, doorsClosedSprite, theme);
            AddDoorsPreviewItem(doorsRow.transform, 512f, HudIndicatorPreviewKind.DoorsOpen, "ABIERTAS", "Suben y bajan pasajeros en parada.", circleSprite, ringSprite, doorsOpenSprite, theme);
            AddDoorsPreviewItem(doorsRow.transform, 750f, HudIndicatorPreviewKind.DoorsOpenMoving, "EN MARCHA", "Rojo y anillo ámbar parpadeante: incidente grave.", circleSprite, ringSprite, doorsOpenSprite, theme);

            // Fila 4: Claxon
            GameObject hornRow = CreateIndicatorHelpRow(
                card.transform,
                "Row_HelpHorn",
                -664f,
                "CLAXON",
                "Avisa con Q. Tras cada uso hay un tiempo de espera hasta poder usarlo de nuevo.",
                includeDivider: true,
                theme);
            AddHornPreviewItem(hornRow.transform, 274f, HudIndicatorPreviewKind.HornReady, "LISTO", "Puedes usar el claxon.", circleSprite, ringSprite, hornSprite, theme);
            AddHornPreviewItem(hornRow.transform, 512f, HudIndicatorPreviewKind.HornCooldown, "ENFRIANDO", "Espera a que se complete el anillo.", circleSprite, ringSprite, hornSprite, theme);

            // Fila 5: Limitador de velocidad
            AddSpeedLimiterHelpRow(card.transform, circleSprite, ringSprite, speedLimiterSprite, theme);
        }

        public static void EnsureSpeedLimiterHelpRow(Transform cardIndicators, CampusUiThemeAsset theme)
        {
            if (cardIndicators == null) return;
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            var cardRt = cardIndicators as RectTransform;
            if (cardRt != null)
            {
                cardRt.sizeDelta = new Vector2(cardRt.sizeDelta.x, 1018f);
            }
            var layout = cardIndicators.GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.preferredHeight = 1018f;
                layout.minHeight = 1018f;
            }

            Transform hornRow = cardIndicators.Find("Row_HelpHorn");
            if (hornRow != null && hornRow.Find("Divider") == null)
            {
                GameObject divider = CreateUiObject("Divider", hornRow);
                RectTransform divRt = divider.GetComponent<RectTransform>();
                divRt.anchorMin = new Vector2(0f, 0f);
                divRt.anchorMax = new Vector2(1f, 0f);
                divRt.pivot = new Vector2(0.5f, 0f);
                divRt.anchoredPosition = Vector2.zero;
                divRt.sizeDelta = new Vector2(0f, 2f);
                Image divImg = divider.AddComponent<Image>();
                divImg.color = resolved.PaperBorder;
                divImg.raycastTarget = false;
            }

            Transform existingLimiter = cardIndicators.Find("Row_HelpSpeedLimiter");
            if (existingLimiter != null)
            {
                UnityEngine.Object.DestroyImmediate(existingLimiter.gameObject);
            }

            Sprite circleSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleFile);
            Sprite ringSprite = HudIconGenerator.LoadIcon(HudIconGenerator.CircleRingFile);
            Sprite speedLimiterSprite = HudIconGenerator.LoadIcon(HudIconGenerator.SpeedLimiterFile);
            AddSpeedLimiterHelpRow(cardIndicators, circleSprite, ringSprite, speedLimiterSprite, resolved);
        }

        private static void AddSpeedLimiterHelpRow(
            Transform cardTransform,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite speedLimiterSprite,
            CampusUiThemeAsset theme)
        {
            GameObject limiterRow = CreateIndicatorHelpRow(
                cardTransform,
                "Row_HelpSpeedLimiter",
                -854f,
                "LIMITADOR",
                "Limita tu velocidad al máximo de la vía. Pulsa X para activarlo o desactivarlo.",
                includeDivider: false,
                theme);
            AddSpeedLimiterPreviewItem(limiterRow.transform, 274f, HudIndicatorPreviewKind.SpeedLimiterActive, "ACTIVADO", "Verde. Mantiene el límite de la vía.", circleSprite, ringSprite, speedLimiterSprite, theme);
            AddSpeedLimiterPreviewItem(limiterRow.transform, 512f, HudIndicatorPreviewKind.SpeedLimiterOff, "DESACTIVADO", "Rojo. Conduces sin límite automático.", circleSprite, ringSprite, speedLimiterSprite, theme);
        }

        private static GameObject CreateIndicatorHelpRow(
            Transform parent,
            string name,
            float yPos,
            string title,
            string description,
            bool includeDivider,
            CampusUiThemeAsset theme)
        {
            GameObject row = CreateUiObject(name, parent);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yPos);
            rt.sizeDelta = new Vector2(-48f, 180f);

            CreateThemedLabel(
                row.transform,
                "Text_RowTitle",
                title,
                theme,
                TextRole.SectionHeader,
                LabelTone.OnPaper,
                22f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, -4f),
                new Vector2(260f, 30f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                row.transform,
                "Text_RowDesc",
                description,
                theme,
                TextRole.Body,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, -38f),
                new Vector2(260f, 126f),
                FontStyles.Normal,
                TextWrappingModes.Normal);

            if (includeDivider)
            {
                GameObject divider = CreateUiObject("Divider", row.transform);
                RectTransform divRt = divider.GetComponent<RectTransform>();
                divRt.anchorMin = new Vector2(0f, 0f);
                divRt.anchorMax = new Vector2(1f, 0f);
                divRt.pivot = new Vector2(0.5f, 0f);
                divRt.anchoredPosition = Vector2.zero;
                divRt.sizeDelta = new Vector2(0f, 2f);
                Image divImg = divider.AddComponent<Image>();
                divImg.color = theme.PaperBorder;
                divImg.raycastTarget = false;
            }

            return row;
        }

        private static RectTransform CreatePreviewItemContainer(
            Transform row,
            string name,
            float xPos,
            string title,
            string caption,
            CampusUiThemeAsset theme)
        {
            GameObject item = CreateUiObject(name, row);
            RectTransform itemRt = item.GetComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0f, 1f);
            itemRt.anchorMax = new Vector2(0f, 1f);
            itemRt.pivot = new Vector2(0f, 1f);
            itemRt.anchoredPosition = new Vector2(xPos, -4f);
            itemRt.sizeDelta = new Vector2(224f, 166f);

            GameObject circleHost = CreateUiObject("Indicator_PreviewCircle", item.transform);
            RectTransform circleRt = circleHost.GetComponent<RectTransform>();
            circleRt.anchorMin = new Vector2(0.5f, 1f);
            circleRt.anchorMax = new Vector2(0.5f, 1f);
            circleRt.pivot = new Vector2(0.5f, 1f);
            circleRt.anchoredPosition = new Vector2(0f, 0f);
            circleRt.sizeDelta = new Vector2(72f, 72f);

            CreateThemedLabel(
                item.transform,
                "Text_PreviewTitle",
                title,
                theme,
                TextRole.Label,
                LabelTone.OnPaper,
                18f,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -76f),
                new Vector2(220f, 26f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            CreateThemedLabel(
                item.transform,
                "Text_PreviewCaption",
                caption,
                theme,
                TextRole.Body,
                LabelTone.MutedOnPaper,
                18f,
                TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -104f),
                new Vector2(220f, 60f),
                FontStyles.Normal,
                TextWrappingModes.Normal);

            return circleRt;
        }

        private static void AddStressPreviewItem(
            Transform row,
            float xPos,
            HudIndicatorPreviewKind kind,
            string title,
            string caption,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite faceSprite,
            CampusUiThemeAsset theme)
        {
            RectTransform circleRt = CreatePreviewItemContainer(row, $"Preview_{kind}", xPos, title, caption, theme);
            CreateStressIndicatorVisual(circleRt, theme, circleSprite, ringSprite, faceSprite, out Image bg, out Image ringFill, out Image faceIcon);
            HudIndicatorPreviewWidget widget = circleRt.gameObject.AddComponent<HudIndicatorPreviewWidget>();
            widget.Configure(theme, kind, bg, null, ringFill, faceIcon);
        }

        private static void AddPassengersPreviewItem(
            Transform row,
            float xPos,
            HudIndicatorPreviewKind kind,
            string title,
            string caption,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite passengerSprite,
            CampusUiThemeAsset theme)
        {
            RectTransform circleRt = CreatePreviewItemContainer(row, $"Preview_{kind}", xPos, title, caption, theme);
            CreatePassengersIndicatorVisual(circleRt, theme, circleSprite, ringSprite, passengerSprite, out Image bg, out Image alertRing, out Image icon, out TextMeshProUGUI valueText);
            HudIndicatorPreviewWidget widget = circleRt.gameObject.AddComponent<HudIndicatorPreviewWidget>();
            widget.Configure(theme, kind, bg, alertRing, null, icon, valueText);
        }

        private static void AddDoorsPreviewItem(
            Transform row,
            float xPos,
            HudIndicatorPreviewKind kind,
            string title,
            string caption,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite doorsSprite,
            CampusUiThemeAsset theme)
        {
            RectTransform circleRt = CreatePreviewItemContainer(row, $"Preview_{kind}", xPos, title, caption, theme);
            CreateDoorsIndicatorVisual(circleRt, theme, circleSprite, ringSprite, doorsSprite, includeKeyBadge: false, out Image bg, out Image alertRing, out Image icon);
            HudIndicatorPreviewWidget widget = circleRt.gameObject.AddComponent<HudIndicatorPreviewWidget>();
            widget.Configure(theme, kind, bg, alertRing, null, icon);
        }

        private static void AddHornPreviewItem(
            Transform row,
            float xPos,
            HudIndicatorPreviewKind kind,
            string title,
            string caption,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite hornSprite,
            CampusUiThemeAsset theme)
        {
            RectTransform circleRt = CreatePreviewItemContainer(row, $"Preview_{kind}", xPos, title, caption, theme);
            CreateHornIndicatorVisual(circleRt, theme, circleSprite, ringSprite, hornSprite, includeKeyBadge: false, out Image bg, out Image contourFill, out Image icon, out _);
            HudIndicatorPreviewWidget widget = circleRt.gameObject.AddComponent<HudIndicatorPreviewWidget>();
            widget.Configure(theme, kind, bg, null, contourFill, icon);
        }

        private static void AddSpeedLimiterPreviewItem(
            Transform row,
            float xPos,
            HudIndicatorPreviewKind kind,
            string title,
            string caption,
            Sprite circleSprite,
            Sprite ringSprite,
            Sprite speedLimiterSprite,
            CampusUiThemeAsset theme)
        {
            RectTransform circleRt = CreatePreviewItemContainer(row, $"Preview_{kind}", xPos, title, caption, theme);
            CreateSpeedLimiterIndicatorVisual(circleRt, theme, circleSprite, ringSprite, speedLimiterSprite, includeKeyBadge: false, out Image bg, out Image alertRing, out TextMeshProUGUI valueText);
            Image iconImg = circleRt.Find("Img_SpeedLimiterIcon")?.GetComponent<Image>();
            HudIndicatorPreviewWidget widget = circleRt.gameObject.AddComponent<HudIndicatorPreviewWidget>();
            widget.Configure(theme, kind, bg, alertRing, null, iconImg, valueText);
        }

        private static Toggle CreateHelpFooterToggle(
            Transform parent,
            string name,
            string labelText,
            CampusUiThemeAsset theme)
        {
            GameObject row = CreateUiObject(name, parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 0.5f);
            rowRt.anchorMax = new Vector2(0f, 0.5f);
            rowRt.pivot = new Vector2(0f, 0.5f);
            rowRt.anchoredPosition = new Vector2(24f, 0f);
            rowRt.sizeDelta = new Vector2(460f, 44f);

            GameObject boxGo = CreateUiObject("Box_Toggle", row.transform);
            RectTransform boxRt = boxGo.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0f, 0.5f);
            boxRt.anchorMax = new Vector2(0f, 0.5f);
            boxRt.pivot = new Vector2(0f, 0.5f);
            boxRt.anchoredPosition = Vector2.zero;
            boxRt.sizeDelta = new Vector2(36f, 36f);

            Sprite skin = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            Image bg = boxGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(bg, skin, theme.SurfaceElevated, skin != null ? Image.Type.Sliced : Image.Type.Simple);
            bg.raycastTarget = true;
            CampusUiTheme.ApplyBorder(boxGo, theme.TextMutedOnDark, 2f);

            GameObject checkGo = CreateUiObject("Checkmark", boxGo.transform);
            RectTransform checkRt = checkGo.GetComponent<RectTransform>();
            checkRt.anchorMin = Vector2.zero;
            checkRt.anchorMax = Vector2.one;
            checkRt.offsetMin = new Vector2(6f, 6f);
            checkRt.offsetMax = new Vector2(-6f, -6f);
            Image checkImg = checkGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(checkImg, skin, theme.BusGreenSoft, skin != null ? Image.Type.Sliced : Image.Type.Simple);
            checkImg.raycastTarget = false;

            Toggle toggle = row.AddComponent<Toggle>();
            toggle.targetGraphic = bg;
            toggle.graphic = checkImg;
            toggle.isOn = false;

            UiSelectableFocusRing focusRing = row.GetComponent<UiSelectableFocusRing>()
                ?? row.AddComponent<UiSelectableFocusRing>();
            focusRing.Configure(CampusUiThemeAsset.Resolve(theme));

            CreateThemedLabel(
                row.transform,
                "Text_ToggleLabel",
                labelText,
                theme,
                TextRole.Label,
                LabelTone.OnDark,
                20f,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(50f, 0f),
                new Vector2(400f, 36f),
                FontStyles.Bold,
                TextWrappingModes.NoWrap);

            return toggle;
        }

        /// <summary>
        /// Captura el modal de ayuda en modos Pausa y Comienzo de Jornada en 1080p y 720p sobre CaceresCampusIntegrated.
        /// </summary>
        [MenuItem("CampusBusDriver/Capture Help Modal Screenshots")]
        public static string CaptureHelpModalScreenshots()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/CaceresCampusIntegrated.unity", OpenSceneMode.Single);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[CaptureHelpModal] No se pudo abrir la escena: {exception.Message}");
                return "{\"status\":\"error\",\"reason\":\"scene_open_failed\"}";
            }

            Canvas.ForceUpdateCanvases();

            HelpPanelController helpController = UnityEngine.Object.FindAnyObjectByType<HelpPanelController>();
            if (helpController == null)
            {
                Debug.LogWarning("[CaptureHelpModal] No se encontro HelpPanelController en la escena.");
                return "{\"status\":\"error\",\"reason\":\"help_controller_missing\"}";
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
                helpController.OpenFromPause();
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_Pause_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_Pause_720.png", 1280, 720);

                if (helpController.ScrollRect != null)
                {
                    Canvas.ForceUpdateCanvases();
                    helpController.ScrollRect.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                }

                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_Indicators_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_Indicators_720.png", 1280, 720);
                helpController.ForceCloseSilently();

                helpController.SetStateMachine(new CampusBusDriver.Core.Help.HelpPanelStateMachine());
                helpController.TryOpenAtShiftStart();
                Canvas.ForceUpdateCanvases();
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_ShiftStart_1080.png", 1920, 1080);
                EditorCaptureUtility.CaptureGameView("_Capturas/Fase_Help_ShiftStart_720.png", 1280, 720);
            }
            finally
            {
                try
                {
                    helpController.ForceCloseSilently();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[CaptureHelpModal] No se pudo cerrar la ayuda: {exception.Message}");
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
