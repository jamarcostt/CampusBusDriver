namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Categorías de mejoras disponibles para el autobús según ECO-05..ECO-10.
    /// </summary>
    public enum UpgradeCategory
    {
        /// <summary>Mejora de control direccional bajo carga de pasajeros (ECO-05).</summary>
        Handling = 0,

        /// <summary>Mejora de mantenimiento de velocidad bajo carga de pasajeros (ECO-06).</summary>
        Speed = 1,

        /// <summary>Mejora de respuesta y par de aceleración del motor (ECO-07).</summary>
        Acceleration = 2,

        /// <summary>Mejora de velocidad de flujo de pasajeros y apertura/cierre de puertas (ECO-08).</summary>
        Doors = 3,

        /// <summary>Mejora pasiva de cabina que reduce las subidas de estrés (ECO-09, EST-05).</summary>
        Comfort = 4,

        /// <summary>Mejora del claxon que reduce su tiempo de enfriamiento (ECO-10).</summary>
        Horn = 5
    }
}
