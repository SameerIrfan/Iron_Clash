using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Net;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class SaveTests
    {
        const long Now = 1_800_000_000;

        List<RobotInstance> _robots;
        List<AddOnInstance> _addOns;
        List<RepairJob> _repairs;
        DailyRewards.LoginState _login;
        long[] _balances;

        [SetUp]
        public void Honest()
        {
            _robots = new List<RobotInstance>
            {
                new RobotInstance { InstanceId = "r1", DefId = "brawler_bolt", IsStarter = true, Level = 2, Condition = 0.6f, AddOnIds = new[] { "a1", "a2" } },
                new RobotInstance { InstanceId = "r2", DefId = "striker_dart", AddOnIds = new[] { "", "" } },
            };
            _addOns = new List<AddOnInstance>
            {
                new AddOnInstance { InstanceId = "a1", DefId = "chainsaw_t0" },
                new AddOnInstance { InstanceId = "a2", DefId = "shield_front_t2" },
            };
            _repairs = new List<RepairJob> { new RepairJob { RobotInstanceId = "r1", IsStarter = true, StartUnix = Now - 30, DurationSeconds = 100 } };
            _login = new DailyRewards.LoginState { LastClaimDay = DailyRewards.Day(Now), Streak = 3 };
            _balances = new long[] { 100, 50, 20, 0, 0, 0 };
        }

        int Clean() => ProfileCheck.Clean(_robots, _addOns, _repairs, _login, _balances, Now);

        [Test]
        public void An_honest_save_is_left_alone()
        {
            Assert.That(Clean(), Is.EqualTo(0));
            Assert.That(_robots[0].AddOnIds, Is.EqualTo(new[] { "a1", "a2" }));
            Assert.That(_robots[0].Condition, Is.EqualTo(0.6f));
            Assert.That(_repairs.Count, Is.EqualTo(1));
        }

        [TestCase("chainsaw_t6")]
        [TestCase("chainsaw_t999")]
        [TestCase("chainsaw_t-1")]
        [TestCase("chainsaw_t 1")]
        [TestCase("chainsaw_t01")]
        [TestCase("chainsaw_t")]
        [TestCase("chainsaw")]
        [TestCase("_t0")]
        [TestCase("")]
        public void Add_ons_that_do_not_exist_are_refused_by_the_save_and_by_the_server(string id)
        {
            Assert.Throws<KeyNotFoundException>(() => GameData.AddOnById(id));
            var spec = new LoadoutSpec { Robot = "brawler_bolt", AddOns = { id } };
            Assert.That(spec.ToLoadout(out string error), Is.Null);
            Assert.That(error, Is.Not.Null);
            _addOns[0].DefId = id;
            Assert.That(Clean(), Is.EqualTo(2), "the add-on, and the slot it was in");
            Assert.That(_robots[0].AddOnIds, Is.EqualTo(new[] { "a2", null }));
        }

        [Test]
        public void Every_real_add_on_still_loads_at_every_tier()
        {
            foreach (var a in GameData.AllAddOns())
                for (int t = 0; t <= (int)Tier.Mythic; t++)
                    Assert.That((int)GameData.AddOnById(a.Id.Replace("_t0", "_t" + t)).Tier, Is.EqualTo(t));
        }

        [Test]
        public void Impossible_robots_are_cut_back()
        {
            _robots[0].Level = 9999;
            _robots[0].Condition = float.NaN;
            _robots[1].Level = -5;
            _robots[1].Condition = 50f;
            _robots[1].IsStarter = true; // free repairs for everything
            _robots.Add(new RobotInstance { InstanceId = "r3", DefId = "death_star" });
            _robots.Add(new RobotInstance { InstanceId = "r1", DefId = "jugg_anvil" });
            _robots.Add(null);
            Assert.That(Clean(), Is.EqualTo(8));
            Assert.That(_robots.Select(r => r.InstanceId), Is.EqualTo(new[] { "r1", "r2" }));
            Assert.That(_robots[0].Level, Is.EqualTo(Upgrades.MaxLevel(_robots[0].Def.Tier)));
            Assert.That(_robots[0].Condition, Is.EqualTo(0f));
            Assert.That(_robots[1].Level, Is.EqualTo(0));
            Assert.That(_robots[1].Condition, Is.EqualTo(1f));
            Assert.That(_robots[1].IsStarter, Is.False);
        }

        [Test]
        public void Fitted_add_ons_must_be_owned_fit_and_differ()
        {
            _addOns.Add(new AddOnInstance { InstanceId = "a3", DefId = "chainsaw_t5" });
            _robots[0].AddOnIds = new[] { "a1", "a3", "a2", "ghost" };
            Assert.That(Clean(), Is.EqualTo(2), "a second chainsaw and one not owned");
            Assert.That(_robots[0].AddOnIds, Is.EqualTo(new[] { "a1", "a2" }));
            _robots[0].AddOnIds = null;
            Assert.That(Clean(), Is.EqualTo(0));
            Assert.That(_robots[0].AddOnIds.Length, Is.EqualTo(RobotDef.AddOnSlots));
        }

        [Test]
        public void A_lost_starter_robot_comes_back()
        {
            _robots.RemoveAt(0);
            Clean();
            Assert.That(_robots.Single(r => r.IsStarter).DefId, Is.EqualTo(ProfileCheck.StarterRobot));
            Assert.That(_repairs, Is.Empty, "its old repair went with it");
        }

        [Test]
        public void Repairs_and_rewards_survive_a_changed_clock()
        {
            _repairs[0].StartUnix = Now + 1_000_000; // the clock was set back
            _login.LastClaimDay = DailyRewards.Day(Now) + 400; // it had been set forward
            _login.LastSpinDay = long.MaxValue;
            Clean();
            Assert.That(_repairs[0].RemainingSeconds(Now), Is.LessThanOrEqualTo(Repair.StarterMaxSeconds));
            Assert.That(DailyRewards.CanClaim(_login, Now), Is.False, "nothing twice today");
            Assert.That(DailyRewards.CanClaim(_login, Now + DailyRewards.SecondsPerDay), Is.True);
            Assert.That(DailyRewards.CanSpin(_login, Now + DailyRewards.SecondsPerDay), Is.True);
        }

        [Test]
        public void Repairs_cannot_be_endless_negative_or_for_nothing()
        {
            _repairs[0].DurationSeconds = int.MaxValue;
            _repairs[0].SkippedSeconds = -500;
            _repairs.Add(new RepairJob { RobotInstanceId = "r1" });
            _repairs.Add(new RepairJob { RobotInstanceId = "ghost" });
            _repairs.Add(new RepairJob { RobotInstanceId = "r2", IsStarter = true, StartUnix = Now, DurationSeconds = 900 }); // would free a paid bay
            Clean();
            Assert.That(_repairs.Count, Is.EqualTo(2));
            Assert.That(_repairs[0].RemainingSeconds(Now), Is.InRange(0, Repair.StarterMaxSeconds));
            Assert.That(_repairs[1].IsStarter, Is.False);
        }

        [Test]
        public void Balances_stay_within_reason()
        {
            _balances[0] = -5;
            _balances[1] = long.MaxValue;
            Assert.That(Clean(), Is.EqualTo(2));
            Assert.That(_balances[0], Is.EqualTo(0));
            Assert.That(_balances[1], Is.EqualTo(ProfileCheck.MaxBalance));
        }

        [Test]
        public void Any_mess_becomes_a_playable_profile()
        {
            var rnd = new Random(7);
            string[] ids = { null, "", "r1", "r2", "a1", "a2", "ghost" };
            string[] defs = { null, "", "brawler_bolt", "striker_dart", "jugg_anvil", "nope", "chainsaw_t0", "shield_front_t9", "hammer_t3", "x_t", "_t" };
            int[] numbers = { int.MinValue, -1, 0, 1, 3, 999, int.MaxValue };
            float[] conditions = { float.NaN, float.NegativeInfinity, -1f, 0f, 0.4f, 1f, 7f, float.PositiveInfinity };
            T Any<T>(T[] from) => from[rnd.Next(from.Length)];
            for (int k = 0; k < 3000; k++)
            {
                _robots = Enumerable.Range(0, rnd.Next(5)).Select(_ => new RobotInstance
                {
                    InstanceId = Any(ids), DefId = Any(defs), Level = Any(numbers), Condition = Any(conditions), IsStarter = rnd.Next(2) == 0,
                    AddOnIds = rnd.Next(4) == 0 ? null : Enumerable.Range(0, rnd.Next(5)).Select(__ => Any(ids)).ToArray(),
                    Paint = rnd.Next(3) == 0 ? null : new Customisation { PatternId = Any(defs), DecalIds = rnd.Next(2) == 0 ? null : new string[rnd.Next(5)], NumberPlate = Any(ids) },
                }).ToList();
                _addOns = Enumerable.Range(0, rnd.Next(5)).Select(_ => new AddOnInstance { InstanceId = Any(ids), DefId = Any(defs), Level = Any(numbers) }).ToList();
                _repairs = Enumerable.Range(0, rnd.Next(4)).Select(_ => new RepairJob { RobotInstanceId = Any(ids), DurationSeconds = Any(numbers), SkippedSeconds = Any(numbers), StartUnix = Any(new[] { long.MinValue, -1, Now, long.MaxValue }) }).ToList();
                _login = new DailyRewards.LoginState { LastClaimDay = Any(new[] { long.MinValue, -1, long.MaxValue }), Streak = Any(numbers) };
                Clean();
                Assert.That(Clean(), Is.EqualTo(0), "one pass is enough");
                Assert.That(_robots.Count(r => r.IsStarter), Is.EqualTo(1));
                foreach (var r in _robots)
                {
                    var defsFitted = r.AddOnIds.Where(x => x != null).Select(x => _addOns.Single(a => a.InstanceId == x).Def).ToList();
                    Assert.That(GameData.ValidateAddOns(r.Def, defsFitted), Is.Null);
                    Assert.That(Repair.CoinCost(r), Is.GreaterThanOrEqualTo(0));
                    Assert.That(r.Condition, Is.InRange(0f, 1f));
                }
                foreach (var j in _repairs) Assert.That(j.RemainingSeconds(Now), Is.InRange(0, 8000)); // the body and all four parts
                DailyRewards.Claim(_login, Now, out _);
            }
        }

    }
}
