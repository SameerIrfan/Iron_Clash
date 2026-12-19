using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Economy;

namespace IronClash.Core.Matchmaking
{
    /// <summary>One round of a series: who won it (-1 a draw), how, and how long it took.</summary>
    [Serializable]
    public struct RoundRecord
    {
        public int Winner;
        public WinReason Reason;
        public float Seconds;
        /// <summary>The player's health at the end of the round (0..1).</summary>
        public float HealthLeft;
    }

    /// <summary>A duel played as a series of rounds (best of three): the rounds so far and each side's round wins.</summary>
    [Serializable]
    public sealed class SeriesState
    {
        public int BestOf = 3;
        public int[] Wins = new int[2];
        public List<RoundRecord> Rounds = new List<RoundRecord>();
    }

    /// <summary>
    /// Best of three (README.md, Appendix A 10f): a duel decided over rounds. Every round is a whole fight from full
    /// condition (as the robot was built for the match); the first to win <see cref="ToWin"/> rounds wins the series. A drawn
    /// round counts for nobody and is fought again, but never more than <see cref="MaxRounds"/> rounds in all: after that
    /// the more rounds won decide, and equal is a draw. Only a round that can decide the series ends in the Final Blow; an
    /// earlier knockout just takes the round. The series is paid as one match, with <see cref="WinBonusShare"/> more for
    /// winning it, because it takes longer.
    /// </summary>
    public static class Series
    {
        public const int MaxRounds = 5;
        /// <summary>Winning a series pays this share of the match's coins on top (tuning key <c>series.win_bonus</c>).</summary>
        public static float WinBonusShare { get; internal set; } = 0.5f;

        public static SeriesState Start(int bestOf = 3) => new SeriesState { BestOf = Math.Max(1, bestOf | 1) };

        /// <summary>Rounds needed to win (2 in a best of three).</summary>
        public static int ToWin(SeriesState s) => s.BestOf / 2 + 1;

        /// <summary>The round about to be fought, counted from 1.</summary>
        public static int Round(SeriesState s) => s.Rounds.Count + 1;

        /// <summary>A win this round would decide the series for one side or the other: the round ends in the Final Blow.</summary>
        public static bool MatchPoint(SeriesState s) =>
            Math.Max(s.Wins[0], s.Wins[1]) >= ToWin(s) - 1 || s.Rounds.Count >= MaxRounds - 1;

        /// <summary>The series is over: a side has the rounds it needs, or every round allowed has been fought.</summary>
        public static bool Over(SeriesState s) => s.Wins[0] >= ToWin(s) || s.Wins[1] >= ToWin(s) || s.Rounds.Count >= MaxRounds;

        /// <summary>Who won the series once it is over (-1 a draw or not over yet).</summary>
        public static int Winner(SeriesState s) => !Over(s) || s.Wins[0] == s.Wins[1] ? -1 : s.Wins[0] > s.Wins[1] ? 0 : 1;

        /// <summary>Would the series be over once this finished round is counted? (It is not counted.)</summary>
        public static bool WouldEnd(SeriesState s, int roundWinner)
        {
            int w0 = s.Wins[0] + (roundWinner == 0 ? 1 : 0), w1 = s.Wins[1] + (roundWinner == 1 ? 1 : 0);
            return w0 >= ToWin(s) || w1 >= ToWin(s) || s.Rounds.Count + 1 >= MaxRounds;
        }

        /// <summary>Who wins the series once this finished round is counted (-1 a draw, or not decided yet). Once the series
        /// is over (the round already counted) it is simply the series' winner.</summary>
        public static int WinnerAfter(SeriesState s, int roundWinner)
        {
            if (Over(s)) return Winner(s);
            if (!WouldEnd(s, roundWinner)) return -1;
            int w0 = s.Wins[0] + (roundWinner == 0 ? 1 : 0), w1 = s.Wins[1] + (roundWinner == 1 ? 1 : 0);
            return w0 == w1 ? -1 : w0 > w1 ? 0 : 1;
        }

        /// <summary>Counts a finished round. Nothing happens once the series is over.</summary>
        public static void Record(SeriesState s, MatchState round)
        {
            if (Over(s) || round == null || !round.IsOver) return;
            int winner = round.Reason == WinReason.Draw ? -1 : round.Winner;
            s.Rounds.Add(new RoundRecord { Winner = winner, Reason = round.Reason, Seconds = round.FightTime, HealthLeft = round.Robots[0].HealthFraction });
            if (winner == 0 || winner == 1) s.Wins[winner]++;
        }

        /// <summary>A round is starting: it ends in the Final Blow only when it can decide the series.</summary>
        public static void Prepare(SeriesState s, MatchState round) => round.SkipFinalBlow = !MatchPoint(s);

        /// <summary>The extra coins for winning a series that paid <paramref name="matchCoins"/>.</summary>
        public static long WinBonus(long matchCoins) => (long)Math.Round(Math.Max(0, matchCoins) * WinBonusShare);
    }
}
