using System.Collections.Generic;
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
        static MatchState Course(RobotLoadout me = null, ArenaDef arena = null)
        {
            var s = Simulation.CreateTraining(arena ?? Arenas.ScrapYard, me ?? RobotLoadout.For(GameData.Robots[0]), RobotLoadout.For(GameData.Robots[0]), 7919u);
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
            var c = new DodgeCourse(s.Arena);
            int told = 0;
            c.OnGate = n => told = n;
            Put(s, c.Gates[1]);
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            c.Observe(s);
            Assert.That(c.Passed, Is.EqualTo(0), "the second gate before the first does not count");
            Put(s, c.Gates[0]);
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            c.Observe(s);
            Assert.That(c.Passed, Is.EqualTo(1));
            Assert.That(told, Is.EqualTo(1));
            Assert.That(c.Next, Is.EqualTo(c.Gates[1]));
            // Round the whole lap and the first gate is next again
            for (int i = 1; i < c.Gates.Length; i++)
            {
                Put(s, c.Gates[i]);
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                c.Observe(s);
            }
            Assert.That(c.Passed, Is.EqualTo(c.Gates.Length));
            Assert.That(c.NextIndex, Is.EqualTo(0));
        }

        [Test]
        public void A_blade_costs_three_seconds_once_however_long_it_cuts()
        {
            var s = Course();
            var c = new DodgeCourse(s.Arena);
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
            var c = new DodgeCourse(s.Arena);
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
            Put(s, c.Gates[7]);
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

        static readonly string[] CourseIds = { "course", "course_furnace", "course_substation", "course_cage" };

        [Test]
        public void Every_gate_can_be_reached_and_each_course_crosses_its_arenas_floor_hazards()
        {
            foreach (var id in CourseIds)
            {
                var arena = Arenas.ById(Trials.Get(id).Arena);
                var gates = DodgeCourse.GatesIn(arena);
                var big = GameData.Robots.OrderByDescending(r => r.Radius).First();
                foreach (var g in gates) Assert.That(arena.EdgeDistance(g) + big.Radius, Is.LessThan(arena.HalfSize + DodgeCourse.GateRadius * 0.8f), $"{id}: {g.X}, {g.Y}");
                for (int i = 0; i < gates.Length; i++)
                    Assert.That(Vec2.Distance(gates[i], gates[(i + 1) % gates.Length]), Is.GreaterThan(DodgeCourse.GateRadius * 2f), $"{id}: gates {i} and the next stand apart");
                foreach (var h in arena.Hazards.Where(h => h.Type != HazardType.EdgeSpikes)) // the walls' spikes are the edge of the road
                    Assert.That(Enumerable.Range(0, gates.Length).Any(i => Enumerable.Range(0, 21).Any(k =>
                        h.Contains(gates[i] + (gates[(i + 1) % gates.Length] - gates[i]) * (k / 20f), big.Radius, arena))), $"{id} goes over {h.Id}");
            }
        }

        [TestCaseSource(nameof(CourseIds))]
        public void Every_robot_gets_round_and_its_targets_are_its_own(string id)
        {
            var course = Trials.Get(id);
            Assert.That(course.Kind, Is.EqualTo(TrialKind.Course));
            var arena = Arenas.ById(course.Arena);
            var dummy = RobotLoadout.For(GameData.Robots[0]);
            foreach (var r in GameData.Robots)
            {
                float par = Trials.Par(course, arena, RobotLoadout.For(r), dummy);
                TestContext.Out.WriteLine($"{id} {r.Name}: par {par:0.0}");
                Assert.That(par, Is.InRange(15f, 70f), r.Id);
                Assert.That(Trials.Par(course, arena, RobotLoadout.For(r), dummy), Is.EqualTo(par), "nothing random: the same robot, the same par");
                var t = Trials.TargetsFor(course, par);
                Assert.That(t[0], Is.LessThan(t[1]));
                Assert.That(t[1], Is.LessThan(t[2]));
                Assert.That(t[2], Is.EqualTo((int)System.MathF.Round(par * course.ParShares[2])), "gold is the plain driver's score, or close to it");
            }
        }

        [Test]
        public void The_cages_pit_stays_shut_for_the_whole_course()
        {
            float seconds = Trials.Get("course_cage").Seconds;
            Assert.That(seconds, Is.LessThanOrEqualTo(Arenas.PitOpensAt), "the way round crosses its doors");
            Assert.That(Arenas.OverOpenPit(Arenas.Cage, seconds - SimConstants.Dt, Vec2.Zero), Is.False);
        }

        // ---------- Ghosts ----------

        [Test]
        public void A_ghost_is_timed_by_the_clock_so_a_hit_makes_it_wait()
        {
            var g = new CourseGhost();
            // 2 m/s along X; hit after two seconds (three gone from the clock); one gate at 1 s and one at 3 s of driving
            for (int i = 1; i <= 120; i++)
            {
                float t = i / 30f, clock = t + (t > 2f ? 3f : 0f);
                g.Record(new Vec2(t * 2f, 0f), 1f, t >= 3f ? 2 : t >= 1f ? 1 : 0, clock);
            }
            Assert.That(g.Passed, Is.EqualTo(2));
            Assert.That(g.GateAt(1), Is.EqualTo(1f).Within(0.05f));
            Assert.That(g.GateAt(2), Is.EqualTo(6f).Within(0.05f), "three seconds of driving and three of penalty");
            Assert.That(g.GateAt(3), Is.Null);
            g.At(1.5f, out var pos, out float heading);
            Assert.That(pos.X, Is.EqualTo(3f).Within(0.2f));
            Assert.That(heading, Is.EqualTo(1f).Within(0.02f));
            g.At(3f, out var a, out _);
            g.At(4.8f, out var b, out _);
            Assert.That(Vec2.Distance(a, b), Is.LessThan(0.01f), "it stands still while the hit is paid for");
            g.At(99f, out var end, out _);
            Assert.That(end.X, Is.EqualTo(8f).Within(0.3f));
        }

        [Test]
        public void A_ghost_turns_the_short_way_round()
        {
            var g = new CourseGhost();
            g.Record(Vec2.Zero, 3.1f, 0, 0f);
            g.Record(Vec2.Zero, -3.1f, 0, 1f / CourseGhost.Rate);
            g.At(0.5f / CourseGhost.Rate, out _, out float h);
            Assert.That(System.MathF.Abs(h), Is.EqualTo(System.MathF.PI).Within(0.05f));
        }

        [TestCaseSource(nameof(CourseIds))]
        public void The_gold_pace_is_a_drive_that_wins_gold_and_survives_being_saved(string id)
        {
            var trial = Trials.Get(id);
            var arena = Arenas.ById(trial.Arena);
            var dummy = RobotLoadout.For(GameData.Robots[0]);
            foreach (var r in GameData.Robots)
            {
                var me = RobotLoadout.For(r);
                int gold = Trials.TargetsFor(trial, Trials.Par(trial, arena, me, dummy))[2];
                var g = Trials.PaceGhost(trial, arena, me, dummy);
                Assert.That(g.Passed, Is.InRange(gold, gold + 10), r.Id);
                Assert.That(g.Length, Is.InRange(trial.Seconds - 0.3f, trial.Seconds + DodgeCourse.HitPenalty + 0.3f)); // a hit at the very end runs past the time
                string text = g.Encode();
                Assert.That(text.Length, Is.LessThan(3000));
                var back = CourseGhost.Decode(text);
                Assert.That(back.Passed, Is.EqualTo(g.Passed));
                for (float t = 0f; t < 45f; t += 0.37f)
                {
                    g.At(t, out var p, out float h);
                    back.At(t, out var q, out float k);
                    Assert.That(Vec2.Distance(p, q), Is.LessThan(0.02f));
                    Assert.That(Vec2.Distance(Vec2.FromHeading(h), Vec2.FromHeading(k)), Is.LessThan(0.03f));
                }
                for (int n = 1; n <= g.Passed; n++)
                {
                    Assert.That(back.GateAt(n), Is.EqualTo(g.GateAt(n)).Within(0.006f));
                    g.At(g.GateAt(n).Value, out var at, out _);
                    Assert.That(Vec2.Distance(at, DodgeCourse.GatesIn(arena)[(n - 1) % DodgeCourse.GatesIn(arena).Length]), Is.LessThan(DodgeCourse.GateRadius + 1.2f), $"{r.Id} gate {n}");
                }
            }
        }

        static CourseGhost Drive(int gates, float every)
        {
            var g = new CourseGhost();
            for (int i = 0; i <= 45 * 30; i++) g.Record(new Vec2(i * 0.001f, 0f), 0f, System.Math.Min(gates, (int)(i / 30f / every)), i / 30f);
            return g;
        }

        [Test]
        public void Only_a_better_drive_replaces_a_robots_ghost()
        {
            var kept = new List<GhostRecord>();
            Assert.That(Trials.KeepGhost(kept, "course", "brawler_bolt", new CourseGhost()), Is.False, "no gate, no ghost");
            Assert.That(Trials.KeepGhost(kept, "course", "brawler_bolt", Drive(20, 2f)), Is.True);
            Assert.That(Trials.KeepGhost(kept, "course", "brawler_bolt", Drive(19, 1f)), Is.False);
            Assert.That(Trials.KeepGhost(kept, "course", "brawler_bolt", Drive(20, 2.1f)), Is.False, "as many gates, but later");
            Assert.That(Trials.KeepGhost(kept, "course", "brawler_bolt", Drive(20, 1.9f)), Is.True, "as many gates, sooner");
            Assert.That(Trials.KeepGhost(kept, "course", "jugg_anvil", Drive(12, 3f)), Is.True, "another robot has its own");
            Assert.That(kept.Count, Is.EqualTo(2));
            Assert.That(Trials.GhostOf(kept, "course", "brawler_bolt").Passed, Is.EqualTo(20));
            Assert.That(Trials.GhostOf(kept, "course_cage", "brawler_bolt"), Is.Null);
            foreach (var r in GameData.Robots) Trials.KeepGhost(kept, "course_furnace", r.Id, Drive(10, 3f));
            Assert.That(kept.Count, Is.EqualTo(Trials.GhostsKept), "the oldest go");
            Assert.That(Trials.GhostOf(kept, "course", "brawler_bolt"), Is.Null);
            Assert.That(Trials.Clean(kept), Is.EqualTo(0));
        }

        [Test]
        public void Damaged_ghosts_are_dropped()
        {
            string good = Drive(5, 3f).Encode();
            var bytes = System.Convert.FromBase64String(good);
            Assert.That(CourseGhost.Decode(null), Is.Null);
            Assert.That(CourseGhost.Decode("not base 64!"), Is.Null);
            Assert.That(CourseGhost.Decode(System.Convert.ToBase64String(bytes.Take(bytes.Length - 1).ToArray())), Is.Null, "cut short");
            for (int n = 0; n < 12; n++) Assert.That(CourseGhost.Decode(System.Convert.ToBase64String(bytes.Take(n).ToArray())), Is.Null);
            var kept = new List<GhostRecord>
            {
                null, new GhostRecord { Trial = "dodge", Robot = "brawler_bolt", Drive = good }, new GhostRecord { Trial = "course", Robot = null, Drive = good },
                new GhostRecord { Trial = "course", Robot = "brawler_bolt", Drive = good }, new GhostRecord { Trial = "course", Robot = "brawler_bolt", Drive = good },
                new GhostRecord { Trial = "course", Robot = "jugg_anvil", Drive = "AAAA" }, new GhostRecord { Trial = null, Robot = null, Drive = null },
            };
            Assert.That(Trials.Clean(kept), Is.EqualTo(6));
            Assert.That(kept.Count, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(CourseIds))]
        public void Timing_the_hazards_beats_the_plain_driver_that_sets_gold(string id)
        {
            // The same driver, but it learns where a short wait at a gate pays (each hit costs three seconds): what a player who
            // reads the warnings gains. Gold has to be within that, for a light robot and a heavy one.
            var trial = Trials.Get(id);
            var arena = Arenas.ById(trial.Arena);
            var robots = new[] { "brawler_bolt", "jugg_anvil", "trickster_yarddog" };
            // Looking one, two and three gates ahead: any drive found shows what can be done
            var drives = robots.SelectMany(robot => new[] { 1, 2, 3 }.Select(ahead => (robot, ahead))).ToArray()
                .AsParallel().Select(x => (x.robot, passed: Learn(x.robot, arena, trial.Seconds, x.ahead))).ToList();
            foreach (var robot in robots)
            {
                float par = Trials.Par(trial, arena, RobotLoadout.For(GameData.Robot(robot)), RobotLoadout.For(GameData.Robots[0]));
                int best = drives.Where(x => x.robot == robot).Max(x => x.passed);
                TestContext.Out.WriteLine($"{id} {robot}: gold {par:0.0}, timed {best}");
                Assert.That(best, Is.GreaterThanOrEqualTo(Trials.TargetsFor(trial, par)[2] + 2), robot);
            }
        }

        static int Learn(string robot, ArenaDef arena, float seconds, int ahead)
        {
            var waits = new List<float>();
            while (waits.Count < 80)
            {
                float bestWait = 0f, bestTime = float.MaxValue;
                foreach (float w in new[] { 0f, 0.4f, 0.8f, 1.2f, 1.6f, 2.2f, 2.8f })
                {
                    waits.Add(w);
                    float time = Replay(robot, arena, waits, waits.Count + ahead, out _);
                    waits.RemoveAt(waits.Count - 1);
                    if (time < bestTime - 0.05f) { bestTime = time; bestWait = w; }
                }
                waits.Add(bestWait);
                if (bestTime >= seconds) break;
            }
            Replay(robot, arena, waits, int.MaxValue, out int best);
            return best;
        }

        /// <summary>Drives the course, waiting waits[n] seconds after n gates; the time on the clock (hits counted) when the given gate is reached.</summary>
        static float Replay(string robot, ArenaDef arena, List<float> waits, int untilGate, out int passed)
        {
            var s = Course(RobotLoadout.For(GameData.Robot(robot)), arena);
            var d = new SparringDummy();
            var c = new DodgeCourse(arena);
            float since = s.FightTime;
            c.OnGate = _ => since = s.FightTime;
            while (c.TimeLeft(s, 45f) > 0f && c.Passed < untilGate)
            {
                bool wait = c.Passed < waits.Count && s.FightTime - since < waits[c.Passed];
                Simulation.Step(s, wait ? InputCmd.Idle : c.Drive(s), d.Think(s));
                d.Observe(s);
                c.Observe(s);
            }
            passed = c.Passed;
            return 45f - c.TimeLeft(s, 45f);
        }
    }
}
