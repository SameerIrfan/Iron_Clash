using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class BattleStatsTests
    {
        [Test]
        public void The_tally_accounts_for_every_point_of_damage_dealt_and_taken()
        {
            bool hazards = false, burning = false, ramming = false;
            for (int m = 0; m < 16; m++)
            {
                var mine = GameData.Robots[m % GameData.Robots.Count];
                var theirs = GameData.Robots[(m + 3) % GameData.Robots.Count];
                var flamer = AddOnDef.Of(GameData.Weapon(WeaponType.Flamethrower));
                var a = mine.CanMount(flamer) ? RobotLoadout.For(mine, flamer) : RobotLoadout.For(mine);
                var b = RobotLoadout.For(theirs);
                var s = Simulation.CreateMatch(m % 2 == 0 ? Arenas.ScrapYard : Arenas.FurnacePit, a, b, (uint)(300 + m));
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)(11 + m));
                var bot1 = new BotBrain(1, BotDifficulty.Hard, (uint)(77 + m));
                for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++) Simulation.Step(s, bot0.Think(s), bot1.Think(s));

                foreach (var r in s.Robots)
                {
                    var t = r.Tally;
                    Assert.That(t.Dealt, Is.EqualTo(r.DamageDealt).Within(0.01f + r.DamageDealt * 1e-4f), $"fight {m}, robot {r.Slot}: dealt");
                    Assert.That(t.Taken, Is.EqualTo(r.DamageTaken).Within(0.01f + r.DamageTaken * 1e-4f), $"fight {m}, robot {r.Slot}: taken");
                    Assert.That(t.Hazards, Is.EqualTo(r.EnvironmentDamageTaken).Within(0.01f + r.EnvironmentDamageTaken * 1e-4f), $"fight {m}, robot {r.Slot}: hazards");
                    Assert.That(t.Fights, Is.EqualTo(1));
                    // The base weapon did some of it
                    if (r.DamageDealt > 200f) Assert.That(t.ByWeapon[(int)r.Primary.Def.Type], Is.GreaterThan(0f), $"fight {m}, robot {r.Slot}: base weapon");
                    hazards |= t.Hazards > 0f;
                    burning |= t.Burning > 0f;
                    ramming |= t.Ramming > 0f;
                }
                // What one dealt to a side, the other took on it
                for (int z = 0; z < BattleTally.ZoneCount; z++)
                    Assert.That(s.Robots[0].Tally.DealtTo[z], Is.EqualTo(s.Robots[1].Tally.TakenOn[z]).Within(0.01f + s.Robots[1].Tally.TakenOn[z] * 1e-4f), $"fight {m}, zone {z}");
            }
            Assert.That(hazards, "Furnace Pit's hazards hurt someone");
            Assert.That(burning, "a flamethrower's fire burned someone");
            Assert.That(ramming, "someone was rammed");
        }

        [Test]
        public void Shields_count_what_they_soaked_and_a_copy_keeps_its_own_tally()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer),
                RobotLoadout.For(GameData.Robot("jugg_bulwark"), AddOnDef.Of(GameData.Shield(ShieldType.FrontShield))));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, SimConstants.TickRate * 3, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
            Assert.That(s.Robots[1].Tally.Soaked, Is.GreaterThan(0f), "the front shield soaked the hammer");

            var copy = s.Clone();
            copy.Robots[0].Tally.ByWeapon[0] += 1000f;
            Assert.That(s.Robots[0].Tally.ByWeapon[0], Is.LessThan(1000f), "the copy's tally is its own");
        }

        [Test]
        public void Tallies_add_up_and_an_old_save_is_put_right()
        {
            var old = new BattleTally { ByWeapon = new float[3] { 1f, 2f, 3f }, DealtTo = null, TakenOn = new float[1], Fights = 4 };
            old.Fix();
            Assert.That(old.ByWeapon.Length, Is.EqualTo(BattleTally.WeaponCount));
            Assert.That(old.ByWeapon.Take(3), Is.EqualTo(new[] { 1f, 2f, 3f }));
            Assert.That(old.DealtTo.Length, Is.EqualTo(BattleTally.ZoneCount));
            Assert.That(old.TakenOn.Length, Is.EqualTo(BattleTally.ZoneCount));

            var fight = new BattleTally { Fights = 1, Ramming = 10f, Burning = 5f, Hazards = 7f, TakenOther = 3f, Soaked = 2f };
            fight.ByWeapon[(int)WeaponType.Chainsaw] = 100f;
            fight.DealtTo[(int)HitZone.Rear] = 60f;
            fight.TakenOn[(int)HitZone.Side] = 40f;
            var all = new BattleTally();
            all.Add(fight);
            all.Add(fight);
            Assert.That(all.Fights, Is.EqualTo(2));
            Assert.That(all.Dealt, Is.EqualTo(2 * 115f));
            Assert.That(all.Taken, Is.EqualTo(2 * 50f));
            Assert.That(all.DealtTo[(int)HitZone.Rear], Is.EqualTo(120f));
            Assert.That(all.Soaked, Is.EqualTo(4f));
        }

        static MatchState Close(float bearingDegrees)
        {
            // Robot 1 two metres off robot 0's nose, turned by the given bearing from straight ahead
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("brawler_bolt")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            s.Robots[0].Pos = Vec2.Zero;
            s.Robots[0].Heading = 0f;
            s.Robots[1].Pos = Vec2.FromHeading(bearingDegrees * FMath.Deg2Rad) * 2f;
            return s;
        }

        static float Degrees(InputCmd c) => new Vec2(c.MoveX, c.MoveY).ToHeading() * FMath.Rad2Deg;

        [Test]
        public void Aim_help_bends_the_stick_towards_the_opponent_only_while_attacking()
        {
            var s = Close(30f);
            var stick = new InputCmd(0f, 1f, InputButtons.Primary); // straight ahead; the opponent is 30 degrees right

            var helped = AimHelp.Apply(stick, s, 0);
            Assert.That(Degrees(helped), Is.EqualTo(18f).Within(0.01f), "60% of the 30 degree gap");
            Assert.That(new Vec2(helped.MoveX, helped.MoveY).Length, Is.EqualTo(1f).Within(1e-4f), "as hard as the thumb pushed");
            Assert.That(helped.Buttons, Is.EqualTo(stick.Buttons));

            // Never more than 20 degrees
            Assert.That(Degrees(AimHelp.Apply(stick, Close(38f), 0)), Is.EqualTo(20f).Within(0.01f));
            // Not without an attack button, not outside the cone, not far away, not before the fight
            Assert.That(AimHelp.Apply(new InputCmd(0f, 1f, InputButtons.None), s, 0).MoveX, Is.EqualTo(0f));
            Assert.That(AimHelp.Apply(stick, Close(60f), 0).MoveX, Is.EqualTo(0f));
            var far = Close(30f);
            far.Robots[1].Pos = Vec2.FromHeading(30f * FMath.Deg2Rad) * 12f;
            Assert.That(AimHelp.Apply(stick, far, 0).MoveX, Is.EqualTo(0f));
            var countdown = Close(30f);
            countdown.Phase = MatchPhase.Countdown;
            Assert.That(AimHelp.Apply(stick, countdown, 0).MoveX, Is.EqualTo(0f));
            // The add-on button counts too
            Assert.That(AimHelp.Apply(new InputCmd(0f, 1f, InputButtons.Secondary), s, 0).MoveX, Is.GreaterThan(0f));
        }

        [Test]
        public void Aim_help_turns_a_robot_that_is_not_steering_to_face_an_opponent_nearly_ahead()
        {
            var s = Close(-25f);
            var c = AimHelp.Apply(new InputCmd(0f, 0f, InputButtons.Primary), s, 0);
            Assert.That(Degrees(c), Is.EqualTo(-25f).Within(0.01f));
            Assert.That(new Vec2(c.MoveX, c.MoveY).Length, Is.EqualTo(AimHelp.Nudge).Within(1e-4f), "edging, not charging");
            // Behind or well to the side: left alone
            Assert.That(AimHelp.Apply(new InputCmd(0f, 0f, InputButtons.Primary), Close(150f), 0).MoveX, Is.EqualTo(0f));

            // In the fight it turns the robot towards the opponent
            for (int i = 0; i < SimConstants.TickRate / 2; i++) Simulation.Step(s, AimHelp.Apply(new InputCmd(0f, 0f, InputButtons.Primary), s, 0), InputCmd.Idle);
            float facing = FMath.WrapAngle((s.Robots[1].Pos - s.Robots[0].Pos).ToHeading() - s.Robots[0].Heading) * FMath.Rad2Deg;
            Assert.That(Math.Abs(facing), Is.LessThan(8f), "facing the opponent after half a second");
        }
    }
}
