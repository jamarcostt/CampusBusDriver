using System;

namespace CampusBusDriver.Core.Coop
{
    /// <summary>Modo de juego de una sesion.</summary>
    public enum SessionPlayMode
    {
        /// <summary>Jornada individual.</summary>
        SinglePlayer = 0,

        /// <summary>Jornada cooperativa con dos conductores.</summary>
        Cooperative = 1
    }

    /// <summary>Franja de jugador dentro de una sesion cooperativa.</summary>
    public enum CoopPlayerSlot
    {
        /// <summary>Primer jugador.</summary>
        Player1 = 0,

        /// <summary>Segundo jugador.</summary>
        Player2 = 1
    }

    /// <summary>Dispositivos asignados a un jugador.</summary>
    public readonly struct CoopPlayerInputAssignment
    {
        /// <summary>Franja del jugador.</summary>
        public CoopPlayerSlot Slot { get; }

        /// <summary>Indica si el jugador puede usar teclado y raton.</summary>
        public bool AllowKeyboardMouse { get; }

        /// <summary>Indice del mando asignado, o -1 si no tiene mando.</summary>
        public int GamepadIndex { get; }

        /// <summary>Indica si el jugador tiene un mando asignado.</summary>
        public bool HasGamepad => GamepadIndex >= 0;

        /// <summary>
        /// Crea la asignacion validando la franja y el indice de mando.
        /// </summary>
        public CoopPlayerInputAssignment(CoopPlayerSlot slot, bool allowKeyboardMouse, int gamepadIndex)
        {
            if (slot != CoopPlayerSlot.Player1 && slot != CoopPlayerSlot.Player2)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), "La franja de jugador no es valida.");
            }

            if (gamepadIndex < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(gamepadIndex), "El indice de mando debe ser -1 o mayor.");
            }

            Slot = slot;
            AllowKeyboardMouse = allowKeyboardMouse;
            GamepadIndex = gamepadIndex;
        }
    }

    /// <summary>Plan de asignacion de dispositivos para una sesion.</summary>
    public readonly struct CoopInputAssignmentPlan
    {
        /// <summary>Indica si la cooperacion esta disponible en el dispositivo actual.</summary>
        public bool IsCoopAvailable { get; }

        /// <summary>Asignacion del primer jugador.</summary>
        public CoopPlayerInputAssignment Player1 { get; }

        /// <summary>Asignacion del segundo jugador.</summary>
        public CoopPlayerInputAssignment Player2 { get; }

        /// <summary>
        /// Crea el plan de asignacion con las asignaciones de ambos jugadores.
        /// </summary>
        public CoopInputAssignmentPlan(
            bool isCoopAvailable,
            CoopPlayerInputAssignment player1,
            CoopPlayerInputAssignment player2)
        {
            IsCoopAvailable = isCoopAvailable;
            Player1 = player1;
            Player2 = player2;
        }
    }

    /// <summary>
    /// Resuelve de forma determinista la asignacion de dispositivos segun los mandos conectados.
    /// </summary>
    public static class CoopInputAssignmentResolver
    {
        /// <summary>
        /// Resuelve el plan de dispositivos para el numero de mandos conectados.
        /// </summary>
        public static CoopInputAssignmentPlan Resolve(int connectedGamepadCount)
        {
            if (connectedGamepadCount <= 0)
            {
                return new CoopInputAssignmentPlan(
                    isCoopAvailable: false,
                    player1: new CoopPlayerInputAssignment(CoopPlayerSlot.Player1, allowKeyboardMouse: false, gamepadIndex: -1),
                    player2: new CoopPlayerInputAssignment(CoopPlayerSlot.Player2, allowKeyboardMouse: false, gamepadIndex: -1));
            }

            if (connectedGamepadCount == 1)
            {
                return new CoopInputAssignmentPlan(
                    isCoopAvailable: true,
                    player1: new CoopPlayerInputAssignment(CoopPlayerSlot.Player1, allowKeyboardMouse: true, gamepadIndex: -1),
                    player2: new CoopPlayerInputAssignment(CoopPlayerSlot.Player2, allowKeyboardMouse: false, gamepadIndex: 0));
            }

            return new CoopInputAssignmentPlan(
                isCoopAvailable: true,
                player1: new CoopPlayerInputAssignment(CoopPlayerSlot.Player1, allowKeyboardMouse: true, gamepadIndex: 0),
                player2: new CoopPlayerInputAssignment(CoopPlayerSlot.Player2, allowKeyboardMouse: false, gamepadIndex: 1));
        }

        /// <summary>
        /// Degrada el modo solicitado a individual cuando no hay mandos para cooperar.
        /// </summary>
        public static SessionPlayMode SanitizeRequestedMode(SessionPlayMode requested, int connectedGamepadCount)
        {
            if (requested == SessionPlayMode.Cooperative && connectedGamepadCount <= 0)
            {
                return SessionPlayMode.SinglePlayer;
            }

            return requested;
        }
    }

    /// <summary>Variante de reproduccion de una sesion cooperativa.</summary>
    public enum CoopPlayVariant
    {
        /// <summary>Sin cooperacion.</summary>
        None = 0,

        /// <summary>Cooperacion en pantalla compartida.</summary>
        SplitScreen = 1,

        /// <summary>Host de una sesion cooperativa por red local.</summary>
        LanHost = 2,

        /// <summary>Cliente de una sesion cooperativa por red local.</summary>
        LanClient = 3
    }
}
