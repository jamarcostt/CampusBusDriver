using CampusBusDriver.Runtime.Progression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Anima exclusivamente <c>localScale</c> en hover/press de un <see cref="Button"/> y reproduce
    /// SFX opcionales sin modificar colores, imágenes ni tipografías.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UiButtonHoverAnimator : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _hoverClip;
        [SerializeField] private AudioClip _clickClip;

        private Button _button;
        private RectTransform _rectTransform;

        private bool _isHovered;
        private bool _isPressed;
        private bool _lastInteractable = true;
        private float _startScale = 1f;
        private float _targetScale = 1f;
        private float _scaleElapsed;
        private float _scaleDuration = 0.1f;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        private void Awake()
        {
            EnsureCached();
            if (_button != null)
            {
                _button.onClick.AddListener(HandleButtonClicked);
                _lastInteractable = _button.interactable;
            }

            _scaleDuration = Theme.HoverTransitionSeconds;
            _scaleElapsed = _scaleDuration;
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
            _startScale = 1f;
            _targetScale = 1f;
            _scaleElapsed = _scaleDuration;

            if (_rectTransform != null)
            {
                _rectTransform.localScale = Vector3.one;
            }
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
            _rectTransform.localScale = Vector3.one * currentScale;
        }

        public void Configure(
            CampusUiThemeAsset theme,
            AudioSource audioSource = null,
            AudioClip hoverClip = null,
            AudioClip clickClip = null)
        {
            _theme = theme;
            if (audioSource != null)
            {
                _audioSource = audioSource;
            }

            if (hoverClip != null)
            {
                _hoverClip = hoverClip;
            }

            if (clickClip != null)
            {
                _clickClip = clickClip;
            }

            EnsureCached();
            if (_button != null)
            {
                _lastInteractable = _button.interactable;
            }

            UpdateScaleTarget();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            EnsureCached();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isHovered = true;
            UpdateScaleTarget();

            if (_audioSource != null && _hoverClip != null)
            {
                _audioSource.PlayOneShot(_hoverClip, CareerManager.ActiveSfxVolume);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            UpdateScaleTarget();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            EnsureCached();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _isPressed = true;
            UpdateScaleTarget();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            UpdateScaleTarget();
        }

        private void HandleButtonClicked()
        {
            if (_button == null || !_button.interactable)
            {
                return;
            }

            if (_audioSource != null && _clickClip != null)
            {
                _audioSource.PlayOneShot(_clickClip, CareerManager.ActiveSfxVolume);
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
                else if (_isHovered)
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

            if (_rectTransform == null)
            {
                _rectTransform = transform as RectTransform;
            }
        }
    }
}
