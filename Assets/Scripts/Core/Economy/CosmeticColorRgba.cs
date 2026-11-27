using System;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Representación pura e independiente de motor de un color RGBA normalizado en [0, 1].
    /// </summary>
    public readonly struct CosmeticColorRgba : IEquatable<CosmeticColorRgba>
    {
        /// <summary>Componente rojo en [0, 1].</summary>
        public float R { get; }

        /// <summary>Componente verde en [0, 1].</summary>
        public float G { get; }

        /// <summary>Componente azul en [0, 1].</summary>
        public float B { get; }

        /// <summary>Componente alfa en [0, 1].</summary>
        public float A { get; }

        /// <summary>
        /// Crea un color RGBA normalizando sus componentes al rango [0, 1].
        /// </summary>
        public CosmeticColorRgba(float r, float g, float b, float a = 1f)
        {
            R = Clamp01(r);
            G = Clamp01(g);
            B = Clamp01(b);
            A = Clamp01(a);
        }

        /// <summary>
        /// Crea un color a partir de componentes enteros de 8 bits (0..255).
        /// </summary>
        public static CosmeticColorRgba FromRgb255(byte r, byte g, byte b, byte a = 255)
        {
            return new CosmeticColorRgba(r / 255f, g / 255f, b / 255f, a / 255f);
        }

        /// <summary>Color blanco opaco por defecto.</summary>
        public static CosmeticColorRgba White => new CosmeticColorRgba(1f, 1f, 1f, 1f);

        public bool Equals(CosmeticColorRgba other)
        {
            return R.Equals(other.R) && G.Equals(other.G) && B.Equals(other.B) && A.Equals(other.A);
        }

        public override bool Equals(object obj) => obj is CosmeticColorRgba other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = R.GetHashCode();
                hash = (hash * 397) ^ G.GetHashCode();
                hash = (hash * 397) ^ B.GetHashCode();
                hash = (hash * 397) ^ A.GetHashCode();
                return hash;
            }
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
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
