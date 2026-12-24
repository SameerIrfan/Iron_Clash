using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;

namespace IronClash.Core.Matchmaking
{
    /// <summary>What a weekend event counts.</summary>
    public enum WeekendKind
    {
        /// <summary>Robots knocked out: a duel won by knockout, each knockout in a brawl, a Titan brought down.</summary>
        Knockouts,
        /// <summary>Podium places in the brawls: 3 for first, 2 for second, 1 for third (a Titan beaten counts as first).</summary>
        Podiums,
        /// <summary>Damage dealt.</summary>
        Damage,
    }

    /// <summary>One of the weekend events: what it counts, its five goals and its flag.</summary>
    public sealed class WeekendDef
    {
        public string Id;
        public WeekendKind Kind;
        public int[] Goals;
        /// <summary>The flag (<see cref="Flair.Flags"/>) the last goal wins.</summary>
        public string FlagId;
    }

    /// <summary>The player's weekend event: which weekend, the points so far and the goals paid.</summary>
    [Serializable]
    public sealed class WeekendState
    {
        /// <summary>The week (<see cref="Weekend.WeekOf"/>) these points are for; -1 none yet.</summary>
        public long Week = -1;
        public int Points;
        public int Paid;
        /// <summary>Weekend event flags won, by id (each is won once and kept).</summary>
        public List<string> Flags = new List<string>();
        /// <summary>The week whose weekend won a flag (its last goal paid the flag, not Power Cells); -1 none.</summary>
        public long FlagWeek = -1;
    }

    /// <summary>A goal reached: which (0 to 4) and what it paid, or the flag it won.</summary>
    public struct WeekendGoal
    {
        public int Index;
        public Reward Reward;
        /// <summary>The flag won, or null (the last goal pays Power Cells instead once its flag is had).</summary>
        public string Flag;
    }

    /// <summary>
    /// Weekend events (README.md, 7k): from Friday to Sunday (UTC) one of three events runs, in turn, each counting one thing
    /// done in fights against bots (knockouts, brawl podiums or damage) towards five goals. The goals pay coins and Power Cells
    /// and the last a flag for the robot's mast. Nothing is lost for missing a weekend: each event, and its flag, comes back
    /// every third weekend, and points count from any mode the player likes. Practice (but the daily challenge), test drives
    /// and fights left early count nothing.
    /// </summary>
    public static class Weekend
    {
        public static readonly WeekendDef[] Events =
        {
            new WeekendDef { Id = "knockouts", Kind = WeekendKind.Knockouts, Goals = new[] { 2, 4, 7, 11, 16 }, FlagId = "target" },
            new WeekendDef { Id = "podiums", Kind = WeekendKind.Podiums, Goals = new[] { 3, 7, 12, 18, 25 }, FlagId = "teeth" },
            // A fight deals about 2,400 (the middle half 1,600 to 3,000): the flag in about 20 fights
            new WeekendDef { Id = "damage", Kind = WeekendKind.Damage, Goals = new[] { 5000, 12000, 22000, 34000, 48000 }, FlagId = "saw" },
        };

        /// <summary>The first four goals' pay. The fifth wins the event's flag, or <see cref="FlagHadReward"/> once it is had.</summary>
        public static readonly Reward[] GoalRewards =
        {
            new Reward(Currency.Coins, 100),
            new Reward(Currency.PowerCells, 2),
            new Reward(Currency.Coins, 200),
            new Reward(Currency.PowerCells, 3),
        };

        public static readonly Reward FlagHadReward = new Reward(Currency.PowerCells, 5);

        /// <summary>Friday: the first day of a weekend event (0 is Monday).</summary>
        public const int FirstWeekday = 4;

        /// <summary>The week a day is in, counted from the Monday of 29 December 1969.</summary>
        public static long WeekOf(long day) => FloorDiv(day + 3, 7);

        /// <summary>The event of a week's weekend: the three in turn.</summary>
        public static WeekendDef For(long week) => Events[(int)(((week % Events.Length) + Events.Length) % Events.Length)];

        public static WeekendDef Get(string id) => Array.Find(Events, e => e.Id == id);

        /// <summary>An event is running on a day: Friday, Saturday or Sunday.</summary>
        public static bool Live(long day) => EventCalendar.Weekday(day) >= FirstWeekday;

        /// <summary>The event running now, or null on a weekday.</summary>
        public static WeekendDef Now(long nowUnix)
        {
            long day = DailyRewards.Day(nowUnix);
            return Live(day) ? For(WeekOf(day)) : null;
        }

        /// <summary>The first day (Friday) of a week's weekend.</summary>
        public static long StartDay(long week) => week * 7 - 3 + FirstWeekday;

        /// <summary>The next weekend's week: this week's while its weekend has not ended.</summary>
        public static long NextWeek(long nowUnix) => WeekOf(DailyRewards.Day(nowUnix));

        /// <summary>Seconds until this week's weekend starts (0 while it runs).</summary>
        public static long SecondsToStart(long nowUnix) => Math.Max(0, StartDay(NextWeek(nowUnix)) * DailyRewards.SecondsPerDay - nowUnix);

        /// <summary>Seconds until the weekend running now ends (Monday 00:00 UTC).</summary>
        public static long SecondsLeft(long nowUnix) => Math.Max(0, (StartDay(NextWeek(nowUnix)) + 3) * DailyRewards.SecondsPerDay - nowUnix);

        /// <summary>The state for this week: points from an earlier weekend are cleared (its goals were paid as they were reached).</summary>
        public static WeekendState Current(WeekendState s, long nowUnix)
        {
            long week = WeekOf(DailyRewards.Day(nowUnix));
            if (s.Week != week) { s.Week = week; s.Points = 0; s.Paid = 0; }
            s.Flags ??= new List<string>();
            return s;
        }

        /// <summary>What a fight counts towards an event (0 when it counts nothing for that kind).</summary>
        public static int PointsOf(WeekendKind kind, MatchState fight, bool won)
        {
            if (fight == null) return 0;
            var me = fight.Robots[0];
            bool crowd = fight.Rumble != null;
            bool boss = fight.Rumble?.Boss != null, team = fight.Rumble?.Team != null;
            switch (kind)
            {
                case WeekendKind.Knockouts:
                    if (boss) return won ? 1 : 0;
                    if (crowd) return me.Knockouts;
                    return won && fight.Reason == WinReason.Destroyed ? 1 : 0;
                case WeekendKind.Podiums:
                    if (boss || team) return won ? 3 : 0; // a team's win, not a place
                    if (!crowd) return 0;
                    return me.Place >= 1 && me.Place <= 3 ? 4 - me.Place : 0;
                default:
                    return Math.Max(0, (int)Math.Round(me.DamageDealt));
            }
        }

        /// <summary>
        /// Counts a fight towards the weekend running now: the points added, and the goals newly reached with what each pays
        /// (the caller pays them). Nothing on a weekday.
        /// </summary>
        public static List<WeekendGoal> Count(WeekendState s, long nowUnix, int points)
        {
            var reached = new List<WeekendGoal>();
            var e = Now(nowUnix);
            if (e == null || points <= 0) return reached;
            Current(s, nowUnix);
            s.Points += points;
            while (s.Paid < e.Goals.Length && s.Points >= e.Goals[s.Paid])
            {
                reached.Add(GoalAt(s, e, s.Paid));
                if (s.Paid == e.Goals.Length - 1 && !s.Flags.Contains(e.FlagId)) { s.Flags.Add(e.FlagId); s.FlagWeek = s.Week; }
                s.Paid++;
            }
            return reached;
        }

        /// <summary>The flag of the event running this week was won this weekend (not on an earlier one).</summary>
        public static bool FlagWonNow(WeekendState s) => s.FlagWeek >= 0 && s.FlagWeek == s.Week;

        /// <summary>What goal <paramref name="i"/> of an event pays (or paid, this weekend) this player.</summary>
        public static WeekendGoal GoalAt(WeekendState s, WeekendDef e, int i)
        {
            if (i < GoalRewards.Length) return new WeekendGoal { Index = i, Reward = GoalRewards[i] };
            // Had before this weekend: Power Cells instead. Won at this very goal this weekend: it paid the flag
            bool had = s.Flags != null && s.Flags.Contains(e.FlagId) && !(i < s.Paid && FlagWonNow(s));
            return had ? new WeekendGoal { Index = i, Reward = FlagHadReward } : new WeekendGoal { Index = i, Flag = e.FlagId };
        }

        /// <summary>
        /// Puts an edited or old save right: known flags once each, points and goals paid in range, no week from the future.
        /// Returns how many values were wrong.
        /// </summary>
        public static int Clean(WeekendState s, long nowUnix)
        {
            int wrong = 0;
            if (s.Flags == null) { s.Flags = new List<string>(); wrong++; }
            var seen = new HashSet<string>();
            wrong += s.Flags.RemoveAll(f => !Array.Exists(Events, e => e.FlagId == f) || !seen.Add(f));
            long week = WeekOf(DailyRewards.Day(nowUnix));
            if (s.Week > week) { s.Week = -1; wrong++; } // the clock was set back: this week counts afresh
            if (s.FlagWeek > week) { s.FlagWeek = -1; wrong++; }
            if (s.Points < 0) { s.Points = 0; wrong++; }
            int most = 0;
            foreach (var e in Events) most = Math.Max(most, e.Goals.Length);
            int paid = Math.Clamp(s.Paid, 0, most); // below 0, the next goal would pay a reward that does not exist
            if (paid != s.Paid) { s.Paid = paid; wrong++; }
            return wrong;
        }

        static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    }
}
