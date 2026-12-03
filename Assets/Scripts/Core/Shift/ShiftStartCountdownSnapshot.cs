using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Fotografía inmutable del estado del conteo regresivo de inicio de jornada.
    /// </summary>
    public readonly struct ShiftStartCountdownSnapshot
    {
        /// <summary>Fase actual del conteo regresivo.</summary>
        public ShiftStartCountdownPhase Phase { get; }

        /// <summary>Indica si el overlay visual debe mostrarse.</summary>
        public bool IsOverlayVisible { get; }

        /// <summary>Texto visible en el paso actual ("3", "2", "1", "¡YA!" o vacío).</summary>
        public string DisplayText { get; }

        /// <summary>Indica si el paso actual corresponde al "¡YA!" final.</summary>
        public bool IsGoStep { get; }

        /// <summary>Progreso normalizado [0, 1] dentro del paso actual.</summary>
        public float StepProgress01 { get; }

        /// <summary>Tiempo acumulado de escena desde Begin, recortado por MaxStepDeltaSeconds.</summary>
        public float SceneElapsedSeconds { get; }

        /// <summary>Indica si la jornada ya ha quedado habilitada (al entrar en ShowingGo o ForceComplete).</summary>
        public bool HasShiftStarted { get; }

        /// <summary>
        /// Crea una fotografía del conteo regresivo.
        /// </summary>
        public ShiftStartCountdownSnapshot(
            ShiftStartCountdownPhase phase,
            bool isOverlayVisible,
            string displayText,
            bool isGoStep,
            float stepProgress01,
            float sceneElapsedSeconds,
            bool hasShiftStarted)
        {
            Phase = phase;
            IsOverlayVisible = isOverlayVisible;
            DisplayText = displayText ?? string.Empty;
            IsGoStep = isGoStep;
            StepProgress01 = Clamp01(stepProgress01);
            SceneElapsedSeconds = Math.Max(0f, sceneElapsedSeconds);
            HasShiftStarted = hasShiftStarted;
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }
    }
}
