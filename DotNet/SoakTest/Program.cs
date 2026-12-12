using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;

namespace IronClash.SoakTest
{
    /// <summary>
    /// Soak test (workflow Phases 2 and 9): hundreds of random bot matches looking for crashes, invalid numbers, robots
    /// outside the arena or inside each other, stuck matches and results that do not add up. Every tenth match is also
    /// played twice (the same seed must give the same match) and sent through the network format and back.
    /// Each match is made from its seed alone, so a failure can be replayed: SoakTest 1 [seed].
    /// </summary>
    public static class Program
    {
        static readonly int MaxTicks = (int)((SimConstants.CountdownSeconds + SimConstants.MatchSeconds + SimConstants.FinalBlowSeconds + 1f) * SimConstants.TickRate);
        const float StuckSeconds = 15f;      // nobody moved or was hurt for this long
        const float StuckRadius = 0.5f;
        const float InsideSeconds = 3f;      // centres closer than half the two radii for this long

        sealed class Outcome
        {
            public uint Seed;
            public string Title;
            public readonly List<string> Problems = new List<string>();
            public int Ticks;
            public WinReason Reason;
            public float Fight;
        }

        public static int Main(string[] args)
        {
            int matches = args.Length > 0 ? int.Parse(args[0]) : 500;
            uint first = args.Length > 1 ? uint.Parse(args[1]) : (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Console.WriteLine($"Soak test: {matches} matches from seed {first}");
            var clock = Stopwatch.StartNew();
            var results = new ConcurrentBag<Outcome>();
            Parallel.For(0, matches, i => results.Add(Run(first + (uint)i, full: i % 10 == 0 || matches == 1)));

            var all = results.OrderBy(r => r.Seed).ToList();
            var bad = all.Where(r => r.Problems.Count > 0).ToList();
            foreach (var r in bad.Take(20))
            {
                Console.WriteLine($"  seed {r.Seed}: {r.Title}");
                foreach (var p in r.Problems.Take(5)) Console.WriteLine($"    {p}");
            }
            foreach (var g in all.GroupBy(r => r.Reason).OrderBy(g => g.Key))
                Console.WriteLine($"  {g.Key}: {g.Count()} ({100.0 * g.Count() / all.Count:0}%)");
            Console.WriteLine($"  {all.Sum(r => (long)r.Ticks) / SimConstants.TickRate / 3600.0:0.0} hours of play in {clock.Elapsed.TotalSeconds:0} s, average fight {all.Average(r => r.Fight):0} s");
            Console.WriteLine(bad.Count == 0 ? "PASSED" : $"FAILED: {bad.Count} of {all.Count} matches");
            return bad.Count == 0 ? 0 : 1;
        }

        static (MatchState s, BotBrain[] bots, string title) Create(uint seed)
        {
            var rnd = new Random((int)seed);
            RobotLoadout Pick()
            {
                var def = GameData.Robots[rnd.Next(GameData.Robots.Count)];
                var fits = GameData.AllAddOns().Where(def.CanMount).ToList();
                var picked = new List<AddOnDef>();
                for (int n = rnd.Next(RobotDef.AddOnSlots + 1); n > 0; n--)
                {
                    var a = GameData.AddOnById(fits[rnd.Next(fits.Count)].Id.Replace("_t0", "_t" + rnd.Next(6)));
                    if (GameData.ValidateAddOns(def, picked.Append(a).ToList()) == null) picked.Add(a);
                }
                var l = RobotLoadout.For(def, picked.ToArray());
                l.RobotLevel = l.PrimaryLevel = rnd.Next(Upgrades.MaxLevel(def.Tier) + 1);
                l.AddOnLevel = rnd.Next(6);
                l.Condition = rnd.Next(4) == 0 ? 0.25f + 0.75f * (float)rnd.NextDouble() : 1f;
                return l;
            }
            var a = Pick();
            var b = Pick();
            var arena = Arenas.All[rnd.Next(Arenas.All.Count)];
            BotDifficulty Skill() => (BotDifficulty)rnd.Next(Enum.GetValues(typeof(BotDifficulty)).Length);
            // Every fighting style of the named rivals gets played too
            BotStyle Style() => (BotStyle)rnd.Next(Enum.GetValues(typeof(BotStyle)).Length);
            var bots = new[] { new BotBrain(0, Skill(), seed * 2654435761u) { Style = Style() }, new BotBrain(1, Skill(), seed * 40503u + 7) { Style = Style() } };
            string Name(RobotLoadout l) => l.Robot.Id + "+" + string.Join("+", l.AddOns.Select(x => x.Id)) + $" L{l.RobotLevel}";
            return (Simulation.CreateMatch(arena, a, b, seed), bots, $"{Name(a)} ({bots[0].Difficulty} {bots[0].Style}) vs {Name(b)} ({bots[1].Difficulty} {bots[1].Style}), {arena.Id}");
        }

        static Outcome Run(uint seed, bool full)
        {
            var o = new Outcome { Seed = seed };
            try
            {
                var (s, bots, title) = Create(seed);
                o.Title = title;
                Play(s, bots, o, full);
                o.Reason = s.Reason;
                o.Fight = s.FightTime;
                o.Ticks = s.Tick;
                if (full)
                {
                    var (again, bots2, _) = Create(seed);
                    Play(again, bots2, new Outcome(), false);
                    if (!Bytes(again).SequenceEqual(Bytes(s))) o.Problems.Add("the same seed gave a different match");
                }
            }
            catch (Exception e) { o.Problems.Add(e.ToString()); }
            return o;
        }

        static byte[] Bytes(MatchState s)
        {
            var w = new ByteWriter();
            NetProtocol.WriteState(w, s);
            return w.ToArray();
        }

        static void Play(MatchState s, BotBrain[] bots, Outcome o, bool full)
        {
            void Problem(string what) { if (o.Problems.Count < 20) o.Problems.Add($"{s.FightTime:0.0}s {s.Phase}: {what}"); }
            var anchor = new[] { s.Robots[0].Pos, s.Robots[1].Pos };
            float still = 0f, inside = 0f, health = float.MaxValue;
            bool stuckSeen = false, insideSeen = false;
            for (int t = 0; t < MaxTicks && !s.IsOver; t++)
            {
                Simulation.Step(s, bots[0].Think(s), bots[1].Think(s));
                foreach (var r in s.Robots)
                {
                    float sum = r.Pos.X + r.Pos.Y + r.Vel.X + r.Vel.Y + r.Knock.X + r.Knock.Y + r.Heading + r.Health + r.Energy + r.DamageDealt + r.DamageTaken;
                    if (float.IsNaN(sum) || float.IsInfinity(sum)) { Problem($"robot {r.Slot} has an invalid number"); return; }
                    if (Math.Abs(r.Pos.X) > s.Arena.HalfSize + 0.01f || Math.Abs(r.Pos.Y) > s.Arena.HalfSize + 0.01f) Problem($"robot {r.Slot} outside the arena at {r.Pos.X:0.00}, {r.Pos.Y:0.00}");
                    if (r.Health < 0f || r.Health > r.MaxHealth + 0.01f) Problem($"robot {r.Slot} health {r.Health:0.0} of {r.MaxHealth:0.0}");
                    if (r.Energy < -0.01f || r.Energy > r.Stats.Energy + 0.01f) Problem($"robot {r.Slot} energy {r.Energy:0.0} of {r.Stats.Energy:0.0}");
                }
                if (s.Phase != MatchPhase.Fighting) continue;

                float total = s.Robots[0].Health + s.Robots[1].Health;
                bool moved = false;
                for (int i = 0; i < 2; i++) moved |= (s.Robots[i].Pos - anchor[i]).Length > StuckRadius;
                if (moved || total < health - 0.01f)
                {
                    still = 0f;
                    for (int i = 0; i < 2; i++) anchor[i] = s.Robots[i].Pos;
                }
                else still += SimConstants.Dt;
                health = total;
                if (still > StuckSeconds && !stuckSeen) { stuckSeen = true; Problem($"stuck: nobody moved or was hurt for {StuckSeconds:0} s"); }

                inside = (s.Robots[0].Pos - s.Robots[1].Pos).Length < 0.5f * (s.Robots[0].Radius + s.Robots[1].Radius) ? inside + SimConstants.Dt : 0f;
                if (inside > InsideSeconds && !insideSeen) { insideSeen = true; Problem("robots are inside each other"); }

                if (full && t % 250 == 0)
                {
                    var copy = Simulation.CreateMatch(s.Arena, RobotLoadout.For(s.Robots[0].Def), RobotLoadout.For(s.Robots[1].Def), 0);
                    copy.Robots[0] = s.Robots[0].Clone();
                    copy.Robots[1] = s.Robots[1].Clone();
                    var bytes = Bytes(s);
                    var reader = new ByteReader(bytes);
                    NetProtocol.ReadState(reader, copy);
                    if (!reader.Ok || !Bytes(copy).SequenceEqual(bytes)) Problem("the state does not survive the network format");
                }
            }

            if (!s.IsOver) { Problem("did not finish"); return; }
            switch (s.Reason)
            {
                case WinReason.Destroyed:
                    if (s.Winner < 0) Problem("destroyed without a winner");
                    else if (s.Robots[1 - s.Winner].Health > 0f) Problem("the loser was not destroyed");
                    break;
                case WinReason.Timeout:
                    if (s.Winner < 0) Problem("won on points without a winner");
                    break;
                case WinReason.Draw:
                    if (s.Winner >= 0) Problem("a draw with a winner");
                    break;
                default:
                    Problem($"ended by {s.Reason}");
                    break;
            }
        }
    }
}
