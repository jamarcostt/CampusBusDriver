using System;
using System.Collections.Concurrent;
using CampusBusDriver.Core.Coop;

namespace CampusBusDriver.Core.Coop.Lan
{
    /// <summary>Paquete recibido por el transporte.</summary>
    public readonly struct LanReceivedPacket
    {
        /// <summary>Carga del paquete.</summary>
        public byte[] Payload { get; }

        /// <summary>Indica si viajo por un canal fiable.</summary>
        public bool IsReliable { get; }

        /// <summary>Crea el paquete recibido normalizando la carga nula.</summary>
        public LanReceivedPacket(byte[] Payload, bool IsReliable)
        {
            this.Payload = Payload ?? Array.Empty<byte>();
            this.IsReliable = IsReliable;
        }
    }

    /// <summary>Baliza de descubrimiento recibida.</summary>
    public readonly struct LanReceivedDiscovery
    {
        /// <summary>Carga de la baliza.</summary>
        public byte[] Payload { get; }

        /// <summary>Direccion IPv4 del emisor.</summary>
        public string SenderIp { get; }

        /// <summary>Crea la baliza recibida normalizando la carga y la direccion.</summary>
        public LanReceivedDiscovery(byte[] Payload, string SenderIp)
        {
            this.Payload = Payload ?? Array.Empty<byte>();
            this.SenderIp = SenderIp ?? string.Empty;
        }
    }

    /// <summary>Transporte de red local (TCP/UDP) agnostico del motor.</summary>
    public interface ILanTransport : IDisposable
    {
        /// <summary>Indica si el transporte esta en marcha.</summary>
        bool IsRunning { get; }

        /// <summary>Rol de la sesion local.</summary>
        CoopPlayVariant Role { get; }

        /// <summary>Puerto TCP local o de destino.</summary>
        int LocalTcpPort { get; }

        /// <summary>Puerto UDP local o de destino.</summary>
        int LocalUdpPort { get; }

        /// <summary>Arranca el transporte como host de la sala.</summary>
        void StartHost(int tcpPort, int udpPort, int discoveryPort);

        /// <summary>Conecta como cliente al host indicado.</summary>
        void ConnectClient(string hostIp, int tcpPort, int udpPort);

        /// <summary>Activa la escucha de balizas de descubrimiento.</summary>
        void StartDiscoveryListener(int discoveryPort);

        /// <summary>Envia un paquete por el canal fiable.</summary>
        void SendReliable(byte[] payload);

        /// <summary>Envia un paquete por el canal no fiable.</summary>
        void SendUnreliable(byte[] payload);

        /// <summary>Difunde una baliza de descubrimiento.</summary>
        void BroadcastDiscovery(byte[] payload, int discoveryPort);

        /// <summary>Extrae los eventos pendientes de paquetes, balizas y desconexiones.</summary>
        void DrainEvents(
            Action<LanReceivedPacket> onPacket,
            Action<LanReceivedDiscovery> onDiscovery,
            Action<LanDisconnectReason> onDisconnect);

        /// <summary>Detiene el transporte.</summary>
        void Stop();
    }

    /// <summary>Transporte en memoria para pruebas y simulacion de red.</summary>
    public sealed class InMemoryLanTransport : ILanTransport
    {
        private readonly ConcurrentQueue<LanReceivedPacket> _packets = new ConcurrentQueue<LanReceivedPacket>();
        private readonly ConcurrentQueue<LanReceivedDiscovery> _discoveries = new ConcurrentQueue<LanReceivedDiscovery>();
        private readonly ConcurrentQueue<LanDisconnectReason> _disconnects = new ConcurrentQueue<LanDisconnectReason>();

        private InMemoryLanTransport _peer;
        private volatile bool _isRunning;

        private InMemoryLanTransport(CoopPlayVariant role)
        {
            Role = role;
        }

        /// <inheritdoc />
        public bool IsRunning => _isRunning;

        /// <inheritdoc />
        public CoopPlayVariant Role { get; }

        /// <inheritdoc />
        public int LocalTcpPort { get; private set; }

        /// <inheritdoc />
        public int LocalUdpPort { get; private set; }

        /// <summary>Crea un par host-cliente enlazados en memoria.</summary>
        public static (InMemoryLanTransport host, InMemoryLanTransport client) CreateLinkedPair()
        {
            var host = new InMemoryLanTransport(CoopPlayVariant.LanHost);
            var client = new InMemoryLanTransport(CoopPlayVariant.LanClient);
            host._peer = client;
            client._peer = host;
            return (host, client);
        }

        /// <inheritdoc />
        public void StartHost(int tcpPort, int udpPort, int discoveryPort)
        {
            LocalTcpPort = tcpPort;
            LocalUdpPort = udpPort;
            _isRunning = true;
        }

        /// <inheritdoc />
        public void ConnectClient(string hostIp, int tcpPort, int udpPort)
        {
            LocalTcpPort = tcpPort;
            LocalUdpPort = udpPort;
            _isRunning = true;
        }

        /// <inheritdoc />
        public void StartDiscoveryListener(int discoveryPort)
        {
            _isRunning = true;
        }

        /// <inheritdoc />
        public void SendReliable(byte[] payload)
        {
            SendPacket(payload, isReliable: true);
        }

        /// <inheritdoc />
        public void SendUnreliable(byte[] payload)
        {
            SendPacket(payload, isReliable: false);
        }

        /// <inheritdoc />
        public void BroadcastDiscovery(byte[] payload, int discoveryPort)
        {
            if (!_isRunning || payload == null)
            {
                return;
            }

            InMemoryLanTransport peer = _peer;
            if (peer == null || !peer._isRunning)
            {
                return;
            }

            peer._discoveries.Enqueue(new LanReceivedDiscovery((byte[])payload.Clone(), "127.0.0.1"));
        }

        /// <inheritdoc />
        public void DrainEvents(
            Action<LanReceivedPacket> onPacket,
            Action<LanReceivedDiscovery> onDiscovery,
            Action<LanDisconnectReason> onDisconnect)
        {
            while (_packets.TryDequeue(out LanReceivedPacket packet))
            {
                onPacket?.Invoke(packet);
            }

            while (_discoveries.TryDequeue(out LanReceivedDiscovery discovery))
            {
                onDiscovery?.Invoke(discovery);
            }

            while (_disconnects.TryDequeue(out LanDisconnectReason reason))
            {
                onDisconnect?.Invoke(reason);
            }
        }

        /// <summary>Simula una caida del transporte y notifica al extremo remoto.</summary>
        public void SimulateTransportDrop(LanDisconnectReason reason = LanDisconnectReason.RemoteDisconnected)
        {
            _isRunning = false;

            InMemoryLanTransport peer = _peer;
            if (peer != null)
            {
                peer._disconnects.Enqueue(reason);
                peer._isRunning = false;
            }
        }

        /// <inheritdoc />
        public void Stop()
        {
            _isRunning = false;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Stop();
        }

        private void SendPacket(byte[] payload, bool isReliable)
        {
            if (!_isRunning || payload == null)
            {
                return;
            }

            InMemoryLanTransport peer = _peer;
            if (peer == null || !peer._isRunning)
            {
                return;
            }

            peer._packets.Enqueue(new LanReceivedPacket((byte[])payload.Clone(), isReliable));
        }
    }
}
