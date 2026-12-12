using System;
using System.Collections.Generic;
using System.IO;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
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
        /// <summary>Matches that count (not Practice), and wins (or, below zero, losses) in a row in them.</summary>
        public int QuickMatches, Streak, BestStreak;
        /// <summary>UTC day of the last first-win-of-the-day bonus (0: never; day 0 is 1970).</summary>
        public long FirstWinDay;
        public bool TutorialDone;
        public int Fusions, RepairsStarted;
        /// <summary>Robots (def ids) the player has won with.</summary>
        public List<string> WonWith = new List<string>();
        /// <summary>Achievements already announced. A profile from before this existed starts with what it has.</summary>
        public List<string> Achieved = new List<string>();
        public bool AchievedKept;
        /// <summary>Guided first steps: switched on by the First Fight, off when done or closed. Older profiles stay off.</summary>
        public bool Guide;
        public int GuideFrom;
        /// <summary>The robot given after the first match has been given (or was already owned).</summary>
        public bool FirstRobotGiven;
        /// <summary>New robots (def ids) still to be shown to the player.</summary>
        public List<string> NewRobots = new List<string>();
        public DailyRewards.LoginState Login = new DailyRewards.LoginState();
        public MissionState Missions = new MissionState();
        public List<RepairJob> Repairs = new List<RepairJob>();
        public int WorkshopSlots = 1;
        /// <summary>Every part the player owns, fitted in a robot or loose in the inventory.</summary>
        public List<PartInstance> Parts = new List<PartInstance>();
        /// <summary>Times the inventory was made bigger (InventoryLimit).</summary>
        public int InventoryUpgrades;
        /// <summary>The player's items on the community market, and other players' listings and garage offers already bought.</summary>
        public List<Listing> MyListings = new List<Listing>();
        public List<string> MarketBought = new List<string>(), GarageBought = new List<string>();
        public int MarketSales, PartsFitted, AreasRepaired;
        public int NextItemId = 1;
        /// <summary>The player's record against each named rival, the last few met, and the one who beat them last (may come back).</summary>
        public List<RivalRecord> Rivals = new List<RivalRecord>();
        public List<string> RecentRivals = new List<string>();
        public string Nemesis = "";
        /// <summary>UTC day the daily challenge's reward was last won, and how many days it has been won.</summary>
        public long ChallengeWonDay;
        public int ChallengeWins;
        /// <summary>Scrap Rumbles played and won, and the knockouts scored in them.</summary>
        public int Rumbles, RumbleWins, RumbleKnockouts;
        /// <summary>An online match that is still being played: the app may be closed and come back to it. Empty token: none.</summary>
        public string RejoinToken = "", RejoinAddress = "", RejoinRoom = "";
        public long RejoinUntil;
        /// <summary>Battle statistics over every fight played against the AI here (online fights wait for the server's numbers).</summary>
        public IronClash.Core.Combat.BattleTally Battle = new IronClash.Core.Combat.BattleTally();
    }

    public static class LocalPlayer
    {
        /// <summary>
        /// PROTOTYPE GRANT: in development builds a new profile owns every robot and add-on so the whole roster can be
        /// tested. A released game starts a new player with Bolt and two add-ons.
        /// </summary>
        public static bool PrototypeGrantAll = Debug.isDebugBuild || Edition.Admin;

        static PlayerSave _save;
        static string _file = "player.json";
        static string PathOnDisk => Path.Combine(Application.persistentDataPath, _file);
        static string TempPath => PathOnDisk + ".tmp";
        static string BackupPath => PathOnDisk + ".bak";

        /// <summary>Points the store at another file (autoplay runs use their own, so the player's profile is never touched).</summary>
        public static void UseFile(string file, bool fresh)
        {
            _file = file;
            _save = null;
            if (fresh) foreach (var f in new[] { PathOnDisk, TempPath, BackupPath }) File.Delete(f);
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
            // The save; or the one that was being written when the app died; or the one before it
            _save = Read(PathOnDisk) ?? Read(TempPath) ?? Read(BackupPath);
            if (_save == null && File.Exists(PathOnDisk)) KeepUnreadable();
            if (_save == null) _save = NewProfile();
            if (_save.Balances == null || _save.Balances.Length != Enum.GetValues(typeof(Currency)).Length)
                Array.Resize(ref _save.Balances, Enum.GetValues(typeof(Currency)).Length);
            Edition.TopUp(_save.Balances); // admin build: the wallet never runs low
            if (_save.Login == null) _save.Login = new DailyRewards.LoginState();
            if (_save.Missions == null) _save.Missions = new MissionState();
            if (_save.Repairs == null) _save.Repairs = new List<RepairJob>();
            if (_save.WonWith == null) _save.WonWith = new List<string>();
            if (_save.NewRobots == null) _save.NewRobots = new List<string>();
            _save.NewRobots.RemoveAll(id => _save.Robots.Find(r => r.DefId == id) == null);
            if (_save.Achieved == null) _save.Achieved = new List<string>();
            if (_save.AddOns == null) _save.AddOns = new List<AddOnInstance>();
            if (_save.Parts == null) _save.Parts = new List<PartInstance>();
            if (_save.MyListings == null) _save.MyListings = new List<Listing>();
            if (_save.MarketBought == null) _save.MarketBought = new List<string>();
            if (_save.GarageBought == null) _save.GarageBought = new List<string>();
            if (_save.Rivals == null) _save.Rivals = new List<RivalRecord>();
            if (_save.RecentRivals == null) _save.RecentRivals = new List<string>();
            _save.Nemesis ??= "";
            _save.Battle ??= new IronClash.Core.Combat.BattleTally();
            _save.Battle.Fix();
            Check(_save);
            CheckParts(_save);
            if (!_save.AchievedKept)
            {
                _save.AchievedKept = true;
                foreach (var a in Achievements.All) if (a.Done(Record) && !_save.Achieved.Contains(a.Id)) _save.Achieved.Add(a.Id);
            }
        }

        /// <summary>A save file, or null when it is missing, cut short or not a profile.</summary>
        static PlayerSave Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var s = JsonUtility.FromJson<PlayerSave>(File.ReadAllText(path));
                if (s != null && s.Robots != null && s.Robots.Count > 0) return s;
                Debug.LogWarning($"[LocalPlayer] {Path.GetFileName(path)} is not a profile");
            }
            catch (Exception e) { Debug.LogWarning($"[LocalPlayer] Could not read {Path.GetFileName(path)}: {e.Message}"); }
            return null;
        }

        /// <summary>Nothing could be read: the file is set aside rather than written over.</summary>
        static void KeepUnreadable()
        {
            try { File.Copy(PathOnDisk, PathOnDisk + ".bad", true); }
            catch (Exception e) { Debug.LogWarning($"[LocalPlayer] Could not set the save aside: {e.Message}"); }
        }

        /// <summary>Cuts impossible values back to the rules, so an edited or old save cannot break the game.</summary>
        static void Check(PlayerSave s)
        {
            int wrong = ProfileCheck.Clean(s.Robots, s.AddOns, s.Repairs, s.Login, s.Balances, Now);
            wrong += DailyMissions.Clean(s.Missions, Now);
            s.Level = Mathf.Max(1, s.Level);
            s.Xp = Mathf.Clamp(s.Xp, 0, XpForNext(s.Level));
            s.Wins = Mathf.Max(0, s.Wins);
            s.Losses = Mathf.Max(0, s.Losses);
            s.Draws = Mathf.Max(0, s.Draws);
            s.Matches = Mathf.Max(0, s.Matches);
            s.PerfectFinishes = Mathf.Max(0, s.PerfectFinishes);
            s.QuickMatches = Mathf.Clamp(s.QuickMatches, 0, s.Matches);
            s.BestStreak = Mathf.Clamp(s.BestStreak, 0, s.Wins);
            s.Streak = Mathf.Clamp(s.Streak, -s.Losses, s.BestStreak);
            s.FirstWinDay = Math.Clamp(s.FirstWinDay, 0, DailyRewards.Day(Now)); // a day in the future would shut the bonus
            s.Fusions = Mathf.Max(0, s.Fusions);
            s.RepairsStarted = Mathf.Max(0, s.RepairsStarted);
            s.WorkshopSlots = Mathf.Clamp(s.WorkshopSlots, 1, MaxWorkshopSlots);
            s.Discriminator = Mathf.Clamp(s.Discriminator, 0, 9999);
            s.NextItemId = Mathf.Max(1, s.NextItemId);
            foreach (var a in s.AddOns) // a number never given out twice
            {
                int sep = a.InstanceId.LastIndexOf('_');
                if (sep >= 0 && int.TryParse(a.InstanceId.Substring(sep + 1), out int n) && n >= s.NextItemId && n < int.MaxValue) s.NextItemId = n + 1;
            }
            if (!string.IsNullOrEmpty(s.Name) && !IronClash.Core.Social.PlayerTag.IsValidName(s.Name)) s.Name = "";
            s.WonWith.RemoveAll(id => !s.Robots.Exists(r => r.DefId == id));
            if (wrong > 0) Debug.LogWarning($"[LocalPlayer] Save checked: {wrong} impossible values put right");
        }

        const int MaxWorkshopSlots = 4; // only a sanity limit; the game gives one so far

        /// <summary>
        /// Parts: unknown ones dropped, numbers within the rules, each fitted to one robot at most and only where it fits.
        /// Robots from saves before parts existed (3 Dec 2026) get their stock parts.
        /// </summary>
        static void CheckParts(PlayerSave s)
        {
            s.Parts.RemoveAll(p => p == null || !PartCatalogue.TryGet(p.DefId, out _));
            foreach (var p in s.Parts)
            {
                p.Level = Mathf.Clamp(p.Level, 0, Upgrades.MaxLevel(p.Def.Tier));
                p.Wear = float.IsNaN(p.Wear) ? 0f : Mathf.Clamp01(p.Wear);
            }
            var seen = new HashSet<string>();
            foreach (var r in s.Robots)
            {
                if (r.PartIds == null || r.PartIds.Length != PartDef.Count) { var old = r.PartIds; r.PartIds = new string[PartDef.Count]; if (old != null) Array.Copy(old, r.PartIds, Mathf.Min(old.Length, PartDef.Count)); }
                for (int i = 0; i < PartDef.Count; i++)
                {
                    var p = s.Parts.Find(x => x.InstanceId == r.PartIds[i]);
                    if (p == null || p.Def.Slot != (PartSlot)i || !p.Def.Fits(r.Def) || !seen.Add(p.InstanceId)) r.PartIds[i] = null;
                }
                if (Array.TrueForAll(r.PartIds, string.IsNullOrEmpty)) GiveStockParts(s, r); // never had parts: an old save
            }
            s.InventoryUpgrades = Mathf.Clamp(s.InventoryUpgrades, 0, InventoryLimit.MaxUpgrades);
            s.MarketSales = Mathf.Max(0, s.MarketSales);
            s.PartsFitted = Mathf.Max(0, s.PartsFitted);
            s.AreasRepaired = Mathf.Max(0, s.AreasRepaired);
            s.MyListings.RemoveAll(l => l == null || string.IsNullOrEmpty(l.Id));
        }

        static void GiveStockParts(PlayerSave s, RobotInstance r)
        {
            for (int i = 0; i < PartDef.Count; i++)
            {
                if (!string.IsNullOrEmpty(r.PartIds[i])) continue;
                var p = new PartInstance { InstanceId = "p_" + s.NextItemId++, DefId = PartCatalogue.Stock(r.Def, (PartSlot)i).Id, Colour = r.Paint?.SecondaryColor ?? 0x8A9099FF };
                s.Parts.Add(p);
                r.PartIds[i] = p.InstanceId;
            }
        }

        public static void Save()
        {
            try
            {
                Edition.TopUp(_save.Balances);
                // Written beside the save and then swapped in: the app can be closed at any moment without losing the profile
                File.WriteAllText(TempPath, JsonUtility.ToJson(_save, true));
                if (File.Exists(PathOnDisk)) { File.Delete(BackupPath); File.Move(PathOnDisk, BackupPath); }
                File.Move(TempPath, PathOnDisk);
            }
            catch (Exception e) { Debug.LogWarning($"[LocalPlayer] Could not save: {e.Message}"); }
            Changed?.Invoke();
        }

        /// <summary>Wipes the local profile (used by "Delete account" until the backend handles it).</summary>
        public static void Reset()
        {
            _save = NewProfile();
            Save();
            DeleteOldCopies();
            Stats.Erase();
        }

        /// <summary>Nothing of the old profile stays on the device.</summary>
        static void DeleteOldCopies()
        {
            try { File.Delete(BackupPath); File.Delete(PathOnDisk + ".bad"); }
            catch (Exception e) { Debug.LogWarning($"[LocalPlayer] Could not delete the old copy: {e.Message}"); }
        }

        static PlayerSave NewProfile()
        {
            var s = new PlayerSave { Discriminator = UnityEngine.Random.Range(1000, 10000) };
            s.Balances[(int)Currency.Coins] = 1500;
            s.Balances[(int)Currency.SpecialCash] = 50;
            s.Balances[(int)Currency.MetalScraps] = 20;
            Edition.StartingWallet(s.Balances); // playtest and admin builds start rich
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
            foreach (var r in s.Robots) GiveStockParts(s, r);
            return s;
        }

        // ---------- Achievements ----------

        /// <summary>What the achievements look at.</summary>
        public static PlayerRecord Record
        {
            get
            {
                string factory = Cosmetics.Key(null);
                return new PlayerRecord
                {
                    TutorialDone = _save.TutorialDone, Wins = _save.Wins, PerfectFinishes = _save.PerfectFinishes, Level = _save.Level,
                    Robots = _save.Robots.Count, RosterSize = GameData.Robots.Count, RobotsWonWith = _save.WonWith.Count,
                    Fusions = _save.Fusions, Repairs = _save.RepairsStarted,
                    PaintedRobots = _save.Robots.FindAll(r => Cosmetics.Key(r.Paint) != factory).Count,
                    UpgradedRobots = _save.Robots.FindAll(r => r.Level > 0).Count, MatchesAfterFirstFight = _save.Matches - _save.GuideFrom,
                    BestStreak = _save.BestStreak, MarketSales = _save.MarketSales, PartsFitted = _save.PartsFitted, AreasRepaired = _save.AreasRepaired,
                    RivalsBeaten = _save.Rivals.FindAll(x => x.Wins > 0 && Rivals.Get(x.Id) != null).Count, RivalCount = Rivals.All.Count,
                };
            }
        }

        /// <summary>
        /// The next achievement that is done and not yet announced, now counted as announced and paid; or null.
        /// Achievements reached before they paid anything (profiles from before 3 Dec 2026) stay unpaid.
        /// </summary>
        public static string TakeNewAchievement()
        {
            var d = Data;
            var record = Record;
            foreach (var a in Achievements.All)
            {
                if (d.Achieved.Contains(a.Id) || !a.Done(record)) continue;
                d.Achieved.Add(a.Id);
                Stats.Track("achievement", ("id", a.Id));
                foreach (var reward in Milestones.AchievementCurrencies(a.Id)) Add(reward.Currency, reward.Amount, "achievement");
                if (Milestones.AchievementItem(a.Id, out var kind, out var item)) // rewards are never lost to a full inventory
                {
                    if (kind == ItemKind.AddOn) GiveAddOn(item);
                    else Data.Parts.Add(NewPart(item, 0, 0f, 0x8A9099FF));
                }
                Save();
                return a.Id;
            }
            return null;
        }

        // ---------- Guided first steps ----------

        /// <summary>The First Fight leaves the starter robot a little damaged and switches the guide on.</summary>
        public static void FinishFirstFight(float healthFractionAfter)
        {
            var robot = SelectedRobot;
            robot.Condition = FirstSteps.ConditionAfterFirstFight(robot.Condition, healthFractionAfter);
            Data.TutorialDone = true;
            Data.Guide = true;
            Data.GuideFrom = Data.Matches; // the First Fight itself is a match
            Save();
        }

        public static FirstStep NextStep
        {
            get
            {
                if (!Data.Guide) return FirstStep.None;
                var me = SelectedRobot;
                return FirstSteps.Next(Record, me.Condition < 0.999f, UpgradeProblem(me) == null);
            }
        }

        public static void EndGuide()
        {
            Stats.Track("guide_end", ("step", NextStep));
            Data.Guide = false;
            Save();
        }

        // ---------- New robots ----------

        public static bool Owns(string robotId) => Data.Robots.Exists(r => r.DefId == robotId);

        /// <summary>Adds a robot to the collection, to be shown off at the next chance. Owned ones stay as they are.</summary>
        public static void GiveRobot(string robotId)
        {
            if (Owns(robotId)) return;
            var r = new RobotInstance { InstanceId = "r_" + robotId, DefId = robotId };
            Data.Robots.Add(r);
            GiveStockParts(Data, r);
            Data.NewRobots.Add(robotId);
            Stats.Track("robot_new", ("robot", robotId));
            Save();
        }

        /// <summary>The next new robot to show, now counted as shown; or null.</summary>
        public static RobotInstance TakeNewRobot()
        {
            if (Data.NewRobots.Count == 0) return null;
            string id = Data.NewRobots[0];
            Data.NewRobots.RemoveAt(0);
            Save();
            return Data.Robots.Find(r => r.DefId == id);
        }

        /// <summary>Test builds: wipes the profile and begins with what a released game gives a new player.</summary>
        public static void StartOver()
        {
            bool all = PrototypeGrantAll;
            PrototypeGrantAll = false;
            _save = NewProfile();
            Save();
            DeleteOldCopies();
            PrototypeGrantAll = all;
            Stats.NewPlayer();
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
            Loadouts.Remember(robot);
            Save();
            return null;
        }

        /// <summary>Fits the strongest add-ons the player owns. Returns how many were changed (0: it already had the best).</summary>
        public static int EquipBest(RobotInstance robot)
        {
            var before = FittedTo(robot).ConvertAll(a => a.InstanceId);
            var best = Loadouts.Best(robot, Data.AddOns);
            if (Fit(robot, best) != null) return 0;
            int changed = 0;
            foreach (var a in best) if (!before.Contains(a.InstanceId)) changed++;
            foreach (var id in before) if (!best.Exists(a => a.InstanceId == id)) changed++;
            Stats.Track("equip_best", ("robot", robot.DefId), ("changed", changed));
            return changed;
        }

        /// <summary>Switches the robot to a saved set of add-ons. Returns how many of that set could not be fitted (sold, fused, on the market).</summary>
        public static int UseLoadout(RobotInstance robot, int set)
        {
            var list = Loadouts.Switch(robot, set, id => Data.AddOns.Find(a => a.InstanceId == id), out int dropped);
            Fit(robot, list);
            Stats.Track("loadout_switch", ("robot", robot.DefId), ("set", set), ("dropped", dropped));
            return dropped;
        }

        /// <summary>Ids of the add-ons fitted to a robot, as the match setup wants them.</summary>
        public static List<string> FittedIds(RobotInstance robot) => FittedTo(robot).ConvertAll(a => a.DefId);

        // ---------- Changes (stand-ins for server calls) ----------

        /// <summary>Takes currency; sink says what for (analytics).</summary>
        static void Take(Currency c, long amount, string sink)
        {
            Data.Balances[(int)c] -= amount;
            if (amount > 0) Stats.Track("spend", ("currency", c), ("amount", amount), ("sink", sink));
        }

        /// <summary>Gives currency; source says where from (analytics).</summary>
        public static void Grant(Currency c, long amount, string source)
        {
            Add(c, amount, source);
            Save();
        }

        static void Add(Currency c, long amount, string source)
        {
            Data.Balances[(int)c] += amount;
            if (amount > 0) Stats.Track("earn", ("currency", c), ("amount", amount), ("source", source));
        }

        /// <summary>XP needed to go from a level to the next.</summary>
        public static int XpForNext(int level) => 100 + 50 * (level - 1);

        /// <summary>What a finished match paid.</summary>
        public sealed class MatchPay
        {
            /// <summary>The match's own coins, the first win of the day's, the win streak's and a rival's bounty.</summary>
            public long Match, FirstWin, Streak, Bounty, Challenge;
            public long Coins => Match + FirstWin + Streak + Bounty + Challenge;
            /// <summary>Power Cells from the daily challenge's reward.</summary>
            public long ChallengeCells;
            /// <summary>What the new levels paid, one entry per currency.</summary>
            public readonly List<Reward> LevelRewards = new List<Reward>();
            /// <summary>Daily missions the match finished (each paid its reward), and whether that finished all of today's.</summary>
            public readonly List<Mission> Missions = new List<Mission>();
            public bool AllMissions;
        }

        /// <summary>
        /// Records a finished match: stats, XP, coins, the extras (first win of the day, wins in a row), new levels'
        /// rewards and (competitive modes) lasting damage. Leaving early is a loss that pays nothing.
        /// </summary>
        public static MatchPay RecordMatch(MatchMode mode, bool won, bool draw, FinalBlowRating finalBlow, float healthFractionAfter = -1f, bool left = false,
            IronClash.Core.Combat.MatchState fight = null, string rival = null, bool challenge = false)
        {
            var d = Data;
            bool rumble = mode == MatchMode.Rumble;
            if (healthFractionAfter >= 0f && MatchRewards.AppliesPersistentDamage(mode))
            {
                var robot = SelectedRobot;
                robot.Condition = Persistence.AfterMatch(robot.Condition, healthFractionAfter);
                // The parts keep half the wear the fight added, like the body keeps half its damage
                for (int i = 0; i < PartDef.Count && fight != null; i++)
                {
                    var p = PartIn(robot, (PartSlot)i);
                    if (p != null) p.Wear = PartFitting.WearAfterMatch(p.Wear, fight.Robots[0].Wear[i]);
                }
            }
            if (mode != MatchMode.Practice) MarkUsed(SelectedRobot);
            d.Matches++;
            if (d.TutorialDone && !d.FirstRobotGiven) // after the first match beyond the First Fight
            {
                d.FirstRobotGiven = true;
                GiveRobot(ShopCatalogue.FirstMatchRobot);
            }
            if (rumble)
            {
                // A rumble has its own record: a place among six is not a win or a loss, nor part of a streak
                d.Rumbles++;
                if (won) d.RumbleWins++;
                d.RumbleKnockouts += fight != null ? fight.Robots[0].Knockouts : 0;
            }
            else if (draw) d.Draws++; else if (won) d.Wins++; else d.Losses++;
            if (mode != MatchMode.Practice && !rumble)
            {
                d.QuickMatches++;
                d.Streak = draw ? 0 : won ? Mathf.Max(0, d.Streak) + 1 : Mathf.Min(0, d.Streak) - 1;
                d.BestStreak = Mathf.Max(d.BestStreak, d.Streak);
            }
            if (won && finalBlow == FinalBlowRating.Perfect) d.PerfectFinishes++;
            if (won && !d.WonWith.Contains(SelectedRobot.DefId)) d.WonWith.Add(SelectedRobot.DefId);
            var pay = new MatchPay();
            pay.Match = left || mode == MatchMode.Practice ? 0
                : rumble ? (fight != null ? IronClash.Core.Combat.Rumble.Coins(fight.Robots[0].Place, fight.Robots[0].Knockouts) : 0)
                : MatchRewards.Coins(mode, won, draw, won ? finalBlow : FinalBlowRating.None);
            Add(Currency.Coins, pay.Match, "match");
            var extras = Milestones.ForMatch(mode, won && !draw, left, pay.Match, d.Streak, ref d.FirstWinDay, Now);
            pay.FirstWin = extras.FirstWin;
            pay.Streak = extras.Streak;
            Add(Currency.Coins, pay.FirstWin, "first_win");
            Add(Currency.Coins, pay.Streak, "streak");
            if (rival != null && mode != MatchMode.Practice)
            {
                // Named rivals: the first win over each pays a bounty; one who beats the player may come back for a rematch
                pay.Bounty = left ? 0 : Rivals.Count(d.Rivals, rival, won, draw);
                if (left) Rivals.RecordOf(d.Rivals, rival).Losses++;
                Add(Currency.Coins, pay.Bounty, "rival");
                Rivals.Met(d.RecentRivals, rival);
                if (!won && !draw) d.Nemesis = rival;
                else if (d.Nemesis == rival) d.Nemesis = "";
            }
            if (challenge && won && !draw && !left && DailyChallenge.RewardOpen(d.ChallengeWonDay, Now))
            {
                // The daily challenge pays its reward for the first win of the day
                d.ChallengeWonDay = DailyRewards.Day(Now);
                d.ChallengeWins++;
                pay.Challenge = DailyChallenge.RewardCoins;
                pay.ChallengeCells = DailyChallenge.RewardPowerCells;
                Add(Currency.Coins, pay.Challenge, "challenge");
                Add(Currency.PowerCells, pay.ChallengeCells, "challenge");
            }
            if (fight != null) CountMissions(fight, mode, won && !draw, left, pay);
            if (fight != null && !left) d.Battle.Add(fight.Robots[0].Tally);
            // A challenge earns the XP of a real match; other Practice very little
            if (!left) d.Xp += (int)MatchRewards.Xp(challenge ? MatchMode.QuickMatch : mode, won);
            while (d.Xp >= XpForNext(d.Level))
            {
                d.Xp -= XpForNext(d.Level);
                d.Level++;
                foreach (var r in Milestones.ForLevel(d.Level))
                {
                    Add(r.Currency, r.Amount, "level");
                    int i = pay.LevelRewards.FindIndex(x => x.Currency == r.Currency);
                    if (i < 0) pay.LevelRewards.Add(r);
                    else pay.LevelRewards[i] = new Reward(r.Currency, pay.LevelRewards[i].Amount + r.Amount);
                }
            }
            Save();
            return pay;
        }

        // ---------- Daily missions ----------

        /// <summary>Today's missions; new ones when the UTC day has changed.</summary>
        public static MissionState Missions
        {
            get
            {
                if (RefreshMissions()) Save();
                return Data.Missions;
            }
        }

        static bool RefreshMissions() =>
            DailyMissions.Refresh(Data.Missions, Now, (uint)Data.Discriminator * 7919u + 1u, Data.Robots.ConvertAll(r => r.DefId), SelectedRobot.DefId);

        /// <summary>Adds the match to today's missions and pays the ones it finished (the robot is the one that fought).</summary>
        static void CountMissions(IronClash.Core.Combat.MatchState fight, MatchMode mode, bool won, bool left, MatchPay pay)
        {
            RefreshMissions();
            var me = fight.Robots[0];
            var summary = new MatchSummary
            {
                Mode = mode, Won = won, Left = left, Reason = fight.Reason, FinalBlow = fight.FinalBlow,
                Damage = me.DamageDealt, SideDamage = me.SideDamageDealt, RearDamage = me.RearDamageDealt,
                HealthLeft = me.HealthFraction, RobotId = me.Def.Id,
            };
            foreach (var m in DailyMissions.Record(Data.Missions, summary))
            {
                var r = DailyMissions.RewardFor(m.Level);
                Add(r.Currency, r.Amount, "mission");
                Stats.Track("mission", ("kind", m.Kind), ("level", m.Level));
                pay.Missions.Add(m);
            }
            if (!DailyMissions.TakeAllDoneBonus(Data.Missions)) return;
            Add(DailyMissions.AllDoneReward.Currency, DailyMissions.AllDoneReward.Amount, "missions_all");
            pay.AllMissions = true;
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

        /// <summary>Repairs everything that needs it.</summary>
        public static WorkshopResult StartRepair(RobotInstance robot) => StartRepair(robot, AreaRepair.All);

        /// <summary>Finishes a repair now for Special Cash (1 per started 5 minutes left).</summary>
        public static bool SpeedUp(RobotInstance robot)
        {
            var job = RepairOf(robot);
            if (job == null) return false;
            long cost = Repair.SpeedUpCashCost(job.RemainingSeconds(Now));
            if (Balance(Currency.SpecialCash) < cost) return false;
            Take(Currency.SpecialCash, cost, "speed_up"); // saved together with what it buys
            WithWorkshop((w, wallet) => w.Skip(robot.InstanceId, job.DurationSeconds));
            CollectRepairs();
            return true;
        }

        /// <summary>Completes finished repairs (the chosen areas back to new). Returns how many finished.</summary>
        public static int CollectRepairs() => Data.Repairs.Count == 0 ? 0 : WithWorkshop((w, wallet) => w.CollectFinished(Data.Robots, Now, Part));

        /// <summary>Repairs chosen areas (AreaRepair bits): each its own price and time, all done in one visit to the bay.</summary>
        public static WorkshopResult StartRepair(RobotInstance robot, int areas)
        {
            long coins = Balance(Currency.Coins);
            int needed = areas & AreaRepair.Needed(robot, Part);
            var result = WithWorkshop((w, wallet) => w.StartRepair(robot, areas, Part, wallet, Now, "repair:" + robot.InstanceId + ":" + Now));
            if (result != WorkshopResult.Ok) return result;
            Data.RepairsStarted++;
            for (int a = 0; a < AreaRepair.AreaCount; a++) if ((needed & (1 << a)) != 0) Data.AreasRepaired++;
            Save();
            Stats.Track("repair_start", ("robot", robot.DefId), ("condition", robot.Condition), ("areas", needed));
            long paid = coins - Balance(Currency.Coins);
            if (paid > 0) Stats.Track("spend", ("currency", Currency.Coins), ("amount", paid), ("sink", "repair"));
            return result;
        }

        // ---------- Parts ----------

        public static PartInstance Part(string id) => string.IsNullOrEmpty(id) ? null : Data.Parts.Find(p => p.InstanceId == id);

        public static PartInstance PartIn(RobotInstance robot, PartSlot slot) => AreaRepair.PartIn(robot, slot, Part);

        /// <summary>Parts not fitted to any robot.</summary>
        public static List<PartInstance> LooseParts() => Data.Parts.FindAll(p => PartFitting.FittedTo(p.InstanceId, Data.Robots) == null);

        /// <summary>A robot can fight only with a part in every area.</summary>
        public static bool CanFight(RobotInstance robot) => PartFitting.Complete(robot);

        /// <summary>The robot's parts for a match; worn as they are (competitive) or as new (practice). Empty areas take a stock part.</summary>
        public static PartFit[] Fits(RobotInstance robot, bool worn)
        {
            var fits = PartFitting.Fits(robot, Part);
            if (!worn) for (int i = 0; i < fits.Length; i++) fits[i].Wear = 0f;
            return fits;
        }

        static PartInstance NewPart(string defId, int level, float wear, uint colour, bool used = false) =>
            new PartInstance { InstanceId = "p_" + Data.NextItemId++, DefId = defId, Level = level, Wear = wear, Colour = colour, Used = used };

        static void MarkUsed(RobotInstance robot)
        {
            robot.Used = true;
            foreach (var id in robot.PartIds) { var p = Part(id); if (p != null) p.Used = true; }
            foreach (var a in FittedTo(robot)) a.Used = true;
        }

        /// <summary>Puts a loose part into its area of a robot; the part that was there goes to the inventory. Null, or the reason it cannot.</summary>
        public static string InstallPart(RobotInstance robot, PartInstance part)
        {
            var check = PartFitting.CanInstall(robot, part, InRepair(robot), Data.Robots);
            if (check != PartFitting.Check.Ok) return UI.L.T("parts.check." + check.ToString().ToLowerInvariant(), part.Def.Name, robot.Def.Name);
            if (ListedId(part.InstanceId) != null) return UI.L.T("parts.check.listed");
            robot.PartIds[(int)part.Def.Slot] = part.InstanceId; // the old one is now loose: one item in, one out
            Data.PartsFitted++;
            Stats.Track("part_fit", ("robot", robot.DefId), ("part", part.DefId));
            Save();
            return null;
        }

        /// <summary>Takes a part out to the inventory. The robot cannot fight until that area has a part again.</summary>
        public static string RemovePart(RobotInstance robot, PartSlot slot)
        {
            var check = PartFitting.CanRemove(robot, slot, InRepair(robot));
            if (check != PartFitting.Check.Ok) return UI.L.T("parts.check." + check.ToString().ToLowerInvariant(), "", robot.Def.Name);
            if (FreeSlots < 1) return UI.L.T("inventory.full");
            robot.PartIds[(int)slot] = null;
            Save();
            return null;
        }

        // ---------- Inventory room ----------

        public static int InventoryUsed => InventoryLimit.Used(Data.AddOns, Data.Parts, Data.Robots);
        public static int InventoryCapacity => InventoryLimit.Capacity(Data.InventoryUpgrades);
        public static int FreeSlots => InventoryCapacity - InventoryUsed;

        /// <summary>More room for Special Cash. Null, or the reason it cannot.</summary>
        public static string UpgradeInventory()
        {
            long cost = InventoryLimit.UpgradeCost(Data.InventoryUpgrades);
            if (cost < 0) return UI.L.T("inventory.max_room");
            if (Balance(Currency.SpecialCash) < cost) return UI.L.T("shop.cannot_afford");
            Take(Currency.SpecialCash, cost, "inventory");
            Data.InventoryUpgrades++;
            Stats.Track("inventory_upgrade", ("slots", InventoryCapacity));
            Save();
            return null;
        }

        // ---------- Parts garage ----------

        public static bool Bought(Offer o) => Data.GarageBought.Contains(o.Id);

        /// <summary>Buys a garage offer or the daily deal (once each). Null, or the reason it cannot.</summary>
        public static string BuyOffer(Offer o)
        {
            if (o == null) return UI.L.T("garage_shop.gone");
            if (Bought(o)) return UI.L.T("garage_shop.sold_out");
            bool live = o.Id.StartsWith("deal") ? PartsGarage.DealAt(Now)?.Id == o.Id : PartsGarage.StockAt(Now).Exists(x => x.Id == o.Id);
            if (!live) return UI.L.T("garage_shop.gone");
            if (o.Kind != ItemKind.Robot && FreeSlots < 1) return UI.L.T("inventory.full");
            if (Balance(Currency.Coins) < o.Price) return UI.L.T("shop.cannot_afford");
            Take(Currency.Coins, o.Price, "garage");
            Give(o.Kind, o.DefId, o.Level, o.Wear, o.Colour, false);
            Data.GarageBought.Add(o.Id);
            if (Data.GarageBought.Count > 200) Data.GarageBought.RemoveRange(0, Data.GarageBought.Count - 200);
            Stats.Track("garage_buy", ("item", o.DefId), ("price", o.Price), ("deal", o.Id.StartsWith("deal")));
            Save();
            return null;
        }

        static void Give(ItemKind kind, string defId, int level, float wear, uint colour, bool used)
        {
            if (kind == ItemKind.Part) Data.Parts.Add(NewPart(defId, level, wear, colour, used));
            else if (kind == ItemKind.AddOn) { var a = GiveAddOn(defId); a.Level = level; a.Used = used; }
            else AddRobot(defId, level);
        }

        /// <summary>A robot bought from the garage or the market: a copy of one already owned is a robot of its own.</summary>
        static RobotInstance AddRobot(string defId, int level, float condition = 1f)
        {
            string id = Owns(defId) ? "r_" + defId + "_" + Data.NextItemId++ : "r_" + defId;
            var r = new RobotInstance { InstanceId = id, DefId = defId, Level = level, Condition = condition };
            Data.Robots.Add(r);
            if (!Data.NewRobots.Contains(defId)) Data.NewRobots.Add(defId);
            return r;
        }

        // ---------- Community market (stand-in until the online market, Phase 5) ----------

        public const string Me = "me";

        /// <summary>Other players' listings still for sale.</summary>
        public static List<Listing> MarketListings() => MarketStandIn.Listings(Now).FindAll(l => !Data.MarketBought.Contains(l.Id));

        static string ListedId(string itemId) => Data.MyListings.Find(l => ItemOf(l) == itemId)?.Id;

        static string ItemOf(Listing l) => l.Kind == ItemKind.Part ? l.Part.InstanceId : l.Kind == ItemKind.AddOn ? l.AddOn.InstanceId : l.Robot.InstanceId;

        /// <summary>A listing for an item the player owns, priced at its value, to show before selling (not yet listed).</summary>
        public static Listing Draft(ItemKind kind, string instanceId)
        {
            var l = new Listing { Id = "own" + Data.NextItemId, SellerId = Me, SellerName = Tag, Kind = kind, ListedUnix = Now };
            if (kind == ItemKind.Part) l.Part = Part(instanceId);
            else if (kind == ItemKind.AddOn) l.AddOn = Data.AddOns.Find(a => a.InstanceId == instanceId);
            else
            {
                l.Robot = Data.Robots.Find(r => r.InstanceId == instanceId);
                if (l.Robot != null) foreach (var id in l.Robot.PartIds) { var p = Part(id); if (p != null) l.RobotParts.Add(p); }
            }
            if (l.Part == null && l.AddOn == null && l.Robot == null) return null;
            l.Price = Market.Value(l);
            return l;
        }

        /// <summary>Why an item cannot be sold now, or null.</summary>
        public static string SellProblem(Listing l)
        {
            if (Data.MyListings.Count >= Market.MaxListings) return UI.L.T("market.check.toomanylistings", Market.MaxListings);
            if (l.Kind == ItemKind.Part && PartFitting.FittedTo(l.Part.InstanceId, Data.Robots) != null) return UI.L.T("market.check.fitted");
            if (l.Kind == ItemKind.AddOn && Data.Robots.Exists(r => Array.IndexOf(r.AddOnIds, l.AddOn.InstanceId) >= 0)) return UI.L.T("market.check.fitted");
            if (l.Kind == ItemKind.AddOn && l.AddOn.Locked) return UI.L.T("market.check.locked");
            if (l.Kind == ItemKind.Robot)
            {
                if (l.Robot.IsStarter) return UI.L.T("market.check.starter");
                if (l.Robot.InstanceId == SelectedRobot.InstanceId) return UI.L.T("market.check.selected");
                if (InRepair(l.Robot)) return UI.L.T("market.check.inrepair");
                if (Data.Robots.Count <= 1) return UI.L.T("market.check.lastrobot");
                if (FittedTo(l.Robot).Count > FreeSlots) return UI.L.T("inventory.full");
            }
            return null;
        }

        /// <summary>Puts an item on the market at a price. It leaves the inventory until it sells or is taken back.</summary>
        public static string Sell(Listing l, long price)
        {
            string problem = SellProblem(l);
            if (problem != null) return problem;
            if (Market.PriceCheck(l, price) != Market.Check.Ok)
                return UI.L.T("market.check.badprice", Market.MinPrice(Market.Value(l)).ToString("N0"), Market.MaxPrice(Market.Value(l)).ToString("N0"));
            l.Id = "own" + Data.NextItemId++;
            l.Price = price;
            l.ListedUnix = Now;
            if (l.Kind == ItemKind.Part) Data.Parts.Remove(l.Part);
            else if (l.Kind == ItemKind.AddOn) Data.AddOns.Remove(l.AddOn);
            else
            {
                l.Robot.AddOnIds = new string[RobotDef.AddOnSlots]; // add-ons stay with the seller
                foreach (var p in l.RobotParts) Data.Parts.Remove(p);
                Data.Robots.Remove(l.Robot);
            }
            Data.MyListings.Add(l);
            Stats.Track("market_list", ("kind", l.Kind), ("price", price), ("value", Market.Value(l)));
            Save();
            return null;
        }

        /// <summary>Takes a listing back into the inventory (always: an item is never lost to a full inventory).</summary>
        public static void CancelListing(Listing l)
        {
            if (!Data.MyListings.Remove(l)) return;
            ReturnItem(l);
            Save();
        }

        static void ReturnItem(Listing l)
        {
            if (l.Kind == ItemKind.Part) Data.Parts.Add(l.Part);
            else if (l.Kind == ItemKind.AddOn) Data.AddOns.Add(l.AddOn);
            else { Data.Parts.AddRange(l.RobotParts); Data.Robots.Add(l.Robot); }
        }

        /// <summary>Buys another player's listing. Null, or the reason it cannot.</summary>
        public static string BuyListing(Listing l)
        {
            if (Data.MarketBought.Contains(l.Id) || !MarketStandIn.Listings(Now).Exists(x => x.Id == l.Id)) return UI.L.T("market.check.gone");
            var check = Market.CanBuy(l, Me, Balance(Currency.Coins), FreeSlots);
            if (check != Market.Check.Ok) return check == Market.Check.NoRoom ? UI.L.T("inventory.full") : UI.L.T("market.check." + check.ToString().ToLowerInvariant());
            Take(Currency.Coins, l.Price, "market");
            if (l.Kind == ItemKind.Part) { var p = l.Part; Data.Parts.Add(NewPart(p.DefId, p.Level, p.Wear, p.Colour, p.Used)); }
            else if (l.Kind == ItemKind.AddOn) { var a = GiveAddOn(l.AddOn.DefId); a.Level = l.AddOn.Level; a.Used = l.AddOn.Used; }
            else
            {
                var r = AddRobot(l.Robot.DefId, l.Robot.Level, l.Robot.Condition);
                r.Used = l.Robot.Used;
                for (int i = 0; i < PartDef.Count; i++)
                {
                    var src = l.RobotPart(l.Robot.PartIds[i]);
                    if (src == null) continue;
                    var p = NewPart(src.DefId, src.Level, src.Wear, src.Colour, src.Used);
                    Data.Parts.Add(p);
                    r.PartIds[i] = p.InstanceId;
                }
            }
            Data.MarketBought.Add(l.Id);
            if (Data.MarketBought.Count > 500) Data.MarketBought.RemoveRange(0, Data.MarketBought.Count - 500);
            Stats.Track("market_buy", ("kind", l.Kind), ("price", l.Price), ("used", !Market.IsNew(l)));
            Save();
            return null;
        }

        /// <summary>
        /// Pays for the player's listings that have sold (less the market's share) and returns the ones that ran out.
        /// Returns a line for each, to show the player.
        /// </summary>
        public static List<string> CollectSales()
        {
            var news = new List<string>();
            foreach (var l in Data.MyListings.ToArray())
            {
                if (MarketStandIn.SoldBy(l, Now, out _))
                {
                    long pay = Market.Payout(l.Price);
                    Add(Currency.Coins, pay, "market");
                    Data.MarketSales++;
                    Data.MyListings.Remove(l);
                    news.Add(UI.L.T("market.sold", ListingName(l), pay.ToString("N0")));
                    Stats.Track("market_sold", ("kind", l.Kind), ("price", l.Price));
                }
                else if (Market.Expired(l, Now))
                {
                    Data.MyListings.Remove(l);
                    ReturnItem(l);
                    news.Add(UI.L.T("market.expired", ListingName(l)));
                }
            }
            if (news.Count > 0) Save();
            return news;
        }

        public static string ListingName(Listing l) => l.Kind == ItemKind.Part ? l.Part.Def.Name : l.Kind == ItemKind.AddOn ? l.AddOn.Def.Name : l.Robot.Def.Name;

        // ---------- Daily rewards ----------

        public static bool ClaimLogin(out Reward reward)
        {
            bool ok = DailyRewards.Claim(Data.Login, Now, out reward);
            if (ok) Grant(reward.Currency, reward.Amount, "login");
            return ok;
        }

        public static bool FreeSpin(out int segment)
        {
            bool ok = DailyRewards.FreeSpin(Data.Login, Now, (uint)UnityEngine.Random.Range(1, int.MaxValue), out segment);
            if (ok) { var r = DailyRewards.Spin[segment].reward; Grant(r.Currency, r.Amount, "spin"); }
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
            if (Balance(price) < cost) return false;
            Take(price, cost, "shop"); // saved together with what it buys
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
            foreach (var c in cost) Take(c.Key, c.Value, "fuse");
            Data.AddOns.Remove(a);
            Data.AddOns.Remove(b);
            Data.Fusions++;
            Stats.Track("fuse", ("item", Fusion.ResultId(a.DefId)));
            return GiveAddOn(Fusion.ResultId(a.DefId));
        }

        /// <summary>Why a robot cannot be upgraded now, or null when it can.</summary>
        public static string UpgradeProblem(RobotInstance robot)
        {
            var def = robot.Def;
            if (robot.Level >= Upgrades.MaxLevel(def.Tier)) return UI.L.T("garage.upgrade.max");
            long coins = Upgrades.CoinCost(def.Tier, robot.Level);
            var mats = Upgrades.MaterialCost(def.Tier, robot.Level);
            if (Balance(Currency.Coins) < coins) return UI.L.T("garage.upgrade.need_coins");
            foreach (var m in mats)
                if (Balance(m.Key) < m.Value) return UI.L.T("garage.upgrade.need_materials");
            return null;
        }

        /// <summary>Upgrades a robot one level with coins and materials. Returns null on success, otherwise the reason.</summary>
        public static string UpgradeRobot(RobotInstance robot)
        {
            string problem = UpgradeProblem(robot);
            if (problem != null) return problem;
            var def = robot.Def;
            Take(Currency.Coins, Upgrades.CoinCost(def.Tier, robot.Level), "upgrade");
            foreach (var m in Upgrades.MaterialCost(def.Tier, robot.Level)) Take(m.Key, m.Value, "upgrade");
            robot.Level++;
            Stats.Track("upgrade", ("robot", robot.DefId), ("level", robot.Level));
            Save();
            return null;
        }
    }
}
