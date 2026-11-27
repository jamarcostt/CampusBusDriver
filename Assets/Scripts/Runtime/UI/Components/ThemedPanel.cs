using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class ThemedPanel : MonoBehaviour
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private PanelVariant _variant = PanelVariant.Panel;
        [SerializeField] private bool _useBorder = true;
        [SerializeField] private bool _useHardShadow = true;
        [SerializeField] private float _overrideBorderThickness = -1f;

        private Image _image;
        private Outline _outline;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public PanelVariant Variant => _variant;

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

        public void Configure(
            CampusUiThemeAsset theme,
            PanelVariant variant,
            bool useBorder = true,
            bool useHardShadow = true)
        {
            _theme = theme;
            _variant = variant;
            _useBorder = useBorder;
            _useHardShadow = useHardShadow;
            ApplyTheme(theme);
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
            resolved.GetPanelStyle(_variant, out Sprite skin, out Color fillColor, out Color borderColor);

            if (_image != null)
            {
                CampusUiTheme.ApplyImageSkin(
                    _image,
                    skin,
                    fillColor,
                    skin != null ? Image.Type.Sliced : Image.Type.Simple);
            }

            float thickness = _overrideBorderThickness > 0f
                ? _overrideBorderThickness
                : resolved.BorderThickness;

            if (_useBorder)
            {
                _outline = CampusUiTheme.ApplyBorder(gameObject, borderColor, thickness, allowAddOutline);
            }
            else if (_outline != null)
            {
                _outline.enabled = false;
            }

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
        }

        private void EnsureCached()
        {
            if (_image == null)
            {
                _image = GetComponent<Image>();
            }

            if (_outline == null)
            {
                _outline = GetComponent<Outline>();
            }
        }
    }
}
