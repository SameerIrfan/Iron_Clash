using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Economy;
using IronClash.Core.Services;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Ads (README, Appendix A 12): never many, never in the way, and a prize that was earned is always paid.</summary>
    [TestFixture]
    public class AdTests
    {
        const long T0 = 1_800_000_000 / 86400 * 86400;

        static AdState Rested(int matchesSince = 3) => new AdState { MatchesSince = matchesSince, LastAd = T0 - 86400 };

        [Test]
        public void Each_prize_has_its_daily_limit_and_they_come_back_tomorrow()
        {
            foreach (AdPrize p in Enum.GetValues(typeof(AdPrize)))
            {
                var s = new AdState();
                for (int i = 0; i < AdRules.PerDay(p); i++) Assert.That(AdRules.Earn(s, p, T0 + i), Is.True, p.ToString());
                Assert.That(AdRules.Left(s, p, T0 + 60), Is.Zero);
                Assert.That(AdRules.Earn(s, p, T0 + 60), Is.False);
                Assert.That(AdRules.Left(s, p, T0 + 86400), Is.EqualTo(AdRules.PerDay(p)));
            }
        }

        [Test]
        public void All_prizes_together_are_nine_a_day() =>
            Assert.That(Enum.GetValues(typeof(AdPrize)).Cast<AdPrize>().Sum(AdRules.PerDay), Is.EqualTo(9));

        [Test]
        public void Turning_the_clock_back_gives_no_prizes_again()
        {
            var s = new AdState();
            while (AdRules.Earn(s, AdPrize.Spin, T0)) { }
            Assert.That(AdRules.Left(s, AdPrize.Spin, T0 - 86400), Is.Zero);
        }

        [Test]
        public void New_players_and_the_first_match_of_a_visit_are_left_alone()
        {
            Assert.That(AdRules.BreakDue(Rested(9), 9, 9, T0), Is.False, "tenth match not yet played");
            Assert.That(AdRules.BreakDue(Rested(10), 10, 10, T0), Is.True);
            Assert.That(AdRules.BreakDue(Rested(50), 50, 1, T0), Is.False, "first match of a visit");
            Assert.That(AdRules.BreakDue(Rested(50), 50, 2, T0), Is.True);
        }

        [Test]
        public void After_an_ad_both_matches_and_minutes_must_pass()
        {
            var s = Rested();
            AdRules.Seen(s, true, T0);
            for (int i = 0; i < 2; i++) AdRules.MatchDone(s);
            Assert.That(AdRules.BreakDue(s, 50, 5, T0 + 3600), Is.False, "two matches only");
            AdRules.MatchDone(s);
            Assert.That(AdRules.BreakDue(s, 50, 5, T0 + AdRules.SecondsBetween - 1), Is.False, "too soon");
            Assert.That(AdRules.BreakDue(s, 50, 5, T0 + AdRules.SecondsBetween), Is.True);
        }

        [Test]
        public void Watching_for_a_prize_puts_the_after_match_ad_off()
        {
            var s = Rested();
            Assert.That(AdRules.BreakDue(s, 50, 5, T0), Is.True);
            AdRules.Seen(s, false, T0);
            Assert.That(s.Breaks, Is.Zero);
            Assert.That(AdRules.BreakDue(s, 50, 5, T0 + 3600), Is.False);
        }

        /// <summary>A whole day of matches, one every 2.5 minutes: never more than the day's limit, always the gaps.</summary>
        [Test]
        public void A_day_of_playing_shows_few_ads([Values(5, 15, 60, 300)] int matches)
        {
            var s = new AdState();
            var at = new List<int>();
            for (int i = 1; i <= matches; i++)
            {
                long now = T0 + i * 150;
                AdRules.MatchDone(s);
                if (!AdRules.BreakDue(s, 100 + i, i, now)) continue;
                AdRules.Seen(s, true, now);
                at.Add(i);
            }
            TestContext.Progress.WriteLine($"{matches} matches: {at.Count} after-match ads, after matches {string.Join(", ", at)}");
            Assert.That(at.Count, Is.LessThanOrEqualTo(Math.Min(6, matches / 3)));
            for (int i = 1; i < at.Count; i++) Assert.That((at[i] - at[i - 1]) * 150, Is.GreaterThanOrEqualTo(AdRules.SecondsBetween));
            if (matches == 15) Assert.That(at.Count, Is.InRange(2, 4), "a usual day");
        }

        [Test]
        public void An_ad_doubles_a_matchs_own_coins_up_to_the_limit()
        {
            Assert.That(AdRules.ExtraCoins(72), Is.EqualTo(72));
            Assert.That(AdRules.ExtraCoins(5000), Is.EqualTo(AdRules.MostCoins));
            Assert.That(AdRules.ExtraCoins(-5), Is.Zero);
        }

        [Test]
        public void Supplies_are_known_beforehand_and_change_through_the_day()
        {
            var s = new AdState();
            Assert.That(AdRules.NextSupplies(s, T0).Currency, Is.EqualTo(Currency.Coins));
            AdRules.Earn(s, AdPrize.Supplies, T0);
            Assert.That(AdRules.NextSupplies(s, T0).Currency, Is.EqualTo(Currency.MetalScraps));
            Assert.That(AdRules.Supplies.Count, Is.EqualTo(AdRules.PerDay(AdPrize.Supplies)));
        }

        /// <summary>Fair to those who never watch one: a day's ads add less than the coins a day of playing leaves (690).</summary>
        [Test]
        public void A_day_of_prize_ads_is_worth_less_than_a_day_of_playing()
        {
            double Coins(Reward r) => r.Currency == Currency.Coins ? r.Amount : r.Currency == Currency.SpecialCash ? 0 : r.Amount * PerPiece(r.Currency);
            static double PerPiece(Currency c) { var pack = ShopCatalogue.Materials.First(m => m.material == c); return pack.coins / (double)pack.amount; }
            double spin = DailyRewards.Spin.Sum(e => Coins(e.reward) * e.weight / 100.0);
            double Match(bool won) => AdRules.ExtraCoins(MatchRewards.Coins(MatchMode.QuickMatch, won, false, won ? FinalBlowRating.Good : FinalBlowRating.None));
            double day = spin * AdRules.PerDay(AdPrize.Spin) + (Match(true) + Match(false)) / 2 * AdRules.PerDay(AdPrize.Coins) // half won, as in the model
                + AdRules.Supplies.Sum(Coins);
            TestContext.Progress.WriteLine($"a day's prize ads: {day:0} coins' worth (a spin {spin:0})");
            Assert.That(day, Is.LessThan(690));
        }

        [Test]
        public void An_edited_save_is_put_right()
        {
            var s = new AdState { Day = 999999, Watched = new[] { -3 }, Breaks = -1, MatchesSince = -9, LastAd = long.MaxValue };
            Assert.That(AdRules.Clean(s, T0), Is.GreaterThan(0));
            Assert.That(AdRules.Clean(s, T0), Is.Zero);
            Assert.That(AdRules.Left(s, AdPrize.Spin, T0), Is.EqualTo(2));
            s.Watched = null;
            AdRules.Clean(s, T0);
            Assert.That(s.Watched.Length, Is.EqualTo(4));
        }

        // ------------------------------------------------------------ the desk

        sealed class Kit : IAdKit
        {
            public bool Loaded = true, Throws;
            public Action<AdEvent> Report;
            public bool Ready(bool prize) => Loaded;
            public void Show(bool prize, string place, Action<AdEvent> report) { if (Throws) throw new InvalidOperationException(); Report = report; }
        }

        double _t;
        int _seen, _paid;
        readonly List<AdResult> _ended = new List<AdResult>();
        AdDesk _desk;
        Kit _kit;

        [SetUp]
        public void SetUp() { _t = 0; _seen = _paid = 0; _ended.Clear(); _desk = new AdDesk(() => _t); _kit = new Kit(); }

        bool Show(bool prize) => _desk.Show(_kit, prize, "spin", () => _seen++, () => _paid++, _ended.Add);
        void Wait(double seconds) { _t += seconds; _desk.Tick(); }
        void Check(int seen, int paid, params AdResult[] ended)
        {
            Assert.That((_seen, _paid), Is.EqualTo((seen, paid)));
            Assert.That(_ended, Is.EqualTo(ended));
            Assert.That(_desk.Busy, Is.EqualTo(ended.Length == 0));
        }

        [Test]
        public void Watched_to_the_end_pays_once()
        {
            Show(true);
            _kit.Report(AdEvent.Shown); _kit.Report(AdEvent.Earned); _kit.Report(AdEvent.Earned);
            Check(1, 1);
            _kit.Report(AdEvent.Closed); _kit.Report(AdEvent.Closed);
            Check(1, 1, AdResult.Watched);
        }

        [Test]
        public void Closed_early_pays_nothing()
        {
            Show(true);
            _kit.Report(AdEvent.Shown); _kit.Report(AdEvent.Closed);
            Check(1, 0);
            Wait(AdDesk.Lag);
            Check(1, 0, AdResult.ClosedEarly);
        }

        [Test]
        public void A_prize_reported_after_closing_is_paid()
        {
            Show(true);
            _kit.Report(AdEvent.Shown); _kit.Report(AdEvent.Closed);
            Wait(1);
            _kit.Report(AdEvent.Earned);
            Check(1, 1, AdResult.Watched);
        }

        [Test]
        public void A_prize_reported_long_after_is_still_paid_once_and_the_game_not_ended_twice()
        {
            Show(true);
            _kit.Report(AdEvent.Shown); _kit.Report(AdEvent.Closed);
            Wait(5);
            _kit.Report(AdEvent.Earned); _kit.Report(AdEvent.Earned);
            Check(1, 1, AdResult.ClosedEarly);
        }

        [Test]
        public void An_ad_that_never_comes_up_gives_the_game_back([Values] bool prize)
        {
            Show(prize);
            Wait(AdDesk.ComeUp - 0.1);
            Check(0, 0);
            Wait(0.2);
            Check(0, 0, AdResult.Failed);
        }

        [Test]
        public void A_kit_that_forgets_to_report_gives_the_game_back()
        {
            Show(false);
            _kit.Report(AdEvent.Shown);
            Wait(60);
            Check(1, 0);
            _desk.Back(); // the player is looking at the game again
            Wait(AdDesk.Lag);
            Check(1, 0, AdResult.Failed);
        }

        [Test]
        public void A_kit_with_no_ad_or_an_error_gives_the_game_back_at_once()
        {
            _kit.Loaded = false;
            Show(true);
            _kit.Loaded = true;
            _kit.Throws = true;
            Show(false);
            Check(0, 0, AdResult.Failed, AdResult.Failed);
        }

        [Test]
        public void One_at_a_time_and_an_old_report_does_not_end_the_next_ad()
        {
            Show(false);
            Assert.That(Show(true), Is.False);
            var old = _kit.Report;
            Wait(AdDesk.ComeUp);
            Show(true);
            old(AdEvent.Closed);
            Assert.That(_desk.Busy, Is.True);
            Assert.That(_ended.Count, Is.EqualTo(1));
        }

        [Test]
        public void The_ad_after_a_match_never_pays()
        {
            Show(false);
            _kit.Report(AdEvent.Shown); _kit.Report(AdEvent.Earned); _kit.Report(AdEvent.Closed);
            Check(1, 0, AdResult.Watched);
        }
    }
}
