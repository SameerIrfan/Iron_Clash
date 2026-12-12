using System.Globalization;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Net;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture, NonParallelizable] // the numbers are shared by everything
    public class TuningTests
    {
        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static void Refused(string text, string because)
        {
            float health = GameData.Robot("brawler_bolt").Stats.Health;
            Assert.That(Tuning.Apply(text, out string problem), Is.False, text);
            Assert.That(problem, Does.Contain(because));
            Assert.That(GameData.Robot("brawler_bolt").Stats.Health, Is.EqualTo(health), "nothing changes");
        }

        [Test]
        public void Numbers_reach_the_game()
        {
            Assert.That(Tuning.Apply(@"
                # a comment
                robot.brawler_bolt.health = 3000   # more
                weapon.hammer.damage=110
                shield.shield_front.absorb = 0.7
                addon_weapons.share = 0.5
                arena.scrap_yard.blades_west.damage = 200
                price.robot.rare = 3000
                price.addon.heavy_weapon = 900
                price.material.metal_scraps = 250
                upgrade.coins.common = 500
                fusion.coins.common = 350
                repair.coins_per_hp.common = 0.05
                repair.damage_kept = 0.25
                match.win = 150
                match.ai_share = 0.5
                login.day1 = 120
                spin.1.percent = 20
                spin.8.percent = 12
                ", out string problem), problem);
            Assert.That(GameData.Robot("brawler_bolt").Stats.Health, Is.EqualTo(3000));
            Assert.That(GameData.Weapon(WeaponType.SledgeHammer).Damage, Is.EqualTo(110));
            Assert.That(GameData.WeaponById("hammer_t1").Damage, Is.EqualTo(110 * 1.12f).Within(0.01f));
            Assert.That(GameData.Shield(ShieldType.FrontShield).Absorb, Is.EqualTo(0.7f));
            Assert.That(SimConstants.AddOnWeaponDamage, Is.EqualTo(0.5f));
            Assert.That(Arenas.ScrapYard.Hazards.Single(h => h.Id == "blades_west").DamagePerSecond, Is.EqualTo(200));
            Assert.That(ShopCatalogue.RobotPrice(GameData.Robot("ripper_roborage")), Is.EqualTo(3000));
            Assert.That(ShopCatalogue.AddOnPrice(GameData.AddOnById("hammer_t0")), Is.EqualTo(900));
            Assert.That(ShopCatalogue.MaterialCoins(Currency.MetalScraps, 20), Is.EqualTo(250));
            Assert.That(Upgrades.CoinCost(Tier.Common, 0), Is.EqualTo(500));
            Assert.That(Fusion.Cost(Tier.Common)[Currency.Coins], Is.EqualTo(350));
            Assert.That(Persistence.AfterMatch(1f, 0f), Is.EqualTo(0.75f));
            Assert.That(MatchRewards.Coins(MatchMode.QuickMatch, true, false, FinalBlowRating.None), Is.EqualTo(150));
            Assert.That(MatchRewards.Coins(MatchMode.BotBackfill, true, false, FinalBlowRating.None), Is.EqualTo(75));
            Assert.That(DailyRewards.Calendar[0].Amount, Is.EqualTo(120));
            Assert.That(DailyRewards.Spin[7].weight, Is.EqualTo(12));
            Assert.That(Tuning.Changed, Is.EqualTo(17));

            var s = Simulation.CreateMatch(Arenas.ScrapYard, RobotLoadout.For(GameData.Robot("brawler_bolt")), RobotLoadout.For(GameData.Robot("jugg_anvil")), 1);
            Assert.That(s.Robots[0].Health, Is.EqualTo(3000).Within(0.01f));
        }

        [Test]
        public void A_new_text_replaces_the_old_one_and_reset_undoes_it()
        {
            Tuning.Apply("match.win = 150\nmatch.loss = 50", out _);
            Assert.That(Tuning.Apply("match.loss = 60", out _));
            Assert.That(MatchRewards.Coins(MatchMode.QuickMatch, true, false, FinalBlowRating.None), Is.EqualTo(120));
            Assert.That(MatchRewards.Coins(MatchMode.QuickMatch, false, false, FinalBlowRating.None), Is.EqualTo(60));
            Tuning.Reset();
            Assert.That(Tuning.Changed, Is.Zero);
            Assert.That(MatchRewards.Coins(MatchMode.QuickMatch, false, false, FinalBlowRating.None), Is.EqualTo(40));
        }

        [Test]
        public void Any_mistake_refuses_the_whole_text()
        {
            const string good = "robot.brawler_bolt.health = 3000\n";
            Refused(good + "robot.bolt.health = 2800", "line 2: there is no number 'robot.bolt.health'");
            Refused(good + "robot.brawler_bolt.health = 2800", "set twice");
            Refused(good + "match.win = 120 coins", "not a number");
            Refused(good + "match.win", "not a number");
            Refused(good + "match.win = 120,5", "not a number");
            Refused(good + "match.win = 120.5", "whole");
            Refused(good + "robot.brawler_bolt.speed = NaN", "must be");
            Refused(good + "robot.brawler_bolt.speed = Infinity", "must be");
            Refused(good + "robot.brawler_bolt.speed = -5.8", "must be 2.9 to 11.6");
            Refused("robot.brawler_bolt.health = 27000", "must be 1350 to 5400");
            Refused(good + "shield.shield_wrap.absorb = 1", "must be");
            Refused(good + "weapon.hammer.energy_cost = 10", "there is no number");
            Refused(good + "spin.1.percent = 31", "add up to 101, not 100");
            Refused(null, "no text");
            Refused(good + new string('#', 70000), "too long");
        }

        [Test]
        public void Every_number_is_in_range_and_can_be_set_to_its_limits()
        {
            foreach (var n in Tuning.Numbers)
            {
                Assert.That(n.BuiltIn, Is.InRange(n.Min, n.Max), n.Key);
                Assert.That(n.Min, Is.LessThan(n.Max), n.Key);
                if (n.Key.EndsWith(".percent")) continue; // only together
                foreach (float v in new[] { n.Min, n.Max })
                {
                    Assert.That(Tuning.Apply($"{n.Key} = {v.ToString("R", CultureInfo.InvariantCulture)}", out string problem), problem);
                    Assert.That(n.Value, Is.EqualTo(v).Within(1e-4f * System.Math.Abs(v)), n.Key);
                }
            }
        }

        [Test]
        public void The_template_changes_nothing_until_its_lines_are_used()
        {
            string text = Tuning.Template();
            Assert.That(Tuning.Apply(text, out string problem), problem);
            Assert.That(Tuning.Changed, Is.Zero);
            string used = string.Join("\n", text.Split('\n').Where(l => l != "").Select(l => l.Substring(2).Split("   (")[0]));
            Assert.That(Tuning.Apply(used, out problem), problem);
            Assert.That(Tuning.Changed, Is.Zero, "the template shows the built-in numbers");
        }

        [Test]
        public void Texts_read_the_same_in_every_country()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.That(Tuning.Apply("﻿robot.brawler_bolt.speed = 6.1\r\nmatch.win = 130\r\n", out string problem), problem);
                Assert.That(GameData.Robot("brawler_bolt").Stats.Speed, Is.EqualTo(6.1f));
                Assert.That(Tuning.Template(), Does.Contain("robot.brawler_bolt.speed = 5.8 "));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Test]
        public void Only_fight_numbers_change_the_fingerprint()
        {
            uint built = Tuning.Fingerprint;
            Tuning.Apply("match.win = 150", out _);
            Assert.That(Tuning.Fingerprint, Is.EqualTo(built));
            foreach (var n in Tuning.Numbers.Where(n => n.InFight))
            {
                Tuning.Apply($"{n.Key} = {n.Min.ToString("R", CultureInfo.InvariantCulture)}", out _);
                Assert.That(Tuning.Fingerprint, Is.Not.EqualTo(built), n.Key);
            }
            Tuning.Reset();
            Assert.That(Tuning.Fingerprint, Is.EqualTo(built));
        }

        [Test]
        public void A_player_with_other_fight_numbers_cannot_join()
        {
            Hello Join(ulong token)
            {
                Assert.That(NetProtocol.ReadHello(NetProtocol.Hello(new Hello { Token = token, Loadout = new LoadoutSpec { Robot = "brawler_bolt" } }), out var h));
                return h;
            }

            var changed = Tuning.Apply("robot.brawler_bolt.health = 3000", out _) ? Join(1) : null;
            Tuning.Reset();
            var lobby = new NetLobby();
            var answer = new ByteReader(lobby.Hello(changed, null, 0));
            Assert.That(((PacketType)answer.U8(), answer.U64(), answer.Str()), Is.EqualTo((PacketType.Reject, 0UL, NetProtocol.NumbersDiffer)));
            Assert.That(lobby.Count, Is.Zero);

            Tuning.Apply("match.win = 150", out _); // not in the fight
            var same = Join(2);
            Tuning.Reset();
            Assert.That((PacketType)lobby.Hello(same, null, 0)[0], Is.EqualTo(PacketType.Wait));
        }
    }
}
