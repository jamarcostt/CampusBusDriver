using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Persistence;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del menú de pausa de la simulación (INT-03).
    /// Permite pausar el tiempo del motor, reanudar la marcha, reiniciar la escena
    /// o abandonar el turno en curso con penalización de reputación.
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseMenuController : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Interfaz de resumen de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSummaryUI _summaryUI;

        [Tooltip("Pantalla inicial de bienvenida. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private StartShiftPromptUI _startPromptUI;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("UI Panel Elements")]
        [Tooltip("Panel contenedor de la ventana de pausa.")]
        [SerializeField] private GameObject _pausePanel;

        [Tooltip("Botón para reanudar el juego.")]
        [SerializeField] private Button _resumeButton;

        [Tooltip("Botón para reiniciar la escena.")]
        [SerializeField] private Button _restartButton;

        [Tooltip("Botón para abrir el panel de ayuda.")]
        [SerializeField] private Button _helpButton;

        [Tooltip("Botón para abrir el panel de ajustes.")]
        [SerializeField] private Button _settingsButton;

        [Tooltip("Botón para abandonar voluntariamente el turno.")]
        [SerializeField] private Button _abandonButton;

        [Tooltip("Controlador del panel de ayuda. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private HelpPanelController _helpPanelController;

        [Header("Settings Panel")]
        [SerializeField] private GameObject _pauseCardRoot;
        [SerializeField] private GameObject _settingsPanel;
        [SerializeField] private Slider _masterVolumeSlider;
        [SerializeField] private Slider _musicVolumeSlider;
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private TMP_Text _masterVolumeValueText;
        [SerializeField] private TMP_Text _musicVolumeValueText;
        [SerializeField] private TMP_Text _sfxVolumeValueText;
        [SerializeField] private Button _settingsBackButton;
        [SerializeField] private CareerManager _careerManager;

        [Header("Audio")]
        [Tooltip("Sonido reproducido al abrir el menú de pausa con ESC.")]
        [SerializeField] private AudioClip _pauseOpenClip;

        private bool _isSettingsOpen;
        private bool _isSyncingSettingsUi;

        /// <summary>Tema visual resuelto para el menú de pausa.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Indica si el juego se encuentra actualmente en pausa.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>Panel contenedor de la interfaz de pausa.</summary>
        public GameObject PausePanel => _pausePanel;

        /// <summary>Botón para reanudar.</summary>
        public Button ResumeButton => _resumeButton;

        /// <summary>Botón para reiniciar.</summary>
        public Button RestartButton => _restartButton;

        /// <summary>Botón para abrir la ayuda.</summary>
        public Button HelpButton => _helpButton;

        /// <summary>Botón para abandonar.</summary>
        public Button AbandonButton => _abandonButton;

        /// <summary>Controlador del panel de ayuda enlazado.</summary>
        public HelpPanelController HelpPanelController => _helpPanelController;

        /// <summary>Controlador de resumen enlazado.</summary>
        public ShiftSummaryUI SummaryUI => _summaryUI;

        /// <summary>Pantalla inicial enlazada.</summary>
        public StartShiftPromptUI StartPromptUI => _startPromptUI;

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Cámara orbital enlazada.</summary>
        public CameraFollow CameraFollow => _cameraFollow;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_summaryUI == null)
            {
                _summaryUI = FindAnyObjectByType<ShiftSummaryUI>();
            }

            if (_startPromptUI == null)
            {
                _startPromptUI = FindAnyObjectByType<StartShiftPromptUI>();
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }

            if (_helpPanelController == null)
            {
                _helpPanelController = FindAnyObjectByType<HelpPanelController>();
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }
        }

        private void Start()
        {
            BindButtons();
            CampusUiThemeAsset.RegisterSceneClickSounds(_theme);
        }

        private void OnDestroy()
        {
            UnbindButtons();

            if (IsPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            if (_helpPanelController != null && (_helpPanelController.IsVisible || _helpPanelController.ClosedThisFrame))
            {
                return;
            }

            if (_summaryUI != null && _summaryUI.IsVisible)
            {
                return;
            }

            if (_startPromptUI != null && !_startPromptUI.HasStarted)
            {
                return;
            }

            bool pauseTriggered = false;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)
                {
                    pauseTriggered = true;
                }
            }

            if (pauseTriggered)
            {
                TogglePause();
            }
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            GameObject pausePanel,
            Button resumeButton,
            Button restartButton,
            Button abandonButton,
            ShiftSummaryUI summaryUI,
            StartShiftPromptUI startPromptUI = null,
            CameraFollow cameraFollow = null,
            Button helpButton = null,
            HelpPanelController helpPanelController = null)
        {
            UnbindButtons();

            _sessionController = sessionController;
            _pausePanel = pausePanel;
            _resumeButton = resumeButton;
            _restartButton = restartButton;
            _abandonButton = abandonButton;
            _summaryUI = summaryUI;
            _startPromptUI = startPromptUI;

            if (cameraFollow != null)
            {
                _cameraFollow = cameraFollow;
            }

            if (helpButton != null)
            {
                _helpButton = helpButton;
            }

            if (helpPanelController != null)
            {
                _helpPanelController = helpPanelController;
            }

            BindButtons();
        }

        /// <summary>
        /// Alterna entre estado de pausa y ejecución normal.
        /// </summary>
        public void TogglePause()
        {
            if (_helpPanelController != null && (_helpPanelController.IsVisible || _helpPanelController.ClosedThisFrame))
            {
                return;
            }

            if (_startPromptUI != null && !_startPromptUI.HasStarted)
            {
                return;
            }

            if (_isSettingsOpen)
            {
                CloseSettings();
                return;
            }

            if (IsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        /// <summary>
        /// Detiene el tiempo, abre la ventana de pausa y recentra suavemente la cámara.
        /// </summary>
        public void Pause()
        {
            IsPaused = true;
            _isSettingsOpen = false;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(true);
            }

            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_pauseOpenClip != null)
            {
                CampusUiThemeAsset.PlayClickSound(_pauseOpenClip, _theme);
            }

            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }
        }

        /// <summary>
        /// Oculta temporalmente la ventana de pausa y abre el panel de ayuda.
        /// </summary>
        public void OpenHelp()
        {
            if (_helpPanelController == null)
            {
                _helpPanelController = FindAnyObjectByType<HelpPanelController>();
            }

            if (_helpPanelController == null)
            {
                return;
            }

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            _helpPanelController.OpenFromPause();
        }

        /// <summary>
        /// Restaura la visibilidad del menú de pausa al regresar desde la ayuda.
        /// </summary>
        public void ReturnFromHelp()
        {
            if (IsPaused && _pausePanel != null)
            {
                _pausePanel.SetActive(true);
            }
        }

        /// <summary>
        /// Restaura el tiempo normal, oculta la ventana de pausa y reactiva el control de cámara.
        /// </summary>
        public void Resume()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
            }

            _isSettingsOpen = false;
            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }

            IsPaused = false;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            Time.timeScale = 1f;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }
        }

        /// <summary>
        /// Restablece el tiempo y recarga la escena actual.
        /// </summary>
        public void Restart()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
            }

            Time.timeScale = 1f;
            IsPaused = false;

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.isLoaded)
            {
                SceneManager.LoadScene(activeScene.buildIndex);
            }
        }

        /// <summary>
        /// Abandona el turno voluntariamente, penaliza reputación y muestra el resumen.
        /// </summary>
        public void Abandon()
        {
            if (_helpPanelController != null)
            {
                _helpPanelController.ForceCloseSilently();
            }

            Time.timeScale = 1f;
            IsPaused = false;

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_sessionController != null)
            {
                _sessionController.AbandonShift();
            }

            if (_summaryUI != null)
            {
                _summaryUI.ShowSummaryForAbandonment();
            }
        }

        /// <summary>
        /// Muestra el panel de ajustes de audio dentro del menú de pausa.
        /// </summary>
        public void OpenSettings()
        {
            if (_settingsPanel == null)
            {
                return;
            }

            _isSettingsOpen = true;
            if (_pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(false);
            }

            _settingsPanel.SetActive(true);
            SyncSettingsUi();
        }

        /// <summary>
        /// Guarda los ajustes de audio y regresa al menú principal de pausa.
        /// </summary>
        public void CloseSettings()
        {
            ApplySettingsFromSliders();
            _isSettingsOpen = false;

            if (_settingsPanel != null)
            {
                _settingsPanel.SetActive(false);
            }

            if (IsPaused && _pauseCardRoot != null)
            {
                _pauseCardRoot.SetActive(true);
            }
        }

        private void SyncSettingsUi()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            SaveSettingsData current = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings
                : SaveSettingsData.CreateDefault();

            _isSyncingSettingsUi = true;
            try
            {
                SyncSlider(_masterVolumeSlider, current.MasterVolume, _masterVolumeValueText);
                SyncSlider(_musicVolumeSlider, current.MusicVolume, _musicVolumeValueText);
                SyncSlider(_sfxVolumeSlider, current.SfxVolume, _sfxVolumeValueText);
            }
            finally
            {
                _isSyncingSettingsUi = false;
            }
        }

        private static void SyncSlider(Slider slider, float value, TMP_Text label)
        {
            float clamped = Mathf.Clamp(value, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            if (slider != null)
            {
                slider.minValue = SaveSettingsValidator.MinVolume;
                slider.maxValue = SaveSettingsValidator.MaxVolume;
                slider.SetValueWithoutNotify(clamped);
            }

            if (label != null)
            {
                label.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", clamped);
            }
        }

        private void HandleSettingsSliderChanged(float _)
        {
            if (_isSyncingSettingsUi)
            {
                return;
            }

            ApplySettingsFromSliders();
        }

        private void ApplySettingsFromSliders()
        {
            if (_careerManager == null)
            {
                _careerManager = FindAnyObjectByType<CareerManager>();
            }

            SaveSettingsData baseSettings = _careerManager != null && _careerManager.Settings != null
                ? _careerManager.Settings.Clone()
                : SaveSettingsData.CreateDefault();

            float master = _masterVolumeSlider != null ? _masterVolumeSlider.value : baseSettings.MasterVolume;
            float music = _musicVolumeSlider != null ? _musicVolumeSlider.value : baseSettings.MusicVolume;
            float sfx = _sfxVolumeSlider != null ? _sfxVolumeSlider.value : baseSettings.SfxVolume;

            baseSettings.MasterVolume = Mathf.Clamp(master, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            baseSettings.MusicVolume = Mathf.Clamp(music, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);
            baseSettings.SfxVolume = Mathf.Clamp(sfx, SaveSettingsValidator.MinVolume, SaveSettingsValidator.MaxVolume);

            if (_masterVolumeValueText != null) _masterVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.MasterVolume);
            if (_musicVolumeValueText != null) _musicVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.MusicVolume);
            if (_sfxVolumeValueText != null) _sfxVolumeValueText.text = string.Format(CultureInfo.InvariantCulture, "{0:P0}", baseSettings.SfxVolume);

            if (_careerManager != null)
            {
                _careerManager.ApplyAndSaveSettings(baseSettings);
            }
            else
            {
                AudioListener.volume = baseSettings.MasterVolume;
            }
        }

        private void BindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.AddListener(Resume);
            }

            if (_helpButton != null)
            {
                _helpButton.onClick.AddListener(OpenHelp);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.AddListener(OpenSettings);
            }

            if (_settingsBackButton != null)
            {
                _settingsBackButton.onClick.AddListener(CloseSettings);
            }

            if (_masterVolumeSlider != null) _masterVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_musicVolumeSlider != null) _musicVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.AddListener(HandleSettingsSliderChanged);

            if (_restartButton != null)
            {
                _restartButton.onClick.AddListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.AddListener(Abandon);
            }

            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToPauseMenu -= ReturnFromHelp;
                _helpPanelController.OnClosedToPauseMenu += ReturnFromHelp;
            }
        }

        private void UnbindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.RemoveListener(Resume);
            }

            if (_helpButton != null)
            {
                _helpButton.onClick.RemoveListener(OpenHelp);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.RemoveListener(OpenSettings);
            }

            if (_settingsBackButton != null)
            {
                _settingsBackButton.onClick.RemoveListener(CloseSettings);
            }

            if (_masterVolumeSlider != null) _masterVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_musicVolumeSlider != null) _musicVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);
            if (_sfxVolumeSlider != null) _sfxVolumeSlider.onValueChanged.RemoveListener(HandleSettingsSliderChanged);

            if (_restartButton != null)
            {
                _restartButton.onClick.RemoveListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.RemoveListener(Abandon);
            }

            if (_helpPanelController != null)
            {
                _helpPanelController.OnClosedToPauseMenu -= ReturnFromHelp;
            }
        }
    }
}
