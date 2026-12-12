using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>Resuelve la mejor direccion IPv4 local para anunciar una sala LAN.</summary>
    public static class LanLocalAddressResolver
    {
        private const string LoopbackAddress = "127.0.0.1";

        /// <summary>
        /// Devuelve la primera direccion IPv4 privada activa. Si no existe, usa
        /// cualquier direccion IPv4 unicast activa y, como ultimo recurso, loopback.
        /// </summary>
        public static string GetBestLocalIPv4Address()
        {
            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (Exception)
            {
                return LoopbackAddress;
            }

            string privateAddress = null;
            string fallbackAddress = null;

            foreach (NetworkInterface networkInterface in interfaces)
            {
                if (networkInterface == null || networkInterface.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                NetworkInterfaceType interfaceType = networkInterface.NetworkInterfaceType;
                if (interfaceType == NetworkInterfaceType.Loopback || interfaceType == NetworkInterfaceType.Tunnel)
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

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    IPAddress address = unicast?.Address;
                    if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    if (IPAddress.IsLoopback(address))
                    {
                        continue;
                    }

                    byte[] bytes = address.GetAddressBytes();
                    if (bytes.Length != 4)
                    {
                        continue;
                    }

                    if (bytes[0] == 169 && bytes[1] == 254)
                    {
                        continue;
                    }

                    string text = address.ToString();
                    if (IsPrivateIpv4(bytes))
                    {
                        if (privateAddress == null)
                        {
                            privateAddress = text;
                        }
                    }
                    else if (fallbackAddress == null)
                    {
                        fallbackAddress = text;
                    }
                }
            }

            return privateAddress ?? fallbackAddress ?? LoopbackAddress;
        }

        private static bool IsPrivateIpv4(byte[] bytes)
        {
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
    }
}
