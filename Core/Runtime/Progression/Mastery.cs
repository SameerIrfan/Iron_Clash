using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>How well the player knows one robot (kept in the profile).</summary>
    [Serializable]
    public sealed class MasteryRecord
    {
        public string RobotId = "";
        public int Points;
        /// <summary>The highest rank already paid (ranks are paid once each, in order).</summary>
        public int Paid;
        public int Rank => Mastery.RankOf(Points);
    }

    /// <summary>What a finished match did, as robot mastery counts it.</summary>
    public struct MasteryMatch
    {
        public bool Won, Draw, Knockout;
        public FinalBlowRating FinalBlow;
        /// <summary>Scrap Rumble: the place (1 first) and knockouts scored; 0 for a duel.</summary>
        public int RumblePlace, RumbleKnockouts;
    }

    /// <summary>
    /// Robot mastery (README.md, section 9, "robot mastery"): every robot has ten ranks, earned by fighting with it in any
    /// match that counts for the daily missions (and the daily challenge). Wins, knockouts and good Final Blows earn more; a
    /// loss still earns something, so time with a robot is never wasted. Each rank pays once: coins and materials, Special
    /// Cash at ranks 5 and 10. Mastery never changes a robot's numbers in a fight (Appendix F): it is a record of the time
    /// put in and something to show for it (the rank, its title and its badge show in the garage, the versus intro and every
    /// fight, and ranks 5 and 10 open the candy and chrome finishes for that robot; README Appendix A, 7b).
    /// </summary>
    public static class Mastery
    {
        public const int MaxRank = 10;

        /// <summary>Points needed to reach each rank (rank 1 at index 0). About 120 matches to master a robot.</summary>
        static readonly int[] Thresholds = { 60, 160, 300, 480, 700, 960, 1260, 1600, 1980, 2400 };

        internal static int WinPoints = 20, DrawPoints = 12, LossPoints = 8, KnockoutPoints = 6, PerfectPoints = 10, ExcellentPoints = 5;
        internal static int RumbleFirst = 20, RumblePodium = 12, RumbleOther = 6, RumbleKnockout = 4;
        public const int MaxRumbleKnockouts = 5;

        static readonly Reward[][] RankRewards =
        {
            new[] { new Reward(Currency.Coins, 150) },
            new[] { new Reward(Currency.MetalScraps, 15) },
            new[] { new Reward(Currency.Coins, 250) },
            new[] { new Reward(Currency.GearComponents, 3) },
            new[] { new Reward(Currency.SpecialCash, 10), new Reward(Currency.PowerCells, 3) },
            new[] { new Reward(Currency.Coins, 400) },
            new[] { new Reward(Currency.MetalScraps, 30) },
            new[] { new Reward(Currency.GearComponents, 5) },
            new[] { new Reward(Currency.Coins, 600) },
            new[] { new Reward(Currency.SpecialCash, 30), new Reward(Currency.WeaponCores, 1) },
        };

        /// <summary>The badge of a rank: 0 Rookie (none), 1 Driver, 2 Pilot, 3 Veteran, 4 Ace, 5 Champion, 6 Master.</summary>
        public static int Tier(int rank) => rank >= MaxRank ? 6 : rank >= 9 ? 5 : rank >= 7 ? 4 : rank >= 5 ? 3 : rank >= 3 ? 2 : rank >= 1 ? 1 : 0;

        public static int RankOf(int points)
        {
            int rank = 0;
            while (rank < MaxRank && points >= Thresholds[rank]) rank++;
            return rank;
        }

        /// <summary>Points that reach a rank (0 for rank 0).</summary>
        public static int PointsFor(int rank) => rank <= 0 ? 0 : Thresholds[Math.Min(rank, MaxRank) - 1];

        /// <summary>Progress inside the current rank: points into it and the span to the next (span 0 at the top).</summary>
        public static (int into, int span) Progress(int points)
        {
            int rank = RankOf(points);
            if (rank >= MaxRank) return (0, 0);
            int from = PointsFor(rank);
            return (points - from, PointsFor(rank + 1) - from);
        }

        public static IReadOnlyList<Reward> RewardFor(int rank) =>
            rank >= 1 && rank <= MaxRank ? RankRewards[rank - 1] : Array.Empty<Reward>();

        /// <summary>The points a match earns the robot that fought it.</summary>
        public static int PointsFor(MasteryMatch m)
        {
            if (m.RumblePlace > 0)
            {
                int place = m.RumblePlace == 1 ? RumbleFirst : m.RumblePlace <= 3 ? RumblePodium : RumbleOther;
                return place + RumbleKnockout * Math.Clamp(m.RumbleKnockouts, 0, MaxRumbleKnockouts);
            }
            int points = m.Draw ? DrawPoints : m.Won ? WinPoints : LossPoints;
            if (m.Won && m.Knockout) points += KnockoutPoints;
            if (m.Won && m.FinalBlow == FinalBlowRating.Perfect) points += PerfectPoints;
            else if (m.Won && m.FinalBlow == FinalBlowRating.Excellent) points += ExcellentPoints;
            return points;
        }

        /// <summary>The record for a robot (made when it has none).</summary>
        public static MasteryRecord Of(List<MasteryRecord> records, string robotId)
        {
            var r = records.Find(x => x.RobotId == robotId);
            if (r != null) return r;
            r = new MasteryRecord { RobotId = robotId };
            records.Add(r);
            return r;
        }

        /// <summary>A robot's rank (0 when it has never fought).</summary>
        public static int RankOf(List<MasteryRecord> records, string robotId) => records?.Find(x => x.RobotId == robotId)?.Rank ?? 0;

        /// <summary>Adds points to a robot. Returns the ranks this reached that are now due to be paid (each once, in order).</summary>
        public static List<int> Add(List<MasteryRecord> records, string robotId, int points)
        {
            var due = new List<int>();
            if (string.IsNullOrEmpty(robotId) || points <= 0) return due;
            var r = Of(records, robotId);
            r.Points = (int)Math.Min(int.MaxValue, (long)r.Points + points);
            for (int rank = r.Paid + 1; rank <= r.Rank; rank++) due.Add(rank);
            r.Paid = Math.Max(r.Paid, r.Rank);
            return due;
        }

        /// <summary>Puts an edited or old save right: unknown robots and duplicates dropped, numbers in range. Returns how many were wrong.</summary>
        public static int Clean(List<MasteryRecord> records)
        {
            var known = new HashSet<string>();
            foreach (var d in GameData.Robots) known.Add(d.Id);
            int wrong = records.RemoveAll(r => r == null || string.IsNullOrEmpty(r.RobotId) || !known.Contains(r.RobotId));
            var seen = new HashSet<string>();
            wrong += records.RemoveAll(r => !seen.Add(r.RobotId));
            foreach (var r in records)
            {
                if (r.Points < 0) { r.Points = 0; wrong++; }
                int paid = Math.Clamp(r.Paid, 0, r.Rank);
                if (paid != r.Paid) { r.Paid = paid; wrong++; }
            }
            return wrong;
        }
    }
}
