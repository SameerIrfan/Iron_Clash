using System;
using System.Collections.Generic;
using System.IO;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The player's profile, collection and balances, saved on the device until the live backend (Unity Gaming
    /// Services, Phase 5) takes over; then this becomes a cache of the server's copy and the same screens keep working.
    /// The phone never decides rewards online: this local store only stands in for the server.
    /// </summary>
    [Serializable]
    public sealed class PlayerSave
    {
        public int Version = 1;
        public string Name = "";
        public int Discriminator;
        public int Level = 1;
        public int Xp;
        public long[] Balances = new long[Enum.GetValues(typeof(Currency)).Length];
        public List<RobotInstance> Robots = new List<RobotInstance>();
        public List<AddOnInstance> AddOns = new List<AddOnInstance>();
        /// <summary>Selected robot's instance id.</summary>
        public string Selected;
        public int Wins, Losses, Draws, Matches, PerfectFinishes;
        public bool TutorialDone;
        public DailyRewards.LoginState Login = new DailyRewards.LoginState();
        public List<RepairJob> Repairs = new List<RepairJob>();
        public int WorkshopSlots = 1;
        public int NextItemId = 1;
    }

    public static class LocalPlayer
    {
        /// <summary>
        /// PROTOTYPE GRANT: until the shop and rewards are live, a new profile owns every robot and add-on so the whole
        /// roster can be tested. Set to false before release; a new player then starts with Bolt and two add-ons.
        /// </summary>
        public const bool PrototypeGrantAll = true;

        static PlayerSave _save;
        static string _file = "player.json";
        static string PathOnDisk => Path.Combine(Application.persistentDataPath, _file);

        /// <summary>Points the store at another file (autoplay runs use their own, so the player's profile is never touched).</summary>
        public static void UseFile(string file, bool fresh)
        {
            _file = file;
            _save = null;
            if (fresh && File.Exists(PathOnDisk)) File.Delete(PathOnDisk);
        }

        public static event Action Changed;

        /// <summary>Stand-in for the server's clock (Unix seconds). Rewards and repairs never trust the phone online.</summary>
        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static PlayerSave Data
        {
            get
            {
                if (_save == null) Load();
                return _save;
            }
        }

        public static void Load()
        {
            try
            {
                if (File.Exists(PathOnDisk)) _save = JsonUtility.FromJson<PlayerSave>(File.ReadAllText(PathOnDisk));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalPlayer] Could not read the save, starting fresh: {e.Message}");
                _save = null;
            }
            if (_save == null || _save.Robots == null || _save.Robots.Count == 0) _save = NewProfile();
            if (_save.Balances == null || _save.Balances.Length != Enum.GetValues(typeof(Currency)).Length)
                Array.Resize(ref _save.Balances, Enum.GetValues(typeof(Currency)).Length);
            if (_save.Login == null) _save.Login = new DailyRewards.LoginState();
            if (_save.Repairs == null) _save.Repairs = new List<RepairJob>();
        }

        public static void Save()
        {
            try { File.WriteAllText(PathOnDisk, JsonUtility.ToJson(_save, true)); }
            catch (Exception e) { Debug.LogWarning($"[LocalPlayer] Could not save: {e.Message}"); }
            Changed?.Invoke();
        }

        /// <summary>Wipes the local profile (used by "Delete account" until the backend handles it).</summary>
        public static void Reset()
        {
            _save = NewProfile();
            Save();
        }

        static PlayerSave NewProfile()
        {
            var s = new PlayerSave { Discriminator = UnityEngine.Random.Range(1000, 10000) };
            s.Balances[(int)Currency.Coins] = 1500;
            s.Balances[(int)Currency.SpecialCash] = 50;
            s.Balances[(int)Currency.MetalScraps] = 20;
            foreach (var r in GameData.Robots)
            {
                bool starter = r.Id == "brawler_bolt";
                if (!starter && !PrototypeGrantAll) continue;
                s.Robots.Add(new RobotInstance { InstanceId = "r_" + r.Id, DefId = r.Id, IsStarter = starter });
            }
            foreach (var a in GameData.AllAddOns())
            {
                bool starterKit = a.Id == "chainsaw_t0" || a.Id == "shield_front_t0";
                if (!starterKit && !PrototypeGrantAll) continue;
                s.AddOns.Add(new AddOnInstance { InstanceId = "a_" + a.Id, DefId = a.Id });
            }
            s.Selected = "r_brawler_bolt";
            s.Robots.Find(r => r.InstanceId == "r_brawler_bolt").AddOnIds = new[] { "a_chainsaw_t0", "a_shield_front_t0" };
            return s;
        }

        // ---------- Queries ----------

        public static long Balance(Currency c) => Data.Balances[(int)c];

        public static RobotInstance SelectedRobot
        {
            get
            {
                var r = Data.Robots.Find(x => x.InstanceId == Data.Selected);
                return r ?? Data.Robots[0];
            }
        }

        public static void Select(RobotInstance robot)
        {
            Data.Selected = robot.InstanceId;
            Save();
        }

        public static string DisplayName => string.IsNullOrEmpty(Data.Name) ? "Player" : Data.Name;
        public static string Tag => $"{DisplayName}#{Data.Discriminator:0000}";

        /// <summary>Add-on instances fitted to a robot (at most 2, in slot order).</summary>
        public static List<AddOnInstance> FittedTo(RobotInstance robot)
        {
            var list = new List<AddOnInstance>();
            if (robot.AddOnIds == null) return list;
            foreach (var id in robot.AddOnIds)
            {
                var a = id == null ? null : Data.AddOns.Find(x => x.InstanceId == id);
                if (a != null) list.Add(a);
            }
            return list;
        }

        /// <summary>Sets a robot's add-ons. Returns null when valid, otherwise the reason shown to the player.</summary>
        public static string Fit(RobotInstance robot, List<AddOnInstance> addOns)
        {
            var defs = addOns.ConvertAll(a => a.Def);
            string error = GameData.ValidateAddOns(robot.Def, defs);
            if (error != null) return error;
            robot.AddOnIds = new string[RobotDef.AddOnSlots];
            for (int i = 0; i < addOns.Count; i++) robot.AddOnIds[i] = addOns[i].InstanceId;
            Save();
            return null;
        }

        /// <summary>Ids of the add-ons fitted to a robot, as the match setup wants them.</summary>
        public static List<string> FittedIds(RobotInstance robot) => FittedTo(robot).ConvertAll(a => a.DefId);

        // ---------- Changes (stand-ins for server calls) ----------

        public static bool Spend(Currency c, long amount)
        {
            if (Balance(c) < amount) return false;
            Data.Balances[(int)c] -= amount;
            Save();
            return true;
        }

        public static void Grant(Currency c, long amount)
        {
            Data.Balances[(int)c] += amount;
            Save();
        }

        /// <summary>XP needed to go from a level to the next.</summary>
        public static int XpForNext(int level) => 100 + 50 * (level - 1);

        /// <summary>Records a finished match: stats, XP, coins and (competitive modes) lasting damage. Returns the coins granted.</summary>
        public static long RecordMatch(MatchMode mode, bool won, bool draw, FinalBlowRating finalBlow, float healthFractionAfter = -1f)
        {
            var d = Data;
            if (healthFractionAfter >= 0f && MatchRewards.AppliesPersistentDamage(mode))
            {
                var robot = SelectedRobot;
                robot.Condition = Persistence.AfterMatch(robot.Condition, healthFractionAfter);
            }
            d.Matches++;
            if (draw) d.Draws++; else if (won) d.Wins++; else d.Losses++;
            if (won && finalBlow == FinalBlowRating.Perfect) d.PerfectFinishes++;
            long coins = mode == MatchMode.Practice ? 0 : MatchRewards.Coins(mode, won, draw, won ? finalBlow : FinalBlowRating.None);
            d.Balances[(int)Currency.Coins] += coins;
            d.Xp += (int)MatchRewards.Xp(mode, won);
            while (d.Xp >= XpForNext(d.Level)) { d.Xp -= XpForNext(d.Level); d.Level++; }
            Save();
            return coins;
        }

        // ---------- Workshop ----------

        /// <summary>Runs a workshop operation with Core's rules (the server's code), then stores the result.</summary>
        static T WithWorkshop<T>(Func<Workshop, Wallet, T> op)
        {
            var w = new Workshop { Slots = Data.WorkshopSlots };
            w.Jobs.AddRange(Data.Repairs);
            var wallet = new Wallet();
            for (int i = 0; i < Data.Balances.Length; i++)
                if (Data.Balances[i] > 0) wallet.Apply(Transaction.Grant("load:" + i, (Currency)i, Data.Balances[i], "load"));
            var result = op(w, wallet);
            for (int i = 0; i < Data.Balances.Length; i++) Data.Balances[i] = wallet.Get((Currency)i);
            Data.Repairs = new List<RepairJob>(w.Jobs);
            Save();
            return result;
        }

        public static RepairJob RepairOf(RobotInstance robot) => Data.Repairs.Find(j => j.RobotInstanceId == robot.InstanceId);
        public static bool InRepair(RobotInstance robot) => RepairOf(robot) != null;

        public static WorkshopResult StartRepair(RobotInstance robot) =>
            WithWorkshop((w, wallet) => w.StartRepair(robot, wallet, Now, "repair:" + robot.InstanceId + ":" + Now));

        /// <summary>Finishes a repair now for Special Cash (1 per started 5 minutes left).</summary>
        public static bool SpeedUp(RobotInstance robot)
        {
            var job = RepairOf(robot);
            if (job == null) return false;
            long cost = Repair.SpeedUpCashCost(job.RemainingSeconds(Now));
            if (!Spend(Currency.SpecialCash, cost)) return false;
            WithWorkshop((w, wallet) => w.Skip(robot.InstanceId, job.DurationSeconds));
            CollectRepairs();
            return true;
        }

        /// <summary>Completes finished repairs (robots back to full condition). Returns how many finished.</summary>
        public static int CollectRepairs() => Data.Repairs.Count == 0 ? 0 : WithWorkshop((w, wallet) => w.CollectFinished(Data.Robots, Now));

        // ---------- Daily rewards ----------

        public static bool ClaimLogin(out Reward reward)
        {
            bool ok = DailyRewards.Claim(Data.Login, Now, out reward);
            if (ok) Grant(reward.Currency, reward.Amount);
            return ok;
        }

        public static bool FreeSpin(out int segment)
        {
            bool ok = DailyRewards.FreeSpin(Data.Login, Now, (uint)UnityEngine.Random.Range(1, int.MaxValue), out segment);
            if (ok) { var r = DailyRewards.Spin[segment].reward; Grant(r.Currency, r.Amount); }
            return ok;
        }

        // ---------- Items ----------

        public static AddOnInstance GiveAddOn(string defId)
        {
            var inst = new AddOnInstance { InstanceId = "a_" + defId + "_" + Data.NextItemId++, DefId = defId };
            Data.AddOns.Add(inst);
            Save();
            return inst;
        }

        /// <summary>Buys something for coins or special cash. Returns false if the player cannot afford it.</summary>
        public static bool Buy(Currency price, long cost, Action give)
        {
            if (!Spend(price, cost)) return false;
            give();
            Save();
            return true;
        }

        /// <summary>Fuses two identical add-ons into one of the next tier. Returns the new item, or null with the reason.</summary>
        public static AddOnInstance Fuse(AddOnInstance a, AddOnInstance b, out string reason)
        {
            reason = null;
            var check = Fusion.CanFuse(a, b, Data.Robots);
            if (check != Fusion.Check.Ok) { reason = UI.L.T("crafting.check." + check.ToString().ToLowerInvariant()); return null; }
            var cost = Fusion.Cost(a.Def.Tier);
            foreach (var c in cost)
                if (Balance(c.Key) < c.Value) { reason = UI.L.T("crafting.cannot_afford"); return null; }
            foreach (var c in cost) Data.Balances[(int)c.Key] -= c.Value;
            Data.AddOns.Remove(a);
            Data.AddOns.Remove(b);
            return GiveAddOn(Fusion.ResultId(a.DefId));
        }

        /// <summary>Upgrades a robot one level with coins and materials. Returns null on success, otherwise the reason.</summary>
        public static string UpgradeRobot(RobotInstance robot)
        {
            var def = robot.Def;
            if (robot.Level >= Upgrades.MaxLevel(def.Tier)) return UI.L.T("garage.upgrade.max");
            long coins = Upgrades.CoinCost(def.Tier, robot.Level);
            var mats = Upgrades.MaterialCost(def.Tier, robot.Level);
            if (Balance(Currency.Coins) < coins) return UI.L.T("garage.upgrade.need_coins");
            foreach (var m in mats)
                if (Balance(m.Key) < m.Value) return UI.L.T("garage.upgrade.need_materials");
            Data.Balances[(int)Currency.Coins] -= coins;
            foreach (var m in mats) Data.Balances[(int)m.Key] -= m.Value;
            robot.Level++;
            Save();
            return null;
        }
    }
}
