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
    public class HillTests
    {
        static List<RobotLoadout> Entrants(int n, int shift = 0) =>
            Enumerable.Range(0, n).Select(i => RobotLoadout.For(GameData.Robots[(i + shift) % GameData.Robots.Count])).ToList();

        static MatchState Fight(int n = Hill.Robots, uint seed = 11, HillRules rules = null, int shift = 0)
        {
            var s = Hill.Create(Rumble.Scrapheap, Entrants(n, shift), seed, rules);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[n]);
            return s;
        }

        static void Run(MatchState s, float seconds)
        {
            for (int t = 0; t < seconds * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, new InputCmd[s.Robots.Length]);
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
        public void Four_start_in_the_corners_facing_the_hill_in_the_middle()
        {
            var s = Fight();
            Assert.That(s.Robots.All(r => r.Entered && !r.Out), Is.True);
            Assert.That(s.HillAt, Is.EqualTo(new Vec2(0f, 0f)));
            Assert.That(s.FightSeconds, Is.EqualTo(Hill.FightSeconds));
            foreach (var r in s.Robots)
            {
                Assert.That(Vec2.Distance(r.Pos, s.HillAt), Is.GreaterThan(8f), "nobody starts on the hill");
                float facing = MathF.Abs(FMath.WrapAngle((s.HillAt - r.Pos).ToHeading() - r.Heading));
                Assert.That(facing, Is.LessThan(0.01f));
            }
            Assert.That(s.Robots.Select(r => r.Pos).Distinct().Count(), Is.EqualTo(4));
        }

        [Test]
        public void A_robot_alone_on_the_hill_scores_and_two_on_it_score_nothing()
        {
            var s = Fight();
            s.Robots[0].Pos = new Vec2(0.5f, 0f);
            Run(s, 5f);
            Assert.That(s.Robots[0].HillTime, Is.EqualTo(5f).Within(0.05f));
            Assert.That(s.HillHolder, Is.EqualTo(0));
            s.Robots[1].Pos = new Vec2(-2f, 0f);
            Run(s, 3f);
            Assert.That(s.Robots[0].HillTime, Is.EqualTo(5f).Within(0.05f), "contested: no points");
            Assert.That(s.Robots[1].HillTime, Is.Zero);
            Assert.That(s.HillHolder, Is.EqualTo(-2));
            s.Robots[1].Pos = new Vec2(-9f, 0f);
            Run(s, 1f);
            Assert.That(s.Robots[0].HillTime, Is.EqualTo(6f).Within(0.05f));
        }

        [Test]
        public void The_first_to_the_target_wins_and_the_rest_are_placed_by_points()
        {
            var s = Fight(rules: new HillRules { Target = 10f, MoveEvery = 1000f });
            s.Robots[2].HillTime = 4f;
            s.Robots[3].HillTime = 6f;
            s.Robots[1].Pos = new Vec2(0f, 1f);
            Run(s, 12f);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Points));
            Assert.That(s.Winner, Is.EqualTo(1));
            Assert.That(s.FightTime, Is.EqualTo(10f).Within(0.05f));
            Assert.That(s.Robots.Select(r => r.Place), Is.EqualTo(new[] { 4, 1, 3, 2 }));
        }

        [Test]
        public void At_time_up_the_most_points_win()
        {
            var s = Fight(rules: new HillRules { MoveEvery = 1000f });
            s.Robots[3].HillTime = 20f;
            s.Robots[2].HillTime = 20f;
            s.Robots[2].Knockouts = 1; // a tie on points goes to the knockouts
            Run(s, Hill.FightSeconds + 1f);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Points));
            Assert.That(s.Winner, Is.EqualTo(2));
            Assert.That(s.Robots[3].Place, Is.EqualTo(2));
        }

        [Test]
        public void A_wreck_is_credited_and_drops_back_in_at_full_health_with_its_points()
        {
            var s = Fight();
            var victim = s.Robots[2];
            victim.HillTime = 7f;
            victim.LastHitBy = 1;
            victim.SinceHitBy = 0f;
            victim.Health = 0f;
            float wreckedAt = s.FightTime;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(s.Events.Any(e => e.Type == SimEventType.Eliminated && e.Robot == 2 && e.Other == 1 && e.Amount == 0f), Is.True);
            Assert.That(s.Robots[1].Knockouts, Is.EqualTo(1));
            Assert.That(victim.InPlay, Is.False, "out of play while it waits");
            Assert.That(victim.Out, Is.False, "but never out of the fight");
            int repairs = victim.Repairs;
            var entered = new List<SimEvent>();
            for (int t = 0; t < SimConstants.TickRate * 6; t++)
            {
                Simulation.Step(s, new InputCmd[4]);
                entered.AddRange(s.Events.Where(e => e.Type == SimEventType.Entered));
            }
            Assert.That(entered.Select(e => e.Robot), Is.EqualTo(new[] { 2 }));
            Assert.That(victim.InPlay && !victim.Disabled, Is.True);
            Assert.That(victim.Health, Is.EqualTo(victim.MaxHealth));
            Assert.That(victim.HillTime, Is.EqualTo(7f));
            Assert.That(victim.Repairs, Is.EqualTo(repairs + 1));
            Assert.That(victim.EnterAt - wreckedAt, Is.EqualTo(new HillRules().RespawnSeconds).Within(0.05f));
            Assert.That(Vec2.Distance(victim.Pos, s.HillAt), Is.GreaterThan(new HillRules().Radius + 2f), "it never lands on the hill");
        }

        [Test]
        public void The_hill_moves_to_another_spot_after_showing_where_it_goes()
        {
            var rules = new HillRules();
            var s = Fight(rules: rules);
            Run(s, rules.MoveEvery - rules.MoveNotice - 0.1f);
            Assert.That(Hill.Moving(s), Is.False);
            Run(s, 0.2f);
            Assert.That(Hill.Moving(s), Is.True);
            var next = s.HillNext;
            Assert.That(next, Is.Not.EqualTo(s.HillAt));
            Assert.That(rules.Spots, Does.Contain(next));
            Run(s, rules.MoveNotice);
            Assert.That(s.HillAt, Is.EqualTo(next));
            Assert.That(Hill.Moving(s), Is.False);
            Assert.That(s.HillMoveAt, Is.EqualTo(rules.MoveEvery * 2f));
        }

        [Test]
        public void Every_hill_spot_is_clear_of_the_hazards()
        {
            var rules = new HillRules();
            foreach (var spot in rules.Spots)
                foreach (var h in Rumble.Scrapheap.Hazards)
                    Assert.That(h.Contains(spot, rules.Radius, Rumble.Scrapheap.HalfSize), Is.False, $"{h.Id} at {spot}");
        }

        [Test]
        public void Bots_fight_over_the_hill_and_someone_wins_on_points_and_it_replays_exactly()
        {
            for (uint seed = 1; seed <= 12; seed++)
            {
                var s = Fight(seed: seed, shift: (int)seed);
                var events = Play(s, seed);
                Assert.That(s.IsOver, Is.True, $"seed {seed}");
                Assert.That(s.Reason, Is.EqualTo(WinReason.Points));
                Assert.That(s.Robots.Select(r => r.Place).OrderBy(p => p), Is.EqualTo(new[] { 1, 2, 3, 4 }));
                Assert.That(s.Robots.Sum(r => r.HillTime), Is.GreaterThan(30f), $"seed {seed}: the bots go for the hill");

                var again = Fight(seed: seed, shift: (int)seed);
                Play(again, seed);
                Assert.That(again.Winner, Is.EqualTo(s.Winner));
                Assert.That(again.FightTime, Is.EqualTo(s.FightTime));
                Assert.That(again.Robots.Select(r => r.HillTime), Is.EqualTo(s.Robots.Select(r => r.HillTime)));
            }
        }

        [Test]
        public void Some_fights_end_on_the_points_target()
        {
            // About one in seven between Hard bots, so a dozen fights can well have none
            int byTarget = Enumerable.Range(1, 60).AsParallel().Count(seed =>
            {
                var s = Fight(seed: (uint)seed, shift: seed);
                Play(s, (uint)seed);
                return s.Robots[s.Winner].HillTime >= new HillRules().Target - 0.01f;
            });
            Assert.That(byTarget, Is.GreaterThan(1));
        }


        [Test]
        public void Pays_by_place_and_knockouts_less_than_a_quick_match_win_with_knockouts_capped()
        {
            Assert.That(Hill.Coins(1, 0), Is.EqualTo(Hill.FirstCoins));
            Assert.That(Hill.Coins(4, 2), Is.EqualTo(Hill.OtherCoins + 2 * Hill.KnockoutCoins));
            Assert.That(Hill.Coins(2, 50), Is.EqualTo(Hill.SecondCoins + Hill.MaxPaidKnockouts * Hill.KnockoutCoins));
            Assert.That(Hill.Coins(0, 3), Is.Zero);
            long best = Hill.Coins(1, 99);
            long quick = Economy.MatchRewards.Coins(Economy.MatchMode.BotBackfill, true, false, Economy.FinalBlowRating.Perfect);
            Assert.That(best, Is.LessThan(quick * 2));
            Assert.That(Economy.MatchRewards.Coins(Economy.MatchMode.Hill, true, false, Economy.FinalBlowRating.None), Is.Zero);
        }
    }
}
