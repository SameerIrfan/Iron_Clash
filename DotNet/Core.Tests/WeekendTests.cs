using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Weekend events (README 7k).</summary>
    [TestFixture]
    public class WeekendTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        // 1 January 1970 was a Thursday: day 1 a Friday, day 4 a Monday
        static long At(long day, int hour = 12) => day * Day + hour * 3600;

        [Test]
        public void RunsFridayToSundayAndTurnsThroughTheThreeEvents()
        {
            Assert.That(EventCalendar.Weekday(1), Is.EqualTo(4), "day 1 is a Friday");
            Assert.That(Weekend.Now(At(0)), Is.Null, "Thursday");
            Assert.That(Weekend.Now(At(1)), Is.Not.Null);
            Assert.That(Weekend.Now(At(3)), Is.SameAs(Weekend.Now(At(1))), "Sunday is the same event");
            Assert.That(Weekend.Now(At(4)), Is.Null, "Monday");
            var seen = new List<string>();
            for (int w = 0; w < 6; w++) seen.Add(Weekend.Now(At(1 + 7 * w)).Id);
            Assert.That(seen.Take(3).Distinct().Count(), Is.EqualTo(3), "three weekends, three events");
            Assert.That(seen[3], Is.EqualTo(seen[0]), "each comes back every third weekend");
            Assert.That(Weekend.SecondsLeft(At(3, 23)), Is.EqualTo(3600), "ends at Monday midnight");
            Assert.That(Weekend.SecondsToStart(At(0, 12)), Is.EqualTo(12 * 3600), "Thursday noon: starts at midnight");
            Assert.That(Weekend.SecondsToStart(At(2)), Is.EqualTo(0), "running");
        }

        [Test]
        public void GoalsPayOnceInOrderAndTheFlagIsKept()
        {
            var s = new WeekendState();
            var e = Weekend.Now(At(1));
            var first = Weekend.Count(s, At(1), e.Goals[1]);
            Assert.That(first.Select(g => g.Index), Is.EqualTo(new[] { 0, 1 }), "a big fight can reach two goals");
            Assert.That(first[0].Reward.Currency, Is.EqualTo(Currency.Coins));
            Assert.That(Weekend.Count(s, At(1), 0), Is.Empty);
            var last = Weekend.Count(s, At(2), e.Goals[4]);
            Assert.That(last.Last().Flag, Is.EqualTo(e.FlagId));
            Assert.That(s.Flags, Does.Contain(e.FlagId));
            Assert.That(Weekend.Count(s, At(3), 1000000), Is.Empty, "all five paid");
            Assert.That(Weekend.GoalAt(s, e, 4).Flag, Is.EqualTo(e.FlagId), "this weekend the last goal still shows the flag it paid");
            Assert.That(Weekend.FlagWonNow(s), Is.True);

            // Three weekends on, the same event: points start again, and the flag, had, becomes Power Cells
            var again = Weekend.Count(s, At(1 + 21), e.Goals[4]);
            Assert.That(again.Count, Is.EqualTo(5));
            Assert.That(again.Last().Flag, Is.Null);
            Assert.That(again.Last().Reward.Currency, Is.EqualTo(Currency.PowerCells));
            Assert.That(Weekend.GoalAt(s, e, 4).Flag, Is.Null, "and shows Power Cells once paid");
            Assert.That(Weekend.FlagWonNow(s), Is.False);
        }

        [Test]
        public void WeekdaysCountNothing()
        {
            var s = new WeekendState();
            Assert.That(Weekend.Count(s, At(5), 100000), Is.Empty);
            Assert.That(s.Points, Is.EqualTo(0));
        }

        [Test]
        public void EventFlagsUnlockOnlyWhenWon()
        {
            var flag = Flair.Flag(Weekend.Events[0].FlagId);
            Assert.That(flag, Is.Not.Null, "each event's flag is a flag");
            foreach (var e in Weekend.Events) Assert.That(Flair.Flag(e.FlagId)?.Need, Is.EqualTo(Flair.Need.Event));
            var p = new Flair.Progress { Level = 99, Wins = 999, EventFlags = new List<string>() };
            Assert.That(Flair.Unlocked(flag, p), Is.False);
            Assert.That(Flair.Next(p), Does.Not.StartWith("flag." + flag.Id), "the garage's next is never an event flag");
            p.EventFlags.Add(flag.Id);
            Assert.That(Flair.Unlocked(flag, p), Is.True);
        }
    }
}
