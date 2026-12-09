using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Parser tolerante para nombres de trayectorias con formato:
    /// Sentido_Numero_Zona_Carriles_Tipo_Velocidad.
    /// </summary>
    public sealed class TrafficTrajectoryNameParser
    {
        private static readonly Regex OrderTokenRegex = new Regex(@"^(\d+)([A-Za-z])?$", RegexOptions.Compiled);
        private static readonly Regex LaneCountRegex = new Regex(@"^(\d+)c$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SpeedKmhRegex = new Regex(@"^(\d+)kmh$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public TrafficTrajectorySpec Parse(string trajectoryName, ICollection<TrafficValidationDiagnostic> diagnostics = null)
        {
            string rawName = trajectoryName ?? string.Empty;
            string trimmed = rawName.Trim();

            if (string.IsNullOrEmpty(trimmed))
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_EMPTY", rawName,
                    "El nombre de la trayectoria está vacío; se aplican valores por defecto.");
                return new TrafficTrajectorySpec(
                    rawName,
                    TrafficDirectionKind.Ida,
                    0,
                    "SinZona",
                    1,
                    TrafficRoadLayoutKind.Sep,
                    40f,
                    hasExplicitSpeedLimit: false);
            }

            string[] tokens = trimmed.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_EMPTY", rawName,
                    "El nombre de la trayectoria no contiene tokens válidos.");
                return new TrafficTrajectorySpec(
                    rawName,
                    TrafficDirectionKind.Ida,
                    0,
                    "SinZona",
                    1,
                    TrafficRoadLayoutKind.Sep,
                    40f,
                    hasExplicitSpeedLimit: false);
            }

            int cursor = 0;
            TrafficDirectionKind direction;
            if (TryParseDirection(tokens[0], out TrafficDirectionKind parsedDirection))
            {
                direction = parsedDirection;
                cursor = 1;
            }
            else
            {
                direction = TrafficDirectionKind.Ida;
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_DIRECTION", rawName,
                    $"Token inicial '{tokens[0]}' no reconocido como Ida/Vuelta/Rotonda/Afluente; se asume Ida.");
            }

            int orderNumber = 0;
            if (cursor < tokens.Length && TryParseOrderToken(tokens[cursor], out int parsedOrder))
            {
                orderNumber = parsedOrder;
                cursor++;
            }
            else if (direction != TrafficDirectionKind.Rotonda && direction != TrafficDirectionKind.Afluente)
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_ORDER_MISSING", rawName,
                    "Falta el número de orden tras Ida/Vuelta; se asigna 0.");
            }

            int laneCount = 1;
            bool hasExplicitLanes = false;
            TrafficRoadLayoutKind layoutKind =
                direction == TrafficDirectionKind.Rotonda || direction == TrafficDirectionKind.Afluente
                    ? TrafficRoadLayoutKind.Manual
                    : TrafficRoadLayoutKind.Sep;
            bool hasExplicitLayout = false;
            float speedLimitKmh = direction == TrafficDirectionKind.Rotonda
                ? 50f
                : (direction == TrafficDirectionKind.Afluente ? 30f : 40f);
            bool hasExplicitSpeed = false;

            var zoneTokens = new List<string>();
            bool seenSuffix = false;

            for (int i = cursor; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }

                Match speedMatch = SpeedKmhRegex.Match(token);
                if (speedMatch.Success && int.TryParse(speedMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedSpeed))
                {
                    seenSuffix = true;
                    hasExplicitSpeed = true;
                    if (parsedSpeed < 10 || parsedSpeed > 120)
                    {
                        AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_SPEED_RANGE", rawName,
                            $"Velocidad '{parsedSpeed}kmh' fuera de rango 10..120; se acota.");
                    }
                    speedLimitKmh = Math.Max(10f, Math.Min(120f, parsedSpeed));
                    continue;
                }

                if (TryParseLayoutKind(token, out TrafficRoadLayoutKind parsedLayout))
                {
                    seenSuffix = true;
                    hasExplicitLayout = true;
                    layoutKind = parsedLayout;
                    continue;
                }

                Match laneMatch = LaneCountRegex.Match(token);
                if (laneMatch.Success && int.TryParse(laneMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedLanes))
                {
                    seenSuffix = true;
                    hasExplicitLanes = true;
                    if (parsedLanes < 1)
                    {
                        AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_LANE_COUNT", rawName,
                            $"Número de carriles '{token}' inválido; se ajusta a 1.");
                        laneCount = 1;
                    }
                    else
                    {
                        laneCount = parsedLanes;
                    }
                    continue;
                }

                if (seenSuffix)
                {
                    AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_TOKEN", rawName,
                        $"Token '{token}' no encaja tras los sufijos de carril/tipo/velocidad; se incorpora a la zona.");
                }

                zoneTokens.Add(token);
            }

            if (!hasExplicitSpeed)
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_NO_SPEED", rawName,
                    $"No se especificó velocidad explícita (ej. 40kmh); se usa {speedLimitKmh:0} km/h por defecto.");
            }

            if (zoneTokens.Count == 0)
            {
                AddDiagnostic(diagnostics, TrafficDiagnosticSeverity.Warning, "TRAFFIC_NAME_NO_ZONE", rawName,
                    "No se especificó nombre de zona; se asigna 'SinZona'.");
            }

            // Si no había sufijo de layout explícito ni de carriles, no emitimos error; los defaults ya están aplicados.
            _ = hasExplicitLanes;
            _ = hasExplicitLayout;

            string zoneName = zoneTokens.Count > 0 ? string.Join("_", zoneTokens) : "SinZona";

            return new TrafficTrajectorySpec(
                rawName,
                direction,
                orderNumber,
                zoneName,
                laneCount,
                layoutKind,
                speedLimitKmh,
                hasExplicitSpeed);
        }

        private static bool TryParseDirection(string token, out TrafficDirectionKind direction)
        {
            if (string.Equals(token, "ida", StringComparison.OrdinalIgnoreCase))
            {
                direction = TrafficDirectionKind.Ida;
                return true;
            }

            if (string.Equals(token, "vuelta", StringComparison.OrdinalIgnoreCase))
            {
                direction = TrafficDirectionKind.Vuelta;
                return true;
            }

            if (string.Equals(token, "rotonda", StringComparison.OrdinalIgnoreCase))
            {
                direction = TrafficDirectionKind.Rotonda;
                return true;
            }

            if (string.Equals(token, "afluente", StringComparison.OrdinalIgnoreCase))
            {
                direction = TrafficDirectionKind.Afluente;
                return true;
            }

            direction = TrafficDirectionKind.Ida;
            return false;
        }

        private static bool TryParseOrderToken(string token, out int orderNumber)
        {
            orderNumber = 0;
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            Match match = OrderTokenRegex.Match(token.Trim());
            if (!match.Success)
            {
                return false;
            }

            return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out orderNumber) && orderNumber >= 0;
        }

        private static bool TryParseLayoutKind(string token, out TrafficRoadLayoutKind layoutKind)
        {
            if (string.Equals(token, "sep", StringComparison.OrdinalIgnoreCase))
            {
                layoutKind = TrafficRoadLayoutKind.Sep;
                return true;
            }

            if (string.Equals(token, "comp", StringComparison.OrdinalIgnoreCase))
            {
                layoutKind = TrafficRoadLayoutKind.Comp;
                return true;
            }

            if (string.Equals(token, "dual", StringComparison.OrdinalIgnoreCase))
            {
                layoutKind = TrafficRoadLayoutKind.Dual;
                return true;
            }

            if (string.Equals(token, "manual", StringComparison.OrdinalIgnoreCase))
            {
                layoutKind = TrafficRoadLayoutKind.Manual;
                return true;
            }

            layoutKind = TrafficRoadLayoutKind.Sep;
            return false;
        }

        private static void AddDiagnostic(
            ICollection<TrafficValidationDiagnostic> diagnostics,
            TrafficDiagnosticSeverity severity,
            string code,
            string trajectoryId,
            string message)
        {
            if (diagnostics == null)
            {
                return;
            }

            diagnostics.Add(new TrafficValidationDiagnostic(severity, code, trajectoryId, message));
        }
    }
}
