using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Economy;

namespace IronClash.Core.Matchmaking
{
    /// <summary>A player's Gauntlet: the run under way (if any), this week's best and what the week has paid.</summary>
    [Serializable]
    public sealed class GauntletState
    {
        /// <summary>The week the weekly fields are for (Gauntlet.Week), or -1 before the first run.</summary>
        public long Week = -1;
        /// <summary>The round to be fought next (1..Gauntlet.Rounds), or 0 when no run is under way.</summary>
        public int Round;
        /// <summary>The robot's health going into the next round, 0..1: damage carries from fight to fight.</summary>
        public float Health = 1f;
        /// <summary>The run's one pit stop (back to full health) has been used.</summary>
        public bool PitStopUsed;
        /// <summary>The run's score so far, and the robot (def id) it is fought with.</summary>
        public long Score;
        public string RobotId = "";
        /// <summary>This week's best score when the run started: beating it is a new best.</summary>
        public long BestAtStart;
        /// <summary>Rivals already met in this run: each round brings someone new.</summary>
        public List<string> Met = new List<string>();
        /// <summary>This week: the most rounds cleared in one run, the best score, and the milestones paid (bit per milestone).</summary>
        public int BestRounds;
        public long BestScore;
        public int Milestones;
        /// <summary>For ever: runs started, runs cleared to the end, the most rounds and the best score.</summary>
        public int Runs, Clears, AllTimeRounds;
        public long AllTimeScore;
    }

    /// <summary>One round of the Gauntlet: how well the bot plays, how strong it is built, and what winning the round pays.</summary>
    public readonly struct GauntletRound
    {
        public readonly int Number;
        public readonly BotDifficulty Skill;
        /// <summary>The bot is built to the player's power times this.</summary>
        public readonly float PowerScale;
        public readonly long Coins;
        public GauntletRound(int number, BotDifficulty skill, float powerScale, long coins) { Number = number; Skill = skill; PowerScale = powerScale; Coins = coins; }
        public bool Final => Number == Gauntlet.Rounds;
    }

    public enum GauntletOutcome { None, NextRound, Cleared, Over }

    /// <summary>What a Gauntlet fight did to the run.</summary>
    public sealed class GauntletResult
    {
        public GauntletOutcome Outcome;
        /// <summary>The round just fought, and the rounds the run has now cleared.</summary>
        public int Round, Cleared;
        public long Coins, ScoreAdded, Score;
        /// <summary>The run beat this week's best score.</summary>
        public bool NewBest;
        /// <summary>Weekly milestones this fight reached (each paid once a week), in order.</summary>
        public readonly List<Reward> Milestones = new List<Reward>();
        /// <summary>The robot's health going into the next round (after the patch-up between rounds).</summary>
        public float HealthNext;
    }

    /// <summary>
    /// The Gauntlet (README.md, section 9, "more modes against bots"): seven bots one after another, each a named rival the
    /// run has not met yet, built a little stronger and playing a little better every round. The robot's damage carries from
    /// fight to fight, with a quarter of its health patched up between rounds and one pit stop a run that puts it back to full.
    /// One loss ends the run. Each round won pays coins at once; a weekly best score and three weekly milestones (3, 5 and 7
    /// rounds) give a reason to come back each week. Like Scrap Rumble it is fought at full condition and leaves no lasting
    /// damage, and it pays less a fight than a Quick Match win. Weeks are UTC weeks from Monday.
    /// </summary>
    public static class Gauntlet
    {
        public const int Rounds = 7;

        /// <summary>Share of full health patched up between rounds (tuning: gauntlet.heal).</summary>
        public static float HealBetween { get; internal set; } = 0.25f;
        /// <summary>How much stronger the bot is built each round after the first (tuning: gauntlet.power_step).</summary>
        public static float PowerStep { get; internal set; } = 0.05f;

        internal static readonly long[] RoundCoins = { 20, 25, 30, 35, 45, 55, 90 };

        /// <summary>The weekly milestones: rounds cleared in one run, and what reaching it pays (once a week).</summary>
        internal static readonly (int rounds, Reward reward)[] WeeklyMilestones =
        {
            (3, new Reward(Currency.MetalScraps, 15)),
            (5, new Reward(Currency.GearComponents, 3)),
            (7, new Reward(Currency.SpecialCash, 20)),
        };

        public static int MilestoneCount => WeeklyMilestones.Length;
        public static int MilestoneRounds(int i) => WeeklyMilestones[i].rounds;
        public static Reward MilestoneReward(int i) => WeeklyMilestones[i].reward;
        public static bool MilestonePaid(GauntletState s, int i) => (s.Milestones & (1 << i)) != 0;

        /// <summary>Score: 100 a round number, 50 for a knockout, the health kept (0..100) and the Final Blow's bonus.</summary>
        public const int RoundScore = 100, KnockoutScore = 50;

        /// <summary>UTC week, Monday to Sunday (1 Jan 1970 was a Thursday).</summary>
        public static long Week(long nowUnix) => (DailyRewards.Day(nowUnix) + 3) / 7;

        /// <summary>Seconds until the next week (Monday 00:00 UTC).</summary>
        public static long SecondsLeftInWeek(long nowUnix) => ((Week(nowUnix) + 1) * 7 - 3) * DailyRewards.SecondsPerDay - nowUnix;

        public static GauntletRound Round(int number)
        {
            int n = Math.Clamp(number, 1, Rounds);
            var skill = n <= 2 ? BotDifficulty.Easy : n <= 5 ? BotDifficulty.Normal : BotDifficulty.Hard;
            return new GauntletRound(n, skill, 1f + PowerStep * (n - 1), RoundCoins[n - 1]);
        }

        /// <summary>All the coins a run pays when every round is won.</summary>
        public static long FullRunCoins()
        {
            long sum = 0;
            foreach (var c in RoundCoins) sum += c;
            return sum;
        }

        public static bool Running(GauntletState s) => s != null && s.Round >= 1 && s.Round <= Rounds;

        /// <summary>A new week clears the weekly best and milestones; a run under way goes on and counts for the new week.</summary>
        public static bool Refresh(GauntletState s, long nowUnix)
        {
            long week = Week(nowUnix);
            if (s.Week == week) return false;
            s.Week = week;
            s.BestRounds = 0;
            s.BestScore = 0;
            s.BestAtStart = 0;
            s.Milestones = 0;
            return true;
        }

        /// <summary>Starts a run with a robot: round 1, full health, the pit stop unused. A run under way is given up.</summary>
        public static void Start(GauntletState s, string robotId, long nowUnix)
        {
            Refresh(s, nowUnix);
            s.Round = 1;
            s.Health = 1f;
            s.PitStopUsed = false;
            s.Score = 0;
            s.BestAtStart = s.BestScore;
            s.RobotId = robotId ?? "";
            s.Met = new List<string>();
            s.Runs++;
        }

        /// <summary>The pit stop: back to full health, once a run, between rounds. False when it cannot be used.</summary>
        public static bool PitStop(GauntletState s)
        {
            if (!CanPitStop(s)) return false;
            s.Health = 1f;
            s.PitStopUsed = true;
            return true;
        }

        public static bool CanPitStop(GauntletState s) => Running(s) && !s.PitStopUsed && s.Health < 0.999f;

        /// <summary>Gives the run up (the player started another, or chose to). What was paid and the bests stay.</summary>
        public static void Abandon(GauntletState s)
        {
            s.Round = 0;
            s.Met = new List<string>();
        }

        /// <summary>Picks the rival for the next round: one not met in this run (all met: anyone). Remembered as met.</summary>
        public static RivalDef NextRival(GauntletState s, Func<int, int> next)
        {
            var pool = new List<RivalDef>();
            foreach (var r in Rivals.All) if (!s.Met.Contains(r.Id)) pool.Add(r);
            if (pool.Count == 0) pool.AddRange(Rivals.All);
            var pick = pool[Math.Clamp(next(pool.Count), 0, pool.Count - 1)];
            s.Met.Add(pick.Id);
            return pick;
        }

        public static long ScoreFor(int round, bool knockout, float healthLeft, FinalBlowRating finalBlow)
        {
            long blow = finalBlow switch
            {
                FinalBlowRating.Good => 10,
                FinalBlowRating.Excellent => 25,
                FinalBlowRating.Perfect => 50,
                _ => 0,
            };
            float health = float.IsNaN(healthLeft) ? 0f : Math.Clamp(healthLeft, 0f, 1f);
            return RoundScore * (long)round + (knockout ? KnockoutScore : 0) + (long)MathF.Round(health * 100f) + (knockout ? blow : 0);
        }

        /// <summary>
        /// Counts a finished Gauntlet fight. A win pays the round's coins, adds to the score, patches the robot up and moves to
        /// the next round (or clears the run after the last); anything else (a loss, a draw, leaving) ends the run. Bests and
        /// the week's milestones are counted either way.
        /// </summary>
        public static GauntletResult Record(GauntletState s, bool won, bool knockout, float healthLeft, FinalBlowRating finalBlow, long nowUnix)
        {
            var result = new GauntletResult();
            if (!Running(s)) return result;
            Refresh(s, nowUnix);
            int round = s.Round;
            result.Round = round;
            if (won)
            {
                result.Coins = Round(round).Coins;
                result.ScoreAdded = ScoreFor(round, knockout, healthLeft, finalBlow);
                s.Score += result.ScoreAdded;
                result.Cleared = round;
                float kept = float.IsNaN(healthLeft) ? 0f : Math.Clamp(healthLeft, 0f, 1f);
                s.Health = Math.Min(1f, kept + HealBetween);
                result.HealthNext = s.Health;
                if (round >= Rounds)
                {
                    result.Outcome = GauntletOutcome.Cleared;
                    s.Clears++;
                }
                else
                {
                    result.Outcome = GauntletOutcome.NextRound;
                    s.Round = round + 1;
                }
            }
            else
            {
                result.Outcome = GauntletOutcome.Over;
                result.Cleared = round - 1;
            }
            result.Score = s.Score;
            s.BestScore = Math.Max(s.BestScore, s.Score); // kept as it goes, so closing the app mid-run loses nothing
            result.NewBest = result.Outcome != GauntletOutcome.NextRound && s.Score > s.BestAtStart && s.Score > 0;
            s.BestRounds = Math.Max(s.BestRounds, result.Cleared);
            s.AllTimeRounds = Math.Max(s.AllTimeRounds, result.Cleared);
            s.AllTimeScore = Math.Max(s.AllTimeScore, s.Score);
            for (int i = 0; i < WeeklyMilestones.Length; i++)
            {
                if (MilestonePaid(s, i) || result.Cleared < WeeklyMilestones[i].rounds) continue;
                s.Milestones |= 1 << i;
                result.Milestones.Add(WeeklyMilestones[i].reward);
            }
            if (result.Outcome != GauntletOutcome.NextRound) Abandon(s);
            return result;
        }

        /// <summary>Puts an edited or old save right. Returns how many values were wrong.</summary>
        public static int Clean(GauntletState s, long nowUnix)
        {
            int wrong = 0;
            if (s.Met == null) { s.Met = new List<string>(); wrong++; }
            if (s.RobotId == null) { s.RobotId = ""; wrong++; }
            if (s.Week > Week(nowUnix)) { s.Week = -1; wrong++; } // a week in the future would keep this week's milestones shut
            if (s.Round < 0 || s.Round > Rounds) { s.Round = 0; wrong++; }
            if (float.IsNaN(s.Health) || s.Health <= 0f || s.Health > 1f) { s.Health = 1f; wrong++; }
            int mask = (1 << WeeklyMilestones.Length) - 1;
            if ((s.Milestones & ~mask) != 0) { s.Milestones &= mask; wrong++; }
            if (s.BestRounds < 0 || s.BestRounds > Rounds) { s.BestRounds = Math.Clamp(s.BestRounds, 0, Rounds); wrong++; }
            if (s.AllTimeRounds < s.BestRounds || s.AllTimeRounds > Rounds) { s.AllTimeRounds = Math.Clamp(Math.Max(s.AllTimeRounds, s.BestRounds), 0, Rounds); wrong++; }
            if (s.Score < 0) { s.Score = 0; wrong++; }
            if (s.BestScore < 0) { s.BestScore = 0; wrong++; } // first: the start's best is clamped to it
            if (s.BestAtStart < 0 || s.BestAtStart > s.BestScore) { s.BestAtStart = Math.Clamp(s.BestAtStart, 0, s.BestScore); wrong++; }
            if (s.AllTimeScore < s.BestScore) { s.AllTimeScore = s.BestScore; wrong++; }
            if (s.Runs < 0) { s.Runs = 0; wrong++; }
            if (s.Clears < 0 || s.Clears > s.Runs) { s.Clears = Math.Clamp(s.Clears, 0, s.Runs); wrong++; }
            Refresh(s, nowUnix);
            return wrong;
        }
    }
}
