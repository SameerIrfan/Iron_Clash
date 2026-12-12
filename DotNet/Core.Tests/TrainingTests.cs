using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Practice on a training dummy: no timer, no knockouts, both robots are repaired when left alone.</summary>
    [TestFixture]
    public class TrainingTests
    {
        static readonly InputCmd Hammer = new InputCmd(0, 0, InputButtons.Primary);

        static MatchState Training(RobotLoadout dummy = null)
        {
            var s = Simulation.CreateMatch(Arenas.ScrapYard, TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer),
                dummy ?? TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), 42);
            s.Training = true;
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            return s;
        }

        /// <summary>Puts the player right in front of the dummy, facing it.</summary>
        static void StandInFront(MatchState s)
        {
            var me = s.Robots[0];
            var dummy = s.Robots[1];
            me.Pos = dummy.Home - new Vec2(0f, me.Radius + dummy.Radius + 0.3f);
            me.Heading = 0f;
            me.Vel = me.Knock = Vec2.Zero;
        }

        static int Ticks(float seconds) => (int)(seconds / SimConstants.Dt) + 1;

        [Test]
        public void Never_times_out()
        {
            var s = Training();
            TestMatches.Run(s, Ticks(SimConstants.MatchSeconds + 30f), InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(s.FightTime, Is.GreaterThan(SimConstants.MatchSeconds));
        }

        [Test]
        public void A_knocked_out_dummy_is_repaired_instead_of_ending_the_match()
        {
            var s = Training();
            StandInFront(s);
            s.Robots[1].Health = 1f;
            TestMatches.Run(s, Ticks(2f), Hammer, InputCmd.Idle);
            var dummy = s.Robots[1];
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(dummy.Disabled, Is.False);
            Assert.That(dummy.Repairs, Is.GreaterThan(0));
        }

        [Test]
        public void The_dummy_stays_put_and_takes_only_the_players_damage()
        {
            var s = Training();
            StandInFront(s);
            var dummy = s.Robots[1];
            var home = dummy.Home;
            TestMatches.Run(s, Ticks(6f), Hammer, InputCmd.Idle);
            Assert.That((dummy.Pos - home).Length, Is.LessThan(1e-4f));
            Assert.That(s.Robots[0].DamageDealt, Is.GreaterThan(0f));
            Assert.That(dummy.EnvironmentDamageTaken, Is.EqualTo(0f));
            Assert.That(s.Robots[0].DamageDealt, Is.EqualTo(dummy.DamageTaken).Within(0.01f));
        }

        [Test]
        public void The_player_cannot_be_knocked_out_either()
        {
            var s = Training();
            s.Robots[0].Health = 0f;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(s.Robots[0].Health, Is.EqualTo(s.Robots[0].MaxHealth));
        }

        [Test]
        public void Damage_stays_while_hits_keep_coming_and_is_repaired_after_a_pause()
        {
            var s = Training();
            var dummy = s.Robots[1];
            dummy.Health -= 100f;
            dummy.DamageTaken += 100f;
            TestMatches.Run(s, Ticks(SimConstants.TrainingRepairSeconds - 0.5f), InputCmd.Idle, InputCmd.Idle);
            Assert.That(dummy.Health, Is.LessThan(dummy.MaxHealth));
            dummy.DamageTaken += 1f; // another hit restarts the wait
            TestMatches.Run(s, Ticks(SimConstants.TrainingRepairSeconds - 0.5f), InputCmd.Idle, InputCmd.Idle);
            Assert.That(dummy.Health, Is.LessThan(dummy.MaxHealth));
            TestMatches.Run(s, Ticks(1f), InputCmd.Idle, InputCmd.Idle);
            Assert.That(dummy.Health, Is.EqualTo(dummy.MaxHealth));
            Assert.That(dummy.Repairs, Is.EqualTo(1));
        }

        [Test]
        public void Broken_shields_come_back_with_the_repair()
        {
            var loadout = RobotLoadout.For(GameData.Robot("jugg_anvil"), AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)));
            var s = Training(loadout);
            var shield = s.Robots[1].Shields[0];
            float full = shield.Health;
            shield.Health = 0f;
            s.Robots[1].Health = 0f;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(shield.Health, Is.EqualTo(full));
        }

        [Test]
        public void An_ordinary_match_is_unaffected()
        {
            var s = Training();
            s.Training = false;
            s.Robots[1].Health = 0f;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
            Assert.That(s.Robots[1].Repairs, Is.EqualTo(0));
        }
    }
}
