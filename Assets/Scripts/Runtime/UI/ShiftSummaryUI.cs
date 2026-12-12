using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.UI.Components;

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

        [Tooltip("Texto opcional con el desglose cooperativo P1/P2 de la jornada.")]
        [SerializeField] private TMP_Text _coopBreakdownText;

        [Header("Visual Summary Layout (Fase 4b)")]
        [Tooltip("Etiqueta del sello girado de estado (COMPLETADA / ABANDONADA).")]
        [SerializeField] private TMP_Text _statusStampText;

        [Tooltip("Grafico del sello girado que se tine en verde o rojo segun el estado.")]
        [SerializeField] private Image _statusStampRing;

        [Tooltip("Subtitulo del ticket con dia, jornada y evento diario.")]
        [SerializeField] private TMP_Text _subtitleText;

        [Tooltip("Numero grande de pasajeros transportados.")]
        [SerializeField] private TMP_Text _passengersBigText;

        [Tooltip("Objetivo de pasajeros junto al numero grande (por ejemplo '/ 30').")]
        [SerializeField] private TMP_Text _passengersObjectiveText;

        [Tooltip("Relleno de la barra de progreso de pasajeros (Image.Type.Filled).")]
        [SerializeField] private Image _passengersBarFill;

        [Tooltip("Valor de paradas mal posicionadas en la fila de incidentes.")]
        [SerializeField] private TMP_Text _mispositionedIncidentsText;

        [Tooltip("Valor de choques en la fila de incidentes.")]
        [SerializeField] private TMP_Text _collisionIncidentsText;

        [Tooltip("Valor de atropellos en la fila de incidentes.")]
        [SerializeField] private TMP_Text _pedestrianIncidentsText;

        [Tooltip("Valor de excesos de velocidad en la fila de incidentes.")]
        [SerializeField] private TMP_Text _speedingIncidentsText;

        [Tooltip("Reputacion de origen mostrada en la columna derecha.")]
        [SerializeField] private TMP_Text _reputationFromText;

        [Tooltip("Reputacion de destino mostrada en la columna derecha.")]
        [SerializeField] private TMP_Text _reputationToText;

        [Tooltip("Variacion de reputacion de la jornada.")]
        [SerializeField] private TMP_Text _reputationVariationText;

        [Tooltip("Valor del estres final en porcentaje.")]
        [SerializeField] private TMP_Text _stressValueText;

        [Tooltip("Tiempo acumulado en zona roja en formato m:ss.")]
        [SerializeField] private TMP_Text _redZoneValueText;

        [Tooltip("Ingresos economicos de la jornada en verde.")]
        [SerializeField] private TMP_Text _earningsValueText;

        [Tooltip("Pie del ticket con la siguiente jornada del calendario.")]
        [SerializeField] private TMP_Text _nextShiftText;

        [Tooltip("Botón para reiniciar o continuar la partida tras ver el resumen.")]
        [SerializeField] private Button _continueButton;

        [Header("Shift Stars")]
        [SerializeField] private Image[] _starIcons;
        [SerializeField] private Sprite _filledStarSprite;
        [SerializeField] private Sprite _hollowStarSprite;

        [Header("Navigation")]
        [Tooltip("Nombre de la escena a cargar al pulsar Continuar. Si está vacío, recarga la escena actual.")]
        [SerializeField] private string _continueSceneName;

        private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es-ES");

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

        /// <summary>Texto del desglose cooperativo P1/P2.</summary>
        public TMP_Text CoopBreakdownText => _coopBreakdownText;

        /// <summary>Etiqueta del sello de estado del ticket.</summary>
        public TMP_Text StatusStampText => _statusStampText;

        /// <summary>Subtitulo del ticket con dia, jornada y evento.</summary>
        public TMP_Text SubtitleText => _subtitleText;

        /// <summary>Numero grande de pasajeros transportados.</summary>
        public TMP_Text PassengersBigText => _passengersBigText;

        /// <summary>Objetivo de pasajeros mostrado junto al numero grande.</summary>
        public TMP_Text PassengersObjectiveText => _passengersObjectiveText;

        /// <summary>Relleno de la barra de progreso de pasajeros.</summary>
        public Image PassengersBarFill => _passengersBarFill;

        /// <summary>Valor visual de ingresos economicos.</summary>
        public TMP_Text EarningsValueText => _earningsValueText;

        /// <summary>Pie del ticket con la siguiente jornada.</summary>
        public TMP_Text NextShiftText => _nextShiftText;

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

            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
        }

        private void Start()
        {
            SubscribeEvents();

            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(OnContinueClicked);
            }

            UpdateCoopBreakdownDisplay();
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
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            UnsubscribeEvents();

            if (_continueButton != null)
            {
                _continueButton.onClick.RemoveListener(OnContinueClicked);
            }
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
            if (eventSystem != null &&
                (eventSystem.currentSelectedGameObject == null ||
                 !eventSystem.currentSelectedGameObject.activeInHierarchy))
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_continueButton);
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

            int starsEarned = abandoned || _sessionController == null ? 0 : _sessionController.LastShiftStarsEarned;
            UpdateStarsVisual(starsEarned);

            if (InputDeviceModeTracker.IsGamepadActive)
            {
                GamepadUiNavigationHelper.SelectFirstInteractable(_continueButton);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = true;
                _cameraFollow.RecenterSmooth();
            }

            CameraFollow player2Camera = _sessionController != null && _sessionController.CoopRig != null
                ? _sessionController.CoopRig.Player2Camera
                : null;
            if (player2Camera != null)
            {
                player2Camera.IsMenuOpen = true;
                player2Camera.RecenterSmooth();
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
                    string timeBonusLine = evaluation.TimeBonusComponent > 0.0
                        ? string.Format(CultureInfo.InvariantCulture, "\n+{0:0.0} rep (tiempo sobrante)", evaluation.TimeBonusComponent)
                        : string.Empty;
                    string breakdown = string.Format(
                        CultureInfo.InvariantCulture,
                        "\nPasajeros: {0:+0.0;-0.0;+0.0} pts\nIncidentes: {1:+0.0;-0.0;+0.0} pts\nEstrés: {2:+0.0;-0.0;+0.0} pts\nEvento del día{3}: {4:+0.0;-0.0;+0.0} pts{5}",
                        evaluation.PassengerComponent,
                        evaluation.IncidentComponent,
                        evaluation.StressComponent,
                        eventLabel,
                        evaluation.DailyEventComponent,
                        timeBonusLine);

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
                double finalStress = _sessionController != null ? _sessionController.GetEffectiveFinalStress() : 0.0;
                double redZoneSeconds = _sessionController != null ? _sessionController.GetEffectiveRedZoneStressSeconds() : 0.0;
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
            UpdateVisualSummary(evaluation, passengerSummary, tally, abandoned);
            UpdateCoopBreakdownDisplay();
        }

        private void UpdateVisualSummary(
            ReputationEvaluation evaluation,
            ShiftPassengerSummary passengerSummary,
            IncidentTally tally,
            bool abandoned)
        {
            CampusUiThemeAsset resolvedTheme = Theme;

            if (_statusStampText != null)
            {
                Color stampColor = abandoned ? resolvedTheme.AlertRed : resolvedTheme.BusGreen;
                _statusStampText.text = abandoned ? "ABANDONADA" : "COMPLETADA";
                _statusStampText.color = stampColor;
            }

            if (_statusStampRing != null)
            {
                _statusStampRing.color = abandoned ? resolvedTheme.AlertRed : resolvedTheme.BusGreen;
            }

            UpdateSubtitleDisplay(abandoned);

            if (_passengersBigText != null)
            {
                _passengersBigText.text = passengerSummary.Transported.ToString(CultureInfo.InvariantCulture);
            }

            if (_passengersObjectiveText != null)
            {
                _passengersObjectiveText.text = "/ " + passengerSummary.Objective.ToString(CultureInfo.InvariantCulture);
            }

            if (_passengersBarFill != null)
            {
                _passengersBarFill.fillAmount = passengerSummary.Objective > 0
                    ? Mathf.Clamp01((float)passengerSummary.Transported / passengerSummary.Objective)
                    : 0f;
            }

            UpdateIncidentValue(_mispositionedIncidentsText, tally.MispositionedStops, resolvedTheme);
            UpdateIncidentValue(_collisionIncidentsText, tally.Collisions, resolvedTheme);
            UpdateIncidentValue(_pedestrianIncidentsText, tally.PedestrianRunOvers, resolvedTheme);
            UpdateIncidentValue(_speedingIncidentsText, tally.SpeedingEpisodes, resolvedTheme);

            if (_reputationFromText != null)
            {
                _reputationFromText.text = evaluation.PreviousReputation.ToString("F1", CultureInfo.InvariantCulture);
            }

            if (_reputationToText != null)
            {
                _reputationToText.text = evaluation.NewReputation.ToString("F1", CultureInfo.InvariantCulture);
            }

            if (_reputationVariationText != null)
            {
                string sign = evaluation.ClampedDelta >= 0 ? "+" : string.Empty;
                string variationText = string.Format(
                    CultureInfo.InvariantCulture,
                    "Variación {0}{1:F1}",
                    sign,
                    evaluation.ClampedDelta);
                if (!abandoned && evaluation.TimeBonusComponent > 0.0)
                {
                    variationText += string.Format(
                        CultureInfo.InvariantCulture,
                        "\n+{0:0.0} rep (tiempo sobrante)",
                        evaluation.TimeBonusComponent);
                }

                _reputationVariationText.text = variationText;
            }

            double finalStress = _sessionController != null ? _sessionController.GetEffectiveFinalStress() : 0.0;
            if (_stressValueText != null)
            {
                _stressValueText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:F0} %",
                    finalStress);
            }

            double redZoneSeconds = _sessionController != null ? _sessionController.GetEffectiveRedZoneStressSeconds() : 0.0;
            if (_redZoneValueText != null)
            {
                int totalSeconds = Mathf.Max(0, (int)Math.Floor(redZoneSeconds));
                int minutes = totalSeconds / 60;
                int seconds = totalSeconds % 60;
                _redZoneValueText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1:00}",
                    minutes,
                    seconds);
            }

            UpdateEarningsValue(evaluation, passengerSummary, abandoned, resolvedTheme);
            UpdateNextShiftDisplay();
            UpdateCoopBreakdownDisplay();
        }

        /// <summary>
        /// Refresca el desglose cooperativo P1/P2 del ticket o lo oculta en individual.
        /// </summary>
        public void UpdateCoopBreakdownDisplay()
        {
            bool isCoop = _sessionController != null &&
                          _sessionController.HasCoopBreakdown &&
                          _sessionController.LastCoopBreakdown.IsCooperative;

            if (!isCoop)
            {
                if (_coopBreakdownText != null)
                {
                    _coopBreakdownText.gameObject.SetActive(false);
                }

                return;
            }

            CoopShiftBreakdown breakdown = _sessionController.LastCoopBreakdown;
            string line =
                FormatCoopLine("P1", breakdown.Player1) +
                "\n" +
                FormatCoopLine("P2", breakdown.Player2);

            TMP_Text label = EnsureCoopBreakdownText();
            if (label == null)
            {
                return;
            }

            label.gameObject.SetActive(true);
            label.color = Theme.InkDark;
            label.text = line;

            if (_passengersText != null && !_passengersText.text.Contains("P1:"))
            {
                _passengersText.text += "\n" + line;
            }
        }

        private TMP_Text EnsureCoopBreakdownText()
        {
            if (_coopBreakdownText != null)
            {
                return _coopBreakdownText;
            }

            if (_summaryPanel == null)
            {
                return null;
            }

            Transform ticket = _summaryPanel.transform.Find("Card_ShiftSummaryTicket");
            Transform parent = ticket != null ? ticket : _summaryPanel.transform;

            GameObject labelGo = new GameObject("Text_CoopBreakdown", typeof(RectTransform));
            labelGo.transform.SetParent(parent, false);

            RectTransform rect = labelGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(520f, 114f);
            rect.sizeDelta = new Vector2(432f, 58f);

            TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
            CampusUiThemeAsset theme = Theme;
            TMP_FontAsset font = theme.HeadingBoldFont;
            if (font == null && _passengersText != null)
            {
                font = _passengersText.font;
            }

            if (font != null)
            {
                label.font = font;
            }

            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 18f;
            label.fontStyle = FontStyles.Bold;
            label.color = theme.InkDark;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            _coopBreakdownText = label;
            return _coopBreakdownText;
        }

        private static string FormatCoopLine(string tag, CoopPlayerShiftStats stats)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}: {1} pas. (+{2} extra) \u00B7 {3} inc.",
                tag,
                stats.TransportedPassengers,
                stats.ExtraTimePassengers,
                stats.IncidentsCount);
        }

        private void UpdateSubtitleDisplay(bool abandoned)
        {
            if (_subtitleText == null)
            {
                return;
            }

            string subtitle = string.Empty;

            if (_sessionController != null && _sessionController.BoundCareer != null)
            {
                CalendarPosition calendar = _sessionController.BoundCareer.Calendar;
                CalendarPosition shiftPosition = calendar;

                if (!abandoned && calendar.TotalShiftsCompleted > 0)
                {
                    shiftPosition = new CalendarPosition(calendar.TotalShiftsCompleted - 1, calendar.Config);
                }

                subtitle = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} · Jornada {1}/{2}",
                    shiftPosition.DayName,
                    shiftPosition.CurrentShiftNumber,
                    shiftPosition.Config.TotalShifts);
            }

            if (_sessionController != null)
            {
                string scheduleRange = _sessionController.ActiveSchedule.FormatRange24h();
                if (!string.IsNullOrEmpty(scheduleRange))
                {
                    subtitle = string.IsNullOrEmpty(subtitle)
                        ? scheduleRange
                        : subtitle + " · " + scheduleRange;
                }

                DailyEventDefinition dailyEvent = _sessionController.ActiveDailyEvent;
                if (dailyEvent != null && dailyEvent.Id != DailyEventDefinition.None.Id)
                {
                    subtitle = string.IsNullOrEmpty(subtitle)
                        ? dailyEvent.Title
                        : subtitle + " · " + dailyEvent.Title;
                }
            }

            _subtitleText.text = subtitle;
        }

        private void UpdateNextShiftDisplay()
        {
            if (_nextShiftText == null)
            {
                return;
            }

            if (_sessionController != null && _sessionController.BoundCareer != null)
            {
                CalendarPosition calendar = _sessionController.BoundCareer.Calendar;
                _nextShiftText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Siguiente: {0} · Jor {1}/{2}",
                    calendar.DayName,
                    calendar.CurrentShiftNumber,
                    calendar.Config.TotalShifts);
                return;
            }

            _nextShiftText.text = string.Empty;
        }

        private void UpdateEarningsValue(
            ReputationEvaluation evaluation,
            ShiftPassengerSummary passengerSummary,
            bool abandoned,
            CampusUiThemeAsset resolvedTheme)
        {
            if (_earningsValueText == null)
            {
                return;
            }

            double earningsValue = 0.0;
            if (TryResolveEarnings(evaluation, passengerSummary, abandoned, out ShiftEarningsResult earnings))
            {
                earningsValue = abandoned || earnings.IsAbandoned ? 0.0 : earnings.TotalEarnings;
            }

            string sign = earningsValue > 0.0 ? "+" : string.Empty;
            _earningsValueText.text = sign + earningsValue.ToString("N2", SpanishCulture) + " €";
            _earningsValueText.color = resolvedTheme.BusGreen;
        }

        private static void UpdateIncidentValue(TMP_Text target, int value, CampusUiThemeAsset resolvedTheme)
        {
            if (target == null)
            {
                return;
            }

            target.text = value.ToString(CultureInfo.InvariantCulture);
            target.color = value > 0 ? resolvedTheme.AlertRed : resolvedTheme.InkDark;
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
        private void UpdateStarsVisual(int starsEarned)
        {
            if (_starIcons == null || _starIcons.Length == 0)
            {
                return;
            }

            CampusUiThemeAsset theme = Theme;
            int clamped = Mathf.Clamp(starsEarned, 0, _starIcons.Length);
            for (int i = 0; i < _starIcons.Length; i++)
            {
                Image img = _starIcons[i];
                if (img == null)
                {
                    continue;
                }

                bool earned = i < clamped;
                if (earned && _filledStarSprite != null)
                {
                    img.sprite = _filledStarSprite;
                }
                else if (!earned && _hollowStarSprite != null)
                {
                    img.sprite = _hollowStarSprite;
                }

                img.color = earned ? theme.SignalAmber : theme.OffDutyGrey;
            }
        }

        public void ShowSummaryForAbandonment()
        {
            ShiftPassengerSummary passSummary = default;
            IncidentTally tally = default;
            double prevRep = 50.0;
            double currentRep = 50.0;

            if (_sessionController != null)
            {
                passSummary = _sessionController.GetActivePassengerSummary();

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

        /// <summary>
        /// Muestra en el cliente el resumen autoritativo de jornada recibido del host sin tocar CareerState.
        /// </summary>
        public void ShowLanClientSummary(LanShiftFinishedPayload payload)
        {
            CoopShiftBreakdown breakdown = payload.Breakdown;
            int transported = breakdown.TotalTransported;
            int objective = breakdown.Objective;
            int notTransported = Math.Max(0, objective - transported);

            var passengerSummary = new ShiftPassengerSummary(
                totalGenerated: transported + notTransported,
                objective: objective,
                transported: transported,
                notTransported: notTransported,
                stillOnBoard: 0,
                stillWaiting: 0,
                objectiveMet: transported >= objective);

            double newReputation = payload.FinalReputation;
            double previousReputation = _sessionController != null && _sessionController.CurrentReputation > 0.0
                ? _sessionController.CurrentReputation
                : newReputation;
            double delta = newReputation - previousReputation;

            var evaluation = new ReputationEvaluation(
                passengerComponent: 0.0,
                incidentComponent: 0.0,
                stressComponent: 0.0,
                dailyEventComponent: 0.0,
                rawDelta: delta,
                clampedDelta: delta,
                previousReputation: previousReputation,
                newReputation: newReputation);

            IncidentTally tally = _sessionController != null && _sessionController.Incidents != null
                ? _sessionController.Incidents.Tally
                : default;

            ShowSummary(evaluation, passengerSummary, tally, payload.Abandoned);

            UpdateStarsVisual(payload.Abandoned ? 0 : payload.StarsEarned);

            if (_earningsValueText != null)
            {
                double money = payload.Abandoned ? 0.0 : payload.EarnedMoney;
                string sign = money > 0.0 ? "+" : string.Empty;
                _earningsValueText.text = sign + money.ToString("N2", SpanishCulture) + " €";
            }

            UpdateCoopBreakdownDisplay();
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
            ShiftPassengerSummary passSummary = _sessionController != null
                ? _sessionController.GetActivePassengerSummary()
                : default;

            IncidentTally tally = _sessionController != null && _sessionController.Incidents != null
                ? _sessionController.Incidents.Tally
                : default;

            ShowSummary(evaluation, passSummary, tally, abandoned: false);
        }

        private void OnContinueClicked()
        {
            Time.timeScale = 1f;

            LanNetworkSessionManager lanManager = LanNetworkSessionManager.Instance;
            if (lanManager != null && lanManager.IsLanActive)
            {
                lanManager.DisconnectAndReset(LanDisconnectReason.ShiftCompleted);
            }

            CareerManager career = _sessionController != null ? _sessionController.CareerManager : null;
            if (career == null)
            {
                career = FindAnyObjectByType<CareerManager>();
            }

            career?.SetPendingCoopVariant(CoopPlayVariant.None);

            if (_cameraFollow != null)
            {
                _cameraFollow.IsMenuOpen = false;
            }

            CameraFollow player2Camera = _sessionController != null && _sessionController.CoopRig != null
                ? _sessionController.CoopRig.Player2Camera
                : null;
            if (player2Camera != null)
            {
                player2Camera.IsMenuOpen = false;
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
                MainMenuUIController.RequestReturnToGarage(_sessionController.BoundCareer.ProfileId);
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
