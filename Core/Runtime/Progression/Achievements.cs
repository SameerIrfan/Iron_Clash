using System;
using System.Collections.Generic;

namespace IronClash.Core.Progression
{
    /// <summary>What the achievements look at. The server keeps these counts once it exists; until then the local profile does.</summary>
    public sealed class PlayerRecord
    {
        public bool TutorialDone;
        public int Wins, PerfectFinishes, Level, Robots, RosterSize, RobotsWonWith, Fusions, Repairs, PaintedRobots, UpgradedRobots, MatchesAfterFirstFight;
        /// <summary>Most wins in a row, items sold on the market, parts fitted, and areas repaired.</summary>
        public int BestStreak, MarketSales, PartsFitted, AreasRepaired;
        /// <summary>Named rivals beaten at least once, and how many rivals there are.</summary>
        public int RivalsBeaten, RivalCount = 12;
    }

    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>
    /// Achievements (GDD 16), easy, medium and hard. Easy and medium ones pay coins and materials for repairs and upgrades;
    /// hard ones pay Special Cash and an item, often a weapon (Milestones.ForAchievement).
    /// </summary>
    public static class Achievements
    {
        public sealed class Def
        {
            public readonly string Id;
            public readonly Difficulty Difficulty;
            readonly Func<PlayerRecord, int> _goal, _progress;
            public Def(string id, Difficulty difficulty, Func<PlayerRecord, int> goal, Func<PlayerRecord, int> progress) { Id = id; Difficulty = difficulty; _goal = goal; _progress = progress; }
            public int Goal(PlayerRecord r) => Math.Max(1, _goal(r));
            /// <summary>Never more than the goal.</summary>
            public int Progress(PlayerRecord r) => Math.Min(Math.Max(0, _progress(r)), Goal(r));
            public bool Done(PlayerRecord r) => Progress(r) >= Goal(r);
        }

        public static readonly IReadOnlyList<Def> All = new[]
        {
            new Def("first_fight", Difficulty.Easy, r => 1, r => r.TutorialDone ? 1 : 0),
            new Def("first_win", Difficulty.Easy, r => 1, r => r.Wins),
            new Def("repair", Difficulty.Easy, r => 1, r => r.Repairs),
            new Def("painted", Difficulty.Easy, r => 1, r => r.PaintedRobots),
            new Def("part_swap", Difficulty.Easy, r => 1, r => r.PartsFitted),
            new Def("ten_wins", Difficulty.Medium, r => 10, r => r.Wins),
            new Def("perfect", Difficulty.Medium, r => 1, r => r.PerfectFinishes),
            new Def("three_robots", Difficulty.Medium, r => 3, r => r.RobotsWonWith),
            new Def("level5", Difficulty.Medium, r => 5, r => r.Level),
            new Def("fusion", Difficulty.Medium, r => 1, r => r.Fusions),
            new Def("trader", Difficulty.Medium, r => 3, r => r.MarketSales),
            new Def("mechanic", Difficulty.Medium, r => 10, r => r.AreasRepaired),
            new Def("rival_hunter", Difficulty.Medium, r => 4, r => r.RivalsBeaten),
            new Def("fifty_wins", Difficulty.Hard, r => 50, r => r.Wins),
            new Def("perfect_ten", Difficulty.Hard, r => 10, r => r.PerfectFinishes),
            new Def("streak_ten", Difficulty.Hard, r => 10, r => r.BestStreak),
            new Def("level_twenty", Difficulty.Hard, r => 20, r => r.Level),
            new Def("full_roster", Difficulty.Hard, r => r.RosterSize, r => r.Robots),
            new Def("master_trader", Difficulty.Hard, r => 25, r => r.MarketSales),
            new Def("rival_master", Difficulty.Hard, r => r.RivalCount, r => r.RivalsBeaten),
        };
    }
}
