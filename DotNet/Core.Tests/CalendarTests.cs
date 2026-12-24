using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The events calendar and the spotlight brawl (Appendix A, 7g).</summary>
    [TestFixture]
    public class CalendarTests
    {
        [Test]
        public void SpotlightIsABrawlAndNeverTheSameTwoDaysRunning()
        {
            for (long day = 19000; day < 21000; day++)
            {
                Assert.That(EventCalendar.SpotlightModes, Does.Contain(EventCalendar.SpotlightFor(day)));
                Assert.That(EventCalendar.SpotlightFor(day + 1), Is.Not.EqualTo(EventCalendar.SpotlightFor(day)), "day " + day);
            }
        }

        [Test]
        public void EveryBrawlTakesItsTurnEachRound()
        {
            for (long block = 4800; block < 5300; block++)
            {
                int n = EventCalendar.SpotlightModes.Length; // a day each: five brawls, five days
                var seen = Enumerable.Range(0, n).Select(i => EventCalendar.SpotlightFor(block * n + i)).Distinct().Count();
                Assert.That(seen, Is.EqualTo(n));
            }
        }

        [Test]
        public void SpotlightPaysHalfAgainAndNothingOnNothing()
        {
            Assert.That(EventCalendar.SpotlightCoins(70), Is.EqualTo(35));
            Assert.That(EventCalendar.SpotlightCoins(65), Is.EqualTo(33));
            Assert.That(EventCalendar.SpotlightCoins(0), Is.EqualTo(0));
        }

        [Test]
        public void WeeksStartOnMondayWithTheGauntletAndANewTitan()
        {
            // 14 December 2026 is a Monday
            long monday = new System.DateTimeOffset(2026, 12, 14, 0, 0, 0, System.TimeSpan.Zero).ToUnixTimeSeconds() / DailyRewards.SecondsPerDay;
            Assert.That(EventCalendar.Weekday(monday), Is.EqualTo(0));
            Assert.That(EventCalendar.Weekday(monday + 6), Is.EqualTo(6));
            Assert.That(EventCalendar.Weekday(0), Is.EqualTo(3), "1 Jan 1970 was a Thursday");
            for (long day = monday - 20; day < monday + 20; day++)
            {
                var d = EventCalendar.For(day);
                long s = day * DailyRewards.SecondsPerDay;
                Assert.That(d.WeekStarts, Is.EqualTo(Gauntlet.Week(s) != Gauntlet.Week(s - 1)), "day " + day);
                Assert.That(d.Titan, Is.SameAs(BossBrawl.WeeksTitan(s)));
                Assert.That(d.Challenge.Rule, Is.EqualTo(DailyChallenge.For(day).Rule));
            }
        }

        [Test]
        public void AheadIsTodayAndTheSixDaysAfter()
        {
            long now = 1_797_000_000; // a moment in December 2026
            var days = EventCalendar.Ahead(now);
            Assert.That(days.Count, Is.EqualTo(EventCalendar.Days));
            Assert.That(days[0].Day, Is.EqualTo(DailyRewards.Day(now)));
            for (int i = 1; i < days.Count; i++) Assert.That(days[i].Day, Is.EqualTo(days[i - 1].Day + 1));
            Assert.That(days.Count(d => d.WeekStarts), Is.EqualTo(1), "seven days in a row hold exactly one Monday");
            Assert.That(EventCalendar.IsSpotlight(days[0].Spotlight, now), Is.True);
        }
    }
}
