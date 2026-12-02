namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Motivo por el cual el autobús se considera atascado.
    /// </summary>
    public enum BusStuckReason
    {
        /// <summary>El autobús no está atascado.</summary>
        None = 0,

        /// <summary>Las ruedas motrices han perdido contacto con el suelo a baja velocidad.</summary>
        DriveWheelsAirborne = 1,

        /// <summary>El chasis está empanzado con la mayoría de ruedas en el aire.</summary>
        ChassisBeached = 2,

        /// <summary>El autobús permanece inmovilizado con contacto pese a recibir entrada de pedal.</summary>
        ImmobilizedWithContact = 3,

        /// <summary>El autobús presenta una inclinación excesiva o vuelco.</summary>
        ExcessiveTilt = 4
    }
}
