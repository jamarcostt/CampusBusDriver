using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Route;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Coop
{
    /// <summary>Evento inmutable de reposicion de pasajeros en una parada.</summary>
    public readonly struct CoopStopReplenishEvent
    {
        /// <summary>Parada repuesta.</summary>
        public int StopIndex { get; }

        /// <summary>Pasajeros anadidos a la cola activa.</summary>
        public int AddedCount { get; }

        /// <summary>Pasajeros en espera tras la reposicion.</summary>
        public int NewWaitingCount { get; }

        /// <summary>Indica si la oleada corresponde al tiempo extra.</summary>
        public bool IsExtraTimeWave { get; }

        /// <summary>
        /// Crea el evento de reposicion de una parada.
        /// </summary>
        public CoopStopReplenishEvent(int stopIndex, int addedCount, int newWaitingCount, bool isExtraTimeWave)
        {
            StopIndex = stopIndex;
            AddedCount = addedCount;
            NewWaitingCount = newWaitingCount;
            IsExtraTimeWave = isExtraTimeWave;
        }
    }

    /// <summary>Coordina los pasajeros compartidos de una sesion cooperativa.</summary>
    public interface ICoopPassengerCoordinator
    {
        /// <summary>Objetivo de pasajeros de la jornada cooperativa.</summary>
        int Objective { get; }

        /// <summary>Capacidad de cada autobus.</summary>
        int Capacity { get; }

        /// <summary>Plan determinista de la primera oleada.</summary>
        PassengerSpawnPlan Wave1Plan { get; }

        /// <summary>Plan determinista de la segunda oleada.</summary>
        PassengerSpawnPlan Wave2Plan { get; }

        /// <summary>Pasajeros en espera en la cola activa de la parada indicada.</summary>
        int WaitingCountAt(int stopIndex);

        /// <summary>Pasajeros a bordo del jugador indicado.</summary>
        int OnBoardCountFor(CoopPlayerSlot slot);

        /// <summary>Pasajeros a bordo del jugador con destino a la parada indicada.</summary>
        int OnBoardForStop(CoopPlayerSlot slot, int stopIndex);

        /// <summary>Indica si quedan pasajeros por bajar para el jugador en la parada indicada.</summary>
        bool HasPendingAlighting(CoopPlayerSlot slot, int stopIndex, bool includeOverdue = false, bool isCycleClosure = false);

        /// <summary>Cuenta los pasajeros por bajar para el jugador en la parada indicada.</summary>
        int CountAlightingAt(CoopPlayerSlot slot, int stopIndex, bool includeOverdue = false, bool isCycleClosure = false);

        /// <summary>Hace bajar a un unico pasajero del jugador en la parada indicada.</summary>
        bool AlightOne(CoopPlayerSlot slot, int stopIndex, bool includeOverdue = false, bool isCycleClosure = false);

        /// <summary>Embarca a un unico pasajero del jugador respetando la cola compartida y el aforo.</summary>
        bool BoardOne(CoopPlayerSlot slot, int stopIndex, bool doorsOpen = true);

        /// <summary>Repone la cola activa de una parada tras la salida del autobus.</summary>
        bool TryReplenishStopAfterDeparture(int stopIndex, bool allowExtraTimeWave);

        /// <summary>Pasajeros transportados por el jugador indicado.</summary>
        int GetTransportedFor(CoopPlayerSlot slot);

        /// <summary>Pasajeros transportados en tiempo extra por el jugador indicado.</summary>
        int GetExtraTimeTransportedFor(CoopPlayerSlot slot);

        /// <summary>Devuelve el resumen agregado de ambos jugadores.</summary>
        ShiftPassengerSummary GetCombinedSummary();

        /// <summary>Se dispara cuando una parada repone su cola activa.</summary>
        event Action<CoopStopReplenishEvent> StopWaveReplenished;

        /// <summary>Se dispara cuando cambia el resumen agregado.</summary>
        event Action<ShiftPassengerSummary> SummaryChanged;
    }

    /// <summary>
    /// Coordinador determinista de pasajeros compartidos con estado independiente por jugador.
    /// </summary>
    public sealed class CoopPassengerCoordinator : ICoopPassengerCoordinator
    {
        private const int MaxExtraWavesPerStop = 3;

        private readonly int _stopCount;
        private readonly int _seed;
        private readonly Queue<int>[] _activeWaitingQueues;
        private readonly Queue<int>[] _reserveWave2Queues;
        private readonly int[] _extraWavesGenerated;
        private readonly int[] _extraWaitingRemaining;
        private readonly PlayerLedger _player1Ledger;
        private readonly PlayerLedger _player2Ledger;
        private int _fillerGenerated;
        private int _extraGeneratedTotal;

        /// <inheritdoc />
        public int Objective { get; }

        /// <inheritdoc />
        public int Capacity { get; }

        /// <inheritdoc />
        public PassengerSpawnPlan Wave1Plan { get; }

        /// <inheritdoc />
        public PassengerSpawnPlan Wave2Plan { get; }

        /// <inheritdoc />
        public event Action<CoopStopReplenishEvent> StopWaveReplenished;

        /// <inheritdoc />
        public event Action<ShiftPassengerSummary> SummaryChanged;

        /// <summary>
        /// Crea el coordinador generando dos oleadas deterministas y garantizando el objetivo doble.
        /// </summary>
        public CoopPassengerCoordinator(
            RouteDefinition route,
            PassengerTuning tuning,
            int seed,
            double demandMultiplier = 1.0,
            int? outboundEndStopIndex = null)
        {
            if (route is null)
            {
                throw new ArgumentNullException(nameof(route));
            }

            if (double.IsNaN(demandMultiplier) || double.IsInfinity(demandMultiplier) || demandMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(demandMultiplier),
                    "El multiplicador de demanda debe ser finito y mayor que cero.");
            }

            _stopCount = route.StopCount;
            _seed = seed;
            Capacity = tuning.BusCapacity;

            Wave1Plan = PassengerSpawnPlanner.Create(route, tuning, seed, demandMultiplier, outboundEndStopIndex);
            int wave2Seed = unchecked(seed * 486187739 ^ 0x5A3C9E1B);
            Wave2Plan = PassengerSpawnPlanner.Create(route, tuning, wave2Seed, demandMultiplier, outboundEndStopIndex);

            Objective = Wave1Plan.Objective * 2;

            _activeWaitingQueues = new Queue<int>[_stopCount];
            _reserveWave2Queues = new Queue<int>[_stopCount];
            _extraWavesGenerated = new int[_stopCount];
            _extraWaitingRemaining = new int[_stopCount];

            for (int i = 0; i < _stopCount; i++)
            {
                _activeWaitingQueues[i] = new Queue<int>();
                _reserveWave2Queues[i] = new Queue<int>();
            }

            EnqueueFromPlan(Wave1Plan, _activeWaitingQueues);
            EnqueueFromPlan(Wave2Plan, _reserveWave2Queues);

            _fillerGenerated = AppendDeterministicFillerIfNeeded(seed);

            int player2ClosureStopIndex = ResolvePlayer2ClosureStopIndex(outboundEndStopIndex);
            _player1Ledger = new PlayerLedger(_stopCount, Capacity, closureStopIndex: 0);
            _player2Ledger = new PlayerLedger(_stopCount, Capacity, player2ClosureStopIndex);
        }

        /// <inheritdoc />
        public int WaitingCountAt(int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return _activeWaitingQueues[stopIndex].Count;
        }

        /// <inheritdoc />
        public int OnBoardCountFor(CoopPlayerSlot slot) => GetLedger(slot).OnBoardCount;

        /// <inheritdoc />
        public int OnBoardForStop(CoopPlayerSlot slot, int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return GetLedger(slot).OnBoardForStop(stopIndex);
        }

        /// <inheritdoc />
        public bool HasPendingAlighting(
            CoopPlayerSlot slot,
            int stopIndex,
            bool includeOverdue = false,
            bool isCycleClosure = false) =>
            CountAlightingAt(slot, stopIndex, includeOverdue, isCycleClosure) > 0;

        /// <inheritdoc />
        public int CountAlightingAt(
            CoopPlayerSlot slot,
            int stopIndex,
            bool includeOverdue = false,
            bool isCycleClosure = false)
        {
            ValidateStopIndex(stopIndex);
            return GetLedger(slot).CountAlightingAt(stopIndex, includeOverdue, isCycleClosure, _stopCount);
        }

        /// <inheritdoc />
        public bool AlightOne(
            CoopPlayerSlot slot,
            int stopIndex,
            bool includeOverdue = false,
            bool isCycleClosure = false)
        {
            ValidateStopIndex(stopIndex);
            bool alighted = GetLedger(slot).AlightOne(stopIndex, includeOverdue, isCycleClosure, _stopCount);

            if (alighted)
            {
                RaiseSummaryChanged();
            }

            return alighted;
        }

        /// <inheritdoc />
        public bool BoardOne(CoopPlayerSlot slot, int stopIndex, bool doorsOpen = true)
        {
            ValidateStopIndex(stopIndex);

            if (!doorsOpen)
            {
                return false;
            }

            PlayerLedger ledger = GetLedger(slot);
            Queue<int> activeQueue = _activeWaitingQueues[stopIndex];

            if (activeQueue.Count == 0 || !ledger.CanBoard)
            {
                return false;
            }

            int destinationStopIndex = activeQueue.Dequeue();
            bool isExtraTimePassenger = false;

            if (_extraWaitingRemaining[stopIndex] > 0)
            {
                _extraWaitingRemaining[stopIndex]--;
                isExtraTimePassenger = true;
            }

            ledger.Board(destinationStopIndex, isExtraTimePassenger);
            RaiseSummaryChanged();
            return true;
        }

        /// <inheritdoc />
        public bool TryReplenishStopAfterDeparture(int stopIndex, bool allowExtraTimeWave)
        {
            ValidateStopIndex(stopIndex);

            Queue<int> activeQueue = _activeWaitingQueues[stopIndex];
            if (activeQueue.Count > 0)
            {
                return false;
            }

            Queue<int> reserveQueue = _reserveWave2Queues[stopIndex];
            if (reserveQueue.Count > 0)
            {
                int addedCount = reserveQueue.Count;
                while (reserveQueue.Count > 0)
                {
                    activeQueue.Enqueue(reserveQueue.Dequeue());
                }

                int newWaitingCount = activeQueue.Count;
                StopWaveReplenished?.Invoke(new CoopStopReplenishEvent(
                    stopIndex,
                    addedCount,
                    newWaitingCount,
                    isExtraTimeWave: false));
                RaiseSummaryChanged();
                return true;
            }

            if (allowExtraTimeWave && _extraWavesGenerated[stopIndex] < MaxExtraWavesPerStop)
            {
                int extraWaves = _extraWavesGenerated[stopIndex];
                int extraSeed = unchecked(_seed ^ ((stopIndex + 1) * 7919) ^ ((extraWaves + 1) * 104729));
                var rng = new Random(extraSeed);
                int addedCount = rng.Next(2, 5);

                for (int i = 0; i < addedCount; i++)
                {
                    activeQueue.Enqueue(NextDeterministicDestination(rng, stopIndex));
                }

                _extraWavesGenerated[stopIndex] = extraWaves + 1;
                _extraWaitingRemaining[stopIndex] += addedCount;
                _extraGeneratedTotal += addedCount;

                int newWaitingCount = activeQueue.Count;
                StopWaveReplenished?.Invoke(new CoopStopReplenishEvent(
                    stopIndex,
                    addedCount,
                    newWaitingCount,
                    isExtraTimeWave: true));
                RaiseSummaryChanged();
                return true;
            }

            return false;
        }

        /// <inheritdoc />
        public int GetTransportedFor(CoopPlayerSlot slot) => GetLedger(slot).TransportedCount;

        /// <inheritdoc />
        public int GetExtraTimeTransportedFor(CoopPlayerSlot slot) => GetLedger(slot).ExtraTimeTransportedCount;

        /// <inheritdoc />
        public ShiftPassengerSummary GetCombinedSummary()
        {
            int totalGenerated = Wave1Plan.TotalGenerated + Wave2Plan.TotalGenerated + _fillerGenerated + _extraGeneratedTotal;
            int transported = _player1Ledger.TransportedCount + _player2Ledger.TransportedCount;
            int stillOnBoard = _player1Ledger.OnBoardCount + _player2Ledger.OnBoardCount;
            int stillWaiting = CountAllWaiting();
            int notTransported = Math.Max(0, totalGenerated - transported);

            return new ShiftPassengerSummary(
                totalGenerated: totalGenerated,
                objective: Objective,
                transported: transported,
                notTransported: notTransported,
                stillOnBoard: stillOnBoard,
                stillWaiting: stillWaiting,
                objectiveMet: transported >= Objective);
        }

        private int AppendDeterministicFillerIfNeeded(int seed)
        {
            int currentTotal = Wave1Plan.TotalGenerated + Wave2Plan.TotalGenerated;
            if (currentTotal >= Objective)
            {
                return 0;
            }

            var fillerRng = new Random(unchecked(seed ^ 0x2F6E2B1));
            int fillerGenerated = 0;

            while (currentTotal < Objective)
            {
                int originStopIndex = fillerRng.Next(0, _stopCount);
                int destinationStopIndex = NextDeterministicDestination(fillerRng, originStopIndex);
                _reserveWave2Queues[originStopIndex].Enqueue(destinationStopIndex);
                fillerGenerated++;
                currentTotal++;
            }

            return fillerGenerated;
        }

        private int ResolvePlayer2ClosureStopIndex(int? outboundEndStopIndex)
        {
            if (outboundEndStopIndex.HasValue)
            {
                int value = outboundEndStopIndex.Value;
                if (value < 0 || value >= _stopCount)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(outboundEndStopIndex),
                        "El punto de giro esta fuera de rango.");
                }

                return value;
            }

            return _stopCount == 22 ? 12 : _stopCount / 2;
        }

        private int NextDeterministicDestination(Random rng, int originStopIndex)
        {
            if (_stopCount == 2)
            {
                return 1 - originStopIndex;
            }

            int candidate = rng.Next(0, _stopCount - 1);
            if (candidate >= originStopIndex)
            {
                candidate++;
            }

            return candidate;
        }

        private int CountAllWaiting()
        {
            int total = 0;
            for (int i = 0; i < _stopCount; i++)
            {
                total += _activeWaitingQueues[i].Count;
                total += _reserveWave2Queues[i].Count;
            }

            return total;
        }

        private void RaiseSummaryChanged()
        {
            SummaryChanged?.Invoke(GetCombinedSummary());
        }

        private PlayerLedger GetLedger(CoopPlayerSlot slot)
        {
            switch (slot)
            {
                case CoopPlayerSlot.Player1:
                    return _player1Ledger;
                case CoopPlayerSlot.Player2:
                    return _player2Ledger;
                default:
                    throw new ArgumentOutOfRangeException(nameof(slot), "La franja de jugador no es valida.");
            }
        }

        private void ValidateStopIndex(int stopIndex)
        {
            if (stopIndex < 0 || stopIndex >= _stopCount)
            {
                throw new ArgumentOutOfRangeException(nameof(stopIndex), "Indice de parada fuera de rango.");
            }
        }

        private static void EnqueueFromPlan(PassengerSpawnPlan plan, Queue<int>[] queues)
        {
            IReadOnlyList<PassengerDestination> passengers = plan.Passengers;
            for (int i = 0; i < passengers.Count; i++)
            {
                PassengerDestination passenger = passengers[i];
                queues[passenger.OriginStopIndex].Enqueue(passenger.DestinationStopIndex);
            }
        }

        /// <summary>Estado independiente de pasajeros a bordo de un jugador.</summary>
        private sealed class PlayerLedger
        {
            private readonly int[] _onBoardForStop;
            private readonly int[] _extraTimeOnBoardForStop;
            private readonly int _closureStopIndex;
            private int _onBoardCount;
            private int _transportedCount;
            private int _extraTimeTransportedCount;

            public PlayerLedger(int stopCount, int capacity, int closureStopIndex)
            {
                _onBoardForStop = new int[stopCount];
                _extraTimeOnBoardForStop = new int[stopCount];
                _closureStopIndex = closureStopIndex;
                Capacity = capacity;
            }

            public int Capacity { get; }

            public int OnBoardCount => _onBoardCount;

            public int TransportedCount => _transportedCount;

            public int ExtraTimeTransportedCount => _extraTimeTransportedCount;

            public bool CanBoard => _onBoardCount < Capacity;

            public int OnBoardForStop(int stopIndex) => _onBoardForStop[stopIndex];

            public void Board(int destinationStopIndex, bool isExtraTimePassenger)
            {
                _onBoardForStop[destinationStopIndex]++;
                if (isExtraTimePassenger)
                {
                    _extraTimeOnBoardForStop[destinationStopIndex]++;
                }

                _onBoardCount++;
            }

            public int CountAlightingAt(int stopIndex, bool includeOverdue, bool isCycleClosure, int stopCount)
            {
                if (isCycleClosure && stopIndex == _closureStopIndex)
                {
                    return _onBoardCount;
                }

                if (!includeOverdue)
                {
                    return _onBoardForStop[stopIndex];
                }

                if (stopIndex == _closureStopIndex)
                {
                    return 0;
                }

                int total = 0;
                int current = (_closureStopIndex + 1) % stopCount;

                while (true)
                {
                    total += _onBoardForStop[current];
                    if (current == stopIndex)
                    {
                        break;
                    }

                    current = (current + 1) % stopCount;
                }

                return total;
            }

            public bool AlightOne(int stopIndex, bool includeOverdue, bool isCycleClosure, int stopCount)
            {
                if (isCycleClosure && stopIndex == _closureStopIndex)
                {
                    for (int destination = 0; destination < _onBoardForStop.Length; destination++)
                    {
                        if (_onBoardForStop[destination] > 0)
                        {
                            AlightAt(destination);
                            return true;
                        }
                    }

                    return false;
                }

                if (!includeOverdue)
                {
                    if (_onBoardForStop[stopIndex] <= 0)
                    {
                        return false;
                    }

                    AlightAt(stopIndex);
                    return true;
                }

                if (stopIndex == _closureStopIndex)
                {
                    return false;
                }

                if (_onBoardForStop[stopIndex] > 0)
                {
                    AlightAt(stopIndex);
                    return true;
                }

                int current = (_closureStopIndex + 1) % stopCount;
                while (current != stopIndex)
                {
                    if (_onBoardForStop[current] > 0)
                    {
                        AlightAt(current);
                        return true;
                    }

                    current = (current + 1) % stopCount;
                }

                return false;
            }

            private void AlightAt(int destinationStopIndex)
            {
                _onBoardForStop[destinationStopIndex]--;
                _onBoardCount--;
                _transportedCount++;

                if (_extraTimeOnBoardForStop[destinationStopIndex] > 0)
                {
                    _extraTimeOnBoardForStop[destinationStopIndex]--;
                    _extraTimeTransportedCount++;
                }
            }
        }
    }
}
