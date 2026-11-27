namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del calculador de ingresos económicos al finalizar o abandonar una jornada.
    /// </summary>
    public interface IShiftEarningsCalculator
    {
        /// <summary>Calcula el desglose de ingresos de la jornada.</summary>
        ShiftEarningsResult Calculate(ShiftEarningsInputs inputs);
    }
}
