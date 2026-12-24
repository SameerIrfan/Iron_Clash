using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class RumbleTests
    {
        static List<RobotLoadout> Entrants(int n, int shift = 0) =>
            Enumerable.Range(0, n).Select(i => RobotLoadout.For(GameData.Robots[(i + shift) % GameData.Robots.Count])).ToList();

        static MatchState Rumble(int n, uint seed = 7, int shift = 0)
        {
            var s = Combat.Rumble.Create(Combat.Rumble.Scrapheap, Entrants(n, shift), seed);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[n]);
            return s;
        }

        /// <summary>Runs bots in every seat until the fight ends (or the tick limit); returns every event seen.</summary>
        static List<SimEvent> Play(MatchState s, uint seed, int maxTicks = SimConstants.TickRate * 400, BotDifficulty level = BotDifficulty.Hard)
        {
            var bots = s.Robots.Select((r, i) => new BotBrain(i, level, seed + (uint)i * 31u)).ToArray();
            var inputs = new InputCmd[s.Robots.Length];
            var seen = new List<SimEvent>();
            for (int t = 0; t < maxTicks && !s.IsOver; t++)
            {
                for (int i = 0; i < bots.Length; i++) inputs[i] = bots[i].Think(s);
                Simulation.Step(s, inputs);
                seen.AddRange(s.Events);
            }
            return seen;
        }

        [Test]
        public void Two_start_and_the_rest_drop_in_one_by_one_at_a_free_spot_clear_of_everyone()
        {
            var s = Rumble(6);
            Assert.That(s.Robots.Count(r => r.Entered), Is.EqualTo(2));
            Assert.That(s.Robots.Skip(2).Select(r => r.EnterAt), Is.EqualTo(new[] { 9f, 18f, 27f, 36f }));
            var events = new List<SimEvent>();
            // Robots standing still in the middle: nobody is out, so the drop-ins keep to time
            s.Robots[0].Pos = new Vec2(-1.5f, 0f);
            s.Robots[1].Pos = new Vec2(1.5f, 0f);
            for (int t = 0; t < SimConstants.TickRate * 50; t++)
            {
                Simulation.Step(s, new InputCmd[6]);
                events.AddRange(s.Events.Where(e => e.Type == SimEventType.Entered));
                foreach (var r in s.Robots.Where(r => !r.Entered && r.Spotted))
                    Assert.That(r.EnterAt - s.FightTime, Is.LessThanOrEqualTo(3.01f), "the spot is shown at most 3 s ahead");
            }
            Assert.That(events.Select(e => e.Robot), Is.EqualTo(new[] { 2, 3, 4, 5 }));
            foreach (var e in events)
            {
                float gap = s.Robots.Where(r => r.Slot < e.Robot).Min(r => Vec2.Distance(r.Pos, e.Position)); // nobody moves: they stand where they landed
                Assert.That(MathF.Max(MathF.Abs(e.Position.X), MathF.Abs(e.Position.Y)), Is.LessThan(s.Arena.HalfSize - 2f), "inside the arena");
                Assert.That(gap, Is.GreaterThan(3f), "clear of the robots already in");
            }
            Assert.That(s.Robots.All(r => r.Entered));
        }

        [Test]
        public void A_saw_moved_from_one_robot_to_another_reports_each_robots_damage_against_that_robot()
        {
            var saw = RobotLoadout.For(GameData.Robot("brawler_bolt"), AddOnDef.Of(GameData.Weapon(WeaponType.Chainsaw)));
            var foe = RobotLoadout.For(GameData.Robot("jugg_anvil"));
            var s = Combat.Rumble.Create(Combat.Rumble.Scrapheap, new List<RobotLoadout> { saw, foe, foe }, 3);
            var idle = new InputCmd[3];
            // Everyone apart and still until the third has dropped in, and the vents are dead for the second the cuts take
            while (!s.Robots[2].Entered || s.FightTime < 12f)
            {
                s.Robots[0].Pos = new Vec2(0f, -3f);
                s.Robots[1].Pos = new Vec2(-6f, 5f);
                foreach (var r in s.Robots) r.Vel = r.Knock = Vec2.Zero;
                Simulation.Step(s, idle);
            }
            var a = s.Robots[0];
            void Before(RobotSim t, RobotSim away)
            {
                a.Pos = new Vec2(0f, -3f);
                a.Heading = 0f;
                t.Pos = a.Pos + new Vec2(0f, 1f) * (Hull.Support(a, new Vec2(0f, 1f)) + Hull.Support(t, new Vec2(0f, -1f)) + 0.1f);
                t.Heading = FMath.Pi;
                away.Pos = new Vec2(6f, 5f);
                foreach (var r in s.Robots) r.Vel = r.Knock = Vec2.Zero;
            }
            float before1 = s.Robots[1].DamageTaken, before2 = s.Robots[2].DamageTaken;
            var reported = new float[3];
            var cut = new[] { new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle, InputCmd.Idle };
            void Tick(InputCmd[] inputs)
            {
                Simulation.Step(s, inputs);
                foreach (var e in s.Events)
                    if (e.Type == SimEventType.ContinuousHit && e.Robot == 0) reported[e.Other] += e.Amount;
            }
            // Three ticks on robot 1 (one hit event, then two ticks' worth waiting for the next), then straight onto robot 2
            for (int t = 0; t < 3; t++) { Before(s.Robots[1], s.Robots[2]); Tick(cut); }
            for (int t = 0; t < 8; t++) { Before(s.Robots[2], s.Robots[1]); Tick(cut); }
            Tick(idle); // the saw stops: what it was still holding goes out
            float took1 = s.Robots[1].DamageTaken - before1, took2 = s.Robots[2].DamageTaken - before2;
            Assert.That(took1, Is.GreaterThan(0f));
            Assert.That(took2, Is.GreaterThan(0f));
            Assert.That(reported[1], Is.EqualTo(took1).Within(0.01f), "robot 1's numbers are all robot 1's damage");
            Assert.That(reported[2], Is.EqualTo(took2).Within(0.01f), "and none of it is shown on robot 2");
        }

        [Test]
        public void When_the_last_two_in_go_out_together_the_one_still_waiting_drops_in_and_wins_in_the_arena()
        {
            var s = Rumble(3);
            Assert.That(s.Robots[2].Entered, Is.False);
            s.Robots[0].Health = s.Robots[1].Health = 0f; // both destroyed on the same tick
            var events = new List<SimEvent>();
            for (int t = 0; t < SimConstants.TickRate * 5 && !s.IsOver; t++)
            {
                Simulation.Step(s, new InputCmd[3]);
                events.AddRange(s.Events);
            }
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Winner, Is.EqualTo(2));
            Assert.That(s.Reason, Is.EqualTo(WinReason.Destroyed));
            Assert.That(s.Robots[2].Entered, Is.True, "it came into the arena before winning");
            Assert.That(s.Robots[2].Place, Is.EqualTo(1));
            Assert.That(MathF.Max(MathF.Abs(s.Robots[2].Pos.X), MathF.Abs(s.Robots[2].Pos.Y)), Is.LessThan(s.Arena.HalfSize), "the winner stands in the arena");
            Assert.That(events.FindIndex(e => e.Type == SimEventType.Entered && e.Robot == 2), Is.GreaterThanOrEqualTo(0), "its drop-in is announced");
            Assert.That(new[] { s.Robots[0].Place, s.Robots[1].Place }, Is.EquivalentTo(new[] { 2, 3 }));
        }

        [Test]
        public void With_one_robot_left_in_the_arena_the_next_drops_in_within_seconds()
        {
            var s = Rumble(4);
            s.Robots[1].LastHitBy = 0;
            s.Robots[1].SinceHitBy = 0f;
            s.Robots[1].Health = 0f; // destroyed this tick, credited to robot 0
            Simulation.Step(s, new InputCmd[4]);
            var out1 = s.Events.Single(e => e.Type == SimEventType.Eliminated);
            Assert.That(out1.Robot, Is.EqualTo(1));
            Assert.That(out1.Other, Is.EqualTo(0), "credited to the robot that hit it");
            Assert.That(out1.Amount, Is.EqualTo(4f), "first out of four: fourth");
            Assert.That(s.Robots[0].Knockouts, Is.EqualTo(1));
            Assert.That(s.IsOver, Is.False, "two robots still to come");
            float at = s.FightTime;
            for (int t = 0; t < SimConstants.TickRate * 4 && !s.Robots[2].Entered; t++) Simulation.Step(s, new InputCmd[4]);
            Assert.That(s.Robots[2].Entered, Is.True);
            Assert.That(s.FightTime - at, Is.LessThanOrEqualTo(3.05f), "not left alone for the full 18 s");
        }

        [Test]
        public void A_strike_lands_on_the_nearest_robot_in_reach_and_never_on_a_team_mate()
        {
            var s = Rumble(3);
            for (int t = 0; t < SimConstants.TickRate * 20 && !s.Robots[2].Entered; t++) Simulation.Step(s, new InputCmd[3]);
            var me = s.Robots[0];
            me.Pos = Vec2.Zero;
            me.Heading = 0f;
            // Robot 1 just in front, robot 2 further along the same line
            s.Robots[1].Pos = new Vec2(0f, me.Def.Front + Hull.Support(s.Robots[1], new Vec2(0f, -1f)) + 0.05f);
            s.Robots[1].Heading = FMath.Pi;
            s.Robots[2].Pos = new Vec2(0f, 9f);
            foreach (var r in s.Robots) r.Vel = r.Knock = Vec2.Zero;
            float h1 = s.Robots[1].Health, h2 = s.Robots[2].Health;
            var inputs = new InputCmd[3];
            inputs[0] = new InputCmd(0f, 0f, InputButtons.Primary);
            SimEvent? hit = null;
            for (int t = 0; t < SimConstants.TickRate * 2 && hit == null; t++)
            {
                Simulation.Step(s, inputs);
                foreach (var e in s.Events) if (e.Type == SimEventType.WeaponHit && e.Robot == 0) hit = e;
            }
            Assert.That(hit, Is.Not.Null);
            Assert.That(hit.Value.Other, Is.EqualTo(1));
            Assert.That(s.Robots[1].Health, Is.LessThan(h1));
            Assert.That(s.Robots[2].Health, Is.EqualTo(h2));

            // The same on one team: no harm done
            var t2 = Rumble(3);
            for (int t = 0; t < SimConstants.TickRate * 20 && !t2.Robots[2].Entered; t++) Simulation.Step(t2, new InputCmd[3]);
            t2.Robots[1].Team = 0;
            t2.Robots[0].Pos = Vec2.Zero;
            t2.Robots[0].Heading = 0f;
            t2.Robots[1].Pos = new Vec2(0f, t2.Robots[0].Def.Front + Hull.Support(t2.Robots[1], new Vec2(0f, -1f)) + 0.05f);
            t2.Robots[1].Heading = FMath.Pi;
            t2.Robots[2].Pos = new Vec2(0f, 9f);
            foreach (var r in t2.Robots) r.Vel = r.Knock = Vec2.Zero;
            float mate = t2.Robots[1].Health;
            TestRun(t2, SimConstants.TickRate * 2, inputs);
            Assert.That(t2.Robots[1].Health, Is.EqualTo(mate), "a team-mate is never struck");
        }

        static void TestRun(MatchState s, int ticks, InputCmd[] inputs)
        {
            for (int i = 0; i < ticks && !s.IsOver; i++) Simulation.Step(s, inputs);
        }

        [Test]
        public void The_pits_open_late_and_a_robot_over_one_is_out_credited_to_whoever_pushed_it()
        {
            var s = Rumble(3);
            var rules = s.Rumble;
            Assert.That(Combat.Rumble.PitWidthAt(rules, rules.PitsFrom), Is.EqualTo(0f));
            Assert.That(Combat.Rumble.PitWidthAt(rules, rules.PitsFrom + rules.PitGrowSeconds), Is.EqualTo(rules.PitMaxWidth));
            Assert.That(rules.PitsFrom, Is.GreaterThanOrEqualTo(rules.EntryInterval + rules.PitsAfterLastEntry), "not before the last robot is in");

            // Everyone parked in the middle until the pits are open two metres (wider than any robot reaches past its centre,
            // so one pinned to the wall is over the gap)
            while (Combat.Rumble.PitWidth(s) < 2f)
            {
                s.Robots[0].Pos = new Vec2(-2f, 0f);
                s.Robots[1].Pos = new Vec2(2f, 0f);
                if (s.Robots[2].Entered) s.Robots[2].Pos = new Vec2(0f, 3f);
                foreach (var r in s.Robots) r.Vel = r.Knock = Vec2.Zero;
                Simulation.Step(s, new InputCmd[3]);
                Assert.That(s.Events.Any(e => e.Type == SimEventType.Eliminated), Is.False);
            }
            // Robot 1 is shoved by robot 2 and ends up over the edge
            var r1 = s.Robots[1];
            r1.LastHitBy = 2;
            r1.SinceHitBy = 1f;
            r1.Pos = new Vec2(s.Arena.HalfSize - 0.5f, 0f);
            Simulation.Step(s, new InputCmd[3]);
            var e1 = s.Events.Single(e => e.Type == SimEventType.Eliminated);
            Assert.That(e1.Robot, Is.EqualTo(1));
            Assert.That(e1.Zone, Is.EqualTo(HitZone.Rear), "fell");
            Assert.That(e1.Other, Is.EqualTo(2));
            Assert.That(r1.Fell && r1.Out, Is.True);
            Assert.That(r1.Place, Is.EqualTo(3));
            Assert.That(s.Robots[2].Knockouts, Is.EqualTo(1));

            // The last fall ends it at once: no Final Blow on a robot down a pit
            s.Robots[2].Pos = new Vec2(0f, -(s.Arena.HalfSize - 0.5f));
            s.Robots[2].SinceHitBy = 99f;
            Simulation.Step(s, new InputCmd[3]);
            Assert.That(s.IsOver);
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Robots[0].Place, Is.EqualTo(1));
            Assert.That(s.Robots[2].Place, Is.EqualTo(2));
            Assert.That(s.Robots[0].Knockouts, Is.EqualTo(0), "a robot that drove into the pit unaided is nobody's knockout");
        }

        [Test]
        public void Destroying_the_last_robot_brings_the_Final_Blow()
        {
            var s = Rumble(3);
            s.Robots[1].Health = 0f;
            Simulation.Step(s, new InputCmd[3]);
            for (int t = 0; t < SimConstants.TickRate * 5 && !s.Robots[2].Entered; t++) Simulation.Step(s, new InputCmd[3]);
            s.Robots[2].Health = 0f;
            s.Robots[2].LastHitBy = 0;
            s.Robots[2].SinceHitBy = 0f;
            Simulation.Step(s, new InputCmd[3]);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Loser, Is.EqualTo(2));
            var start = s.Events.Single(e => e.Type == SimEventType.FinalBlowStart);
            Assert.That(start.Other, Is.EqualTo(2));
            var tap = new InputCmd[3];
            for (int t = 0; t < SimConstants.TickRate * 4 && !s.IsOver; t++)
            {
                tap[0] = s.FinalBlowElapsed > 1f ? new InputCmd(0f, 0f, InputButtons.FinalBlowTap) : InputCmd.Idle;
                Simulation.Step(s, tap);
            }
            Assert.That(s.IsOver);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Destroyed));
        }

        [Test]
        public void At_time_up_the_robots_still_in_are_placed_by_health_left()
        {
            var s = Rumble(4);
            float end = s.Rumble.EntryInterval * 1.7f; // after the third robot is in, before the fourth
            s.FightSeconds = end;
            s.PhaseTimer = end;
            for (int t = 0; t < SimConstants.TickRate * 40 && !s.IsOver; t++)
            {
                // Everyone stands apart and still, so nothing changes but the health set below
                for (int i = 0; i < 4; i++)
                    if (s.Robots[i].Entered) { s.Robots[i].Pos = new Vec2(-6f + 4f * i, 0f); s.Robots[i].Vel = s.Robots[i].Knock = Vec2.Zero; }
                s.Robots[0].Health = s.Robots[0].MaxHealth * 0.5f;
                s.Robots[1].Health = s.Robots[1].MaxHealth * 0.9f;
                Simulation.Step(s, new InputCmd[4]);
            }
            Assert.That(s.IsOver);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Timeout));
            Assert.That(s.Robots[2].Entered, Is.True, "robot 2 dropped in at its time");
            Assert.That(s.Robots[3].Entered, Is.False, "robot 3 was still waiting");
            Assert.That(s.Robots.Select(r => r.Place), Is.EqualTo(new[] { 3, 2, 1, 4 }), "robot 2 untouched, robot 1 at 90%, robot 0 at 50%, then the one still waiting");
            Assert.That(s.Winner, Is.EqualTo(2));
        }

        [Test]
        public void Bot_rumbles_end_with_every_robot_placed_once_and_replay_exactly()
        {
            int timeouts = 0, finals = 0;
            for (int m = 0; m < 6; m++)
            {
                int n = 3 + m % 6;
                var s = Rumble(n, (uint)(100 + m), m);
                var events = Play(s, (uint)(9 + m));
                Assert.That(s.IsOver, $"rumble {m} finished");
                if (s.Reason == WinReason.Timeout) timeouts++;
                if (events.Any(e => e.Type == SimEventType.FinalBlowStart)) finals++;
                Assert.That(s.Robots.Select(r => r.Place).OrderBy(p => p), Is.EqualTo(Enumerable.Range(1, n)), $"rumble {m}: places 1 to {n}");
                if (s.Reason != WinReason.Draw) Assert.That(s.Robots[s.Winner].Place, Is.EqualTo(1));
                int outs = events.Count(e => e.Type == SimEventType.Eliminated);
                Assert.That(s.Robots.Sum(r => r.Knockouts), Is.LessThanOrEqualTo(outs));
                Assert.That(events.Count(e => e.Type == SimEventType.Entered), Is.EqualTo(n - 2));

                // The same seeds play the same fight
                var again = Rumble(n, (uint)(100 + m), m);
                Play(again, (uint)(9 + m));
                Assert.That(again.Robots.Select(r => r.Place), Is.EqualTo(s.Robots.Select(r => r.Place)));
                Assert.That(again.Tick, Is.EqualTo(s.Tick));
            }
            Assert.That(timeouts, Is.LessThan(6), "most rumbles end in a knockout");
        }

        [Test]
        public void Nobody_starts_or_drops_in_on_a_hazard()
        {
            var s = Rumble(8);
            foreach (var r in s.Robots.Take(2))
                foreach (var h in s.Arena.Hazards) Assert.That(h.Contains(r.Pos, r.Radius + 1f, s.Arena.HalfSize), Is.False, $"{r.Def.Id} starts on {h.Id}");
            for (int t = 0; t < SimConstants.TickRate * 120; t++)
            {
                Simulation.Step(s, new InputCmd[8]);
                foreach (var e in s.Events.Where(e => e.Type == SimEventType.Entered))
                    foreach (var h in s.Arena.Hazards)
                        Assert.That(h.Contains(e.Position, s.Robots[e.Robot].Radius + 1f, s.Arena.HalfSize), Is.False, $"drops in on {h.Id}");
            }
        }

        [Test]
        public void Each_drop_in_and_each_knockout_patches_up_the_robots_that_have_been_fighting()
        {
            var s = Rumble(4);
            var r0 = s.Robots[0];
            r0.Health = r0.MaxHealth * 0.4f;
            r0.Pos = new Vec2(-3f, 0f);
            s.Robots[1].Pos = new Vec2(3f, 0f);
            while (!s.Robots[2].Entered) Simulation.Step(s, new InputCmd[4]);
            // Left alone it has also had its breather (1.5% a second after 3 s), then the pit crew's 30%
            Assert.That(r0.HealthFraction, Is.GreaterThan(0.4f + 0.3f));
            float before = r0.Health;
            s.Robots[1].Health = 0f;
            s.Robots[1].LastHitBy = 0;
            s.Robots[1].SinceHitBy = 0f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(r0.Health, Is.EqualTo(MathF.Min(r0.MaxHealth, before + r0.MaxHealth * (s.Rumble.KnockoutRepair + s.Rumble.RestRepair * SimConstants.Dt))).Within(r0.MaxHealth * 0.02f), "salvage for the knockout");
        }

        [Test]
        public void Coins_go_by_place_with_a_little_for_each_knockout()
        {
            Assert.That(Combat.Rumble.Coins(1, 0), Is.EqualTo(70));
            Assert.That(Combat.Rumble.Coins(2, 1), Is.EqualTo(53));
            Assert.That(Combat.Rumble.Coins(3, 0), Is.EqualTo(30));
            Assert.That(Combat.Rumble.Coins(6, 2), Is.EqualTo(31));
            Assert.That(Combat.Rumble.Coins(1, 20), Is.EqualTo(70 + 8 * Combat.Rumble.MaxPaidKnockouts), "knockouts are capped");
            Assert.That(Combat.Rumble.Coins(0, 3), Is.EqualTo(0), "left early");
            // Never more than a Quick Match win against a bot, which also costs repairs
            Assert.That(Combat.Rumble.Coins(1, Combat.Rumble.MaxPaidKnockouts), Is.LessThanOrEqualTo(
                Economy.MatchRewards.Coins(Economy.MatchMode.BotBackfill, true, false, Economy.FinalBlowRating.Perfect) * 2));
        }

        [Test]
        public void A_rumble_leaves_no_lasting_damage_and_counts_for_missions_but_not_extras()
        {
            var mode = Economy.MatchMode.Rumble;
            Assert.That(Economy.MatchRewards.AppliesPersistentDamage(mode), Is.False);
            Assert.That(Economy.MatchRewards.Coins(mode, true, false, Economy.FinalBlowRating.Perfect), Is.EqualTo(0), "paid by place instead");
            Assert.That(Progression.Milestones.PaysExtras(mode), Is.False, "no first-win doubling or streak bonus");
            Assert.That(Progression.DailyMissions.Counts(new Progression.MatchSummary { Mode = mode, Won = true }), Is.True);
            Assert.That(Progression.DailyMissions.Counts(new Progression.MatchSummary { Mode = mode, Left = true }), Is.False);
        }

        [Test]
        public void At_their_widest_the_pits_leave_every_hazard_on_solid_floor()
        {
            // A vent or blade half over the void would look wrong and would fire at robots that cannot be there
            var rules = new RumbleRules();
            float edge = Combat.Rumble.Scrapheap.HalfSize - rules.PitMaxWidth;
            foreach (var hz in Combat.Rumble.Scrapheap.Hazards)
            {
                float reachX = MathF.Abs(hz.Center.X) + (hz.Shape == HazardShape.Circle ? hz.Radius : hz.HalfExtents.X);
                float reachY = MathF.Abs(hz.Center.Y) + (hz.Shape == HazardShape.Circle ? hz.Radius : hz.HalfExtents.Y);
                Assert.That(MathF.Max(reachX, reachY), Is.LessThan(edge), hz.Id);
            }
        }

        [Test]
        public void Only_three_to_eight_robots_make_a_rumble()
        {
            Assert.Throws<System.ArgumentException>(() => Combat.Rumble.Create(Combat.Rumble.Scrapheap, Entrants(2), 1));
            Assert.Throws<System.ArgumentException>(() => Combat.Rumble.Create(Combat.Rumble.Scrapheap, Entrants(9), 1));
            var clone = Rumble(5).Clone();
            Assert.That(clone.Robots.Length, Is.EqualTo(5));
            Assert.That(clone.Rumble, Is.Not.Null);
        }

        [Test]
        public void A_robots_crowd_number_counts_in_a_scrap_rumble_and_nowhere_else()
        {
            var six = GameData.Robots.Take(6).Select(r => RobotLoadout.For(r)).ToList();
            foreach (var r in Combat.Rumble.Create(Combat.Rumble.Scrapheap, six, 5u).Robots)
                Assert.That(r.RuleDamage, Is.EqualTo(r.Def.CrowdDamage), r.Def.Name);
            foreach (var other in new[] { Hill.Create(Combat.Rumble.Scrapheap, six, 5u), Meltdown.Create(Combat.Rumble.Scrapheap, six, 5u), Simulation.CreateMatch(Arenas.All[0], six[3], six[5], 5u) })
                foreach (var r in other.Robots) Assert.That(r.RuleDamage, Is.EqualTo(1f), r.Def.Name);
        }

        static AddOnDef[] TwoAddOns(RobotDef robot, System.Random rng)
        {
            var fits = GameData.AllAddOns().Where(robot.CanMount).ToList();
            var one = fits[rng.Next(fits.Count)];
            fits.Remove(one);
            return new[] { one, fits[rng.Next(fits.Count)] };
        }

        /// <summary>Bots with random add-ons, as in the game: none wins far more or less than its share (RoboRage once won 0.46 of it).</summary>
        [Test]
        public void No_robot_is_hopeless_or_a_must_have_in_a_scrap_rumble()
        {
            const int rumbles = 480;
            var wins = new System.Collections.Concurrent.ConcurrentBag<string>();
            var entries = new System.Collections.Concurrent.ConcurrentBag<string>();
            System.Threading.Tasks.Parallel.For(0, rumbles, m =>
            {
                var rng = new System.Random(m);
                // Every robot comes in as often as any other, in every place of the order
                var crew = Enumerable.Range(0, 6).Select(i => GameData.Robots[(m + i * (1 + 2 * (m / 8 % 4))) % GameData.Robots.Count]).ToList();
                var s = Combat.Rumble.Create(Combat.Rumble.Scrapheap, crew.Select(r => RobotLoadout.For(r, TwoAddOns(r, rng))).ToList(), (uint)(900 + m));
                var bots = Enumerable.Range(0, 6).Select(i => new BotBrain(i, (m + i) % 2 == 0 ? BotDifficulty.Normal : BotDifficulty.Hard, (uint)(m * 31 + i))).ToArray();
                var inputs = new InputCmd[6];
                for (int t = 0; t < 60 * 240 && !s.IsOver; t++)
                {
                    for (int i = 0; i < 6; i++) inputs[i] = bots[i].Think(s);
                    Simulation.Step(s, inputs);
                }
                foreach (var r in crew) entries.Add(r.Name);
                if (s.Winner >= 0) wins.Add(crew[s.Winner].Name);
            });
            foreach (var r in GameData.Robots)
            {
                double share = wins.Count(w => w == r.Name) * 6.0 / entries.Count(e => e == r.Name);
                TestContext.Out.WriteLine($"{r.Name}: {share:0.00}");
                Assert.That(share, Is.InRange(0.6, 1.45), r.Name);
            }
        }

        [Test]
        public void The_two_that_open_a_scrap_rumble_start_with_more_health_and_no_other_brawl_does()
        {
            var four = Enumerable.Range(0, 4).Select(_ => RobotLoadout.For(GameData.Robots[0])).ToList();
            var s = Combat.Rumble.Create(Combat.Rumble.Scrapheap, four, 5u);
            float plain = s.Robots[2].MaxHealth, more = plain * (1f + s.Rumble.OpenerBonus);
            foreach (int i in new[] { 0, 1 })
            {
                Assert.That(s.Robots[i].MaxHealth, Is.EqualTo(more).Within(0.01f));
                Assert.That(s.Robots[i].Health, Is.EqualTo(more).Within(0.01f), "full from the start");
            }
            Assert.That(s.Robots[3].Health, Is.EqualTo(plain));
            foreach (var other in new[] { Hill.Create(Combat.Rumble.Scrapheap, four, 5u), PushOut.Create(Combat.Rumble.Scrapheap, four, 5u), Meltdown.Create(Combat.Rumble.Scrapheap, four, 5u) })
                Assert.That(other.Robots[0].MaxHealth, Is.EqualTo(other.Robots[2].MaxHealth));
        }
    }
}
