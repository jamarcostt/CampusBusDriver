using System;

namespace CampusBusDriver.Core.Horn
{
    /// <summary>
    /// Contrato del controlador de enfriamiento del claxon (JUG-03, ECO-10).
    /// </summary>
    public interface IHornCooldown
    {
        /// <summary>Indica si el claxon está listo para activarse.</summary>
        bool IsReady { get; }

        /// <summary>Segundos reales restantes de enfriamiento.</summary>
        double RemainingCooldownSeconds { get; }

        /// <summary>Duración total efectiva del enfriamiento en segundos reales.</summary>
        double CooldownDurationSeconds { get; }

        /// <summary>Progreso del enfriamiento en [0, 1], donde 1 significa listo.</summary>
        double CooldownProgress { get; }

        /// <summary>Nivel efectivo de la mejora de claxon aplicado.</summary>
        int HornLevel { get; }

        /// <summary>Fotografía inmutable del estado actual.</summary>
        HornSnapshot Snapshot { get; }

        /// <summary>Se dispara cuando el claxon se activa con éxito.</summary>
        event Action Honked;

        /// <summary>Se dispara cuando cambia el estado de enfriamiento del claxon.</summary>
        event Action<HornSnapshot> StateChanged;

        /// <summary>
        /// Intenta activar el claxon. Inicia el enfriamiento y devuelve true si estaba listo.
        /// </summary>
        bool TryHonk();

        /// <summary>
        /// Descuenta el tiempo de enfriamiento en segundos reales.
        /// </summary>
        void Advance(double realDeltaSeconds);

        /// <summary>
        /// Restablece el claxon al estado listo.
        /// </summary>
        void Reset();
    }
}
