using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Pedestrians;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.Pedestrians
{
    /// <summary>
    /// Zona de paso de cebra que instancia y configura los peatones en cruce (JUG-16).
    /// </summary>
    [DisallowMultipleComponent]
    public class CrosswalkZone : MonoBehaviour
    {
        private static readonly Color[] PedestrianPalette =
        {
            new Color32(0xD3, 0x54, 0x00, 255),
            new Color32(0x29, 0x80, 0xB9, 255),
            new Color32(0x27, 0xAE, 0x60, 255),
            new Color32(0x8E, 0x44, 0xAD, 255)
        };

        [Header("Crosswalk Endpoints")]
        [Tooltip("Extremo inicial del paso de cebra (en local si Use Local Offsets es verdadero, o en mundo).")]
        [SerializeField] private Vector3 _startCurbPoint = new Vector3(-5f, 0f, 0f);

        [Tooltip("Extremo opuesto del paso de cebra (en local si Use Local Offsets es verdadero, o en mundo).")]
        [SerializeField] private Vector3 _endCurbPoint = new Vector3(5f, 0f, 0f);

        [Tooltip("Si es verdadero, interpreta los extremos como offsets locales de este Transform.")]
        [SerializeField] private bool _useLocalOffsets = true;

        [Header("Pedestrians")]
        [Tooltip("Cantidad de peatones generados en este paso de cebra.")]
        [SerializeField] private int _pedestrianCount = 1;

        [Tooltip("Si es verdadero, el primer peatón comienza esperando en el bordillo opuesto.")]
        [SerializeField] private bool _startAtOppositeCurb;

        [Header("Visuals & Session")]
        [Tooltip("Prefab opcional del NPC low-poly. Si es nulo se crea procedimentalmente.")]
        [SerializeField] private GameObject _npcPrefab;

        [Tooltip("Material fallback del torso.")]
        [SerializeField] private Material _torsoMaterial;

        [Tooltip("Material fallback de la cabeza.")]
        [SerializeField] private Material _skinMaterial;

        [Tooltip("Controlador de sesión. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Header("Waves")]
        [SerializeField] private bool _useWaves = true;
        [SerializeField, Min(1)] private int _minWaveSize = 1;
        [SerializeField, Min(1)] private int _maxWaveSize = 3;
        [SerializeField, Min(0.5f)] private float _minWaveCooldownSeconds = 7.0f;
        [SerializeField, Min(0.5f)] private float _maxWaveCooldownSeconds = 15.0f;
        [SerializeField, Min(0f)] private float _maxStaggerSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _waveWaitAtCurbSeconds = 0.7f;
        [SerializeField] private bool _useFixedWaveSeed = false;
        [SerializeField] private int _waveSeed = 2028;

        [Header("Performance")]
        [SerializeField, Min(0f)] private float _waveActivationDistanceMeters = 220f;

        private readonly List<CrossingPedestrianController> _spawnedPedestrians = new List<CrossingPedestrianController>();
        private readonly List<CrosswalkWaveSpawnDirective> _pendingDirectives = new List<CrosswalkWaveSpawnDirective>(4);
        private CrosswalkWaveModel _waveModel;
        private Transform _distanceReferenceTransform;
        private bool _distanceReferenceSearched;

        /// <summary>Peatones instanciados por esta zona.</summary>
        public IReadOnlyList<CrossingPedestrianController> SpawnedPedestrians => _spawnedPedestrians;

        /// <summary>Extremo inicial configurado.</summary>
        public Vector3 StartCurbPoint => _startCurbPoint;

        /// <summary>Extremo final configurado.</summary>
        public Vector3 EndCurbPoint => _endCurbPoint;

        /// <summary>Cantidad configurada de peatones.</summary>
        public int PedestrianCount => _pedestrianCount;

        /// <summary>Indica si la zona opera en modo por oleadas.</summary>
        public bool UseWaves => _useWaves;

        /// <summary>Distancia máxima horizontal para activar oleadas en reposo.</summary>
        public float WaveActivationDistanceMeters
        {
            get => _waveActivationDistanceMeters;
            set => _waveActivationDistanceMeters = Mathf.Max(0f, value);
        }

        /// <summary>Cantidad de peatones actualmente activos y en curso de cruce.</summary>
        public int ActivePedestrianCount
        {
            get
            {
                int active = 0;
                for (int i = 0; i < _spawnedPedestrians.Count; i++)
                {
                    CrossingPedestrianController ped = _spawnedPedestrians[i];
                    if (ped != null && ped.gameObject.activeSelf && !ped.IsCompleted)
                    {
                        active++;
                    }
                }

                return active;
            }
        }

        /// <summary>Indica si hay una oleada actualmente en curso.</summary>
        public bool IsWaveActive => _waveModel != null && _waveModel.IsWaveActive;

        /// <summary>
        /// Notifica el toque de claxon del autobús a los peatones activos de la zona dentro del radio omnidireccional
        /// o del cono frontal de alcance.
        /// </summary>
        public int NotifyHorn(Vector3 busPosition, Vector3 busForwardXZ, float effectiveRangeMeters)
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

            float rangeSq = effectiveRangeMeters > 0f ? effectiveRangeMeters * effectiveRangeMeters : 0f;
            int notifiedCount = 0;

            for (int i = 0; i < _spawnedPedestrians.Count; i++)
            {
                CrossingPedestrianController ped = _spawnedPedestrians[i];
                if (ped == null || !ped.gameObject.activeInHierarchy || ped.IsCompleted)
                {
                    continue;
                }

                Vector3 pedPos = ped.transform.position;
                float dx = pedPos.x - busPosition.x;
                float dz = pedPos.z - busPosition.z;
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

                if (inRange && ped.NotifyHorn())
                {
                    notifiedCount++;
                }
            }

            return notifiedCount;
        }

        /// <summary>
        /// Configura los parámetros del paso de cebra desde código o builders de escena.
        /// </summary>
        public void Configure(
            Vector3 startCurbPoint,
            Vector3 endCurbPoint,
            bool useLocalOffsets = true,
            int pedestrianCount = 1,
            bool startAtOppositeCurb = false,
            GameObject npcPrefab = null,
            Material torsoMaterial = null,
            Material skinMaterial = null,
            ShiftSessionController sessionController = null)
        {
            _startCurbPoint = startCurbPoint;
            _endCurbPoint = endCurbPoint;
            _useLocalOffsets = useLocalOffsets;
            _pedestrianCount = Mathf.Max(1, pedestrianCount);
            _startAtOppositeCurb = startAtOppositeCurb;
            _npcPrefab = npcPrefab;
            _torsoMaterial = torsoMaterial;
            _skinMaterial = skinMaterial;
            _sessionController = sessionController;
        }

        /// <summary>
        /// Configura los parámetros de generación por oleadas desde código o tests.
        /// </summary>
        public void ConfigureWaves(
            bool useWaves,
            int minWaveSize = 1,
            int maxWaveSize = 3,
            float minCooldownSeconds = 7f,
            float maxCooldownSeconds = 15f,
            float maxStaggerSeconds = 1.2f,
            float waveWaitAtCurbSeconds = 0.7f,
            bool useFixedSeed = false,
            int seed = 2028)
        {
            _useWaves = useWaves;
            _minWaveSize = Mathf.Max(1, minWaveSize);
            _maxWaveSize = Mathf.Max(_minWaveSize, maxWaveSize);
            _minWaveCooldownSeconds = Mathf.Max(0.5f, minCooldownSeconds);
            _maxWaveCooldownSeconds = Mathf.Max(_minWaveCooldownSeconds, maxCooldownSeconds);
            _maxStaggerSeconds = Mathf.Max(0f, maxStaggerSeconds);
            _waveWaitAtCurbSeconds = Mathf.Max(0f, waveWaitAtCurbSeconds);
            _useFixedWaveSeed = useFixedSeed;
            _waveSeed = seed;
            _waveModel = null;
        }

        private void Start()
        {
            SpawnPedestrians();
        }

        private void Update()
        {
            if (!_useWaves)
            {
                return;
            }

            if (_waveActivationDistanceMeters > 0f && ActivePedestrianCount == 0)
            {
                if (!IsAnyBusWithinWaveActivationDistance())
                {
                    return;
                }
            }

            AdvanceWaveStep(Time.deltaTime);
        }

        private bool IsAnyBusWithinWaveActivationDistance()
        {
            if (_waveActivationDistanceMeters <= 0f)
            {
                return true;
            }

            BusController player1Bus = _sessionController != null ? _sessionController.BusController : null;
            BusController player2Bus = _sessionController != null && _sessionController.CoopRig != null
                ? _sessionController.CoopRig.Player2Bus
                : null;

            if (player1Bus == null && player2Bus == null)
            {
                Transform fallback = ResolveDistanceReferenceTransform();
                if (fallback == null)
                {
                    return true;
                }

                Vector3 fallbackDelta = transform.position - fallback.position;
                fallbackDelta.y = 0f;
                float fallbackThresholdSq = _waveActivationDistanceMeters * _waveActivationDistanceMeters;
                return fallbackDelta.sqrMagnitude <= fallbackThresholdSq;
            }

            Vector3 zonePos = transform.position;
            float maxDistSq = _waveActivationDistanceMeters * _waveActivationDistanceMeters;

            if (player1Bus != null)
            {
                Vector3 delta1 = zonePos - player1Bus.transform.position;
                delta1.y = 0f;
                if (delta1.sqrMagnitude <= maxDistSq)
                {
                    return true;
                }
            }

            if (player2Bus != null)
            {
                Vector3 delta2 = zonePos - player2Bus.transform.position;
                delta2.y = 0f;
                if (delta2.sqrMagnitude <= maxDistSq)
                {
                    return true;
                }
            }

            return false;
        }

        private Transform ResolveDistanceReferenceTransform()
        {
            if (_distanceReferenceTransform != null)
            {
                return _distanceReferenceTransform;
            }

            if (_sessionController != null && _sessionController.BusController != null)
            {
                _distanceReferenceTransform = _sessionController.BusController.transform;
                return _distanceReferenceTransform;
            }

            if (!_distanceReferenceSearched)
            {
                _distanceReferenceSearched = true;
                BusController bus = FindAnyObjectByType<BusController>();
                if (bus != null)
                {
                    _distanceReferenceTransform = bus.transform;
                }
            }

            return _distanceReferenceTransform;
        }

        /// <summary>
        /// Instancia los peatones del paso de cebra sobre los extremos configurados.
        /// </summary>
        public void SpawnPedestrians()
        {
            _spawnedPedestrians.RemoveAll(p => p == null);
            if (_spawnedPedestrians.Count > 0)
            {
                if (_useWaves && _waveModel == null)
                {
                    EnsureWaveModel();
                }

                return;
            }

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            GetWorldEndpointsAndSide(out Vector3 worldStart, out Vector3 worldEnd, out Vector3 sideDirection);

            if (_useWaves)
            {
                int poolSize = Mathf.Max(1, _maxWaveSize);
                for (int i = 0; i < poolSize; i++)
                {
                    CrossingPedestrianController controller = CreatePedestrianInstance(i);
                    controller.ManagedByWaveZone = true;
                    controller.gameObject.SetActive(false);
                    _spawnedPedestrians.Add(controller);
                }

                EnsureWaveModel();
                return;
            }

            int count = Mathf.Max(1, _pedestrianCount);

            for (int i = 0; i < count; i++)
            {
                float lateralOffset = (i - (count - 1) * 0.5f) * 1.0f;
                Vector3 pStart = worldStart + sideDirection * lateralOffset;
                Vector3 pEnd = worldEnd + sideDirection * lateralOffset;
                bool opposite = (i % 2 == 0) ? _startAtOppositeCurb : !_startAtOppositeCurb;

                CrossingPedestrianController controller = CreatePedestrianInstance(i);
                controller.ManagedByWaveZone = false;
                controller.Configure(_sessionController, pStart, pEnd, opposite);
                _spawnedPedestrians.Add(controller);
            }
        }

        /// <summary>
        /// Avanza un paso de simulación de oleadas y actualiza los peatones activos del pool.
        /// </summary>
        public void AdvanceWaveStep(float deltaTime)
        {
            if (!_useWaves || _waveModel == null || deltaTime <= 0f)
            {
                return;
            }

            if (_sessionController != null && !_sessionController.IsShiftActive)
            {
                for (int i = 0; i < _spawnedPedestrians.Count; i++)
                {
                    CrossingPedestrianController ped = _spawnedPedestrians[i];
                    if (ped != null && ped.gameObject.activeSelf && ped.Visual != null)
                    {
                        ped.Visual.SetMoving(false);
                    }
                }

                return;
            }

            double activityMultiplier = _sessionController != null
                ? _sessionController.PedestrianActivityMultiplier
                : 1.0;

            _waveModel.Advance(deltaTime, activityMultiplier, _pendingDirectives);
            LaunchPendingDirectives();

            for (int slotIndex = 0; slotIndex < _spawnedPedestrians.Count; slotIndex++)
            {
                CrossingPedestrianController ped = _spawnedPedestrians[slotIndex];
                if (ped != null && ped.gameObject.activeSelf)
                {
                    ped.AdvanceStep(deltaTime);
                    if (ped.IsCompleted)
                    {
                        ped.gameObject.SetActive(false);
                        _waveModel.NotifySlotCompleted(slotIndex);
                    }
                }
            }
        }

        /// <summary>
        /// Fuerza el inicio inmediato de una oleada para pruebas en EditMode.
        /// </summary>
        public void TriggerWaveNowForTest(int waveSize = 1, bool? forceStartAtOppositeCurb = null)
        {
            if (_spawnedPedestrians.Count == 0)
            {
                SpawnPedestrians();
            }

            if (_waveModel == null)
            {
                EnsureWaveModel();
            }

            for (int i = 0; i < _spawnedPedestrians.Count; i++)
            {
                if (_spawnedPedestrians[i] != null)
                {
                    _spawnedPedestrians[i].gameObject.SetActive(false);
                }
            }

            _waveModel.ForceStartWaveNow(waveSize, forceStartAtOppositeCurb, _pendingDirectives);
            LaunchPendingDirectives();
        }

        private void EnsureWaveModel()
        {
            _waveModel = CreateWaveModel(ResolveWaveSeed());
        }

        private CrosswalkWaveModel CreateWaveModel(int seed)
        {
            int minSize = Mathf.Max(1, _minWaveSize);
            int maxSize = Mathf.Max(minSize, _maxWaveSize);
            double minCooldown = Mathf.Max(0.5f, _minWaveCooldownSeconds);
            double maxCooldown = Mathf.Max((float)minCooldown, _maxWaveCooldownSeconds);

            var config = new CrosswalkWaveConfig(
                minWaveSize: minSize,
                maxWaveSize: maxSize,
                minCooldownSeconds: minCooldown,
                maxCooldownSeconds: maxCooldown,
                maxStaggerSeconds: Mathf.Max(0f, _maxStaggerSeconds),
                waitAtCurbWaveSeconds: Mathf.Max(0f, _waveWaitAtCurbSeconds));

            return new CrosswalkWaveModel(config, seed);
        }

        private int ResolveWaveSeed()
        {
            if (_useFixedWaveSeed)
            {
                return _waveSeed;
            }

            if (_sessionController != null && _sessionController.IsLanMode)
            {
                return ComputeDeterministicLanSeed(
                    _sessionController.DaySeed,
                    gameObject.name,
                    transform.position);
            }

            return GetEntityId().GetHashCode() ^ System.Environment.TickCount;
        }

        /// <summary>
        /// Calcula una semilla determinista por zona para que ambos jugadores LAN generen la misma secuencia de oleadas.
        /// </summary>
        public static int ComputeDeterministicLanSeed(int daySeed, string zoneName, Vector3 worldPos)
        {
            const uint FnvOffsetBasis = 2166136261u;
            const uint FnvPrime = 16777619u;

            uint hash = FnvOffsetBasis;
            string name = zoneName ?? string.Empty;
            for (int i = 0; i < name.Length; i++)
            {
                hash ^= name[i];
                hash *= FnvPrime;
            }

            hash = MixSeedValue(hash, Mathf.RoundToInt(worldPos.x));
            hash = MixSeedValue(hash, Mathf.RoundToInt(worldPos.z));
            hash = MixSeedValue(hash, daySeed);

            return unchecked((int)hash);
        }

        private static uint MixSeedValue(uint hash, int value)
        {
            const uint FnvPrime = 16777619u;

            hash ^= (byte)value;
            hash *= FnvPrime;
            hash ^= (byte)(value >> 8);
            hash *= FnvPrime;
            hash ^= (byte)(value >> 16);
            hash *= FnvPrime;
            hash ^= (byte)(value >> 24);
            hash *= FnvPrime;

            return hash;
        }

        /// <summary>Reinicia las oleadas de la zona con la semilla determinista de la sesion LAN.</summary>
        public void ReseedForLanSession(int daySeed)
        {
            for (int i = 0; i < _spawnedPedestrians.Count; i++)
            {
                CrossingPedestrianController ped = _spawnedPedestrians[i];
                if (ped != null)
                {
                    ped.gameObject.SetActive(false);
                }
            }

            _pendingDirectives.Clear();
            _waveModel = CreateWaveModel(ComputeDeterministicLanSeed(daySeed, gameObject.name, transform.position));
        }

        private void LaunchPendingDirectives()
        {
            if (_pendingDirectives.Count == 0)
            {
                return;
            }

            GetWorldEndpointsAndSide(out Vector3 startBase, out Vector3 endBase, out Vector3 sideDirection);

            for (int i = 0; i < _pendingDirectives.Count; i++)
            {
                CrosswalkWaveSpawnDirective d = _pendingDirectives[i];
                if (d.SlotIndex < 0 || d.SlotIndex >= _spawnedPedestrians.Count)
                {
                    continue;
                }

                CrossingPedestrianController ped = _spawnedPedestrians[d.SlotIndex];
                if (ped == null)
                {
                    continue;
                }

                Vector3 pStart = startBase + sideDirection * (float)d.LateralOffsetMeters;
                Vector3 pEnd = endBase + sideDirection * (float)d.LateralOffsetMeters;
                ped.StartSingleCrossing(_sessionController, pStart, pEnd, d.StartAtOppositeCurb, d.WaitAtCurbSeconds);
            }
        }

        private void GetWorldEndpointsAndSide(out Vector3 worldStart, out Vector3 worldEnd, out Vector3 sideDirection)
        {
            worldStart = _useLocalOffsets ? transform.TransformPoint(_startCurbPoint) : _startCurbPoint;
            worldEnd = _useLocalOffsets ? transform.TransformPoint(_endCurbPoint) : _endCurbPoint;

            Vector3 crossDirection = worldEnd - worldStart;
            crossDirection.y = 0f;
            if (crossDirection.sqrMagnitude < 0.0001f)
            {
                crossDirection = Vector3.forward;
            }
            crossDirection.Normalize();

            sideDirection = Vector3.Cross(Vector3.up, crossDirection).normalized;
        }

        private CrossingPedestrianController CreatePedestrianInstance(int index)
        {
            Color torsoColor = PedestrianPalette[index % PedestrianPalette.Length];

            GameObject npcGo;
            if (_npcPrefab != null)
            {
                npcGo = Instantiate(_npcPrefab, transform);
                npcGo.name = $"Pedestrian_{gameObject.name}_{index}";
            }
            else
            {
                npcGo = LowPolyNpcVisual.CreateBasicLowPolyNpc(
                    $"Pedestrian_{gameObject.name}_{index}",
                    transform,
                    _torsoMaterial,
                    _skinMaterial,
                    torsoColor);
            }

            LowPolyNpcVisual visual = npcGo.GetComponent<LowPolyNpcVisual>();
            if (visual != null)
            {
                visual.SetTorsoColor(torsoColor);
            }

            CrossingPedestrianController controller = npcGo.GetComponent<CrossingPedestrianController>();
            if (controller == null)
            {
                controller = npcGo.AddComponent<CrossingPedestrianController>();
            }

            return controller;
        }
    }
}
