using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Anima exclusivamente <c>localScale</c> en hover/press/foco de un <see cref="Button"/>,
    /// comprime su <c>Shadow</c> preexistente en foco de mando y gestiona <c>FocusFrame_Gamepad</c>
    /// sin modificar colores, imágenes ni tipografías.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UiButtonHoverAnimator : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        ISelectHandler,
        IDeselectHandler,
        ISubmitHandler
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _hoverClip;
        [SerializeField] private AudioClip _clickClip;
        [SerializeField] private UiButtonHoverAnimator _linkedHoverPartner;

        private readonly UiButtonFeedbackMotor _motor = new UiButtonFeedbackMotor();
        private Button _button;
        private bool _motorInitialized;
        private bool _clickBound;
        private bool _modeSubscribed;

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        private void Awake()
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button != null && !_clickBound)
            {
                _button.onClick.AddListener(HandleButtonClicked);
                _clickBound = true;
            }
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

            _motor.SetSimulatedHover(false);
            _motor.ResetVisualsImmediate();
            _linkedHoverPartner?.SetExternalMouseHover(false);
        }

        private void Update()
        {
            if (_motor.IsIdle)
            {
                return;
            }

            _motor.Tick(Time.unscaledDeltaTime);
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
            EnsureMotorInitialized();
            _motor.SetTheme(Theme);
            _motor.ApplyImmediate();
        }

        /// <summary>
        /// Enlaza otro botón para reflejar el hover de ratón de forma recíproca.
        /// </summary>
        public void SetLinkedHoverPartner(UiButtonHoverAnimator partner)
        {
            _linkedHoverPartner = partner;
        }

        /// <summary>
        /// Aplica un hover simulado por ratón sin re-propagar al botón enlazado (evita recursión).
        /// </summary>
        internal void SetExternalMouseHover(bool hovered)
        {
            if (_button != null && _button.interactable && !InputDeviceModeTracker.IsGamepadActive)
            {
                _motor.SetSimulatedHover(hovered);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _motor.OnPointerEnter();

            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                _linkedHoverPartner?.SetExternalMouseHover(true);
            }

            if (_audioSource != null && _hoverClip != null)
            {
                _audioSource.PlayOneShot(_hoverClip, CareerManager.ActiveSfxVolume);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _motor.OnPointerExit();
            _linkedHoverPartner?.SetExternalMouseHover(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _motor.OnPointerDown();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _motor.OnPointerUp();
        }

        public void OnSelect(BaseEventData eventData)
        {
            EnsureCached();
            EnsureMotorInitialized();
            if (_button == null || !_button.interactable)
            {
                return;
            }

            _motor.OnSelect();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _motor.OnDeselect();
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

            if (_audioSource != null && _clickClip != null)
            {
                _audioSource.PlayOneShot(_clickClip, CareerManager.ActiveSfxVolume);
            }
        }

        private void HandleInputModeChanged(InputDeviceMode mode)
        {
            _motor.OnInputModeChanged();
        }

        private void EnsureMotorInitialized()
        {
            if (_motorInitialized)
            {
                return;
            }

            _motor.Initialize(this, _button, Theme);
            _motorInitialized = true;
        }

        private void EnsureCached()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }
        }
    }
}
