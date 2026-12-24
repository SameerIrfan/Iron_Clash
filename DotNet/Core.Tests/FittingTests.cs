using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The owner's weapon and shield models: what fits which robot, where it sits, and that the rules follow it.</summary>
    [TestFixture]
    public class FittingTests
    {
        static AddOnDef W(WeaponType t) => AddOnDef.Of(GameData.Weapon(t));
        static AddOnDef S(ShieldType t) => AddOnDef.Of(GameData.Shield(t));

        [Test]
        public void A_robot_carries_only_what_there_is_a_model_of()
        {
            string Missing(string id) => string.Join(" ", GameData.AllAddOns().Where(a => !Fittings.Has(GameData.Robot(id), a.Id)).Select(a => a.Id.Replace("_t0", "")).OrderBy(x => x));
            Assert.That(Missing("jugg_anvil"), Is.EqualTo("chainsaw hammer"));
            Assert.That(Missing("brawler_bolt"), Is.EqualTo("shocker"));
            Assert.That(Missing("striker_dart"), Is.EqualTo("hammer"));
            Assert.That(Missing("ripper_roborage"), Is.EqualTo("blade chainsaw hammer"));
            Assert.That(Missing("trickster_yarddog"), Is.EqualTo("hammer"));
            foreach (var id in new[] { "jugg_bulwark", "vanguard_ironcrusher", "brawler_riveter" }) Assert.That(Missing(id), Is.Empty, id);

            // Light enough, but there is no version for that robot: the owner's choice (22 Dec 2026). The garage leaves these out
            var none = GameData.Robots.SelectMany(r => GameData.AllAddOns().Where(a => !r.CanMount(a) && !r.TooHeavy(a.Class)).Select(a => r.Name + " " + a.Name)).OrderBy(x => x);
            Assert.That(none, Is.EqualTo(new[] { "Anvil Chainsaw", "Anvil Sledge Hammer", "Bolt Electric Shocker", "RoboRage Chainsaw", "RoboRage Spinning Blade" }));

            var bolt = GameData.Robot("brawler_bolt");
            Assert.That(bolt.CanMount(W(WeaponType.ElectricShocker)), Is.False);
            Assert.That(GameData.ValidateAddOns(bolt, new[] { W(WeaponType.ElectricShocker) }), Does.Contain("not made for"));
            Assert.That(bolt.Scaled(1.7f).CanMount(W(WeaponType.Chainsaw)), "a Titan carries what its robot does");
        }

        [Test]
        public void Every_pair_a_robot_can_carry_has_a_place_whichever_slot_each_is_in()
        {
            foreach (var r in GameData.Robots)
            {
                var all = GameData.AllAddOns().Where(r.CanMount).ToList();
                foreach (var a in all)
                    foreach (var b in all)
                    {
                        if (a.Id == b.Id) continue;
                        var ab = Fittings.For(r, new[] { a, b });
                        var ba = Fittings.For(r, new[] { b, a });
                        Assert.That(ab.All(f => f != null) && ab[0].Model != ab[1].Model, $"{r.Id} {a.Id} {b.Id}");
                        Assert.That((ba[1].Model, ba[1].Turned, ba[1].Z), Is.EqualTo((ab[0].Model, ab[0].Turned, ab[0].Z)), $"{r.Id} {a.Id} {b.Id}");
                        foreach (var (d, f) in new[] { (a, ab[0]), (b, ab[1]) })
                            Assert.That(f.Reach != 0f, Is.EqualTo(d.Kind == AddOnKind.Weapon), f.Model);
                    }
            }
        }

        [Test]
        public void A_weapon_at_the_back_hits_behind_and_not_in_front()
        {
            // Bolt's blade is made for its tail
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("brawler_bolt"), W(WeaponType.SpinningBlade)), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var me = s.Robots[0];
            Assert.That(me.AddOnWeapons[0].Def.Rear);
            Assert.That(GameData.Weapon(WeaponType.SpinningBlade).Rear, Is.False, "the catalogue's own weapon is untouched");
            TestMatches.FaceOff(s, 0.1f);
            Assert.That(Simulation.InReach(me, s.Robots[1], me.AddOnWeapons[0].Def), Is.False);
            me.Heading += FMath.Pi;
            Assert.That(Simulation.InReach(me, s.Robots[1], me.AddOnWeapons[0].Def));
            Assert.That(Simulation.InReach(me, s.Robots[1], me.Primary.Def), Is.False);
            float before = s.Robots[1].Health;
            for (int i = 0; i < 20; i++) Simulation.Step(s, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
            Assert.That(s.Robots[1].Health, Is.LessThan(before));
        }

        [Test]
        public void With_a_weapon_at_each_end_only_the_end_facing_the_opponent_fires()
        {
            // Yard Dog: blade at the front, flames at the back
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("trickster_yarddog"), W(WeaponType.SpinningBlade), W(WeaponType.Flamethrower)), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var me = s.Robots[0];
            Assert.That(me.AddOnWeapons.Select(w => w.Def.Rear), Is.EqualTo(new[] { false, true }));
            TestMatches.FaceOff(s, 0.1f);
            Simulation.Step(s, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
            Assert.That(me.AddOnWeapons.Select(w => w.Firing), Is.EqualTo(new[] { true, false }), "opponent ahead");
            me.Heading += FMath.Pi;
            Simulation.Step(s, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
            Assert.That(me.AddOnWeapons.Select(w => w.Firing), Is.EqualTo(new[] { false, true }), "opponent behind");
        }

        [Test]
        public void Every_weapon_at_the_back_is_an_add_on_that_can_hit_behind()
        {
            int rear = 0;
            foreach (var r in GameData.Robots)
            {
                var all = GameData.AllAddOns().Where(r.CanMount).ToList();
                foreach (var a in all)
                    foreach (var b in all)
                    {
                        if (a.Id == b.Id || a.Kind != AddOnKind.Weapon) continue;
                        var s = TestMatches.Fighting(RobotLoadout.For(r, a, b), RobotLoadout.For(GameData.Robot("jugg_anvil")));
                        var me = s.Robots[0];
                        if (!me.AddOnWeapons[0].Def.Rear) continue;
                        rear++;
                        Assert.That(me.Primary.Def.Rear, Is.False, r.Id);
                        TestMatches.FaceOff(s, 0.05f);
                        Assert.That(Simulation.InReach(me, s.Robots[1], me.AddOnWeapons[0].Def), Is.False, $"{r.Id} {a.Id}+{b.Id} ahead");
                        me.Heading += FMath.Pi;
                        // its tail as close to the opponent as its nose was
                        var away = (me.Pos - s.Robots[1].Pos).Normalized;
                        me.Pos = s.Robots[1].Pos + away * ((me.Pos - s.Robots[1].Pos).Length + me.Def.Edge(true) - me.Def.Edge(false));
                        float before = s.Robots[1].Health;
                        for (int i = 0; i < 40; i++) Simulation.Step(s, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
                        Assert.That(s.Robots[1].Health, Is.LessThan(before), $"{r.Id} {a.Id}+{b.Id} behind");
                    }
            }
            Assert.That(rear, Is.GreaterThan(30));
        }

        [Test]
        public void A_weapon_reaches_as_far_as_its_model_and_never_less_than_its_range()
        {
            foreach (var r in GameData.Robots)
                foreach (var a in GameData.AllAddOns().Where(x => x.Kind == AddOnKind.Weapon && r.CanMount(x)))
                {
                    var fit = Fittings.For(r, new[] { a })[0];
                    var w = Fittings.Mounted(r, a.Weapon, fit);
                    Assert.That(w.Range, Is.GreaterThanOrEqualTo(a.Weapon.Range), $"{r.Id} {a.Id}");
                    Assert.That(w.Range, Is.LessThan(1.2f).Or.EqualTo(a.Weapon.Range), $"{r.Id} {a.Id}");
                    if (w.Type != WeaponType.Flamethrower)
                        Assert.That(r.Edge(w.Rear) + w.Range, Is.GreaterThanOrEqualTo(Math.Abs(fit.Reach) - 1e-4f), $"{r.Id} {a.Id}");
                }
        }

        [Test]
        public void Anvil_swings_its_longer_hammer_beside_add_ons()
        {
            var anvil = GameData.Robot("jugg_anvil");
            Assert.That(Fittings.HammerModel(anvil, new List<AddOnDef>()), Is.Null, "its own arm when bare");
            Assert.That(Fittings.HammerModel(anvil, new[] { W(WeaponType.SpinningBlade), S(ShieldType.FrontShield) }), Is.EqualTo("AN-03"));
            Assert.That(Fittings.HammerModel(anvil, new[] { S(ShieldType.WrapArmour) }), Is.EqualTo("AN-07"));
            var bare = Simulation.CreateMatch(Arenas.All[0], RobotLoadout.For(anvil), RobotLoadout.For(anvil, W(WeaponType.SpinningBlade)), 1);
            Assert.That(bare.Robots[1].Primary.Def.Range, Is.GreaterThan(bare.Robots[0].Primary.Def.Range));
            Assert.That(Fittings.HammerModel(GameData.Robot("brawler_bolt"), new[] { W(WeaponType.SledgeHammer) }), Is.Null);
        }

        [Test]
        public void An_old_save_takes_off_what_no_longer_fits_and_keeps_the_item()
        {
            var bolt = new RobotInstance { InstanceId = "b", DefId = "brawler_bolt", AddOnIds = new[] { "s", "w" } };
            var owned = new List<AddOnInstance> { new AddOnInstance { InstanceId = "s", DefId = "shocker_t1" }, new AddOnInstance { InstanceId = "w", DefId = "shield_wrap_t0" } };
            Loadouts.Ensure(bolt);
            var worn = Loadouts.Switch(bolt, 0, id => owned.Find(a => a.InstanceId == id), out int dropped);
            Assert.That(worn.Select(a => a.InstanceId), Is.EqualTo(new[] { "w" }));
            Assert.That(dropped, Is.EqualTo(1));
            Assert.That(owned.Count, Is.EqualTo(2), "it stays in the inventory");
        }

        [Test]
        public void Every_model_in_the_table_is_in_the_game()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "IronClash", "Assets"))) dir = dir.Parent;
            Assume.That(dir, Is.Not.Null);
            var files = Directory.GetFiles(Path.Combine(dir.FullName, "IronClash", "Assets", "_Game", "Art", "AddOns"), "*.fbx", SearchOption.AllDirectories)
                .Select(Path.GetFileNameWithoutExtension).ToHashSet();
            var used = new HashSet<string>();
            foreach (var r in GameData.Robots)
            {
                var all = GameData.AllAddOns().Where(r.CanMount).ToList();
                foreach (var a in all)
                {
                    used.Add(Fittings.For(r, new[] { a })[0].Model);
                    foreach (var b in all) if (a.Id != b.Id) used.UnionWith(Fittings.For(r, new[] { a, b }).Select(f => f.Model));
                }
            }
            Assert.That(used, Is.SubsetOf(files));
            Assert.That(files.Except(used), Is.Empty, "every model supplied is used");
        }
    }
}
