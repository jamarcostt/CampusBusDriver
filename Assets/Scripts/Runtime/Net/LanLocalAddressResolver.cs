using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>Candidato de interfaz de red evaluado para anunciar una sala LAN.</summary>
    internal readonly struct LanInterfaceCandidate
    {
        public string Name { get; }

        public string Description { get; }

        public NetworkInterfaceType InterfaceType { get; }

        public bool IsUp { get; }

        public string IpAddress { get; }

        public string SubnetMask { get; }

        public bool HasIpv4Gateway { get; }

        public LanInterfaceCandidate(
            string name,
            string description,
            NetworkInterfaceType interfaceType,
            bool isUp,
            string ipAddress,
            string subnetMask,
            bool hasIpv4Gateway)
        {
            Name = name;
            Description = description;
            InterfaceType = interfaceType;
            IsUp = isUp;
            IpAddress = ipAddress;
            SubnetMask = subnetMask;
            HasIpv4Gateway = hasIpv4Gateway;
        }
    }

    /// <summary>Resuelve la mejor direccion IPv4 local para anunciar una sala LAN.</summary>
    public static class LanLocalAddressResolver
    {
        private const string LoopbackAddress = "127.0.0.1";

        private static readonly string[] IgnoredAdapterTokens =
        {
            "virtual",
            "vbox",
            "virtualbox",
            "vmware",
            "vmnet",
            "vethernet",
            "hyper-v",
            "wsl",
            "host-only",
            "default switch",
            "docker",
            "bluetooth",
            "wi-fi direct",
            "wifi direct",
            "direct virtual",
            "miniport",
            "npcap",
            "loopback",
            "tunnel",
            "teredo",
            "isatap",
            "pseudo",
            "tap",
            "tun",
            "openvpn",
            "wireguard",
            "hamachi",
            "radmin",
            "zerotier",
            "tailscale",
            "nordlynx",
            "proton",
            "conexión de área local*",
            "conexion de area local*",
            "local area connection*"
        };

        /// <summary>
        /// Devuelve la direccion IPv4 preferida de la interfaz fisica activa. Si no
        /// existe una interfaz fisica valida, devuelve loopback.
        /// </summary>
        public static string GetBestLocalIPv4Address()
        {
            return TryGetPreferredLanEndpoints(out IPAddress local, out _) ? local.ToString() : LoopbackAddress;
        }

        /// <summary>
        /// Resuelve la direccion local y la direccion de broadcast de subred de la
        /// mejor interfaz fisica activa disponible.
        /// </summary>
        public static bool TryGetPreferredLanEndpoints(
            out IPAddress localAddress,
            out IPAddress subnetBroadcastAddress)
        {
            localAddress = IPAddress.Loopback;
            subnetBroadcastAddress = IPAddress.Broadcast;

            var candidates = new List<LanInterfaceCandidate>();
            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface networkInterface in interfaces)
                {
                    if (networkInterface == null)
                    {
                        continue;
                    }

                    IPInterfaceProperties properties;
                    try
                    {
                        properties = networkInterface.GetIPProperties();
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (properties == null)
                    {
                        continue;
                    }

                    bool isUp = networkInterface.OperationalStatus == OperationalStatus.Up;
                    bool hasIpv4Gateway = HasIpv4Gateway(properties);

                    foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                    {
                        IPAddress address = unicast?.Address;
                        if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        string subnetMask = unicast.IPv4Mask != null &&
                                            unicast.IPv4Mask.AddressFamily == AddressFamily.InterNetwork
                            ? unicast.IPv4Mask.ToString()
                            : null;

                        candidates.Add(new LanInterfaceCandidate(
                            networkInterface.Name,
                            networkInterface.Description,
                            networkInterface.NetworkInterfaceType,
                            isUp,
                            address.ToString(),
                            subnetMask,
                            hasIpv4Gateway));
                    }
                }
            }
            catch (Exception)
            {
                candidates.Clear();
            }

            if (!TrySelectBestCandidate(candidates, out LanInterfaceCandidate selected))
            {
                return false;
            }

            if (!TryParseIpv4(selected.IpAddress, out IPAddress parsed))
            {
                return false;
            }

            localAddress = parsed;
            subnetBroadcastAddress = BuildBroadcastAddress(parsed, selected.SubnetMask);
            return true;
        }

        /// <summary>
        /// Indica si el adaptador es virtual, no fisico o pertenece a una familia
        /// de interfaces que nunca deben usarse para anunciar la sala LAN.
        /// </summary>
        internal static bool IsVirtualOrIgnoredAdapter(
            string name,
            string description,
            NetworkInterfaceType interfaceType)
        {
            if (!IsEthernetType(interfaceType) && interfaceType != NetworkInterfaceType.Wireless80211)
            {
                return true;
            }

            foreach (string token in IgnoredAdapterTokens)
            {
                string normalized = token.EndsWith("*", StringComparison.Ordinal)
                    ? token.Substring(0, token.Length - 1)
                    : token;

                if (ContainsIgnoreCase(name, normalized) || ContainsIgnoreCase(description, normalized))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Selecciona el primer candidato valido siguiendo la prioridad:
        /// Ethernet con gateway, Wi-Fi con gateway, Wi-Fi sin gateway y Ethernet sin gateway.
        /// </summary>
        internal static bool TrySelectBestCandidate(
            IReadOnlyList<LanInterfaceCandidate> candidates,
            out LanInterfaceCandidate selected)
        {
            selected = default;

            if (candidates == null)
            {
                return false;
            }

            bool hasEthernetWithGateway = false;
            bool hasWifiWithGateway = false;
            bool hasWifiWithoutGateway = false;
            bool hasEthernetWithoutGateway = false;

            LanInterfaceCandidate ethernetWithGateway = default;
            LanInterfaceCandidate wifiWithGateway = default;
            LanInterfaceCandidate wifiWithoutGateway = default;
            LanInterfaceCandidate ethernetWithoutGateway = default;

            foreach (LanInterfaceCandidate candidate in candidates)
            {
                if (!IsUsableCandidate(candidate))
                {
                    continue;
                }

                bool isEthernet = IsEthernetType(candidate.InterfaceType);
                bool isWifi = candidate.InterfaceType == NetworkInterfaceType.Wireless80211;

                if (isEthernet && candidate.HasIpv4Gateway && !hasEthernetWithGateway)
                {
                    ethernetWithGateway = candidate;
                    hasEthernetWithGateway = true;
                }
                else if (isWifi && candidate.HasIpv4Gateway && !hasWifiWithGateway)
                {
                    wifiWithGateway = candidate;
                    hasWifiWithGateway = true;
                }
                else if (isWifi && !candidate.HasIpv4Gateway && !hasWifiWithoutGateway)
                {
                    wifiWithoutGateway = candidate;
                    hasWifiWithoutGateway = true;
                }
                else if (isEthernet && !candidate.HasIpv4Gateway && !hasEthernetWithoutGateway)
                {
                    ethernetWithoutGateway = candidate;
                    hasEthernetWithoutGateway = true;
                }
            }

            if (hasEthernetWithGateway)
            {
                selected = ethernetWithGateway;
                return true;
            }

            if (hasWifiWithGateway)
            {
                selected = wifiWithGateway;
                return true;
            }

            if (hasWifiWithoutGateway)
            {
                selected = wifiWithoutGateway;
                return true;
            }

            if (hasEthernetWithoutGateway)
            {
                selected = ethernetWithoutGateway;
                return true;
            }

            return false;
        }

        internal static bool IsEthernetType(NetworkInterfaceType interfaceType)
        {
            switch (interfaceType)
            {
                case NetworkInterfaceType.Ethernet:
                case NetworkInterfaceType.GigabitEthernet:
                case NetworkInterfaceType.FastEthernetT:
                case NetworkInterfaceType.FastEthernetFx:
                case NetworkInterfaceType.Ethernet3Megabit:
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsPrivateIpv4(byte[] bytes)
        {
            if (bytes == null || bytes.Length != 4)
            {
                return false;
            }

            if (bytes[0] == 10)
            {
                return true;
            }

            if (bytes[0] == 192 && bytes[1] == 168)
            {
                return true;
            }

            return bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31;
        }

        private static bool IsUsableCandidate(LanInterfaceCandidate candidate)
        {
            if (!candidate.IsUp)
            {
                return false;
            }

            if (IsVirtualOrIgnoredAdapter(candidate.Name, candidate.Description, candidate.InterfaceType))
            {
                return false;
            }

            if (!TryParseIpv4(candidate.IpAddress, out IPAddress address))
            {
                return false;
            }

            if (IPAddress.IsLoopback(address))
            {
                return false;
            }

            byte[] bytes = address.GetAddressBytes();
            if (bytes.Length != 4)
            {
                return false;
            }

            if (bytes[0] == 127)
            {
                return false;
            }

            if (bytes[0] == 169 && bytes[1] == 254)
            {
                return false;
            }

            return IsPrivateIpv4(bytes);
        }

        private static bool HasIpv4Gateway(IPInterfaceProperties properties)
        {
            try
            {
                foreach (GatewayIPAddressInformation gateway in properties.GatewayAddresses)
                {
                    IPAddress address = gateway?.Address;
                    if (address == null)
                    {
                        continue;
                    }

                    if (address.AddressFamily == AddressFamily.InterNetwork && !address.Equals(IPAddress.Any))
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }

            return false;
        }

        private static IPAddress BuildBroadcastAddress(IPAddress address, string subnetMask)
        {
            if (address == null)
            {
                return IPAddress.Broadcast;
            }

            if (!TryParseIpv4(subnetMask, out IPAddress mask))
            {
                return IPAddress.Broadcast;
            }

            byte[] ipBytes = address.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            if (ipBytes.Length != 4 || maskBytes.Length != 4)
            {
                return IPAddress.Broadcast;
            }

            var broadcastBytes = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                broadcastBytes[i] = (byte)(ipBytes[i] | (byte)~maskBytes[i]);
            }

            return new IPAddress(broadcastBytes);
        }

        private static bool TryParseIpv4(string value, out IPAddress address)
        {
            address = null;

            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            if (!IPAddress.TryParse(value, out IPAddress parsed) ||
                parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }

            address = parsed;
            return true;
        }

        private static bool ContainsIgnoreCase(string value, string token)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(token))
            {
                return false;
            }

            return value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
