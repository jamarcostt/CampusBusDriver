using System;

namespace CampusBusDriver.Core.Shift
{
    /// <summary>
    /// Hora de juego expresada como minutos totales desde medianoche.
    /// </summary>
    public readonly struct GameTime : IEquatable<GameTime>, IComparable<GameTime>
    {
        /// <summary>Minutos totales transcurridos desde las 00:00.</summary>
        public int TotalMinutes { get; }

        /// <summary>Horas de la hora de juego.</summary>
        public int Hours => TotalMinutes / 60;

        /// <summary>Minutos dentro de la hora de juego.</summary>
        public int Minutes => TotalMinutes % 60;

        /// <summary>
        /// Crea una hora de juego a partir de horas y minutos.
        /// </summary>
        public GameTime(int hours, int minutes)
        {
            if (hours < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(hours), "Las horas no pueden ser negativas.");
            }

            if (minutes < 0 || minutes >= 60)
            {
                throw new ArgumentOutOfRangeException(nameof(minutes), "Los minutos deben estar en [0, 59].");
            }

            TotalMinutes = (hours * 60) + minutes;
        }

        private GameTime(int totalMinutes)
        {
            TotalMinutes = totalMinutes;
        }

        /// <summary>
        /// Crea una hora de juego a partir de minutos totales.
        /// </summary>
        public static GameTime FromTotalMinutes(int totalMinutes)
        {
            if (totalMinutes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalMinutes), "Los minutos totales no pueden ser negativos.");
            }

            return new GameTime(totalMinutes);
        }

        /// <summary>
        /// Suma minutos (truncando a minutos enteros) y devuelve una nueva hora.
        /// </summary>
        public GameTime PlusMinutes(double minutes)
        {
            if (double.IsNaN(minutes) || double.IsInfinity(minutes))
            {
                throw new ArgumentOutOfRangeException(nameof(minutes), "Los minutos deben ser finitos.");
            }

            int wholeMinutes = (int)Math.Floor(minutes);
            return FromTotalMinutes(TotalMinutes + wholeMinutes);
        }

        /// <inheritdoc />
        public int CompareTo(GameTime other) => TotalMinutes.CompareTo(other.TotalMinutes);

        /// <inheritdoc />
        public bool Equals(GameTime other) => TotalMinutes == other.TotalMinutes;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is GameTime other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => TotalMinutes;

        /// <inheritdoc />
        public override string ToString() => $"{Hours:D2}:{Minutes:D2}";

        /// <summary>Compara dos horas de juego por igualdad.</summary>
        public static bool operator ==(GameTime left, GameTime right) => left.Equals(right);

        /// <summary>Compara dos horas de juego por desigualdad.</summary>
        public static bool operator !=(GameTime left, GameTime right) => !left.Equals(right);

        /// <summary>Indica si la primera hora es anterior a la segunda.</summary>
        public static bool operator <(GameTime left, GameTime right) => left.TotalMinutes < right.TotalMinutes;

        /// <summary>Indica si la primera hora es posterior a la segunda.</summary>
        public static bool operator >(GameTime left, GameTime right) => left.TotalMinutes > right.TotalMinutes;

        /// <summary>Indica si la primera hora es anterior o igual a la segunda.</summary>
        public static bool operator <=(GameTime left, GameTime right) => left.TotalMinutes <= right.TotalMinutes;

        /// <summary>Indica si la primera hora es posterior o igual a la segunda.</summary>
        public static bool operator >=(GameTime left, GameTime right) => left.TotalMinutes >= right.TotalMinutes;
    }
}
