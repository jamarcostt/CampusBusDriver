using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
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
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("System References")]
        [Tooltip("Controlador de sesión de jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Cámara orbital de seguimiento. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private CameraFollow _cameraFollow;

        [Header("UI Panel Elements")]
        [Tooltip("Panel contenedor del resumen.")]
        [SerializeField] private GameObject _summaryPanel;

        [Tooltip("Texto para el título del panel ('RESUMEN DE JORNADA' o 'JORNADA ABANDONADA').")]
        [SerializeField] private TMP_Text _titleText;

        [Tooltip("Texto con los datos de pasajeros transportados vs objetivo y no transportados.")]
        [SerializeField] private TMP_Text _passengersText;

        [Tooltip("Texto con el desglose de incidentes (choques, atropellos, etc.).")]
        [SerializeField] private TMP_Text _incidentsText;

        [Tooltip("Texto con la variación y estado de reputación.")]
        [SerializeField] private TMP_Text _reputationText;

        [Tooltip("Texto con el resumen de estrés final y tiempo acumulado en zona roja.")]
        [SerializeField] private TMP_Text _stressSummaryText;

        [Tooltip("Texto opcional con el resumen del evento diario de la jornada.")]
        [SerializeField] private TMP_Text _dailyEventText;

        [Tooltip("Texto opcional con el desglose de ingresos económicos y saldo del monedero (ECO-01..ECO-03).")]
        [SerializeField] private TMP_Text _earningsText;

        [Tooltip("Texto opcional con la semana y jornada actual del calendario de carrera (JUG-05).")]
        [SerializeField] private TMP_Text _calendarText;

        [Tooltip("Botón para reiniciar o continuar la partida tras ver el resumen.")]
        [SerializeField] private Button _continueButton;

        [Header("Navigation")]
        [Tooltip("Nombre de la escena a cargar al pulsar Continuar. Si está vacío, recarga la escena actual.")]
        [SerializeField] private string _continueSceneName;

        private bool _isSubscribed;

        /// <summary>Tema visual resuelto para el resumen de jornada.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Indica si el panel de resumen se encuentra actualmente visible.</summary>
        public bool IsVisible => _summaryPanel != null && _summaryPanel.activeSelf;

        /// <summary>Panel contenedor de la interfaz de resumen.</summary>
        public GameObject SummaryPanel => _summaryPanel;

        /// <summary>Texto del título.</summary>
        public TMP_Text TitleText => _titleText;

        /// <summary>Texto de pasajeros.</summary>
        public TMP_Text PassengersText => _passengersText;

        /// <summary>Texto de incidentes.</summary>
        public TMP_Text IncidentsText => _incidentsText;

        /// <summary>Texto de reputación.</summary>
        public TMP_Text ReputationText => _reputationText;

        /// <summary>Texto de resumen de estrés.</summary>
        public TMP_Text StressSummaryText => _stressSummaryText;

        /// <summary>Texto opcional de evento diario.</summary>
        public TMP_Text DailyEventText => _dailyEventText;

        /// <summary>Texto opcional de ingresos económicos.</summary>
        public TMP_Text EarningsText => _earningsText;

        /// <summary>Texto opcional del calendario de carrera.</summary>
        public TMP_Text CalendarText => _calendarText;

        /// <summary>Nombre opcional de la escena de destino al pulsar continuar.</summary>
        public string ContinueSceneName => _continueSceneName;

        /// <summary>Botón de continuar.</summary>
        public Button ContinueButton => _continueButton;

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
            TMP_Text titleText,
            TMP_Text passengersText,
            TMP_Text incidentsText,
            TMP_Text reputationText,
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
        /// Configura manualmente el elemento de texto del resumen de estrés (útil para tests e inicialización procedural).
        /// </summary>
        public void SetStressSummaryText(TMP_Text stressSummaryText)
        {
            _stressSummaryText = stressSummaryText;
        }

        /// <summary>
        /// Configura manualmente el elemento de texto opcional del evento diario (útil para tests e inicialización procedural).
        /// </summary>
        public void SetDailyEventText(TMP_Text dailyEventText)
        {
            _dailyEventText = dailyEventText;
        }

        /// <summary>
        /// Configura manualmente el elemento de texto opcional de ingresos económicos (útil para tests e inicialización procedural).
        /// </summary>
        public void SetEarningsText(TMP_Text earningsText)
        {
            _earningsText = earningsText;
        }

        /// <summary>
        /// Configura manualmente el elemento de texto opcional del calendario de carrera.
        /// </summary>
        public void SetCalendarText(TMP_Text calendarText)
        {
            _calendarText = calendarText;
        }

        /// <summary>
        /// Configura manualmente el nombre de la escena de destino al pulsar Continuar.
        /// </summary>
        public void SetContinueSceneName(string continueSceneName)
        {
            _continueSceneName = continueSceneName;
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
                string baseReputation = string.Format(
                    CultureInfo.InvariantCulture,
                    "Reputación inicial: {0:F1}\nVariación: {1}{2:F1} pts\nReputación final: {3:F1}",
                    evaluation.PreviousReputation,
                    sign,
                    evaluation.ClampedDelta,
                    evaluation.NewReputation);

                if (!abandoned)
                {
                    DailyEventDefinition dailyEvent = _sessionController != null ? _sessionController.ActiveDailyEvent : null;
                    string eventLabel = dailyEvent != null ? $" ({dailyEvent.Title})" : string.Empty;
                    string breakdown = string.Format(
                        CultureInfo.InvariantCulture,
                        "\nPasajeros: {0:+0.0;-0.0;+0.0} pts\nIncidentes: {1:+0.0;-0.0;+0.0} pts\nEstrés: {2:+0.0;-0.0;+0.0} pts\nEvento del día{3}: {4:+0.0;-0.0;+0.0} pts",
                        evaluation.PassengerComponent,
                        evaluation.IncidentComponent,
                        evaluation.StressComponent,
                        eventLabel,
                        evaluation.DailyEventComponent);

                    _reputationText.text = baseReputation + breakdown;
                }
                else
                {
                    _reputationText.text = baseReputation;
                }
            }

            if (_dailyEventText != null)
            {
                if (_sessionController != null)
                {
                    DailyEventDefinition dailyEvent = _sessionController.ActiveDailyEvent;
                    _dailyEventText.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "Evento del día: {0} ({1:+0.0;-0.0;+0.0} pts)",
                        dailyEvent.Title,
                        abandoned ? 0.0 : evaluation.DailyEventComponent);
                }
                else
                {
                    _dailyEventText.text = string.Empty;
                }
            }

            if (_stressSummaryText != null)
            {
                double finalStress = _sessionController != null ? _sessionController.CurrentStress : 0.0;
                double redZoneSeconds = _sessionController != null ? _sessionController.RedZoneStressSeconds : 0.0;
                _stressSummaryText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Estrés final: {0:F1} / 100 (Zona roja: {1:F1} s)",
                    finalStress,
                    redZoneSeconds);
            }

            if (_calendarText != null)
            {
                if (_sessionController != null && _sessionController.BoundCareer != null)
                {
                    CalendarPosition calendar = _sessionController.BoundCareer.Calendar;
                    _calendarText.text = $"Semana {calendar.WeekIndex} · {calendar.DayName} (Jornada {calendar.CurrentShiftNumber}/{calendar.Config.TotalShifts})";
                }
                else
                {
                    _calendarText.text = string.Empty;
                }
            }

            UpdateEarningsDisplay(evaluation, passengerSummary, abandoned);
        }

        private void UpdateEarningsDisplay(
            ReputationEvaluation evaluation,
            ShiftPassengerSummary passengerSummary,
            bool abandoned)
        {
            bool hasEarnings = TryResolveEarnings(evaluation, passengerSummary, abandoned, out ShiftEarningsResult earnings);
            bool hasWallet = _sessionController != null &&
                             _sessionController.EconomyProfile != null &&
                             _sessionController.EconomyProfile.Wallet != null;
            double walletBalance = hasWallet ? _sessionController.EconomyProfile.Wallet.Balance : 0.0;

            if (_earningsText != null)
            {
                if (!hasEarnings)
                {
                    _earningsText.text = string.Empty;
                    return;
                }

                string earningsBody = abandoned || earnings.IsAbandoned
                    ? "Ingresos totales: 0.00 € (Jornada abandonada)\nBase: 0.00 € (x0.00) | Bonus pasajeros: 0.00 €"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "Ingresos totales: {0:F2} €\nBase: {1:F2} € (x{2:F2}) | Bonus pasajeros ({3}): {4:F2} €",
                        earnings.TotalEarnings,
                        earnings.BasePay,
                        earnings.ReputationMultiplier,
                        earnings.ExtraPassengers,
                        earnings.PassengerBonus);

                if (hasWallet)
                {
                    earningsBody += string.Format(
                        CultureInfo.InvariantCulture,
                        "\nSaldo en monedero: {0:F2} €",
                        walletBalance);
                }

                _earningsText.text = earningsBody;
                return;
            }

            if (_reputationText != null && hasEarnings)
            {
                string summaryLine = hasWallet
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        "\nIngresos: {0:F2} € (Base: {1:F2} € x{2:F2}, Bonus: {3:F2} €) | Saldo: {4:F2} €",
                        earnings.TotalEarnings,
                        earnings.BasePay,
                        earnings.ReputationMultiplier,
                        earnings.PassengerBonus,
                        walletBalance)
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "\nIngresos: {0:F2} € (Base: {1:F2} € x{2:F2}, Bonus: {3:F2} €)",
                        earnings.TotalEarnings,
                        earnings.BasePay,
                        earnings.ReputationMultiplier,
                        earnings.PassengerBonus);

                _reputationText.text += summaryLine;
            }
        }

        private bool TryResolveEarnings(
            ReputationEvaluation evaluation,
            ShiftPassengerSummary passengerSummary,
            bool abandoned,
            out ShiftEarningsResult earnings)
        {
            if (_sessionController == null)
            {
                earnings = default;
                return false;
            }

            if (_sessionController.HasEarningsResult)
            {
                earnings = _sessionController.LastEarningsResult;
                return true;
            }

            if (_sessionController.EconomyProfile != null && _sessionController.Clock != null)
            {
                ShiftEarningsInputs inputs = ShiftEarningsInputs.FromScheduleAndSummary(
                    _sessionController.Clock.Schedule,
                    evaluation.NewReputation,
                    passengerSummary,
                    abandoned);
                earnings = _sessionController.EconomyProfile.EarningsCalculator.Calculate(inputs);
                return true;
            }

            earnings = default;
            return false;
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

            if (!string.IsNullOrWhiteSpace(_continueSceneName))
            {
                SceneManager.LoadScene(_continueSceneName);
                return;
            }

            if (_sessionController != null &&
                _sessionController.BoundCareer != null &&
                Application.CanStreamedLevelBeLoaded("MainMenuScene"))
            {
                SceneManager.LoadScene("MainMenuScene");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.isLoaded)
            {
                SceneManager.LoadScene(activeScene.buildIndex);
            }
        }
    }
}
