using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class PaperCardWidget : MonoBehaviour
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private Image _topStripe;
        [SerializeField] private Image _sealRing;
        [SerializeField] private Image _sealIcon;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;
        [SerializeField] private TMP_Text _bodyText;
        [SerializeField] private bool _showTopStripe = true;
        [SerializeField] private bool _showSeal = true;
        [SerializeField] private bool _useHardShadow = true;

        private Image _paperBackground;
        private Outline _borderOutline;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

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
            Image topStripe,
            Image sealRing,
            Image sealIcon,
            TMP_Text titleText,
            TMP_Text subtitleText,
            TMP_Text bodyText,
            bool showTopStripe = true,
            bool showSeal = true,
            bool useHardShadow = true)
        {
            _theme = theme;
            _topStripe = topStripe;
            _sealRing = sealRing;
            _sealIcon = sealIcon;
            _titleText = titleText;
            _subtitleText = subtitleText;
            _bodyText = bodyText;
            _showTopStripe = showTopStripe;
            _showSeal = showSeal;
            _useHardShadow = useHardShadow;
            ApplyTheme(theme);
        }

        public void SetContent(string title, string subtitle, string body, Sprite sealIcon = null)
        {
            if (_titleText != null)
            {
                _titleText.text = title ?? string.Empty;
            }

            if (_subtitleText != null)
            {
                _subtitleText.text = subtitle ?? string.Empty;
            }

            if (_bodyText != null)
            {
                _bodyText.text = body ?? string.Empty;
            }

            if (_sealIcon != null && sealIcon != null)
            {
                _sealIcon.sprite = sealIcon;
                _sealIcon.preserveAspect = true;
            }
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
            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            resolved.GetPanelStyle(PanelVariant.Paper, out Sprite paperSkin, out Color fillColor, out Color borderColor);

            if (_paperBackground != null)
            {
                CampusUiTheme.ApplyImageSkin(
                    _paperBackground,
                    paperSkin,
                    fillColor,
                    paperSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            }

            _borderOutline = CampusUiTheme.ApplyBorder(
                gameObject,
                borderColor,
                resolved.BorderThickness,
                allowAddOutline);

            if (_useHardShadow)
            {
                CampusUiTheme.ApplyHardShadow(
                    gameObject,
                    resolved.HardShadowColor,
                    resolved.HardShadowOffset,
                    allowAddOutline);
            }
            else
            {
                CampusUiTheme.DisableHardShadow(gameObject);
            }

            if (_topStripe != null)
            {
                _topStripe.gameObject.SetActive(_showTopStripe);
                _topStripe.color = resolved.BusGreen;
            }

            if (_sealRing != null)
            {
                _sealRing.gameObject.SetActive(_showSeal);
                if (resolved.SealRingSprite != null)
                {
                    _sealRing.sprite = resolved.SealRingSprite;
                    _sealRing.type = Image.Type.Simple;
                }

                _sealRing.preserveAspect = true;
                _sealRing.color = resolved.OchreAccent;
            }

            if (_sealIcon != null)
            {
                _sealIcon.gameObject.SetActive(_showSeal);
                _sealIcon.preserveAspect = true;
                _sealIcon.color = resolved.OchreAccent;
            }

            CampusUiTheme.ApplyTextStyle(_titleText, TextRole.SectionHeader, LabelTone.OnPaper, resolved);
            CampusUiTheme.ApplyTextStyle(_subtitleText, TextRole.Label, LabelTone.MutedOnPaper, resolved);
            CampusUiTheme.ApplyTextStyle(_bodyText, TextRole.Body, LabelTone.OnPaper, resolved);
        }

        private void EnsureCached()
        {
            if (_paperBackground == null)
            {
                _paperBackground = GetComponent<Image>();
            }

            if (_borderOutline == null)
            {
                _borderOutline = GetComponent<Outline>();
            }
        }
    }
}
