using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class ThemedIcon : MonoBehaviour
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private IconTone _tone = IconTone.OnDark;

        private Image _image;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public IconTone Tone => _tone;

        public Image ImageComponent
        {
            get
            {
                EnsureCached();
                return _image;
            }
        }

        private void Awake()
        {
            EnsureCached();
            ApplyTheme(_theme);
        }

        private void OnValidate()
        {
            EnsureCached();
            ApplyTheme(_theme);
        }

        public void Configure(CampusUiThemeAsset theme, IconTone tone, Sprite sprite = null)
        {
            _theme = theme;
            _tone = tone;
            EnsureCached();
            if (sprite != null && _image != null)
            {
                _image.sprite = sprite;
            }

            ApplyTheme(theme);
        }

        public void SetSprite(Sprite sprite)
        {
            EnsureCached();
            if (_image != null)
            {
                _image.sprite = sprite;
                _image.preserveAspect = true;
            }
        }

        public void ApplyTheme(CampusUiThemeAsset theme = null)
        {
            if (theme != null)
            {
                _theme = theme;
            }

            EnsureCached();
            if (_image == null)
            {
                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(_theme);
            _image.preserveAspect = true;
            _image.color = resolved.GetIconColor(_tone);
        }

        private void EnsureCached()
        {
            if (_image == null)
            {
                _image = GetComponent<Image>();
            }
        }
    }
}
