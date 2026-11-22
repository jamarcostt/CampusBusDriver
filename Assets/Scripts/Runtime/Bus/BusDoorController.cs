using System;
using UnityEngine;
using CampusBusDriver.Runtime.Input;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Controlador de apertura y cierre de puertas del autobús (JUG-02).
    /// Gestiona la transición animable de puertas, estados y notificación por eventos.
    /// </summary>
    [DisallowMultipleComponent]
    public class BusDoorController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Lector de entrada para capturar la orden de apertura de puertas.")]
        [SerializeField] private BusInputReader _inputReader;

        [Tooltip("Controlador del autobús asociado.")]
        [SerializeField] private BusController _busController;

        [Header("Door Configuration")]
        [Tooltip("Tiempo en segundos que tarda la puerta en abrirse o cerrarse por completo.")]
        [SerializeField] private float _doorTransitionDuration = 1.0f;

        [Header("Door Visuals")]
        [Tooltip("Panel de puerta delantera.")]
        [SerializeField] private Transform _frontDoorPanel;

        [Tooltip("Panel de puerta trasera.")]
        [SerializeField] private Transform _rearDoorPanel;

        [Tooltip("Desplazamiento local de los paneles al abrirse.")]
        [SerializeField] private Vector3 _doorSlideOffset = new Vector3(0f, 0f, 0.8f);

        [Tooltip("Renderer del indicador luminoso.")]
        [SerializeField] private Renderer _doorIndicatorRenderer;

        [SerializeField] private Color _openColor = Color.green;
        [SerializeField] private Color _closedColor = Color.red;

        private Vector3 _frontDoorInitialPos;
        private Vector3 _rearDoorInitialPos;
        private bool _hasInitialPositions;
        private MaterialPropertyBlock _propBlock;

        private bool _isOpening;

        /// <summary>Indica si las puertas se encuentran completamente abiertas.</summary>
        public bool AreDoorsOpen { get; private set; }

        /// <summary>Indica si las puertas están en proceso de apertura o cierre.</summary>
        public bool IsTransitioning { get; private set; }

        /// <summary>Progreso de apertura de la puerta en rango normalizado [0, 1] (0 = cerrada, 1 = abierta).</summary>
        public float DoorOpenRatio { get; private set; }

        /// <summary>Duración de la transición en segundos.</summary>
        public float DoorTransitionDuration
        {
            get => _doorTransitionDuration;
            set => _doorTransitionDuration = Mathf.Max(0f, value);
        }

        public BusController BusController => _busController;
        public BusInputReader InputReader => _inputReader;

        /// <summary>Evento emitido cuando el estado final de las puertas cambia (true = abierta, false = cerrada).</summary>
        public event Action<bool> OnDoorsStateChanged;

        /// <summary>Evento emitido al completarse la apertura total de las puertas.</summary>
        public event Action OnDoorsOpened;

        /// <summary>Evento emitido al completarse el cierre total de las puertas.</summary>
        public event Action OnDoorsClosed;

        private void Awake()
        {
            EnsureVisualsInitialized();

            if (_inputReader == null)
            {
                _inputReader = GetComponent<BusInputReader>();
                if (_inputReader == null)
                {
                    _inputReader = FindAnyObjectByType<BusInputReader>();
                }
            }

            if (_busController == null)
            {
                _busController = GetComponent<BusController>();
                if (_busController == null)
                {
                    _busController = FindAnyObjectByType<BusController>();
                }
            }
        }

        private void OnEnable()
        {
            if (_inputReader != null)
            {
                _inputReader.OnToggleDoorsTriggered += ToggleDoors;
            }
        }

        private void OnDisable()
        {
            if (_inputReader != null)
            {
                _inputReader.OnToggleDoorsTriggered -= ToggleDoors;
            }
        }

        private void Update()
        {
            if (!IsTransitioning)
            {
                return;
            }

            if (_doorTransitionDuration <= 0f)
            {
                CompleteTransition(_isOpening);
                return;
            }

            float step = Time.deltaTime / _doorTransitionDuration;
            if (_isOpening)
            {
                DoorOpenRatio = Mathf.Clamp01(DoorOpenRatio + step);
                UpdateVisuals();
                if (DoorOpenRatio >= 1.0f)
                {
                    CompleteTransition(true);
                }
            }
            else
            {
                DoorOpenRatio = Mathf.Clamp01(DoorOpenRatio - step);
                UpdateVisuals();
                if (DoorOpenRatio <= 0.0f)
                {
                    CompleteTransition(false);
                }
            }
        }

        /// <summary>
        /// Alterna el estado de las puertas. Si están en transición, invierte la dirección.
        /// </summary>
        public void ToggleDoors()
        {
            if (IsTransitioning)
            {
                _isOpening = !_isOpening;
            }
            else if (AreDoorsOpen)
            {
                CloseDoors();
            }
            else
            {
                OpenDoors();
            }
        }

        /// <summary>
        /// Inicia el proceso de apertura de puertas.
        /// </summary>
        public void OpenDoors()
        {
            if (AreDoorsOpen && !IsTransitioning)
            {
                return;
            }

            if (IsTransitioning && _isOpening)
            {
                return;
            }

            _isOpening = true;
            IsTransitioning = true;

            if (_doorTransitionDuration <= 0f)
            {
                CompleteTransition(true);
            }
        }

        /// <summary>
        /// Inicia el proceso de cierre de puertas.
        /// </summary>
        public void CloseDoors()
        {
            if (!AreDoorsOpen && !IsTransitioning)
            {
                return;
            }

            if (IsTransitioning && !_isOpening)
            {
                return;
            }

            _isOpening = false;
            IsTransitioning = true;

            if (_doorTransitionDuration <= 0f)
            {
                CompleteTransition(false);
            }
        }

        private void CompleteTransition(bool open)
        {
            IsTransitioning = false;
            AreDoorsOpen = open;
            DoorOpenRatio = open ? 1.0f : 0.0f;
            UpdateVisuals();

            OnDoorsStateChanged?.Invoke(AreDoorsOpen);

            if (open)
            {
                OnDoorsOpened?.Invoke();
            }
            else
            {
                OnDoorsClosed?.Invoke();
            }
        }

        /// <summary>
        /// Configura y enlaza los elementos visuales de las puertas e indicador luminoso.
        /// </summary>
        public void ConfigureVisuals(Transform frontDoor, Transform rearDoor, Vector3 slideOffset, Renderer indicatorRenderer)
        {
            _frontDoorPanel = frontDoor;
            _rearDoorPanel = rearDoor;
            _doorSlideOffset = slideOffset;
            _doorIndicatorRenderer = indicatorRenderer;
            _hasInitialPositions = false;
            EnsureVisualsInitialized();
            UpdateVisuals();
        }

        private void EnsureVisualsInitialized()
        {
            if (!_hasInitialPositions)
            {
                if (_frontDoorPanel != null) _frontDoorInitialPos = _frontDoorPanel.localPosition;
                if (_rearDoorPanel != null) _rearDoorInitialPos = _rearDoorPanel.localPosition;
                _hasInitialPositions = true;
            }
        }

        private void UpdateVisuals()
        {
            EnsureVisualsInitialized();

            if (_frontDoorPanel != null)
            {
                _frontDoorPanel.localPosition = _frontDoorInitialPos + (_doorSlideOffset * DoorOpenRatio);
            }

            if (_rearDoorPanel != null)
            {
                _rearDoorPanel.localPosition = _rearDoorInitialPos + (_doorSlideOffset * DoorOpenRatio);
            }

            if (_doorIndicatorRenderer != null)
            {
                Color targetColor = Color.Lerp(_closedColor, _openColor, DoorOpenRatio);
                if (_propBlock == null)
                {
                    _propBlock = new MaterialPropertyBlock();
                }
                _doorIndicatorRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor("_BaseColor", targetColor);
                _propBlock.SetColor("_Color", targetColor);
                _doorIndicatorRenderer.SetPropertyBlock(_propBlock);
            }
        }

        /// <summary>
        /// Configura el lector de entrada en tiempo de ejecución de manera segura.
        /// </summary>
        public void SetInputReader(BusInputReader inputReader)
        {
            if (_inputReader != null && enabled)
            {
                _inputReader.OnToggleDoorsTriggered -= ToggleDoors;
            }

            _inputReader = inputReader;

            if (_inputReader != null && enabled)
            {
                _inputReader.OnToggleDoorsTriggered += ToggleDoors;
            }
        }
    }
}
