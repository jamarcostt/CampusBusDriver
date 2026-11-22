namespace CampusBusDriver.Core.Incidents
{
    /// <summary>
    /// Registro inmutable de un incidente concreto.
    /// </summary>
    public readonly struct IncidentRecord
    {
        /// <summary>Tipo de incidente.</summary>
        public IncidentKind Kind { get; }

        /// <summary>Índice de parada asociado, o -1 si no aplica.</summary>
        public int StopIndex { get; }

        /// <summary>Detalle opcional del incidente.</summary>
        public string Detail { get; }

        /// <summary>
        /// Crea el registro del incidente.
        /// </summary>
        public IncidentRecord(IncidentKind kind, int stopIndex = -1, string detail = null)
        {
            Kind = kind;
            StopIndex = stopIndex;
            Detail = detail;
        }
    }
}
