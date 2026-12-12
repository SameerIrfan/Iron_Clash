using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>
    /// Footprints (Combat.Hull): robots meet where their models do and never pass into each other, they stay inside the
    /// walls whichever way they are turned, and a weapon hits exactly as far as its Range past the attacker's front.
    /// </summary>
    [TestFixture]
    public class HullTests
    {
        static float WorstOverlap(MatchState s)
        {
            float worst = 0f;
            for (int i = 0; i < Hull.Count(s.Robots[0].Def); i++)
            for (int j = 0; j < Hull.Count(s.Robots[1].Def); j++)
                if (Hull.Box(s.Robots[0], i).Overlaps(Hull.Box(s.Robots[1], j), out _, out float depth)) worst = MathF.Max(worst, depth);
            return worst;
        }

        [Test]
        public void Robots_never_pass_into_each_other_in_bot_fights()
        {
            var robots = GameData.Robots.ToArray();
            float worst = 0f;
            for (int m = 0; m < 16; m++)
            {
                var a = RobotLoadout.For(robots[m % robots.Length]);
                var b = RobotLoadout.For(robots[(m * 3 + 1) % robots.Length]);
                var s = Simulation.CreateMatch(m % 2 == 0 ? Arenas.ScrapYard : Arenas.FurnacePit, a, b, (uint)(m + 1) * 2654435761u);
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)m * 2654435761u + 5);
                var bot1 = new BotBrain(1, BotDifficulty.Hard, (uint)m * 2654435761u + 9);
                for (int t = 0; t < SimConstants.TickRate * 60 && !s.IsOver; t++)
                {
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                    worst = MathF.Max(worst, WorstOverlap(s));
                }
            }
            // A push can leave a sliver for one tick; anything a player could see would be centimetres
            Assert.That(worst, Is.LessThan(0.03f));
        }

        [Test]
        public void Robots_pushed_together_stop_where_their_footprints_touch()
        {
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("striker_dart")), RobotLoadout.For(GameData.Robot("jugg_bulwark")));
            TestMatches.FaceOff(s, 1f);
            TestMatches.Run(s, SimConstants.TickRate * 2, new InputCmd(0f, 1f, InputButtons.None), new InputCmd(0f, -1f, InputButtons.None));
            // Nose to nose: the lance tip meets the wedge, not the bodies
            float apart = (s.Robots[1].Pos - s.Robots[0].Pos).Length;
            Assert.That(apart, Is.EqualTo(GameData.Robot("striker_dart").Front + GameData.Robot("jugg_bulwark").Front).Within(0.05f));
        }

        [Test]
        public void A_robot_turned_any_way_stays_inside_the_walls()
        {
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("striker_dart")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var r = s.Robots[0];
            for (int k = 0; k < 16; k++)
            {
                r.Pos = new Vec2(s.Arena.HalfSize + 3f, s.Arena.HalfSize * 0.5f);
                r.Heading = k * FMath.Pi / 8f;
                r.Vel = r.Knock = Vec2.Zero;
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                for (int i = 0; i < Hull.Count(r.Def); i++)
                for (int c = 0; c < 4; c++)
                    Assert.That(Hull.Box(r, i).Corner(c).X, Is.LessThanOrEqualTo(s.Arena.HalfSize + 1e-3f), $"heading {k * 22.5f} degrees");
            }
        }

        [TestCase(WeaponType.SledgeHammer)]
        [TestCase(WeaponType.SpikeLance)]
        [TestCase(WeaponType.Rammer)]
        [TestCase(WeaponType.ShockClaws)]
        [TestCase(WeaponType.Wedge)]
        [TestCase(WeaponType.SawDisc)]
        [TestCase(WeaponType.ElectricShocker)]
        [TestCase(WeaponType.Flamethrower)]
        public void A_weapon_reaches_exactly_its_range_past_the_front(WeaponType weapon)
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", weapon), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var me = s.Robots[0];
            var w = me.Primary.Def;
            TestMatches.FaceOff(s, w.Range - 0.02f);
            Assert.That(Simulation.InReach(me, s.Robots[1], w), Is.True, "just inside its reach");
            TestMatches.FaceOff(s, w.Range + 0.02f);
            Assert.That(Simulation.InReach(me, s.Robots[1], w), Is.False, "just past its reach");
        }

        [Test]
        public void A_target_beside_a_narrow_weapon_is_missed()
        {
            // The lance strikes straight ahead: a robot touching Dart's flank is not on its point
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("striker_dart")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var me = s.Robots[0];
            var foe = s.Robots[1];
            me.Pos = Vec2.Zero;
            me.Heading = 0f;
            foe.Heading = FMath.Pi * 0.5f;
            foe.Pos = new Vec2(me.Def.Body.HalfWidth + foe.Def.Body.Front + 0.05f, 0f);
            Assert.That(Simulation.InReach(me, foe, me.Primary.Def), Is.False);
            // Turned to face it, it is
            me.Heading = FMath.Pi * 0.5f;
            foe.Pos = new Vec2(me.Def.Front + foe.Def.Body.Front + 0.3f, 0f);
            Assert.That(Simulation.InReach(me, foe, me.Primary.Def), Is.True);
        }
    }
}
