namespace CampusBusDriver.Core.Lighting
{
    /// <summary>
    /// Representa un color lineal/RGB normalizado sin dependencias del motor Unity.
    /// </summary>
    public readonly struct LightingRgb
    {
        /// <summary>Componente rojo.</summary>
        public float R { get; }

        /// <summary>Componente verde.</summary>
        public float G { get; }

        /// <summary>Componente azul.</summary>
        public float B { get; }

        /// <summary>
        /// Crea una instancia de color RGB.
        /// </summary>
        public LightingRgb(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        /// <summary>
        /// Interpola linealmente entre dos colores RGB acotando el factor <paramref name="t"/> a [0, 1].
        /// </summary>
        public static LightingRgb Lerp(LightingRgb a, LightingRgb b, float t)
        {
            if (float.IsNaN(t) || t <= 0f)
            {
                t = 0f;
            }
            else if (t >= 1f)
            {
                t = 1f;
            }

            return new LightingRgb(
                a.R + (b.R - a.R) * t,
                a.G + (b.G - a.G) * t,
                a.B + (b.B - a.B) * t);
        }
    }
}
