using System;
using System.Collections.Generic;

namespace CampusBusDriver.Core.Help
{
    /// <summary>
    /// Tipo de indicador circular del HUD de conducción.
    /// </summary>
    public enum HudIndicatorKind
    {
        Stress = 0,
        Passengers = 1,
        Doors = 2,
        Horn = 3
    }

    /// <summary>
    /// Tono semántico del fondo del indicador circular en el HUD.
    /// </summary>
    public enum HudIndicatorTone
    {
        Green = 0,
        Amber = 1,
        Red = 2
    }

    /// <summary>
    /// Muestra canónica inmutable de un estado representativo de indicador circular para la guía visual de ayuda.
    /// </summary>
    public readonly struct HudIndicatorStateSample
    {
        public HudIndicatorKind Kind { get; }
        public string StateKey { get; }
        public string Label { get; }
        public HudIndicatorTone Tone { get; }
        public float FillProgress { get; }
        public bool HasBlinkingAlertRing { get; }
        public string PrimaryValueText { get; }
        public string Description { get; }

        public HudIndicatorStateSample(
            HudIndicatorKind kind,
            string stateKey,
            string label,
            HudIndicatorTone tone,
            float fillProgress,
            bool hasBlinkingAlertRing,
            string primaryValueText,
            string description)
        {
            Kind = kind;
            StateKey = stateKey;
            Label = label;
            Tone = tone;
            FillProgress = fillProgress;
            HasBlinkingAlertRing = hasBlinkingAlertRing;
            PrimaryValueText = primaryValueText;
            Description = description;
        }
    }

    /// <summary>
    /// Catálogo inmutable de muestras canónicas para los 4 indicadores circulares del HUD,
    /// alineado con los umbrales reales de <c>DrivingHUDController</c>.
    /// </summary>
    public static class HudIndicatorPreviewSpec
    {
        public static readonly IReadOnlyList<HudIndicatorStateSample> StressSamples = Array.AsReadOnly(new[]
        {
            new HudIndicatorStateSample(
                HudIndicatorKind.Stress,
                "stress_green",
                "Bajo (< 50%)",
                HudIndicatorTone.Green,
                0.25f,
                false,
                "25%",
                "Conducción estable y sin presión acumulada."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Stress,
                "stress_amber",
                "Medio (50-79%)",
                HudIndicatorTone.Amber,
                0.65f,
                false,
                "65%",
                "Estrés moderado; modera la marcha y evita incidencias."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Stress,
                "stress_red",
                "Alto (>= 80%)",
                HudIndicatorTone.Red,
                0.85f,
                false,
                "85%",
                "Estrés elevado; penaliza la reputación si sigue subiendo."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Stress,
                "stress_max_alert",
                "Crítico (100%)",
                HudIndicatorTone.Red,
                1.00f,
                true,
                "100%",
                "Alerta máxima con anillo parpadeante.")
        });

        public static readonly IReadOnlyList<HudIndicatorStateSample> PassengerSamples = Array.AsReadOnly(new[]
        {
            new HudIndicatorStateSample(
                HudIndicatorKind.Passengers,
                "passengers_low",
                "Bajo (< 50%)",
                HudIndicatorTone.Green,
                0.00f,
                false,
                "0/40",
                "Aforo holgado para recoger pasajeros en parada."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Passengers,
                "passengers_medium",
                "Medio (50-79%)",
                HudIndicatorTone.Amber,
                0.60f,
                false,
                "24/40",
                "Ocupación media; más de la mitad del aforo cubierto."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Passengers,
                "passengers_full",
                "Lleno (>= 80%)",
                HudIndicatorTone.Red,
                1.00f,
                true,
                "40/40",
                "Aforo completo; anillo parpadeante de alerta.")
        });

        public static readonly IReadOnlyList<HudIndicatorStateSample> DoorSamples = Array.AsReadOnly(new[]
        {
            new HudIndicatorStateSample(
                HudIndicatorKind.Doors,
                "doors_closed",
                "Cerradas",
                HudIndicatorTone.Green,
                0.00f,
                false,
                "CERRADAS",
                "Puertas aseguradas para circular con normalidad."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Doors,
                "doors_open_stopped",
                "Abiertas (parado)",
                HudIndicatorTone.Red,
                1.00f,
                false,
                "ABIERTAS",
                "Puertas abiertas en parada para subida y bajada."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Doors,
                "doors_open_moving",
                "Abiertas en marcha",
                HudIndicatorTone.Red,
                1.00f,
                true,
                "ALERTA",
                "Anillo amarillo parpadeante: cierra las puertas antes de circular.")
        });

        public static readonly IReadOnlyList<HudIndicatorStateSample> HornSamples = Array.AsReadOnly(new[]
        {
            new HudIndicatorStateSample(
                HudIndicatorKind.Horn,
                "horn_ready",
                "Listo",
                HudIndicatorTone.Green,
                1.00f,
                false,
                "LISTO",
                "Claxon [Q] disponible para avisar a peatones."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Horn,
                "horn_almost_ready",
                "Casi listo (>= 70%)",
                HudIndicatorTone.Amber,
                0.78f,
                false,
                "0.7s",
                "Enfriamiento avanzado; disponible en breve."),
            new HudIndicatorStateSample(
                HudIndicatorKind.Horn,
                "horn_cooldown",
                "En cooldown (< 70%)",
                HudIndicatorTone.Red,
                0.25f,
                false,
                "2.3s",
                "Enfriamiento reciente tras pulsar el claxon.")
        });

        public static IReadOnlyList<HudIndicatorStateSample> GetSamples(HudIndicatorKind kind)
        {
            switch (kind)
            {
                case HudIndicatorKind.Stress:
                    return StressSamples;
                case HudIndicatorKind.Passengers:
                    return PassengerSamples;
                case HudIndicatorKind.Doors:
                    return DoorSamples;
                case HudIndicatorKind.Horn:
                    return HornSamples;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Indicador HUD no soportado.");
            }
        }
    }
}
