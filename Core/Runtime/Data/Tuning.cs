using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using IronClash.Core.Combat;
using IronClash.Core.Economy;
using IronClash.Core.Progression;

namespace IronClash.Core.Data
{
    /// <summary>
    /// The balance numbers that can change without a new version of the app. A tuning text has one "key = value" a line
    /// ("#" starts a comment) and replaces only what it names; every other number is the built-in one. A text with any
    /// mistake (an unknown key, a number out of range, spin odds that do not add up to 100) changes nothing at all.
    /// Apply between matches only: a fight reads these numbers while it runs.
    /// </summary>
    public static class Tuning
    {
        public sealed class Number
        {
            public string Key;
            public float BuiltIn, Min, Max;
            /// <summary>Whole numbers only (coins, seconds, percent).</summary>
            public bool Whole;
            /// <summary>Decides a fight, so both phones and the match server must use the same value.</summary>
            public bool InFight;
            internal Func<float> Get;
            internal Action<float> Set;
            public float Value => Get();
        }

        const int MaxText = 64 * 1024;

        static readonly List<Number> List = new List<Number>();
        static readonly Dictionary<string, Number> ByKey = new Dictionary<string, Number>();

        public static IReadOnlyList<Number> Numbers => List;

        /// <summary>How many numbers differ from the built-in ones.</summary>
        public static int Changed { get; private set; }

        /// <summary>Identifies the numbers that decide a fight. Players and server with different ones cannot share a match.</summary>
        public static uint Fingerprint { get; private set; }

        static Tuning()
        {
            foreach (var robot in GameData.Robots)
            {
                var r = robot;
                string k = $"robot.{r.Id}.";
                Fight(k + "health", () => r.Stats.Health, v => r.Stats.Health = v);
                Fight(k + "speed", () => r.Stats.Speed, v => r.Stats.Speed = v);
                Fight(k + "acceleration", () => r.Stats.Acceleration, v => r.Stats.Acceleration = v);
                Fight(k + "strength", () => r.Stats.Strength, v => r.Stats.Strength = v);
                Fight(k + "armour", () => r.Stats.Armour, v => r.Stats.Armour = v);
                Fight(k + "energy", () => r.Stats.Energy, v => r.Stats.Energy = v);
                Fight(k + "stability", () => r.Stats.Stability, v => r.Stats.Stability = v);
                Fight(k + "mass", () => r.Mass, v => r.Mass = v);
                Fight(k + "front_damage", () => r.Zones.Front, v => r.Zones.Front = v);
                Fight(k + "side_damage", () => r.Zones.Side, v => r.Zones.Side = v);
                Fight(k + "rear_damage", () => r.Zones.Rear, v => r.Zones.Rear = v);
            }
            foreach (var weapon in GameData.WeaponTemplates)
            {
                var w = weapon;
                string k = $"weapon.{w.Id}.";
                Fight(k + "damage", () => w.Damage, v => w.Damage = v);
                Fight(k + "cooldown", () => w.Cooldown, v => w.Cooldown = v);
                Fight(k + "windup", () => w.Windup, v => w.Windup = v);
                Fight(k + "range", () => w.Range, v => w.Range = v);
                Fight(k + "arc", () => w.ArcDegrees, v => w.ArcDegrees = v, limit: 360f);
                Fight(k + "impact", () => w.Impact, v => w.Impact = v);
                Fight(k + "energy_cost", () => w.EnergyCost, v => w.EnergyCost = v);
                Fight(k + "effect", () => w.EffectStrength, v => w.EffectStrength = v);
                Fight(k + "armour_pierce", () => w.ArmourPierce, v => w.ArmourPierce = v, limit: 1f);
            }
            foreach (var shield in GameData.ShieldTemplates)
            {
                var s = shield;
                string k = $"shield.{s.Id}.";
                Fight(k + "health", () => s.Health, v => s.Health = v);
                Fight(k + "absorb", () => s.Absorb, v => s.Absorb = v, limit: 0.95f);
                Fight(k + "speed_penalty", () => s.SpeedPenalty, v => s.SpeedPenalty = v);
            }
            Fight("addon_weapons.share", () => SimConstants.AddOnWeaponDamage, v => SimConstants.AddOnWeaponDamage = v, limit: 1f);
            Fight("combo.window", () => SimConstants.ComboWindow, v => SimConstants.ComboWindow = v);
            Fight("combo.bonus", () => SimConstants.ComboBonus, v => SimConstants.ComboBonus = v, limit: 1f);
            Fight("combo.step", () => SimConstants.ComboStep, v => SimConstants.ComboStep = v, limit: 1f);
            Fight("combo.max_bonus", () => SimConstants.ComboMaxBonus, v => SimConstants.ComboMaxBonus = v, limit: 1f);
            foreach (var arena in Arenas.All)
                foreach (var hazard in arena.Hazards)
                {
                    var h = hazard; // its timing stays: players learn it, and the warning is never under a second
                    string k = $"arena.{arena.Id}.{h.Id}.";
                    Fight(k + "damage", () => h.DamagePerSecond, v => h.DamagePerSecond = v);
                    Fight(k + "push", () => h.Push, v => h.Push = v);
                }

            Tiers("price.robot.", ShopCatalogue.RobotPrices);
            Coins("price.addon.shield", () => ShopCatalogue.ShieldPrice, v => ShopCatalogue.ShieldPrice = v);
            Coins("price.addon.weapon", () => ShopCatalogue.WeaponPrice, v => ShopCatalogue.WeaponPrice = v);
            Coins("price.addon.heavy_weapon", () => ShopCatalogue.HeavyWeaponPrice, v => ShopCatalogue.HeavyWeaponPrice = v);
            for (int n = 0; n < ShopCatalogue.MaterialPacks.Length; n++)
            {
                int i = n;
                Coins("price.material." + Id(ShopCatalogue.MaterialPacks[i].material), () => ShopCatalogue.MaterialPacks[i].coins, v => ShopCatalogue.MaterialPacks[i].coins = v);
            }
            Add("price.featured_discount", 0f, 0.9f, false, () => ShopCatalogue.FeaturedDiscount, v => ShopCatalogue.FeaturedDiscount = v);

            Tiers("upgrade.coins.", Upgrades.BaseCost);
            Add("upgrade.growth", 1.05f, 1.6f, false, () => Upgrades.CostGrowth, v => Upgrades.CostGrowth = v);
            Tiers("fusion.coins.", Fusion.Coins);
            for (int n = 0; n < Repair.CoinsPerHp.Length; n++)
            {
                int i = n;
                float built = Repair.CoinsPerHp[i];
                Add("repair.coins_per_hp." + Id((Tier)i), built / 4f, built * 4f, false, () => Repair.CoinsPerHp[i], v => Repair.CoinsPerHp[i] = v);
            }
            Add("repair.starter_seconds", 30, 600, true, () => Repair.StarterMaxSeconds, v => Repair.StarterMaxSeconds = (int)v);
            Add("repair.damage_kept", 0f, 1f, false, () => Persistence.Share, v => Persistence.Share = v);

            Coins("match.win", () => MatchRewards.Win, v => MatchRewards.Win = v);
            Coins("match.draw", () => MatchRewards.Draw, v => MatchRewards.Draw = v);
            Coins("match.loss", () => MatchRewards.Loss, v => MatchRewards.Loss = v);
            Coins("match.final_blow.good", () => MatchRewards.GoodBlow, v => MatchRewards.GoodBlow = v);
            Coins("match.final_blow.excellent", () => MatchRewards.ExcellentBlow, v => MatchRewards.ExcellentBlow = v);
            Coins("match.final_blow.perfect", () => MatchRewards.PerfectBlow, v => MatchRewards.PerfectBlow = v);
            Add("match.ai_share", 0f, 1f, false, () => MatchRewards.BotShare, v => MatchRewards.BotShare = v);
            Coins("match.friendly", () => MatchRewards.FriendlyCoinsPerMatch, v => MatchRewards.FriendlyCoinsPerMatch = (int)v);
            Add("match.friendly_a_day", 0, 20, true, () => MatchRewards.FriendlyRewardedMatchesPerDay, v => MatchRewards.FriendlyRewardedMatchesPerDay = (int)v);

            for (int n = 0; n < DailyRewards.CalendarDays.Length; n++)
            {
                int i = n;
                Coins($"login.day{i + 1}", () => DailyRewards.CalendarDays[i].Amount, v => DailyRewards.CalendarDays[i].Amount = v);
            }
            for (int n = 0; n < DailyRewards.SpinSegments.Length; n++)
            {
                int i = n;
                Coins($"spin.{i + 1}.amount", () => DailyRewards.SpinSegments[i].reward.Amount, v => DailyRewards.SpinSegments[i].reward.Amount = v);
                Add($"spin.{i + 1}.percent", 0, 100, true, () => DailyRewards.SpinSegments[i].weight, v => DailyRewards.SpinSegments[i].weight = (int)v);
            }

            Coins("level.coins", () => Milestones.LevelCoins, v => Milestones.LevelCoins = v);
            Add("level.coins_per_level", 0, 100, true, () => Milestones.LevelCoinsPerLevel, v => Milestones.LevelCoinsPerLevel = (long)v);
            Add("level.special_cash", 0, 10, true, () => Milestones.LevelCash, v => Milestones.LevelCash = (long)v);
            Add("level.big.special_cash", 0, 100, true, () => Milestones.BigLevelCash, v => Milestones.BigLevelCash = (long)v);
            Add("garage.refresh_hours", 1, 24, true, () => PartsGarage.RefreshHours, v => PartsGarage.RefreshHours = (int)v);
            Add("garage.deal_hours", 1, 12, true, () => PartsGarage.DealHours, v => PartsGarage.DealHours = (int)v);
            Add("garage.deal_discount", 0.1f, 0.8f, false, () => PartsGarage.DealDiscount, v => PartsGarage.DealDiscount = v);
            Add("market.fee", 0f, 0.3f, false, () => Market.Fee, v => Market.Fee = v);
            Add("market.max_listings", 1, 30, true, () => Market.MaxListings, v => Market.MaxListings = (int)v);
            Add("inventory.base_slots", 10, 200, true, () => InventoryLimit.BaseSlots, v => InventoryLimit.BaseSlots = (int)v);
            Add("wear.per_health", 0f, 4f, false, () => IronClash.Core.Combat.SimConstants.WearPerHealth, v => IronClash.Core.Combat.SimConstants.WearPerHealth = v, fight: true);
            Add("level.big.metal_scraps", 0, 200, true, () => Milestones.BigLevelScraps, v => Milestones.BigLevelScraps = (long)v);
            Add("level.big.gear_components", 0, 20, true, () => Milestones.BigLevelGear, v => Milestones.BigLevelGear = (long)v);
            foreach (var achievement in Achievements.All)
            {
                string id = achievement.Id;
                var currency = Milestones.AchievementRewards[id].Currency;
                Coins("achievement." + id, () => Milestones.AchievementRewards[id].Amount, v => Milestones.AchievementRewards[id] = new Reward(currency, v));
            }
            Add("first_win.extra", 0f, 3f, false, () => Milestones.FirstWinExtra, v => Milestones.FirstWinExtra = v);
            Add("streak.coins_per_win", 0, 50, true, () => Milestones.StreakCoinsPerWin, v => Milestones.StreakCoinsPerWin = (long)v);
            Add("streak.max_coins", 0, 500, true, () => Milestones.StreakMaxCoins, v => Milestones.StreakMaxCoins = (long)v);
            Add("rival.bounty", 0, 500, true, () => Matchmaking.Rivals.Bounty, v => Matchmaking.Rivals.Bounty = (long)v);
            Add("rival.rematch_chance", 0f, 1f, false, () => Matchmaking.Rivals.RematchChance, v => Matchmaking.Rivals.RematchChance = v);
            Add("challenge.coins", 0, 2000, true, () => Matchmaking.DailyChallenge.RewardCoins, v => Matchmaking.DailyChallenge.RewardCoins = (long)v);
            Add("challenge.power_cells", 0, 50, true, () => Matchmaking.DailyChallenge.RewardPowerCells, v => Matchmaking.DailyChallenge.RewardPowerCells = (long)v);
            Add("rumble.first_coins", 0, 1000, true, () => Combat.Rumble.FirstCoins, v => Combat.Rumble.FirstCoins = (long)v);
            Add("rumble.second_coins", 0, 1000, true, () => Combat.Rumble.SecondCoins, v => Combat.Rumble.SecondCoins = (long)v);
            Add("rumble.third_coins", 0, 1000, true, () => Combat.Rumble.ThirdCoins, v => Combat.Rumble.ThirdCoins = (long)v);
            Add("rumble.other_coins", 0, 1000, true, () => Combat.Rumble.OtherCoins, v => Combat.Rumble.OtherCoins = (long)v);
            Add("rumble.knockout_coins", 0, 200, true, () => Combat.Rumble.KnockoutCoins, v => Combat.Rumble.KnockoutCoins = (long)v);
            for (int n = 0; n < DailyMissions.LevelRewards.Length; n++)
            {
                int i = n;
                Coins("mission." + Id((MissionLevel)i), () => DailyMissions.LevelRewards[i].Amount, v => DailyMissions.LevelRewards[i].Amount = v);
            }
            Coins("mission.all_done", () => DailyMissions.AllDone.Amount, v => DailyMissions.AllDone.Amount = v);
            Update();
        }

        // ---------------------------------------------------------------- using it

        /// <summary>Uses these numbers and the built-in ones for the rest. Returns false, changing nothing, when the text has a mistake.</summary>
        public static bool Apply(string text, out string problem)
        {
            if (!Read(text, out var values, out problem)) return false;
            foreach (var n in List) n.Set(values.TryGetValue(n, out float v) ? v : n.BuiltIn);
            Update();
            return true;
        }

        /// <summary>Back to the built-in numbers.</summary>
        public static void Reset()
        {
            foreach (var n in List) n.Set(n.BuiltIn);
            Update();
        }

        /// <summary>Every number with its built-in value and allowed range, as a tuning text that changes nothing.</summary>
        public static string Template()
        {
            var b = new StringBuilder();
            string group = null;
            foreach (var n in List)
            {
                string g = n.Key.Substring(0, n.Key.LastIndexOf('.'));
                if (g != group) b.Append(group == null ? "" : "\n");
                group = g;
                b.Append(Invariant($"# {n.Key} = {n.BuiltIn}   ({Short(n.Min)} to {Short(n.Max)}{(n.Whole ? ", whole" : "")})\n"));
            }
            return b.ToString();
        }

        static bool Read(string text, out Dictionary<Number, float> values, out string problem)
        {
            values = new Dictionary<Number, float>();
            problem = null;
            if (text == null || text.Length > MaxText) { problem = "no text, or too long"; return false; }
            string[] lines = text.TrimStart('﻿').Split('\n');
            for (int i = 0; i < lines.Length && problem == null; i++)
            {
                string line = lines[i];
                int comment = line.IndexOf('#');
                if (comment >= 0) line = line.Substring(0, comment);
                line = line.Trim();
                if (line == "") continue;
                int eq = line.IndexOf('=');
                string key = eq < 0 ? line : line.Substring(0, eq).Trim(), value = eq < 0 ? "" : line.Substring(eq + 1).Trim();
                if (!ByKey.TryGetValue(key, out var n)) problem = $"line {i + 1}: there is no number '{key}'";
                else if (values.ContainsKey(n)) problem = $"line {i + 1}: {key} is set twice";
                else if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) problem = $"line {i + 1}: '{value}' is not a number";
                else if (!(v >= n.Min && v <= n.Max)) problem = Invariant($"line {i + 1}: {key} must be {Short(n.Min)} to {Short(n.Max)}, not {value}"); // also refuses NaN
                else if (n.Whole && v != MathF.Round(v)) problem = $"line {i + 1}: {key} must be a whole number";
                else values[n] = v;
            }
            if (problem != null) return false;

            float odds = 0f;
            foreach (var n in List)
                if (n.Key.StartsWith("spin.", StringComparison.Ordinal) && n.Key.EndsWith(".percent", StringComparison.Ordinal))
                    odds += values.TryGetValue(n, out float v) ? v : n.BuiltIn;
            if (odds == 100f) return true;
            problem = Invariant($"the spin's percents add up to {odds}, not 100"); // players are shown them as odds
            return false;
        }

        static void Update()
        {
            uint hash = 2166136261;
            Changed = 0;
            foreach (var n in List)
            {
                float v = n.Value;
                if (v != n.BuiltIn) Changed++;
                if (!n.InFight) continue;
                foreach (char c in n.Key) hash = (hash ^ c) * 16777619;
                hash = (hash ^ (uint)(int)MathF.Round(v * 1000f)) * 16777619;
            }
            Fingerprint = hash;
        }

        // ---------------------------------------------------------------- the list

        static void Add(string key, float min, float max, bool whole, Func<float> get, Action<float> set, bool fight = false)
        {
            var n = new Number { Key = key, BuiltIn = get(), Min = min, Max = max, Whole = whole, InFight = fight, Get = get, Set = set };
            List.Add(n);
            ByKey.Add(key, n);
        }

        /// <summary>Half to double the built-in value. What a thing does not have (a hammer's energy cost) it cannot be given.</summary>
        static void Fight(string key, Func<float> get, Action<float> set, float limit = float.MaxValue)
        {
            float built = get();
            if (built != 0f) Add(key, built / 2f, MathF.Min(limit, built * 2f), false, get, set, fight: true);
        }

        /// <summary>A quarter to four times the built-in amount, at least 1.</summary>
        static void Coins(string key, Func<float> get, Action<long> set) =>
            Add(key, MathF.Max(1f, MathF.Floor(get() / 4f)), get() * 4f, true, get, v => set((long)v));

        static void Tiers(string key, long[] amounts)
        {
            for (int n = 0; n < amounts.Length; n++)
            {
                int i = n;
                Coins(key + Id((Tier)i), () => amounts[i], v => amounts[i] = v);
            }
        }

        /// <summary>"MetalScraps" as "metal_scraps".</summary>
        static string Id(Enum e)
        {
            var b = new StringBuilder();
            foreach (char c in e.ToString())
            {
                if (char.IsUpper(c) && b.Length > 0) b.Append('_');
                b.Append(char.ToLowerInvariant(c));
            }
            return b.ToString();
        }

        static float Short(float v) => MathF.Round(v, 4);

        static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    }
}
