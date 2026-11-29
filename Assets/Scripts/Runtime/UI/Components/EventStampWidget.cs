using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Sello visual reutilizable que representa un evento diario en el calendario anual (INT-07, INT-08).
    /// Codifica la naturaleza del evento con los tokens cromaticos del tema y asigna su icono Phosphor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EventStampWidget : MonoBehaviour
    {
        private const float StampRotationDegrees = -7f;

        [SerializeField] private CampusUiThemeAsset _theme;
        [SerializeField] private Image _background;
        [SerializeField] private Image _iconImage;
        [SerializeField] private TMP_Text _labelText;

        /// <summary>Sello actualmente aplicado al widget.</summary>
        public DailyEventStamp CurrentStamp { get; private set; } = DailyEventStamp.None;

        /// <summary>Color de naturaleza resuelto desde el tema para el sello activo.</summary>
        public Color StampColor { get; private set; }

        /// <summary>
        /// Enlaza el tema y las referencias visuales del sello.
        /// </summary>
        public void ConfigureReferences(
            CampusUiThemeAsset theme,
            Image background,
            Image iconImage,
            TMP_Text labelText)
        {
            _theme = theme;
            _background = background;
            _iconImage = iconImage;
            _labelText = labelText;
        }

        /// <summary>
        /// Aplica un sello de evento: activa u oculta el widget y refresca color, icono y etiqueta.
        /// </summary>
        public void ApplyStamp(DailyEventStamp stamp, CampusUiThemeAsset theme = null, Sprite iconSprite = null)
        {
            CurrentStamp = stamp;

            if (!stamp.HasEvent)
            {
                gameObject.SetActive(false);
                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme != null ? theme : _theme);

            gameObject.SetActive(true);

            StampColor = ResolveStampColor(stamp.Nature, resolved);

            if (_background != null)
            {
                _background.color = StampColor;
            }

            if (_iconImage != null)
            {
                _iconImage.sprite = iconSprite;
                _iconImage.enabled = iconSprite != null;
                _iconImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, StampRotationDegrees);
            }

            if (_labelText != null)
            {
                _labelText.text = stamp.ShortLabel;
                _labelText.fontSize = Mathf.Max(resolved.MinTextSize, _labelText.fontSize);
            }
        }

        private static Color ResolveStampColor(DailyEventNature nature, CampusUiThemeAsset theme)
        {
            switch (nature)
            {
                case DailyEventNature.Adverse:
                    return theme.AlertRed;
                case DailyEventNature.Neutral:
                    return theme.SignalAmber;
                case DailyEventNature.Bonus:
                    return theme.BusGreenSoft;
                default:
                    return theme.TextMutedOnDark;
            }
        }
    }
}
