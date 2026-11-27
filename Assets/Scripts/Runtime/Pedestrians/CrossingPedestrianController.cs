using System;
using UnityEngine;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.Pedestrians
{
    /// <summary>
    /// Controlador en escena de un peatón que cruza un paso de cebra y detecta atropellos (JUG-16).
    /// Conecta <see cref="PedestrianCrossingModel"/> con el trigger físico y <see cref="LowPolyNpcVisual"/>.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [DisallowMultipleComponent]
    public class CrossingPedestrianController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Controlador de sesión para consultar el turno activo y registrar atropellos.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Componente visual low-poly del peatón.")]
        [SerializeField] private LowPolyNpcVisual _visual;

        [Header("Crossing Path")]
        [Tooltip("Punto inicial del cruce en coordenadas de mundo.")]
        [SerializeField] private Vector3 _startPoint;

        [Tooltip("Punto final del cruce en coordenadas de mundo.")]
        [SerializeField] private Vector3 _endPoint;

        [Tooltip("Si es verdadero, el peatón inicia esperando en el bordillo opuesto.")]
        [SerializeField] private bool _startAtOppositeCurb;

        private CapsuleCollider _capsuleCollider;
        private IPedestrianCrossingModel _model;
        private bool _isConfigured;

        /// <summary>Modelo puro de cruce de peatón.</summary>
        public IPedestrianCrossingModel Model => _model;

        /// <summary>Fase actual del ciclo de cruce.</summary>
        public PedestrianCrossingPhase CurrentPhase => _model != null ? _model.Phase : PedestrianCrossingPhase.WaitingAtCurb;

        /// <summary>Punto de inicio del cruce en mundo.</summary>
        public Vector3 StartPoint => _startPoint;

        /// <summary>Punto de fin del cruce en mundo.</summary>
        public Vector3 EndPoint => _endPoint;

        /// <summary>Referencia al visual asociado.</summary>
        public LowPolyNpcVisual Visual => _visual;

        private void Awake()
        {
            SetupCollider();
            if (_visual == null)
            {
                _visual = GetComponent<LowPolyNpcVisual>();
            }
        }

        private void Start()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (!_isConfigured && Vector3.Distance(_startPoint, _endPoint) > 0.01f)
            {
                Configure(_sessionController, _startPoint, _endPoint, _startAtOppositeCurb);
            }
        }

        /// <summary>
        /// Configura el trayecto de cruce, la sesión y crea el modelo puro de peatón.
        /// </summary>
        public void Configure(
            ShiftSessionController session,
            Vector3 startPoint,
            Vector3 endPoint,
            bool startAtOppositeCurb = false)
        {
            SetupCollider();
            if (_visual == null)
            {
                _visual = GetComponent<LowPolyNpcVisual>();
            }

            _sessionController = session;
            _startPoint = startPoint;
            _endPoint = endPoint;
            _startAtOppositeCurb = startAtOppositeCurb;

            PedestrianTuning tuning = ResolveTuning(_sessionController);
            double crossingLength = Math.Max(0.1, Vector3.Distance(_startPoint, _endPoint));
            _model = new PedestrianCrossingModel(tuning, crossingLength, _startAtOppositeCurb);
            _isConfigured = true;

            SyncTransformAndVisual();
        }

        private void Update()
        {
            AdvanceStep(Time.deltaTime);
        }

        /// <summary>
        /// Avanza un paso temporal del cruce cuando la jornada está activa (o sin sesión en modo aislado).
        /// </summary>
        public void AdvanceStep(float deltaTime)
        {
            if (_model == null)
            {
                return;
            }

            if (_sessionController == null || _sessionController.IsShiftActive)
            {
                float activityMultiplier = _sessionController != null
                    ? Mathf.Max(0.1f, (float)_sessionController.PedestrianActivityMultiplier)
                    : 1f;
                _model.Advance(Mathf.Max(0f, deltaTime) * activityMultiplier);
                SyncTransformAndVisual();
            }
            else if (_visual != null)
            {
                _visual.SetMoving(false);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            BusController bus = other.GetComponent<BusController>() ?? other.GetComponentInParent<BusController>();
            if (bus != null)
            {
                HandleBusContact(bus);
            }
        }

        /// <summary>
        /// Evalúa el contacto con el autobús y registra un atropello si procede según la fase y velocidad.
        /// </summary>
        public bool HandleBusContact(BusController bus)
        {
            if (_model == null || bus == null)
            {
                return false;
            }

            if (_sessionController != null && !_sessionController.IsShiftActive)
            {
                return false;
            }

            if (_model.TryRegisterRunOver(bus.CurrentSpeedKmh))
            {
                _sessionController?.RecordPedestrianRunOver($"Atropello en {gameObject.name}");
                SyncTransformAndVisual();
                return true;
            }

            return false;
        }

        private void SetupCollider()
        {
            if (_capsuleCollider == null)
            {
                _capsuleCollider = GetComponent<CapsuleCollider>();
            }

            if (_capsuleCollider != null)
            {
                _capsuleCollider.isTrigger = true;
                _capsuleCollider.radius = 0.35f;
                _capsuleCollider.height = 1.6f;
                _capsuleCollider.center = new Vector3(0f, 0.8f, 0f);
            }
        }

        private void SyncTransformAndVisual()
        {
            if (_model == null)
            {
                return;
            }

            transform.position = Vector3.Lerp(_startPoint, _endPoint, (float)_model.Progress01);

            Vector3 direction = _model.MovingToEnd ? (_endPoint - _startPoint) : (_startPoint - _endPoint);
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }

            if (_visual != null)
            {
                _visual.SetMoving(_model.Phase == PedestrianCrossingPhase.Crossing);
                _visual.SetKnockedDown(_model.Phase == PedestrianCrossingPhase.KnockedDown);
            }
        }

        private static PedestrianTuning ResolveTuning(ShiftSessionController session)
        {
            if (session != null)
            {
                if (session.GameplayTuning != null)
                {
                    return session.GameplayTuning.Pedestrians;
                }

                if (session.TuningProfile != null)
                {
                    return session.TuningProfile.ToGameplayTuning().Pedestrians;
                }
            }

            return PedestrianTuning.Default;
        }
    }
}
