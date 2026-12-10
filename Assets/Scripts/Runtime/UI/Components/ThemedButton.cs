using System;
using CampusBusDriver.Runtime.Input;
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
        IPointerUpHandler,
        ISelectHandler,
        IDeselectHandler,
        ISubmitHandler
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

        private readonly UiButtonFeedbackMotor _motor = new UiButtonFeedbackMotor();
        private Button _button;
        private Image _image;
        private RectTransform _rectTransform;

        private bool _isHovered;
        private bool _isSelected;
        private bool _isPressed;
        private bool _lastInteractable = true;
        private bool _motorInitialized;
        private bool _clickBound;
        private bool _modeSubscribed;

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
            EnsureMotorInitialized();
            if (_button != null)
            {
                if (!_clickBound)
                {
                    _button.onClick.AddListener(HandleButtonClicked);
                    _clickBound = true;
                }
                _lastInteractable = _button.interactable;
            }

            ApplyTheme(_theme);
        }

        private void OnEnable()
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (!_modeSubscribed)
            {
                InputDeviceModeTracker.OnModeChanged += HandleInputModeChanged;
                _modeSubscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_modeSubscribed)
            {
                InputDeviceModeTracker.OnModeChanged -= HandleInputModeChanged;
                _modeSubscribed = false;
            }

            if (_button != null && _clickBound)
            {
                _button.onClick.RemoveListener(HandleButtonClicked);
                _clickBound = false;
            }
        }

        private void OnDisable()
        {
            if (_modeSubscribed)
            {
                InputDeviceModeTracker.OnModeChanged -= HandleInputModeChanged;
                _modeSubscribed = false;
            }

            _isHovered = false;
            _isSelected = false;
            _isPressed = false;
            _motor.ResetVisualsImmediate();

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
                    _isSelected = false;
                    _isPressed = false;
                }

                if (!_preserveExistingColors)
                {
                    ApplyForegroundColors(Theme);
                }
            }

            _motor.Tick(Time.unscaledDeltaTime);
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
            EnsureMotorInitialized();
            _motor.SetTheme(Theme);
            if (_button != null)
            {
                _lastInteractable = _button.interactable;
            }
            _motor.ApplyImmediate();
        }

        public void SetInteractable(bool interactable)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button != null)
            {
                _button.interactable = interactable;
                _lastInteractable = interactable;
            }

            if (!interactable)
            {
                _isHovered = false;
                _isSelected = false;
                _isPressed = false;
                _motor.ResetVisualsImmediate();
            }

            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void SetSimulatedHoverForPreview(bool hovered)
        {
            EnsureCached();
            EnsureMotorInitialized();
            _simulatedHoverForPreview = hovered;
            _motor.SetSimulatedHover(hovered);
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
            _motor.ApplyImmediate();
        }

        public void ApplyTheme(CampusUiThemeAsset theme = null)
        {
            if (theme != null)
            {
                _theme = theme;
            }

            EnsureCached();
            if (_motorInitialized)
            {
                _motor.SetTheme(Theme);
            }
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
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isHovered = true;
            _motor.OnPointerEnter();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }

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
            _motor.OnPointerExit();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isPressed = true;
            _motor.OnPointerDown();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            _motor.OnPointerUp();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isSelected = true;
            _motor.OnSelect();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            _isPressed = false;
            _motor.OnDeselect();
            if (!_preserveExistingColors)
            {
                ApplyForegroundColors(Theme);
            }
        }

        public void OnSubmit(BaseEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _motor.TriggerClickPulse();
        }

        private void HandleButtonClicked()
        {
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _motor.TriggerClickPulse();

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

        private void HandleInputModeChanged(InputDeviceMode mode)
        {
            _motor.OnInputModeChanged();
        }

        private void ApplyForegroundColors(CampusUiThemeAsset resolved)
        {
            bool interactable = _button == null || _button.interactable;
            bool isHighlighted = interactable && (_isHovered || _isSelected || _isPressed || _simulatedHoverForPreview);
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

        private void EnsureMotorInitialized()
        {
            if (_motorInitialized)
            {
                return;
            }

            _motor.Initialize(this, _button, Theme);
            _motor.SetSimulatedHover(_simulatedHoverForPreview);
            _motorInitialized = true;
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
