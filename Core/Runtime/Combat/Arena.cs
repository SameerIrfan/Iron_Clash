using System;
using System.Collections.Generic;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    public enum HazardType { EdgeSpikes, FloorBlades, FlameVent, ElectricZone }

    public enum HazardShape { EdgeBand, Rect, Circle }

    public enum HazardPhase { Idle, Warning, Active }

    /// <summary>
    /// An arena hazard on a fixed cycle (GDD 8.1, 8.2). Its phase is a pure function of fight time,
    /// so client and server always agree on it without sending it over the network.
    /// </summary>
    [Serializable]
    public sealed class HazardDef
    {
        public string Id;
        public HazardType Type;
        public HazardShape Shape;
        public Vec2 Center;
        /// <summary>Rect: half extents. EdgeBand: X = band width.</summary>
        public Vec2 HalfExtents;
        public float Radius;
        public float DamagePerSecond;
        /// <summary>Push strength while active, m/s per second.</summary>
        public float Push;
        public float IdleSeconds;
        /// <summary>Warning before activation. Always at least 1 s so hazards are predictable (GDD 8.2).</summary>
        public float WarningSeconds = 1f;
        public float ActiveSeconds;
        public float OffsetSeconds;

        public float Period => IdleSeconds + WarningSeconds + ActiveSeconds;

        public HazardPhase PhaseAt(float fightTime)
        {
            if (fightTime < 0f) return HazardPhase.Idle;
            float t = (fightTime + OffsetSeconds) % Period;
            if (t < IdleSeconds) return HazardPhase.Idle;
            if (t < IdleSeconds + WarningSeconds) return HazardPhase.Warning;
            return HazardPhase.Active;
        }

        /// <summary>Seconds until the next activation starts (0 while active).</summary>
        public float SecondsUntilActive(float fightTime)
        {
            float t = (MathF.Max(0f, fightTime) + OffsetSeconds) % Period;
            float start = IdleSeconds + WarningSeconds;
            return t >= start ? 0f : start - t;
        }

        /// <summary>True when a robot of the given radius at pos is inside the hazard.</summary>
        public bool Contains(Vec2 pos, float robotRadius, float arenaHalfSize)
        {
            float r = robotRadius * 0.5f; // robot must be meaningfully inside, not grazing
            switch (Shape)
            {
                case HazardShape.EdgeBand:
                    float edge = MathF.Max(MathF.Abs(pos.X), MathF.Abs(pos.Y)) + r;
                    return edge > arenaHalfSize - HalfExtents.X;
                case HazardShape.Rect:
                    return MathF.Abs(pos.X - Center.X) < HalfExtents.X + r && MathF.Abs(pos.Y - Center.Y) < HalfExtents.Y + r;
                case HazardShape.Circle:
                    return Vec2.Distance(pos, Center) < Radius + r;
                default:
                    return false;
            }
        }
    }

    [Serializable]
    public sealed class ArenaDef
    {
        public string Id;
        public string Name;
        /// <summary>The floor is a square from -HalfSize to +HalfSize on both axes.</summary>
        public float HalfSize = 10f;
        public List<HazardDef> Hazards = new List<HazardDef>();
    }

    public static class Arenas
    {
        static HazardDef EdgeSpikes(float offset) => new HazardDef
        {
            Id = "edge_spikes", Type = HazardType.EdgeSpikes, Shape = HazardShape.EdgeBand, HalfExtents = new Vec2(1.2f, 0f),
            DamagePerSecond = 120f, Push = 18f, IdleSeconds = 4f, WarningSeconds = 1f, ActiveSeconds = 1.5f, OffsetSeconds = offset
        };

        /// <summary>Scrap Yard: basic arena. Edge spikes plus two floor-blade strips.</summary>
        public static readonly ArenaDef ScrapYard = new ArenaDef
        {
            Id = "scrap_yard", Name = "Scrap Yard", HalfSize = 10f,
            Hazards =
            {
                EdgeSpikes(0f),
                new HazardDef
                {
                    Id = "blades_west", Type = HazardType.FloorBlades, Shape = HazardShape.Rect,
                    Center = new Vec2(-4.5f, 0f), HalfExtents = new Vec2(0.75f, 2.5f),
                    DamagePerSecond = 160f, Push = 4f, IdleSeconds = 5f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 2f
                },
                new HazardDef
                {
                    Id = "blades_east", Type = HazardType.FloorBlades, Shape = HazardShape.Rect,
                    Center = new Vec2(4.5f, 0f), HalfExtents = new Vec2(0.75f, 2.5f),
                    DamagePerSecond = 160f, Push = 4f, IdleSeconds = 5f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 6f
                },
            }
        };

        /// <summary>Furnace Pit: edge spikes plus four flame vents firing in sequence.</summary>
        public static readonly ArenaDef FurnacePit = new ArenaDef
        {
            Id = "furnace_pit", Name = "Furnace Pit", HalfSize = 10f,
            Hazards =
            {
                EdgeSpikes(3f),
                Vent("vent_nw", -4.5f,  4.5f, 0f),
                Vent("vent_ne",  4.5f,  4.5f, 2f),
                Vent("vent_se",  4.5f, -4.5f, 4f),
                Vent("vent_sw", -4.5f, -4.5f, 6f),
            }
        };

        static HazardDef Vent(string id, float x, float y, float offset) => new HazardDef
        {
            Id = id, Type = HazardType.FlameVent, Shape = HazardShape.Circle, Center = new Vec2(x, y), Radius = 1.6f,
            DamagePerSecond = 140f, Push = 0f, IdleSeconds = 5f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = offset
        };

        public static readonly IReadOnlyList<ArenaDef> All = new[] { ScrapYard, FurnacePit };

        public static ArenaDef ById(string id)
        {
            foreach (var a in All) if (a.Id == id) return a;
            throw new KeyNotFoundException($"Unknown arena '{id}'");
        }
    }
}
