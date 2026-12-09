using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Passengers
{
    /// <summary>
    /// Modelo atómico del ciclo de pasajeros de una jornada (JUG-13/JUG-14).
    /// </summary>
    public sealed class PassengerLedger
    {
        private readonly int[][] _waitingDestinations;
        private readonly int[] _queueCursor;
        private readonly int[] _waitingRemaining;
        private readonly int[] _onBoardForStop;
        private int _onBoardCount;
        private int _totalTransported;

        /// <summary>Capacidad del autobús.</summary>
        public int Capacity { get; }

        /// <summary>Total de pasajeros generados.</summary>
        public int TotalGenerated { get; }

        /// <summary>Objetivo de pasajeros de la jornada.</summary>
        public int Objective { get; }

        /// <summary>Pasajeros que están actualmente a bordo.</summary>
        public int OnBoardCount => _onBoardCount;

        /// <summary>Pasajeros transportados hasta su destino.</summary>
        public int TotalTransported => _totalTransported;

        /// <summary>Pasajeros generados que no fueron transportados.</summary>
        public int TotalNotTransported => TotalGenerated - _totalTransported;

        /// <summary>Indica si ya se alcanzó el objetivo.</summary>
        public bool IsObjectiveMet => _totalTransported >= Objective;

        /// <summary>
        /// Crea el libro de pasajeros a partir del plan y la configuración.
        /// </summary>
        public PassengerLedger(PassengerSpawnPlan plan, PassengerTuning tuning)
        {
            if (plan is null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            Capacity = tuning.BusCapacity;
            TotalGenerated = plan.TotalGenerated;
            Objective = plan.Objective;

            int stopCount = plan.WaitingAtStop.Count;
            _waitingRemaining = new int[stopCount];
            _onBoardForStop = new int[stopCount];
            _queueCursor = new int[stopCount];

            var queues = new List<int>[stopCount];
            for (int i = 0; i < stopCount; i++)
            {
                queues[i] = new List<int>();
            }

            for (int i = 0; i < plan.Passengers.Count; i++)
            {
                PassengerDestination passenger = plan.Passengers[i];
                queues[passenger.OriginStopIndex].Add(passenger.DestinationStopIndex);
                _waitingRemaining[passenger.OriginStopIndex]++;
            }

            _waitingDestinations = new int[stopCount][];
            for (int i = 0; i < stopCount; i++)
            {
                _waitingDestinations[i] = queues[i].ToArray();
            }
        }

        /// <summary>Devuelve cuántos pasajeros siguen esperando en la parada indicada.</summary>
        public int WaitingCountAt(int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return _waitingRemaining[stopIndex];
        }

        /// <summary>Devuelve cuántos pasajeros a bordo tienen destino a la parada indicada.</summary>
        public int OnBoardForStop(int stopIndex)
        {
            ValidateStopIndex(stopIndex);
            return _onBoardForStop[stopIndex];
        }

        /// <summary>
        /// Indica si es posible embarcar en la parada con las condiciones dadas.
        /// </summary>
        public bool CanBoard(int stopIndex, bool doorsOpen)
        {
            ValidateStopIndex(stopIndex);
            return doorsOpen
                && _onBoardForStop[stopIndex] == 0
                && _waitingRemaining[stopIndex] > 0
                && _onBoardCount < Capacity;
        }

        /// <summary>
        /// Intenta embarcar a los pasajeros en espera respetando el aforo en lote (JUG-13).
        /// </summary>
        public BoardingResult Board(int stopIndex, bool doorsOpen)
        {
            ValidateStopIndex(stopIndex);

            if (_onBoardForStop[stopIndex] > 0)
            {
                throw new InvalidOperationException(
                    "Los pasajeros con destino a esta parada deben bajar antes de subir.");
            }

            int waiting = _waitingRemaining[stopIndex];

            if (!doorsOpen)
            {
                return new BoardingResult(BoardingOutcome.RejectedDoorsClosed, 0, waiting);
            }

            int available = Capacity - _onBoardCount;
            if (available <= 0)
            {
                return new BoardingResult(BoardingOutcome.RejectedFull, 0, waiting);
            }

            if (waiting <= 0)
            {
                return new BoardingResult(BoardingOutcome.Boarded, 0, 0);
            }

            int toBoard = Math.Min(waiting, available);
            for (int i = 0; i < toBoard; i++)
            {
                int destination = _waitingDestinations[stopIndex][_queueCursor[stopIndex]++];
                _onBoardForStop[destination]++;
            }

            _waitingRemaining[stopIndex] -= toBoard;
            _onBoardCount += toBoard;

            int waitingAfter = _waitingRemaining[stopIndex];
            BoardingOutcome outcome = waitingAfter == 0
                ? BoardingOutcome.Boarded
                : BoardingOutcome.PartiallyBoarded;

            return new BoardingResult(outcome, toBoard, waitingAfter);
        }

        /// <summary>
        /// Embarca a un único pasajero en espera respetando el aforo (flujo granular e independiente de la bajada).
        /// </summary>
        /// <returns>True si embarcó con éxito; False si puertas cerradas, no hay espera o autobús lleno.</returns>
        public bool BoardOne(int stopIndex, bool doorsOpen)
        {
            ValidateStopIndex(stopIndex);

            if (!doorsOpen || _waitingRemaining[stopIndex] <= 0 || _onBoardCount >= Capacity)
            {
                return false;
            }

            int destination = _waitingDestinations[stopIndex][_queueCursor[stopIndex]++];
            _onBoardForStop[destination]++;
            _waitingRemaining[stopIndex]--;
            _onBoardCount++;

            return true;
        }

        /// <summary>
        /// Cuenta los pasajeros a bordo que deben bajar en la parada indicada.
        /// </summary>
        public int CountAlightingAt(int stopIndex, bool includeOverdue = false, bool isReturnClosure = false)
        {
            ValidateStopIndex(stopIndex);

            if (isReturnClosure && stopIndex == 0)
            {
                return _onBoardCount;
            }

            if (!includeOverdue)
            {
                return _onBoardForStop[stopIndex];
            }

            int total = 0;
            for (int d = 1; d <= stopIndex; d++)
            {
                total += _onBoardForStop[d];
            }

            return total;
        }

        /// <summary>
        /// Indica si quedan pasajeros pendientes por bajar en la parada indicada.
        /// </summary>
        public bool HasPendingAlighting(int stopIndex, bool includeOverdue = false, bool isReturnClosure = false) =>
            CountAlightingAt(stopIndex, includeOverdue, isReturnClosure) > 0;

        /// <summary>
        /// Hace bajar a todos los pasajeros cuyo destino es la parada indicada en lote (JUG-14).
        /// </summary>
        public AlightingResult Alight(int stopIndex) =>
            Alight(stopIndex, includeOverdue: false, isReturnClosure: false);

        /// <summary>
        /// Hace bajar en lote a los pasajeros de la parada indicada, con soporte opcional para rezagados o cierre en cabecera.
        /// </summary>
        public AlightingResult Alight(int stopIndex, bool includeOverdue, bool isReturnClosure = false)
        {
            ValidateStopIndex(stopIndex);

            int alighted = 0;

            if (isReturnClosure && stopIndex == 0)
            {
                for (int d = 0; d < _onBoardForStop.Length; d++)
                {
                    alighted += _onBoardForStop[d];
                    _onBoardForStop[d] = 0;
                }
            }
            else if (!includeOverdue)
            {
                alighted = _onBoardForStop[stopIndex];
                _onBoardForStop[stopIndex] = 0;
            }
            else
            {
                if (stopIndex >= 1)
                {
                    alighted += _onBoardForStop[stopIndex];
                    _onBoardForStop[stopIndex] = 0;
                }

                for (int d = 1; d < stopIndex; d++)
                {
                    alighted += _onBoardForStop[d];
                    _onBoardForStop[d] = 0;
                }
            }

            _onBoardCount -= alighted;
            _totalTransported += alighted;

            return new AlightingResult(alighted, _onBoardCount);
        }

        /// <summary>
        /// Hace bajar a un único pasajero cuyo destino es la parada indicada (flujo granular).
        /// </summary>
        /// <returns>True si bajó un pasajero; False si ya no quedaban pasajeros para esta parada.</returns>
        public bool AlightOne(int stopIndex) =>
            AlightOne(stopIndex, includeOverdue: false, isReturnClosure: false);

        /// <summary>
        /// Hace bajar a un único pasajero, drenando primero el destino exacto y luego rezagados si corresponde.
        /// </summary>
        public bool AlightOne(int stopIndex, bool includeOverdue, bool isReturnClosure = false)
        {
            ValidateStopIndex(stopIndex);

            if (isReturnClosure && stopIndex == 0)
            {
                for (int d = 0; d < _onBoardForStop.Length; d++)
                {
                    if (_onBoardForStop[d] > 0)
                    {
                        _onBoardForStop[d]--;
                        _onBoardCount--;
                        _totalTransported++;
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

                _onBoardForStop[stopIndex]--;
                _onBoardCount--;
                _totalTransported++;
                return true;
            }

            if (stopIndex >= 1 && _onBoardForStop[stopIndex] > 0)
            {
                _onBoardForStop[stopIndex]--;
                _onBoardCount--;
                _totalTransported++;
                return true;
            }

            for (int d = 1; d < stopIndex; d++)
            {
                if (_onBoardForStop[d] > 0)
                {
                    _onBoardForStop[d]--;
                    _onBoardCount--;
                    _totalTransported++;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Devuelve el resumen inmutable del ciclo de pasajeros.
        /// </summary>
        public ShiftPassengerSummary GetSummary()
        {
            int stillWaiting = 0;
            for (int i = 0; i < _waitingRemaining.Length; i++)
            {
                stillWaiting += _waitingRemaining[i];
            }

            return new ShiftPassengerSummary(
                totalGenerated: TotalGenerated,
                objective: Objective,
                transported: _totalTransported,
                notTransported: TotalGenerated - _totalTransported,
                stillOnBoard: _onBoardCount,
                stillWaiting: stillWaiting,
                objectiveMet: IsObjectiveMet);
        }

        private void ValidateStopIndex(int stopIndex)
        {
            if (stopIndex < 0 || stopIndex >= _waitingRemaining.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(stopIndex), "Índice de parada fuera de rango.");
            }
        }
    }
}
