using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Shift;
using UnityEngine;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>
    /// Orquesta el lobby cooperativo LAN: une la maquina de estados pura con el
    /// transporte de sockets y expone eventos de red al resto del runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LanNetworkSessionManager : MonoBehaviour
    {
        private const double BeaconIntervalSeconds = 1.0;
        private const double BeaconExpirySeconds = 4.0;

        private static readonly IReadOnlyList<LanDiscoveryBeacon> EmptyRooms = Array.Empty<LanDiscoveryBeacon>();

        private readonly List<LanDiscoveryBeacon> _discoveredRooms = new List<LanDiscoveryBeacon>(4);
        private readonly List<double> _discoveredSeenAt = new List<double>(4);

        private ILanTransport _transport;
        private ILanLobbyStateMachine _lobby;
        private Func<double> _clockProvider;
        private IReadOnlyList<LanDiscoveryBeacon> _discoveredSnapshot = EmptyRooms;
        private LanLobbyStateSnapshot _lobbyState;

        private bool _isActive;
        private bool _isScanning;
        private bool _sessionStarted;
        private bool _disconnectRaised;
        private bool _disposed;

        private double _lastPacketTime;
        private double _lastHeartbeatTime;
        private double _lastBeaconTime = double.NegativeInfinity;
        private double _currentTickTime;
        private long _heartbeatSequence;

        private string _hostName = string.Empty;
        private string _hostIp = string.Empty;
        private int _tcpPort = LanNetworkDefaults.DefaultTcpPort;
        private int _udpPort = LanNetworkDefaults.DefaultUdpPort;
        private int _discoveryPort = LanNetworkDefaults.DefaultDiscoveryPort;

        /// <summary>Instancia activa, si existe.</summary>
        public static LanNetworkSessionManager Instance { get; private set; }

        /// <summary>Indica si hay una sesion LAN activa.</summary>
        public bool IsLanActive => _isActive;

        /// <summary>Indica si se ha recibido una senal de jugador listo para la cuenta atras y aun no se ha consumido.</summary>
        public bool HasPendingRemoteCountdownReady { get; private set; }

        /// <summary>Consume la senal pendiente de jugador listo y devuelve si estaba activa.</summary>
        public bool ConsumePendingRemoteCountdownReady()
        {
            bool pending = HasPendingRemoteCountdownReady;
            HasPendingRemoteCountdownReady = false;
            return pending;
        }

        /// <summary>Rol actual de la sesion LAN.</summary>
        public CoopPlayVariant Role => _lobbyState.Role;

        /// <summary>Ultima instantanea conocida del lobby.</summary>
        public LanLobbyStateSnapshot LobbyState => _lobbyState;

        /// <summary>Salas descubiertas y vigentes.</summary>
        public IReadOnlyList<LanDiscoveryBeacon> DiscoveredRooms => _discoveredSnapshot;

        /// <summary>Se dispara al cambiar el estado del lobby.</summary>
        public event Action<LanLobbyStateSnapshot> OnLobbyStateChanged;

        /// <summary>Se dispara al actualizarse la lista de salas descubiertas.</summary>
        public event Action<IReadOnlyList<LanDiscoveryBeacon>> OnDiscoveryUpdated;

        /// <summary>Se dispara al confirmarse el arranque de la jornada.</summary>
        public event Action<LanStartShiftCommand> OnStartShiftReceived;

        /// <summary>Se dispara al recibir una pose de autobus remota.</summary>
        public event Action<LanBusPoseDatagram> OnBusPoseReceived;

        /// <summary>Se dispara al recibir una instantanea del trafico.</summary>
        public event Action<LanTrafficSnapshotDatagram> OnTrafficSnapshotReceived;

        /// <summary>Se dispara al recibir un evento de impacto sobre un vehiculo de trafico.</summary>
        public event Action<LanTrafficImpactEvent> OnTrafficImpactReceived;

        /// <summary>Se dispara al recibir una sincronizacion del HUD.</summary>
        public event Action<LanHudSyncDatagram> OnHudSyncReceived;

        /// <summary>Se dispara al recibir un evento de sesion.</summary>
        public event Action<LanSessionEvent> OnSessionEventReceived;

        /// <summary>Se dispara al recibir el resumen final de la jornada.</summary>
        public event Action<LanShiftFinishedPayload> OnShiftFinishedReceived;

        /// <summary>Se dispara al terminar la conexion LAN.</summary>
        public event Action<LanDisconnectReason> OnDisconnected;

        /// <summary>Inyecta un transporte y un reloj alternativos para pruebas.</summary>
        public void InitializeForTest(ILanTransport transport, Func<double> clockProvider = null)
        {
            if (_disposed)
            {
                return;
            }

            StopActiveSession();

            if (_transport != null && !ReferenceEquals(_transport, transport))
            {
                try
                {
                    _transport.Dispose();
                }
                catch (Exception)
                {
                }
            }

            _transport = transport;
            _clockProvider = clockProvider;
            _disconnectRaised = false;
            EnsureLobby();

            if (Instance == null)
            {
                Instance = this;
            }
        }

        /// <summary>Abre una sala como host y comienza a esperar invitado.</summary>
        public bool StartHosting(
            string hostName,
            LanPlayerLoadoutDto hostLoadout,
            int daySeed,
            int calendarDayNumber,
            string dailyEventId,
            ShiftSchedule schedule,
            string explicitPin = null,
            int tcpPort = LanNetworkDefaults.DefaultTcpPort,
            int udpPort = LanNetworkDefaults.DefaultUdpPort,
            int discoveryPort = LanNetworkDefaults.DefaultDiscoveryPort)
        {
            if (_disposed)
            {
                return false;
            }

            StopActiveSession();
            ILanLobbyStateMachine lobby = EnsureLobby();
            lobby.Reset();
            _disconnectRaised = false;
            HasPendingRemoteCountdownReady = false;

            string pin = LanPinGenerator.IsValidPin(explicitPin) ? explicitPin : LanPinGenerator.GeneratePin();
            _hostName = hostName ?? string.Empty;
            _hostIp = LanLocalAddressResolver.GetBestLocalIPv4Address();
            _tcpPort = tcpPort;
            _udpPort = udpPort;
            _discoveryPort = discoveryPort;

            ILanTransport transport = EnsureTransport();
            try
            {
                transport.StartHost(tcpPort, udpPort, discoveryPort);
            }
            catch (Exception)
            {
                SafeStop(transport);
                return false;
            }

            lobby.OpenHostRoom(
                _hostIp,
                pin,
                _hostName,
                hostLoadout,
                daySeed,
                calendarDayNumber,
                dailyEventId,
                schedule);

            _isActive = true;
            _isScanning = false;
            _sessionStarted = true;
            _lastPacketTime = GetTime();
            _lastHeartbeatTime = _lastPacketTime;
            _lastBeaconTime = double.NegativeInfinity;
            _heartbeatSequence = 0;
            return true;
        }

        /// <summary>Conecta como invitado a la sala indicada.</summary>
        public bool JoinRoom(LanConnectionConfig config, string guestName, LanPlayerLoadoutDto guestLoadout)
        {
            if (_disposed || !config.TryValidateClientConfig(out _))
            {
                return false;
            }

            StopActiveSession();
            ILanLobbyStateMachine lobby = EnsureLobby();
            lobby.Reset();
            _disconnectRaised = false;
            HasPendingRemoteCountdownReady = false;

            string hostIp = config.HostIp.Trim();
            ILanTransport transport = EnsureTransport();
            try
            {
                transport.ConnectClient(hostIp, config.TcpPort, config.UdpPort);
            }
            catch (Exception)
            {
                SafeStop(transport);
                return false;
            }

            LanClientHello hello = lobby.BeginClientJoin(config, guestName, guestLoadout);

            _hostIp = hostIp;
            _tcpPort = config.TcpPort;
            _udpPort = config.UdpPort;
            _discoveryPort = config.DiscoveryPort;
            _isActive = true;
            _isScanning = false;
            _sessionStarted = true;
            _lastPacketTime = GetTime();
            _lastHeartbeatTime = _lastPacketTime;
            _lastBeaconTime = double.NegativeInfinity;
            _heartbeatSequence = 0;

            SendReliablePayload(LanPacketCodec.EncodeClientHello(hello));
            return true;
        }

        /// <summary>Activa la escucha de balizas de salas.</summary>
        public bool StartDiscoveryScan(int discoveryPort = LanNetworkDefaults.DefaultDiscoveryPort)
        {
            if (_disposed || _isActive)
            {
                return false;
            }

            ILanTransport transport = EnsureTransport();
            try
            {
                transport.StartDiscoveryListener(discoveryPort);
            }
            catch (Exception)
            {
                return false;
            }

            _discoveryPort = discoveryPort;
            _isScanning = true;
            _currentTickTime = GetTime();
            return true;
        }

        /// <summary>Detiene la escucha de balizas si no hay sesion activa.</summary>
        public void StopDiscoveryScan()
        {
            if (_disposed)
            {
                return;
            }

            if (!_isActive)
            {
                if (_transport is SocketLanTransport socketTransport)
                {
                    socketTransport.StopDiscoveryListener();
                }
                else if (_transport != null)
                {
                    SafeStop(_transport);
                }
            }

            _isScanning = false;
            ClearDiscoveries();
        }

        /// <summary>Solicita al invitado arrancar la jornada con cuenta atras.</summary>
        public bool HostRequestStartShift(double countdownSeconds = 3.0)
        {
            if (!_isActive || _lobby == null)
            {
                return false;
            }

            if (!_lobby.TryBuildStartShiftCommand(countdownSeconds, out LanStartShiftCommand command))
            {
                return false;
            }

            SendReliablePayload(LanPacketCodec.EncodeStartShift(command));
            OnStartShiftReceived?.Invoke(command);
            return true;
        }

        /// <summary>Envia la pose del autobus por el canal no fiable.</summary>
        public void SendBusPose(LanBusPoseDatagram pose)
        {
            SendUnreliablePayload(LanPacketCodec.EncodeBusPose(pose));
        }

        /// <summary>Envia la instantanea del trafico por el canal no fiable.</summary>
        public void SendTrafficSnapshot(LanTrafficSnapshotDatagram snapshot)
        {
            SendUnreliablePayload(LanPacketCodec.EncodeTrafficSnapshot(snapshot));
        }

        /// <summary>Envia la sincronizacion del HUD por el canal no fiable.</summary>
        public void SendHudSync(LanHudSyncDatagram sync)
        {
            SendUnreliablePayload(LanPacketCodec.EncodeHudSync(sync));
        }

        /// <summary>Envia un evento de impacto de trafico por el canal fiable (TCP).</summary>
        public void SendTrafficImpact(LanTrafficImpactEvent impact)
        {
            if (!_isActive)
            {
                return;
            }

            SendReliablePayload(LanPacketCodec.EncodeTrafficImpact(impact));
        }

        /// <summary>Envia un evento de sesion por el canal fiable.</summary>
        public void SendSessionEvent(LanSessionEvent sessionEvent)
        {
            SendReliablePayload(LanPacketCodec.EncodeSessionEvent(sessionEvent));
        }

        /// <summary>Envia el resumen final de jornada por el canal fiable.</summary>
        public void SendShiftFinished(LanShiftFinishedPayload payload)
        {
            SendReliablePayload(LanPacketCodec.EncodeShiftFinished(payload));
        }

        /// <summary>Desconecta y limpia el estado de red.</summary>
        public void DisconnectAndReset(LanDisconnectReason reason = LanDisconnectReason.LocalCancelled)
        {
            if (_disposed)
            {
                return;
            }

            bool wasStarted = _sessionStarted;
            _isActive = false;
            _isScanning = false;
            _sessionStarted = false;
            HasPendingRemoteCountdownReady = false;

            if (wasStarted &&
                (reason == LanDisconnectReason.LocalCancelled || reason == LanDisconnectReason.ShiftCompleted))
            {
                SendReliablePayload(
                    LanPacketCodec.EncodeDisconnect(new LanDisconnectNotice(reason, string.Empty)));
            }

            StopTransport();
            ResetTimers();
            ClearDiscoveries();

            if (!wasStarted)
            {
                return;
            }

            if (_lobby != null)
            {
                _lobby.HandleDisconnect(reason);
            }

            if (!_disconnectRaised)
            {
                _disconnectRaised = true;
                OnDisconnected?.Invoke(reason);
            }
        }

        /// <summary>Drena la red y actualiza latidos, balizas y expiraciones.</summary>
        public void TickNetwork(double nowSeconds)
        {
            if (_disposed)
            {
                return;
            }

            _currentTickTime = nowSeconds;

            ILanTransport transport = _transport;
            if (transport != null && transport.IsRunning)
            {
                transport.DrainEvents(HandleIncomingPacket, HandleIncomingDiscovery, HandleTransportDisconnected);
            }

            if (!_isActive)
            {
                ExpireDiscoveries(nowSeconds);
                return;
            }

            if (HasPeerSession() && nowSeconds - _lastPacketTime > LanNetworkDefaults.ConnectionTimeoutSeconds)
            {
                DisconnectAndReset(LanDisconnectReason.Timeout);
                return;
            }

            if (nowSeconds - _lastHeartbeatTime >= LanNetworkDefaults.HeartbeatIntervalSeconds)
            {
                _lastHeartbeatTime = nowSeconds;
                _heartbeatSequence++;
                SendReliablePayload(
                    LanPacketCodec.EncodeHeartbeat(new LanHeartbeat(_heartbeatSequence, nowSeconds)));
            }

            if (_lobbyState.Phase == LanLobbyPhase.HostingWaitingGuest &&
                nowSeconds - _lastBeaconTime >= BeaconIntervalSeconds)
            {
                _lastBeaconTime = nowSeconds;
                BroadcastBeacon();
            }

            ExpireDiscoveries(nowSeconds);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this && Application.isPlaying)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            EnsureLobby();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            TickNetwork(GetTime());
        }

        private void OnDisable()
        {
            DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            DisposeTransport();
        }

        private void OnDestroy()
        {
            DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            DisposeTransport();

            if (ReferenceEquals(Instance, this))
            {
                Instance = null;
            }

            _disposed = true;
        }

        private void OnApplicationQuit()
        {
            DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            DisposeTransport();
        }

        private ILanLobbyStateMachine EnsureLobby()
        {
            if (_lobby != null)
            {
                return _lobby;
            }

            var machine = new LanLobbyStateMachine();
            machine.StateChanged += HandleLobbyStateChanged;
            machine.StartShiftCommandReceived += HandleLobbyStartShiftCommand;
            machine.Disconnected += HandleLobbyDisconnected;

            _lobby = machine;
            _lobbyState = machine.Snapshot;
            return _lobby;
        }

        private ILanTransport EnsureTransport()
        {
            if (_transport == null)
            {
                _transport = new SocketLanTransport();
            }

            return _transport;
        }

        private void HandleLobbyStateChanged(LanLobbyStateSnapshot snapshot)
        {
            _lobbyState = snapshot;
            OnLobbyStateChanged?.Invoke(snapshot);
        }

        private void HandleLobbyStartShiftCommand(LanStartShiftCommand command)
        {
            OnStartShiftReceived?.Invoke(command);
        }

        private void HandleLobbyDisconnected(LanDisconnectReason reason)
        {
            if (_disconnectRaised)
            {
                return;
            }

            _disconnectRaised = true;
            OnDisconnected?.Invoke(reason);
        }

        private void HandleTransportDisconnected(LanDisconnectReason reason)
        {
            if (!_sessionStarted && !_isActive)
            {
                return;
            }

            DisconnectAndReset(
                reason == LanDisconnectReason.None ? LanDisconnectReason.RemoteDisconnected : reason);
        }

        private void HandleIncomingPacket(LanReceivedPacket packet)
        {
            if (packet.Payload == null || packet.Payload.Length == 0)
            {
                return;
            }

            if (!LanPacketCodec.TryPeekKind(packet.Payload, out LanPacketKind kind))
            {
                return;
            }

            _lastPacketTime = _currentTickTime;

            switch (kind)
            {
                case LanPacketKind.Heartbeat:
                    break;

                case LanPacketKind.ClientHello:
                    HandleClientHello(packet.Payload);
                    break;

                case LanPacketKind.HostWelcome:
                    HandleHostWelcome(packet.Payload);
                    break;

                case LanPacketKind.StartShift:
                    HandleStartShift(packet.Payload);
                    break;

                case LanPacketKind.Disconnect:
                    if (LanPacketCodec.TryDecodeDisconnect(packet.Payload, out LanDisconnectNotice notice))
                    {
                        DisconnectAndReset(
                            notice.Reason == LanDisconnectReason.None
                                ? LanDisconnectReason.RemoteDisconnected
                                : notice.Reason);
                    }

                    break;

                case LanPacketKind.BusPose:
                    if (LanPacketCodec.TryDecodeBusPose(packet.Payload, out LanBusPoseDatagram pose))
                    {
                        OnBusPoseReceived?.Invoke(pose);
                    }

                    break;

                case LanPacketKind.TrafficSnapshot:
                    if (LanPacketCodec.TryDecodeTrafficSnapshot(
                            packet.Payload,
                            out LanTrafficSnapshotDatagram snapshot))
                    {
                        OnTrafficSnapshotReceived?.Invoke(snapshot);
                    }

                    break;

                case LanPacketKind.TrafficImpact:
                    if (LanPacketCodec.TryDecodeTrafficImpact(
                            packet.Payload,
                            out LanTrafficImpactEvent impact))
                    {
                        OnTrafficImpactReceived?.Invoke(impact);
                    }

                    break;

                case LanPacketKind.HudSync:
                    if (LanPacketCodec.TryDecodeHudSync(packet.Payload, out LanHudSyncDatagram sync))
                    {
                        OnHudSyncReceived?.Invoke(sync);
                    }

                    break;

                case LanPacketKind.SessionEvent:
                    if (LanPacketCodec.TryDecodeSessionEvent(packet.Payload, out LanSessionEvent sessionEvent))
                    {
                        if (sessionEvent.Kind == LanSessionEventKind.CountdownReady)
                        {
                            HasPendingRemoteCountdownReady = true;
                        }

                        OnSessionEventReceived?.Invoke(sessionEvent);
                    }

                    break;

                case LanPacketKind.ShiftFinished:
                    if (LanPacketCodec.TryDecodeShiftFinished(
                            packet.Payload,
                            out LanShiftFinishedPayload finished))
                    {
                        OnShiftFinishedReceived?.Invoke(finished);
                    }

                    break;
            }
        }

        private void HandleClientHello(byte[] payload)
        {
            if (_lobbyState.Role != CoopPlayVariant.LanHost || _lobby == null)
            {
                return;
            }

            if (!LanPacketCodec.TryDecodeClientHello(payload, out LanClientHello hello))
            {
                return;
            }

            _lobby.ProcessClientHello(hello, out LanHostWelcome welcome);
            SendReliablePayload(LanPacketCodec.EncodeHostWelcome(welcome));
        }

        private void HandleHostWelcome(byte[] payload)
        {
            if (_lobbyState.Role != CoopPlayVariant.LanClient || _lobby == null)
            {
                return;
            }

            if (LanPacketCodec.TryDecodeHostWelcome(payload, out LanHostWelcome welcome))
            {
                _lobby.ProcessHostWelcome(welcome);
            }
        }

        private void HandleStartShift(byte[] payload)
        {
            if (_lobby == null)
            {
                return;
            }

            if (LanPacketCodec.TryDecodeStartShift(payload, out LanStartShiftCommand command))
            {
                _lobby.ProcessStartShiftCommand(command);
            }
        }

        private void HandleIncomingDiscovery(LanReceivedDiscovery discovery)
        {
            if (!_isScanning && !_isActive)
            {
                return;
            }

            if (_lobbyState.Role == CoopPlayVariant.LanHost)
            {
                return;
            }

            if (!LanPacketCodec.TryDecodeDiscoveryBeacon(discovery.Payload, out LanDiscoveryBeacon beacon))
            {
                return;
            }

            if (string.IsNullOrEmpty(beacon.HostIp))
            {
                return;
            }

            int index = FindRoomIndex(beacon);
            if (index >= 0)
            {
                _discoveredRooms[index] = beacon;
                _discoveredSeenAt[index] = _currentTickTime;
            }
            else
            {
                _discoveredRooms.Add(beacon);
                _discoveredSeenAt.Add(_currentTickTime);
            }

            PublishDiscoveries();
        }

        private void BroadcastBeacon()
        {
            ILanTransport transport = _transport;
            if (transport == null || !transport.IsRunning)
            {
                return;
            }

            var beacon = new LanDiscoveryBeacon(
                LanNetworkDefaults.ProtocolVersion,
                _hostName,
                _hostIp,
                _tcpPort,
                _udpPort,
                _lobbyState.Phase == LanLobbyPhase.HostingGuestConnected);

            byte[] payload = LanPacketCodec.EncodeDiscoveryBeacon(beacon);
            try
            {
                transport.BroadcastDiscovery(payload, _discoveryPort);
            }
            catch (Exception)
            {
            }
        }

        private void SendReliablePayload(byte[] payload)
        {
            if (payload == null || payload.Length == 0 || _transport == null)
            {
                return;
            }

            try
            {
                _transport.SendReliable(payload);
            }
            catch (Exception)
            {
            }
        }

        private void SendUnreliablePayload(byte[] payload)
        {
            if (payload == null || payload.Length == 0 || _transport == null)
            {
                return;
            }

            try
            {
                _transport.SendUnreliable(payload);
            }
            catch (Exception)
            {
            }
        }

        private int FindRoomIndex(LanDiscoveryBeacon beacon)
        {
            for (int i = 0; i < _discoveredRooms.Count; i++)
            {
                LanDiscoveryBeacon existing = _discoveredRooms[i];
                if (existing.TcpPort == beacon.TcpPort &&
                    existing.UdpPort == beacon.UdpPort &&
                    string.Equals(existing.HostIp, beacon.HostIp, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private void ExpireDiscoveries(double nowSeconds)
        {
            if (_discoveredRooms.Count == 0)
            {
                return;
            }

            bool changed = false;
            for (int i = _discoveredRooms.Count - 1; i >= 0; i--)
            {
                if (nowSeconds - _discoveredSeenAt[i] > BeaconExpirySeconds)
                {
                    _discoveredRooms.RemoveAt(i);
                    _discoveredSeenAt.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
            {
                PublishDiscoveries();
            }
        }

        private void PublishDiscoveries()
        {
            _discoveredSnapshot = _discoveredRooms.Count == 0
                ? EmptyRooms
                : _discoveredRooms.ToArray();

            OnDiscoveryUpdated?.Invoke(_discoveredSnapshot);
        }

        private void ClearDiscoveries()
        {
            if (_discoveredRooms.Count == 0 && ReferenceEquals(_discoveredSnapshot, EmptyRooms))
            {
                return;
            }

            _discoveredRooms.Clear();
            _discoveredSeenAt.Clear();
            PublishDiscoveries();
        }

        private bool HasPeerSession()
        {
            switch (_lobbyState.Phase)
            {
                case LanLobbyPhase.HostingGuestConnected:
                case LanLobbyPhase.ClientConnecting:
                case LanLobbyPhase.ClientConnectedWaitingHost:
                case LanLobbyPhase.StartingShift:
                case LanLobbyPhase.InShift:
                    return true;

                default:
                    return false;
            }
        }

        private void StopActiveSession()
        {
            _isActive = false;
            _isScanning = false;
            _sessionStarted = false;
            StopTransport();
            ResetTimers();
            ClearDiscoveries();
        }

        private void StopTransport()
        {
            ILanTransport transport = _transport;
            if (transport != null)
            {
                SafeStop(transport);
            }
        }

        private void DisposeTransport()
        {
            ILanTransport transport = _transport;
            _transport = null;
            if (transport == null)
            {
                return;
            }

            try
            {
                transport.Dispose();
            }
            catch (Exception)
            {
            }
        }

        private static void SafeStop(ILanTransport transport)
        {
            if (transport == null)
            {
                return;
            }

            try
            {
                transport.Stop();
            }
            catch (Exception)
            {
            }
        }

        private void ResetTimers()
        {
            _lastPacketTime = 0;
            _lastHeartbeatTime = 0;
            _lastBeaconTime = double.NegativeInfinity;
            _heartbeatSequence = 0;
        }

        private double GetTime()
        {
            return _clockProvider != null ? _clockProvider() : Time.unscaledTimeAsDouble;
        }
    }
}
