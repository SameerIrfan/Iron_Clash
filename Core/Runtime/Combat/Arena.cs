using System;
using System.Collections.Generic;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The order is the wire order: add at the end.</summary>
    public enum HazardType { EdgeSpikes, FloorBlades, FlameVent, ElectricZone, Hammer, Pit }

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

        /// <summary>True when a robot of the given radius at pos is inside the hazard, in the given arena (square or octagon).</summary>
        public bool Contains(Vec2 pos, float robotRadius, ArenaDef arena)
        {
            if (Shape != HazardShape.EdgeBand) return Contains(pos, robotRadius, arena.HalfSize);
            return arena.EdgeDistance(pos) + robotRadius * 0.5f > arena.HalfSize - HalfExtents.X;
        }

        /// <summary>True when a robot of the given radius at pos is inside the hazard, in a square arena.</summary>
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
        /// <summary>
        /// An octagon instead (the owner's Scrap Yard and Furnace Pit): the square with its corners cut off by four more walls,
        /// each HalfSize from the centre too. Edge bands run along all eight walls.
        /// </summary>
        public bool Octagon;

        public const float Diagonal = 0.70710678f;

        /// <summary>How far a point is towards the nearest wall, measured from the centre (HalfSize at a wall).</summary>
        public float EdgeDistance(Vec2 p)
        {
            float ax = MathF.Abs(p.X), ay = MathF.Abs(p.Y), d = MathF.Max(ax, ay);
            return Octagon ? MathF.Max(d, (ax + ay) * Diagonal) : d;
        }
        public List<HazardDef> Hazards = new List<HazardDef>();

        /// <summary>
        /// Where a duel's first robot starts, on the red pad painted on the floor; the second starts straight across, on the
        /// blue one. Without pads (unset): six tenths of the way to the south wall.
        /// </summary>
        public Vec2? Pad;

        public Vec2 StartOf(int slot)
        {
            var p = Pad ?? Post;
            return slot == 0 ? p : -p;
        }

        /// <summary>
        /// Where the player starts in training and trials, with the dummy straight across: clear of the walls all round, and
        /// where the dodge courses are laid out for.
        /// </summary>
        public Vec2 Post => new Vec2(0f, -HalfSize * 0.6f);
    }

    public static class Arenas
    {
        static HazardDef EdgeSpikes(float offset) => new HazardDef
        {
            Id = "edge_spikes", Type = HazardType.EdgeSpikes, Shape = HazardShape.EdgeBand, HalfExtents = new Vec2(1.2f, 0f),
            DamagePerSecond = 120f, Push = 18f, IdleSeconds = 4f, WarningSeconds = 1f, ActiveSeconds = 1.5f, OffsetSeconds = offset
        };

        /// <summary>The middle of the red pad on the west side of the owner's two octagons (the blue one is on the east side).</summary>
        static readonly Vec2 SidePad = new Vec2(-7.28f, 0f);

        /// <summary>Scrap Yard: basic arena. Edge spikes plus two floor-blade strips.</summary>
        public static readonly ArenaDef ScrapYard = new ArenaDef
        {
            Id = "scrap_yard", Name = "Scrap Yard", HalfSize = 10f, Octagon = true, Pad = SidePad,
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
            Id = "furnace_pit", Name = "Furnace Pit", HalfSize = 10f, Octagon = true, Pad = SidePad,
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

        /// <summary>
        /// Substation (Appendix A, 5): edge spikes; four floor grids in the corners that power up in diagonal pairs
        /// (north-east with south-west, then north-west with south-east); and the coil, a round plate in the middle that
        /// discharges now and then. A live grid or coil hurts, throws robots off it and jolts them still for a moment
        /// (once a discharge: never a stun-lock).
        /// </summary>
        public static readonly ArenaDef Substation = new ArenaDef
        {
            Id = "substation", Name = "Substation", HalfSize = 10f,
            Hazards =
            {
                EdgeSpikes(1.5f),
                Grid("grid_ne",  5f,  5f, 0f),
                Grid("grid_sw", -5f, -5f, 0f),
                Grid("grid_nw", -5f,  5f, 4f),
                Grid("grid_se",  5f, -5f, 4f),
                new HazardDef
                {
                    Id = "coil", Type = HazardType.ElectricZone, Shape = HazardShape.Circle, Center = new Vec2(0f, 0f), Radius = 1.5f,
                    DamagePerSecond = 110f, Push = 14f, IdleSeconds = 9f, WarningSeconds = 1.5f, ActiveSeconds = 1f, OffsetSeconds = 2f
                },
            }
        };

        static HazardDef Grid(string id, float x, float y, float offset) => new HazardDef
        {
            Id = id, Type = HazardType.ElectricZone, Shape = HazardShape.Rect, Center = new Vec2(x, y), HalfExtents = new Vec2(1.6f, 1.6f),
            DamagePerSecond = 100f, Push = 8f, IdleSeconds = 5.5f, WarningSeconds = 1.2f, ActiveSeconds = 1.3f, OffsetSeconds = offset
        };

        /// <summary>The jolt a live electric hazard gives, once a discharge (stun seconds).</summary>
        public const float ElectricJolt = 0.6f;

        /// <summary>The Cage's pit opens this long into the fight (after a warning of <see cref="PitWarning"/>) and stays open.</summary>
        public const float PitOpensAt = 45f, PitWarning = 3f;
        /// <summary>The pit is square, as the owner's hatch is: this far from its middle to each side. A robot whose middle is over the hole falls in.</summary>
        public const float PitHalf = 2.2f;
        /// <summary>The daze a hammer blow gives, once a slam (stun seconds).</summary>
        public const float HammerJolt = 0.5f;

        /// <summary>
        /// Championship Cage (Appendix A, 5): no spikes, just the cage. Two hammers on gantries over the east and west plates
        /// slam down in turn; and the pit in the middle opens <see cref="PitOpensAt"/> seconds in, after a warning, and stays
        /// open. A robot driven or knocked into the pit is out at once: the robot still on the floor wins, with no Final Blow.
        /// </summary>
        public static readonly ArenaDef Cage = new ArenaDef
        {
            Id = "cage", Name = "Championship Cage", HalfSize = 10f, Pad = new Vec2(0f, -8f),
            Hazards =
            {
                Hammer("hammer_west", -6f, 0f, 0f),
                Hammer("hammer_east",  6f, 0f, 3.4f),
                new HazardDef
                {
                    Id = "pit", Type = HazardType.Pit, Shape = HazardShape.Rect, Center = new Vec2(0f, 0f), HalfExtents = new Vec2(PitHalf, PitHalf),
                    DamagePerSecond = 0f, Push = 0f, IdleSeconds = PitOpensAt - PitWarning, WarningSeconds = PitWarning,
                    ActiveSeconds = 1e6f, // open for the rest of the fight
                },
            }
        };

        static HazardDef Hammer(string id, float x, float y, float offset) => new HazardDef
        {
            Id = id, Type = HazardType.Hammer, Shape = HazardShape.Circle, Center = new Vec2(x, y), Radius = 1.5f,
            DamagePerSecond = 220f, Push = 16f, IdleSeconds = 5.3f, WarningSeconds = 1.2f, ActiveSeconds = 0.35f, OffsetSeconds = offset
        };

        /// <summary>True when <paramref name="pos"/> (a robot's middle) is over an open pit's hole.</summary>
        public static bool OverOpenPit(ArenaDef arena, float fightTime, Vec2 pos)
        {
            foreach (var h in arena.Hazards)
                if (h.Type == HazardType.Pit && h.PhaseAt(fightTime) == HazardPhase.Active && h.Contains(pos, 0f, arena))
                    return true;
            return false;
        }

        /// <summary>The order is the wire order (an arena crosses the wire as its index): add at the end.</summary>
        public static readonly IReadOnlyList<ArenaDef> All = new[] { ScrapYard, FurnacePit, Substation, Cage };

        public static ArenaDef ById(string id)
        {
            foreach (var a in All) if (a.Id == id) return a;
            throw new KeyNotFoundException($"Unknown arena '{id}'");
        }
    }
}
