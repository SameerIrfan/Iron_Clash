using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Welcome-back gifts: after three days away, once per absence, never for a new player or a clock turned back.</summary>
    [TestFixture]
    public class WelcomeBackTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        const long Start = 20_000 * Day + 5000;

        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static WelcomeState Seen(long at)
        {
            var s = new WelcomeState();
            Assert.That(WelcomeBack.Visit(s, at, 10), Is.EqualTo(0), "the first visit only starts the record");
            return s;
        }

        [Test]
        public void Coming_back_after_three_days_pays_once()
        {
            var s = Seen(Start);
            Assert.That(WelcomeBack.Visit(s, Start + 2 * Day, 10), Is.EqualTo(0), "two days is not away");
            Assert.That(WelcomeBack.Visit(s, Start + 5 * Day, 10), Is.EqualTo(3));
            Assert.That(WelcomeBack.Visit(s, Start + 5 * Day + 600, 10), Is.EqualTo(0), "once per absence");
            Assert.That(WelcomeBack.Visit(s, Start + 6 * Day, 10), Is.EqualTo(0));
            Assert.That(s.Gifts, Is.EqualTo(1));
        }

        [Test]
        public void A_new_player_is_not_welcomed_back()
        {
            var s = Seen(Start);
            Assert.That(WelcomeBack.Visit(s, Start + 10 * Day, 2), Is.EqualTo(0));
            Assert.That(s.LastSeenDay, Is.EqualTo(DailyRewards.Day(Start + 10 * Day)), "still counts as seen");
        }

        [Test]
        public void A_clock_turned_back_and_forward_again_pays_nothing_more()
        {
            var s = Seen(Start);
            Assert.That(WelcomeBack.Visit(s, Start + 4 * Day, 10), Is.GreaterThan(0));
            Assert.That(WelcomeBack.Visit(s, Start, 10), Is.EqualTo(0), "back in time");
            Assert.That(s.LastSeenDay, Is.EqualTo(DailyRewards.Day(Start + 4 * Day)), "never lowered");
            Assert.That(WelcomeBack.Visit(s, Start + 4 * Day, 10), Is.EqualTo(0), "forward to where it was");
        }

        [Test]
        public void Longer_away_brings_a_bigger_gift_but_far_less_than_a_day_of_play()
        {
            Assert.That(WelcomeBack.TierOf(2), Is.EqualTo(-1));
            Assert.That(WelcomeBack.TierOf(3), Is.EqualTo(0));
            Assert.That(WelcomeBack.TierOf(7), Is.EqualTo(1));
            Assert.That(WelcomeBack.TierOf(400), Is.EqualTo(2));
            Assert.That(WelcomeBack.GiftFor(1), Is.Empty);
            long Coins(long days) => WelcomeBack.GiftFor(days).Where(r => r.Currency == Currency.Coins).Sum(r => r.Amount);
            Assert.That(Coins(3), Is.LessThan(Coins(7)));
            Assert.That(Coins(7), Is.LessThan(Coins(30)));
            Assert.That(Coins(30), Is.LessThan(1000), "an engaged player earns about 1,500 a day");
            Assert.That(WelcomeBack.GiftFor(30).Any(r => r.Currency == Currency.SpecialCash), Is.False, "never premium currency");
        }

        [Test]
        public void Gifts_can_be_tuned()
        {
            Assert.That(Tuning.Apply("welcome.2.coins = 420", out string problem), Is.True, problem);
            Assert.That(WelcomeBack.GiftFor(8).First().Amount, Is.EqualTo(420));
        }
    }
}
