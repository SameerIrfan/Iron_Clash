using System;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>One of a robot's footprint boxes placed in the arena: centre, its right and forward axes, half sizes.</summary>
    public readonly struct Obb
    {
        public readonly Vec2 C, U, F;
        public readonly float Ex, Ey;

        public Obb(Vec2 c, Vec2 u, Vec2 f, float ex, float ey) { C = c; U = u; F = f; Ex = ex; Ey = ey; }

        public static Obb Of(Pose p, HullBox b)
        {
            var f = Vec2.FromHeading(p.Heading);
            var u = new Vec2(f.Y, -f.X);
            return new Obb(p.Pos + f * ((b.Back + b.Front) * 0.5f), u, f, b.HalfWidth, (b.Front - b.Back) * 0.5f);
        }

        /// <summary>How far the box reaches from its centre along a unit direction.</summary>
        public float Extent(Vec2 n) => Ex * MathF.Abs(Vec2.Dot(U, n)) + Ey * MathF.Abs(Vec2.Dot(F, n));

        public bool Contains(Vec2 p)
        {
            var d = p - C;
            return MathF.Abs(Vec2.Dot(d, U)) <= Ex && MathF.Abs(Vec2.Dot(d, F)) <= Ey;
        }

        public Vec2 Closest(Vec2 p)
        {
            var d = p - C;
            return C + U * FMath.Clamp(Vec2.Dot(d, U), -Ex, Ex) + F * FMath.Clamp(Vec2.Dot(d, F), -Ey, Ey);
        }

        public Vec2 Corner(int i) => C + U * ((i & 1) == 0 ? -Ex : Ex) + F * ((i & 2) == 0 ? -Ey : Ey);

        /// <summary>Distance along a ray (unit direction) to where it enters the box, or infinity if it misses.</summary>
        public float Ray(Vec2 from, Vec2 dir)
        {
            var d = from - C;
            float t0 = 0f, t1 = float.PositiveInfinity;
            if (!Slab(Vec2.Dot(d, U), Vec2.Dot(dir, U), Ex, ref t0, ref t1)) return float.PositiveInfinity;
            if (!Slab(Vec2.Dot(d, F), Vec2.Dot(dir, F), Ey, ref t0, ref t1)) return float.PositiveInfinity;
            return t0;
        }

        static bool Slab(float start, float speed, float half, ref float t0, ref float t1)
        {
            if (MathF.Abs(speed) < 1e-6f) return MathF.Abs(start) <= half;
            float a = (-half - start) / speed, b = (half - start) / speed;
            if (a > b) (a, b) = (b, a);
            t0 = MathF.Max(t0, a);
            t1 = MathF.Min(t1, b);
            return t0 <= t1;
        }

        /// <summary>
        /// Separating-axis test. When the boxes overlap, returns true with the push direction from this box towards
        /// <paramref name="o"/> and how deep they overlap along it.
        /// </summary>
        public bool Overlaps(in Obb o, out Vec2 normal, out float depth)
        {
            normal = Vec2.Zero;
            depth = float.PositiveInfinity;
            var d = o.C - C;
            return Axis(o, U, d, ref normal, ref depth) && Axis(o, F, d, ref normal, ref depth)
                && Axis(o, o.U, d, ref normal, ref depth) && Axis(o, o.F, d, ref normal, ref depth);
        }

        bool Axis(in Obb o, Vec2 n, Vec2 d, ref Vec2 normal, ref float depth)
        {
            float dist = Vec2.Dot(d, n);
            float overlap = Extent(n) + o.Extent(n) - MathF.Abs(dist);
            if (overlap <= 0f) return false;
            if (overlap < depth)
            {
                depth = overlap;
                normal = dist >= 0f ? n : -n;
            }
            return true;
        }
    }

    /// <summary>
    /// Robots' footprints for collisions and weapon reach, measured from their models: a box for the body and, on robots
    /// whose weapon sits low at the front (claws, wedges, lance, saw, forks), a second box for that weapon. Robots stop
    /// where their models meet, and a weapon hits only what its strike actually reaches.
    /// </summary>
    public static class Hull
    {
        public static int Count(RobotDef d) => d.Nose.HalfWidth > 0f ? 2 : 1;

        public static Obb Box(RobotDef d, Pose p, int i) => Obb.Of(p, i == 0 ? d.Body : d.Nose);

        public static Obb Box(RobotSim r, int i) => Box(r.Def, Pose.Of(r), i);

        /// <summary>How far the robot's footprint reaches from its centre in a direction (unit vector).</summary>
        public static float Support(RobotSim r, Vec2 dir)
        {
            float best = 0f;
            for (int i = 0; i < Count(r.Def); i++)
            {
                var b = Box(r, i);
                best = MathF.Max(best, Vec2.Dot(b.C - r.Pos, dir) + b.Extent(dir));
            }
            return best;
        }

        /// <summary>The clear space between two robots' footprints (0 when touching), measured along the line between them.</summary>
        public static float Gap(RobotSim a, RobotSim b)
        {
            var d = b.Pos - a.Pos;
            float dist = d.Length;
            if (dist < 1e-4f) return 0f;
            var n = d / dist;
            return MathF.Max(0f, dist - Support(a, n) - Support(b, -n));
        }

        /// <summary>
        /// Whether any of the target's footprint lies inside the weapon's strike: within <paramref name="reach"/> of the
        /// attacker's centre and within the weapon's arc either side of its heading.
        /// </summary>
        public static bool InSector(Vec2 origin, float heading, float reach, float halfArc, RobotDef target, Pose at)
        {
            for (int i = 0; i < Count(target); i++)
                if (InSector(origin, heading, reach, halfArc, Box(target, at, i))) return true;
            return false;
        }

        static bool Within(Vec2 origin, float heading, float reach, float halfArc, Vec2 p)
        {
            var d = p - origin;
            float len = d.Length;
            if (len > reach) return false;
            return len < 1e-4f || MathF.Abs(FMath.WrapAngle(d.ToHeading() - heading)) <= halfArc;
        }

        static bool InSector(Vec2 origin, float heading, float reach, float halfArc, in Obb b)
        {
            if (b.Contains(origin)) return true;
            if (Within(origin, heading, reach, halfArc, b.Closest(origin))) return true;
            for (int i = 0; i < 4; i++)
                if (Within(origin, heading, reach, halfArc, b.Corner(i))) return true;
            // The edges of the strike (its centre line and both sides) running into the box, and points along its far edge
            if (b.Ray(origin, Vec2.FromHeading(heading)) <= reach) return true;
            if (halfArc >= FMath.Pi) return false; // all round: the closest point already decided it
            if (b.Ray(origin, Vec2.FromHeading(heading - halfArc)) <= reach) return true;
            if (b.Ray(origin, Vec2.FromHeading(heading + halfArc)) <= reach) return true;
            for (int k = 1; k < 8; k++)
                if (b.Contains(origin + Vec2.FromHeading(heading - halfArc + 2f * halfArc * k / 8f) * reach)) return true;
            return false;
        }
    }
}
