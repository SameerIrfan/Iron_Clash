using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The Gauntlet: seven bots in a row, damage carried between fights, one pit stop, weekly bests and milestones.</summary>
    [TestFixture]
    public class GauntletTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        // 1 Jan 1970 was a Thursday, so day 20,000 is a Friday and day 20,003 a Monday
        const long Monday = 20_003 * Day + 3600;

        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static GauntletState Started(long now = Monday)
        {
            var s = new GauntletState();
            Gauntlet.Start(s, "brawler_bolt", now);
            return s;
        }

        static GauntletResult Win(GauntletState s, float health = 0.5f, long now = Monday) =>
            Gauntlet.Record(s, true, true, health, FinalBlowRating.Good, now);

        [Test]
        public void Weeks_start_on_monday_and_count_down_to_the_next()
        {
            Assert.That(Gauntlet.Week(Monday), Is.EqualTo(Gauntlet.Week(Monday + 6 * Day)));
            Assert.That(Gauntlet.Week(Monday + 7 * Day), Is.EqualTo(Gauntlet.Week(Monday) + 1));
            Assert.That(Gauntlet.Week(Monday - 3601), Is.EqualTo(Gauntlet.Week(Monday) - 1), "Sunday night is last week");
            Assert.That(Gauntlet.SecondsLeftInWeek(Monday), Is.EqualTo(7 * Day - 3600));
        }

        [Test]
        public void Rounds_get_harder_and_pay_more()
        {
            for (int n = 2; n <= Gauntlet.Rounds; n++)
            {
                Assert.That(Gauntlet.Round(n).PowerScale, Is.GreaterThan(Gauntlet.Round(n - 1).PowerScale));
                Assert.That(Gauntlet.Round(n).Coins, Is.GreaterThan(Gauntlet.Round(n - 1).Coins));
                Assert.That((int)Gauntlet.Round(n).Skill, Is.GreaterThanOrEqualTo((int)Gauntlet.Round(n - 1).Skill));
            }
            Assert.That(Gauntlet.Round(1).Skill, Is.EqualTo(BotDifficulty.Easy));
            Assert.That(Gauntlet.Round(Gauntlet.Rounds).Skill, Is.EqualTo(BotDifficulty.Hard));
            Assert.That(Gauntlet.Round(Gauntlet.Rounds).Final);
        }

        [Test]
        public void A_fight_pays_less_than_a_quick_match_win_on_average()
        {
            // No lasting damage, like Scrap Rumble: it must not out-earn Quick Match
            double perFight = Gauntlet.FullRunCoins() / (double)Gauntlet.Rounds;
            Assert.That(perFight, Is.LessThan(MatchRewards.Coins(MatchMode.BotBackfill, true, false, FinalBlowRating.None)));
            Assert.That(MatchRewards.Coins(MatchMode.Gauntlet, true, false, FinalBlowRating.Perfect), Is.Zero, "paid by round, not as a match");
            Assert.That(MatchRewards.AppliesPersistentDamage(MatchMode.Gauntlet), Is.False);
        }

        [Test]
        public void A_win_pays_the_round_carries_damage_and_patches_the_robot_up()
        {
            var s = Started();
            var r = Win(s, 0.4f);
            Assert.That(r.Outcome, Is.EqualTo(GauntletOutcome.NextRound));
            Assert.That(r.Coins, Is.EqualTo(Gauntlet.Round(1).Coins));
            Assert.That(s.Round, Is.EqualTo(2));
            Assert.That(s.Health, Is.EqualTo(0.4f + Gauntlet.HealBetween).Within(1e-5f));
            Win(s, 0.95f);
            Assert.That(s.Health, Is.EqualTo(1f), "never above full");
        }

        [Test]
        public void A_loss_ends_the_run_and_keeps_the_best()
        {
            var s = Started();
            Win(s);
            Win(s);
            var r = Gauntlet.Record(s, false, false, 0f, FinalBlowRating.None, Monday);
            Assert.That(r.Outcome, Is.EqualTo(GauntletOutcome.Over));
            Assert.That(r.Coins, Is.Zero);
            Assert.That(r.Cleared, Is.EqualTo(2));
            Assert.That(Gauntlet.Running(s), Is.False);
            Assert.That(s.BestRounds, Is.EqualTo(2));
            Assert.That(s.BestScore, Is.EqualTo(r.Score).And.GreaterThan(0));
            Assert.That(r.NewBest);
            // Recording again without a run does nothing
            Assert.That(Gauntlet.Record(s, true, true, 1f, FinalBlowRating.Perfect, Monday).Outcome, Is.EqualTo(GauntletOutcome.None));
        }

        [Test]
        public void Clearing_every_round_pays_all_three_milestones_once_a_week()
        {
            var s = Started();
            var paid = new List<Reward>();
            GauntletResult r = null;
            for (int i = 0; i < Gauntlet.Rounds; i++) { r = Win(s); paid.AddRange(r.Milestones); }
            Assert.That(r.Outcome, Is.EqualTo(GauntletOutcome.Cleared));
            Assert.That(s.Clears, Is.EqualTo(1));
            Assert.That(paid.Count, Is.EqualTo(Gauntlet.MilestoneCount));
            Assert.That(paid.Any(p => p.Currency == Currency.SpecialCash), "the last milestone pays Special Cash");

            // Again the same week: nothing more
            Gauntlet.Start(s, "brawler_bolt", Monday + Day);
            for (int i = 0; i < Gauntlet.Rounds; i++) Assert.That(Win(s, 0.5f, Monday + Day).Milestones, Is.Empty);

            // Next week: the milestones and the best start again
            Gauntlet.Start(s, "brawler_bolt", Monday + 7 * Day);
            Assert.That(s.BestRounds, Is.Zero);
            var again = new List<Reward>();
            for (int i = 0; i < 3; i++) again.AddRange(Win(s, 0.5f, Monday + 7 * Day).Milestones);
            Assert.That(again.Count, Is.EqualTo(1));
            Assert.That(s.AllTimeRounds, Is.EqualTo(Gauntlet.Rounds), "the all-time best stays");
        }

        [Test]
        public void The_pit_stop_works_once_a_run_and_only_when_damaged()
        {
            var s = Started();
            Assert.That(Gauntlet.PitStop(s), Is.False, "already at full health");
            Win(s, 0.2f);
            Assert.That(Gauntlet.PitStop(s));
            Assert.That(s.Health, Is.EqualTo(1f));
            Win(s, 0.2f);
            Assert.That(Gauntlet.PitStop(s), Is.False, "used");
            Gauntlet.Start(s, "brawler_bolt", Monday);
            Win(s, 0.2f);
            Assert.That(Gauntlet.PitStop(s), "a new run has its own");
        }

        [Test]
        public void Each_round_brings_a_rival_not_met_in_the_run()
        {
            var s = Started();
            var seen = new HashSet<string>();
            for (int i = 0; i < Gauntlet.Rounds; i++) Assert.That(seen.Add(Gauntlet.NextRival(s, n => 0).Id));
            Assert.That(Rivals.All.Count, Is.GreaterThanOrEqualTo(Gauntlet.Rounds));
        }

        [Test]
        public void Score_rewards_the_round_a_knockout_the_health_kept_and_the_final_blow()
        {
            Assert.That(Gauntlet.ScoreFor(3, false, 0.5f, FinalBlowRating.None), Is.EqualTo(350));
            Assert.That(Gauntlet.ScoreFor(3, true, 0.5f, FinalBlowRating.Perfect), Is.EqualTo(450));
            Assert.That(Gauntlet.ScoreFor(1, true, float.NaN, FinalBlowRating.None), Is.EqualTo(150));
        }

        [Test]
        public void Edited_saves_are_put_right()
        {
            var s = new GauntletState { Round = 99, Health = float.NaN, Milestones = 0xFF, BestRounds = -3, Runs = 2, Clears = 9, Week = 999_999, Met = null, RobotId = null, BestAtStart = 5 };
            Assert.That(Gauntlet.Clean(s, Monday), Is.GreaterThan(0));
            Assert.That(s.Round, Is.Zero);
            Assert.That(s.Health, Is.EqualTo(1f));
            Assert.That(s.Clears, Is.EqualTo(2));
            Assert.That(s.Met, Is.Not.Null);
            Assert.That(s.Week, Is.EqualTo(Gauntlet.Week(Monday)));
            Assert.That(s.Milestones, Is.Zero, "a new week");
            Assert.That(Gauntlet.Clean(s, Monday), Is.Zero, "clean stays clean");
        }

        [Test]
        public void A_save_with_negative_scores_is_put_right_without_throwing()
        {
            var s = new GauntletState { Week = Gauntlet.Week(Monday), BestScore = -40, BestAtStart = 7, AllTimeScore = -9, Score = -1, Runs = -2, Clears = -1 };
            Assert.DoesNotThrow(() => Gauntlet.Clean(s, Monday));
            Assert.That(s.BestScore, Is.Zero);
            Assert.That(s.BestAtStart, Is.Zero);
            Assert.That(s.AllTimeScore, Is.Zero);
            Assert.That(s.Runs, Is.Zero);
            Assert.That(s.Clears, Is.Zero);
            Assert.That(Gauntlet.Clean(s, Monday), Is.Zero, "clean stays clean");
        }

        [Test]
        public void Gauntlet_fights_count_for_daily_missions()
        {
            Assert.That(DailyMissions.Counts(new MatchSummary { Mode = MatchMode.Gauntlet }));
            Assert.That(DailyMissions.Counts(new MatchSummary { Mode = MatchMode.Gauntlet, Left = true }), Is.False);
        }

        [Test]
        public void Tuning_reaches_the_gauntlet()
        {
            Assert.That(Tuning.Apply("gauntlet.round1_coins = 33\ngauntlet.heal = 0.5", out string problem), problem);
            Assert.That(Gauntlet.Round(1).Coins, Is.EqualTo(33));
            Assert.That(Gauntlet.HealBetween, Is.EqualTo(0.5f));
        }
    }

    /// <summary>Robot mastery: ten ranks a robot, earned by fighting with it, each paid once, never power.</summary>
    [TestFixture]
    public class MasteryTests
    {
        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        [Test]
        public void Ranks_climb_with_points_up_to_ten()
        {
            Assert.That(Mastery.RankOf(0), Is.Zero);
            Assert.That(Mastery.RankOf(Mastery.PointsFor(1) - 1), Is.Zero);
            for (int rank = 1; rank <= Mastery.MaxRank; rank++)
            {
                Assert.That(Mastery.RankOf(Mastery.PointsFor(rank)), Is.EqualTo(rank));
                if (rank > 1) Assert.That(Mastery.PointsFor(rank) - Mastery.PointsFor(rank - 1), Is.GreaterThanOrEqualTo(Mastery.PointsFor(rank - 1) - Mastery.PointsFor(rank - 2)), "each rank takes at least as long as the last");
                Assert.That(Mastery.RewardFor(rank), Is.Not.Empty);
            }
            Assert.That(Mastery.RankOf(int.MaxValue), Is.EqualTo(Mastery.MaxRank));
            Assert.That(Mastery.Progress(Mastery.PointsFor(Mastery.MaxRank)).span, Is.Zero);
            var (into, span) = Mastery.Progress(Mastery.PointsFor(2) + 5);
            Assert.That(into, Is.EqualTo(5));
            Assert.That(span, Is.EqualTo(Mastery.PointsFor(3) - Mastery.PointsFor(2)));
        }

        [Test]
        public void Wins_knockouts_and_good_finishes_earn_more_and_losses_still_earn()
        {
            int loss = Mastery.PointsFor(new MasteryMatch());
            int win = Mastery.PointsFor(new MasteryMatch { Won = true });
            int ko = Mastery.PointsFor(new MasteryMatch { Won = true, Knockout = true });
            int perfect = Mastery.PointsFor(new MasteryMatch { Won = true, Knockout = true, FinalBlow = FinalBlowRating.Perfect });
            Assert.That(loss, Is.GreaterThan(0));
            Assert.That(new[] { loss, win, ko, perfect }, Is.Ordered.Ascending.And.Unique);
            int first = Mastery.PointsFor(new MasteryMatch { RumblePlace = 1 });
            int last = Mastery.PointsFor(new MasteryMatch { RumblePlace = 6 });
            Assert.That(first, Is.GreaterThan(last));
            Assert.That(Mastery.PointsFor(new MasteryMatch { RumblePlace = 6, RumbleKnockouts = 99 }), Is.EqualTo(last + 4 * Mastery.MaxRumbleKnockouts), "knockouts counted up to a cap");
        }

        [Test]
        public void Every_rank_is_paid_once_even_when_several_come_at_once()
        {
            var list = new List<MasteryRecord>();
            Assert.That(Mastery.Add(list, "brawler_bolt", Mastery.PointsFor(3)), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(Mastery.Add(list, "brawler_bolt", 1), Is.Empty);
            Assert.That(Mastery.Add(list, "brawler_bolt", 0), Is.Empty);
            Assert.That(Mastery.Add(list, "striker_dart", Mastery.PointsFor(1)), Is.EqualTo(new[] { 1 }), "each robot on its own");
            Assert.That(Mastery.RankOf(list, "brawler_bolt"), Is.EqualTo(3));
            Assert.That(Mastery.RankOf(list, "jugg_anvil"), Is.Zero);
            Mastery.Add(list, "brawler_bolt", int.MaxValue);
            Assert.That(list.Find(r => r.RobotId == "brawler_bolt").Points, Is.EqualTo(int.MaxValue), "no overflow");
        }

        [Test]
        public void Mastery_pays_no_power()
        {
            // Appendix F: rewards are currencies only, never an item or a number in a fight
            for (int rank = 1; rank <= Mastery.MaxRank; rank++)
                foreach (var r in Mastery.RewardFor(rank)) Assert.That(r.Amount, Is.GreaterThan(0));
        }

        [Test]
        public void Edited_saves_are_put_right()
        {
            var list = new List<MasteryRecord>
            {
                null,
                new MasteryRecord { RobotId = "no_such_robot", Points = 50 },
                new MasteryRecord { RobotId = "brawler_bolt", Points = -10, Paid = 7 },
                new MasteryRecord { RobotId = "brawler_bolt", Points = 999 },
            };
            Assert.That(Mastery.Clean(list), Is.GreaterThan(0));
            Assert.That(list.Count, Is.EqualTo(1));
            Assert.That(list[0].Points, Is.Zero);
            Assert.That(list[0].Paid, Is.Zero);
            Assert.That(Mastery.Clean(list), Is.Zero);
        }
    }
}
