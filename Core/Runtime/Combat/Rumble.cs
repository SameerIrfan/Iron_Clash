using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of a rumble: when robots drop in and when the floor's edge falls away.</summary>
    [Serializable]
    public sealed class RumbleRules
    {
        /// <summary>Seconds between drop-ins: two robots start, then one more each interval.</summary>
        public float EntryInterval = 9f;
        /// <summary>The two that open the rumble fight longest, so they start with this much more health (a share of their own).</summary>
        public float OpenerBonus = 0.15f;
        /// <summary>When one robot or none is left in the arena, the next drops in this soon.</summary>
        public float CatchUpSeconds = 3f;
        /// <summary>The drop-in spot is chosen (and shown) this long before the robot lands.</summary>
        public float SpawnNotice = 3f;
        /// <summary>Fight time the pits start to open; never sooner than <see cref="PitsAfterLastEntry"/> after the last drop-in.</summary>
        public float PitsFrom = 80f;
        public float PitsAfterLastEntry = 15f;
        /// <summary>Seconds of warning before the floor first gives way.</summary>
        public float PitWarning = 3f;
        /// <summary>The pits grow from nothing to <see cref="PitMaxWidth"/> metres in from every wall over this many seconds.</summary>
        public float PitGrowSeconds = 45f;
        public float PitMaxWidth = 6.8f; // the Scrapheap's vents and blades stay on solid floor (8.5 ended rumbles no more often)
        /// <summary>How wide the pits are the moment they open (0: they grow from nothing; Push Out starts with a drop).</summary>
        public float PitStart;
        /// <summary>A robot hurt by another this recently, then knocked out, is that robot's knockout.</summary>
        public float CreditSeconds = 6f;
        /// <summary>Salvage: a knockout gives back this share of the scorer's full health (the robots that started early
        /// have been fighting longest; without it the late arrivals win far more than their share).</summary>
        public float KnockoutRepair = 0.5f;
        /// <summary>A breather: a robot left unhurt this many seconds patches itself up by <see cref="RestRepair"/> of its
        /// full health a second, never past <see cref="RestRepairCap"/>. It stops when the pits open: from then on it is a
        /// fight to the finish.</summary>
        public float RestDelay = 3f, RestRepair = 0.015f, RestRepairCap = 0.8f;
        /// <summary>Pit crew: each time a robot drops in, every robot already fighting gets back this share of its full health.</summary>
        public float ArrivalRepair = 0.3f;
        /// <summary>King of the Hill (<see cref="Combat.Hill"/>): its ring and points. Null for a Scrap Rumble.</summary>
        public HillRules Hill;
        /// <summary>Push Out (<see cref="Combat.PushOut"/>): its ring-outs and shrinking platform. Null otherwise.</summary>
        public PushRules Push;
        /// <summary>Meltdown (<see cref="Combat.Meltdown"/>): the floor's tiles and when they melt. Null otherwise.</summary>
        public MeltRules Melt;
        /// <summary>Boss Brawl (<see cref="Combat.BossBrawl"/>): the Titan and its slam. Null otherwise.</summary>
        public BossRules Boss;
        /// <summary>Team Brawl (<see cref="Combat.TeamBrawl"/>): two teams, and how a down robot is rescued. Null otherwise.</summary>
        public TeamRules Team;

        public RumbleRules Clone()
        {
            var c = (RumbleRules)MemberwiseClone();
            c.Hill = Hill?.Clone();
            c.Push = Push?.Clone();
            c.Melt = Melt?.Clone();
            c.Boss = Boss?.Clone();
            c.Team = Team?.Clone();
            return c;
        }
    }

    /// <summary>
    /// Scrap Rumble (README.md, section 9): up to eight robots, every one for itself. Two start; another drops in every
    /// <see cref="RumbleRules.EntryInterval"/> seconds. A robot destroyed, or pushed into the pits that open round the edge
    /// late in the fight, is out; the last one left wins, and strikes the Final Blow if it destroyed the last. When time runs
    /// out the robots still in are placed by health left. Everything here is part of the shared simulation, so it replays
    /// exactly and a server could referee it.
    /// </summary>
    public static class Rumble
    {
        public const int MinRobots = 3, MaxRobots = 8;
        /// <summary>How long a rumble lasts.</summary>
        public static float FightSeconds { get; internal set; } = 210f;

        /// <summary>
        /// The Scrapheap: a bigger yard for a crowd of robots, with the yard's look. Floor blades either side and flame vents
        /// in two corners (clear of where the first two robots start); no edge spikes, because the edge becomes a pit.
        /// </summary>
        public static readonly ArenaDef Scrapheap = new ArenaDef
        {
            Id = "scrapheap", Name = "The Scrapheap", HalfSize = 14f,
            Hazards =
            {
                new HazardDef
                {
                    Id = "blades_west", Type = HazardType.FloorBlades, Shape = HazardShape.Rect,
                    Center = new Vec2(-5.5f, 0f), HalfExtents = new Vec2(0.75f, 2.8f),
                    DamagePerSecond = 160f, Push = 4f, IdleSeconds = 5f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 2f
                },
                new HazardDef
                {
                    Id = "blades_east", Type = HazardType.FloorBlades, Shape = HazardShape.Rect,
                    Center = new Vec2(5.5f, 0f), HalfExtents = new Vec2(0.75f, 2.8f),
                    DamagePerSecond = 160f, Push = 4f, IdleSeconds = 5f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 6f
                },
                new HazardDef
                {
                    Id = "vent_nw", Type = HazardType.FlameVent, Shape = HazardShape.Circle, Center = new Vec2(-5.5f, 5.5f), Radius = 1.6f,
                    DamagePerSecond = 140f, IdleSeconds = 6f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 0f
                },
                new HazardDef
                {
                    Id = "vent_se", Type = HazardType.FlameVent, Shape = HazardShape.Circle, Center = new Vec2(5.5f, -5.5f), Radius = 1.6f,
                    DamagePerSecond = 140f, IdleSeconds = 6f, WarningSeconds = 1f, ActiveSeconds = 2f, OffsetSeconds = 4.5f
                },
            }
        };

        /// <summary>
        /// A rumble between <paramref name="entrants"/> (3 to 8, in drop-in order; the player is usually the first). The first
        /// two start facing each other like a duel; the rest wait to drop in.
        /// </summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> entrants, uint seed, RumbleRules rules = null)
        {
            if (entrants == null || entrants.Count < MinRobots || entrants.Count > MaxRobots)
                throw new ArgumentException($"A rumble takes {MinRobots} to {MaxRobots} robots");
            rules = (rules ?? new RumbleRules()).Clone();
            float lastEntry = (entrants.Count - 2) * rules.EntryInterval;
            rules.PitsFrom = MathF.Max(rules.PitsFrom, lastEntry + rules.PitsAfterLastEntry);
            var s = new MatchState
            {
                Arena = arena,
                Phase = MatchPhase.Countdown,
                PhaseTimer = SimConstants.CountdownSeconds,
                Rng = new DetRandom(seed),
                Rumble = rules,
                FightSeconds = FightSeconds,
                Robots = new RobotSim[entrants.Count],
            };
            float h = arena.HalfSize;
            s.Robots[0] = Simulation.CreateRobot(0, entrants[0], new Vec2(0f, -h * 0.45f), 0f);
            s.Robots[1] = Simulation.CreateRobot(1, entrants[1], new Vec2(0f, h * 0.45f), FMath.Pi);
            bool scrap = rules.Hill == null && rules.Push == null && rules.Melt == null && rules.Boss == null && rules.Team == null;
            if (scrap)
                for (int i = 0; i < 2; i++)
                {
                    s.Robots[i].MaxHealth *= 1f + rules.OpenerBonus;
                    s.Robots[i].Health *= 1f + rules.OpenerBonus;
                }
            for (int i = 2; i < entrants.Count; i++)
            {
                var r = Simulation.CreateRobot(i, entrants[i], Offstage(arena, i), 0f);
                r.Entered = false;
                r.EnterAt = (i - 1) * rules.EntryInterval;
                s.Robots[i] = r;
            }
            if (scrap) foreach (var r in s.Robots) r.RuleDamage *= r.Def.CrowdDamage;
            return s;
        }

        /// <summary>Where a robot waits before it drops in: well outside the arena, out of everyone's way.</summary>
        static Vec2 Offstage(ArenaDef arena, int slot) => new Vec2((slot - 4) * 4f, arena.HalfSize * 4f);

        /// <summary>The robot that drops in next (the earliest still waiting), or null.</summary>
        public static RobotSim NextIn(MatchState s)
        {
            RobotSim next = null;
            foreach (var r in s.Robots)
                if (!r.Entered && !r.Out && (next == null || r.EnterAt < next.EnterAt)) next = r;
            return next;
        }

        /// <summary>Robots still in the running (in the arena or waiting to drop in).</summary>
        public static int Standing(MatchState s)
        {
            int n = 0;
            foreach (var r in s.Robots) if (!r.Out) n++;
            return n;
        }

        /// <summary>How far in from every wall the floor has fallen away (0 before the pits open).</summary>
        public static float PitWidth(MatchState s) => s.Rumble == null ? 0f : PitWidthAt(s.Rumble, s.FightTime);

        public static float PitWidthAt(RumbleRules r, float fightTime) =>
            fightTime < r.PitsFrom ? 0f : MathF.Min(r.PitMaxWidth, r.PitStart + (r.PitMaxWidth - r.PitStart) * (fightTime - r.PitsFrom) / r.PitGrowSeconds);

        /// <summary>The pits are about to open, or still growing: the edge is dangerous.</summary>
        public static bool PitWarning(MatchState s) =>
            s.Rumble != null && s.FightTime > s.Rumble.PitsFrom - s.Rumble.PitWarning && PitWidth(s) < s.Rumble.PitMaxWidth;

        /// <summary>True when the robot's centre is over a pit.</summary>
        public static bool OverPit(MatchState s, RobotSim r) => OverPit(s, r.Pos, 0f);

        /// <summary>True when a point is within <paramref name="margin"/> metres of a pit (or over one).</summary>
        public static bool OverPit(MatchState s, Vec2 pos, float margin)
        {
            float w = PitWidth(s);
            if (w <= 0f) return false;
            return MathF.Max(MathF.Abs(pos.X), MathF.Abs(pos.Y)) > s.Arena.HalfSize - w - margin;
        }

        /// <summary>
        /// Drop-ins, at the start of each fighting tick: the next robot's spot is chosen <see cref="RumbleRules.SpawnNotice"/>
        /// seconds ahead (the free corner or side furthest from everyone, clear of the pits), then it lands there. With one
        /// robot or none left in the arena the next one comes in at once.
        /// </summary>
        internal static void Arrivals(MatchState s)
        {
            var rules = s.Rumble;
            var next = NextIn(s);
            if (next == null) return;
            int inArena = 0;
            foreach (var r in s.Robots) if (r.InPlay && !r.Disabled) inArena++;
            if (inArena <= 1 && next.EnterAt > s.FightTime + rules.CatchUpSeconds) next.EnterAt = s.FightTime + rules.CatchUpSeconds;
            if (!next.Spotted && s.FightTime >= next.EnterAt - rules.SpawnNotice)
            {
                next.Spotted = true;
                next.Home = SpawnSpot(s, PitWidthAt(rules, next.EnterAt));
                next.HomeHeading = (-next.Home).ToHeading();
            }
            if (s.FightTime < next.EnterAt) return;
            next.Entered = true;
            if (rules.Hill != null || rules.Push != null) Combat.Hill.Revive(next);
            next.Pos = next.Home;
            next.Heading = next.HomeHeading;
            next.Vel = next.Knock = Vec2.Zero;
            foreach (var r in s.Robots)
                if (r != next && r.InPlay && !r.Disabled && r.Health > 0f) r.Health = MathF.Min(r.MaxHealth, r.Health + r.MaxHealth * rules.ArrivalRepair);
            s.Emit(new SimEvent { Type = SimEventType.Entered, Robot = next.Slot, Position = next.Pos });
        }

        /// <summary>Of the four corners and four sides, the one furthest from every robot in the arena, kept off the pits.</summary>
        static Vec2 SpawnSpot(MatchState s, float pitWidth)
        {
            float h = s.Arena.HalfSize;
            float d = MathF.Min(h * 0.6f, h - pitWidth - 2.5f);
            Vec2 best = Vec2.Zero;
            float bestGap = -1f;
            for (int k = 0; k < 8; k++)
            {
                float x = k < 4 ? ((k & 1) == 0 ? -d : d) : (k == 4 ? -d : k == 5 ? d : 0f);
                float y = k < 4 ? ((k & 2) == 0 ? -d : d) : (k >= 6 ? (k == 6 ? -d : d) : 0f);
                var spot = new Vec2(x, y);
                float gap = float.MaxValue;
                foreach (var r in s.Robots)
                    if (r.InPlay) gap = MathF.Min(gap, Vec2.Distance(r.Pos, spot));
                // King of the Hill: never onto the hill, nor where it is about to be
                if (s.Rumble.Hill != null)
                    gap = MathF.Min(gap, MathF.Min(Vec2.Distance(s.HillAt, spot), Vec2.Distance(s.HillNext, spot)));
                if (gap > bestGap + 1e-3f) { bestGap = gap; best = spot; }
            }
            return best;
        }

        /// <summary>
        /// After each fighting tick: robots destroyed or over a pit are out (in slot order), and placed; the last one standing
        /// wins (with the Final Blow when it destroyed the last); at time-up the robots still in are placed by health left,
        /// then damage dealt.
        /// </summary>
        internal static void Judge(MatchState s)
        {
            if (s.Rumble.Hill != null) { Combat.Hill.Judge(s); return; }
            if (s.Rumble.Push != null) { Combat.PushOut.Judge(s); return; }
            if (s.Rumble.Boss != null) { Combat.BossBrawl.Judge(s); return; }
            if (s.Rumble.Team != null) { Combat.TeamBrawl.Judge(s); return; }
            RobotSim last = null;
            bool lastFell = false;
            foreach (var r in s.Robots)
            {
                if (!r.InPlay) continue;
                bool destroyed = r.Health <= 0f;
                bool fell = !destroyed && OverPit(s, r);
                if (!destroyed && !fell) continue;
                Eliminate(s, r, fell);
                last = r;
                lastFell = fell;
            }
            Breathers(s); // after the knockouts: a destroyed robot is not patched back up

            int standing = Standing(s);
            if (standing <= 1)
            {
                RobotSim winner = null;
                foreach (var r in s.Robots) if (!r.Out) winner = r;
                if (winner == null) { Simulation.EndMatch(s, -1, WinReason.Draw); return; } // the last two went out together
                if (!winner.Entered)
                {
                    // The last two in the arena went out together and one is still waiting off-stage: it drops in on the next
                    // tick and wins there, in the arena (not from where it waits, out of the picture)
                    if (winner.EnterAt > s.FightTime) winner.EnterAt = s.FightTime;
                    return;
                }
                winner.Place = 1;
                if (last != null && !lastFell) Simulation.BeginFinalBlow(s, winner.Slot, last.Slot);
                else
                {
                    s.Loser = last?.Slot ?? -1;
                    Simulation.EndMatch(s, winner.Slot, WinReason.Destroyed);
                }
                return;
            }

            if (s.PhaseTimer <= 1e-4f) TimeUp(s);
        }

        internal static void Eliminate(MatchState s, RobotSim r, bool fell)
        {
            int place = Standing(s);
            r.Place = place;
            r.Fell = fell;
            if (fell)
            {
                r.Health = 0f;
                r.Disabled = true;
                r.Vel = Vec2.Zero;
            }
            else Simulation.Disable(s, r);
            r.Out = true;
            var by = Credit(s, r);
            s.Emit(new SimEvent
            {
                Type = SimEventType.Eliminated, Robot = r.Slot, Other = by?.Slot ?? -1, Amount = place, Position = r.Pos,
                Zone = fell ? HitZone.Rear : HitZone.Front,
            });
        }

        /// <summary>The robot credited with knocking <paramref name="r"/> out (the last to hurt it within
        /// <see cref="RumbleRules.CreditSeconds"/>), or null; it scores the knockout and gets its salvage repair.</summary>
        internal static RobotSim Credit(MatchState s, RobotSim r)
        {
            RobotSim by = null;
            if (r.LastHitBy >= 0 && r.SinceHitBy <= s.Rumble.CreditSeconds && s.Robots[r.LastHitBy].Team != r.Team) by = s.Robots[r.LastHitBy];
            if (by == null) return null;
            by.Knockouts++;
            if (!by.Disabled && by.Health > 0f) by.Health = MathF.Min(by.MaxHealth, by.Health + by.MaxHealth * s.Rumble.KnockoutRepair);
            return by;
        }

        /// <summary>Robots left alone for a few seconds patch themselves up a little (see <see cref="RumbleRules.RestRepair"/>).</summary>
        internal static void Breathers(MatchState s)
        {
            var rules = s.Rumble;
            if (s.FightTime > rules.PitsFrom) return;
            foreach (var r in s.Robots)
            {
                if (!r.InPlay || r.Disabled) continue;
                if (r.DamageTaken > r.HurtSeen) { r.HurtSeen = r.DamageTaken; r.SinceHurt = 0f; continue; }
                r.SinceHurt += SimConstants.Dt;
                float cap = r.MaxHealth * rules.RestRepairCap;
                if (r.SinceHurt < rules.RestDelay || r.Health >= cap) continue;
                r.Health = MathF.Min(cap, r.Health + r.MaxHealth * rules.RestRepair * SimConstants.Dt);
            }
        }

        /// <summary>Time is up: the robots still in, best first by health left, then by damage dealt, then the earlier slot.</summary>
        static void TimeUp(MatchState s)
        {
            var left = new List<RobotSim>();
            foreach (var r in s.Robots) if (!r.Out) left.Add(r);
            left.Sort((a, b) =>
            {
                if (a.Entered != b.Entered) return a.Entered ? -1 : 1;
                int c = b.HealthFraction.CompareTo(a.HealthFraction);
                if (c != 0) return c;
                c = b.DamageDealt.CompareTo(a.DamageDealt);
                return c != 0 ? c : a.Slot.CompareTo(b.Slot);
            });
            for (int i = 0; i < left.Count; i++) left[i].Place = i + 1;
            Simulation.EndMatch(s, left[0].Slot, WinReason.Timeout);
        }

        // ---------------------------------------------------------------- rewards

        /// <summary>Coins by place (first, second, third, the rest) and for each knockout (at most <see cref="MaxPaidKnockouts"/>).</summary>
        public static long FirstCoins { get; internal set; } = 70;
        public static long SecondCoins { get; internal set; } = 45;
        public static long ThirdCoins { get; internal set; } = 30;
        public static long OtherCoins { get; internal set; } = 15;
        public static long KnockoutCoins { get; internal set; } = 8;
        public const int MaxPaidKnockouts = 5;

        /// <summary>
        /// What a rumble pays (it is played at full health and leaves no lasting damage, so it pays less than a Quick Match
        /// win against a bot): by place, plus each knockout. Nothing for leaving early.
        /// </summary>
        public static long Coins(int place, int knockouts)
        {
            if (place <= 0) return 0;
            long coins = place == 1 ? FirstCoins : place == 2 ? SecondCoins : place == 3 ? ThirdCoins : OtherCoins;
            return coins + KnockoutCoins * Math.Min(MaxPaidKnockouts, Math.Max(0, knockouts));
        }
    }
}
