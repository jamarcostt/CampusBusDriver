using UnityEngine;
using UnityEngine.InputSystem;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Progression;
using CampusBusDriver.Runtime.Bus;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador de exhibición 3D del autobús en el garaje del menú principal (INT-05, ECO-12).
    /// Rota suavemente la plataforma de exhibición en Play Mode y sincroniza en vivo las pinturas y accesorios equipados.
    /// </summary>
    [DisallowMultipleComponent]
    public class GarageBusShowcaseController : MonoBehaviour
    {
        [Header("Showcase References")]
        [Tooltip("Visualizador de cosméticos del autobús de exhibición. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusCosmeticsVisualizer _cosmeticsVisualizer;

        [Tooltip("Transform raíz de la plataforma o vehículo que rota en el garaje.")]
        [SerializeField] private Transform _showcaseRoot;

        [Header("Rotation")]
        [Tooltip("Velocidad angular de exhibición en grados por segundo durante Play Mode.")]
        [SerializeField] private float _rotateSpeedDegreesPerSecond = 18f;

        [Tooltip("Si está activo, el autobús gira suavemente mientras es visible en Play Mode.")]
        [SerializeField] private bool _rotateInPlayMode = true;

        [Tooltip("Rapidez con la que la inercia tras soltar el arrastre converge a la velocidad automática por defecto.")]
        [SerializeField] private float _autoRotateBlendSpeed = 4.5f;

        private static readonly CosmeticItemDefinition DefaultFallbackPaint =
            CosmeticCatalog.CreateDefault().GetDefaultEquipped(CosmeticCategory.BusPaint);

        private CareerState _boundCareer;
        private IPlayerCosmeticLoadout _boundLoadout;
        private bool _isManualDragActive;
        private float _currentAutoRotateSpeed;

        /// <summary>Visualizador de cosméticos enlazado al autobús de exhibición.</summary>
        public BusCosmeticsVisualizer CosmeticsVisualizer => _cosmeticsVisualizer;

        /// <summary>Transform raíz que rota durante la exhibición.</summary>
        public Transform ShowcaseRoot => _showcaseRoot;

        /// <summary>Velocidad de rotación en grados por segundo.</summary>
        public float RotateSpeedDegreesPerSecond
        {
            get => _rotateSpeedDegreesPerSecond;
            set => _rotateSpeedDegreesPerSecond = value;
        }

        /// <summary>Indica si la rotación automática en Play Mode está habilitada.</summary>
        public bool RotateInPlayMode
        {
            get => _rotateInPlayMode;
            set => _rotateInPlayMode = value;
        }

        /// <summary>Carrera actualmente enlazada a la vista 3D.</summary>
        public CareerState BoundCareer => _boundCareer;

        /// <summary>Equipamiento cosmético actualmente enlazado a la vista 3D.</summary>
        public IPlayerCosmeticLoadout BoundLoadout => _boundLoadout;

        private void Awake()
        {
            _currentAutoRotateSpeed = _rotateSpeedDegreesPerSecond;
            ResolveReferences();
        }

        private void Start()
        {
            RefreshVisuals();
        }

        private void Update()
        {
            if (!Application.isPlaying || _isManualDragActive || _showcaseRoot == null)
            {
                return;
            }

            if (!_showcaseRoot.gameObject.activeInHierarchy)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (Gamepad.current != null)
            {
                float stickX = Gamepad.current.rightStick.x.ReadValue();
                if (Mathf.Abs(stickX) > 0.18f)
                {
                    _currentAutoRotateSpeed = Mathf.Lerp(
                        _currentAutoRotateSpeed,
                        0f,
                        1f - Mathf.Exp(-_autoRotateBlendSpeed * dt));
                    _showcaseRoot.Rotate(Vector3.up, 90f * stickX * dt, Space.Self);
                    return;
                }
            }

            if (!_rotateInPlayMode)
            {
                return;
            }

            _currentAutoRotateSpeed = Mathf.Lerp(
                _currentAutoRotateSpeed,
                _rotateSpeedDegreesPerSecond,
                1f - Mathf.Exp(-_autoRotateBlendSpeed * dt));

            if (Mathf.Abs(_currentAutoRotateSpeed) <= 0.001f)
            {
                return;
            }

            _showcaseRoot.Rotate(Vector3.up, _currentAutoRotateSpeed * dt, Space.Self);
        }

        private void OnDestroy()
        {
            UnbindAll();
        }

        /// <summary>
        /// Configura manualmente las referencias visuales y velocidad de giro (útil en builders o tests).
        /// </summary>
        public void Configure(
            BusCosmeticsVisualizer cosmeticsVisualizer,
            Transform showcaseRoot = null,
            float rotateSpeedDegreesPerSecond = 18f)
        {
            _cosmeticsVisualizer = cosmeticsVisualizer;
            _showcaseRoot = showcaseRoot != null ? showcaseRoot : transform;
            _rotateSpeedDegreesPerSecond = rotateSpeedDegreesPerSecond;
            ResolveReferences();
            RefreshVisuals();
        }

        /// <summary>
        /// Notifica si el usuario está arrastrando manualmente la vista del autobús para pausar la rotación automática.
        /// </summary>
        public void SetManualDragActive(bool isDragging)
        {
            _isManualDragActive = isDragging;
            if (isDragging)
            {
                _currentAutoRotateSpeed = 0f;
            }
        }

        /// <summary>
        /// Finaliza el arrastre manual transfiriendo la velocidad de inercia actual para converger sin pausas hacia el giro por defecto.
        /// </summary>
        public void ReleaseManualDragWithInertia(float releaseVelocityDegPerSec)
        {
            _isManualDragActive = false;
            _currentAutoRotateSpeed = releaseVelocityDegPerSec;
        }

        /// <summary>
        /// Aplica un giro manual inmediato sobre la plataforma de exhibición.
        /// </summary>
        public void RotateManual(float deltaDegreesYaw)
        {
            if (_showcaseRoot == null)
            {
                return;
            }

            _showcaseRoot.Rotate(Vector3.up, deltaDegreesYaw, Space.Self);
        }

        /// <summary>
        /// Enlaza una carrera activa y suscribe los cambios reactivos para refrescar la vista 3D en vivo.
        /// </summary>
        public void BindCareer(CareerState career)
        {
            UnbindAll();
            ResolveReferences();

            _boundCareer = career;
            if (_boundCareer != null)
            {
                _boundCareer.CareerUpdated += HandleCareerUpdated;
                _boundLoadout = _boundCareer.Economy != null ? _boundCareer.Economy.Cosmetics : null;
                if (_boundLoadout != null)
                {
                    _boundLoadout.LoadoutChanged += HandleLoadoutChanged;
                }
            }

            RefreshVisuals();
        }

        /// <summary>
        /// Enlaza directamente un equipamiento cosmético para actualizar el autobús al cambiar pintura o accesorio.
        /// </summary>
        public void BindLoadout(IPlayerCosmeticLoadout loadout)
        {
            UnbindAll();
            ResolveReferences();

            _boundLoadout = loadout;
            if (_boundLoadout != null)
            {
                _boundLoadout.LoadoutChanged += HandleLoadoutChanged;
            }

            RefreshVisuals();
        }

        /// <summary>
        /// Fuerza la sincronización visual inmediata sobre <see cref="BusCosmeticsVisualizer"/>.
        /// </summary>
        public void RefreshVisuals()
        {
            ResolveReferences();
            if (_cosmeticsVisualizer == null)
            {
                return;
            }

            IPlayerCosmeticLoadout loadout = _boundLoadout ?? _boundCareer?.Economy?.Cosmetics;
            if (loadout == null)
            {
                _cosmeticsVisualizer.ApplyCosmetics(DefaultFallbackPaint, null);
                return;
            }

            _cosmeticsVisualizer.ApplyLoadout(loadout);
        }

        private void ResolveReferences()
        {
            if (_showcaseRoot == null)
            {
                _showcaseRoot = transform;
            }

            if (_cosmeticsVisualizer == null)
            {
                _cosmeticsVisualizer = GetComponentInChildren<BusCosmeticsVisualizer>(includeInactive: true);
                if (_cosmeticsVisualizer == null)
                {
                    _cosmeticsVisualizer = FindAnyObjectByType<BusCosmeticsVisualizer>();
                }
            }
        }

        private void UnbindAll()
        {
            if (_boundCareer != null)
            {
                _boundCareer.CareerUpdated -= HandleCareerUpdated;
                _boundCareer = null;
            }

            if (_boundLoadout != null)
            {
                _boundLoadout.LoadoutChanged -= HandleLoadoutChanged;
                _boundLoadout = null;
            }
        }

        private void HandleCareerUpdated(CareerSnapshot _)
        {
            RefreshVisuals();
        }

        private void HandleLoadoutChanged(CosmeticLoadoutSnapshot _)
        {
            RefreshVisuals();
        }
    }
}
