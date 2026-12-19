using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of Meltdown: the floor's tiles, when they melt and how hot the melt is.</summary>
    [Serializable]
    public sealed class MeltRules
    {
        /// <summary>The floor is <see cref="Grid"/> by <see cref="Grid"/> tiles.</summary>
        public int Grid = 8;
        /// <summary>The first tiles melt this far into the fight, then <see cref="PerWave"/> more every <see cref="WaveSeconds"/>.</summary>
        public float FirstMelt = 15f, WaveSeconds = 9f;
        public int PerWave = 5;
        /// <summary>A tile glows this long before it melts.</summary>
        public float Warning = 3f;
        /// <summary>A robot on molten floor loses this share of its full health a second (armour does not help).</summary>
        public float HeatShare = 0.12f;
        /// <summary>The middle <see cref="SafeCore"/> by <see cref="SafeCore"/> tiles never melt.</summary>
        public int SafeCore = 2;
        /// <summary>The fight time each tile melts (row by row from the -X, -Y corner; <see cref="float.MaxValue"/>: never).
        /// Set once when the fight is made, from its seed, so it replays exactly.</summary>
        public float[] MeltAt;

        public MeltRules Clone()
        {
            var c = (MeltRules)MemberwiseClone();
            c.MeltAt = (float[])MeltAt?.Clone();
            return c;
        }
    }

    /// <summary>
    /// Meltdown (README.md, Appendix A 6k): six robots start together in the Foundry and fight, every one for itself, on a
    /// floor of tiles that melt a few at a time, mostly from the walls in but never quite in order. A tile glows for
    /// <see cref="MeltRules.Warning"/> seconds, then turns to molten metal that burns any robot on it; only the middle
    /// never melts. Destroyed robots are out (a robot shoved onto the melt and burned out is the shover's knockout); the
    /// last one standing wins. At time-up the robots still in are placed by health left. Built on the rumble's rules (a
    /// meltdown's <see cref="MatchState.Rumble"/> carries the <see cref="RumbleRules.Melt"/> rules, with no drop-ins and no
    /// pits) and part of the shared simulation, so it replays exactly.
    /// </summary>
    public static class Meltdown
    {
        public const int Robots = 6;
        /// <summary>How long a meltdown lasts.</summary>
        public static float FightSeconds { get; internal set; } = 150f;

        /// <summary>The Foundry: a bare casting floor, with the Furnace Pit's look, and nothing on it but what melts.</summary>
        public static readonly ArenaDef Foundry = new ArenaDef { Id = "foundry_floor", Name = "The Foundry", HalfSize = 12f };

        /// <summary>A meltdown between <paramref name="entrants"/> (2 to 8; the game uses six), round the middle facing in.</summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> entrants, uint seed, MeltRules melt = null)
        {
            if (entrants == null || entrants.Count < 2 || entrants.Count > Rumble.MaxRobots)
                throw new ArgumentException($"A meltdown takes 2 to {Rumble.MaxRobots} robots");
            melt = (melt ?? new MeltRules()).Clone();
            var rng = new DetRandom(seed);
            melt.MeltAt = Schedule(melt, new DetRandom(seed ^ 0x6D656C74u));
            var rules = new RumbleRules
            {
                Melt = melt,
                PitsFrom = float.MaxValue, // no pits: the floor melts instead
                ArrivalRepair = 0f,
                RestRepair = 0f,
                KnockoutRepair = 0.25f,
            };
            var s = new MatchState
            {
                Arena = arena,
                Phase = MatchPhase.Countdown,
                PhaseTimer = SimConstants.CountdownSeconds,
                Rng = rng,
                Rumble = rules,
                FightSeconds = FightSeconds,
                Robots = new RobotSim[entrants.Count],
            };
            float d = arena.HalfSize * 0.6f;
            for (int i = 0; i < entrants.Count; i++)
            {
                // Evenly round a circle, the player nearest the camera
                float a = -FMath.Pi * 0.5f + 2f * FMath.Pi * i / entrants.Count;
                var at = new Vec2(MathF.Cos(a) * d, MathF.Sin(a) * d);
                var r = Simulation.CreateRobot(i, entrants[i], at, (-at).ToHeading());
                r.TouchCredit = true; // shoved onto the melt and burned out: the shover's knockout
                s.Robots[i] = r;
            }
            return s;
        }

        /// <summary>When each tile melts: in waves of <see cref="MeltRules.PerWave"/>, the outer rings first, the order
        /// within (and a little across) rings at random.</summary>
        static float[] Schedule(MeltRules m, DetRandom rng)
        {
            int n = m.Grid;
            var at = new float[n * n];
            var order = new List<(float key, int tile)>();
            int core = (n - m.SafeCore) / 2;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int ring = Math.Min(Math.Min(i, j), Math.Min(n - 1 - i, n - 1 - j));
                    if (ring >= core) { at[j * n + i] = float.MaxValue; continue; }
                    order.Add((ring + rng.NextFloat() * 1.4f, j * n + i));
                }
            order.Sort((a, b) => a.key != b.key ? a.key.CompareTo(b.key) : a.tile.CompareTo(b.tile));
            for (int k = 0; k < order.Count; k++) at[order[k].tile] = m.FirstMelt + (k / m.PerWave) * m.WaveSeconds;
            return at;
        }

        /// <summary>The tile under a point (clamped to the floor).</summary>
        public static int TileAt(MatchState s, Vec2 pos)
        {
            var m = s.Rumble.Melt;
            float size = 2f * s.Arena.HalfSize / m.Grid;
            int i = Math.Clamp((int)MathF.Floor((pos.X + s.Arena.HalfSize) / size), 0, m.Grid - 1);
            int j = Math.Clamp((int)MathF.Floor((pos.Y + s.Arena.HalfSize) / size), 0, m.Grid - 1);
            return j * m.Grid + i;
        }

        /// <summary>The middle of a tile.</summary>
        public static Vec2 TileCentre(MatchState s, int tile)
        {
            var m = s.Rumble.Melt;
            float size = 2f * s.Arena.HalfSize / m.Grid;
            return new Vec2(-s.Arena.HalfSize + (tile % m.Grid + 0.5f) * size, -s.Arena.HalfSize + (tile / m.Grid + 0.5f) * size);
        }

        /// <summary>True when the floor at a point is molten at a fight time.</summary>
        public static bool Molten(MatchState s, Vec2 pos, float fightTime) => fightTime >= s.Rumble.Melt.MeltAt[TileAt(s, pos)];

        public static bool Molten(MatchState s, Vec2 pos) => Molten(s, pos, s.FightTime);

        /// <summary>True when a tile is glowing: it melts within the warning time.</summary>
        public static bool Glowing(MatchState s, int tile)
        {
            float at = s.Rumble.Melt.MeltAt[tile];
            return s.FightTime < at && s.FightTime >= at - s.Rumble.Melt.Warning;
        }

        /// <summary>Tiles molten now.</summary>
        public static int MoltenCount(MatchState s)
        {
            int n = 0;
            foreach (float at in s.Rumble.Melt.MeltAt) if (s.FightTime >= at) n++;
            return n;
        }

        /// <summary>When the next tiles start to glow (fight time), or <see cref="float.MaxValue"/> when nothing else will melt.</summary>
        public static float NextGlow(MatchState s)
        {
            float next = float.MaxValue;
            foreach (float at in s.Rumble.Melt.MeltAt)
            {
                float glow = at - s.Rumble.Melt.Warning;
                if (glow > s.FightTime && glow < next) next = glow;
            }
            return next;
        }

        /// <summary>The middle of the nearest tile that will still be solid <paramref name="seconds"/> from now (the safe core at worst).</summary>
        public static Vec2 SafeSpot(MatchState s, Vec2 pos, float seconds)
        {
            var m = s.Rumble.Melt;
            float t = s.FightTime + seconds;
            Vec2 best = Vec2.Zero;
            float bestDist = float.MaxValue;
            for (int k = 0; k < m.MeltAt.Length; k++)
            {
                if (m.MeltAt[k] <= t) continue;
                var c = TileCentre(s, k);
                float d = Vec2.Distance(c, pos);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            return best;
        }

        /// <summary>The share of a robot's full health the melt takes in one tick, or 0 off the melt (called by the simulation).</summary>
        internal static float Heat(MatchState s, RobotSim r) =>
            Molten(s, r.Pos) ? r.MaxHealth * s.Rumble.Melt.HeatShare * SimConstants.Dt : 0f;

        // ---------------------------------------------------------------- rewards

        /// <summary>Coins by place (first, second, third, the rest) and for each knockout (at most <see cref="MaxPaidKnockouts"/>).</summary>
        public static long FirstCoins { get; internal set; } = 65;
        public static long SecondCoins { get; internal set; } = 42;
        public static long ThirdCoins { get; internal set; } = 28;
        public static long OtherCoins { get; internal set; } = 15;
        public static long KnockoutCoins { get; internal set; } = 8;
        public const int MaxPaidKnockouts = 5;

        /// <summary>What a meltdown pays: like a rumble it is played at full health and leaves no lasting damage, so it pays
        /// less than a Quick Match win against a bot. Nothing for leaving early.</summary>
        public static long Coins(int place, int knockouts)
        {
            if (place <= 0) return 0;
            long coins = place == 1 ? FirstCoins : place == 2 ? SecondCoins : place == 3 ? ThirdCoins : OtherCoins;
            return coins + KnockoutCoins * Math.Min(MaxPaidKnockouts, Math.Max(0, knockouts));
        }
    }
}
