using System;

namespace CampusBusDriver.Core.Traffic
{
    /// <summary>
    /// Punto o vector 3D inmutable desacoplado de UnityEngine para geometría de red vial.
    /// </summary>
    public readonly struct TrafficPoint3 : IEquatable<TrafficPoint3>
    {
        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public static TrafficPoint3 Zero => new TrafficPoint3(0f, 0f, 0f);

        public TrafficPoint3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float LengthSquared => X * X + Y * Y + Z * Z;
        public float Length => (float)Math.Sqrt(LengthSquared);
        public float LengthXZ => (float)Math.Sqrt(X * X + Z * Z);

        /// <summary>
        /// Distancia euclidiana 3D entre dos puntos.
        /// </summary>
        public static float Distance(TrafficPoint3 a, TrafficPoint3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// Distancia horizontal en el plano XZ entre dos puntos.
        /// </summary>
        public static float DistanceXZ(TrafficPoint3 a, TrafficPoint3 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Producto escalar en el plano XZ.
        /// </summary>
        public static float DotXZ(TrafficPoint3 a, TrafficPoint3 b)
        {
            return a.X * b.X + a.Z * b.Z;
        }

        /// <summary>
        /// Producto vectorial 2D (determinante) en el plano XZ: a.X * b.Z - a.Z * b.X.
        /// </summary>
        public static float CrossXZ(TrafficPoint3 a, TrafficPoint3 b)
        {
            return a.X * b.Z - a.Z * b.X;
        }

        /// <summary>
        /// Interpolación lineal acotada entre dos puntos.
        /// </summary>
        public static TrafficPoint3 Lerp(TrafficPoint3 a, TrafficPoint3 b, float t)
        {
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            return new TrafficPoint3(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t);
        }

        /// <summary>
        /// Devuelve el vector normalizado en el plano XZ con Y = 0.
        /// </summary>
        public TrafficPoint3 NormalizedXZ()
        {
            float len = LengthXZ;
            if (len <= 1e-6f)
            {
                return Zero;
            }

            float inv = 1f / len;
            return new TrafficPoint3(X * inv, 0f, Z * inv);
        }

        /// <summary>
        /// Devuelve el vector perpendicular hacia la derecha en el plano XZ de Unity:
        /// para Forward = (fx, 0, fz), Right = (fz, 0, -fx) normalizado.
        /// </summary>
        public TrafficPoint3 RightXZ()
        {
            float len = LengthXZ;
            if (len <= 1e-6f)
            {
                return Zero;
            }

            float inv = 1f / len;
            return new TrafficPoint3(Z * inv, 0f, -X * inv);
        }

        public static TrafficPoint3 operator +(TrafficPoint3 a, TrafficPoint3 b)
        {
            return new TrafficPoint3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static TrafficPoint3 operator -(TrafficPoint3 a, TrafficPoint3 b)
        {
            return new TrafficPoint3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static TrafficPoint3 operator -(TrafficPoint3 a)
        {
            return new TrafficPoint3(-a.X, -a.Y, -a.Z);
        }

        public static TrafficPoint3 operator *(TrafficPoint3 a, float scalar)
        {
            return new TrafficPoint3(a.X * scalar, a.Y * scalar, a.Z * scalar);
        }

        public static TrafficPoint3 operator *(float scalar, TrafficPoint3 a)
        {
            return new TrafficPoint3(a.X * scalar, a.Y * scalar, a.Z * scalar);
        }

        public static TrafficPoint3 operator /(TrafficPoint3 a, float scalar)
        {
            return new TrafficPoint3(a.X / scalar, a.Y / scalar, a.Z / scalar);
        }

        public static bool operator ==(TrafficPoint3 left, TrafficPoint3 right) => left.Equals(right);
        public static bool operator !=(TrafficPoint3 left, TrafficPoint3 right) => !left.Equals(right);

        public bool Equals(TrafficPoint3 other)
        {
            return X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        }

        public override bool Equals(object obj) => obj is TrafficPoint3 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Z.GetHashCode();
                return hash;
            }
        }

        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }
}
