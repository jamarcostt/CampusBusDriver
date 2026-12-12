using System;
using UnityEngine;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Progression;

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

        [Header("Audio")]
        [Tooltip("Sonido reproducido al abrir o cerrar puertas.")]
        [SerializeField] private AudioClip _doorClip;

        [Tooltip("Volumen base del sonido de puertas.")]
        [SerializeField] [Range(0f, 1f)] private float _doorVolume = 0.28f;

        [Tooltip("Sonido de golpe/cierre final instantes antes de terminar de cerrarse la puerta.")]
        [SerializeField] private AudioClip _doorCloseLatchClip;

        [Tooltip("Volumen base del sonido de cierre final de puerta (ajustado en dB respecto a _doorVolume).")]
        [SerializeField] [Range(0f, 1f)] private float _doorCloseLatchVolume = 0.42f;

        private Vector3 _frontDoorInitialPos;
        private Vector3 _rearDoorInitialPos;
        private bool _hasInitialPositions;
        private MaterialPropertyBlock _propBlock;
        private AudioSource _doorAudioSource;
        private AudioSource _doorLatchAudioSource;
        private bool _closeLatchPlayed;
        private float _audioStereoPan;
        private bool _useNonSpatialCoopAudio;
        private bool _isLanRemoteProximityAudio;
        private float _lanDoorMinDistance = 4f;
        private float _lanDoorMaxDistance = 35f;

        private bool _isOpening;
        private bool _isRemoteProxy;

        /// <summary>Indica si el controlador de puertas actua como proxy remoto.</summary>
        public bool IsRemoteProxy => _isRemoteProxy;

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

        /// <summary>Pan estéreo aplicado al audio de las puertas en cooperativo.</summary>
        public float AudioStereoPan => _audioStereoPan;

        /// <summary>Indica si el audio cooperativo se reproduce sin espacialización.</summary>
        public bool UseNonSpatialCoopAudio => _useNonSpatialCoopAudio;

        /// <summary>Indica si las puertas usan audio 3D de proximidad para un proxy remoto LAN.</summary>
        public bool IsLanRemoteProximityAudio => _isLanRemoteProximityAudio;

        /// <summary>
        /// Configura el audio cooperativo de puertas con pan estéreo y mezcla sin espacialización.
        /// </summary>
        public void ConfigureCoopAudio(float stereoPan, bool useNonSpatialCoopMix)
        {
            _isLanRemoteProximityAudio = false;
            _audioStereoPan = Mathf.Clamp(stereoPan, -1f, 1f);
            _useNonSpatialCoopAudio = useNonSpatialCoopMix;
            ApplyAudioSettings(_doorAudioSource);
            ApplyAudioSettings(_doorLatchAudioSource);
        }

        /// <summary>Configura el audio 3D de proximidad de las puertas del autobús remoto LAN.</summary>
        public void ConfigureLanRemoteProximityAudio(float minDistance = 4f, float maxDistance = 35f)
        {
            _isLanRemoteProximityAudio = true;
            _useNonSpatialCoopAudio = false;
            _audioStereoPan = 0f;
            _lanDoorMinDistance = Mathf.Max(0f, minDistance);
            _lanDoorMaxDistance = Mathf.Max(_lanDoorMinDistance, maxDistance);
            EnsureDoorAudioSources();
            ApplyAudioSettings(_doorAudioSource);
            ApplyAudioSettings(_doorLatchAudioSource);
        }

        private void ApplyAudioSettings(AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            if (_isLanRemoteProximityAudio)
            {
                source.panStereo = 0f;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = _lanDoorMinDistance;
                source.maxDistance = _lanDoorMaxDistance;
                return;
            }

            source.panStereo = _audioStereoPan;
            source.spatialBlend = _useNonSpatialCoopAudio ? 0f : 0.35f;
        }

        private void EnsureDoorAudioSources()
        {
            if (_doorAudioSource == null && _doorClip != null)
            {
                _doorAudioSource = gameObject.AddComponent<AudioSource>();
                _doorAudioSource.playOnAwake = false;
                _doorAudioSource.loop = false;
                ApplyAudioSettings(_doorAudioSource);
            }

            if (_doorLatchAudioSource == null && _doorCloseLatchClip != null)
            {
                _doorLatchAudioSource = gameObject.AddComponent<AudioSource>();
                _doorLatchAudioSource.playOnAwake = false;
                _doorLatchAudioSource.loop = false;
                ApplyAudioSettings(_doorLatchAudioSource);
            }
        }

        /// <summary>
        /// Enlaza el controlador del autobús sin alterar las suscripciones de entrada existentes.
        /// </summary>
        public void SetBusController(BusController controller)
        {
            _busController = controller;
        }

        /// <summary>
        /// Activa o desactiva el modo proxy remoto. En modo proxy se ignora la entrada local.
        /// </summary>
        public void SetRemoteProxyMode(bool isRemoteProxy)
        {
            _isRemoteProxy = isRemoteProxy;
        }

        /// <summary>
        /// Sincroniza el estado de apertura de puertas desde la red sin exigir que el autobus este detenido.
        /// Reproduce el clip de apertura o cierre solo si el estado cambia.
        /// </summary>
        public void SetRemoteDoorsOpen(bool open)
        {
            if (open)
            {
                if (AreDoorsOpen || (IsTransitioning && _isOpening))
                {
                    return;
                }

                OpenDoors();
                return;
            }

            if ((!AreDoorsOpen && !IsTransitioning) || (IsTransitioning && !_isOpening))
            {
                return;
            }

            CloseDoors();
        }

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
                if (!_closeLatchPlayed && DoorOpenRatio <= 0.18f)
                {
                    _closeLatchPlayed = true;
                    StopDoorAudio();
                    PlayDoorCloseLatchAudio();
                }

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
            if (_isRemoteProxy)
            {
                return;
            }

            if (IsTransitioning)
            {
                _isOpening = !_isOpening;
                if (!_isOpening)
                {
                    _closeLatchPlayed = false;
                }
                PlayDoorAudio(!_isOpening);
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
            PlayDoorAudio(false);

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
            _closeLatchPlayed = false;
            IsTransitioning = true;
            PlayDoorAudio(true);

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
            StopDoorAudio();
            if (!open && !_closeLatchPlayed)
            {
                _closeLatchPlayed = true;
                PlayDoorCloseLatchAudio();
            }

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

        private void PlayDoorAudio(bool isClosing)
        {
            if (!Application.isPlaying || _doorClip == null)
            {
                return;
            }

            if (_doorAudioSource == null)
            {
                EnsureDoorAudioSources();
            }

            if (_doorAudioSource == null)
            {
                return;
            }

            float targetWindow = isClosing && _doorCloseLatchClip != null
                ? Mathf.Max(0.1f, _doorTransitionDuration * 0.82f)
                : Mathf.Max(0.1f, _doorTransitionDuration);
            _doorAudioSource.pitch = Mathf.Clamp(_doorClip.length / targetWindow, 0.75f, 2.2f);
            _doorAudioSource.clip = _doorClip;
            _doorAudioSource.volume = _doorVolume * CareerManager.ActiveSfxVolume;
            _doorAudioSource.Play();
        }

        private void PlayDoorCloseLatchAudio()
        {
            if (!Application.isPlaying || _doorCloseLatchClip == null)
            {
                return;
            }

            if (_doorLatchAudioSource == null)
            {
                EnsureDoorAudioSources();
            }

            if (_doorLatchAudioSource == null)
            {
                return;
            }

            _doorLatchAudioSource.pitch = 1f;
            _doorLatchAudioSource.PlayOneShot(_doorCloseLatchClip, _doorCloseLatchVolume * CareerManager.ActiveSfxVolume);
        }

        private void StopDoorAudio()
        {
            if (_doorAudioSource != null && _doorAudioSource.isPlaying)
            {
                _doorAudioSource.Stop();
            }
        }
    }
}
