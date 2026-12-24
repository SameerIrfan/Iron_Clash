using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of Team Brawl: how a robot that is down is got running again.</summary>
    [Serializable]
    public sealed class TeamRules
    {
        /// <summary>A team-mate whose centre is this close to a down robot's works on it (metres).</summary>
        public float RescueReach = 3.2f;
        /// <summary>Seconds one team-mate needs; a second one helping adds <see cref="SecondHelper"/> of the first's speed.</summary>
        public float RescueSeconds = 3f, SecondHelper = 0.5f;
        /// <summary>With nobody working on it, the work done is lost at this share of the speed it was done.</summary>
        public float FadeShare = 0.5f;
        /// <summary>A robot got running comes back with this share of its full health.</summary>
        public float RescueHealth = 0.5f;
        /// <summary>How often each robot can be got running; the wreck after that is for good.</summary>
        public int Rescues = 2;

        public TeamRules Clone() => (TeamRules)MemberwiseClone();
    }

    /// <summary>
    /// Team Brawl (README.md, Appendix A 6o): two teams of three. A robot wrecked is down, not out: it lies where it fell, and
    /// a team-mate who stays beside it for <see cref="TeamRules.RescueSeconds"/> gets it running again at half health. An
    /// opponent beside it stops the work. Each robot can be rescued twice. A team with nobody left running has lost; at
    /// time-up the team with more robots running wins, then the one with more health left. Built on the rumble's rules (the
    /// fight's <see cref="MatchState.Rumble"/> carries the <see cref="RumbleRules.Team"/> rules; the first half of the robots
    /// is team 0, the player's) and part of the shared simulation, so it replays exactly.
    /// </summary>
    public static class TeamBrawl
    {
        /// <summary>Robots a side.</summary>
        public const int Side = 3;
        /// <summary>How long a team brawl lasts.</summary>
        public static float FightSeconds { get; internal set; } = 180f;

        /// <summary>The fight: <paramref name="ours"/> (the player first) against <paramref name="theirs"/>, as many each.</summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> ours, IList<RobotLoadout> theirs, uint seed, TeamRules team = null)
        {
            if (ours == null || theirs == null || ours.Count != theirs.Count || ours.Count < 2 || ours.Count * 2 > Rumble.MaxRobots)
                throw new ArgumentException($"A team brawl takes two teams of 2 to {Rumble.MaxRobots / 2}");
            int side = ours.Count;
            var s = new MatchState
            {
                Arena = arena,
                Phase = MatchPhase.Countdown,
                PhaseTimer = SimConstants.CountdownSeconds,
                Rng = new DetRandom(seed),
                Rumble = new RumbleRules
                {
                    Team = (team ?? new TeamRules()).Clone(),
                    PitsFrom = float.MaxValue, // the floor stays whole
                    ArrivalRepair = 0f,
                    KnockoutRepair = 0.15f,
                    RestRepair = 0f, // no patching up by hiding: the team-mates are the repair
                },
                FightSeconds = FightSeconds,
                Robots = new RobotSim[side * 2],
            };
            float h = arena.HalfSize;
            for (int i = 0; i < side * 2; i++)
            {
                // Side by side at each end, the first of each team in the middle, facing the other team
                int seat = i % side, team01 = i / side;
                float x = seat == 0 ? 0f : ((seat & 1) == 1 ? -4f : 4f) * ((seat + 1) / 2);
                var at = team01 == 0 ? new Vec2(x, -h * 0.55f) : new Vec2(-x, h * 0.55f);
                var r = Simulation.CreateRobot(i, team01 == 0 ? ours[seat] : theirs[seat], at, team01 == 0 ? 0f : FMath.Pi);
                r.Team = team01;
                s.Robots[i] = r;
            }
            return s;
        }

        /// <summary>Wrecked but not for good: lying where it fell, waiting for a team-mate.</summary>
        public static bool Down(MatchState s, RobotSim r) => s.Rumble?.Team != null && r.InPlay && r.Disabled;

        /// <summary>True while a robot fights, or in any other mode while it is in play: a robot that is down only gets shoved about.</summary>
        internal static bool Active(MatchState s, RobotSim r) => r.InPlay && !(r.Disabled && s.Rumble?.Team != null);

        /// <summary>Robots of a team running.</summary>
        public static int Running(MatchState s, int team)
        {
            int n = 0;
            foreach (var r in s.Robots) if (r.Team == team && r.InPlay && !r.Disabled) n++;
            return n;
        }

        /// <summary>Rescues a robot has left.</summary>
        public static int RescuesLeft(MatchState s, RobotSim r) => Math.Max(0, s.Rumble.Team.Rescues - r.Rescued);

        /// <summary>Robots running within reach of a down robot, of its own team (<paramref name="mates"/>) or the other.</summary>
        public static int Beside(MatchState s, RobotSim down, bool mates)
        {
            int n = 0;
            foreach (var r in s.Robots)
                if (r != down && r.InPlay && !r.Disabled && (r.Team == down.Team) == mates
                    && Vec2.Distance(r.Pos, down.Pos) <= s.Rumble.Team.RescueReach) n++;
            return n;
        }

        /// <summary>A team-mate is there, but so is an opponent: the work stands still.</summary>
        public static bool Contested(MatchState s, RobotSim down) => Beside(s, down, true) > 0 && Beside(s, down, false) > 0;

        /// <summary>After each fighting tick: new wrecks go down, the rescues move on, and a team with nobody running has lost.</summary>
        internal static void Judge(MatchState s)
        {
            foreach (var r in s.Robots)
                if (r.InPlay && !r.Disabled && r.Health <= 0f) Wreck(s, r);
            foreach (var r in s.Robots)
                if (r.InPlay && r.Disabled) Work(s, r);
            Rumble.Breathers(s);

            int ours = Running(s, 0), theirs = Running(s, 1);
            if (ours == 0 || theirs == 0)
            {
                int winners = ours == theirs ? Ahead(s) : ours > 0 ? 0 : 1; // the last two went down together: the team that did more
                Finish(s, winners, WinReason.Destroyed);
            }
            else if (s.PhaseTimer <= 1e-4f)
                Finish(s, ours != theirs ? (ours > theirs ? 0 : 1) : Ahead(s), WinReason.Timeout);
        }

        /// <summary>A wreck: the knockout is credited; it lies there until rescued, or leaves for good when its rescues are used up.</summary>
        static void Wreck(MatchState s, RobotSim r)
        {
            Simulation.Disable(s, r);
            var by = Rumble.Credit(s, r);
            bool forGood = RescuesLeft(s, r) == 0;
            r.Out = forGood;
            r.RescueWork = 0f;
            r.BurnTimer = 0f;
            s.LastDown = r.Slot;
            s.Emit(new SimEvent
            {
                Type = SimEventType.Eliminated, Robot = r.Slot, Other = by?.Slot ?? -1, Amount = forGood ? 1f : 0f, Position = r.Pos, Zone = HitZone.Front,
            });
        }

        /// <summary>One tick of getting a down robot running (<see cref="RobotSim.RescueWork"/> from 0 to 1).</summary>
        static void Work(MatchState s, RobotSim r)
        {
            var t = s.Rumble.Team;
            int mates = Beside(s, r, true);
            float step = SimConstants.Dt / t.RescueSeconds;
            if (mates == 0) { r.RescueWork = MathF.Max(0f, r.RescueWork - step * t.FadeShare); return; }
            if (Beside(s, r, false) > 0) return; // contested: it stands still
            r.RescueWork += step * (mates > 1 ? 1f + t.SecondHelper : 1f);
            if (r.RescueWork < 1f - 1e-4f) return;

            // Everyone beside it made the rescue; the nearest is named
            RobotSim nearest = null;
            foreach (var m in s.Robots)
            {
                if (m == r || m.Team != r.Team || !m.InPlay || m.Disabled || Vec2.Distance(m.Pos, r.Pos) > t.RescueReach) continue;
                m.Rescues++;
                if (nearest == null || Vec2.Distance(m.Pos, r.Pos) < Vec2.Distance(nearest.Pos, r.Pos)) nearest = m;
            }
            Hill.Revive(r);
            r.Health = r.MaxHealth * t.RescueHealth;
            foreach (var sh in r.Shields) sh.Health = sh.MaxHealth * t.RescueHealth;
            r.Vel = r.Knock = Vec2.Zero;
            r.RescueWork = 0f;
            r.Rescued++;
            s.Emit(new SimEvent { Type = SimEventType.Rescued, Robot = r.Slot, Other = nearest?.Slot ?? -1, Amount = RescuesLeft(s, r), Position = r.Pos });
        }

        /// <summary>The team ahead when as many run on both sides: by health left, then damage dealt; -1 when nothing separates them.</summary>
        static int Ahead(MatchState s)
        {
            float health = 0f, damage = 0f;
            foreach (var r in s.Robots)
            {
                float sign = r.Team == 0 ? 1f : -1f;
                if (r.InPlay && !r.Disabled) health += sign * r.HealthFraction;
                damage += sign * r.DamageDealt;
            }
            if (MathF.Abs(health) > 1e-4f) return health > 0f ? 0 : 1;
            return MathF.Abs(damage) > 1e-2f ? (damage > 0f ? 0 : 1) : -1;
        }

        /// <summary>
        /// The fight is over. Slot 0 stands for the player's team; the other team is named by its robot in the best shape. The
        /// player strikes the Final Blow when their team wrecked the last one and they are still running.
        /// </summary>
        static void Finish(MatchState s, int winners, WinReason reason)
        {
            foreach (var r in s.Robots) r.Place = r.Team == winners ? 1 : 2;
            if (winners < 0) { Simulation.EndMatch(s, -1, WinReason.Draw); return; }
            int slot = winners == 0 ? 0 : Best(s, 1).Slot;
            var player = s.Robots[0];
            if (reason == WinReason.Destroyed && winners == 0 && player.InPlay && !player.Disabled && s.LastDown >= 0 && s.Robots[s.LastDown].Team == 1)
            {
                Simulation.BeginFinalBlow(s, 0, s.LastDown);
                return;
            }
            s.Loser = reason == WinReason.Destroyed ? s.LastDown : -1;
            Simulation.EndMatch(s, slot, reason);
        }

        /// <summary>A team's robot in the best shape: running first, then by health, then the earlier seat.</summary>
        public static RobotSim Best(MatchState s, int team)
        {
            RobotSim best = null;
            foreach (var r in s.Robots)
            {
                if (r.Team != team) continue;
                if (best == null || Shape(r) > Shape(best) + 1e-5f) best = r;
            }
            return best;
            static float Shape(RobotSim r) => (r.InPlay && !r.Disabled ? 2f : r.InPlay ? 1f : 0f) + r.HealthFraction;
        }

        /// <summary>The robot that stands for the winners when the fight is over: the player if running, or their best team-mate. Null for a draw.</summary>
        public static RobotSim Champion(MatchState s)
        {
            if (s.Winner < 0) return null;
            var w = s.Robots[s.Winner];
            return w.InPlay && !w.Disabled ? w : Best(s, w.Team);
        }

        // ---------------------------------------------------------------- rewards

        /// <summary>A win pays <see cref="WinCoins"/>, a loss <see cref="LossCoins"/>; plus each knockout and each rescue the
        /// player made (at most <see cref="MaxPaidKnockouts"/> and <see cref="MaxPaidRescues"/>).</summary>
        public static long WinCoins { get; internal set; } = 65;
        public static long LossCoins { get; internal set; } = 20;
        public static long KnockoutCoins { get; internal set; } = 5;
        public static long RescueCoins { get; internal set; } = 8;
        public const int MaxPaidKnockouts = 5, MaxPaidRescues = 3;

        /// <summary>What a team brawl pays (played at full health with no lasting damage). Nothing for leaving early.</summary>
        public static long Coins(bool won, int knockouts, int rescues) =>
            (won ? WinCoins : LossCoins) + KnockoutCoins * Math.Min(MaxPaidKnockouts, Math.Max(0, knockouts))
            + RescueCoins * Math.Min(MaxPaidRescues, Math.Max(0, rescues));
    }
}
