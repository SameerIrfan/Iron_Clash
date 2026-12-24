using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Matchmaking
{
    /// <summary>One day of the events calendar: its daily challenge, the brawl in the spotlight, and the week it falls in.</summary>
    public sealed class CalendarDay
    {
        public long Day;
        /// <summary>0 Monday to 6 Sunday (weeks start on Monday, as the Gauntlet's and weekly missions' do).</summary>
        public int Weekday;
        public Challenge Challenge;
        public MatchMode Spotlight;
        /// <summary>A new week starts this day: a new Titan, the Gauntlet and the weekly missions start again.</summary>
        public bool WeekStarts;
        /// <summary>The robot the Titan of this day's week is built from.</summary>
        public RobotDef Titan;
    }

    /// <summary>
    /// The events calendar (README.md, Appendix A, 7g): everything that changes by the day or the week, laid out ahead, so a
    /// player can see what is coming and plan for it. Each day one of the five brawls is in the spotlight and pays half again
    /// its coins: a bonus for playing it that day, never a loss for missing it.
    /// </summary>
    public static class EventCalendar
    {
        public static readonly MatchMode[] SpotlightModes = { MatchMode.Rumble, MatchMode.Hill, MatchMode.PushOut, MatchMode.Meltdown, MatchMode.TeamBrawl };

        /// <summary>What the spotlight adds to a brawl's coins, in percent (tuning: calendar.spotlight_percent).</summary>
        public static int SpotlightPercent { get; internal set; } = 50;

        public const int Days = 7;

        static uint Hash(long n, uint salt)
        {
            unchecked
            {
                uint h = (uint)n * 2246822519u ^ salt * 374761393u;
                h ^= h >> 15; h *= 2654435761u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }
        }

        static MatchMode[] Order(long block)
        {
            var order = (MatchMode[])SpotlightModes.Clone();
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = (int)(Hash(block, (uint)i + 31u) % (uint)(i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        /// <summary>The brawl in the spotlight on a UTC day: each of the five once every five days, never the same two days running.</summary>
        public static MatchMode SpotlightFor(long day)
        {
            int n = SpotlightModes.Length;
            long block = day >= 0 ? day / n : (day - n + 1) / n;
            var order = Order(block);
            var before = Order(block - 1);
            if (order[0] == before[n - 1]) (order[0], order[1]) = (order[1], order[0]);
            return order[(int)(day - block * n)];
        }

        public static MatchMode SpotlightToday(long nowUnix) => SpotlightFor(DailyRewards.Day(nowUnix));

        public static bool IsSpotlight(MatchMode mode, long nowUnix) => mode == SpotlightToday(nowUnix);

        /// <summary>The spotlight's extra on a brawl's coins (nothing for a fight that paid nothing).</summary>
        public static long SpotlightCoins(long matchCoins) => matchCoins > 0 ? (matchCoins * SpotlightPercent + 50) / 100 : 0;

        /// <summary>0 Monday to 6 Sunday. 1 January 1970, day 0, was a Thursday.</summary>
        public static int Weekday(long day) => (int)(((day + 3) % 7 + 7) % 7);

        public static CalendarDay For(long day) => new CalendarDay
        {
            Day = day,
            Weekday = Weekday(day),
            Challenge = DailyChallenge.For(day),
            Spotlight = SpotlightFor(day),
            WeekStarts = Weekday(day) == 0,
            Titan = BossBrawl.WeeksTitan(day * DailyRewards.SecondsPerDay),
        };

        /// <summary>Today and the days after it.</summary>
        public static List<CalendarDay> Ahead(long nowUnix, int count = Days)
        {
            long today = DailyRewards.Day(nowUnix);
            var days = new List<CalendarDay>(count);
            for (int i = 0; i < count; i++) days.Add(For(today + i));
            return days;
        }
    }
}
