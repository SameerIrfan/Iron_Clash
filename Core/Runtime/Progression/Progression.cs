using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>Paint and decals. Cosmetic only, never changes stats (GDD 12).</summary>
    [Serializable]
    public sealed class Customisation
    {
        public uint PrimaryColor = 0xD9A21BFF;   // RGBA
        public uint SecondaryColor = 0x2B2F36FF;
        public uint AccentColor = 0xE8E8E8FF;
        public string PatternId = "none";
        public string FinishId = "satin";
        public string[] DecalIds = new string[3];
        public string NumberPlate = "";
        /// <summary>What the robot does when it wins (<see cref="Cosmetics.Poses"/>).</summary>
        public string PoseId = "salute";
        /// <summary>Flair (<see cref="Flair"/>): the underglow, the trail and the flag, "none" for none.</summary>
        public string GlowId = Flair.None, TrailId = Flair.None, FlagId = Flair.None;
        /// <summary>The horn (<see cref="Flair.Horns"/>); a save from before horns (17 Dec 2026) gets the klaxon.</summary>
        public string HornId = Flair.DefaultHorn;
        /// <summary>The robot's mastery rank (0..10), filled in for a fight so its badge shows (<see cref="Cosmetics.ForFight"/>);
        /// never saved with the paint, which belongs to the robot, while the rank is the player's record.</summary>
        [NonSerialized] public int MasteryRank;

        public Customisation Clone() => new Customisation
        {
            PrimaryColor = PrimaryColor, SecondaryColor = SecondaryColor, AccentColor = AccentColor,
            PatternId = PatternId, FinishId = FinishId, DecalIds = (string[])DecalIds.Clone(), NumberPlate = NumberPlate, PoseId = PoseId,
            GlowId = GlowId, TrailId = TrailId, FlagId = FlagId, HornId = HornId, MasteryRank = MasteryRank
        };
    }

    /// <summary>An owned add-on (weapon or shield) in the player's inventory.</summary>
    [Serializable]
    public sealed class AddOnInstance
    {
        public string InstanceId;
        public string DefId;
        public int Level;
        public bool Locked;
        /// <summary>Has been fitted to a robot that fought: sold on the market as used.</summary>
        public bool Used;
        public AddOnDef Def => GameData.AddOnById(DefId);
    }

    [Serializable]
    public sealed class RobotInstance
    {
        public string InstanceId;
        public string DefId;
        public int Level;
        /// <summary>Remaining condition, 0..1 of max health. Persists between matches (GDD 3.3).</summary>
        public float Condition = 1f;
        /// <summary>Fitted add-on ids (weapons or shields), up to RobotDef.AddOnSlots. The base weapon is part of the robot.</summary>
        public string[] AddOnIds = new string[RobotDef.AddOnSlots];
        /// <summary>The parts in its four areas (PartSlot order): instance ids of the player's parts. Empty: the area has no part, and the robot cannot fight.</summary>
        public string[] PartIds = new string[PartDef.Count];
        /// <summary>Has fought: sold on the market as used.</summary>
        public bool Used;
        public bool IsStarter;
        public bool Locked;
        public Customisation Paint = new Customisation();
        /// <summary>Three saved sets of add-ons (see Loadouts); AddOnIds is always the active one.</summary>
        public List<SavedLoadout> Loadouts = new List<SavedLoadout>();
        public int ActiveLoadout;
        public RobotDef Def => GameData.Robot(DefId);
    }

    public enum ConditionState { Operational, Damaged, HeavilyDamaged, Critical }

    public static class Upgrades
    {
        static readonly int[] MaxLevels = { 5, 8, 12, 16, 20, 25 };
        internal static readonly long[] BaseCost = { 400, 700, 1200, 2000, 3500, 6000 };

        /// <summary>
        /// Each level costs 25% more than the one before. With the base costs above, an engaged player maxes a Common
        /// robot in about 5 days, an Uncommon in about 3 weeks and a Rare in about 3 months (Phase 1 economy model).
        /// </summary>
        public static float CostGrowth { get; internal set; } = 1.25f;

        /// <summary>Maximum upgrade level for an item of this tier (GDD 6.3). Starting values.</summary>
        public static int MaxLevel(Tier tier) => MaxLevels[(int)tier];

        /// <summary>Coin cost to go from <paramref name="currentLevel"/> to the next level.</summary>
        public static long CoinCost(Tier tier, int currentLevel) =>
            (long)MathF.Round(BaseCost[(int)tier] * MathF.Pow(CostGrowth, currentLevel));

        /// <summary>Material cost for the next level. Upper half of the track also needs gear components.</summary>
        public static IReadOnlyDictionary<Currency, long> MaterialCost(Tier tier, int currentLevel)
        {
            var cost = new Dictionary<Currency, long> { [Currency.MetalScraps] = 2 + currentLevel * 2 };
            if (currentLevel >= MaxLevel(tier) / 2) cost[Currency.GearComponents] = 1 + currentLevel / 4;
            return cost;
        }

        public static RobotStats EffectiveStats(RobotDef def, int level)
        {
            var s = def.Stats;
            return new RobotStats
            {
                Health = s.Health * (1f + 0.04f * level),
                Speed = s.Speed * (1f + 0.015f * level),
                Acceleration = s.Acceleration * (1f + 0.02f * level),
                Strength = s.Strength * (1f + 0.04f * level),
                Armour = s.Armour * (1f + 0.04f * level),
                Energy = s.Energy * (1f + 0.03f * level),
                Stability = s.Stability * (1f + 0.03f * level),
                WeaponCapacity = s.WeaponCapacity
            };
        }

        /// <summary>Weapon damage multiplier from upgrade level.</summary>
        public static float WeaponDamageMultiplier(int level) => 1f + 0.05f * level;
    }

    /// <summary>
    /// How much of a match's damage stays on the robot afterwards (GDD 3.3, MVP-Specs section 6).
    /// Decided by the owner on 26 Nov 2026: half of the fight's damage persists.
    /// </summary>
    public static class Persistence
    {
        public static float Share { get; internal set; } = 0.5f;

        /// <summary>Condition after a match that started at <paramref name="before"/> and ended at <paramref name="healthFractionAfter"/> of max health.</summary>
        public static float AfterMatch(float before, float healthFractionAfter)
        {
            float lost = MathF.Max(0f, before - MathF.Max(0f, healthFractionAfter));
            return Math.Clamp(before - lost * Share, 0f, 1f);
        }
    }

    /// <summary>
    /// Fusion (GDD 11, MVP-Specs section 9): two identical add-ons plus coins and weapon cores make one of the next tier.
    /// Deterministic. Fitted or locked items cannot be consumed, and the confirm screen shows exactly what goes in and out.
    /// </summary>
    public static class Fusion
    {
        internal static readonly long[] Coins = { 300, 900, 2500, 6000, 15000 };

        /// <summary>Cost to fuse two items of this tier into one of the next.</summary>
        public static IReadOnlyDictionary<Currency, long> Cost(Tier from) => new Dictionary<Currency, long>
        {
            [Currency.Coins] = Coins[Math.Min((int)from, Coins.Length - 1)],
            [Currency.WeaponCores] = (int)from + 1,
        };

        /// <summary>The id of what two copies of <paramref name="defId"/> fuse into (same item, next tier).</summary>
        public static string ResultId(string defId)
        {
            int sep = defId.LastIndexOf("_t", StringComparison.Ordinal);
            int tier = int.Parse(defId.Substring(sep + 2));
            return defId.Substring(0, sep) + "_t" + (tier + 1);
        }

        public enum Check { Ok, NotIdentical, SameItem, MaxTier, Fitted, Locked }

        /// <summary>Whether two owned add-ons can be fused (fitted means fitted to any robot).</summary>
        public static Check CanFuse(AddOnInstance a, AddOnInstance b, IEnumerable<RobotInstance> robots)
        {
            if (a == null || b == null || a.InstanceId == b.InstanceId) return Check.SameItem;
            if (a.DefId != b.DefId) return Check.NotIdentical;
            if (a.Def.Tier >= Tier.Mythic) return Check.MaxTier;
            if (a.Locked || b.Locked) return Check.Locked;
            foreach (var r in robots)
                if (r.AddOnIds != null)
                    foreach (var id in r.AddOnIds)
                        if (id == a.InstanceId || id == b.InstanceId) return Check.Fitted;
            return Check.Ok;
        }
    }

    public static class Condition
    {
        public static ConditionState StateOf(float condition)
        {
            if (condition >= 0.75f) return ConditionState.Operational;
            if (condition >= 0.50f) return ConditionState.Damaged;
            if (condition >= 0.25f) return ConditionState.HeavilyDamaged;
            return ConditionState.Critical;
        }

        /// <summary>Critical robots cannot enter competitive matches until repaired (GDD 7.1).</summary>
        public static bool CanEnterCompetitive(RobotInstance robot) =>
            StateOf(robot.Condition) != ConditionState.Critical;
    }

    /// <summary>
    /// Repair cost and duration (GDD 7.2, 7.3). All times are seconds; all clocks are trusted server
    /// time in Unix seconds, never the phone's clock (GDD 19).
    /// </summary>
    public static class Repair
    {
        // Phase 1 economy model: repairs should take roughly half of a player's income
        // (Docs/economy/IronClash-Economy-Model.xlsx). Rescaled after robot health was raised 2.5x.
        internal static readonly float[] CoinsPerHp = { 0.07f, 0.1f, 0.14f, 0.2f, 0.28f, 0.4f };

        /// <summary>The starter robot always repairs free and fast so nobody is locked out (GDD principle 5).</summary>
        public static int StarterMaxSeconds { get; internal set; } = 120; // owner's choice (26 Nov 2026): keep the GDD's 2 minutes

        public static long CoinCost(RobotInstance robot)
        {
            if (robot.IsStarter) return 0;
            var stats = Upgrades.EffectiveStats(robot.Def, robot.Level);
            float missingHp = (1f - robot.Condition) * stats.Health;
            int fitted = 0;
            foreach (var id in robot.AddOnIds) if (!string.IsNullOrEmpty(id)) fitted++; // a loaded save has empty ids, not null
            float equipment = 1.05f + 0.05f * fitted; // base weapon plus each add-on
            return (long)MathF.Ceiling(missingHp * CoinsPerHp[(int)robot.Def.Tier] * equipment);
        }

        /// <summary>
        /// Duration from damage taken. Bands follow the GDD table: minor 1-3 min, moderate 5-10,
        /// severe 15-30, critical 30-60, interpolated inside each band.
        /// </summary>
        public static int DurationSeconds(RobotInstance robot)
        {
            float missing = 1f - robot.Condition;
            if (missing <= 0.001f) return 0;
            int seconds;
            if (missing < 0.25f) seconds = Band(missing, 0f, 0.25f, 60, 180);
            else if (missing < 0.50f) seconds = Band(missing, 0.25f, 0.50f, 300, 600);
            else if (missing < 0.75f) seconds = Band(missing, 0.50f, 0.75f, 900, 1800);
            else seconds = Band(missing, 0.75f, 1.0f, 1800, 3600);
            return robot.IsStarter ? Math.Min(seconds, StarterMaxSeconds) : seconds;
        }

        static int Band(float v, float lo, float hi, int sLo, int sHi) =>
            (int)MathF.Round(sLo + (sHi - sLo) * ((v - lo) / (hi - lo)));

        /// <summary>Special Cash to finish a repair now: 1 per started 5 minutes remaining.</summary>
        public static long SpeedUpCashCost(int remainingSeconds) =>
            remainingSeconds <= 0 ? 0 : (long)MathF.Ceiling(remainingSeconds / 300f);

        /// <summary>A rewarded ad removes 15 minutes, or a third of the time, whichever is more.</summary>
        public static int AdSpeedUpSeconds(int totalSeconds) => Math.Max(900, totalSeconds / 3);
    }

    [Serializable]
    public sealed class RepairJob
    {
        public string RobotInstanceId;
        public bool IsStarter;
        public long StartUnix;
        public int DurationSeconds;
        public int SkippedSeconds;
        /// <summary>The areas being repaired (<see cref="AreaRepair.Mask"/>). 0 in saves from before 3 Dec 2026: the body only.</summary>
        public int Areas;

        public long EndUnix => StartUnix + DurationSeconds - SkippedSeconds;
        public int RemainingSeconds(long nowUnix) => (int)Math.Max(0, EndUnix - nowUnix);
        public bool IsComplete(long nowUnix) => nowUnix >= EndUnix;
        public float Progress(long nowUnix) =>
            DurationSeconds <= 0 ? 1f : Math.Clamp((float)(nowUnix - StartUnix + SkippedSeconds) / DurationSeconds, 0f, 1f);
    }

    public enum WorkshopResult { Ok, NoFreeSlot, NothingToRepair, AlreadyRepairing, NotEnoughCoins, NotFound, NotComplete, MissingPart }

    /// <summary>Repair workshop rules (GDD 7.4). Runs on the server; the client only displays it.</summary>
    public sealed class Workshop
    {
        public int Slots = 1;
        public readonly List<RepairJob> Jobs = new List<RepairJob>();

        public bool IsRepairing(string robotInstanceId) => Jobs.Exists(j => j.RobotInstanceId == robotInstanceId);

        public WorkshopResult StartRepair(RobotInstance robot, Wallet wallet, long nowUnix, string transactionId)
        {
            if (robot.Condition >= 0.999f) return WorkshopResult.NothingToRepair;
            if (IsRepairing(robot.InstanceId)) return WorkshopResult.AlreadyRepairing;
            if (!robot.IsStarter && CountNonStarterJobs() >= Slots) return WorkshopResult.NoFreeSlot;

            long cost = Repair.CoinCost(robot);
            if (cost > 0)
            {
                var tx = Transaction.Spend(transactionId, Currency.Coins, cost, "repair:" + robot.InstanceId);
                if (wallet.Apply(tx) != TransactionResult.Applied) return WorkshopResult.NotEnoughCoins;
            }
            Jobs.Add(new RepairJob
            {
                RobotInstanceId = robot.InstanceId, IsStarter = robot.IsStarter,
                StartUnix = nowUnix, DurationSeconds = Repair.DurationSeconds(robot), Areas = AreaRepair.Bit(RepairArea.Body),
            });
            return WorkshopResult.Ok;
        }

        /// <summary>
        /// Repairs chosen areas of a robot: the body (its condition) and any of its four parts' wear. Each area has its own
        /// price and time (<see cref="AreaRepair"/>); the robot is in the bay for all of them together.
        /// </summary>
        public WorkshopResult StartRepair(RobotInstance robot, int areas, Func<string, PartInstance> part, Wallet wallet, long nowUnix, string transactionId)
        {
            if (IsRepairing(robot.InstanceId)) return WorkshopResult.AlreadyRepairing;
            areas &= AreaRepair.Needed(robot, part);
            if (areas == 0) return WorkshopResult.NothingToRepair;
            if (!robot.IsStarter && CountNonStarterJobs() >= Slots) return WorkshopResult.NoFreeSlot;
            long cost = AreaRepair.Cost(robot, areas, part);
            if (cost > 0)
            {
                var tx = Transaction.Spend(transactionId, Currency.Coins, cost, "repair:" + robot.InstanceId);
                if (wallet.Apply(tx) != TransactionResult.Applied) return WorkshopResult.NotEnoughCoins;
            }
            Jobs.Add(new RepairJob
            {
                RobotInstanceId = robot.InstanceId, IsStarter = robot.IsStarter,
                StartUnix = nowUnix, DurationSeconds = AreaRepair.Seconds(robot, areas, part), Areas = areas,
            });
            return WorkshopResult.Ok;
        }

        /// <summary>Completes finished jobs and restores robots to full condition.</summary>
        public int CollectFinished(IEnumerable<RobotInstance> robots, long nowUnix, Func<string, PartInstance> part = null)
        {
            int done = 0;
            foreach (var robot in robots)
            {
                var job = Jobs.Find(j => j.RobotInstanceId == robot.InstanceId);
                if (job != null && job.IsComplete(nowUnix))
                {
                    int areas = job.Areas == 0 ? AreaRepair.Bit(RepairArea.Body) : job.Areas;
                    if ((areas & AreaRepair.Bit(RepairArea.Body)) != 0) robot.Condition = 1f;
                    for (int i = 0; i < PartDef.Count && part != null; i++)
                    {
                        var p = robot.PartIds == null ? null : part(robot.PartIds[i]);
                        if (p != null && (areas & AreaRepair.Bit(AreaRepair.Of((PartSlot)i))) != 0) p.Wear = 0f;
                    }
                    Jobs.Remove(job);
                    done++;
                }
            }
            return done;
        }

        public WorkshopResult Skip(string robotInstanceId, int seconds)
        {
            var job = Jobs.Find(j => j.RobotInstanceId == robotInstanceId);
            if (job == null) return WorkshopResult.NotFound;
            job.SkippedSeconds = Math.Min(job.DurationSeconds, job.SkippedSeconds + seconds);
            return WorkshopResult.Ok;
        }

        int CountNonStarterJobs()
        {
            // Starter robot repairs use a free bay and never block the paid slot.
            int n = 0;
            foreach (var j in Jobs) if (!j.IsStarter) n++;
            return n;
        }
    }
}
