using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Camera;
using CampusBusDriver.Runtime.Coop;
using CampusBusDriver.Runtime.Progression;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Traffic;
using CampusBusDriver.Runtime.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>
    /// Sincroniza la jornada cooperativa por red local: poses de autobus, trafico,
    /// HUD, eventos de sesion, pausa y final autoritativo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LanShiftSynchronizer : MonoBehaviour
    {
        private const float BusPoseIntervalSeconds = 1f / 25f;
        private const float TrafficSnapshotIntervalSeconds = 1f / 25f;
        private const float HudSyncIntervalSeconds = 1f / 10f;
        private const float CountdownReadyResendIntervalSeconds = 0.5f;

        private ShiftSessionController _session;
        private LanNetworkSessionManager _net;
        private TrafficSimulationManager _traffic;
        private DrivingHUDController _hud;
        private PauseMenuController _pause;
        private ShiftSummaryUI _summary;
        private StartShiftPromptUI _startShiftPrompt;

        private bool _subscribed;
        private float _busPoseTimer;
        private float _trafficTimer;
        private float _hudTimer;
        private uint _busSequence;
        private uint _trafficSequence;
        private uint _hudSequence;

        private bool _localReadyForCountdown;
        private bool _remoteReadyForCountdown;
        private bool _countdownStarted;
        private bool _shiftFinishedPacketSent;
        private float _readyResendTimer;
        private float _countdownElapsedSinceGo;

        /// <summary>Enlaza el sincronizador con la sesion y los sistemas de escena.</summary>
        public void Configure(
            ShiftSessionController session,
            LanNetworkSessionManager netManager,
            TrafficSimulationManager traffic = null,
            DrivingHUDController hud = null,
            PauseMenuController pause = null,
            ShiftSummaryUI summary = null,
            StartShiftPromptUI startShiftPrompt = null)
        {
            Unsubscribe();

            _session = session;
            _net = netManager;
            _traffic = traffic;
            _hud = hud;
            _pause = pause;
            _summary = summary;
            _startShiftPrompt = startShiftPrompt;

            _busPoseTimer = 0f;
            _trafficTimer = 0f;
            _hudTimer = 0f;

            _localReadyForCountdown = false;
            _remoteReadyForCountdown = false;
            _countdownStarted = false;
            _shiftFinishedPacketSent = false;
            _readyResendTimer = 0f;
            _countdownElapsedSinceGo = 0f;

            if (_session != null &&
                _session.ActiveCoopVariant == CoopPlayVariant.LanHost &&
                _net != null &&
                _net.HasPendingRemoteCountdownReady)
            {
                _net.ConsumePendingRemoteCountdownReady();
                _remoteReadyForCountdown = true;
            }

            Subscribe();

            _startShiftPrompt?.BindLanSynchronizer(this);

            if (_pause != null && _session != null)
            {
                _pause.ConfigureLanPause(
                    _session.LocalPlayerSlot,
                    RequestPause,
                    RequestResume,
                    RequestAbandon);
            }
        }

        private void Update()
        {
            if (_net == null || !_net.IsLanActive || _session == null)
            {
                return;
            }

            TickSync(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (_net == null || !_net.IsLanActive || _session == null)
            {
                return;
            }

            StepRemoteInterpolation(Time.fixedDeltaTime);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        /// <summary>Avanza los temporizadores de envio y despacha poses, trafico y HUD.</summary>
        public void TickSync(float deltaTime)
        {
            if (_session == null || _net == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);

            if (_session.ActiveCoopVariant == CoopPlayVariant.LanClient &&
                _localReadyForCountdown &&
                !_countdownStarted)
            {
                _readyResendTimer += dt;
                if (_readyResendTimer >= CountdownReadyResendIntervalSeconds)
                {
                    _readyResendTimer = 0f;
                    SendCountdownReady();
                }
            }
            else if (_session.ActiveCoopVariant == CoopPlayVariant.LanHost &&
                     _countdownStarted &&
                     !_session.IsShiftActive)
            {
                _countdownElapsedSinceGo += dt;
            }

            BusController localBus = _session.CoopRig != null ? _session.CoopRig.LocalBus : null;
            if (localBus != null)
            {
                _busPoseTimer += dt;
                if (_busPoseTimer >= BusPoseIntervalSeconds)
                {
                    _busPoseTimer = Mathf.Max(0f, _busPoseTimer - BusPoseIntervalSeconds);
                    _busSequence++;
                    _net.SendBusPose(BuildBusPose(localBus, _session.LocalPlayerSlot, _busSequence));
                }
            }

            if (_session.ActiveCoopVariant != CoopPlayVariant.LanHost)
            {
                return;
            }

            _trafficTimer += dt;
            if (_trafficTimer >= TrafficSnapshotIntervalSeconds)
            {
                _trafficTimer = Mathf.Max(0f, _trafficTimer - TrafficSnapshotIntervalSeconds);
                if (_traffic != null)
                {
                    _trafficSequence++;
                    _net.SendTrafficSnapshot(_traffic.CaptureLanTrafficSnapshot(_trafficSequence));
                }
            }

            _hudTimer += dt;
            if (_hudTimer >= HudSyncIntervalSeconds)
            {
                _hudTimer = Mathf.Max(0f, _hudTimer - HudSyncIntervalSeconds);
                _hudSequence++;
                _net.SendHudSync(BuildHudSync(_hudSequence));
            }
        }

        /// <summary>Avanza la interpolacion del autobus remoto.</summary>
        public void StepRemoteInterpolation(float deltaTime)
        {
            CoopRuntimeRig rig = _session != null ? _session.CoopRig : null;
            rig?.RemoteBusInterpolator?.StepInterpolation(deltaTime);
        }

        /// <summary>Marca al jugador local como listo para iniciar la cuenta atras sincronizada.</summary>
        public void NotifyLocalReadyForCountdown()
        {
            _localReadyForCountdown = true;

            if (_session == null || _net == null)
            {
                return;
            }

            if (_session.ActiveCoopVariant == CoopPlayVariant.LanHost)
            {
                if (_net.HasPendingRemoteCountdownReady)
                {
                    _net.ConsumePendingRemoteCountdownReady();
                    _remoteReadyForCountdown = true;
                }

                TryTriggerSynchronizedCountdownOnHost();
                return;
            }

            if (_session.ActiveCoopVariant == CoopPlayVariant.LanClient && !_countdownStarted)
            {
                SendCountdownReady();
                _readyResendTimer = 0f;
            }
        }

        /// <summary>Registra en el host un incidente generado por el jugador local del cliente.</summary>
        public void ReportLocalIncident(IncidentKind kind, string details, float impactSpeedKmh = 0f)
        {
            if (_session == null || _net == null || !_session.IsLanMode)
            {
                return;
            }

            string textArg = _session.IsLanClientMode ? (details ?? string.Empty) : string.Empty;
            _net.SendSessionEvent(new LanSessionEvent(
                LanSessionEventKind.IncidentRecorded,
                _session.LocalPlayerSlot,
                (int)kind,
                0,
                impactSpeedKmh,
                textArg));
        }

        /// <summary>Notifica al cliente el choque del jugador 1 del host para el audio remoto.</summary>
        public void NotifyHostCollisionForRemoteAudio(float impactSpeedKmh, string details)
        {
            if (_session == null ||
                _net == null ||
                _session.ActiveCoopVariant != CoopPlayVariant.LanHost)
            {
                return;
            }

            _net.SendSessionEvent(new LanSessionEvent(
                LanSessionEventKind.IncidentRecorded,
                CoopPlayerSlot.Player1,
                (int)IncidentKind.Collision,
                0,
                impactSpeedKmh,
                details ?? string.Empty));
        }

        private void TryTriggerSynchronizedCountdownOnHost()
        {
            if (_session == null ||
                _session.ActiveCoopVariant != CoopPlayVariant.LanHost ||
                _countdownStarted ||
                !_localReadyForCountdown ||
                !_remoteReadyForCountdown)
            {
                return;
            }

            _countdownStarted = true;
            _countdownElapsedSinceGo = 0f;
            SendCountdownGoSignal(0f);
            _hud?.HideLanWaitingForStartOverlay();
            _startShiftPrompt?.StartSynchronizedLanCountdown(0f);
        }

        private void SendCountdownReady()
        {
            if (_net == null || _session == null)
            {
                return;
            }

            _net.SendSessionEvent(new LanSessionEvent(
                LanSessionEventKind.CountdownReady,
                _session.LocalPlayerSlot,
                0,
                0,
                0f,
                string.Empty));
        }

        private void SendCountdownGoSignal(float elapsedSeconds)
        {
            if (_net == null || _session == null)
            {
                return;
            }

            _net.SendSessionEvent(new LanSessionEvent(
                LanSessionEventKind.CountdownGoSignal,
                _session.LocalPlayerSlot,
                0,
                0,
                Mathf.Max(0f, elapsedSeconds),
                string.Empty));
        }

        private static LanBusPoseDatagram BuildBusPose(
            BusController bus,
            CoopPlayerSlot slot,
            uint sequence)
        {
            Transform transform = bus.transform;
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;

            float steerAngle = bus.FrontLeftWheel != null ? bus.FrontLeftWheel.steerAngle : 0f;
            bool doorsOpen = bus.GetComponent<BusDoorController>()?.AreDoorsOpen ?? false;
            bool braking = bus.InputReader != null &&
                           (bus.InputReader.BrakeInput > 0.1f || bus.InputReader.HandbrakeInput);

            return new LanBusPoseDatagram(
                slot,
                sequence,
                position.x,
                position.y,
                position.z,
                rotation.x,
                rotation.y,
                rotation.z,
                rotation.w,
                bus.CurrentSpeedKmh,
                steerAngle,
                (byte)(bus.CurrentGear & 0xFF),
                doorsOpen,
                braking,
                bus.SpeedLimiterEnabled);
        }

        private LanHudSyncDatagram BuildHudSync(uint sequence)
        {
            double remainingSeconds = _session.Clock != null
                ? _session.Clock.Snapshot.RemainingGameMinutes * 60.0
                : 0.0;

            byte p1Remaining = ClampByte(_session.GetPlayerRemainingStops(CoopPlayerSlot.Player1));
            byte p2Remaining = ClampByte(_session.GetPlayerRemainingStops(CoopPlayerSlot.Player2));
            byte p1Next = ClampByte(_session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player1));
            byte p2Next = ClampByte(_session.GetPlayerNextExpectedStopIndex(CoopPlayerSlot.Player2));
            byte p1OnBoard = ClampByte(_session.GetPlayerOnBoardCount(CoopPlayerSlot.Player1));
            byte p2OnBoard = ClampByte(_session.GetPlayerOnBoardCount(CoopPlayerSlot.Player2));

            byte flags = 0;
            if (_session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player1)) flags |= 0x01;
            if (_session.IsPlayerStopRequestedActive(CoopPlayerSlot.Player2)) flags |= 0x02;
            if (_session.IsPlayerInExtraTime(CoopPlayerSlot.Player1)) flags |= 0x04;
            if (_session.IsPlayerInExtraTime(CoopPlayerSlot.Player2)) flags |= 0x08;

            return new LanHudSyncDatagram(
                sequence,
                remainingSeconds,
                _session.TotalPassengersTransported,
                _session.PassengerObjective,
                _session.LiveReputationDelta,
                p1Remaining,
                p2Remaining,
                p1Next,
                p2Next,
                p1OnBoard,
                p2OnBoard,
                (float)_session.GetPlayerStress(CoopPlayerSlot.Player1),
                (float)_session.GetPlayerStress(CoopPlayerSlot.Player2),
                flags);
        }

        private static byte ClampByte(int value)
        {
            return (byte)Mathf.Clamp(value, 0, 255);
        }

        private void Subscribe()
        {
            if (_subscribed || _net == null)
            {
                return;
            }

            _net.OnBusPoseReceived += HandleBusPose;
            _net.OnTrafficSnapshotReceived += HandleTrafficSnapshot;
            _net.OnHudSyncReceived += HandleHudSync;
            _net.OnSessionEventReceived += HandleSessionEvent;
            _net.OnShiftFinishedReceived += HandleShiftFinished;
            _net.OnDisconnected += HandleDisconnected;
            _net.OnTrafficImpactReceived += HandleTrafficImpactReceived;

            if (_session != null)
            {
                _session.OnPlayerHornTriggered += HandleLocalPlayerHornTriggered;

                if (_session.ActiveCoopVariant == CoopPlayVariant.LanHost)
                {
                    _session.OnShiftFinished += HandleHostShiftFinished;
                    _session.OnShiftAbandoned += HandleHostShiftAbandoned;
                }
            }

            if (_traffic != null &&
                _session != null &&
                _session.ActiveCoopVariant == CoopPlayVariant.LanClient)
            {
                _traffic.OnLanClientTrafficImpact += HandleLocalClientTrafficImpact;
            }

            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _net == null)
            {
                return;
            }

            _net.OnBusPoseReceived -= HandleBusPose;
            _net.OnTrafficSnapshotReceived -= HandleTrafficSnapshot;
            _net.OnHudSyncReceived -= HandleHudSync;
            _net.OnSessionEventReceived -= HandleSessionEvent;
            _net.OnShiftFinishedReceived -= HandleShiftFinished;
            _net.OnDisconnected -= HandleDisconnected;
            _net.OnTrafficImpactReceived -= HandleTrafficImpactReceived;

            if (_session != null)
            {
                _session.OnPlayerHornTriggered -= HandleLocalPlayerHornTriggered;
                _session.OnShiftFinished -= HandleHostShiftFinished;
                _session.OnShiftAbandoned -= HandleHostShiftAbandoned;
            }

            if (_traffic != null)
            {
                _traffic.OnLanClientTrafficImpact -= HandleLocalClientTrafficImpact;
            }

            _subscribed = false;
        }

        private void HandleBusPose(LanBusPoseDatagram pose)
        {
            CoopRuntimeRig rig = _session != null ? _session.CoopRig : null;
            if (rig == null || pose.Slot != rig.RemotePlayerSlot)
            {
                return;
            }

            rig.RemoteBusInterpolator?.PushRemotePose(pose);
        }

        private void HandleTrafficSnapshot(LanTrafficSnapshotDatagram snapshot)
        {
            if (_session == null || !_session.IsLanClientMode || _traffic == null)
            {
                return;
            }

            _traffic.ApplyLanTrafficSnapshot(snapshot, Time.fixedDeltaTime);
        }

        private void HandleHudSync(LanHudSyncDatagram sync)
        {
            if (_session == null || !_session.IsLanClientMode)
            {
                return;
            }

            _session.ApplyLanHudSync(sync);
        }

        private void HandleSessionEvent(LanSessionEvent sessionEvent)
        {
            if (_session == null)
            {
                return;
            }

            bool isHost = _session.ActiveCoopVariant == CoopPlayVariant.LanHost;

            switch (sessionEvent.Kind)
            {
                case LanSessionEventKind.StopWaveReplenished:
                    _session.ApplyLanStopWaveReplenished(
                        sessionEvent.IntArg1,
                        sessionEvent.IntArg2,
                        sessionEvent.FloatArg > 0.5f);
                    break;

                case LanSessionEventKind.HornTriggered:
                    HandleHornEvent(sessionEvent, isHost);
                    break;

                case LanSessionEventKind.BusRepositioned:
                    HandleBusRepositionedEvent(isHost);
                    break;

                case LanSessionEventKind.IncidentRecorded:
                    HandleIncidentRecorded(sessionEvent, isHost);
                    break;

                case LanSessionEventKind.PauseRequested:
                    _pause?.ApplyRemoteLanPause(sessionEvent.ActorSlot);
                    _hud?.ShowLanRemotePauseOverlay(sessionEvent.ActorSlot);
                    break;

                case LanSessionEventKind.ResumeRequested:
                    _pause?.ApplyRemoteLanResume();
                    _hud?.HideLanRemotePauseOverlay();
                    break;

                case LanSessionEventKind.ShiftAbandoned:
                    if (isHost)
                    {
                        _pause?.ApplyRemoteLanResume();
                        _pause?.ForceCloseLocalPausePanelForLanFinish();
                        _hud?.HideLanRemotePauseOverlay();
                        _hud?.HideLanWaitingForStartOverlay();
                        _session.AbandonShift();
                        _summary?.ShowSummaryForAbandonment();
                    }
                    else
                    {
                        _pause?.ApplyRemoteLanResume();
                        _hud?.HideLanRemotePauseOverlay();
                    }
                    break;

                case LanSessionEventKind.CountdownReady:
                    HandleCountdownReadyEvent(isHost);
                    break;

                case LanSessionEventKind.CountdownGoSignal:
                    HandleCountdownGoSignalEvent(sessionEvent);
                    break;
            }
        }

        private void HandleCountdownReadyEvent(bool isHost)
        {
            if (!isHost)
            {
                return;
            }

            _net?.ConsumePendingRemoteCountdownReady();
            _remoteReadyForCountdown = true;

            if (_countdownStarted)
            {
                SendCountdownGoSignal(_countdownElapsedSinceGo);
                return;
            }

            TryTriggerSynchronizedCountdownOnHost();
        }

        private void HandleCountdownGoSignalEvent(LanSessionEvent sessionEvent)
        {
            if (_session == null ||
                _session.ActiveCoopVariant != CoopPlayVariant.LanClient ||
                _countdownStarted)
            {
                return;
            }

            _countdownStarted = true;
            _countdownElapsedSinceGo = Mathf.Max(0f, sessionEvent.FloatArg);
            _hud?.HideLanWaitingForStartOverlay();
            _startShiftPrompt?.StartSynchronizedLanCountdown(_countdownElapsedSinceGo);
        }

        private void HandleHornEvent(LanSessionEvent sessionEvent, bool isHost)
        {
            if (_session == null || sessionEvent.ActorSlot == _session.LocalPlayerSlot)
            {
                return;
            }

            BusController remoteBus = _session.CoopRig != null ? _session.CoopRig.RemoteBus : null;
            remoteBus?.PlayHornAudio();

            if (!isHost || remoteBus == null || _traffic == null)
            {
                return;
            }

            Transform busTransform = remoteBus.transform;
            _traffic.HandleBusHornAt(
                busTransform.position,
                busTransform.forward,
                remoteBus.CurrentSpeedKmh / 3.6f,
                _session.HornUpgradeLevel);
        }

        private void HandleLocalPlayerHornTriggered(CoopPlayerSlot slot, BusController bus)
        {
            if (_session == null || slot != _session.LocalPlayerSlot)
            {
                return;
            }

            SendSessionEvent(LanSessionEventKind.HornTriggered);
        }

        private void HandleIncidentRecorded(LanSessionEvent sessionEvent, bool isHost)
        {
            if (_session == null)
            {
                return;
            }

            if (isHost)
            {
                _session.RecordLanClientRemoteIncident(
                    sessionEvent.ActorSlot,
                    sessionEvent.IntArg1,
                    sessionEvent.TextArg,
                    sessionEvent.FloatArg);
                return;
            }

            if ((IncidentKind)sessionEvent.IntArg1 != IncidentKind.Collision ||
                sessionEvent.ActorSlot == _session.LocalPlayerSlot)
            {
                return;
            }

            _session.CoopRig?.RemoteBus?.GetComponent<BusCollisionMonitor>()?.PlayRemoteCrashAudio(
                Mathf.Max(sessionEvent.FloatArg, 40f));
        }

        private void HandleTrafficImpactReceived(LanTrafficImpactEvent impact)
        {
            if (_session == null || _session.ActiveCoopVariant != CoopPlayVariant.LanHost)
            {
                return;
            }

            _traffic?.ApplyLanClientTrafficImpact(impact);
        }

        private void HandleLocalClientTrafficImpact(LanTrafficImpactEvent impact)
        {
            _net?.SendTrafficImpact(impact);
        }

        private void HandleHostShiftFinished(ReputationEvaluation evaluation)
        {
            SendShiftFinishedOnce(abandoned: false);
        }

        private void HandleHostShiftAbandoned()
        {
            SendShiftFinishedOnce(abandoned: true);
        }

        private void SendShiftFinishedOnce(bool abandoned)
        {
            if (_shiftFinishedPacketSent || _net == null || _session == null)
            {
                return;
            }

            _shiftFinishedPacketSent = true;

            CoopShiftBreakdown breakdown = _session.HasCoopBreakdown
                ? _session.LastCoopBreakdown
                : default;

            int earnedMoney = 0;
            if (!abandoned && _session.HasEarningsResult)
            {
                earnedMoney = Mathf.RoundToInt((float)_session.LastEarningsResult.TotalEarnings);
            }

            _net.SendShiftFinished(new LanShiftFinishedPayload(
                abandoned,
                !abandoned,
                earnedMoney,
                abandoned ? 0 : _session.LastShiftStarsEarned,
                _session.CurrentReputation,
                _session.GetEffectiveFinalStress(),
                _session.GetEffectiveRedZoneStressSeconds(),
                breakdown));
        }

        private void HandleBusRepositionedEvent(bool isHost)
        {
            if (!isHost || _traffic == null)
            {
                return;
            }

            BusController remoteBus = _session.CoopRig != null ? _session.CoopRig.RemoteBus : null;
            if (remoteBus != null)
            {
                _traffic.ClearVehiclesNearPosition(remoteBus.transform.position, 15f);
            }
        }

        private void HandleShiftFinished(LanShiftFinishedPayload payload)
        {
            if (_session == null || !_session.IsLanClientMode)
            {
                return;
            }

            _pause?.ApplyRemoteLanResume();
            _pause?.ForceCloseLocalPausePanelForLanFinish();
            _hud?.HideLanRemotePauseOverlay();
            _hud?.HideLanWaitingForStartOverlay();

            _session.ApplyLanAuthoritativeShiftFinished(payload);
            _summary?.ShowLanClientSummary(payload);
        }

        private void HandleDisconnected(LanDisconnectReason reason)
        {
            if (reason == LanDisconnectReason.ShiftCompleted ||
                reason == LanDisconnectReason.LocalCancelled ||
                _session == null)
            {
                return;
            }

            _pause?.ApplyRemoteLanResume();
            _pause?.ForceCloseLocalPausePanelForLanFinish();

            if (_hud == null)
            {
                _hud = FindAnyObjectByType<DrivingHUDController>();
            }

            _hud?.HideLanRemotePauseOverlay();
            _hud?.HideLanWaitingForStartOverlay();

            Time.timeScale = 0f;

            CameraFollow localCamera = _session.CameraFollow;
            if (localCamera != null)
            {
                localCamera.IsMenuOpen = true;
                localCamera.RecenterSmooth();
            }

            bool isHost = _session.ActiveCoopVariant == CoopPlayVariant.LanHost;
            _hud?.ShowLanDisconnectOverlay(isHost, ReturnToMenuAfterDisconnect);
        }

        private void ReturnToMenuAfterDisconnect()
        {
            Time.timeScale = 1f;

            CareerManager career = _session != null ? _session.CareerManager : null;
            if (career == null)
            {
                career = FindAnyObjectByType<CareerManager>();
            }

            career?.SetPendingCoopVariant(CoopPlayVariant.None);
            _net?.DisconnectAndReset(LanDisconnectReason.LocalCancelled);

            if (Application.CanStreamedLevelBeLoaded("MainMenuScene"))
            {
                SceneManager.LoadScene("MainMenuScene");
            }
        }

        private void RequestPause()
        {
            SendSessionEvent(LanSessionEventKind.PauseRequested);
        }

        private void RequestResume()
        {
            SendSessionEvent(LanSessionEventKind.ResumeRequested);
        }

        private void RequestAbandon()
        {
            SendSessionEvent(LanSessionEventKind.ShiftAbandoned);
        }

        private void SendSessionEvent(LanSessionEventKind kind)
        {
            if (_net == null || _session == null)
            {
                return;
            }

            _net.SendSessionEvent(new LanSessionEvent(
                kind,
                _session.LocalPlayerSlot,
                0,
                0,
                0f,
                string.Empty));
        }
    }
}
