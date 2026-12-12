using System;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Shift;

namespace CampusBusDriver.Core.Coop.Lan
{
    /// <summary>Instantanea inmutable del estado del lobby LAN.</summary>
    public readonly struct LanLobbyStateSnapshot
    {
        /// <summary>Fase actual.</summary>
        public LanLobbyPhase Phase { get; }

        /// <summary>Rol de la sesion local.</summary>
        public CoopPlayVariant Role { get; }

        /// <summary>Direccion IPv4 del host.</summary>
        public string HostIp { get; }

        /// <summary>PIN de la sala.</summary>
        public string Pin { get; }

        /// <summary>Nombre del jugador host.</summary>
        public string HostPlayerName { get; }

        /// <summary>Nombre del jugador invitado.</summary>
        public string GuestPlayerName { get; }

        /// <summary>Equipamiento del host.</summary>
        public LanPlayerLoadoutDto HostLoadout { get; }

        /// <summary>Equipamiento del invitado.</summary>
        public LanPlayerLoadoutDto GuestLoadout { get; }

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

        /// <summary>Motivo del ultimo rechazo.</summary>
        public LanRejectReason RejectReason { get; }

        /// <summary>Motivo de la ultima desconexion.</summary>
        public LanDisconnectReason DisconnectReason { get; }

        /// <summary>Indica si el host puede arrancar la jornada.</summary>
        public bool CanHostStartShift => Role == CoopPlayVariant.LanHost && Phase == LanLobbyPhase.HostingGuestConnected;

        /// <summary>Crea la instantanea del lobby.</summary>
        public LanLobbyStateSnapshot(
            LanLobbyPhase phase,
            CoopPlayVariant role,
            string hostIp,
            string pin,
            string hostPlayerName,
            string guestPlayerName,
            LanPlayerLoadoutDto hostLoadout,
            LanPlayerLoadoutDto guestLoadout,
            int daySeed,
            int calendarDayNumber,
            string dailyEventId,
            int scheduleStartMinutes,
            int scheduleEndMinutes,
            LanRejectReason rejectReason,
            LanDisconnectReason disconnectReason)
        {
            Phase = phase;
            Role = role;
            HostIp = hostIp ?? string.Empty;
            Pin = pin ?? string.Empty;
            HostPlayerName = hostPlayerName ?? string.Empty;
            GuestPlayerName = guestPlayerName ?? string.Empty;
            HostLoadout = hostLoadout;
            GuestLoadout = guestLoadout;
            DaySeed = daySeed;
            CalendarDayNumber = calendarDayNumber;
            DailyEventId = dailyEventId ?? string.Empty;
            ScheduleStartMinutes = scheduleStartMinutes;
            ScheduleEndMinutes = scheduleEndMinutes;
            RejectReason = rejectReason;
            DisconnectReason = disconnectReason;
        }
    }

    /// <summary>Maquina de estados del lobby LAN cooperativo.</summary>
    public interface ILanLobbyStateMachine
    {
        /// <summary>Se dispara cuando cambia el estado del lobby.</summary>
        event Action<LanLobbyStateSnapshot> StateChanged;

        /// <summary>Se dispara cuando el cliente recibe un inicio de jornada.</summary>
        event Action<LanStartShiftCommand> StartShiftCommandReceived;

        /// <summary>Se dispara cuando la sesion se desconecta.</summary>
        event Action<LanDisconnectReason> Disconnected;

        /// <summary>Abre una sala como host y espera invitado.</summary>
        void OpenHostRoom(
            string hostIp,
            string pin,
            string hostName,
            LanPlayerLoadoutDto hostLoadout,
            int daySeed,
            int calendarDayNumber,
            string dailyEventId,
            ShiftSchedule schedule);

        /// <summary>Inicia la union como cliente y devuelve el saludo a enviar.</summary>
        LanClientHello BeginClientJoin(LanConnectionConfig config, string guestName, LanPlayerLoadoutDto guestLoadout);

        /// <summary>Procesa un saludo recibido en el host.</summary>
        bool ProcessClientHello(LanClientHello hello, out LanHostWelcome response);

        /// <summary>Procesa la bienvenida recibida en el cliente.</summary>
        bool ProcessHostWelcome(LanHostWelcome welcome);

        /// <summary>Construye el comando de inicio cuando el host puede arrancar.</summary>
        bool TryBuildStartShiftCommand(double countdownSeconds, out LanStartShiftCommand command);

        /// <summary>Procesa el comando de inicio recibido en el cliente.</summary>
        void ProcessStartShiftCommand(LanStartShiftCommand command);

        /// <summary>Marca la sesion como en jornada.</summary>
        void MarkInShift();

        /// <summary>Marca la sesion como desconectada.</summary>
        void HandleDisconnect(LanDisconnectReason reason);

        /// <summary>Restablece el lobby a su estado inicial.</summary>
        void Reset();
    }

    /// <summary>Implementacion pura de la maquina de estados del lobby LAN.</summary>
    public sealed class LanLobbyStateMachine : ILanLobbyStateMachine
    {
        private LanLobbyPhase _phase = LanLobbyPhase.Idle;
        private CoopPlayVariant _role = CoopPlayVariant.None;
        private string _hostIp = string.Empty;
        private string _pin = string.Empty;
        private string _hostPlayerName = string.Empty;
        private string _guestPlayerName = string.Empty;
        private LanPlayerLoadoutDto _hostLoadout;
        private LanPlayerLoadoutDto _guestLoadout;
        private int _daySeed;
        private int _calendarDayNumber;
        private string _dailyEventId = string.Empty;
        private int _scheduleStartMinutes;
        private int _scheduleEndMinutes;
        private LanRejectReason _rejectReason = LanRejectReason.None;
        private LanDisconnectReason _disconnectReason = LanDisconnectReason.None;

        /// <summary>Instantanea actual del lobby.</summary>
        public LanLobbyStateSnapshot Snapshot => new LanLobbyStateSnapshot(
            _phase,
            _role,
            _hostIp,
            _pin,
            _hostPlayerName,
            _guestPlayerName,
            _hostLoadout,
            _guestLoadout,
            _daySeed,
            _calendarDayNumber,
            _dailyEventId,
            _scheduleStartMinutes,
            _scheduleEndMinutes,
            _rejectReason,
            _disconnectReason);

        /// <inheritdoc />
        public event Action<LanLobbyStateSnapshot> StateChanged;

        /// <inheritdoc />
        public event Action<LanStartShiftCommand> StartShiftCommandReceived;

        /// <inheritdoc />
        public event Action<LanDisconnectReason> Disconnected;

        /// <inheritdoc />
        public void OpenHostRoom(
            string hostIp,
            string pin,
            string hostName,
            LanPlayerLoadoutDto hostLoadout,
            int daySeed,
            int calendarDayNumber,
            string dailyEventId,
            ShiftSchedule schedule)
        {
            _role = CoopPlayVariant.LanHost;
            _hostIp = hostIp ?? string.Empty;
            _pin = pin ?? string.Empty;
            _hostPlayerName = hostName ?? string.Empty;
            _guestPlayerName = string.Empty;
            _hostLoadout = hostLoadout;
            _guestLoadout = default;
            _daySeed = daySeed;
            _calendarDayNumber = calendarDayNumber;
            _dailyEventId = dailyEventId ?? string.Empty;
            var start = schedule.Start;
            var end = schedule.End;
            _scheduleStartMinutes = (start.Hours * 60) + start.Minutes;
            _scheduleEndMinutes = (end.Hours * 60) + end.Minutes;
            _rejectReason = LanRejectReason.None;
            _disconnectReason = LanDisconnectReason.None;
            SetPhase(LanLobbyPhase.HostingWaitingGuest);
        }

        /// <inheritdoc />
        public LanClientHello BeginClientJoin(LanConnectionConfig config, string guestName, LanPlayerLoadoutDto guestLoadout)
        {
            _role = CoopPlayVariant.LanClient;
            _hostIp = config.HostIp ?? string.Empty;
            _pin = config.Pin ?? string.Empty;
            _guestPlayerName = guestName ?? string.Empty;
            _guestLoadout = guestLoadout;
            _hostPlayerName = string.Empty;
            _hostLoadout = default;
            _rejectReason = LanRejectReason.None;
            _disconnectReason = LanDisconnectReason.None;
            SetPhase(LanLobbyPhase.ClientConnecting);
            return new LanClientHello(LanNetworkDefaults.ProtocolVersion, _pin, _guestPlayerName, _guestLoadout);
        }

        /// <inheritdoc />
        public bool ProcessClientHello(LanClientHello hello, out LanHostWelcome response)
        {
            if (_phase != LanLobbyPhase.HostingWaitingGuest)
            {
                response = BuildRejectWelcome(LanRejectReason.RoomNotAccepting);
                return false;
            }

            if (hello.ProtocolVersion != LanNetworkDefaults.ProtocolVersion)
            {
                _rejectReason = LanRejectReason.ProtocolMismatch;
                response = BuildRejectWelcome(LanRejectReason.ProtocolMismatch);
                RaiseStateChanged();
                return false;
            }

            if (!string.Equals(hello.Pin, _pin, StringComparison.Ordinal))
            {
                _rejectReason = LanRejectReason.InvalidPin;
                response = BuildRejectWelcome(LanRejectReason.InvalidPin);
                RaiseStateChanged();
                return false;
            }

            _guestPlayerName = hello.PlayerName ?? string.Empty;
            _guestLoadout = hello.Loadout;
            _rejectReason = LanRejectReason.None;
            response = new LanHostWelcome(
                true,
                LanRejectReason.None,
                _hostPlayerName,
                _hostLoadout,
                _daySeed,
                _calendarDayNumber,
                _dailyEventId,
                _scheduleStartMinutes,
                _scheduleEndMinutes);
            SetPhase(LanLobbyPhase.HostingGuestConnected);
            return true;
        }

        /// <inheritdoc />
        public bool ProcessHostWelcome(LanHostWelcome welcome)
        {
            if (welcome.Accepted)
            {
                _hostPlayerName = welcome.HostPlayerName ?? string.Empty;
                _hostLoadout = welcome.HostLoadout;
                _daySeed = welcome.DaySeed;
                _calendarDayNumber = welcome.CalendarDayNumber;
                _dailyEventId = welcome.DailyEventId ?? string.Empty;
                _scheduleStartMinutes = welcome.ScheduleStartMinutes;
                _scheduleEndMinutes = welcome.ScheduleEndMinutes;
                _rejectReason = LanRejectReason.None;
                SetPhase(LanLobbyPhase.ClientConnectedWaitingHost);
                return true;
            }

            _rejectReason = welcome.RejectReason;
            SetPhase(LanLobbyPhase.Rejected);
            return false;
        }

        /// <inheritdoc />
        public bool TryBuildStartShiftCommand(double countdownSeconds, out LanStartShiftCommand command)
        {
            if (_phase != LanLobbyPhase.HostingGuestConnected)
            {
                command = default;
                return false;
            }

            command = new LanStartShiftCommand(countdownSeconds);
            SetPhase(LanLobbyPhase.StartingShift);
            return true;
        }

        /// <inheritdoc />
        public void ProcessStartShiftCommand(LanStartShiftCommand command)
        {
            if (_phase != LanLobbyPhase.ClientConnectedWaitingHost)
            {
                return;
            }

            SetPhase(LanLobbyPhase.StartingShift);
            StartShiftCommandReceived?.Invoke(command);
        }

        /// <inheritdoc />
        public void MarkInShift()
        {
            SetPhase(LanLobbyPhase.InShift);
        }

        /// <inheritdoc />
        public void HandleDisconnect(LanDisconnectReason reason)
        {
            _disconnectReason = reason;
            SetPhase(LanLobbyPhase.Disconnected);
            Disconnected?.Invoke(reason);
        }

        /// <inheritdoc />
        public void Reset()
        {
            _phase = LanLobbyPhase.Idle;
            _role = CoopPlayVariant.None;
            _hostIp = string.Empty;
            _pin = string.Empty;
            _hostPlayerName = string.Empty;
            _guestPlayerName = string.Empty;
            _hostLoadout = default;
            _guestLoadout = default;
            _daySeed = 0;
            _calendarDayNumber = 0;
            _dailyEventId = string.Empty;
            _scheduleStartMinutes = 0;
            _scheduleEndMinutes = 0;
            _rejectReason = LanRejectReason.None;
            _disconnectReason = LanDisconnectReason.None;
            RaiseStateChanged();
        }

        private LanHostWelcome BuildRejectWelcome(LanRejectReason reason)
        {
            return new LanHostWelcome(
                false,
                reason,
                _hostPlayerName,
                _hostLoadout,
                _daySeed,
                _calendarDayNumber,
                _dailyEventId,
                _scheduleStartMinutes,
                _scheduleEndMinutes);
        }

        private void SetPhase(LanLobbyPhase phase)
        {
            _phase = phase;
            RaiseStateChanged();
        }

        private void RaiseStateChanged()
        {
            StateChanged?.Invoke(Snapshot);
        }
    }
}
