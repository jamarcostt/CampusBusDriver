using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador de la pantalla/aviso inicial de bienvenida a la jornada (INT-01).
    /// Muestra la línea y horario del turno y espera acción del jugador (tecla, clic o botón)
    /// para comenzar la jornada de simulación.
    /// </summary>
    [DisallowMultipleComponent]
    public class StartShiftPromptUI : MonoBehaviour
    {
        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("UI Prompt Elements")]
        [Tooltip("Panel contenedor de la ventana inicial.")]
        [SerializeField] private GameObject _promptPanel;

        [Tooltip("Texto descriptivo de la línea y el turno asignado.")]
        [SerializeField] private Text _promptText;

        [Tooltip("Botón para iniciar la jornada con el cursor.")]
        [SerializeField] private Button _startButton;

        [Header("Settings")]
        [Tooltip("Texto por defecto a presentar en el cartel de bienvenida.")]
        [SerializeField] private string _defaultMessage =
            "LÍNEA CAMPUS - TURNO DE MAÑANA (09:00 - 12:00)\nPulsa cualquier tecla o haz clic para iniciar";

        /// <summary>Indica si ya se ha activado el inicio de la jornada.</summary>
        public bool HasStarted { get; private set; }

        /// <summary>Panel contenedor de la pantalla de bienvenida.</summary>
        public GameObject PromptPanel => _promptPanel;

        /// <summary>Texto descriptivo del prompt.</summary>
        public Text PromptText => _promptText;

        /// <summary>Botón para iniciar turno.</summary>
        public Button StartButton => _startButton;

        /// <summary>Controlador de sesión enlazado.</summary>
        public ShiftSessionController SessionController => _sessionController;

        /// <summary>Cámara orbital enlazada.</summary>
        public CameraFollow CameraFollow => _cameraFollow;

        private void Awake()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_cameraFollow == null)
            {
                _cameraFollow = FindAnyObjectByType<CameraFollow>();
            }

            if (_promptPanel != null)
            {
                _promptPanel.SetActive(true);
            }

            if (_promptText != null && string.IsNullOrEmpty(_promptText.text))
            {
                _promptText.text = _defaultMessage;
            }
        }

        private void Start()
        {
            if (_startButton != null)
            {
                _startButton.onClick.AddListener(StartShift);
            }

            if (_cameraFollow != null && !HasStarted)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }
        }

        private void OnDestroy()
        {
            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartShift);
            }
        }

        private void Update()
        {
            if (HasStarted)
            {
                return;
            }

            bool playerAction = false;

            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            {
                if (!Keyboard.current.escapeKey.wasPressedThisFrame && !Keyboard.current.pKey.wasPressedThisFrame)
                {
                    playerAction = true;
                }
            }

            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
            {
                playerAction = true;
            }

            if (playerAction)
            {
                StartShift();
            }
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            GameObject promptPanel,
            Text promptText,
            Button startButton,
            CameraFollow cameraFollow = null)
        {
            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartShift);
            }

            _sessionController = sessionController;
            _promptPanel = promptPanel;
            _promptText = promptText;
            _startButton = startButton;

            if (cameraFollow != null)
            {
                _cameraFollow = cameraFollow;
            }

            if (_startButton != null)
            {
                _startButton.onClick.AddListener(StartShift);
            }

            if (_cameraFollow != null && !HasStarted)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_promptText != null && string.IsNullOrEmpty(_promptText.text))
            {
                _promptText.text = _defaultMessage;
            }
        }

        /// <summary>
        /// Oculta el aviso inicial, reactiva el control libre de cámara y da comienzo formal a la jornada.
        /// </summary>
        public void StartShift()
        {
            if (HasStarted)
            {
                return;
            }

            HasStarted = true;

            if (_promptPanel != null)
            {
                _promptPanel.SetActive(false);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            if (_sessionController != null && !_sessionController.IsShiftActive && !_sessionController.IsShiftFinished)
            {
                _sessionController.StartShift();
            }
        }
    }
}
