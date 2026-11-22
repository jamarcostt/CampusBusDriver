using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador del panel de resumen de fin de jornada o abandono (INT-12, JUG-08).
    /// Muestra balance de pasajeros transportados, incidentes cometidos y evaluación de reputación.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShiftSummaryUI : MonoBehaviour
    {
        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("UI Panel Elements")]
        [Tooltip("Panel contenedor del resumen.")]
        [SerializeField] private GameObject _summaryPanel;

        [Tooltip("Texto para el título del panel ('RESUMEN DE JORNADA' o 'JORNADA ABANDONADA').")]
        [SerializeField] private Text _titleText;

        [Tooltip("Texto con los datos de pasajeros transportados vs objetivo y no transportados.")]
        [SerializeField] private Text _passengersText;

        [Tooltip("Texto con el desglose de incidentes (choques, atropellos, etc.).")]
        [SerializeField] private Text _incidentsText;

        [Tooltip("Texto con la variación y estado de reputación.")]
        [SerializeField] private Text _reputationText;

        [Tooltip("Botón para reiniciar o continuar la partida tras ver el resumen.")]
        [SerializeField] private Button _continueButton;

        private bool _isSubscribed;

        /// <summary>Indica si el panel de resumen se encuentra actualmente visible.</summary>
        public bool IsVisible => _summaryPanel != null && _summaryPanel.activeSelf;

        /// <summary>Panel contenedor de la interfaz de resumen.</summary>
        public GameObject SummaryPanel => _summaryPanel;

        /// <summary>Texto del título.</summary>
        public Text TitleText => _titleText;

        /// <summary>Texto de pasajeros.</summary>
        public Text PassengersText => _passengersText;

        /// <summary>Texto de incidentes.</summary>
        public Text IncidentsText => _incidentsText;

        /// <summary>Texto de reputación.</summary>
        public Text ReputationText => _reputationText;

        /// <summary>Botón de continuar.</summary>
        public Button ContinueButton => _continueButton;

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

            if (_summaryPanel != null)
            {
                _summaryPanel.SetActive(false);
            }
        }

        private void Start()
        {
            SubscribeEvents();

            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(OnContinueClicked);
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();

            if (_continueButton != null)
            {
                _continueButton.onClick.RemoveListener(OnContinueClicked);
            }
        }

        /// <summary>
        /// Configura manualmente las dependencias de UI (útil para tests e inicialización procedural).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            GameObject summaryPanel,
            Text titleText,
            Text passengersText,
            Text incidentsText,
            Text reputationText,
            Button continueButton,
            CameraFollow cameraFollow = null)
        {
            UnsubscribeEvents();

            if (_continueButton != null)
            {
                _continueButton.onClick.RemoveListener(OnContinueClicked);
            }

            _sessionController = sessionController;
            _summaryPanel = summaryPanel;
            _titleText = titleText;
            _passengersText = passengersText;
            _incidentsText = incidentsText;
            _reputationText = reputationText;
            _continueButton = continueButton;

            if (cameraFollow != null)
            {
                _cameraFollow = cameraFollow;
            }

            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(OnContinueClicked);
            }

            SubscribeEvents();
        }

        /// <summary>
        /// Presenta la ventana de resumen formateando todas las métricas de la jornada y recentra suavemente la cámara.
        /// </summary>
        public void ShowSummary(
            ReputationEvaluation evaluation,
            ShiftPassengerSummary passengerSummary,
            IncidentTally tally,
            bool abandoned = false)
        {
            if (_summaryPanel != null)
            {
                _summaryPanel.SetActive(true);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            if (_titleText != null)
            {
                _titleText.text = abandoned ? "JORNADA ABANDONADA" : "RESUMEN DE JORNADA";
            }

            if (_passengersText != null)
            {
                string objStatus = passengerSummary.ObjectiveMet ? "CUMPLIDO" : "NO ALCANZADO";
                _passengersText.text =
                    $"Pasajeros transportados: {passengerSummary.Transported} / {passengerSummary.Objective} ({objStatus})\n" +
                    $"No transportados: {passengerSummary.NotTransported} (En espera: {passengerSummary.StillWaiting}, A bordo: {passengerSummary.StillOnBoard})";
            }

            if (_incidentsText != null)
            {
                _incidentsText.text =
                    $"Choques: {tally.Collisions}\n" +
                    $"Atropellos: {tally.PedestrianRunOvers}\n" +
                    $"Paradas saltadas: {tally.SkippedStops}\n" +
                    $"Paradas mal posicionadas: {tally.MispositionedStops}\n" +
                    $"Arranques indebidos: {tally.ImproperDepartures}\n" +
                    $"Excesos de velocidad: {tally.SpeedingEpisodes}\n" +
                    $"Total incidentes: {tally.TotalIncidents}";
            }

            if (_reputationText != null)
            {
                string sign = evaluation.ClampedDelta >= 0 ? "+" : "";
                _reputationText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Reputación inicial: {0:F1}\nVariación: {1}{2:F1} pts\nReputación final: {3:F1}",
                    evaluation.PreviousReputation,
                    sign,
                    evaluation.ClampedDelta,
                    evaluation.NewReputation);
            }
        }

        /// <summary>
        /// Muestra el resumen de jornada tras un abandono voluntario aplicando el estado actual de la sesión.
        /// </summary>
        public void ShowSummaryForAbandonment()
        {
            ShiftPassengerSummary passSummary = default;
            IncidentTally tally = default;
            double prevRep = 50.0;
            double currentRep = 50.0;

            if (_sessionController != null)
            {
                if (_sessionController.Passengers != null)
                {
                    passSummary = _sessionController.Passengers.GetSummary();
                }

                if (_sessionController.Incidents != null)
                {
                    tally = _sessionController.Incidents.Tally;
                }

                if (_sessionController.GameplayTuning?.Reputation != null)
                {
                    prevRep = _sessionController.GameplayTuning.Reputation.InitialReputation;
                }

                currentRep = _sessionController.CurrentReputation;
            }

            double delta = currentRep - prevRep;
            var evaluation = new ReputationEvaluation(0.0, 0.0, delta, delta, prevRep, currentRep);
            ShowSummary(evaluation, passSummary, tally, abandoned: true);
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_sessionController != null)
            {
                _sessionController.OnShiftFinished += HandleShiftFinished;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_sessionController != null)
            {
                _sessionController.OnShiftFinished -= HandleShiftFinished;
            }

            _isSubscribed = false;
        }

        private void HandleShiftFinished(ReputationEvaluation evaluation)
        {
            ShiftPassengerSummary passSummary = _sessionController != null && _sessionController.Passengers != null
                ? _sessionController.Passengers.GetSummary()
                : default;

            IncidentTally tally = _sessionController != null && _sessionController.Incidents != null
                ? _sessionController.Incidents.Tally
                : default;

            ShowSummary(evaluation, passSummary, tally, abandoned: false);
        }

        private void OnContinueClicked()
        {
            Time.timeScale = 1f;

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
    }
}
