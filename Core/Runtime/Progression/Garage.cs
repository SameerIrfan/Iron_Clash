using System;
using System.Collections.Generic;
using IronClash.Core.Data;

namespace IronClash.Core.Progression
{
    /// <summary>An owned part: fitted to one of the player's robots, or loose in the inventory.</summary>
    [Serializable]
    public sealed class PartInstance
    {
        public string InstanceId;
        public string DefId;
        public int Level;
        /// <summary>0 new, 1 wrecked. Travels with the part: a worn part sold or swapped is still worn.</summary>
        public float Wear;
        /// <summary>Its paint (RGBA): the colour it was sprayed on the robot it came from.</summary>
        public uint Colour = 0x8A9099FF;
        /// <summary>Has been in a fight: sold on the market as used even after a repair.</summary>
        public bool Used;
        public bool Locked;
        public PartDef Def => PartCatalogue.ById(DefId);
    }

    /// <summary>The areas the workshop repairs separately: the body (the robot's condition) and its four parts.</summary>
    public enum RepairArea { Body = 0, Weapon = 1, Drive = 2, Power = 3, Armour = 4 }

    /// <summary>
    /// What repairing each area costs and how long it takes. The weapon mechanism is the dearest and slowest (precision
    /// work), the armour the cheapest and quickest (bolt on new plates). The starter robot is repaired free and fast in
    /// every area, so nobody is ever locked out (GDD principle 5).
    /// </summary>
    public static class AreaRepair
    {
        public const int AreaCount = 5;
        public static int Bit(RepairArea a) => 1 << (int)a;
        public static int All => (1 << AreaCount) - 1;
        public static RepairArea Of(PartSlot slot) => (RepairArea)((int)slot + 1);

        /// <summary>Coins per point of wear, by robot tier, before the area's share (Common robot, Common part).</summary>
        internal static readonly float[] CoinsPerWear = { 260f, 380f, 520f, 740f, 1040f, 1480f };
        /// <summary>Price share and full-wear minutes per area (weapon, drive, power, armour).</summary>
        internal static readonly float[] Share = { 1.4f, 1.0f, 1.2f, 0.7f };
        internal static readonly float[] Minutes = { 30f, 15f, 20f, 8f };

        public static PartInstance PartIn(RobotInstance robot, PartSlot slot, Func<string, PartInstance> part) =>
            robot.PartIds == null || part == null ? null : part(robot.PartIds[(int)slot]);

        /// <summary>The areas that need work.</summary>
        public static int Needed(RobotInstance robot, Func<string, PartInstance> part)
        {
            int m = robot.Condition < 0.999f ? Bit(RepairArea.Body) : 0;
            for (int i = 0; i < PartDef.Count; i++)
            {
                var p = PartIn(robot, (PartSlot)i, part);
                if (p != null && p.Wear > 0.005f) m |= Bit(Of((PartSlot)i));
            }
            return m;
        }

        public static long AreaCost(RobotInstance robot, RepairArea area, Func<string, PartInstance> part)
        {
            if (robot.IsStarter) return 0;
            if (area == RepairArea.Body) return Repair.CoinCost(robot);
            var p = PartIn(robot, (PartSlot)((int)area - 1), part);
            if (p == null || p.Wear <= 0.005f) return 0;
            float tier = 1f + 0.25f * (int)p.Def.Tier;
            return (long)MathF.Ceiling(p.Wear * CoinsPerWear[(int)robot.Def.Tier] * Share[(int)area - 1] * tier);
        }

        public static int AreaSeconds(RobotInstance robot, RepairArea area, Func<string, PartInstance> part)
        {
            if (area == RepairArea.Body) return Repair.DurationSeconds(robot);
            var p = PartIn(robot, (PartSlot)((int)area - 1), part);
            if (p == null || p.Wear <= 0.005f) return 0;
            int seconds = Math.Max(30, (int)MathF.Round(p.Wear * Minutes[(int)area - 1] * 60f));
            return robot.IsStarter ? Math.Min(seconds, Repair.StarterMaxSeconds) : seconds;
        }

        public static long Cost(RobotInstance robot, int areas, Func<string, PartInstance> part)
        {
            long sum = 0;
            for (int a = 0; a < AreaCount; a++)
                if ((areas & (1 << a)) != 0) sum += AreaCost(robot, (RepairArea)a, part);
            return sum;
        }

        /// <summary>Areas are worked one after another. The starter robot's whole job stays within its short limit.</summary>
        public static int Seconds(RobotInstance robot, int areas, Func<string, PartInstance> part)
        {
            int sum = 0;
            for (int a = 0; a < AreaCount; a++)
                if ((areas & (1 << a)) != 0) sum += AreaSeconds(robot, (RepairArea)a, part);
            return robot.IsStarter ? Math.Min(sum, Repair.StarterMaxSeconds) : sum;
        }
    }

    /// <summary>Taking parts out of robots and putting them in. Runs on the server; the phone only asks.</summary>
    public static class PartFitting
    {
        public enum Check { Ok, DoesNotFit, WrongArea, InRepair, Listed, Locked, Fitted, Empty, NotFound }

        /// <summary>Whether a loose part can go into a robot's area (the part already there comes out to the inventory).</summary>
        public static Check CanInstall(RobotInstance robot, PartInstance part, bool inRepair, IEnumerable<RobotInstance> robots)
        {
            if (robot == null || part == null) return Check.NotFound;
            if (inRepair) return Check.InRepair;
            if (FittedTo(part.InstanceId, robots) != null) return Check.Fitted;
            if (!part.Def.Fits(robot.Def)) return Check.DoesNotFit;
            return Check.Ok;
        }

        public static Check CanRemove(RobotInstance robot, PartSlot slot, bool inRepair)
        {
            if (robot == null) return Check.NotFound;
            if (inRepair) return Check.InRepair;
            if (robot.PartIds == null || string.IsNullOrEmpty(robot.PartIds[(int)slot])) return Check.Empty;
            return Check.Ok;
        }

        /// <summary>The robot a part is fitted to, or null when it is loose.</summary>
        public static RobotInstance FittedTo(string partId, IEnumerable<RobotInstance> robots)
        {
            if (string.IsNullOrEmpty(partId)) return null;
            foreach (var r in robots)
                if (r.PartIds != null)
                    foreach (var id in r.PartIds)
                        if (id == partId) return r;
            return null;
        }

        /// <summary>Whether every area has a part: a robot with an empty area cannot fight.</summary>
        public static bool Complete(RobotInstance robot)
        {
            if (robot.PartIds == null || robot.PartIds.Length != PartDef.Count) return false;
            foreach (var id in robot.PartIds) if (string.IsNullOrEmpty(id)) return false;
            return true;
        }

        /// <summary>The parts as a match wants them (PartSlot order).</summary>
        public static PartFit[] Fits(RobotInstance robot, Func<string, PartInstance> part)
        {
            var fits = new PartFit[PartDef.Count];
            for (int i = 0; i < PartDef.Count; i++)
            {
                var p = AreaRepair.PartIn(robot, (PartSlot)i, part);
                fits[i] = p != null ? new PartFit(p.Def, p.Level, p.Wear) : new PartFit(PartCatalogue.Stock(robot.Def, (PartSlot)i), 0, 0f);
            }
            return fits;
        }

        /// <summary>
        /// Wear after a match: like damage, half of what the fight added stays on the part (Persistence.Share).
        /// <paramref name="after"/> is the robot's wear when the match ended.
        /// </summary>
        public static float WearAfterMatch(float before, float after) =>
            Math.Clamp(before + Math.Max(0f, after - before) * Persistence.Share, 0f, 1f);
    }

    /// <summary>
    /// How many items the inventory holds: loose parts and add-ons not fitted to a robot (robots have their own bays).
    /// More room is bought with Special Cash, earned by levelling up, hard achievements or the Special Cash packs.
    /// </summary>
    public static class InventoryLimit
    {
        public static int BaseSlots { get; internal set; } = 30;
        public const int SlotsPerUpgrade = 5;
        public const int MaxUpgrades = 14;
        internal static long FirstUpgradeCash = 10, UpgradeCashStep = 5;

        public static int Capacity(int upgrades) => BaseSlots + SlotsPerUpgrade * Math.Clamp(upgrades, 0, MaxUpgrades);

        /// <summary>Special Cash for the next upgrade, or -1 at the top.</summary>
        public static long UpgradeCost(int upgrades) => upgrades >= MaxUpgrades ? -1 : FirstUpgradeCash + UpgradeCashStep * upgrades;

        /// <summary>Items taking room: add-ons not fitted to any robot, and loose parts.</summary>
        public static int Used(IEnumerable<AddOnInstance> addOns, IEnumerable<PartInstance> parts, IEnumerable<RobotInstance> robots)
        {
            var fitted = new HashSet<string>();
            foreach (var r in robots)
            {
                if (r.AddOnIds != null) foreach (var id in r.AddOnIds) if (!string.IsNullOrEmpty(id)) fitted.Add(id);
                if (r.PartIds != null) foreach (var id in r.PartIds) if (!string.IsNullOrEmpty(id)) fitted.Add(id);
            }
            int n = 0;
            foreach (var a in addOns) if (!fitted.Contains(a.InstanceId)) n++;
            foreach (var p in parts) if (!fitted.Contains(p.InstanceId)) n++;
            return n;
        }
    }
}
