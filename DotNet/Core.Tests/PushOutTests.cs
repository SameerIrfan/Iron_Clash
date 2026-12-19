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
    public class PushOutTests
    {
        static List<RobotLoadout> Entrants(int n, int shift = 0) =>
            Enumerable.Range(0, n).Select(i => RobotLoadout.For(GameData.Robots[(i + shift) % GameData.Robots.Count])).ToList();

        static MatchState Fight(int n = PushOut.Robots, uint seed = 11, PushRules rules = null, int shift = 0)
        {
            var s = PushOut.Create(PushOut.Plate, Entrants(n, shift), seed, rules);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[n]);
            return s;
        }

        static void Run(MatchState s, float seconds, InputCmd[] inputs = null)
        {
            inputs ??= new InputCmd[s.Robots.Length];
            for (int t = 0; t < seconds * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, inputs);
        }

        static List<SimEvent> Play(MatchState s, uint seed, BotDifficulty level = BotDifficulty.Hard)
        {
            var bots = s.Robots.Select((r, i) => new BotBrain(i, level, seed + (uint)i * 31u)).ToArray();
            var inputs = new InputCmd[s.Robots.Length];
            var seen = new List<SimEvent>();
            for (int t = 0; t < SimConstants.TickRate * 400 && !s.IsOver; t++)
            {
                for (int i = 0; i < bots.Length; i++) inputs[i] = bots[i].Think(s);
                Simulation.Step(s, inputs);
                seen.AddRange(s.Events);
            }
            return seen;
        }

        [Test]
        public void Four_start_in_the_corners_on_the_platform_and_nothing_can_hurt_them()
        {
            var s = Fight();
            var rules = new PushRules();
            Assert.That(s.Robots.Length, Is.EqualTo(4));
            Assert.That(Rumble.PitWidth(s), Is.EqualTo(rules.StartPit).Within(0.05f), "the drop is there from the start");
            foreach (var r in s.Robots)
            {
                Assert.That(r.InPlay, Is.True);
                Assert.That(PushOut.EdgeGap(s, r.Pos), Is.GreaterThan(3f), "each starts well inside the edge");
                Assert.That(Vec2.Dot(Vec2.FromHeading(r.Heading), (-r.Pos).Normalized), Is.GreaterThan(0.99f), "facing the middle");
                Assert.That(r.RuleDamage, Is.Zero);
            }
            var events = Play(s, 3);
            Assert.That(s.IsOver, Is.True);
            foreach (var r in s.Robots)
            {
                Assert.That(r.Health, Is.EqualTo(r.MaxHealth), $"slot {r.Slot} took no damage");
                Assert.That(r.DamageTaken, Is.Zero);
                Assert.That(r.Shields.All(sh => sh.Health == sh.MaxHealth), Is.True, $"slot {r.Slot}'s shields are untouched");
            }
            Assert.That(events.Any(e => e.Type == SimEventType.ShieldBroken || e.Type == SimEventType.Disabled), Is.False);
        }

        [Test]
        public void Driving_a_robot_over_the_edge_is_a_ring_out_and_it_drops_back_in()
        {
            var s = Fight(2);
            var a = s.Robots[0];
            var b = s.Robots[1];
            float edge = PushOut.PlatformHalf(s, s.FightTime);
            b.Pos = new Vec2(0f, edge - 1.6f);
            b.Heading = new Vec2(1f, 0f).ToHeading(); // side on: easiest to shove
            a.Pos = new Vec2(0f, b.Pos.Y - 3.2f);
            a.Heading = new Vec2(0f, 1f).ToHeading();
            var drive = new[] { new InputCmd(0f, 1f, InputButtons.None), InputCmd.Idle };
            var events = new List<SimEvent>();
            for (int t = 0; t < 3 * SimConstants.TickRate && b.Entered; t++)
            {
                Simulation.Step(s, drive);
                events.AddRange(s.Events);
            }
            Assert.That(b.Entered, Is.False, "pushed off");
            Assert.That(b.Fell, Is.True);
            Assert.That(b.Falls, Is.EqualTo(1));
            Assert.That(a.Knockouts, Is.EqualTo(1), "the pusher scores the ring-out");
            Assert.That(a.Entered, Is.True, "the pusher stopped at the edge");
            var fall = events.Single(e => e.Type == SimEventType.Eliminated);
            Assert.That(fall.Robot, Is.EqualTo(1));
            Assert.That(fall.Other, Is.EqualTo(0));

            Run(s, new PushRules().RespawnSeconds + 0.2f);
            Assert.That(b.InPlay, Is.True, "back in");
            Assert.That(b.Fell, Is.False);
            Assert.That(b.Disabled, Is.False);
            Assert.That(PushOut.EdgeGap(s, b.Pos), Is.GreaterThan(2f), "dropped back in well inside the edge");
            Assert.That(a.Knockouts, Is.EqualTo(1), "points kept");
        }

        [Test]
        public void A_fall_with_nobody_pushing_scores_for_nobody()
        {
            var s = Fight();
            var r = s.Robots[2];
            r.Pos = new Vec2(PushOut.PlatformHalf(s, s.FightTime) + 0.5f, 0f);
            Run(s, 0.05f);
            Assert.That(r.Falls, Is.EqualTo(1));
            Assert.That(s.Robots.Sum(x => x.Knockouts), Is.Zero);

            // A push long ago does not count either
            var q = s.Robots[3];
            q.LastHitBy = 0;
            q.SinceHitBy = new PushRules().CreditSeconds + 1f;
            q.Pos = new Vec2(-PushOut.PlatformHalf(s, s.FightTime) - 0.5f, 0f);
            Run(s, 0.05f);
            Assert.That(q.Falls, Is.EqualTo(1));
            Assert.That(s.Robots[0].Knockouts, Is.Zero);
        }

        [Test]
        public void The_platform_shrinks_all_fight_and_a_rumbles_pits_still_open_from_nothing()
        {
            var rules = new PushRules();
            var s = Fight();
            Assert.That(Rumble.PitWidthAt(s.Rumble, 0f), Is.EqualTo(rules.StartPit).Within(1e-4f));
            Assert.That(Rumble.PitWidthAt(s.Rumble, rules.ShrinkSeconds / 2f), Is.EqualTo((rules.StartPit + rules.EndPit) / 2f).Within(1e-3f));
            Assert.That(Rumble.PitWidthAt(s.Rumble, rules.ShrinkSeconds + 30f), Is.EqualTo(rules.EndPit).Within(1e-4f));
            Assert.That(PushOut.PlatformHalf(s, PushOut.FightSeconds), Is.GreaterThan(4f), "room to fight to the end");

            var rumble = new RumbleRules();
            Assert.That(Rumble.PitWidthAt(rumble, rumble.PitsFrom), Is.Zero);
            Assert.That(Rumble.PitWidthAt(rumble, rumble.PitsFrom + rumble.PitGrowSeconds), Is.EqualTo(rumble.PitMaxWidth).Within(1e-4f));
        }

        [Test]
        public void The_first_to_the_target_wins_and_time_up_goes_by_ring_outs_then_fewest_falls()
        {
            var s = Fight();
            int target = new PushRules().Target;
            s.Robots[2].Knockouts = target - 1;
            s.Robots[1].Knockouts = 2;
            s.Robots[3].Knockouts = 2;
            s.Robots[3].Falls = 1;
            s.Robots[2].Knockouts = target;
            Run(s, 0.05f);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Winner, Is.EqualTo(2));
            Assert.That(s.Reason, Is.EqualTo(WinReason.Points));
            Assert.That(s.Robots.Select(r => r.Place), Is.EqualTo(new[] { 4, 2, 1, 3 }));

            var t = Fight();
            t.Robots[0].Knockouts = 1;
            t.Robots[0].Falls = 3;
            t.Robots[3].Knockouts = 1;
            Run(t, PushOut.FightSeconds + 1f);
            Assert.That(t.IsOver, Is.True);
            Assert.That(t.Winner, Is.EqualTo(3), "same ring-outs, fewer falls");
            Assert.That(t.Robots[0].Place, Is.EqualTo(2));
        }

        [Test]
        public void Bots_push_each_other_off_and_someone_wins_and_it_replays_exactly()
        {
            int byTarget = 0;
            foreach (var level in new[] { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard })
                for (uint seed = 1; seed <= 6; seed++)
                {
                    var s = Fight(seed: seed, shift: (int)seed);
                    Play(s, seed, level);
                    Assert.That(s.IsOver, Is.True, $"{level} seed {seed}");
                    Assert.That(s.Reason, Is.EqualTo(WinReason.Points));
                    Assert.That(s.Robots.Select(r => r.Place).OrderBy(p => p), Is.EqualTo(new[] { 1, 2, 3, 4 }));
                    int rings = s.Robots.Sum(r => r.Knockouts), falls = s.Robots.Sum(r => r.Falls);
                    Assert.That(rings, Is.GreaterThan(4), $"{level} seed {seed}: the bots push");
                    Assert.That(rings, Is.GreaterThanOrEqualTo(falls * 3 / 4), "most falls are somebody's ring-out");
                    if (s.Robots[s.Winner].Knockouts >= new PushRules().Target) byTarget++;

                    var again = Fight(seed: seed, shift: (int)seed);
                    Play(again, seed, level);
                    Assert.That(again.Winner, Is.EqualTo(s.Winner));
                    Assert.That(again.FightTime, Is.EqualTo(s.FightTime));
                    Assert.That(again.Robots.Select(r => r.Knockouts), Is.EqualTo(s.Robots.Select(r => r.Knockouts)));
                }
            Assert.That(byTarget, Is.GreaterThan(9), "most fights end on the target");
        }

        [Test]
        public void Pays_by_place_and_ring_outs_less_than_a_quick_match_win_with_ring_outs_capped()
        {
            Assert.That(PushOut.Coins(1, 0), Is.EqualTo(PushOut.FirstCoins));
            Assert.That(PushOut.Coins(4, 2), Is.EqualTo(PushOut.OtherCoins + 2 * PushOut.RingOutCoins));
            Assert.That(PushOut.Coins(2, 50), Is.EqualTo(PushOut.SecondCoins + PushOut.MaxPaidRingOuts * PushOut.RingOutCoins));
            Assert.That(PushOut.Coins(0, 3), Is.Zero);
            long quick = Economy.MatchRewards.Coins(Economy.MatchMode.BotBackfill, true, false, Economy.FinalBlowRating.Perfect);
            Assert.That(PushOut.Coins(1, 99), Is.LessThan(quick * 2));
            Assert.That(Economy.MatchRewards.Coins(Economy.MatchMode.PushOut, true, false, Economy.FinalBlowRating.None), Is.Zero);
            Assert.That(Tuning.Apply("push.ringout_coins=6", out string problem), Is.True, problem);
            Assert.That(PushOut.Coins(3, 1), Is.EqualTo(PushOut.ThirdCoins + 6));
            Assert.That(Tuning.Apply("push.ringout_coins=4", out problem), Is.True, problem);
        }

    }
}
