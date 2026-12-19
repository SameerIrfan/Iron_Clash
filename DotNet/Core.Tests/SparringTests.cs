using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The training dummy that strikes back (Appendix A, 6n).</summary>
    [TestFixture]
    public class SparringTests
    {
        static readonly InputCmd Hammer = new InputCmd(0, 0, InputButtons.Primary);

        static MatchState Sparring(RobotLoadout me = null)
        {
            var s = Simulation.CreateMatch(Arenas.ScrapYard, me ?? TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer),
                TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), 42);
            s.Training = true;
            s.Sparring = true;
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            return s;
        }

        /// <summary>The player right in front of the dummy, facing it.</summary>
        static void StandInFront(MatchState s)
        {
            var me = s.Robots[0];
            var dummy = s.Robots[1];
            var toward = Vec2.FromHeading(dummy.Heading);
            me.Pos = dummy.Pos + toward * (me.Radius + dummy.Radius + 0.25f);
            me.Heading = (dummy.Pos - me.Pos).ToHeading();
            me.Vel = me.Knock = Vec2.Zero;
        }

        static void Tick(MatchState s, SparringDummy d, InputCmd player)
        {
            var cmd = d.Think(s);
            Simulation.Step(s, player, cmd);
            d.Observe(s);
        }

        static int Ticks(float seconds) => (int)(seconds / SimConstants.Dt) + 1;

        [Test]
        public void It_warns_then_strikes_a_player_who_stands_still()
        {
            var s = Sparring();
            StandInFront(s);
            var d = new SparringDummy();
            var seen = new List<SparOutcome>();
            d.OnOutcome = seen.Add;
            float tellSeen = 0f;
            int swingTick = -1, firstTell = -1;
            for (int i = 0; i < Ticks(3f); i++)
            {
                Tick(s, d, InputCmd.Idle);
                if (d.Tell > 0f && firstTell < 0) firstTell = i;
                tellSeen = System.Math.Max(tellSeen, d.Tell);
                foreach (var e in s.Events) if (e.Type == SimEventType.WeaponSwing && e.Robot == 1 && swingTick < 0) swingTick = i;
            }
            Assert.That(tellSeen, Is.EqualTo(1f).Within(0.05f), "the tell fills before the strike");
            Assert.That(swingTick - firstTell, Is.GreaterThanOrEqualTo(Ticks(SparringDummy.TellSeconds) - 2), "it warns for the whole tell");
            Assert.That(d.Thrown, Is.GreaterThanOrEqualTo(1));
            Assert.That(d.Hits, Is.GreaterThanOrEqualTo(1));
            Assert.That(seen, Does.Contain(SparOutcome.Hit));
            Assert.That(s.IsOver, Is.False);
            Assert.That(Vec2.Distance(s.Robots[1].Pos, s.Robots[1].Home), Is.LessThan(0.01f), "still bolted down");
        }

        [Test]
        public void Backing_off_in_the_tell_dodges_and_a_hit_back_punishes_it()
        {
            var s = Sparring();
            StandInFront(s);
            var d = new SparringDummy();
            var me = s.Robots[0];
            // Wait for the tell, then reverse straight away from the dummy
            int guard = 0;
            while (d.Tell <= 0f && guard++ < Ticks(3f)) Tick(s, d, InputCmd.Idle);
            Assert.That(d.Tell, Is.GreaterThan(0f));
            float hp = me.Health;
            var away = (me.Pos - s.Robots[1].Pos).Normalized;
            for (int i = 0; i < Ticks(SparringDummy.TellSeconds + 0.6f) && d.Dodged == 0; i++)
            {
                // Heading away to back off: the robot turns and drives off
                Tick(s, d, new InputCmd(away.X, away.Y, InputButtons.None));
            }
            Assert.That(d.Dodged, Is.EqualTo(1));
            Assert.That(d.Hits, Is.EqualTo(0));
            Assert.That(me.Health, Is.EqualTo(hp), "the strike missed");

            // Straight back in while its weapon recovers: a hit now punishes the dodge
            StandInFront(s);
            for (int i = 0; i < Ticks(0.8f) && d.Punished == 0; i++) Tick(s, d, Hammer);
            Assert.That(d.Punished, Is.EqualTo(1));
        }

        [Test]
        public void A_front_shield_blocks_it()
        {
            var shielded = TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer);
            shielded.AddOns.Add(AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)));
            var s = Sparring(shielded);
            StandInFront(s);
            var d = new SparringDummy();
            for (int i = 0; i < Ticks(2.5f) && d.Thrown == 0 || d.Striking; i++) Tick(s, d, InputCmd.Idle);
            Assert.That(d.Blocked, Is.EqualTo(1));
            Assert.That(d.Hits, Is.EqualTo(0));
        }

        [Test]
        public void It_turns_to_face_the_player_but_slower_than_a_robot_turns()
        {
            var s = Sparring();
            var dummy = s.Robots[1];
            var me = s.Robots[0];
            // Off to its right side, out of reach
            float right = dummy.Heading + System.MathF.PI / 2f;
            me.Pos = dummy.Pos + Vec2.FromHeading(right) * 4f;
            me.Vel = me.Knock = Vec2.Zero;
            var d = new SparringDummy();
            float start = dummy.Heading;
            Tick(s, d, InputCmd.Idle);
            float step = System.MathF.Abs(FMath.WrapAngle(dummy.Heading - start)) * 180f / System.MathF.PI;
            Assert.That(step, Is.LessThanOrEqualTo(SparringDummy.TurnDegrees * SimConstants.Dt + 0.01f));
            for (int i = 0; i < Ticks(1.5f); i++) Tick(s, d, InputCmd.Idle);
            float off = System.MathF.Abs(FMath.WrapAngle((me.Pos - dummy.Pos).ToHeading() - dummy.Heading)) * 180f / System.MathF.PI;
            Assert.That(off, Is.LessThan(5f));
            Assert.That(d.Thrown, Is.EqualTo(0), "out of reach: no strike");
        }

        [Test]
        public void A_drill_plays_the_same_for_the_same_moves()
        {
            string Run()
            {
                var s = Sparring();
                StandInFront(s);
                var d = new SparringDummy();
                for (int i = 0; i < Ticks(12f); i++)
                {
                    // Step in and out on a rhythm, swinging when close
                    bool back = (i / 40) % 2 == 1;
                    var away = (s.Robots[0].Pos - s.Robots[1].Pos).Normalized;
                    var cmd = back ? new InputCmd(away.X, away.Y, InputButtons.None) : new InputCmd(-away.X, -away.Y, InputButtons.Primary);
                    Tick(s, d, cmd);
                }
                return $"{d.Thrown} {d.Dodged} {d.Blocked} {d.Hits} {d.Punished} {s.Robots[0].Health:0.000} {s.Robots[1].DamageTaken:0.000}";
            }
            string a = Run();
            Assert.That(Run(), Is.EqualTo(a));
            Assert.That(a.Split(' ')[0], Is.Not.EqualTo("0"), "it struck: " + a);
        }
    }
}
