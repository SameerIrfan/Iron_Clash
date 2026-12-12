using System;
using System.Collections.Generic;
using IronClash.Core.Numerics;

namespace IronClash.Core.Economy
{
    /// <summary>One reward: an amount of one currency.</summary>
    [Serializable]
    public struct Reward
    {
        public Currency Currency;
        public long Amount;
        public Reward(Currency c, long amount) { Currency = c; Amount = amount; }
    }

    /// <summary>
    /// Daily login calendar and daily free spin (GDD 14). Days are whole UTC days of the server's clock, never the
    /// phone's. The spin's odds are published in the game (GDD 14.3: players must see the odds of randomised rewards).
    /// </summary>
    public static class DailyRewards
    {
        public const long SecondsPerDay = 86400;

        public static long Day(long unixSeconds) => unixSeconds / SecondsPerDay;

        /// <summary>The 7-day login calendar; day 7 is the weekly bonus. Then it starts again.</summary>
        public static IReadOnlyList<Reward> Calendar => CalendarDays;

        internal static readonly Reward[] CalendarDays =
        {
            new Reward(Currency.Coins, 100),
            new Reward(Currency.Coins, 150),
            new Reward(Currency.MetalScraps, 10),
            new Reward(Currency.Coins, 200),
            new Reward(Currency.PowerCells, 3),
            new Reward(Currency.GearComponents, 2),
            new Reward(Currency.SpecialCash, 25),
        };

        [Serializable]
        public sealed class LoginState
        {
            /// <summary>UTC day of the last claim, or -1.</summary>
            public long LastClaimDay = -1;
            /// <summary>Calendar position of the last claim, 1..7 (0 before the first).</summary>
            public int Streak;
            public long LastSpinDay = -1;
        }

        public static bool CanClaim(LoginState s, long nowUnix) => Day(nowUnix) > s.LastClaimDay;

        /// <summary>The calendar day the next claim would pay (1..7): the streak continues only on the very next day.</summary>
        public static int NextDay(LoginState s, long nowUnix) =>
            s.LastClaimDay >= 0 && Day(nowUnix) == s.LastClaimDay + 1 ? s.Streak % Calendar.Count + 1 :
            s.LastClaimDay >= 0 && Day(nowUnix) == s.LastClaimDay ? s.Streak : 1;

        /// <summary>Claims today's login reward. Returns false if it was already claimed today.</summary>
        public static bool Claim(LoginState s, long nowUnix, out Reward reward)
        {
            reward = default;
            if (!CanClaim(s, nowUnix)) return false;
            s.Streak = NextDay(s, nowUnix);
            s.LastClaimDay = Day(nowUnix);
            reward = Calendar[s.Streak - 1];
            return true;
        }

        /// <summary>Spin segments with their published weights (percent).</summary>
        public static IReadOnlyList<(Reward reward, int weight)> Spin => SpinSegments;

        internal static readonly (Reward reward, int weight)[] SpinSegments =
        {
            (new Reward(Currency.Coins, 50), 30),
            (new Reward(Currency.Coins, 100), 25),
            (new Reward(Currency.MetalScraps, 10), 15),
            (new Reward(Currency.Coins, 250), 10),
            (new Reward(Currency.PowerCells, 3), 8),
            (new Reward(Currency.GearComponents, 2), 6),
            (new Reward(Currency.WeaponCores, 1), 4),
            (new Reward(Currency.SpecialCash, 20), 2),
        };

        public static bool CanSpin(LoginState s, long nowUnix) => Day(nowUnix) > s.LastSpinDay;

        /// <summary>The free daily spin. The segment comes from the server's seed, so a replay gives the same result.</summary>
        public static bool FreeSpin(LoginState s, long nowUnix, uint seed, out int segment)
        {
            segment = -1;
            if (!CanSpin(s, nowUnix)) return false;
            s.LastSpinDay = Day(nowUnix);
            segment = Roll(seed);
            return true;
        }

        public static int Roll(uint seed)
        {
            int total = 0;
            foreach (var e in Spin) total += e.weight;
            var rng = new DetRandom(seed * 2654435761u ^ 0x5BD1E995u); // spread nearby seeds apart
            rng.NextUInt();
            int pick = (int)(rng.NextFloat() * total);
            for (int i = 0; i < Spin.Count; i++)
            {
                pick -= Spin[i].weight;
                if (pick < 0) return i;
            }
            return Spin.Count - 1;
        }
    }
}
