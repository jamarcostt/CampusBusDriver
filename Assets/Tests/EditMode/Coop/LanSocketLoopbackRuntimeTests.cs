using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Reflection;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Pruebas de integracion LAN sobre sockets reales en loopback (127.0.0.1) con puertos
    /// altos. Verifican rechazo/reconexion por PIN, StartShift por TCP, pose y trafico por
    /// UDP y reapertura limpia del host en los mismos puertos.
    /// </summary>
    [TestFixture]
    public sealed class LanSocketLoopbackRuntimeTests
    {
        private const int MinPort = 18777;
        private const int MaxPort = 18789;
        private const string HostPin = "4827";
        private const string Loopback = "127.0.0.1";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<LanNetworkSessionManager> _managers = new List<LanNetworkSessionManager>();
        private readonly List<ILanTransport> _transports = new List<ILanTransport>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _managers.Count - 1; i >= 0; i--)
            {
                LanNetworkSessionManager manager = _managers[i];
                if (manager != null)
                {
                    manager.DisconnectAndReset();
                    Object.DestroyImmediate(manager.gameObject);
                }
            }

            _managers.Clear();

            for (int i = _transports.Count - 1; i >= 0; i--)
            {
                ILanTransport transport = _transports[i];
                if (transport != null)
                {
                    try
                    {
                        transport.Dispose();
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            _transports.Clear();

            for (int i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null)
                {
                    Object.DestroyImmediate(_objects[i]);
                }
            }

            _objects.Clear();
        }

        [UnityTest]
        public IEnumerator HostAndClient_RejectWrongPin_ThenReconnectWithCorrectPin()
        {
            var realClock = new StopwatchClock();
            Func<double> clock = realClock.Read;

            LanNetworkSessionManager host = CreateManager(CreateSocketTransport(), clock, "LanHost_Test1");
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1);

            Assert.That(
                TryStartHosting(host, "HostTcp", hostLoadout, MinPort, out int tcpPort, out int udpPort, out int discoveryPort),
                Is.True,
                "El host debe abrir la sala en loopback.");
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            LanNetworkSessionManager wrongClient = CreateManager(CreateSocketTransport(), clock, "LanClientWrong_Test1");
            Assert.That(
                wrongClient.JoinRoom(
                    new LanConnectionConfig(Loopback, "1111", tcpPort, udpPort, discoveryPort),
                    "GuestWrong",
                    BuildLoadout(2)),
                Is.True);

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 &&
                   !(host.LobbyState.RejectReason == LanRejectReason.InvalidPin &&
                     wrongClient.LobbyState.Phase == LanLobbyPhase.Rejected))
            {
                TickAll(clock(), host, wrongClient);
                yield return null;
            }

            Assert.That(host.LobbyState.RejectReason, Is.EqualTo(LanRejectReason.InvalidPin));
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest),
                "Un PIN incorrecto no debe sacar al host de la espera de invitado.");
            Assert.That(wrongClient.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.Rejected));

            wrongClient.DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            host.DisconnectAndReset(LanDisconnectReason.LocalCancelled);

            Assert.That(
                TryStartHosting(host, "HostTcp", hostLoadout, tcpPort, out int tcpPort2, out int udpPort2, out int discoveryPort2),
                Is.True,
                "El host debe reabrir la sala para admitir la reconexion.");

            LanNetworkSessionManager goodClient = CreateManager(CreateSocketTransport(), clock, "LanClientGood_Test1");
            Assert.That(
                goodClient.JoinRoom(
                    new LanConnectionConfig(Loopback, HostPin, tcpPort2, udpPort2, discoveryPort2),
                    "GuestGood",
                    BuildLoadout(3)),
                Is.True);

            stopwatch.Restart();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 &&
                   !(host.LobbyState.Phase == LanLobbyPhase.HostingGuestConnected &&
                     goodClient.LobbyState.Phase == LanLobbyPhase.ClientConnectedWaitingHost))
            {
                TickAll(clock(), host, goodClient);
                yield return null;
            }

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(host.LobbyState.GuestPlayerName, Is.EqualTo("GuestGood"));
            Assert.That(host.LobbyState.GuestLoadout.HandlingLevel, Is.EqualTo(3));
            Assert.That(host.LobbyState.GuestLoadout.BusPaintId, Is.EqualTo("paint_ochre"));

            Assert.That(goodClient.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            Assert.That(goodClient.LobbyState.HostPlayerName, Is.EqualTo("HostTcp"));
            Assert.That(goodClient.LobbyState.DaySeed, Is.EqualTo(2024));
            Assert.That(goodClient.LobbyState.DailyEventId, Is.EqualTo("NONE"));
        }

        [UnityTest]
        public IEnumerator StartShiftByTcp_AndBusPoseTrafficByUdp_AreReceived()
        {
            var realClock = new StopwatchClock();
            Func<double> clock = realClock.Read;

            LanNetworkSessionManager host = CreateManager(CreateSocketTransport(), clock, "LanHost_Test2");
            LanNetworkSessionManager client = CreateManager(CreateSocketTransport(), clock, "LanClient_Test2");

            Assert.That(
                TryStartHosting(host, "HostDatagrams", BuildLoadout(1), 18780, out int tcpPort, out int udpPort, out int discoveryPort),
                Is.True);
            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig(Loopback, HostPin, tcpPort, udpPort, discoveryPort),
                    "GuestDatagrams",
                    BuildLoadout(2)),
                Is.True);

            int hostStartEvents = 0;
            double hostCountdown = 0;
            host.OnStartShiftReceived += command =>
            {
                hostStartEvents++;
                hostCountdown = command.CountdownSeconds;
            };

            int clientStartEvents = 0;
            double clientCountdown = 0;
            client.OnStartShiftReceived += command =>
            {
                clientStartEvents++;
                clientCountdown = command.CountdownSeconds;
            };

            LanBusPoseDatagram receivedPose = default;
            int poseEvents = 0;
            host.OnBusPoseReceived += pose =>
            {
                receivedPose = pose;
                poseEvents++;
            };

            LanTrafficSnapshotDatagram receivedSnapshot = default;
            int snapshotEvents = 0;
            host.OnTrafficSnapshotReceived += snapshot =>
            {
                receivedSnapshot = snapshot;
                snapshotEvents++;
            };

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 &&
                   !(host.LobbyState.Phase == LanLobbyPhase.HostingGuestConnected &&
                     client.LobbyState.Phase == LanLobbyPhase.ClientConnectedWaitingHost))
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));

            Assert.That(host.HostRequestStartShift(1.5), Is.True);
            Assert.That(hostStartEvents, Is.EqualTo(1));
            Assert.That(hostCountdown, Is.EqualTo(1.5));

            stopwatch.Restart();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 &&
                   !(clientStartEvents > 0 && client.LobbyState.Phase == LanLobbyPhase.StartingShift))
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(clientStartEvents, Is.EqualTo(1), "El cliente debe recibir StartShift por TCP.");
            Assert.That(clientCountdown, Is.EqualTo(1.5));
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));

            var pose = new LanBusPoseDatagram(
                CoopPlayerSlot.Player2,
                42u,
                1.25f,
                0.5f,
                -3.75f,
                0.1f,
                0.2f,
                0.3f,
                0.9f,
                48.5f,
                6.5f,
                2,
                true,
                false,
                true);
            client.SendBusPose(pose);

            stopwatch.Restart();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 && poseEvents == 0)
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(poseEvents, Is.GreaterThanOrEqualTo(1), "El host debe recibir la pose por UDP.");
            Assert.That(receivedPose.Slot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(receivedPose.Sequence, Is.EqualTo(42u));
            Assert.That(receivedPose.SpeedKmh, Is.EqualTo(48.5f));
            Assert.That(receivedPose.DoorsOpen, Is.True);
            Assert.That(receivedPose.SpeedLimiterEnabled, Is.True);

            var snapshot = new LanTrafficSnapshotDatagram(
                9u,
                new[] { BuildVehicle(0), BuildVehicle(1) });
            client.SendTrafficSnapshot(snapshot);

            stopwatch.Restart();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 && snapshotEvents == 0)
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(snapshotEvents, Is.GreaterThanOrEqualTo(1), "El host debe recibir el snapshot de trafico por UDP.");
            Assert.That(receivedSnapshot.Sequence, Is.EqualTo(9u));
            Assert.That(receivedSnapshot.Vehicles.Length, Is.EqualTo(2));
            Assert.That(receivedSnapshot.Vehicles[0].PoolIndex, Is.EqualTo(0));
            Assert.That(receivedSnapshot.Vehicles[1].PosX, Is.EqualTo(1.5f));
        }

        [UnityTest]
        public IEnumerator Host_ClosesAndReopensImmediatelyOnSamePorts()
        {
            var realClock = new StopwatchClock();
            Func<double> clock = realClock.Read;

            LanNetworkSessionManager host = CreateManager(CreateSocketTransport(), clock, "LanHost_Test3");
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1);

            Assert.That(
                TryStartHosting(host, "HostReopen", hostLoadout, 18783, out int tcpPort, out int udpPort, out int discoveryPort),
                Is.True);
            Assert.That(host.IsLanActive, Is.True);
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            host.DisconnectAndReset(LanDisconnectReason.LocalCancelled);
            Assert.That(host.IsLanActive, Is.False);

            Assert.That(
                host.StartHosting(
                    "HostReopen",
                    hostLoadout,
                    2025,
                    97,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: HostPin,
                    tcpPort: tcpPort,
                    udpPort: udpPort,
                    discoveryPort: discoveryPort),
                Is.True,
                "La reapertura inmediata en los mismos puertos no debe fallar.");
            Assert.That(host.IsLanActive, Is.True);
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            LanNetworkSessionManager client = CreateManager(CreateSocketTransport(), clock, "LanClient_Test3");
            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig(Loopback, HostPin, tcpPort, udpPort, discoveryPort),
                    "GuestReopen",
                    BuildLoadout(2)),
                Is.True);

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed.TotalSeconds < 2.0 &&
                   !(host.LobbyState.Phase == LanLobbyPhase.HostingGuestConnected &&
                     client.LobbyState.Phase == LanLobbyPhase.ClientConnectedWaitingHost))
            {
                TickAll(clock(), host, client);
                yield return null;
            }

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected),
                "El listener reabierto debe aceptar una conexion nueva.");
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
        }

        [Test]
        public void LocalAddressResolver_PrefersWifiWithGateway_OverVirtualBoxVmwareHyperVAndBluetooth()
        {
            IList candidates = CreateCandidateList(
                CreateCandidate("Ethernet", "Realtek PCIe GbE Family Controller",
                    NetworkInterfaceType.Ethernet, false, "192.168.1.10", "255.255.255.0", false),
                CreateCandidate("Ethernet 3", "VirtualBox Host-Only Ethernet Adapter",
                    NetworkInterfaceType.Ethernet, true, "192.168.56.1", "255.255.255.0", false),
                CreateCandidate("VMnet1", "VMware Virtual Ethernet Adapter for VMnet1",
                    NetworkInterfaceType.Ethernet, true, "192.168.142.1", "255.255.255.0", false),
                CreateCandidate("VMnet8", "VMware Virtual Ethernet Adapter for VMnet8",
                    NetworkInterfaceType.Ethernet, true, "192.168.121.1", "255.255.255.0", false),
                CreateCandidate("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter",
                    NetworkInterfaceType.Ethernet, true, "172.30.160.1", "255.255.240.0", false),
                CreateCandidate("Conexión de área local* 10", "Microsoft Wi-Fi Direct Virtual Adapter",
                    NetworkInterfaceType.Ethernet, true, "192.168.137.1", "255.255.255.0", false),
                CreateCandidate("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz",
                    NetworkInterfaceType.Wireless80211, true, "192.168.1.129", "255.255.255.0", true));

            bool selected = TrySelectBestCandidate(candidates, out string selectedIpAddress);

            Assert.That(selected, Is.True);
            Assert.That(selectedIpAddress, Is.EqualTo("192.168.1.129"));
        }

        [Test]
        public void LocalAddressResolver_PrefersPhysicalEthernetWithGateway_OverWifiWithGateway()
        {
            IList candidates = CreateCandidateList(
                CreateCandidate("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz",
                    NetworkInterfaceType.Wireless80211, true, "192.168.1.129", "255.255.255.0", true),
                CreateCandidate("Ethernet", "Realtek PCIe GbE Family Controller",
                    NetworkInterfaceType.Ethernet, true, "192.168.1.50", "255.255.255.0", true));

            bool selected = TrySelectBestCandidate(candidates, out string selectedIpAddress);

            Assert.That(selected, Is.True);
            Assert.That(selectedIpAddress, Is.EqualTo("192.168.1.50"));
        }

        [Test]
        public void LocalAddressResolver_PrefersWifiWithGateway_EvenOverUnknownEthernetWithoutGateway()
        {
            IList candidates = CreateCandidateList(
                CreateCandidate("Ethernet", "Realtek PCIe GbE Family Controller",
                    NetworkInterfaceType.Ethernet, true, "192.168.56.1", "255.255.255.0", false),
                CreateCandidate("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz",
                    NetworkInterfaceType.Wireless80211, true, "192.168.1.129", "255.255.255.0", true));

            bool selected = TrySelectBestCandidate(candidates, out string selectedIpAddress);

            Assert.That(selected, Is.True);
            Assert.That(selectedIpAddress, Is.EqualTo("192.168.1.129"));
        }

        [Test]
        public void LocalAddressResolver_RejectsAllVirtualAndVpnAdapters_ReturningFalse()
        {
            IList candidates = CreateCandidateList(
                CreateCandidate("Ethernet 3", "VirtualBox Host-Only Ethernet Adapter",
                    NetworkInterfaceType.Ethernet, true, "192.168.56.1", "255.255.255.0", false),
                CreateCandidate("VMnet1", "VMware Virtual Ethernet Adapter for VMnet1",
                    NetworkInterfaceType.Ethernet, true, "192.168.142.1", "255.255.255.0", false),
                CreateCandidate("VMnet8", "VMware Virtual Ethernet Adapter for VMnet8",
                    NetworkInterfaceType.Ethernet, true, "192.168.121.1", "255.255.255.0", false),
                CreateCandidate("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter",
                    NetworkInterfaceType.Ethernet, true, "172.30.160.1", "255.255.240.0", false),
                CreateCandidate("Hamachi", "LogMeIn Hamachi Virtual Ethernet Adapter",
                    NetworkInterfaceType.Ethernet, true, "25.10.20.30", "255.0.0.0", false),
                CreateCandidate("Tailscale", "Tailscale Tunnel",
                    NetworkInterfaceType.Ethernet, true, "100.64.1.2", "255.255.255.255", false));

            bool selected = TrySelectBestCandidate(candidates, out string selectedIpAddress);

            Assert.That(selected, Is.False);
            Assert.That(selectedIpAddress, Is.Null,
                "No debe seleccionarse ninguna IP virtual ni VPN; el fallback es 127.0.0.1.");
        }

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------

        private static readonly Type InterfaceCandidateType =
            typeof(LanLocalAddressResolver).Assembly.GetType("CampusBusDriver.Runtime.Net.LanInterfaceCandidate");

        private static object CreateCandidate(
            string name,
            string description,
            NetworkInterfaceType interfaceType,
            bool isUp,
            string ipAddress,
            string subnetMask,
            bool hasIpv4Gateway)
        {
            Assert.That(InterfaceCandidateType, Is.Not.Null,
                "No se encontro el tipo interno LanInterfaceCandidate.");

            ConstructorInfo constructor = InterfaceCandidateType.GetConstructor(new[]
            {
                typeof(string),
                typeof(string),
                typeof(NetworkInterfaceType),
                typeof(bool),
                typeof(string),
                typeof(string),
                typeof(bool)
            });

            Assert.That(constructor, Is.Not.Null,
                "No se encontro el constructor de LanInterfaceCandidate.");

            return constructor.Invoke(new object[]
            {
                name,
                description,
                interfaceType,
                isUp,
                ipAddress,
                subnetMask,
                hasIpv4Gateway
            });
        }

        private static IList CreateCandidateList(params object[] candidates)
        {
            Type listType = typeof(List<>).MakeGenericType(InterfaceCandidateType);
            IList list = (IList)Activator.CreateInstance(listType);
            for (int i = 0; i < candidates.Length; i++)
            {
                list.Add(candidates[i]);
            }

            return list;
        }

        private static bool TrySelectBestCandidate(IList candidates, out string selectedIpAddress)
        {
            selectedIpAddress = null;

            MethodInfo method = typeof(LanLocalAddressResolver).GetMethod(
                "TrySelectBestCandidate",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(method, Is.Not.Null,
                "No se encontro el metodo interno TrySelectBestCandidate.");

            object[] arguments = { candidates, null };
            bool selected = (bool)method.Invoke(null, arguments);

            object selectedCandidate = arguments[1];
            if (selectedCandidate != null)
            {
                PropertyInfo ipAddressProperty = InterfaceCandidateType.GetProperty("IpAddress");
                selectedIpAddress = ipAddressProperty.GetValue(selectedCandidate) as string;
            }

            return selected;
        }

        private LanNetworkSessionManager CreateManager(ILanTransport transport, Func<double> clock, string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            var manager = go.AddComponent<LanNetworkSessionManager>();
            _managers.Add(manager);
            manager.InitializeForTest(transport, clock);
            return manager;
        }

        private SocketLanTransport CreateSocketTransport()
        {
            var transport = new SocketLanTransport();
            _transports.Add(transport);
            return transport;
        }

        private static bool TryStartHosting(
            LanNetworkSessionManager host,
            string hostName,
            LanPlayerLoadoutDto loadout,
            int startPort,
            out int tcpPort,
            out int udpPort,
            out int discoveryPort)
        {
            tcpPort = 0;
            udpPort = 0;
            discoveryPort = 0;

            for (int candidate = startPort; candidate + 2 <= MaxPort; candidate++)
            {
                if (host.StartHosting(
                        hostName,
                        loadout,
                        2024,
                        96,
                        "NONE",
                        BuildSchedule(),
                        explicitPin: HostPin,
                        tcpPort: candidate,
                        udpPort: candidate + 1,
                        discoveryPort: candidate + 2))
                {
                    tcpPort = candidate;
                    udpPort = candidate + 1;
                    discoveryPort = candidate + 2;
                    return true;
                }
            }

            return false;
        }

        private static void TickAll(double now, params LanNetworkSessionManager[] managers)
        {
            for (int i = 0; i < managers.Length; i++)
            {
                if (managers[i] != null)
                {
                    managers[i].TickNetwork(now);
                }
            }
        }

        private static ShiftSchedule BuildSchedule() =>
            new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 0));

        private static LanPlayerLoadoutDto BuildLoadout(int baseLevel) =>
            new LanPlayerLoadoutDto(
                baseLevel,
                baseLevel + 1,
                baseLevel + 2,
                baseLevel + 3,
                baseLevel + 4,
                baseLevel + 5,
                "paint_ochre",
                "acc_luggage");

        private static LanTrafficVehiclePose BuildVehicle(byte index) =>
            new LanTrafficVehiclePose(
                index,
                (byte)(index % 3),
                index * 1.5f,
                index * 0.5f,
                index * -2.25f,
                index * 10f,
                index * 1.25f,
                index * 3.5f);

        private sealed class StopwatchClock
        {
            private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

            public double Read() => _stopwatch.Elapsed.TotalSeconds;
        }
    }
}
