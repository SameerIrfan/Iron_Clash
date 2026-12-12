using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>
    /// The pay-to-win check (GDD principle 10, gate G7): everything that changes a fight can be had for coins, and coins come
    /// from playing. README.md, Appendix F explains it; these tests keep it true.
    /// </summary>
    [TestFixture]
    public class PayToWinTests
    {
        /// <summary>Coins a day after repairs, the lowest day of the economy model's 30 (Docs/economy/repair-sim.csv, scenario C, day 30).</summary>
        const long CoinsPerDay = 690;
        const long StartingCoins = 1500;

        static long Price(IReadOnlyDictionary<Currency, long> cost)
        {
            long coins = 0;
            foreach (var c in cost)
            {
                if (c.Key == Currency.Coins) { coins += c.Value; continue; }
                long m = ShopCatalogue.MaterialCoins(c.Key, c.Value);
                Assert.That(m, Is.GreaterThan(0), $"{c.Key} cannot be had for coins");
                coins += m;
            }
            return coins;
        }

        static long FullUpgrade(Tier tier)
        {
            long coins = 0;
            for (int level = 0; level < Upgrades.MaxLevel(tier); level++)
                coins += Upgrades.CoinCost(tier, level) + Price(Upgrades.MaterialCost(tier, level));
            return coins;
        }

        /// <summary>A copy of an add-on at a tier, every part of it bought: two of the tier below and the fusion.</summary>
        static long AddOn(AddOnDef common, Tier tier) =>
            tier == Tier.Common ? ShopCatalogue.AddOnPrice(common) : 2 * AddOn(common, tier - 1) + Price(Fusion.Cost(tier - 1));

        [Test]
        public void Every_robot_and_every_level_of_it_can_be_had_for_coins()
        {
            foreach (var r in GameData.Robots)
            {
                Assert.That(ShopCatalogue.RobotPrice(r), Is.GreaterThan(0), r.Name);
                long full = FullUpgrade(r.Tier);
                TestContext.Progress.WriteLine($"{r.Name} ({r.Tier}): {ShopCatalogue.RobotPrice(r):N0} coins, all {Upgrades.MaxLevel(r.Tier)} upgrades {full:N0} ({full / (double)CoinsPerDay:0} days)");
            }
        }

        [Test]
        public void Every_add_on_at_every_tier_can_be_had_for_coins()
        {
            foreach (var a in GameData.AllAddOns())
            {
                var costs = Enumerable.Range(0, (int)Tier.Mythic + 1).Select(t => AddOn(a, (Tier)t)).ToList();
                Assert.That(costs, Is.Ordered.Ascending);
                TestContext.Progress.WriteLine($"{a.Name}: " + string.Join(", ", costs.Select((c, t) => $"{(Tier)t} {c:N0}")));
            }
        }

        [Test]
        public void Special_cash_buys_nothing_that_changes_a_fight()
        {
            foreach (var r in GameData.Robots)
                for (int level = 0; level < Upgrades.MaxLevel(r.Tier); level++)
                    Assert.That(Upgrades.MaterialCost(r.Tier, level).Keys, Has.None.EqualTo(Currency.SpecialCash));
            for (var t = Tier.Common; t < Tier.Mythic; t++)
                Assert.That(Fusion.Cost(t).Keys, Has.None.EqualTo(Currency.SpecialCash));
            Assert.That(ShopCatalogue.Materials.Select(m => m.material), Has.None.EqualTo(Currency.SpecialCash));
        }

        /// <summary>
        /// The unlock days the economy model assumes, bought from what its player has by then (coin_balance on that day in
        /// Docs/economy/repair-sim.csv, scenario C, which starts with 500 coins), with a quarter left for upgrades.
        /// </summary>
        [TestCase(2741, "jugg_anvil")]
        [TestCase(7779, "jugg_anvil", "brawler_riveter")]
        [TestCase(13809, "jugg_anvil", "brawler_riveter", "jugg_bulwark")]
        public void Robots_come_on_schedule(long balance, params string[] robots)
        {
            long coins = balance - 500 + StartingCoins;
            long spent = robots.Sum(id => ShopCatalogue.RobotPrice(GameData.Robot(id)));
            Assert.That(spent, Is.LessThanOrEqualTo(coins * 3 / 4));
        }

        [Test]
        public void The_whole_roster_takes_about_a_month_of_play()
        {
            long all = GameData.Robots.Where(r => r.Id != "brawler_bolt" && r.Id != ShopCatalogue.FirstMatchRobot).Sum(ShopCatalogue.RobotPrice);
            double days = (all - StartingCoins) / (double)CoinsPerDay;
            TestContext.Progress.WriteLine($"All robots: {all:N0} coins, {days:0} days");
            Assert.That(days, Is.InRange(14, 35));
        }

        [Test]
        public void The_second_robot_is_free_and_different()
        {
            var r = GameData.Robot(ShopCatalogue.FirstMatchRobot);
            Assert.That(r.Id, Is.Not.EqualTo(ProfileCheck.StarterRobot));
            Assert.That(r.Archetype, Is.Not.EqualTo(GameData.Robot(ProfileCheck.StarterRobot).Archetype));
        }
    }
}
