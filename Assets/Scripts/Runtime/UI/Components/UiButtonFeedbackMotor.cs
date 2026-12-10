using CampusBusDriver.Runtime.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Motor ligero zero-GC compartido por botones UI para unificar escala de hover/foco/click,
    /// compresión de sombra en modo mando y marco perezoso <c>FocusFrame_Gamepad</c>.
    /// </summary>
    internal sealed class UiButtonFeedbackMotor
    {
        public const float DefaultMouseHoverScale = 1.03f;
        public const float GamepadFocusedScale = 0.955f;
        public const float ClickPulseScale = 0.915f;
        public const float ClickPulseDurationSeconds = 0.085f;
        public const float PointerDownPulseScale = 0.915f;
        public const float GamepadPressedShadowScale = 0.25f;
        public const float ScaleSmoothSeconds = 0.08f;

        private const string FocusFrameObjectName = "FocusFrame_Gamepad";
        private static readonly Color FallbackFocusColor = new Color(0.96f, 0.65f, 0.14f, 1f);

        private Component _owner;
        private GameObject _ownerGo;
        private RectTransform _rectTransform;
        private Button _button;
        private CampusUiThemeAsset _theme;

        private Shadow _originalShadow;
        private bool _hasOriginalShadow;
        private Vector2 _originalShadowDistance;
        private bool _shadowCompressed;

        private GameObject _focusFrame;
        private bool _focusFrameVisible;

        private bool _initialized;
        private bool _isHovered;
        private bool _isPointerDown;
        private bool _isSelected;
        private bool _simulatedHover;
        private float _clickPulseRemaining;
        private int _lastPulseFrame = -1;

        private float _currentScale = 1f;
        private float _scaleVelocity;

        public bool IsHovered => _isHovered;
        public bool IsPointerDown => _isPointerDown;
        public bool IsSelected => _isSelected;
        public bool IsIdle =>
            _initialized &&
            !_isHovered &&
            !_isPointerDown &&
            !_isSelected &&
            !_simulatedHover &&
            _clickPulseRemaining <= 0f &&
            Mathf.Approximately(_currentScale, 1f);

        public void Initialize(Component owner, Button button, CampusUiThemeAsset theme)
        {
            _owner = owner;
            _ownerGo = owner != null ? owner.gameObject : null;
            _rectTransform = owner != null ? owner.transform as RectTransform : null;
            _button = button;
            _theme = theme;

            _hasOriginalShadow = false;
            _originalShadow = null;
            _originalShadowDistance = Vector2.zero;
            _shadowCompressed = false;

            if (owner != null && owner.GetComponentInParent<ControlsTabSwitcher>(true) == null)
            {
                Shadow shadow = owner.GetComponent<Shadow>();
                if (shadow != null)
                {
                    _originalShadow = shadow;
                    _hasOriginalShadow = true;
                    _originalShadowDistance = shadow.effectDistance;
                }
            }

            if (_focusFrame == null && owner != null)
            {
                Transform existing = owner.transform.Find(FocusFrameObjectName);
                if (existing != null)
                {
                    _focusFrame = existing.gameObject;
                    _focusFrameVisible = _focusFrame.activeSelf;
                }
            }

            _currentScale = _rectTransform != null ? _rectTransform.localScale.x : 1f;
            _scaleVelocity = 0f;
            _initialized = true;
        }

        public void SetTheme(CampusUiThemeAsset theme)
        {
            _theme = theme;
            if (_focusFrame != null)
            {
                ApplyFocusFrameStyle(_focusFrame.GetComponent<Image>(), _theme);
            }
        }

        public void SetSimulatedHover(bool simulated)
        {
            _simulatedHover = simulated;
        }

        public void OnPointerEnter()
        {
            _isHovered = true;
        }

        public void OnPointerExit()
        {
            _isHovered = false;
            _isPointerDown = false;
        }

        public void OnPointerDown()
        {
            _isPointerDown = true;
        }

        public void OnPointerUp()
        {
            _isPointerDown = false;
        }

        public void OnSelect()
        {
            _isSelected = true;
            ApplyFocusAndShadowImmediate();
        }

        public void OnDeselect()
        {
            _isSelected = false;
            _isPointerDown = false;
            ApplyFocusAndShadowImmediate();
        }

        public void OnInputModeChanged()
        {
            ApplyFocusAndShadowImmediate();
        }

        public void TriggerClickPulse()
        {
            int frame = Time.frameCount;
            if (_lastPulseFrame == frame)
            {
                return;
            }

            _lastPulseFrame = frame;
            _clickPulseRemaining = ClickPulseDurationSeconds;
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (!_initialized)
            {
                return;
            }

            if (_isSelected)
            {
                EventSystem current = EventSystem.current;
                if (current == null || current.currentSelectedGameObject != _ownerGo)
                {
                    _isSelected = false;
                }
            }

            if (_clickPulseRemaining > 0f && unscaledDeltaTime > 0f)
            {
                _clickPulseRemaining = Mathf.Max(0f, _clickPulseRemaining - unscaledDeltaTime);
            }

            EvaluateTargetState(out float targetScale, out bool compressShadow, out bool showFocusFrame);
            ApplyShadowAndFocus(compressShadow, showFocusFrame);

            if (_rectTransform == null)
            {
                return;
            }

            if (Mathf.Abs(_currentScale - targetScale) <= 0.0005f)
            {
                if (!Mathf.Approximately(_currentScale, targetScale))
                {
                    _currentScale = targetScale;
                    _scaleVelocity = 0f;
                    _rectTransform.localScale = new Vector3(_currentScale, _currentScale, 1f);
                }

                return;
            }

            float dt = Mathf.Max(0f, unscaledDeltaTime);
            if (dt <= 0f)
            {
                return;
            }

            _currentScale = Mathf.SmoothDamp(
                _currentScale,
                targetScale,
                ref _scaleVelocity,
                ScaleSmoothSeconds * 0.4f,
                Mathf.Infinity,
                dt);

            if (Mathf.Abs(_currentScale - targetScale) <= 0.0005f)
            {
                _currentScale = targetScale;
                _scaleVelocity = 0f;
            }

            _rectTransform.localScale = new Vector3(_currentScale, _currentScale, 1f);
        }

        public void ApplyImmediate()
        {
            if (!_initialized)
            {
                return;
            }

            EvaluateTargetState(out float targetScale, out bool compressShadow, out bool showFocusFrame);
            ApplyShadowAndFocus(compressShadow, showFocusFrame);

            _currentScale = targetScale;
            _scaleVelocity = 0f;
            if (_rectTransform != null)
            {
                _rectTransform.localScale = new Vector3(targetScale, targetScale, 1f);
            }
        }

        public void ResetVisualsImmediate()
        {
            _isHovered = false;
            _isPointerDown = false;
            _isSelected = false;
            _clickPulseRemaining = 0f;
            _scaleVelocity = 0f;
            _currentScale = 1f;

            if (_rectTransform != null)
            {
                _rectTransform.localScale = Vector3.one;
            }

            ApplyShadowAndFocus(compressShadow: false, showFocusFrame: false);
        }

        private void ApplyFocusAndShadowImmediate()
        {
            if (!_initialized)
            {
                return;
            }

            EvaluateTargetState(out _, out bool compressShadow, out bool showFocusFrame);
            ApplyShadowAndFocus(compressShadow, showFocusFrame);
        }

        private void EvaluateTargetState(out float targetScale, out bool compressShadow, out bool showFocusFrame)
        {
            bool interactable = _button != null && _button.interactable;
            if (!interactable)
            {
                _isHovered = false;
                _isPointerDown = false;
                _isSelected = false;
                _clickPulseRemaining = 0f;
                targetScale = 1f;
                compressShadow = false;
                showFocusFrame = false;
                return;
            }

            bool isGamepadSelected = _isSelected && InputDeviceModeTracker.IsGamepadActive;

            if (_isPointerDown || _clickPulseRemaining > 0f)
            {
                targetScale = _isPointerDown ? PointerDownPulseScale : ClickPulseScale;
                compressShadow = isGamepadSelected;
                showFocusFrame = isGamepadSelected;
                return;
            }

            if (isGamepadSelected)
            {
                targetScale = GamepadFocusedScale;
                compressShadow = true;
                showFocusFrame = true;
                return;
            }

            if ((_isHovered || _simulatedHover) && !InputDeviceModeTracker.IsGamepadActive)
            {
                targetScale = _theme != null ? _theme.HoverScale : DefaultMouseHoverScale;
                compressShadow = false;
                showFocusFrame = false;
                return;
            }

            targetScale = 1f;
            compressShadow = false;
            showFocusFrame = false;
        }

        private void ApplyShadowAndFocus(bool compressShadow, bool showFocusFrame)
        {
            if (_hasOriginalShadow && _originalShadow != null && _shadowCompressed != compressShadow)
            {
                _shadowCompressed = compressShadow;
                _originalShadow.effectDistance = compressShadow
                    ? _originalShadowDistance * GamepadPressedShadowScale
                    : _originalShadowDistance;
            }

            SetFocusFrameVisible(_owner != null ? _owner.transform : null, _theme, ref _focusFrame, ref _focusFrameVisible, showFocusFrame);
        }

        internal static void SetFocusFrameVisible(
            Transform parent,
            CampusUiThemeAsset theme,
            ref GameObject cachedFrame,
            ref bool cachedVisible,
            bool visible)
        {
            if (!visible)
            {
                if (cachedFrame != null && (cachedVisible || cachedFrame.activeSelf))
                {
                    cachedFrame.SetActive(false);
                }

                cachedVisible = false;
                return;
            }

            if (parent == null)
            {
                return;
            }

            if (cachedFrame == null)
            {
                Transform existing = parent.Find(FocusFrameObjectName);
                if (existing != null)
                {
                    cachedFrame = existing.gameObject;
                }
                else
                {
                    cachedFrame = CreateFocusFrame(parent, theme);
                }
            }

            if (cachedFrame != null && (!cachedVisible || !cachedFrame.activeSelf))
            {
                cachedFrame.SetActive(true);
            }

            cachedVisible = true;
        }

        private static GameObject CreateFocusFrame(Transform parent, CampusUiThemeAsset theme)
        {
            GameObject frameGo = new GameObject(
                FocusFrameObjectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement));

            RectTransform rect = frameGo.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(-3f, -3f);
            rect.offsetMax = new Vector2(3f, 3f);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            Image image = frameGo.GetComponent<Image>();
            image.raycastTarget = false;
            ApplyFocusFrameStyle(image, theme);

            LayoutElement layoutElement = frameGo.GetComponent<LayoutElement>();
            layoutElement.ignoreLayout = true;

            return frameGo;
        }

        internal static void ApplyFocusFrameStyle(Image image, CampusUiThemeAsset theme)
        {
            if (image == null)
            {
                return;
            }

            Sprite sprite = null;
            if (theme != null)
            {
                sprite = theme.OutlineButtonSkin != null ? theme.OutlineButtonSkin : theme.DashedOutlineSkin;
            }

            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = theme != null ? theme.SignalAmber : FallbackFocusColor;
            image.raycastTarget = false;
        }
    }
}
