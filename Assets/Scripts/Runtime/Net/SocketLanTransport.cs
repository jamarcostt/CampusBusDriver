using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>
    /// Transporte de red local sobre sockets del runtime .NET. El host atiende una
    /// unica conexion TCP y comparte el canal UDP de baja latencia con el cliente.
    /// </summary>
    public sealed class SocketLanTransport : ILanTransport
    {
        private const int UdpConnectionResetCode = -1744830452;
        private const int TcpConnectTimeoutMilliseconds = 5000;
        private const int TcpReadBufferSize = 4096;

        private readonly object _lifecycleLock = new object();
        private readonly object _tcpSendLock = new object();
        private readonly object _udpSendLock = new object();

        private readonly ConcurrentQueue<LanReceivedPacket> _receivedPackets =
            new ConcurrentQueue<LanReceivedPacket>();

        private readonly ConcurrentQueue<LanReceivedDiscovery> _receivedDiscoveries =
            new ConcurrentQueue<LanReceivedDiscovery>();

        private readonly ConcurrentQueue<LanDisconnectReason> _disconnects =
            new ConcurrentQueue<LanDisconnectReason>();

        private CancellationTokenSource _cancellation;
        private TcpListener _tcpListener;
        private TcpClient _tcpClient;
        private NetworkStream _tcpStream;
        private UdpClient _udpClient;
        private UdpClient _discoveryClient;
        private IPAddress _discoveryBroadcastTarget = IPAddress.Broadcast;
        private IPEndPoint _udpRemote;
        private volatile bool _isRunning;
        private bool _disposed;
        private int _configuredUdpPort;
        private int _disconnectRaised;

        /// <inheritdoc />
        public bool IsRunning => _isRunning;

        /// <inheritdoc />
        public CoopPlayVariant Role { get; private set; } = CoopPlayVariant.None;

        /// <inheritdoc />
        public int LocalTcpPort { get; private set; }

        /// <inheritdoc />
        public int LocalUdpPort { get; private set; }

        /// <inheritdoc />
        public void StartHost(int tcpPort, int udpPort, int discoveryPort)
        {
            ThrowIfDisposed();
            StopInternal();

            CancellationToken token = EnsureCancellation();
            _configuredUdpPort = udpPort;
            Role = CoopPlayVariant.LanHost;

            try
            {
                var listener = new TcpListener(IPAddress.Any, tcpPort);
                listener.Start(1);
                _tcpListener = listener;
                LocalTcpPort = ((IPEndPoint)listener.LocalEndpoint).Port;

                var udp = new UdpClient(new IPEndPoint(IPAddress.Any, udpPort));
                DisableUdpConnectionReset(udp);
                _udpClient = udp;
                LocalUdpPort = ((IPEndPoint)udp.Client.LocalEndPoint).Port;

                _discoveryClient = CreateBroadcastClient();
            }
            catch (Exception)
            {
                StopInternal();
                throw;
            }

            TcpListener activeListener = _tcpListener;
            UdpClient sessionUdp = _udpClient;
            _isRunning = true;
            _ = Task.Run(() => AcceptLoop(activeListener, token));
            _ = Task.Run(() => UdpReceiveLoop(sessionUdp, token));
        }

        /// <inheritdoc />
        public void ConnectClient(string hostIp, int tcpPort, int udpPort)
        {
            ThrowIfDisposed();

            if (!IPAddress.TryParse(hostIp?.Trim(), out IPAddress hostAddress) ||
                hostAddress.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException("La direccion IP del host no es valida.", nameof(hostIp));
            }

            StopInternal();

            CancellationToken token = EnsureCancellation();
            _configuredUdpPort = udpPort;
            Role = CoopPlayVariant.LanClient;

            TcpClient tcp = null;
            try
            {
                tcp = new TcpClient();
                tcp.NoDelay = true;
                tcp.SendTimeout = 1000;

                Task connectTask = tcp.ConnectAsync(hostAddress, tcpPort);
                if (!connectTask.Wait(TcpConnectTimeoutMilliseconds))
                {
                    throw new TimeoutException("No se pudo conectar con el host de la sala.");
                }

                NetworkStream stream = tcp.GetStream();

                var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                DisableUdpConnectionReset(udp);

                _tcpClient = tcp;
                _tcpStream = stream;
                _udpClient = udp;
                _udpRemote = new IPEndPoint(hostAddress, udpPort);
                LocalTcpPort = tcpPort;
                LocalUdpPort = udpPort;
                _isRunning = true;

                SendUdpPresence(udp, _udpRemote);

                _ = Task.Run(() => TcpReceiveLoop(tcp, stream, token));
                _ = Task.Run(() => UdpReceiveLoop(udp, token));
            }
            catch (AggregateException exception)
            {
                SafeClose(tcp);
                StopInternal();
                if (exception.InnerException != null)
                {
                    throw exception.InnerException;
                }

                throw;
            }
            catch (Exception)
            {
                SafeClose(tcp);
                StopInternal();
                throw;
            }
        }

        /// <inheritdoc />
        public void StartDiscoveryListener(int discoveryPort)
        {
            ThrowIfDisposed();

            if (_discoveryClient != null)
            {
                return;
            }

            CancellationToken token = EnsureCancellation();

            var udp = new UdpClient();
            try
            {
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                DisableUdpConnectionReset(udp);
                udp.EnableBroadcast = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
            }
            catch (Exception)
            {
                try
                {
                    udp.Dispose();
                }
                catch (Exception)
                {
                }

                throw;
            }

            _discoveryClient = udp;
            _isRunning = true;
            _ = Task.Run(() => DiscoveryReceiveLoop(udp, token));
        }

        /// <summary>Detiene solo la escucha de balizas sin cerrar una sesion activa.</summary>
        public void StopDiscoveryListener()
        {
            UdpClient discovery = _discoveryClient;
            _discoveryClient = null;
            if (discovery != null)
            {
                try
                {
                    discovery.Dispose();
                }
                catch (Exception)
                {
                }
            }

            if (_tcpListener == null && _tcpClient == null && _udpClient == null)
            {
                _isRunning = false;
            }
        }

        /// <inheritdoc />
        public void SendReliable(byte[] payload)
        {
            if (!_isRunning || payload == null || payload.Length == 0)
            {
                return;
            }

            NetworkStream stream = _tcpStream;
            if (stream == null)
            {
                return;
            }

            byte[] frame = LanPacketCodec.FrameTcpMessage(payload);
            lock (_tcpSendLock)
            {
                try
                {
                    stream.Write(frame, 0, frame.Length);
                    stream.Flush();
                }
                catch (Exception)
                {
                    EnqueueDisconnect(LanDisconnectReason.TransportError);
                }
            }
        }

        /// <inheritdoc />
        public void SendUnreliable(byte[] payload)
        {
            if (!_isRunning || payload == null || payload.Length == 0)
            {
                return;
            }

            UdpClient udp = _udpClient;
            IPEndPoint remote = _udpRemote;
            if (udp == null || remote == null)
            {
                return;
            }

            lock (_udpSendLock)
            {
                try
                {
                    udp.Send(payload, payload.Length, remote);
                }
                catch (Exception)
                {
                    EnqueueDisconnect(LanDisconnectReason.TransportError);
                }
            }
        }

        /// <inheritdoc />
        public void BroadcastDiscovery(byte[] payload, int discoveryPort)
        {
            if (payload == null || payload.Length == 0)
            {
                return;
            }

            UdpClient udp = _discoveryClient;
            if (udp == null)
            {
                return;
            }

            IPAddress subnetTarget = _discoveryBroadcastTarget;
            var primaryTarget = new IPEndPoint(subnetTarget ?? IPAddress.Broadcast, discoveryPort);
            lock (_udpSendLock)
            {
                try
                {
                    udp.Send(payload, payload.Length, primaryTarget);
                }
                catch (Exception)
                {
                }

                if (subnetTarget != null && !subnetTarget.Equals(IPAddress.Broadcast))
                {
                    var fallbackTarget = new IPEndPoint(IPAddress.Broadcast, discoveryPort);
                    try
                    {
                        udp.Send(payload, payload.Length, fallbackTarget);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        /// <inheritdoc />
        public void DrainEvents(
            Action<LanReceivedPacket> onPacket,
            Action<LanReceivedDiscovery> onDiscovery,
            Action<LanDisconnectReason> onDisconnect)
        {
            while (_receivedPackets.TryDequeue(out LanReceivedPacket packet))
            {
                onPacket?.Invoke(packet);
            }

            while (_receivedDiscoveries.TryDequeue(out LanReceivedDiscovery discovery))
            {
                onDiscovery?.Invoke(discovery);
            }

            while (_disconnects.TryDequeue(out LanDisconnectReason reason))
            {
                onDisconnect?.Invoke(reason);
            }
        }

        /// <inheritdoc />
        public void Stop()
        {
            StopInternal();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopInternal();
        }

        private void AcceptLoop(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient accepted;
                try
                {
                    accepted = listener.AcceptTcpClient();
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    return;
                }
                catch (SocketException)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    continue;
                }
                catch (Exception)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    continue;
                }

                if (accepted == null)
                {
                    continue;
                }

                if (token.IsCancellationRequested)
                {
                    SafeClose(accepted);
                    return;
                }

                if (_tcpClient != null)
                {
                    SafeClose(accepted);
                    continue;
                }

                try
                {
                    accepted.NoDelay = true;
                    accepted.SendTimeout = 1000;
                }
                catch (Exception)
                {
                }

                NetworkStream stream;
                try
                {
                    stream = accepted.GetStream();
                }
                catch (Exception)
                {
                    SafeClose(accepted);
                    continue;
                }

                _tcpStream = stream;

                if (_udpRemote == null && accepted.Client.RemoteEndPoint is IPEndPoint remote)
                {
                    int targetUdpPort = LocalUdpPort > 0 ? LocalUdpPort : _configuredUdpPort;
                    _udpRemote = new IPEndPoint(remote.Address, targetUdpPort);
                }

                _tcpClient = accepted;
                _ = Task.Run(() => TcpReceiveLoop(accepted, stream, token));
            }
        }

        private void TcpReceiveLoop(TcpClient client, NetworkStream stream, CancellationToken token)
        {
            var frameBuffer = new LanTcpFrameBuffer();
            var readBuffer = new byte[TcpReadBufferSize];

            try
            {
                while (!token.IsCancellationRequested)
                {
                    int read = stream.Read(readBuffer, 0, readBuffer.Length);
                    if (read <= 0)
                    {
                        break;
                    }

                    bool valid = frameBuffer.Append(readBuffer, 0, read, OnTcpFrame);
                    if (!valid)
                    {
                        break;
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    EnqueueDisconnect(LanDisconnectReason.RemoteDisconnected);
                }

                SafeClose(client);
            }
        }

        private void UdpReceiveLoop(UdpClient udp, CancellationToken token)
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                while (!token.IsCancellationRequested)
                {
                    byte[] payload = udp.Receive(ref remote);
                    if (payload == null || payload.Length == 0)
                    {
                        continue;
                    }

                    if (Role == CoopPlayVariant.LanHost && remote.Address != null)
                    {
                        _udpRemote = new IPEndPoint(remote.Address, remote.Port);
                    }

                    _receivedPackets.Enqueue(new LanReceivedPacket(payload, false));
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    EnqueueDisconnect(LanDisconnectReason.TransportError);
                }
            }
        }

        private void DiscoveryReceiveLoop(UdpClient udp, CancellationToken token)
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                while (!token.IsCancellationRequested)
                {
                    byte[] payload = udp.Receive(ref remote);
                    if (payload == null || payload.Length == 0)
                    {
                        continue;
                    }

                    string senderIp = remote.Address != null ? remote.Address.ToString() : string.Empty;
                    _receivedDiscoveries.Enqueue(new LanReceivedDiscovery(payload, senderIp));
                }
            }
            catch (Exception)
            {
            }
        }

        private void OnTcpFrame(byte[] frame)
        {
            if (frame == null || frame.Length == 0)
            {
                return;
            }

            _receivedPackets.Enqueue(new LanReceivedPacket(frame, true));
        }

        private void EnqueueDisconnect(LanDisconnectReason reason)
        {
            if (reason == LanDisconnectReason.None)
            {
                return;
            }

            if (Interlocked.Exchange(ref _disconnectRaised, 1) != 0)
            {
                return;
            }

            _disconnects.Enqueue(reason);
        }

        private CancellationToken EnsureCancellation()
        {
            lock (_lifecycleLock)
            {
                if (_cancellation == null || _cancellation.IsCancellationRequested)
                {
                    _cancellation = new CancellationTokenSource();
                }

                return _cancellation.Token;
            }
        }

        private static void SendUdpPresence(UdpClient udp, IPEndPoint remote)
        {
            if (udp == null || remote == null)
            {
                return;
            }

            try
            {
                byte[] payload = LanPacketCodec.EncodeHeartbeat(new LanHeartbeat(0, 0));
                udp.Send(payload, payload.Length, remote);
            }
            catch (Exception)
            {
            }
        }

        private UdpClient CreateBroadcastClient()
        {
            bool boundToInterface = false;
            UdpClient udp = null;

            if (LanLocalAddressResolver.TryGetPreferredLanEndpoints(
                    out IPAddress localIp,
                    out IPAddress subnetBroadcast) &&
                localIp != null &&
                !IPAddress.IsLoopback(localIp))
            {
                UdpClient candidate = null;
                try
                {
                    candidate = new UdpClient();
                    candidate.Client.SetSocketOption(
                        SocketOptionLevel.Socket,
                        SocketOptionName.ReuseAddress,
                        true);
                    DisableUdpConnectionReset(candidate);
                    candidate.EnableBroadcast = true;
                    candidate.Client.Bind(new IPEndPoint(localIp, 0));

                    udp = candidate;
                    _discoveryBroadcastTarget = subnetBroadcast ?? IPAddress.Broadcast;
                    boundToInterface = true;
                }
                catch (Exception)
                {
                    if (candidate != null)
                    {
                        try
                        {
                            candidate.Dispose();
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }

            if (!boundToInterface)
            {
                udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                DisableUdpConnectionReset(udp);
                udp.EnableBroadcast = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                _discoveryBroadcastTarget = IPAddress.Broadcast;
            }

            return udp;
        }

        private static void DisableUdpConnectionReset(UdpClient udp)
        {
            try
            {
                udp.Client.IOControl((IOControlCode)UdpConnectionResetCode, new byte[4], null);
            }
            catch (Exception)
            {
            }
        }

        private static void SafeClose(TcpClient client)
        {
            if (client == null)
            {
                return;
            }

            try
            {
                client.Close();
            }
            catch (Exception)
            {
            }
        }

        private void StopInternal()
        {
            _isRunning = false;

            CancellationTokenSource cancellation;
            lock (_lifecycleLock)
            {
                cancellation = _cancellation;
                _cancellation = null;
            }

            if (cancellation != null)
            {
                try
                {
                    cancellation.Cancel();
                }
                catch (Exception)
                {
                }
            }

            TcpListener listener = _tcpListener;
            _tcpListener = null;
            if (listener != null)
            {
                try
                {
                    listener.Stop();
                }
                catch (Exception)
                {
                }
            }

            NetworkStream stream = _tcpStream;
            _tcpStream = null;
            if (stream != null)
            {
                try
                {
                    stream.Dispose();
                }
                catch (Exception)
                {
                }
            }

            TcpClient tcp = _tcpClient;
            _tcpClient = null;
            SafeClose(tcp);

            UdpClient udp = _udpClient;
            _udpClient = null;
            if (udp != null)
            {
                try
                {
                    udp.Dispose();
                }
                catch (Exception)
                {
                }
            }

            UdpClient discovery = _discoveryClient;
            _discoveryClient = null;
            if (discovery != null)
            {
                try
                {
                    discovery.Dispose();
                }
                catch (Exception)
                {
                }
            }

            _discoveryBroadcastTarget = IPAddress.Broadcast;
            _udpRemote = null;
            LocalTcpPort = 0;
            LocalUdpPort = 0;
            Role = CoopPlayVariant.None;
            Interlocked.Exchange(ref _disconnectRaised, 0);

            while (_receivedPackets.TryDequeue(out _))
            {
            }

            while (_receivedDiscoveries.TryDequeue(out _))
            {
            }

            while (_disconnects.TryDequeue(out _))
            {
            }

            if (cancellation != null)
            {
                try
                {
                    cancellation.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SocketLanTransport));
            }
        }
    }
}
