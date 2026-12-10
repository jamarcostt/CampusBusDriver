using System;
using CampusBusDriver.Runtime.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    [RequireComponent(typeof(Image))]
    public sealed class ThemedButton : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private ButtonRole _role = ButtonRole.Primary;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Image _icon;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _hoverClip;
        [SerializeField] private AudioClip _clickClip;
        [SerializeField] private bool _simulatedHoverForPreview;
        [SerializeField] private bool _preserveExistingColors;

        private Button _button;
        private Image _image;
        private RectTransform _rectTransform;

        private bool _isHovered;
        private bool _isPressed;
        private bool _lastInteractable = true;
        private float _targetScale = 1f;
        private float _startScale = 1f;
        private float _scaleElapsed;
        private float _scaleDuration = 0.1f;

        public event Action OnHoverSound;
        public event Action OnClickSound;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public ButtonRole Role => _role;

        public Button Button
        {
            get
            {
                EnsureCached();
                return _button;
            }
        }

        private void Awake()
        {
            EnsureCached();
            if (_button != null)
            {
                _button.onClick.AddListener(HandleButtonClicked);
                _lastInteractable = _button.interactable;
            }

            ApplyTheme(_theme);
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleButtonClicked);
            }
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;
            _targetScale = 1f;
            _startScale = 1f;
            _scaleElapsed = _scaleDuration;

            if (_rectTransform != null)
            {
                _rectTransform.localScale = Vector3.one;
            }

            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        private void OnValidate()
        {
            EnsureCached();
            ApplyThemeInternal(_theme, allowAddComponent: false);
        }

        private void Update()
        {
            if (_button != null && _button.interactable != _lastInteractable)
            {
                _lastInteractable = _button.interactable;
                if (!_lastInteractable)
                {
                    _isHovered = false;
                    _isPressed = false;
                }

                if (!_preserveExistingColors)
                {
                    ApplyForegroundColors(Theme);
                }

                UpdateScaleTarget();
            }

            if (_rectTransform == null || _scaleElapsed >= _scaleDuration)
            {
                return;
            }

            _scaleElapsed += Time.unscaledDeltaTime;
            float normalized = Mathf.Clamp01(_scaleElapsed / _scaleDuration);
            float curved = Theme.HoverCurve.Evaluate(normalized);
            float currentScale = Mathf.LerpUnclamped(_startScale, _targetScale, curved);
            _rectTransform.localScale = new Vector3(currentScale, currentScale, 1f);
        }

        public void Configure(
            CampusUiThemeAsset theme,
            ButtonRole role,
            TMP_Text label = null,
            Image icon = null)
        {
            _theme = theme;
            _role = role;
            if (label != null)
            {
                _label = label;
            }

            if (icon != null)
            {
                _icon = icon;
            }

            ApplyTheme(theme);
        }

        public void ConfigureHoverOnly(CampusUiThemeAsset theme)
        {
            _theme = theme;
            _preserveExistingColors = true;
            EnsureCached();
            if (_button != null)
            {
                _lastInteractable = _button.interactable;
            }
            UpdateScaleTarget();
        }

        public void SetInteractable(bool interactable)
        {
            EnsureCached();
            if (_button != null)
            {
                _button.interactable = interactable;
                _lastInteractable = interactable;
            }

            if (!interactable)
            {
                _isHovered = false;
                _isPressed = false;
                if (_rectTransform != null)
                {
                    _rectTransform.localScale = Vector3.one;
                }
            }

            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void SetSimulatedHoverForPreview(bool hovered)
        {
            EnsureCached();
            _simulatedHoverForPreview = hovered;
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            UpdateScaleTarget();
        }

        public void ApplyTheme(CampusUiThemeAsset theme = null)
        {
            if (theme != null)
            {
                _theme = theme;
            }

            EnsureCached();
            ApplyThemeInternal(_theme, allowAddComponent: true);
        }

        private void ApplyThemeInternal(CampusUiThemeAsset theme, bool allowAddComponent)
        {
            if (_preserveExistingColors)
            {
                if (_button != null)
                {
                    _lastInteractable = _button.interactable;
                }

                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            if (_button != null)
            {
                CampusUiTheme.ApplyButtonRole(_button, _role, resolved, allowAddComponent);
                _lastInteractable = _button.interactable;
            }

            ApplyForegroundColors(resolved);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isHovered = true;
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            UpdateScaleTarget();

            OnHoverSound?.Invoke();
            if (_audioSource != null && _hoverClip != null)
            {
                _audioSource.PlayOneShot(_hoverClip);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            UpdateScaleTarget();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isPressed = true;
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            UpdateScaleTarget();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            UpdateScaleTarget();
        }

        private void HandleButtonClicked()
        {
            if (_button == null || !_button.interactable)
            {
                return;
            }

            OnClickSound?.Invoke();
            if (_audioSource != null && _clickClip != null)
            {
                _audioSource.PlayOneShot(_clickClip, CareerManager.ActiveSfxVolume);
            }
            else
            {
                CampusUiThemeAsset.PlayClickSound(_clickClip, Theme);
            }
        }

        private void ApplyForegroundColors(CampusUiThemeAsset resolved)
        {
            bool interactable = _button == null || _button.interactable;
            bool isHighlighted = interactable && (_isHovered || _isPressed || _simulatedHoverForPreview);
            Color fgColor = resolved.GetButtonForegroundColor(_role, isHighlighted, interactable);

            if (_label != null)
            {
                TMP_FontAsset font = resolved.GetFont(TextRole.Label);
                if (font != null)
                {
                    _label.font = font;
                }

                _label.fontSize = Mathf.Max(resolved.MinTextSize, resolved.LabelSize);
                _label.color = fgColor;
            }

            if (_icon != null)
            {
                _icon.preserveAspect = true;
                _icon.color = fgColor;
            }
        }

        private void UpdateScaleTarget()
        {
            CampusUiThemeAsset resolved = Theme;
            bool interactable = _button != null && _button.interactable;

            float desiredScale = 1f;
            float duration = resolved.HoverTransitionSeconds;

            if (interactable)
            {
                if (_isPressed)
                {
                    desiredScale = resolved.PressScale;
                    duration = resolved.PressTransitionSeconds;
                }
                else if (_isHovered || _simulatedHoverForPreview)
                {
                    desiredScale = resolved.HoverScale;
                    duration = resolved.HoverTransitionSeconds;
                }
            }

            if (Mathf.Approximately(desiredScale, _targetScale))
            {
                return;
            }

            _startScale = _rectTransform != null ? _rectTransform.localScale.x : 1f;
            _targetScale = desiredScale;
            _scaleDuration = Mathf.Max(0.01f, duration);
            _scaleElapsed = 0f;
        }

        private void EnsureCached()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }

            if (_image == null)
            {
                _image = GetComponent<Image>();
            }

            if (_rectTransform == null)
            {
                _rectTransform = transform as RectTransform;
            }

            if (_label == null)
            {
                _label = GetComponentInChildren<TMP_Text>(true);
            }
        }
    }
}
