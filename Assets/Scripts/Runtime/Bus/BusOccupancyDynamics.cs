using UnityEngine;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Gestiona la física y dinámica del autobús en función de la ocupación de pasajeros (JUG-04).
    /// A mayor número de pasajeros, incrementa la masa y eleva el centro de gravedad,
    /// volviendo la respuesta de aceleración, frenado y balanceo más tosca y pesada.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class BusOccupancyDynamics : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Controlador del autobús. Se busca automáticamente si no se asigna.")]
        [SerializeField] private BusController _busController;

        [Header("Mass & Occupancy Configuration")]
        [Tooltip("Masa base del autobús vacío en kilogramos.")]
        [SerializeField] private float _baseMass = 9000f;

        [Tooltip("Masa media estimada por pasajero en kilogramos.")]
        [SerializeField] private float _passengerAverageMassKg = 75f;

        [Tooltip("Capacidad nominal máxima de pasajeros para el cálculo de inercia y balanceo.")]
        [SerializeField] private int _maxCapacity = 40;

        [Header("Center of Mass Dynamics")]
        [Tooltip("Centro de masas local con el autobús completamente vacío.")]
        [SerializeField] private Vector3 _emptyCenterOfMass = new Vector3(0f, -0.5f, 0f);

        [Tooltip("Centro de masas local con el autobús a plena carga (más elevado y propicio al balanceo).")]
        [SerializeField] private Vector3 _fullCenterOfMass = new Vector3(0f, 0.2f, 0f);

        private Rigidbody _rigidbody;

        /// <summary>Cantidad actual de pasajeros a bordo del autobús.</summary>
        public int CurrentPassengerCount { get; private set; }

        /// <summary>Masa total actual del autobús en kilogramos reflejada en el Rigidbody.</summary>
        public float CurrentMass => GetRigidbody() != null ? _rigidbody.mass : _baseMass;

        public float BaseMass => _baseMass;
        public float PassengerAverageMassKg => _passengerAverageMassKg;
        public int MaxCapacity => _maxCapacity;
        public Rigidbody Rigidbody => GetRigidbody();
        public BusController BusController => _busController;

        private void Awake()
        {
            EnsureInitialized();
            SetPassengerCount(CurrentPassengerCount);
        }

        private void EnsureInitialized()
        {
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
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

        private Rigidbody GetRigidbody()
        {
            if (_rigidbody == null)
            {
                _rigidbody = GetComponent<Rigidbody>();
            }
            return _rigidbody;
        }

        /// <summary>
        /// Actualiza la cantidad de pasajeros a bordo y recalcula dinámicamente la masa e inercia del vehículo.
        /// </summary>
        /// <param name="count">Número no negativo de pasajeros.</param>
        public void SetPassengerCount(int count)
        {
            EnsureInitialized();
            CurrentPassengerCount = Mathf.Max(0, count);

            float totalMass = _baseMass + (CurrentPassengerCount * _passengerAverageMassKg);

            Rigidbody rb = GetRigidbody();
            if (rb != null)
            {
                rb.mass = totalMass;

                float loadRatio = _maxCapacity > 0
                    ? Mathf.Clamp01((float)CurrentPassengerCount / _maxCapacity)
                    : 0f;

                rb.centerOfMass = Vector3.Lerp(_emptyCenterOfMass, _fullCenterOfMass, loadRatio);
            }
        }
    }
}
