using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class LoadoutTests
    {
        static AddOnInstance A(string id, string def, int level = 0) => new AddOnInstance { InstanceId = id, DefId = def, Level = level };

        static List<AddOnInstance> Inventory() => new List<AddOnInstance>
        {
            A("a1", "hammer_t0"), A("a2", "hammer_t2"), A("a3", "chainsaw_t1", 3), A("a4", "shocker_t0"),
            A("a5", "shield_front_t0"), A("a6", "shield_front_t3"), A("a7", "shield_wrap_t1", 2), A("a8", "blade_t4"),
            A("a9", "flamer_t2", 1), A("a10", "blade_t0"), A("a11", "chainsaw_t1", 3),
        };

        [Test]
        public void Equip_best_keeps_the_kinds_fitted_and_takes_the_strongest_copy_of_each()
        {
            var owned = Inventory();
            var robot = new RobotInstance { InstanceId = "r", DefId = "jugg_bulwark", AddOnIds = new[] { "a1", "a5" } }; // hammer t0, front shield t0
            var best = Loadouts.Best(robot, owned);
            Assert.That(best.Select(a => a.InstanceId), Is.EqualTo(new[] { "a2", "a6" }), "hammer t2 and front shield t3, in the same slots");

            // Asked again, nothing changes
            robot.AddOnIds = best.Select(a => a.InstanceId).ToArray();
            Assert.That(Loadouts.Best(robot, owned).Select(a => a.InstanceId), Is.EqualTo(robot.AddOnIds));

            // Of two equal copies, the fitted one stays
            var saw = new RobotInstance { InstanceId = "s", DefId = "jugg_bulwark", AddOnIds = new[] { "a11", null } };
            Assert.That(Loadouts.Best(saw, owned)[0].InstanceId, Is.EqualTo("a11"));

            // The player's choice of two shields stays theirs
            var shields = new RobotInstance { InstanceId = "t", DefId = "jugg_bulwark", AddOnIds = new[] { "a5", "a7" } };
            Assert.That(Loadouts.Best(shields, owned).Select(a => a.InstanceId), Is.EqualTo(new[] { "a6", "a7" }));
        }

        [Test]
        public void Equip_best_fills_empty_slots_with_a_weapon_then_a_shield()
        {
            var owned = Inventory();
            foreach (var def in GameData.Robots)
            {
                var robot = new RobotInstance { InstanceId = "r", DefId = def.Id };
                var best = Loadouts.Best(robot, owned);
                Assert.That(GameData.ValidateAddOns(def, best.Select(a => a.Def).ToList()), Is.Null, def.Id);
                Assert.That(best.Count, Is.EqualTo(2), def.Id);
                Assert.That(best[0].Def.Kind, Is.EqualTo(AddOnKind.Weapon), def.Id);
                Assert.That(best[1].Def.Kind, Is.EqualTo(AddOnKind.Shield), def.Id);
                // The weapon is the highest tier the robot can carry
                int top = owned.Where(a => a.Def.Kind == AddOnKind.Weapon && def.CanMount(a.Def)).Max(a => (int)a.Def.Tier);
                Assert.That((int)best[0].Def.Tier, Is.EqualTo(top), def.Id);
            }

            // Only shields owned: one, never two. Only weapons: two.
            var anvil = new RobotInstance { InstanceId = "r", DefId = "jugg_bulwark" };
            Assert.That(Loadouts.Best(anvil, owned.Where(a => a.Def.Kind == AddOnKind.Shield)).Count, Is.EqualTo(1));
            var weapons = Loadouts.Best(anvil, owned.Where(a => a.Def.Kind == AddOnKind.Weapon));
            Assert.That(weapons.Count, Is.EqualTo(2));
            Assert.That(weapons.All(a => a.Def.Kind == AddOnKind.Weapon));
            // Nothing owned: nothing fitted
            Assert.That(Loadouts.Best(anvil, new List<AddOnInstance>()), Is.Empty);
        }

        [Test]
        public void A_robot_keeps_three_sets_and_switches_between_them()
        {
            var owned = Inventory();
            AddOnInstance Find(string id) => owned.FirstOrDefault(a => a.InstanceId == id);
            // An old save: what is fitted becomes the first set
            var robot = new RobotInstance { InstanceId = "r", DefId = "jugg_bulwark", AddOnIds = new[] { "a1", "a5" }, Loadouts = null };
            Loadouts.Ensure(robot);
            Assert.That(robot.Loadouts.Count, Is.EqualTo(Loadouts.Sets));
            Assert.That(robot.ActiveLoadout, Is.EqualTo(0));
            Assert.That(robot.Loadouts[0].AddOnIds, Is.EqualTo(new[] { "a1", "a5" }));

            // Set 2 starts empty; fitting there leaves set 1 alone
            var two = Loadouts.Switch(robot, 1, Find, out int dropped);
            Assert.That(two, Is.Empty);
            Assert.That(dropped, Is.EqualTo(0));
            robot.AddOnIds = new[] { "a3", "a7" };
            Loadouts.Remember(robot);
            Assert.That(robot.Loadouts[1].AddOnIds, Is.EqualTo(new[] { "a3", "a7" }));
            Assert.That(robot.Loadouts[0].AddOnIds, Is.EqualTo(new[] { "a1", "a5" }));

            // Back to set 1: it comes back as saved, and set 2 is kept
            var one = Loadouts.Switch(robot, 0, Find, out dropped);
            Assert.That(one.Select(a => a.InstanceId), Is.EqualTo(new[] { "a1", "a5" }));
            Assert.That(robot.ActiveLoadout, Is.EqualTo(0));

            // An add-on sold since is left out, and counted
            owned.RemoveAll(a => a.InstanceId == "a3");
            var again = Loadouts.Switch(robot, 1, Find, out dropped);
            Assert.That(again.Select(a => a.InstanceId), Is.EqualTo(new[] { "a7" }));
            Assert.That(dropped, Is.EqualTo(1));

            // A broken save: the active set is put back in range
            robot.ActiveLoadout = 9;
            Loadouts.Ensure(robot);
            Assert.That(robot.ActiveLoadout, Is.EqualTo(0));
        }

        [Test]
        public void A_saved_set_never_fits_what_the_robot_cannot_take()
        {
            var owned = Inventory();
            var light = GameData.Robots.OrderBy(r => r.Stats.WeaponCapacity).First();
            var heavy = owned.First(a => !light.CanMount(a.Def));
            var robot = new RobotInstance { InstanceId = "r", DefId = light.Id };
            var usable = Loadouts.Usable(robot, new[] { heavy.InstanceId, "a5" }, id => owned.FirstOrDefault(a => a.InstanceId == id), out int dropped);
            Assert.That(usable.Select(a => a.InstanceId), Is.EqualTo(new[] { "a5" }));
            Assert.That(dropped, Is.EqualTo(1));
            // Two of a kind: the second is dropped
            usable = Loadouts.Usable(robot, new[] { "a5", "a6" }, id => owned.FirstOrDefault(a => a.InstanceId == id), out dropped);
            Assert.That(usable.Count, Is.EqualTo(1));
            Assert.That(dropped, Is.EqualTo(1));
        }
    }
}
