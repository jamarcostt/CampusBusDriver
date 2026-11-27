using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Camera;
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

        [Tooltip("Botón para abandonar voluntariamente el turno.")]
        [SerializeField] private Button _abandonButton;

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

        /// <summary>Botón para abandonar.</summary>
        public Button AbandonButton => _abandonButton;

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

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(false);
            }
        }

        private void Start()
        {
            BindButtons();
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
            CameraFollow cameraFollow = null)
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

            BindButtons();
        }

        /// <summary>
        /// Alterna entre estado de pausa y ejecución normal.
        /// </summary>
        public void TogglePause()
        {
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

            if (_pausePanel != null)
            {
                _pausePanel.SetActive(true);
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
        /// Restaura el tiempo normal, oculta la ventana de pausa y reactiva el control de cámara.
        /// </summary>
        public void Resume()
        {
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

        private void BindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.AddListener(Resume);
            }

            if (_restartButton != null)
            {
                _restartButton.onClick.AddListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.AddListener(Abandon);
            }
        }

        private void UnbindButtons()
        {
            if (_resumeButton != null)
            {
                _resumeButton.onClick.RemoveListener(Resume);
            }

            if (_restartButton != null)
            {
                _restartButton.onClick.RemoveListener(Restart);
            }

            if (_abandonButton != null)
            {
                _abandonButton.onClick.RemoveListener(Abandon);
            }
        }
    }
}
