namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Resultado inmutable de la evaluación de detección de atasco del autobús.
    /// </summary>
    public readonly struct StuckEvaluationResult
    {
        /// <summary>Indica si el autobús se encuentra actualmente atascado.</summary>
        public bool IsStuck { get; }

        /// <summary>Motivo principal del atasco detectado.</summary>
        public BusStuckReason Reason { get; }

        /// <summary>Nivel de confianza normalizado de la detección en el rango [0, 1].</summary>
        public float Confidence { get; }

        /// <summary>Resultado por defecto cuando el autobús no está atascado.</summary>
        public static StuckEvaluationResult NotStuck =>
            new StuckEvaluationResult(false, BusStuckReason.None, 0f);

        /// <summary>
        /// Crea un nuevo resultado de evaluación de atasco.
        /// </summary>
        public StuckEvaluationResult(bool isStuck, BusStuckReason reason, float confidence)
        {
            IsStuck = isStuck;
            Reason = reason;
            Confidence = confidence;
        }
    }
}
