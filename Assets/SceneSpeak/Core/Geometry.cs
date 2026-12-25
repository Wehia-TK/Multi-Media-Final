using System;

namespace SceneSpeak.Core
{
    /// <summary>Engine-free vector. +X right, +Y up, -Z towards the viewer.</summary>
    [Serializable]
    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.X * s, a.Y * s, a.Z * s);
        public static float FlatDistance(Vec3 a, Vec3 b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        public override string ToString() => FormattableString.Invariant($"({X:0.##}, {Y:0.##}, {Z:0.##})");

        /// <summary>Rotates about +Y by a yaw in degrees, matching Unity's convention.</summary>
        public Vec3 Rotated(float yaw)
        {
            double r = yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return new Vec3(X * c + Z * s, Y, -X * s + Z * c);
        }
    }

    /// <summary>World axis-aligned bounds.</summary>
    public struct Bounds3
    {
        public Vec3 Min, Max;
        public Bounds3(Vec3 min, Vec3 max) { Min = min; Max = max; }

        /// <summary>Horizontal distance between the two footprints; 0 when they touch or overlap.</summary>
        public static float FlatGap(Bounds3 a, Bounds3 b)
        {
            float dx = Math.Max(0, Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X));
            float dz = Math.Max(0, Math.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>A box that may be turned about the vertical axis; the unit of collision testing.</summary>
    public struct SolidBox
    {
        public Vec3 Center, Half;
        public float Yaw;
        public SolidBox(Vec3 center, Vec3 half, float yaw = 0) { Center = center; Half = half; Yaw = yaw; }

        /// <summary>Separating-axis test. Contact shallower than <paramref name="slack"/> is not an overlap.</summary>
        public static bool Overlap(SolidBox a, SolidBox b, float slack = 0.005f)
        {
            if (Math.Abs(a.Center.Y - b.Center.Y) >= a.Half.Y + b.Half.Y - slack) return false;
            var d = b.Center - a.Center;
            Vec3 ax = new Vec3(1, 0, 0).Rotated(a.Yaw), az = new Vec3(0, 0, 1).Rotated(a.Yaw);
            Vec3 bx = new Vec3(1, 0, 0).Rotated(b.Yaw), bz = new Vec3(0, 0, 1).Rotated(b.Yaw);
            return !(Separated(ax, d, a, ax, az, b, bx, bz, slack) || Separated(az, d, a, ax, az, b, bx, bz, slack)
                  || Separated(bx, d, a, ax, az, b, bx, bz, slack) || Separated(bz, d, a, ax, az, b, bx, bz, slack));
        }

        static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Z * b.Z;

        static bool Separated(Vec3 axis, Vec3 d, SolidBox a, Vec3 ax, Vec3 az, SolidBox b, Vec3 bx, Vec3 bz, float slack)
        {
            float ra = a.Half.X * Math.Abs(Dot(axis, ax)) + a.Half.Z * Math.Abs(Dot(axis, az));
            float rb = b.Half.X * Math.Abs(Dot(axis, bx)) + b.Half.Z * Math.Abs(Dot(axis, bz));
            return Math.Abs(Dot(axis, d)) >= ra + rb - slack;
        }
    }
}
