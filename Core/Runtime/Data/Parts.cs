using System;
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    /// <summary>
    /// The four areas of a robot that wear, malfunction and are repaired, bought and swapped separately. Hits on the front
    /// wear the weapon mechanism, hits on the sides the drive, hits on the rear the power pack; the armour takes a share
    /// of every hit.
    /// </summary>
    public enum PartSlot { Weapon = 0, Drive = 1, Power = 2, Armour = 3 }

    /// <summary>
    /// A part that can be fitted in one of a robot's four areas. Parts never change the robot's model (the owner's art):
    /// they change its numbers, and they carry their own wear, level and paint from robot to robot.
    /// </summary>
    [Serializable]
    public sealed class PartDef
    {
        public string Id;
        public string Family;
        public string Name;
        public PartSlot Slot;
        public Tier Tier;
        /// <summary>What it changes, as shares (0.06 = +6%): drive speed and acceleration, energy pool and regeneration,
        /// armour and health, base weapon damage and cooldown (negative is faster).</summary>
        public float Speed, Acceleration, Energy, Regen, Armour, Health, Damage, Cooldown;
        /// <summary>How fast it wears from hits (1 standard, 0.8 tougher).</summary>
        public float WearRate = 1f;
        /// <summary>Which robots it fits, in words for the shop ("Wheeled light robots").</summary>
        public string FitsText;
        [NonSerialized] internal Func<RobotDef, bool> FitsRule;

        public const int Count = 4;

        public bool Fits(RobotDef robot) => robot != null && (FitsRule == null || FitsRule(robot));

        /// <summary>Every robot it fits.</summary>
        public List<RobotDef> Compatible()
        {
            var list = new List<RobotDef>();
            foreach (var r in GameData.Robots) if (Fits(r)) list.Add(r);
            return list;
        }

        /// <summary>The stock part every robot comes with in this area: tier 0 of the family that fits it, no bonuses.</summary>
        public bool IsStock => Tier == Tier.Common;
    }

    /// <summary>The parts catalogue. Common is the stock part; better tiers add a little and wear slower.</summary>
    public static class PartCatalogue
    {
        static bool Light(RobotDef r) => r.Stats.WeaponCapacity <= WeaponClass.Medium;
        static bool Heavy(RobotDef r) => r.Stats.WeaponCapacity == WeaponClass.Heavy;

        sealed class Family
        {
            public string Id, Name, Fits;
            public PartSlot Slot;
            public Func<RobotDef, bool> Rule;
            /// <summary>Bonus at tier 1; each tier above adds as much again.</summary>
            public float Speed, Acceleration, Energy, Regen, Armour, Health, Damage, Cooldown;
            public Tier From = Tier.Common, To = Tier.Epic;
        }

        static readonly Family[] Families =
        {
            // Drive: hub motors on standard wheels, torque drives on heavy tyres. The gearbox is a faster, flimsier swap.
            // (Torque Drive was Track Drive until the heavy robots got wheels on 17 Dec 2026: same id, so parts already
            // owned and fitted stay where they are.)
            new Family { Id = "hub_motors", Name = "Hub Motors", Slot = PartSlot.Drive, Fits = "Light robots on standard wheels", Rule = r => r.Drive == DriveType.Wheels && Light(r), Speed = 0.025f, Acceleration = 0.03f },
            new Family { Id = "heavy_hubs", Name = "Heavy Hub Motors", Slot = PartSlot.Drive, Fits = "Heavy robots on standard wheels", Rule = r => r.Drive == DriveType.Wheels && Heavy(r), Speed = 0.02f, Acceleration = 0.035f },
            new Family { Id = "track_drive", Name = "Torque Drive", Slot = PartSlot.Drive, Fits = "Robots on heavy tyres", Rule = r => r.Drive == DriveType.HeavyWheels, Speed = 0.02f, Acceleration = 0.04f },
            new Family { Id = "sprint_gearbox", Name = "Sprint Gearbox", Slot = PartSlot.Drive, Fits = "Any robot on standard wheels", Rule = r => r.Drive == DriveType.Wheels, Speed = 0.045f, Acceleration = -0.01f, From = Tier.Uncommon },
            // Power
            new Family { Id = "cell_pack", Name = "Compact Cell Pack", Slot = PartSlot.Power, Fits = "Light robots", Rule = Light, Energy = 0.05f, Regen = 0.05f },
            new Family { Id = "cell_bank", Name = "Power Cell Bank", Slot = PartSlot.Power, Fits = "Heavy robots", Rule = Heavy, Energy = 0.06f, Regen = 0.04f },
            new Family { Id = "capacitor", Name = "Capacitor Bank", Slot = PartSlot.Power, Fits = "Any robot", Rule = null, Energy = -0.03f, Regen = 0.1f, From = Tier.Rare },
            // Armour
            new Family { Id = "light_plating", Name = "Light Plating", Slot = PartSlot.Armour, Fits = "Light robots", Rule = Light, Armour = 0.04f, Health = 0.015f },
            new Family { Id = "heavy_plating", Name = "Heavy Plating", Slot = PartSlot.Armour, Fits = "Heavy robots", Rule = Heavy, Armour = 0.05f, Health = 0.02f },
            new Family { Id = "reactive_plating", Name = "Reactive Plating", Slot = PartSlot.Armour, Fits = "Robots on heavy tyres", Rule = r => r.Drive == DriveType.HeavyWheels, Armour = 0.07f, Speed = -0.01f, From = Tier.Rare },
            // Weapon mechanisms: each drives one kind of base weapon
            Mechanism("claw_coils", "Claw Coils", WeaponType.ShockClaws),
            Mechanism("lance_spring", "Lance Spring", WeaponType.SpikeLance),
            Mechanism("fork_rams", "Fork Rams", WeaponType.LifterForks),
            Mechanism("hammer_actuator", "Hammer Actuator", WeaponType.SledgeHammer),
            Mechanism("wedge_hydraulics", "Wedge Hydraulics", WeaponType.Wedge),
            Mechanism("ram_piston", "Ram Piston", WeaponType.Rammer),
            Mechanism("saw_spindle", "Saw Spindle", WeaponType.SawDisc),
        };

        static Family Mechanism(string id, string name, WeaponType weapon)
        {
            string names = "";
            foreach (var r in GameData.Robots)
                if (r.BaseWeapon == weapon) names += (names.Length > 0 ? ", " : "") + r.Name;
            return new Family { Id = id, Name = name, Slot = PartSlot.Weapon, Fits = names, Rule = r => r.BaseWeapon == weapon, Damage = 0.03f, Cooldown = -0.02f };
        }

        static List<PartDef> _all;

        /// <summary>Every part at every tier it comes in.</summary>
        public static IReadOnlyList<PartDef> All
        {
            get
            {
                if (_all != null) return _all;
                var list = new List<PartDef>();
                foreach (var f in Families)
                    for (var t = f.From; t <= f.To; t++) list.Add(Make(f, t));
                return _all = list;
            }
        }

        static PartDef Make(Family f, Tier t)
        {
            float k = (int)t;
            return new PartDef
            {
                Id = $"{f.Id}_t{(int)t}", Family = f.Id, Name = f.Name, Slot = f.Slot, Tier = t, FitsText = f.Fits, FitsRule = f.Rule,
                Speed = f.Speed * k, Acceleration = f.Acceleration * k, Energy = f.Energy * k, Regen = f.Regen * k,
                Armour = f.Armour * k, Health = f.Health * k, Damage = f.Damage * k, Cooldown = f.Cooldown * k,
                WearRate = 1f - 0.06f * k,
            };
        }

        public static PartDef ById(string id)
        {
            foreach (var p in All) if (p.Id == id) return p;
            throw new KeyNotFoundException($"Unknown part '{id}'");
        }

        public static bool TryGet(string id, out PartDef def)
        {
            def = null;
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var p in All) if (p.Id == id) { def = p; return true; }
            return false;
        }

        /// <summary>The stock (Common) part a robot comes with in an area.</summary>
        public static PartDef Stock(RobotDef robot, PartSlot slot)
        {
            foreach (var p in All)
                if (p.Slot == slot && p.Tier == Tier.Common && p.Fits(robot)) return p;
            throw new KeyNotFoundException($"No stock {slot} part fits {robot.Id}");
        }

        /// <summary>The player's name for an area ("Weapon mechanism", "Drive", ...).</summary>
        public static string AreaName(PartSlot slot) => slot switch
        {
            PartSlot.Weapon => "Weapon mechanism",
            PartSlot.Drive => "Drive",
            PartSlot.Power => "Power pack",
            _ => "Armour",
        };
    }

    /// <summary>A part as fitted for a match: what it is, its level and how worn it is (0 new, 1 wrecked).</summary>
    [Serializable]
    public struct PartFit
    {
        public PartDef Def;
        public int Level;
        public float Wear;

        public PartFit(PartDef def, int level, float wear) { Def = def; Level = level; Wear = wear; }

        /// <summary>A part's bonuses grow 10% per level.</summary>
        public float Scale => 1f + 0.1f * Level;
    }
}
