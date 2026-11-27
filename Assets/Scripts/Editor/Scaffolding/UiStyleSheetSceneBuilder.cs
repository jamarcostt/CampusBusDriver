using System;
using System.Collections.Generic;
using System.IO;
using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Construye la escena de validacion visual UiStyleSheetScene con todos los tokens, fuentes,
    /// botones, iconos y widgets diegeticos de la Fase 1A.
    /// </summary>
    public static class UiStyleSheetSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/UiStyleSheetScene.unity";

        private static readonly IconTone[] IconToneCycle =
        {
            IconTone.OnDark,
            IconTone.Amber,
            IconTone.Green,
            IconTone.Ochre,
            IconTone.Muted,
            IconTone.Alert
        };

        [MenuItem("CampusBusDriver/UI/Build UI Style Sheet Scene")]
        public static void BuildStyleSheetSceneMenu()
        {
            string path = BuildStyleSheetScene();
            Debug.Log($"[UiStyleSheetSceneBuilder] Escena generada en '{path}'.");
        }

        public static string BuildStyleSheetScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CampusUiThemeAsset theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            if (theme == null)
            {
                CampusUiAssetPipeline.RunPhase1AssetPipeline();
                theme = AssetDatabase.LoadAssetAtPath<CampusUiThemeAsset>(CampusUiAssetPipeline.ThemeAssetPath);
            }

            theme = CampusUiThemeAsset.Resolve(theme);

            CreateCamera(theme);
            CreateEventSystem();

            Canvas canvas = CreateRootCanvas();
            BuildStyleSheetLayout(canvas.transform, theme);

            Canvas.ForceUpdateCanvases();

            EnsureSceneDirectory();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return ScenePath;
        }

        private static void CreateCamera(CampusUiThemeAsset theme)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.SurfaceBase;
            camGo.AddComponent<AudioListener>();
        }

        private static void CreateEventSystem()
        {
            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem));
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

        private static Canvas CreateRootCanvas()
        {
            var canvasGo = new GameObject(
                "Canvas_UiStyleSheet",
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

            return canvas;
        }

        private static void BuildStyleSheetLayout(Transform canvasTransform, CampusUiThemeAsset theme)
        {
            GameObject backdropGo = CreateUiObject("Backdrop_SurfaceBase", canvasTransform);
            StretchFill(backdropGo.GetComponent<RectTransform>(), 0f);
            Image backdropImage = backdropGo.AddComponent<Image>();
            backdropImage.color = theme.SurfaceBase;

            GameObject rootPanelGo = CreateUiObject("Panel_StyleSheetRoot", canvasTransform);
            StretchFill(rootPanelGo.GetComponent<RectTransform>(), 22f);
            rootPanelGo.AddComponent<Image>();
            ThemedPanel rootPanel = rootPanelGo.AddComponent<ThemedPanel>();
            rootPanel.Configure(theme, PanelVariant.Panel, useBorder: true);

            VerticalLayoutGroup rootLayout = rootPanelGo.AddComponent<VerticalLayoutGroup>();
            rootLayout.padding = new RectOffset(20, 20, 18, 18);
            rootLayout.spacing = 14f;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = true;
            rootLayout.childForceExpandHeight = false;

            BuildHeader(rootPanelGo.transform, theme);

            GameObject columnsGo = CreateUiObject("Body_Columns", rootPanelGo.transform);
            LayoutElement columnsLe = columnsGo.AddComponent<LayoutElement>();
            columnsLe.flexibleHeight = 1f;

            HorizontalLayoutGroup columnsLayout = columnsGo.AddComponent<HorizontalLayoutGroup>();
            columnsLayout.spacing = 16f;
            columnsLayout.childControlWidth = true;
            columnsLayout.childControlHeight = true;
            columnsLayout.childForceExpandWidth = true;
            columnsLayout.childForceExpandHeight = true;

            GameObject leftCol = CreateUiObject("Column_Left", columnsGo.transform);
            LayoutElement leftLe = leftCol.AddComponent<LayoutElement>();
            leftLe.flexibleWidth = 1.05f;
            VerticalLayoutGroup leftLayout = leftCol.AddComponent<VerticalLayoutGroup>();
            leftLayout.spacing = 14f;
            leftLayout.childControlWidth = true;
            leftLayout.childControlHeight = true;
            leftLayout.childForceExpandWidth = true;
            leftLayout.childForceExpandHeight = false;

            BuildTypographySection(leftCol.transform, theme);
            BuildButtonsSection(leftCol.transform, theme);
            BuildLedSection(leftCol.transform, theme);
            BuildPaletteSection(leftCol.transform, theme);

            GameObject rightCol = CreateUiObject("Column_Right", columnsGo.transform);
            LayoutElement rightLe = rightCol.AddComponent<LayoutElement>();
            rightLe.flexibleWidth = 0.95f;
            VerticalLayoutGroup rightLayout = rightCol.AddComponent<VerticalLayoutGroup>();
            rightLayout.spacing = 14f;
            rightLayout.childControlWidth = true;
            rightLayout.childControlHeight = true;
            rightLayout.childForceExpandWidth = true;
            rightLayout.childForceExpandHeight = false;

            BuildIconsSection(rightCol.transform, theme);
            BuildPaperCardSection(rightCol.transform, theme);
        }

        private static void BuildHeader(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject headerGo = CreateUiObject("Header_Bar", parent);
            LayoutElement headerLe = headerGo.AddComponent<LayoutElement>();
            headerLe.preferredHeight = 52f;

            HorizontalLayoutGroup hLayout = headerGo.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 16f;
            hLayout.childAlignment = TextAnchor.MiddleLeft;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = false;

            ThemedLabel title = CreateLabel(
                headerGo.transform,
                "Label_Title",
                "UI STYLE SHEET — CAMPUS BUS DRIVER",
                theme,
                TextRole.Title,
                LabelTone.OnDark,
                TextAlignmentOptions.MidlineLeft);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            ThemedLabel badge = CreateLabel(
                headerGo.transform,
                "Label_Subtitle",
                "PALETA GRANITICA CACERES · 1920x1080 · MINIMO 18 PX",
                theme,
                TextRole.Label,
                LabelTone.Amber,
                TextAlignmentOptions.MidlineRight);
            badge.gameObject.AddComponent<LayoutElement>().preferredWidth = 660f;
        }

        private static void BuildTypographySection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreateCardContainer(parent, "Section_Typography", theme, preferredHeight: 274f);
            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 14, 14);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateSectionTitle(card.transform, "1. TIPOGRAFIA SDF Y ACENTOS ESPANOLES", theme);

            CreateLabel(
                card.transform,
                "Sample_Title",
                "Title (34 px) · BarlowCondensed Bold · Linea Campus",
                theme,
                TextRole.Title,
                LabelTone.OnDark);

            CreateLabel(
                card.transform,
                "Sample_SectionHeader",
                "SectionHeader (24 px) · Servicio Urbano Municipal de Caceres",
                theme,
                TextRole.SectionHeader,
                LabelTone.OnDark);

            CreateLabel(
                card.transform,
                "Sample_Label",
                "Label (20 px) · BarlowCondensed SemiBold · Turno de Manana",
                theme,
                TextRole.Label,
                LabelTone.MutedOnDark);

            CreateLabel(
                card.transform,
                "Sample_Body_Spanish",
                "Línea Cáceres · Mañana 09:00 · ¡Atención! ¿Confirmar? 1.250,50 € ñÑáéíóú",
                theme,
                TextRole.Body,
                LabelTone.OnDark);

            CreateLabel(
                card.transform,
                "Sample_Data",
                "Data (22 px) · +145,00 € · 98 % Puntualidad · ÁÉÍÓÚüÜ",
                theme,
                TextRole.Data,
                LabelTone.Green);
        }

        private static void BuildButtonsSection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreateCardContainer(parent, "Section_Buttons", theme, preferredHeight: 196f);
            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 14, 14);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateSectionTitle(card.transform, "2. BOTONES (PRIMARY · SECONDARY · DANGER / HOVER · NEUTRAL · OFF)", theme);

            CreateButtonRow(card.transform, "Row_NormalButtons", theme, interactable: true);
            CreateButtonRow(card.transform, "Row_DisabledButtons", theme, interactable: false);
        }

        private static void CreateButtonRow(Transform parent, string name, CampusUiThemeAsset theme, bool interactable)
        {
            GameObject row = CreateUiObject(name, parent);
            row.AddComponent<LayoutElement>().preferredHeight = 52f;

            HorizontalLayoutGroup hLayout = row.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 12f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = false;
            hLayout.childForceExpandHeight = true;

            Sprite playIcon = LoadIconSprite("play.png");
            Sprite gearIcon = LoadIconSprite("gear.png");
            Sprite trashIcon = LoadIconSprite("trash.png");
            Sprite backIcon = LoadIconSprite("arrow-left.png");

            CreateThemedButton(row.transform, ButtonRole.Primary, interactable ? "Confirmar" : "Confirmar (Off)", playIcon, theme, interactable, flexibleWidth: 1f);
            CreateThemedButton(row.transform, ButtonRole.Secondary, interactable ? "Ajustes" : "Ajustes (Off)", gearIcon, theme, interactable, flexibleWidth: 1f);
            CreateThemedButton(row.transform, ButtonRole.Danger, null, trashIcon, theme, interactable, preferredWidth: 56f);

            if (interactable)
            {
                ThemedButton dangerHover = CreateThemedButton(
                    row.transform,
                    ButtonRole.Danger,
                    null,
                    trashIcon,
                    theme,
                    interactable: true,
                    preferredWidth: 56f,
                    nameOverride: "Button_Danger_Hover");
                dangerHover.SetSimulatedHoverForPreview(true);
            }

            CreateThemedButton(row.transform, ButtonRole.Neutral, interactable ? "Volver" : "Volver (Off)", backIcon, theme, interactable, flexibleWidth: 1f);
        }

        private static void BuildLedSection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreateCardContainer(parent, "Section_LedDisplay", theme, preferredHeight: 148f);
            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 14, 14);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateSectionTitle(card.transform, "3. DISPLAY MATRICIAL LED (DOTO_ROUNDED-BOLD)", theme);

            GameObject ledGo = CreateUiObject("LedDisplay_NextStop", card.transform);
            ledGo.AddComponent<LayoutElement>().preferredHeight = 72f;
            ledGo.AddComponent<Image>();

            GameObject dotGridGo = CreateUiObject("DotGridOverlay", ledGo.transform);
            StretchFill(dotGridGo.GetComponent<RectTransform>(), 3f);
            Image dotGridImg = dotGridGo.AddComponent<Image>();
            dotGridImg.raycastTarget = false;

            GameObject ledTextGo = CreateUiObject("Text_LedMatrix", ledGo.transform);
            StretchFill(ledTextGo.GetComponent<RectTransform>(), 12f);
            TextMeshProUGUI ledTmp = ledTextGo.AddComponent<TextMeshProUGUI>();
            ledTmp.alignment = TextAlignmentOptions.Center;
            ledTmp.textWrappingMode = TextWrappingModes.NoWrap;

            LedDotMatrixDisplay led = ledGo.AddComponent<LedDotMatrixDisplay>();
            led.ConfigureReferences(theme, ledTmp, null, dotGridImg);
            led.SetDisplayText("LC-01 CÁNOVAS -> CAMPUS");
        }

        private static void BuildPaletteSection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreateCardContainer(parent, "Section_PaletteTokens", theme, preferredHeight: 0f, flexibleHeight: 1f);
            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateSectionTitle(card.transform, "4. TOKENS DE PALETA CACERES", theme);

            GameObject gridGo = CreateUiObject("Grid_PaletteSwatches", card.transform);
            gridGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210f, 38f);
            grid.spacing = new Vector2(8f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            (string Label, Color Color)[] swatches =
            {
                ("SurfaceBase", theme.SurfaceBase),
                ("SurfaceElev", theme.SurfaceElevated),
                ("BorderGranite", theme.BorderGranite),
                ("PaperSurface", theme.PaperSurface),
                ("PaperBorder", theme.PaperBorder),
                ("InkDark", theme.InkDark),
                ("InkMuted", theme.InkMuted),
                ("BusGreen", theme.BusGreen),
                ("BusGreenSoft", theme.BusGreenSoft),
                ("SignalAmber", theme.SignalAmber),
                ("LedHousing", theme.LedHousingDark),
                ("OchreAccent", theme.OchreAccent),
                ("AlertRed", theme.AlertRed),
                ("TextOnDark", theme.TextOnDark),
                ("TextMutedDark", theme.TextMutedOnDark),
                ("OffDutyGrey", theme.OffDutyGrey)
            };

            foreach ((string label, Color color) in swatches)
            {
                CreatePaletteSwatch(gridGo.transform, label, color, theme);
            }
        }

        private static void CreatePaletteSwatch(Transform parent, string tokenName, Color swatchColor, CampusUiThemeAsset theme)
        {
            GameObject slot = CreateUiObject($"Swatch_{tokenName}", parent);
            slot.AddComponent<Image>();
            ThemedPanel slotPanel = slot.AddComponent<ThemedPanel>();
            slotPanel.Configure(theme, PanelVariant.Panel, useBorder: true);

            HorizontalLayoutGroup hLayout = slot.AddComponent<HorizontalLayoutGroup>();
            hLayout.padding = new RectOffset(8, 8, 5, 5);
            hLayout.spacing = 8f;
            hLayout.childAlignment = TextAnchor.MiddleLeft;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = false;

            GameObject chip = CreateUiObject("ColorChip", slot.transform);
            LayoutElement chipLe = chip.AddComponent<LayoutElement>();
            chipLe.preferredWidth = 24f;
            chipLe.preferredHeight = 24f;
            Image chipImg = chip.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(chipImg, theme.PillSkin, swatchColor, Image.Type.Sliced);
            CampusUiTheme.ApplyBorder(chip, theme.BorderGranite, 1f);

            ThemedLabel text = CreateLabel(
                slot.transform,
                "TokenName",
                tokenName,
                theme,
                TextRole.Body,
                LabelTone.OnDark,
                TextAlignmentOptions.MidlineLeft);
            text.TextComponent.textWrappingMode = TextWrappingModes.NoWrap;
            text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private static void BuildIconsSection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject card = CreateCardContainer(parent, "Section_Icons", theme, preferredHeight: 500f);
            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 14, 14);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            List<string> iconPaths = CollectAllIconPaths();
            CreateSectionTitle(card.transform, $"5. ICONOGRAFIA PHOSPHOR BOLD ({iconPaths.Count} SPRITES)", theme);

            GameObject gridGo = CreateUiObject("Grid_Icons", card.transform);
            gridGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(138f, 74f);
            grid.spacing = new Vector2(6f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 6;

            for (int i = 0; i < iconPaths.Count; i++)
            {
                string path = iconPaths[i];
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                string iconName = Path.GetFileNameWithoutExtension(path);
                IconTone tone = IconToneCycle[i % IconToneCycle.Length];
                CreateIconCell(gridGo.transform, iconName, sprite, tone, theme);
            }
        }

        private static void CreateIconCell(
            Transform parent,
            string iconName,
            Sprite sprite,
            IconTone tone,
            CampusUiThemeAsset theme)
        {
            GameObject cell = CreateUiObject($"IconCell_{iconName}", parent);
            cell.AddComponent<Image>();
            ThemedPanel panel = cell.AddComponent<ThemedPanel>();
            panel.Configure(theme, PanelVariant.Panel, useBorder: true);

            VerticalLayoutGroup vLayout = cell.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(2, 2, 7, 6);
            vLayout.spacing = 4f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = true;
            vLayout.childForceExpandWidth = false;
            vLayout.childForceExpandHeight = false;

            GameObject iconGo = CreateUiObject("Icon", cell.transform);
            LayoutElement iconLe = iconGo.AddComponent<LayoutElement>();
            iconLe.preferredWidth = 32f;
            iconLe.preferredHeight = 32f;
            iconGo.AddComponent<Image>();
            ThemedIcon themedIcon = iconGo.AddComponent<ThemedIcon>();
            themedIcon.Configure(theme, tone, sprite);

            ThemedLabel label = CreateLabel(
                cell.transform,
                "Label",
                iconName,
                theme,
                TextRole.Body,
                LabelTone.MutedOnDark,
                TextAlignmentOptions.Center);
            label.TextComponent.textWrappingMode = TextWrappingModes.NoWrap;
            label.TextComponent.overflowMode = TextOverflowModes.Ellipsis;
            LayoutElement labelLe = label.gameObject.AddComponent<LayoutElement>();
            labelLe.preferredWidth = 134f;
            labelLe.preferredHeight = 22f;
        }

        private static void BuildPaperCardSection(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject cardGo = CreateUiObject("PaperCard_ParteServicio", parent);
            cardGo.AddComponent<LayoutElement>().flexibleHeight = 1f;
            cardGo.AddComponent<Image>();

            GameObject stripeGo = CreateUiObject("TopStripe", cardGo.transform);
            RectTransform stripeRt = stripeGo.GetComponent<RectTransform>();
            stripeRt.anchorMin = new Vector2(0f, 1f);
            stripeRt.anchorMax = new Vector2(1f, 1f);
            stripeRt.pivot = new Vector2(0.5f, 1f);
            stripeRt.offsetMin = new Vector2(2f, -12f);
            stripeRt.offsetMax = new Vector2(-2f, -2f);
            Image stripeImg = stripeGo.AddComponent<Image>();

            GameObject sealRingGo = CreateUiObject("Seal_Ring", cardGo.transform);
            RectTransform sealRt = sealRingGo.GetComponent<RectTransform>();
            sealRt.anchorMin = new Vector2(1f, 1f);
            sealRt.anchorMax = new Vector2(1f, 1f);
            sealRt.pivot = new Vector2(1f, 1f);
            sealRt.anchoredPosition = new Vector2(-22f, -24f);
            sealRt.sizeDelta = new Vector2(92f, 92f);
            Image sealRingImg = sealRingGo.AddComponent<Image>();

            GameObject sealIconGo = CreateUiObject("Seal_Icon", sealRingGo.transform);
            StretchFill(sealIconGo.GetComponent<RectTransform>(), 24f);
            Image sealIconImg = sealIconGo.AddComponent<Image>();

            GameObject contentGo = CreateUiObject("PaperContent", cardGo.transform);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(24f, 20f);
            contentRt.offsetMax = new Vector2(-24f, -26f);

            VerticalLayoutGroup vLayout = contentGo.AddComponent<VerticalLayoutGroup>();
            vLayout.spacing = 10f;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = true;
            vLayout.childForceExpandWidth = true;
            vLayout.childForceExpandHeight = false;

            GameObject titleGo = CreateUiObject("Paper_Title", contentGo.transform);
            TextMeshProUGUI titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
            titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
            titleGo.AddComponent<LayoutElement>().preferredWidth = 660f;

            GameObject subtitleGo = CreateUiObject("Paper_Subtitle", contentGo.transform);
            TextMeshProUGUI subtitleTmp = subtitleGo.AddComponent<TextMeshProUGUI>();
            subtitleTmp.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject bodyGo = CreateUiObject("Paper_Body", contentGo.transform);
            TextMeshProUGUI bodyTmp = bodyGo.AddComponent<TextMeshProUGUI>();
            bodyTmp.alignment = TextAlignmentOptions.TopLeft;
            bodyTmp.textWrappingMode = TextWrappingModes.Normal;
            bodyGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            PaperCardWidget widget = cardGo.AddComponent<PaperCardWidget>();
            widget.ConfigureReferences(
                theme,
                stripeImg,
                sealRingImg,
                sealIconImg,
                titleTmp,
                subtitleTmp,
                bodyTmp,
                showTopStripe: true,
                showSeal: true);

            Sprite busSprite = LoadIconSprite("bus.png");
            widget.SetContent(
                "PARTE DE SERVICIO — LÍNEA CAMPUS",
                "Turno Mañana · Unidad Municipal 04 · Cáceres",
                "Salida: Plaza de América (Cánovas) 08:30 h · Destino: Campus El Cuartón.\n" +
                "Incidencias de vía: Ninguna. Revisión de frenos, puertas y claxon verificada.\n" +
                "Tarifa ordinaria: 1,15 € · Bono Campus: 0,45 € · Objetivo puntualidad: 95 %.",
                busSprite);
        }

        private static ThemedButton CreateThemedButton(
            Transform parent,
            ButtonRole role,
            string labelText,
            Sprite iconSprite,
            CampusUiThemeAsset theme,
            bool interactable,
            float preferredWidth = -1f,
            float flexibleWidth = 0f,
            string nameOverride = null)
        {
            string goName = !string.IsNullOrEmpty(nameOverride)
                ? nameOverride
                : $"Button_{role}_{(interactable ? "Normal" : "Disabled")}";
            GameObject btnGo = CreateUiObject(goName, parent);
            LayoutElement btnLe = btnGo.AddComponent<LayoutElement>();
            if (preferredWidth > 0f)
            {
                btnLe.preferredWidth = preferredWidth;
            }

            if (flexibleWidth > 0f)
            {
                btnLe.flexibleWidth = flexibleWidth;
            }

            btnGo.AddComponent<Image>();
            Button button = btnGo.AddComponent<Button>();

            HorizontalLayoutGroup hLayout = btnGo.AddComponent<HorizontalLayoutGroup>();
            hLayout.padding = string.IsNullOrEmpty(labelText)
                ? new RectOffset(8, 8, 8, 8)
                : new RectOffset(12, 12, 8, 8);
            hLayout.spacing = 8f;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = false;
            hLayout.childForceExpandHeight = false;

            GameObject iconGo = CreateUiObject("Icon", btnGo.transform);
            LayoutElement iconLe = iconGo.AddComponent<LayoutElement>();
            iconLe.preferredWidth = 22f;
            iconLe.preferredHeight = 22f;
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            TextMeshProUGUI tmp = null;
            if (!string.IsNullOrEmpty(labelText))
            {
                GameObject textGo = CreateUiObject("Label", btnGo.transform);
                tmp = textGo.AddComponent<TextMeshProUGUI>();
                tmp.text = labelText;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.raycastTarget = false;
            }

            ThemedButton themedButton = btnGo.AddComponent<ThemedButton>();
            themedButton.Configure(theme, role, tmp, iconImg);
            themedButton.SetInteractable(interactable);
            return themedButton;
        }

        private static GameObject CreateCardContainer(
            Transform parent,
            string name,
            CampusUiThemeAsset theme,
            float preferredHeight,
            float flexibleHeight = 0f)
        {
            GameObject cardGo = CreateUiObject(name, parent);
            LayoutElement le = cardGo.AddComponent<LayoutElement>();
            if (preferredHeight > 0f)
            {
                le.preferredHeight = preferredHeight;
            }

            if (flexibleHeight > 0f)
            {
                le.flexibleHeight = flexibleHeight;
            }

            cardGo.AddComponent<Image>();
            ThemedPanel panel = cardGo.AddComponent<ThemedPanel>();
            panel.Configure(theme, PanelVariant.Card, useBorder: true);
            return cardGo;
        }

        private static ThemedLabel CreateSectionTitle(Transform parent, string text, CampusUiThemeAsset theme)
        {
            return CreateLabel(
                parent,
                "Section_Header",
                text,
                theme,
                TextRole.SectionHeader,
                LabelTone.Amber,
                TextAlignmentOptions.MidlineLeft);
        }

        private static ThemedLabel CreateLabel(
            Transform parent,
            string name,
            string text,
            CampusUiThemeAsset theme,
            TextRole role,
            LabelTone tone,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            GameObject go = CreateUiObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.alignment = alignment;
            tmp.raycastTarget = false;

            ThemedLabel label = go.AddComponent<ThemedLabel>();
            label.Configure(theme, role, tone);
            label.SetText(text);
            return label;
        }

        private static List<string> CollectAllIconPaths()
        {
            var paths = new List<string>();
            if (!Directory.Exists(CampusUiAssetPipeline.IconsRootDir))
            {
                return paths;
            }

            string[] files = Directory.GetFiles(CampusUiAssetPipeline.IconsRootDir, "*.png", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string rawPath in files)
            {
                paths.Add(rawPath.Replace('\\', '/'));
            }

            return paths;
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            string directPath = $"{CampusUiAssetPipeline.IconsRootDir}/{fileName}";
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(directPath);
            if (direct != null)
            {
                return direct;
            }

            string eventPath = $"{CampusUiAssetPipeline.IconsRootDir}/Events/{fileName}";
            return AssetDatabase.LoadAssetAtPath<Sprite>(eventPath);
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, worldPositionStays: false);
            return go;
        }

        private static void StretchFill(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void EnsureSceneDirectory()
        {
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
    }
}
