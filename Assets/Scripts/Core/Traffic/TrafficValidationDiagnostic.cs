using System;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Diagnóstico inmutable generado durante el parseo, filtrado o compilación de la red de tráfico.
    /// </summary>
    public sealed class TrafficValidationDiagnostic
    {
        public TrafficDiagnosticSeverity Severity { get; }
        public string Code { get; }
        public string TrajectoryId { get; }
        public string Message { get; }

        public TrafficValidationDiagnostic(
            TrafficDiagnosticSeverity severity,
            string code,
            string trajectoryId,
            string message)
        {
            Severity = severity;
            Code = code ?? string.Empty;
            TrajectoryId = trajectoryId ?? string.Empty;
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }
    }
}
