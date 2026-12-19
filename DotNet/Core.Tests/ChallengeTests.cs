using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class ChallengeTests
    {
        const long Day = 20427; // 5 Dec 2025

        [Test]
        public void A_day_has_the_same_challenge_for_everyone_and_a_new_rule_each_day()
        {
            var a = DailyChallenge.For(Day);
            var b = DailyChallenge.For(Day);
            Assert.That((b.Rule, b.RivalId, b.Robot, b.Arena.Id), Is.EqualTo((a.Rule, a.RivalId, a.Robot, a.Arena.Id)));
            var seen = new HashSet<ChallengeRule>();
            var rivals = new HashSet<string>();
            for (long d = Day - 300; d < Day + 300; d++)
            {
                var c = DailyChallenge.For(d);
                Assert.That(c.Rule, Is.Not.EqualTo(DailyChallenge.RuleFor(d - 1)), $"day {d}");
                Assert.That(c.Rival.Robots, Does.Contain(c.Robot));
                Assert.That(GameData.Robots.Any(r => r.Id == c.Robot));
                seen.Add(c.Rule);
                rivals.Add(c.RivalId);
            }
            Assert.That(seen.Count, Is.EqualTo(DailyChallenge.Rules.Length));
            Assert.That(rivals.Count, Is.EqualTo(Rivals.All.Count));
            // Every rule once in each run of six days from a block's start
            for (long block = 3400; block < 3410; block++)
                Assert.That(Enumerable.Range(0, 6).Select(i => DailyChallenge.RuleFor(block * 6 + i)).Distinct().Count(), Is.EqualTo(6));
        }

        [Test]
        public void The_reward_is_there_once_a_day()
        {
            long now = Day * 86400L + 3600;
            Assert.That(DailyChallenge.RewardOpen(Day - 1, now));
            Assert.That(DailyChallenge.RewardOpen(Day, now), Is.False);
            Assert.That(DailyChallenge.SecondsLeft(now), Is.EqualTo(86400 - 3600));
            Assert.That(DailyChallenge.Today(now).Day, Is.EqualTo(Day));
        }

        static MatchState Fight(ChallengeRule? rule)
        {
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("brawler_bolt")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            if (rule.HasValue) DailyChallenge.Apply(s, rule.Value);
            TestMatches.FaceOff(s, 0.1f);
            return s;
        }

        /// <summary>Bolt hits the Anvil once; returns the damage done and how far the Anvil was knocked.</summary>
        static (float damage, float knock) OneHit(ChallengeRule? rule)
        {
            var s = Fight(rule);
            float before = s.Robots[1].Health;
            float knock = 0f;
            for (int i = 0; i < SimConstants.TickRate; i++)
            {
                Simulation.Step(s, new InputCmd(0, 0, i == 0 ? InputButtons.Primary : InputButtons.None), InputCmd.Idle);
                knock = System.MathF.Max(knock, s.Robots[1].Knock.Length);
            }
            return (before - s.Robots[1].Health, knock);
        }

        [Test]
        public void The_rules_change_the_fight()
        {
            var plain = OneHit(null);
            Assert.That(plain.damage, Is.GreaterThan(0f));
            Assert.That(OneHit(ChallengeRule.GlassCannons).damage, Is.EqualTo(plain.damage * DailyChallenge.GlassDamage).Within(0.5f));
            Assert.That(OneHit(ChallengeRule.HeavyHitters).knock, Is.GreaterThan(plain.knock * 1.8f));

            // Overcharged: twice the energy back over the same time
            float Regained(ChallengeRule? rule)
            {
                var s = Fight(rule);
                s.Robots[0].Energy = 0f;
                for (int i = 0; i < SimConstants.TickRate; i++) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                return s.Robots[0].Energy;
            }
            Assert.That(Regained(ChallengeRule.Overcharged), Is.EqualTo(Regained(null) * DailyChallenge.OverchargedRegen).Within(0.01f));

            // Sudden Death: half health and a 90-second clock
            var sd = Simulation.CreateMatch(Arenas.ScrapYard, RobotLoadout.For(GameData.Robot("brawler_bolt")), RobotLoadout.For(GameData.Robot("jugg_anvil")), 1);
            DailyChallenge.Apply(sd, ChallengeRule.SuddenDeath);
            Assert.That(sd.Robots.All(r => r.HealthFraction <= DailyChallenge.SuddenDeathHealth + 0.001f));
            while (sd.Phase == MatchPhase.Countdown) Simulation.Step(sd, InputCmd.Idle, InputCmd.Idle);
            Assert.That(sd.PhaseTimer, Is.EqualTo(DailyChallenge.SuddenDeathSeconds).Within(0.05f));
        }

        [Test]
        public void A_hazard_storm_brings_the_hazards_round_twice_as_often()
        {
            foreach (var arena in Arenas.All)
            {
                var storm = DailyChallenge.Storm(arena);
                Assert.That(storm.Id, Is.EqualTo(arena.Id), "it looks like the same arena");
                for (int i = 0; i < arena.Hazards.Count; i++)
                {
                    if (arena.Hazards[i].Type == HazardType.Pit)
                    {
                        Assert.That(storm.Hazards[i].PhaseAt(Arenas.PitOpensAt - Arenas.PitWarning - 0.1f), Is.EqualTo(HazardPhase.Idle), "the pit opens at its usual time");
                        continue;
                    }
                    Assert.That(storm.Hazards[i].Period, Is.EqualTo(arena.Hazards[i].Period / DailyChallenge.StormHazards).Within(0.6f));
                    Assert.That(storm.Hazards[i].WarningSeconds, Is.GreaterThanOrEqualTo(1f), "still warned a second ahead");
                    Assert.That(storm.Hazards[i].ActiveSeconds, Is.EqualTo(arena.Hazards[i].ActiveSeconds));
                }
            }
            Assert.That(Arenas.ScrapYard.Hazards[0].IdleSeconds, Is.EqualTo(4f), "the real arena is untouched");
        }

        [Test]
        public void Every_rule_plays_out_to_an_end()
        {
            foreach (var rule in DailyChallenge.Rules)
            {
                var a = RobotLoadout.For(GameData.Robot("brawler_riveter"));
                var b = RobotLoadout.For(GameData.Robot("ripper_roborage"));
                if (rule == ChallengeRule.BareMetal) { a.AddOns.Clear(); b.AddOns.Clear(); }
                var arena = rule == ChallengeRule.HazardStorm ? DailyChallenge.Storm(Arenas.FurnacePit) : Arenas.FurnacePit;
                var s = Simulation.CreateMatch(arena, a, b, 9);
                DailyChallenge.Apply(s, rule);
                var bots = new[] { new BotBrain(0, BotDifficulty.Hard, 3), new BotBrain(1, BotDifficulty.Normal, 4) };
                for (int i = 0; i < SimConstants.TickRate * 240 && !s.IsOver; i++) Simulation.Step(s, bots[0].Think(s), bots[1].Think(s));
                Assert.That(s.IsOver, rule.ToString());
                TestContext.WriteLine($"{rule}: {s.Reason} after {s.FightTime:0} s");
            }
        }
    }
}
