using System;
using System.IO;
using System.Text;
using CampusBusDriver.Core.Coop;

namespace CampusBusDriver.Core.Coop.Lan
{
    /// <summary>
    /// Codificador y decodificador binario del protocolo de red local. Todas las
    /// operaciones son defensivas y nunca lanzan por datos nulos, cortos o corruptos.
    /// </summary>
    public static class LanPacketCodec
    {
        /// <summary>Tamano de la cabecera fija en bytes.</summary>
        public const int HeaderSize = 6;

        private const byte Magic0 = (byte)'C';
        private const byte Magic1 = (byte)'B';
        private const byte Magic2 = (byte)'D';
        private const byte Magic3 = (byte)'L';

        private const int MaxStringBytes = LanNetworkDefaults.MaxStringChars * 4;

        /// <summary>Indica si la carga empieza por una cabecera valida y devuelve su tipo.</summary>
        public static bool TryPeekKind(byte[] payload, out LanPacketKind kind)
        {
            kind = default;
            if (payload == null || payload.Length < HeaderSize)
            {
                return false;
            }

            if (payload[0] != Magic0 || payload[1] != Magic1 || payload[2] != Magic2 || payload[3] != Magic3)
            {
                return false;
            }

            if (payload[4] != LanNetworkDefaults.ProtocolVersion)
            {
                return false;
            }

            kind = (LanPacketKind)payload[5];
            return true;
        }

        // ------------------------------------------------------------------
        // Codificacion
        // ------------------------------------------------------------------

        /// <summary>Codifica un saludo de cliente.</summary>
        public static byte[] EncodeClientHello(LanClientHello hello)
        {
            using (var stream = new MemoryStream(256))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.ClientHello);
                writer.Write(hello.ProtocolVersion);
                WriteBoundedString(writer, hello.Pin);
                WriteBoundedString(writer, hello.PlayerName);
                WriteLoadout(writer, hello.Loadout);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica una bienvenida de host.</summary>
        public static byte[] EncodeHostWelcome(LanHostWelcome welcome)
        {
            using (var stream = new MemoryStream(320))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.HostWelcome);
                writer.Write(welcome.Accepted);
                writer.Write((byte)welcome.RejectReason);
                WriteBoundedString(writer, welcome.HostPlayerName);
                WriteLoadout(writer, welcome.HostLoadout);
                writer.Write(welcome.DaySeed);
                writer.Write(welcome.CalendarDayNumber);
                WriteBoundedString(writer, welcome.DailyEventId);
                writer.Write(welcome.ScheduleStartMinutes);
                writer.Write(welcome.ScheduleEndMinutes);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica el comando de inicio de jornada.</summary>
        public static byte[] EncodeStartShift(LanStartShiftCommand command)
        {
            using (var stream = new MemoryStream(HeaderSize + 8))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.StartShift);
                writer.Write(command.CountdownSeconds);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica un latido.</summary>
        public static byte[] EncodeHeartbeat(LanHeartbeat heartbeat)
        {
            using (var stream = new MemoryStream(HeaderSize + 16))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.Heartbeat);
                writer.Write(heartbeat.Sequence);
                writer.Write(heartbeat.SenderElapsedSeconds);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica un aviso de desconexion.</summary>
        public static byte[] EncodeDisconnect(LanDisconnectNotice notice)
        {
            using (var stream = new MemoryStream(128))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.Disconnect);
                writer.Write((byte)notice.Reason);
                WriteBoundedString(writer, notice.Message);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica la pose de un autobus de jugador.</summary>
        public static byte[] EncodeBusPose(LanBusPoseDatagram pose)
        {
            using (var stream = new MemoryStream(HeaderSize + 48))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.BusPose);
                writer.Write((byte)pose.Slot);
                writer.Write(pose.Sequence);
                writer.Write(pose.PosX);
                writer.Write(pose.PosY);
                writer.Write(pose.PosZ);
                writer.Write(pose.RotX);
                writer.Write(pose.RotY);
                writer.Write(pose.RotZ);
                writer.Write(pose.RotW);
                writer.Write(pose.SpeedKmh);
                writer.Write(pose.SteerAngle);
                writer.Write(pose.Gear);
                writer.Write(pose.DoorsOpen);
                writer.Write(pose.Braking);
                writer.Write(pose.SpeedLimiterEnabled);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica una instantanea del trafico.</summary>
        public static byte[] EncodeTrafficSnapshot(LanTrafficSnapshotDatagram snapshot)
        {
            LanTrafficVehiclePose[] vehicles = snapshot.Vehicles ?? Array.Empty<LanTrafficVehiclePose>();
            int count = vehicles.Length > LanNetworkDefaults.MaxTrafficVehiclesPerDatagram
                ? LanNetworkDefaults.MaxTrafficVehiclesPerDatagram
                : vehicles.Length;
            int capacity = HeaderSize + 5 + (count * LanTrafficVehiclePose.SerializedSize);

            using (var stream = new MemoryStream(capacity))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.TrafficSnapshot);
                writer.Write(snapshot.Sequence);
                writer.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    WriteVehicle(writer, vehicles[i]);
                }

                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica la sincronizacion del HUD.</summary>
        public static byte[] EncodeHudSync(LanHudSyncDatagram sync)
        {
            using (var stream = new MemoryStream(HeaderSize + 64))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.HudSync);
                writer.Write(sync.Sequence);
                writer.Write(sync.RemainingClockSeconds);
                writer.Write(sync.TotalTransported);
                writer.Write(sync.Objective);
                writer.Write(sync.LiveReputationDelta);
                writer.Write(sync.P1RemainingStops);
                writer.Write(sync.P2RemainingStops);
                writer.Write(sync.P1NextStopIndex);
                writer.Write(sync.P2NextStopIndex);
                writer.Write(sync.P1OnBoard);
                writer.Write(sync.P2OnBoard);
                writer.Write(sync.P1Stress);
                writer.Write(sync.P2Stress);
                writer.Write(sync.Flags);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica un evento de sesion.</summary>
        public static byte[] EncodeSessionEvent(LanSessionEvent sessionEvent)
        {
            using (var stream = new MemoryStream(128))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.SessionEvent);
                writer.Write((byte)sessionEvent.Kind);
                writer.Write((byte)sessionEvent.ActorSlot);
                writer.Write(sessionEvent.IntArg1);
                writer.Write(sessionEvent.IntArg2);
                writer.Write(sessionEvent.FloatArg);
                WriteBoundedString(writer, sessionEvent.TextArg);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica el resumen final de jornada.</summary>
        public static byte[] EncodeShiftFinished(LanShiftFinishedPayload payload)
        {
            using (var stream = new MemoryStream(160))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.ShiftFinished);
                writer.Write(payload.Abandoned);
                writer.Write(payload.RouteCompleted);
                writer.Write(payload.EarnedMoney);
                writer.Write(payload.StarsEarned);
                writer.Write(payload.FinalReputation);
                writer.Write(payload.FinalStress);
                writer.Write(payload.RedZoneStressSeconds);
                WriteBreakdown(writer, payload.Breakdown);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica una baliza de descubrimiento.</summary>
        public static byte[] EncodeDiscoveryBeacon(LanDiscoveryBeacon beacon)
        {
            using (var stream = new MemoryStream(256))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.DiscoveryBeacon);
                writer.Write(beacon.ProtocolVersion);
                WriteBoundedString(writer, beacon.HostPlayerName);
                WriteBoundedString(writer, beacon.HostIp);
                writer.Write(beacon.TcpPort);
                writer.Write(beacon.UdpPort);
                writer.Write(beacon.HasGuest);
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Codifica un evento de impacto de trafico.</summary>
        public static byte[] EncodeTrafficImpact(LanTrafficImpactEvent impact)
        {
            using (var stream = new MemoryStream(HeaderSize + 62))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                WriteHeader(writer, LanPacketKind.TrafficImpact);
                writer.Write(impact.PoolIndex);
                writer.Write(impact.IsRePush);
                writer.Write(impact.ImpactSpeedMps);
                writer.Write(impact.ContactNormalX);
                writer.Write(impact.ContactNormalY);
                writer.Write(impact.ContactNormalZ);
                writer.Write(impact.ContactPointX);
                writer.Write(impact.ContactPointY);
                writer.Write(impact.ContactPointZ);
                writer.Write(impact.BusPosX);
                writer.Write(impact.BusPosY);
                writer.Write(impact.BusPosZ);
                writer.Write(impact.BusForwardX);
                writer.Write(impact.BusForwardZ);
                writer.Write(impact.BusVelX);
                writer.Write(impact.BusVelY);
                writer.Write(impact.BusVelZ);
                writer.Flush();
                return stream.ToArray();
            }
        }

        // ------------------------------------------------------------------
        // Decodificacion
        // ------------------------------------------------------------------

        /// <summary>Decodifica un saludo de cliente.</summary>
        public static bool TryDecodeClientHello(byte[] payload, out LanClientHello hello)
        {
            hello = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.ClientHello, out _))
                {
                    return false;
                }

                byte protocolVersion = reader.ReadByte();
                if (!TryReadString(reader, out var pin))
                {
                    return false;
                }

                if (!TryReadString(reader, out var playerName))
                {
                    return false;
                }

                if (!TryReadLoadout(reader, out var loadout))
                {
                    return false;
                }

                hello = new LanClientHello(protocolVersion, pin, playerName, loadout);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica una bienvenida de host.</summary>
        public static bool TryDecodeHostWelcome(byte[] payload, out LanHostWelcome welcome)
        {
            welcome = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.HostWelcome, out _))
                {
                    return false;
                }

                bool accepted = reader.ReadBoolean();
                var rejectReason = (LanRejectReason)reader.ReadByte();
                if (!TryReadString(reader, out var hostPlayerName))
                {
                    return false;
                }

                if (!TryReadLoadout(reader, out var hostLoadout))
                {
                    return false;
                }

                int daySeed = reader.ReadInt32();
                int calendarDayNumber = reader.ReadInt32();
                if (!TryReadString(reader, out var dailyEventId))
                {
                    return false;
                }

                int scheduleStartMinutes = reader.ReadInt32();
                int scheduleEndMinutes = reader.ReadInt32();
                welcome = new LanHostWelcome(
                    accepted,
                    rejectReason,
                    hostPlayerName,
                    hostLoadout,
                    daySeed,
                    calendarDayNumber,
                    dailyEventId,
                    scheduleStartMinutes,
                    scheduleEndMinutes);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica el comando de inicio de jornada.</summary>
        public static bool TryDecodeStartShift(byte[] payload, out LanStartShiftCommand command)
        {
            command = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.StartShift, out _))
                {
                    return false;
                }

                command = new LanStartShiftCommand(reader.ReadDouble());
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica un latido.</summary>
        public static bool TryDecodeHeartbeat(byte[] payload, out LanHeartbeat heartbeat)
        {
            heartbeat = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.Heartbeat, out _))
                {
                    return false;
                }

                long sequence = reader.ReadInt64();
                double senderElapsedSeconds = reader.ReadDouble();
                heartbeat = new LanHeartbeat(sequence, senderElapsedSeconds);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica un aviso de desconexion.</summary>
        public static bool TryDecodeDisconnect(byte[] payload, out LanDisconnectNotice notice)
        {
            notice = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.Disconnect, out _))
                {
                    return false;
                }

                var reason = (LanDisconnectReason)reader.ReadByte();
                if (!TryReadString(reader, out var message))
                {
                    return false;
                }

                notice = new LanDisconnectNotice(reason, message);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica la pose de un autobus de jugador.</summary>
        public static bool TryDecodeBusPose(byte[] payload, out LanBusPoseDatagram pose)
        {
            pose = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.BusPose, out _))
                {
                    return false;
                }

                var slot = (CoopPlayerSlot)reader.ReadByte();
                uint sequence = reader.ReadUInt32();
                float posX = reader.ReadSingle();
                float posY = reader.ReadSingle();
                float posZ = reader.ReadSingle();
                float rotX = reader.ReadSingle();
                float rotY = reader.ReadSingle();
                float rotZ = reader.ReadSingle();
                float rotW = reader.ReadSingle();
                float speedKmh = reader.ReadSingle();
                float steerAngle = reader.ReadSingle();
                byte gear = reader.ReadByte();
                bool doorsOpen = reader.ReadBoolean();
                bool braking = reader.ReadBoolean();
                bool speedLimiterEnabled = reader.ReadBoolean();
                pose = new LanBusPoseDatagram(
                    slot,
                    sequence,
                    posX,
                    posY,
                    posZ,
                    rotX,
                    rotY,
                    rotZ,
                    rotW,
                    speedKmh,
                    steerAngle,
                    gear,
                    doorsOpen,
                    braking,
                    speedLimiterEnabled);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica una instantanea del trafico.</summary>
        public static bool TryDecodeTrafficSnapshot(byte[] payload, out LanTrafficSnapshotDatagram snapshot)
        {
            snapshot = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.TrafficSnapshot, out _))
                {
                    return false;
                }

                uint sequence = reader.ReadUInt32();
                int count = reader.ReadByte();
                if (count > LanNetworkDefaults.MaxTrafficVehiclesPerDatagram)
                {
                    return false;
                }

                long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                if (remaining < (long)count * LanTrafficVehiclePose.SerializedSize)
                {
                    return false;
                }

                var vehicles = count == 0
                    ? Array.Empty<LanTrafficVehiclePose>()
                    : new LanTrafficVehiclePose[count];

                for (int i = 0; i < count; i++)
                {
                    vehicles[i] = ReadVehicle(reader);
                }

                snapshot = new LanTrafficSnapshotDatagram(sequence, vehicles);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica la sincronizacion del HUD.</summary>
        public static bool TryDecodeHudSync(byte[] payload, out LanHudSyncDatagram sync)
        {
            sync = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.HudSync, out _))
                {
                    return false;
                }

                uint sequence = reader.ReadUInt32();
                double remainingClockSeconds = reader.ReadDouble();
                int totalTransported = reader.ReadInt32();
                int objective = reader.ReadInt32();
                double liveReputationDelta = reader.ReadDouble();
                byte p1RemainingStops = reader.ReadByte();
                byte p2RemainingStops = reader.ReadByte();
                byte p1NextStopIndex = reader.ReadByte();
                byte p2NextStopIndex = reader.ReadByte();
                byte p1OnBoard = reader.ReadByte();
                byte p2OnBoard = reader.ReadByte();
                float p1Stress = reader.ReadSingle();
                float p2Stress = reader.ReadSingle();
                byte flags = reader.ReadByte();
                sync = new LanHudSyncDatagram(
                    sequence,
                    remainingClockSeconds,
                    totalTransported,
                    objective,
                    liveReputationDelta,
                    p1RemainingStops,
                    p2RemainingStops,
                    p1NextStopIndex,
                    p2NextStopIndex,
                    p1OnBoard,
                    p2OnBoard,
                    p1Stress,
                    p2Stress,
                    flags);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica un evento de sesion.</summary>
        public static bool TryDecodeSessionEvent(byte[] payload, out LanSessionEvent sessionEvent)
        {
            sessionEvent = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.SessionEvent, out _))
                {
                    return false;
                }

                var kind = (LanSessionEventKind)reader.ReadByte();
                var actorSlot = (CoopPlayerSlot)reader.ReadByte();
                int intArg1 = reader.ReadInt32();
                int intArg2 = reader.ReadInt32();
                float floatArg = reader.ReadSingle();
                if (!TryReadString(reader, out var textArg))
                {
                    return false;
                }

                sessionEvent = new LanSessionEvent(kind, actorSlot, intArg1, intArg2, floatArg, textArg);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica el resumen final de jornada.</summary>
        public static bool TryDecodeShiftFinished(byte[] payload, out LanShiftFinishedPayload finished)
        {
            finished = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.ShiftFinished, out _))
                {
                    return false;
                }

                bool abandoned = reader.ReadBoolean();
                bool routeCompleted = reader.ReadBoolean();
                int earnedMoney = reader.ReadInt32();
                int starsEarned = reader.ReadInt32();
                double finalReputation = reader.ReadDouble();
                double finalStress = reader.ReadDouble();
                double redZoneStressSeconds = reader.ReadDouble();
                if (!TryReadBreakdown(reader, out var breakdown))
                {
                    return false;
                }

                finished = new LanShiftFinishedPayload(
                    abandoned,
                    routeCompleted,
                    earnedMoney,
                    starsEarned,
                    finalReputation,
                    finalStress,
                    redZoneStressSeconds,
                    breakdown);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica una baliza de descubrimiento.</summary>
        public static bool TryDecodeDiscoveryBeacon(byte[] payload, out LanDiscoveryBeacon beacon)
        {
            beacon = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.DiscoveryBeacon, out _))
                {
                    return false;
                }

                byte protocolVersion = reader.ReadByte();
                if (!TryReadString(reader, out var hostPlayerName))
                {
                    return false;
                }

                if (!TryReadString(reader, out var hostIp))
                {
                    return false;
                }

                int tcpPort = reader.ReadInt32();
                int udpPort = reader.ReadInt32();
                bool hasGuest = reader.ReadBoolean();
                beacon = new LanDiscoveryBeacon(protocolVersion, hostPlayerName, hostIp, tcpPort, udpPort, hasGuest);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        /// <summary>Decodifica un evento de impacto de trafico.</summary>
        public static bool TryDecodeTrafficImpact(byte[] payload, out LanTrafficImpactEvent impact)
        {
            impact = default;
            if (!TryCreateReader(payload, out var reader))
            {
                return false;
            }

            try
            {
                if (!TryReadHeader(reader, LanPacketKind.TrafficImpact, out _))
                {
                    return false;
                }

                long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                if (remaining < 62L)
                {
                    return false;
                }

                byte poolIndex = reader.ReadByte();
                bool isRePush = reader.ReadBoolean();
                float impactSpeedMps = reader.ReadSingle();
                float contactNormalX = reader.ReadSingle();
                float contactNormalY = reader.ReadSingle();
                float contactNormalZ = reader.ReadSingle();
                float contactPointX = reader.ReadSingle();
                float contactPointY = reader.ReadSingle();
                float contactPointZ = reader.ReadSingle();
                float busPosX = reader.ReadSingle();
                float busPosY = reader.ReadSingle();
                float busPosZ = reader.ReadSingle();
                float busForwardX = reader.ReadSingle();
                float busForwardZ = reader.ReadSingle();
                float busVelX = reader.ReadSingle();
                float busVelY = reader.ReadSingle();
                float busVelZ = reader.ReadSingle();
                impact = new LanTrafficImpactEvent(
                    poolIndex,
                    isRePush,
                    impactSpeedMps,
                    contactNormalX,
                    contactNormalY,
                    contactNormalZ,
                    contactPointX,
                    contactPointY,
                    contactPointZ,
                    busPosX,
                    busPosY,
                    busPosZ,
                    busForwardX,
                    busForwardZ,
                    busVelX,
                    busVelY,
                    busVelZ);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                reader.Dispose();
            }
        }

        // ------------------------------------------------------------------
        // Enmarcado TCP
        // ------------------------------------------------------------------

        /// <summary>Antepone un prefijo int32 little-endian con la longitud del payload.</summary>
        public static byte[] FrameTcpMessage(byte[] payload)
        {
            int length = payload?.Length ?? 0;
            var frame = new byte[4 + length];
            frame[0] = (byte)(length & 0xFF);
            frame[1] = (byte)((length >> 8) & 0xFF);
            frame[2] = (byte)((length >> 16) & 0xFF);
            frame[3] = (byte)((length >> 24) & 0xFF);

            if (length > 0)
            {
                Buffer.BlockCopy(payload, 0, frame, 4, length);
            }

            return frame;
        }

        // ------------------------------------------------------------------
        // Utilidades internas
        // ------------------------------------------------------------------

        private static void WriteHeader(BinaryWriter writer, LanPacketKind kind)
        {
            writer.Write(Magic0);
            writer.Write(Magic1);
            writer.Write(Magic2);
            writer.Write(Magic3);
            writer.Write(LanNetworkDefaults.ProtocolVersion);
            writer.Write((byte)kind);
        }

        private static void WriteBoundedString(BinaryWriter writer, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                writer.Write(0);
                return;
            }

            string bounded = value.Length > LanNetworkDefaults.MaxStringChars
                ? value.Substring(0, LanNetworkDefaults.MaxStringChars)
                : value;

            byte[] bytes = Encoding.UTF8.GetBytes(bounded);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        private static void WriteLoadout(BinaryWriter writer, LanPlayerLoadoutDto loadout)
        {
            writer.Write(loadout.HandlingLevel);
            writer.Write(loadout.SpeedLevel);
            writer.Write(loadout.AccelerationLevel);
            writer.Write(loadout.DoorsLevel);
            writer.Write(loadout.ComfortLevel);
            writer.Write(loadout.HornLevel);
            WriteBoundedString(writer, loadout.BusPaintId);
            WriteBoundedString(writer, loadout.BusAccessoryId);
        }

        private static void WriteVehicle(BinaryWriter writer, LanTrafficVehiclePose vehicle)
        {
            writer.Write(vehicle.PoolIndex);
            writer.Write(vehicle.ActiveFlags);
            writer.Write(vehicle.PosX);
            writer.Write(vehicle.PosY);
            writer.Write(vehicle.PosZ);
            writer.Write(vehicle.YawDeg);
            writer.Write(vehicle.PitchDeg);
            writer.Write(vehicle.SpeedMps);
        }

        private static void WriteBreakdown(BinaryWriter writer, CoopShiftBreakdown breakdown)
        {
            writer.Write(breakdown.IsCooperative);
            WriteStats(writer, breakdown.Player1);
            WriteStats(writer, breakdown.Player2);
            writer.Write(breakdown.Objective);
        }

        private static void WriteStats(BinaryWriter writer, CoopPlayerShiftStats stats)
        {
            writer.Write((byte)stats.Slot);
            writer.Write(stats.TransportedPassengers);
            writer.Write(stats.ExtraTimePassengers);
            writer.Write(stats.IncidentsCount);
            writer.Write(stats.CompletedPrimaryCycle);
            writer.Write(stats.RemainingStops);
        }

        private static bool TryCreateReader(byte[] payload, out BinaryReader reader)
        {
            reader = null;
            if (payload == null || payload.Length < HeaderSize)
            {
                return false;
            }

            reader = new BinaryReader(new MemoryStream(payload, writable: false), Encoding.UTF8);
            return true;
        }

        private static bool TryReadHeader(BinaryReader reader, LanPacketKind expected, out LanPacketKind actual)
        {
            actual = default;
            if (reader.ReadByte() != Magic0)
            {
                return false;
            }

            if (reader.ReadByte() != Magic1)
            {
                return false;
            }

            if (reader.ReadByte() != Magic2)
            {
                return false;
            }

            if (reader.ReadByte() != Magic3)
            {
                return false;
            }

            if (reader.ReadByte() != LanNetworkDefaults.ProtocolVersion)
            {
                return false;
            }

            actual = (LanPacketKind)reader.ReadByte();
            return expected == default(LanPacketKind) || actual == expected;
        }

        private static bool TryReadString(BinaryReader reader, out string value)
        {
            value = string.Empty;
            int byteLength = reader.ReadInt32();
            if (byteLength < 0 || byteLength > MaxStringBytes)
            {
                return false;
            }

            if (byteLength == 0)
            {
                return true;
            }

            long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
            if (remaining < byteLength)
            {
                return false;
            }

            byte[] bytes = reader.ReadBytes(byteLength);
            if (bytes.Length != byteLength)
            {
                return false;
            }

            value = Encoding.UTF8.GetString(bytes);
            return value.Length <= LanNetworkDefaults.MaxStringChars;
        }

        private static bool TryReadLoadout(BinaryReader reader, out LanPlayerLoadoutDto loadout)
        {
            loadout = default;
            int handling = reader.ReadInt32();
            int speed = reader.ReadInt32();
            int acceleration = reader.ReadInt32();
            int doors = reader.ReadInt32();
            int comfort = reader.ReadInt32();
            int horn = reader.ReadInt32();
            if (!TryReadString(reader, out var busPaint))
            {
                return false;
            }

            if (!TryReadString(reader, out var busAccessory))
            {
                return false;
            }

            loadout = new LanPlayerLoadoutDto(handling, speed, acceleration, doors, comfort, horn, busPaint, busAccessory);
            return true;
        }

        private static LanTrafficVehiclePose ReadVehicle(BinaryReader reader)
        {
            return new LanTrafficVehiclePose(
                reader.ReadByte(),
                reader.ReadByte(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle());
        }

        private static bool TryReadBreakdown(BinaryReader reader, out CoopShiftBreakdown breakdown)
        {
            breakdown = default;
            bool isCooperative = reader.ReadBoolean();
            if (!TryReadStats(reader, out var player1))
            {
                return false;
            }

            if (!TryReadStats(reader, out var player2))
            {
                return false;
            }

            int objective = reader.ReadInt32();
            breakdown = new CoopShiftBreakdown(isCooperative, player1, player2, objective);
            return true;
        }

        private static bool TryReadStats(BinaryReader reader, out CoopPlayerShiftStats stats)
        {
            stats = default;
            var slot = (CoopPlayerSlot)reader.ReadByte();
            int transportedPassengers = reader.ReadInt32();
            int extraTimePassengers = reader.ReadInt32();
            int incidentsCount = reader.ReadInt32();
            bool completedPrimaryCycle = reader.ReadBoolean();
            int remainingStops = reader.ReadInt32();
            stats = new CoopPlayerShiftStats(
                slot,
                transportedPassengers,
                extraTimePassengers,
                incidentsCount,
                completedPrimaryCycle,
                remainingStops);
            return true;
        }
    }

    /// <summary>
    /// Acumula bytes TCP y reensambla mensajes completos usando un prefijo int32
    /// little-endian. Soporta fragmentacion y coalescing de frames.
    /// </summary>
    public sealed class LanTcpFrameBuffer
    {
        private byte[] _buffer;
        private int _length;

        /// <summary>Crea el acumulador con la capacidad inicial indicada.</summary>
        public LanTcpFrameBuffer(int initialCapacity = 4096)
        {
            _buffer = new byte[initialCapacity > 0 ? initialCapacity : 4096];
        }

        /// <summary>Numero de bytes pendientes de completar un frame.</summary>
        public int BufferedLength => _length;

        /// <summary>
        /// Anade un bloque de bytes y emite cada frame completo. Devuelve false si
        /// la longitud declarada de un frame es invalida o supera el maximo.
        /// </summary>
        public bool Append(byte[] chunk, int offset, int count, Action<byte[]> onFrameCompleted)
        {
            if (chunk == null || count < 0 || offset < 0 || offset > chunk.Length - count)
            {
                return false;
            }

            if (count > 0)
            {
                EnsureCapacity(_length + count);
                Buffer.BlockCopy(chunk, offset, _buffer, _length, count);
                _length += count;
            }

            int read = 0;
            while (_length - read >= 4)
            {
                int frameLength = ReadInt32LittleEndian(_buffer, read);
                if (frameLength <= 0 || frameLength > LanNetworkDefaults.MaxPacketBytes)
                {
                    _length = 0;
                    return false;
                }

                if (_length - read - 4 < frameLength)
                {
                    break;
                }

                if (onFrameCompleted != null)
                {
                    var frame = new byte[frameLength];
                    Buffer.BlockCopy(_buffer, read + 4, frame, 0, frameLength);
                    onFrameCompleted(frame);
                }

                read += 4 + frameLength;
            }

            Compact(read);
            return true;
        }

        private void Compact(int consumed)
        {
            if (consumed <= 0)
            {
                return;
            }

            int remaining = _length - consumed;
            if (remaining > 0)
            {
                Buffer.BlockCopy(_buffer, consumed, _buffer, 0, remaining);
            }

            _length = remaining;
        }

        private void EnsureCapacity(int required)
        {
            if (_buffer.Length >= required)
            {
                return;
            }

            int newSize = _buffer.Length;
            while (newSize < required)
            {
                newSize *= 2;
            }

            var bigger = new byte[newSize];
            Buffer.BlockCopy(_buffer, 0, bigger, 0, _length);
            _buffer = bigger;
        }

        private static int ReadInt32LittleEndian(byte[] buffer, int index)
        {
            return buffer[index]
                | (buffer[index + 1] << 8)
                | (buffer[index + 2] << 16)
                | (buffer[index + 3] << 24);
        }
    }
}
