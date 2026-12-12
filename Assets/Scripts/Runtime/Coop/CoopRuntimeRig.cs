using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Net;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Stops;
using CampusBusDriver.Runtime.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusBusDriver.Runtime.Coop
{
    /// <summary>
    /// Construye y mantiene el rig de una jornada cooperativa a pantalla dividida:
    /// segundo autobús, segunda cámara, asignación de dispositivos y mezcla de audio por jugador.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoopRuntimeRig : MonoBehaviour
    {
        /// <summary>Pan estéreo del primer jugador.</summary>
        public const float P1StereoPan = -0.45f;

        /// <summary>Pan estéreo del segundo jugador.</summary>
        public const float P2StereoPan = 0.45f;

        /// <summary>Indice de parada por defecto para el spawn del segundo autobús.</summary>
        public const int P2DefaultSpawnStopIndex = 12;

        /// <summary>Viewport del primer jugador (mitad izquierda).</summary>
        public static readonly Rect P1ViewportRect = new Rect(0f, 0f, 0.5f, 1f);

        /// <summary>Viewport del segundo jugador (mitad derecha).</summary>
        public static readonly Rect P2ViewportRect = new Rect(0.5f, 0f, 0.5f, 1f);

        private const float CurbOffsetMeters = 2.5f;
        private const float BusGroundOffsetMeters = 0.49f;

        private ShiftSessionController _session;
        private SessionPlayMode _requestedMode = SessionPlayMode.SinglePlayer;
        private Func<IReadOnlyList<Gamepad>> _gamepadsProvider;

        private bool _isCooperative;
        private CoopInputAssignmentPlan _assignmentPlan;
        private GameObject _player2Root;
        private BusController _player2Bus;
        private BusDoorController _player2DoorController;
        private BusOccupancyDynamics _player2OccupancyDynamics;
        private BusCollisionMonitor _player2CollisionMonitor;
        private BusCosmeticsVisualizer _player2CosmeticsVisualizer;
        private BusInputReader _player2Input;
        private CameraFollow _player2Camera;

        /// <summary>Indica si el rig se encuentra en modo cooperativo activo.</summary>
        public bool IsCooperative => _isCooperative;

        /// <summary>Variante cooperativa activa (individual, pantalla dividida o red local).</summary>
        public CoopPlayVariant ActiveVariant { get; private set; } = CoopPlayVariant.None;

        /// <summary>Indica si la cooperacion se resuelve por red local.</summary>
        public bool IsLanMode =>
            ActiveVariant == CoopPlayVariant.LanHost || ActiveVariant == CoopPlayVariant.LanClient;

        /// <summary>Franja del jugador local en la sesion.</summary>
        public CoopPlayerSlot LocalPlayerSlot { get; private set; } = CoopPlayerSlot.Player1;

        /// <summary>Franja del jugador remoto en la sesion.</summary>
        public CoopPlayerSlot RemotePlayerSlot => LocalPlayerSlot == CoopPlayerSlot.Player1
            ? CoopPlayerSlot.Player2
            : CoopPlayerSlot.Player1;

        /// <summary>Autobus controlado localmente.</summary>
        public BusController LocalBus { get; private set; }

        /// <summary>Autobus remoto representado como proxy.</summary>
        public BusController RemoteBus { get; private set; }

        /// <summary>Interpolador del autobus remoto, si existe.</summary>
        public LanRemoteBusInterpolator RemoteBusInterpolator { get; private set; }

        /// <summary>Plan de asignación de dispositivos resuelto para la sesión.</summary>
        public CoopInputAssignmentPlan AssignmentPlan => _assignmentPlan;

        /// <summary>Autobús del primer jugador.</summary>
        public BusController Player1Bus => _session != null ? _session.BusController : null;

        /// <summary>Autobús del segundo jugador.</summary>
        public BusController Player2Bus => _player2Bus;

        /// <summary>Controlador de puertas del primer jugador.</summary>
        public BusDoorController Player1DoorController => _session != null ? _session.DoorController : null;

        /// <summary>Controlador de puertas del segundo jugador.</summary>
        public BusDoorController Player2DoorController => _player2DoorController;

        /// <summary>Dinámica de ocupación del primer jugador.</summary>
        public BusOccupancyDynamics Player1OccupancyDynamics => _session != null ? _session.OccupancyDynamics : null;

        /// <summary>Dinámica de ocupación del segundo jugador.</summary>
        public BusOccupancyDynamics Player2OccupancyDynamics => _player2OccupancyDynamics;

        /// <summary>Monitor de colisiones del primer jugador.</summary>
        public BusCollisionMonitor Player1CollisionMonitor => _session != null ? _session.CollisionMonitor : null;

        /// <summary>Monitor de colisiones del segundo jugador.</summary>
        public BusCollisionMonitor Player2CollisionMonitor => _player2CollisionMonitor;

        /// <summary>Visualizador de cosméticos del primer jugador.</summary>
        public BusCosmeticsVisualizer Player1CosmeticsVisualizer => _session != null ? _session.CosmeticsVisualizer : null;

        /// <summary>Visualizador de cosméticos del segundo jugador.</summary>
        public BusCosmeticsVisualizer Player2CosmeticsVisualizer => _player2CosmeticsVisualizer;

        /// <summary>Lector de entrada del primer jugador.</summary>
        public BusInputReader Player1Input { get; private set; }

        /// <summary>Lector de entrada del segundo jugador.</summary>
        public BusInputReader Player2Input => _player2Input;

        /// <summary>Cámara del primer jugador.</summary>
        public CameraFollow Player1Camera { get; private set; }

        /// <summary>Cámara del segundo jugador.</summary>
        public CameraFollow Player2Camera => _player2Camera;

        private void OnEnable()
        {
            InputSystem.onDeviceChange -= HandleInputDeviceChange;
            InputSystem.onDeviceChange += HandleInputDeviceChange;
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= HandleInputDeviceChange;
        }

        /// <summary>
        /// Inicializa el rig para la sesión indicada, degradando a individual cuando no hay mandos suficientes.
        /// </summary>
        /// <returns><c>true</c> si el modo cooperativo queda activo.</returns>
        public bool InitializeForSession(
            ShiftSessionController session,
            SessionPlayMode requestedMode,
            Func<IReadOnlyList<Gamepad>> gamepadsProvider = null)
        {
            _session = session;
            _requestedMode = requestedMode;
            _gamepadsProvider = gamepadsProvider;

            ClearPlayer2Rig();

            BusController player1Bus = session != null ? session.BusController : null;
            if (player1Bus == null)
            {
                _isCooperative = false;
                ActiveVariant = CoopPlayVariant.None;
                LocalPlayerSlot = CoopPlayerSlot.Player1;
                LocalBus = null;
                RemoteBus = null;
                RemoteBusInterpolator = null;
                return false;
            }

            int connectedCount = GetConnectedGamepadCount();
            SessionPlayMode effectiveMode = CoopInputAssignmentResolver.SanitizeRequestedMode(requestedMode, connectedCount);
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(connectedCount);
            _assignmentPlan = plan;

            Player1Input = session.InputReader != null
                ? session.InputReader
                : player1Bus.GetComponent<BusInputReader>();
            Player1Camera = session.CameraFollow;

            if (effectiveMode != SessionPlayMode.Cooperative || !plan.IsCoopAvailable)
            {
                ApplySinglePlayerSetup(player1Bus);
                _isCooperative = false;
                ActiveVariant = CoopPlayVariant.None;
                LocalPlayerSlot = CoopPlayerSlot.Player1;
                LocalBus = player1Bus;
                RemoteBus = null;
                RemoteBusInterpolator = null;
                return false;
            }

            ApplyPlayer1Setup(player1Bus, plan);
            SpawnPlayer2(player1Bus, plan);
            CreatePlayer2Camera(plan);

            PauseMenuController pauseMenu = FindAnyObjectByType<PauseMenuController>();
            pauseMenu?.ConfigureCoopParticipants(plan, _player2Camera, _player2Input);

            _isCooperative = true;
            ActiveVariant = CoopPlayVariant.SplitScreen;
            LocalPlayerSlot = CoopPlayerSlot.Player1;
            LocalBus = player1Bus;
            RemoteBus = _player2Bus;
            RemoteBusInterpolator = null;
            return true;
        }

        /// <summary>
        /// Inicializa el rig para una jornada cooperativa por red local, sin mando local obligatorio
        /// y sin segunda camara de pantalla dividida.
        /// </summary>
        public bool InitializeForLanSession(
            ShiftSessionController session,
            CoopPlayVariant variant,
            LanLobbyStateSnapshot lobbyState)
        {
            if (session == null ||
                (variant != CoopPlayVariant.LanHost && variant != CoopPlayVariant.LanClient))
            {
                return false;
            }

            BusController player1Bus = session.BusController;
            if (player1Bus == null)
            {
                return false;
            }

            _session = session;
            _requestedMode = SessionPlayMode.Cooperative;
            _gamepadsProvider = null;
            ClearPlayer2Rig();

            Player1Input = session.InputReader != null
                ? session.InputReader
                : player1Bus.GetComponent<BusInputReader>();
            Player1Camera = session.CameraFollow;

            SpawnLanPlayer2(player1Bus);

            if (_player2Bus == null)
            {
                _isCooperative = false;
                ActiveVariant = CoopPlayVariant.None;
                return false;
            }

            if (Player1Camera != null)
            {
                Player1Camera.ClearCoopAssignment();
                UnityEngine.Camera player1CameraComponent = Player1Camera.GetComponent<UnityEngine.Camera>();
                if (player1CameraComponent != null)
                {
                    player1CameraComponent.rect = new Rect(0f, 0f, 1f, 1f);
                }
            }

            if (variant == CoopPlayVariant.LanHost)
            {
                LocalPlayerSlot = CoopPlayerSlot.Player1;
                LocalBus = player1Bus;
                RemoteBus = _player2Bus;

                Player1Input?.ClearCoopAssignment();
                if (Player1Camera != null)
                {
                    Player1Camera.Target = player1Bus.transform;
                }

                _player2Bus.SetRemoteProxyMode(true);
                _player2DoorController?.SetRemoteProxyMode(true);
                RemoteBusInterpolator = EnsureRemoteInterpolator(
                    _player2Bus,
                    CoopPlayerSlot.Player2,
                    _player2DoorController);
                ApplyRemoteCosmeticsFromDto(_player2CosmeticsVisualizer, lobbyState.GuestLoadout);
            }
            else
            {
                LocalPlayerSlot = CoopPlayerSlot.Player2;
                LocalBus = _player2Bus;
                RemoteBus = player1Bus;

                _player2Input?.ClearCoopAssignment();
                ApplyPlayer2Progression();

                if (Player1Camera != null)
                {
                    Player1Camera.Target = _player2Bus.transform;
                    Player1Camera.SnapToTarget();
                }

                player1Bus.SetRemoteProxyMode(true);
                session.DoorController?.SetRemoteProxyMode(true);
                RemoteBusInterpolator = EnsureRemoteInterpolator(
                    player1Bus,
                    CoopPlayerSlot.Player1,
                    session.DoorController);
                ApplyRemoteCosmeticsFromDto(
                    session.CosmeticsVisualizer != null
                        ? session.CosmeticsVisualizer
                        : player1Bus.GetComponent<BusCosmeticsVisualizer>(),
                    lobbyState.HostLoadout);
            }

            ConfigureLanAudioForVariant(variant, player1Bus, session);

            _isCooperative = true;
            ActiveVariant = variant;
            return true;
        }

        private void ConfigureLanAudioForVariant(
            CoopPlayVariant variant,
            BusController player1Bus,
            ShiftSessionController session)
        {
            BusController localBus;
            BusController remoteBus;
            BusDoorController localDoor;
            BusDoorController remoteDoor;
            BusCollisionMonitor localCollision;
            BusCollisionMonitor remoteCollision;

            if (variant == CoopPlayVariant.LanHost)
            {
                localBus = player1Bus;
                remoteBus = _player2Bus;
                localDoor = session.DoorController;
                remoteDoor = _player2DoorController;
                localCollision = session.CollisionMonitor;
                remoteCollision = _player2CollisionMonitor;
            }
            else
            {
                localBus = _player2Bus;
                remoteBus = player1Bus;
                localDoor = _player2DoorController;
                remoteDoor = session.DoorController;
                localCollision = _player2CollisionMonitor;
                remoteCollision = session.CollisionMonitor;
            }

            if (localBus != null)
            {
                localBus.ConfigureCoopAudio(0f, false, 1f);
                localBus.UseSessionHornSubscription = true;
            }

            localDoor?.ConfigureCoopAudio(0f, false);
            localCollision?.SetRemoteProxyMode(false);
            localCollision?.ConfigureCoopAudio(0f, false);

            remoteBus?.ConfigureLanRemoteProximityAudio();
            remoteDoor?.ConfigureLanRemoteProximityAudio();
            remoteCollision?.SetRemoteProxyMode(true);
            remoteCollision?.ConfigureLanRemoteProximityAudio();
        }

        private void SpawnLanPlayer2(BusController player1Bus)
        {
            ResolveSpawnPose(player1Bus, out Vector3 spawnPosition, out Quaternion spawnRotation);

            GameObject player2Root = Instantiate(player1Bus.gameObject, spawnPosition, spawnRotation);
            player2Root.name = "Bus_P2";
            player2Root.SetActive(false);

            _player2Root = player2Root;
            _player2Bus = player2Root.GetComponent<BusController>();
            _player2Input = player2Root.GetComponent<BusInputReader>();
            if (_player2Input == null)
            {
                _player2Input = player2Root.AddComponent<BusInputReader>();
            }

            if (_player2Bus == null)
            {
                return;
            }

            _player2Bus.UseSessionHornSubscription = false;
            _player2DoorController = player2Root.GetComponent<BusDoorController>();
            _player2OccupancyDynamics = player2Root.GetComponent<BusOccupancyDynamics>();
            _player2CollisionMonitor = player2Root.GetComponent<BusCollisionMonitor>();
            _player2CosmeticsVisualizer = player2Root.GetComponent<BusCosmeticsVisualizer>();

            if (_player2OccupancyDynamics != null)
            {
                _player2OccupancyDynamics.SetBusController(_player2Bus);
            }

            _player2Bus.TeleportAndResetPhysics(spawnPosition, spawnRotation);

            if (player1Bus.gameObject.layer != player2Root.layer)
            {
                Physics.IgnoreLayerCollision(player1Bus.gameObject.layer, player2Root.layer, false);
            }

            player2Root.SetActive(true);

            _player2Bus.InputReader = _player2Input;
            _player2DoorController?.SetInputReader(_player2Input);
            _player2DoorController?.SetBusController(_player2Bus);
        }

        private static LanRemoteBusInterpolator EnsureRemoteInterpolator(
            BusController bus,
            CoopPlayerSlot slot,
            BusDoorController doorController)
        {
            if (bus == null)
            {
                return null;
            }

            LanRemoteBusInterpolator interpolator = bus.GetComponent<LanRemoteBusInterpolator>();
            if (interpolator == null)
            {
                interpolator = bus.gameObject.AddComponent<LanRemoteBusInterpolator>();
            }

            interpolator.Configure(slot, bus, doorController);
            return interpolator;
        }

        private static void ApplyRemoteCosmeticsFromDto(
            BusCosmeticsVisualizer visualizer,
            LanPlayerLoadoutDto loadout)
        {
            if (visualizer == null)
            {
                return;
            }

            CosmeticCatalog catalog = CosmeticCatalog.CreateDefault();
            catalog.TryGetById(loadout.BusPaintId, out CosmeticItemDefinition paint);
            catalog.TryGetById(loadout.BusAccessoryId, out CosmeticItemDefinition accessory);
            visualizer.ApplyCosmetics(paint, accessory);
        }

        /// <summary>
        /// Recalcula la asignacion de dispositivos y la re-aplica en caliente a ambos jugadores
        /// sin destruir ni crear autobuses, camaras o lectores de entrada.
        /// </summary>
        public void ReapplyInputAssignments()
        {
            int connectedCount = GetConnectedGamepadCount();
            CoopInputAssignmentPlan plan = CoopInputAssignmentResolver.Resolve(connectedCount);
            _assignmentPlan = plan;

            if (!_isCooperative || _player2Bus == null || !plan.IsCoopAvailable)
            {
                return;
            }

            Player1Input?.ApplyCoopAssignment(plan.Player1);
            _player2Input?.ApplyCoopAssignment(plan.Player2);
            Player1Camera?.ApplyCoopAssignment(plan.Player1);
            _player2Camera?.ApplyCoopAssignment(plan.Player2);

            PauseMenuController pauseMenu = FindAnyObjectByType<PauseMenuController>();
            pauseMenu?.ConfigureCoopParticipants(plan, _player2Camera, _player2Input);
        }

        private void ApplySinglePlayerSetup(BusController player1Bus)
        {
            Player1Input?.ClearCoopAssignment();
            Player1Camera?.ClearCoopAssignment();

            if (Player1Camera != null)
            {
                UnityEngine.Camera camera = Player1Camera.GetComponent<UnityEngine.Camera>();
                if (camera != null)
                {
                    camera.rect = new Rect(0f, 0f, 1f, 1f);
                }
            }

            player1Bus.ConfigureCoopAudio(0f, false, engineVolumeScale: 1f);
            _session?.DoorController?.ConfigureCoopAudio(0f, false);
            _session?.CollisionMonitor?.ConfigureCoopAudio(0f, false);

            PauseMenuController pauseMenu = FindAnyObjectByType<PauseMenuController>();
            pauseMenu?.ClearCoopParticipants();
        }

        private void ApplyPlayer1Setup(BusController player1Bus, CoopInputAssignmentPlan plan)
        {
            Player1Input?.ApplyCoopAssignment(plan.Player1);

            if (Player1Camera != null)
            {
                Player1Camera.ApplyCoopAssignment(plan.Player1);
                Player1Camera.ConfigureSplitScreenViewport(P1ViewportRect, false);
            }

            player1Bus.ConfigureCoopAudio(P1StereoPan, true);
            _session?.DoorController?.ConfigureCoopAudio(P1StereoPan, true);
            _session?.CollisionMonitor?.ConfigureCoopAudio(P1StereoPan, true);
        }

        private void SpawnPlayer2(BusController player1Bus, CoopInputAssignmentPlan plan)
        {
            ResolveSpawnPose(player1Bus, out Vector3 spawnPosition, out Quaternion spawnRotation);

            GameObject player2Root = Instantiate(player1Bus.gameObject, spawnPosition, spawnRotation);
            player2Root.name = "Bus_P2";
            player2Root.SetActive(false);

            _player2Root = player2Root;
            _player2Bus = player2Root.GetComponent<BusController>();
            _player2Input = player2Root.GetComponent<BusInputReader>();
            if (_player2Input == null)
            {
                _player2Input = player2Root.AddComponent<BusInputReader>();
            }

            if (_player2Bus == null)
            {
                return;
            }

            _player2Input.ApplyCoopAssignment(plan.Player2);
            _player2Bus.UseSessionHornSubscription = false;

            _player2DoorController = player2Root.GetComponent<BusDoorController>();
            _player2OccupancyDynamics = player2Root.GetComponent<BusOccupancyDynamics>();
            _player2CollisionMonitor = player2Root.GetComponent<BusCollisionMonitor>();
            _player2CosmeticsVisualizer = player2Root.GetComponent<BusCosmeticsVisualizer>();

            if (_player2OccupancyDynamics != null)
            {
                _player2OccupancyDynamics.SetBusController(_player2Bus);
            }

            _player2Bus.TeleportAndResetPhysics(spawnPosition, spawnRotation);
            _player2Bus.ConfigureCoopAudio(P2StereoPan, true);
            _player2DoorController?.ConfigureCoopAudio(P2StereoPan, true);
            _player2CollisionMonitor?.ConfigureCoopAudio(P2StereoPan, true);

            ApplyPlayer2Progression();

            if (player1Bus.gameObject.layer != player2Root.layer)
            {
                Physics.IgnoreLayerCollision(player1Bus.gameObject.layer, player2Root.layer, false);
            }

            // Se reactiva antes de re-enlazar lectores para que OnEnable registre una unica suscripcion
            // y SetInputReader reemplace la existente sin duplicarla.
            player2Root.SetActive(true);

            _player2Bus.InputReader = _player2Input;
            _player2DoorController?.SetInputReader(_player2Input);
            _player2DoorController?.SetBusController(_player2Bus);
        }

        private void ApplyPlayer2Progression()
        {
            if (_session == null || _player2Bus == null)
            {
                return;
            }

            AppliedUpgradeModifiers modifiers = _session.ActiveUpgradeModifiers;
            if (_player2OccupancyDynamics != null)
            {
                _player2OccupancyDynamics.SetUpgradeModifiers(modifiers);
            }
            else
            {
                _player2Bus.ApplyUpgradeModifiers(
                    (float)modifiers.GetSteeringResponsivenessMultiplier(0.0),
                    (float)modifiers.GetTopSpeedMultiplier(0.0),
                    (float)modifiers.AccelerationMultiplier);
            }

            _player2CosmeticsVisualizer?.ApplyLoadout(_session.EconomyProfile?.Cosmetics);

            CareerManager career = FindAnyObjectByType<CareerManager>();
            if (career != null && career.Settings != null && _player2Input != null)
            {
                _player2Input.InvertSteering = career.Settings.InverseSteering;
            }
        }

        private void CreatePlayer2Camera(CoopInputAssignmentPlan plan)
        {
            if (Player1Camera == null || _player2Bus == null)
            {
                return;
            }

            GameObject cameraObject = Instantiate(
                Player1Camera.gameObject,
                Player1Camera.transform.position,
                Player1Camera.transform.rotation);
            cameraObject.name = "Main Camera P2";

            _player2Camera = cameraObject.GetComponent<CameraFollow>();
            if (_player2Camera == null)
            {
                _player2Camera = cameraObject.AddComponent<CameraFollow>();
            }

            _player2Camera.Target = _player2Bus.transform;
            _player2Camera.ApplyCoopAssignment(plan.Player2);
            _player2Camera.ConfigureSplitScreenViewport(P2ViewportRect, true);

            CareerManager career = FindAnyObjectByType<CareerManager>();
            if (career != null && career.Settings != null)
            {
                _player2Camera.ApplySensitivityMultiplier(career.Settings.CameraSensitivity);
                _player2Camera.ApplyGamepadSensitivityMultiplier(career.Settings.GamepadCameraSensitivity);
            }

            _player2Camera.SnapToTarget();
        }

        private void ResolveSpawnPose(
            BusController player1Bus,
            out Vector3 spawnPosition,
            out Quaternion spawnRotation)
        {
            Transform player1Transform = player1Bus.transform;
            StopZoneTrigger spawnTrigger = FindStopTrigger(P2DefaultSpawnStopIndex);

            if (spawnTrigger != null)
            {
                Transform triggerTransform = spawnTrigger.transform;
                Vector3 basePosition = triggerTransform.position;

                if (spawnTrigger.CurbMarker != null)
                {
                    Vector3 curbPosition = spawnTrigger.CurbMarker.position;
                    basePosition = new Vector3(curbPosition.x, basePosition.y, curbPosition.z) -
                                   (triggerTransform.right * CurbOffsetMeters);
                }

                float targetY = basePosition.y + BusGroundOffsetMeters;
                Vector3 rayOrigin = new Vector3(basePosition.x, basePosition.y + 8f, basePosition.z);
                if (Physics.Raycast(
                        rayOrigin,
                        Vector3.down,
                        out RaycastHit hit,
                        40f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                {
                    targetY = hit.point.y + BusGroundOffsetMeters;
                }

                spawnPosition = new Vector3(basePosition.x, targetY, basePosition.z);
                spawnRotation = triggerTransform.rotation;
                return;
            }

            spawnPosition = player1Transform.position + player1Transform.right * 5f;
            spawnRotation = player1Transform.rotation;
        }

        private static StopZoneTrigger FindStopTrigger(int stopIndex)
        {
            StopZoneTrigger[] triggers = FindObjectsByType<StopZoneTrigger>(FindObjectsInactive.Include);

            for (int i = 0; i < triggers.Length; i++)
            {
                StopZoneTrigger trigger = triggers[i];
                if (trigger != null && trigger.StopIndex == stopIndex)
                {
                    return trigger;
                }
            }

            return null;
        }

        private int GetConnectedGamepadCount()
        {
            if (_gamepadsProvider != null)
            {
                IReadOnlyList<Gamepad> provided = _gamepadsProvider();
                return provided != null ? provided.Count : 0;
            }

            return Gamepad.all.Count;
        }

        private void HandleInputDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (IsLanMode)
            {
                return;
            }

            if (!(device is Gamepad) || _session == null)
            {
                return;
            }

            if (change != InputDeviceChange.Added &&
                change != InputDeviceChange.Removed &&
                change != InputDeviceChange.Disconnected &&
                change != InputDeviceChange.Reconnected &&
                change != InputDeviceChange.Enabled &&
                change != InputDeviceChange.Disabled)
            {
                return;
            }

            if (_isCooperative && _player2Bus != null)
            {
                ReapplyInputAssignments();
                return;
            }

            InitializeForSession(_session, _requestedMode, _gamepadsProvider);
        }

        private void ClearPlayer2Rig()
        {
            if (_player2Root != null)
            {
                _player2Root.SetActive(false);
                Destroy(_player2Root);
                _player2Root = null;
            }

            if (_player2Camera != null)
            {
                _player2Camera.gameObject.SetActive(false);
                Destroy(_player2Camera.gameObject);
                _player2Camera = null;
            }

            _player2Bus = null;
            _player2DoorController = null;
            _player2OccupancyDynamics = null;
            _player2CollisionMonitor = null;
            _player2CosmeticsVisualizer = null;
            _player2Input = null;
        }
    }
}
