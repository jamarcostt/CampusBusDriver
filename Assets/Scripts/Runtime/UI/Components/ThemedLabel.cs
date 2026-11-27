using TMPro;
using UnityEngine;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class ThemedLabel : MonoBehaviour
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private TextRole _role = TextRole.Body;
        [SerializeField] private LabelTone _tone = LabelTone.OnDark;
        [SerializeField] private float _sizeOverride;

        private TMP_Text _text;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public TextRole Role => _role;
        public LabelTone Tone => _tone;

        public TMP_Text TextComponent
        {
            get
            {
                EnsureCached();
                return _text;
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

        public void Configure(
            CampusUiThemeAsset theme,
            TextRole role,
            LabelTone tone,
            float sizeOverride = 0f)
        {
            _theme = theme;
            _role = role;
            _tone = tone;
            _sizeOverride = sizeOverride;
            ApplyTheme(theme);
        }

        public void SetText(string value)
        {
            EnsureCached();
            if (_text != null)
            {
                _text.text = value ?? string.Empty;
            }
        }

        public void ApplyTheme(CampusUiThemeAsset theme = null)
        {
            if (theme != null)
            {
                _theme = theme;
            }

            EnsureCached();
            CampusUiTheme.ApplyTextStyle(_text, _role, _tone, _theme, _sizeOverride);
        }

        private void EnsureCached()
        {
            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }
        }
    }
}
