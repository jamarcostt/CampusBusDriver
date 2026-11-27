using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Utilidades estaticas de estilo que delegan en <see cref="CampusUiThemeAsset"/>.
    /// </summary>
    public static class CampusUiTheme
    {
        /// <summary>
        /// Aplica estilo de color, skin y duracion desde <see cref="CampusUiThemeAsset"/> sobre un boton uGUI.
        /// </summary>
        public static void ApplyButtonStyle(Button btn, Color normalColor, CampusUiThemeAsset theme)
        {
            if (btn == null)
            {
                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = Color.white;
            }
            else if (btn.TryGetComponent(out Image img))
            {
                img.color = Color.white;
                btn.targetGraphic = img;
            }

            if (btn.targetGraphic is Image targetImg && resolved.ButtonSkin != null)
            {
                targetImg.sprite = resolved.ButtonSkin;
                targetImg.type = Image.Type.Sliced;
            }

            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = Color.Lerp(normalColor, Color.white, 0.14f);
            cb.pressedColor = Color.Lerp(normalColor, Color.black, 0.20f);
            cb.selectedColor = normalColor;
            cb.disabledColor = resolved.ButtonDisabledBackground;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = resolved.HoverTransitionSeconds;
            btn.colors = cb;
        }

        /// <summary>
        /// Aplica estilo completo de boton por rol desde el tema activo.
        /// </summary>
        public static void ApplyButtonRole(Button btn, ButtonRole role, CampusUiThemeAsset theme)
        {
            ApplyButtonRole(btn, role, theme, allowAddComponent: true);
        }

        /// <summary>
        /// Aplica estilo completo de boton por rol con control sobre adicion de componentes en EditMode.
        /// </summary>
        public static void ApplyButtonRole(
            Button btn,
            ButtonRole role,
            CampusUiThemeAsset theme,
            bool allowAddComponent)
        {
            if (btn == null)
            {
                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);

            if (role == ButtonRole.Danger)
            {
                EnsureButtonTargetGraphic(btn, resolved);
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.clear;
                cb.highlightedColor = Color.clear;
                cb.pressedColor = Color.clear;
                cb.selectedColor = Color.clear;
                cb.disabledColor = Color.clear;
                cb.colorMultiplier = 1f;
                cb.fadeDuration = resolved.HoverTransitionSeconds;
                btn.colors = cb;

                DisableBorder(btn.gameObject);
                return;
            }

            if (role == ButtonRole.Secondary)
            {
                EnsureButtonTargetGraphic(btn, resolved);
                if (btn.targetGraphic is Image secondaryImg && resolved.OutlineButtonSkin != null)
                {
                    secondaryImg.sprite = resolved.OutlineButtonSkin;
                    secondaryImg.type = Image.Type.Sliced;
                    btn.transition = Selectable.Transition.ColorTint;
                    Color borderNormal = resolved.GetButtonBorderColor(ButtonRole.Secondary);
                    ColorBlock cb = btn.colors;
                    cb.normalColor = borderNormal;
                    cb.highlightedColor = resolved.OchreAccent;
                    cb.pressedColor = resolved.SignalAmber;
                    cb.selectedColor = borderNormal;
                    cb.disabledColor = resolved.OffDutyGrey;
                    cb.colorMultiplier = 1f;
                    cb.fadeDuration = resolved.HoverTransitionSeconds;
                    btn.colors = cb;
                    DisableBorder(btn.gameObject);
                    return;
                }

                btn.transition = Selectable.Transition.ColorTint;
                Color fallbackBg = resolved.SurfaceBase;
                ColorBlock fallbackCb = btn.colors;
                fallbackCb.normalColor = fallbackBg;
                fallbackCb.highlightedColor = resolved.SurfaceElevated;
                fallbackCb.pressedColor = resolved.ButtonNeutral;
                fallbackCb.selectedColor = fallbackBg;
                fallbackCb.disabledColor = resolved.ButtonDisabledBackground;
                fallbackCb.colorMultiplier = 1f;
                fallbackCb.fadeDuration = resolved.HoverTransitionSeconds;
                btn.colors = fallbackCb;

                ApplyBorder(btn.gameObject, resolved.BorderGranite, resolved.BorderThickness, allowAddComponent);
                return;
            }

            ApplyButtonStyle(btn, resolved.GetButtonBackgroundColor(role), resolved);

            if (role == ButtonRole.Neutral)
            {
                ApplyBorder(
                    btn.gameObject,
                    resolved.GetButtonBorderColor(ButtonRole.Neutral),
                    resolved.BorderThickness,
                    allowAddComponent);
            }
            else
            {
                DisableBorder(btn.gameObject);
            }
        }

        private static void EnsureButtonTargetGraphic(Button btn, CampusUiThemeAsset resolved)
        {
            if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = Color.white;
            }
            else if (btn.TryGetComponent(out Image img))
            {
                img.color = Color.white;
                btn.targetGraphic = img;
            }

            if (btn.targetGraphic is Image targetImg && resolved.ButtonSkin != null)
            {
                targetImg.sprite = resolved.ButtonSkin;
                targetImg.type = Image.Type.Sliced;
            }
        }

        private static void DisableBorder(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            Outline outline = target.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
            }
        }

        /// <summary>
        /// Aplica fuente, tamano minimo garantizado y color a un componente <see cref="TMP_Text"/>.
        /// </summary>
        public static void ApplyTextStyle(
            TMP_Text target,
            TextRole role,
            LabelTone tone,
            CampusUiThemeAsset theme,
            float sizeOverride = 0f)
        {
            if (target == null)
            {
                return;
            }

            CampusUiThemeAsset resolved = CampusUiThemeAsset.Resolve(theme);
            TMP_FontAsset font = resolved.GetFont(role);
            if (font != null)
            {
                target.font = font;
            }

            float size = sizeOverride > 0f ? sizeOverride : resolved.GetTextSize(role);
            target.fontSize = Mathf.Max(resolved.MinTextSize, size);
            target.color = resolved.GetLabelColor(tone);
        }

        /// <summary>
        /// Anade o actualiza un borde sutil alrededor de un panel o tarjeta UI.
        /// </summary>
        public static Outline ApplyBorder(GameObject target, Color borderColor, float thickness = 1.5f)
        {
            return ApplyBorder(target, borderColor, thickness, allowAddComponent: true);
        }

        /// <summary>
        /// Actualiza o crea el borde de un panel con control de adicion en EditMode/OnValidate.
        /// </summary>
        public static Outline ApplyBorder(
            GameObject target,
            Color borderColor,
            float thickness,
            bool allowAddComponent)
        {
            if (target == null)
            {
                return null;
            }

            Outline outline = target.GetComponent<Outline>();
            if (outline == null && allowAddComponent)
            {
                outline = target.AddComponent<Outline>();
            }

            if (outline == null)
            {
                return null;
            }

            outline.enabled = true;
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(thickness, -thickness);
            outline.useGraphicAlpha = false;
            return outline;
        }

        /// <summary>
        /// Aplica o actualiza una sombra dura desplazada sin interferir con <see cref="Outline"/>.
        /// </summary>
        public static Shadow ApplyHardShadow(
            GameObject target,
            Color shadowColor,
            Vector2 offset,
            bool allowAddComponent = true)
        {
            if (target == null)
            {
                return null;
            }

            Shadow shadow = FindExactShadow(target);
            if (shadow == null && allowAddComponent)
            {
                shadow = target.AddComponent<Shadow>();
            }

            if (shadow == null)
            {
                return null;
            }

            shadow.enabled = true;
            shadow.effectColor = shadowColor;
            shadow.effectDistance = offset;
            shadow.useGraphicAlpha = false;
            return shadow;
        }

        /// <summary>
        /// Desactiva la sombra dura si existe en el GameObject sin afectar a <see cref="Outline"/>.
        /// </summary>
        public static void DisableHardShadow(GameObject target)
        {
            Shadow shadow = FindExactShadow(target);
            if (shadow != null)
            {
                shadow.enabled = false;
            }
        }

        private static Shadow FindExactShadow(GameObject target)
        {
            if (target == null)
            {
                return null;
            }

            Shadow[] shadows = target.GetComponents<Shadow>();
            for (int i = 0; i < shadows.Length; i++)
            {
                if (shadows[i] != null && shadows[i].GetType() == typeof(Shadow))
                {
                    return shadows[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Aplica un sprite 9-Slice (o simple) a un <see cref="Image"/> manteniendo el color solicitado.
        /// </summary>
        public static void ApplyImageSkin(Image target, Sprite skin, Color color, Image.Type imageType = Image.Type.Sliced)
        {
            if (target == null)
            {
                return;
            }

            if (skin != null)
            {
                target.sprite = skin;
                target.type = imageType;
            }

            target.color = color;
        }
    }
}
