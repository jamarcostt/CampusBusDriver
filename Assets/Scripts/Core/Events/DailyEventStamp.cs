namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Sello visual inmutable y desacoplado del motor para representar un evento diario en calendario y tarjetas de turno (INT-07, INT-08).
    /// </summary>
    public readonly struct DailyEventStamp
    {
        /// <summary>Sello vacío para jornadas normales sin evento especial.</summary>
        public static DailyEventStamp None { get; } = new DailyEventStamp(string.Empty, string.Empty, DailyEventNature.None);

        /// <summary>Etiqueta corta en mayúsculas para sellos compactos (o vacía si <see cref="DailyEventNature.None"/>).</summary>
        public string ShortLabel { get; }

        /// <summary>Clave de icono correspondiente al archivo en <c>Assets/UI/Icons/Events/</c> sin extensión (o vacía si <see cref="DailyEventNature.None"/>).</summary>
        public string IconKey { get; }

        /// <summary>Naturaleza del evento para codificación cromática en capas superiores.</summary>
        public DailyEventNature Nature { get; }

        /// <summary>Indica si el sello representa un evento especial activo.</summary>
        public bool HasEvent => Nature != DailyEventNature.None;

        /// <summary>
        /// Crea un sello inmutable de evento diario.
        /// </summary>
        public DailyEventStamp(string shortLabel, string iconKey, DailyEventNature nature)
        {
            ShortLabel = shortLabel ?? string.Empty;
            IconKey = iconKey ?? string.Empty;
            Nature = nature;
        }
    }
}
