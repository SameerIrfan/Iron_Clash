using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    public class FinisherTests
    {
        [Test]
        public void The_second_move_is_earned_by_landing_final_blows_with_that_weapon()
        {
            var records = new List<FinisherRecord>();
            Assert.That(Finishers.Variant(records, WeaponType.SledgeHammer), Is.EqualTo(0));
            for (int i = 1; i < Finishers.UnlockAt; i++)
            {
                Assert.That(Finishers.Count(records, WeaponType.SledgeHammer, FinalBlowRating.Good), Is.False, $"blow {i}");
                Assert.That(Finishers.Unlocked(records, WeaponType.SledgeHammer), Is.False);
            }
            // A miss is only a tap, and another weapon's blows count for that weapon
            Assert.That(Finishers.Count(records, WeaponType.SledgeHammer, FinalBlowRating.Missed), Is.False);
            Assert.That(Finishers.Count(records, WeaponType.Wedge, FinalBlowRating.Perfect), Is.False);
            Assert.That(Finishers.Landed(records, WeaponType.SledgeHammer), Is.EqualTo(Finishers.UnlockAt - 1));
            Assert.That(Finishers.Count(records, WeaponType.SledgeHammer, FinalBlowRating.Excellent), Is.True, "the fifth earns it");
            Assert.That(Finishers.Unlocked(records, WeaponType.SledgeHammer));
            Assert.That(Finishers.Unlocked(records, WeaponType.Wedge), Is.False);
            Assert.That(Finishers.UnlockedCount(records), Is.EqualTo(1));
            Assert.That(Finishers.Count(records, WeaponType.SledgeHammer, FinalBlowRating.Good), Is.False, "announced once");
            // Weapons without finishing moves never count
            Assert.That(Finishers.Count(records, WeaponType.Drill, FinalBlowRating.Perfect), Is.False);
            Assert.That(records.Exists(r => r.Weapon == WeaponType.Drill), Is.False);
        }

        [Test]
        public void Taking_turns_shows_the_new_move_first_and_a_pick_sticks()
        {
            var records = new List<FinisherRecord>();
            for (int i = 0; i < Finishers.UnlockAt; i++) Finishers.Count(records, WeaponType.Chainsaw, FinalBlowRating.Good);
            var seen = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                seen.Add(Finishers.Variant(records, WeaponType.Chainsaw));
                Finishers.Count(records, WeaponType.Chainsaw, FinalBlowRating.Good);
            }
            Assert.That(seen, Is.EqualTo(new[] { 1, 0, 1, 0 }));
            Assert.That(Finishers.Choose(records, WeaponType.Chainsaw, FinisherPick.Classic), Is.True);
            Assert.That(Finishers.Variant(records, WeaponType.Chainsaw), Is.EqualTo(0));
            Assert.That(Finishers.Choose(records, WeaponType.Chainsaw, FinisherPick.Second), Is.True);
            Assert.That(Finishers.Variant(records, WeaponType.Chainsaw), Is.EqualTo(1));
            Assert.That(Finishers.Choose(records, WeaponType.Chainsaw, FinisherPick.Second), Is.False, "no change");
            // A move not yet earned cannot be picked
            Assert.That(Finishers.Choose(records, WeaponType.Rammer, FinisherPick.Second), Is.False);
            Assert.That(Finishers.Variant(records, WeaponType.Rammer), Is.EqualTo(0));
        }

        [Test]
        public void Bots_use_both_moves_and_every_screen_agrees()
        {
            foreach (var w in Finishers.Weapons)
            {
                var seen = new HashSet<int>();
                for (int seed = 0; seed < 40; seed++)
                {
                    int v = Finishers.BotVariant(seed, w);
                    Assert.That(v, Is.EqualTo(Finishers.BotVariant(seed, w)));
                    seen.Add(v);
                }
                Assert.That(seen, Is.EquivalentTo(new[] { 0, 1 }), w.ToString());
            }
            Assert.That(Finishers.BotVariant(7, WeaponType.Drill), Is.EqualTo(0));
        }

        [Test]
        public void Every_weapon_on_a_robot_or_an_add_on_has_its_two_moves()
        {
            var used = new HashSet<WeaponType>();
            foreach (var r in GameData.Robots) used.Add(r.BaseWeapon);
            foreach (var a in GameData.AllAddOns()) if (a.Kind == AddOnKind.Weapon) used.Add(a.Weapon.Type);
            foreach (var w in used) Assert.That(Finishers.HasMoves(w), w.ToString());
        }

        [Test]
        public void A_damaged_save_is_put_right()
        {
            var records = new List<FinisherRecord>
            {
                new FinisherRecord { Weapon = WeaponType.Wedge, Landed = -3 },
                new FinisherRecord { Weapon = WeaponType.Wedge, Landed = 9 },
                new FinisherRecord { Weapon = WeaponType.Crusher, Landed = 9 },
                new FinisherRecord { Weapon = WeaponType.Rammer, Landed = 6, Pick = (FinisherPick)42 },
                null,
            };
            Assert.That(Finishers.Clean(records), Is.EqualTo(5));
            Assert.That(records.Count, Is.EqualTo(2));
            Assert.That(records[0].Landed, Is.EqualTo(0));
            Assert.That(records[1].Pick, Is.EqualTo(FinisherPick.Both));
            Assert.That(Finishers.Clean(records), Is.EqualTo(0));
        }
    }
}
