using System;

namespace CampusBusDriver.Core.Powertrain
{
    /// <summary>
    /// Acción contextual resultante de los pedales y el freno de mano.
    /// </summary>
    public enum ContextualPedalAction
    {
        Coast = 0,
        Handbrake = 1,
        ServiceBrake = 2,
        ForwardDrive = 3,
        ReverseDrive = 4
    }

    /// <summary>
    /// Funciones puras y deterministas para el control contextual de marcha atrás,
    /// histéresis de cambio de sentido y limitación progresiva de velocidad en reversa.
    /// </summary>
    public static class ReverseDriveControl
    {
        /// <summary>
        /// Resuelve la acción contextual de los pedales aplicando histéresis de velocidad
        /// para evitar conmutaciones bruscas entre frenado y cambio de sentido.
        /// </summary>
        public static ContextualPedalAction ResolveContextualPedalAction(
            float throttleInput,
            float brakeInput,
            bool handbrakeInput,
            float forwardSpeedMs,
            float hysteresisSpeedMs = ReverseDriveConstants.DirectionSwitchHysteresisSpeedMs,
            float pedalDeadzone = 0.05f)
        {
            if (handbrakeInput)
            {
                return ContextualPedalAction.Handbrake;
            }

            float resolvedHysteresis = !float.IsNaN(hysteresisSpeedMs) && !float.IsInfinity(hysteresisSpeedMs) && hysteresisSpeedMs >= 0f
                ? hysteresisSpeedMs
                : ReverseDriveConstants.DirectionSwitchHysteresisSpeedMs;

            float resolvedDeadzone = !float.IsNaN(pedalDeadzone) && !float.IsInfinity(pedalDeadzone) && pedalDeadzone >= 0f
                ? pedalDeadzone
                : 0.05f;

            float speed = float.IsNaN(forwardSpeedMs) ? 0f : forwardSpeedMs;

            if (brakeInput > resolvedDeadzone)
            {
                return speed > resolvedHysteresis
                    ? ContextualPedalAction.ServiceBrake
                    : ContextualPedalAction.ReverseDrive;
            }

            if (throttleInput > resolvedDeadzone)
            {
                return speed < -resolvedHysteresis
                    ? ContextualPedalAction.ServiceBrake
                    : ContextualPedalAction.ForwardDrive;
            }

            return ContextualPedalAction.Coast;
        }

        /// <summary>
        /// Calcula el multiplicador progresivo [0..1] de par en marcha atrás según la velocidad actual
        /// en reversa, reduciendo el torque suavemente dentro de la ventana previa al límite máximo.
        /// </summary>
        public static float ComputeReverseSpeedTaper(
            float reverseSpeedKmh,
            float maxReverseSpeedKmh = ReverseDriveConstants.DefaultMaxReverseSpeedKmh,
            float taperWindowKmh = ReverseDriveConstants.ReverseSpeedTaperWindowKmh)
        {
            if (float.IsNaN(maxReverseSpeedKmh) || float.IsInfinity(maxReverseSpeedKmh) || maxReverseSpeedKmh <= 0f)
            {
                return 0f;
            }

            if (float.IsNaN(reverseSpeedKmh) || reverseSpeedKmh <= 0f)
            {
                return 1f;
            }

            if (float.IsInfinity(reverseSpeedKmh) || reverseSpeedKmh >= maxReverseSpeedKmh)
            {
                return 0f;
            }

            if (float.IsNaN(taperWindowKmh) || float.IsInfinity(taperWindowKmh) || taperWindowKmh <= 0f)
            {
                return 1f;
            }

            float taperStartKmh = maxReverseSpeedKmh - taperWindowKmh;
            if (reverseSpeedKmh <= taperStartKmh)
            {
                return 1f;
            }

            return Clamp01((maxReverseSpeedKmh - reverseSpeedKmh) / taperWindowKmh);
        }

        /// <summary>
        /// Garantiza que el par máximo configurado para marcha atrás respete el mínimo operativo seguro.
        /// </summary>
        public static float SanitizeReverseWheelTorqueNm(float serializedReverseTorqueNm)
        {
            if (float.IsNaN(serializedReverseTorqueNm) || float.IsInfinity(serializedReverseTorqueNm))
            {
                return ReverseDriveConstants.DefaultReverseWheelTorqueNm;
            }

            if (serializedReverseTorqueNm < ReverseDriveConstants.MinSerializedReverseWheelTorqueNm)
            {
                return ReverseDriveConstants.DefaultReverseWheelTorqueNm;
            }

            return serializedReverseTorqueNm;
        }

        /// <summary>
        /// Calcula el torque motor negativo final para marcha atrás combinando entrada del pedal,
        /// par máximo saneado, retención de cambio y taper progresivo de velocidad.
        /// </summary>
        public static float ComputeReverseMotorTorque(
            float brakeInput,
            float reverseWheelTorqueNm,
            float reverseSpeedKmh,
            float maxReverseSpeedKmh = ReverseDriveConstants.DefaultMaxReverseSpeedKmh,
            float taperWindowKmh = ReverseDriveConstants.ReverseSpeedTaperWindowKmh,
            float powerRetention = 1f)
        {
            if (float.IsNaN(brakeInput) || brakeInput <= 0f ||
                float.IsNaN(reverseWheelTorqueNm) || reverseWheelTorqueNm <= 0f ||
                float.IsNaN(powerRetention) || powerRetention <= 0f)
            {
                return 0f;
            }

            float clampedBrake = Clamp01(brakeInput);
            float clampedRetention = Clamp01(powerRetention);
            float taper = ComputeReverseSpeedTaper(reverseSpeedKmh, maxReverseSpeedKmh, taperWindowKmh);

            return -(clampedBrake * reverseWheelTorqueNm * taper * clampedRetention);
        }

        private static float Clamp01(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }

            if (value >= 1f)
            {
                return 1f;
            }

            return value;
        }
    }
}
