using System;
using System.Collections.Generic;

namespace IronClash.Core.Economy
{
    /// <summary>When the player was last seen, and the welcome-back gifts given.</summary>
    [Serializable]
    public sealed class WelcomeState
    {
        /// <summary>UTC day of the last visit, or -1 before the first. Never lowered, so a clock turned back pays nothing.</summary>
        public long LastSeenDay = -1;
        public long LastGiftDay = -1;
        public int Gifts;
    }

    /// <summary>
    /// Welcome-back gifts: a player who comes back after three days or more away finds a gift from the crew, bigger the longer
    /// they were gone, and every robot repaired. One gift per absence. It is kept well below what a day of play earns (about
    /// 1,500 coins for an engaged player), so staying away never pays better than playing. A brand-new player (under three
    /// matches) gets nothing: there is nobody to welcome back yet.
    /// </summary>
    public static class WelcomeBack
    {
        public const int MinDaysAway = 3;
        public const int MinMatches = 3;

        /// <summary>The first day away of each tier: 3-6 days, 7-13 days, two weeks or more.</summary>
        public static readonly int[] TierFrom = { 3, 7, 14 };

        internal static readonly Reward[][] Tiers =
        {
            new[] { new Reward(Currency.Coins, 150), new Reward(Currency.MetalScraps, 5) },
            new[] { new Reward(Currency.Coins, 300), new Reward(Currency.PowerCells, 2) },
            new[] { new Reward(Currency.Coins, 500), new Reward(Currency.PowerCells, 3), new Reward(Currency.WeaponCores, 1) },
        };

        /// <summary>The gift tier for days away (0..2), or -1 under the minimum.</summary>
        public static int TierOf(long daysAway)
        {
            for (int t = TierFrom.Length - 1; t >= 0; t--)
                if (daysAway >= TierFrom[t]) return t;
            return -1;
        }

        public static IReadOnlyList<Reward> GiftFor(long daysAway)
        {
            int t = TierOf(daysAway);
            return t < 0 ? Array.Empty<Reward>() : Tiers[t];
        }

        /// <summary>
        /// The player is here (called on each visit to the home screen). Returns the days they were away when a gift is due,
        /// and marks it given; 0 otherwise. The first visit only starts the record.
        /// </summary>
        public static int Visit(WelcomeState s, long nowUnix, int matchesPlayed)
        {
            long today = DailyRewards.Day(nowUnix);
            if (s.LastSeenDay < 0) { s.LastSeenDay = today; return 0; }
            long away = today - s.LastSeenDay;
            if (today > s.LastSeenDay) s.LastSeenDay = today;
            if (away < MinDaysAway || matchesPlayed < MinMatches) return 0;
            s.LastGiftDay = today;
            s.Gifts++;
            return (int)Math.Min(away, 9999);
        }
    }
}
