using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Daily rewards, the spin's odds, fusion and persistent damage (Phase 7 hub screens).</summary>
    [TestFixture]
    public class RewardsTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        const long T0 = 20_000 * Day + 3600; // some UTC day, 01:00

        [Test]
        public void Login_reward_once_per_day_and_streak_runs_through_the_week_then_restarts()
        {
            var s = new DailyRewards.LoginState();
            for (int d = 0; d < 8; d++)
            {
                Assert.That(DailyRewards.Claim(s, T0 + d * Day, out var r), Is.True, $"day {d}");
                Assert.That(s.Streak, Is.EqualTo(d % 7 + 1));
                Assert.That(r.Amount, Is.EqualTo(DailyRewards.Calendar[d % 7].Amount));
                Assert.That(DailyRewards.Claim(s, T0 + d * Day + 3600, out _), Is.False, "only once a day");
            }
        }

        [Test]
        public void Missing_a_day_restarts_the_calendar()
        {
            var s = new DailyRewards.LoginState();
            DailyRewards.Claim(s, T0, out _);
            DailyRewards.Claim(s, T0 + Day, out _);
            Assert.That(s.Streak, Is.EqualTo(2));
            DailyRewards.Claim(s, T0 + 3 * Day, out _);
            Assert.That(s.Streak, Is.EqualTo(1));
        }

        [Test]
        public void Spin_odds_add_to_100_and_rolls_follow_them()
        {
            Assert.That(DailyRewards.Spin.Sum(e => e.weight), Is.EqualTo(100));
            var counts = new int[DailyRewards.Spin.Count];
            const int n = 100_000;
            for (uint i = 1; i <= n; i++) counts[DailyRewards.Roll(i)]++;
            for (int i = 0; i < counts.Length; i++)
                Assert.That(counts[i] / (double)n, Is.EqualTo(DailyRewards.Spin[i].weight / 100.0).Within(0.01), $"segment {i}");
        }

        [Test]
        public void Free_spin_once_per_day()
        {
            var s = new DailyRewards.LoginState();
            Assert.That(DailyRewards.FreeSpin(s, T0, 7, out int seg), Is.True);
            Assert.That(seg, Is.InRange(0, DailyRewards.Spin.Count - 1));
            Assert.That(DailyRewards.FreeSpin(s, T0 + 60, 8, out _), Is.False);
            Assert.That(DailyRewards.FreeSpin(s, T0 + Day, 8, out _), Is.True);
        }

        [Test]
        public void Half_of_the_fight_damage_persists()
        {
            Assert.That(Persistence.AfterMatch(1f, 0.3f), Is.EqualTo(0.65f).Within(1e-5f));
            Assert.That(Persistence.AfterMatch(0.8f, 0f), Is.EqualTo(0.4f).Within(1e-5f), "knocked out loses half its remaining condition");
            Assert.That(Persistence.AfterMatch(0.6f, 0.6f), Is.EqualTo(0.6f), "no damage, no change");
        }

        static AddOnInstance Item(string id, string def) => new AddOnInstance { InstanceId = id, DefId = def };

        [Test]
        public void Fusion_needs_two_identical_free_items_and_gives_the_next_tier()
        {
            var a = Item("a", "chainsaw_t0");
            var b = Item("b", "chainsaw_t0");
            var robots = new List<RobotInstance> { new RobotInstance { InstanceId = "r", DefId = "brawler_bolt" } };
            Assert.That(Fusion.CanFuse(a, b, robots), Is.EqualTo(Fusion.Check.Ok));
            Assert.That(Fusion.ResultId(a.DefId), Is.EqualTo("chainsaw_t1"));
            Assert.That(GameData.AddOnById(Fusion.ResultId(a.DefId)).Tier, Is.EqualTo(Tier.Uncommon));
            Assert.That(Fusion.CanFuse(a, Item("c", "blade_t0"), robots), Is.EqualTo(Fusion.Check.NotIdentical));
            Assert.That(Fusion.CanFuse(a, a, robots), Is.EqualTo(Fusion.Check.SameItem));
            robots[0].AddOnIds = new[] { "b", null };
            Assert.That(Fusion.CanFuse(a, b, robots), Is.EqualTo(Fusion.Check.Fitted), "never consume a fitted item");
            Assert.That(Fusion.CanFuse(Item("x", "shield_front_t5"), Item("y", "shield_front_t5"), new List<RobotInstance>()), Is.EqualTo(Fusion.Check.MaxTier));
            Assert.That(Fusion.Cost(Tier.Common)[Currency.Coins], Is.LessThan(Fusion.Cost(Tier.Rare)[Currency.Coins]));
        }
    }
}
