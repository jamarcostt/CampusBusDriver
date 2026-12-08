using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Pedestrians
{
    /// <summary>
    /// Planificador puro y determinista de oleadas de peatones para un paso de cebra.
    /// </summary>
    public sealed class CrosswalkWaveModel
    {
        private struct PendingSpawn
        {
            public bool IsPending;
            public double RemainingDelaySeconds;
            public CrosswalkWaveSpawnDirective Directive;
        }

        private readonly CrosswalkWaveConfig _config;
        private readonly Random _rng;
        private readonly bool[] _slotActive;
        private readonly PendingSpawn[] _pendingSpawns;
        private int _pendingCount;

        public bool IsWaveActive { get; private set; }
        public double CooldownRemainingSeconds { get; private set; }
        public int ActiveSlotCount { get; private set; }

        public CrosswalkWaveModel(
            CrosswalkWaveConfig config,
            int seed,
            double? initialCooldownOverrideSeconds = null)
        {
            if (config.MinWaveSize < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(config),
                    "La configuración de oleadas debe inicializarse con rangos válidos (MinWaveSize >= 1).");
            }

            if (initialCooldownOverrideSeconds.HasValue &&
                (double.IsNaN(initialCooldownOverrideSeconds.Value) ||
                 double.IsInfinity(initialCooldownOverrideSeconds.Value)))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialCooldownOverrideSeconds),
                    "El cooldown inicial debe ser un número finito.");
            }

            _config = config;
            _rng = new Random(seed);
            _slotActive = new bool[_config.MaxWaveSize];
            _pendingSpawns = new PendingSpawn[_config.MaxWaveSize];

            if (initialCooldownOverrideSeconds.HasValue)
            {
                CooldownRemainingSeconds = Math.Max(0.0, initialCooldownOverrideSeconds.Value);
            }
            else
            {
                double maxInitial = Math.Max(1.5, _config.MaxCooldownSeconds * 0.75);
                CooldownRemainingSeconds = 1.5 + _rng.NextDouble() * (maxInitial - 1.5);
            }
        }

        public void Advance(
            double deltaSeconds,
            double activityMultiplier,
            List<CrosswalkWaveSpawnDirective> spawnsOut)
        {
            if (spawnsOut == null)
            {
                throw new ArgumentNullException(nameof(spawnsOut));
            }

            spawnsOut.Clear();

            if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deltaSeconds),
                    "El delta de tiempo debe ser un número finito no negativo.");
            }

            if (deltaSeconds <= 0.0)
            {
                return;
            }

            if (!IsWaveActive)
            {
                double mult = double.IsNaN(activityMultiplier) || double.IsInfinity(activityMultiplier)
                    ? 1.0
                    : Math.Max(0.25, Math.Min(3.0, activityMultiplier));

                CooldownRemainingSeconds -= deltaSeconds * mult;
                if (CooldownRemainingSeconds <= 0.0)
                {
                    CooldownRemainingSeconds = 0.0;
                    int waveSize = _rng.Next(_config.MinWaveSize, _config.MaxWaveSize + 1);
                    StartWaveInternal(waveSize, null, staggered: true, spawnsOut);
                }
            }
            else if (_pendingCount > 0)
            {
                for (int i = 0; i < _pendingSpawns.Length; i++)
                {
                    if (!_pendingSpawns[i].IsPending)
                    {
                        continue;
                    }

                    _pendingSpawns[i].RemainingDelaySeconds -= deltaSeconds;
                    if (_pendingSpawns[i].RemainingDelaySeconds <= 0.0)
                    {
                        CrosswalkWaveSpawnDirective directive = _pendingSpawns[i].Directive;
                        _pendingSpawns[i] = default;
                        _pendingCount--;
                        EmitDirective(directive, spawnsOut);
                    }
                }
            }
        }

        public void NotifySlotCompleted(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotActive.Length)
            {
                return;
            }

            if (_slotActive[slotIndex])
            {
                _slotActive[slotIndex] = false;
                ActiveSlotCount = Math.Max(0, ActiveSlotCount - 1);
            }

            if (IsWaveActive && ActiveSlotCount == 0 && _pendingCount == 0)
            {
                IsWaveActive = false;
                CooldownRemainingSeconds = _config.MinCooldownSeconds +
                    _rng.NextDouble() * (_config.MaxCooldownSeconds - _config.MinCooldownSeconds);
            }
        }

        public void ForceStartWaveNow(
            int forcedWaveSize,
            bool? forcedStartAtOppositeCurb,
            List<CrosswalkWaveSpawnDirective> spawnsOut)
        {
            if (spawnsOut == null)
            {
                throw new ArgumentNullException(nameof(spawnsOut));
            }

            spawnsOut.Clear();
            Array.Clear(_slotActive, 0, _slotActive.Length);
            ActiveSlotCount = 0;
            _pendingCount = 0;
            for (int i = 0; i < _pendingSpawns.Length; i++)
            {
                _pendingSpawns[i] = default;
            }

            CooldownRemainingSeconds = 0.0;
            int clampedSize = Math.Max(1, Math.Min(_config.MaxWaveSize, forcedWaveSize));
            StartWaveInternal(clampedSize, forcedStartAtOppositeCurb, staggered: false, spawnsOut);
        }

        private void StartWaveInternal(
            int waveSize,
            bool? forcedStartAtOppositeCurb,
            bool staggered,
            List<CrosswalkWaveSpawnDirective> spawnsOut)
        {
            IsWaveActive = true;

            for (int k = 0; k < waveSize; k++)
            {
                bool startAtOppositeCurb = forcedStartAtOppositeCurb ?? (_rng.Next(2) == 1);
                double lateralOffsetMeters = (k - (waveSize - 1) * 0.5) * _config.LateralSpacingMeters;
                double delay = (!staggered || k == 0) ? 0.0 : _rng.NextDouble() * _config.MaxStaggerSeconds;

                var directive = new CrosswalkWaveSpawnDirective(
                    slotIndex: k,
                    startAtOppositeCurb: startAtOppositeCurb,
                    lateralOffsetMeters: lateralOffsetMeters,
                    waitAtCurbSeconds: _config.WaitAtCurbWaveSeconds);

                if (delay <= 0.0)
                {
                    EmitDirective(directive, spawnsOut);
                }
                else
                {
                    _pendingSpawns[k] = new PendingSpawn
                    {
                        IsPending = true,
                        RemainingDelaySeconds = delay,
                        Directive = directive
                    };
                    _pendingCount++;
                }
            }
        }

        private void EmitDirective(
            CrosswalkWaveSpawnDirective directive,
            List<CrosswalkWaveSpawnDirective> spawnsOut)
        {
            _slotActive[directive.SlotIndex] = true;
            ActiveSlotCount++;
            spawnsOut.Add(directive);
        }
    }
}
