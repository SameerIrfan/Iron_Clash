using System;
using System.Collections.Generic;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>
    /// Rewards for playing on (built 3 Dec 2026, README.md, section 9): every new level, each achievement once, the first win of
    /// each day and wins in a row. Days are whole UTC days of the server's clock, as for the daily rewards. All amounts are
    /// in the tuning file. The economy simulation (DotNet/EconomySim) shows what they add to a player's income.
    /// </summary>
    public static class Milestones
    {
        // ---------------------------------------------------------------- levels

        internal static long LevelCoins = 100, LevelCoinsPerLevel = 10;
        /// <summary>Special Cash for every level gained (owner's choice, 3 Dec 2026: one per level).</summary>
        internal static long LevelCash = 1;
        /// <summary>Every fifth level also pays materials (and, if tuned above 0, extra Special Cash).</summary>
        public const int BigLevelEvery = 5;
        internal static long BigLevelCash = 0, BigLevelScraps = 20, BigLevelGear = 2;

        /// <summary>What reaching <paramref name="level"/> pays (nothing for level 1).</summary>
        public static IReadOnlyList<Reward> ForLevel(int level)
        {
            var list = new List<Reward>();
            if (level < 2) return list;
            list.Add(new Reward(Currency.Coins, LevelCoins + LevelCoinsPerLevel * level));
            if (LevelCash > 0) list.Add(new Reward(Currency.SpecialCash, LevelCash));
            if (level % BigLevelEvery != 0) return list;
            if (BigLevelCash > 0) list.Add(new Reward(Currency.SpecialCash, BigLevelCash));
            if (BigLevelScraps > 0) list.Add(new Reward(Currency.MetalScraps, BigLevelScraps));
            if (BigLevelGear > 0) list.Add(new Reward(Currency.GearComponents, BigLevelGear));
            return list;
        }

        // ---------------------------------------------------------------- achievements

        /// <summary>
        /// What each achievement pays, once (its main reward). Easy ones pay coins; medium ones coins and materials for
        /// repairs and upgrades (<see cref="AchievementExtras"/>); hard ones Special Cash and an item, mostly a weapon
        /// (<see cref="AchievementItems"/>).
        /// </summary>
        internal static readonly Dictionary<string, Reward> AchievementRewards = new Dictionary<string, Reward>
        {
            ["first_fight"] = new Reward(Currency.Coins, 100),
            ["first_win"] = new Reward(Currency.Coins, 150),
            ["repair"] = new Reward(Currency.Coins, 100),
            ["painted"] = new Reward(Currency.Coins, 100),
            ["part_swap"] = new Reward(Currency.Coins, 150),
            ["ten_wins"] = new Reward(Currency.Coins, 400),
            ["perfect"] = new Reward(Currency.Coins, 250),
            ["three_robots"] = new Reward(Currency.Coins, 400),
            ["level5"] = new Reward(Currency.Coins, 250),
            ["fusion"] = new Reward(Currency.WeaponCores, 1),
            ["trader"] = new Reward(Currency.Coins, 300),
            ["mechanic"] = new Reward(Currency.Coins, 300),
            ["fifty_wins"] = new Reward(Currency.SpecialCash, 30),
            ["perfect_ten"] = new Reward(Currency.SpecialCash, 25),
            ["streak_ten"] = new Reward(Currency.SpecialCash, 25),
            ["level_twenty"] = new Reward(Currency.SpecialCash, 30),
            ["full_roster"] = new Reward(Currency.SpecialCash, 50),
            ["master_trader"] = new Reward(Currency.SpecialCash, 25),
            ["rival_hunter"] = new Reward(Currency.Coins, 300),
            ["rival_master"] = new Reward(Currency.SpecialCash, 30),
        };

        /// <summary>Materials paid on top (repairs need scraps, upgrades gear and cells).</summary>
        internal static readonly Dictionary<string, Reward> AchievementExtras = new Dictionary<string, Reward>
        {
            ["repair"] = new Reward(Currency.MetalScraps, 10),
            ["part_swap"] = new Reward(Currency.MetalScraps, 10),
            ["ten_wins"] = new Reward(Currency.GearComponents, 2),
            ["perfect"] = new Reward(Currency.MetalScraps, 15),
            ["three_robots"] = new Reward(Currency.PowerCells, 3),
            ["level5"] = new Reward(Currency.GearComponents, 2),
            ["fusion"] = new Reward(Currency.Coins, 200),
            ["trader"] = new Reward(Currency.MetalScraps, 20),
            ["mechanic"] = new Reward(Currency.GearComponents, 3),
            ["rival_hunter"] = new Reward(Currency.MetalScraps, 15),
        };

        /// <summary>Items paid by hard achievements: Rare add-on weapons, and an Epic part that fits every robot.</summary>
        internal static readonly Dictionary<string, (ItemKind kind, string id)> AchievementItems = new Dictionary<string, (ItemKind, string)>
        {
            ["fifty_wins"] = (ItemKind.AddOn, "hammer_t2"),
            ["perfect_ten"] = (ItemKind.AddOn, "flamer_t2"),
            ["streak_ten"] = (ItemKind.AddOn, "shocker_t2"),
            ["level_twenty"] = (ItemKind.Part, "capacitor_t3"),
            ["full_roster"] = (ItemKind.AddOn, "blade_t2"),
            ["master_trader"] = (ItemKind.AddOn, "chainsaw_t2"),
            ["rival_master"] = (ItemKind.AddOn, "hammer_t2"),
        };

        /// <summary>What an achievement pays; an amount of 0 when it pays nothing.</summary>
        public static Reward ForAchievement(string id) =>
            id != null && AchievementRewards.TryGetValue(id, out var r) ? r : new Reward(Currency.Coins, 0);

        /// <summary>Everything an achievement pays in currencies (main reward first).</summary>
        public static List<Reward> AchievementCurrencies(string id)
        {
            var list = new List<Reward>();
            var main = ForAchievement(id);
            if (main.Amount > 0) list.Add(main);
            if (id != null && AchievementExtras.TryGetValue(id, out var extra) && extra.Amount > 0) list.Add(extra);
            return list;
        }

        /// <summary>The item an achievement pays, if any (kind, def id).</summary>
        public static bool AchievementItem(string id, out ItemKind kind, out string defId)
        {
            kind = ItemKind.AddOn; defId = null;
            if (id == null || !AchievementItems.TryGetValue(id, out var item)) return false;
            kind = item.kind; defId = item.id;
            return true;
        }

        // ---------------------------------------------------------------- matches

        /// <summary>The extra share of the coins for the first win of the day: 1 doubles them.</summary>
        public static float FirstWinExtra { get; internal set; } = 1f; // owner's choice (3 Dec 2026): keep double
        internal static long StreakCoinsPerWin = 10, StreakMaxCoins = 100;
        /// <summary>The streak bonus starts at this many wins in a row.</summary>
        public const int StreakFrom = 3;

        /// <summary>Only matches that pay coins pay these extras (not Practice, Friendly or online test matches).</summary>
        public static bool PaysExtras(MatchMode mode) =>
            mode == MatchMode.QuickMatch || mode == MatchMode.Ranked || mode == MatchMode.BotBackfill;

        /// <summary>Whether a win now would be the first of its day.</summary>
        public static bool FirstWinOpen(long lastFirstWinDay, long nowUnix) => DailyRewards.Day(nowUnix) > lastFirstWinDay;

        /// <summary>The bonus for <paramref name="streak"/> wins in a row (counting this one): 20 coins at 3, 10 more for each win after, up to 100. A share for AI opponents.</summary>
        public static long StreakBonus(MatchMode mode, int streak)
        {
            if (!PaysExtras(mode) || streak < StreakFrom) return 0;
            long coins = Math.Min(StreakCoinsPerWin * (streak - 1), StreakMaxCoins);
            if (mode == MatchMode.BotBackfill) coins = (long)Math.Round(coins * (double)MatchRewards.BotShare);
            return coins;
        }

        /// <summary>The extras for a finished match.</summary>
        public readonly struct MatchExtras
        {
            public readonly long FirstWin, Streak;
            public MatchExtras(long firstWin, long streak) { FirstWin = firstWin; Streak = streak; }
            public long Total => FirstWin + Streak;
        }

        /// <summary>
        /// The extras on top of <paramref name="matchCoins"/>. A won match that pays extras and is the first win of the day
        /// marks the day used. A match left early pays nothing and uses nothing.
        /// </summary>
        public static MatchExtras ForMatch(MatchMode mode, bool won, bool left, long matchCoins, int streakAfter, ref long lastFirstWinDay, long nowUnix)
        {
            if (left || !won || !PaysExtras(mode)) return default;
            long firstWin = 0;
            if (FirstWinOpen(lastFirstWinDay, nowUnix))
            {
                lastFirstWinDay = DailyRewards.Day(nowUnix);
                firstWin = (long)Math.Round(matchCoins * (double)FirstWinExtra);
            }
            return new MatchExtras(firstWin, StreakBonus(mode, streakAfter));
        }
    }
}
