using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of Boss Brawl: how big and tough the Titan is, and its ground slam.</summary>
    [Serializable]
    public sealed class BossRules
    {
        /// <summary>The Titan is this many times the size of the robot it is built from.</summary>
        public float Scale = 1.7f;
        /// <summary>Its health, the damage its weapons do, its top speed and how hard blows push it, as shares of the robot's own.</summary>
        public float HealthScale = 3.2f, DamageScale = 1.0f, SpeedScale = 0.85f, KnockScale = 0.3f;
        /// <summary>Ground slam: the Titan stops, the ring shows on the floor for <see cref="SlamWindup"/> seconds, then every
        /// robot of the crew inside loses <see cref="SlamShare"/> of its full health (armour does not help), is thrown out and
        /// stunned for a moment.</summary>
        public float SlamRadius = 4.6f, SlamWindup = 1.5f, SlamShare = 0.15f, SlamKnock = 10f, SlamStun = 0.6f;
        /// <summary>The first slam comes this far into the fight; then one every so often, sooner as the Titan gets angrier
        /// (only when someone of the crew is near it).</summary>
        public float FirstSlam = 9f, SlamEvery = 11f, EnragedEvery = 8f, OverdriveEvery = 6f;
        /// <summary>Below these shares of its health the Titan is enraged (faster) and then in overdrive (a wider slam).</summary>
        public float Enraged = 0.5f, Overdrive = 0.25f;
        public float EnragedSpeed = 1.15f, OverdriveRadius = 1.3f;

        public BossRules Clone() => (BossRules)MemberwiseClone();
    }

    /// <summary>
    /// Boss Brawl (README.md, Appendix A 6l): the player and two bot allies, the crew, against the Titan, a robot built half
    /// as big again with many times the health and harder blows. Every so often it stops and slams the floor: the ring shows
    /// where, and a robot of the crew still inside when it lands is hurt, thrown out and stunned. Below half health it is
    /// enraged (faster, slamming more often); below a quarter it goes into overdrive (a wider slam). The crew wins by
    /// destroying it before time is up; it wins by wrecking the whole crew, or by lasting. Built on the rumble's rules (the
    /// fight's <see cref="MatchState.Rumble"/> carries the <see cref="RumbleRules.Boss"/> rules; the Titan is the last
    /// robot, alone on team 1) and part of the shared simulation, so it replays exactly.
    /// </summary>
    public static class BossBrawl
    {
        /// <summary>The player and two allies.</summary>
        public const int Crew = 3;
        /// <summary>How long a boss brawl lasts.</summary>
        public static float FightSeconds { get; internal set; } = 180f;

        /// <summary>The fight: <paramref name="crew"/> (the player first) against the Titan built from <paramref name="titan"/>.</summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> crew, RobotLoadout titan, uint seed, BossRules boss = null)
        {
            if (crew == null || crew.Count < 1 || crew.Count + 1 > Rumble.MaxRobots || titan == null)
                throw new ArgumentException($"A boss brawl takes a crew of 1 to {Rumble.MaxRobots - 1} and a Titan");
            boss = (boss ?? new BossRules()).Clone();
            var rules = new RumbleRules
            {
                Boss = boss,
                PitsFrom = float.MaxValue,
                ArrivalRepair = 0f,
                RestRepair = 0f,
                KnockoutRepair = 0f,
            };
            var s = new MatchState
            {
                Arena = arena,
                Phase = MatchPhase.Countdown,
                PhaseTimer = SimConstants.CountdownSeconds,
                Rng = new DetRandom(seed),
                Rumble = rules,
                FightSeconds = FightSeconds,
                Robots = new RobotSim[crew.Count + 1],
                BossSlamAt = float.MaxValue,
                BossNextSlam = boss.FirstSlam,
            };
            float h = arena.HalfSize;
            // The crew side by side at the near end (the player in the middle), the Titan at the far end facing them
            for (int i = 0; i < crew.Count; i++)
            {
                float x = i == 0 ? 0f : ((i & 1) == 1 ? -3.2f : 3.2f) * ((i + 1) / 2);
                var r = Simulation.CreateRobot(i, crew[i], new Vec2(x, -h * 0.5f), 0f);
                r.Team = 0;
                s.Robots[i] = r;
            }
            int slot = crew.Count;
            var t = Simulation.CreateRobot(slot, titan, new Vec2(0f, h * 0.4f), FMath.Pi);
            t.Team = 1;
            t.Def = titan.Robot.Scaled(boss.Scale);
            t.MaxHealth *= boss.HealthScale * Toughness(titan.Robot);
            t.Health = t.MaxHealth * FMath.Clamp(titan.Condition, 0.01f, 1f);
            t.Stats.Speed *= boss.SpeedScale;
            t.RuleKnock = boss.KnockScale;
            if (t.Primary != null) t.Primary.DamageMultiplier *= boss.DamageScale;
            foreach (var w in t.AddOnWeapons) w.DamageMultiplier *= boss.DamageScale;
            s.Robots[slot] = t;
            return s;
        }

        /// <summary>
        /// Evens out the week's Titans: health that, with the robot's armour, makes it about as hard to wear down as the
        /// average robot made a Titan (a heavily armoured robot gets less health, a light one more). Its armour, speed and
        /// weapons still make each Titan fight its own way.
        /// </summary>
        public static float Toughness(RobotDef d)
        {
            float mean = 0f;
            foreach (var r in GameData.Robots) mean += r.Stats.Health * (100f + r.Stats.Armour);
            mean /= GameData.Robots.Count;
            return mean / (d.Stats.Health * (100f + d.Stats.Armour));
        }

        /// <summary>The Titan (the last robot).</summary>
        public static RobotSim Titan(MatchState s) => s.Robots[s.Robots.Length - 1];

        public static bool IsTitan(MatchState s, RobotSim r) => s.Rumble?.Boss != null && r.Slot == s.Robots.Length - 1;

        /// <summary>0 calm, 1 enraged, 2 overdrive.</summary>
        public static int Stage(MatchState s) => s.BossStage;

        /// <summary>A slam is coming: the Titan has stopped and the ring is on the floor.</summary>
        public static bool Winding(MatchState s) => s.Rumble?.Boss != null && s.BossSlamAt < float.MaxValue;

        /// <summary>How far the slam reaches now (wider in overdrive).</summary>
        public static float SlamRadius(MatchState s) =>
            s.Rumble.Boss.SlamRadius * (s.BossStage >= 2 ? s.Rumble.Boss.OverdriveRadius : 1f);

        /// <summary>Seconds until the slam under way lands (0 when none is).</summary>
        public static float SlamIn(MatchState s) => Winding(s) ? MathF.Max(0f, s.BossSlamAt - s.FightTime) : 0f;

        /// <summary>True when a robot of the crew at <paramref name="pos"/> (of radius <paramref name="radius"/>) would be caught by the slam.</summary>
        public static bool InSlam(MatchState s, Vec2 pos, float radius) =>
            Vec2.Distance(pos, s.BossSlamCentre) - radius * 0.5f <= SlamRadius(s);

        /// <summary>The Titan stands still (no drive, no weapons) while it winds up a slam.</summary>
        internal static bool Rooted(MatchState s, RobotSim r) => Winding(s) && IsTitan(s, r);

        /// <summary>At the start of each fighting tick: the Titan's mood, then its slam (starting one, or landing it).</summary>
        internal static void Tick(MatchState s)
        {
            var b = s.Rumble.Boss;
            var titan = Titan(s);
            if (!titan.InPlay || titan.Disabled) { s.BossSlamAt = float.MaxValue; return; }
            int stage = titan.HealthFraction <= b.Overdrive ? 2 : titan.HealthFraction <= b.Enraged ? 1 : 0;
            if (stage > s.BossStage)
            {
                if (s.BossStage == 0) titan.Stats.Speed *= b.EnragedSpeed;
                s.BossStage = stage;
                s.BossNextSlam = MathF.Min(s.BossNextSlam, s.FightTime + 2f); // it roars, and slams soon after
                s.Emit(new SimEvent { Type = SimEventType.BossStage, Robot = titan.Slot, Amount = stage, Position = titan.Pos });
            }
            float radius = SlamRadius(s);
            if (s.BossSlamAt == float.MaxValue)
            {
                if (s.FightTime < s.BossNextSlam || titan.StunTimer > 0f) return;
                bool near = false;
                foreach (var r in s.Robots)
                    if (r.Team != titan.Team && r.InPlay && !r.Disabled && Vec2.Distance(r.Pos, titan.Pos) < radius + 1.5f) near = true;
                if (!near) return;
                s.BossSlamAt = s.FightTime + b.SlamWindup;
                s.BossSlamCentre = titan.Pos;
                s.Emit(new SimEvent { Type = SimEventType.BossSlam, Robot = titan.Slot, Other = -2, Amount = radius, Position = titan.Pos });
                return;
            }
            if (s.FightTime < s.BossSlamAt) return;
            // It lands
            s.Emit(new SimEvent { Type = SimEventType.BossSlam, Robot = titan.Slot, Other = -1, Amount = radius, Position = s.BossSlamCentre });
            foreach (var r in s.Robots)
            {
                if (r.Team == titan.Team || !r.InPlay || r.Disabled || !InSlam(s, r.Pos, r.Radius)) continue;
                float dealt = Simulation.Strike(titan, r, r.MaxHealth * b.SlamShare);
                titan.Tally.Ramming += dealt;
                var away = r.Pos - s.BossSlamCentre;
                away = away.Length < 0.1f ? Vec2.FromHeading(titan.Heading) : away.Normalized;
                r.Knock += away * (b.SlamKnock * (1f - Simulation.Gyro(r) * 0.5f));
                r.StunTimer = MathF.Max(r.StunTimer, b.SlamStun);
                s.Emit(new SimEvent { Type = SimEventType.BossSlam, Robot = titan.Slot, Other = r.Slot, Amount = dealt, Position = r.Pos });
            }
            s.BossSlamAt = float.MaxValue;
            s.BossNextSlam = s.FightTime + (s.BossStage >= 2 ? b.OverdriveEvery : s.BossStage == 1 ? b.EnragedEvery : b.SlamEvery);
        }

        /// <summary>
        /// After each fighting tick: wrecked robots are out. The Titan wrecked: the crew wins (the winner is slot 0, the player,
        /// for the whole crew), and the player strikes the Final Blow if still fighting. The whole crew wrecked, or time up:
        /// the Titan wins.
        /// </summary>
        internal static void Judge(MatchState s)
        {
            var titan = Titan(s);
            RobotSim lastCrew = null;
            foreach (var r in s.Robots)
            {
                if (!r.InPlay || r.Health > 0f) continue;
                Rumble.Eliminate(s, r, false);
                if (r != titan) lastCrew = r;
            }
            if (titan.Out)
            {
                foreach (var r in s.Robots) r.Place = r == titan ? 2 : 1;
                var player = s.Robots[0];
                if (player.InPlay && !player.Disabled) Simulation.BeginFinalBlow(s, 0, titan.Slot);
                else
                {
                    s.Loser = titan.Slot;
                    Simulation.EndMatch(s, 0, WinReason.Destroyed); // the crew's win: slot 0 stands for the crew
                }
                return;
            }
            bool crewLeft = false;
            foreach (var r in s.Robots) if (r != titan && !r.Out) crewLeft = true;
            if (!crewLeft)
            {
                foreach (var r in s.Robots) r.Place = r == titan ? 1 : 2;
                s.Loser = lastCrew?.Slot ?? 0;
                Simulation.EndMatch(s, titan.Slot, WinReason.Destroyed);
                return;
            }
            if (s.PhaseTimer <= 1e-4f)
            {
                foreach (var r in s.Robots) r.Place = r == titan ? 1 : 2;
                Simulation.EndMatch(s, titan.Slot, WinReason.Timeout);
            }
        }

        /// <summary>True when the crew destroyed the Titan.</summary>
        public static bool CrewWon(MatchState s) => s.IsOver || s.Phase == MatchPhase.FinalBlow ? Titan(s).Out : false;

        /// <summary>The share of the damage done to the Titan that <paramref name="r"/> did (0..1).</summary>
        public static float Share(MatchState s, RobotSim r)
        {
            var titan = Titan(s);
            float all = 0f;
            foreach (var c in s.Robots) if (c != titan) all += c.DamageDealt;
            return all > 0f ? r.DamageDealt / all : 0f;
        }

        /// <summary>The share of the damage a crew robot must do for the win to earn the Titan's trophy and the week's prize,
        /// so a player can't idle while the allies win for them. The win's own coins are paid either way.</summary>
        public const float FairShare = 0.1f;

        /// <summary>True when <paramref name="r"/> did its fair share of the damage done to the Titan.</summary>
        public static bool Helped(MatchState s, RobotSim r) => Share(s, r) >= FairShare;

        /// <summary>The share of the Titan's health the crew took off (0..1).</summary>
        public static float TitanDown(MatchState s)
        {
            var titan = Titan(s);
            return titan.MaxHealth > 0f ? FMath.Clamp01(1f - MathF.Max(0f, titan.Health) / titan.MaxHealth) : 0f;
        }

        // ---------------------------------------------------------------- the week's Titan

        /// <summary>The robot this week's Titan is built from: a different one each week, round all the robots in turn.</summary>
        public static RobotDef WeeksTitan(long nowUnix)
        {
            var all = GameData.Robots;
            long week = Matchmaking.Gauntlet.Week(nowUnix);
            int i = (int)(((week * 3) % all.Count + all.Count) % all.Count);
            return all[i];
        }

        // ---------------------------------------------------------------- rewards

        /// <summary>A win pays <see cref="WinCoins"/>, a loss <see cref="LossCoins"/>; plus up to <see cref="ShareCoins"/> for
        /// the player's share of the damage done to the Titan (a loss scaled by how far down it was). The first win against
        /// each week's Titan adds <see cref="WeeklyCoins"/>.</summary>
        public static long WinCoins { get; internal set; } = 70;
        public static long LossCoins { get; internal set; } = 15;
        public static long ShareCoins { get; internal set; } = 40;
        public static long WeeklyCoins { get; internal set; } = 150;

        /// <summary>What a boss brawl pays (played at full health with no lasting damage). Nothing for leaving early.</summary>
        public static long Coins(bool won, float share, float titanDown, bool firstThisWeek)
        {
            share = FMath.Clamp01(share);
            if (won) return WinCoins + (long)MathF.Round(ShareCoins * share) + (firstThisWeek ? WeeklyCoins : 0);
            return LossCoins + (long)MathF.Round(ShareCoins * share * FMath.Clamp01(titanDown));
        }
    }
}
