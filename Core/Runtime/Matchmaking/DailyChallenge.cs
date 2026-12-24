using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Matchmaking
{
    /// <summary>The twist of a daily challenge.</summary>
    public enum ChallengeRule
    {
        /// <summary>No add-ons on either robot: base weapons only.</summary>
        BareMetal,
        /// <summary>Weapon hits knock robots twice as far.</summary>
        HeavyHitters,
        /// <summary>The arena's hazards come round twice as often.</summary>
        HazardStorm,
        /// <summary>Energy comes back twice as fast: boost and fire energy weapons more.</summary>
        Overcharged,
        /// <summary>Every robot takes half as much damage again.</summary>
        GlassCannons,
        /// <summary>90 seconds, and both robots start at half health.</summary>
        SuddenDeath,
    }

    /// <summary>One day's challenge: the same for every player.</summary>
    public sealed class Challenge
    {
        public long Day;
        public ChallengeRule Rule;
        public string RivalId, Robot;
        public ArenaDef Arena;
        public RivalDef Rival => Rivals.Get(RivalId);
    }

    /// <summary>
    /// The daily challenge fight (Ideas.md, "best value first"): one odd match a UTC day, the same for everyone. The day picks the
    /// rule, the rival, the robot they drive and the arena; the opponent is built to the player's power like a Quick Match bot,
    /// and fights at Normal skill. The first win of the day pays a reward; it can be played again as often as wanted. Nothing
    /// is at stake: no lasting damage, no coins for the match itself, no effect on wins in a row or the bot's skill.
    /// </summary>
    public static class DailyChallenge
    {
        public static readonly ChallengeRule[] Rules = (ChallengeRule[])Enum.GetValues(typeof(ChallengeRule));

        /// <summary>The first win of the day pays these (tuning: challenge.coins, challenge.power_cells).</summary>
        public static long RewardCoins { get; internal set; } = 150;
        public static long RewardPowerCells { get; internal set; } = 2;
        /// <summary>Sudden Death: the fight's length and the health both robots start with.</summary>
        public const float SuddenDeathSeconds = 90f, SuddenDeathHealth = 0.5f;
        public const float HeavyKnock = 2f, StormHazards = 2f, OverchargedRegen = 2f, GlassDamage = 1.5f;

        static uint Hash(long day, uint salt)
        {
            unchecked
            {
                uint h = (uint)day * 2654435761u ^ salt * 40503u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }
        }

        /// <summary>The rule for a day. The rules go round in a shuffled order, six days at a time, never the same two days running.</summary>
        public static ChallengeRule RuleFor(long day)
        {
            long block = day >= 0 ? day / Rules.Length : (day - Rules.Length + 1) / Rules.Length;
            var order = Order(block);
            // A block may not start with the rule the one before it ended with: swap its first two
            var before = Order(block - 1);
            if (order[0] == before[Rules.Length - 1]) (order[0], order[1]) = (order[1], order[0]);
            return order[(int)(day - block * Rules.Length)];
        }

        static ChallengeRule[] Order(long block)
        {
            var order = (ChallengeRule[])Rules.Clone();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = (int)(Hash(block, (uint)i + 101u) % (uint)(i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        /// <summary>The challenge of a UTC day (days since 1970, as DailyRewards.Day gives).</summary>
        public static Challenge For(long day)
        {
            var rival = Rivals.All[(int)(Hash(day, 7u) % (uint)Rivals.All.Count)];
            var rule = RuleFor(day);
            var arena = Arenas.All[(int)(Hash(day, 13u) % (uint)Arenas.All.Count)];
            return new Challenge
            {
                Day = day,
                Rule = rule,
                RivalId = rival.Id,
                Robot = rival.Robots[(int)(Hash(day, 11u) % (uint)rival.Robots.Length)],
                Arena = rule == ChallengeRule.HazardStorm ? Storm(arena) : arena,
            };
        }

        public static Challenge Today(long nowUnix) => For(DailyRewards.Day(nowUnix));

        /// <summary>Seconds until the next challenge (the next UTC midnight).</summary>
        public static long SecondsLeft(long nowUnix) => (DailyRewards.Day(nowUnix) + 1) * 86400L - nowUnix;

        /// <summary>The arena with its hazards coming round twice as often (same warning and active time, half the wait). The
        /// Cage's pit opens once, at its usual time.</summary>
        public static ArenaDef Storm(ArenaDef a) => new ArenaDef
        {
            Id = a.Id, Name = a.Name, HalfSize = a.HalfSize, Octagon = a.Octagon, Pad = a.Pad,
            Hazards = a.Hazards.Select(h => h.Type == HazardType.Pit ? h : new HazardDef
            {
                Id = h.Id, Type = h.Type, Shape = h.Shape, Center = h.Center, HalfExtents = h.HalfExtents, Radius = h.Radius,
                DamagePerSecond = h.DamagePerSecond, Push = h.Push, WarningSeconds = h.WarningSeconds, ActiveSeconds = h.ActiveSeconds,
                IdleSeconds = Math.Max(0.5f, (h.Period / StormHazards) - h.WarningSeconds - h.ActiveSeconds),
                OffsetSeconds = h.OffsetSeconds / StormHazards,
            }).ToList(),
        };

        /// <summary>Applies the rule to a new match (before the countdown). Bare Metal is applied to the loadouts instead.</summary>
        public static void Apply(MatchState s, ChallengeRule rule)
        {
            foreach (var r in s.Robots)
            {
                switch (rule)
                {
                    case ChallengeRule.HeavyHitters: r.RuleKnock = HeavyKnock; break;
                    case ChallengeRule.Overcharged: r.RuleRegen = OverchargedRegen; break;
                    case ChallengeRule.GlassCannons: r.RuleDamage = GlassDamage; break;
                    case ChallengeRule.SuddenDeath: r.Health = MathF.Min(r.Health, r.MaxHealth * SuddenDeathHealth); break;
                }
            }
            if (rule == ChallengeRule.SuddenDeath) s.FightSeconds = SuddenDeathSeconds;
        }

        /// <summary>Whether the reward is still there to win today.</summary>
        public static bool RewardOpen(long lastWonDay, long nowUnix) => DailyRewards.Day(nowUnix) > lastWonDay;
    }
}
