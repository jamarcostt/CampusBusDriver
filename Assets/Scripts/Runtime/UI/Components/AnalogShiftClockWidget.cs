using CampusBusDriver.Core.Shift;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Widget analógico del reloj de jornada: muestra la esfera de 12 horas, el sector restante en verde,
    /// el sector transcurrido en rojo, marcas de inicio/fin en ámbar y la aguja del turno.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AnalogShiftClockWidget : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("Clock Layers")]
        [SerializeField] private RectTransform _animationRoot;
        [SerializeField] private Image _dialBackgroundImage;
        [SerializeField] private Image _remainingSectorImage;
        [SerializeField] private Image _elapsedSectorImage;
        [SerializeField] private Image _ticksOverlayImage;
        [SerializeField] private Image _bezelImage;
        [SerializeField] private RectTransform _startMarkerTransform;
        [SerializeField] private RectTransform _endMarkerTransform;
        [SerializeField] private RectTransform _handTransform;
        [SerializeField] private RectTransform _hourHandTransform;
        [SerializeField] private RectTransform _minuteHandTransform;
        [SerializeField] private Image _centerPivotImage;

        [Header("Star Threshold Markers")]
        [SerializeField] private Sprite _starMarkerSprite;
        [SerializeField] private float _starMarkerRadius = 72f;
        [SerializeField] private float _starMarkerSize = 16f;

        private Image _star3MarkerImage;
        private Image _star2MarkerImage;
        private Image _star1MarkerImage;
        private Texture2D _fallbackStarTex;
        private Sprite _fallbackStarSprite;

        private readonly AnalogClockFeedbackTracker _feedbackTracker = new AnalogClockFeedbackTracker();
        private AnalogClockSnapshot _currentSnapshot;

        /// <summary>Última fotografía geométrica aplicada al reloj.</summary>
        public AnalogClockSnapshot CurrentSnapshot => _currentSnapshot;

        /// <summary>Imagen del sector verde (duración total / tiempo restante visible).</summary>
        public Image RemainingSectorImage => _remainingSectorImage;

        /// <summary>Imagen del sector rojo (tiempo transcurrido sobre el sector verde).</summary>
        public Image ElapsedSectorImage => _elapsedSectorImage;

        /// <summary>Transform de la marca radial de inicio de jornada.</summary>
        public RectTransform StartMarkerTransform => _startMarkerTransform;

        /// <summary>Transform de la marca radial de fin de jornada.</summary>
        public RectTransform EndMarkerTransform => _endMarkerTransform;

        /// <summary>Transform de la aguja del reloj (alias retrocompatible de la manecilla horaria).</summary>
        public RectTransform HandTransform => _hourHandTransform != null ? _hourHandTransform : _handTransform;

        /// <summary>Transform de la manecilla horaria del reloj.</summary>
        public RectTransform HourHandTransform => _hourHandTransform;

        /// <summary>Transform de la manecilla minutera del reloj.</summary>
        public RectTransform MinuteHandTransform => _minuteHandTransform;

        /// <summary>Transform raíz de animación para pulso horario y sacudida de última hora.</summary>
        public RectTransform AnimationRoot => _animationRoot;

        /// <summary>Estado actual del efecto de retroalimentación visual.</summary>
        public AnalogClockEffectState CurrentEffectState => _feedbackTracker.CurrentState;

        private void Awake()
        {
            ApplyThemeColors();
            ApplyEffectState(_feedbackTracker.CurrentState);
        }

        private void Update()
        {
            if (_feedbackTracker.IsPlaying)
            {
                AdvanceEffect(Time.deltaTime);
            }
        }

        /// <summary>
        /// Reinicia la línea base y detiene cualquier efecto visual activo en el reloj.
        /// </summary>
        public void ResetFeedback()
        {
            _feedbackTracker.Reset();
            ApplyEffectState(_feedbackTracker.CurrentState);
        }

        /// <summary>
        /// Avanza la animación de retroalimentación en segundos y la aplica a <see cref="AnimationRoot"/>.
        /// </summary>
        public void AdvanceEffect(float deltaSeconds)
        {
            AnalogClockEffectState state = _feedbackTracker.Advance(deltaSeconds);
            ApplyEffectState(state);
        }

        /// <summary>
        /// Configura las referencias visuales del widget desde scaffolding o tests.
        /// </summary>
        public void ConfigureReferences(
            CampusUiThemeAsset theme,
            Image dialBackgroundImage,
            Image remainingSectorImage,
            Image elapsedSectorImage,
            Image ticksOverlayImage,
            Image bezelImage,
            RectTransform startMarkerTransform,
            RectTransform endMarkerTransform,
            RectTransform handTransform,
            Image centerPivotImage,
            RectTransform minuteHandTransform = null,
            RectTransform animationRoot = null)
        {
            _theme = theme;
            _animationRoot = animationRoot;
            _dialBackgroundImage = dialBackgroundImage;
            _remainingSectorImage = remainingSectorImage;
            _elapsedSectorImage = elapsedSectorImage;
            _ticksOverlayImage = ticksOverlayImage;
            _bezelImage = bezelImage;
            _startMarkerTransform = startMarkerTransform;
            _endMarkerTransform = endMarkerTransform;
            _handTransform = handTransform;
            _hourHandTransform = handTransform;
            _minuteHandTransform = minuteHandTransform;
            _centerPivotImage = centerPivotImage;

            ApplyThemeColors();
            ApplyEffectState(_feedbackTracker.CurrentState);
        }

        /// <summary>
        /// Aplica la fotografía geométrica del reloj analógico a sectores, marcas y manecillas.
        /// </summary>
        public void ApplySnapshot(AnalogClockSnapshot snapshot)
        {
            ApplySnapshot(snapshot, null, false);
        }

        /// <summary>
        /// Aplica la fotografía geométrica del reloj analógico y evalúa transiciones de feedback si el turno está en marcha.
        /// </summary>
        public void ApplySnapshot(AnalogClockSnapshot snapshot, ShiftSchedule? schedule, bool isShiftRunning)
        {
            _currentSnapshot = snapshot;
            ApplyThemeColors();

            Quaternion startRotation = Quaternion.Euler(0f, 0f, -snapshot.StartAngleDegrees);
            Quaternion endRotation = Quaternion.Euler(0f, 0f, -snapshot.EndAngleDegrees);

            if (_remainingSectorImage != null)
            {
                _remainingSectorImage.rectTransform.localRotation = startRotation;
                _remainingSectorImage.fillAmount = Mathf.Clamp01(snapshot.ShiftSpanFraction);
            }

            if (_elapsedSectorImage != null)
            {
                _elapsedSectorImage.rectTransform.localRotation = startRotation;
                _elapsedSectorImage.fillAmount = Mathf.Clamp01(snapshot.ElapsedSpanFraction);
            }

            if (_startMarkerTransform != null)
            {
                _startMarkerTransform.localRotation = startRotation;
            }

            if (_endMarkerTransform != null)
            {
                _endMarkerTransform.localRotation = endRotation;
            }

            RectTransform resolvedHourHand = _hourHandTransform != null ? _hourHandTransform : _handTransform;
            if (resolvedHourHand != null)
            {
                resolvedHourHand.localRotation = Quaternion.Euler(0f, 0f, -snapshot.HourHandAngleDegrees);
            }

            if (_minuteHandTransform != null)
            {
                _minuteHandTransform.localRotation = Quaternion.Euler(0f, 0f, -snapshot.MinuteHandAngleDegrees);
            }

            if (schedule.HasValue && isShiftRunning)
            {
                _feedbackTracker.EvaluateTransition(schedule.Value, snapshot.ElapsedGameMinutes, true);
                ApplyEffectState(_feedbackTracker.CurrentState);
            }

            UpdateStarThresholdMarkers(snapshot);
        }

        private void OnDestroy()
        {
            if (_fallbackStarSprite != null)
            {
                Destroy(_fallbackStarSprite);
                _fallbackStarSprite = null;
            }

            if (_fallbackStarTex != null)
            {
                Destroy(_fallbackStarTex);
                _fallbackStarTex = null;
            }
        }

        private void UpdateStarThresholdMarkers(AnalogClockSnapshot snapshot)
        {
            if (_dialBackgroundImage == null && _animationRoot == null)
            {
                return;
            }

            Transform host = _animationRoot != null ? _animationRoot : transform;
            Sprite starSprite = ResolveStarSprite();
            if (starSprite == null)
            {
                return;
            }

            if (_star3MarkerImage == null) _star3MarkerImage = EnsureStarMarker(host, "Icon_ClockStar3", starSprite);
            if (_star2MarkerImage == null) _star2MarkerImage = EnsureStarMarker(host, "Icon_ClockStar2", starSprite);
            if (_star1MarkerImage == null) _star1MarkerImage = EnsureStarMarker(host, "Icon_ClockStar1", starSprite);

            float spanDegrees = Mathf.Clamp01(snapshot.ShiftSpanFraction) * 360f;
            float star3Angle = snapshot.StartAngleDegrees + (spanDegrees * (float)ShiftStarRatingCalculator.ThreeStarDeadlineElapsedFraction);
            float star2Angle = snapshot.StartAngleDegrees + (spanDegrees * (float)ShiftStarRatingCalculator.TwoStarDeadlineElapsedFraction);
            float star1Angle = snapshot.EndAngleDegrees;

            PositionStarMarker(_star3MarkerImage, star3Angle);
            PositionStarMarker(_star2MarkerImage, star2Angle);
            PositionStarMarker(_star1MarkerImage, star1Angle);
        }

        private Image EnsureStarMarker(Transform host, string name, Sprite starSprite)
        {
            Transform existing = host.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (existing == null)
            {
                go.transform.SetParent(host, false);
            }

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(_starMarkerSize, _starMarkerSize);
            rt.localRotation = Quaternion.identity;

            Image img = go.GetComponent<Image>();
            img.sprite = starSprite;
            img.color = CampusUiThemeAsset.Resolve(_theme).SignalAmber;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private void PositionStarMarker(Image marker, float angleDegrees)
        {
            if (marker == null)
            {
                return;
            }

            float radius = _starMarkerRadius;
            RectTransform bezelRt = _bezelImage != null
                ? _bezelImage.rectTransform
                : (_dialBackgroundImage != null ? _dialBackgroundImage.rectTransform : null);
            if (bezelRt != null)
            {
                float outerEdge = Mathf.Max(bezelRt.rect.width, bezelRt.rect.height) * 0.5f;
                if (outerEdge > 0f)
                {
                    radius = Mathf.Max(radius, outerEdge + (_starMarkerSize * 0.55f) + 2f);
                }
            }

            float rad = angleDegrees * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * radius;
            marker.rectTransform.anchoredPosition = pos;
            marker.rectTransform.localRotation = Quaternion.identity;
        }

        private Sprite ResolveStarSprite()
        {
            if (_starMarkerSprite != null)
            {
                return _starMarkerSprite;
            }

            if (_fallbackStarSprite != null)
            {
                return _fallbackStarSprite;
            }

            const int size = 16;
            _fallbackStarTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    _fallbackStarTex.SetPixel(x, y, d <= 6f ? Color.white : Color.clear);
                }
            }
            _fallbackStarTex.Apply();
            _fallbackStarSprite = Sprite.Create(_fallbackStarTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _fallbackStarSprite;
        }

        private void ApplyThemeColors()
        {
            CampusUiThemeAsset theme = CampusUiThemeAsset.Resolve(_theme);

            if (_dialBackgroundImage != null)
            {
                _dialBackgroundImage.color = theme.SurfaceBase;
            }

            if (_remainingSectorImage != null)
            {
                _remainingSectorImage.color = theme.BusGreen;
            }

            if (_elapsedSectorImage != null)
            {
                _elapsedSectorImage.color = theme.AlertRed;
            }

            if (_ticksOverlayImage != null)
            {
                _ticksOverlayImage.color = theme.TextOnDark;
            }

            if (_bezelImage != null)
            {
                _bezelImage.color = theme.LedHousingDark;
            }

            if (_centerPivotImage != null)
            {
                _centerPivotImage.color = theme.TextMutedOnDark;
            }

            ApplyGraphicColor(_startMarkerTransform, theme.SignalAmber);
            ApplyGraphicColor(_endMarkerTransform, theme.SignalAmber);
            ApplyGraphicColor(_handTransform, theme.TextMutedOnDark);
            ApplyGraphicColor(_hourHandTransform, theme.TextMutedOnDark);
            ApplyGraphicColor(_minuteHandTransform, theme.TextMutedOnDark);
        }

        private void ApplyEffectState(AnalogClockEffectState state)
        {
            if (_animationRoot == null)
            {
                return;
            }

            float scale = state.Scale > 0f ? state.Scale : 1f;
            _animationRoot.localScale = new Vector3(scale, scale, 1f);
            _animationRoot.localRotation = Quaternion.Euler(0f, 0f, state.RotationOffsetDegrees);
        }

        private static void ApplyGraphicColor(RectTransform target, Color color)
        {
            if (target == null)
            {
                return;
            }

            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.color = color;
            }
        }
    }
}
