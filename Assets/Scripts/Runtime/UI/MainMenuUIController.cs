using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Achievements;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.UI.Components;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Secciones principales del menú de inicio y garaje 3D (INT-02, INT-04..INT-07, INT-09).
    /// </summary>
    public enum MainMenuSection
    {
        Profiles = 0,
        Hub = 1,
        Shop = 2,
        Stats = 3,
        Calendar = 4,
        Settings = 5,
        Customize = 6,
        Start = 7,
        Achievements = 8,
        LanLobby = 9
    }

    /// <summary>
    /// Controlador unificado del menú principal, selector de perfiles y garaje 3D de Cáceres
    /// (INT-02, INT-04, INT-05, INT-06, INT-07, INT-09).
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuUIController : MonoBehaviour
    {
        private const int UpgradeLevelsPerCategory = 5;
        private const int CalendarDisplayDays = 7;
        private const int AnnualMonthCount = AnnualCalendarSchedule.MonthCount;
        private const int AnnualGridCellCount = 35;

        private static readonly int LineaCampusStopCount = RouteDefinition.CreateLineaCampus().StopCount;

        private static readonly string[] DayCodes =
        {
            "LUN", "MAR", "MIÉ", "JUE", "VIE", "SÁB", "DOM"
        };

        private static readonly string[] FullSpanishDayNames =
        {
            "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo"
        };

        private static readonly UpgradeCategory[] OrderedUpgradeCategories =
        {
            UpgradeCategory.Handling,
            UpgradeCategory.Speed,
            UpgradeCategory.Acceleration,
            UpgradeCategory.Doors,
            UpgradeCategory.Comfort,
            UpgradeCategory.Horn
        };

        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("Core System References")]
        [Tooltip("Gestor de carrera y persistencia. Se resuelve o crea automáticamente si es nulo.")]
        [SerializeField] private CareerManager _careerManager;

        [Tooltip("Controlador de tienda de mejoras y cosméticos.")]
        [SerializeField] private GarageShopUI _garageShopUI;

        [Tooltip("Controlador 3D de exhibición del autobús en el garaje.")]
        [SerializeField] private GarageBusShowcaseController _showcaseController;

        [Header("Navigation & Scene Flow")]
        [Tooltip("Nombre de la escena de conducción a cargar al pulsar Jugar Jornada.")]
        [SerializeField] private string _gameplaySceneName = "CaceresCampusIntegrated";

        [SerializeField] private GameObject _headerPanel;
        [SerializeField] private CanvasGroup _headerCanvasGroup;
        [SerializeField] private Button _navProfilesButton;
        [SerializeField] private Button _navHubButton;
        [SerializeField] private Button _navShopButton;
        [SerializeField] private Button _navCustomizeButton;
        [SerializeField] private Button _navStatsButton;
        [SerializeField] private Button _navAchievementsButton;
        [SerializeField] private Button _navCalendarButton;
        [SerializeField] private Button _openAnnualCalendarButton;
        [SerializeField] private Button _nextShiftCardButton;
        [SerializeField] private Button _navSettingsButton;
        [SerializeField] private Button _hubBackButton;
        [SerializeField] private Button _profilesSettingsButton;
        [SerializeField] private Button _profilesBackButton;
        [SerializeField] private Button _confirmDeleteButton;
        [SerializeField] private Button _cancelDeleteButton;
        [SerializeField] private Button _exitToProfilesButton;
        [SerializeField] private Button _startCtaButton;
        [SerializeField] private Button _playShiftButton;
        [SerializeField] private Button _customizeActionButton;
        [SerializeField] private Button _upgradesActionButton;
        [SerializeField] private Button[] _backToHubButtons;
        [SerializeField] private Button _settingsBackButton;

        [Header("Coop Mode Selector")]
        [Tooltip("Título del botón de comenzar jornada (alterna entre individual y cooperativo).")]
        [SerializeField] private TMP_Text _playShiftTitleText;
        [Tooltip("Botón que alterna el modo de jornada individual/cooperativo.")]
        [SerializeField] private Button _toggleCoopModeButton;
        [SerializeField] private Image _toggleCoopModeBackground;
        [SerializeField] private Outline _toggleCoopModeOutline;
        [SerializeField] private Image _toggleCoopModeIcon;

        [Header("Coop Mode Popover & LAN Lobby")]
        [SerializeField] private GameObject _coopModePopoverPanel;
        [SerializeField] private GameObject _lanLobbyPanel;
        [SerializeField] private LanLobbyMenuController _lanLobbyController;

        [Header("Section Panels")]
        [SerializeField] private GameObject _startPanel;
        [SerializeField] private GameObject _deleteConfirmModal;
        [SerializeField] private GameObject _profilesPanel;
        [SerializeField] private GameObject _hubPanel;
        [SerializeField] private GameObject _shopPanel;
        [SerializeField] private GameObject _customizePanel;
        [SerializeField] private GameObject _statsPanel;
        [SerializeField] private GameObject _achievementsPanel;
        [SerializeField] private GameObject _calendarPanel;
        [SerializeField] private GameObject _settingsPanel;

        [Header("Profiles UI (INT-02)")]
        [SerializeField] private TMP_InputField _newProfileNameInput;
        [SerializeField] private Button _createProfileButton;
        [SerializeField] private TMP_Text _profilesSummaryText;
        [SerializeField] private TMP_Text _profilesFeedbackText;
        [SerializeField] private GameObject[] _profileCardContainers;
        [SerializeField] private Button[] _profileSelectButtons;
        [SerializeField] private TMP_Text[] _profileSlotLabels;
        [SerializeField] private Button[] _profileDeleteButtons;
        [SerializeField] private TMP_Text[] _profileCardNameTexts;
        [SerializeField] private TMP_Text[] _profileCardSubtitleTexts;
        [SerializeField] private TMP_Text[] _profileCardReputationTexts;
        [SerializeField] private TMP_Text[] _profileCardBalanceTexts;

        [Header("Hub, Header Badges & Digital Calendar (INT-05, INT-07)")]
        [SerializeField] private TMP_Text _hubHeaderText;
        [SerializeField] private TMP_Text _hubDetailsText;
        [SerializeField] private TMP_Text _statsText;
        [SerializeField] private TMP_Text _calendarText;
        [SerializeField] private TMP_Text _headerDriverNameText;
        [SerializeField] private TMP_Text _headerScheduleText;
        [SerializeField] private TMP_Text _headerReputationText;
        [SerializeField] private TMP_Text _headerBalanceText;

        [SerializeField] private TMP_Text _calendarHeaderTitleText;
        [SerializeField] private TMP_Text _calendarSeasonProgressText;
        [SerializeField] private TMP_Text _hubPeriodPillText;
        [SerializeField] private TMP_Text _nextShiftSummaryText;
        [SerializeField] private TMP_Text _nextShiftEventText;

        [Header("Hub Next Shift Modifiers")]
        [SerializeField] private RectTransform _nextShiftModifiersContainer;
        [SerializeField] private GameObject[] _nextShiftModifierRows;
        [SerializeField] private Image[] _nextShiftModifierIcons;
        [SerializeField] private TMP_Text[] _nextShiftModifierLabels;
        [SerializeField] private TMP_Text _equippedBusSummaryText;
        [SerializeField] private Image _hubPaintSwatchImage;
        [SerializeField] private Image _hubPaintSwatchSecondaryImage;
        [SerializeField] private TMP_Text _hubUpgradeTotalText;
        [SerializeField] private TMP_Text _hubUpgradeCardSubtitleText;
        [SerializeField] private Image _hubUpgradeProgressFill;
        [SerializeField] private Image _hubSeasonProgressFill;
        [SerializeField] private Button[] _calendarDayButtons;
        [SerializeField] private Image[] _calendarDayBackgrounds;
        [SerializeField] private Outline[] _calendarDayOutlines;
        [SerializeField] private TMP_Text[] _calendarDayCodeTexts;
        [SerializeField] private TMP_Text[] _calendarDayShiftTexts;
        [SerializeField] private TMP_Text[] _calendarDayHoursTexts;
        [SerializeField] private Image[] _calendarDayStatusIcons;
        [SerializeField] private GameObject[] _calendarDayTodayBadges;
        [SerializeField] private Image _calendarDetailIcon;
        [SerializeField] private TMP_Text _calendarDetailTitleText;
        [SerializeField] private TMP_Text _calendarDetailChipsText;
        [SerializeField] private Sprite _iconCheckSprite;
        [SerializeField] private Sprite _iconWarningSprite;
        [SerializeField] private Sprite _iconCalendarSprite;
        [SerializeField] private Sprite _iconLockSprite;
        [SerializeField] private Sprite _iconClockSprite;
        [SerializeField] private Sprite _filledStarSprite;
        [SerializeField] private Sprite _hollowStarSprite;

        [Header("Annual Calendar Modal (INT-08)")]
        [SerializeField] private TMP_Text _annualCalendarTitleText;
        [SerializeField] private TMP_Text _annualCalendarMonthSubtitleText;
        [SerializeField] private Button[] _annualMonthButtons;
        [SerializeField] private Image[] _annualMonthButtonBackgrounds;
        [SerializeField] private Outline[] _annualMonthButtonOutlines;
        [SerializeField] private GameObject[] _annualDayCellContainers;
        [SerializeField] private Button[] _annualDayCellButtons;
        [SerializeField] private Image[] _annualDayCellBackgrounds;
        [SerializeField] private Outline[] _annualDayCellOutlines;
        [SerializeField] private TMP_Text[] _annualDayNumberTexts;
        [SerializeField] private TMP_Text[] _annualDayHoursTexts;
        [SerializeField] private TMP_Text[] _annualDayEventTexts;
        [SerializeField] private Image[] _annualDayEventIcons;
        [SerializeField] private Image[] _annualDayLockIcons;
        [SerializeField] private GameObject[] _annualDayTodayBadges;
        [SerializeField] private Image _annualDetailIcon;
        [SerializeField] private TMP_Text _annualDetailDateTitleText;
        [SerializeField] private TMP_Text _annualDetailJornadaText;
        [SerializeField] private Image _annualDetailScheduleIcon;
        [SerializeField] private TMP_Text _annualDetailScheduleText;
        [SerializeField] private TMP_Text _annualDetailEventText;
        [SerializeField] private EventStampWidget[] _annualEventStamps;
        [SerializeField] private Sprite _eventIconMegaphone;
        [SerializeField] private Sprite _eventIconGraduationCap;
        [SerializeField] private Sprite _eventIconTrafficCone;
        [SerializeField] private Sprite _eventIconConfetti;
        [SerializeField] private Sprite _eventIconCloudRain;

        [Header("Annual Calendar Modifiers List")]
        [SerializeField] private GameObject _annualModifiersContainer;
        [SerializeField] private GameObject[] _annualModifierRows;
        [SerializeField] private Image[] _annualModifierIcons;
        [SerializeField] private TMP_Text[] _annualModifierLabels;
        [SerializeField] private TMP_Text[] _annualModifierValues;
        [SerializeField] private Sprite _iconStarSprite;
        [SerializeField] private Sprite _iconUsersSprite;
        [SerializeField] private Sprite _iconSpeedGaugeSprite;
        [SerializeField] private Sprite _iconPedestrianSprite;

        [Header("Shop & Customize UI (INT-09)")]
        [SerializeField] private TMP_Text _shopText;
        [SerializeField] private TMP_Text[] _upgradeLabels;
        [SerializeField] private TMP_Text[] _upgradeButtonLabels;
        [SerializeField] private Button[] _upgradeButtons;
        [SerializeField] private TMP_Text[] _cosmeticLabels;
        [SerializeField] private TMP_Text[] _cosmeticButtonLabels;
        [SerializeField] private Button[] _cosmeticButtons;
        [SerializeField] private string[] _cosmeticItemIds;
        [SerializeField] private TMP_Text _upgradesBalanceText;
        [SerializeField] private TMP_Text _upgradesFeedbackText;
        [SerializeField] private TMP_Text[] _upgradeCardLevelTexts;
        [SerializeField] private Image[] _upgradeLevelBlockImages;
        [SerializeField] private TMP_Text _customizeBalanceText;
        [SerializeField] private TMP_Text _customizeFeedbackText;
        [SerializeField] private Image[] _paintSwatchPrimaryImages;
        [SerializeField] private Image[] _paintSwatchSecondaryImages;

        [Header("Stats KPI Cards (INT-06)")]
        [SerializeField] private TMP_Text _statsHeaderSubtitleText;
        [SerializeField] private TMP_Text _statProgressValueText;
        [SerializeField] private Image _statProgressBarFill;
        [SerializeField] private Image _statsSeasonFillImage;
        [SerializeField] private TMP_Text _statCompletedValueText;
        [SerializeField] private TMP_Text _statObjectivesValueText;
        [SerializeField] private TMP_Text _statPassengersValueText;
        [SerializeField] private TMP_Text _statEarningsValueText;
        [SerializeField] private TMP_Text _statReputationValueText;
        [SerializeField] private TMP_Text _statReputationRangeText;
        [SerializeField] private TMP_Text _statReputationMinText;
        [SerializeField] private TMP_Text _statReputationMaxText;
        [SerializeField] private RectTransform _statsRepMinMarker;
        [SerializeField] private Image _statsRepCurrentBar;
        [SerializeField] private RectTransform _statsRepMaxMarker;
        [SerializeField] private TMP_Text _statIncidentsValueText;
        [SerializeField] private TMP_Text _statAbandonedValueText;
        [SerializeField] private TMP_Text _statTotalStarsValueText;
        [SerializeField] private TMP_Text[] _statsKpiValues;
        [SerializeField] private Selectable[] _statsKpiSelectables;

        [SerializeField, Min(0.5f)] private float _minLoadingScreenSeconds = 1.8f;

        private bool _isLoadingShift;
        private GameObject _loadingOverlayGo;
        private RectTransform _loadingSpinnerRt;
        private RectTransform _loadingBarFillRt;
        private TMP_Text _loadingPercentText;
        private Texture2D _loadingSpinnerTexture;
        private Sprite _loadingSpinnerSprite;

        private GameObject _weekDayPopupGo;
        private Image _weekDayPopupAccentBar;
        private TMP_Text _weekDayPopupTitleText;
        private TMP_Text _weekDayPopupHoursText;
        private TMP_Text _weekDayPopupEventTitleText;
        private TMP_Text _weekDayPopupEventBodyText;
        private int _lastPopupDayIndex = -1;

        [Header("Settings UI (INT-04)")]
        [SerializeField] private Slider _masterVolumeSlider;
        [SerializeField] private Slider _musicVolumeSlider;
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private Slider _cameraSensitivitySlider;
        [SerializeField] private Slider _gamepadCameraSensitivitySlider;
        [SerializeField] private Slider _qualityLevelSlider;
        [SerializeField] private Toggle _invertSteeringToggle;
        [SerializeField] private Toggle _fullScreenToggle;
        [SerializeField] private Button _saveSettingsButton;
        [SerializeField] private TMP_Text _settingsSummaryText;
        [SerializeField] private TMP_Text _masterVolumeValueText;
        [SerializeField] private TMP_Text _musicVolumeValueText;
        [SerializeField] private TMP_Text _sfxVolumeValueText;
        [SerializeField] private TMP_Text _cameraSensitivityValueText;
        [SerializeField] private TMP_Text _gamepadCameraSensitivityValueText;
        [SerializeField] private TMP_Text _qualityLevelValueText;
        [SerializeField] private TMP_Text _settingsSavedFeedbackText;

        [Header("Music")]
        [Tooltip("Música de fondo en bucle durante todo el menú principal.")]
        [SerializeField] private AudioClip _menuMusicClip;

        [Tooltip("Volumen base de la música del menú principal.")]
        [SerializeField] [Range(0f, 1f)] private float _menuMusicVolume = 0.35f;

        private AudioSource _menuMusicSource;

        private bool _isInitialized;
        private bool _isInitializing;
        private bool _isUiWired;
        private bool _isSubscribed;
        private int _selectedCalendarDayIndex = -1;
        private MainMenuSection _settingsReturnSection = MainMenuSection.Profiles;
        private string _pendingDeleteProfileId;
        private GameObject _lastSelectedGameObject;
        private ScrollRect _settingsScrollRect;
        private ScrollRect _achievementsScrollRect;
        private bool[] _upgradeActionable;
        private bool[] _cosmeticActionable;
        private bool _openAnnualAtCurrentShiftDay;

        private Func<int> _connectedGamepadCountProvider;
        private SessionPlayMode _selectedPlayMode = SessionPlayMode.SinglePlayer;
        private LanLobbyMenuController _lanLobbyCallbacksWiredController;

        /// <summary>Tema visual resuelto para el menú principal y garaje.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Sección actualmente visible en el menú principal.</summary>
        public MainMenuSection CurrentSection { get; private set; } = MainMenuSection.Profiles;

        /// <summary>Panel de la pantalla de Inicio (Fase 4a).</summary>
        public GameObject StartPanel => _startPanel;

        /// <summary>Indica si la confirmación de borrado de perfil está abierta.</summary>
        public bool IsDeleteConfirmationOpen => _deleteConfirmModal != null && _deleteConfirmModal.activeSelf;

        /// <summary>Gestor de carrera y persistencia enlazado.</summary>
        public CareerManager CareerManager => _careerManager;

        /// <summary>Controlador de tienda enlazado.</summary>
        public GarageShopUI GarageShopUI => _garageShopUI;

        /// <summary>Controlador de exhibición 3D del autobús enlazado.</summary>
        public GarageBusShowcaseController ShowcaseController => _showcaseController;

        /// <summary>Nombre de la escena de conducción objetivo.</summary>
        public string GameplaySceneName
        {
            get => _gameplaySceneName;
            set => _gameplaySceneName = value;
        }

        /// <summary>Modo de jornada actualmente seleccionado en el Hub.</summary>
        public SessionPlayMode SelectedPlayMode => _selectedPlayMode;

        /// <summary>Indica si la jornada cooperativa está disponible desde el menú.</summary>
        public bool IsCoopAvailable => true;

        /// <summary>Indica si la pantalla dividida tiene mandos suficientes.</summary>
        public bool IsSplitScreenAvailable =>
            CoopInputAssignmentResolver.Resolve(GetConnectedGamepadCount()).IsCoopAvailable;

        /// <summary>Indica si el popover de selección cooperativa está abierto.</summary>
        public bool IsCoopPopoverOpen => _lanLobbyController != null && _lanLobbyController.IsPopoverOpen;

        /// <summary>Controlador del lobby LAN enlazado.</summary>
        public LanLobbyMenuController LanLobbyController => _lanLobbyController;

        /// <summary>Último texto formateado de estadísticas globales.</summary>
        public TMP_Text StatsText => _statsText;

        /// <summary>Texto del calendario semanal.</summary>
        public TMP_Text CalendarText => _calendarText;

        /// <summary>Texto de cabecera del Hub principal.</summary>
        public TMP_Text HubHeaderText => _hubHeaderText;

        /// <summary>Texto resumen de perfiles.</summary>
        public TMP_Text ProfilesSummaryText => _profilesSummaryText;

        /// <summary>Texto resumen de la tienda.</summary>
        public TMP_Text ShopText => _shopText;

        /// <summary>Índice de día actualmente seleccionado en el calendario digital (0..6).</summary>
        public int SelectedCalendarDayIndex => _selectedCalendarDayIndex;

        /// <summary>Índice del mes actualmente seleccionado en el calendario anual (1..12).</summary>
        public int SelectedAnnualMonthIndex { get; private set; } = 1;

        /// <summary>Índice de celda actualmente seleccionado en el calendario anual (0..34).</summary>
        public int SelectedAnnualDayCellIndex { get; private set; }

        /// <summary>Evento emitido al cambiar la sección activa del menú.</summary>
        public event Action<MainMenuSection> OnSectionChanged;

        private static string _pendingGarageProfileId;

        /// <summary>
        /// Solicita que la próxima carga del menú abra el Garaje con la partida guardada indicada.
        /// Se usa al volver desde el resumen de jornada.
        /// </summary>
        public static void RequestReturnToGarage(string profileId)
        {
            _pendingGarageProfileId = profileId;
        }

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);
            ResolveDependencies(createCareerManagerIfMissing: false);
            WireStaticUiListeners();
            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
        }

        private void OnEnable()
        {
            InputSystem.onDeviceChange += HandleInputSystemDeviceChange;
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= HandleInputSystemDeviceChange;
        }

        private void HandleInputSystemDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad)
            {
                RefreshCoopModeUi();
            }
        }

        private void Start()
        {
            EnsureInitialized();
            RefreshAllUI();
            CampusUiThemeAsset.RegisterSceneClickSounds(_theme);
            StartMenuMusic();

            if (!string.IsNullOrWhiteSpace(_pendingGarageProfileId))
            {
                string pendingProfileId = _pendingGarageProfileId;
                _pendingGarageProfileId = null;

                if (_careerManager != null &&
                    (!_careerManager.HasActiveCareer ||
                     !string.Equals(_careerManager.ActiveCareer.ProfileId, pendingProfileId, StringComparison.Ordinal)))
                {
                    _careerManager.LoadProfile(pendingProfileId);
                    BindActiveCareerToSubsystems();
                    RefreshAllUI();
                }
            }

            bool hasActiveCareer = _careerManager != null && _careerManager.HasActiveCareer;

            if (_startPanel != null && !hasActiveCareer)
            {
                ShowSection(MainMenuSection.Start);
            }
            else if (hasActiveCareer)
            {
                ShowSection(MainMenuSection.Hub);
            }
            else
            {
                ShowSection(MainMenuSection.Profiles);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (TryDeactivateCoopLobbyInput())
                {
                    return;
                }

                HandleBackAction();
                return;
            }

            if (GamepadUiNavigationHelper.WasCancelPressedThisFrame())
            {
                if (TryExitCoopLobbyGamepadInput())
                {
                    return;
                }

                GamepadFriendlyInputField gamepadInput = _newProfileNameInput != null
                    ? _newProfileNameInput.GetComponent<GamepadFriendlyInputField>()
                    : null;
                if (gamepadInput != null && gamepadInput.ExitEditModeIfActive())
                {
                    return;
                }

                TMP_InputField focusedInput = EventSystem.current != null &&
                                              EventSystem.current.currentSelectedGameObject != null
                    ? EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>()
                    : null;
                if (focusedInput != null && focusedInput.isFocused)
                {
                    GamepadFriendlyInputField selectedGamepadInput = focusedInput.GetComponent<GamepadFriendlyInputField>();
                    if (selectedGamepadInput != null && selectedGamepadInput.ExitEditModeIfActive())
                    {
                        return;
                    }

                    focusedInput.DeactivateInputField();
                    return;
                }

                if (_newProfileNameInput != null && _newProfileNameInput.isFocused)
                {
                    _newProfileNameInput.DeactivateInputField();
                    return;
                }

                HandleBackAction();
                return;
            }

            if (CurrentSection == MainMenuSection.Calendar && !IsDeleteConfirmationOpen && Gamepad.current != null)
            {
                if (Gamepad.current.leftShoulder.wasPressedThisFrame)
                {
                    SelectAnnualMonthWithGamepadFocus(SelectedAnnualMonthIndex - 1);
                }
                else if (Gamepad.current.rightShoulder.wasPressedThisFrame)
                {
                    SelectAnnualMonthWithGamepadFocus(SelectedAnnualMonthIndex + 1);
                }
            }

            if (CurrentSection == MainMenuSection.Settings)
            {
                if (_settingsScrollRect == null && _settingsPanel != null)
                {
                    CacheSettingsScrollRect();
                }

                if (_settingsScrollRect != null && Gamepad.current != null)
                {
                    float rightStickY = Gamepad.current.rightStick.y.ReadValue();
                    if (Mathf.Abs(rightStickY) > 0.15f)
                    {
                        _settingsScrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                            _settingsScrollRect.verticalNormalizedPosition + (rightStickY * 1.15f * Time.unscaledDeltaTime));
                    }
                }
            }

            if (CurrentSection == MainMenuSection.Achievements && !IsDeleteConfirmationOpen)
            {
                if (_achievementsScrollRect == null && _achievementsPanel != null)
                {
                    CacheAchievementsScrollRect();
                }

                if (_achievementsScrollRect != null && Gamepad.current != null)
                {
                    float rightStickY = Gamepad.current.rightStick.y.ReadValue();
                    if (Mathf.Abs(rightStickY) > 0.15f)
                    {
                        _achievementsScrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                            _achievementsScrollRect.verticalNormalizedPosition + (rightStickY * 1.15f * Time.unscaledDeltaTime));
                    }
                }
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                _lastSelectedGameObject = eventSystem.currentSelectedGameObject;
                return;
            }

            GameObject selected = eventSystem.currentSelectedGameObject;
            if ((selected == null || !selected.activeInHierarchy) &&
                GamepadUiNavigationHelper.IsGamepadNavigationActiveThisFrame())
            {
                SelectDefaultControlForActiveContext();
                selected = eventSystem.currentSelectedGameObject;
            }

            if (IsSelectionOutsideActiveLanLobby(selected))
            {
                SelectDefaultControlForActiveContext();
                selected = eventSystem.currentSelectedGameObject;
            }

            TryCloseCoopPopoverIfSelectionOutside(selected);

            GameObject selectedBeforeAssist = selected;
            GamepadFriendlyInputField activeGamepadInput = ResolveActiveGamepadEditingInput();
            if (activeGamepadInput == null || !activeGamepadInput.IsEditingWithGamepad)
            {
                GamepadUiNavigationHelper.HandleDpadNavigationAssist(
                    GetActiveGamepadNavigationRoot(),
                    () =>
                    {
                        SelectDefaultControlForActiveContext();
                        return EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null;
                    });
            }
            selected = eventSystem.currentSelectedGameObject;

            if (IsSelectionOutsideActiveLanLobby(selected))
            {
                SelectDefaultControlForActiveContext();
                selected = eventSystem.currentSelectedGameObject;
            }

            if (selected != selectedBeforeAssist)
            {
                TryCloseCoopPopoverIfSelectionOutside(selected);
            }

            if (selected != _lastSelectedGameObject)
            {
                _lastSelectedGameObject = selected;
                if (selected != null &&
                    selected.activeInHierarchy &&
                    CurrentSection != MainMenuSection.Settings &&
                    CurrentSection != MainMenuSection.Achievements)
                {
                    GamepadUiNavigationHelper.EnsureSelectedVisibleInScrollRect(selected);
                }
            }
        }

        private void OnDestroy()
        {
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            UnsubscribeManagerEvents();
            UnwireStaticUiListeners();

            if (_loadingSpinnerSprite != null)
            {
                Destroy(_loadingSpinnerSprite);
                _loadingSpinnerSprite = null;
            }

            if (_loadingSpinnerTexture != null)
            {
                Destroy(_loadingSpinnerTexture);
                _loadingSpinnerTexture = null;
            }
        }

        private bool TryDeactivateCoopLobbyInput()
        {
            if (_lanLobbyController == null)
            {
                return false;
            }

            if (TryDeactivateInput(_lanLobbyController.JoinIpInput))
            {
                return true;
            }

            return TryDeactivateInput(_lanLobbyController.JoinPinInput);
        }

        private static bool TryDeactivateInput(TMP_InputField input)
        {
            if (input == null || !input.isFocused)
            {
                return false;
            }

            GamepadFriendlyInputField gamepadInput = input.GetComponent<GamepadFriendlyInputField>();
            if (gamepadInput != null && gamepadInput.ExitEditModeIfActive())
            {
                return true;
            }

            input.DeactivateInputField();
            return true;
        }

        private bool TryExitCoopLobbyGamepadInput()
        {
            if (_lanLobbyController == null)
            {
                return false;
            }

            GamepadFriendlyInputField ipGamepad = _lanLobbyController.JoinIpInput != null
                ? _lanLobbyController.JoinIpInput.GetComponent<GamepadFriendlyInputField>()
                : null;
            if (ipGamepad != null && ipGamepad.ExitEditModeIfActive())
            {
                return true;
            }

            GamepadFriendlyInputField pinGamepad = _lanLobbyController.JoinPinInput != null
                ? _lanLobbyController.JoinPinInput.GetComponent<GamepadFriendlyInputField>()
                : null;
            return pinGamepad != null && pinGamepad.ExitEditModeIfActive();
        }

        /// <summary>
        /// Cierra el popover cooperativo cuando el foco de gamepad sale de su panel.
        /// Devuelve true si el popover estaba abierto y se ha cerrado.
        /// </summary>
        public bool TryCloseCoopPopoverIfSelectionOutside(GameObject selected)
        {
            if (IsCoopPopoverOpen &&
                _coopModePopoverPanel != null &&
                selected != null &&
                selected.activeInHierarchy &&
                !selected.transform.IsChildOf(_coopModePopoverPanel.transform))
            {
                _lanLobbyController?.ClosePopover();
                return true;
            }

            return false;
        }

        private GamepadFriendlyInputField ResolveActiveGamepadEditingInput()
        {
            GamepadFriendlyInputField profileInput = _newProfileNameInput != null
                ? _newProfileNameInput.GetComponent<GamepadFriendlyInputField>()
                : null;
            if (profileInput != null && profileInput.IsEditingWithGamepad)
            {
                return profileInput;
            }

            if (_lanLobbyController == null)
            {
                return profileInput;
            }

            GamepadFriendlyInputField ipInput = _lanLobbyController.JoinIpInput != null
                ? _lanLobbyController.JoinIpInput.GetComponent<GamepadFriendlyInputField>()
                : null;
            if (ipInput != null && ipInput.IsEditingWithGamepad)
            {
                return ipInput;
            }

            GamepadFriendlyInputField pinInput = _lanLobbyController.JoinPinInput != null
                ? _lanLobbyController.JoinPinInput.GetComponent<GamepadFriendlyInputField>()
                : null;
            return pinInput != null && pinInput.IsEditingWithGamepad ? pinInput : profileInput;
        }

        private Transform GetActiveGamepadNavigationRoot()
        {
            if (IsDeleteConfirmationOpen && _deleteConfirmModal != null)
            {
                return _deleteConfirmModal.transform;
            }

            if (IsCoopPopoverOpen && _coopModePopoverPanel != null)
            {
                return _coopModePopoverPanel.transform;
            }

            GameObject panel = CurrentSection switch
            {
                MainMenuSection.Start => _startPanel,
                MainMenuSection.Profiles => _profilesPanel,
                MainMenuSection.Hub => _hubPanel,
                MainMenuSection.Shop => _shopPanel,
                MainMenuSection.Customize => _customizePanel,
                MainMenuSection.Stats => _statsPanel,
                MainMenuSection.Achievements => _achievementsPanel,
                MainMenuSection.Calendar => _calendarPanel,
                MainMenuSection.Settings => _settingsPanel,
                MainMenuSection.LanLobby => _lanLobbyController != null
                    ? _lanLobbyController.ActiveLobbyViewRoot ?? _lanLobbyPanel
                    : _lanLobbyPanel,
                _ => null
            };

            return panel != null ? panel.transform : transform;
        }

        private void HandleInputDeviceModeChanged(InputDeviceMode mode)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (mode == InputDeviceMode.KeyboardMouse)
            {
                GamepadUiNavigationHelper.ClearSelectionUnlessInputFieldFocused();
                return;
            }

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            if (mode == InputDeviceMode.Gamepad &&
                IsSelectionOutsideActiveLanLobby(eventSystem.currentSelectedGameObject))
            {
                SelectDefaultControlForActiveContext();
                return;
            }

            if (eventSystem.currentSelectedGameObject == null ||
                !eventSystem.currentSelectedGameObject.activeInHierarchy)
            {
                SelectDefaultControlForActiveContext();
            }
        }

        /// <summary>
        /// Configura manualmente las dependencias principales (útil para tests unitarios o scaffolding).
        /// </summary>
        public void SetReferences(
            CareerManager careerManager,
            GarageShopUI garageShopUI = null,
            GarageBusShowcaseController showcaseController = null,
            string gameplaySceneName = null)
        {
            UnsubscribeManagerEvents();

            _careerManager = careerManager;
            if (garageShopUI != null)
            {
                _garageShopUI = garageShopUI;
            }

            if (showcaseController != null)
            {
                _showcaseController = showcaseController;
            }

            if (gameplaySceneName != null)
            {
                _gameplaySceneName = gameplaySceneName;
            }

            _isInitialized = false;
            EnsureInitialized();
            RefreshAllUI();
        }

        /// <summary>
        /// Configura manualmente los paneles de sección (útil para tests unitarios).
        /// </summary>
        public void SetSectionPanels(
            GameObject profilesPanel,
            GameObject hubPanel,
            GameObject shopPanel,
            GameObject statsPanel,
            GameObject calendarPanel,
            GameObject settingsPanel)
        {
            _profilesPanel = profilesPanel;
            _hubPanel = hubPanel;
            _shopPanel = shopPanel;
            _statsPanel = statsPanel;
            _calendarPanel = calendarPanel;
            _settingsPanel = settingsPanel;
            CacheSettingsScrollRect();
            CacheAchievementsScrollRect();
            ResolveFallbackUiReferences();
        }

        /// <summary>
        /// Configura manualmente el panel de personalización del autobús.
        /// </summary>
        public void SetCustomizePanel(GameObject customizePanel)
        {
            _customizePanel = customizePanel;
        }

        /// <summary>
        /// Configura manualmente los textos de salida principales (útil para tests unitarios).
        /// </summary>
        public void SetOutputTexts(
            TMP_Text hubHeaderText,
            TMP_Text profilesSummaryText,
            TMP_Text statsText,
            TMP_Text calendarText,
            TMP_Text shopText = null,
            TMP_Text settingsSummaryText = null)
        {
            _hubHeaderText = hubHeaderText;
            _profilesSummaryText = profilesSummaryText;
            _statsText = statsText;
            _calendarText = calendarText;
            _shopText = shopText;
            _settingsSummaryText = settingsSummaryText;
            RefreshAllUI();
        }

        /// <summary>
        /// Alterna la visibilidad de paneles mostrando únicamente la sección solicitada.
        /// </summary>
        public void ShowSection(MainMenuSection section)
        {
            EnsureInitialized();
            ApplySection(section);
        }

        /// <summary>
        /// Aplica la sección solicitada sin re-inicializar dependencias (evita recursión desde Init y Start).
        /// </summary>
        private void ApplySection(MainMenuSection section)
        {
            if (section != MainMenuSection.Hub)
            {
                HideWeekDayDetailPopup();
            }
            if (section == MainMenuSection.Settings && CurrentSection != MainMenuSection.Settings)
            {
                bool hasCareer = _careerManager != null && _careerManager.HasActiveCareer;
                _settingsReturnSection = (!hasCareer || CurrentSection == MainMenuSection.Profiles)
                    ? MainMenuSection.Profiles
                    : MainMenuSection.Hub;
            }

            CurrentSection = section;

            if (section != MainMenuSection.Hub &&
                _lanLobbyController != null &&
                _lanLobbyController.IsPopoverOpen)
            {
                _lanLobbyController.ClosePopover();
            }

            bool hasActiveCareer = _careerManager != null && _careerManager.HasActiveCareer;
            bool showHeader = section != MainMenuSection.Profiles &&
                              section != MainMenuSection.Start &&
                              hasActiveCareer;
            SetPanelActive(_headerPanel, showHeader);
            ApplyHeaderVisualState(section);
            SetPanelActive(_startPanel, section == MainMenuSection.Start);

            SetPanelActive(_profilesPanel, section == MainMenuSection.Profiles);
            SetPanelActive(_hubPanel, section == MainMenuSection.Hub);
            SetPanelActive(_shopPanel, section == MainMenuSection.Shop);
            SetPanelActive(_customizePanel, section == MainMenuSection.Customize);
            SetPanelActive(_statsPanel, section == MainMenuSection.Stats);
            SetPanelActive(_achievementsPanel, section == MainMenuSection.Achievements);
            SetPanelActive(_calendarPanel, section == MainMenuSection.Calendar);
            SetPanelActive(_settingsPanel, section == MainMenuSection.Settings);
            SetPanelActive(_lanLobbyPanel, section == MainMenuSection.LanLobby);

            if (section == MainMenuSection.Hub)
            {
                RefreshCoopModeUi();
            }

            if (section == MainMenuSection.Achievements)
            {
                if (_achievementsScrollRect == null)
                {
                    CacheAchievementsScrollRect();
                }

                if (_achievementsScrollRect != null)
                {
                    _achievementsScrollRect.verticalNormalizedPosition = 1f;
                }
            }

            SetPanelActive(_deleteConfirmModal, false);
            _pendingDeleteProfileId = null;

            if (section != MainMenuSection.Settings && _settingsSavedFeedbackText != null)
            {
                _settingsSavedFeedbackText.text = string.Empty;
            }

            RefreshAllUI();
            SelectDefaultControlForActiveContext();
            OnSectionChanged?.Invoke(section);
        }

        private void SelectDefaultControlForActiveContext()
        {
            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                return;
            }

            if (IsDeleteConfirmationOpen)
            {
                if (!GamepadUiNavigationHelper.SelectFirstInteractable(_cancelDeleteButton, _confirmDeleteButton) &&
                    _deleteConfirmModal != null)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_deleteConfirmModal.transform);
                }

                return;
            }

            if (IsCoopPopoverOpen)
            {
                if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                        _lanLobbyController.OptionPrimaryButton,
                        _lanLobbyController.OptionSecondaryButton) &&
                    _coopModePopoverPanel != null)
                {
                    GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_coopModePopoverPanel.transform);
                }

                return;
            }

            switch (CurrentSection)
            {
                case MainMenuSection.Start:
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(_startCtaButton) && _startPanel != null)
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_startPanel.transform);
                    }

                    break;

                case MainMenuSection.Profiles:
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(_profileSelectButtons) &&
                        !GamepadUiNavigationHelper.SelectFirstInteractable(
                            _createProfileButton,
                            _newProfileNameInput,
                            _profilesSettingsButton) &&
                        _profilesPanel != null)
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_profilesPanel.transform);
                    }

                    break;

                case MainMenuSection.Hub:
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                            _playShiftButton,
                            _customizeActionButton,
                            _upgradesActionButton,
                            _navShopButton,
                            _navCustomizeButton,
                            _navStatsButton,
                            _navAchievementsButton,
                            _navCalendarButton,
                            _navSettingsButton) &&
                        _hubPanel != null)
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_hubPanel.transform);
                    }

                    break;

                case MainMenuSection.Shop:
                    Button firstUpgrade = _upgradeButtons != null && _upgradeButtons.Length > 0 ? _upgradeButtons[0] : null;
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(firstUpgrade) &&
                        !GamepadUiNavigationHelper.SelectFirstInteractable(_upgradeButtons) &&
                        (_shopPanel == null || !GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_shopPanel.transform)))
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_navHubButton, _navShopButton);
                    }

                    break;

                case MainMenuSection.Customize:
                    Button firstCosmetic = _cosmeticButtons != null && _cosmeticButtons.Length > 0 ? _cosmeticButtons[0] : null;
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(firstCosmetic) &&
                        !GamepadUiNavigationHelper.SelectFirstInteractable(_cosmeticButtons) &&
                        (_customizePanel == null || !GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_customizePanel.transform)))
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_navHubButton, _navCustomizeButton);
                    }

                    break;

                case MainMenuSection.Stats:
                    Selectable firstKpi = _statsKpiSelectables != null && _statsKpiSelectables.Length > 0
                        ? _statsKpiSelectables[0]
                        : null;
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(firstKpi) &&
                        !GamepadUiNavigationHelper.SelectFirstInteractable(_statsKpiSelectables) &&
                        (_statsPanel == null || !GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_statsPanel.transform)))
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_navHubButton, _navStatsButton);
                    }

                    break;

                case MainMenuSection.Achievements:
                    if ((_achievementsPanel == null || !GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_achievementsPanel.transform)))
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_navHubButton, _navAchievementsButton);
                    }

                    break;

                case MainMenuSection.Calendar:
                    int targetCellIndex = _openAnnualAtCurrentShiftDay ? SelectedAnnualDayCellIndex : 0;
                    _openAnnualAtCurrentShiftDay = false;
                    Button targetDayCell = _annualDayCellButtons != null &&
                                           targetCellIndex >= 0 &&
                                           targetCellIndex < _annualDayCellButtons.Length
                        ? _annualDayCellButtons[targetCellIndex]
                        : null;
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(targetDayCell) &&
                        !GamepadUiNavigationHelper.SelectFirstInteractable(_annualDayCellButtons) &&
                        (_calendarPanel == null || !GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_calendarPanel.transform)))
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractable(_navHubButton, _navCalendarButton);
                    }

                    break;

                case MainMenuSection.Settings:
                    if (!GamepadUiNavigationHelper.SelectFirstInteractable(
                            _masterVolumeSlider,
                            _musicVolumeSlider,
                            _sfxVolumeSlider,
                            _cameraSensitivitySlider,
                            _gamepadCameraSensitivitySlider,
                            _qualityLevelSlider,
                            _saveSettingsButton) &&
                        _settingsPanel != null)
                    {
                        GamepadUiNavigationHelper.SelectFirstInteractableInRoot(_settingsPanel.transform);
                    }

                    break;

                case MainMenuSection.LanLobby:
                    if (_lanLobbyController != null &&
                        _lanLobbyController.ActiveLobbyView == LanLobbyViewMode.Host)
                    {
                        bool hostControlSelected =
                            GamepadUiNavigationHelper.SelectFirstInteractable(_lanLobbyController.HostStartShiftButton) ||
                            GamepadUiNavigationHelper.SelectFirstInteractable(_lanLobbyController.HostBackButton) ||
                            (_lanLobbyController.ActiveLobbyViewRoot != null &&
                             GamepadUiNavigationHelper.SelectFirstInteractableInRoot(
                                 _lanLobbyController.ActiveLobbyViewRoot.transform));

                        if (!hostControlSelected)
                        {
                            EventSystem.current?.SetSelectedGameObject(null);
                        }
                    }
                    else if (_lanLobbyController != null)
                    {
                        if (!GamepadUiNavigationHelper.SelectFirstInteractable(_lanLobbyController.JoinIpInput) &&
                            !GamepadUiNavigationHelper.SelectFirstInteractable(
                                _lanLobbyController.JoinPinInput,
                                _lanLobbyController.JoinConnectButton,
                                _lanLobbyController.JoinBackButton) &&
                            _lanLobbyController.ActiveLobbyViewRoot != null)
                        {
                            GamepadUiNavigationHelper.SelectFirstInteractableInRoot(
                                _lanLobbyController.ActiveLobbyViewRoot.transform);
                        }
                    }

                    break;
            }
        }

        /// <summary>
        /// Mantiene la barra global activa para la navegación y los tests, pero la oculta
        /// visualmente en las pantallas que usan su propia cabecera de panel derecho.
        /// </summary>
        private void ApplyHeaderVisualState(MainMenuSection section)
        {
            if (_headerCanvasGroup == null)
            {
                return;
            }

            bool hideBehindRightPanel = section == MainMenuSection.Shop ||
                                        section == MainMenuSection.Customize ||
                                        section == MainMenuSection.Stats ||
                                        section == MainMenuSection.Achievements ||
                                        section == MainMenuSection.Settings;

            bool disableHeaderInteraction = hideBehindRightPanel || section == MainMenuSection.LanLobby;
            _headerCanvasGroup.alpha = hideBehindRightPanel ? 0f : 1f;
            _headerCanvasGroup.blocksRaycasts = !disableHeaderInteraction;
            _headerCanvasGroup.interactable = !disableHeaderInteraction;
        }

        /// <summary>
        /// Indica si la selección actual de gamepad está fuera de la vista activa del lobby LAN.
        /// </summary>
        private bool IsSelectionOutsideActiveLanLobby(GameObject selected)
        {
            if (CurrentSection != MainMenuSection.LanLobby)
            {
                return false;
            }

            GameObject activeRoot = _lanLobbyController != null
                ? _lanLobbyController.ActiveLobbyViewRoot
                : null;
            if (activeRoot == null)
            {
                activeRoot = _lanLobbyPanel;
            }

            if (activeRoot == null)
            {
                return false;
            }

            return selected == null ||
                   !selected.activeInHierarchy ||
                   !selected.transform.IsChildOf(activeRoot.transform);
        }

        /// <summary>
        /// Enlaza el panel de la pantalla de Inicio y, si el menú ya está inicializado, lo muestra.
        /// </summary>
        public void SetStartPanel(GameObject startPanel)
        {
            _startPanel = startPanel;
            if (_isInitialized)
            {
                ShowSection(MainMenuSection.Start);
            }
        }

        /// <summary>
        /// Navega desde la pantalla de Inicio al selector de perfiles.
        /// </summary>
        public void OpenProfilesFromStart()
        {
            ShowSection(MainMenuSection.Profiles);
        }

        /// <summary>
        /// Ejecuta la acción de Atrás/Escape según la sección activa o el modal abierto.
        /// </summary>
        public bool HandleBackAction()
        {
            if (IsDeleteConfirmationOpen)
            {
                CancelDeleteProfile();
                return true;
            }

            if (IsCoopPopoverOpen)
            {
                _lanLobbyController.HandlePopoverBack();
                return true;
            }

            switch (CurrentSection)
            {
                case MainMenuSection.Start:
                    return false;

                case MainMenuSection.Profiles:
                    if (_startPanel != null)
                    {
                        ShowSection(MainMenuSection.Start);
                        return true;
                    }

                    return false;

                case MainMenuSection.Hub:
                    ExitToProfiles();
                    return true;

                case MainMenuSection.Shop:
                case MainMenuSection.Customize:
                case MainMenuSection.Stats:
                case MainMenuSection.Achievements:
                case MainMenuSection.Calendar:
                    ShowSection(MainMenuSection.Hub);
                    return true;

                case MainMenuSection.Settings:
                    bool hasCareer = _careerManager != null && _careerManager.HasActiveCareer;
                    ShowSection(hasCareer ? _settingsReturnSection : MainMenuSection.Profiles);
                    return true;

                case MainMenuSection.LanLobby:
                    if (_lanLobbyController != null)
                    {
                        _lanLobbyController.LeaveLobbyToHub();
                    }
                    else
                    {
                        ShowSection(MainMenuSection.Hub);
                    }

                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Envuelve <see cref="HandleBackAction"/> para poder enlazarlo desde botones de UI.
        /// </summary>
        public void HandleBackRequested()
        {
            HandleBackAction();
        }

        /// <summary>
        /// Descarga la vista de partida activa sin borrar el guardado en disco y vuelve a la pantalla de perfiles.
        /// </summary>
        public void ExitToProfiles()
        {
            EnsureInitialized();
            _selectedCalendarDayIndex = -1;
            SelectedAnnualMonthIndex = 1;
            SelectedAnnualDayCellIndex = 0;

            if (_careerManager != null && _careerManager.HasActiveCareer)
            {
                _careerManager.SetActiveCareer(null, saveImmediately: false);
            }

            SetProfilesFeedback(string.Empty);
            ShowSection(MainMenuSection.Profiles);
        }

        /// <summary>
        /// Selecciona una de las 7 viñetas del calendario semanal digital (0 = LUN .. 6 = DOM).
        /// </summary>
        public void SelectCalendarDay(int index)
        {
            EnsureInitialized();
            int clamped = Mathf.Clamp(index, 0, CalendarDisplayDays - 1);
            bool toggleOff = _weekDayPopupGo != null && _weekDayPopupGo.activeSelf && _lastPopupDayIndex == clamped;
            _selectedCalendarDayIndex = clamped;
            RefreshHubAndCalendarUI();

            if (toggleOff)
            {
                HideWeekDayDetailPopup();
            }
            else
            {
                ShowWeekDayDetailPopup(clamped);
            }
        }

        private void HideWeekDayDetailPopup()
        {
            if (_weekDayPopupGo != null)
            {
                _weekDayPopupGo.SetActive(false);
            }
            _lastPopupDayIndex = -1;
        }

        private void ShowWeekDayDetailPopup(int dayIndex)
        {
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            if (career == null)
            {
                HideWeekDayDetailPopup();
                return;
            }

            EnsureWeekDayDetailPopupCreated();
            if (_weekDayPopupGo == null)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;
            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(career.Calendar, career.BaseSeed);

            _lastPopupDayIndex = dayIndex;
            _weekDayPopupGo.SetActive(true);

            if (dayIndex < week.Count)
            {
                WeekDayPreview selected = week[dayIndex];
                DailyEventDefinition ev = selected.DailyEvent ?? DailyEventDefinition.None;
                bool isAdverse = IsAdverseEvent(ev);
                bool hasSpecial = !string.Equals(ev.Id, DailyEventDefinition.None.Id, StringComparison.Ordinal);

                string stateTag = selected.IsCurrent
                    ? "HOY"
                    : (selected.IsCompleted ? "COMPLETADA" : "PREVISTA");

                string hoursStr = (_calendarDayHoursTexts != null &&
                                   dayIndex < _calendarDayHoursTexts.Length &&
                                   _calendarDayHoursTexts[dayIndex] != null &&
                                   !string.IsNullOrWhiteSpace(_calendarDayHoursTexts[dayIndex].text))
                    ? _calendarDayHoursTexts[dayIndex].text
                    : ShiftSchedule.SelectVariableScheduleForDay(selected.DaySeed, GameplayTuning.Default.Shift).FormatRange24h();

                if (_weekDayPopupAccentBar != null)
                {
                    _weekDayPopupAccentBar.color = isAdverse
                        ? theme.AlertRed
                        : (hasSpecial ? theme.SignalAmber : theme.BusGreenSoft);
                }

                if (_weekDayPopupTitleText != null)
                {
                    _weekDayPopupTitleText.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} · {1}",
                        selected.DayName.ToUpperInvariant(),
                        stateTag);
                }

                if (_weekDayPopupHoursText != null)
                {
                    _weekDayPopupHoursText.text = $"Horario: {hoursStr}  (Jornada {selected.ShiftNumber})";
                }

                if (_weekDayPopupEventTitleText != null)
                {
                    _weekDayPopupEventTitleText.text = hasSpecial ? $"Incidencia: {ev.Title}" : "Sin incidencias · Jornada Normal";
                    _weekDayPopupEventTitleText.color = isAdverse
                        ? theme.AlertRed
                        : (hasSpecial ? theme.OchreAccent : theme.BusGreen);
                }

                if (_weekDayPopupEventBodyText != null)
                {
                    _weekDayPopupEventBodyText.text = DailyEventExplanationFormatter.GetNumberedExplanation(ev);
                }
            }
            else
            {
                string dayName = FullSpanishDayNames[dayIndex];
                if (_weekDayPopupAccentBar != null)
                {
                    _weekDayPopupAccentBar.color = theme.OffDutyGrey;
                }

                if (_weekDayPopupTitleText != null)
                {
                    _weekDayPopupTitleText.text = $"{dayName.ToUpperInvariant()} · FIN DE SEMANA";
                }

                if (_weekDayPopupHoursText != null)
                {
                    _weekDayPopupHoursText.text = "Horario: Sin servicio";
                }

                if (_weekDayPopupEventTitleText != null)
                {
                    _weekDayPopupEventTitleText.text = "Sin incidencias · Descanso semanal";
                    _weekDayPopupEventTitleText.color = theme.InkMuted;
                }

                if (_weekDayPopupEventBodyText != null)
                {
                    _weekDayPopupEventBodyText.text = "Las cocheras permanecen cerradas durante el fin de semana. No hay turno programado.";
                }
            }
        }

        private void EnsureWeekDayDetailPopupCreated()
        {
            if (_weekDayPopupGo != null)
            {
                return;
            }

            Transform parentTf = _hubPanel != null ? _hubPanel.transform : null;
            if (parentTf == null)
            {
                Canvas rootCanvas = GetComponentInParent<Canvas>();
                if (rootCanvas == null) rootCanvas = FindAnyObjectByType<Canvas>();
                parentTf = rootCanvas != null ? rootCanvas.transform : null;
            }

            if (parentTf == null)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;

            _weekDayPopupGo = new GameObject("Panel_WeekDayDetailPopup", typeof(RectTransform), typeof(Image));
            _weekDayPopupGo.transform.SetParent(parentTf, false);
            _weekDayPopupGo.transform.SetAsLastSibling();

            RectTransform rt = _weekDayPopupGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(28f, -104f);
            rt.sizeDelta = new Vector2(390f, 248f);

            Sprite cardSkin = theme.PaperSkin != null ? theme.PaperSkin : theme.PanelSkin;
            Image bgImg = _weekDayPopupGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                bgImg,
                cardSkin,
                theme.PaperSurface,
                cardSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            bgImg.raycastTarget = true;
            CampusUiTheme.ApplyBorder(_weekDayPopupGo, theme.PaperBorder, 2f);

            GameObject accentGo = new GameObject("Accent_TopBar", typeof(RectTransform), typeof(Image));
            accentGo.transform.SetParent(_weekDayPopupGo.transform, false);
            RectTransform accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = Vector2.zero;
            accentRt.sizeDelta = new Vector2(0f, 6f);
            _weekDayPopupAccentBar = accentGo.GetComponent<Image>();
            _weekDayPopupAccentBar.color = theme.BusGreenSoft;
            _weekDayPopupAccentBar.raycastTarget = false;

            _weekDayPopupTitleText = CreateLoadingText(
                _weekDayPopupGo.transform,
                "Text_WeekDayPopupTitle",
                "LUNES · HOY",
                theme.GetFont(TextRole.SectionHeader),
                20f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                theme.InkDark,
                new Vector2(0f, 1f),
                new Vector2(166f, -30f),
                new Vector2(296f, 28f));

            GameObject closeBtnGo = new GameObject("Btn_WeekDayPopupClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnGo.transform.SetParent(_weekDayPopupGo.transform, false);
            RectTransform closeRt = closeBtnGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -14f);
            closeRt.sizeDelta = new Vector2(28f, 28f);

            Image closeImg = closeBtnGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                closeImg,
                theme.OutlineButtonSkin != null ? theme.OutlineButtonSkin : theme.ButtonSkin,
                Color.white,
                Image.Type.Sliced);
            CampusUiTheme.ApplyBorder(closeBtnGo, theme.PaperBorder, 1.5f);

            Button closeBtn = closeBtnGo.GetComponent<Button>();
            var closeColors = closeBtn.colors;
            closeColors.normalColor = theme.InkMuted;
            closeColors.highlightedColor = theme.InkDark;
            closeColors.pressedColor = theme.AlertRed;
            closeBtn.colors = closeColors;
            closeBtn.onClick.AddListener(HideWeekDayDetailPopup);
            CampusUiThemeAsset.AttachClickSound(closeBtn, theme);

            CreateLoadingText(
                closeBtnGo.transform,
                "Text_CloseX",
                "X",
                theme.GetFont(TextRole.Label),
                16f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                theme.InkDark,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(24f, 24f));

            _weekDayPopupHoursText = CreateLoadingText(
                _weekDayPopupGo.transform,
                "Text_WeekDayPopupHours",
                "Horario: 09:00 - 12:00",
                theme.GetFont(TextRole.Label),
                17f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                theme.InkMuted,
                new Vector2(0f, 1f),
                new Vector2(195f, -64f),
                new Vector2(354f, 24f));

            _weekDayPopupEventTitleText = CreateLoadingText(
                _weekDayPopupGo.transform,
                "Text_WeekDayPopupEventTitle",
                "Sin incidencias",
                theme.GetFont(TextRole.Label),
                18f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                theme.BusGreen,
                new Vector2(0f, 1f),
                new Vector2(195f, -98f),
                new Vector2(354f, 26f));

            _weekDayPopupEventBodyText = CreateLoadingText(
                _weekDayPopupGo.transform,
                "Text_WeekDayPopupEventBody",
                string.Empty,
                theme.GetFont(TextRole.Body),
                16f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0f, 1f),
                new Vector2(195f, -176f),
                new Vector2(354f, 114f),
                wrap: true);
            _weekDayPopupEventBodyText.lineSpacing = 4f;

            _weekDayPopupGo.SetActive(false);
        }

        /// <summary>
        /// Abre la vista modal del calendario anual (INT-08) enfocada en el mes actual (Día 1).
        /// </summary>
        public void OpenAnnualCalendar()
        {
            EnsureInitialized();
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            SelectedAnnualMonthIndex = career != null
                ? AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar)
                : 1;
            SelectedAnnualDayCellIndex = 0;
            _openAnnualAtCurrentShiftDay = false;
            RefreshAnnualCalendarUI();
            ShowSection(MainMenuSection.Calendar);
        }

        /// <summary>
        /// Abre el calendario anual enfocando el día actual del próximo turno en el mes correspondiente.
        /// </summary>
        public void OpenAnnualCalendarForNextShift()
        {
            EnsureInitialized();
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            SelectedAnnualMonthIndex = career != null
                ? AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar)
                : 1;
            SelectedAnnualDayCellIndex = ResolveDefaultAnnualCellIndex(career, SelectedAnnualMonthIndex);
            _openAnnualAtCurrentShiftDay = true;
            RefreshAnnualCalendarUI();
            ShowSection(MainMenuSection.Calendar);
        }

        /// <summary>
        /// Selecciona un mes (1..12) dentro de la vista anual del calendario (INT-08).
        /// </summary>
        public void SelectAnnualMonth(int monthIndex)
        {
            EnsureInitialized();
            SelectedAnnualMonthIndex = Mathf.Clamp(monthIndex, 1, AnnualMonthCount);
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            SelectedAnnualDayCellIndex = ResolveDefaultAnnualCellIndex(career, SelectedAnnualMonthIndex);
            RefreshAnnualCalendarUI();
        }

        private void SelectAnnualMonthWithGamepadFocus(int monthIndex)
        {
            SelectAnnualMonth(Mathf.Clamp(monthIndex, 1, AnnualMonthCount));
            SelectedAnnualDayCellIndex = 0;
            RefreshAnnualCalendarUI();

            if (!InputDeviceModeTracker.IsGamepadActive)
            {
                return;
            }

            if (_annualDayCellButtons != null &&
                _annualDayCellButtons.Length > 0 &&
                GamepadUiNavigationHelper.SelectFirstInteractable(_annualDayCellButtons[0]))
            {
                return;
            }

            if (!GamepadUiNavigationHelper.SelectFirstInteractable(_annualDayCellButtons))
            {
                SelectDefaultControlForActiveContext();
            }
        }

        /// <summary>
        /// Selecciona una celda diaria (0..34) del mes visible en el calendario anual (INT-08).
        /// </summary>
        public void SelectAnnualDay(int cellIndex)
        {
            EnsureInitialized();
            SelectedAnnualDayCellIndex = Mathf.Clamp(cellIndex, 0, AnnualGridCellCount - 1);
            RefreshAnnualCalendarUI();
        }

        /// <summary>
        /// Crea un nuevo perfil de carrera sanitizando el identificador, lo selecciona y muestra el Hub (INT-02).
        /// </summary>
        public CareerState CreateAndSelectProfile(string driverName)
        {
            EnsureInitialized();

            string visibleName = string.IsNullOrWhiteSpace(driverName) ? "Conductor" : driverName.Trim();
            string baseId = SaveProfileNameValidator.SanitizeOrFallback(visibleName, "driver_1");
            string uniqueId = ResolveUniqueProfileId(baseId);

            CareerState career = _careerManager.CreateProfile(uniqueId, visibleName);
            if (_newProfileNameInput != null)
            {
                _newProfileNameInput.SetTextWithoutNotify(string.Empty);
            }

            _selectedCalendarDayIndex = -1;
            SelectedAnnualMonthIndex = AnnualCalendarSchedule.GetCurrentMonthIndex(career.Calendar);
            SelectedAnnualDayCellIndex = ResolveDefaultAnnualCellIndex(career, SelectedAnnualMonthIndex);
            SetProfilesFeedback($"Perfil '{career.DriverName}' creado y activado ({career.ProfileId}).");
            BindActiveCareerToSubsystems();
            RefreshAllUI();
            ShowSection(MainMenuSection.Hub);
            return career;
        }

        /// <summary>
        /// Carga un perfil guardado por su identificador y abre el Hub de garaje (INT-02).
        /// </summary>
        public bool SelectProfile(string profileId)
        {
            EnsureInitialized();

            if (string.IsNullOrWhiteSpace(profileId) || !_careerManager.LoadProfile(profileId))
            {
                SetProfilesFeedback($"No se pudo cargar el perfil '{profileId}'.");
                return false;
            }

            _selectedCalendarDayIndex = -1;
            CareerState loadedCareer = _careerManager.ActiveCareer;
            SelectedAnnualMonthIndex = loadedCareer != null
                ? AnnualCalendarSchedule.GetCurrentMonthIndex(loadedCareer.Calendar)
                : 1;
            SelectedAnnualDayCellIndex = ResolveDefaultAnnualCellIndex(loadedCareer, SelectedAnnualMonthIndex);
            SetProfilesFeedback($"Perfil cargado: {_careerManager.ActiveCareer.DriverName}.");
            BindActiveCareerToSubsystems();
            RefreshAllUI();
            ShowSection(MainMenuSection.Hub);
            return true;
        }

        /// <summary>
        /// Elimina un perfil guardado y selecciona otro disponible o vuelve al selector de perfiles (INT-02).
        /// </summary>
        public bool DeleteProfile(string profileId)
        {
            EnsureInitialized();

            if (string.IsNullOrWhiteSpace(profileId) || !_careerManager.DeleteProfile(profileId))
            {
                SetProfilesFeedback($"No se encontró el perfil '{profileId}' para eliminar.");
                return false;
            }

            IReadOnlyList<ProfileSlotSummary> remaining = _careerManager.ListProfiles();
            if (!_careerManager.HasActiveCareer)
            {
                _selectedCalendarDayIndex = -1;
                if (remaining.Count > 0)
                {
                    _careerManager.LoadProfile(remaining[0].ProfileId);
                    CareerState reloaded = _careerManager.ActiveCareer;
                    SelectedAnnualMonthIndex = reloaded != null
                        ? AnnualCalendarSchedule.GetCurrentMonthIndex(reloaded.Calendar)
                        : 1;
                    SelectedAnnualDayCellIndex = ResolveDefaultAnnualCellIndex(reloaded, SelectedAnnualMonthIndex);
                    BindActiveCareerToSubsystems();
                    RefreshAllUI();
                }
                else
                {
                    SelectedAnnualMonthIndex = 1;
                    SelectedAnnualDayCellIndex = 0;
                    BindActiveCareerToSubsystems();
                    RefreshAllUI();
                    ShowSection(MainMenuSection.Profiles);
                }
            }
            else
            {
                RefreshAllUI();
            }

            SetProfilesFeedback($"Perfil '{profileId}' eliminado.");
            return true;
        }

        /// <summary>
        /// Solicita la confirmación de borrado de un perfil abriendo el modal sin eliminar todavía (INT-02).
        /// </summary>
        public void RequestDeleteProfile(string profileId)
        {
            EnsureInitialized();

            if (string.IsNullOrWhiteSpace(profileId) ||
                _careerManager == null ||
                _careerManager.Repository == null ||
                !_careerManager.Repository.ProfileExists(profileId))
            {
                SetProfilesFeedback($"No se encontró el perfil '{profileId}' para eliminar.");
                return;
            }

            _pendingDeleteProfileId = profileId;
            SetPanelActive(_deleteConfirmModal, true);
            SelectDefaultControlForActiveContext();
        }

        /// <summary>
        /// Confirma el borrado del perfil pendiente y cierra el modal.
        /// </summary>
        public void ConfirmDeleteProfile()
        {
            string profileId = _pendingDeleteProfileId;
            _pendingDeleteProfileId = null;
            SetPanelActive(_deleteConfirmModal, false);

            if (!string.IsNullOrWhiteSpace(profileId))
            {
                DeleteProfile(profileId);
            }

            SelectDefaultControlForActiveContext();
        }

        /// <summary>
        /// Cancela el borrado pendiente y cierra el modal sin eliminar el perfil.
        /// </summary>
        public void CancelDeleteProfile()
        {
            _pendingDeleteProfileId = null;
            SetPanelActive(_deleteConfirmModal, false);
            SelectDefaultControlForActiveContext();
        }

        /// <summary>
        /// Enlaza los sellos de evento del calendario anual y refresca la vista si ya está inicializada.
        /// </summary>
        public void SetAnnualEventStamps(EventStampWidget[] stamps)
        {
            _annualEventStamps = stamps;
            if (_isInitialized)
            {
                RefreshAnnualCalendarUI();
            }
        }

        /// <summary>
        /// Enlaza dinámicamente o actualiza los botones de ranuras de perfiles disponibles (INT-02).
        /// </summary>
        public void BindProfileSlotButtons(
            Button[] selectButtons,
            TMP_Text[] labels = null,
            Button[] deleteButtons = null)
        {
            _profileSelectButtons = selectButtons;
            if (labels != null)
            {
                _profileSlotLabels = labels;
            }

            if (deleteButtons != null)
            {
                _profileDeleteButtons = deleteButtons;
            }

            EnsureInitialized();
            RefreshProfilesUI();
        }

        /// <summary>
        /// Compra el siguiente nivel de la mejora indicada delegando en <see cref="GarageShopUI"/> (INT-09).
        /// </summary>
        public UpgradePurchaseResult PurchaseUpgrade(UpgradeCategory category)
        {
            EnsureInitialized();
            if (_garageShopUI == null)
            {
                return new UpgradePurchaseResult(UpgradePurchaseOutcome.UpgradeNotFound, category, 0, 0, 0.0, 0.0);
            }

            UpgradePurchaseResult result = _garageShopUI.PurchaseUpgrade(category);
            if (result.Succeeded && _careerManager != null && _careerManager.HasActiveCareer)
            {
                _careerManager.SaveActiveCareer();
            }

            RefreshAllUI();
            return result;
        }

        /// <summary>
        /// Compra o equipa un cosmético delegando en <see cref="GarageShopUI"/> y actualizando el autobús 3D (INT-09, INT-05).
        /// </summary>
        public bool PurchaseOrEquipCosmetic(string itemId)
        {
            EnsureInitialized();
            if (_garageShopUI == null)
            {
                return false;
            }

            bool succeeded = _garageShopUI.PurchaseOrEquipCosmetic(itemId);
            if (succeeded && _careerManager != null && _careerManager.HasActiveCareer)
            {
                _careerManager.SaveActiveCareer();
            }

            _showcaseController?.RefreshVisuals();
            RefreshAllUI();
            return succeeded;
        }

        /// <summary>
        /// Sanea, aplica y persiste los ajustes globales introducidos desde la interfaz (INT-04).
        /// </summary>
        public void ApplySettingsFromInputs(
            float masterVol,
            float musicVol,
            float sfxVol,
            float cameraSens,
            bool invertSteering,
            bool fullScreen,
            int qualityIndex,
            float? gamepadCameraSens = null)
        {
            EnsureInitialized();

            SaveSettingsData settings = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings.Clone()
                : SaveSettingsData.CreateDefault();

            settings.MasterVolume = masterVol;
            settings.MusicVolume = musicVol;
            settings.SfxVolume = sfxVol;
            settings.CameraSensitivity = cameraSens;
            if (gamepadCameraSens.HasValue)
            {
                settings.GamepadCameraSensitivity = gamepadCameraSens.Value;
            }
            else if (_gamepadCameraSensitivitySlider != null)
            {
                settings.GamepadCameraSensitivity = _gamepadCameraSensitivitySlider.value;
            }
            settings.InverseSteering = invertSteering;
            settings.FullScreen = fullScreen;
            settings.QualityLevelIndex = qualityIndex;

            _careerManager.ApplyAndSaveSettings(settings);
            SyncSettingsControlsFromManager();
            RefreshSettingsSummaryText(savedConfirmation: true);
        }

        /// <summary>
        /// Lee los valores actuales de los controles Slider/Toggle de la UI y los guarda en <see cref="CareerManager"/> (INT-04).
        /// </summary>
        public void SaveSettingsFromUi()
        {
            EnsureInitialized();
            SaveSettingsData current = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings
                : SaveSettingsData.CreateDefault();

            float master = _masterVolumeSlider != null ? _masterVolumeSlider.value : current.MasterVolume;
            float music = _musicVolumeSlider != null ? _musicVolumeSlider.value : current.MusicVolume;
            float sfx = _sfxVolumeSlider != null ? _sfxVolumeSlider.value : current.SfxVolume;
            float sens = _cameraSensitivitySlider != null ? _cameraSensitivitySlider.value : current.CameraSensitivity;
            float gamepadSens = _gamepadCameraSensitivitySlider != null ? _gamepadCameraSensitivitySlider.value : current.GamepadCameraSensitivity;
            bool invert = _invertSteeringToggle != null ? _invertSteeringToggle.isOn : current.InverseSteering;
            bool fullScreen = _fullScreenToggle != null ? _fullScreenToggle.isOn : current.FullScreen;
            int quality = _qualityLevelSlider != null ? Mathf.RoundToInt(_qualityLevelSlider.value) : current.QualityLevelIndex;

            ApplySettingsFromInputs(master, music, sfx, sens, invert, fullScreen, quality, gamepadSens);
        }

        /// <summary>
        /// Guarda la carrera activa y carga la escena de conducción en Cáceres (JUG-05, INT-05).
        /// </summary>
        public void StartNextShift()
        {
            if (_isLoadingShift)
            {
                return;
            }

            EnsureInitialized();

            if (_selectedPlayMode == SessionPlayMode.SinglePlayer)
            {
                LaunchShiftForVariant(CoopPlayVariant.None);
                return;
            }

            if (_lanLobbyController != null)
            {
                if (!IsCoopPopoverOpen)
                {
                    _lanLobbyController.OpenPopover(IsSplitScreenAvailable);
                }

                return;
            }

            SessionPlayMode modeToLaunch = CoopInputAssignmentResolver.SanitizeRequestedMode(
                _selectedPlayMode,
                GetConnectedGamepadCount());
            LaunchShiftForVariant(modeToLaunch == SessionPlayMode.Cooperative && IsSplitScreenAvailable
                ? CoopPlayVariant.SplitScreen
                : CoopPlayVariant.None);
        }

        /// <summary>
        /// Lanza la jornada con la variante cooperativa indicada y guarda la carrera
        /// cuando la partida no es un invitado LAN.
        /// </summary>
        public void LaunchShiftForVariant(CoopPlayVariant variant)
        {
            if (_isLoadingShift)
            {
                return;
            }

            EnsureInitialized();
            _careerManager?.SetPendingCoopVariant(variant);

            if (variant != CoopPlayVariant.LanClient &&
                _careerManager != null &&
                _careerManager.HasActiveCareer)
            {
                _careerManager.SaveActiveCareer();
            }

            if (!string.IsNullOrWhiteSpace(_gameplaySceneName) &&
                Application.CanStreamedLevelBeLoaded(_gameplaySceneName))
            {
                _isLoadingShift = true;
                StopMenuMusic();
                StartCoroutine(LoadGameplaySceneRoutine());
            }
        }

        private IEnumerator LoadGameplaySceneRoutine()
        {
            ShowLoadingOverlay();
            yield return null;

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(_gameplaySceneName);
            if (loadOp == null)
            {
                _isLoadingShift = false;
                yield break;
            }

            loadOp.allowSceneActivation = false;
            float elapsed = 0f;
            float displayedProgress = 0f;
            float minDuration = Mathf.Max(0.5f, _minLoadingScreenSeconds);

            while (!loadOp.isDone)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;

                if (_loadingSpinnerRt != null)
                {
                    _loadingSpinnerRt.Rotate(0f, 0f, -260f * dt);
                }

                float asyncReady01 = Mathf.Clamp01(loadOp.progress / 0.9f);
                float timed01 = Mathf.Clamp01(elapsed / minDuration);
                float targetProgress = Mathf.Min(asyncReady01, timed01);
                displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, dt * 1.5f);
                UpdateLoadingProgressVisual(displayedProgress);

                if (!loadOp.allowSceneActivation &&
                    loadOp.progress >= 0.9f &&
                    elapsed >= minDuration &&
                    displayedProgress >= 0.995f)
                {
                    UpdateLoadingProgressVisual(1f);
                    loadOp.allowSceneActivation = true;
                }

                yield return null;
            }

            _isLoadingShift = false;
        }

        private void UpdateLoadingProgressVisual(float progress01)
        {
            float clamped = Mathf.Clamp01(progress01);
            if (_loadingBarFillRt != null)
            {
                _loadingBarFillRt.anchorMax = new Vector2(clamped, 1f);
            }

            if (_loadingPercentText != null)
            {
                _loadingPercentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            }
        }

        private void ShowLoadingOverlay()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas == null)
            {
                rootCanvas = FindAnyObjectByType<Canvas>();
            }

            if (rootCanvas == null)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;
            DailyEventDefinition ev = _careerManager != null && _careerManager.HasActiveCareer
                ? _careerManager.PreviewCurrentDailyEvent()
                : DailyEventDefinition.None;
            if (ev == null)
            {
                ev = DailyEventDefinition.None;
            }

            if (_loadingOverlayGo != null)
            {
                Destroy(_loadingOverlayGo);
                _loadingOverlayGo = null;
                _loadingSpinnerRt = null;
                _loadingBarFillRt = null;
                _loadingPercentText = null;
            }

            _loadingOverlayGo = new GameObject("Panel_LoadingOverlay", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            _loadingOverlayGo.transform.SetParent(rootCanvas.transform, false);
            _loadingOverlayGo.transform.SetAsLastSibling();

            Canvas overlayCanvas = _loadingOverlayGo.GetComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 500;

            RectTransform overlayRt = _loadingOverlayGo.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            Image overlayBg = _loadingOverlayGo.GetComponent<Image>();
            overlayBg.color = Color.black;
            overlayBg.raycastTarget = true;

            // Tarjeta central más grande con el estilo de papel del juego explicando el evento del día
            GameObject cardGo = new GameObject("Card_LoadingEvent", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_loadingOverlayGo.transform, false);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(0f, 38f);
            cardRt.sizeDelta = new Vector2(860f, 440f);

            Sprite cardSkin = theme.PaperSkin != null ? theme.PaperSkin : theme.PanelSkin;
            Image cardImg = cardGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                cardImg,
                cardSkin,
                theme.PaperSurface,
                cardSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            cardImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(cardGo, theme.PaperBorder, 2f);

            bool isAdverse = IsAdverseEvent(ev);
            Color accentColor = isAdverse ? theme.SignalAmber : theme.BusGreenSoft;

            GameObject kickerLedGo = new GameObject("Display_LoadingEventLed", typeof(RectTransform), typeof(Image));
            kickerLedGo.transform.SetParent(cardGo.transform, false);
            RectTransform kickerLedRt = kickerLedGo.GetComponent<RectTransform>();
            kickerLedRt.anchorMin = new Vector2(0.5f, 1f);
            kickerLedRt.anchorMax = new Vector2(0.5f, 1f);
            kickerLedRt.pivot = new Vector2(0.5f, 0.5f);
            kickerLedRt.anchoredPosition = new Vector2(0f, -54f);
            kickerLedRt.sizeDelta = new Vector2(480f, 54f);
            kickerLedGo.GetComponent<Image>().raycastTarget = false;

            GameObject dotGridGo = new GameObject("DotGridOverlay", typeof(RectTransform), typeof(Image));
            dotGridGo.transform.SetParent(kickerLedGo.transform, false);
            RectTransform dotGridRt = dotGridGo.GetComponent<RectTransform>();
            dotGridRt.anchorMin = Vector2.zero;
            dotGridRt.anchorMax = Vector2.one;
            dotGridRt.offsetMin = new Vector2(3f, 3f);
            dotGridRt.offsetMax = new Vector2(-3f, -3f);
            Image dotGridImg = dotGridGo.GetComponent<Image>();
            dotGridImg.raycastTarget = false;

            GameObject kickerTextGo = new GameObject("Text_LoadingEventKicker", typeof(RectTransform), typeof(TextMeshProUGUI));
            kickerTextGo.transform.SetParent(kickerLedGo.transform, false);
            RectTransform kickerTextRt = kickerTextGo.GetComponent<RectTransform>();
            kickerTextRt.anchorMin = Vector2.zero;
            kickerTextRt.anchorMax = Vector2.one;
            kickerTextRt.offsetMin = new Vector2(8f, 2f);
            kickerTextRt.offsetMax = new Vector2(-8f, -2f);

            TextMeshProUGUI kickerLedTmp = kickerTextGo.GetComponent<TextMeshProUGUI>();
            kickerLedTmp.alignment = TextAlignmentOptions.Center;
            kickerLedTmp.textWrappingMode = TextWrappingModes.NoWrap;
            kickerLedTmp.overflowMode = TextOverflowModes.Overflow;
            kickerLedTmp.raycastTarget = false;

            LedDotMatrixDisplay kickerLedDisplay = kickerLedGo.AddComponent<LedDotMatrixDisplay>();
            kickerLedDisplay.ConfigureReferences(theme, kickerLedTmp, null, dotGridImg, 28f);
            kickerLedDisplay.SetDisplayText("EVENTO DE LA JORNADA");

            CreateLoadingText(
                cardGo.transform,
                "Text_LoadingEventTitle",
                ev.Title,
                theme.GetFont(TextRole.Title),
                40f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                theme.InkDark,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -118f),
                new Vector2(780f, 52f));

            TMP_Text bodyText = CreateLoadingText(
                cardGo.transform,
                "Text_LoadingEventExplanation",
                DailyEventExplanationFormatter.GetNumberedExplanation(ev),
                theme.GetFont(TextRole.Body),
                24f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                theme.InkDark,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -276f),
                new Vector2(740f, 220f),
                wrap: true);
            bodyText.lineSpacing = 8f;

            // Barra de carga debajo del recuadro central
            GameObject barContainer = new GameObject("Panel_LoadingProgressBar", typeof(RectTransform));
            barContainer.transform.SetParent(_loadingOverlayGo.transform, false);
            RectTransform barContainerRt = barContainer.GetComponent<RectTransform>();
            barContainerRt.anchorMin = new Vector2(0.5f, 0.5f);
            barContainerRt.anchorMax = new Vector2(0.5f, 0.5f);
            barContainerRt.pivot = new Vector2(0.5f, 0.5f);
            barContainerRt.anchoredPosition = new Vector2(0f, -222f);
            barContainerRt.sizeDelta = new Vector2(760f, 44f);

            GameObject trackGo = new GameObject("Img_ProgressTrack", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(barContainer.transform, false);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0.5f);
            trackRt.anchorMax = new Vector2(1f, 0.5f);
            trackRt.pivot = new Vector2(0.5f, 0.5f);
            trackRt.offsetMin = new Vector2(0f, -10f);
            trackRt.offsetMax = new Vector2(-84f, 10f);

            Sprite pillSkin = theme.PillSkin != null ? theme.PillSkin : theme.PanelSkin;
            Image trackImg = trackGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                trackImg,
                pillSkin,
                theme.ProgressTrackBackground,
                pillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            trackImg.raycastTarget = false;
            CampusUiTheme.ApplyBorder(trackGo, theme.BorderGranite, 1.5f);

            GameObject fillGo = new GameObject("Img_ProgressFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(trackGo.transform, false);
            _loadingBarFillRt = fillGo.GetComponent<RectTransform>();
            _loadingBarFillRt.anchorMin = Vector2.zero;
            _loadingBarFillRt.anchorMax = new Vector2(0f, 1f);
            _loadingBarFillRt.offsetMin = new Vector2(3f, 3f);
            _loadingBarFillRt.offsetMax = new Vector2(-3f, -3f);

            Image fillImg = fillGo.GetComponent<Image>();
            CampusUiTheme.ApplyImageSkin(
                fillImg,
                pillSkin,
                accentColor,
                pillSkin != null ? Image.Type.Sliced : Image.Type.Simple);
            fillImg.raycastTarget = false;

            _loadingPercentText = CreateLoadingText(
                barContainer.transform,
                "Text_LoadingPercent",
                "0%",
                theme.GetFont(TextRole.Data),
                22f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(-36f, 0f),
                new Vector2(72f, 36f));

            // Indicador de carga en la esquina inferior derecha
            GameObject cornerGo = new GameObject("Panel_LoadingCorner", typeof(RectTransform));
            cornerGo.transform.SetParent(_loadingOverlayGo.transform, false);
            RectTransform cornerRt = cornerGo.GetComponent<RectTransform>();
            cornerRt.anchorMin = new Vector2(1f, 0f);
            cornerRt.anchorMax = new Vector2(1f, 0f);
            cornerRt.pivot = new Vector2(1f, 0f);
            cornerRt.anchoredPosition = new Vector2(-42f, 34f);
            cornerRt.sizeDelta = new Vector2(340f, 54f);

            EnsureLoadingSpinnerSprite();
            GameObject spinnerGo = new GameObject("Img_LoadingSpinner", typeof(RectTransform), typeof(Image));
            spinnerGo.transform.SetParent(cornerGo.transform, false);
            _loadingSpinnerRt = spinnerGo.GetComponent<RectTransform>();
            _loadingSpinnerRt.anchorMin = new Vector2(1f, 0.5f);
            _loadingSpinnerRt.anchorMax = new Vector2(1f, 0.5f);
            _loadingSpinnerRt.pivot = new Vector2(0.5f, 0.5f);
            _loadingSpinnerRt.anchoredPosition = new Vector2(-24f, 0f);
            _loadingSpinnerRt.sizeDelta = new Vector2(44f, 44f);

            Image spinnerImg = spinnerGo.GetComponent<Image>();
            spinnerImg.sprite = _loadingSpinnerSprite;
            spinnerImg.color = accentColor;
            spinnerImg.preserveAspect = true;
            spinnerImg.raycastTarget = false;

            CreateLoadingText(
                cornerGo.transform,
                "Text_LoadingStatus",
                "CARGANDO JORNADA...",
                theme.GetFont(TextRole.Label),
                21f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineRight,
                theme.TextOnDark,
                new Vector2(1f, 0.5f),
                new Vector2(-186f, 0f),
                new Vector2(260f, 36f));
        }

        private void EnsureLoadingSpinnerSprite()
        {
            if (_loadingSpinnerSprite != null)
            {
                return;
            }

            const int size = 64;
            _loadingSpinnerTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            float center = (size - 1) * 0.5f;
            float outerR = 27f;
            float innerR = 19f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= innerR && dist <= outerR)
                    {
                        float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (angleDeg < 0f) angleDeg += 360f;
                        // Arco de 270 grados con degradado suave hacia la cola
                        if (angleDeg <= 270f)
                        {
                            float edgeAlpha = Mathf.Clamp01(Mathf.Min(dist - innerR, outerR - dist));
                            float trailAlpha = Mathf.Clamp01(angleDeg / 270f);
                            _loadingSpinnerTexture.SetPixel(x, y, new Color(1f, 1f, 1f, edgeAlpha * (0.25f + 0.75f * trailAlpha)));
                        }
                        else
                        {
                            _loadingSpinnerTexture.SetPixel(x, y, Color.clear);
                        }
                    }
                    else
                    {
                        _loadingSpinnerTexture.SetPixel(x, y, Color.clear);
                    }
                }
            }

            _loadingSpinnerTexture.Apply();
            _loadingSpinnerSprite = Sprite.Create(_loadingSpinnerTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static TMP_Text CreateLoadingText(
            Transform parent,
            string name,
            string text,
            TMP_FontAsset font,
            float fontSize,
            FontStyles fontStyle,
            TextAlignmentOptions alignment,
            Color color,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            bool wrap = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void StartMenuMusic()
        {
            if (!Application.isPlaying || _menuMusicClip == null)
            {
                return;
            }

            if (_menuMusicSource == null)
            {
                _menuMusicSource = gameObject.AddComponent<AudioSource>();
                _menuMusicSource.playOnAwake = false;
                _menuMusicSource.loop = true;
                _menuMusicSource.spatialBlend = 0f;
            }

            _menuMusicSource.clip = _menuMusicClip;
            _menuMusicSource.volume = _menuMusicVolume * CareerManager.ActiveMusicVolume;
            if (!_menuMusicSource.isPlaying)
            {
                _menuMusicSource.Play();
            }
        }

        private void StopMenuMusic()
        {
            if (_menuMusicSource != null && _menuMusicSource.isPlaying)
            {
                _menuMusicSource.Stop();
            }
        }

        /// <summary>
        /// Refresca todos los paneles de texto y controles del menú con el estado actual.
        /// </summary>
        public void RefreshAllUI()
        {
            EnsureInitialized();
            RefreshProfilesUI();
            RefreshHubAndCalendarUI();
            RefreshAnnualCalendarUI();
            RefreshStatsUI();
            RefreshAchievementsUI();
            RefreshShopUI();
            RefreshSettingsSummaryText(savedConfirmation: false);
            CampusUiThemeAsset.RegisterSceneClickSounds(_theme);
        }

        private void EnsureInitialized()
        {
            if (_isInitializing)
            {
                return;
            }

            if (_isInitialized && _careerManager != null)
            {
                return;
            }

            _isInitializing = true;
            try
            {
                ResolveDependencies(createCareerManagerIfMissing: true);
                WireStaticUiListeners();
                SubscribeManagerEvents();

                // Se marca como inicializado antes de enlazar suscriptores que pueden
                // emitir eventos (GarageShopUI.Bind -> OnStoreUpdated -> RefreshAllUI).
                _isInitialized = true;

                BindActiveCareerToSubsystems();
                SyncSettingsControlsFromManager();
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void ResolveDependencies(bool createCareerManagerIfMissing)
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
                if (_careerManager == null && createCareerManagerIfMissing)
                {
                    var managerGo = new GameObject("CareerManager");
                    _careerManager = managerGo.AddComponent<CareerManager>();
                }
            }

            if (_garageShopUI == null)
            {
                _garageShopUI = GetComponentInChildren<GarageShopUI>(includeInactive: true);
                if (_garageShopUI == null)
                {
                    _garageShopUI = FindAnyObjectByType<GarageShopUI>();
                }
            }

            if (_showcaseController == null)
            {
                _showcaseController = FindAnyObjectByType<GarageBusShowcaseController>();
            }

            // Al volver desde la escena de conducción, el CareerManager persistente conserva la
            // carrera activa; el manager serializado de esta escena puede estar vacío o pendiente
            // de destrucción. Se prioriza siempre el que tenga carrera cargada.
            if (Application.isPlaying &&
                (_careerManager == null || !_careerManager.HasActiveCareer))
            {
                CareerManager[] managers = FindObjectsByType<CareerManager>(FindObjectsInactive.Exclude);
                for (int i = 0; i < managers.Length; i++)
                {
                    if (managers[i] != null && managers[i].HasActiveCareer)
                    {
                        _careerManager = managers[i];
                        break;
                    }
                }
            }

            ResolveFallbackUiReferences();
        }

        private void ResolveFallbackUiReferences()
        {
            if (_nextShiftCardButton == null && _hubPanel != null)
            {
                _nextShiftCardButton = _hubPanel.transform.Find("Card_NextShiftBrief")?.GetComponent<Button>();
            }

            if ((_statsKpiSelectables == null || _statsKpiSelectables.Length == 0) && _statsPanel != null)
            {
                string[] kpiNames =
                {
                    "KPI_SeasonProgress",
                    "KPI_ShiftsCompleted",
                    "KPI_ObjectivesMet",
                    "KPI_Passengers",
                    "KPI_Earnings",
                    "KPI_Reputation",
                    "KPI_Incidents",
                    "KPI_Abandoned"
                };

                var resolved = new List<Selectable>(kpiNames.Length);
                for (int i = 0; i < kpiNames.Length; i++)
                {
                    Transform kpiTf = _statsPanel.transform.Find(kpiNames[i]);
                    Selectable selectable = kpiTf != null ? kpiTf.GetComponent<Selectable>() : null;
                    if (selectable != null)
                    {
                        resolved.Add(selectable);
                    }
                }

                if (resolved.Count > 0)
                {
                    _statsKpiSelectables = resolved.ToArray();
                }
            }

            ResolveCoopModeReferences();
        }

        /// <summary>
        /// Permite inyectar el recuento de mandos conectados (tests unitarios).
        /// </summary>
        public void SetConnectedGamepadCountProviderForTest(Func<int> provider)
        {
            _connectedGamepadCountProvider = provider;
        }

        private int GetConnectedGamepadCount()
        {
            if (_connectedGamepadCountProvider != null)
            {
                return Mathf.Max(0, _connectedGamepadCountProvider());
            }

            return Gamepad.all.Count;
        }

        private void ResolveCoopModeReferences()
        {
            if (_coopModePopoverPanel == null)
            {
                Transform popover = FindDescendantByName(transform, "Panel_CoopModePopover");
                if (popover != null)
                {
                    _coopModePopoverPanel = popover.gameObject;
                }
            }

            if (_lanLobbyPanel == null)
            {
                Transform lobby = FindDescendantByName(transform, "Panel_LanLobbyModal");
                if (lobby != null)
                {
                    _lanLobbyPanel = lobby.gameObject;
                }
            }

            if (_lanLobbyController == null)
            {
                _lanLobbyController = GetComponentInChildren<LanLobbyMenuController>(true);
                if (_lanLobbyController == null)
                {
                    _lanLobbyController = FindAnyObjectByType<LanLobbyMenuController>();
                }
            }

            if (_lanLobbyController != null &&
                !ReferenceEquals(_lanLobbyCallbacksWiredController, _lanLobbyController))
            {
                _lanLobbyController.SetLaunchCallbacks(
                    () => LaunchShiftForVariant(CoopPlayVariant.SplitScreen),
                    variant => LaunchShiftForVariant(variant),
                    HandleLanLobbyReturnToHub);
                _lanLobbyCallbacksWiredController = _lanLobbyController;
            }

            if (_playShiftTitleText == null && _playShiftButton != null)
            {
                Transform titleTransform = _playShiftButton.transform.Find("Text_PlayShiftTitle");
                if (titleTransform != null)
                {
                    _playShiftTitleText = titleTransform.GetComponent<TMP_Text>();
                }
            }

            if (_toggleCoopModeButton == null && _hubPanel != null)
            {
                Transform toggleTransform = _hubPanel.transform.Find("Btn_ToggleCoopMode");
                if (toggleTransform == null)
                {
                    toggleTransform = FindDescendantByName(_hubPanel.transform, "Btn_ToggleCoopMode");
                }

                if (toggleTransform != null)
                {
                    _toggleCoopModeButton = toggleTransform.GetComponent<Button>();
                }
            }

            if (_toggleCoopModeButton == null)
            {
                return;
            }

            if (_toggleCoopModeBackground == null)
            {
                _toggleCoopModeBackground = _toggleCoopModeButton.targetGraphic as Image;
                if (_toggleCoopModeBackground == null)
                {
                    _toggleCoopModeBackground = _toggleCoopModeButton.GetComponent<Image>();
                }
            }

            if (_toggleCoopModeOutline == null)
            {
                _toggleCoopModeOutline = _toggleCoopModeButton.GetComponent<Outline>();
            }

            if (_toggleCoopModeIcon == null)
            {
                Transform iconTransform = _toggleCoopModeButton.transform.Find("Icon_ToggleCoopMode");
                if (iconTransform != null)
                {
                    _toggleCoopModeIcon = iconTransform.GetComponent<Image>();
                }
            }
        }

        /// <summary>
        /// Alterna entre jornada individual y cooperativa cuando hay mandos disponibles.
        /// </summary>
        public void ToggleCoopMode()
        {
            ResolveCoopModeReferences();

            _selectedPlayMode = _selectedPlayMode == SessionPlayMode.Cooperative
                ? SessionPlayMode.SinglePlayer
                : SessionPlayMode.Cooperative;

            if (_selectedPlayMode == SessionPlayMode.SinglePlayer)
            {
                _lanLobbyController?.ClosePopover();
            }

            RefreshCoopModeUi();
        }

        /// <summary>
        /// Sincroniza el selector de modo cooperativo con el estado actual.
        /// </summary>
        public void RefreshCoopModeUi()
        {
            ResolveCoopModeReferences();

            CampusUiThemeAsset theme = Theme;

            if (_playShiftTitleText != null)
            {
                _playShiftTitleText.text = _selectedPlayMode == SessionPlayMode.Cooperative
                    ? "JORNADA\nCOOP."
                    : "COMENZAR\nJORNADA";
            }

            if (_toggleCoopModeButton != null)
            {
                _toggleCoopModeButton.interactable = true;

                ColorBlock colors = _toggleCoopModeButton.colors;
                colors.disabledColor = Color.white;
                _toggleCoopModeButton.colors = colors;
            }

            if (_toggleCoopModeBackground != null)
            {
                _toggleCoopModeBackground.color = theme.BusGreen;
            }

            if (_toggleCoopModeIcon != null)
            {
                _toggleCoopModeIcon.color = theme.TextOnDark;
            }

            if (_toggleCoopModeOutline != null)
            {
                bool coopActive = _selectedPlayMode == SessionPlayMode.Cooperative;
                _toggleCoopModeOutline.enabled = coopActive;
                if (coopActive)
                {
                    _toggleCoopModeOutline.effectColor = Color.white;
                    _toggleCoopModeOutline.effectDistance = new Vector2(2.5f, -2.5f);
                }
            }

            _lanLobbyController?.RefreshSplitScreenAvailability(IsSplitScreenAvailable);
        }

        private void HandleLanLobbyReturnToHub()
        {
            ShowSection(MainMenuSection.Hub);
        }

        private void BindActiveCareerToSubsystems()
        {
            CareerState activeCareer = _careerManager != null ? _careerManager.ActiveCareer : null;

            if (_garageShopUI != null)
            {
                _garageShopUI.Bind(activeCareer != null ? activeCareer.Economy : null);
            }

            if (_showcaseController != null)
            {
                _showcaseController.BindCareer(activeCareer);
            }
        }

        private void SubscribeManagerEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_careerManager != null)
            {
                _careerManager.OnCareerChanged += HandleCareerChanged;
                _careerManager.OnSettingsChanged += HandleSettingsChanged;
            }

            if (_garageShopUI != null)
            {
                _garageShopUI.OnStoreUpdated += HandleStoreUpdated;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeManagerEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_careerManager != null)
            {
                _careerManager.OnCareerChanged -= HandleCareerChanged;
                _careerManager.OnSettingsChanged -= HandleSettingsChanged;
            }

            if (_garageShopUI != null)
            {
                _garageShopUI.OnStoreUpdated -= HandleStoreUpdated;
            }

            _isSubscribed = false;
        }

        private void WireStaticUiListeners()
        {
            if (_isUiWired)
            {
                return;
            }

            _navProfilesButton?.onClick.AddListener(HandleNavProfilesClicked);
            _navHubButton?.onClick.AddListener(HandleNavHubClicked);
            _navShopButton?.onClick.AddListener(HandleNavShopClicked);
            _navCustomizeButton?.onClick.AddListener(HandleNavCustomizeClicked);
            _navStatsButton?.onClick.AddListener(HandleNavStatsClicked);
            _navAchievementsButton?.onClick.AddListener(HandleNavAchievementsClicked);
            _navCalendarButton?.onClick.AddListener(HandleNavCalendarClicked);
            _openAnnualCalendarButton?.onClick.AddListener(OpenAnnualCalendar);
            _nextShiftCardButton?.onClick.AddListener(OpenAnnualCalendarForNextShift);
            _navSettingsButton?.onClick.AddListener(HandleNavSettingsClicked);
            _hubBackButton?.onClick.AddListener(HandleBackRequested);
            _profilesSettingsButton?.onClick.AddListener(HandleProfilesSettingsClicked);
            _profilesBackButton?.onClick.AddListener(HandleBackRequested);
            _confirmDeleteButton?.onClick.AddListener(ConfirmDeleteProfile);
            _cancelDeleteButton?.onClick.AddListener(CancelDeleteProfile);
            _exitToProfilesButton?.onClick.AddListener(ExitToProfiles);
            _startCtaButton?.onClick.AddListener(OpenProfilesFromStart);
            _playShiftButton?.onClick.AddListener(StartNextShift);
            _toggleCoopModeButton?.onClick.AddListener(ToggleCoopMode);
            _customizeActionButton?.onClick.AddListener(HandleNavCustomizeClicked);
            _upgradesActionButton?.onClick.AddListener(HandleNavShopClicked);
            _createProfileButton?.onClick.AddListener(HandleCreateProfileClicked);
            _saveSettingsButton?.onClick.AddListener(SaveSettingsFromUi);
            _settingsBackButton?.onClick.AddListener(HandleSettingsBackClicked);

            if (_backToHubButtons != null)
            {
                for (int i = 0; i < _backToHubButtons.Length; i++)
                {
                    if (_backToHubButtons[i] != null)
                    {
                        _backToHubButtons[i].onClick.AddListener(HandleNavHubClicked);
                    }
                }
            }

            if (_calendarDayButtons != null)
            {
                for (int i = 0; i < _calendarDayButtons.Length; i++)
                {
                    Button dayBtn = _calendarDayButtons[i];
                    if (dayBtn == null)
                    {
                        continue;
                    }

                    int dayIndex = i;
                    dayBtn.onClick.RemoveAllListeners();
                    dayBtn.onClick.AddListener(() => SelectCalendarDay(dayIndex));
                }
            }

            if (_annualMonthButtons != null)
            {
                for (int i = 0; i < _annualMonthButtons.Length; i++)
                {
                    Button monthBtn = _annualMonthButtons[i];
                    if (monthBtn == null)
                    {
                        continue;
                    }

                    int monthIndex = i + 1;
                    monthBtn.onClick.RemoveAllListeners();
                    monthBtn.onClick.AddListener(() => SelectAnnualMonth(monthIndex));
                }
            }

            if (_annualDayCellButtons != null)
            {
                for (int i = 0; i < _annualDayCellButtons.Length; i++)
                {
                    Button cellBtn = _annualDayCellButtons[i];
                    if (cellBtn == null)
                    {
                        continue;
                    }

                    int cellIndex = i;
                    cellBtn.onClick.RemoveAllListeners();
                    cellBtn.onClick.AddListener(() => SelectAnnualDay(cellIndex));
                }
            }

            _masterVolumeSlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _musicVolumeSlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _sfxVolumeSlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _cameraSensitivitySlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _gamepadCameraSensitivitySlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _qualityLevelSlider?.onValueChanged.AddListener(HandleSettingsSliderChanged);
            _invertSteeringToggle?.onValueChanged.AddListener(HandleSettingsToggleChanged);
            _fullScreenToggle?.onValueChanged.AddListener(HandleSettingsToggleChanged);

            WireShopButtons();
            CacheSettingsScrollRect();
            CacheAchievementsScrollRect();
            ConfigureGamepadBackAndScrollbarExclusions();
            _isUiWired = true;
        }

        private void CacheSettingsScrollRect()
        {
            _settingsScrollRect = _settingsPanel != null
                ? _settingsPanel.GetComponentInChildren<ScrollRect>(true)
                : null;
        }

        private void CacheAchievementsScrollRect()
        {
            _achievementsScrollRect = _achievementsPanel != null
                ? _achievementsPanel.GetComponentInChildren<ScrollRect>(true)
                : null;
        }

        private void ConfigureGamepadBackAndScrollbarExclusions()
        {
            SetNavigationNone(_settingsBackButton);
            SetNavigationNone(_profilesBackButton);
            SetNavigationNone(_hubBackButton);

            if (_lanLobbyController != null)
            {
                SetNavigationNone(_lanLobbyController.HostBackButton);
                SetNavigationNone(_lanLobbyController.JoinBackButton);
            }

            if (_backToHubButtons != null)
            {
                for (int i = 0; i < _backToHubButtons.Length; i++)
                {
                    SetNavigationNone(_backToHubButtons[i]);
                }
            }

            Scrollbar[] scrollbars = GetComponentsInChildren<Scrollbar>(true);
            for (int i = 0; i < scrollbars.Length; i++)
            {
                SetNavigationNone(scrollbars[i]);
            }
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

        private void UnwireStaticUiListeners()
        {
            if (!_isUiWired)
            {
                return;
            }

            _navProfilesButton?.onClick.RemoveListener(HandleNavProfilesClicked);
            _navHubButton?.onClick.RemoveListener(HandleNavHubClicked);
            _navShopButton?.onClick.RemoveListener(HandleNavShopClicked);
            _navCustomizeButton?.onClick.RemoveListener(HandleNavCustomizeClicked);
            _navStatsButton?.onClick.RemoveListener(HandleNavStatsClicked);
            _navAchievementsButton?.onClick.RemoveListener(HandleNavAchievementsClicked);
            _navCalendarButton?.onClick.RemoveListener(HandleNavCalendarClicked);
            _openAnnualCalendarButton?.onClick.RemoveListener(OpenAnnualCalendar);
            _nextShiftCardButton?.onClick.RemoveListener(OpenAnnualCalendarForNextShift);
            _navSettingsButton?.onClick.RemoveListener(HandleNavSettingsClicked);
            _hubBackButton?.onClick.RemoveListener(HandleBackRequested);
            _profilesSettingsButton?.onClick.RemoveListener(HandleProfilesSettingsClicked);
            _profilesBackButton?.onClick.RemoveListener(HandleBackRequested);
            _confirmDeleteButton?.onClick.RemoveListener(ConfirmDeleteProfile);
            _cancelDeleteButton?.onClick.RemoveListener(CancelDeleteProfile);
            _exitToProfilesButton?.onClick.RemoveListener(ExitToProfiles);
            _startCtaButton?.onClick.RemoveListener(OpenProfilesFromStart);
            _playShiftButton?.onClick.RemoveListener(StartNextShift);
            _toggleCoopModeButton?.onClick.RemoveListener(ToggleCoopMode);
            _customizeActionButton?.onClick.RemoveListener(HandleNavCustomizeClicked);
            _upgradesActionButton?.onClick.RemoveListener(HandleNavShopClicked);
            _createProfileButton?.onClick.RemoveListener(HandleCreateProfileClicked);
            _saveSettingsButton?.onClick.RemoveListener(SaveSettingsFromUi);
            _settingsBackButton?.onClick.RemoveListener(HandleSettingsBackClicked);

            if (_backToHubButtons != null)
            {
                for (int i = 0; i < _backToHubButtons.Length; i++)
                {
                    if (_backToHubButtons[i] != null)
                    {
                        _backToHubButtons[i].onClick.RemoveListener(HandleNavHubClicked);
                    }
                }
            }

            _masterVolumeSlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _musicVolumeSlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _sfxVolumeSlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _cameraSensitivitySlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _gamepadCameraSensitivitySlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _qualityLevelSlider?.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            _invertSteeringToggle?.onValueChanged.RemoveListener(HandleSettingsToggleChanged);
            _fullScreenToggle?.onValueChanged.RemoveListener(HandleSettingsToggleChanged);

            _isUiWired = false;
        }

        private void WireShopButtons()
        {
            if (_upgradeButtons != null)
            {
                for (int i = 0; i < _upgradeButtons.Length && i < OrderedUpgradeCategories.Length; i++)
                {
                    Button btn = _upgradeButtons[i];
                    if (btn == null)
                    {
                        continue;
                    }

                    int index = i;
                    UpgradeCategory category = OrderedUpgradeCategories[i];
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (_upgradeActionable != null && index < _upgradeActionable.Length && !_upgradeActionable[index])
                        {
                            return;
                        }

                        PurchaseUpgrade(category);
                    });
                }
            }

            if (_cosmeticButtons != null && _cosmeticItemIds != null)
            {
                for (int i = 0; i < _cosmeticButtons.Length && i < _cosmeticItemIds.Length; i++)
                {
                    Button btn = _cosmeticButtons[i];
                    string itemId = _cosmeticItemIds[i];
                    if (btn == null || string.IsNullOrWhiteSpace(itemId))
                    {
                        continue;
                    }

                    int index = i;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        if (_cosmeticActionable != null && index < _cosmeticActionable.Length && !_cosmeticActionable[index])
                        {
                            return;
                        }

                        PurchaseOrEquipCosmetic(itemId);
                    });
                }
            }
        }

        private string ResolveUniqueProfileId(string baseId)
        {
            IReadOnlyList<ProfileSlotSummary> existing = _careerManager.ListProfiles();
            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < existing.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(existing[i].ProfileId))
                {
                    usedIds.Add(existing[i].ProfileId);
                }
            }

            if (!usedIds.Contains(baseId))
            {
                return baseId;
            }

            int suffix = 2;
            while (true)
            {
                string suffixText = "_" + suffix.ToString(CultureInfo.InvariantCulture);
                int maxPrefixLength = SaveProfileNameValidator.MaxProfileIdLength - suffixText.Length;
                string prefix = baseId.Length > maxPrefixLength ? baseId.Substring(0, maxPrefixLength) : baseId;
                string candidate = prefix + suffixText;
                if (!usedIds.Contains(candidate))
                {
                    return candidate;
                }

                suffix++;
            }
        }

        private void RefreshProfilesUI()
        {
            IReadOnlyList<ProfileSlotSummary> profiles = _careerManager != null
                ? _careerManager.ListProfiles()
                : Array.Empty<ProfileSlotSummary>();

            if (_profilesSummaryText != null)
            {
                string summary;
                if (profiles.Count == 0)
                {
                    summary = "No hay perfiles guardados. Crea un conductor para comenzar la temporada.";
                }
                else
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"Perfiles disponibles ({profiles.Count}):");
                    for (int i = 0; i < profiles.Count; i++)
                    {
                        ProfileSlotSummary slot = profiles[i];
                        bool isActive = _careerManager.ActiveCareer != null &&
                                        string.Equals(_careerManager.ActiveCareer.ProfileId, slot.ProfileId, StringComparison.Ordinal);
                        string activeMark = isActive ? " [ACTIVO]" : string.Empty;
                        sb.AppendLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "- {0} ({1}){2} | Sem {3} · Jor {4}/260 | Rep {5:F1} | {6:F2} €",
                            slot.DriverName,
                            slot.ProfileId,
                            activeMark,
                            slot.WeekIndex,
                            slot.ShiftsCompleted,
                            slot.CurrentReputation,
                            slot.WalletBalance));
                    }
                    summary = sb.ToString().TrimEnd();
                }

                WriteText(_profilesSummaryText, summary);
            }

            int slotCount = _profileSelectButtons != null ? _profileSelectButtons.Length : 0;
            if (_profileCardContainers != null && _profileCardContainers.Length > slotCount)
            {
                slotCount = _profileCardContainers.Length;
            }

            for (int i = 0; i < slotCount; i++)
            {
                GameObject cardContainer = _profileCardContainers != null && i < _profileCardContainers.Length
                    ? _profileCardContainers[i]
                    : null;
                Button selectBtn = _profileSelectButtons != null && i < _profileSelectButtons.Length
                    ? _profileSelectButtons[i]
                    : null;
                Button deleteBtn = _profileDeleteButtons != null && i < _profileDeleteButtons.Length
                    ? _profileDeleteButtons[i]
                    : null;

                if (i < profiles.Count)
                {
                    ProfileSlotSummary slot = profiles[i];
                    string profileId = slot.ProfileId;
                    bool isActive = _careerManager != null &&
                                    _careerManager.ActiveCareer != null &&
                                    string.Equals(_careerManager.ActiveCareer.ProfileId, profileId, StringComparison.Ordinal);

                    if (cardContainer != null)
                    {
                        cardContainer.SetActive(true);
                    }

                    if (selectBtn != null)
                    {
                        selectBtn.gameObject.SetActive(true);
                        selectBtn.interactable = true;
                        selectBtn.onClick.RemoveAllListeners();
                        selectBtn.onClick.AddListener(() => SelectProfile(profileId));
                        CampusUiThemeAsset.AttachClickSound(selectBtn, _theme);
                    }

                    WriteArrayText(_profileCardNameTexts, i, slot.DriverName);
                    WriteArrayText(
                        _profileCardSubtitleTexts,
                        i,
                        string.Format(CultureInfo.InvariantCulture, "Sem {0} · Jor {1}/260", slot.WeekIndex, slot.ShiftsCompleted));
                    WriteArrayText(
                        _profileCardReputationTexts,
                        i,
                        string.Format(CultureInfo.InvariantCulture, "{0:F1}", slot.CurrentReputation));
                    WriteArrayText(
                        _profileCardBalanceTexts,
                        i,
                        string.Format(CultureInfo.InvariantCulture, "{0:F0} €", slot.WalletBalance));

                    if (cardContainer != null)
                    {
                        Transform starsTextTr = FindDescendantByName(cardContainer.transform, "Text_ProfileStars");
                        if (starsTextTr != null)
                        {
                            TMP_Text starsText = starsTextTr.GetComponent<TMP_Text>();
                            WriteText(starsText, slot.TotalStars.ToString(CultureInfo.InvariantCulture));
                        }
                    }

                    if (_profileSlotLabels != null && i < _profileSlotLabels.Length && _profileSlotLabels[i] != null)
                    {
                        _profileSlotLabels[i].text = string.Format(
                            CultureInfo.InvariantCulture,
                            "{0}{1} | Sem {2} · Jor {3}/260 · Rep {4:F1} · {5:F0} €",
                            slot.DriverName,
                            isActive ? " *" : string.Empty,
                            slot.WeekIndex,
                            slot.ShiftsCompleted,
                            slot.CurrentReputation,
                            slot.WalletBalance);
                    }

                    if (deleteBtn != null)
                    {
                        deleteBtn.gameObject.SetActive(true);
                        deleteBtn.interactable = true;
                        deleteBtn.onClick.RemoveAllListeners();
                        deleteBtn.onClick.AddListener(() => RequestDeleteProfile(profileId));
                        CampusUiThemeAsset.AttachClickSound(deleteBtn, _theme);
                    }
                }
                else
                {
                    if (cardContainer != null)
                    {
                        cardContainer.SetActive(false);
                    }

                    if (selectBtn != null)
                    {
                        selectBtn.onClick.RemoveAllListeners();
                        selectBtn.gameObject.SetActive(false);
                    }

                    WriteArrayText(_profileSlotLabels, i, string.Empty);

                    if (deleteBtn != null)
                    {
                        deleteBtn.onClick.RemoveAllListeners();
                        deleteBtn.gameObject.SetActive(false);
                    }
                }
            }

            if (_playShiftButton != null)
            {
                _playShiftButton.interactable = _careerManager != null && _careerManager.HasActiveCareer;
            }
        }

        private void RefreshHubAndCalendarUI()
        {
            RefreshCoopModeUi();

            CampusUiThemeAsset theme = Theme;
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            if (career == null)
            {
                WriteText(_hubHeaderText, "COCHERAS CÁCERES | Sin perfil activo");
                WriteText(_hubDetailsText, "Selecciona o crea un perfil de conductor para iniciar tu carrera en la Línea Campus.");
                WriteText(_calendarText, "Sin carrera activa. Crea o selecciona un perfil para consultar el calendario semanal.");
                WriteText(_headerDriverNameText, "Sin perfil");
                WriteText(_headerScheduleText, "Sem -/-");
                WriteText(_headerReputationText, "-");
                WriteText(_headerBalanceText, "0.00 €");
                WriteText(_hubPeriodPillText, "Enero · Año 1");
                WriteText(_nextShiftSummaryText, "09:00 - 12:00 · 6 paradas");
                WriteText(_nextShiftEventText, "Sin perfil activo");
                RefreshNextShiftModifiers(DailyEventDefinition.None, theme);
                WriteText(_equippedBusSummaryText, "Verde Campus · Sin Accesorio");
                WriteText(_hubUpgradeTotalText, "MEJORAS 0 / 30");
                WriteText(_hubUpgradeCardSubtitleText, "Tienda · 0/30 instaladas");
                if (_hubUpgradeProgressFill != null)
                {
                    _hubUpgradeProgressFill.fillAmount = 0f;
                }

                if (_hubSeasonProgressFill != null)
                {
                    _hubSeasonProgressFill.fillAmount = 0f;
                }

                return;
            }

            CalendarPosition cal = career.Calendar;
            DailyEventDefinition todayEvent = career.PreviewCurrentDailyEvent();
            ShiftTuning shiftTuning = career.Tuning != null ? career.Tuning.Shift : ShiftTuning.Default;
            double walletBalance = career.Economy != null && career.Economy.Wallet != null
                ? career.Economy.Wallet.Balance
                : 0.0;

            if (_hubHeaderText != null)
            {
                WriteText(
                    _hubHeaderText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} | Semana {1}/{2} · {3} | Jornada {4}/{5} | Rep: {6:F1} | Saldo: {7:F2} €",
                        career.DriverName,
                        cal.WeekIndex,
                        cal.Config.WeeksPerSeason,
                        cal.DayName,
                        cal.CurrentShiftNumber,
                        cal.Config.TotalShifts,
                        career.CurrentReputation,
                        walletBalance));
            }

            WriteText(_headerDriverNameText, career.DriverName);
            WriteText(
                _headerScheduleText,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Sem {0}/{1} · {2} · Jor {3}/{4}",
                    cal.WeekIndex,
                    cal.Config.WeeksPerSeason,
                    cal.DayName,
                    cal.CurrentShiftNumber,
                    cal.Config.TotalShifts));
            WriteText(
                _headerReputationText,
                string.Format(CultureInfo.InvariantCulture, "{0:F1}", career.CurrentReputation));
            WriteText(
                _headerBalanceText,
                string.Format(CultureInfo.InvariantCulture, "{0:F2} €", walletBalance));

            string periodLabel = AnnualCalendarSchedule.FormatCurrentPeriod(cal);
            WriteText(_hubPeriodPillText, periodLabel);

            if (_hubSeasonProgressFill != null)
            {
                _hubSeasonProgressFill.fillAmount = cal.Config.TotalShifts > 0
                    ? Mathf.Clamp01(cal.CurrentShiftNumber / (float)cal.Config.TotalShifts)
                    : 0f;
            }

            CosmeticItemDefinition equippedPaint = null;
            bool hasEquippedPaint = career.Economy != null &&
                                    career.Economy.Cosmetics.TryGetEquippedItem(CosmeticCategory.BusPaint, out equippedPaint);
            string paintName = hasEquippedPaint ? equippedPaint.DisplayName : "Estándar";
            string accName = career.Economy != null &&
                             career.Economy.Cosmetics.TryGetEquippedItem(CosmeticCategory.BusAccessory, out CosmeticItemDefinition acc)
                ? acc.DisplayName
                : "Sin Accesorio";

            if (_nextShiftSummaryText != null)
            {
                string nextShiftText;
                if (cal.IsSeasonCompleted)
                {
                    nextShiftText = "Temporada anual completada (260/260)";
                }
                else
                {
                    ShiftSchedule todaySchedule = ShiftSchedule.SelectVariableScheduleForDay(
                        cal.GetDaySeed(career.BaseSeed),
                        shiftTuning);
                    nextShiftText = todaySchedule.FormatRange24h();
                }

                _nextShiftSummaryText.text = nextShiftText;
            }

            if (_nextShiftEventText != null)
            {
                _nextShiftEventText.text = cal.IsSeasonCompleted
                    ? "Carrera finalizada"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} · JORNADA {1}",
                        cal.DayName.ToUpper(CultureInfo.GetCultureInfo("es-ES")),
                        cal.CurrentShiftNumber);
                _nextShiftEventText.color = IsAdverseEvent(todayEvent)
                    ? theme.AlertRed
                    : theme.OchreAccent;
            }

            RefreshNextShiftModifiers(cal.IsSeasonCompleted ? DailyEventDefinition.None : todayEvent, theme);

            WriteText(_equippedBusSummaryText, $"{paintName} · {accName}");

            if (_hubPaintSwatchImage != null)
            {
                _hubPaintSwatchImage.color = hasEquippedPaint
                    ? ToUnityColor(equippedPaint.PrimaryColor)
                    : theme.BusGreen;
            }

            if (_hubPaintSwatchSecondaryImage != null)
            {
                _hubPaintSwatchSecondaryImage.color = hasEquippedPaint
                    ? ToUnityColor(equippedPaint.SecondaryColor)
                    : theme.SignalAmber;
            }

            int totalLevels = 0;
            int maxTotalLevels = OrderedUpgradeCategories.Length * UpgradeLevelsPerCategory;
            if (career.Economy != null)
            {
                totalLevels = career.Economy.Upgrades.InstalledUpgradeCount;
                maxTotalLevels = career.Economy.Upgrades.MaxUpgradeLevels;
            }

            WriteText(
                _hubUpgradeTotalText,
                string.Format(CultureInfo.InvariantCulture, "MEJORAS {0} / {1}", totalLevels, maxTotalLevels));
            WriteText(
                _hubUpgradeCardSubtitleText,
                string.Format(CultureInfo.InvariantCulture, "Tienda · {0}/{1} instaladas", totalLevels, maxTotalLevels));

            if (_hubUpgradeProgressFill != null)
            {
                _hubUpgradeProgressFill.fillAmount = maxTotalLevels > 0
                    ? Mathf.Clamp01(totalLevels / (float)maxTotalLevels)
                    : 0f;
            }

            if (_hubDetailsText != null)
            {
                string seasonStatus = cal.IsSeasonCompleted
                    ? "Temporada anual completada (260/260 jornadas)."
                    : $"Evento previsto hoy: {todayEvent.Title}\n{todayEvent.Description}";

                WriteText(
                    _hubDetailsText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "LÍNEA CAMPUS - CÁCERES (Cánovas <-> Campus Universitario)\n\n" +
                        "{0}\n\n" +
                        "Autobús equipado: {1} | Accesorio: {2}",
                        seasonStatus,
                        paintName,
                        accName));
            }

            IReadOnlyList<WeekDayPreview> week = SeasonSchedulePreview.BuildCurrentWeek(cal, career.BaseSeed);
            if (_calendarText != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "CALENDARIO SEMANAL — Semana {0}/{1} · {2} · Jornada {3}/{4}",
                    cal.WeekIndex,
                    cal.Config.WeeksPerSeason,
                    cal.DayName,
                    cal.CurrentShiftNumber,
                    cal.Config.TotalShifts));
                sb.AppendLine();

                for (int i = 0; i < week.Count; i++)
                {
                    WeekDayPreview day = week[i];
                    string marker = day.IsCurrent
                        ? "[HOY]"
                        : (day.IsCompleted ? "[COMPLETADA]" : "[PENDIENTE]");

                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1} (Jornada {2}/{3}) — {4}: {5}",
                        marker,
                        day.DayName,
                        day.ShiftNumber,
                        cal.Config.TotalShifts,
                        day.DailyEvent.Title,
                        day.DailyEvent.Description));
                }

                WriteText(_calendarText, sb.ToString().TrimEnd());
            }

            RefreshDigitalCalendarTiles(cal, week, shiftTuning);
        }

        private void RefreshDigitalCalendarTiles(CalendarPosition cal, IReadOnlyList<WeekDayPreview> week, ShiftTuning shiftTuning)
        {
            CampusUiThemeAsset theme = Theme;
            string periodLabel = AnnualCalendarSchedule.FormatCurrentPeriod(cal);
            WriteText(
                _calendarHeaderTitleText,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} · SEMANA {1}/{2}",
                    periodLabel,
                    cal.WeekIndex,
                    cal.Config.WeeksPerSeason));
            WriteText(
                _calendarSeasonProgressText,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Jor {0} / {1}",
                    cal.CurrentShiftNumber,
                    cal.Config.TotalShifts));

            if (_selectedCalendarDayIndex < 0 || _selectedCalendarDayIndex >= CalendarDisplayDays)
            {
                _selectedCalendarDayIndex = Mathf.Clamp(cal.DayOfWeekIndex - 1, 0, CalendarDisplayDays - 1);
            }

            for (int i = 0; i < CalendarDisplayDays; i++)
            {
                bool hasWorkingDay = i < week.Count;
                Color bgColor;
                Color textColor;
                Color borderColor;
                float borderThickness = 1.2f;
                string shiftLabel;
                string hoursLabel;
                bool showTodayBadge = false;
                Sprite statusSprite = null;
                Color statusTint = Color.white;

                if (hasWorkingDay)
                {
                    WeekDayPreview day = week[i];
                    bool isAdverse = IsAdverseEvent(day.DailyEvent);
                    bool hasSpecialEvent = !string.Equals(
                        day.DailyEvent.Id,
                        DailyEventDefinition.None.Id,
                        StringComparison.Ordinal);

                    shiftLabel = $"J.{day.ShiftNumber}";
                    hoursLabel = ShiftSchedule.SelectVariableScheduleForDay(day.DaySeed, shiftTuning).FormatCompactRange24h();

                    if (day.IsCurrent)
                    {
                        bgColor = theme.CalendarCurrentBackground;
                        textColor = theme.CalendarCurrentAccent;
                        borderColor = theme.CalendarCurrentAccent;
                        borderThickness = 2.0f;
                        showTodayBadge = true;
                        if (hasSpecialEvent)
                        {
                            statusSprite = _iconWarningSprite;
                            statusTint = isAdverse ? theme.AlertRed : theme.SignalAmber;
                        }
                    }
                    else if (day.IsCompleted)
                    {
                        bgColor = theme.CalendarCompletedBackground;
                        textColor = theme.CalendarCompletedText;
                        borderColor = theme.BorderGranite;
                        statusSprite = _iconCheckSprite;
                        statusTint = theme.CalendarCompletedText;
                    }
                    else if (isAdverse)
                    {
                        bgColor = theme.CalendarFutureAdverseBackground;
                        textColor = theme.CalendarFutureAdverseText;
                        borderColor = theme.BorderGranite;
                        statusSprite = _iconWarningSprite;
                        statusTint = theme.AlertRed;
                    }
                    else
                    {
                        bgColor = theme.CalendarFutureNormalBackground;
                        textColor = theme.CalendarFutureNormalText;
                        borderColor = theme.BorderGranite;
                        if (hasSpecialEvent)
                        {
                            statusSprite = _iconWarningSprite;
                            statusTint = theme.OchreAccent;
                        }
                    }
                }
                else
                {
                    bgColor = theme.CalendarWeekendBackground;
                    textColor = theme.CalendarWeekendText;
                    borderColor = theme.BorderGranite;
                    shiftLabel = "DESC";
                    hoursLabel = "DESC";
                }

                if (i == _selectedCalendarDayIndex)
                {
                    borderColor = theme.CardHighlightBorder;
                    borderThickness = 2.4f;
                }

                if (_calendarDayBackgrounds != null && i < _calendarDayBackgrounds.Length && _calendarDayBackgrounds[i] != null)
                {
                    _calendarDayBackgrounds[i].color = bgColor;
                }

                if (_calendarDayOutlines != null && i < _calendarDayOutlines.Length && _calendarDayOutlines[i] != null)
                {
                    _calendarDayOutlines[i].effectColor = borderColor;
                    _calendarDayOutlines[i].effectDistance = new Vector2(borderThickness, -borderThickness);
                }

                if (_calendarDayCodeTexts != null && i < _calendarDayCodeTexts.Length && _calendarDayCodeTexts[i] != null)
                {
                    _calendarDayCodeTexts[i].text = DayCodes[i];
                    _calendarDayCodeTexts[i].color = textColor;
                }

                if (_calendarDayShiftTexts != null && i < _calendarDayShiftTexts.Length && _calendarDayShiftTexts[i] != null)
                {
                    _calendarDayShiftTexts[i].text = shiftLabel;
                    _calendarDayShiftTexts[i].color = textColor;
                }

                if (_calendarDayHoursTexts != null && i < _calendarDayHoursTexts.Length && _calendarDayHoursTexts[i] != null)
                {
                    _calendarDayHoursTexts[i].text = hoursLabel;
                    _calendarDayHoursTexts[i].color = hasWorkingDay ? theme.TextMutedOnDark : textColor;
                }

                if (_calendarDayTodayBadges != null && i < _calendarDayTodayBadges.Length && _calendarDayTodayBadges[i] != null)
                {
                    _calendarDayTodayBadges[i].SetActive(showTodayBadge);
                }

                if (_calendarDayStatusIcons != null && i < _calendarDayStatusIcons.Length && _calendarDayStatusIcons[i] != null)
                {
                    Image iconImg = _calendarDayStatusIcons[i];
                    iconImg.enabled = statusSprite != null;
                    if (statusSprite != null)
                    {
                        iconImg.sprite = statusSprite;
                        iconImg.color = statusTint;
                    }
                }

                Transform dayTileRoot = _calendarDayButtons != null && i < _calendarDayButtons.Length && _calendarDayButtons[i] != null
                    ? _calendarDayButtons[i].transform
                    : (_calendarDayBackgrounds != null && i < _calendarDayBackgrounds.Length && _calendarDayBackgrounds[i] != null
                        ? _calendarDayBackgrounds[i].transform
                        : null);
                int weekStars = hasWorkingDay && _careerManager != null && _careerManager.ActiveCareer != null
                    ? _careerManager.ActiveCareer.GetStarsForShift(week[i].ShiftNumber)
                    : 0;
                UpdateThreeStarRow(dayTileRoot, "Icon_WeekStar_", weekStars, hasWorkingDay, theme);
            }

            RefreshSelectedCalendarDetailStrip(week);
        }

        private void RefreshSelectedCalendarDetailStrip(IReadOnlyList<WeekDayPreview> week)
        {
            if (_selectedCalendarDayIndex < 0 || _selectedCalendarDayIndex >= CalendarDisplayDays)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;

            if (_selectedCalendarDayIndex < week.Count)
            {
                WeekDayPreview selected = week[_selectedCalendarDayIndex];
                DailyEventDefinition ev = selected.DailyEvent;
                bool isAdverse = IsAdverseEvent(ev);
                bool hasSpecialEvent = !string.Equals(ev.Id, DailyEventDefinition.None.Id, StringComparison.Ordinal);

                string stateTag = selected.IsCurrent
                    ? "HOY"
                    : (selected.IsCompleted ? "COMPLETADA" : "PREVISTA");
                WriteText(
                    _calendarDetailTitleText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} (Jornada {1}) · {2} [{3}]",
                        selected.DayName,
                        selected.ShiftNumber,
                        ev.Title,
                        stateTag));

                string chips = BuildEventEffectChips(ev);
                WriteText(_calendarDetailChipsText, chips);

                if (_calendarDetailChipsText != null)
                {
                    _calendarDetailChipsText.color = isAdverse
                        ? theme.AlertRed
                        : (hasSpecialEvent ? theme.OchreAccent : theme.TextMutedOnDark);
                }

                if (_calendarDetailIcon != null)
                {
                    if (selected.IsCompleted && _iconCheckSprite != null)
                    {
                        _calendarDetailIcon.sprite = _iconCheckSprite;
                        _calendarDetailIcon.color = theme.CalendarCompletedText;
                    }
                    else if (hasSpecialEvent && _iconWarningSprite != null)
                    {
                        _calendarDetailIcon.sprite = _iconWarningSprite;
                        _calendarDetailIcon.color = isAdverse ? theme.AlertRed : theme.SignalAmber;
                    }
                    else if (_iconCalendarSprite != null)
                    {
                        _calendarDetailIcon.sprite = _iconCalendarSprite;
                        _calendarDetailIcon.color = theme.CalendarCurrentAccent;
                    }
                }
            }
            else
            {
                string dayName = FullSpanishDayNames[_selectedCalendarDayIndex];
                WriteText(_calendarDetailTitleText, $"{dayName} · Fin de semana — Sin servicio");
                WriteText(_calendarDetailChipsText, "Descanso semanal · Las cocheras permanecen cerradas");

                if (_calendarDetailChipsText != null)
                {
                    _calendarDetailChipsText.color = theme.CalendarWeekendText;
                }

                if (_calendarDetailIcon != null && _iconCalendarSprite != null)
                {
                    _calendarDetailIcon.sprite = _iconCalendarSprite;
                    _calendarDetailIcon.color = theme.CalendarWeekendText;
                }
            }
        }

        private static bool IsAdverseEvent(DailyEventDefinition ev)
        {
            return ev != null && (ev.ReputationDelta < 0.0 || ev.SpeedLimitOffsetKmh < 0.0);
        }

        private static string BuildEventEffectChips(DailyEventDefinition ev)
        {
            if (ev == null)
            {
                return string.Empty;
            }

            var chips = new List<string>(4);
            if (Math.Abs(ev.ReputationDelta) > 0.001)
            {
                string sign = ev.ReputationDelta > 0.0 ? "+" : string.Empty;
                chips.Add(string.Format(CultureInfo.InvariantCulture, "Rep {0}{1:0.##}", sign, ev.ReputationDelta));
            }

            if (Math.Abs(ev.PassengerDemandMultiplier - 1.0) > 0.001)
            {
                chips.Add(string.Format(CultureInfo.InvariantCulture, "Demanda x{0:0.##}", ev.PassengerDemandMultiplier));
            }

            if (Math.Abs(ev.SpeedLimitOffsetKmh) > 0.001)
            {
                string sign = ev.SpeedLimitOffsetKmh > 0.0 ? "+" : string.Empty;
                chips.Add(string.Format(CultureInfo.InvariantCulture, "Vel {0}{1:0} km/h", sign, ev.SpeedLimitOffsetKmh));
            }

            if (Math.Abs(ev.PedestrianActivityMultiplier - 1.0) > 0.001)
            {
                chips.Add(string.Format(CultureInfo.InvariantCulture, "Peatones x{0:0.##}", ev.PedestrianActivityMultiplier));
            }

            if (chips.Count == 0)
            {
                return "Servicio estándar · Sin modificadores especiales";
            }

            return $"{ev.Title} | {string.Join(" | ", chips)}";
        }

        private Sprite ResolveEventIconSprite(string iconKey)
        {
            if (string.IsNullOrWhiteSpace(iconKey))
            {
                return null;
            }

            switch (iconKey.Trim())
            {
                case "megaphone":
                    return _eventIconMegaphone;
                case "graduation-cap":
                    return _eventIconGraduationCap;
                case "traffic-cone":
                    return _eventIconTrafficCone;
                case "confetti":
                    return _eventIconConfetti;
                case "cloud-rain":
                    return _eventIconCloudRain;
                default:
                    return null;
            }
        }

        private void RefreshAnnualCalendarUI()
        {
            CampusUiThemeAsset theme = Theme;
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            if (career == null)
            {
                WriteText(_annualCalendarTitleText, "CALENDARIO ANUAL · AÑO 1");
                WriteText(_annualCalendarMonthSubtitleText, "Sin perfil activo");
                WriteText(_annualDetailDateTitleText, "Sin carrera activa");
                WriteText(_annualDetailJornadaText, string.Empty);
                WriteText(_annualDetailScheduleText, "Selecciona o crea un perfil para consultar el calendario");
                WriteText(_annualDetailEventText, string.Empty);
                return;
            }

            CalendarPosition cal = career.Calendar;
            int currentMonthIndex = AnnualCalendarSchedule.GetCurrentMonthIndex(cal);
            int monthToRender = Mathf.Clamp(SelectedAnnualMonthIndex, 1, AnnualMonthCount);
            SelectedAnnualMonthIndex = monthToRender;

            ShiftTuning shiftTuning = career.Tuning != null ? career.Tuning.Shift : ShiftTuning.Default;
            AnnualMonthView monthView = AnnualCalendarSchedule.BuildMonth(cal, career.BaseSeed, monthToRender, shiftTuning);

            WriteText(
                _annualCalendarTitleText,
                string.Format(CultureInfo.InvariantCulture, "CALENDARIO ANUAL · AÑO {0}", monthView.YearNumber));
            WriteText(
                _annualCalendarMonthSubtitleText,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} · Semanas {1}-{2} · {3}",
                    monthView.MonthName,
                    monthView.StartWeekIndex,
                    monthView.StartWeekIndex + monthView.WeekCount - 1,
                    monthView.IsCurrentMonth ? "Mes en curso" : "Horarios ocultos"));

            for (int m = 1; m <= AnnualMonthCount; m++)
            {
                int idx = m - 1;
                bool isSelectedMonth = m == monthToRender;
                bool isCurrentMonth = m == currentMonthIndex;

                Color bg = isSelectedMonth
                    ? theme.PaperSurface
                    : (isCurrentMonth ? theme.CalendarCurrentBackground : theme.SurfaceElevated);
                Color border = isSelectedMonth
                    ? theme.CardHighlightBorder
                    : (isCurrentMonth ? theme.CalendarCurrentAccent : theme.BorderGranite);
                float thickness = isSelectedMonth ? 2.2f : (isCurrentMonth ? 1.6f : 1.2f);

                if (_annualMonthButtons != null && idx < _annualMonthButtons.Length && _annualMonthButtons[idx] != null)
                {
                    CampusUiTheme.ApplyButtonStyle(_annualMonthButtons[idx], bg, theme);
                    TMP_Text monthLabel = _annualMonthButtons[idx].GetComponentInChildren<TMP_Text>(true);
                    if (monthLabel != null)
                    {
                        monthLabel.color = isSelectedMonth ? theme.InkDark : theme.TextOnDark;
                    }
                }

                if (_annualMonthButtonBackgrounds != null && idx < _annualMonthButtonBackgrounds.Length && _annualMonthButtonBackgrounds[idx] != null)
                {
                    _annualMonthButtonBackgrounds[idx].color = Color.white;
                }

                if (_annualMonthButtonOutlines != null && idx < _annualMonthButtonOutlines.Length && _annualMonthButtonOutlines[idx] != null)
                {
                    _annualMonthButtonOutlines[idx].effectColor = border;
                    _annualMonthButtonOutlines[idx].effectDistance = new Vector2(thickness, -thickness);
                }
            }

            if (monthView.Cells.Count > 0)
            {
                SelectedAnnualDayCellIndex = Mathf.Clamp(SelectedAnnualDayCellIndex, 0, monthView.Cells.Count - 1);
            }
            else
            {
                SelectedAnnualDayCellIndex = 0;
            }

            for (int i = 0; i < AnnualGridCellCount; i++)
            {
                bool hasCell = i < monthView.Cells.Count;

                if (_annualDayCellContainers != null && i < _annualDayCellContainers.Length && _annualDayCellContainers[i] != null)
                {
                    _annualDayCellContainers[i].SetActive(hasCell);
                }
                else if (_annualDayCellButtons != null && i < _annualDayCellButtons.Length && _annualDayCellButtons[i] != null)
                {
                    _annualDayCellButtons[i].gameObject.SetActive(hasCell);
                }

                if (_annualEventStamps != null && i < _annualEventStamps.Length && _annualEventStamps[i] != null)
                {
                    if (hasCell)
                    {
                        DailyEventStamp cellStamp = monthView.Cells[i].EventStamp;
                        _annualEventStamps[i].ApplyStamp(cellStamp, theme, ResolveEventIconSprite(cellStamp.IconKey));
                    }
                    else
                    {
                        _annualEventStamps[i].ApplyStamp(DailyEventStamp.None, theme, null);
                    }
                }

                if (!hasCell)
                {
                    continue;
                }

                AnnualDayCell cell = monthView.Cells[i];
                bool isSelected = i == SelectedAnnualDayCellIndex;
                bool hasSpecialEvent = cell.IsWorkday && !string.Equals(
                    cell.DailyEvent.Id,
                    DailyEventDefinition.None.Id,
                    StringComparison.Ordinal);
                bool isAdverse = cell.IsWorkday && IsAdverseEvent(cell.DailyEvent);

                Color bgColor;
                Color textColor;
                Color borderColor;
                float borderThickness = 1.2f;

                if (!cell.IsWorkday)
                {
                    bgColor = theme.CalendarWeekendBackground;
                    textColor = theme.CalendarWeekendText;
                    borderColor = theme.BorderGranite;
                }
                else if (cell.IsCurrent)
                {
                    bgColor = theme.CalendarCurrentBackground;
                    textColor = theme.CalendarCurrentAccent;
                    borderColor = theme.CalendarCurrentAccent;
                    borderThickness = 2.0f;
                }
                else if (cell.IsCompleted)
                {
                    bgColor = theme.CalendarCompletedBackground;
                    textColor = theme.CalendarCompletedText;
                    borderColor = theme.BorderGranite;
                }
                else if (!cell.IsScheduleVisible)
                {
                    bgColor = isAdverse
                        ? theme.CalendarFutureAdverseBackground
                        : theme.CalendarLockedBackground;
                    textColor = isAdverse
                        ? theme.CalendarFutureAdverseText
                        : theme.CalendarLockedText;
                    borderColor = theme.BorderGranite;
                }
                else if (isAdverse)
                {
                    bgColor = theme.CalendarFutureAdverseBackground;
                    textColor = theme.CalendarFutureAdverseText;
                    borderColor = theme.BorderGranite;
                }
                else
                {
                    bgColor = theme.CalendarFutureNormalBackground;
                    textColor = theme.CalendarFutureNormalText;
                    borderColor = theme.BorderGranite;
                }

                if (isSelected)
                {
                    borderColor = theme.CardHighlightBorder;
                    borderThickness = 2.4f;
                }

                if (_annualDayCellBackgrounds != null && i < _annualDayCellBackgrounds.Length && _annualDayCellBackgrounds[i] != null)
                {
                    _annualDayCellBackgrounds[i].color = bgColor;
                }

                if (_annualDayCellOutlines != null && i < _annualDayCellOutlines.Length && _annualDayCellOutlines[i] != null)
                {
                    _annualDayCellOutlines[i].effectColor = borderColor;
                    _annualDayCellOutlines[i].effectDistance = new Vector2(borderThickness, -borderThickness);
                }

                if (_annualDayNumberTexts != null && i < _annualDayNumberTexts.Length && _annualDayNumberTexts[i] != null)
                {
                    _annualDayNumberTexts[i].text = cell.DayOfMonthNumber.ToString(CultureInfo.InvariantCulture);
                    _annualDayNumberTexts[i].color = cell.IsWorkday ? theme.TextOnDark : theme.CalendarWeekendText;
                }

                if (_annualDayHoursTexts != null && i < _annualDayHoursTexts.Length && _annualDayHoursTexts[i] != null)
                {
                    _annualDayHoursTexts[i].text = cell.CompactHoursLabel;
                    _annualDayHoursTexts[i].color = textColor;
                }

                if (_annualDayEventTexts != null && i < _annualDayEventTexts.Length && _annualDayEventTexts[i] != null)
                {
                    _annualDayEventTexts[i].text = cell.IsWorkday ? cell.DailyEvent.Title : "Sin servicio";
                    _annualDayEventTexts[i].color = !cell.IsWorkday
                        ? theme.CalendarWeekendText
                        : (isAdverse
                            ? theme.AlertRed
                            : (hasSpecialEvent ? theme.OchreAccent : theme.TextMutedOnDark));
                }

                if (_annualDayLockIcons != null && i < _annualDayLockIcons.Length && _annualDayLockIcons[i] != null)
                {
                    Image lockImg = _annualDayLockIcons[i];
                    bool showLock = cell.IsWorkday && !cell.IsScheduleVisible;
                    lockImg.enabled = showLock && _iconLockSprite != null;
                    if (showLock && _iconLockSprite != null)
                    {
                        lockImg.sprite = _iconLockSprite;
                        lockImg.color = theme.TextMutedOnDark;
                    }
                }

                Transform annualCellRoot = _annualDayCellContainers != null && i < _annualDayCellContainers.Length && _annualDayCellContainers[i] != null
                    ? _annualDayCellContainers[i].transform
                    : (_annualDayCellButtons != null && i < _annualDayCellButtons.Length && _annualDayCellButtons[i] != null
                        ? _annualDayCellButtons[i].transform
                        : null);
                int annualStars = cell.IsWorkday && cell.ShiftNumber > 0
                    ? career.GetStarsForShift(cell.ShiftNumber)
                    : 0;
                UpdateThreeStarRow(annualCellRoot, "Icon_AnnualStar_", annualStars, cell.IsWorkday && cell.ShiftNumber > 0, theme);

                if (_annualDayEventIcons != null && i < _annualDayEventIcons.Length && _annualDayEventIcons[i] != null)
                {
                    Image evImg = _annualDayEventIcons[i];
                    if (cell.IsCompleted && _iconCheckSprite != null)
                    {
                        evImg.enabled = true;
                        evImg.sprite = _iconCheckSprite;
                        evImg.color = theme.CalendarCompletedText;
                    }
                    else if (hasSpecialEvent && _iconWarningSprite != null)
                    {
                        evImg.enabled = true;
                        evImg.sprite = _iconWarningSprite;
                        evImg.color = isAdverse ? theme.AlertRed : theme.SignalAmber;
                    }
                    else
                    {
                        evImg.enabled = false;
                    }
                }

                if (_annualDayTodayBadges != null && i < _annualDayTodayBadges.Length && _annualDayTodayBadges[i] != null)
                {
                    _annualDayTodayBadges[i].SetActive(cell.IsCurrent);
                }
            }

            if (monthView.Cells.Count > 0)
            {
                RefreshAnnualDetailStrip(cal, monthView, monthView.Cells[SelectedAnnualDayCellIndex]);
            }
        }

        private bool _annualDetailBasePositionsCached;
        private Vector2 _annualDetailScheduleIconBasePos;
        private Vector2 _annualDetailScheduleTextBasePos;
        private Vector2 _annualDetailEventTextBasePos;
        private float _annualDetailWeekendDeltaY;
        private TMP_Text _annualModifiersHeadingText;

        private void EnsureAnnualDetailBasePositionsCached()
        {
            if (_annualDetailBasePositionsCached)
            {
                return;
            }

            if (_annualDetailScheduleIcon == null && _annualDetailScheduleText == null && _annualDetailEventText == null)
            {
                return;
            }

            if (_annualModifiersHeadingText == null)
            {
                Transform searchRoot = _annualDetailScheduleText != null
                    ? _annualDetailScheduleText.transform.parent
                    : (_annualModifiersContainer != null ? _annualModifiersContainer.transform.parent : null);
                if (searchRoot != null)
                {
                    TMP_Text[] texts = searchRoot.GetComponentsInChildren<TMP_Text>(includeInactive: true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i] != null && string.Equals(texts[i].name, "Text_AnnualModifiersHeading", StringComparison.Ordinal))
                        {
                            _annualModifiersHeadingText = texts[i];
                            break;
                        }
                    }
                }
            }

            _annualDetailScheduleIconBasePos = _annualDetailScheduleIcon != null
                ? _annualDetailScheduleIcon.rectTransform.anchoredPosition
                : Vector2.zero;
            _annualDetailScheduleTextBasePos = _annualDetailScheduleText != null
                ? _annualDetailScheduleText.rectTransform.anchoredPosition
                : Vector2.zero;
            _annualDetailEventTextBasePos = _annualDetailEventText != null
                ? _annualDetailEventText.rectTransform.anchoredPosition
                : Vector2.zero;
            _annualDetailWeekendDeltaY = _annualDetailJornadaText != null && _annualDetailScheduleText != null
                ? _annualDetailJornadaText.rectTransform.anchoredPosition.y - _annualDetailScheduleTextBasePos.y
                : 62f;

            _annualDetailBasePositionsCached = true;
        }

        private void ApplyAnnualDetailLayout(bool isWorkday)
        {
            EnsureAnnualDetailBasePositionsCached();

            if (_annualDetailJornadaText != null)
            {
                _annualDetailJornadaText.gameObject.SetActive(isWorkday);
            }

            if (_annualModifiersHeadingText != null)
            {
                _annualModifiersHeadingText.gameObject.SetActive(isWorkday);
            }

            if (!_annualDetailBasePositionsCached)
            {
                return;
            }

            Vector2 offset = isWorkday ? Vector2.zero : new Vector2(0f, _annualDetailWeekendDeltaY);
            if (_annualDetailScheduleIcon != null)
            {
                _annualDetailScheduleIcon.rectTransform.anchoredPosition = _annualDetailScheduleIconBasePos + offset;
            }

            if (_annualDetailScheduleText != null)
            {
                _annualDetailScheduleText.rectTransform.anchoredPosition = _annualDetailScheduleTextBasePos + offset;
            }

            if (_annualDetailEventText != null)
            {
                _annualDetailEventText.rectTransform.anchoredPosition = _annualDetailEventTextBasePos + offset;
            }
        }

        private void RefreshAnnualDetailStrip(CalendarPosition cal, AnnualMonthView monthView, AnnualDayCell cell)
        {
            CampusUiThemeAsset theme = Theme;
            ApplyAnnualDetailLayout(cell.IsWorkday);

            if (cell.IsWorkday)
            {
                string tag = cell.IsCurrent ? "HOY" : (cell.IsCompleted ? "COMPLETADA" : "PREVISTA");
                WriteText(
                    _annualDetailDateTitleText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} · DÍA {1} ({2}) · {3}",
                        monthView.MonthName.ToUpper(CultureInfo.GetCultureInfo("es-ES")),
                        cell.DayOfMonthNumber,
                        cell.DayShortName,
                        tag));
                WriteText(
                    _annualDetailJornadaText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "JORNADA {0}/{1}",
                        cell.ShiftNumber,
                        cal.Config.TotalShifts));

                if (cell.IsScheduleVisible)
                {
                    WriteText(_annualDetailScheduleText, cell.AssignedHoursLabel);
                    if (_annualDetailScheduleText != null)
                    {
                        _annualDetailScheduleText.color = theme.InkDark;
                    }

                    if (_annualDetailScheduleIcon != null && _iconClockSprite != null)
                    {
                        _annualDetailScheduleIcon.sprite = _iconClockSprite;
                        _annualDetailScheduleIcon.color = theme.BusGreenSoft;
                    }
                }
                else
                {
                    WriteText(_annualDetailScheduleText, "Horario visible solo en el mes actual");
                    if (_annualDetailScheduleText != null)
                    {
                        _annualDetailScheduleText.color = theme.SignalAmber;
                    }

                    if (_annualDetailScheduleIcon != null && _iconLockSprite != null)
                    {
                        _annualDetailScheduleIcon.sprite = _iconLockSprite;
                        _annualDetailScheduleIcon.color = theme.SignalAmber;
                    }
                }

                DailyEventDefinition ev = cell.DailyEvent;
                bool isAdverse = IsAdverseEvent(ev);
                bool hasSpecialEvent = !string.Equals(ev.Id, DailyEventDefinition.None.Id, StringComparison.Ordinal);
                WriteText(_annualDetailEventText, ev.Description);

                if (_annualDetailEventText != null)
                {
                    _annualDetailEventText.color = theme.InkMuted;
                }

                RefreshAnnualModifiers(ev, theme);

                if (_annualDetailIcon != null)
                {
                    if (cell.IsCompleted && _iconCheckSprite != null)
                    {
                        _annualDetailIcon.sprite = _iconCheckSprite;
                        _annualDetailIcon.color = theme.CalendarCompletedText;
                    }
                    else if (hasSpecialEvent && _iconWarningSprite != null)
                    {
                        _annualDetailIcon.sprite = _iconWarningSprite;
                        _annualDetailIcon.color = isAdverse ? theme.AlertRed : theme.SignalAmber;
                    }
                    else if (!cell.IsScheduleVisible && _iconLockSprite != null)
                    {
                        _annualDetailIcon.sprite = _iconLockSprite;
                        _annualDetailIcon.color = theme.SignalAmber;
                    }
                    else if (_iconCalendarSprite != null)
                    {
                        _annualDetailIcon.sprite = _iconCalendarSprite;
                        _annualDetailIcon.color = theme.CalendarCurrentAccent;
                    }
                }
            }
            else
            {
                WriteText(
                    _annualDetailDateTitleText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} · DÍA {1} ({2}) · FIN DE SEMANA",
                        monthView.MonthName.ToUpper(CultureInfo.GetCultureInfo("es-ES")),
                        cell.DayOfMonthNumber,
                        cell.DayShortName));
                WriteText(_annualDetailJornadaText, string.Empty);
                WriteText(_annualDetailScheduleText, "Sin servicio · Descanso semanal");
                WriteText(_annualDetailEventText, "No te toca trabajar este día.");

                if (_annualDetailScheduleText != null)
                {
                    _annualDetailScheduleText.color = theme.CalendarWeekendText;
                }

                if (_annualDetailEventText != null)
                {
                    _annualDetailEventText.color = theme.InkMuted;
                }

                DeactivateAnnualModifierRows();

                if (_annualDetailScheduleIcon != null && _iconCalendarSprite != null)
                {
                    _annualDetailScheduleIcon.sprite = _iconCalendarSprite;
                    _annualDetailScheduleIcon.color = theme.CalendarWeekendText;
                }

                if (_annualDetailIcon != null && _iconCalendarSprite != null)
                {
                    _annualDetailIcon.sprite = _iconCalendarSprite;
                    _annualDetailIcon.color = theme.CalendarWeekendText;
                }
            }
        }

        private readonly struct AnnualModifierItem
        {
            public readonly Sprite Icon;
            public readonly Color IconColor;
            public readonly string Label;
            public readonly string Value;

            public AnnualModifierItem(Sprite icon, Color iconColor, string label, string value)
            {
                Icon = icon;
                IconColor = iconColor;
                Label = label;
                Value = value;
            }
        }

        private void DeactivateAnnualModifierRows()
        {
            if (_annualModifiersContainer != null)
            {
                _annualModifiersContainer.SetActive(false);
            }

            if (_annualModifierRows == null)
            {
                return;
            }

            for (int i = 0; i < _annualModifierRows.Length; i++)
            {
                if (_annualModifierRows[i] != null)
                {
                    _annualModifierRows[i].SetActive(false);
                }
            }
        }

        private List<AnnualModifierItem> BuildEventModifierItems(DailyEventDefinition ev, CampusUiThemeAsset theme)
        {
            var items = new List<AnnualModifierItem>(5);
            CultureInfo esEs = CultureInfo.GetCultureInfo("es-ES");

            if (ev != null)
            {
                if (Math.Abs(ev.ReputationDelta) > 0.001)
                {
                    items.Add(new AnnualModifierItem(
                        _iconStarSprite,
                        ev.ReputationDelta > 0.0 ? theme.BusGreenSoft : theme.AlertRed,
                        "Reputación",
                        string.Format(CultureInfo.InvariantCulture, "{0}{1:0.##}", ev.ReputationDelta > 0 ? "+" : string.Empty, ev.ReputationDelta)));
                }

                if (Math.Abs(ev.PassengerDemandMultiplier - 1.0) > 0.001)
                {
                    items.Add(new AnnualModifierItem(
                        _iconUsersSprite,
                        theme.SignalAmber,
                        "Demanda de pasajeros",
                        string.Format(esEs, "x{0:0.##}", ev.PassengerDemandMultiplier)));
                }

                if (Math.Abs(ev.SpeedLimitOffsetKmh) > 0.001)
                {
                    items.Add(new AnnualModifierItem(
                        _iconSpeedGaugeSprite,
                        ev.SpeedLimitOffsetKmh < 0.0 ? theme.AlertRed : theme.BusGreenSoft,
                        "Límite de velocidad",
                        string.Format(esEs, "{0}{1:0} km/h", ev.SpeedLimitOffsetKmh > 0 ? "+" : string.Empty, ev.SpeedLimitOffsetKmh)));
                }

                if (Math.Abs(ev.PedestrianActivityMultiplier - 1.0) > 0.001)
                {
                    items.Add(new AnnualModifierItem(
                        _iconPedestrianSprite,
                        ev.PedestrianActivityMultiplier > 1.0 ? theme.AlertRed : theme.BusGreenSoft,
                        "Actividad peatonal",
                        string.Format(esEs, "x{0:0.##}", ev.PedestrianActivityMultiplier)));
                }

                if (Math.Abs(ev.TrafficDensityMultiplier - 1.0) > 0.001)
                {
                    items.Add(new AnnualModifierItem(
                        _eventIconTrafficCone,
                        ev.TrafficDensityMultiplier > 1.0 ? theme.AlertRed : theme.BusGreenSoft,
                        "Densidad de tráfico",
                        string.Format(esEs, "x{0:0.##}", ev.TrafficDensityMultiplier)));
                }
            }

            if (items.Count == 0)
            {
                items.Add(new AnnualModifierItem(null, Color.white, "Sin modificaciones especiales", string.Empty));
            }

            return items;
        }

        private void RefreshNextShiftModifiers(DailyEventDefinition ev, CampusUiThemeAsset theme)
        {
            if (_nextShiftModifiersContainer != null)
            {
                _nextShiftModifiersContainer.gameObject.SetActive(true);
            }

            if (_nextShiftModifierRows == null || _nextShiftModifierRows.Length == 0)
            {
                return;
            }

            List<AnnualModifierItem> items = BuildEventModifierItems(ev, theme);

            for (int i = 0; i < _nextShiftModifierRows.Length; i++)
            {
                GameObject row = _nextShiftModifierRows[i];
                if (i >= items.Count)
                {
                    if (row != null)
                    {
                        row.SetActive(false);
                    }
                    continue;
                }

                if (row != null)
                {
                    row.SetActive(true);
                }

                AnnualModifierItem item = items[i];
                bool hasIcon = item.Icon != null;

                if (_nextShiftModifierIcons != null && i < _nextShiftModifierIcons.Length && _nextShiftModifierIcons[i] != null)
                {
                    Image icon = _nextShiftModifierIcons[i];
                    if (hasIcon)
                    {
                        icon.enabled = true;
                        icon.sprite = item.Icon;
                        icon.color = item.IconColor;
                    }
                    else
                    {
                        icon.enabled = false;
                    }
                }

                if (_nextShiftModifierLabels != null && i < _nextShiftModifierLabels.Length && _nextShiftModifierLabels[i] != null)
                {
                    TMP_Text label = _nextShiftModifierLabels[i];
                    WriteText(label, item.Label);
                    Vector2 labelPos = label.rectTransform.anchoredPosition;
                    labelPos.x = hasIcon ? 34f : 0f;
                    label.rectTransform.anchoredPosition = labelPos;
                }
            }
        }

        private void RefreshAnnualModifiers(DailyEventDefinition ev, CampusUiThemeAsset theme)
        {
            if (_annualModifiersContainer != null)
            {
                _annualModifiersContainer.SetActive(true);
            }

            if (_annualModifierRows == null || _annualModifierRows.Length == 0)
            {
                return;
            }

            List<AnnualModifierItem> items = BuildEventModifierItems(ev, theme);

            for (int i = 0; i < _annualModifierRows.Length; i++)
            {
                GameObject row = _annualModifierRows[i];
                if (i >= items.Count)
                {
                    if (row != null)
                    {
                        row.SetActive(false);
                    }
                    continue;
                }

                if (row != null)
                {
                    row.SetActive(true);
                }

                AnnualModifierItem item = items[i];

                if (_annualModifierIcons != null && i < _annualModifierIcons.Length && _annualModifierIcons[i] != null)
                {
                    Image icon = _annualModifierIcons[i];
                    if (item.Icon != null)
                    {
                        icon.enabled = true;
                        icon.sprite = item.Icon;
                        icon.color = item.IconColor;
                    }
                    else
                    {
                        icon.enabled = false;
                    }
                }

                if (_annualModifierLabels != null && i < _annualModifierLabels.Length && _annualModifierLabels[i] != null)
                {
                    TMP_Text label = _annualModifierLabels[i];
                    WriteText(label, item.Label);
                    label.color = theme.InkMuted;
                }

                if (_annualModifierValues != null && i < _annualModifierValues.Length && _annualModifierValues[i] != null)
                {
                    TMP_Text valueText = _annualModifierValues[i];
                    WriteText(valueText, item.Value);
                    valueText.color = theme.InkDark;
                }
            }
        }

        private static int ResolveDefaultAnnualCellIndex(CareerState career, int monthIndex)
        {
            if (career == null)
            {
                return 0;
            }

            ShiftTuning shiftTuning = career.Tuning != null ? career.Tuning.Shift : ShiftTuning.Default;
            AnnualMonthView view = AnnualCalendarSchedule.BuildMonth(career.Calendar, career.BaseSeed, monthIndex, shiftTuning);
            for (int i = 0; i < view.Cells.Count; i++)
            {
                if (view.Cells[i].IsCurrent)
                {
                    return i;
                }
            }

            return 0;
        }

        private static string FormatCompactShiftHours(ShiftTuning tuning)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}-{1:00}",
                tuning.ShiftStart.Hours,
                tuning.ShiftEnd.Hours);
        }

        private void RefreshStatsUI()
        {
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            if (career == null)
            {
                WriteText(_statsText, "Sin carrera activa. Selecciona un perfil para ver tus estadísticas de campaña.");
                WriteText(_statsHeaderSubtitleText, "Sin perfil activo");
                return;
            }

            CampaignStats stats = career.Stats;
            int totalSeasonShifts = career.Calendar.Config.TotalShifts;
            double seasonProgressPercent = totalSeasonShifts > 0
                ? (double)career.Calendar.TotalShiftsCompleted / totalSeasonShifts * 100.0
                : 0.0;
            double balance = career.Economy != null && career.Economy.Wallet != null
                ? career.Economy.Wallet.Balance
                : 0.0;

            if (_statsText != null)
            {
                WriteText(
                    _statsText,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "ESTADÍSTICAS GLOBALES — {0}\n\n" +
                        "Progreso de temporada: {1} / {2} jornadas ({3:F1} %)\n" +
                        "Jornadas completadas: {4}\n" +
                        "Jornadas abandonadas: {5}\n" +
                        "Objetivos cumplidos: {6}\n" +
                        "Pasajeros transportados: {7}\n" +
                        "Incidentes totales: {8}\n" +
                        "Ingresos acumulados: {9:F2} €\n" +
                        "Saldo actual: {10:F2} €\n" +
                        "Reputación actual: {11:F1} (Máx: {12:F1} | Mín: {13:F1})\n" +
                        "Estrellas totales: {14}",
                        career.DriverName,
                        career.Calendar.TotalShiftsCompleted,
                        totalSeasonShifts,
                        seasonProgressPercent,
                        stats.TotalShiftsCompleted,
                        stats.TotalShiftsAbandoned,
                        stats.ObjectiveMetCount,
                        stats.TotalPassengersTransported,
                        stats.TotalIncidents,
                        stats.TotalEarnings,
                        balance,
                        career.CurrentReputation,
                        stats.HighestReputation,
                        stats.LowestReputation,
                        career.TotalStars));
            }

            WriteText(
                _statsHeaderSubtitleText,
                string.Format(CultureInfo.InvariantCulture, "{0} · Temporada 1", career.DriverName));
            string progressLabel = string.Format(
                CultureInfo.InvariantCulture,
                "{0} / {1}",
                career.Calendar.TotalShiftsCompleted,
                totalSeasonShifts);
            WriteText(_statProgressValueText, progressLabel);

            float seasonProgress01 = Mathf.Clamp01((float)career.Calendar.Progress01);
            if (_statProgressBarFill != null)
            {
                _statProgressBarFill.fillAmount = seasonProgress01;
            }

            if (_statsSeasonFillImage != null)
            {
                _statsSeasonFillImage.fillAmount = seasonProgress01;
            }

            string completedLabel = stats.TotalShiftsCompleted.ToString(CultureInfo.InvariantCulture);
            string objectivesLabel = string.Format(
                CultureInfo.InvariantCulture,
                "{0} / {1}",
                stats.ObjectiveMetCount,
                stats.TotalShiftsCompleted);
            string passengersLabel = stats.TotalPassengersTransported.ToString(CultureInfo.InvariantCulture);
            CultureInfo statsCulture = CultureInfo.GetCultureInfo("es-ES");
            string earningsLabel = string.Format(statsCulture, "{0:N2} €", stats.TotalEarnings);
            string reputationLabel = string.Format(CultureInfo.InvariantCulture, "{0:F1}", career.CurrentReputation);
            string incidentsLabel = stats.TotalIncidents.ToString(CultureInfo.InvariantCulture);
            string abandonedLabel = stats.TotalShiftsAbandoned.ToString(CultureInfo.InvariantCulture);

            WriteText(_statCompletedValueText, completedLabel);
            WriteText(_statObjectivesValueText, objectivesLabel);
            WriteText(_statPassengersValueText, passengersLabel);
            WriteText(_statEarningsValueText, earningsLabel);
            WriteText(_statReputationValueText, reputationLabel);
            WriteText(
                _statReputationRangeText,
                string.Format(CultureInfo.InvariantCulture, "Mín {0:F1} · Máx {1:F1}", stats.LowestReputation, stats.HighestReputation));
            WriteText(_statReputationMinText, string.Format(statsCulture, "mín {0:0.#}", stats.LowestReputation));
            WriteText(_statReputationMaxText, string.Format(statsCulture, "máx {0:0.#}", stats.HighestReputation));
            WriteText(_statIncidentsValueText, incidentsLabel);
            WriteText(_statAbandonedValueText, abandonedLabel);

            if (_statTotalStarsValueText == null)
            {
                Transform starsValueTr = FindDescendantByName(transform, "Text_StatTotalStarsValue");
                if (starsValueTr != null)
                {
                    _statTotalStarsValueText = starsValueTr.GetComponent<TMP_Text>();
                }
            }
            WriteText(_statTotalStarsValueText, career.TotalStars.ToString(CultureInfo.InvariantCulture));

            ReputationTuning repTuning = career.Tuning != null ? career.Tuning.Reputation : ReputationTuning.Default;
            double repSpan = Math.Max(1.0, repTuning.MaxReputation - repTuning.MinReputation);
            float repCurrent01 = Mathf.Clamp01((float)((career.CurrentReputation - repTuning.MinReputation) / repSpan));
            float repMin01 = Mathf.Clamp01((float)((stats.LowestReputation - repTuning.MinReputation) / repSpan));
            float repMax01 = Mathf.Clamp01((float)((stats.HighestReputation - repTuning.MinReputation) / repSpan));

            if (_statsRepCurrentBar != null)
            {
                _statsRepCurrentBar.fillAmount = repCurrent01;
            }

            PositionHorizontalMarker(_statsRepMinMarker, repMin01);
            PositionHorizontalMarker(_statsRepMaxMarker, repMax01);

            if (_statsKpiValues != null)
            {
                WriteArrayText(_statsKpiValues, 0, progressLabel);
                WriteArrayText(_statsKpiValues, 1, completedLabel);
                WriteArrayText(_statsKpiValues, 2, objectivesLabel);
                WriteArrayText(_statsKpiValues, 3, passengersLabel);
                WriteArrayText(_statsKpiValues, 4, earningsLabel);
                WriteArrayText(_statsKpiValues, 5, reputationLabel);
                WriteArrayText(_statsKpiValues, 6, incidentsLabel);
                WriteArrayText(_statsKpiValues, 7, abandonedLabel);
            }
        }

        private void UpdateThreeStarRow(Transform containerRoot, string namePrefix, int starsEarned, bool visible, CampusUiThemeAsset theme)
        {
            if (containerRoot == null)
            {
                return;
            }

            int clamped = Mathf.Clamp(starsEarned, 0, 3);
            for (int s = 0; s < 3; s++)
            {
                Transform starTr = FindDescendantByName(containerRoot, namePrefix + s.ToString(CultureInfo.InvariantCulture));
                if (starTr == null)
                {
                    continue;
                }

                Image starImg = starTr.GetComponent<Image>();
                if (starImg == null)
                {
                    continue;
                }

                starImg.enabled = visible;
                if (!visible)
                {
                    continue;
                }

                bool earned = s < clamped;
                if (earned && _filledStarSprite != null)
                {
                    starImg.sprite = _filledStarSprite;
                }
                else if (!earned && _hollowStarSprite != null)
                {
                    starImg.sprite = _hollowStarSprite;
                }
                else if (_filledStarSprite != null)
                {
                    starImg.sprite = _filledStarSprite;
                }

                starImg.color = earned ? theme.SignalAmber : theme.OffDutyGrey;
            }
        }

        private static void PositionHorizontalMarker(RectTransform marker, float normalized01)
        {
            if (marker == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(normalized01);
            marker.anchorMin = new Vector2(clamped, 0f);
            marker.anchorMax = new Vector2(clamped, 1f);
            marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);
        }

        private void RefreshShopUI()
        {
            CampusUiThemeAsset theme = Theme;
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            EconomyProfile economy = career != null ? career.Economy : null;

            if (economy == null)
            {
                WriteText(_shopText, "Selecciona o crea un perfil para acceder al taller de mejoras y cosméticos.");
                WriteText(_upgradesBalanceText, "0.00 €");
                WriteText(_customizeBalanceText, "0.00 €");
                return;
            }

            string balanceFormatted = string.Format(CultureInfo.InvariantCulture, "{0:F2} €", economy.Wallet.Balance);
            WriteText(_upgradesBalanceText, balanceFormatted);
            WriteText(_customizeBalanceText, balanceFormatted);

            string feedback = _garageShopUI != null ? _garageShopUI.LastFeedbackMessage : string.Empty;
            WriteText(_upgradesFeedbackText, feedback);
            WriteText(_customizeFeedbackText, feedback);

            var sb = new StringBuilder();
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "TALLER Y COSMÉTICOS — Saldo disponible: {0:F2} €",
                economy.Wallet.Balance));
            sb.AppendLine("Mejoras del autobús (0..5):");

            for (int i = 0; i < OrderedUpgradeCategories.Length; i++)
            {
                UpgradeCategory cat = OrderedUpgradeCategories[i];
                int level = economy.Upgrades.GetLevel(cat);
                int maxLevel = economy.Upgrades.GetMaxLevel(cat);
                bool isMax = economy.Upgrades.IsMaxLevel(cat);
                string name = economy.Upgrades.Catalog.TryGetByCategory(cat, out UpgradeDefinition def)
                    ? def.DisplayName
                    : cat.ToString();

                double nextCost = 0.0;
                bool hasNextCost = !isMax && economy.Upgrades.TryGetNextLevelCost(cat, out nextCost);
                bool canAfford = hasNextCost && economy.Wallet.CanAfford(nextCost);

                string costLabel = isMax
                    ? "MÁX"
                    : (hasNextCost
                        ? string.Format(CultureInfo.InvariantCulture, "{0:F0} €", nextCost)
                        : "-");

                string rowText = $"{name} (Nv {level}/{maxLevel}) - {costLabel}";
                sb.AppendLine($"  • {rowText}");

                if (_upgradeLabels != null && i < _upgradeLabels.Length && _upgradeLabels[i] != null)
                {
                    _upgradeLabels[i].text = rowText;
                }

                TMP_Text priceLabel = _upgradeButtonLabels != null && i < _upgradeButtonLabels.Length
                    ? _upgradeButtonLabels[i]
                    : null;
                Button upgradeButton = _upgradeButtons != null && i < _upgradeButtons.Length
                    ? _upgradeButtons[i]
                    : null;

                if (priceLabel != null)
                {
                    priceLabel.text = costLabel;
                    priceLabel.color = isMax
                        ? theme.TextOnDark
                        : (canAfford ? theme.SignalAmber : theme.ButtonDisabledForeground);
                }

                if (_upgradeCardLevelTexts != null && i < _upgradeCardLevelTexts.Length && _upgradeCardLevelTexts[i] != null)
                {
                    _upgradeCardLevelTexts[i].text = string.Format(CultureInfo.InvariantCulture, "NV {0}/{1}", level, maxLevel);
                }

                if (_upgradeLevelBlockImages != null)
                {
                    int baseIdx = i * UpgradeLevelsPerCategory;
                    for (int b = 0; b < UpgradeLevelsPerCategory; b++)
                    {
                        int imgIdx = baseIdx + b;
                        if (imgIdx >= _upgradeLevelBlockImages.Length)
                        {
                            break;
                        }

                        Image blockImg = _upgradeLevelBlockImages[imgIdx];
                        if (blockImg != null)
                        {
                            bool acquired = b < level;
                            blockImg.color = acquired
                                ? (isMax ? theme.SignalAmber : theme.BusGreenSoft)
                                : theme.ProgressTrackBackground;
                        }
                    }
                }

                bool actionable = !isMax && canAfford;
                SetActionableFlag(ref _upgradeActionable, i, actionable, OrderedUpgradeCategories.Length);

                if (upgradeButton != null)
                {
                    Image priceBackground = upgradeButton.GetComponent<Image>();
                    if (priceBackground != null)
                    {
                        priceBackground.color = isMax
                            ? theme.OffDutyGrey
                            : (canAfford ? theme.SurfaceBase : theme.SurfaceElevated);
                    }

                    Outline priceBorder = upgradeButton.GetComponent<Outline>();
                    if (priceBorder != null)
                    {
                        priceBorder.effectColor = isMax ? theme.OffDutyGrey : theme.BorderGranite;
                    }

                    ColorBlock colors = upgradeButton.colors;
                    colors.normalColor = actionable ? Color.white : new Color(0.82f, 0.82f, 0.82f, 0.92f);
                    colors.highlightedColor = actionable ? new Color(0.96f, 0.96f, 0.96f, 1f) : new Color(0.86f, 0.86f, 0.86f, 0.95f);
                    colors.selectedColor = colors.highlightedColor;
                    colors.pressedColor = actionable ? new Color(0.88f, 0.88f, 0.88f, 1f) : new Color(0.80f, 0.80f, 0.80f, 0.92f);
                    upgradeButton.colors = colors;
                    upgradeButton.interactable = true;
                }
            }

            sb.AppendLine();
            sb.AppendLine("Pinturas y Accesorios:");

            IReadOnlyList<CosmeticItemDefinition> cosmetics = economy.Cosmetics.Catalog.Items;
            for (int i = 0; i < cosmetics.Count; i++)
            {
                CosmeticItemDefinition item = cosmetics[i];
                bool owned = economy.Cosmetics.IsOwned(item.Id);
                string equippedId = economy.Cosmetics.GetEquippedId(item.Category);
                bool equipped = string.Equals(equippedId, item.Id, StringComparison.Ordinal);

                string stateText = equipped
                    ? "EQUIPADO"
                    : (owned ? "EN PROPIEDAD" : string.Format(CultureInfo.InvariantCulture, "{0:F0} €", item.Price));
                string categoryTag = item.Category == CosmeticCategory.BusPaint ? "Pintura" : "Accesorio";
                sb.AppendLine($"  • [{categoryTag}] {item.DisplayName}: {stateText}");
            }

            if (_cosmeticItemIds != null)
            {
                for (int i = 0; i < _cosmeticItemIds.Length; i++)
                {
                    string itemId = _cosmeticItemIds[i];
                    if (string.IsNullOrWhiteSpace(itemId) || !economy.Cosmetics.Catalog.TryGetById(itemId, out CosmeticItemDefinition item))
                    {
                        continue;
                    }

                    bool owned = economy.Cosmetics.IsOwned(item.Id);
                    string equippedId = economy.Cosmetics.GetEquippedId(item.Category);
                    bool equipped = string.Equals(equippedId, item.Id, StringComparison.Ordinal);
                    bool canAfford = economy.Wallet.CanAfford(item.Price);

                    string cardBtnLabel = equipped
                        ? "EQUIPADO"
                        : (owned
                            ? "EQUIPAR"
                            : string.Format(CultureInfo.InvariantCulture, "{0:F0} €", item.Price));

                    if (_cosmeticLabels != null && i < _cosmeticLabels.Length && _cosmeticLabels[i] != null)
                    {
                        _cosmeticLabels[i].text = item.DisplayName;
                    }

                    if (_cosmeticButtonLabels != null && i < _cosmeticButtonLabels.Length && _cosmeticButtonLabels[i] != null)
                    {
                        TMP_Text buttonLabel = _cosmeticButtonLabels[i];
                        buttonLabel.text = cardBtnLabel;
                        buttonLabel.overflowMode = TextOverflowModes.Overflow;
                        buttonLabel.color = equipped
                            ? theme.TextOnDark
                            : (owned
                                ? theme.InkDark
                                : (canAfford ? theme.SignalAmber : theme.ButtonDisabledForeground));
                    }

                    if (_paintSwatchPrimaryImages != null && i < _paintSwatchPrimaryImages.Length && _paintSwatchPrimaryImages[i] != null)
                    {
                        _paintSwatchPrimaryImages[i].color = ToUnityColor(item.PrimaryColor);
                    }

                    if (_paintSwatchSecondaryImages != null && i < _paintSwatchSecondaryImages.Length && _paintSwatchSecondaryImages[i] != null)
                    {
                        _paintSwatchSecondaryImages[i].color = ToUnityColor(item.SecondaryColor);
                    }

                    bool actionable = !equipped && (owned || canAfford);
                    SetActionableFlag(ref _cosmeticActionable, i, actionable, _cosmeticItemIds.Length);

                    if (_cosmeticButtons != null && i < _cosmeticButtons.Length && _cosmeticButtons[i] != null)
                    {
                        Button cosmeticButton = _cosmeticButtons[i];
                        ButtonRole role = equipped
                            ? ButtonRole.Primary
                            : (owned ? ButtonRole.Secondary : ButtonRole.Neutral);
                        CampusUiTheme.ApplyButtonRole(cosmeticButton, role, theme);

                        if (!actionable)
                        {
                            ColorBlock colors = cosmeticButton.colors;
                            if (equipped)
                            {
                                colors.normalColor = theme.BusGreen;
                                colors.highlightedColor = theme.BusGreen;
                                colors.selectedColor = theme.BusGreen;
                                colors.pressedColor = theme.BusGreen;
                            }
                            else
                            {
                                colors.normalColor = Color.Lerp(colors.normalColor, theme.SurfaceElevated, 0.45f);
                                colors.highlightedColor = Color.Lerp(colors.highlightedColor, theme.SurfaceElevated, 0.35f);
                                colors.selectedColor = colors.highlightedColor;
                                colors.pressedColor = colors.normalColor;
                            }

                            cosmeticButton.colors = colors;
                        }

                        cosmeticButton.interactable = true;
                    }
                }
            }

            WriteText(_shopText, sb.ToString().TrimEnd());
        }

        private static void SetActionableFlag(ref bool[] flags, int index, bool value, int requiredLength)
        {
            if (index < 0)
            {
                return;
            }

            int targetLength = Mathf.Max(requiredLength, index + 1);
            if (flags == null || flags.Length < targetLength)
            {
                var resized = new bool[targetLength];
                if (flags != null)
                {
                    Array.Copy(flags, resized, flags.Length);
                }

                flags = resized;
            }

            flags[index] = value;
        }

        private void SyncSettingsControlsFromManager()
        {
            SaveSettingsData settings = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings
                : SaveSettingsData.CreateDefault();

            int maxQuality = QualitySettings.names != null ? Mathf.Max(0, QualitySettings.names.Length - 1) : 5;

            if (_masterVolumeSlider != null)
            {
                _masterVolumeSlider.minValue = SaveSettingsValidator.MinVolume;
                _masterVolumeSlider.maxValue = SaveSettingsValidator.MaxVolume;
                _masterVolumeSlider.SetValueWithoutNotify(settings.MasterVolume);
            }

            if (_musicVolumeSlider != null)
            {
                _musicVolumeSlider.minValue = SaveSettingsValidator.MinVolume;
                _musicVolumeSlider.maxValue = SaveSettingsValidator.MaxVolume;
                _musicVolumeSlider.SetValueWithoutNotify(settings.MusicVolume);
            }

            if (_sfxVolumeSlider != null)
            {
                _sfxVolumeSlider.minValue = SaveSettingsValidator.MinVolume;
                _sfxVolumeSlider.maxValue = SaveSettingsValidator.MaxVolume;
                _sfxVolumeSlider.SetValueWithoutNotify(settings.SfxVolume);
            }

            if (_cameraSensitivitySlider != null)
            {
                _cameraSensitivitySlider.minValue = SaveSettingsValidator.MinCameraSensitivity;
                _cameraSensitivitySlider.maxValue = SaveSettingsValidator.MaxCameraSensitivity;
                _cameraSensitivitySlider.SetValueWithoutNotify(settings.CameraSensitivity);
            }

            if (_gamepadCameraSensitivitySlider != null)
            {
                _gamepadCameraSensitivitySlider.minValue = SaveSettingsValidator.MinCameraSensitivity;
                _gamepadCameraSensitivitySlider.maxValue = SaveSettingsValidator.MaxCameraSensitivity;
                _gamepadCameraSensitivitySlider.SetValueWithoutNotify(settings.GamepadCameraSensitivity);
            }

            if (_qualityLevelSlider != null)
            {
                _qualityLevelSlider.wholeNumbers = true;
                _qualityLevelSlider.minValue = 0;
                _qualityLevelSlider.maxValue = maxQuality;
                _qualityLevelSlider.SetValueWithoutNotify(Mathf.Clamp(settings.QualityLevelIndex, 0, maxQuality));
            }

            if (_invertSteeringToggle != null)
            {
                _invertSteeringToggle.SetIsOnWithoutNotify(settings.InverseSteering);
            }

            if (_fullScreenToggle != null)
            {
                _fullScreenToggle.SetIsOnWithoutNotify(settings.FullScreen);
            }

            RefreshSettingsSummaryText(savedConfirmation: false);
        }

        private void RefreshSettingsSummaryText(bool savedConfirmation)
        {
            SaveSettingsData current = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings
                : SaveSettingsData.CreateDefault();

            float master = _masterVolumeSlider != null ? _masterVolumeSlider.value : current.MasterVolume;
            float music = _musicVolumeSlider != null ? _musicVolumeSlider.value : current.MusicVolume;
            float sfx = _sfxVolumeSlider != null ? _sfxVolumeSlider.value : current.SfxVolume;
            float sens = _cameraSensitivitySlider != null ? _cameraSensitivitySlider.value : current.CameraSensitivity;
            float gamepadSens = _gamepadCameraSensitivitySlider != null ? _gamepadCameraSensitivitySlider.value : current.GamepadCameraSensitivity;
            bool invert = _invertSteeringToggle != null ? _invertSteeringToggle.isOn : current.InverseSteering;
            bool fullScreen = _fullScreenToggle != null ? _fullScreenToggle.isOn : current.FullScreen;
            int qualityIdx = _qualityLevelSlider != null ? Mathf.RoundToInt(_qualityLevelSlider.value) : current.QualityLevelIndex;

            string qualityName = QualitySettings.names != null && qualityIdx >= 0 && qualityIdx < QualitySettings.names.Length
                ? QualitySettings.names[qualityIdx]
                : qualityIdx.ToString(CultureInfo.InvariantCulture);

            WriteText(_masterVolumeValueText, string.Format(CultureInfo.InvariantCulture, "{0:P0}", master));
            WriteText(_musicVolumeValueText, string.Format(CultureInfo.InvariantCulture, "{0:P0}", music));
            WriteText(_sfxVolumeValueText, string.Format(CultureInfo.InvariantCulture, "{0:P0}", sfx));
            WriteText(_cameraSensitivityValueText, string.Format(CultureInfo.InvariantCulture, "{0:F2}x", sens));
            WriteText(_gamepadCameraSensitivityValueText, string.Format(CultureInfo.InvariantCulture, "{0:0.00}x", gamepadSens));
            WriteText(_qualityLevelValueText, qualityName);

            if (savedConfirmation)
            {
                WriteText(_settingsSavedFeedbackText, "Ajustes guardados y aplicados");
            }

            if (_settingsSummaryText == null)
            {
                return;
            }

            string statusLine = savedConfirmation ? "\n[Ajustes guardados y aplicados]" : string.Empty;

            WriteText(
                _settingsSummaryText,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Volumen Maestro: {0:P0} | Música: {1:P0} | Efectos: {2:P0}\n" +
                    "Sensibilidad Cámara: {3:F2}x | Invertir Dirección: {4}\n" +
                    "Pantalla Completa: {5} | Calidad Gráfica: {6} ({7}){8}",
                    master,
                    music,
                    sfx,
                    sens,
                    invert ? "Sí" : "No",
                    fullScreen ? "Sí" : "No",
                    qualityName,
                    qualityIdx,
                    statusLine));
        }

        private void SetProfilesFeedback(string message)
        {
            WriteText(_profilesFeedbackText, message ?? string.Empty);
        }

        private static Color ToUnityColor(CosmeticColorRgba rgba)
        {
            return new Color(rgba.R, rgba.G, rgba.B, rgba.A);
        }

        private static void WriteText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value ?? string.Empty;
            }
        }

        private static void WriteArrayText(TMP_Text[] arr, int index, string value)
        {
            if (arr != null && index >= 0 && index < arr.Length && arr[index] != null)
            {
                arr[index].text = value ?? string.Empty;
            }
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null)
            {
                panel.SetActive(active);
            }
        }

        private void HandleNavProfilesClicked() => ShowSection(MainMenuSection.Profiles);
        private void HandleNavHubClicked() => ShowSection(MainMenuSection.Hub);
        private void HandleNavShopClicked() => ShowSection(MainMenuSection.Shop);
        private void HandleNavCustomizeClicked() => ShowSection(MainMenuSection.Customize);
        private void HandleNavStatsClicked() => ShowSection(MainMenuSection.Stats);
        private void HandleNavAchievementsClicked() => ShowSection(MainMenuSection.Achievements);

        private void RefreshAchievementsUI()
        {
            if (_achievementsPanel == null)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;
            CareerState career = _careerManager != null ? _careerManager.ActiveCareer : null;
            int totalPassengers = career != null ? career.Stats.TotalPassengersTransported : 0;
            int totalGoodStops = career != null ? career.TotalGoodStops : 0;
            int totalStars = career != null ? career.TotalStars : 0;

            IReadOnlyList<AchievementDefinition> all = AchievementCatalog.All;
            int unlockedCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                AchievementDefinition def = all[i];
                bool unlocked = career != null && career.IsAchievementUnlocked(def.Id);
                if (unlocked)
                {
                    unlockedCount++;
                }

                Transform cardTf = FindDescendantByName(_achievementsPanel.transform, $"Card_Achievement_{def.Id}");
                if (cardTf == null)
                {
                    continue;
                }

                bool isRare = def.Rarity == AchievementRarity.Rare;
                Color unlockedAccent = isRare ? theme.OchreAccent : theme.BusGreen;

                Outline outline = cardTf.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = unlocked ? unlockedAccent : theme.PaperBorder;
                }

                Transform iconTf = cardTf.Find("Icon_AchievementTrophy");
                if (iconTf != null)
                {
                    Image iconImg = iconTf.GetComponent<Image>();
                    if (iconImg != null)
                    {
                        iconImg.color = unlocked ? unlockedAccent : theme.InkMuted;
                    }
                }

                Transform progressTf = cardTf.Find("Text_AchievementProgress");
                if (progressTf != null)
                {
                    TMP_Text progressTmp = progressTf.GetComponent<TMP_Text>();
                    if (progressTmp != null)
                    {
                        if (unlocked)
                        {
                            progressTmp.text = "Conseguido";
                            progressTmp.color = unlockedAccent;
                        }
                        else if (def.RequiredPassengers > 0)
                        {
                            int shown = Mathf.Min(totalPassengers, def.RequiredPassengers);
                            progressTmp.text = $"{shown}/{def.RequiredPassengers}";
                            progressTmp.color = theme.InkMuted;
                        }
                        else if (def.RequiredGoodStops > 0)
                        {
                            int shown = Mathf.Min(totalGoodStops, def.RequiredGoodStops);
                            progressTmp.text = $"{shown} / {def.RequiredGoodStops} paradas";
                            progressTmp.color = theme.InkMuted;
                        }
                        else if (def.RequiredTotalStars > 0)
                        {
                            int shown = Mathf.Min(totalStars, def.RequiredTotalStars);
                            progressTmp.text = $"{shown}/{def.RequiredTotalStars}";
                            progressTmp.color = theme.InkMuted;
                        }
                        else
                        {
                            progressTmp.text = string.Empty;
                        }
                    }
                }

                Transform statusTf = cardTf.Find("Badge_AchievementStatus");
                if (statusTf != null)
                {
                    Image badgeImg = statusTf.GetComponent<Image>();
                    if (badgeImg != null)
                    {
                        badgeImg.color = unlocked
                            ? unlockedAccent
                            : theme.SurfaceElevated;
                    }

                    Outline badgeOutline = statusTf.GetComponent<Outline>();
                    if (badgeOutline != null)
                    {
                        badgeOutline.effectColor = unlocked ? unlockedAccent : theme.BorderGranite;
                    }

                    TMP_Text statusTmp = statusTf.GetComponentInChildren<TMP_Text>(true);
                    if (statusTmp != null)
                    {
                        statusTmp.text = unlocked ? "CONSEGUIDO" : "EN PROGRESO";
                        statusTmp.color = unlocked ? theme.TextOnDark : theme.TextMutedOnDark;
                    }
                }
            }

            Transform headerCountTf = FindDescendantByName(_achievementsPanel.transform, "Text_AchievementsSummary");
            if (headerCountTf != null)
            {
                TMP_Text headerCountTmp = headerCountTf.GetComponent<TMP_Text>();
                if (headerCountTmp != null)
                {
                    headerCountTmp.text = $"{unlockedCount} / {all.Count} CONSEGUIDOS";
                }
            }
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName)
                {
                    return t;
                }
            }

            return null;
        }
        private void HandleNavCalendarClicked() => OpenAnnualCalendar();
        private void HandleNavSettingsClicked() => ShowSection(MainMenuSection.Settings);

        private void HandleProfilesSettingsClicked()
        {
            _settingsReturnSection = MainMenuSection.Profiles;
            ShowSection(MainMenuSection.Settings);
        }

        private void HandleSettingsBackClicked()
        {
            MainMenuSection target = (_careerManager == null || !_careerManager.HasActiveCareer)
                ? MainMenuSection.Profiles
                : _settingsReturnSection;
            ShowSection(target);
        }

        private void HandleCreateProfileClicked()
        {
            string inputName = _newProfileNameInput != null
                ? _newProfileNameInput.text
                : "Conductor";
            CreateAndSelectProfile(inputName);
        }

        private void HandleSettingsSliderChanged(float _)
        {
            RefreshSettingsSummaryText(savedConfirmation: false);
            if (_menuMusicSource != null && _menuMusicSource.isPlaying)
            {
                float musicVol = _musicVolumeSlider != null ? _musicVolumeSlider.value : CareerManager.ActiveMusicVolume;
                _menuMusicSource.volume = _menuMusicVolume * Mathf.Clamp01(musicVol);
            }
        }

        private void HandleSettingsToggleChanged(bool _) => RefreshSettingsSummaryText(savedConfirmation: false);

        private void HandleCareerChanged(CareerState _)
        {
            BindActiveCareerToSubsystems();
            RefreshAllUI();
        }

        private void HandleSettingsChanged(SaveSettingsData _)
        {
            SyncSettingsControlsFromManager();
        }

        private void HandleStoreUpdated()
        {
            _showcaseController?.RefreshVisuals();
            RefreshAllUI();
        }
    }
}
