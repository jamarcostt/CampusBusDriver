using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Economy;

namespace CampusBusDriver.Core.Coop.Lan
{
    /// <summary>Valores por defecto y limites del protocolo de red local.</summary>
    public static class LanNetworkDefaults
    {
        /// <summary>Puerto TCP por defecto.</summary>
        public const int DefaultTcpPort = 7777;

        /// <summary>Puerto UDP por defecto.</summary>
        public const int DefaultUdpPort = 7778;

        /// <summary>Puerto UDP de descubrimiento por defecto.</summary>
        public const int DefaultDiscoveryPort = 7779;

        /// <summary>Version del protocolo.</summary>
        public const byte ProtocolVersion = 1;

        /// <summary>Intervalo de latido en segundos.</summary>
        public const double HeartbeatIntervalSeconds = 1.0;

        /// <summary>Tiempo de espera de conexion en segundos.</summary>
        public const double ConnectionTimeoutSeconds = 5.0;

        /// <summary>Tamano maximo de un paquete en bytes.</summary>
        public const int MaxPacketBytes = 8192;

        /// <summary>Numero maximo de caracteres de una cadena serializada.</summary>
        public const int MaxStringChars = 128;

        /// <summary>Numero maximo de vehiculos de trafico por datagrama.</summary>
        public const int MaxTrafficVehiclesPerDatagram = 32;
    }

    /// <summary>Genera y valida PIN de cuatro digitos para unirse a una sala.</summary>
    public static class LanPinGenerator
    {
        private static readonly Random SharedRandom = new Random(unchecked((int)DateTime.UtcNow.Ticks));

        /// <summary>Genera un PIN entre "1000" y "9999".</summary>
        public static string GeneratePin(Random rng = null)
        {
            Random random = rng ?? SharedRandom;
            int value;
            lock (random)
            {
                value = random.Next(1000, 10000);
            }

            return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Indica si el PIN es exactamente de cuatro digitos.</summary>
        public static bool IsValidPin(string pin)
        {
            if (pin == null || pin.Length != 4)
            {
                return false;
            }

            for (int i = 0; i < pin.Length; i++)
            {
                char c = pin[i];
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Configuracion de conexion de un cliente a una sala local.</summary>
    public readonly struct LanConnectionConfig
    {
        /// <summary>Direccion IPv4 del host.</summary>
        public string HostIp { get; }

        /// <summary>PIN de la sala.</summary>
        public string Pin { get; }

        /// <summary>Puerto TCP.</summary>
        public int TcpPort { get; }

        /// <summary>Puerto UDP.</summary>
        public int UdpPort { get; }

        /// <summary>Puerto UDP de descubrimiento.</summary>
        public int DiscoveryPort { get; }

        /// <summary>Crea la configuracion de conexion con puertos por defecto.</summary>
        public LanConnectionConfig(
            string hostIp,
            string pin,
            int tcpPort = LanNetworkDefaults.DefaultTcpPort,
            int udpPort = LanNetworkDefaults.DefaultUdpPort,
            int discoveryPort = LanNetworkDefaults.DefaultDiscoveryPort)
        {
            HostIp = hostIp;
            Pin = pin;
            TcpPort = tcpPort;
            UdpPort = udpPort;
            DiscoveryPort = discoveryPort;
        }

        /// <summary>Valida la direccion IPv4 y el PIN antes de conectar.</summary>
        public bool TryValidateClientConfig(out string error)
        {
            string trimmed = HostIp?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                error = "La direccion IP del host no puede estar vacia.";
                return false;
            }

            string[] parts = trimmed.Split('.');
            if (parts.Length != 4)
            {
                error = "La direccion IP del host debe tener el formato IPv4 (cuatro octetos).";
                return false;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                string octet = parts[i];
                if (octet.Length < 1 || octet.Length > 3)
                {
                    error = "Cada octeto de la direccion IP debe tener entre uno y tres digitos.";
                    return false;
                }

                for (int j = 0; j < octet.Length; j++)
                {
                    char c = octet[j];
                    if (c < '0' || c > '9')
                    {
                        error = "Cada octeto de la direccion IP solo puede contener digitos.";
                        return false;
                    }
                }

                if (!byte.TryParse(octet, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                {
                    error = "Cada octeto de la direccion IP debe estar entre 0 y 255.";
                    return false;
                }
            }

            if (!LanPinGenerator.IsValidPin(Pin))
            {
                error = "El PIN debe tener exactamente cuatro digitos.";
                return false;
            }

            error = null;
            return true;
        }
    }

    /// <summary>Motivo por el que el host rechaza a un cliente.</summary>
    public enum LanRejectReason : byte
    {
        /// <summary>Sin rechazo.</summary>
        None = 0,

        /// <summary>PIN incorrecto.</summary>
        InvalidPin = 1,

        /// <summary>Version de protocolo incompatible.</summary>
        ProtocolMismatch = 2,

        /// <summary>Sala completa.</summary>
        RoomFull = 3,

        /// <summary>Sala que ya no acepta clientes.</summary>
        RoomNotAccepting = 4
    }

    /// <summary>Motivo por el que termina una conexion.</summary>
    public enum LanDisconnectReason : byte
    {
        /// <summary>Sin desconexion.</summary>
        None = 0,

        /// <summary>Cancelada por el usuario local.</summary>
        LocalCancelled = 1,

        /// <summary>El extremo remoto se desconecto.</summary>
        RemoteDisconnected = 2,

        /// <summary>Tiempo de espera agotado.</summary>
        Timeout = 3,

        /// <summary>La jornada coop termino.</summary>
        ShiftCompleted = 4,

        /// <summary>Error del transporte.</summary>
        TransportError = 5
    }

    /// <summary>Fase del lobby de una sesion por red local.</summary>
    public enum LanLobbyPhase : byte
    {
        /// <summary>Inactivo.</summary>
        Idle = 0,

        /// <summary>Host esperando invitado.</summary>
        HostingWaitingGuest = 1,

        /// <summary>Host con invitado conectado.</summary>
        HostingGuestConnected = 2,

        /// <summary>Cliente conectando.</summary>
        ClientConnecting = 3,

        /// <summary>Cliente conectado esperando al host.</summary>
        ClientConnectedWaitingHost = 4,

        /// <summary>Iniciando jornada.</summary>
        StartingShift = 5,

        /// <summary>Jornada en curso.</summary>
        InShift = 6,

        /// <summary>Rechazado.</summary>
        Rejected = 7,

        /// <summary>Desconectado.</summary>
        Disconnected = 8
    }

    /// <summary>Tipo de paquete del protocolo.</summary>
    public enum LanPacketKind : byte
    {
        /// <summary>Saludo del cliente.</summary>
        ClientHello = 1,

        /// <summary>Bienvenida del host.</summary>
        HostWelcome = 2,

        /// <summary>Inicio de jornada.</summary>
        StartShift = 3,

        /// <summary>Latido de conexion.</summary>
        Heartbeat = 4,

        /// <summary>Aviso de desconexion.</summary>
        Disconnect = 5,

        /// <summary>Pose del autobus.</summary>
        BusPose = 6,

        /// <summary>Instantanea del trafico.</summary>
        TrafficSnapshot = 7,

        /// <summary>Sincronizacion del HUD.</summary>
        HudSync = 8,

        /// <summary>Evento de sesion.</summary>
        SessionEvent = 9,

        /// <summary>Jornada finalizada.</summary>
        ShiftFinished = 10,

        /// <summary>Baliza de descubrimiento.</summary>
        DiscoveryBeacon = 11,

        /// <summary>Evento de impacto de trafico.</summary>
        TrafficImpact = 12
    }

    /// <summary>Tipo de evento de sesion cooperativa.</summary>
    public enum LanSessionEventKind : byte
    {
        /// <summary>Sin evento.</summary>
        None = 0,

        /// <summary>Parada visitada.</summary>
        StopVisited = 1,

        /// <summary>Pasajero embarcado.</summary>
        PassengerBoarded = 2,

        /// <summary>Pasajero desembarcado.</summary>
        PassengerAlighted = 3,

        /// <summary>Oleada de parada repuesta.</summary>
        StopWaveReplenished = 4,

        /// <summary>Claxon accionado.</summary>
        HornTriggered = 5,

        /// <summary>Incidente registrado.</summary>
        IncidentRecorded = 6,

        /// <summary>Autobus reposicionado.</summary>
        BusRepositioned = 7,

        /// <summary>Ciclo completado.</summary>
        CycleCompleted = 8,

        /// <summary>Pausa solicitada.</summary>
        PauseRequested = 9,

        /// <summary>Reanudacion solicitada.</summary>
        ResumeRequested = 10,

        /// <summary>Jornada abandonada.</summary>
        ShiftAbandoned = 11,

        /// <summary>Jugador listo en la cuenta atras.</summary>
        CountdownReady = 12,

        /// <summary>Senal de inicio de la cuenta atras.</summary>
        CountdownGoSignal = 13
    }

    /// <summary>Resumen serializable de mejoras y cosmeticos equipados.</summary>
    public readonly struct LanPlayerLoadoutDto
    {
        /// <summary>Nivel de manejo.</summary>
        public int HandlingLevel { get; }

        /// <summary>Nivel de velocidad.</summary>
        public int SpeedLevel { get; }

        /// <summary>Nivel de aceleracion.</summary>
        public int AccelerationLevel { get; }

        /// <summary>Nivel de puertas.</summary>
        public int DoorsLevel { get; }

        /// <summary>Nivel de confort.</summary>
        public int ComfortLevel { get; }

        /// <summary>Nivel de claxon.</summary>
        public int HornLevel { get; }

        /// <summary>Identificador de la pintura equipada.</summary>
        public string BusPaintId { get; }

        /// <summary>Identificador del accesorio equipado.</summary>
        public string BusAccessoryId { get; }

        /// <summary>Crea el resumen normalizando las cadenas nulas a vacio.</summary>
        public LanPlayerLoadoutDto(
            int handlingLevel,
            int speedLevel,
            int accelerationLevel,
            int doorsLevel,
            int comfortLevel,
            int hornLevel,
            string busPaintId,
            string busAccessoryId)
        {
            HandlingLevel = handlingLevel;
            SpeedLevel = speedLevel;
            AccelerationLevel = accelerationLevel;
            DoorsLevel = doorsLevel;
            ComfortLevel = comfortLevel;
            HornLevel = hornLevel;
            BusPaintId = busPaintId ?? string.Empty;
            BusAccessoryId = busAccessoryId ?? string.Empty;
        }

        /// <summary>Construye el resumen a partir de los snapshots de economia.</summary>
        public static LanPlayerLoadoutDto FromSnapshots(UpgradeStateSnapshot upgrades, CosmeticLoadoutSnapshot cosmetics)
        {
            return new LanPlayerLoadoutDto(
                upgrades.HandlingLevel,
                upgrades.SpeedLevel,
                upgrades.AccelerationLevel,
                upgrades.DoorsLevel,
                upgrades.ComfortLevel,
                upgrades.HornLevel,
                cosmetics.GetEquippedId(CosmeticCategory.BusPaint),
                cosmetics.GetEquippedId(CosmeticCategory.BusAccessory));
        }

        /// <summary>Devuelve solo los cosmeticos equipados (no vacios).</summary>
        public IReadOnlyDictionary<CosmeticCategory, string> ToEquippedCosmeticsMap()
        {
            var map = new Dictionary<CosmeticCategory, string>(2);
            if (!string.IsNullOrEmpty(BusPaintId))
            {
                map[CosmeticCategory.BusPaint] = BusPaintId;
            }

            if (!string.IsNullOrEmpty(BusAccessoryId))
            {
                map[CosmeticCategory.BusAccessory] = BusAccessoryId;
            }

            return map;
        }
    }

    /// <summary>Saludo que envia un cliente al host.</summary>
    public readonly struct LanClientHello
    {
        /// <summary>Version del protocolo del cliente.</summary>
        public byte ProtocolVersion { get; }

        /// <summary>PIN de la sala.</summary>
        public string Pin { get; }

        /// <summary>Nombre del jugador invitado.</summary>
        public string PlayerName { get; }

        /// <summary>Equipamiento del jugador invitado.</summary>
        public LanPlayerLoadoutDto Loadout { get; }

        /// <summary>Crea el saludo normalizando cadenas nulas.</summary>
        public LanClientHello(byte ProtocolVersion, string Pin, string PlayerName, LanPlayerLoadoutDto Loadout)
        {
            this.ProtocolVersion = ProtocolVersion;
            this.Pin = Pin ?? string.Empty;
            this.PlayerName = PlayerName ?? string.Empty;
            this.Loadout = Loadout;
        }
    }

    /// <summary>Respuesta del host a un saludo de cliente.</summary>
    public readonly struct LanHostWelcome
    {
        /// <summary>Indica si se acepta al cliente.</summary>
        public bool Accepted { get; }

        /// <summary>Motivo de rechazo cuando no se acepta.</summary>
        public LanRejectReason RejectReason { get; }

        /// <summary>Nombre del jugador host.</summary>
        public string HostPlayerName { get; }

        /// <summary>Equipamiento del host.</summary>
        public LanPlayerLoadoutDto HostLoadout { get; }

        /// <summary>Semilla del dia.</summary>
        public int DaySeed { get; }

        /// <summary>Numero de dia del calendario.</summary>
        public int CalendarDayNumber { get; }

        /// <summary>Identificador del evento diario.</summary>
        public string DailyEventId { get; }

        /// <summary>Minuto de inicio de la jornada.</summary>
        public int ScheduleStartMinutes { get; }

        /// <summary>Minuto de fin de la jornada.</summary>
        public int ScheduleEndMinutes { get; }

        /// <summary>Crea la respuesta normalizando cadenas nulas.</summary>
        public LanHostWelcome(
            bool Accepted,
            LanRejectReason RejectReason,
            string HostPlayerName,
            LanPlayerLoadoutDto HostLoadout,
            int DaySeed,
            int CalendarDayNumber,
            string DailyEventId,
            int ScheduleStartMinutes,
            int ScheduleEndMinutes)
        {
            this.Accepted = Accepted;
            this.RejectReason = RejectReason;
            this.HostPlayerName = HostPlayerName ?? string.Empty;
            this.HostLoadout = HostLoadout;
            this.DaySeed = DaySeed;
            this.CalendarDayNumber = CalendarDayNumber;
            this.DailyEventId = DailyEventId ?? string.Empty;
            this.ScheduleStartMinutes = ScheduleStartMinutes;
            this.ScheduleEndMinutes = ScheduleEndMinutes;
        }
    }

    /// <summary>Orden para arrancar la jornada con cuenta atras.</summary>
    public readonly struct LanStartShiftCommand
    {
        /// <summary>Segundos de cuenta atras antes de empezar.</summary>
        public double CountdownSeconds { get; }

        /// <summary>Crea el comando de inicio.</summary>
        public LanStartShiftCommand(double CountdownSeconds)
        {
            this.CountdownSeconds = CountdownSeconds;
        }
    }

    /// <summary>Latido de conexion.</summary>
    public readonly struct LanHeartbeat
    {
        /// <summary>Numero de secuencia.</summary>
        public long Sequence { get; }

        /// <summary>Tiempo transcurrido del emisor en segundos.</summary>
        public double SenderElapsedSeconds { get; }

        /// <summary>Crea el latido.</summary>
        public LanHeartbeat(long Sequence, double SenderElapsedSeconds)
        {
            this.Sequence = Sequence;
            this.SenderElapsedSeconds = SenderElapsedSeconds;
        }
    }

    /// <summary>Aviso de desconexion.</summary>
    public readonly struct LanDisconnectNotice
    {
        /// <summary>Motivo de la desconexion.</summary>
        public LanDisconnectReason Reason { get; }

        /// <summary>Mensaje descriptivo.</summary>
        public string Message { get; }

        /// <summary>Crea el aviso normalizando el mensaje nulo.</summary>
        public LanDisconnectNotice(LanDisconnectReason Reason, string Message)
        {
            this.Reason = Reason;
            this.Message = Message ?? string.Empty;
        }
    }

    /// <summary>Pose de un autobus de jugador.</summary>
    public readonly struct LanBusPoseDatagram
    {
        /// <summary>Franja del jugador.</summary>
        public CoopPlayerSlot Slot { get; }

        /// <summary>Numero de secuencia.</summary>
        public uint Sequence { get; }

        /// <summary>Posicion X.</summary>
        public float PosX { get; }

        /// <summary>Posicion Y.</summary>
        public float PosY { get; }

        /// <summary>Posicion Z.</summary>
        public float PosZ { get; }

        /// <summary>Rotacion X.</summary>
        public float RotX { get; }

        /// <summary>Rotacion Y.</summary>
        public float RotY { get; }

        /// <summary>Rotacion Z.</summary>
        public float RotZ { get; }

        /// <summary>Rotacion W.</summary>
        public float RotW { get; }

        /// <summary>Velocidad en kilometros por hora.</summary>
        public float SpeedKmh { get; }

        /// <summary>Angulo de direccion.</summary>
        public float SteerAngle { get; }

        /// <summary>Marcha actual.</summary>
        public byte Gear { get; }

        /// <summary>Indica si las puertas estan abiertas.</summary>
        public bool DoorsOpen { get; }

        /// <summary>Indica si se esta frenando.</summary>
        public bool Braking { get; }

        /// <summary>Indica si el limitador de velocidad esta activo.</summary>
        public bool SpeedLimiterEnabled { get; }

        /// <summary>Crea el datagrama de pose.</summary>
        public LanBusPoseDatagram(
            CoopPlayerSlot Slot,
            uint Sequence,
            float PosX,
            float PosY,
            float PosZ,
            float RotX,
            float RotY,
            float RotZ,
            float RotW,
            float SpeedKmh,
            float SteerAngle,
            byte Gear,
            bool DoorsOpen,
            bool Braking,
            bool SpeedLimiterEnabled)
        {
            this.Slot = Slot;
            this.Sequence = Sequence;
            this.PosX = PosX;
            this.PosY = PosY;
            this.PosZ = PosZ;
            this.RotX = RotX;
            this.RotY = RotY;
            this.RotZ = RotZ;
            this.RotW = RotW;
            this.SpeedKmh = SpeedKmh;
            this.SteerAngle = SteerAngle;
            this.Gear = Gear;
            this.DoorsOpen = DoorsOpen;
            this.Braking = Braking;
            this.SpeedLimiterEnabled = SpeedLimiterEnabled;
        }
    }

    /// <summary>Pose de un vehiculo de trafico dentro de un pool.</summary>
    public readonly struct LanTrafficVehiclePose
    {
        /// <summary>Tamano serializado en bytes.</summary>
        public const int SerializedSize = 26;

        /// <summary>Indice del pool.</summary>
        public byte PoolIndex { get; }

        /// <summary>Banderas de estado (activo, frenando, intermitentes, inmovilizado).</summary>
        public byte ActiveFlags { get; }

        /// <summary>Posicion X.</summary>
        public float PosX { get; }

        /// <summary>Posicion Y.</summary>
        public float PosY { get; }

        /// <summary>Posicion Z.</summary>
        public float PosZ { get; }

        /// <summary>Orientacion en grados.</summary>
        public float YawDeg { get; }

        /// <summary>Inclinacion en grados.</summary>
        public float PitchDeg { get; }

        /// <summary>Velocidad en metros por segundo.</summary>
        public float SpeedMps { get; }

        /// <summary>Crea la pose del vehiculo de trafico.</summary>
        public LanTrafficVehiclePose(
            byte PoolIndex,
            byte ActiveFlags,
            float PosX,
            float PosY,
            float PosZ,
            float YawDeg,
            float PitchDeg,
            float SpeedMps)
        {
            this.PoolIndex = PoolIndex;
            this.ActiveFlags = ActiveFlags;
            this.PosX = PosX;
            this.PosY = PosY;
            this.PosZ = PosZ;
            this.YawDeg = YawDeg;
            this.PitchDeg = PitchDeg;
            this.SpeedMps = SpeedMps;
        }
    }

    /// <summary>Instantanea del trafico compartida entre jugadores.</summary>
    public readonly struct LanTrafficSnapshotDatagram
    {
        /// <summary>Numero de secuencia.</summary>
        public uint Sequence { get; }

        /// <summary>Vehiculos de trafico (maximo 32, nunca nulo).</summary>
        public LanTrafficVehiclePose[] Vehicles { get; }

        /// <summary>Crea la instantanea normalizando el array y su tamano.</summary>
        public LanTrafficSnapshotDatagram(uint Sequence, LanTrafficVehiclePose[] Vehicles)
        {
            this.Sequence = Sequence;

            if (Vehicles == null)
            {
                this.Vehicles = Array.Empty<LanTrafficVehiclePose>();
            }
            else if (Vehicles.Length > LanNetworkDefaults.MaxTrafficVehiclesPerDatagram)
            {
                var trimmed = new LanTrafficVehiclePose[LanNetworkDefaults.MaxTrafficVehiclesPerDatagram];
                Array.Copy(Vehicles, trimmed, trimmed.Length);
                this.Vehicles = trimmed;
            }
            else
            {
                this.Vehicles = Vehicles;
            }
        }
    }

    /// <summary>Evento de impacto contra un vehiculo de trafico.</summary>
    public readonly struct LanTrafficImpactEvent
    {
        /// <summary>Indice del pool.</summary>
        public byte PoolIndex { get; }

        /// <summary>Indica si es un reempujon.</summary>
        public bool IsRePush { get; }

        /// <summary>Velocidad de impacto en metros por segundo.</summary>
        public float ImpactSpeedMps { get; }

        /// <summary>Normal de contacto X.</summary>
        public float ContactNormalX { get; }

        /// <summary>Normal de contacto Y.</summary>
        public float ContactNormalY { get; }

        /// <summary>Normal de contacto Z.</summary>
        public float ContactNormalZ { get; }

        /// <summary>Punto de contacto X.</summary>
        public float ContactPointX { get; }

        /// <summary>Punto de contacto Y.</summary>
        public float ContactPointY { get; }

        /// <summary>Punto de contacto Z.</summary>
        public float ContactPointZ { get; }

        /// <summary>Posicion del autobus X.</summary>
        public float BusPosX { get; }

        /// <summary>Posicion del autobus Y.</summary>
        public float BusPosY { get; }

        /// <summary>Posicion del autobus Z.</summary>
        public float BusPosZ { get; }

        /// <summary>Adelante del autobus X.</summary>
        public float BusForwardX { get; }

        /// <summary>Adelante del autobus Z.</summary>
        public float BusForwardZ { get; }

        /// <summary>Velocidad del autobus X.</summary>
        public float BusVelX { get; }

        /// <summary>Velocidad del autobus Y.</summary>
        public float BusVelY { get; }

        /// <summary>Velocidad del autobus Z.</summary>
        public float BusVelZ { get; }

        /// <summary>Crea el evento de impacto de trafico.</summary>
        public LanTrafficImpactEvent(
            byte PoolIndex,
            bool IsRePush,
            float ImpactSpeedMps,
            float ContactNormalX,
            float ContactNormalY,
            float ContactNormalZ,
            float ContactPointX,
            float ContactPointY,
            float ContactPointZ,
            float BusPosX,
            float BusPosY,
            float BusPosZ,
            float BusForwardX,
            float BusForwardZ,
            float BusVelX,
            float BusVelY,
            float BusVelZ)
        {
            this.PoolIndex = PoolIndex;
            this.IsRePush = IsRePush;
            this.ImpactSpeedMps = ImpactSpeedMps;
            this.ContactNormalX = ContactNormalX;
            this.ContactNormalY = ContactNormalY;
            this.ContactNormalZ = ContactNormalZ;
            this.ContactPointX = ContactPointX;
            this.ContactPointY = ContactPointY;
            this.ContactPointZ = ContactPointZ;
            this.BusPosX = BusPosX;
            this.BusPosY = BusPosY;
            this.BusPosZ = BusPosZ;
            this.BusForwardX = BusForwardX;
            this.BusForwardZ = BusForwardZ;
            this.BusVelX = BusVelX;
            this.BusVelY = BusVelY;
            this.BusVelZ = BusVelZ;
        }
    }

    /// <summary>Sincronizacion del HUD cooperativo.</summary>
    public readonly struct LanHudSyncDatagram
    {
        /// <summary>Numero de secuencia.</summary>
        public uint Sequence { get; }

        /// <summary>Segundos restantes de jornada.</summary>
        public double RemainingClockSeconds { get; }

        /// <summary>Total de pasajeros transportados.</summary>
        public int TotalTransported { get; }

        /// <summary>Objetivo de pasajeros.</summary>
        public int Objective { get; }

        /// <summary>Variacion de reputacion en vivo.</summary>
        public double LiveReputationDelta { get; }

        /// <summary>Paradas restantes del jugador 1.</summary>
        public byte P1RemainingStops { get; }

        /// <summary>Paradas restantes del jugador 2.</summary>
        public byte P2RemainingStops { get; }

        /// <summary>Indice de proxima parada del jugador 1.</summary>
        public byte P1NextStopIndex { get; }

        /// <summary>Indice de proxima parada del jugador 2.</summary>
        public byte P2NextStopIndex { get; }

        /// <summary>Pasajeros a bordo del jugador 1.</summary>
        public byte P1OnBoard { get; }

        /// <summary>Pasajeros a bordo del jugador 2.</summary>
        public byte P2OnBoard { get; }

        /// <summary>Estres del jugador 1.</summary>
        public float P1Stress { get; }

        /// <summary>Estres del jugador 2.</summary>
        public float P2Stress { get; }

        /// <summary>Banderas de estado (parada solicitada, tiempo extra).</summary>
        public byte Flags { get; }

        /// <summary>Crea el datagrama de sincronizacion del HUD.</summary>
        public LanHudSyncDatagram(
            uint Sequence,
            double RemainingClockSeconds,
            int TotalTransported,
            int Objective,
            double LiveReputationDelta,
            byte P1RemainingStops,
            byte P2RemainingStops,
            byte P1NextStopIndex,
            byte P2NextStopIndex,
            byte P1OnBoard,
            byte P2OnBoard,
            float P1Stress,
            float P2Stress,
            byte Flags)
        {
            this.Sequence = Sequence;
            this.RemainingClockSeconds = RemainingClockSeconds;
            this.TotalTransported = TotalTransported;
            this.Objective = Objective;
            this.LiveReputationDelta = LiveReputationDelta;
            this.P1RemainingStops = P1RemainingStops;
            this.P2RemainingStops = P2RemainingStops;
            this.P1NextStopIndex = P1NextStopIndex;
            this.P2NextStopIndex = P2NextStopIndex;
            this.P1OnBoard = P1OnBoard;
            this.P2OnBoard = P2OnBoard;
            this.P1Stress = P1Stress;
            this.P2Stress = P2Stress;
            this.Flags = Flags;
        }
    }

    /// <summary>Evento de sesion cooperativa.</summary>
    public readonly struct LanSessionEvent
    {
        /// <summary>Tipo de evento.</summary>
        public LanSessionEventKind Kind { get; }

        /// <summary>Jugador que origina el evento.</summary>
        public CoopPlayerSlot ActorSlot { get; }

        /// <summary>Primer argumento entero.</summary>
        public int IntArg1 { get; }

        /// <summary>Segundo argumento entero.</summary>
        public int IntArg2 { get; }

        /// <summary>Argumento flotante.</summary>
        public float FloatArg { get; }

        /// <summary>Argumento de texto.</summary>
        public string TextArg { get; }

        /// <summary>Crea el evento normalizando el texto nulo.</summary>
        public LanSessionEvent(
            LanSessionEventKind Kind,
            CoopPlayerSlot ActorSlot,
            int IntArg1,
            int IntArg2,
            float FloatArg,
            string TextArg)
        {
            this.Kind = Kind;
            this.ActorSlot = ActorSlot;
            this.IntArg1 = IntArg1;
            this.IntArg2 = IntArg2;
            this.FloatArg = FloatArg;
            this.TextArg = TextArg ?? string.Empty;
        }
    }

    /// <summary>Resumen final de una jornada cooperativa.</summary>
    public readonly struct LanShiftFinishedPayload
    {
        /// <summary>Indica si la jornada se abandono.</summary>
        public bool Abandoned { get; }

        /// <summary>Indica si se completo la ruta.</summary>
        public bool RouteCompleted { get; }

        /// <summary>Dinero ganado.</summary>
        public int EarnedMoney { get; }

        /// <summary>Estrellas obtenidas.</summary>
        public int StarsEarned { get; }

        /// <summary>Reputacion final.</summary>
        public double FinalReputation { get; }

        /// <summary>Estres final.</summary>
        public double FinalStress { get; }

        /// <summary>Segundos de estres en zona roja.</summary>
        public double RedZoneStressSeconds { get; }

        /// <summary>Desglose por jugador.</summary>
        public CoopShiftBreakdown Breakdown { get; }

        /// <summary>Crea el resumen final de jornada.</summary>
        public LanShiftFinishedPayload(
            bool Abandoned,
            bool RouteCompleted,
            int EarnedMoney,
            int StarsEarned,
            double FinalReputation,
            double FinalStress,
            double RedZoneStressSeconds,
            CoopShiftBreakdown Breakdown)
        {
            this.Abandoned = Abandoned;
            this.RouteCompleted = RouteCompleted;
            this.EarnedMoney = EarnedMoney;
            this.StarsEarned = StarsEarned;
            this.FinalReputation = FinalReputation;
            this.FinalStress = FinalStress;
            this.RedZoneStressSeconds = RedZoneStressSeconds;
            this.Breakdown = Breakdown;
        }
    }

    /// <summary>Baliza de descubrimiento difundida por el host.</summary>
    public readonly struct LanDiscoveryBeacon
    {
        /// <summary>Version del protocolo.</summary>
        public byte ProtocolVersion { get; }

        /// <summary>Nombre del jugador host.</summary>
        public string HostPlayerName { get; }

        /// <summary>Direccion IPv4 anunciada.</summary>
        public string HostIp { get; }

        /// <summary>Puerto TCP.</summary>
        public int TcpPort { get; }

        /// <summary>Puerto UDP.</summary>
        public int UdpPort { get; }

        /// <summary>Indica si la sala ya tiene invitado.</summary>
        public bool HasGuest { get; }

        /// <summary>Crea la baliza normalizando cadenas nulas.</summary>
        public LanDiscoveryBeacon(
            byte ProtocolVersion,
            string HostPlayerName,
            string HostIp,
            int TcpPort,
            int UdpPort,
            bool HasGuest)
        {
            this.ProtocolVersion = ProtocolVersion;
            this.HostPlayerName = HostPlayerName ?? string.Empty;
            this.HostIp = HostIp ?? string.Empty;
            this.TcpPort = TcpPort;
            this.UdpPort = UdpPort;
            this.HasGuest = HasGuest;
        }
    }
}
