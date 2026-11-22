using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Stops;

namespace CampusBusDriver.Core.Incidents
{
    /// <summary>
    /// Registro mutable de incidentes de una jornada y su recuento agregado.
    /// </summary>
    public sealed class IncidentLog
    {
        private readonly List<IncidentRecord> _records = new List<IncidentRecord>();
        private IncidentTally _tally = IncidentTally.Empty;

        /// <summary>Recuento agregado actual.</summary>
        public IncidentTally Tally => _tally;

        /// <summary>Número de incidentes registrados.</summary>
        public int Count => _records.Count;

        /// <summary>Copia inmutable de los incidentes en orden de registro.</summary>
        public IReadOnlyList<IncidentRecord> Records => _records.ToArray();

        /// <summary>
        /// Registra un incidente y actualiza el recuento agregado.
        /// </summary>
        public IncidentRecord Record(IncidentKind kind, int stopIndex = -1, string detail = null)
        {
            IncidentTally updated;
            switch (kind)
            {
                case IncidentKind.MispositionedStop:
                    updated = _tally.WithMispositionedStop();
                    break;
                case IncidentKind.ImproperDeparture:
                    updated = _tally.WithImproperDeparture();
                    break;
                case IncidentKind.SkippedStop:
                    updated = _tally.WithSkippedStop();
                    break;
                case IncidentKind.Collision:
                    updated = _tally.WithCollision();
                    break;
                case IncidentKind.PedestrianRunOver:
                    updated = _tally.WithPedestrianRunOver();
                    break;
                case IncidentKind.SpeedingEpisode:
                    updated = _tally.WithSpeedingEpisode();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), "Tipo de incidente desconocido.");
            }

            var record = new IncidentRecord(kind, stopIndex, detail);
            _records.Add(record);
            _tally = updated;
            return record;
        }

        /// <summary>
        /// Registra los incidentes derivados de una visita a parada en orden determinista:
        /// mal posicionada, saltada y arranque indebido. Devuelve cuántos añadió.
        /// </summary>
        public int RecordStopVisit(StopVisitResult result)
        {
            int added = 0;

            if (result.Has(StopVerdicts.Mispositioned))
            {
                Record(IncidentKind.MispositionedStop, result.StopIndex);
                added++;
            }

            if (result.Has(StopVerdicts.Skipped))
            {
                Record(IncidentKind.SkippedStop, result.StopIndex);
                added++;
            }

            if (result.Has(StopVerdicts.ImproperDeparture))
            {
                Record(IncidentKind.ImproperDeparture, result.StopIndex);
                added++;
            }

            return added;
        }

        /// <summary>Vacía los registros y reinicia el recuento.</summary>
        public void Clear()
        {
            _records.Clear();
            _tally = IncidentTally.Empty;
        }

        /// <summary>Devuelve el recuento agregado actual.</summary>
        public IncidentTally Snapshot() => _tally;
    }
}
