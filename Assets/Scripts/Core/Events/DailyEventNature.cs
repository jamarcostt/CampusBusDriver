namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Clasificación semántica de un evento diario para su representación visual en UI y calendario (INT-07, INT-08, JUG-09, JUG-10).
    /// </summary>
    public enum DailyEventNature
    {
        /// <summary>Jornada normal sin evento especial.</summary>
        None = 0,

        /// <summary>Evento adverso con penalización de reputación y/o reducción de velocidad límite.</summary>
        Adverse = 1,

        /// <summary>Evento neutro que altera el volumen operativo sin penalización ni bonificación directa.</summary>
        Neutral = 2,

        /// <summary>Evento favorable con bonificación positiva de reputación.</summary>
        Bonus = 3
    }
}
