using CampusBusDriver.Runtime.Input;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI.Components
{
    /// <summary>
    /// Controla el selector de pestañas Teclado / Mando en la ayuda de controles,
    /// aplicando la estética de papel e icono/sombra dura del tema del campus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ControlsTabSwitcher : MonoBehaviour
    {
        private static readonly Color ActiveBackgroundColor = new Color(0x21 / 255f, 0x1F / 255f, 0x1C / 255f, 1f);
        private static readonly Color ActiveTextColor = Color.white;
        private static readonly Color ActiveShadowColor = new Color(0x0E / 255f, 0x0D / 255f, 0x0B / 255f, 1f);
        private static readonly Vector2 ActiveShadowDistance = new Vector2(4f, -4f);

        private static readonly Color InactiveBackgroundColor = new Color(0xDB / 255f, 0xD4 / 255f, 0xC5 / 255f, 1f);
        private static readonly Color InactiveOutlineColor = new Color(0xBE / 255f, 0xB5 / 255f, 0xA3 / 255f, 1f);
        private static readonly Vector2 InactiveOutlineDistance = new Vector2(2f, -2f);
        private static readonly Color InactiveTextColor = new Color(0x6E / 255f, 0x66 / 255f, 0x59 / 255f, 1f);

        [Header("Tab References")]
        [SerializeField] private Button _keyboardTabButton;
        [SerializeField] private Button _gamepadTabButton;
        [SerializeField] private GameObject _keyboardDiagramRoot;
        [SerializeField] private GameObject _gamepadDiagramRoot;
        [SerializeField] private CampusUiThemeAsset _theme;

        private sealed class TabButtonCache
        {
            public Button Button;
            public Image Background;
            public TMP_Text[] Labels;
            public Outline Outline;
            public Shadow HardShadow;
        }

        private bool _listenersBound;
        private TabButtonCache _keyboardCache;
        private TabButtonCache _gamepadCache;

        /// <summary>Indica si la pestaña de mando está activa actualmente.</summary>
        public bool IsGamepadTabActive { get; private set; }

        /// <summary>Botón correspondiente a la pestaña actualmente activa.</summary>
        public Button ActiveTabButton => IsGamepadTabActive ? _gamepadTabButton : _keyboardTabButton;

        private void Awake()
        {
            BindListeners();
            RebuildCaches();
        }

        private void OnEnable()
        {
            BindListeners();
            InputDeviceModeTracker.OnModeChanged += HandleInputDeviceModeChanged;
            RefreshAutoSelection();
        }

        private void OnDisable()
        {
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
        }

        private void OnDestroy()
        {
            InputDeviceModeTracker.OnModeChanged -= HandleInputDeviceModeChanged;
            UnbindListeners();
        }

        /// <summary>
        /// Configura las referencias de botones, diagramas y tema visual en tiempo de ejecución o scaffolding.
        /// </summary>
        public void Configure(
            Button keyboardTabButton,
            Button gamepadTabButton,
            GameObject keyboardDiagramRoot,
            GameObject gamepadDiagramRoot,
            CampusUiThemeAsset theme)
        {
            UnbindListeners();

            _keyboardTabButton = keyboardTabButton;
            _gamepadTabButton = gamepadTabButton;
            _keyboardDiagramRoot = keyboardDiagramRoot;
            _gamepadDiagramRoot = gamepadDiagramRoot;
            _theme = theme;

            BindListeners();
            RebuildCaches();
            RefreshAutoSelection();
        }

        /// <summary>Activa la pestaña de controles de teclado y actualiza estilos.</summary>
        public void SelectKeyboardTab()
        {
            IsGamepadTabActive = false;
            ApplyTabState();
        }

        /// <summary>Activa la pestaña de controles de mando y actualiza estilos.</summary>
        public void SelectGamepadTab()
        {
            IsGamepadTabActive = true;
            ApplyTabState();
        }

        /// <summary>Selecciona automáticamente mando si el modo activo es gamepad; en caso contrario, teclado.</summary>
        public void RefreshAutoSelection()
        {
            if (InputDeviceModeTracker.IsGamepadActive)
            {
                SelectGamepadTab();
            }
            else
            {
                SelectKeyboardTab();
            }
        }

        private void HandleInputDeviceModeChanged(InputDeviceMode mode)
        {
            RefreshAutoSelection();
        }

        private void BindListeners()
        {
            if (_listenersBound)
            {
                return;
            }

            if (_keyboardTabButton != null)
            {
                _keyboardTabButton.onClick.AddListener(SelectKeyboardTab);
            }

            if (_gamepadTabButton != null)
            {
                _gamepadTabButton.onClick.AddListener(SelectGamepadTab);
            }

            _listenersBound = true;
        }

        private void UnbindListeners()
        {
            if (!_listenersBound)
            {
                return;
            }

            if (_keyboardTabButton != null)
            {
                _keyboardTabButton.onClick.RemoveListener(SelectKeyboardTab);
            }

            if (_gamepadTabButton != null)
            {
                _gamepadTabButton.onClick.RemoveListener(SelectGamepadTab);
            }

            _listenersBound = false;
        }

        private void ApplyTabState()
        {
            if (_keyboardDiagramRoot != null)
            {
                _keyboardDiagramRoot.SetActive(!IsGamepadTabActive);
            }

            if (_gamepadDiagramRoot != null)
            {
                _gamepadDiagramRoot.SetActive(IsGamepadTabActive);
            }

            ApplyButtonStyle(_keyboardTabButton, ref _keyboardCache, isActive: !IsGamepadTabActive);
            ApplyButtonStyle(_gamepadTabButton, ref _gamepadCache, isActive: IsGamepadTabActive);
        }

        private void RebuildCaches()
        {
            _keyboardCache = BuildButtonCache(_keyboardTabButton);
            _gamepadCache = BuildButtonCache(_gamepadTabButton);
        }

        private static TabButtonCache BuildButtonCache(Button button)
        {
            if (button == null)
            {
                return null;
            }

            Outline outline = button.GetComponent<Outline>();
            if (outline == null)
            {
                outline = button.gameObject.AddComponent<Outline>();
            }

            Shadow hardShadow = FindHardShadow(button.gameObject);
            if (hardShadow == null)
            {
                hardShadow = button.gameObject.AddComponent<Shadow>();
            }

            return new TabButtonCache
            {
                Button = button,
                Background = button.targetGraphic as Image ?? button.GetComponent<Image>(),
                Labels = button.GetComponentsInChildren<TMP_Text>(true),
                Outline = outline,
                HardShadow = hardShadow
            };
        }

        private static void ApplyButtonStyle(Button button, ref TabButtonCache cache, bool isActive)
        {
            if (button == null)
            {
                return;
            }

            if (cache == null || cache.Button != button)
            {
                cache = BuildButtonCache(button);
            }

            if (cache.Background != null)
            {
                cache.Background.color = isActive ? ActiveBackgroundColor : InactiveBackgroundColor;
            }

            if (cache.Labels != null)
            {
                Color targetTextColor = isActive ? ActiveTextColor : InactiveTextColor;
                for (int i = 0; i < cache.Labels.Length; i++)
                {
                    if (cache.Labels[i] != null)
                    {
                        cache.Labels[i].color = targetTextColor;
                    }
                }
            }

            if (cache.Outline != null)
            {
                cache.Outline.effectColor = InactiveOutlineColor;
                cache.Outline.effectDistance = InactiveOutlineDistance;
                cache.Outline.enabled = !isActive;
            }

            if (cache.HardShadow != null)
            {
                cache.HardShadow.effectColor = ActiveShadowColor;
                cache.HardShadow.effectDistance = ActiveShadowDistance;
                cache.HardShadow.enabled = isActive;
            }
        }

        private static Shadow FindHardShadow(GameObject target)
        {
            Shadow[] shadows = target.GetComponents<Shadow>();
            for (int i = 0; i < shadows.Length; i++)
            {
                if (shadows[i] != null && !(shadows[i] is Outline))
                {
                    return shadows[i];
                }
            }

            return null;
        }
    }
}
