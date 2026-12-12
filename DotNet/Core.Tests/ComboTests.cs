using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class ComboTests
    {
        /// <summary>Anvil with a hammer and an add-on shocker, close in front of a Bolt.</summary>
        static MatchState Close()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer, WeaponType.ElectricShocker),
                TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            return s;
        }

        /// <summary>Holds the base weapon until robot 0's first strike lands; returns it and any combo it made.</summary>
        static (SimEvent hit, SimEvent? combo) Strike(MatchState s)
        {
            for (int i = 0; i < SimConstants.TickRate * 3; i++)
            {
                Simulation.Step(s, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
                var hit = s.Events.FirstOrDefault(e => e.Type == SimEventType.WeaponHit && e.Robot == 0);
                if (hit.Type != SimEventType.WeaponHit) continue;
                var combo = s.Events.Where(e => e.Type == SimEventType.Combo && e.Robot == 0).Cast<SimEvent?>().FirstOrDefault();
                return (hit, combo);
            }
            Assert.Fail("the hammer never landed");
            return default;
        }

        [Test]
        public void A_strike_soon_after_the_other_weapon_hit_is_a_combo_and_hits_harder()
        {
            var (plain, none) = Strike(Close());
            Assert.That(none, Is.Null, "a strike on its own");

            var s = Close();
            s.Robots[0].SinceHit[(int)HitKind.AddOn] = 0f; // the shocker has just hit
            var (hit, combo) = Strike(s);
            Assert.That(combo, Is.Not.Null);
            Assert.That(combo.Value.Amount, Is.EqualTo(2f));
            Assert.That(combo.Value.Absorbed, Is.EqualTo(0.15f).Within(1e-5f));
            Assert.That(combo.Value.Zone, Is.EqualTo(HitZone.Front), "not a counter");
            Assert.That(hit.Amount, Is.EqualTo(plain.Amount * 1.15f).Within(0.01f), "15% more");
            Assert.That(s.Robots[0].Combo, Is.EqualTo(2));
            Assert.That(s.Robots[0].Tally.Combos, Is.EqualTo(1));
            Assert.That(s.Robots[0].Tally.BestCombo, Is.EqualTo(2));
        }

        [Test]
        public void The_same_weapon_twice_or_a_late_strike_is_no_combo()
        {
            var (plain, _) = Strike(Close());

            var same = Close();
            same.Robots[0].SinceHit[(int)HitKind.Base] = 0f;
            var (hit, combo) = Strike(same);
            Assert.That(combo, Is.Null, "the hammer after the hammer");
            Assert.That(hit.Amount, Is.EqualTo(plain.Amount).Within(0.01f));

            var late = Close();
            late.Robots[0].SinceHit[(int)HitKind.AddOn] = SimConstants.ComboWindow; // it runs out during the swing
            Assert.That(Strike(late).combo, Is.Null, "too long after the shocker");
        }

        [Test]
        public void A_chain_adds_a_little_each_link_up_to_the_cap()
        {
            Assert.That(Simulation.ComboBonusFor(0), Is.EqualTo(0f));
            Assert.That(Simulation.ComboBonusFor(2), Is.EqualTo(0.15f).Within(1e-5f));
            Assert.That(Simulation.ComboBonusFor(3), Is.EqualTo(0.20f).Within(1e-5f));
            Assert.That(Simulation.ComboBonusFor(9), Is.EqualTo(0.30f).Within(1e-5f));

            var (plain, _) = Strike(Close());
            var s = Close();
            s.Robots[0].SinceHit[(int)HitKind.AddOn] = 0f;
            s.Robots[0].Combo = 2;
            s.Robots[0].ComboTimer = SimConstants.ComboWindow; // a combo still open
            var (hit, combo) = Strike(s);
            Assert.That(combo.Value.Amount, Is.EqualTo(3f));
            Assert.That(hit.Amount, Is.EqualTo(plain.Amount * 1.2f).Within(0.01f));
            Assert.That(s.Robots[0].Tally.BestCombo, Is.EqualTo(3));

            // When the window closes the chain is over
            TestMatches.Run(s, (int)(SimConstants.ComboWindow * SimConstants.TickRate) + 2, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Robots[0].Combo, Is.EqualTo(0));
        }

        [Test]
        public void A_strike_straight_after_a_shield_took_a_blow_is_a_counter()
        {
            // An Anvil behind a front shield; the Bolt's hammer lands on the shield, then the Anvil strikes back
            var shielded = TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer);
            shielded.AddOns.Add(AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)));
            var s = TestMatches.Fighting(shielded, TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            bool blocked = false;
            SimEvent? combo = null;
            for (int i = 0; i < SimConstants.TickRate * 4 && combo == null; i++)
            {
                Simulation.Step(s, blocked ? new InputCmd(0f, 0f, InputButtons.Primary) : InputCmd.Idle, blocked ? InputCmd.Idle : new InputCmd(0f, 0f, InputButtons.Primary));
                if (!blocked && s.Events.Any(e => e.Type == SimEventType.WeaponHit && e.Robot == 1 && e.Absorbed > 0f))
                {
                    blocked = true;
                    Assert.That(s.Robots[0].SinceHit[(int)HitKind.Block], Is.LessThan(0.05f), "the block is counted");
                    TestMatches.FaceOff(s, 0.1f); // back in reach after the hammer's knockback
                }
                foreach (var e in s.Events) if (e.Type == SimEventType.Combo && e.Robot == 0) combo = e;
            }
            Assert.That(blocked, "the shield took the hammer");
            Assert.That(combo, Is.Not.Null, "the hammer straight after the block is a counter");
            Assert.That(combo.Value.Zone, Is.EqualTo(HitZone.Rear), "marked as a counter");
            Assert.That(s.Robots[1].Combo, Is.EqualTo(0), "the attacker made no combo");
        }

        [Test]
        public void A_running_weapon_opens_a_combo_but_two_running_weapons_make_none()
        {
            // A chainsaw on the robot opens it for the shocker's strike
            var s = TestMatches.Fighting(TestMatches.Loadout("jugg_anvil", WeaponType.Chainsaw, WeaponType.ElectricShocker),
                TestMatches.Loadout("jugg_bulwark", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.05f);
            int combos = 0;
            for (int i = 0; i < SimConstants.TickRate * 3; i++)
            {
                Simulation.Step(s, new InputCmd(0f, 0f, InputButtons.Primary | InputButtons.Secondary), InputCmd.Idle);
                combos += s.Events.Count(e => e.Type == SimEventType.Combo && e.Robot == 0);
            }
            Assert.That(combos, Is.GreaterThan(0), "the shocker struck as the saw began cutting");
            Assert.That(combos, Is.LessThan(3), "keeping the saw on opens nothing more");

            // Chainsaw and flamethrower held together: no strikes, so no combos
            var both = TestMatches.Fighting(TestMatches.Loadout("jugg_anvil", WeaponType.Chainsaw, WeaponType.Flamethrower),
                TestMatches.Loadout("jugg_bulwark", WeaponType.SledgeHammer));
            TestMatches.FaceOff(both, 0.05f);
            for (int i = 0; i < SimConstants.TickRate * 3; i++)
            {
                Simulation.Step(both, new InputCmd(0f, 0f, InputButtons.Primary | InputButtons.Secondary), InputCmd.Idle);
                Assert.That(both.Events.Any(e => e.Type == SimEventType.Combo), Is.False);
            }
            Assert.That(both.Robots[1].DamageTaken, Is.GreaterThan(0f), "both were cutting and burning");
        }

        [Test]
        public void Robots_with_only_their_base_weapon_never_combo_and_the_tally_counts_every_combo()
        {
            for (int m = 0; m < 8; m++)
            {
                var a = RobotLoadout.For(GameData.Robots[m % GameData.Robots.Count]);
                var b = RobotLoadout.For(GameData.Robots[(m + 3) % GameData.Robots.Count]);
                var s = Simulation.CreateMatch(Arenas.ScrapYard, a, b, (uint)(500 + m));
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)(3 + m));
                var bot1 = new BotBrain(1, BotDifficulty.Hard, (uint)(9 + m));
                for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++)
                {
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                    Assert.That(s.Events.Any(e => e.Type == SimEventType.Combo), Is.False, $"fight {m}: the roster's balance stays as it was");
                }
            }

            // With add-on weapons the bots make combos, and the tally has them all
            int seen = 0, tallied = 0, best = 0;
            for (int m = 0; m < 6; m++)
            {
                var robot = GameData.Robots[m % GameData.Robots.Count];
                var shocker = AddOnDef.Of(GameData.Weapon(WeaponType.ElectricShocker));
                var a = robot.CanMount(shocker) ? RobotLoadout.For(robot, shocker) : RobotLoadout.For(robot);
                var b = RobotLoadout.For(GameData.Robots[(m + 2) % GameData.Robots.Count], AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)));
                var s = Simulation.CreateMatch(Arenas.FurnacePit, a, b, (uint)(700 + m));
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)(5 + m));
                var bot1 = new BotBrain(1, BotDifficulty.Hard, (uint)(15 + m));
                for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++)
                {
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                    foreach (var e in s.Events)
                        if (e.Type == SimEventType.Combo) { seen++; best = System.Math.Max(best, (int)e.Amount); }
                }
                tallied += s.Robots[0].Tally.Combos + s.Robots[1].Tally.Combos;
                Assert.That(System.Math.Max(s.Robots[0].Tally.BestCombo, s.Robots[1].Tally.BestCombo), Is.LessThanOrEqualTo(best));
            }
            Assert.That(seen, Is.GreaterThan(0), "bots with two weapons or a shield made combos");
            Assert.That(tallied, Is.EqualTo(seen));
        }
    }
}
