using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Events;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Traffic;
using CampusBusDriver.Core.Traffic.Simulation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Pedestrians;
using CampusBusDriver.Runtime.Session;
using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Orquestador de escena para la simulación de tráfico rodado: conecta el pool, la red vial,
    /// la cámara y el autobús del jugador con <see cref="TrafficSimulationStepCoordinator"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrafficSimulationManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private TrafficNetworkSceneAnchor _networkAnchor;
        [SerializeField] private BusController _busController;
        [SerializeField] private ShiftSessionController _sessionController;
        [SerializeField] private UnityEngine.Camera _mainCamera;
        [SerializeField] private TrafficVehicleAgent _sedanPrefab;
        [SerializeField] private Transform _poolContainer;

        [Header("Pool & Density")]
        [SerializeField] private int _poolCapacity = 32;
        [SerializeField] private int _maxActiveVehicles = 17;
        [SerializeField] private int _targetActiveVehicles = 13;
        [SerializeField] private int _initialPrepopulateCount = 9;

        [Header("Pedestrian Detection")]
        [SerializeField] private bool _autoDetectCrossingPedestrians = true;
        [SerializeField] private float _pedestrianDetectionRadiusMeters = 160f;

        [Header("Afluentes")]
        [SerializeField] private bool _enableAfluenteSpawning = true;
        [Range(0f, 1f)]
        [SerializeField] private float _afluenteSpawnProbability = 0.35f;
        [SerializeField] private bool _enableAfluenteExits = true;
        [Range(0f, 1f)]
        [SerializeField] private float _afluenteExitProbability = 0.30f;
        [SerializeField, Range(0f, 1f)] private float _afluenteTransitConnectorProbability = 0.40f;

        [Header("Bidirectional")]
        [SerializeField, Range(0f, 1f)] private float _oppositeDirectionSpawnProbability = 0.22f;
        [SerializeField, Range(0f, 1f)] private float _maxOppositeDirectionShare = 0.25f;

        [Header("Simulation")]
        [SerializeField] private bool _useFixedSeed = false;
        [SerializeField] private int _randomSeed = 2026;
        [SerializeField] private bool _autoInitializeOnStart = true;

        private readonly TrafficVehiclePool _pool = new TrafficVehiclePool();
        private readonly List<TrafficVehicleAgent> _activeAgents = new List<TrafficVehicleAgent>(32);
        private readonly List<TrafficVehicleState> _activeStates = new List<TrafficVehicleState>(32);
        private readonly HashSet<TrafficVehicleAgent> _subscribedAgents = new HashSet<TrafficVehicleAgent>();
        private readonly List<TrafficDespawnEvent> _despawnBuffer = new List<TrafficDespawnEvent>(16);
        private readonly List<TrafficSpawnCandidate> _spawnBuffer = new List<TrafficSpawnCandidate>(16);
        private readonly List<TrafficObstacleSnapshot> _externalObstacles = new List<TrafficObstacleSnapshot>(16);
        private readonly List<CrosswalkZone> _crosswalkZones = new List<CrosswalkZone>(16);
        private readonly List<CrossingPedestrianController> _trackedPedestrians = new List<CrossingPedestrianController>(32);
        private readonly List<TrafficObstacleSnapshot> _combinedObstacles = new List<TrafficObstacleSnapshot>(96);
        private readonly Plane[] _frustumPlanes = new Plane[6];

        private TrafficSimulationStepCoordinator _coordinator;
        private TrafficSimulationTuning _baseTuning;
        private ITrafficRandom _rng;
        private Func<TrafficPoint3, bool> _visibilityPredicate;
        private ShiftSessionController _subscribedSession;
        private int _nextVehicleId = 1;
        private int _currentTick;
        private bool _hasValidFrustum;

        public bool IsInitialized { get; private set; }
        public int ActiveVehicleCount => _activeAgents.Count;
        public TrafficVehiclePool Pool => _pool;
        public TrafficSimulationStepCoordinator Coordinator => _coordinator;
        public IReadOnlyList<TrafficVehicleAgent> ActiveAgents => _activeAgents;

        private void Awake()
        {
            _visibilityPredicate = IsPointVisibleToCamera;
        }

        private void Start()
        {
            if (_autoInitializeOnStart)
            {
                InitializeSimulation();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeSessionEvents();
            UnsubscribeAllAgentEvents();
        }

        private void FixedUpdate()
        {
            if (!IsInitialized || Time.timeScale <= 0f)
            {
                return;
            }

            StepSimulationInternal(Time.fixedDeltaTime, isInitialPrepopulate: false);
        }

        /// <summary>
        /// Inicializa el grafo vial, el coordinador de simulación, el pool y la prepoblación inicial.
        /// </summary>
        public void InitializeSimulation()
        {
            if (_networkAnchor == null)
            {
                _networkAnchor = FindAnyObjectByType<TrafficNetworkSceneAnchor>();
            }

            if (_busController == null)
            {
                _busController = FindAnyObjectByType<BusController>();
            }

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_mainCamera == null)
            {
                _mainCamera = UnityEngine.Camera.main;
            }

            if (_poolContainer == null)
            {
                _poolContainer = transform;
            }

            if (_networkAnchor == null || _sedanPrefab == null)
            {
                return;
            }

            TrafficNetworkGraph graph = _networkAnchor.GetOrBuildGraph();
            if (graph == null || graph.Lanes.Count == 0)
            {
                return;
            }

            int clampedMaxActive = Mathf.Max(1, _maxActiveVehicles);
            int clampedPrepopulate = Mathf.Clamp(_initialPrepopulateCount, 0, clampedMaxActive);
            int clampedPoolCapacity = Mathf.Max(_poolCapacity, clampedMaxActive);

            _baseTuning = BuildTuningFromInspector();

            _coordinator = new TrafficSimulationStepCoordinator(graph, _baseTuning);
            _rng = _useFixedSeed ? new SeededTrafficRandom(_randomSeed) : new SeededTrafficRandom();

            _activeAgents.Clear();
            _activeStates.Clear();
            _despawnBuffer.Clear();
            _spawnBuffer.Clear();
            _nextVehicleId = 1;
            _currentTick = 0;

            UnsubscribeAllAgentEvents();
            _pool.Initialize(_sedanPrefab, _poolContainer, clampedPoolCapacity);

            if (_autoDetectCrossingPedestrians && _crosswalkZones.Count == 0)
            {
                CrosswalkZone[] foundZones = FindObjectsByType<CrosswalkZone>(FindObjectsInactive.Exclude);
                for (int i = 0; i < foundZones.Length; i++)
                {
                    if (foundZones[i] != null)
                    {
                        _crosswalkZones.Add(foundZones[i]);
                    }
                }
            }

            SubscribeSessionEvents();
            if (_sessionController != null)
            {
                ApplyDailyEventTuning(_sessionController.ActiveDailyEvent);
            }

            IsInitialized = true;

            if (clampedPrepopulate > 0)
            {
                StepSimulationInternal(Time.fixedDeltaTime, isInitialPrepopulate: true);
            }
        }

        /// <summary>
        /// Retira al pool todos los vehículos de tráfico dentro de un radio dado alrededor de una posición.
        /// </summary>
        public int ClearVehiclesNearPosition(Vector3 worldPosition, float radiusMeters)
        {
            if (radiusMeters <= 0f || _activeAgents.Count == 0)
            {
                return 0;
            }

            float radiusSq = radiusMeters * radiusMeters;
            int cleared = 0;

            for (int i = _activeAgents.Count - 1; i >= 0; i--)
            {
                TrafficVehicleAgent agent = _activeAgents[i];
                if (agent == null)
                {
                    RemoveActiveAt(i);
                    continue;
                }

                Vector3 delta = agent.transform.position - worldPosition;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSq)
                {
                    _pool.Release(agent);
                    RemoveActiveAt(i);
                    cleared++;
                }
            }

            return cleared;
        }

        /// <summary>
        /// Actualiza la lista de obstáculos externos (peatones, incidencias) tenida en cuenta en cada paso.
        /// </summary>
        public void SetExternalObstacles(IReadOnlyList<TrafficObstacleSnapshot> obstacles)
        {
            _externalObstacles.Clear();
            if (obstacles == null)
            {
                return;
            }

            for (int i = 0; i < obstacles.Count; i++)
            {
                _externalObstacles.Add(obstacles[i]);
            }
        }

        /// <summary>
        /// Registra manualmente zonas de paso de peatones para pruebas unitarias en EditMode.
        /// </summary>
        public void RegisterCrosswalkZonesForTest(IReadOnlyList<CrosswalkZone> zones)
        {
            _crosswalkZones.Clear();
            _trackedPedestrians.Clear();

            if (zones == null)
            {
                return;
            }

            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i] != null)
                {
                    _crosswalkZones.Add(zones[i]);
                }
            }
        }

        /// <summary>
        /// Enlaza un <see cref="ShiftSessionController"/> manualmente para pruebas unitarias en EditMode.
        /// </summary>
        public void SetSessionControllerForTest(ShiftSessionController session)
        {
            UnsubscribeSessionEvents();
            _sessionController = session;
            if (IsInitialized)
            {
                SubscribeSessionEvents();
                if (_sessionController != null)
                {
                    ApplyDailyEventTuning(_sessionController.ActiveDailyEvent);
                }
            }
        }

        /// <summary>
        /// Configura referencias y parámetros programáticamente para pruebas deterministas en EditMode.
        /// </summary>
        public void ConfigureForTest(
            TrafficNetworkSceneAnchor networkAnchor,
            BusController busController,
            UnityEngine.Camera mainCamera,
            TrafficVehicleAgent sedanPrefab,
            Transform poolContainer,
            int poolCapacity = 28,
            int maxActiveVehicles = 24,
            int targetActiveVehicles = 20,
            int initialPrepopulateCount = 14,
            bool useFixedSeed = true,
            int randomSeed = 2026)
        {
            _networkAnchor = networkAnchor;
            _busController = busController;
            _mainCamera = mainCamera;
            _sedanPrefab = sedanPrefab;
            _poolContainer = poolContainer;
            _poolCapacity = poolCapacity;
            _maxActiveVehicles = maxActiveVehicles;
            _targetActiveVehicles = targetActiveVehicles;
            _initialPrepopulateCount = initialPrepopulateCount;
            _useFixedSeed = useFixedSeed;
            _randomSeed = randomSeed;
            _autoInitializeOnStart = false;
        }

        /// <summary>
        /// Ejecuta manualmente un paso de simulación para pruebas en EditMode.
        /// </summary>
        public void StepSimulationManual(float fixedDeltaTime)
        {
            if (!IsInitialized)
            {
                return;
            }

            StepSimulationInternal(fixedDeltaTime, isInitialPrepopulate: false);
        }

        private void StepSimulationInternal(float fixedDeltaTime, bool isInitialPrepopulate)
        {
            if (_coordinator == null)
            {
                return;
            }

            _currentTick++;
            UpdateFrustumPlanes();
            SyncActiveAgentsPhysicalSpeed();

            TrafficBusSnapshot busSnapshot = BuildBusSnapshot();
            RefreshCombinedObstacles(busSnapshot);
            int availableForCap = Mathf.Max(0, _coordinator.Tuning.MaxActiveVehicles - _activeAgents.Count);
            int availableSlots = Mathf.Min(_pool.AvailableCount, availableForCap);

            _coordinator.Step(
                _activeStates,
                busSnapshot,
                _combinedObstacles,
                _rng,
                fixedDeltaTime,
                _currentTick,
                _visibilityPredicate,
                _despawnBuffer,
                _spawnBuffer,
                availableSlots,
                isInitialPrepopulate: isInitialPrepopulate,
                advancePositionsInCore: false);

            ProcessDespawns();
            ProcessSpawns();

            if (isInitialPrepopulate)
            {
                return;
            }

            for (int i = 0; i < _activeAgents.Count; i++)
            {
                TrafficVehicleAgent agent = _activeAgents[i];
                if (agent == null || agent.State.Mode == TrafficAgentMode.Inactive)
                {
                    continue;
                }

                float distToBus = busSnapshot.IsValid
                    ? TrafficPoint3.DistanceXZ(agent.State.Position, busSnapshot.Position)
                    : 0f;

                agent.ApplyDriveStep(
                    agent.State.CachedCommand,
                    _coordinator.Brain,
                    _coordinator.Tuning,
                    _rng,
                    fixedDeltaTime,
                    distToBus,
                    _coordinator.PathEvaluator);
            }
        }

        private TrafficSimulationTuning BuildTuningFromInspector()
        {
            int clampedMaxActive = Mathf.Max(1, _maxActiveVehicles);
            int clampedTarget = Mathf.Clamp(_targetActiveVehicles, 0, clampedMaxActive);
            int clampedPrepopulate = Mathf.Clamp(_initialPrepopulateCount, 0, clampedMaxActive);

            return new TrafficSimulationTuning(
                maxActiveVehicles: clampedMaxActive,
                targetActiveVehicles: clampedTarget,
                initialPrepopulateCount: clampedPrepopulate,
                enableAfluenteSpawning: _enableAfluenteSpawning,
                afluenteSpawnProbability: Mathf.Clamp01(_afluenteSpawnProbability),
                enableAfluenteExits: _enableAfluenteExits,
                afluenteExitProbability: Mathf.Clamp01(_afluenteExitProbability),
                afluenteTransitConnectorProbability: Mathf.Clamp01(_afluenteTransitConnectorProbability),
                oppositeDirectionSpawnProbability: Mathf.Clamp01(_oppositeDirectionSpawnProbability),
                maxOppositeDirectionShare: Mathf.Clamp01(_maxOppositeDirectionShare));
        }

        private void SyncActiveAgentsPhysicalSpeed()
        {
            for (int i = 0; i < _activeAgents.Count; i++)
            {
                TrafficVehicleAgent agent = _activeAgents[i];
                if (agent == null ||
                    agent.State.Mode == TrafficAgentMode.Inactive ||
                    agent.State.Mode == TrafficAgentMode.DisabledByCollision)
                {
                    continue;
                }

                Rigidbody rb = agent.Rigidbody;
                if (rb != null)
                {
                    Vector3 vel = rb.linearVelocity;
                    agent.State.PhysicalSpeedMps = new Vector2(vel.x, vel.z).magnitude;
                }
            }
        }

        private void ProcessDespawns()
        {
            for (int i = 0; i < _despawnBuffer.Count; i++)
            {
                TrafficVehicleState targetState = _despawnBuffer[i].Vehicle;
                if (targetState == null) continue;

                for (int a = _activeAgents.Count - 1; a >= 0; a--)
                {
                    TrafficVehicleAgent agent = _activeAgents[a];
                    if (agent != null && ReferenceEquals(agent.State, targetState))
                    {
                        _pool.Release(agent);
                        RemoveActiveAt(a);
                        break;
                    }
                }
            }
        }

        private void ProcessSpawns()
        {
            for (int i = 0; i < _spawnBuffer.Count; i++)
            {
                if (_activeAgents.Count >= _coordinator.Tuning.MaxActiveVehicles)
                {
                    break;
                }

                if (!_pool.TryAcquire(out TrafficVehicleAgent agent))
                {
                    break;
                }

                int vehicleId = _nextVehicleId++;
                SubscribeAgentEvents(agent);
                agent.ActivateFromPool(vehicleId, _spawnBuffer[i]);
                _activeAgents.Add(agent);
                _activeStates.Add(agent.State);
            }
        }

        private void RemoveActiveAt(int index)
        {
            int lastIndex = _activeAgents.Count - 1;
            if (index != lastIndex)
            {
                _activeAgents[index] = _activeAgents[lastIndex];
                _activeStates[index] = _activeStates[lastIndex];
            }

            _activeAgents.RemoveAt(lastIndex);
            _activeStates.RemoveAt(lastIndex);
        }

        private TrafficBusSnapshot BuildBusSnapshot()
        {
            if (_busController == null)
            {
                return TrafficBusSnapshot.Invalid;
            }

            Transform busTransform = _busController.transform;
            Vector3 pos = busTransform.position;
            Vector3 fwd = busTransform.forward;
            float speedMps = _busController.CurrentSpeedKmh / 3.6f;

            return new TrafficBusSnapshot(
                isValid: true,
                position: new TrafficPoint3(pos.x, pos.y, pos.z),
                forwardXZ: new TrafficPoint3(fwd.x, 0f, fwd.z),
                speedMps: speedMps,
                isStopped: _busController.IsStopped);
        }

        private void UpdateFrustumPlanes()
        {
            if (_mainCamera == null)
            {
                _mainCamera = UnityEngine.Camera.main;
            }

            if (_mainCamera != null && _mainCamera.enabled)
            {
                GeometryUtility.CalculateFrustumPlanes(_mainCamera, _frustumPlanes);
                _hasValidFrustum = true;
            }
            else
            {
                _hasValidFrustum = false;
            }
        }

        private bool IsPointVisibleToCamera(TrafficPoint3 point)
        {
            if (!_hasValidFrustum)
            {
                return false;
            }

            Bounds bounds = new Bounds(new Vector3(point.X, point.Y + 0.75f, point.Z), new Vector3(2.2f, 1.6f, 4.5f));
            return GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds);
        }

        private void SubscribeSessionEvents()
        {
            UnsubscribeSessionEvents();
            if (_sessionController == null)
            {
                return;
            }

            _sessionController.OnBusRepositioned += HandleBusRepositioned;
            _sessionController.OnDailyEventSelected += HandleDailyEventSelected;
            _sessionController.OnHornTriggered += HandleBusHornTriggered;
            _subscribedSession = _sessionController;
        }

        private void UnsubscribeSessionEvents()
        {
            if (_subscribedSession == null)
            {
                return;
            }

            _subscribedSession.OnBusRepositioned -= HandleBusRepositioned;
            _subscribedSession.OnDailyEventSelected -= HandleDailyEventSelected;
            _subscribedSession.OnHornTriggered -= HandleBusHornTriggered;
            _subscribedSession = null;
        }

        private void SubscribeAgentEvents(TrafficVehicleAgent agent)
        {
            if (agent == null || !_subscribedAgents.Add(agent))
            {
                return;
            }

            agent.OnVehicleDisabledByCollision += HandleAgentDisabledByCollision;
        }

        private void UnsubscribeAllAgentEvents()
        {
            foreach (TrafficVehicleAgent agent in _subscribedAgents)
            {
                if (agent != null)
                {
                    agent.OnVehicleDisabledByCollision -= HandleAgentDisabledByCollision;
                }
            }

            _subscribedAgents.Clear();
        }

        private void HandleAgentDisabledByCollision(TrafficVehicleAgent agent)
        {
            _pool.SetDrivingCollisionIsolation(agent, false);
        }

        private void HandleBusRepositioned(Vector3 targetPos, RepositionTarget _)
        {
            float clearRadius = _coordinator != null ? _coordinator.Tuning.RepositionClearRadiusMeters : 15f;
            ClearVehiclesNearPosition(targetPos, clearRadius);
        }

        private void HandleBusHornTriggered()
        {
            if (_busController == null)
            {
                return;
            }

            Transform busTransform = _busController.transform;
            Vector3 busPos = busTransform.position;
            Vector3 busForwardXZ = busTransform.forward;
            float busSpeedMps = _busController.CurrentSpeedKmh / 3.6f;

            int hornUpgradeLevel = _sessionController != null ? _sessionController.HornUpgradeLevel : 0;

            HandleBusHornAt(busPos, busForwardXZ, busSpeedMps, hornUpgradeLevel);
        }

        /// <summary>
        /// Propaga la notificación del claxon del autobús a los vehículos de tráfico y peatones cercanos.
        /// </summary>
        public void HandleBusHornAt(Vector3 busPos, Vector3 busForwardXZ, float busSpeedMps, int hornUpgradeLevel = 0)
        {
            TrafficSimulationTuning tuning = _coordinator != null
                ? _coordinator.Tuning
                : (_baseTuning ?? BuildTuningFromInspector());

            float baseRange = Mathf.Clamp(
                tuning.HornMinRangeMeters + (busSpeedMps * tuning.HornSpeedRangeSeconds),
                tuning.HornMinRangeMeters,
                tuning.HornMaxRangeMeters);
            float rangeMeters = baseRange * (1f + (0.08f * Mathf.Max(0, hornUpgradeLevel)));

            if (_coordinator != null)
            {
                TrafficBusSnapshot busSnapshot = new TrafficBusSnapshot(
                    isValid: true,
                    position: new TrafficPoint3(busPos.x, busPos.y, busPos.z),
                    forwardXZ: new TrafficPoint3(busForwardXZ.x, 0f, busForwardXZ.z),
                    speedMps: busSpeedMps,
                    isStopped: busSpeedMps <= 0.2f);
                _coordinator.NotifyBusHorn(busSnapshot, rangeMeters, tuning.HornUrgeDurationSeconds);
            }

            float maxZoneDist = rangeMeters + 15f;
            float maxZoneDistSq = maxZoneDist * maxZoneDist;
            for (int i = 0; i < _crosswalkZones.Count; i++)
            {
                CrosswalkZone zone = _crosswalkZones[i];
                if (zone == null)
                {
                    continue;
                }

                Vector3 zonePos = zone.transform.position;
                float dx = zonePos.x - busPos.x;
                float dz = zonePos.z - busPos.z;
                if ((dx * dx) + (dz * dz) <= maxZoneDistSq)
                {
                    zone.NotifyHorn(busPos, busForwardXZ, rangeMeters);
                }
            }

            if (_trackedPedestrians.Count > 0)
            {
                Vector2 fwdXZ = new Vector2(busForwardXZ.x, busForwardXZ.z);
                if (fwdXZ.sqrMagnitude < 1e-6f)
                {
                    fwdXZ = new Vector2(0f, 1f);
                }
                else
                {
                    fwdXZ.Normalize();
                }

                float rangeSq = rangeMeters > 0f ? rangeMeters * rangeMeters : 0f;
                for (int i = 0; i < _trackedPedestrians.Count; i++)
                {
                    CrossingPedestrianController ped = _trackedPedestrians[i];
                    if (ped == null || !ped.gameObject.activeInHierarchy || ped.IsCompleted)
                    {
                        continue;
                    }

                    Vector3 pedPos = ped.transform.position;
                    float dx = pedPos.x - busPos.x;
                    float dz = pedPos.z - busPos.z;
                    float distSq = (dx * dx) + (dz * dz);

                    bool inRange = distSq <= 100f;
                    if (!inRange && rangeSq > 0f && distSq <= rangeSq)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        if (dist > 1e-4f)
                        {
                            Vector2 toPedDirXZ = new Vector2(dx / dist, dz / dist);
                            if (Vector2.Dot(fwdXZ, toPedDirXZ) >= 0.35f)
                            {
                                inRange = true;
                            }
                        }
                    }

                    if (inRange)
                    {
                        ped.NotifyHorn();
                    }
                }
            }
        }

        private void HandleDailyEventSelected(DailyEventDefinition dailyEvent)
        {
            ApplyDailyEventTuning(dailyEvent);
        }

        private void ApplyDailyEventTuning(DailyEventDefinition dailyEvent)
        {
            if (_coordinator == null || _baseTuning == null)
            {
                return;
            }

            DailyEventDefinition effectiveEvent = dailyEvent ?? DailyEventDefinition.None;
            double scheduleTrafficMultiplier = _sessionController != null
                ? _sessionController.ScheduleTrafficDensityMultiplier
                : 1.0;
            TrafficSimulationTuning modifiedTuning = _baseTuning.WithEventModifiers(
                effectiveEvent.TrafficDensityMultiplier * scheduleTrafficMultiplier,
                effectiveEvent.SpeedLimitOffsetKmh,
                _pool.Capacity);
            _coordinator.UpdateTuning(modifiedTuning);
        }

        private void RefreshCombinedObstacles(TrafficBusSnapshot bus)
        {
            _combinedObstacles.Clear();
            for (int i = 0; i < _externalObstacles.Count; i++)
            {
                _combinedObstacles.Add(_externalObstacles[i]);
            }

            if (!_autoDetectCrossingPedestrians)
            {
                return;
            }

            if (_trackedPedestrians.Count == 0 && _crosswalkZones.Count > 0)
            {
                for (int z = 0; z < _crosswalkZones.Count; z++)
                {
                    CrosswalkZone zone = _crosswalkZones[z];
                    if (zone == null)
                    {
                        continue;
                    }

                    IReadOnlyList<CrossingPedestrianController> spawned = zone.SpawnedPedestrians;
                    if (spawned == null)
                    {
                        continue;
                    }

                    for (int p = 0; p < spawned.Count; p++)
                    {
                        if (spawned[p] != null)
                        {
                            _trackedPedestrians.Add(spawned[p]);
                        }
                    }
                }
            }

            TrafficSimulationTuning tuning = _coordinator?.Tuning;
            float preWarnSeconds = tuning?.PedestrianPreWarnSeconds ?? 1.0f;
            float pedRadius = tuning?.PedestrianObstacleRadiusMeters ?? 0.80f;
            float step1 = tuning?.PedestrianTrajectoryLookaheadStep1Meters ?? 1.4f;
            float step2 = tuning?.PedestrianTrajectoryLookaheadStep2Meters ?? 2.8f;
            float waitAhead = tuning?.PedestrianWaitingLookaheadMeters ?? 1.2f;
            float radiusSq = _pedestrianDetectionRadiusMeters * _pedestrianDetectionRadiusMeters;

            for (int i = 0; i < _trackedPedestrians.Count; i++)
            {
                CrossingPedestrianController ped = _trackedPedestrians[i];
                if (ped == null || !ped.gameObject.activeInHierarchy || !ped.IsBlockingTraffic(preWarnSeconds))
                {
                    continue;
                }

                Vector3 pedPos = ped.transform.position;
                if (bus.IsValid)
                {
                    float dx = pedPos.x - bus.Position.X;
                    float dz = pedPos.z - bus.Position.Z;
                    if ((dx * dx) + (dz * dz) > radiusSq)
                    {
                        continue;
                    }
                }

                PedestrianCrossingPhase phase = ped.CurrentPhase;
                if (phase == PedestrianCrossingPhase.KnockedDown)
                {
                    AddPedestrianObstacle(pedPos, 0.95f);
                    continue;
                }

                Vector3 dirXZ = ped.CurrentCrossingDirectionXZ;
                Vector3 toDest = ped.DestinationPoint - pedPos;
                toDest.y = 0f;
                float remainingToDest = toDest.magnitude;
                bool hasDirection = dirXZ.sqrMagnitude > 1e-4f;

                if (phase == PedestrianCrossingPhase.WaitingAtCurb)
                {
                    AddPedestrianObstacle(pedPos, pedRadius);
                    if (hasDirection && remainingToDest > 0.25f)
                    {
                        float offset = Mathf.Min(waitAhead, remainingToDest);
                        AddPedestrianObstacle(pedPos + dirXZ * offset, pedRadius);
                    }
                }
                else if (phase == PedestrianCrossingPhase.Crossing)
                {
                    AddPedestrianObstacle(pedPos, pedRadius);
                    if (hasDirection && remainingToDest >= 0.4f)
                    {
                        float offset1 = Mathf.Min(step1, remainingToDest);
                        AddPedestrianObstacle(pedPos + dirXZ * offset1, pedRadius);

                        if (remainingToDest > step1 + 0.2f)
                        {
                            float offset2 = Mathf.Min(step2, remainingToDest);
                            AddPedestrianObstacle(pedPos + dirXZ * offset2, pedRadius);
                        }
                    }
                }
            }
        }

        private void AddPedestrianObstacle(Vector3 position, float radiusMeters)
        {
            _combinedObstacles.Add(new TrafficObstacleSnapshot(
                new TrafficPoint3(position.x, position.y, position.z),
                radiusMeters: radiusMeters,
                speedMps: 0f,
                isActive: true,
                isPedestrian: true));
        }
    }
}
