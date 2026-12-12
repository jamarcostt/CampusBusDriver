using UnityEngine;
using CampusBusDriver.Core.Economy;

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
        private AppliedUpgradeModifiers _upgradeModifiers;
        private bool _hasUpgradeModifiers;

        /// <summary>Cantidad actual de pasajeros a bordo del autobús.</summary>
        public int CurrentPassengerCount { get; private set; }

        /// <summary>Masa total actual del autobús en kilogramos reflejada en el Rigidbody.</summary>
        public float CurrentMass => GetRigidbody() != null ? _rigidbody.mass : _baseMass;

        public float BaseMass => _baseMass;
        public float PassengerAverageMassKg => _passengerAverageMassKg;
        public int MaxCapacity => _maxCapacity;
        public Rigidbody Rigidbody => GetRigidbody();
        public BusController BusController => _busController;

        /// <summary>Indica si hay modificadores de mejoras activos vinculados a la dinámica de carga.</summary>
        public bool HasUpgradeModifiers => _hasUpgradeModifiers;

        /// <summary>Modificadores de mejoras activos aplicados a la dinámica de carga.</summary>
        public AppliedUpgradeModifiers UpgradeModifiers => _upgradeModifiers;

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
        /// Enlaza el controlador del autobús del clon cooperativo y reaplica los modificadores activos.
        /// </summary>
        public void SetBusController(BusController controller)
        {
            _busController = controller;
            EnsureInitialized();
            PushUpgradeModifiers(ComputeLoadRatio());
        }

        /// <summary>
        /// Activa los modificadores de mejoras económicas (ECO-05..ECO-07) y los aplica de inmediato al controlador del autobús.
        /// </summary>
        public void SetUpgradeModifiers(AppliedUpgradeModifiers modifiers)
        {
            EnsureInitialized();
            _upgradeModifiers = modifiers;
            _hasUpgradeModifiers = true;

            float loadRatio = ComputeLoadRatio();
            PushUpgradeModifiers(loadRatio);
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
            float loadRatio = ComputeLoadRatio();

            Rigidbody rb = GetRigidbody();
            if (rb != null)
            {
                rb.mass = totalMass;
                rb.centerOfMass = Vector3.Lerp(_emptyCenterOfMass, _fullCenterOfMass, loadRatio);
            }

            PushUpgradeModifiers(loadRatio);
        }

        private float ComputeLoadRatio()
        {
            return _maxCapacity > 0
                ? Mathf.Clamp01((float)CurrentPassengerCount / _maxCapacity)
                : 0f;
        }

        private void PushUpgradeModifiers(float loadRatio)
        {
            if (!_hasUpgradeModifiers || _busController == null)
            {
                return;
            }

            float steeringMultiplier = (float)_upgradeModifiers.GetSteeringResponsivenessMultiplier(loadRatio);
            float topSpeedMultiplier = (float)_upgradeModifiers.GetTopSpeedMultiplier(loadRatio);
            float accelerationMultiplier = (float)_upgradeModifiers.AccelerationMultiplier;

            _busController.ApplyUpgradeModifiers(steeringMultiplier, topSpeedMultiplier, accelerationMultiplier);
        }
    }
}
