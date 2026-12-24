using System;
using System.Collections.Generic;

namespace IronClash.Core.Economy
{
    /// <summary>What a player can choose to watch an ad for.</summary>
    public enum AdPrize { Spin, Coins, Repair, Supplies }

    /// <summary>The ads a player has seen; kept in the save.</summary>
    [Serializable]
    public sealed class AdState
    {
        /// <summary>UTC day the counts belong to.</summary>
        public long Day = -1;
        /// <summary>Prizes earned that day, by <see cref="AdPrize"/>.</summary>
        public int[] Watched = new int[AdRules.PrizeKinds];
        /// <summary>After-match ads shown that day.</summary>
        public int Breaks;
        /// <summary>Counted matches since the last ad of either kind, and when that ad was (Unix seconds).</summary>
        public int MatchesSince;
        public long LastAd;
    }

    /// <summary>
    /// How many ads, and when (README, Appendix A 12). Two kinds only: ads the player asks for, each paying a prize shown
    /// beforehand, and a rare one after a match. Everything here errs towards fewer: an ad of either kind starts the wait
    /// for the next after-match one again, so whoever watches for prizes is hardly ever interrupted.
    /// </summary>
    public static class AdRules
    {
        public const int PrizeKinds = 4;

        /// <summary>Prizes a day of each kind: nine in all, worth less than a day of playing (AdTests).</summary>
        internal static readonly int[] PrizesPerDay = { 2, 2, 3, 2 };
        /// <summary>The most coins an ad adds to a match's own coins (it doubles them up to this).</summary>
        public static long MostCoins { get; internal set; } = 150;

        /// <summary>After-match ads: none in a player's first matches, nor after the first match of a visit.</summary>
        public static int CalmMatches { get; internal set; } = 10;
        public const int CalmInVisit = 1;
        /// <summary>At least this many matches and seconds after any other ad, and at most this many a day.</summary>
        public static int MatchesBetween { get; internal set; } = 3;
        public static int SecondsBetween { get; internal set; } = 480;
        public static int BreaksPerDay { get; internal set; } = 6;

        /// <summary>The day's supplies, one after the other: always the same and shown before the ad, never by chance.</summary>
        public static IReadOnlyList<Reward> Supplies => SupplyPrizes;
        internal static readonly Reward[] SupplyPrizes = { new Reward(Currency.Coins, 60), new Reward(Currency.MetalScraps, 5) };

        /// <summary>A repair with less time left than this is not worth an ad, and is not offered one.</summary>
        public const int ShortestRepair = 180;

        public static int PerDay(AdPrize p) => PrizesPerDay[(int)p];

        /// <summary>Prizes of this kind the player can still earn today.</summary>
        public static int Left(AdState s, AdPrize p, long now)
        {
            Refresh(s, now);
            return Math.Max(0, PerDay(p) - s.Watched[(int)p]);
        }

        /// <summary>An ad was watched to its end: counts the prize. False when the day's are used up (nothing may be paid).</summary>
        public static bool Earn(AdState s, AdPrize p, long now)
        {
            if (Left(s, p, now) <= 0) return false;
            s.Watched[(int)p]++;
            return true;
        }

        /// <summary>The supplies the next ad pays.</summary>
        public static Reward NextSupplies(AdState s, long now)
        {
            Refresh(s, now);
            return SupplyPrizes[s.Watched[(int)AdPrize.Supplies] % SupplyPrizes.Length];
        }

        /// <summary>Coins an ad adds to a match that paid <paramref name="match"/> (bonuses are not doubled).</summary>
        public static long ExtraCoins(long match) => Math.Max(0, Math.Min(match, MostCoins));

        /// <summary>A match that counts is over.</summary>
        public static void MatchDone(AdState s) => s.MatchesSince = Math.Min(s.MatchesSince + 1, 1000);

        /// <summary>An ad may follow this match.</summary>
        /// <param name="matches">Matches the player has ever finished.</param>
        /// <param name="inVisit">Counted matches since the game was opened, this one included.</param>
        public static bool BreakDue(AdState s, int matches, int inVisit, long now)
        {
            Refresh(s, now);
            return matches >= CalmMatches && inVisit > CalmInVisit && s.MatchesSince >= MatchesBetween
                && now - s.LastAd >= SecondsBetween && s.Breaks < BreaksPerDay;
        }

        /// <summary>An ad came on the screen, of either kind: the wait for the next after-match one starts again.</summary>
        public static void Seen(AdState s, bool afterMatch, long now)
        {
            Refresh(s, now);
            if (afterMatch) s.Breaks++;
            s.MatchesSince = 0;
            s.LastAd = now;
        }

        static void Refresh(AdState s, long now)
        {
            long today = DailyRewards.Day(now);
            if (today <= s.Day) return;
            s.Day = today;
            Array.Clear(s.Watched, 0, s.Watched.Length);
            s.Breaks = 0;
        }

        /// <summary>Puts an edited or old save right. Returns how many values were wrong.</summary>
        public static int Clean(AdState s, long now)
        {
            int wrong = 0;
            if (s.Watched == null || s.Watched.Length != PrizeKinds)
            {
                var kept = new int[PrizeKinds];
                if (s.Watched != null) Array.Copy(s.Watched, kept, Math.Min(s.Watched.Length, PrizeKinds));
                s.Watched = kept;
                wrong++;
            }
            for (int i = 0; i < PrizeKinds; i++)
                if (s.Watched[i] < 0) { s.Watched[i] = 0; wrong++; }
            if (s.Breaks < 0) { s.Breaks = 0; wrong++; }
            if (s.MatchesSince < 0) { s.MatchesSince = 0; wrong++; }
            // From a clock that ran ahead: a day to come would keep today's prizes shut
            if (s.Day > DailyRewards.Day(now)) { s.Day = DailyRewards.Day(now); wrong++; }
            if (s.LastAd < 0 || s.LastAd > now) { s.LastAd = now; wrong++; }
            return wrong;
        }
    }
}
