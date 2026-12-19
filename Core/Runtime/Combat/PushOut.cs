using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of Push Out: the ring-outs to win, how the platform shrinks, how hard robots shove.</summary>
    [Serializable]
    public sealed class PushRules
    {
        /// <summary>Ring-outs a robot must score to win.</summary>
        public int Target = 6;
        /// <summary>A robot that falls drops back in this long after.</summary>
        public float RespawnSeconds = 3f;
        /// <summary>The drop round the edge: this many metres in from every wall at the start, <see cref="EndPit"/> by the
        /// end of <see cref="ShrinkSeconds"/>, so the platform gets smaller as the fight goes on.</summary>
        public float StartPit = 2.5f, EndPit = 6.5f, ShrinkSeconds = 120f;
        /// <summary>How much harder than usual weapon blows and collisions push (nothing hurts in Push Out).</summary>
        public float Knock = 1.2f, Shove = 1.2f;
        /// <summary>A robot pushed or struck this recently, then falling, is a ring-out for the robot that did it.</summary>
        public float CreditSeconds = 4f;

        public PushRules Clone() => (PushRules)MemberwiseClone();
    }

    /// <summary>
    /// Push Out (README.md, Appendix A 6j): four robots on a platform with a drop all round, and nothing hurts. Weapons and
    /// rams only push (harder than usual); a robot whose centre goes over the edge falls, and the last robot to push or strike
    /// it within <see cref="PushRules.CreditSeconds"/> scores a ring-out. A robot that falls drops back in after
    /// <see cref="PushRules.RespawnSeconds"/>. The first to <see cref="PushRules.Target"/> ring-outs wins; at time-up the most
    /// ring-outs win, then the fewest falls. The edge creeps in all fight long. Built on the rumble's drop-ins and pits (a
    /// push fight's <see cref="MatchState.Rumble"/> carries the <see cref="RumbleRules.Push"/> rules) and part of the shared
    /// simulation, so it replays exactly.
    /// </summary>
    public static class PushOut
    {
        public const int Robots = 4;
        /// <summary>How long a push fight lasts.</summary>
        public static float FightSeconds { get; internal set; } = 150f;

        /// <summary>The Plate: a bare yard floor with nothing on it but the drop round its edge.</summary>
        public static readonly ArenaDef Plate = new ArenaDef { Id = "scrap_plate", Name = "The Plate", HalfSize = 12f };

        /// <summary>A push fight between <paramref name="entrants"/> (2 to 8; the game uses four), starting in the corners facing the middle.</summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> entrants, uint seed, PushRules push = null)
        {
            if (entrants == null || entrants.Count < 2 || entrants.Count > Rumble.MaxRobots)
                throw new ArgumentException($"A push fight takes 2 to {Rumble.MaxRobots} robots");
            push = (push ?? new PushRules()).Clone();
            var rules = new RumbleRules
            {
                Push = push,
                PitsFrom = 0f, // the drop is there from the start ...
                PitStart = push.StartPit,
                PitMaxWidth = push.EndPit, // ... and creeps in
                PitGrowSeconds = push.ShrinkSeconds,
                PitWarning = 0f,
                ArrivalRepair = 0f,
                KnockoutRepair = 0f,
                RestRepair = 0f,
                CatchUpSeconds = push.RespawnSeconds,
                CreditSeconds = push.CreditSeconds,
            };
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
            float d = (arena.HalfSize - push.StartPit) * 0.55f;
            for (int i = 0; i < entrants.Count; i++)
            {
                Vec2 at = i switch
                {
                    0 => new Vec2(-d, -d), 1 => new Vec2(d, d), 2 => new Vec2(d, -d), 3 => new Vec2(-d, d),
                    4 => new Vec2(0f, -d), 5 => new Vec2(0f, d), 6 => new Vec2(-d, 0f), _ => new Vec2(d, 0f),
                };
                var r = Simulation.CreateRobot(i, entrants[i], at, (-at).ToHeading());
                r.RuleDamage = 0f;
                r.RuleKnock = push.Knock;
                r.RuleShove = push.Shove;
                r.TouchCredit = true;
                s.Robots[i] = r;
            }
            return s;
        }

        /// <summary>How far the platform reaches from the middle (to its edge, each way) at a fight time.</summary>
        public static float PlatformHalf(MatchState s, float fightTime) => s.Arena.HalfSize - Rumble.PitWidthAt(s.Rumble, fightTime);

        /// <summary>How far a point is inside the platform's edge right now (below zero: over the drop).</summary>
        public static float EdgeGap(MatchState s, Vec2 pos) => PlatformHalf(s, s.FightTime) - MathF.Max(MathF.Abs(pos.X), MathF.Abs(pos.Y));

        /// <summary>The way off the platform nearest to a point (one of the four edges).</summary>
        public static Vec2 Outward(Vec2 pos) =>
            MathF.Abs(pos.X) >= MathF.Abs(pos.Y) ? new Vec2(pos.X >= 0f ? 1f : -1f, 0f) : new Vec2(0f, pos.Y >= 0f ? 1f : -1f);

        /// <summary>After each fighting tick: robots over the edge fall (a ring-out for whoever pushed them); the first to
        /// the target, or the most ring-outs at time-up, wins.</summary>
        internal static void Judge(MatchState s)
        {
            var push = s.Rumble.Push;
            foreach (var r in s.Robots)
                if (r.InPlay && !r.Disabled && Rumble.OverPit(s, r)) Fall(s, r);
            foreach (var r in s.Robots)
                if (r.Knockouts >= push.Target) { Finish(s); return; }
            if (s.PhaseTimer <= 1e-4f) Finish(s);
        }

        /// <summary>Over the edge: the ring-out is credited, and the robot falls away to drop back in later.</summary>
        static void Fall(MatchState s, RobotSim r)
        {
            var by = Rumble.Credit(s, r);
            r.Falls++;
            r.Fell = true;
            r.Disabled = true;
            r.Vel = r.Knock = Vec2.Zero;
            r.Entered = false; // out of play until it drops back in
            r.Spotted = false;
            r.EnterAt = s.FightTime + s.Rumble.Push.RespawnSeconds;
            s.Emit(new SimEvent
            {
                Type = SimEventType.Eliminated, Robot = r.Slot, Other = by?.Slot ?? -1, Amount = 0f, Position = r.Pos, Zone = HitZone.Rear,
            });
        }

        /// <summary>The fight is over: places by ring-outs, then the fewest falls, then the earlier slot.</summary>
        static void Finish(MatchState s)
        {
            var order = new List<RobotSim>(s.Robots);
            order.Sort((a, b) =>
            {
                int c = b.Knockouts.CompareTo(a.Knockouts);
                if (c != 0) return c;
                c = a.Falls.CompareTo(b.Falls);
                return c != 0 ? c : a.Slot.CompareTo(b.Slot);
            });
            for (int i = 0; i < order.Count; i++) order[i].Place = i + 1;
            Simulation.EndMatch(s, order[0].Slot, WinReason.Points);
        }

        // ---------------------------------------------------------------- rewards

        /// <summary>Coins by place (first, second, third, the rest) and for each ring-out (at most <see cref="MaxPaidRingOuts"/>).</summary>
        public static long FirstCoins { get; internal set; } = 60;
        public static long SecondCoins { get; internal set; } = 40;
        public static long ThirdCoins { get; internal set; } = 25;
        public static long OtherCoins { get; internal set; } = 15;
        public static long RingOutCoins { get; internal set; } = 4;
        public const int MaxPaidRingOuts = 5;

        /// <summary>What a push fight pays: like King of the Hill it is played at full health and leaves no damage at all, so it
        /// pays less than a Quick Match win against a bot.</summary>
        public static long Coins(int place, int ringOuts)
        {
            if (place <= 0) return 0;
            long coins = place == 1 ? FirstCoins : place == 2 ? SecondCoins : place == 3 ? ThirdCoins : OtherCoins;
            return coins + RingOutCoins * Math.Min(MaxPaidRingOuts, Math.Max(0, ringOuts));
        }
    }
}
