using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Stops
{
    /// <summary>
    /// Máquina de estados que evalúa una visita a parada (JUG-17..JUG-21).
    /// </summary>
    public sealed class StopEvaluationService
    {
        private readonly StopTuning _tuning;

        private bool _tracking;
        private int _stopIndex;
        private bool _hadDemand;
        private bool _stoppedInsideZone;
        private bool _stoppedNearCurb;
        private bool _doorsOpenedInsideZone;
        private bool _doorsOpenedMispositioned;
        private bool _improperDeparture;

        /// <summary>
        /// Crea el servicio de evaluación con la configuración de paradas.
        /// </summary>
        public StopEvaluationService(StopTuning tuning)
        {
            _tuning = tuning;
            _stopIndex = -1;
        }

        /// <summary>Indica si hay una visita en curso.</summary>
        public bool IsTracking => _tracking;

        /// <summary>Índice de la parada en curso, o -1 si no hay visita.</summary>
        public int CurrentStopIndex => _stopIndex;

        /// <summary>
        /// Inicia el seguimiento de una visita a parada.
        /// </summary>
        public void EnterStop(int stopIndex, bool waitingPassengers, bool passengersForStop)
        {
            if (_tracking)
            {
                throw new InvalidOperationException("Ya hay una visita a parada en curso.");
            }

            if (stopIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stopIndex), "El índice de parada no puede ser negativo.");
            }

            _tracking = true;
            _stopIndex = stopIndex;
            _hadDemand = waitingPassengers || passengersForStop;
            _stoppedInsideZone = false;
            _stoppedNearCurb = false;
            _doorsOpenedInsideZone = false;
            _doorsOpenedMispositioned = false;
            _improperDeparture = false;
        }

        /// <summary>
        /// Acumula evidencia mientras el autobús está dentro de la zona de parada.
        /// </summary>
        public void UpdateInsideZone(double speedKmh, bool nearCurb, bool doorsOpen, bool passengersAlighting)
        {
            if (!_tracking)
            {
                throw new InvalidOperationException("No hay ninguna visita a parada en curso.");
            }

            if (double.IsNaN(speedKmh) || double.IsInfinity(speedKmh) || speedKmh < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(speedKmh), "La velocidad debe ser finita y no negativa.");
            }

            double stoppedThreshold = Math.Max(_tuning.StoppedSpeedThresholdKmh, 2.0);
            if (speedKmh <= stoppedThreshold)
            {
                _stoppedInsideZone = true;
                if (nearCurb)
                {
                    _stoppedNearCurb = true;
                }
            }

            if (doorsOpen)
            {
                _doorsOpenedInsideZone = true;
            }
        }

        /// <summary>
        /// Evalúa la apertura de puertas (JUG-19).
        /// </summary>
        public StopVerdicts DoorsOpened(bool insideZone, bool nearCurb)
        {
            if (insideZone && _tracking)
            {
                _doorsOpenedInsideZone = true;
            }

            if (insideZone && nearCurb)
            {
                return StopVerdicts.None;
            }

            if (_tracking)
            {
                _doorsOpenedMispositioned = true;
            }

            return StopVerdicts.Mispositioned;
        }

        /// <summary>
        /// Evalúa el arranque de la parada (JUG-21).
        /// </summary>
        public StopVerdicts Departure(bool doorsOpen, bool passengersAlighting)
        {
            if (doorsOpen || passengersAlighting)
            {
                if (_tracking)
                {
                    _improperDeparture = true;
                }

                return StopVerdicts.ImproperDeparture;
            }

            return StopVerdicts.None;
        }

        /// <summary>
        /// Cierra la visita y devuelve sus veredictos.
        /// Si el autobús ha registrado velocidad de parada (< 2.0 km/h) o ha abierto puertas,
        /// nunca califica la parada como saltada (Skipped).
        /// </summary>
        public StopVisitResult ExitStop()
        {
            if (!_tracking)
            {
                throw new InvalidOperationException("No hay ninguna visita a parada en curso.");
            }

            int stopIndex = _stopIndex;
            bool skipped = !_stoppedInsideZone && !_doorsOpenedInsideZone && _hadDemand;

            StopVerdicts verdicts = StopVerdicts.None;
            if (skipped)
            {
                verdicts |= StopVerdicts.Skipped;
            }

            if (_doorsOpenedMispositioned)
            {
                verdicts |= StopVerdicts.Mispositioned;
            }

            if (_improperDeparture)
            {
                verdicts |= StopVerdicts.ImproperDeparture;
            }

            bool good = _stoppedInsideZone
                && _stoppedNearCurb
                && _doorsOpenedInsideZone
                && !_doorsOpenedMispositioned
                && !_improperDeparture
                && !skipped;

            if (good)
            {
                verdicts |= StopVerdicts.Good;
            }

            Reset();

            return new StopVisitResult(stopIndex, verdicts);
        }

        private void Reset()
        {
            _tracking = false;
            _stopIndex = -1;
            _hadDemand = false;
            _stoppedInsideZone = false;
            _stoppedNearCurb = false;
            _doorsOpenedInsideZone = false;
            _doorsOpenedMispositioned = false;
            _improperDeparture = false;
        }
    }
}
