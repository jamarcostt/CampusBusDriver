using CampusBusDriver.Runtime.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Muestra un marco de foco ámbar (<c>FocusFrame_Gamepad</c>) alrededor de cualquier
    /// <see cref="Selectable"/> que no sea botón (como sliders o toggles) cuando está
    /// seleccionado con mando.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Selectable))]
    public sealed class UiSelectableFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private CampusUiThemeAsset _theme;

        private Selectable _selectable;
        private GameObject _focusFrame;
        private bool _focusFrameVisible;
        private bool _isSelected;
        private bool _subscribed;

        public Selectable Selectable
        {
            get
            {
                if (_selectable == null)
                {
                    _selectable = GetComponent<Selectable>();
                }

                return _selectable;
            }
        }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private void OnEnable()
        {
            SubscribeModeTracker();
            EventSystem current = EventSystem.current;
            _isSelected = current != null && current.currentSelectedGameObject == gameObject;
            RefreshVisibility();
        }

        private void OnDisable()
        {
            UnsubscribeModeTracker();
            _isSelected = false;
            RefreshVisibility();
        }

        private void OnDestroy()
        {
            UnsubscribeModeTracker();
        }

        public void Configure(CampusUiThemeAsset theme)
        {
            _theme = theme;
            if (_focusFrame != null)
            {
                UiButtonFeedbackMotor.ApplyFocusFrameStyle(_focusFrame.GetComponent<Image>(), _theme);
            }

            RefreshVisibility();
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isSelected = true;
            RefreshVisibility();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            RefreshVisibility();
        }

        private void HandleInputModeChanged(InputDeviceMode mode)
        {
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            Selectable selectable = Selectable;
            bool shouldShow = isActiveAndEnabled
                && selectable != null
                && selectable.IsInteractable()
                && _isSelected
                && InputDeviceModeTracker.IsGamepadActive;

            UiButtonFeedbackMotor.SetFocusFrameVisible(
                transform,
                _theme,
                ref _focusFrame,
                ref _focusFrameVisible,
                shouldShow);
        }

        private void SubscribeModeTracker()
        {
            if (_subscribed)
            {
                return;
            }

            InputDeviceModeTracker.OnModeChanged += HandleInputModeChanged;
            _subscribed = true;
        }

        private void UnsubscribeModeTracker()
        {
            if (!_subscribed)
            {
                return;
            }

            InputDeviceModeTracker.OnModeChanged -= HandleInputModeChanged;
            _subscribed = false;
        }
    }
}
