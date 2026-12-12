using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Shift;
using CampusBusDriver.Runtime.Net;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CampusBusDriver.Tests.EditMode.Coop
{
    /// <summary>
    /// Verifica el protocolo binario LAN, el enmarcado TCP, la validacion de PIN/IP y la
    /// maquina de estados del lobby, incluyendo el gestor de sesion sobre transporte en memoria.
    /// No usa sockets reales ni categorias lentas.
    /// </summary>
    [TestFixture]
    public sealed class LanProtocolAndLobbyCoreTests
    {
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
                _transports[i]?.Dispose();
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

        // ------------------------------------------------------------------
        // PIN e IP
        // ------------------------------------------------------------------

        [Test]
        public void GeneratePin_IsAlwaysFourDigitsWithinRange()
        {
            var rng = new System.Random(1234);
            for (int i = 0; i < 100; i++)
            {
                string pin = LanPinGenerator.GeneratePin(rng);
                Assert.That(LanPinGenerator.IsValidPin(pin), Is.True, "El PIN generado debe tener cuatro digitos: " + pin);
                Assert.That(int.Parse(pin), Is.InRange(1000, 9999));
            }
        }

        [TestCase("4827", true)]
        [TestCase("abc", false)]
        [TestCase("12", false)]
        [TestCase("12345", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsValidPin_RequiresExactlyFourDigits(string pin, bool expected)
        {
            Assert.That(LanPinGenerator.IsValidPin(pin), Is.EqualTo(expected));
        }

        [TestCase("192.168.1.34", "4827", true)]
        [TestCase("25.10.20.30", "4827", true)]
        [TestCase("127.0.0.1", "4827", true)]
        [TestCase("192.168.1", "4827", false)]
        [TestCase("", "4827", false)]
        [TestCase(null, "4827", false)]
        [TestCase("not-an-ip", "4827", false)]
        [TestCase("999.1.1.1", "4827", false)]
        [TestCase("192.168.1.34", "abc", false)]
        [TestCase("192.168.1.34", "12", false)]
        public void ConnectionConfig_ValidatesIpAndPin(string hostIp, string pin, bool expected)
        {
            var config = new LanConnectionConfig(hostIp, pin, 18777, 18778, 18779);
            bool valid = config.TryValidateClientConfig(out string error);
            Assert.That(valid, Is.EqualTo(expected));
            Assert.That(valid || !string.IsNullOrEmpty(error), Is.True);
        }

        // ------------------------------------------------------------------
        // Codec: round-trip de los paquetes
        // ------------------------------------------------------------------

        [Test]
        public void Codec_ClientHello_RoundTripsWithFullLoadout()
        {
            LanPlayerLoadoutDto loadout = BuildLoadout(1);
            var hello = new LanClientHello(LanNetworkDefaults.ProtocolVersion, "4827", "GuestUno", loadout);

            byte[] payload = LanPacketCodec.EncodeClientHello(hello);

            Assert.That(LanPacketCodec.TryDecodeClientHello(payload, out LanClientHello decoded), Is.True);
            Assert.That(decoded.ProtocolVersion, Is.EqualTo(hello.ProtocolVersion));
            Assert.That(decoded.Pin, Is.EqualTo("4827"));
            Assert.That(decoded.PlayerName, Is.EqualTo("GuestUno"));
            AssertLoadout(decoded.Loadout, loadout);
        }

        [Test]
        public void Codec_HostWelcome_AcceptedAndRejected_RoundTrip()
        {
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(2);
            var accepted = new LanHostWelcome(
                true,
                LanRejectReason.None,
                "HostUno",
                hostLoadout,
                2024,
                128,
                "BONUS_LLUVIA",
                480,
                750);

            byte[] acceptedPayload = LanPacketCodec.EncodeHostWelcome(accepted);
            Assert.That(LanPacketCodec.TryDecodeHostWelcome(acceptedPayload, out LanHostWelcome acceptedDecoded), Is.True);
            Assert.That(acceptedDecoded.Accepted, Is.True);
            Assert.That(acceptedDecoded.RejectReason, Is.EqualTo(LanRejectReason.None));
            Assert.That(acceptedDecoded.HostPlayerName, Is.EqualTo("HostUno"));
            AssertLoadout(acceptedDecoded.HostLoadout, hostLoadout);
            Assert.That(acceptedDecoded.DaySeed, Is.EqualTo(2024));
            Assert.That(acceptedDecoded.CalendarDayNumber, Is.EqualTo(128));
            Assert.That(acceptedDecoded.DailyEventId, Is.EqualTo("BONUS_LLUVIA"));
            Assert.That(acceptedDecoded.ScheduleStartMinutes, Is.EqualTo(480));
            Assert.That(acceptedDecoded.ScheduleEndMinutes, Is.EqualTo(750));

            var rejected = new LanHostWelcome(
                false,
                LanRejectReason.InvalidPin,
                "HostUno",
                hostLoadout,
                2024,
                128,
                "BONUS_LLUVIA",
                480,
                750);

            byte[] rejectedPayload = LanPacketCodec.EncodeHostWelcome(rejected);
            Assert.That(LanPacketCodec.TryDecodeHostWelcome(rejectedPayload, out LanHostWelcome rejectedDecoded), Is.True);
            Assert.That(rejectedDecoded.Accepted, Is.False);
            Assert.That(rejectedDecoded.RejectReason, Is.EqualTo(LanRejectReason.InvalidPin));
        }

        [Test]
        public void Codec_StartShiftHeartbeatAndDisconnect_RoundTrip()
        {
            var start = new LanStartShiftCommand(3.5);
            byte[] startPayload = LanPacketCodec.EncodeStartShift(start);
            Assert.That(LanPacketCodec.TryDecodeStartShift(startPayload, out LanStartShiftCommand startDecoded), Is.True);
            Assert.That(startDecoded.CountdownSeconds, Is.EqualTo(3.5));

            var heartbeat = new LanHeartbeat(9L, 12.75);
            byte[] heartbeatPayload = LanPacketCodec.EncodeHeartbeat(heartbeat);
            Assert.That(LanPacketCodec.TryDecodeHeartbeat(heartbeatPayload, out LanHeartbeat heartbeatDecoded), Is.True);
            Assert.That(heartbeatDecoded.Sequence, Is.EqualTo(9L));
            Assert.That(heartbeatDecoded.SenderElapsedSeconds, Is.EqualTo(12.75));

            var disconnect = new LanDisconnectNotice(LanDisconnectReason.Timeout, "sin respuesta");
            byte[] disconnectPayload = LanPacketCodec.EncodeDisconnect(disconnect);
            Assert.That(LanPacketCodec.TryDecodeDisconnect(disconnectPayload, out LanDisconnectNotice disconnectDecoded), Is.True);
            Assert.That(disconnectDecoded.Reason, Is.EqualTo(LanDisconnectReason.Timeout));
            Assert.That(disconnectDecoded.Message, Is.EqualTo("sin respuesta"));
        }

        [Test]
        public void Codec_BusPose_RoundTrips()
        {
            var pose = new LanBusPoseDatagram(
                CoopPlayerSlot.Player2,
                42u,
                10.5f,
                0.25f,
                -33.75f,
                0.1f,
                0.2f,
                0.3f,
                0.927f,
                54.25f,
                -12.5f,
                3,
                true,
                false,
                true);

            byte[] payload = LanPacketCodec.EncodeBusPose(pose);
            Assert.That(LanPacketCodec.TryDecodeBusPose(payload, out LanBusPoseDatagram decoded), Is.True);

            Assert.That(decoded.Slot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(decoded.Sequence, Is.EqualTo(42u));
            Assert.That(decoded.PosX, Is.EqualTo(10.5f));
            Assert.That(decoded.PosY, Is.EqualTo(0.25f));
            Assert.That(decoded.PosZ, Is.EqualTo(-33.75f));
            Assert.That(decoded.RotX, Is.EqualTo(0.1f));
            Assert.That(decoded.RotY, Is.EqualTo(0.2f));
            Assert.That(decoded.RotZ, Is.EqualTo(0.3f));
            Assert.That(decoded.RotW, Is.EqualTo(0.927f));
            Assert.That(decoded.SpeedKmh, Is.EqualTo(54.25f));
            Assert.That(decoded.SteerAngle, Is.EqualTo(-12.5f));
            Assert.That(decoded.Gear, Is.EqualTo((byte)3));
            Assert.That(decoded.DoorsOpen, Is.True);
            Assert.That(decoded.Braking, Is.False);
            Assert.That(decoded.SpeedLimiterEnabled, Is.True);
        }

        [Test]
        public void Codec_TrafficSnapshot_32Vehicles_RoundTripsAndSerializedUnder1400()
        {
            var vehicles = new LanTrafficVehiclePose[LanNetworkDefaults.MaxTrafficVehiclesPerDatagram];
            for (byte i = 0; i < vehicles.Length; i++)
            {
                vehicles[i] = BuildVehicle(i);
            }

            var snapshot = new LanTrafficSnapshotDatagram(77u, vehicles);
            byte[] payload = LanPacketCodec.EncodeTrafficSnapshot(snapshot);

            Assert.That(payload.Length, Is.LessThan(1400), "Un snapshot de 32 vehiculos debe caber en menos de 1400 bytes.");
            Assert.That(LanPacketCodec.TryDecodeTrafficSnapshot(payload, out LanTrafficSnapshotDatagram decoded), Is.True);
            Assert.That(decoded.Sequence, Is.EqualTo(77u));
            Assert.That(decoded.Vehicles.Length, Is.EqualTo(32));
            Assert.That(decoded.Vehicles[0].PoolIndex, Is.EqualTo(0));
            Assert.That(decoded.Vehicles[1].PosX, Is.EqualTo(1.5f));
            Assert.That(decoded.Vehicles[31].YawDeg, Is.EqualTo(310f));
        }

        [Test]
        public void PacketCodec_RoundTripsTrafficImpact_AndRejectsTruncated()
        {
            var impact = new LanTrafficImpactEvent(
                7,
                true,
                12.75f,
                0.11f,
                0.22f,
                0.33f,
                4.5f,
                5.25f,
                6.75f,
                10.5f,
                1.25f,
                -3.75f,
                0.125f,
                0.875f,
                -1.5f,
                0.5f,
                9.25f);

            byte[] payload = LanPacketCodec.EncodeTrafficImpact(impact);
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(payload, out LanTrafficImpactEvent decoded), Is.True);

            Assert.That(decoded.PoolIndex, Is.EqualTo((byte)7));
            Assert.That(decoded.IsRePush, Is.True);
            Assert.That(decoded.ImpactSpeedMps, Is.EqualTo(12.75f).Within(1e-6f));
            Assert.That(decoded.ContactNormalX, Is.EqualTo(0.11f).Within(1e-6f));
            Assert.That(decoded.ContactNormalY, Is.EqualTo(0.22f).Within(1e-6f));
            Assert.That(decoded.ContactNormalZ, Is.EqualTo(0.33f).Within(1e-6f));
            Assert.That(decoded.ContactPointX, Is.EqualTo(4.5f).Within(1e-6f));
            Assert.That(decoded.ContactPointY, Is.EqualTo(5.25f).Within(1e-6f));
            Assert.That(decoded.ContactPointZ, Is.EqualTo(6.75f).Within(1e-6f));
            Assert.That(decoded.BusPosX, Is.EqualTo(10.5f).Within(1e-6f));
            Assert.That(decoded.BusPosY, Is.EqualTo(1.25f).Within(1e-6f));
            Assert.That(decoded.BusPosZ, Is.EqualTo(-3.75f).Within(1e-6f));
            Assert.That(decoded.BusForwardX, Is.EqualTo(0.125f).Within(1e-6f));
            Assert.That(decoded.BusForwardZ, Is.EqualTo(0.875f).Within(1e-6f));
            Assert.That(decoded.BusVelX, Is.EqualTo(-1.5f).Within(1e-6f));
            Assert.That(decoded.BusVelY, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(decoded.BusVelZ, Is.EqualTo(9.25f).Within(1e-6f));

            Assert.That(LanPacketCodec.TryPeekKind(payload, out LanPacketKind kind), Is.True);
            Assert.That(kind, Is.EqualTo(LanPacketKind.TrafficImpact));

            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(null, out _), Is.False);
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(new byte[] { 1, 2, 3 }, out _), Is.False);

            var truncatedHeader = new byte[LanPacketCodec.HeaderSize];
            Array.Copy(payload, truncatedHeader, truncatedHeader.Length);
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(truncatedHeader, out _), Is.False);

            var truncatedBody = new byte[LanPacketCodec.HeaderSize + 30];
            Array.Copy(payload, truncatedBody, truncatedBody.Length);
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(truncatedBody, out _), Is.False);

            byte[] corruptMagic = (byte[])payload.Clone();
            corruptMagic[0] = (byte)'X';
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(corruptMagic, out _), Is.False);

            byte[] corruptVersion = (byte[])payload.Clone();
            corruptVersion[4] = 99;
            Assert.That(LanPacketCodec.TryDecodeTrafficImpact(corruptVersion, out _), Is.False);
        }

        [Test]
        public void Codec_HudSync_RoundTrips()
        {
            var sync = new LanHudSyncDatagram(
                5u,
                321.5,
                18,
                40,
                -1.25,
                12,
                9,
                3,
                7,
                4,
                2,
                0.25f,
                0.75f,
                3);

            byte[] payload = LanPacketCodec.EncodeHudSync(sync);
            Assert.That(LanPacketCodec.TryDecodeHudSync(payload, out LanHudSyncDatagram decoded), Is.True);

            Assert.That(decoded.Sequence, Is.EqualTo(5u));
            Assert.That(decoded.RemainingClockSeconds, Is.EqualTo(321.5));
            Assert.That(decoded.TotalTransported, Is.EqualTo(18));
            Assert.That(decoded.Objective, Is.EqualTo(40));
            Assert.That(decoded.LiveReputationDelta, Is.EqualTo(-1.25));
            Assert.That(decoded.P1RemainingStops, Is.EqualTo((byte)12));
            Assert.That(decoded.P2RemainingStops, Is.EqualTo((byte)9));
            Assert.That(decoded.P1NextStopIndex, Is.EqualTo((byte)3));
            Assert.That(decoded.P2NextStopIndex, Is.EqualTo((byte)7));
            Assert.That(decoded.P1OnBoard, Is.EqualTo((byte)4));
            Assert.That(decoded.P2OnBoard, Is.EqualTo((byte)2));
            Assert.That(decoded.P1Stress, Is.EqualTo(0.25f));
            Assert.That(decoded.P2Stress, Is.EqualTo(0.75f));
            Assert.That(decoded.Flags, Is.EqualTo((byte)3));
        }

        [Test]
        public void Codec_SessionEvent_RoundTrips()
        {
            var sessionEvent = new LanSessionEvent(
                LanSessionEventKind.PassengerBoarded,
                CoopPlayerSlot.Player2,
                3,
                4,
                0.5f,
                "LC-04");

            byte[] payload = LanPacketCodec.EncodeSessionEvent(sessionEvent);
            Assert.That(LanPacketCodec.TryDecodeSessionEvent(payload, out LanSessionEvent decoded), Is.True);

            Assert.That(decoded.Kind, Is.EqualTo(LanSessionEventKind.PassengerBoarded));
            Assert.That(decoded.ActorSlot, Is.EqualTo(CoopPlayerSlot.Player2));
            Assert.That(decoded.IntArg1, Is.EqualTo(3));
            Assert.That(decoded.IntArg2, Is.EqualTo(4));
            Assert.That(decoded.FloatArg, Is.EqualTo(0.5f));
            Assert.That(decoded.TextArg, Is.EqualTo("LC-04"));
        }

        [Test]
        public void Codec_ShiftFinished_RoundTripsWithBreakdown()
        {
            var player1 = new CoopPlayerShiftStats(CoopPlayerSlot.Player1, 7, 1, 2, true, 3);
            var player2 = new CoopPlayerShiftStats(CoopPlayerSlot.Player2, 5, 0, 1, false, 8);
            var breakdown = new CoopShiftBreakdown(true, player1, player2, 20);

            var payload = new LanShiftFinishedPayload(
                false,
                true,
                145,
                3,
                82.5,
                12.25,
                4.5,
                breakdown);

            byte[] bytes = LanPacketCodec.EncodeShiftFinished(payload);
            Assert.That(LanPacketCodec.TryDecodeShiftFinished(bytes, out LanShiftFinishedPayload decoded), Is.True);

            Assert.That(decoded.Abandoned, Is.False);
            Assert.That(decoded.RouteCompleted, Is.True);
            Assert.That(decoded.EarnedMoney, Is.EqualTo(145));
            Assert.That(decoded.StarsEarned, Is.EqualTo(3));
            Assert.That(decoded.FinalReputation, Is.EqualTo(82.5));
            Assert.That(decoded.FinalStress, Is.EqualTo(12.25));
            Assert.That(decoded.RedZoneStressSeconds, Is.EqualTo(4.5));
            Assert.That(decoded.Breakdown.IsCooperative, Is.True);
            Assert.That(decoded.Breakdown.Objective, Is.EqualTo(20));
            Assert.That(decoded.Breakdown.TotalTransported, Is.EqualTo(12));
            Assert.That(decoded.Breakdown.TotalIncidents, Is.EqualTo(3));
            Assert.That(decoded.Breakdown.Player1.CompletedPrimaryCycle, Is.True);
            Assert.That(decoded.Breakdown.Player2.RemainingStops, Is.EqualTo(8));
        }

        [Test]
        public void Codec_DiscoveryBeacon_RoundTrips()
        {
            var beacon = new LanDiscoveryBeacon(
                LanNetworkDefaults.ProtocolVersion,
                "HostBeacon",
                "192.168.1.34",
                18777,
                18778,
                true);

            byte[] payload = LanPacketCodec.EncodeDiscoveryBeacon(beacon);
            Assert.That(LanPacketCodec.TryDecodeDiscoveryBeacon(payload, out LanDiscoveryBeacon decoded), Is.True);

            Assert.That(decoded.ProtocolVersion, Is.EqualTo(beacon.ProtocolVersion));
            Assert.That(decoded.HostPlayerName, Is.EqualTo("HostBeacon"));
            Assert.That(decoded.HostIp, Is.EqualTo("192.168.1.34"));
            Assert.That(decoded.TcpPort, Is.EqualTo(18777));
            Assert.That(decoded.UdpPort, Is.EqualTo(18778));
            Assert.That(decoded.HasGuest, Is.True);
        }

        // ------------------------------------------------------------------
        // Enmarcado TCP
        // ------------------------------------------------------------------

        [Test]
        public void TcpFrameBuffer_ReassemblesFrameFragmentedInThreeByteBlocks()
        {
            byte[] payload = LanPacketCodec.EncodeHeartbeat(new LanHeartbeat(3L, 1.5));
            byte[] frame = LanPacketCodec.FrameTcpMessage(payload);

            var buffer = new LanTcpFrameBuffer(8);
            var completed = new List<byte[]>();
            for (int offset = 0; offset < frame.Length; offset += 3)
            {
                int count = Math.Min(3, frame.Length - offset);
                bool valid = buffer.Append(frame, offset, count, completed.Add);
                Assert.That(valid, Is.True, "Cada bloque de 3 bytes debe aceptarse.");
            }

            Assert.That(completed.Count, Is.EqualTo(1));
            Assert.That(completed[0], Is.EqualTo(payload));
            Assert.That(buffer.BufferedLength, Is.EqualTo(0));
        }

        [Test]
        public void TcpFrameBuffer_CoalescesTwoFramesInSingleChunk()
        {
            byte[] payload1 = LanPacketCodec.EncodeStartShift(new LanStartShiftCommand(2.0));
            byte[] payload2 = LanPacketCodec.EncodeHeartbeat(new LanHeartbeat(1L, 0.5));
            byte[] frame1 = LanPacketCodec.FrameTcpMessage(payload1);
            byte[] frame2 = LanPacketCodec.FrameTcpMessage(payload2);

            var combined = new byte[frame1.Length + frame2.Length];
            Buffer.BlockCopy(frame1, 0, combined, 0, frame1.Length);
            Buffer.BlockCopy(frame2, 0, combined, frame1.Length, frame2.Length);

            var buffer = new LanTcpFrameBuffer();
            var completed = new List<byte[]>();
            Assert.That(buffer.Append(combined, 0, combined.Length, completed.Add), Is.True);

            Assert.That(completed.Count, Is.EqualTo(2));
            Assert.That(completed[0], Is.EqualTo(payload1));
            Assert.That(completed[1], Is.EqualTo(payload2));
            Assert.That(buffer.BufferedLength, Is.EqualTo(0));
        }

        [Test]
        public void TcpFrameBuffer_RejectsZeroNegativeAndOversizedFrameLengths()
        {
            Assert.That(RejectsDeclaredLength(0), Is.True);
            Assert.That(RejectsDeclaredLength(-1), Is.True);
            Assert.That(RejectsDeclaredLength(LanNetworkDefaults.MaxPacketBytes + 1), Is.True);
            Assert.That(RejectsDeclaredLength(12), Is.False, "Una longitud valida sin payload debe quedar pendiente, no rechazarse.");
        }

        private static bool RejectsDeclaredLength(int declaredLength)
        {
            byte[] prefix = BuildLengthPrefix(declaredLength);
            var buffer = new LanTcpFrameBuffer(8);
            bool valid = buffer.Append(prefix, 0, prefix.Length, _ => { });
            if (!valid)
            {
                Assert.That(buffer.BufferedLength, Is.EqualTo(0));
            }

            return !valid;
        }

        // ------------------------------------------------------------------
        // Defensa del codec
        // ------------------------------------------------------------------

        [Test]
        public void TryPeekKind_AndDecoders_ReturnFalseWithoutThrowingOnNullShortOrCorrupt()
        {
            Assert.That(LanPacketCodec.TryPeekKind(null, out _), Is.False);
            Assert.That(LanPacketCodec.TryPeekKind(new byte[] { 1, 2, 3 }, out _), Is.False);

            byte[] valid = LanPacketCodec.EncodeClientHello(
                new LanClientHello(LanNetworkDefaults.ProtocolVersion, "4827", "Guest", BuildLoadout(1)));

            byte[] truncated = new byte[LanPacketCodec.HeaderSize];
            Array.Copy(valid, truncated, truncated.Length);

            byte[] corruptMagic = (byte[])valid.Clone();
            corruptMagic[0] = (byte)'X';

            byte[] corruptVersion = (byte[])valid.Clone();
            corruptVersion[4] = 99;

            var decoders = new List<Func<byte[], bool>>
            {
                bytes => LanPacketCodec.TryDecodeClientHello(bytes, out _),
                bytes => LanPacketCodec.TryDecodeHostWelcome(bytes, out _),
                bytes => LanPacketCodec.TryDecodeStartShift(bytes, out _),
                bytes => LanPacketCodec.TryDecodeHeartbeat(bytes, out _),
                bytes => LanPacketCodec.TryDecodeDisconnect(bytes, out _),
                bytes => LanPacketCodec.TryDecodeBusPose(bytes, out _),
                bytes => LanPacketCodec.TryDecodeTrafficSnapshot(bytes, out _),
                bytes => LanPacketCodec.TryDecodeHudSync(bytes, out _),
                bytes => LanPacketCodec.TryDecodeSessionEvent(bytes, out _),
                bytes => LanPacketCodec.TryDecodeShiftFinished(bytes, out _),
                bytes => LanPacketCodec.TryDecodeDiscoveryBeacon(bytes, out _)
            };

            foreach (Func<byte[], bool> decoder in decoders)
            {
                Assert.That(decoder(null), Is.False);
                Assert.That(decoder(new byte[] { 1, 2 }), Is.False);
                Assert.That(decoder(truncated), Is.False);
                Assert.That(decoder(corruptMagic), Is.False);
                Assert.That(decoder(corruptVersion), Is.False);
            }

            Assert.That(LanPacketCodec.TryPeekKind(corruptMagic, out _), Is.False);
            Assert.That(LanPacketCodec.TryPeekKind(corruptVersion, out _), Is.False);
        }

        [Test]
        public void Decoder_ReturnsFalseOnOversizedStringDeclaration()
        {
            byte[] payload = BuildClientHelloWithDeclaredStringLength(100000);
            Assert.That(LanPacketCodec.TryDecodeClientHello(payload, out _), Is.False);
        }

        [Test]
        public void Decoder_ReturnsFalseWhenTrafficCountExceedsMaximum()
        {
            byte[] payload = BuildTrafficPayloadWithCount(33);
            Assert.That(LanPacketCodec.TryDecodeTrafficSnapshot(payload, out _), Is.False);
        }

        // ------------------------------------------------------------------
        // Maquina de estados del lobby
        // ------------------------------------------------------------------

        [Test]
        public void LobbyStateMachine_RejectsWrongPin_StaysWaiting_ThenAcceptsCorrectPin()
        {
            var host = new LanLobbyStateMachine();
            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1);
            host.OpenHostRoom("127.0.0.1", "4827", "HostPuro", hostLoadout, 99, 12, "EVT", BuildSchedule());
            Assert.That(host.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));

            var client = new LanLobbyStateMachine();
            LanPlayerLoadoutDto guestLoadout = BuildLoadout(2);
            LanClientHello wrongHello = client.BeginClientJoin(
                new LanConnectionConfig("127.0.0.1", "1111"), "GuestPuro", guestLoadout);

            Assert.That(host.ProcessClientHello(wrongHello, out LanHostWelcome reject), Is.False);
            Assert.That(reject.Accepted, Is.False);
            Assert.That(reject.RejectReason, Is.EqualTo(LanRejectReason.InvalidPin));
            Assert.That(host.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));
            Assert.That(host.Snapshot.RejectReason, Is.EqualTo(LanRejectReason.InvalidPin));

            LanClientHello correctHello = client.BeginClientJoin(
                new LanConnectionConfig("127.0.0.1", "4827"), "GuestPuro", guestLoadout);

            Assert.That(host.ProcessClientHello(correctHello, out LanHostWelcome welcome), Is.True);
            Assert.That(host.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(host.Snapshot.GuestPlayerName, Is.EqualTo("GuestPuro"));
            AssertLoadout(host.Snapshot.GuestLoadout, guestLoadout);

            Assert.That(client.ProcessHostWelcome(welcome), Is.True);
            Assert.That(client.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            Assert.That(client.Snapshot.HostPlayerName, Is.EqualTo("HostPuro"));
            AssertLoadout(client.Snapshot.HostLoadout, hostLoadout);
            Assert.That(client.Snapshot.DaySeed, Is.EqualTo(99));
            Assert.That(client.Snapshot.CalendarDayNumber, Is.EqualTo(12));
            Assert.That(client.Snapshot.DailyEventId, Is.EqualTo("EVT"));
            Assert.That(client.Snapshot.ScheduleStartMinutes, Is.EqualTo(480));
            Assert.That(client.Snapshot.ScheduleEndMinutes, Is.EqualTo(750));

            bool startReceived = false;
            double countdown = 0;
            client.StartShiftCommandReceived += command =>
            {
                startReceived = true;
                countdown = command.CountdownSeconds;
            };

            Assert.That(host.TryBuildStartShiftCommand(2.0, out LanStartShiftCommand startCommand), Is.True);
            Assert.That(host.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));

            client.ProcessStartShiftCommand(startCommand);
            Assert.That(client.Snapshot.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));
            Assert.That(startReceived, Is.True);
            Assert.That(countdown, Is.EqualTo(2.0));
        }

        // ------------------------------------------------------------------
        // Gestor de sesion con transporte en memoria
        // ------------------------------------------------------------------

        [Test]
        public void SessionManager_InMemory_RejectsWrongPinThenAcceptsCorrectPin()
        {
            var clock = new ManualClock();
            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            LanNetworkSessionManager host = CreateManager(hostTransport, clock.Read, "Host_Mem");
            LanNetworkSessionManager client = CreateManager(clientTransport, clock.Read, "Client_Mem");

            LanPlayerLoadoutDto hostLoadout = BuildLoadout(1);
            Assert.That(
                host.StartHosting(
                    "HostMem",
                    hostLoadout,
                    321,
                    45,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: "4827"),
                Is.True);

            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig("127.0.0.1", "1111"),
                    "GuestWrong",
                    BuildLoadout(2)),
                Is.True);

            host.TickNetwork(clock.Now);
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingWaitingGuest));
            Assert.That(host.LobbyState.RejectReason, Is.EqualTo(LanRejectReason.InvalidPin));

            client.TickNetwork(clock.Now);
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.Rejected));

            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig("127.0.0.1", "4827"),
                    "GuestGood",
                    BuildLoadout(3)),
                Is.True);

            host.TickNetwork(clock.Now);
            client.TickNetwork(clock.Now);

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(host.LobbyState.GuestPlayerName, Is.EqualTo("GuestGood"));
            Assert.That(host.LobbyState.GuestLoadout.HandlingLevel, Is.EqualTo(3));
            Assert.That(host.LobbyState.GuestLoadout.BusPaintId, Is.EqualTo("paint_ochre"));

            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            Assert.That(client.LobbyState.HostPlayerName, Is.EqualTo("HostMem"));
            Assert.That(client.LobbyState.DaySeed, Is.EqualTo(321));
            Assert.That(client.LobbyState.DailyEventId, Is.EqualTo("NONE"));
        }

        [Test]
        public void SessionManager_InMemory_HostRequestStartShift_TransitionsBothSidesAndRaisesEvents()
        {
            var clock = new ManualClock();
            (LanNetworkSessionManager host, LanNetworkSessionManager client) = CreateConnectedInMemoryPair(clock);

            int hostEvents = 0;
            double hostCountdown = 0;
            host.OnStartShiftReceived += command =>
            {
                hostEvents++;
                hostCountdown = command.CountdownSeconds;
            };

            int clientEvents = 0;
            double clientCountdown = 0;
            client.OnStartShiftReceived += command =>
            {
                clientEvents++;
                clientCountdown = command.CountdownSeconds;
            };

            Assert.That(host.HostRequestStartShift(2.5), Is.True);
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));
            Assert.That(hostEvents, Is.EqualTo(1));
            Assert.That(hostCountdown, Is.EqualTo(2.5));

            client.TickNetwork(clock.Now);

            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.StartingShift));
            Assert.That(clientEvents, Is.EqualTo(1));
            Assert.That(clientCountdown, Is.EqualTo(2.5));
        }

        [Test]
        public void SessionManager_InMemory_TimesOutAfterAdvancingClockWithoutPackets()
        {
            var clock = new ManualClock();
            (LanNetworkSessionManager host, LanNetworkSessionManager _) = CreateConnectedInMemoryPair(clock);

            int disconnects = 0;
            LanDisconnectReason captured = LanDisconnectReason.None;
            host.OnDisconnected += reason =>
            {
                disconnects++;
                captured = reason;
            };

            clock.Now = 5.1;
            host.TickNetwork(clock.Now);

            Assert.That(disconnects, Is.EqualTo(1));
            Assert.That(captured, Is.EqualTo(LanDisconnectReason.Timeout));
            Assert.That(host.IsLanActive, Is.False);
            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.Disconnected));
            Assert.That(host.LobbyState.DisconnectReason, Is.EqualTo(LanDisconnectReason.Timeout));
        }

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------

        private (LanNetworkSessionManager host, LanNetworkSessionManager client) CreateConnectedInMemoryPair(ManualClock clock)
        {
            var (hostTransport, clientTransport) = InMemoryLanTransport.CreateLinkedPair();
            _transports.Add(hostTransport);
            _transports.Add(clientTransport);

            LanNetworkSessionManager host = CreateManager(hostTransport, clock.Read, "Host_Mem");
            LanNetworkSessionManager client = CreateManager(clientTransport, clock.Read, "Client_Mem");

            Assert.That(
                host.StartHosting(
                    "HostMem",
                    BuildLoadout(1),
                    321,
                    45,
                    "NONE",
                    BuildSchedule(),
                    explicitPin: "4827"),
                Is.True);
            Assert.That(
                client.JoinRoom(
                    new LanConnectionConfig("127.0.0.1", "4827"),
                    "GuestMem",
                    BuildLoadout(2)),
                Is.True);

            host.TickNetwork(clock.Now);
            client.TickNetwork(clock.Now);

            Assert.That(host.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.HostingGuestConnected));
            Assert.That(client.LobbyState.Phase, Is.EqualTo(LanLobbyPhase.ClientConnectedWaitingHost));
            return (host, client);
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

        private static ShiftSchedule BuildSchedule() =>
            new ShiftSchedule(new GameTime(8, 0), new GameTime(12, 30));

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

        private static void AssertLoadout(LanPlayerLoadoutDto actual, LanPlayerLoadoutDto expected)
        {
            Assert.That(actual.HandlingLevel, Is.EqualTo(expected.HandlingLevel));
            Assert.That(actual.SpeedLevel, Is.EqualTo(expected.SpeedLevel));
            Assert.That(actual.AccelerationLevel, Is.EqualTo(expected.AccelerationLevel));
            Assert.That(actual.DoorsLevel, Is.EqualTo(expected.DoorsLevel));
            Assert.That(actual.ComfortLevel, Is.EqualTo(expected.ComfortLevel));
            Assert.That(actual.HornLevel, Is.EqualTo(expected.HornLevel));
            Assert.That(actual.BusPaintId, Is.EqualTo(expected.BusPaintId));
            Assert.That(actual.BusAccessoryId, Is.EqualTo(expected.BusAccessoryId));
        }

        private static byte[] BuildLengthPrefix(int length)
        {
            var prefix = new byte[4];
            prefix[0] = (byte)(length & 0xFF);
            prefix[1] = (byte)((length >> 8) & 0xFF);
            prefix[2] = (byte)((length >> 16) & 0xFF);
            prefix[3] = (byte)((length >> 24) & 0xFF);
            return prefix;
        }

        private static byte[] BuildClientHelloWithDeclaredStringLength(int declaredByteLength)
        {
            using (var stream = new MemoryStream(64))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.ClientHello);
                writer.Write(LanNetworkDefaults.ProtocolVersion);
                writer.Write(declaredByteLength);
                writer.Write(Encoding.UTF8.GetBytes("0123456789"));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static byte[] BuildTrafficPayloadWithCount(byte count)
        {
            using (var stream = new MemoryStream(64 + (count * LanTrafficVehiclePose.SerializedSize)))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.TrafficSnapshot);
                writer.Write(1u);
                writer.Write(count);
                int remaining = count * LanTrafficVehiclePose.SerializedSize;
                for (int i = 0; i < remaining; i++)
                {
                    writer.Write((byte)0);
                }

                writer.Flush();
                return stream.ToArray();
            }
        }

        private static void WriteHeader(BinaryWriter writer, LanPacketKind kind)
        {
            writer.Write((byte)'C');
            writer.Write((byte)'B');
            writer.Write((byte)'D');
            writer.Write((byte)'L');
            writer.Write(LanNetworkDefaults.ProtocolVersion);
            writer.Write((byte)kind);
        }

        private sealed class ManualClock
        {
            public double Now;

            public double Read() => Now;
        }
    }
}
