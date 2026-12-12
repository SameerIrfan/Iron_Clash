using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Level, achievement, first-win-of-the-day and win-streak rewards (Milestones).</summary>
    [TestFixture]
    public class MilestoneTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        const long T0 = 20_000 * Day + 3600;

        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        [Test]
        public void Every_new_level_pays_coins_that_grow_one_special_cash_and_every_fifth_pays_more()
        {
            Assert.That(Milestones.ForLevel(1), Is.Empty, "the first level is where everybody starts");
            Assert.That(Milestones.ForLevel(2).Select(r => r.Currency), Is.EquivalentTo(new[] { Currency.Coins, Currency.SpecialCash }));
            Assert.That(Milestones.ForLevel(7).First(r => r.Currency == Currency.SpecialCash).Amount, Is.EqualTo(1), "one Special Cash a level");
            long Coins(int level) => Milestones.ForLevel(level).First(r => r.Currency == Currency.Coins).Amount;
            Assert.That(Coins(3), Is.GreaterThan(Coins(2)));
            Assert.That(Coins(12), Is.GreaterThan(Coins(11)));
            foreach (int big in new[] { 5, 10, 25 })
            {
                var list = Milestones.ForLevel(big);
                Assert.That(list.Select(r => r.Currency), Is.EquivalentTo(new[] { Currency.Coins, Currency.SpecialCash, Currency.MetalScraps, Currency.GearComponents }), $"level {big}");
                Assert.That(list.All(r => r.Amount > 0));
            }
            Assert.That(Milestones.ForLevel(6).Count, Is.EqualTo(2));
        }

        [Test]
        public void Every_achievement_pays_something_once()
        {
            foreach (var a in Achievements.All)
                Assert.That(Milestones.ForAchievement(a.Id).Amount, Is.GreaterThan(0), a.Id);
            Assert.That(Milestones.ForAchievement("no_such").Amount, Is.Zero);
            Assert.That(Milestones.ForAchievement(null).Amount, Is.Zero);
        }

        [Test]
        public void Easy_achievements_pay_coins_medium_add_materials_and_hard_pay_special_cash_and_an_item()
        {
            foreach (var a in Achievements.All)
            {
                var pay = Milestones.AchievementCurrencies(a.Id);
                bool item = Milestones.AchievementItem(a.Id, out var kind, out var id);
                switch (a.Difficulty)
                {
                    case Difficulty.Easy:
                        Assert.That(pay.Any(r => r.Currency == Currency.Coins), a.Id);
                        Assert.That(pay.Any(r => r.Currency == Currency.SpecialCash) || item, Is.False, a.Id);
                        break;
                    case Difficulty.Medium:
                        Assert.That(pay.Count, Is.EqualTo(2), a.Id + ": coins (or cores) and materials");
                        Assert.That(item, Is.False, a.Id);
                        break;
                    default:
                        Assert.That(pay.Any(r => r.Currency == Currency.SpecialCash), a.Id);
                        Assert.That(item, a.Id + " pays an item");
                        if (kind == ItemKind.AddOn) Assert.That(GameData.AddOnById(id).Kind, Is.EqualTo(AddOnKind.Weapon), a.Id);
                        else Assert.That(PartCatalogue.ById(id).Compatible().Count, Is.EqualTo(GameData.Robots.Count), a.Id + ": a part that fits every robot");
                        break;
                }
            }
            Assert.That(Achievements.All.Count(a => a.Difficulty == Difficulty.Hard), Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void The_first_win_of_each_day_pays_double_once()
        {
            long last = -1;
            var first = Milestones.ForMatch(MatchMode.QuickMatch, true, false, 145, 1, ref last, T0);
            Assert.That(first.FirstWin, Is.EqualTo(145));
            Assert.That(last, Is.EqualTo(DailyRewards.Day(T0)));
            Assert.That(Milestones.ForMatch(MatchMode.QuickMatch, true, false, 145, 1, ref last, T0 + 600).FirstWin, Is.Zero, "once a day");
            Assert.That(Milestones.ForMatch(MatchMode.QuickMatch, true, false, 120, 1, ref last, T0 + Day).FirstWin, Is.EqualTo(120), "again the next day");
        }

        [Test]
        public void Losses_practice_and_leaving_pay_no_extras_and_keep_the_first_win_open()
        {
            long last = -1;
            Assert.That(Milestones.ForMatch(MatchMode.QuickMatch, false, false, 40, 0, ref last, T0).Total, Is.Zero);
            Assert.That(Milestones.ForMatch(MatchMode.Practice, true, false, 0, 5, ref last, T0).Total, Is.Zero);
            Assert.That(Milestones.ForMatch(MatchMode.Friendly, true, false, 20, 5, ref last, T0).Total, Is.Zero);
            Assert.That(Milestones.ForMatch(MatchMode.QuickMatch, true, true, 0, 5, ref last, T0).Total, Is.Zero);
            Assert.That(last, Is.EqualTo(-1), "still open");
            Assert.That(Milestones.ForMatch(MatchMode.BotBackfill, true, false, 87, 1, ref last, T0).FirstWin, Is.EqualTo(87), "the AI share is already in the match's coins");
        }

        [Test]
        public void Wins_in_a_row_pay_a_bonus_from_the_third_up_to_a_limit()
        {
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 1), Is.Zero);
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 2), Is.Zero);
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 3), Is.EqualTo(20));
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 4), Is.EqualTo(30));
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 11), Is.EqualTo(100));
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 40), Is.EqualTo(100), "capped");
            Assert.That(Milestones.StreakBonus(MatchMode.BotBackfill, 3), Is.EqualTo(12), "a share against the AI, like the match's coins");
            Assert.That(Milestones.StreakBonus(MatchMode.Practice, 9), Is.Zero);
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, -4), Is.Zero, "losses in a row");
        }

        [Test]
        public void The_tuning_file_changes_the_rewards()
        {
            Assert.That(Tuning.Apply("level.coins = 200\nachievement.first_win = 500\nfirst_win.extra = 0.5\nstreak.max_coins = 40", out var problem), Is.True, problem);
            Assert.That(Milestones.ForLevel(2)[0].Amount, Is.EqualTo(220));
            Assert.That(Milestones.ForAchievement("first_win"), Is.EqualTo(new Reward(Currency.Coins, 500)));
            Assert.That(Milestones.ForAchievement("fusion").Currency, Is.EqualTo(Currency.WeaponCores), "the kind of reward stays");
            long last = -1;
            Assert.That(Milestones.ForMatch(MatchMode.QuickMatch, true, false, 100, 1, ref last, T0).FirstWin, Is.EqualTo(50));
            Assert.That(Milestones.StreakBonus(MatchMode.QuickMatch, 9), Is.EqualTo(40));
            Tuning.Reset();
            Assert.That(Milestones.ForAchievement("first_win").Amount, Is.EqualTo(150));
        }
    }
}
