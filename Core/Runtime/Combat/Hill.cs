using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>The rules of King of the Hill: the ring, how it moves, the points to win and how soon a wreck comes back.</summary>
    [Serializable]
    public sealed class HillRules
    {
        /// <summary>The ring's radius in metres: a robot whose centre is inside is on the hill.</summary>
        public float Radius = 3.2f;
        /// <summary>Seconds a robot must hold the hill alone, in all, to win.</summary>
        public float Target = 30f;
        /// <summary>The hill moves to another spot this often; the next spot shows on the floor <see cref="MoveNotice"/> seconds ahead.</summary>
        public float MoveEvery = 40f;
        public float MoveNotice = 5f;
        /// <summary>A wrecked robot drops back in this long after (at full health, its points kept).</summary>
        public float RespawnSeconds = 5f;
        /// <summary>Where the hill can be, the first being where it starts (the Scrapheap's middle, clear of every hazard).</summary>
        public Vec2[] Spots =
        {
            new Vec2(0f, 0f), new Vec2(0f, 8f), new Vec2(0f, -8f), new Vec2(8f, 8f), new Vec2(-8f, -8f),
        };

        public HillRules Clone()
        {
            var c = (HillRules)MemberwiseClone();
            c.Spots = (Vec2[])Spots.Clone();
            return c;
        }
    }

    /// <summary>
    /// King of the Hill (README.md, Appendix A 6i): four robots, every one for itself, and a ring on the floor. A robot alone
    /// in the ring scores a point a second; two or more in it and nobody scores. The first to <see cref="HillRules.Target"/>
    /// points wins; at time-up the most points win. A wrecked robot is not out: it drops back in after
    /// <see cref="HillRules.RespawnSeconds"/> at full health, its points kept, and the knockout is credited as in a rumble.
    /// The ring moves every <see cref="HillRules.MoveEvery"/> seconds, its next spot shown first. Built on the rumble's
    /// drop-ins (a hill fight's <see cref="MatchState.Rumble"/> carries the <see cref="RumbleRules.Hill"/> rules) and part of
    /// the shared simulation, so it replays exactly.
    /// </summary>
    public static class Hill
    {
        public const int Robots = 4;
        /// <summary>How long a hill fight lasts.</summary>
        public static float FightSeconds { get; internal set; } = 180f;

        /// <summary>A hill fight between <paramref name="entrants"/> (2 to 8; the game uses four), all starting in the corners facing the middle.</summary>
        public static MatchState Create(ArenaDef arena, IList<RobotLoadout> entrants, uint seed, HillRules hill = null)
        {
            if (entrants == null || entrants.Count < 2 || entrants.Count > Rumble.MaxRobots)
                throw new ArgumentException($"A hill fight takes 2 to {Rumble.MaxRobots} robots");
            hill = (hill ?? new HillRules()).Clone();
            var rules = new RumbleRules
            {
                Hill = hill,
                PitsFrom = float.MaxValue, // the floor stays whole
                ArrivalRepair = 0f,        // a robot coming back is no reason to patch the others up
                KnockoutRepair = 0.3f,
                CatchUpSeconds = hill.RespawnSeconds,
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
                HillAt = hill.Spots[0],
                HillNext = hill.Spots[0],
                HillMoveAt = hill.MoveEvery,
                HillHolder = -1,
            };
            float d = arena.HalfSize * 0.62f;
            for (int i = 0; i < entrants.Count; i++)
            {
                // Corners first (opposite pairs), then the middles of the sides
                Vec2 at = i switch
                {
                    0 => new Vec2(-d, -d), 1 => new Vec2(d, d), 2 => new Vec2(d, -d), 3 => new Vec2(-d, d),
                    4 => new Vec2(0f, -d), 5 => new Vec2(0f, d), 6 => new Vec2(-d, 0f), _ => new Vec2(d, 0f),
                };
                s.Robots[i] = Simulation.CreateRobot(i, entrants[i], at, (-at).ToHeading());
            }
            return s;
        }

        /// <summary>True when a robot's centre is inside the ring.</summary>
        public static bool OnHill(MatchState s, RobotSim r) =>
            s.Rumble?.Hill != null && r.InPlay && !r.Disabled && Vec2.Distance(r.Pos, s.HillAt) <= s.Rumble.Hill.Radius;

        /// <summary>The ring is about to move: its next spot is chosen and shown.</summary>
        public static bool Moving(MatchState s) => s.Rumble?.Hill != null && s.HillNoticed;

        /// <summary>
        /// After each fighting tick: wrecks leave to come back later; the robot alone on the hill scores; the hill moves when
        /// its time comes; the first to the target, or the most points at time-up, wins.
        /// </summary>
        internal static void Judge(MatchState s)
        {
            var hill = s.Rumble.Hill;
            foreach (var r in s.Robots)
                if (r.InPlay && !r.Disabled && r.Health <= 0f) Wreck(s, r);
            Rumble.Breathers(s);

            // Scoring: exactly one robot in the ring
            RobotSim holder = null;
            int inRing = 0;
            foreach (var r in s.Robots)
            {
                if (!OnHill(s, r)) continue;
                inRing++;
                holder = r;
            }
            s.HillHolder = inRing == 0 ? -1 : inRing == 1 ? holder.Slot : -2;
            if (inRing == 1)
            {
                holder.HillTime += SimConstants.Dt;
                if (holder.HillTime >= hill.Target - 1e-4f) { Finish(s); return; }
            }

            // Moving: choose and show the next spot, then move there
            if (!s.HillNoticed && s.FightTime >= s.HillMoveAt - hill.MoveNotice)
            {
                s.HillNoticed = true;
                s.HillNext = NextSpot(s);
            }
            if (s.FightTime >= s.HillMoveAt)
            {
                s.HillAt = s.HillNext;
                s.HillNoticed = false;
                s.HillMoveAt += hill.MoveEvery;
            }

            if (s.PhaseTimer <= 1e-4f) Finish(s);
        }

        /// <summary>Another of the spots, never the one it is on.</summary>
        static Vec2 NextSpot(MatchState s)
        {
            var spots = s.Rumble.Hill.Spots;
            int here = 0;
            for (int i = 0; i < spots.Length; i++) if (Vec2.Distance(spots[i], s.HillAt) < 0.01f) here = i;
            if (spots.Length < 2) return spots[0];
            int pick = s.Rng.Range(0, spots.Length - 1);
            return spots[pick >= here ? pick + 1 : pick];
        }

        /// <summary>A wreck: the knockout is credited, and the robot leaves to drop back in after the respawn time.</summary>
        static void Wreck(MatchState s, RobotSim r)
        {
            Simulation.Disable(s, r);
            var by = Rumble.Credit(s, r);
            r.Entered = false; // out of play until it drops back in; its wreck stays where it fell until then
            r.Spotted = false;
            r.EnterAt = s.FightTime + s.Rumble.Hill.RespawnSeconds;
            s.Emit(new SimEvent
            {
                Type = SimEventType.Eliminated, Robot = r.Slot, Other = by?.Slot ?? -1, Amount = 0f, Position = r.Pos, Zone = HitZone.Front,
            });
        }

        /// <summary>Back in the fight as good as new (its points, knockouts and statistics kept). Called as it lands.</summary>
        internal static void Revive(RobotSim r)
        {
            r.Health = r.MaxHealth;
            r.Disabled = false;
            r.Fell = false; // Push Out: back up from the drop
            r.Energy = r.Stats.Energy;
            foreach (var sh in r.Shields) sh.Health = sh.MaxHealth;
            r.StunTimer = r.StunImmunity = r.SlowTimer = r.BurnTimer = r.BoostCooldown = 0f;
            r.ExposedTimer = r.UnbalanceTimer = r.WallSlamTimer = 0f;
            r.StallTimer = r.PowerCutTimer = r.WeaponCutTimer = 0f;
            r.BurnFromHazard = false;
            r.Combo = 0;
            r.ComboTimer = 0f;
            for (int k = 0; k < r.SinceHit.Length; k++) r.SinceHit[k] = 99f;
            void Ready(WeaponSim w)
            {
                if (w == null) return;
                w.Cooldown = w.WindupTimer = 0f;
                w.Winding = w.Firing = false;
                w.Contact = 0f;
                w.Cutting = -1;
            }
            Ready(r.Primary);
            foreach (var w in r.AddOnWeapons) Ready(w);
            r.LastHitBy = r.BurnBy = r.WallSlamBy = -1;
            r.SinceHitBy = 99f;
            r.HurtSeen = r.DamageTaken;
            r.SinceHurt = 0f;
            r.Repairs++;
        }

        /// <summary>The fight is over: places by points, then knockouts, then damage dealt, then the earlier slot.</summary>
        static void Finish(MatchState s)
        {
            var order = new List<RobotSim>(s.Robots);
            order.Sort((a, b) =>
            {
                int c = b.HillTime.CompareTo(a.HillTime);
                if (c != 0) return c;
                c = b.Knockouts.CompareTo(a.Knockouts);
                if (c != 0) return c;
                c = b.DamageDealt.CompareTo(a.DamageDealt);
                return c != 0 ? c : a.Slot.CompareTo(b.Slot);
            });
            for (int i = 0; i < order.Count; i++) order[i].Place = i + 1;
            Simulation.EndMatch(s, order[0].Slot, WinReason.Points);
        }

        // ---------------------------------------------------------------- rewards

        /// <summary>Coins by place (first, second, third, the rest) and for each knockout (at most <see cref="MaxPaidKnockouts"/>).</summary>
        public static long FirstCoins { get; internal set; } = 65;
        public static long SecondCoins { get; internal set; } = 40;
        public static long ThirdCoins { get; internal set; } = 25;
        public static long OtherCoins { get; internal set; } = 15;
        public static long KnockoutCoins { get; internal set; } = 5;
        public const int MaxPaidKnockouts = 5;

        /// <summary>
        /// What a hill fight pays. Like a rumble it is played at full health and leaves no lasting damage, so it pays less
        /// than a Quick Match win against a bot. Wrecks come back, so knockouts pay less than a rumble's and stop at five.
        /// </summary>
        public static long Coins(int place, int knockouts)
        {
            if (place <= 0) return 0;
            long coins = place == 1 ? FirstCoins : place == 2 ? SecondCoins : place == 3 ? ThirdCoins : OtherCoins;
            return coins + KnockoutCoins * Math.Min(MaxPaidKnockouts, Math.Max(0, knockouts));
        }
    }
}
