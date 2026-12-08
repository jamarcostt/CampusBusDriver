using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class LedDotMatrixDisplay : MonoBehaviour
    {
        private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es-ES");

        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private TMP_Text _displayText;
        [SerializeField] private Image _innerFrame;
        [SerializeField] private Image _dotGridOverlay;
        [SerializeField] private float _fontSizeOverride;

        private Image _housingImage;
        private Outline _housingOutline;
        private string _lastRawText;
        private bool _hasLastRawText;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public string CurrentText => _displayText != null ? _displayText.text : string.Empty;

        private void Awake()
        {
            EnsureCached();
            ApplyTheme(_theme);
        }

        private void OnValidate()
        {
            EnsureCached();
            ApplyThemeInternal(_theme, allowAddOutline: false);
        }

        public void ConfigureReferences(
            CampusUiThemeAsset theme,
            TMP_Text displayText,
            Image innerFrame = null,
            Image dotGridOverlay = null,
            float fontSizeOverride = 0f)
        {
            _theme = theme;
            _displayText = displayText;
            _innerFrame = innerFrame;
            if (dotGridOverlay != null)
            {
                _dotGridOverlay = dotGridOverlay;
            }
            _fontSizeOverride = fontSizeOverride;

            ApplyTheme(theme);
        }

        public void SetDisplayText(string text)
        {
            if (_hasLastRawText && string.Equals(_lastRawText, text, StringComparison.Ordinal))
            {
                return;
            }

            EnsureCached();
            if (_displayText != null)
            {
                _displayText.text = string.IsNullOrEmpty(text)
                    ? string.Empty
                    : text.ToUpper(SpanishCulture);
            }

            _lastRawText = text;
            _hasLastRawText = true;
        }

        public void ApplyTheme(CampusUiThemeAsset theme = null)
        {
            if (theme != null)
            {
                _theme = theme;
            }

            EnsureCached();
            ApplyThemeInternal(_theme, allowAddOutline: true);
        }

        private void ApplyThemeInternal(CampusUiThemeAsset theme, bool allowAddOutline)
        {
            _hasLastRawText = false;
            _lastRawText = null;
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            resolved.GetPanelStyle(
                PanelVariant.LedHousing,
                out Sprite housingSkin,
                out Color housingColor,
                out Color borderColor);

            if (_housingImage != null)
            {
                CampusUiTheme.ApplyImageSkin(
                    _housingImage,
                    housingSkin,
                    housingColor,
                    housingSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            }

            _housingOutline = CampusUiTheme.ApplyBorder(
                gameObject,
                borderColor,
                resolved.BorderThickness,
                allowAddOutline);

            if (_innerFrame != null)
            {
                CampusUiTheme.ApplyImageSkin(
                    _innerFrame,
                    resolved.LedHousingSkin,
                    resolved.LedHousingDark,
                    resolved.LedHousingSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            }

            if (_dotGridOverlay != null && resolved.LedDotPatternSprite != null)
            {
                _dotGridOverlay.sprite = resolved.LedDotPatternSprite;
                _dotGridOverlay.type = Image.Type.Tiled;
                _dotGridOverlay.pixelsPerUnitMultiplier = 2f;
                _dotGridOverlay.color = new Color(1f, 1f, 1f, 0.15f);
                _dotGridOverlay.raycastTarget = false;
            }

            if (_displayText != null && !string.IsNullOrEmpty(_displayText.text))
            {
                _displayText.text = _displayText.text.ToUpper(SpanishCulture);
            }

            CampusUiTheme.ApplyTextStyle(_displayText, TextRole.Led, LabelTone.Amber, resolved);
            if (_displayText != null && _fontSizeOverride > 0f)
            {
                _displayText.fontSize = _fontSizeOverride;
            }
        }

        private void EnsureCached()
        {
            if (_housingImage == null)
            {
                _housingImage = GetComponent<Image>();
            }

            if (_housingOutline == null)
            {
                _housingOutline = GetComponent<Outline>();
            }

            if (_displayText == null)
            {
                _displayText = GetComponentInChildren<TMP_Text>(true);
            }
        }
    }
}
