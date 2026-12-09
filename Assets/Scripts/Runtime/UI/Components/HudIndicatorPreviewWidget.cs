using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Variantes visuales de los 4 indicadores circulares del HUD para previsualización en el panel de ayuda.
    /// Anima con <see cref="Time.unscaledTime"/> para funcionar con <c>Time.timeScale == 0f</c>.
    /// </summary>
    public enum HudIndicatorPreviewKind
    {
        StressLow = 0,
        StressMedium = 1,
        StressHigh = 2,
        PassengersEmpty = 3,
        PassengersHalf = 4,
        PassengersFull = 5,
        DoorsClosed = 6,
        DoorsOpen = 7,
        DoorsOpenMoving = 8,
        HornReady = 9,
        HornCooldown = 10,
        SpeedLimiterActive = 11,
        SpeedLimiterOff = 12
    }

    /// <summary>
    /// Renderiza y anima en tiempo no escalado un indicador circular del HUD dentro de <c>Panel_HelpModal</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudIndicatorPreviewWidget : MonoBehaviour
    {
        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private HudIndicatorPreviewKind _kind = HudIndicatorPreviewKind.StressLow;
        [SerializeField] private Image _circleBackground;
        [SerializeField] private Image _alertRing;
        [SerializeField] private Image _ringFill;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _valueText;
        [SerializeField] private float _alertBlinkSpeed = 6.0f;
        [SerializeField] private float _hornCycleSeconds = 3.0f;

        private CampusUiThemeAsset ResolvedTheme => CampusUiThemeAsset.Resolve(_theme);

        public void Configure(
            CampusUiThemeAsset theme,
            HudIndicatorPreviewKind kind,
            Image circleBackground,
            Image alertRing,
            Image ringFill,
            Image icon,
            TMP_Text valueText = null)
        {
            _theme = theme;
            _kind = kind;
            _circleBackground = circleBackground;
            _alertRing = alertRing;
            _ringFill = ringFill;
            _icon = icon;
            _valueText = valueText;

            ApplyStaticState();
        }

        private void OnEnable()
        {
            ApplyStaticState();
        }

        private void Update()
        {
            ApplyAnimatedStateAt(Time.unscaledTime);
        }

        public static float EvaluateHornCooldownProgress(float linearNormalizedTime)
        {
            float t = Mathf.Clamp01(linearNormalizedTime);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        public void ApplyStaticState()
        {
            CampusUiThemeAsset theme = ResolvedTheme;

            switch (_kind)
            {
                case HudIndicatorPreviewKind.StressLow:
                    SetBackground(theme.BusGreenSoft);
                    SetRingFill(0.25f, theme.TextOnDark);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.StressMedium:
                    SetBackground(theme.SignalAmber);
                    SetRingFill(0.60f, theme.TextOnDark);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.StressHigh:
                    SetBackground(theme.AlertRed);
                    SetRingFill(1.0f, theme.SignalAmber);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.PassengersEmpty:
                    SetBackground(theme.BusGreenSoft);
                    SetAlertRing(false, theme.SignalAmber);
                    SetValueText("0/40");
                    break;

                case HudIndicatorPreviewKind.PassengersHalf:
                    SetBackground(theme.SignalAmber);
                    SetAlertRing(false, theme.SignalAmber);
                    SetValueText("24/40");
                    break;

                case HudIndicatorPreviewKind.PassengersFull:
                    SetBackground(theme.AlertRed);
                    SetAlertRing(true, theme.SignalAmber);
                    SetValueText("40/40");
                    break;

                case HudIndicatorPreviewKind.DoorsClosed:
                    SetBackground(theme.BusGreenSoft);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.DoorsOpen:
                    SetBackground(theme.AlertRed);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.DoorsOpenMoving:
                    SetBackground(theme.AlertRed);
                    SetAlertRing(true, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.HornReady:
                    SetBackground(theme.BusGreenSoft);
                    SetRingFill(0f, theme.TextOnDark);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.HornCooldown:
                    SetBackground(theme.SignalAmber);
                    SetRingFill(0.45f, theme.TextOnDark);
                    SetAlertRing(false, theme.SignalAmber);
                    break;

                case HudIndicatorPreviewKind.SpeedLimiterActive:
                    SetBackground(theme.BusGreenSoft);
                    SetAlertRing(false, theme.SignalAmber);
                    SetValueText("50");
                    break;

                case HudIndicatorPreviewKind.SpeedLimiterOff:
                    SetBackground(theme.AlertRed);
                    SetAlertRing(false, theme.SignalAmber);
                    SetValueText("50");
                    break;
            }

            if (_icon != null)
            {
                _icon.color = theme.TextOnDark;
            }
        }

        public void ApplyAnimatedStateAt(float unscaledTime)
        {
            CampusUiThemeAsset theme = ResolvedTheme;

            switch (_kind)
            {
                case HudIndicatorPreviewKind.StressHigh:
                    if (_ringFill != null)
                    {
                        _ringFill.color = GetBlinkingColor(theme.SignalAmber, unscaledTime);
                    }
                    break;

                case HudIndicatorPreviewKind.PassengersFull:
                case HudIndicatorPreviewKind.DoorsOpenMoving:
                    if (_alertRing != null)
                    {
                        _alertRing.enabled = true;
                        _alertRing.color = GetBlinkingColor(theme.SignalAmber, unscaledTime);
                    }
                    break;

                case HudIndicatorPreviewKind.HornCooldown:
                {
                    float cycle = Mathf.Max(0.5f, _hornCycleSeconds);
                    float linear = Mathf.Repeat(unscaledTime / cycle, 1f);
                    float progress = EvaluateHornCooldownProgress(linear);
                    SetBackground(progress >= 0.70f ? theme.SignalAmber : theme.AlertRed);
                    SetRingFill(1f - progress, theme.TextOnDark);
                    break;
                }
            }
        }

        private void SetBackground(Color color)
        {
            if (_circleBackground != null)
            {
                _circleBackground.color = color;
            }
        }

        private void SetRingFill(float amount, Color color)
        {
            if (_ringFill != null)
            {
                _ringFill.fillAmount = Mathf.Clamp01(amount);
                _ringFill.color = color;
            }
        }

        private void SetAlertRing(bool enabled, Color color)
        {
            if (_alertRing != null)
            {
                _alertRing.enabled = enabled;
                _alertRing.color = color;
            }
        }

        private void SetValueText(string text)
        {
            if (_valueText != null)
            {
                _valueText.text = text;
            }
        }

        private Color GetBlinkingColor(Color baseColor, float unscaledTime)
        {
            float pulse = (Mathf.Sin(unscaledTime * _alertBlinkSpeed) + 1f) * 0.5f;
            baseColor.a = Mathf.Lerp(0.18f, 1.0f, pulse);
            return baseColor;
        }
    }
}
