using System;

namespace CampusBusDriver.Core.Coop
{
    /// <summary>Resultado inmutable de un avance de parada en cooperativo.</summary>
    public readonly struct CoopStopAdvanceResult
    {
        /// <summary>Parada anterior registrada antes del avance.</summary>
        public int PreviousStopIndex { get; }

        /// <summary>Parada a la que se ha avanzado.</summary>
        public int VisitedStopIndex { get; }

        /// <summary>Siguiente parada prevista tras el avance.</summary>
        public int NextStopIndex { get; }

        /// <summary>Paradas saltadas en el avance.</summary>
        public int SkippedStopCount { get; }

        /// <summary>Paradas pendientes para cerrar el ciclo primario.</summary>
        public int RemainingStops { get; }

        /// <summary>Indica si este avance ha cerrado el ciclo primario.</summary>
        public bool CompletedPrimaryCycleNow { get; }

        /// <summary>Indica si el progreso se encuentra en tiempo extra.</summary>
        public bool IsInExtraTime { get; }

        /// <summary>
        /// Crea el resultado de un avance de parada.
        /// </summary>
        public CoopStopAdvanceResult(
            int previousStopIndex,
            int visitedStopIndex,
            int nextStopIndex,
            int skippedStopCount,
            int remainingStops,
            bool completedPrimaryCycleNow,
            bool isInExtraTime)
        {
            PreviousStopIndex = previousStopIndex;
            VisitedStopIndex = visitedStopIndex;
            NextStopIndex = nextStopIndex;
            SkippedStopCount = skippedStopCount;
            RemainingStops = remainingStops;
            CompletedPrimaryCycleNow = completedPrimaryCycleNow;
            IsInExtraTime = isInExtraTime;
        }
    }

    /// <summary>Progreso ciclico de un autobus a lo largo de la linea.</summary>
    public interface ICoopBusRouteProgress
    {
        /// <summary>Numero de paradas de la linea.</summary>
        int StopCount { get; }

        /// <summary>Parada inicial del ciclo.</summary>
        int StartStopIndex { get; }

        /// <summary>Ultima parada visitada.</summary>
        int LastVisitedStopIndex { get; }

        /// <summary>Siguiente parada prevista.</summary>
        int NextStopIndex { get; }

        /// <summary>Paradas completadas dentro del ciclo primario.</summary>
        int StopsCompletedInPrimaryCycle { get; }

        /// <summary>Paradas pendientes para cerrar el ciclo primario.</summary>
        int RemainingStops { get; }

        /// <summary>Indica si el ciclo primario ya se ha completado.</summary>
        bool HasCompletedPrimaryCycle { get; }

        /// <summary>Indica si el progreso se encuentra en tiempo extra.</summary>
        bool IsInExtraTime { get; }

        /// <summary>Se dispara en cada avance de parada.</summary>
        event Action<CoopStopAdvanceResult> StopAdvanced;

        /// <summary>
        /// Avanza el progreso a la parada indicada de forma ciclica.
        /// </summary>
        CoopStopAdvanceResult AdvanceToStop(int stopIndex);
    }

    /// <summary>Progreso ciclico determinista de un autobus cooperativo.</summary>
    public sealed class CoopBusRouteProgress : ICoopBusRouteProgress
    {
        private int _lastVisitedStopIndex;
        private int _nextStopIndex;
        private int _stopsCompletedInPrimaryCycle;
        private int _remainingStops;
        private bool _hasCompletedPrimaryCycle;
        private bool _isInExtraTime;

        /// <inheritdoc />
        public int StopCount { get; }

        /// <inheritdoc />
        public int StartStopIndex { get; }

        /// <inheritdoc />
        public int LastVisitedStopIndex => _lastVisitedStopIndex;

        /// <inheritdoc />
        public int NextStopIndex => _nextStopIndex;

        /// <inheritdoc />
        public int StopsCompletedInPrimaryCycle => _stopsCompletedInPrimaryCycle;

        /// <inheritdoc />
        public int RemainingStops => _remainingStops;

        /// <inheritdoc />
        public bool HasCompletedPrimaryCycle => _hasCompletedPrimaryCycle;

        /// <inheritdoc />
        public bool IsInExtraTime => _isInExtraTime;

        /// <inheritdoc />
        public event Action<CoopStopAdvanceResult> StopAdvanced;

        /// <summary>
        /// Crea el progreso para una linea de <paramref name="stopCount"/> paradas.
        /// </summary>
        public CoopBusRouteProgress(int stopCount, int startStopIndex)
        {
            if (stopCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(stopCount), "La linea debe tener al menos dos paradas.");
            }

            if (startStopIndex < 0 || startStopIndex >= stopCount)
            {
                throw new ArgumentOutOfRangeException(nameof(startStopIndex), "La parada inicial esta fuera de rango.");
            }

            StopCount = stopCount;
            StartStopIndex = startStopIndex;
            _lastVisitedStopIndex = startStopIndex;
            _nextStopIndex = (startStopIndex + 1) % stopCount;
            _stopsCompletedInPrimaryCycle = 0;
            _remainingStops = stopCount;
            _hasCompletedPrimaryCycle = false;
            _isInExtraTime = false;
        }

        /// <inheritdoc />
        public CoopStopAdvanceResult AdvanceToStop(int stopIndex)
        {
            if (stopIndex < 0 || stopIndex >= StopCount)
            {
                throw new ArgumentOutOfRangeException(nameof(stopIndex), "Indice de parada fuera de rango.");
            }

            int previousStopIndex = _lastVisitedStopIndex;
            int delta = (stopIndex - _lastVisitedStopIndex + StopCount) % StopCount;
            int skippedStopCount = 0;
            bool completedPrimaryCycleNow = false;

            if (delta == 0)
            {
                var unchanged = new CoopStopAdvanceResult(
                    previousStopIndex,
                    stopIndex,
                    _nextStopIndex,
                    skippedStopCount,
                    _remainingStops,
                    completedPrimaryCycleNow,
                    _isInExtraTime);

                StopAdvanced?.Invoke(unchanged);
                return unchanged;
            }

            skippedStopCount = delta - 1;

            if (!_hasCompletedPrimaryCycle)
            {
                _stopsCompletedInPrimaryCycle = Math.Min(StopCount, _stopsCompletedInPrimaryCycle + delta);
                _lastVisitedStopIndex = stopIndex;
                _nextStopIndex = (stopIndex + 1) % StopCount;
                _remainingStops = Math.Max(0, StopCount - _stopsCompletedInPrimaryCycle);

                if (_stopsCompletedInPrimaryCycle >= StopCount)
                {
                    _remainingStops = 0;
                    _hasCompletedPrimaryCycle = true;
                    _isInExtraTime = true;
                    completedPrimaryCycleNow = true;
                }
            }
            else
            {
                _lastVisitedStopIndex = stopIndex;
                _nextStopIndex = (stopIndex + 1) % StopCount;
                _remainingStops = 0;
            }

            var result = new CoopStopAdvanceResult(
                previousStopIndex,
                stopIndex,
                _nextStopIndex,
                skippedStopCount,
                _remainingStops,
                completedPrimaryCycleNow,
                _isInExtraTime);

            StopAdvanced?.Invoke(result);
            return result;
        }
    }

    /// <summary>Coordina el progreso de ambos jugadores de una sesion cooperativa.</summary>
    public interface ICoopRouteCoordinator
    {
        /// <summary>Devuelve el progreso de la franja indicada.</summary>
        ICoopBusRouteProgress GetProgress(CoopPlayerSlot slot);

        /// <summary>Indica si ambos jugadores han completado su ciclo primario.</summary>
        bool BothCyclesCompleted { get; }

        /// <summary>Devuelve la etiqueta con las paradas pendientes de ambos jugadores.</summary>
        string FormatRemainingStopsLabel();

        /// <summary>Se dispara cuando cualquiera de los jugadores avanza de parada.</summary>
        event Action<CoopPlayerSlot, CoopStopAdvanceResult> PlayerStopAdvanced;
    }

    /// <summary>Coordinador determinista de los progresos de ambos jugadores.</summary>
    public sealed class CoopRouteCoordinator : ICoopRouteCoordinator
    {
        /// <summary>Progreso del primer jugador.</summary>
        public CoopBusRouteProgress Player1 { get; }

        /// <summary>Progreso del segundo jugador.</summary>
        public CoopBusRouteProgress Player2 { get; }

        /// <inheritdoc />
        public bool BothCyclesCompleted => Player1.HasCompletedPrimaryCycle && Player2.HasCompletedPrimaryCycle;

        /// <inheritdoc />
        public event Action<CoopPlayerSlot, CoopStopAdvanceResult> PlayerStopAdvanced;

        /// <summary>
        /// Crea el coordinador con los puntos de inicio de ambos jugadores.
        /// </summary>
        public CoopRouteCoordinator(int stopCount, int? outboundEndStopIndex = null)
        {
            if (stopCount < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(stopCount), "La linea debe tener al menos dos paradas.");
            }

            if (outboundEndStopIndex.HasValue &&
                (outboundEndStopIndex.Value < 0 || outboundEndStopIndex.Value >= stopCount))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(outboundEndStopIndex),
                    "El punto de giro esta fuera de rango.");
            }

            int player2StartStopIndex = outboundEndStopIndex ?? (stopCount == 22 ? 12 : stopCount / 2);

            Player1 = new CoopBusRouteProgress(stopCount, startStopIndex: 0);
            Player2 = new CoopBusRouteProgress(stopCount, player2StartStopIndex);

            Player1.StopAdvanced += result => PlayerStopAdvanced?.Invoke(CoopPlayerSlot.Player1, result);
            Player2.StopAdvanced += result => PlayerStopAdvanced?.Invoke(CoopPlayerSlot.Player2, result);
        }

        /// <inheritdoc />
        public ICoopBusRouteProgress GetProgress(CoopPlayerSlot slot)
        {
            switch (slot)
            {
                case CoopPlayerSlot.Player1:
                    return Player1;
                case CoopPlayerSlot.Player2:
                    return Player2;
                default:
                    throw new ArgumentOutOfRangeException(nameof(slot), "La franja de jugador no es valida.");
            }
        }

        /// <inheritdoc />
        public string FormatRemainingStopsLabel() =>
            $"P1: {Player1.RemainingStops} | P2: {Player2.RemainingStops}";
    }
}
