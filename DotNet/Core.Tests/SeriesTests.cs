using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class SeriesTests
    {
        static MatchState Duel()
        {
            var a = RobotLoadout.For(GameData.Robot("brawler_bolt"));
            var b = RobotLoadout.For(GameData.Robot("jugg_anvil"));
            var s = Simulation.CreateMatch(Arenas.ScrapYard, a, b, 42);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            return s;
        }

        /// <summary>A finished round won by <paramref name="winner"/> (-1 a draw).</summary>
        static MatchState Round(int winner)
        {
            var s = Duel();
            if (winner < 0) s.Robots[0].Health = s.Robots[1].Health = 0f;
            else s.Robots[1 - winner].Health = 0f;
            s.SkipFinalBlow = true;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.IsOver, Is.True);
            return s;
        }

        [Test]
        public void First_to_two_rounds_wins_a_best_of_three()
        {
            var x = Series.Start();
            Assert.That(Series.ToWin(x), Is.EqualTo(2));
            Assert.That(Series.Round(x), Is.EqualTo(1));
            Assert.That(Series.MatchPoint(x), Is.False, "round 1 cannot decide it");
            Series.Record(x, Round(0));
            Assert.That(Series.Over(x), Is.False);
            Assert.That(Series.MatchPoint(x), Is.True, "1-0: a win now decides it");
            Assert.That(Series.WouldEnd(x, 1), Is.False, "1-1 goes to a decider");
            Assert.That(Series.WouldEnd(x, 0), Is.True);
            Series.Record(x, Round(1));
            Assert.That(x.Wins, Is.EqualTo(new[] { 1, 1 }));
            Assert.That(Series.Round(x), Is.EqualTo(3));
            Series.Record(x, Round(1));
            Assert.That(Series.Over(x), Is.True);
            Assert.That(Series.Winner(x), Is.EqualTo(1));
            Series.Record(x, Round(0));
            Assert.That(x.Rounds.Count, Is.EqualTo(3), "nothing counts once it is over");

            var sweep = Series.Start();
            Series.Record(sweep, Round(0));
            Series.Record(sweep, Round(0));
            Assert.That(Series.Over(sweep), Is.True);
            Assert.That(Series.Winner(sweep), Is.EqualTo(0));
            Assert.That(sweep.Rounds.All(r => r.Reason == WinReason.Destroyed), Is.True);
        }

        [Test]
        public void Drawn_rounds_count_for_nobody_and_five_rounds_at_most()
        {
            var x = Series.Start();
            Series.Record(x, Round(-1));
            Assert.That(x.Wins, Is.EqualTo(new[] { 0, 0 }));
            Assert.That(x.Rounds[0].Winner, Is.EqualTo(-1));
            Series.Record(x, Round(-1));
            Series.Record(x, Round(0));
            Series.Record(x, Round(-1));
            Assert.That(Series.Over(x), Is.False);
            Assert.That(Series.MatchPoint(x), Is.True, "the last round allowed always decides it");
            Assert.That(Series.WouldEnd(x, -1), Is.True);
            Series.Record(x, Round(-1));
            Assert.That(Series.Over(x), Is.True);
            Assert.That(Series.Winner(x), Is.EqualTo(0), "more rounds won after five");

            var level = Series.Start();
            for (int i = 0; i < Series.MaxRounds; i++) Series.Record(level, Round(-1));
            Assert.That(Series.Over(level), Is.True);
            Assert.That(Series.Winner(level), Is.EqualTo(-1), "level after five is a draw");
        }

        [Test]
        public void Only_a_round_that_can_decide_the_series_has_the_Final_Blow()
        {
            var x = Series.Start();
            var first = Duel();
            Series.Prepare(x, first);
            Assert.That(first.SkipFinalBlow, Is.True);
            first.Robots[1].Health = 0f;
            Simulation.Step(first, InputCmd.Idle, InputCmd.Idle);
            Assert.That(first.Phase, Is.EqualTo(MatchPhase.Ended), "the round ends at once");
            Assert.That(first.Winner, Is.EqualTo(0));
            Assert.That(first.Loser, Is.EqualTo(1));
            Assert.That(first.Reason, Is.EqualTo(WinReason.Destroyed));
            Series.Record(x, first);

            var second = Duel();
            Series.Prepare(x, second);
            Assert.That(second.SkipFinalBlow, Is.False);
            second.Robots[0].Health = 0f;
            Simulation.Step(second, InputCmd.Idle, InputCmd.Idle);
            Assert.That(second.Phase, Is.EqualTo(MatchPhase.FinalBlow), "a knockout here could end the series");
            Assert.That(second.Winner, Is.EqualTo(1));
        }

        [Test]
        public void Winning_pays_half_again_and_the_share_can_be_tuned()
        {
            Assert.That(Series.WinBonus(100), Is.EqualTo(50));
            Assert.That(Series.WinBonus(0), Is.Zero);
            Assert.That(Series.WinBonus(-5), Is.Zero);
            Assert.That(Tuning.Apply("series.win_bonus=0.25", out string problem), Is.True, problem);
            Assert.That(Series.WinBonus(100), Is.EqualTo(25));
            Assert.That(Tuning.Apply("series.win_bonus=0.5", out problem), Is.True, problem);
            Assert.That(Series.Start(2).BestOf, Is.EqualTo(3), "always an odd number of rounds");
        }
    }
}
