using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Runtime.Bus;

namespace CampusBusDriver.Runtime.Stops
{
    /// <summary>
    /// Trigger delimitador de zona de parada de autobús (JUG-08, JUG-17..21).
    /// Detecta la entrada, permanencia y salida del autobús, evaluando la cercanía a la acera.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public class StopZoneTrigger : MonoBehaviour
    {
        [Header("Stop Information")]
        [Tooltip("Índice secuencial de la parada en la línea (0..N-1).")]
        [SerializeField] private int _stopIndex;

        [Tooltip("Identificador formal de la parada (ej. 'LC-01').")]
        [SerializeField] private string _stopId = "LC-01";

        [Tooltip("Nombre legible de la parada (ej. 'Cánovas').")]
        [SerializeField] private string _stopName = "Cánovas";

        [Header("Curb Reference & Alignment")]
        [Tooltip("Transform de referencia física de la acera para evaluar distancia.")]
        [SerializeField] private Transform _curbMarker;

        [Tooltip("Collider de referencia de la acera (BoxCollider de 18m). Si es nulo se resuelve automáticamente desde _curbMarker.")]
        [SerializeField] private Collider _curbCollider;

        [Tooltip("Tolerancia máxima en metros a la acera en el plano horizontal (XZ).")]
        [SerializeField] private float _curbTolerance = 2.0f;

        [Tooltip("Ancho estándar del autobús en metros para proyectar la distancia desde el lateral derecho.")]
        [SerializeField] private float _busWidth = 2.5f;

        [Header("Exit Debounce & Grace Margin")]
        [Tooltip("Margen de tiempo de gracia en segundos antes de confirmar la salida definitiva de la parada.")]
        [SerializeField] private float _exitGraceSeconds = 2.0f;

        [Tooltip("Velocidad de salida en km/h por encima de la cual se considera partida definitiva inmediata.")]
        [SerializeField] private float _immediateExitSpeedKmh = 15.0f;

        private BoxCollider _boxCollider;
        private BusController _currentBus;
        private readonly HashSet<Collider> _occupyingColliders = new HashSet<Collider>();
        private bool _isExitPending;
        private float _exitGraceTimer;

        /// <summary>Índice secuencial de la parada en la línea.</summary>
        public int StopIndex => _stopIndex;

        /// <summary>Identificador formal de la parada.</summary>
        public string StopId => _stopId;

        /// <summary>Nombre legible de la parada.</summary>
        public string StopName => _stopName;

        /// <summary>Transform del marcador de la acera.</summary>
        public Transform CurbMarker => _curbMarker;

        /// <summary>Collider del bordillo/acera utilizado para cálculo de distancia por superficie.</summary>
        public Collider CurbCollider => _curbCollider;

        /// <summary>Tolerancia de distancia a la acera en metros.</summary>
        public float CurbTolerance
        {
            get => _curbTolerance;
            set => _curbTolerance = Mathf.Max(0f, value);
        }

        /// <summary>Ancho estándar del autobús en metros.</summary>
        public float BusWidth
        {
            get => _busWidth;
            set => _busWidth = Mathf.Max(0.5f, value);
        }

        /// <summary>Margen de tiempo de gracia en segundos antes de confirmar la salida.</summary>
        public float ExitGraceSeconds
        {
            get => _exitGraceSeconds;
            set => _exitGraceSeconds = Mathf.Max(0f, value);
        }

        /// <summary>Umbral de velocidad en km/h por encima del cual la salida se confirma de inmediato.</summary>
        public float ImmediateExitSpeedKmh
        {
            get => _immediateExitSpeedKmh;
            set => _immediateExitSpeedKmh = Mathf.Max(0f, value);
        }

        /// <summary>Indica si el trigger se encuentra en periodo de gracia de salida (histéresis).</summary>
        public bool IsExitPending => _isExitPending;

        /// <summary>Tiempo restante de gracia de salida en segundos.</summary>
        public float ExitGraceTimer => _exitGraceTimer;

        /// <summary>Indica si el autobús se encuentra dentro del volumen del trigger o en margen de gracia activo.</summary>
        public bool IsBusInside { get; private set; }

        /// <summary>Referencia al controlador del autobús actualmente dentro de la zona.</summary>
        public BusController CurrentBus => _currentBus;

        /// <summary>Se dispara cuando el autobús entra en la zona de parada.</summary>
        public event Action<StopZoneTrigger, BusController> OnBusEntered;

        /// <summary>Se dispara cuando el autobús sale de la zona de parada.</summary>
        public event Action<StopZoneTrigger, BusController> OnBusExited;

        /// <summary>Se dispara mientras el autobús permanece en la zona, indicando si cumple la tolerancia a la acera.</summary>
        public event Action<StopZoneTrigger, BusController, bool> OnBusStay;

        private void Awake()
        {
            _boxCollider = GetComponent<BoxCollider>();
            if (_boxCollider != null)
            {
                _boxCollider.isTrigger = true;
            }

            ResolveCurbCollider();
        }

        private void ResolveCurbCollider()
        {
            if (_curbCollider == null && _curbMarker != null)
            {
                _curbCollider = _curbMarker.GetComponent<Collider>();
            }
        }

        private void OnDisable()
        {
            _isExitPending = false;
            _exitGraceTimer = 0f;
            _occupyingColliders.Clear();
            if (IsBusInside)
            {
                IsBusInside = false;
                BusController exited = _currentBus;
                _currentBus = null;
                OnBusExited?.Invoke(this, exited);
            }
        }

        private void Update()
        {
            if (_isExitPending)
            {
                UpdateExitGrace(Time.deltaTime);
            }
        }

        /// <summary>
        /// Avanza el temporizador de gracia de salida.
        /// Si el autobús acelera alejándose a velocidad de partida (> 15 km/h) o expira el tiempo,
        /// se confirma formalmente la salida de la parada.
        /// </summary>
        public void UpdateExitGrace(float deltaTime)
        {
            if (!_isExitPending)
            {
                return;
            }

            if (_currentBus != null && _currentBus.CurrentSpeedKmh > _immediateExitSpeedKmh)
            {
                ConfirmExit();
                return;
            }

            _exitGraceTimer -= deltaTime;
            if (_exitGraceTimer <= 0f)
            {
                ConfirmExit();
            }
        }

        /// <summary>
        /// Cancela el temporizador de gracia de salida manteniendo la visita activa.
        /// </summary>
        public void CancelExitGrace()
        {
            _isExitPending = false;
            _exitGraceTimer = 0f;
        }

        /// <summary>
        /// Confirma formalmente la salida del autobús de la parada tras agotar el margen de gracia.
        /// </summary>
        public void ConfirmExit()
        {
            _isExitPending = false;
            _exitGraceTimer = 0f;

            if (IsBusInside)
            {
                IsBusInside = false;
                BusController exited = _currentBus;
                _currentBus = null;
                OnBusExited?.Invoke(this, exited);
            }
        }

        /// <summary>
        /// Configura los parámetros de la parada en tiempo de ejecución o desde tests/scaffolding.
        /// </summary>
        public void Configure(
            int stopIndex,
            string stopId,
            string stopName,
            Transform curbMarker = null,
            float curbTolerance = 2.0f,
            Collider curbCollider = null,
            float busWidth = 2.5f,
            float exitGraceSeconds = 2.0f,
            float immediateExitSpeedKmh = 15.0f)
        {
            _stopIndex = stopIndex;
            _stopId = stopId;
            _stopName = stopName;
            _curbMarker = curbMarker;
            _curbTolerance = Mathf.Max(0f, curbTolerance);
            _curbCollider = curbCollider != null ? curbCollider : (curbMarker != null ? curbMarker.GetComponent<Collider>() : null);
            _busWidth = Mathf.Max(0.5f, busWidth);
            _exitGraceSeconds = Mathf.Max(0f, exitGraceSeconds);
            _immediateExitSpeedKmh = Mathf.Max(0f, immediateExitSpeedKmh);
        }

        /// <summary>
        /// Evalúa si la posición dada se encuentra dentro del margen de tolerancia a la acera (plano XZ).
        /// Si la acera cuenta con Collider (BoxCollider de 18m), calcula la distancia real hacia la superficie/borde
        /// más cercano mediante ClosestPoint, ignorando la coordenada a lo largo de la parada.
        /// </summary>
        public bool EvaluateNearCurb(Vector3 position)
        {
            if (_curbMarker == null && _curbCollider == null)
            {
                return true;
            }

            ResolveCurbCollider();

            Vector2 flatPosition = new Vector2(position.x, position.z);

            if (_curbCollider != null)
            {
                Vector3 closestOnCurb = _curbCollider.ClosestPoint(position);
                Vector2 flatClosest = new Vector2(closestOnCurb.x, closestOnCurb.z);
                return Vector2.Distance(flatPosition, flatClosest) <= _curbTolerance;
            }

            // Fallback euclidiano si no hay collider presente
            Vector2 flatCurb = new Vector2(_curbMarker.position.x, _curbMarker.position.z);
            return Vector2.Distance(flatPosition, flatCurb) <= _curbTolerance;
        }

        /// <summary>
        /// Evalúa si el autobús se encuentra dentro del margen de tolerancia a la acera,
        /// midiendo la distancia desde el lateral derecho del vehículo (donde abren las puertas de embarque).
        /// </summary>
        public bool EvaluateNearCurb(Transform busTransform)
        {
            if (busTransform == null)
            {
                return EvaluateNearCurb(transform.position);
            }

            // Lateral derecho del autobús: posición central + vector right * semiancho
            Vector3 rightEdgePosition = busTransform.position + busTransform.right * (_busWidth * 0.5f);
            return EvaluateNearCurb(rightEdgePosition);
        }

        /// <summary>
        /// Evalúa si el autobús se encuentra dentro del margen de tolerancia a la acera desde su lateral derecho.
        /// </summary>
        public bool EvaluateNearCurb(BusController bus)
        {
            return EvaluateNearCurb(bus != null ? bus.transform : null);
        }

        private void OnTriggerEnter(Collider other)
        {
            BusController bus = other.GetComponent<BusController>() ?? other.GetComponentInParent<BusController>();
            if (bus == null)
            {
                return;
            }

            _occupyingColliders.Add(other);

            // Si había una salida en periodo de gracia pendiente, se cancela: el autobús sigue en la parada
            if (_isExitPending)
            {
                _isExitPending = false;
                _exitGraceTimer = 0f;
            }

            if (!IsBusInside)
            {
                _currentBus = bus;
                IsBusInside = true;
                OnBusEntered?.Invoke(this, bus);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (_currentBus == null)
            {
                return;
            }

            bool isFromBus = other.transform == _currentBus.transform || other.transform.IsChildOf(_currentBus.transform);
            if (isFromBus)
            {
                // Si el autobús está activo dentro del trigger, aseguramos que la gracia de salida esté inactiva
                if (_isExitPending)
                {
                    _isExitPending = false;
                    _exitGraceTimer = 0f;
                }

                bool nearCurb = EvaluateNearCurb(_currentBus.transform);
                OnBusStay?.Invoke(this, _currentBus, nearCurb);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (_occupyingColliders.Remove(other))
            {
                _occupyingColliders.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
                if (_occupyingColliders.Count == 0 && IsBusInside)
                {
                    // Si el autobús ya acelera alejándose a velocidad de partida (> 15 km/h) o la gracia es 0, salimos de inmediato
                    bool isSpeedingAway = _currentBus != null && _currentBus.CurrentSpeedKmh > _immediateExitSpeedKmh;
                    if (_exitGraceSeconds <= 0.001f || isSpeedingAway)
                    {
                        ConfirmExit();
                    }
                    else
                    {
                        // Inicia periodo de gracia (histéresis de salida) para absorber correcciones de maniobra
                        _isExitPending = true;
                        _exitGraceTimer = _exitGraceSeconds;
                    }
                }
            }
        }

        /// <summary>
        /// Permite simular la entrada del autobús directamente (útil en tests EditMode).
        /// </summary>
        public void SimulateEnter(BusController bus)
        {
            _isExitPending = false;
            _exitGraceTimer = 0f;
            _currentBus = bus;
            IsBusInside = true;
            OnBusEntered?.Invoke(this, bus);
        }

        /// <summary>
        /// Permite simular la permanencia del autobús con un estado de cercanía a la acera.
        /// </summary>
        public void SimulateStay(BusController bus, bool nearCurb)
        {
            OnBusStay?.Invoke(this, bus, nearCurb);
        }

        /// <summary>
        /// Permite simular la pérdida de contacto con los colliders iniciando el periodo de gracia.
        /// </summary>
        public void SimulateStartExitGrace(BusController bus)
        {
            _occupyingColliders.Clear();
            if (IsBusInside)
            {
                if (bus != null && bus.CurrentSpeedKmh > _immediateExitSpeedKmh)
                {
                    ConfirmExit();
                }
                else
                {
                    _isExitPending = true;
                    _exitGraceTimer = _exitGraceSeconds;
                }
            }
        }

        /// <summary>
        /// Permite simular la salida inmediata y definitiva del autobús (útil en tests EditMode).
        /// </summary>
        public void SimulateExit(BusController bus)
        {
            ConfirmExit();
        }
    }
}
