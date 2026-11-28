using System;

namespace IronClash.Core.Numerics
{
    /// <summary>
    /// 2D vector on the arena floor plane. X = right, Y = forward (maps to Unity X/Z).
    /// </summary>
    [Serializable]
    public struct Vec2 : IEquatable<Vec2>
    {
        public float X;
        public float Y;

        public Vec2(float x, float y) { X = x; Y = y; }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);
        public static readonly Vec2 Up = new Vec2(0f, 1f);

        public float Length => MathF.Sqrt(X * X + Y * Y);
        public float LengthSq => X * X + Y * Y;

        public Vec2 Normalized
        {
            get
            {
                float len = Length;
                return len > 1e-6f ? new Vec2(X / len, Y / len) : Zero;
            }
        }

        /// <summary>Unit vector for a heading in radians (0 = +Y, clockwise positive).</summary>
        public static Vec2 FromHeading(float radians) => new Vec2(MathF.Sin(radians), MathF.Cos(radians));

        /// <summary>Heading in radians (0 = +Y, clockwise positive).</summary>
        public float ToHeading() => MathF.Atan2(X, Y);

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

        public Vec2 ClampLength(float max)
        {
            float len = Length;
            return len > max && len > 1e-6f ? this * (max / len) : this;
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Y * s);
        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.X * s, a.Y * s);
        public static Vec2 operator /(Vec2 a, float s) => new Vec2(a.X / s, a.Y / s);

        public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is Vec2 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X:0.###}, {Y:0.###})";
    }

    public static class FMath
    {
        public const float Pi = MathF.PI;
        public const float TwoPi = MathF.PI * 2f;
        public const float Deg2Rad = MathF.PI / 180f;
        public const float Rad2Deg = 180f / MathF.PI;

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (MathF.Abs(target - current) <= maxDelta) return target;
            return current + MathF.Sign(target - current) * maxDelta;
        }

        /// <summary>Wraps an angle to the range (-PI, PI].</summary>
        public static float WrapAngle(float radians)
        {
            // Constant time, no loop: a huge or corrupt value can never hang the simulation.
            if (float.IsNaN(radians) || float.IsInfinity(radians)) return 0f;
            if (radians > Pi || radians <= -Pi)
            {
                radians = (float)System.Math.IEEERemainder(radians, TwoPi);
                if (radians <= -Pi) radians += TwoPi;
                else if (radians > Pi) radians -= TwoPi;
            }
            return radians;
        }

        /// <summary>Rotates current toward target by at most maxDelta radians.</summary>
        public static float RotateTowards(float current, float target, float maxDelta)
        {
            float delta = WrapAngle(target - current);
            if (MathF.Abs(delta) <= maxDelta) return WrapAngle(target);
            return WrapAngle(current + MathF.Sign(delta) * maxDelta);
        }
    }

    /// <summary>
    /// Small deterministic PRNG (xorshift32). Stored inside the match state so that a
    /// cloned state replays identically during client prediction.
    /// </summary>
    [Serializable]
    public struct DetRandom
    {
        public uint State;

        public DetRandom(uint seed) { State = seed == 0 ? 0x9E3779B9u : seed; }

        public uint NextUInt()
        {
            uint x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        public int Range(int minInclusive, int maxExclusive) =>
            minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
    }
}
