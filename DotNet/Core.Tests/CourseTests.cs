using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The dodge course (README 7j): gates in order, hits that cost time, and targets set for each robot.</summary>
    [TestFixture]
    public class CourseTests
    {
        static MatchState Course(RobotLoadout me = null)
        {
            var s = Simulation.CreateMatch(Arenas.ScrapYard, me ?? RobotLoadout.For(GameData.Robots[0]), RobotLoadout.For(GameData.Robots[0]), 7919u);
            s.Training = true;
            s.Sparring = true;
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            return s;
        }

        static void Put(MatchState s, Vec2 at)
        {
            var r = s.Robots[0];
            r.Pos = at;
            r.Vel = r.Knock = Vec2.Zero;
        }

        [Test]
        public void Gates_count_only_in_order()
        {
            var s = Course();
            var c = new DodgeCourse();
            int told = 0;
            c.OnGate = n => told = n;
            Put(s, DodgeCourse.Gates[1]);
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            c.Observe(s);
            Assert.That(c.Passed, Is.EqualTo(0), "the second gate before the first does not count");
            Put(s, DodgeCourse.Gates[0]);
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            c.Observe(s);
            Assert.That(c.Passed, Is.EqualTo(1));
            Assert.That(told, Is.EqualTo(1));
            Assert.That(c.Next, Is.EqualTo(DodgeCourse.Gates[1]));
            // Round the whole lap and the first gate is next again
            for (int i = 1; i < DodgeCourse.Gates.Length; i++)
            {
                Put(s, DodgeCourse.Gates[i]);
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                c.Observe(s);
            }
            Assert.That(c.Passed, Is.EqualTo(DodgeCourse.Gates.Length));
            Assert.That(c.NextIndex, Is.EqualTo(0));
        }

        [Test]
        public void A_blade_costs_three_seconds_once_however_long_it_cuts()
        {
            var s = Course();
            var c = new DodgeCourse();
            var blades = s.Arena.Hazards.First(h => h.Id == "blades_west");
            // Wait until the blades cut, then stand on them right through
            while (blades.PhaseAt(s.FightTime) != HazardPhase.Active) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            float until = s.FightTime + blades.ActiveSeconds;
            while (s.FightTime < until)
            {
                Put(s, blades.Center);
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                c.Observe(s);
            }
            Assert.That(c.Hits, Is.EqualTo(1));
            Assert.That(c.Penalty, Is.EqualTo(DodgeCourse.HitPenalty));
            Assert.That(c.TimeLeft(s, 45f), Is.EqualTo(45f - s.FightTime - DodgeCourse.HitPenalty).Within(1e-4f));
        }

        [Test]
        public void The_dummy_landing_a_strike_costs_time_too()
        {
            var s = Course();
            var c = new DodgeCourse();
            var d = new SparringDummy();
            // Park right in front of the dummy and wait for its strike
            var dummy = s.Robots[1];
            var at = dummy.Pos + Vec2.FromHeading(dummy.Heading) * (s.Robots[0].Radius + dummy.Radius + 0.25f);
            for (int i = 0; i < 200 && c.Hits == 0; i++)
            {
                Put(s, at);
                s.Robots[0].Heading = (dummy.Pos - at).ToHeading();
                Simulation.Step(s, InputCmd.Idle, d.Think(s));
                d.Observe(s);
                c.Observe(s);
            }
            // Out of reach while the dummy judges its strike: a hit, and one penalty
            Put(s, DodgeCourse.Gates[7]);
            for (int i = 0; i < 30; i++)
            {
                Simulation.Step(s, InputCmd.Idle, d.Think(s));
                d.Observe(s);
                c.Observe(s);
            }
            Assert.That(d.Hits, Is.EqualTo(1));
            Assert.That(c.Hits, Is.EqualTo(1));
            Assert.That(c.Penalty, Is.EqualTo(DodgeCourse.HitPenalty));
        }

        [Test]
        public void Every_robot_gets_round_and_its_targets_are_its_own()
        {
            var course = Trials.Get("course");
            Assert.That(course.Kind, Is.EqualTo(TrialKind.Course));
            var dummy = RobotLoadout.For(GameData.Robots[0]);
            foreach (var r in GameData.Robots)
            {
                float par = Trials.Par(course, Arenas.ScrapYard, RobotLoadout.For(r), dummy);
                Assert.That(par, Is.InRange(20f, 70f), r.Id);
                Assert.That(Trials.Par(course, Arenas.ScrapYard, RobotLoadout.For(r), dummy), Is.EqualTo(par), "nothing random: the same robot, the same par");
                var t = Trials.TargetsFor(course, par);
                Assert.That(t[0], Is.LessThan(t[1]));
                Assert.That(t[1], Is.LessThan(t[2]));
                Assert.That(t[2], Is.EqualTo((int)System.MathF.Round(par)), "gold is the plain driver's score");
            }
        }

        [Test]
        public void Timing_the_blades_beats_driving_straight_through()
        {
            // A driver that waits off a blade strip while it warns or cuts gets further than one that never waits
            int plain = 0, careful = 0;
            foreach (var robot in new[] { "brawler_bolt", "ripper_roborage", "trickster_yarddog" })
            {
                plain += Run(robot, false);
                careful += Run(robot, true);
            }
            Assert.That(careful, Is.GreaterThan(plain + 10));
        }

        static int Run(string robot, bool careful)
        {
            var s = Course(RobotLoadout.For(GameData.Robot(robot)));
            var d = new SparringDummy();
            var c = new DodgeCourse();
            while (c.TimeLeft(s, 45f) > 0f)
            {
                var cmd = c.Drive(s);
                var r = s.Robots[0];
                if (careful)
                    foreach (var h in s.Arena.Hazards)
                    {
                        if (h.Type == HazardType.EdgeSpikes)
                        {
                            bool edgeGate = c.NextIndex == 0 || c.NextIndex >= 6;
                            if (edgeGate && h.PhaseAt(s.FightTime + 0.6f) != HazardPhase.Idle && Vec2.Distance(r.Pos, c.Next) < 3.5f && !h.Contains(r.Pos, r.Radius, s.Arena)) cmd = InputCmd.Idle;
                            continue;
                        }
                        if (h.Type != HazardType.FloorBlades) continue;
                        float eta = Vec2.Distance(r.Pos, h.Center) / System.MathF.Max(1f, r.Stats.Speed);
                        bool soon = h.PhaseAt(s.FightTime + eta) != HazardPhase.Idle || h.PhaseAt(s.FightTime) != HazardPhase.Idle;
                        bool ahead = Vec2.Dot(c.Next - r.Pos, h.Center - r.Pos) > 0f && Vec2.Distance(r.Pos, h.Center) < 4f && !h.Contains(r.Pos, r.Radius, s.Arena);
                        if (soon && ahead) cmd = InputCmd.Idle;
                    }
                Simulation.Step(s, cmd, d.Think(s));
                d.Observe(s);
                c.Observe(s);
            }
            return c.Passed;
        }
    }
}
