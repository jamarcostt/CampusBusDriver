using CampusBusDriver.Runtime.UI;
using CampusBusDriver.Runtime.UI.Components;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Editor.Scaffolding
{
    /// <summary>
    /// Estilo de la etiqueta de estado de una tarjeta de papel (equipado, compra, maximo, etc.).
    /// </summary>
    public enum StateTagStyle
    {
        Equipped = 0,
        Outline = 1,
        Price = 2,
        Max = 3,
        Wip = 4
    }

    /// <summary>
    /// Kit compartido de primitivas visuales de la Fase 4b: panel derecho de garaje,
    /// cabecera, tarjetas de papel con acento, sellos, pips de nivel, filas KPI,
    /// filas de ajuste, tickets de papel, lineas de puntos y listas con scroll.
    /// Todos los colores, fuentes y skins provienen de <see cref="CampusUiThemeAsset"/>.
    /// </summary>
    public static class CampusUiScaffoldKit
    {
        private const float DefaultHeaderHeight = 72f;
        private const float DefaultStampSize = 160f;
        private const float LeftAccentWidth = 8f;
        private const float TopStripeHeight = 10f;

        // ---------------------------------------------------------------
        // 1. Panel derecho de garaje (overlay sobre el autobus 3D)
        // ---------------------------------------------------------------
        public static GameObject CreateRightGaragePanel(
            Transform parent,
            string name,
            Sprite panelSkin,
            CampusUiThemeAsset theme,
            float x = 835f,
            float y = 55f,
            float width = 1040f,
            float height = 975f)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            Sprite skin = panelSkin != null ? panelSkin : resolved.PanelSkin;

            GameObject panelGo = CreateSkinnedBorderedPanel(
                parent,
                name,
                skin,
                resolved.SurfaceBase,
                resolved.BorderGranite,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(x, -y),
                new Vector2(width, height),
                resolved.BorderThickness);
            panelGo.GetComponent<Image>().raycastTarget = true;
            CampusUiTheme.ApplyHardShadow(panelGo, resolved.HardShadowColor, resolved.HardShadowOffset);
            return panelGo;
        }

        // ---------------------------------------------------------------
        // 2. Cabecera de panel (atras circular, titulo grande, saldo)
        // ---------------------------------------------------------------
        public static Button CreatePanelHeader(
            Transform panel,
            string title,
            Sprite sectionIcon,
            Color sectionIconColor,
            Sprite backIcon,
            Sprite coinIcon,
            CampusUiThemeAsset theme,
            out TMP_Text balanceText)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject headerBar = CreatePanel(
                panel,
                "Panel_Header",
                resolved.ModalHeaderOverlay,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, DefaultHeaderHeight));
            Image headerImage = headerBar.GetComponent<Image>();
            headerImage.raycastTarget = false;

            Button backButton = CreateCircularBackButton(
                headerBar.transform,
                "Btn_Back",
                backIcon,
                resolved,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(24f, 0f),
                new Vector2(46f, 46f),
                22f);

            float titleX = 92f;
            if (sectionIcon != null)
            {
                CreateIcon(
                    headerBar.transform,
                    "Icon_Section",
                    sectionIcon,
                    sectionIconColor,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(96f, 0f),
                    new Vector2(28f, 28f));
                titleX = 138f;
            }

            CreateLabel(
                headerBar.transform,
                "Text_Title",
                title,
                resolved.TitleSize,
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                resolved.TextOnDark,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(titleX, 0f),
                new Vector2(560f, 46f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            balanceText = null;
            if (coinIcon != null)
            {
                GameObject balanceChip = CreateSkinnedBorderedPanel(
                    headerBar.transform,
                    "Badge_Balance",
                    resolved.PillSkin,
                    resolved.SurfaceElevated,
                    resolved.BorderGranite,
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(-24f, 0f),
                    new Vector2(196f, 44f),
                    1.2f);

                CreateIcon(
                    balanceChip.transform,
                    "Icon_Balance",
                    coinIcon,
                    resolved.BusGreenSoft,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f),
                    new Vector2(22f, 22f));

                balanceText = CreateLabel(
                    balanceChip.transform,
                    "Text_Balance",
                    "0.00 EUR",
                    resolved.LabelSize,
                    TextRole.Title,
                    TextAlignmentOptions.MidlineLeft,
                    resolved.BusGreenSoft,
                    new Vector2(0f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(46f, 0f),
                    new Vector2(-58f, 34f),
                    resolved,
                    FontStyles.Bold,
                    TextWrappingModes.NoWrap,
                    TextOverflowModes.Overflow);
            }

            return backButton;
        }

        // ---------------------------------------------------------------
        // 3. Tarjeta de papel con franja verde a la izquierda
        // ---------------------------------------------------------------
        public static GameObject CreatePaperAccentCard(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme,
            out Image accentStripe)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject card = CreatePaperSurface(
                parent,
                name,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                anchoredPosition,
                size,
                resolved);

            accentStripe = CreateLeftAccentStripe(card, resolved);
            return card;
        }

        // ---------------------------------------------------------------
        // 4. Etiqueta de estado (equipado, contorno, precio, maximo, wip)
        // ---------------------------------------------------------------
        public static TMP_Text CreateStateTag(
            Transform parent,
            string name,
            string text,
            StateTagStyle style,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject tagGo = CreateUiObject(name, parent);
            RectTransform tagRt = tagGo.GetComponent<RectTransform>();
            tagRt.anchorMin = new Vector2(0f, 1f);
            tagRt.anchorMax = new Vector2(0f, 1f);
            tagRt.pivot = new Vector2(0f, 1f);
            tagRt.anchoredPosition = anchoredPosition;
            tagRt.sizeDelta = size;

            Color textColor;
            if (style == StateTagStyle.Wip && resolved.DashedOutlineSkin != null)
            {
                Image dashed = tagGo.AddComponent<Image>();
                CampusUiTheme.ApplyImageSkin(dashed, resolved.DashedOutlineSkin, resolved.OchreAccent, Image.Type.Sliced);
                dashed.raycastTarget = false;
                textColor = resolved.OchreAccent;
            }
            else
            {
                Color fill;
                Color border;
                switch (style)
                {
                    case StateTagStyle.Equipped:
                        fill = resolved.BusGreen;
                        border = resolved.BusGreen;
                        textColor = resolved.TextOnDark;
                        break;
                    case StateTagStyle.Outline:
                        fill = Color.clear;
                        border = resolved.BusGreen;
                        textColor = resolved.BusGreen;
                        break;
                    case StateTagStyle.Price:
                        fill = resolved.SurfaceBase;
                        border = resolved.BorderGranite;
                        textColor = resolved.SignalAmber;
                        break;
                    case StateTagStyle.Max:
                        fill = resolved.OffDutyGrey;
                        border = resolved.OffDutyGrey;
                        textColor = resolved.TextOnDark;
                        break;
                    case StateTagStyle.Wip:
                    default:
                        fill = Color.clear;
                        border = resolved.OchreAccent;
                        textColor = resolved.OchreAccent;
                        break;
                }

                Image background = tagGo.AddComponent<Image>();
                Sprite skin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;
                CampusUiTheme.ApplyImageSkin(
                    background,
                    skin,
                    fill,
                    skin != null ? Image.Type.Sliced : Image.Type.Simple);
                background.raycastTarget = false;
                CampusUiTheme.ApplyBorder(tagGo, border, 1.5f);
            }

            return CreateLabel(
                tagGo.transform,
                "Label",
                text,
                resolved.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                textColor,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-8f, -4f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);
        }

        // ---------------------------------------------------------------
        // 5. Sello girado (EQUIPADO / EN PAUSA / COMPLETADA)
        // ---------------------------------------------------------------
        public static GameObject CreateRotatedStamp(
            Transform parent,
            string name,
            string text,
            Color color,
            float rotationDegrees,
            CampusUiThemeAsset theme)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject stampGo = CreateUiObject(name, parent);
            RectTransform stampRt = stampGo.GetComponent<RectTransform>();
            stampRt.anchorMin = new Vector2(0.5f, 0.5f);
            stampRt.anchorMax = new Vector2(0.5f, 0.5f);
            stampRt.pivot = new Vector2(0.5f, 0.5f);
            stampRt.anchoredPosition = Vector2.zero;
            stampRt.sizeDelta = new Vector2(DefaultStampSize, DefaultStampSize);
            stampRt.localRotation = Quaternion.Euler(0f, 0f, rotationDegrees);

            if (resolved.SealRingSprite != null)
            {
                GameObject ringGo = CreateUiObject("Ring", stampGo.transform);
                StretchFill(ringGo.GetComponent<RectTransform>());
                Image ring = ringGo.AddComponent<Image>();
                ring.sprite = resolved.SealRingSprite;
                ring.type = Image.Type.Simple;
                ring.preserveAspect = true;
                ring.color = color;
                ring.raycastTarget = false;
            }
            else
            {
                Image background = stampGo.AddComponent<Image>();
                Sprite skin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;
                CampusUiTheme.ApplyImageSkin(background, skin, Color.clear, Image.Type.Sliced);
                background.raycastTarget = false;
                CampusUiTheme.ApplyBorder(stampGo, color, resolved.BorderThickness);
            }

            CreateLabel(
                stampGo.transform,
                "Text",
                text,
                resolved.SectionHeaderSize,
                TextRole.SectionHeader,
                TextAlignmentOptions.Center,
                color,
                new Vector2(0.15f, 0.15f),
                new Vector2(0.85f, 0.85f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return stampGo;
        }

        // ---------------------------------------------------------------
        // 6. Pips / bloques de nivel (relleno o vacio pintado por el controller)
        // ---------------------------------------------------------------
        public static GameObject CreateLevelPips(
            Transform parent,
            string name,
            int count,
            float blockWidth,
            float blockHeight,
            float gap,
            Vector2 anchoredPosition,
            CampusUiThemeAsset theme,
            out Image[] blocks)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            int safeCount = Mathf.Max(0, count);

            GameObject root = CreateUiObject(name, parent);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 1f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = anchoredPosition;

            float safeWidth = Mathf.Max(0f, blockWidth);
            float safeHeight = Mathf.Max(0f, blockHeight);
            float safeGap = Mathf.Max(0f, gap);
            float totalWidth = safeCount > 0
                ? safeCount * safeWidth + (safeCount - 1) * safeGap
                : 0f;
            rootRt.sizeDelta = new Vector2(totalWidth, safeHeight);

            blocks = new Image[safeCount];
            Sprite skin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;

            for (int i = 0; i < safeCount; i++)
            {
                GameObject blockGo = CreateUiObject($"Pip_{i + 1}", root.transform);
                RectTransform blockRt = blockGo.GetComponent<RectTransform>();
                blockRt.anchorMin = new Vector2(0f, 1f);
                blockRt.anchorMax = new Vector2(0f, 1f);
                blockRt.pivot = new Vector2(0f, 1f);
                blockRt.anchoredPosition = new Vector2(i * (safeWidth + safeGap), 0f);
                blockRt.sizeDelta = new Vector2(safeWidth, safeHeight);

                Image block = blockGo.AddComponent<Image>();
                CampusUiTheme.ApplyImageSkin(
                    block,
                    skin,
                    resolved.ProgressTrackBackground,
                    skin != null ? Image.Type.Sliced : Image.Type.Simple);
                block.raycastTarget = false;
                CampusUiTheme.ApplyBorder(blockGo, resolved.BorderGranite, 1f);
                blocks[i] = block;
            }

            return root;
        }

        // ---------------------------------------------------------------
        // 7. Tarjeta KPI de papel con acento verde
        // ---------------------------------------------------------------
        public static GameObject CreateKpiTile(
            Transform parent,
            string name,
            Vector2 anchoredPosition,
            Vector2 size,
            string label,
            CampusUiThemeAsset theme,
            out TMP_Text valueText,
            bool includeAccentStripe = true)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject card = CreatePaperSurface(
                parent,
                name,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                anchoredPosition,
                size,
                resolved);
            if (includeAccentStripe)
                CreateLeftAccentStripe(card, resolved);

            float padding = resolved.CardPadding;
            CreateLabel(
                card.transform,
                "Text_Label",
                (label ?? string.Empty).ToUpperInvariant(),
                resolved.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkMuted,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
                new Vector2(padding + LeftAccentWidth, -padding),
                new Vector2(-(padding * 2f + LeftAccentWidth), 28f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            valueText = CreateLabel(
                card.transform,
                "Text_Value",
                "0",
                Mathf.Max(resolved.TitleSize, resolved.DataSize),
                TextRole.Title,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkDark,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 0f),
                new Vector2(padding + LeftAccentWidth, padding),
                new Vector2(-(padding * 2f + LeftAccentWidth), Mathf.Max(48f, size.y * 0.45f)),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return card;
        }

        // ---------------------------------------------------------------
        // 8. Fila de ajuste con etiqueta, slider verde y valor
        // ---------------------------------------------------------------
        public static Slider CreateSettingSliderRow(
            Transform parent,
            string name,
            string label,
            float min,
            float max,
            bool wholeNumbers,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme,
            out Slider slider,
            out TMP_Text valueText)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject rowCard = CreatePaperSurface(
                parent,
                name,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                anchoredPosition,
                size,
                resolved);

            float padding = resolved.CardPadding;

            TextMeshProUGUI labelText = CreateLabel(
                rowCard.transform,
                "Text_Label",
                label,
                resolved.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkDark,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(padding, 0f),
                new Vector2(180f, 36f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            GameObject sliderGo = new GameObject(name + "_Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(rowCard.transform, false);

            Image hitTarget = sliderGo.AddComponent<Image>();
            hitTarget.color = Color.clear;
            hitTarget.raycastTarget = true;

            RectTransform sliderRt = sliderGo.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 0.5f);
            sliderRt.anchorMax = new Vector2(1f, 0.5f);
            sliderRt.pivot = new Vector2(0.5f, 0.5f);
            sliderRt.offsetMin = new Vector2(padding + 180f, -14f);
            sliderRt.offsetMax = new Vector2(-(padding + 90f), 14f);

            Sprite pillSkin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;

            GameObject trackGo = CreateSkinnedPanel(
                sliderGo.transform,
                "Background",
                pillSkin,
                resolved.ProgressTrackBackground,
                new Vector2(0f, 0.28f),
                new Vector2(1f, 0.72f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            CampusUiTheme.ApplyBorder(trackGo, resolved.PaperBorder, 1f);
            Image trackImg = trackGo.GetComponent<Image>();
            if (trackImg != null)
            {
                trackImg.raycastTarget = true;
            }

            GameObject fillArea = CreateUiObject("Fill Area", sliderGo.transform);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.28f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.72f);
            fillAreaRt.offsetMin = new Vector2(5f, 0f);
            fillAreaRt.offsetMax = new Vector2(-5f, 0f);

            GameObject fillGo = CreateSkinnedPanel(
                fillArea.transform,
                "Fill",
                pillSkin,
                resolved.BusGreenSoft,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();

            GameObject handleArea = CreateUiObject("Handle Slide Area", sliderGo.transform);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handleGo = CreateSkinnedPanel(
                handleArea.transform,
                "Handle",
                pillSkin,
                resolved.BusGreen,
                Vector2.zero,
                new Vector2(0f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(24f, 0f));
            Image handleImg = handleGo.GetComponent<Image>();
            if (handleImg != null)
            {
                handleImg.raycastTarget = true;
            }

            slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = min;

            UiSelectableFocusRing sliderFocusRing = sliderGo.GetComponent<UiSelectableFocusRing>()
                ?? sliderGo.AddComponent<UiSelectableFocusRing>();
            sliderFocusRing.Configure(resolved);

            valueText = CreateLabel(
                rowCard.transform,
                "Text_Value",
                string.Empty,
                resolved.DataSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                resolved.BusGreen,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-padding, 0f),
                new Vector2(90f, 34f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            ApplySettingSliderRowLayout(
                size.x,
                size.y,
                resolved,
                labelText,
                sliderRt,
                valueText.rectTransform);

            return slider;
        }

        internal static void ApplySettingSliderRowLayout(
            float rowWidth,
            float rowHeight,
            CampusUiThemeAsset theme,
            TMP_Text labelText,
            RectTransform sliderRt,
            RectTransform valueRt)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            float padding = resolved.CardPadding;
            bool isWide = rowWidth >= 700f;

            float labelWidth = isWide
                ? Mathf.Clamp(rowWidth * 0.36f, 180f, 340f)
                : Mathf.Clamp(rowWidth * 0.43f, 170f, 224f);
            float valueWidth = isWide
                ? Mathf.Clamp(rowWidth * 0.13f, 90f, 120f)
                : Mathf.Clamp(rowWidth * 0.15f, 68f, 84f);
            float sliderGap = isWide ? 12f : 10f;

            if (labelText != null)
            {
                RectTransform labelRt = labelText.rectTransform;
                labelRt.anchoredPosition = new Vector2(padding, 0f);
                float labelHeight = isWide ? 36f : Mathf.Min(rowHeight - 6f, 48f);
                labelRt.sizeDelta = new Vector2(labelWidth, labelHeight);

                labelText.enableAutoSizing = true;
                labelText.fontSizeMin = 18f;
                labelText.fontSizeMax = Mathf.Max(18f, resolved.LabelSize);
                if (isWide)
                {
                    labelText.textWrappingMode = TextWrappingModes.NoWrap;
                    labelText.overflowMode = TextOverflowModes.Ellipsis;
                }
                else
                {
                    labelText.textWrappingMode = TextWrappingModes.Normal;
                    labelText.overflowMode = TextOverflowModes.Overflow;
                }
            }

            if (sliderRt != null)
            {
                sliderRt.offsetMin = new Vector2(padding + labelWidth + sliderGap, -14f);
                sliderRt.offsetMax = new Vector2(-(padding + valueWidth), 14f);
            }

            if (valueRt != null)
            {
                valueRt.anchoredPosition = new Vector2(-padding, 0f);
                valueRt.sizeDelta = new Vector2(valueWidth, 34f);
            }
        }

        // ---------------------------------------------------------------
        // 9. Fila de ajuste con etiqueta y toggle verde
        // ---------------------------------------------------------------
        public static Toggle CreateSettingToggleRow(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme,
            out Toggle toggle)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject rowCard = CreatePaperSurface(
                parent,
                name,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                anchoredPosition,
                size,
                resolved);

            float padding = resolved.CardPadding;
            float toggleSize = Mathf.Clamp(size.y * 0.5f, 34f, 44f);

            CreateLabel(
                rowCard.transform,
                "Text_Label",
                label,
                resolved.LabelSize,
                TextRole.Label,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkDark,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(padding, 0f),
                new Vector2(size.x - toggleSize - padding * 3f, 36f),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            GameObject toggleGo = CreateUiObject(name + "_Toggle", rowCard.transform);
            RectTransform toggleRt = toggleGo.GetComponent<RectTransform>();
            toggleRt.anchorMin = new Vector2(1f, 0.5f);
            toggleRt.anchorMax = new Vector2(1f, 0.5f);
            toggleRt.pivot = new Vector2(1f, 0.5f);
            toggleRt.anchoredPosition = new Vector2(-padding, 0f);
            toggleRt.sizeDelta = new Vector2(toggleSize, toggleSize);

            Sprite skin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;

            Image background = toggleGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                background,
                skin,
                resolved.PaperSurface,
                skin != null ? Image.Type.Sliced : Image.Type.Simple);
            background.raycastTarget = true;
            CampusUiTheme.ApplyBorder(toggleGo, resolved.PaperBorder, 1.5f);

            GameObject checkGo = CreateUiObject("Checkmark", toggleGo.transform);
            RectTransform checkRt = checkGo.GetComponent<RectTransform>();
            checkRt.anchorMin = Vector2.zero;
            checkRt.anchorMax = Vector2.one;
            checkRt.offsetMin = new Vector2(7f, 7f);
            checkRt.offsetMax = new Vector2(-7f, -7f);
            Image check = checkGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                check,
                skin,
                resolved.BusGreen,
                skin != null ? Image.Type.Sliced : Image.Type.Simple);
            check.raycastTarget = false;

            toggle = toggleGo.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = check;
            toggle.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = toggle.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.Lerp(Color.white, resolved.SurfaceElevated, 0.12f);
            colors.pressedColor = Color.Lerp(Color.white, resolved.BorderGranite, 0.22f);
            colors.selectedColor = Color.white;
            colors.disabledColor = resolved.ButtonDisabledBackground;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = resolved.HoverTransitionSeconds;
            toggle.colors = colors;
            toggle.isOn = false;

            UiSelectableFocusRing toggleFocusRing = toggleGo.GetComponent<UiSelectableFocusRing>()
                ?? toggleGo.AddComponent<UiSelectableFocusRing>();
            toggleFocusRing.Configure(resolved);

            return toggle;
        }

        // ---------------------------------------------------------------
        // 10. Ticket de papel centrado (pausa / resumen)
        // ---------------------------------------------------------------
        public static GameObject CreatePaperTicket(
            Transform parent,
            string name,
            Vector2 size,
            CampusUiThemeAsset theme,
            out GameObject stripe,
            bool includeTopStripe = true)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject ticket = CreatePaperSurface(
                parent,
                name,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                size,
                resolved);
            ticket.GetComponent<Image>().raycastTarget = true;

            if (!includeTopStripe)
            {
                stripe = null;
                return ticket;
            }

            GameObject stripeGo = CreateUiObject("TopStripe", ticket.transform);
            RectTransform stripeRt = stripeGo.GetComponent<RectTransform>();
            stripeRt.anchorMin = new Vector2(0f, 1f);
            stripeRt.anchorMax = new Vector2(1f, 1f);
            stripeRt.pivot = new Vector2(0.5f, 1f);
            stripeRt.anchoredPosition = new Vector2(0f, -2f);
            stripeRt.sizeDelta = new Vector2(-4f, TopStripeHeight);

            Image stripeImg = stripeGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                stripeImg,
                resolved.PillSkin,
                resolved.BusGreen,
                resolved.PillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            stripeImg.raycastTarget = false;

            stripe = stripeGo;
            return ticket;
        }

        // ---------------------------------------------------------------
        // 11. Fila etiqueta + linea de puntos + valor
        // ---------------------------------------------------------------
        public static TMP_Text CreateDottedLeader(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme,
            out TMP_Text valueText)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject row = CreateUiObject(name, parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(0f, 1f);
            rowRt.pivot = new Vector2(0f, 1f);
            rowRt.anchoredPosition = anchoredPosition;
            rowRt.sizeDelta = size;

            float valueWidth = Mathf.Clamp(size.x * 0.3f, 80f, 150f);
            float labelWidth = Mathf.Clamp(size.x * 0.5f, 120f, Mathf.Max(120f, size.x - valueWidth - 24f));
            float leaderWidth = Mathf.Max(24f, size.x - labelWidth - valueWidth - 16f);

            CreateLabel(
                row.transform,
                "Text_Label",
                label,
                resolved.BodySize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkDark,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                new Vector2(labelWidth, size.y),
                resolved,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            int dotCount = Mathf.Max(4, Mathf.RoundToInt(leaderWidth / 9f));
            CreateLabel(
                row.transform,
                "Text_Leader",
                new string('.', dotCount),
                resolved.BodySize,
                TextRole.Body,
                TextAlignmentOptions.MidlineLeft,
                resolved.InkMuted,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(labelWidth + 8f, 0f),
                new Vector2(leaderWidth, size.y),
                resolved,
                FontStyles.Normal,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            valueText = CreateLabel(
                row.transform,
                "Text_Value",
                string.Empty,
                resolved.DataSize,
                TextRole.Data,
                TextAlignmentOptions.MidlineRight,
                resolved.InkDark,
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                Vector2.zero,
                new Vector2(valueWidth, size.y),
                resolved,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return valueText;
        }

        // ---------------------------------------------------------------
        // 12. Lista vertical con scroll (ScrollRect + Viewport + Scrollbar ambar)
        // ---------------------------------------------------------------
        public static GameObject CreateVerticalScrollContent(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            CampusUiThemeAsset theme,
            out RectTransform content)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject scrollGo = CreateUiObject(name, parent);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = anchorMin;
            scrollRt.anchorMax = anchorMax;
            scrollRt.pivot = new Vector2(0.5f, 0.5f);
            scrollRt.offsetMin = offsetMin;
            scrollRt.offsetMax = offsetMax;

            Image scrollBackground = scrollGo.AddComponent<Image>();
            scrollBackground.color = Color.clear;
            scrollBackground.raycastTarget = true;

            GameObject viewportGo = new GameObject(
                "Viewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = new Vector2(-18f, 0f);

            Image viewportBackground = viewportGo.GetComponent<Image>();
            viewportBackground.color = Color.clear;
            viewportBackground.raycastTarget = true;

            GameObject contentGo = new GameObject(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentGo.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = resolved.SectionSpacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject scrollbarGo = CreateUiObject("Scrollbar", scrollGo.transform);
            RectTransform scrollbarRt = scrollbarGo.GetComponent<RectTransform>();
            scrollbarRt.anchorMin = new Vector2(1f, 0f);
            scrollbarRt.anchorMax = new Vector2(1f, 1f);
            scrollbarRt.pivot = new Vector2(1f, 0.5f);
            scrollbarRt.anchoredPosition = new Vector2(-2f, 0f);
            scrollbarRt.sizeDelta = new Vector2(10f, -8f);

            Sprite pillSkin = resolved.PillSkin != null ? resolved.PillSkin : resolved.PanelSkin;
            Image scrollbarTrack = scrollbarGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                scrollbarTrack,
                pillSkin,
                resolved.ProgressTrackBackground,
                pillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            scrollbarTrack.raycastTarget = true;
            CampusUiTheme.ApplyBorder(scrollbarGo, resolved.BorderGranite, 1f);

            GameObject slidingArea = CreateUiObject("Sliding Area", scrollbarGo.transform);
            RectTransform slidingAreaRt = slidingArea.GetComponent<RectTransform>();
            slidingAreaRt.anchorMin = Vector2.zero;
            slidingAreaRt.anchorMax = Vector2.one;
            slidingAreaRt.offsetMin = new Vector2(2f, 2f);
            slidingAreaRt.offsetMax = new Vector2(-2f, -2f);

            GameObject handleGo = CreateUiObject("Handle", slidingArea.transform);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            Image handleImg = handleGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                handleImg,
                pillSkin,
                resolved.SignalAmber,
                pillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            handleImg.raycastTarget = true;

            Scrollbar scrollbar = scrollbarGo.AddComponent<Scrollbar>();
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.viewport = viewportRt;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            return scrollGo;
        }

        // ---------------------------------------------------------------
        // Primitivas internas del kit (independientes de los builders)
        // ---------------------------------------------------------------
        public static GameObject CreatePaperSurface(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            CampusUiThemeAsset theme)
        {
            theme.GetPanelStyle(PanelVariant.Paper, out Sprite paperSkin, out Color paperFill, out Color paperBorder);
            GameObject card = CreateSkinnedBorderedPanel(
                parent,
                name,
                paperSkin,
                paperFill,
                paperBorder,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                size,
                theme.BorderThickness);
            CampusUiTheme.ApplyHardShadow(card, theme.HardShadowColor, theme.HardShadowOffset);
            return card;
        }

        private static Image CreateLeftAccentStripe(GameObject card, CampusUiThemeAsset theme)
        {
            GameObject stripeGo = CreateUiObject("AccentStripe", card.transform);
            RectTransform stripeRt = stripeGo.GetComponent<RectTransform>();
            stripeRt.anchorMin = new Vector2(0f, 0f);
            stripeRt.anchorMax = new Vector2(0f, 1f);
            stripeRt.pivot = new Vector2(0f, 0.5f);
            stripeRt.anchoredPosition = new Vector2(2f, 0f);
            stripeRt.sizeDelta = new Vector2(LeftAccentWidth, -4f);

            Image stripe = stripeGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                stripe,
                theme.PillSkin,
                theme.BusGreen,
                theme.PillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            stripe.raycastTarget = false;
            return stripe;
        }

        // ---------------------------------------------------------------
        // 13. Diagrama de controles (teclas, flechas y etiquetas)
        // ---------------------------------------------------------------
        public static GameObject CreateControlsDiagram(Transform parent, CampusUiThemeAsset theme, Sprite keycapSkin)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject diagramGo = new GameObject("Diagram_Controls", typeof(RectTransform));
            diagramGo.transform.SetParent(parent, false);
            RectTransform diagramRt = diagramGo.GetComponent<RectTransform>();
            diagramRt.anchorMin = new Vector2(0.5f, 0f);
            diagramRt.anchorMax = new Vector2(0.5f, 1f);
            diagramRt.pivot = new Vector2(0.5f, 0.5f);
            diagramRt.anchoredPosition = Vector2.zero;
            diagramRt.sizeDelta = new Vector2(982f, 0f);

            Transform diagramParent = diagramGo.transform;

            // Keycaps — columna izquierda
            CreateDiagramKeycap(diagramParent, "Key_W", "W", new Vector2(300f, -166f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_S", "S", new Vector2(300f, -232f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_A", "A", new Vector2(236f, -232f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_D", "D", new Vector2(364f, -232f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_Space", "ESPACIO", new Vector2(300f, -374f), new Vector2(200f, 48f), 20f, resolved, keycapSkin);

            // Keycaps — columna derecha (3 niveles verticales sin solapes)
            CreateDiagramKeycap(diagramParent, "Key_E", "E", new Vector2(610f, -166f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_R", "R", new Vector2(674f, -166f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_H", "H", new Vector2(674f, -268f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);
            CreateDiagramKeycap(diagramParent, "Key_X", "X", new Vector2(674f, -354f), new Vector2(56f, 56f), 26f, resolved, keycapSkin);

            // Arrows — columna izquierda
            CreateDiagramArrow(diagramParent, "Arrow_W", new Vector2(300f, -106f), new Vector2(300f, -134f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_S", new Vector2(300f, -292f), new Vector2(300f, -264f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_A", new Vector2(172f, -232f), new Vector2(200f, -232f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_D", new Vector2(400f, -232f), new Vector2(428f, -232f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_Space", new Vector2(408f, -374f), new Vector2(438f, -374f), resolved.BusGreen);

            // Arrows — columna derecha
            CreateDiagramArrow(diagramParent, "Arrow_E", new Vector2(610f, -106f), new Vector2(610f, -134f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_R", new Vector2(710f, -166f), new Vector2(738f, -166f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_H", new Vector2(710f, -268f), new Vector2(738f, -268f), resolved.BusGreen);
            CreateDiagramArrow(diagramParent, "Arrow_X", new Vector2(710f, -354f), new Vector2(738f, -354f), resolved.BusGreen);

            // Labels — columna izquierda
            CreateDiagramLabel(diagramParent, "Label_W", "ACELERAR", new Vector2(300f, -86f), new Vector2(160f, 28f), 19f, TextAlignmentOptions.Center, resolved);
            CreateDiagramLabel(diagramParent, "Label_S", "FRENAR / MARCHA ATRÁS", new Vector2(300f, -312f), new Vector2(280f, 28f), 19f, TextAlignmentOptions.Center, resolved);
            CreateDiagramLabel(diagramParent, "Label_A", "GIRAR A LA\nIZQUIERDA", new Vector2(96f, -232f), new Vector2(140f, 48f), 18f, TextAlignmentOptions.Center, resolved);
            CreateDiagramLabel(diagramParent, "Label_D", "GIRAR A LA\nDERECHA", new Vector2(500f, -232f), new Vector2(130f, 48f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_Space", "FRENO DE MANO", new Vector2(515f, -374f), new Vector2(140f, 28f), 19f, TextAlignmentOptions.MidlineLeft, resolved);

            // Labels — columna derecha
            CreateDiagramLabel(diagramParent, "Label_E", "ABRIR / CERRAR\nPUERTAS", new Vector2(610f, -84f), new Vector2(180f, 48f), 18f, TextAlignmentOptions.Center, resolved);
            CreateDiagramLabel(diagramParent, "Label_R", "RECOLOCAR\nAUTOBÚS", new Vector2(815f, -166f), new Vector2(140f, 48f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_H", "CLAXON", new Vector2(785f, -268f), new Vector2(80f, 28f), 19f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_X", "LIMITADOR DE\nVELOCIDAD", new Vector2(825f, -354f), new Vector2(170f, 48f), 18f, TextAlignmentOptions.MidlineLeft, resolved);

            return diagramGo;
        }

        public static GameObject CreateControlsTabSelector(
            Transform cardParent,
            CampusUiThemeAsset theme,
            out Button keyboardTabBtn,
            out Button gamepadTabBtn)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject selectorGo = CreateUiObject("Selector_ControlsTabs", cardParent);
            RectTransform selectorRt = selectorGo.GetComponent<RectTransform>();
            selectorRt.anchorMin = new Vector2(1f, 1f);
            selectorRt.anchorMax = new Vector2(1f, 1f);
            selectorRt.pivot = new Vector2(1f, 1f);
            selectorRt.anchoredPosition = new Vector2(-24f, -14f);
            selectorRt.sizeDelta = new Vector2(236f, 40f);

            keyboardTabBtn = CreateControlsTabButton(selectorGo.transform, "Btn_TabKeyboard", "TECLADO", new Vector2(0f, 0f), resolved);
            gamepadTabBtn = CreateControlsTabButton(selectorGo.transform, "Btn_TabGamepad", "MANDO", new Vector2(124f, 0f), resolved);

            return selectorGo;
        }

        private static Button CreateControlsTabButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPosition,
            CampusUiThemeAsset theme)
        {
            GameObject btnGo = CreateUiObject(name, parent);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = new Vector2(112f, 40f);

            Sprite skin = theme.PillSkin != null ? theme.PillSkin : theme.ButtonSkin;
            Image bg = btnGo.AddComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                bg,
                skin,
                Color.white,
                skin != null ? Image.Type.Sliced : Image.Type.Simple);
            bg.raycastTarget = true;

            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = theme.HoverTransitionSeconds;
            btn.colors = colors;

            UiButtonHoverAnimator hoverAnimator = btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnimator.Configure(theme);

            CreateLabel(
                btnGo.transform,
                "Text_Label",
                label,
                18f,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);

            return btn;
        }

        public static GameObject CreateGamepadControlsDiagram(
            Transform parent,
            CampusUiThemeAsset theme,
            Sprite gamepadSilhouetteSprite)
        {
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            GameObject diagramGo = new GameObject("Diagram_GamepadControls", typeof(RectTransform));
            diagramGo.transform.SetParent(parent, false);
            RectTransform diagramRt = diagramGo.GetComponent<RectTransform>();
            diagramRt.anchorMin = new Vector2(0.5f, 0f);
            diagramRt.anchorMax = new Vector2(0.5f, 1f);
            diagramRt.pivot = new Vector2(0.5f, 0.5f);
            diagramRt.anchoredPosition = Vector2.zero;
            diagramRt.sizeDelta = new Vector2(982f, 0f);

            Transform diagramParent = diagramGo.transform;

            // Silueta centrada del mando (aspecto 512:360 -> 368x259)
            GameObject silhouetteGo = CreateUiObject("Image_GamepadSilhouette", diagramParent);
            RectTransform silRt = silhouetteGo.GetComponent<RectTransform>();
            silRt.anchorMin = new Vector2(0f, 1f);
            silRt.anchorMax = new Vector2(0f, 1f);
            silRt.pivot = new Vector2(0.5f, 0.5f);
            silRt.anchoredPosition = new Vector2(491f, -228f);
            silRt.sizeDelta = new Vector2(368f, 259f);

            Image silImg = silhouetteGo.AddComponent<Image>();
            silImg.sprite = gamepadSilhouetteSprite;
            silImg.preserveAspect = true;
            silImg.color = Color.white;
            silImg.raycastTarget = false;

            Color arrowGreen = new Color(0x2B / 255f, 0x6A / 255f, 0x4A / 255f, 1f);
            Color haloCream = new Color(0xEA / 255f, 0xE3 / 255f, 0xD2 / 255f, 1f);

            // Flechas — lado izquierdo
            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_LeftTrigger",
                new[] { new Vector2(282f, -124f), new Vector2(372f, -124f) },
                arrowGreen,
                haloCream,
                false);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_DpadUp",
                new[] { new Vector2(399f, -166f), new Vector2(399f, -152f), new Vector2(282f, -152f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_DpadLeft",
                new[] { new Vector2(373f, -183.5f), new Vector2(282f, -183.5f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_DpadDown",
                new[] { new Vector2(399f, -201f), new Vector2(399f, -225f), new Vector2(282f, -225f) },
                arrowGreen,
                haloCream,
                true);

            // Flechas — sticks inferiores (con quiebro simétrico hacia fuera para evitar solape de etiquetas)
            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_LeftStick",
                new[] { new Vector2(445f, -258f), new Vector2(445f, -340f), new Vector2(415f, -370f), new Vector2(415f, -378f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_RightStick",
                new[] { new Vector2(537f, -258f), new Vector2(537f, -340f), new Vector2(567f, -370f), new Vector2(567f, -378f) },
                arrowGreen,
                haloCream,
                true);

            // Flechas — superior y lado derecho
            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_Start",
                new[] { new Vector2(517f, -167f), new Vector2(517f, -80f), new Vector2(690f, -80f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_RightTrigger",
                new[] { new Vector2(690f, -124f), new Vector2(610f, -124f) },
                arrowGreen,
                haloCream,
                false);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_FaceTop",
                new[] { new Vector2(585f, -157f), new Vector2(598f, -152f), new Vector2(690f, -152f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_FaceRight",
                new[] { new Vector2(614f, -183.5f), new Vector2(690f, -183.5f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_FaceBottom",
                new[] { new Vector2(586f, -213f), new Vector2(608f, -236f), new Vector2(690f, -236f) },
                arrowGreen,
                haloCream,
                true);

            CreateDiagramPolylineArrow(
                diagramParent,
                "Arrow_FaceLeft",
                new[] { new Vector2(557f, -193f), new Vector2(557f, -264f), new Vector2(573f, -280f), new Vector2(690f, -280f) },
                arrowGreen,
                haloCream,
                true);

            // 12 Etiquetas alineadas con el tramo horizontal/vertical de cada flecha
            CreateDiagramLabel(diagramParent, "Label_LeftTrigger", "FRENAR / MARCHA ATRÁS\nGATILLO IZQUIERDO", new Vector2(145f, -124f), new Vector2(250f, 44f), 18f, TextAlignmentOptions.MidlineRight, resolved);
            CreateDiagramLabel(diagramParent, "Label_DpadUp", "RECOLOCAR AUTOBÚS", new Vector2(145f, -152f), new Vector2(250f, 26f), 18f, TextAlignmentOptions.MidlineRight, resolved);
            CreateDiagramLabel(diagramParent, "Label_DpadLeft", "NAVEGAR POR EL MENÚ", new Vector2(145f, -183.5f), new Vector2(250f, 28f), 18f, TextAlignmentOptions.MidlineRight, resolved);
            CreateDiagramLabel(diagramParent, "Label_DpadDown", "ZOOM", new Vector2(145f, -225f), new Vector2(250f, 26f), 18f, TextAlignmentOptions.MidlineRight, resolved);

            CreateDiagramLabel(diagramParent, "Label_LeftStick", "VOLANTE DEL BUS", new Vector2(415f, -396f), new Vector2(180f, 26f), 18f, TextAlignmentOptions.Center, resolved);
            CreateDiagramLabel(diagramParent, "Label_RightStick", "CÁMARA", new Vector2(567f, -396f), new Vector2(130f, 26f), 18f, TextAlignmentOptions.Center, resolved);

            CreateDiagramLabel(diagramParent, "Label_Start", "MENÚ DE PAUSA (START)", new Vector2(825f, -80f), new Vector2(250f, 26f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_RightTrigger", "ACELERAR\nGATILLO DERECHO", new Vector2(825f, -124f), new Vector2(250f, 44f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_FaceTop", "CLAXON", new Vector2(825f, -152f), new Vector2(250f, 26f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_FaceRight", "FRENO DE MANO\n/ VOLVER", new Vector2(825f, -183.5f), new Vector2(250f, 44f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_FaceBottom", "LIMITADOR DE VELOCIDAD\n/ ACEPTAR", new Vector2(825f, -236f), new Vector2(250f, 44f), 18f, TextAlignmentOptions.MidlineLeft, resolved);
            CreateDiagramLabel(diagramParent, "Label_FaceLeft", "ABRIR LA PUERTA", new Vector2(825f, -280f), new Vector2(250f, 26f), 18f, TextAlignmentOptions.MidlineLeft, resolved);

            return diagramGo;
        }

        public static ControlsTabSwitcher AttachControlsTabsAndDiagrams(
            GameObject cardRoot,
            CampusUiThemeAsset theme,
            Sprite keycapSkin,
            Sprite gamepadSilhouette)
        {
            if (cardRoot == null)
            {
                return null;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            Transform cardTransform = cardRoot.transform;

            for (int i = cardTransform.childCount - 1; i >= 0; i--)
            {
                Transform child = cardTransform.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (child.name == "Selector_ControlsTabs" ||
                    child.name == "Diagram_Controls" ||
                    child.name == "Diagram_GamepadControls")
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            GameObject keyboardDiagram = CreateControlsDiagram(cardTransform, resolved, keycapSkin);
            GameObject gamepadDiagram = CreateGamepadControlsDiagram(cardTransform, resolved, gamepadSilhouette);
            CreateControlsTabSelector(cardTransform, resolved, out Button keyboardTabBtn, out Button gamepadTabBtn);

            ControlsTabSwitcher switcher = cardRoot.GetComponent<ControlsTabSwitcher>();
            if (switcher == null)
            {
                switcher = cardRoot.AddComponent<ControlsTabSwitcher>();
            }

            switcher.Configure(keyboardTabBtn, gamepadTabBtn, keyboardDiagram, gamepadDiagram, resolved);
            return switcher;
        }

        private static void CreateDiagramPolylineArrow(
            Transform parent,
            string name,
            Vector2[] points,
            Color arrowColor,
            Color haloColor,
            bool withHalo)
        {
            if (points == null || points.Length < 2)
            {
                return;
            }

            GameObject arrowGo = new GameObject(name, typeof(RectTransform));
            arrowGo.transform.SetParent(parent, false);
            RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0f, 1f);
            arrowRt.anchorMax = new Vector2(0f, 1f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = Vector2.zero;
            arrowRt.sizeDelta = Vector2.zero;

            const float thickness = 2.5f;
            const float haloThickness = thickness + 3f;
            const float headLength = 7f;
            const float headAngle = 140f;

            Vector2 lastStart = points[points.Length - 2];
            Vector2 lastEnd = points[points.Length - 1];
            Vector2 lastDelta = lastEnd - lastStart;
            float lastAngle = Mathf.Atan2(lastDelta.y, lastDelta.x) * Mathf.Rad2Deg;

            if (withHalo)
            {
                for (int i = 0; i < points.Length - 1; i++)
                {
                    Vector2 delta = points[i + 1] - points[i];
                    float len = delta.magnitude;
                    float ang = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    CreateDiagramSegment(arrowGo.transform, $"HaloSeg_{i}", points[i], len, haloThickness, ang, haloColor);
                }

                CreateDiagramSegment(arrowGo.transform, "HaloTipA", lastEnd, headLength, haloThickness, lastAngle + headAngle, haloColor);
                CreateDiagramSegment(arrowGo.transform, "HaloTipB", lastEnd, headLength, haloThickness, lastAngle - headAngle, haloColor);
            }

            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 delta = points[i + 1] - points[i];
                float len = delta.magnitude;
                float ang = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                CreateDiagramSegment(arrowGo.transform, $"Seg_{i}", points[i], len, thickness, ang, arrowColor);
            }

            CreateDiagramSegment(arrowGo.transform, "TipA", lastEnd, headLength, thickness, lastAngle + headAngle, arrowColor);
            CreateDiagramSegment(arrowGo.transform, "TipB", lastEnd, headLength, thickness, lastAngle - headAngle, arrowColor);
        }

        private static void CreateDiagramKeycap(
            Transform parent,
            string name,
            string label,
            Vector2 center,
            Vector2 size,
            float fontSize,
            CampusUiThemeAsset theme,
            Sprite keycapSkin)
        {
            Vector2 topLeftAnchor = new Vector2(0f, 1f);
            Vector2 centerPivot = new Vector2(0.5f, 0.5f);

            GameObject keyGo = CreateSkinnedBorderedPanel(
                parent,
                name,
                keycapSkin,
                theme.SurfaceElevated,
                theme.BorderGranite,
                topLeftAnchor,
                topLeftAnchor,
                centerPivot,
                center,
                size,
                1.2f,
                keycapSkin != null ? Image.Type.Sliced : Image.Type.Simple);

            Image keyImg = keyGo.GetComponent<Image>();
            if (keyImg != null)
            {
                keyImg.raycastTarget = false;
            }

            CampusUiTheme.ApplyHardShadow(keyGo, theme.HardShadowColor, theme.HardShadowOffset);

            CreateLabel(
                keyGo.transform,
                $"Text_{name}",
                label,
                fontSize,
                TextRole.Label,
                TextAlignmentOptions.Center,
                theme.TextOnDark,
                Vector2.zero,
                Vector2.one,
                centerPivot,
                Vector2.zero,
                Vector2.zero,
                theme,
                FontStyles.Bold,
                TextWrappingModes.NoWrap,
                TextOverflowModes.Overflow);
        }

        private static void CreateDiagramArrow(
            Transform parent,
            string name,
            Vector2 start,
            Vector2 end,
            Color color)
        {
            GameObject arrowGo = new GameObject(name, typeof(RectTransform));
            arrowGo.transform.SetParent(parent, false);
            RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0f, 1f);
            arrowRt.anchorMax = new Vector2(0f, 1f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = Vector2.zero;
            arrowRt.sizeDelta = Vector2.zero;

            Vector2 delta = end - start;
            float length = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            const float thickness = 2.5f;
            const float headLength = 7f;
            const float headAngle = 140f;

            CreateDiagramSegment(arrowGo.transform, "Shaft", start, length, thickness, angle, color);
            CreateDiagramSegment(arrowGo.transform, "TipA", end, headLength, thickness, angle + headAngle, color);
            CreateDiagramSegment(arrowGo.transform, "TipB", end, headLength, thickness, angle - headAngle, color);
        }

        private static void CreateDiagramSegment(
            Transform parent,
            string name,
            Vector2 origin,
            float length,
            float thickness,
            float angleDeg,
            Color color)
        {
            GameObject segGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            segGo.transform.SetParent(parent, false);

            RectTransform rt = segGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = origin;
            rt.sizeDelta = new Vector2(length, thickness);
            rt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            Image img = segGo.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static void CreateDiagramLabel(
            Transform parent,
            string name,
            string text,
            Vector2 center,
            Vector2 size,
            float fontSize,
            TextAlignmentOptions alignment,
            CampusUiThemeAsset theme)
        {
            Vector2 topLeftAnchor = new Vector2(0f, 1f);
            Vector2 centerPivot = new Vector2(0.5f, 0.5f);

            CreateLabel(
                parent,
                name,
                text,
                fontSize,
                TextRole.Label,
                alignment,
                theme.InkDark,
                topLeftAnchor,
                topLeftAnchor,
                centerPivot,
                center,
                size,
                theme,
                FontStyles.Bold,
                TextWrappingModes.Normal,
                TextOverflowModes.Overflow);
        }

        public static Button CreateCircularBackButton(
            Transform parent,
            string name,
            Sprite icon,
            CampusUiThemeAsset theme,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float iconSize)
        {
            GameObject btnGo = CreateUiObject(name, parent);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Button button;
            if (theme.SealRingSprite != null)
            {
                Image ring = btnGo.AddComponent<Image>();
                ring.sprite = theme.SealRingSprite;
                ring.type = Image.Type.Simple;
                ring.preserveAspect = true;
                ring.color = theme.BorderGranite;
                ring.raycastTarget = true;

                button = btnGo.AddComponent<Button>();
                button.targetGraphic = ring;
                button.transition = Selectable.Transition.ColorTint;
                ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = Color.Lerp(Color.white, theme.TextOnDark, 0.25f);
                colors.pressedColor = Color.Lerp(Color.white, theme.SurfaceBase, 0.35f);
                colors.selectedColor = Color.white;
                colors.disabledColor = theme.ButtonDisabledBackground;
                colors.colorMultiplier = 1f;
                colors.fadeDuration = theme.HoverTransitionSeconds;
                button.colors = colors;
            }
            else
            {
                Sprite fallbackSkin = theme.OutlineButtonSkin != null
                    ? theme.OutlineButtonSkin
                    : theme.ButtonSkin;
                Image image = btnGo.AddComponent<Image>();
                CampusUiTheme.ApplyImageSkin(image, fallbackSkin, Color.white);
                image.raycastTarget = true;

                button = btnGo.AddComponent<Button>();
                CampusUiTheme.ApplyButtonRole(button, ButtonRole.Neutral, theme);
            }

            CreateIcon(
                btnGo.transform,
                "Icon",
                icon,
                theme.TextMutedOnDark,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(iconSize, iconSize));

            UiButtonHoverAnimator hoverAnimator = btnGo.GetComponent<UiButtonHoverAnimator>()
                ?? btnGo.AddComponent<UiButtonHoverAnimator>();
            hoverAnimator.Configure(theme);

            button.navigation = new Navigation { mode = Navigation.Mode.None };

            return button;
        }

        private static GameObject CreateSkinnedBorderedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color backgroundColor,
            Color borderColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            float borderThickness,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreateSkinnedPanel(
                parent,
                name,
                skin,
                backgroundColor,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta,
                imageType);
            CampusUiTheme.ApplyBorder(panelGo, borderColor, borderThickness);
            return panelGo;
        }

        private static GameObject CreateSkinnedPanel(
            Transform parent,
            string name,
            Sprite skin,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            Image.Type imageType = Image.Type.Sliced)
        {
            GameObject panelGo = CreatePanel(
                parent,
                name,
                color,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                sizeDelta);
            Image image = panelGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(image, skin, color, imageType);
            return panelGo;
        }

        private static GameObject CreatePanel(
            Transform parent,
            string name,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject panelGo = CreateUiObject(name, parent);
            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image image = panelGo.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return panelGo;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent,
            string name,
            string initialText,
            float fontSize,
            TextRole role,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            CampusUiThemeAsset theme,
            FontStyles fontStyle,
            TextWrappingModes wrapping,
            TextOverflowModes overflow)
        {
            GameObject textGo = CreateUiObject(name, parent);
            RectTransform rt = textGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI label = textGo.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = theme.GetFont(role);
            if (font != null)
            {
                label.font = font;
            }

            label.text = initialText;
            label.fontSize = Mathf.Max(theme.MinTextSize, fontSize);
            label.fontStyle = fontStyle;
            label.alignment = alignment;
            label.color = color;
            label.textWrappingMode = wrapping;
            label.overflowMode = overflow;
            label.raycastTarget = false;
            return label;
        }

        private static Image CreateIcon(
            Transform parent,
            string name,
            Sprite sprite,
            Color tint,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject iconGo = CreateUiObject(name, parent);
            RectTransform rt = iconGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image icon = iconGo.AddComponent<Image>();
            icon.sprite = sprite;
            icon.color = tint;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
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
    }
}
