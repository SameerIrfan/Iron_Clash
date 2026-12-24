using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Team Brawl (README, Appendix A 6o): two teams of three, robots that go down and are got running by a team-mate.</summary>
    [TestFixture]
    public class TeamBrawlTests
    {
        static List<RobotLoadout> Team(int shift) =>
            Enumerable.Range(0, TeamBrawl.Side).Select(i => RobotLoadout.For(GameData.Robots[(i * 3 + shift) % GameData.Robots.Count])).ToList();

        /// <summary>A fight past its countdown, everyone parked far apart so nothing happens by itself.</summary>
        static MatchState Fight(uint seed = 5)
        {
            var s = TeamBrawl.Create(Rumble.Scrapheap, Team(0), Team(1), seed);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[6]);
            Vec2[] corners = { new Vec2(-11f, -11f), new Vec2(0f, -11f), new Vec2(11f, -11f), new Vec2(11f, 11f), new Vec2(0f, 11f), new Vec2(-11f, 11f) };
            for (int i = 0; i < 6; i++) s.Robots[i].Pos = corners[i];
            return s;
        }

        static List<SimEvent> Run(MatchState s, float seconds)
        {
            var events = new List<SimEvent>();
            for (int t = 0; t < seconds * SimConstants.TickRate && !s.IsOver; t++) { Simulation.Step(s, new InputCmd[6]); events.AddRange(s.Events); }
            return events;
        }

        static void Wreck(MatchState s, int slot, int by = -1)
        {
            var r = s.Robots[slot];
            r.Health = 0f;
            if (by >= 0) { r.LastHitBy = by; r.SinceHitBy = 0f; }
            Simulation.Step(s, new InputCmd[6]);
        }

        [Test]
        public void Two_teams_of_three_line_up_facing_each_other()
        {
            var s = TeamBrawl.Create(Rumble.Scrapheap, Team(0), Team(1), 1);
            Assert.That(s.Robots.Select(r => r.Team), Is.EqualTo(new[] { 0, 0, 0, 1, 1, 1 }));
            Assert.That(s.Robots.Take(3).All(r => r.Pos.Y < -5f) && s.Robots.Skip(3).All(r => r.Pos.Y > 5f), Is.True);
            Assert.That(s.Robots[0].Pos.X, Is.EqualTo(0f), "the player in the middle");
            for (int i = 0; i < 6; i++)
                for (int j = i + 1; j < 6; j++) Assert.That(Vec2.Distance(s.Robots[i].Pos, s.Robots[j].Pos), Is.GreaterThan(3.5f));
        }

        [Test]
        public void A_wreck_is_down_not_out_and_a_team_mate_beside_it_gets_it_running()
        {
            var s = Fight();
            Wreck(s, 1, by: 4);
            var down = s.Robots[1];
            Assert.That(TeamBrawl.Down(s, down), Is.True);
            Assert.That(s.Events.Any(e => e.Type == SimEventType.Eliminated && e.Robot == 1 && e.Other == 4 && e.Amount == 0f), Is.True);
            Assert.That(s.Robots[4].Knockouts, Is.EqualTo(1));
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting), "two are still running");
            Run(s, 2f);
            Assert.That(down.RescueWork, Is.EqualTo(0f), "nobody has come");

            s.Robots[2].Pos = down.Pos + new Vec2(2.8f, 0f);
            Run(s, 1.5f);
            Assert.That(down.RescueWork, Is.EqualTo(0.5f).Within(0.02f));
            var events = Run(s, 1.6f);
            Assert.That(events.Count(e => e.Type == SimEventType.Rescued && e.Robot == 1 && e.Other == 2 && e.Amount == 1f), Is.EqualTo(1));
            Assert.That(down.Disabled, Is.False);
            Assert.That(down.HealthFraction, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(s.Robots[2].Rescues, Is.EqualTo(1));
            Assert.That(down.Rescued, Is.EqualTo(1));
        }

        [Test]
        public void An_opponent_beside_it_stops_the_work_and_walking_away_loses_it()
        {
            var s = Fight();
            Wreck(s, 1);
            var down = s.Robots[1];
            s.Robots[2].Pos = down.Pos + new Vec2(2.8f, 0f);
            Run(s, 1.5f);
            float half = down.RescueWork;
            s.Robots[4].Pos = down.Pos + new Vec2(-2.9f, 0f);
            Run(s, 0.5f);
            Assert.That(TeamBrawl.Contested(s, down), Is.True);
            Assert.That(down.RescueWork, Is.EqualTo(half).Within(0.02f), "it stands still");
            s.Robots[4].Pos = new Vec2(0f, 11f);
            s.Robots[2].Pos = new Vec2(11f, -11f);
            Run(s, 1.5f);
            Assert.That(down.RescueWork, Is.EqualTo(half - 0.25f).Within(0.03f), "lost at half the speed it was done");
        }

        [Test]
        public void An_opponent_never_rescues_and_two_team_mates_are_quicker()
        {
            var s = Fight();
            Wreck(s, 1);
            s.Robots[4].Pos = s.Robots[1].Pos + new Vec2(2.8f, 0f);
            Run(s, 4f);
            Assert.That(s.Robots[1].Disabled, Is.True);
            s.Robots[4].Pos = new Vec2(0f, 11f);
            s.Robots[2].Pos = s.Robots[1].Pos + new Vec2(2.9f, 0f);
            s.Robots[0].Pos = s.Robots[1].Pos + new Vec2(-2.9f, 0f);
            Run(s, 2.1f);
            Assert.That(s.Robots[1].Disabled, Is.False, "3 seconds for one, 2 for two");
        }

        [Test]
        public void The_third_wreck_is_for_good()
        {
            var s = Fight();
            for (int k = 0; k < s.Rumble.Team.Rescues; k++)
            {
                Wreck(s, 1);
                Assert.That(TeamBrawl.Down(s, s.Robots[1]), Is.True, "wreck " + (k + 1));
                s.Robots[2].Pos = s.Robots[1].Pos + new Vec2(2.8f, 0f);
                Run(s, 3.2f);
                Assert.That(s.Robots[1].Disabled, Is.False, "rescue " + (k + 1));
            }
            Wreck(s, 1);
            Assert.That(s.Robots[1].Out, Is.True);
            Assert.That(s.Events.Any(e => e.Type == SimEventType.Eliminated && e.Amount == 1f), Is.True);
        }

        [Test]
        public void A_team_with_nobody_running_has_lost_and_the_player_strikes_the_final_blow()
        {
            var s = Fight();
            Wreck(s, 3); Wreck(s, 4);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting));
            Wreck(s, 5, by: 0);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Loser, Is.EqualTo(5));
            Run(s, 10f);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Robots.Select(r => r.Place), Is.EqualTo(new[] { 1, 1, 1, 2, 2, 2 }));
            Assert.That(TeamBrawl.Champion(s), Is.SameAs(s.Robots[0]));
        }

        [Test]
        public void The_team_wins_with_the_player_down_and_loses_when_all_three_are()
        {
            var s = Fight();
            Wreck(s, 0);
            Wreck(s, 3); Wreck(s, 4); Wreck(s, 5);
            Assert.That(s.IsOver, Is.True, "no Final Blow from a wreck");
            Assert.That(s.Winner, Is.EqualTo(0), "slot 0 stands for the team");
            Assert.That(TeamBrawl.Champion(s).Slot, Is.AnyOf(1, 2));

            var lost = Fight();
            Wreck(lost, 0); Wreck(lost, 1); Wreck(lost, 2);
            Assert.That(lost.IsOver, Is.True);
            Assert.That(lost.Robots[lost.Winner].Team, Is.EqualTo(1));
            Assert.That(lost.Robots.Select(r => r.Place), Is.EqualTo(new[] { 2, 2, 2, 1, 1, 1 }));
        }

        [Test]
        public void Walking_out_gives_the_fight_to_the_other_team()
        {
            var s = Fight();
            Simulation.Forfeit(s, 0);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Forfeit));
            Assert.That(s.Robots[s.Winner].Team, Is.EqualTo(1), "slot 1 is a team-mate, not the winner");
        }

        [Test]
        public void At_time_up_more_robots_running_win_then_more_health()
        {
            var s = Fight();
            Wreck(s, 4);
            s.Robots[0].Health = s.Robots[1].Health = s.Robots[2].Health = 5f;
            s.PhaseTimer = 0.02f;
            Run(s, 0.2f);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Timeout));
            Assert.That(s.Winner, Is.EqualTo(0));

            s = Fight();
            s.Robots[2].Health *= 0.4f;
            s.PhaseTimer = 0.02f;
            Run(s, 0.2f);
            Assert.That(s.Robots[s.Winner].Team, Is.EqualTo(1));

            s = Fight();
            s.PhaseTimer = 0.02f;
            Run(s, 0.2f);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Draw), "nothing between them");
        }

        [Test]
        public void A_down_robot_does_nothing_and_takes_no_harm()
        {
            var s = Fight();
            Wreck(s, 1);
            var at = s.Robots[1].Pos;
            float taken = s.Robots[1].DamageTaken;
            var inputs = new InputCmd[6];
            inputs[1] = new InputCmd(1f, 1f, InputButtons.Primary | InputButtons.Secondary | InputButtons.Boost);
            s.Robots[4].Pos = at + new Vec2(0f, 2.6f);
            s.Robots[4].Heading = FMath.Pi;
            inputs[4] = new InputCmd(0f, -0.1f, InputButtons.Primary);
            bool fired = false;
            for (int t = 0; t < 60; t++) { Simulation.Step(s, inputs); fired |= s.Robots[1].Primary.Firing || s.Robots[1].Primary.Winding; }
            Assert.That(fired, Is.False);
            Assert.That(s.Robots[1].DamageTaken, Is.EqualTo(taken));
        }

        [Test]
        public void Pay_counts_the_result_the_knockouts_and_the_rescues()
        {
            Assert.That(TeamBrawl.Coins(true, 0, 0), Is.EqualTo(TeamBrawl.WinCoins));
            Assert.That(TeamBrawl.Coins(false, 2, 1), Is.EqualTo(TeamBrawl.LossCoins + 2 * TeamBrawl.KnockoutCoins + TeamBrawl.RescueCoins));
            Assert.That(TeamBrawl.Coins(true, 99, 99), Is.EqualTo(TeamBrawl.Coins(true, TeamBrawl.MaxPaidKnockouts, TeamBrawl.MaxPaidRescues)));
            Assert.That(TeamBrawl.Coins(true, 99, 99), Is.LessThanOrEqualTo(Economy.MatchRewards.Coins(Economy.MatchMode.QuickMatch, true, false, Economy.FinalBlowRating.None)),
                "never more than a full win");
        }

        [TestCase(BotDifficulty.Easy)]
        [TestCase(BotDifficulty.Normal)]
        [TestCase(BotDifficulty.Hard)]
        public void Bots_rescue_each_other_and_the_fights_are_even_and_end_in_time(BotDifficulty skill)
        {
            const int fights = 80;
            var results = new (bool won, bool behind, bool timeout, int rescues, int wrecks, float seconds, bool over)[fights];
            System.Threading.Tasks.Parallel.For(0, fights, k => // each fight stands alone: its own state, bots and seed
            {
                uint seed = (uint)k + 1;
                int shift = (int)(seed % 8);
                var s = TeamBrawl.Create(Rumble.Scrapheap, Team(shift), Team(shift + ((seed & 1) == 0 ? 1 : 2)), seed);
                var bots = Enumerable.Range(0, 6).Select(i => new BotBrain(i, skill, seed * 31u + (uint)i)).ToArray();
                var inputs = new InputCmd[6];
                int low = 0, high = 0, wrecks = 0; // our lead in robots running, at its worst and best
                for (int t = 0; t < SimConstants.TickRate * 300 && !s.IsOver; t++)
                {
                    for (int i = 0; i < 6; i++) inputs[i] = bots[i].Think(s);
                    Simulation.Step(s, inputs);
                    int lead = TeamBrawl.Running(s, 0) - TeamBrawl.Running(s, 1);
                    low = System.Math.Min(low, lead);
                    high = System.Math.Max(high, lead);
                    foreach (var e in s.Events) if (e.Type == SimEventType.Eliminated) wrecks++;
                }
                bool won = s.Winner >= 0 && s.Robots[s.Winner].Team == 0;
                results[k] = (won, won ? low < 0 : high > 0, s.Reason == WinReason.Timeout, s.Robots.Sum(r => r.Rescued), wrecks, s.FightTime, s.IsOver);
            });
            Assert.That(results.All(r => r.over), Is.True);
            int ours = results.Count(r => r.won), timeouts = results.Count(r => r.timeout), rescues = results.Sum(r => r.rescues);
            TestContext.Progress.WriteLine($"Team Brawl {skill}: ours {ours}/{fights}, {results.Average(r => r.seconds):0} s, timeouts {timeouts}, wrecks {results.Average(r => r.wrecks):0.0}, "
                + $"rescues {rescues / (float)fights:0.0}, won from behind {results.Count(r => r.behind)}");
            Assert.That(ours, Is.InRange(fights * 3 / 10, fights * 7 / 10), "neither end has the better of it");
            Assert.That(timeouts, Is.LessThan(fights * 2 / 5), "most fights are settled on the floor");
            Assert.That(rescues, Is.GreaterThan(fights / 3), "bots do rescue");
        }
    }
}
