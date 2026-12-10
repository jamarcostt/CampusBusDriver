namespace CampusBusDriver.Core.Events
{
    /// <summary>
    /// Formatea explicaciones comprensibles del evento diario para pantalla de carga y panel de ayuda.
    /// </summary>
    public static class DailyEventExplanationFormatter
    {
        public static string GetNumberedExplanation(DailyEventDefinition ev)
        {
            if (ev == null)
            {
                return "<color=#236B43><b>1.</b></color> Jornada tranquila y habitual en la línea.\n" +
                       "<color=#236B43><b>2.</b></color> Conduce con normalidad y respeta las paradas.";
            }

            switch (ev.Id)
            {
                case "NONE":
                    return "<color=#236B43><b>1.</b></color> Día tranquilo y habitual en toda la línea.\n" +
                           "<color=#236B43><b>2.</b></color> Tráfico, peatones y demanda en niveles normales.\n" +
                           "<color=#236B43><b>3.</b></color> Conduce con suavidad y cumple tus paradas.";
                case "FREE_TRANSIT":
                    return "<color=#236B43><b>1.</b></color> Viaje gratuito: subirán bastantes más pasajeros.\n" +
                           "<color=#236B43><b>2.</b></color> Menos coches en las calles y tráfico más fluido.\n" +
                           "<color=#236B43><b>3.</b></color> Bonificación extra de reputación al terminar.";
                case "CAMPUS_EXAMS":
                    return "<color=#C88A36><b>1.</b></color> Paradas mucho más llenas de estudiantes.\n" +
                           "<color=#C88A36><b>2.</b></color> Mayor densidad de tráfico cerca del campus.\n" +
                           "<color=#C88A36><b>3.</b></color> Anticipa las frenadas y aprovecha el aforo.";
                case "ROAD_WORKS":
                    return "<color=#C93B3B><b>1.</b></color> Obras activas: velocidad máxima algo más baja.\n" +
                           "<color=#C93B3B><b>2.</b></color> Tráfico más denso en los tramos principales.\n" +
                           "<color=#C93B3B><b>3.</b></color> Jornada exigente: extrema la precaución.";
                case "UNIVERSITY_FESTIVAL":
                    return "<color=#236B43><b>1.</b></color> Más viajeros subiendo en las paradas.\n" +
                           "<color=#C88A36><b>2.</b></color> Mucho movimiento de peatones en los cruces.\n" +
                           "<color=#236B43><b>3.</b></color> Ambiente positivo con bono extra de reputación.";
                case "RAINY_DAY":
                    return "<color=#C93B3B><b>1.</b></color> Lluvia intensa: límite de velocidad reducido.\n" +
                           "<color=#C93B3B><b>2.</b></color> Más tráfico en carretera y menos peatones.\n" +
                           "<color=#C88A36><b>3.</b></color> Conduce con calma para evitar colisiones.";
                default:
                    return !string.IsNullOrWhiteSpace(ev.Description)
                        ? ev.Description
                        : "Jornada especial en la línea del campus. Presta atención a la carretera y a las paradas.";
            }
        }
    }
}
