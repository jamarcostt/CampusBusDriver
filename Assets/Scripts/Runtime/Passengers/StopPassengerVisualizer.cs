using System;
using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;

namespace CampusBusDriver.Runtime.Passengers
{
    /// <summary>
    /// Visualizador en escena de pasajeros en espera, embarque y desembarque en paradas (JUG-15).
    /// Instancia NPCs low-poly flotantes sin piernas en las aceras y los anima hacia/desde las puertas del autobús.
    /// </summary>
    [DisallowMultipleComponent]
    public class StopPassengerVisualizer : MonoBehaviour
    {
        private static readonly Color[] TorsoPalette =
        {
            new Color32(0x2E, 0x86, 0xDE, 255),
            new Color32(0xE6, 0x7E, 0x22, 255),
            new Color32(0x27, 0xAE, 0x60, 255),
            new Color32(0xC0, 0x39, 0x2B, 255),
            new Color32(0x8E, 0x44, 0xAD, 255),
            new Color32(0x16, 0xA0, 0x85, 255),
            new Color32(0xD4, 0xAC, 0x0D, 255),
            new Color32(0x5D, 0x6D, 0x7E, 255)
        };

        private static readonly Vector3 FrontDoorLocalPoint = new Vector3(1.035f, 0f, 2.6f);
        private static readonly Vector3 RearDoorLocalPoint = new Vector3(1.035f, 0f, -1.8f);
        private const float ArrivalDistanceThreshold = 0.05f;

        private struct TransitNpc
        {
            public LowPolyNpcVisual Visual;
            public Vector3 TargetPosition;
            public float Speed;
            public bool IsBoarding;
            public int StopIndex;
            public BusController TargetBus;
            public CoopPlayerSlot Slot;
        }

        [Header("Scene References")]
        [Tooltip("Controlador de sesión de la jornada. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        [Tooltip("Controlador del autobús. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private BusController _busController;

        [Header("NPC Visuals")]
        [Tooltip("Prefab opcional de NPC low-poly. Si es nulo se genera procedimentalmente.")]
        [SerializeField] private GameObject _npcPrefab;

        [Tooltip("Material fallback para el torso del NPC.")]
        [SerializeField] private Material _torsoMaterial;

        [Tooltip("Material fallback para la cabeza del NPC.")]
        [SerializeField] private Material _skinMaterial;

        [Header("Audio")]
        [Tooltip("Sonido de validación de tarjeta cuando un pasajero NPC termina de subir al autobús.")]
        [SerializeField] private AudioClip _passengerBoardClip;

        [Tooltip("Volumen base del sonido de validación de tarjeta al subir.")]
        [SerializeField] [Range(0f, 1f)] private float _passengerBoardVolume = 0.35f;

        [Header("Performance")]
        [SerializeField, Min(15f)] private float _stopCullDistanceMeters = 120f;

        private AudioSource _boardingAudioSource;

        private readonly Dictionary<int, List<LowPolyNpcVisual>> _waitingByStop = new Dictionary<int, List<LowPolyNpcVisual>>();
        private readonly Dictionary<int, StopZoneTrigger> _triggersByStop = new Dictionary<int, StopZoneTrigger>();
        private readonly Dictionary<int, bool> _stopVisibilityByStop = new Dictionary<int, bool>();
        private readonly List<TransitNpc> _activeTransits = new List<TransitNpc>();
        private readonly List<LowPolyNpcVisual> _pooledTransits = new List<LowPolyNpcVisual>();
        private bool _isSubscribed;
        private bool _isPopulated;
        private int _colorSeedCounter;
        private float _cullCheckTimer;

        /// <summary>Número de NPCs actualmente en desplazamiento entre acera y autobús.</summary>
        public int ActiveTransitNpcCount => _activeTransits.Count;

        /// <summary>Indica si ya se poblaron las paradas con pasajeros iniciales.</summary>
        public bool IsPopulated => _isPopulated;

        /// <summary>
        /// Devuelve el número de NPCs visibles actualmente esperando en la parada indicada.
        /// </summary>
        public int GetWaitingVisualCount(int stopIndex)
        {
            if (!_waitingByStop.TryGetValue(stopIndex, out List<LowPolyNpcVisual> list))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Enlaza manualmente las dependencias de sesión, autobús y visuales (útil para builders y tests).
        /// </summary>
        public void SetReferences(
            ShiftSessionController sessionController,
            BusController busController,
            GameObject npcPrefab = null,
            Material torsoMaterial = null,
            Material skinMaterial = null)
        {
            UnsubscribeSession();

            _sessionController = sessionController;
            _busController = busController;
            if (npcPrefab != null)
            {
                _npcPrefab = npcPrefab;
            }
            if (torsoMaterial != null)
            {
                _torsoMaterial = torsoMaterial;
            }
            if (skinMaterial != null)
            {
                _skinMaterial = skinMaterial;
            }

            SubscribeSession();
        }

        private void OnEnable()
        {
            SubscribeSession();
        }

        private void OnDisable()
        {
            UnsubscribeSession();
        }

        private void Start()
        {
            ResolveMissingReferences();
            SubscribeSession();
            InitializeVisuals();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateTransits(dt);

            _cullCheckTimer += dt;
            if (_cullCheckTimer >= 0.25f)
            {
                _cullCheckTimer = 0f;
                UpdateStopCulling();
            }
        }

        /// <summary>
        /// Busca las paradas de la escena y coloca en cada acera los NPCs en espera según el libro de pasajeros.
        /// </summary>
        public void InitializeVisuals()
        {
            ResolveMissingReferences();

            if (_sessionController == null)
            {
                return;
            }

            ClearVisuals();

            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>();
            Array.Sort(triggers, (a, b) => a.StopIndex.CompareTo(b.StopIndex));

            int routeStopCount = _sessionController.Route != null ? _sessionController.Route.StopCount : int.MaxValue;

            for (int t = 0; t < triggers.Length; t++)
            {
                StopZoneTrigger trigger = triggers[t];
                if (trigger == null)
                {
                    continue;
                }

                int stopIndex = trigger.StopIndex;
                _triggersByStop[stopIndex] = trigger;

                if (stopIndex < 0 || stopIndex >= routeStopCount)
                {
                    continue;
                }

                int waitingCount = _sessionController.GetWaitingCountAt(stopIndex);
                var waitingList = new List<LowPolyNpcVisual>(waitingCount);
                _waitingByStop[stopIndex] = waitingList;

                GetSidewalkBasis(trigger, out Vector3 anchor, out Vector3 outwardDir, out Vector3 alongDir);
                Quaternion facingRoad = Quaternion.LookRotation(-outwardDir, Vector3.up);

                const float spacing = 0.85f;
                for (int i = 0; i < waitingCount; i++)
                {
                    float lateralOffset = (i - (waitingCount - 1) * 0.5f) * spacing;
                    float depthOffset = (i % 2 == 0) ? 0f : 0.40f;
                    Vector3 spawnPos = anchor + alongDir * lateralOffset + outwardDir * depthOffset;

                    Color torsoColor = NextTorsoColor();
                    LowPolyNpcVisual npc = CreateNpcInstance($"WaitNpc_S{stopIndex}_{i}", spawnPos, facingRoad, torsoColor);
                    npc.SetMoving(false);
                    npc.SetKnockedDown(false);
                    waitingList.Add(npc);
                }

                _stopVisibilityByStop[stopIndex] = true;
            }

            _isPopulated = true;
            _cullCheckTimer = 0f;
            UpdateStopCulling();
        }

        /// <summary>
        /// Refresca la suscripcion y las colas visuales cuando la sesion pasa a cooperativo
        /// tras haberse inicializado como individual.
        /// </summary>
        public void RefreshForCooperativeSession()
        {
            UnsubscribeSession();
            ResolveMissingReferences();
            SubscribeSession();
            InitializeVisuals();
        }

        private void UpdateStopCulling()
        {
            BusController player2Bus = _sessionController != null && _sessionController.CoopRig != null
                ? _sessionController.CoopRig.Player2Bus
                : null;

            if ((_busController == null && player2Bus == null) || _waitingByStop.Count == 0)
            {
                return;
            }

            Vector3 player1Pos = _busController != null ? _busController.transform.position : transform.position;
            Vector3 player2Pos = player2Bus != null ? player2Bus.transform.position : player1Pos;
            float cullInSq = _stopCullDistanceMeters * _stopCullDistanceMeters;
            float cullOutDist = _stopCullDistanceMeters + 15f;
            float cullOutSq = cullOutDist * cullOutDist;

            foreach (KeyValuePair<int, List<LowPolyNpcVisual>> kvp in _waitingByStop)
            {
                int stopIndex = kvp.Key;
                List<LowPolyNpcVisual> list = kvp.Value;
                if (list == null || list.Count == 0)
                {
                    continue;
                }

                if (!_triggersByStop.TryGetValue(stopIndex, out StopZoneTrigger trigger) || trigger == null)
                {
                    continue;
                }

                Vector3 stopPos = trigger.transform.position;
                Vector3 delta1 = stopPos - player1Pos;
                delta1.y = 0f;
                float distSq = delta1.sqrMagnitude;
                if (player2Bus != null)
                {
                    Vector3 delta2 = stopPos - player2Pos;
                    delta2.y = 0f;
                    float player2DistSq = delta2.sqrMagnitude;
                    if (player2DistSq < distSq)
                    {
                        distSq = player2DistSq;
                    }
                }

                bool wasVisible = !_stopVisibilityByStop.TryGetValue(stopIndex, out bool storedVisible) || storedVisible;
                bool shouldBeVisible = wasVisible ? distSq <= cullOutSq : distSq <= cullInSq;
                if (shouldBeVisible == wasVisible)
                {
                    continue;
                }

                _stopVisibilityByStop[stopIndex] = shouldBeVisible;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].gameObject.activeSelf != shouldBeVisible)
                    {
                        list[i].gameObject.SetActive(shouldBeVisible);
                    }
                }
            }
        }

        /// <summary>
        /// Avanza los desplazamientos activos de NPCs entre la acera y las puertas del autobús.
        /// </summary>
        public void UpdateTransits(float deltaTime)
        {
            if (_activeTransits.Count == 0)
            {
                return;
            }

            float stepDt = Mathf.Max(0f, deltaTime);
            for (int i = _activeTransits.Count - 1; i >= 0; i--)
            {
                TransitNpc transit = _activeTransits[i];
                if (transit.Visual == null)
                {
                    _activeTransits.RemoveAt(i);
                    continue;
                }

                BusController targetBus = transit.TargetBus != null ? transit.TargetBus : _busController;
                if (transit.IsBoarding && targetBus != null)
                {
                    transit.TargetBus = targetBus;
                    transit.TargetPosition = GetFrontDoorWorldPosition(transit.StopIndex, targetBus);
                    _activeTransits[i] = transit;
                }

                Vector3 currentPos = transit.Visual.transform.position;
                Vector3 nextPos = Vector3.MoveTowards(currentPos, transit.TargetPosition, transit.Speed * stepDt);
                transit.Visual.transform.position = nextPos;

                Vector3 moveDir = transit.TargetPosition - nextPos;
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.0001f)
                {
                    transit.Visual.transform.rotation = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                }

                if (Vector3.Distance(nextPos, transit.TargetPosition) <= ArrivalDistanceThreshold)
                {
                    if (transit.IsBoarding)
                    {
                        PlayPassengerBoardAudio(transit.Slot);
                    }

                    transit.Visual.SetMoving(false);
                    transit.Visual.gameObject.SetActive(false);
                    _pooledTransits.Add(transit.Visual);
                    _activeTransits.RemoveAt(i);
                }
            }
        }

        private void HandleShiftStarted(ShiftClockSnapshot snapshot)
        {
            if (!_isPopulated)
            {
                InitializeVisuals();
            }
        }

        private void HandlePassengersBoarded(int stopIndex, BoardingResult result)
        {
            if (result.BoardedCount <= 0)
            {
                return;
            }

            Vector3 targetPos = GetFrontDoorWorldPosition(stopIndex);
            float walkSpeed = GetPassengerWalkSpeed();

            _waitingByStop.TryGetValue(stopIndex, out List<LowPolyNpcVisual> waitingList);

            for (int i = 0; i < result.BoardedCount; i++)
            {
                LowPolyNpcVisual npc = null;
                if (waitingList != null && waitingList.Count > 0)
                {
                    npc = waitingList[0];
                    waitingList.RemoveAt(0);
                }

                if (npc == null)
                {
                    Vector3 spawnPos = GetStopSidewalkAnchor(stopIndex);
                    npc = AcquireTransitNpc($"BoardNpc_S{stopIndex}_{i}", spawnPos);
                }

                npc.gameObject.SetActive(true);
                npc.SetKnockedDown(false);
                npc.SetMoving(true);

                _activeTransits.Add(new TransitNpc
                {
                    Visual = npc,
                    TargetPosition = targetPos,
                    Speed = walkSpeed,
                    IsBoarding = true,
                    StopIndex = stopIndex,
                    TargetBus = _busController,
                    Slot = CoopPlayerSlot.Player1
                });
            }
        }

        private void HandlePlayerPassengersBoarded(CoopPlayerSlot slot, int stopIndex, BoardingResult result)
        {
            if (result.BoardedCount <= 0)
            {
                return;
            }

            BusController targetBus = _sessionController != null ? _sessionController.GetPlayerBus(slot) : null;
            Vector3 targetPos = GetFrontDoorWorldPosition(stopIndex, targetBus);
            float walkSpeed = GetPassengerWalkSpeed();

            _waitingByStop.TryGetValue(stopIndex, out List<LowPolyNpcVisual> waitingList);

            for (int i = 0; i < result.BoardedCount; i++)
            {
                LowPolyNpcVisual npc = null;
                if (waitingList != null && waitingList.Count > 0)
                {
                    npc = waitingList[0];
                    waitingList.RemoveAt(0);
                }

                if (npc == null)
                {
                    Vector3 spawnPos = GetStopSidewalkAnchor(stopIndex);
                    npc = AcquireTransitNpc($"BoardNpc_S{stopIndex}_{slot}_{i}", spawnPos);
                }

                npc.gameObject.SetActive(true);
                npc.SetKnockedDown(false);
                npc.SetMoving(true);

                _activeTransits.Add(new TransitNpc
                {
                    Visual = npc,
                    TargetPosition = targetPos,
                    Speed = walkSpeed,
                    IsBoarding = true,
                    StopIndex = stopIndex,
                    TargetBus = targetBus,
                    Slot = slot
                });
            }
        }

        private void HandlePlayerPassengersAlighted(CoopPlayerSlot slot, int stopIndex, AlightingResult result)
        {
            if (result.AlightedCount <= 0)
            {
                return;
            }

            BusController targetBus = _sessionController != null ? _sessionController.GetPlayerBus(slot) : null;
            Vector3 spawnPos = GetRearDoorWorldPosition(stopIndex, targetBus);
            Vector3 sidewalkAnchor = GetStopSidewalkAnchor(stopIndex);
            Vector3 alongDir = GetStopAlongDirection(stopIndex);
            float walkSpeed = GetPassengerWalkSpeed();

            for (int i = 0; i < result.AlightedCount; i++)
            {
                float spread = (i - (result.AlightedCount - 1) * 0.5f) * 0.7f;
                Vector3 targetPos = sidewalkAnchor + alongDir * spread;

                LowPolyNpcVisual npc = AcquireTransitNpc($"AlightNpc_S{stopIndex}_{slot}_{i}", spawnPos);
                npc.transform.position = spawnPos;
                npc.SetKnockedDown(false);
                npc.SetMoving(true);
                npc.gameObject.SetActive(true);

                _activeTransits.Add(new TransitNpc
                {
                    Visual = npc,
                    TargetPosition = targetPos,
                    Speed = walkSpeed,
                    IsBoarding = false,
                    StopIndex = stopIndex,
                    TargetBus = targetBus,
                    Slot = slot
                });
            }
        }

        private void HandleCoopStopWaveReplenished(CoopStopReplenishEvent replenishEvent)
        {
            if (replenishEvent.AddedCount <= 0)
            {
                return;
            }

            int stopIndex = replenishEvent.StopIndex;
            if (!_triggersByStop.TryGetValue(stopIndex, out StopZoneTrigger trigger) || trigger == null)
            {
                return;
            }

            if (!_waitingByStop.TryGetValue(stopIndex, out List<LowPolyNpcVisual> waitingList) || waitingList == null)
            {
                waitingList = new List<LowPolyNpcVisual>();
                _waitingByStop[stopIndex] = waitingList;
            }

            GetSidewalkBasis(trigger, out Vector3 anchor, out Vector3 outwardDir, out Vector3 alongDir);
            Quaternion facingRoad = Quaternion.LookRotation(-outwardDir, Vector3.up);

            const float spacing = 0.85f;
            int startIndex = waitingList.Count;
            int totalCount = startIndex + replenishEvent.AddedCount;
            for (int i = 0; i < replenishEvent.AddedCount; i++)
            {
                int slotIndex = startIndex + i;
                float lateralOffset = (slotIndex - (totalCount - 1) * 0.5f) * spacing;
                float depthOffset = (slotIndex % 2 == 0) ? 0f : 0.40f;
                Vector3 spawnPos = anchor + alongDir * lateralOffset + outwardDir * depthOffset;

                LowPolyNpcVisual npc = AcquireTransitNpc($"WaveNpc_S{stopIndex}_{slotIndex}", spawnPos);
                npc.transform.SetPositionAndRotation(spawnPos, facingRoad);
                npc.SetMoving(false);
                npc.SetKnockedDown(false);
                npc.gameObject.SetActive(true);
                waitingList.Add(npc);
            }

            _stopVisibilityByStop[stopIndex] = true;
            UpdateStopCulling();
        }

        private void HandlePassengersAlighted(int stopIndex, AlightingResult result)
        {
            if (result.AlightedCount <= 0)
            {
                return;
            }

            Vector3 spawnPos = GetRearDoorWorldPosition(stopIndex);
            Vector3 sidewalkAnchor = GetStopSidewalkAnchor(stopIndex);
            Vector3 alongDir = GetStopAlongDirection(stopIndex);
            float walkSpeed = GetPassengerWalkSpeed();

            for (int i = 0; i < result.AlightedCount; i++)
            {
                float spread = (i - (result.AlightedCount - 1) * 0.5f) * 0.7f;
                Vector3 targetPos = sidewalkAnchor + alongDir * spread;

                LowPolyNpcVisual npc = AcquireTransitNpc($"AlightNpc_S{stopIndex}_{i}", spawnPos);
                npc.transform.position = spawnPos;
                npc.SetKnockedDown(false);
                npc.SetMoving(true);
                npc.gameObject.SetActive(true);

                _activeTransits.Add(new TransitNpc
                {
                    Visual = npc,
                    TargetPosition = targetPos,
                    Speed = walkSpeed,
                    IsBoarding = false
                });
            }
        }

        private void PlayPassengerBoardAudio(CoopPlayerSlot slot)
        {
            if (!Application.isPlaying || _passengerBoardClip == null)
            {
                return;
            }

            bool isLan = _sessionController != null && _sessionController.IsLanMode;
            if (isLan && slot != _sessionController.LocalPlayerSlot)
            {
                return;
            }

            if (_boardingAudioSource == null)
            {
                _boardingAudioSource = gameObject.AddComponent<AudioSource>();
                _boardingAudioSource.playOnAwake = false;
                _boardingAudioSource.loop = false;
            }

            if (isLan)
            {
                _boardingAudioSource.spatialBlend = 0f;
                _boardingAudioSource.panStereo = 0f;
            }
            else
            {
                bool isCooperative = _sessionController != null && _sessionController.IsCooperativeMode;
                _boardingAudioSource.spatialBlend = 0.25f;
                _boardingAudioSource.panStereo = isCooperative
                    ? (slot == CoopPlayerSlot.Player2 ? CoopRuntimeRig.P2StereoPan : CoopRuntimeRig.P1StereoPan)
                    : 0f;
            }

            _boardingAudioSource.PlayOneShot(_passengerBoardClip, _passengerBoardVolume * CareerManager.ActiveSfxVolume);
        }

        private void ResolveMissingReferences()
        {
            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            if (_busController == null)
            {
                if (_sessionController != null && _sessionController.BusController != null)
                {
                    _busController = _sessionController.BusController;
                }
                else
                {
                    _busController = FindAnyObjectByType<BusController>();
                }
            }
        }

        private void SubscribeSession()
        {
            if (_isSubscribed || _sessionController == null)
            {
                return;
            }

            _sessionController.OnShiftStarted += HandleShiftStarted;

            if (_sessionController.IsCooperativeMode)
            {
                _sessionController.OnPlayerPassengersBoarded += HandlePlayerPassengersBoarded;
                _sessionController.OnPlayerPassengersAlighted += HandlePlayerPassengersAlighted;
                _sessionController.OnCoopStopWaveReplenished += HandleCoopStopWaveReplenished;
            }
            else
            {
                _sessionController.OnPassengersBoarded += HandlePassengersBoarded;
                _sessionController.OnPassengersAlighted += HandlePassengersAlighted;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeSession()
        {
            if (!_isSubscribed || _sessionController == null)
            {
                _isSubscribed = false;
                return;
            }

            _sessionController.OnShiftStarted -= HandleShiftStarted;
            _sessionController.OnPassengersBoarded -= HandlePassengersBoarded;
            _sessionController.OnPassengersAlighted -= HandlePassengersAlighted;
            _sessionController.OnPlayerPassengersBoarded -= HandlePlayerPassengersBoarded;
            _sessionController.OnPlayerPassengersAlighted -= HandlePlayerPassengersAlighted;
            _sessionController.OnCoopStopWaveReplenished -= HandleCoopStopWaveReplenished;
            _isSubscribed = false;
        }

        private LowPolyNpcVisual AcquireTransitNpc(string name, Vector3 position)
        {
            for (int i = _pooledTransits.Count - 1; i >= 0; i--)
            {
                LowPolyNpcVisual pooled = _pooledTransits[i];
                _pooledTransits.RemoveAt(i);
                if (pooled != null)
                {
                    pooled.transform.position = position;
                    pooled.SetTorsoColor(NextTorsoColor());
                    return pooled;
                }
            }

            return CreateNpcInstance(name, position, Quaternion.identity, NextTorsoColor());
        }

        private LowPolyNpcVisual CreateNpcInstance(string name, Vector3 position, Quaternion rotation, Color torsoColor)
        {
            GameObject go;
            if (_npcPrefab != null)
            {
                go = Instantiate(_npcPrefab, position, rotation, transform);
                go.name = name;
            }
            else
            {
                go = LowPolyNpcVisual.CreateBasicLowPolyNpc(name, transform, _torsoMaterial, _skinMaterial, torsoColor);
                go.transform.position = position;
                go.transform.rotation = rotation;
            }

            LowPolyNpcVisual visual = go.GetComponent<LowPolyNpcVisual>();
            if (visual == null)
            {
                visual = go.AddComponent<LowPolyNpcVisual>();
            }

            visual.SetTorsoColor(torsoColor);
            return visual;
        }

        private void ClearVisuals()
        {
            foreach (List<LowPolyNpcVisual> list in _waitingByStop.Values)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DestroyObjectSafe(list[i]);
                }
            }
            _waitingByStop.Clear();

            for (int i = 0; i < _activeTransits.Count; i++)
            {
                DestroyObjectSafe(_activeTransits[i].Visual);
            }
            _activeTransits.Clear();

            for (int i = 0; i < _pooledTransits.Count; i++)
            {
                DestroyObjectSafe(_pooledTransits[i]);
            }
            _pooledTransits.Clear();
            _triggersByStop.Clear();
            _stopVisibilityByStop.Clear();
            _isPopulated = false;
        }

        private static void DestroyObjectSafe(LowPolyNpcVisual visual)
        {
            if (visual == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(visual.gameObject);
            }
            else
            {
                DestroyImmediate(visual.gameObject);
            }
        }

        private Vector3 GetFrontDoorWorldPosition(int stopIndex) =>
            GetFrontDoorWorldPosition(stopIndex, _busController);

        private Vector3 GetFrontDoorWorldPosition(int stopIndex, BusController bus)
        {
            if (bus != null)
            {
                return bus.transform.TransformPoint(FrontDoorLocalPoint);
            }

            return GetStopSidewalkAnchor(stopIndex);
        }

        private Vector3 GetRearDoorWorldPosition(int stopIndex) =>
            GetRearDoorWorldPosition(stopIndex, _busController);

        private Vector3 GetRearDoorWorldPosition(int stopIndex, BusController bus)
        {
            if (bus != null)
            {
                return bus.transform.TransformPoint(RearDoorLocalPoint);
            }

            return GetStopSidewalkAnchor(stopIndex);
        }

        private Vector3 GetStopSidewalkAnchor(int stopIndex)
        {
            if (_triggersByStop.TryGetValue(stopIndex, out StopZoneTrigger trigger) && trigger != null)
            {
                GetSidewalkBasis(trigger, out Vector3 anchor, out _, out _);
                return anchor;
            }

            return _busController != null ? _busController.transform.position : transform.position;
        }

        private Vector3 GetStopAlongDirection(int stopIndex)
        {
            if (_triggersByStop.TryGetValue(stopIndex, out StopZoneTrigger trigger) && trigger != null)
            {
                GetSidewalkBasis(trigger, out _, out _, out Vector3 alongDir);
                return alongDir;
            }

            return Vector3.forward;
        }

        private static void GetSidewalkBasis(
            StopZoneTrigger trigger,
            out Vector3 anchor,
            out Vector3 outwardDir,
            out Vector3 alongDir)
        {
            Transform curb = trigger.CurbMarker;
            if (curb != null)
            {
                Vector3 referenceCenter = trigger.transform.parent != null
                    ? trigger.transform.parent.position
                    : trigger.transform.position;

                Vector3 delta = curb.position - referenceCenter;
                delta.y = 0f;

                outwardDir = delta.sqrMagnitude > 0.01f ? delta.normalized : curb.right;
                outwardDir.y = 0f;
                if (outwardDir.sqrMagnitude < 0.0001f)
                {
                    outwardDir = Vector3.right;
                }
                outwardDir.Normalize();

                alongDir = Vector3.Cross(Vector3.up, outwardDir).normalized;
                anchor = new Vector3(curb.position.x, curb.position.y - 0.15f, curb.position.z) + outwardDir * 1.1f;
            }
            else
            {
                outwardDir = trigger.transform.right;
                outwardDir.y = 0f;
                if (outwardDir.sqrMagnitude < 0.0001f)
                {
                    outwardDir = Vector3.right;
                }
                outwardDir.Normalize();

                alongDir = Vector3.Cross(Vector3.up, outwardDir).normalized;
                anchor = trigger.transform.position;
            }
        }

        private float GetPassengerWalkSpeed()
        {
            if (_sessionController != null && _sessionController.GameplayTuning != null)
            {
                return (float)_sessionController.GameplayTuning.Pedestrians.PassengerWalkSpeedMetersPerSecond;
            }

            return (float)PedestrianTuning.Default.PassengerWalkSpeedMetersPerSecond;
        }

        private Color NextTorsoColor()
        {
            Color color = TorsoPalette[_colorSeedCounter % TorsoPalette.Length];
            _colorSeedCounter++;
            return color;
        }
    }
}
