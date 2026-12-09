using System.Collections.Generic;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Fuente unica de verdad visual de CampusBusDriver basada en la paleta granitica de Caceres.
    /// </summary>
    [CreateAssetMenu(menuName = "CampusBusDriver/UI/Theme Asset", fileName = "CampusUiTheme")]
    public sealed class CampusUiThemeAsset : ScriptableObject
    {
        private static CampusUiThemeAsset _runtimeDefault;

        [Header("Colores Principales (Caceres)")]
        [SerializeField] private Color surfaceBase = new Color32(0x1C, 0x1A, 0x18, 0xFF);
        [SerializeField] private Color surfaceElevated = new Color32(0x27, 0x24, 0x20, 0xFF);
        [SerializeField] private Color borderGranite = new Color32(0x46, 0x40, 0x38, 0xFF);
        [SerializeField] private Color paperSurface = new Color32(0xED, 0xE6, 0xD6, 0xFF);
        [SerializeField] private Color paperBorder = new Color32(0xC7, 0xBB, 0xA2, 0xFF);
        [SerializeField] private Color inkDark = new Color32(0x20, 0x1D, 0x19, 0xFF);
        [SerializeField] private Color inkMuted = new Color32(0x5F, 0x57, 0x4C, 0xFF);
        [SerializeField] private Color busGreen = new Color32(0x23, 0x6B, 0x43, 0xFF);
        [SerializeField] private Color busGreenSoft = new Color32(0x4E, 0x9A, 0x6E, 0xFF);
        [SerializeField] private Color signalAmber = new Color32(0xF5, 0xA6, 0x23, 0xFF);
        [SerializeField] private Color ledHousingDark = new Color32(0x12, 0x11, 0x0F, 0xFF);
        [SerializeField] private Color ochreAccent = new Color32(0xC8, 0x8A, 0x36, 0xFF);
        [SerializeField] private Color alertRed = new Color32(0xC9, 0x3B, 0x3B, 0xFF);
        [SerializeField] private Color textOnDark = new Color32(0xF4, 0xEF, 0xE6, 0xFF);
        [SerializeField] private Color textMutedOnDark = new Color32(0xB5, 0xAB, 0xA0, 0xFF);
        [SerializeField] private Color offDutyGrey = new Color32(0x6E, 0x67, 0x5F, 0xFF);

        [Header("Tokens Derivados (Botones y Superficies)")]
        [SerializeField] private Color buttonNeutral = new Color32(0x34, 0x2F, 0x2A, 0xFF);
        [SerializeField] private Color buttonSecondary = new Color32(0x8C, 0x5E, 0x1F, 0xFF);
        [SerializeField] private Color buttonDisabledBackground = new Color32(0x2A, 0x26, 0x22, 0xB8);
        [SerializeField] private Color buttonDisabledForeground = new Color32(0x7C, 0x74, 0x6B, 0xFF);
        [SerializeField] private Color progressTrackBackground = new Color32(0x16, 0x14, 0x12, 0xFF);
        [SerializeField] private Color modalOverlay = new Color(0.06f, 0.055f, 0.05f, 0.78f);
        [SerializeField] private Color modalHeaderOverlay = new Color(0f, 0f, 0f, 0.22f);

        [Header("Tokens Derivados (Calendario)")]
        [SerializeField] private Color calendarCurrentBackground = new Color32(0x21, 0x3D, 0x2E, 0xFF);
        [SerializeField] private Color calendarCurrentAccent = new Color32(0xF5, 0xA6, 0x23, 0xFF);
        [SerializeField] private Color calendarCompletedBackground = new Color32(0x1E, 0x2E, 0x25, 0xFF);
        [SerializeField] private Color calendarCompletedText = new Color32(0x4E, 0x9A, 0x6E, 0xFF);
        [SerializeField] private Color calendarFutureNormalBackground = new Color32(0x27, 0x24, 0x20, 0xFF);
        [SerializeField] private Color calendarFutureNormalText = new Color32(0xF4, 0xEF, 0xE6, 0xFF);
        [SerializeField] private Color calendarFutureAdverseBackground = new Color32(0x38, 0x21, 0x21, 0xFF);
        [SerializeField] private Color calendarFutureAdverseText = new Color32(0xC9, 0x3B, 0x3B, 0xFF);
        [SerializeField] private Color calendarWeekendBackground = new Color32(0x20, 0x1D, 0x1A, 0xFF);
        [SerializeField] private Color calendarWeekendText = new Color32(0x6E, 0x67, 0x5F, 0xFF);
        [SerializeField] private Color calendarLockedBackground = new Color32(0x1C, 0x1A, 0x18, 0xFF);
        [SerializeField] private Color calendarLockedText = new Color32(0x6E, 0x67, 0x5F, 0xFF);

        [Header("Tipografias SDF")]
        [SerializeField] private TMP_FontAsset headingBoldFont;
        [SerializeField] private TMP_FontAsset headingSemiBoldFont;
        [SerializeField] private TMP_FontAsset bodyRegularFont;
        [SerializeField] private TMP_FontAsset bodyMediumFont;
        [SerializeField] private TMP_FontAsset ledMatrixFont;

        [Header("Jerarquia de Tamanos (1080p)")]
        [SerializeField] private float minTextSize = 18f;
        [SerializeField] private float titleSize = 34f;
        [SerializeField] private float sectionHeaderSize = 24f;
        [SerializeField] private float labelSize = 20f;
        [SerializeField] private float bodySize = 18f;
        [SerializeField] private float dataSize = 22f;
        [SerializeField] private float ledSize = 24f;

        [Header("Espaciados y Radios")]
        [SerializeField] private float panelPadding = 20f;
        [SerializeField] private float cardPadding = 16f;
        [SerializeField] private float sectionSpacing = 14f;
        [SerializeField] private float elementSpacing = 10f;
        [SerializeField] private float borderThickness = 2f;
        [SerializeField] private float panelCornerRadius = 4f;
        [SerializeField] private float buttonCornerRadius = 2f;

        [Header("Sombras Duras")]
        [SerializeField] private Color hardShadowColor = new Color(0.03f, 0.025f, 0.02f, 0.80f);
        [SerializeField] private Vector2 hardShadowOffset = new Vector2(4f, -4f);

        [Header("Sprites 9-Slice")]
        [SerializeField] private Sprite panelSkin;
        [SerializeField] private Sprite cardSkin;
        [SerializeField] private Sprite paperSkin;
        [SerializeField] private Sprite buttonSkin;
        [SerializeField] private Sprite outlineButtonSkin;
        [SerializeField] private Sprite pillSkin;
        [SerializeField] private Sprite ledHousingSkin;
        [SerializeField] private Sprite sealRingSprite;
        [SerializeField] private Sprite ledDotPatternSprite;
        [SerializeField] private Sprite dashedOutlineSkin;

        [Header("Sprites HUD")]
        [SerializeField] private Sprite _speedoDialSprite;
        [SerializeField] private Sprite _speedoArcSprite;

        [Header("Animacion y Curvas")]
        [SerializeField] private float hoverTransitionSeconds = 0.10f;
        [SerializeField] private float pressTransitionSeconds = 0.06f;
        [SerializeField] private float screenTransitionSeconds = 0.22f;
        [SerializeField] private float hoverScale = 1.03f;
        [SerializeField] private float pressScale = 0.97f;
        [SerializeField] private AnimationCurve hoverCurve;
        [SerializeField] private AnimationCurve screenTransitionCurve;
        [SerializeField] private AnimationCurve gaugeNeedleCurve;

        [Header("Audio")]
        [SerializeField] private AudioClip buttonClickClip;
        [SerializeField] [Range(0f, 1f)] private float buttonClickVolume = 0.55f;

        private static AudioSource _sharedClickAudioSource;
        private static float _lastClickPlayTime = -1f;
        private static readonly HashSet<Component> RegisteredClickables = new HashSet<Component>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticAudioState()
        {
            _sharedClickAudioSource = null;
            _lastClickPlayTime = -1f;
            RegisteredClickables.Clear();
            _runtimeDefault = null;
        }

        public static CampusUiThemeAsset Default
        {
            get
            {
                if (_runtimeDefault == null)
                {
                    _runtimeDefault = CreateRuntimeDefault();
                }

                return _runtimeDefault;
            }
        }

        public static CampusUiThemeAsset Resolve(CampusUiThemeAsset asset)
        {
            return asset != null ? asset : Default;
        }

        public static CampusUiThemeAsset CreateRuntimeDefault()
        {
            CampusUiThemeAsset instance = CreateInstance<CampusUiThemeAsset>();
            instance.name = "CampusUiTheme_RuntimeDefault";
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.ResetToDefaults();
            return instance;
        }

        public Color SurfaceBase => surfaceBase;
        public Color SurfaceElevated => surfaceElevated;
        public Color BorderGranite => borderGranite;
        public Color PaperSurface => paperSurface;
        public Color PaperBorder => paperBorder;
        public Color InkDark => inkDark;
        public Color InkMuted => inkMuted;
        public Color BusGreen => busGreen;
        public Color BusGreenSoft => busGreenSoft;
        public Color SignalAmber => signalAmber;
        public Color LedHousingDark => ledHousingDark;
        public Color OchreAccent => ochreAccent;
        public Color AlertRed => alertRed;
        public Color TextOnDark => textOnDark;
        public Color TextMutedOnDark => textMutedOnDark;
        public Color OffDutyGrey => offDutyGrey;

        public Color ButtonNeutral => buttonNeutral;
        public Color ButtonSecondary => buttonSecondary;
        public Color ButtonDisabledBackground => buttonDisabledBackground;
        public Color ButtonDisabledForeground => buttonDisabledForeground;
        public Color ProgressTrackBackground => progressTrackBackground;
        public Color ModalOverlay => modalOverlay;
        public Color ModalHeaderOverlay => modalHeaderOverlay;
        public Color InputBackground => ledHousingDark;
        public Color CardHighlightBorder => signalAmber;
        public Color StressZoneGreen => busGreenSoft;
        public Color StressZoneYellow => signalAmber;
        public Color StressZoneRed => alertRed;

        public Color CalendarCurrentBackground => calendarCurrentBackground;
        public Color CalendarCurrentAccent => calendarCurrentAccent;
        public Color CalendarCompletedBackground => calendarCompletedBackground;
        public Color CalendarCompletedText => calendarCompletedText;
        public Color CalendarFutureNormalBackground => calendarFutureNormalBackground;
        public Color CalendarFutureNormalText => calendarFutureNormalText;
        public Color CalendarFutureAdverseBackground => calendarFutureAdverseBackground;
        public Color CalendarFutureAdverseText => calendarFutureAdverseText;
        public Color CalendarWeekendBackground => calendarWeekendBackground;
        public Color CalendarWeekendText => calendarWeekendText;
        public Color CalendarLockedBackground => calendarLockedBackground;
        public Color CalendarLockedText => calendarLockedText;

        public TMP_FontAsset HeadingBoldFont => headingBoldFont;
        public TMP_FontAsset HeadingSemiBoldFont => headingSemiBoldFont;
        public TMP_FontAsset BodyRegularFont => bodyRegularFont;
        public TMP_FontAsset BodyMediumFont => bodyMediumFont;
        public TMP_FontAsset LedMatrixFont => ledMatrixFont;

        public float MinTextSize => Mathf.Max(18f, minTextSize);
        public float TitleSize => Mathf.Max(MinTextSize, titleSize);
        public float SectionHeaderSize => Mathf.Max(MinTextSize, sectionHeaderSize);
        public float LabelSize => Mathf.Max(MinTextSize, labelSize);
        public float BodySize => Mathf.Max(MinTextSize, bodySize);
        public float DataSize => Mathf.Max(MinTextSize, dataSize);
        public float LedSize => Mathf.Max(MinTextSize, ledSize);

        public float PanelPadding => panelPadding;
        public float CardPadding => cardPadding;
        public float SectionSpacing => sectionSpacing;
        public float ElementSpacing => elementSpacing;
        public float BorderThickness => borderThickness;
        public float PanelCornerRadius => panelCornerRadius;
        public float ButtonCornerRadius => buttonCornerRadius;
        public Color HardShadowColor => hardShadowColor;
        public Vector2 HardShadowOffset => hardShadowOffset;

        public Sprite PanelSkin => panelSkin;
        public Sprite CardSkin => cardSkin;
        public Sprite PaperSkin => paperSkin;
        public Sprite ButtonSkin => buttonSkin;
        public Sprite OutlineButtonSkin => outlineButtonSkin;
        public Sprite PillSkin => pillSkin;
        public Sprite LedHousingSkin => ledHousingSkin;
        public Sprite SealRingSprite => sealRingSprite;
        public Sprite LedDotPatternSprite => ledDotPatternSprite;
        public Sprite DashedOutlineSkin => dashedOutlineSkin;
        public Sprite SpeedoDialSprite => _speedoDialSprite;
        public Sprite SpeedoArcSprite => _speedoArcSprite;
        public AudioClip ButtonClickClip => buttonClickClip;
        public float ButtonClickVolume => buttonClickVolume;

        /// <summary>
        /// Reproduce el sonido global de click de UI respetando MasterVolume y SfxVolume.
        /// </summary>
        public static void PlayClickSound(AudioClip overrideClip = null, CampusUiThemeAsset themeHint = null)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_lastClickPlayTime >= 0f &&
                Time.unscaledTime >= _lastClickPlayTime &&
                Time.unscaledTime - _lastClickPlayTime < 0.02f)
            {
                return;
            }

            CampusUiThemeAsset resolved = ResolveClickTheme(themeHint);
            AudioClip clip = overrideClip != null ? overrideClip : (resolved != null ? resolved.buttonClickClip : null);
            if (clip == null)
            {
                return;
            }

            if (_sharedClickAudioSource == null)
            {
                var host = new GameObject("UiClickAudioSource");
                DontDestroyOnLoad(host);
                _sharedClickAudioSource = host.AddComponent<AudioSource>();
                _sharedClickAudioSource.playOnAwake = false;
                _sharedClickAudioSource.loop = false;
                _sharedClickAudioSource.spatialBlend = 0f;
            }

            float baseVol = resolved != null ? resolved.buttonClickVolume : 0.55f;
            _lastClickPlayTime = Time.unscaledTime;
            _sharedClickAudioSource.PlayOneShot(clip, baseVol * CareerManager.ActiveSfxVolume);
        }

        /// <summary>
        /// Registra el sonido de click en todos los botones, toggles y desplegables de la escena actual.
        /// </summary>
        public static void AttachClickSound(Button btn, CampusUiThemeAsset themeHint = null)
        {
            if (!Application.isPlaying || btn == null || btn.GetComponent<Components.ThemedButton>() != null)
            {
                return;
            }

            RegisteredClickables.Add(btn);
            btn.onClick.AddListener(() => PlayClickSound(null, themeHint));
        }

        public static void RegisterSceneClickSounds(CampusUiThemeAsset themeHint = null)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null || btn.GetComponent<Components.ThemedButton>() != null)
                {
                    continue;
                }

                if (RegisteredClickables.Add(btn))
                {
                    btn.onClick.AddListener(() => PlayClickSound(null, themeHint));
                }
            }

            Toggle[] toggles = FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < toggles.Length; i++)
            {
                Toggle toggle = toggles[i];
                if (toggle != null && RegisteredClickables.Add(toggle))
                {
                    toggle.onValueChanged.AddListener(_ => PlayClickSound(null, themeHint));
                }
            }

            TMP_Dropdown[] dropdowns = FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < dropdowns.Length; i++)
            {
                TMP_Dropdown dd = dropdowns[i];
                if (dd != null && RegisteredClickables.Add(dd))
                {
                    dd.onValueChanged.AddListener(_ => PlayClickSound(null, themeHint));
                }
            }
        }

        private static CampusUiThemeAsset ResolveClickTheme(CampusUiThemeAsset hint)
        {
            if (hint != null && hint.buttonClickClip != null)
            {
                return hint;
            }

            if (_runtimeDefault != null && _runtimeDefault.buttonClickClip != null)
            {
                return _runtimeDefault;
            }

            CampusUiThemeAsset[] loaded = Resources.FindObjectsOfTypeAll<CampusUiThemeAsset>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].buttonClickClip != null)
                {
                    return loaded[i];
                }
            }

            return hint != null ? hint : Default;
        }

        public void SetSpeedometerSprites(Sprite speedoDialSprite, Sprite speedoArcSprite)
        {
            _speedoDialSprite = speedoDialSprite;
            _speedoArcSprite = speedoArcSprite;
        }

        public float HoverTransitionSeconds => Mathf.Max(0.01f, hoverTransitionSeconds);
        public float PressTransitionSeconds => Mathf.Max(0.01f, pressTransitionSeconds);
        public float ScreenTransitionSeconds => Mathf.Max(0.01f, screenTransitionSeconds);
        public float HoverScale => hoverScale;
        public float PressScale => pressScale;
        public AnimationCurve HoverCurve => hoverCurve ?? CreateDefaultEaseOutCurve();
        public AnimationCurve ScreenTransitionCurve => screenTransitionCurve ?? CreateDefaultEaseInOutCurve();
        public AnimationCurve GaugeNeedleCurve => gaugeNeedleCurve ?? CreateDefaultNeedleCurve();

        public TMP_FontAsset GetFont(TextRole role)
        {
            return role switch
            {
                TextRole.Title => headingBoldFont,
                TextRole.SectionHeader => headingBoldFont,
                TextRole.Label => headingSemiBoldFont,
                TextRole.Body => bodyRegularFont,
                TextRole.Data => bodyMediumFont,
                TextRole.Led => ledMatrixFont,
                _ => bodyRegularFont
            };
        }

        public float GetTextSize(TextRole role)
        {
            return role switch
            {
                TextRole.Title => TitleSize,
                TextRole.SectionHeader => SectionHeaderSize,
                TextRole.Label => LabelSize,
                TextRole.Body => BodySize,
                TextRole.Data => DataSize,
                TextRole.Led => LedSize,
                _ => BodySize
            };
        }

        public Color GetLabelColor(LabelTone tone)
        {
            return tone switch
            {
                LabelTone.OnDark => textOnDark,
                LabelTone.MutedOnDark => textMutedOnDark,
                LabelTone.OnPaper => inkDark,
                LabelTone.MutedOnPaper => inkMuted,
                LabelTone.Amber => signalAmber,
                LabelTone.Green => busGreenSoft,
                LabelTone.Alert => alertRed,
                LabelTone.DeepInk => ledHousingDark,
                _ => textOnDark
            };
        }

        public Color GetIconColor(IconTone tone)
        {
            return tone switch
            {
                IconTone.OnDark => textOnDark,
                IconTone.Muted => textMutedOnDark,
                IconTone.OnPaper => inkDark,
                IconTone.Green => busGreenSoft,
                IconTone.Amber => signalAmber,
                IconTone.Ochre => ochreAccent,
                IconTone.Alert => alertRed,
                _ => textOnDark
            };
        }

        public Color GetButtonBackgroundColor(ButtonRole role)
        {
            return role switch
            {
                ButtonRole.Primary => busGreen,
                ButtonRole.Secondary => new Color(surfaceElevated.r, surfaceElevated.g, surfaceElevated.b, 0.04f),
                ButtonRole.Danger => Color.clear,
                ButtonRole.Neutral => buttonNeutral,
                _ => buttonNeutral
            };
        }

        public Color GetButtonSecondaryHoverBackgroundColor()
        {
            return new Color(surfaceElevated.r, surfaceElevated.g, surfaceElevated.b, 0.30f);
        }

        public Color GetButtonSecondaryPressedBackgroundColor()
        {
            return new Color(surfaceElevated.r, surfaceElevated.g, surfaceElevated.b, 0.48f);
        }

        public Color GetButtonBorderColor(ButtonRole role)
        {
            return role switch
            {
                ButtonRole.Secondary => borderGranite,
                ButtonRole.Neutral => new Color(borderGranite.r, borderGranite.g, borderGranite.b, 0.75f),
                _ => Color.clear
            };
        }

        public Color GetButtonForegroundColor(ButtonRole role)
        {
            return role switch
            {
                ButtonRole.Primary => textOnDark,
                ButtonRole.Secondary => textOnDark,
                ButtonRole.Danger => textOnDark,
                ButtonRole.Neutral => textOnDark,
                _ => textOnDark
            };
        }

        public Color GetButtonForegroundColor(ButtonRole role, bool isHoveredOrPressed, bool interactable = true)
        {
            if (!interactable)
            {
                return buttonDisabledForeground;
            }

            if (role == ButtonRole.Danger && isHoveredOrPressed)
            {
                return alertRed;
            }

            return GetButtonForegroundColor(role);
        }

        public Color GetStressZoneColor(StressThresholdZone zone)
        {
            return zone switch
            {
                StressThresholdZone.Yellow => StressZoneYellow,
                StressThresholdZone.Red => StressZoneRed,
                _ => StressZoneGreen
            };
        }

        public void GetPanelStyle(PanelVariant variant, out Sprite skin, out Color fillColor, out Color borderColor)
        {
            switch (variant)
            {
                case PanelVariant.Card:
                    skin = cardSkin;
                    fillColor = surfaceElevated;
                    borderColor = borderGranite;
                    break;
                case PanelVariant.Paper:
                    skin = paperSkin;
                    fillColor = paperSurface;
                    borderColor = paperBorder;
                    break;
                case PanelVariant.LedHousing:
                    skin = ledHousingSkin;
                    fillColor = ledHousingDark;
                    borderColor = borderGranite;
                    break;
                case PanelVariant.Panel:
                default:
                    skin = panelSkin;
                    fillColor = surfaceBase;
                    borderColor = borderGranite;
                    break;
            }
        }

        public void ResetToDefaults()
        {
            surfaceBase = new Color32(0x1C, 0x1A, 0x18, 0xFF);
            surfaceElevated = new Color32(0x27, 0x24, 0x20, 0xFF);
            borderGranite = new Color32(0x46, 0x40, 0x38, 0xFF);
            paperSurface = new Color32(0xED, 0xE6, 0xD6, 0xFF);
            paperBorder = new Color32(0xC7, 0xBB, 0xA2, 0xFF);
            inkDark = new Color32(0x20, 0x1D, 0x19, 0xFF);
            inkMuted = new Color32(0x5F, 0x57, 0x4C, 0xFF);
            busGreen = new Color32(0x23, 0x6B, 0x43, 0xFF);
            busGreenSoft = new Color32(0x4E, 0x9A, 0x6E, 0xFF);
            signalAmber = new Color32(0xF5, 0xA6, 0x23, 0xFF);
            ledHousingDark = new Color32(0x12, 0x11, 0x0F, 0xFF);
            ochreAccent = new Color32(0xC8, 0x8A, 0x36, 0xFF);
            alertRed = new Color32(0xC9, 0x3B, 0x3B, 0xFF);
            textOnDark = new Color32(0xF4, 0xEF, 0xE6, 0xFF);
            textMutedOnDark = new Color32(0xB5, 0xAB, 0xA0, 0xFF);
            offDutyGrey = new Color32(0x6E, 0x67, 0x5F, 0xFF);

            buttonNeutral = new Color32(0x34, 0x2F, 0x2A, 0xFF);
            buttonSecondary = new Color32(0x8C, 0x5E, 0x1F, 0xFF);
            buttonDisabledBackground = new Color32(0x2A, 0x26, 0x22, 0xB8);
            buttonDisabledForeground = new Color32(0x7C, 0x74, 0x6B, 0xFF);
            progressTrackBackground = new Color32(0x16, 0x14, 0x12, 0xFF);
            modalOverlay = new Color(0.06f, 0.055f, 0.05f, 0.78f);
            modalHeaderOverlay = new Color(0f, 0f, 0f, 0.22f);

            calendarCurrentBackground = new Color32(0x21, 0x3D, 0x2E, 0xFF);
            calendarCurrentAccent = new Color32(0xF5, 0xA6, 0x23, 0xFF);
            calendarCompletedBackground = new Color32(0x1E, 0x2E, 0x25, 0xFF);
            calendarCompletedText = new Color32(0x4E, 0x9A, 0x6E, 0xFF);
            calendarFutureNormalBackground = new Color32(0x27, 0x24, 0x20, 0xFF);
            calendarFutureNormalText = new Color32(0xF4, 0xEF, 0xE6, 0xFF);
            calendarFutureAdverseBackground = new Color32(0x38, 0x21, 0x21, 0xFF);
            calendarFutureAdverseText = new Color32(0xC9, 0x3B, 0x3B, 0xFF);
            calendarWeekendBackground = new Color32(0x20, 0x1D, 0x1A, 0xFF);
            calendarWeekendText = new Color32(0x6E, 0x67, 0x5F, 0xFF);
            calendarLockedBackground = new Color32(0x1C, 0x1A, 0x18, 0xFF);
            calendarLockedText = new Color32(0x6E, 0x67, 0x5F, 0xFF);

            minTextSize = 18f;
            titleSize = 34f;
            sectionHeaderSize = 24f;
            labelSize = 20f;
            bodySize = 18f;
            dataSize = 22f;
            ledSize = 24f;

            panelPadding = 20f;
            cardPadding = 16f;
            sectionSpacing = 14f;
            elementSpacing = 10f;
            borderThickness = 2f;
            panelCornerRadius = 4f;
            buttonCornerRadius = 2f;
            hardShadowColor = new Color(0.03f, 0.025f, 0.02f, 0.80f);
            hardShadowOffset = new Vector2(4f, -4f);

            hoverTransitionSeconds = 0.10f;
            pressTransitionSeconds = 0.06f;
            screenTransitionSeconds = 0.22f;
            hoverScale = 1.03f;
            pressScale = 0.97f;
            hoverCurve = CreateDefaultEaseOutCurve();
            screenTransitionCurve = CreateDefaultEaseInOutCurve();
            gaugeNeedleCurve = CreateDefaultNeedleCurve();
        }

        private void Reset()
        {
            ResetToDefaults();
        }

        private void OnValidate()
        {
            minTextSize = Mathf.Max(18f, minTextSize);
            titleSize = Mathf.Max(minTextSize, titleSize);
            sectionHeaderSize = Mathf.Max(minTextSize, sectionHeaderSize);
            labelSize = Mathf.Max(minTextSize, labelSize);
            bodySize = Mathf.Max(minTextSize, bodySize);
            dataSize = Mathf.Max(minTextSize, dataSize);
            ledSize = Mathf.Max(minTextSize, ledSize);

            hoverTransitionSeconds = Mathf.Max(0.01f, hoverTransitionSeconds);
            pressTransitionSeconds = Mathf.Max(0.01f, pressTransitionSeconds);
            screenTransitionSeconds = Mathf.Max(0.01f, screenTransitionSeconds);

            if (hoverCurve == null || hoverCurve.length == 0)
            {
                hoverCurve = CreateDefaultEaseOutCurve();
            }

            if (screenTransitionCurve == null || screenTransitionCurve.length == 0)
            {
                screenTransitionCurve = CreateDefaultEaseInOutCurve();
            }

            if (gaugeNeedleCurve == null || gaugeNeedleCurve.length == 0)
            {
                gaugeNeedleCurve = CreateDefaultNeedleCurve();
            }
        }

        private static AnimationCurve CreateDefaultEaseOutCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2f),
                new Keyframe(1f, 1f, 0f, 0f));
        }

        private static AnimationCurve CreateDefaultEaseInOutCurve()
        {
            return AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        }

        private static AnimationCurve CreateDefaultNeedleCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.4f),
                new Keyframe(0.75f, 1.03f, 0.2f, 0.2f),
                new Keyframe(1f, 1f, -0.3f, 0f));
        }
    }
}
