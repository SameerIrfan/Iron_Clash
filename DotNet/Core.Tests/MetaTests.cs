using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Combat;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class CatalogueTests
    {
        [Test]
        public void Roster_has_eight_robots_five_addon_weapons_and_two_shields()
        {
            Assert.That(GameData.Robots.Count, Is.EqualTo(8));
            Assert.That(GameData.Robots.Select(r => r.Archetype).Distinct().Count(), Is.EqualTo(6));
            Assert.That(GameData.AddOnWeaponTypes.Count(), Is.EqualTo(5));
            Assert.That(GameData.ShieldTypes.Count(), Is.EqualTo(2));
            Assert.That(GameData.Robots.Select(r => r.Id).Distinct().Count(), Is.EqualTo(8));
        }

        [Test]
        public void Every_robot_has_a_base_weapon_and_can_fit_at_least_four_addons()
        {
            foreach (var r in GameData.Robots)
            {
                Assert.That(GameData.BaseWeapon(r), Is.Not.Null, r.Id);
                Assert.That(GameData.AllAddOns().Count(a => r.CanMount(a)), Is.GreaterThanOrEqualTo(4), r.Id);
            }
        }

        [Test]
        public void Item_ids_round_trip()
        {
            foreach (var r in GameData.Robots)
            {
                var b = GameData.BaseWeapon(r);
                Assert.That(GameData.WeaponById(b.Id).Damage, Is.EqualTo(b.Damage));
            }
            for (int tier = 0; tier < 4; tier++)
                foreach (var a in GameData.AllAddOns((Tier)tier))
                {
                    var back = GameData.AddOnById(a.Id);
                    Assert.That(back.Kind, Is.EqualTo(a.Kind));
                    Assert.That(back.Id, Is.EqualTo(a.Id));
                }
        }

        [Test]
        public void Addon_rules_two_slots_capacity_and_no_duplicates()
        {
            var bolt = GameData.Robot("brawler_bolt");
            var dart = GameData.Robot("striker_dart");
            var hammer = AddOnDef.Of(GameData.Weapon(WeaponType.SledgeHammer));
            var flamer = AddOnDef.Of(GameData.Weapon(WeaponType.Flamethrower));
            var front = AddOnDef.Of(GameData.Shield(ShieldType.FrontShield));
            var rear = AddOnDef.Of(GameData.Shield(ShieldType.WrapArmour));
            Assert.That(GameData.ValidateAddOns(bolt, new[] { hammer, front }), Is.Null);
            Assert.That(GameData.ValidateAddOns(bolt, new[] { front, rear }), Is.Null, "two shields are allowed");
            Assert.That(GameData.ValidateAddOns(bolt, new[] { hammer, flamer, front }), Is.Not.Null, "only two slots");
            Assert.That(GameData.ValidateAddOns(bolt, new[] { front, front }), Is.Not.Null, "no duplicates");
            Assert.That(GameData.ValidateAddOns(dart, new[] { hammer }), Is.Not.Null, "Dart cannot lift a heavy weapon");
        }

        [Test]
        public void Higher_tiers_hit_harder_but_not_twice_as_hard()
        {
            var common = GameData.Weapon(WeaponType.SledgeHammer, Tier.Common);
            var epic = GameData.Weapon(WeaponType.SledgeHammer, Tier.Epic);
            Assert.That(epic.Damage, Is.GreaterThan(common.Damage));
            Assert.That(epic.Damage / common.Damage, Is.LessThan(1.5f));
        }
    }

    [TestFixture]
    public class AngleTests
    {
        [TestCase(0f, 0f)]
        [TestCase(4f, 4f - 2f * (float)System.Math.PI)]
        [TestCase(-4f, -4f + 2f * (float)System.Math.PI)]
        [TestCase(9f, 9f - 2f * (float)System.Math.PI)]
        public void Wraps_into_half_open_range(float input, float expected) =>
            Assert.That(IronClash.Core.Numerics.FMath.WrapAngle(input), Is.EqualTo(expected).Within(1e-4f));

        [Test]
        public void Huge_or_invalid_angles_return_quickly()
        {
            Assert.That(IronClash.Core.Numerics.FMath.WrapAngle(1e20f), Is.InRange(-3.1416f, 3.1416f));
            Assert.That(IronClash.Core.Numerics.FMath.WrapAngle(float.PositiveInfinity), Is.EqualTo(0f));
            Assert.That(IronClash.Core.Numerics.FMath.WrapAngle(float.NaN), Is.EqualTo(0f));
        }
    }

    [TestFixture]
    public class RepairTests
    {
        static RobotInstance Robot(float condition, bool starter = false) => new RobotInstance
        {
            InstanceId = starter ? "starter-1" : "r-1", DefId = "brawler_riveter", Condition = condition, IsStarter = starter
        };

        [TestCase(1.0f, ConditionState.Operational)]
        [TestCase(0.75f, ConditionState.Operational)]
        [TestCase(0.6f, ConditionState.Damaged)]
        [TestCase(0.3f, ConditionState.HeavilyDamaged)]
        [TestCase(0.1f, ConditionState.Critical)]
        public void Condition_states(float c, ConditionState expected) => Assert.That(Condition.StateOf(c), Is.EqualTo(expected));

        [Test]
        public void Critical_robots_cannot_enter_competitive_matches()
        {
            Assert.That(Condition.CanEnterCompetitive(Robot(0.1f)), Is.False);
            Assert.That(Condition.CanEnterCompetitive(Robot(0.3f)), Is.True);
        }

        [TestCase(0.90f, 60, 180)]
        [TestCase(0.60f, 300, 600)]
        [TestCase(0.40f, 900, 1800)]
        [TestCase(0.10f, 1800, 3600)]
        public void Repair_time_follows_gdd_bands(float condition, int min, int max)
        {
            int t = Repair.DurationSeconds(Robot(condition));
            Assert.That(t, Is.InRange(min, max));
        }

        [Test]
        public void More_damage_costs_more_and_takes_longer()
        {
            Assert.That(Repair.CoinCost(Robot(0.2f)), Is.GreaterThan(Repair.CoinCost(Robot(0.8f))));
            Assert.That(Repair.DurationSeconds(Robot(0.2f)), Is.GreaterThan(Repair.DurationSeconds(Robot(0.8f))));
        }

        [Test]
        public void Starter_robot_repairs_free_and_within_two_minutes()
        {
            var starter = Robot(0.05f, starter: true);
            Assert.That(Repair.CoinCost(starter), Is.EqualTo(0));
            Assert.That(Repair.DurationSeconds(starter), Is.LessThanOrEqualTo(Repair.StarterMaxSeconds));
        }

        [Test]
        public void Workshop_uses_server_time_and_restores_full_condition()
        {
            var wallet = new Wallet();
            wallet.Apply(Transaction.Grant("seed", Currency.Coins, 10_000, "test"));
            var robot = Robot(0.5f);
            var shop = new Workshop();
            Assert.That(shop.StartRepair(robot, wallet, 1000, "tx1"), Is.EqualTo(WorkshopResult.Ok));
            int duration = shop.Jobs[0].DurationSeconds;

            Assert.That(shop.CollectFinished(new[] { robot }, 1000 + duration - 1), Is.EqualTo(0));
            Assert.That(robot.Condition, Is.EqualTo(0.5f));
            Assert.That(shop.CollectFinished(new[] { robot }, 1000 + duration), Is.EqualTo(1));
            Assert.That(robot.Condition, Is.EqualTo(1f));
        }

        [Test]
        public void One_paid_slot_but_starter_never_blocks_it()
        {
            var wallet = new Wallet();
            wallet.Apply(Transaction.Grant("seed", Currency.Coins, 100_000, "test"));
            var shop = new Workshop { Slots = 1 };
            Assert.That(shop.StartRepair(Robot(0.4f, starter: true), wallet, 0, "a"), Is.EqualTo(WorkshopResult.Ok));
            var first = new RobotInstance { InstanceId = "r-a", DefId = "jugg_anvil", Condition = 0.5f };
            var second = new RobotInstance { InstanceId = "r-b", DefId = "striker_dart", Condition = 0.5f };
            Assert.That(shop.StartRepair(first, wallet, 0, "b"), Is.EqualTo(WorkshopResult.Ok));
            Assert.That(shop.StartRepair(second, wallet, 0, "c"), Is.EqualTo(WorkshopResult.NoFreeSlot));
        }

        [Test]
        public void Repair_fails_without_enough_coins_and_charges_nothing()
        {
            var wallet = new Wallet();
            wallet.Apply(Transaction.Grant("seed", Currency.Coins, 1, "test"));
            var shop = new Workshop();
            Assert.That(shop.StartRepair(Robot(0.1f), wallet, 0, "x"), Is.EqualTo(WorkshopResult.NotEnoughCoins));
            Assert.That(wallet.Get(Currency.Coins), Is.EqualTo(1));
            Assert.That(shop.Jobs, Is.Empty);
        }

        [Test]
        public void Skips_shorten_remaining_time()
        {
            var job = new RepairJob { StartUnix = 0, DurationSeconds = 1800 };
            Assert.That(job.RemainingSeconds(0), Is.EqualTo(1800));
            job.SkippedSeconds = Repair.AdSpeedUpSeconds(job.DurationSeconds);
            Assert.That(job.RemainingSeconds(0), Is.EqualTo(900));
            Assert.That(Repair.SpeedUpCashCost(900), Is.EqualTo(3));
        }
    }

    [TestFixture]
    public class UpgradeTests
    {
        [Test]
        public void Max_level_grows_with_tier()
        {
            Assert.That(Upgrades.MaxLevel(Tier.Common), Is.EqualTo(5));
            Assert.That(Upgrades.MaxLevel(Tier.Epic), Is.GreaterThan(Upgrades.MaxLevel(Tier.Rare)));
        }

        [Test]
        public void Costs_rise_with_level()
        {
            for (int l = 0; l < 10; l++)
                Assert.That(Upgrades.CoinCost(Tier.Rare, l + 1), Is.GreaterThan(Upgrades.CoinCost(Tier.Rare, l)));
        }

        [Test]
        public void Upgrades_improve_stats()
        {
            var def = GameData.Robot("brawler_bolt");
            Assert.That(Upgrades.EffectiveStats(def, 5).Health, Is.GreaterThan(def.Stats.Health));
        }
    }

    [TestFixture]
    public class EconomyTests
    {
        [Test]
        public void Same_transaction_never_pays_twice()
        {
            var w = new Wallet();
            var tx = Transaction.Grant("match-123", Currency.Coins, 120, "win");
            Assert.That(w.Apply(tx), Is.EqualTo(TransactionResult.Applied));
            Assert.That(w.Apply(tx), Is.EqualTo(TransactionResult.AlreadyApplied));
            Assert.That(w.Get(Currency.Coins), Is.EqualTo(120));
        }

        [Test]
        public void Balances_never_go_negative()
        {
            var w = new Wallet();
            Assert.That(w.Apply(Transaction.Spend("s", Currency.Coins, 1, "x")), Is.EqualTo(TransactionResult.Insufficient));
            Assert.That(w.Get(Currency.Coins), Is.EqualTo(0));
        }

        [Test]
        public void Reward_rules()
        {
            Assert.That(MatchRewards.Coins(MatchMode.Practice, true, false, FinalBlowRating.Perfect), Is.EqualTo(0));
            Assert.That(MatchRewards.Coins(MatchMode.QuickMatch, true, false, FinalBlowRating.Perfect), Is.EqualTo(170));
            Assert.That(MatchRewards.Coins(MatchMode.BotBackfill, true, false, FinalBlowRating.None), Is.EqualTo(72));
            Assert.That(MatchRewards.Coins(MatchMode.Friendly, true, false, FinalBlowRating.None, 4), Is.EqualTo(20));
            Assert.That(MatchRewards.Coins(MatchMode.Friendly, true, false, FinalBlowRating.None, 5), Is.EqualTo(0));
            Assert.That(MatchRewards.AppliesPersistentDamage(MatchMode.Friendly), Is.False);
            Assert.That(MatchRewards.AppliesPersistentDamage(MatchMode.QuickMatch), Is.True);
        }
    }

    [TestFixture]
    public class MatchmakingTests
    {
        static RobotInstance Mine(string id, int level, float condition = 1f) => new RobotInstance { InstanceId = "me", DefId = id, Level = level, Condition = condition };

        [Test]
        public void A_bot_is_built_to_the_players_power()
        {
            foreach (var def in GameData.Robots)
                foreach (int level in new[] { 0, Upgrades.MaxLevel(def.Tier) / 2 })
                    for (int seed = 0; seed < 20; seed++)
                    {
                        var rnd = new System.Random(seed);
                        var me = Mine(def.Id, level);
                        int power = PowerRating.Of(me, new AddOnInstance { DefId = "shield_front_t0" });
                        var bot = BotOpponent.Build(def, 1, power, rnd.Next);
                        Assert.That(bot.Robot.DefId, Is.Not.EqualTo(def.Id));
                        Assert.That(bot.Robot.Level, Is.InRange(0, Upgrades.MaxLevel(bot.Robot.Def.Tier)));
                        Assert.That(bot.Robot.Condition, Is.InRange(BotOpponent.WorstCondition, 1f));
                        Assert.That(bot.AddOns.Count, Is.EqualTo(1));
                        Assert.That(GameData.ValidateAddOns(bot.Robot.Def, bot.AddOns.ConvertAll(GameData.AddOnById)), Is.Null);
                        Assert.That(bot.Power, Is.InRange(power * 0.75f, power * 1.2f), $"{def.Id} level {level} met {bot.Robot.DefId} level {bot.Robot.Level}");
                    }
        }

        [Test]
        public void A_quick_match_is_about_even_whatever_the_robot()
        {
            // Bots play each robot, bare and with add-ons, against the opponents built for its rating. When the rating counted
            // damage and health on paper, RoboRage won 7 in 100 of these and Dart 79 (23 Dec 2026)
            var rates = GameData.Robots.AsParallel().Select(def =>
            {
                float score = 0f;
                const int fights = 160;
                var can = GameData.AllAddOns().Where(def.CanMount).ToList();
                for (int i = 0; i < fights; i++)
                {
                    var rnd = new System.Random(def.Id.Length * 1000 + i);
                    var set = can.OrderBy(_ => rnd.Next()).Take(i % 3).ToArray();
                    int power = PowerRating.Of(Mine(def.Id, i % 5), set.Select(x => new AddOnInstance { DefId = x.Id }).ToArray());
                    var bot = BotOpponent.Build(def, set.Length, power, rnd.Next);
                    var me = RobotLoadout.For(def, set);
                    me.RobotLevel = me.PrimaryLevel = i % 5;
                    var foe = RobotLoadout.For(bot.Robot.Def, bot.AddOns.Select(GameData.AddOnById).ToArray());
                    foe.RobotLevel = foe.PrimaryLevel = bot.Robot.Level;
                    foe.Condition = bot.Robot.Condition;
                    var s = Simulation.CreateMatch(Arenas.All[i / 3 % Arenas.All.Count], me, foe, (uint)i + 1u);
                    BotBrain a = new BotBrain(0, BotDifficulty.Normal, (uint)i * 31u + 5u), b = new BotBrain(1, BotDifficulty.Normal, (uint)i * 57u + 9u);
                    for (int t = 0; t < 400 * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, a.Think(s), b.Think(s));
                    score += s.Winner == 0 ? 1f : s.Winner < 0 ? 0.5f : 0f;
                }
                return (def.Name, rate: score / fights);
            }).ToList();
            foreach (var (name, rate) in rates) TestContext.Out.WriteLine($"{name}: {rate:0%}");
            foreach (var (name, rate) in rates) Assert.That(rate, Is.InRange(0.33f, 0.70f), name);
        }

        [Test]
        public void A_quick_match_is_about_even_whatever_the_pair_of_add_ons()
        {
            // The same for every pair of add-ons, over the robots that can carry it. Rated as one and one, a hammer with flames won
            // 78 in 100 and flames with a chainsaw 34 (23 Dec 2026)
            var kinds = GameData.AllAddOns().ToList();
            var pairs = (from i in Enumerable.Range(0, kinds.Count) from k in Enumerable.Range(i + 1, kinds.Count - i - 1) select (a: kinds[i], b: kinds[k])).ToList();
            Assert.That(pairs.Count, Is.EqualTo(21));
            var rates = pairs.AsParallel().Select(p =>
            {
                float score = 0f;
                const int fights = 128;
                var robots = GameData.Robots.Where(r => r.CanMount(p.a) && r.CanMount(p.b)).ToList();
                for (int i = 0; i < fights; i++)
                {
                    var def = robots[i % robots.Count];
                    var rnd = new System.Random(i * 31 + 7);
                    int power = PowerRating.Of(Mine(def.Id, i % 5), new AddOnInstance { DefId = p.a.Id }, new AddOnInstance { DefId = p.b.Id });
                    var bot = BotOpponent.Build(def, 2, power, rnd.Next);
                    var me = RobotLoadout.For(def, p.a, p.b);
                    me.RobotLevel = me.PrimaryLevel = i % 5;
                    var foe = RobotLoadout.For(bot.Robot.Def, bot.AddOns.Select(GameData.AddOnById).ToArray());
                    foe.RobotLevel = foe.PrimaryLevel = bot.Robot.Level;
                    foe.Condition = bot.Robot.Condition;
                    var s = Simulation.CreateMatch(Arenas.All[i / 3 % Arenas.All.Count], me, foe, (uint)i + 1u);
                    BotBrain a = new BotBrain(0, BotDifficulty.Normal, (uint)i * 31u + 5u), b = new BotBrain(1, BotDifficulty.Normal, (uint)i * 57u + 9u);
                    for (int t = 0; t < 400 * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, a.Think(s), b.Think(s));
                    score += s.Winner == 0 ? 1f : s.Winner < 0 ? 0.5f : 0f;
                }
                return (name: p.a.Name + " + " + p.b.Name, rate: score / fights);
            }).ToList();
            foreach (var (name, rate) in rates) TestContext.Out.WriteLine($"{name}: {rate:0%}");
            foreach (var (name, rate) in rates) Assert.That(rate, Is.InRange(0.35f, 0.72f), name);
        }

        [Test]
        public void A_bot_gets_stronger_with_the_player()
        {
            float Average(int level)
            {
                float sum = 0f;
                for (int seed = 0; seed < 30; seed++)
                    sum += BotOpponent.Build(GameData.Robot("brawler_bolt"), 2, PowerRating.Of(Mine("brawler_bolt", level)), new System.Random(seed).Next).Power;
                return sum / 30f;
            }
            Assert.That(Average(5), Is.GreaterThan(Average(0)));
        }

        [Test]
        public void Bots_go_easy_on_beginners_and_losers_and_hard_on_winners()
        {
            Assert.That(BotOpponent.Skill(0, 0), Is.EqualTo(BotDifficulty.Easy));
            Assert.That(BotOpponent.Skill(1, 1), Is.EqualTo(BotDifficulty.Easy));
            Assert.That(BotOpponent.Skill(2, 0), Is.EqualTo(BotDifficulty.Normal));
            Assert.That(BotOpponent.Skill(20, -2), Is.EqualTo(BotDifficulty.Easy));
            Assert.That(BotOpponent.Skill(20, 2), Is.EqualTo(BotDifficulty.Normal));
            Assert.That(BotOpponent.Skill(20, 3), Is.EqualTo(BotDifficulty.Hard));
        }

        static MatchTicket T(string id, int skill, int power, double at, string region = "eu") =>
            new MatchTicket { PlayerId = id, Skill = skill, Power = power, EnqueuedAt = at, Region = region };

        [Test]
        public void Similar_players_match_immediately()
        {
            var mm = new Matchmaker();
            mm.Enqueue(T("a", 1000, 2000, 0));
            mm.Enqueue(T("b", 1040, 2050, 0));
            var pairs = mm.Tick(1);
            Assert.That(pairs.Count, Is.EqualTo(1));
            Assert.That(pairs[0].IsBotMatch, Is.False);
            Assert.That(mm.Count, Is.EqualTo(0));
        }

        [Test]
        public void New_player_is_not_matched_with_heavily_upgraded_opponent_at_first()
        {
            var mm = new Matchmaker();
            mm.Enqueue(T("new", 1000, 1500, 0));
            mm.Enqueue(T("vet", 1000, 3000, 0));
            Assert.That(mm.Tick(2), Is.Empty);
        }

        [Test]
        public void Bot_backfill_after_twenty_seconds()
        {
            var mm = new Matchmaker();
            mm.Enqueue(T("lonely", 1000, 2000, 0));
            Assert.That(mm.Tick(19), Is.Empty);
            var pairs = mm.Tick(20);
            Assert.That(pairs.Single().IsBotMatch);
            Assert.That(pairs.Single().BotPower, Is.EqualTo(2000));
        }

        [Test]
        public void Other_regions_only_after_waiting()
        {
            var mm = new Matchmaker();
            mm.Enqueue(T("a", 1000, 2000, 0, "eu"));
            mm.Enqueue(T("b", 1000, 2000, 0, "asia"));
            Assert.That(mm.Tick(5), Is.Empty);
            Assert.That(mm.Tick(13).Count, Is.EqualTo(1));
        }

        [Test]
        public void Elo_moves_toward_winner()
        {
            var (a, b) = SkillRating.Update(1000, 1000, 1f);
            Assert.That(a, Is.EqualTo(1016));
            Assert.That(b, Is.EqualTo(984));
        }

        [Test]
        public void Damaged_robot_has_lower_power()
        {
            var w = new AddOnInstance { DefId = "hammer_t0" };
            var full = new RobotInstance { DefId = "brawler_bolt", Condition = 1f };
            var hurt = new RobotInstance { DefId = "brawler_bolt", Condition = 0.4f };
            Assert.That(PowerRating.Of(hurt, w), Is.LessThan(PowerRating.Of(full, w)));
            Assert.That(PowerRating.Of(full, w, new AddOnInstance { DefId = "shield_front_t0" }), Is.GreaterThan(PowerRating.Of(full, w)), "a shield adds power");
        }

        [Test]
        public void Achievements_count_towards_their_goals()
        {
            Assert.That(Achievements.All.Count, Is.EqualTo(20));
            Assert.That(Achievements.All.Select(a => a.Id).Distinct().Count(), Is.EqualTo(20));
            var fresh = new PlayerRecord { Level = 1, Robots = 1, RosterSize = 8 };
            Assert.That(Achievements.All.Any(a => a.Done(fresh)), Is.False, "a new player has none");
            var some = new PlayerRecord { TutorialDone = true, Wins = 12, RobotsWonWith = 2, Level = 4, Robots = 8, RosterSize = 8 };
            var done = Achievements.All.Where(a => a.Done(some)).Select(a => a.Id);
            Assert.That(done, Is.EquivalentTo(new[] { "first_fight", "first_win", "ten_wins", "full_roster" }));
            var ten = Achievements.All.First(a => a.Id == "ten_wins");
            Assert.That(ten.Progress(some), Is.EqualTo(10), "never past the goal");
            Assert.That(Achievements.All.First(a => a.Id == "three_robots").Progress(some), Is.EqualTo(2));
            // Rivals: four beaten is the medium one, all of them the hard one
            var rivals = new PlayerRecord { Level = 1, Robots = 1, RosterSize = 8, RivalsBeaten = 4, RivalCount = 12 };
            Assert.That(Achievements.All.Where(a => a.Done(rivals)).Select(a => a.Id), Is.EquivalentTo(new[] { "rival_hunter" }));
            rivals.RivalsBeaten = 12;
            Assert.That(Achievements.All.Where(a => a.Done(rivals)).Select(a => a.Id), Is.EquivalentTo(new[] { "rival_hunter", "rival_master" }));
        }

        [Test]
        public void New_players_are_shown_repair_then_upgrade_then_paint_then_play()
        {
            var r = new PlayerRecord();
            Assert.That(FirstSteps.Next(r, true, true), Is.EqualTo(FirstStep.Repair));
            r.Repairs = 1;
            Assert.That(FirstSteps.Next(r, true, true), Is.EqualTo(FirstStep.Upgrade));
            Assert.That(FirstSteps.Next(r, true, false), Is.EqualTo(FirstStep.Paint), "never sent to an upgrade they cannot pay for");
            r.UpgradedRobots = 1;
            Assert.That(FirstSteps.Next(r, true, true), Is.EqualTo(FirstStep.Paint));
            r.PaintedRobots = 1;
            Assert.That(FirstSteps.Next(r, true, true), Is.EqualTo(FirstStep.Play));
            Assert.That(FirstSteps.Next(new PlayerRecord(), false, true), Is.EqualTo(FirstStep.Upgrade), "nothing to repair");
            r.MatchesAfterFirstFight = 1;
            Assert.That(FirstSteps.Next(r, true, true), Is.EqualTo(FirstStep.None));
        }

        [TestCase(1f)]
        [TestCase(0.4f)]
        [TestCase(0f)]
        public void First_fight_leaves_a_free_quick_repair(float healthAfter)
        {
            var bolt = new RobotInstance { DefId = "brawler_bolt", IsStarter = true };
            bolt.Condition = FirstSteps.ConditionAfterFirstFight(1f, healthAfter);
            Assert.That(bolt.Condition, Is.InRange(0.5f, 0.9f));
            Assert.That(Repair.CoinCost(bolt), Is.EqualTo(0));
            Assert.That(Repair.DurationSeconds(bolt), Is.InRange(1, 120));
        }
    }
}
