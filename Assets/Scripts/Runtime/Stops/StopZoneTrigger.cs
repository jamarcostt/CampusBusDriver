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

        /// <summary>Estado de ocupacion independiente por autobus.</summary>
        private sealed class BusOccupancyEntry
        {
            public BusController Bus;
            public int OccupyingColliders;
            public bool IsExitPending;
            public float ExitGraceTimer;
        }

        private BoxCollider _boxCollider;
        private readonly List<BusOccupancyEntry> _entries = new List<BusOccupancyEntry>();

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

        /// <summary>Indica si algun autobus se encuentra en periodo de gracia de salida (histeresis).</summary>
        public bool IsExitPending
        {
            get
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (_entries[i].IsExitPending)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Tiempo restante de gracia de salida del primer autobus pendiente, en segundos.</summary>
        public float ExitGraceTimer
        {
            get
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (_entries[i].IsExitPending)
                    {
                        return _entries[i].ExitGraceTimer;
                    }
                }

                return 0f;
            }
        }

        /// <summary>Indica si algun autobus se encuentra dentro del volumen del trigger.</summary>
        public bool IsBusInside => _entries.Count > 0;

        /// <summary>Numero de autobuses actualmente dentro del trigger.</summary>
        public int ActiveBusCount => _entries.Count;

        /// <summary>Primer controlador de autobus actualmente dentro de la zona.</summary>
        public BusController CurrentBus => _entries.Count > 0 ? _entries[0].Bus : null;

        /// <summary>Indica si el autobus indicado se encuentra actualmente dentro de la zona.</summary>
        public bool IsBusCurrentlyInside(BusController bus) => FindEntry(bus) != null;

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
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                BusOccupancyEntry entry = _entries[i];
                _entries.RemoveAt(i);
                entry.IsExitPending = false;
                entry.ExitGraceTimer = 0f;
                OnBusExited?.Invoke(this, entry.Bus);
            }
        }

        private void Update()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].IsExitPending)
                {
                    UpdateExitGrace(Time.deltaTime);
                    return;
                }
            }
        }

        /// <summary>
        /// Avanza los temporizadores de gracia de salida de todos los autobuses pendientes.
        /// Si un autobus acelera alejandose a velocidad de partida (> 15 km/h) o expira su tiempo,
        /// se confirma formalmente su salida de la parada.
        /// </summary>
        public void UpdateExitGrace(float deltaTime)
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                BusOccupancyEntry entry = _entries[i];
                if (!entry.IsExitPending)
                {
                    continue;
                }

                if (entry.Bus != null && entry.Bus.CurrentSpeedKmh > _immediateExitSpeedKmh)
                {
                    ConfirmExitFor(entry);
                    continue;
                }

                entry.ExitGraceTimer -= deltaTime;
                if (entry.ExitGraceTimer <= 0f)
                {
                    ConfirmExitFor(entry);
                }
            }
        }

        /// <summary>
        /// Cancela todos los temporizadores de gracia de salida manteniendo las visitas activas.
        /// </summary>
        public void CancelExitGrace()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                _entries[i].IsExitPending = false;
                _entries[i].ExitGraceTimer = 0f;
            }
        }

        /// <summary>
        /// Confirma formalmente la salida de todos los autobuses de la parada tras agotar el margen de gracia.
        /// </summary>
        public void ConfirmExit()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                ConfirmExitFor(_entries[i]);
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

        private BusOccupancyEntry FindEntry(BusController bus)
        {
            if (bus == null)
            {
                return null;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                if (ReferenceEquals(_entries[i].Bus, bus))
                {
                    return _entries[i];
                }
            }

            return null;
        }

        private BusOccupancyEntry GetOrCreateEntry(BusController bus)
        {
            BusOccupancyEntry entry = FindEntry(bus);
            if (entry == null)
            {
                entry = new BusOccupancyEntry { Bus = bus };
                _entries.Add(entry);
            }

            return entry;
        }

        private void ConfirmExitFor(BusOccupancyEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            entry.IsExitPending = false;
            entry.ExitGraceTimer = 0f;
            entry.OccupyingColliders = 0;

            if (_entries.Remove(entry))
            {
                OnBusExited?.Invoke(this, entry.Bus);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            BusController bus = other.GetComponent<BusController>() ?? other.GetComponentInParent<BusController>();
            if (bus == null)
            {
                return;
            }

            BusOccupancyEntry entry = FindEntry(bus);
            bool isNewOccupant = entry == null;
            entry = GetOrCreateEntry(bus);
            entry.OccupyingColliders++;
            entry.IsExitPending = false;
            entry.ExitGraceTimer = 0f;

            if (isNewOccupant)
            {
                OnBusEntered?.Invoke(this, bus);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            BusController bus = other.GetComponent<BusController>() ?? other.GetComponentInParent<BusController>();
            if (bus == null)
            {
                return;
            }

            BusOccupancyEntry entry = FindEntry(bus);
            if (entry == null)
            {
                return;
            }

            entry.IsExitPending = false;
            entry.ExitGraceTimer = 0f;

            bool nearCurb = EvaluateNearCurb(bus.transform);
            OnBusStay?.Invoke(this, bus, nearCurb);
        }

        private void OnTriggerExit(Collider other)
        {
            BusController bus = other.GetComponent<BusController>() ?? other.GetComponentInParent<BusController>();
            if (bus == null)
            {
                return;
            }

            BusOccupancyEntry entry = FindEntry(bus);
            if (entry == null)
            {
                return;
            }

            entry.OccupyingColliders = Mathf.Max(0, entry.OccupyingColliders - 1);
            if (entry.OccupyingColliders > 0)
            {
                return;
            }

            // Si el autobus ya acelera alejandose a velocidad de partida (> 15 km/h) o la gracia es 0, salimos de inmediato.
            bool isSpeedingAway = entry.Bus != null && entry.Bus.CurrentSpeedKmh > _immediateExitSpeedKmh;
            if (_exitGraceSeconds <= 0.001f || isSpeedingAway)
            {
                ConfirmExitFor(entry);
            }
            else
            {
                // Inicia periodo de gracia (histeresis de salida) por autobus para absorber correcciones de maniobra.
                entry.IsExitPending = true;
                entry.ExitGraceTimer = _exitGraceSeconds;
            }
        }

        /// <summary>
        /// Permite simular la entrada del autobús directamente (útil en tests EditMode).
        /// </summary>
        public void SimulateEnter(BusController bus)
        {
            if (bus == null)
            {
                return;
            }

            BusOccupancyEntry entry = FindEntry(bus);
            if (entry != null)
            {
                entry.OccupyingColliders = Mathf.Max(1, entry.OccupyingColliders);
                entry.IsExitPending = false;
                entry.ExitGraceTimer = 0f;
                return;
            }

            entry = new BusOccupancyEntry
            {
                Bus = bus,
                OccupyingColliders = 1
            };
            _entries.Add(entry);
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
        /// Permite simular la pérdida de contacto con los colliders iniciando el periodo de gracia del autobús indicado.
        /// </summary>
        public void SimulateStartExitGrace(BusController bus)
        {
            BusOccupancyEntry entry = FindEntry(bus);
            if (entry == null)
            {
                return;
            }

            entry.OccupyingColliders = 0;
            if (entry.Bus != null && entry.Bus.CurrentSpeedKmh > _immediateExitSpeedKmh)
            {
                ConfirmExitFor(entry);
            }
            else
            {
                entry.IsExitPending = true;
                entry.ExitGraceTimer = _exitGraceSeconds;
            }
        }

        /// <summary>
        /// Permite simular la salida inmediata y definitiva del autobús indicado (útil en tests EditMode).
        /// </summary>
        public void SimulateExit(BusController bus)
        {
            BusOccupancyEntry entry = FindEntry(bus);
            if (entry != null)
            {
                ConfirmExitFor(entry);
            }
        }
    }
}
