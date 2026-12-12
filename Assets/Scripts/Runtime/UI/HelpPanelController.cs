using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Help;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Persistence;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador de interfaz para el panel modal de ayuda (<c>Panel_HelpModal</c>).
    /// Coordina los modos <see cref="HelpPanelMode.PauseMenu"/> y <see cref="HelpPanelMode.ShiftStart"/>,
    /// el scroll inicial, el cierre con botón o Escape y la persistencia de <c>HideShiftStartHelp</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HelpPanelController : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [SerializeField] private CareerManager _careerManager;
        [SerializeField] private ShiftSessionController _sessionController;

        [Header("UI Bindings")]
        [SerializeField] private GameObject _helpPanel;
        [SerializeField] private RectTransform _windowRect;
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _startShiftButton;
        [SerializeField] private GameObject _footerContainer;
        [SerializeField] private Toggle _dontShowAgainToggle;
        [SerializeField] private TMP_Text _shiftEventTitleText;
        [SerializeField] private TMP_Text _shiftEventBodyText;

        [Header("Layout Sizing")]
        [SerializeField] private float _windowHeightWithFooter = 740f;
        [SerializeField] private float _windowHeightWithoutFooter = 668f;
        [SerializeField] private float _scrollBottomWithFooter = 88f;
        [SerializeField] private float _scrollBottomWithoutFooter = 20f;

        private IHelpPanelStateMachine _stateMachine;
        private ISaveGameRepository _fallbackRepository;
        private int _closedFrame = -1;
        private bool _isBound;
        private bool _hasCoopOwnerFilter;
        private bool _coopAllowKeyboard;
        private Gamepad _coopAllowedGamepad;

        public event Action OnClosedToPauseMenu;
        public event Action OnClosedToStartShift;

        public static int LastClosedFrame { get; private set; } = -1;

        public static void ResetClosedFrameForTest()
        {
            LastClosedFrame = -1;
        }

        /// <summary>
        /// Restringe la ayuda al dueno exclusivo de la pausa cooperativa.
        /// </summary>
        public void SetCoopOwnerFilter(bool allowKeyboard, Gamepad allowedGamepad)
        {
            _hasCoopOwnerFilter = true;
            _coopAllowKeyboard = allowKeyboard;
            _coopAllowedGamepad = allowedGamepad;
        }

        /// <summary>
        /// Elimina la restriccion de dueno y restaura el comportamiento de ayuda individual.
        /// </summary>
        public void ClearCoopOwnerFilter()
        {
            _hasCoopOwnerFilter = false;
            _coopAllowKeyboard = false;
            _coopAllowedGamepad = null;
        }

        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);
        public bool IsVisible => _stateMachine != null && _stateMachine.IsOpen;
        public bool ClosedThisFrame => _closedFrame == Time.frameCount;
        public HelpPanelSnapshot CurrentSnapshot => EnsureStateMachine().Snapshot;
        public GameObject HelpPanel => _helpPanel;
        public ScrollRect ScrollRect => _scrollRect;
        public Button BackButton => _backButton;
        public Button StartShiftButton => _startShiftButton;
        public Toggle DontShowAgainToggle => _dontShowAgainToggle;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);
            EnsureStateMachine();

            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            if (_helpPanel != null)
            {
                _helpPanel.SetActive(false);
            }

            BindUi();
            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
        }

        private void OnDestroy()
        {
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            UnbindUi();
        }

        private void Update()
        {
            if (!IsVisible)
            {
                return;
            }

            if (_hasCoopOwnerFilter)
            {
                UpdateWithCoopOwnerFilter();
                return;
            }

            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                GamepadUiNavigationHelper.WasCancelPressedThisFrame())
            {
                CloseHelp();
                return;
            }

            if (_scrollRect != null && Gamepad.current != null)
            {
                float rightStickY = Gamepad.current.rightStick.y.ReadValue();
                if (Mathf.Abs(rightStickY) > 0.15f)
                {
                    _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                        _scrollRect.verticalNormalizedPosition + (rightStickY * 1.15f * Time.unscaledDeltaTime));
                }
            }

            if (InputDeviceModeTracker.IsGamepadActive)
            {
                Transform activeRoot = _helpPanel != null ? _helpPanel.transform : transform;
                GamepadUiNavigationHelper.HandleDpadNavigationAssist(
                    activeRoot,
                    () => CurrentSnapshot.Mode == HelpPanelMode.ShiftStart
                        ? GamepadUiNavigationHelper.SelectFirstInteractable(_startShiftButton, _dontShowAgainToggle)
                        : GamepadUiNavigationHelper.SelectFirstInteractable(ResolvePauseFocusTarget(), _startShiftButton));
            }
        }

        private void UpdateWithCoopOwnerFilter()
        {
            bool escapePressed = _coopAllowKeyboard &&
                                 Keyboard.current != null &&
                                 Keyboard.current.escapeKey.wasPressedThisFrame;
            bool cancelPressed = GamepadUiNavigationHelper.WasCancelPressedThisFrame(_coopAllowedGamepad);
            if (escapePressed || cancelPressed)
            {
                CloseHelp();
                return;
            }

            if (_scrollRect != null && _coopAllowedGamepad != null)
            {
                float rightStickY = _coopAllowedGamepad.rightStick.y.ReadValue();
                if (Mathf.Abs(rightStickY) > 0.15f)
                {
                    _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                        _scrollRect.verticalNormalizedPosition + (rightStickY * 1.15f * Time.unscaledDeltaTime));
                }
            }

            Transform activeRoot = _helpPanel != null ? _helpPanel.transform : transform;
            GamepadUiNavigationHelper.HandleDpadNavigationAssist(
                activeRoot,
                () => CurrentSnapshot.Mode == HelpPanelMode.ShiftStart
                    ? GamepadUiNavigationHelper.SelectFirstInteractable(_startShiftButton, _dontShowAgainToggle)
                    : GamepadUiNavigationHelper.SelectFirstInteractable(ResolvePauseFocusTarget(), _startShiftButton),
                _coopAllowedGamepad);
        }

        public void SetReferences(
            GameObject helpPanel,
            ScrollRect scrollRect,
            Button backButton,
            Button startShiftButton,
            GameObject footerContainer,
            Toggle dontShowAgainToggle,
            CareerManager careerManager = null,
            ISaveGameRepository fallbackRepository = null,
            RectTransform windowRect = null,
            float? windowHeightWithFooter = null,
            float? windowHeightWithoutFooter = null,
            float? scrollBottomWithFooter = null,
            float? scrollBottomWithoutFooter = null)
        {
            UnbindUi();

            _helpPanel = helpPanel;
            _scrollRect = scrollRect;
            _backButton = backButton;
            _startShiftButton = startShiftButton;
            _footerContainer = footerContainer;
            _dontShowAgainToggle = dontShowAgainToggle;
            _windowRect = windowRect;

            if (windowHeightWithFooter.HasValue)
            {
                _windowHeightWithFooter = windowHeightWithFooter.Value;
            }

            if (windowHeightWithoutFooter.HasValue)
            {
                _windowHeightWithoutFooter = windowHeightWithoutFooter.Value;
            }

            if (scrollBottomWithFooter.HasValue)
            {
                _scrollBottomWithFooter = scrollBottomWithFooter.Value;
            }

            if (scrollBottomWithoutFooter.HasValue)
            {
                _scrollBottomWithoutFooter = scrollBottomWithoutFooter.Value;
            }

            if (careerManager != null)
            {
                _careerManager = careerManager;
            }

            if (fallbackRepository != null)
            {
                _fallbackRepository = fallbackRepository;
            }

            if (_helpPanel != null && !IsVisible)
            {
                _helpPanel.SetActive(false);
            }

            BindUi();
        }

        public void SetStateMachine(IHelpPanelStateMachine stateMachine)
        {
            _stateMachine = stateMachine ?? new HelpPanelStateMachine();
            ApplySnapshot(_stateMachine.Snapshot);
        }

        public void SetFallbackRepository(ISaveGameRepository repository)
        {
            _fallbackRepository = repository;
        }

        public bool ShouldHideShiftStartHelp()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            if (_careerManager != null && _careerManager.Settings != null)
            {
                return _careerManager.Settings.HideShiftStartHelp;
            }

            ISaveGameRepository repo = ResolveFallbackRepository();
            SaveSettingsData loaded = repo.LoadSettings();
            return loaded != null && loaded.HideShiftStartHelp;
        }

        public void OpenFromPause()
        {
            HelpPanelSnapshot snapshot = EnsureStateMachine().OpenFromPause();
            ApplySnapshot(snapshot);
            Canvas.ForceUpdateCanvases();
            ResetScrollToTop();
            if (InputDeviceModeTracker.IsGamepadActive)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(ResolvePauseFocusTarget(), _startShiftButton);
            }
        }

        public bool TryOpenAtShiftStart()
        {
            bool hideHelp = ShouldHideShiftStartHelp();
            if (!EnsureStateMachine().TryOpenAtShiftStart(hideHelp, out HelpPanelSnapshot snapshot))
            {
                return false;
            }

            ApplySnapshot(snapshot);
            Canvas.ForceUpdateCanvases();
            ResetScrollToTop();
            if (InputDeviceModeTracker.IsGamepadActive)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_startShiftButton, _dontShowAgainToggle);
            }
            return true;
        }

        public HelpCloseResult CloseHelp()
        {
            HelpCloseResult result = EnsureStateMachine().Close();
            if (!result.WasOpen)
            {
                return result;
            }

            _closedFrame = Time.frameCount;
            LastClosedFrame = _closedFrame;

            if (result.ShouldPersistHideShiftStartHelp)
            {
                PersistHideShiftStartHelp();
            }

            ApplySnapshot(EnsureStateMachine().Snapshot);

            if (result.ShouldReturnToPauseMenu)
            {
                OnClosedToPauseMenu?.Invoke();
            }
            else if (result.ShouldStartShift)
            {
                OnClosedToStartShift?.Invoke();
            }

            return result;
        }

        public void ForceCloseSilently()
        {
            if (!IsVisible)
            {
                if (_helpPanel != null && _helpPanel.activeSelf)
                {
                    _helpPanel.SetActive(false);
                }
                return;
            }

            EnsureStateMachine().Close();
            _closedFrame = Time.frameCount;
            LastClosedFrame = _closedFrame;
            ApplySnapshot(EnsureStateMachine().Snapshot);
        }

        private void HandleInputDeviceModeChanged(InputDeviceMode mode)
        {
            if (!IsVisible)
            {
                return;
            }

            if (mode == InputDeviceMode.KeyboardMouse)
            {
                GamepadUiNavigationHelper.ClearSelectionUnlessInputFieldFocused();
                return;
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null ||
                (eventSystem.currentSelectedGameObject != null &&
                 eventSystem.currentSelectedGameObject.activeInHierarchy))
            {
                return;
            }

            if (CurrentSnapshot.Mode == HelpPanelMode.PauseMenu)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(ResolvePauseFocusTarget(), _startShiftButton);
            }
            else
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_startShiftButton, _dontShowAgainToggle);
            }
        }

        private void HandleDontShowAgainChanged(bool isChecked)
        {
            HelpPanelSnapshot snapshot = EnsureStateMachine().SetDontShowAgain(isChecked);
            ApplySnapshot(snapshot);
        }

        private void ApplySnapshot(HelpPanelSnapshot snapshot)
        {
            if (snapshot.IsOpen)
            {
                RefreshShiftFeaturesCard();
            }

            if (_helpPanel != null)
            {
                _helpPanel.SetActive(snapshot.IsOpen);
            }

            bool isShiftStart = snapshot.Mode == HelpPanelMode.ShiftStart;
            bool showFooter = snapshot.ShowDontShowAgainOption;

            if (_windowRect != null)
            {
                _windowRect.sizeDelta = new Vector2(
                    _windowRect.sizeDelta.x,
                    showFooter ? _windowHeightWithFooter : _windowHeightWithoutFooter);
            }

            if (_scrollRect != null)
            {
                RectTransform scrollRt = _scrollRect.GetComponent<RectTransform>();
                if (scrollRt != null)
                {
                    scrollRt.offsetMin = new Vector2(
                        scrollRt.offsetMin.x,
                        showFooter ? _scrollBottomWithFooter : _scrollBottomWithoutFooter);
                }
            }

            if (_backButton != null)
            {
                _backButton.gameObject.SetActive(snapshot.IsOpen && !isShiftStart);
            }

            if (_footerContainer != null)
            {
                _footerContainer.SetActive(snapshot.IsOpen && showFooter);
            }

            if (_startShiftButton != null)
            {
                _startShiftButton.gameObject.SetActive(snapshot.IsOpen && isShiftStart);
            }

            if (_dontShowAgainToggle != null)
            {
                _dontShowAgainToggle.gameObject.SetActive(showFooter);
                _dontShowAgainToggle.SetIsOnWithoutNotify(snapshot.DontShowAgainChecked);
            }
        }

        private void ResetScrollToTop()
        {
            if (_scrollRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void PersistHideShiftStartHelp()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            if (_careerManager != null)
            {
                SaveSettingsData updated = _careerManager.Settings != null
                    ? _careerManager.Settings.Clone()
                    : SaveSettingsData.CreateDefault();
                updated.HideShiftStartHelp = true;
                _careerManager.ApplyAndSaveSettings(updated);
                return;
            }

            ISaveGameRepository repo = ResolveFallbackRepository();
            SaveSettingsData loaded = repo.LoadSettings() ?? SaveSettingsData.CreateDefault();
            SaveSettingsData cloned = loaded.Clone();
            cloned.HideShiftStartHelp = true;
            repo.SaveSettings(cloned);
        }

        private IHelpPanelStateMachine EnsureStateMachine()
        {
            if (_stateMachine == null)
            {
                _stateMachine = new HelpPanelStateMachine();
            }

            return _stateMachine;
        }

        private ISaveGameRepository ResolveFallbackRepository()
        {
            if (_fallbackRepository == null)
            {
                _fallbackRepository = new JsonSaveGameRepository();
            }

            return _fallbackRepository;
        }

        private void BindUi()
        {
            if (_isBound)
            {
                return;
            }

            if (_backButton != null)
            {
                _backButton.onClick.AddListener(HandleCloseClicked);
            }

            if (_startShiftButton != null)
            {
                _startShiftButton.onClick.AddListener(HandleCloseClicked);
            }

            if (_dontShowAgainToggle != null)
            {
                _dontShowAgainToggle.onValueChanged.AddListener(HandleDontShowAgainChanged);
            }

            SetNavigationNone(_backButton);
            if (_scrollRect != null)
            {
                SetNavigationNone(_scrollRect.verticalScrollbar);
            }

            _isBound = true;
        }

        private Selectable ResolvePauseFocusTarget()
        {
            ControlsTabSwitcher tabSwitcher = _helpPanel != null
                ? _helpPanel.GetComponentInChildren<ControlsTabSwitcher>(true)
                : GetComponentInChildren<ControlsTabSwitcher>(true);
            if (tabSwitcher != null && tabSwitcher.ActiveTabButton != null)
            {
                return tabSwitcher.ActiveTabButton;
            }

            return _startShiftButton;
        }

        private static void SetNavigationNone(Selectable selectable)
        {
            if (selectable == null)
            {
                return;
            }

            Navigation nav = selectable.navigation;
            if (nav.mode == Navigation.Mode.None)
            {
                return;
            }

            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
        }

        private void UnbindUi()
        {
            if (!_isBound)
            {
                return;
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleCloseClicked);
            }

            if (_startShiftButton != null)
            {
                _startShiftButton.onClick.RemoveListener(HandleCloseClicked);
            }

            if (_dontShowAgainToggle != null)
            {
                _dontShowAgainToggle.onValueChanged.RemoveListener(HandleDontShowAgainChanged);
            }

            _isBound = false;
        }

        private void HandleCloseClicked()
        {
            CloseHelp();
        }

        private void RefreshShiftFeaturesCard()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if ((_shiftEventTitleText == null || _shiftEventBodyText == null) && _helpPanel != null)
            {
                foreach (TMP_Text tmp in _helpPanel.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (_shiftEventTitleText == null && tmp.name == "Text_ShiftEventTitle")
                    {
                        _shiftEventTitleText = tmp;
                    }
                    else if (_shiftEventBodyText == null && tmp.name == "Text_ShiftEventBody")
                    {
                        _shiftEventBodyText = tmp;
                    }
                }
            }

            DailyEventDefinition ev = _sessionController != null
                ? _sessionController.ActiveDailyEvent
                : DailyEventDefinition.None;
            if (ev == null)
            {
                ev = DailyEventDefinition.None;
            }

            if (_shiftEventTitleText != null)
            {
                _shiftEventTitleText.text = ev.Title;
            }

            if (_shiftEventBodyText != null)
            {
                _shiftEventBodyText.text = DailyEventExplanationFormatter.GetNumberedExplanation(ev);
            }
        }
    }
}
