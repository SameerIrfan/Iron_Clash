using System;
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    /// <summary>
    /// Content catalogue: 8 robots (the owner's roster art), each with a built-in base weapon, plus the add-ons
    /// a robot can carry in its 2 add-on slots: 5 add-on weapons and 2 shields.
    /// Starting numbers from the balance passes; all of them are expected to be tuned.
    /// Later this moves to data files shared with the backend; the API stays the same.
    /// </summary>
    public static class GameData
    {
        public static readonly IReadOnlyList<RobotDef> Robots = new List<RobotDef>
        {
            new RobotDef
            {
                Id = "brawler_bolt", Name = "Bolt", Archetype = Archetype.Brawler, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2600, Speed = 6.0f, Acceleration = 12f, Strength = 100, Armour = 45, Energy = 100, Stability = 100, WeaponCapacity = WeaponClass.Heavy },
                Radius = 0.9f, Mass = 300f, BaseWeapon = WeaponType.ShockClaws
            },
            new RobotDef
            {
                Id = "brawler_riveter", Name = "Riveter", Archetype = Archetype.Brawler, Tier = Tier.Rare, Drive = DriveType.Treads,
                Stats = new RobotStats { Health = 3000, Speed = 5.6f, Acceleration = 11f, Strength = 120, Armour = 52, Energy = 120, Stability = 120, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.0f, Mass = 360f, BaseWeapon = WeaponType.Rammer
            },
            new RobotDef
            {
                Id = "jugg_anvil", Name = "Anvil", Archetype = Archetype.Juggernaut, Tier = Tier.Uncommon, Drive = DriveType.Treads,
                Stats = new RobotStats { Health = 2850, Speed = 4.4f, Acceleration = 7f, Strength = 150, Armour = 50, Energy = 90, Stability = 180, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.15f, Mass = 520f, BaseWeapon = WeaponType.SledgeHammer
            },
            new RobotDef
            {
                Id = "jugg_bulwark", Name = "Bulwark", Archetype = Archetype.Juggernaut, Tier = Tier.Epic, Drive = DriveType.Treads,
                Stats = new RobotStats { Health = 3150, Speed = 4.5f, Acceleration = 7.5f, Strength = 160, Armour = 60, Energy = 110, Stability = 210, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.25f, Mass = 600f, BaseWeapon = WeaponType.Wedge, Zones = ZoneDamage.Wedge
            },
            new RobotDef
            {
                Id = "striker_dart", Name = "Dart", Archetype = Archetype.Striker, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2300, Speed = 7.6f, Acceleration = 18f, Strength = 95, Armour = 40, Energy = 120, Stability = 70, WeaponCapacity = WeaponClass.Medium },
                Radius = 0.8f, Mass = 220f, BaseWeapon = WeaponType.SpikeLance
            },
            new RobotDef
            {
                Id = "ripper_roborage", Name = "RoboRage", Archetype = Archetype.Ripper, Tier = Tier.Rare, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2700, Speed = 6.4f, Acceleration = 13f, Strength = 110, Armour = 48, Energy = 100, Stability = 110, WeaponCapacity = WeaponClass.Medium },
                Radius = 0.95f, Mass = 320f, BaseWeapon = WeaponType.SawDisc
            },
            new RobotDef
            {
                Id = "vanguard_ironcrusher", Name = "IronCrusher", Archetype = Archetype.Vanguard, Tier = Tier.Uncommon, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2750, Speed = 5.6f, Acceleration = 11f, Strength = 150, Armour = 50, Energy = 90, Stability = 150, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.1f, Mass = 480f, BaseWeapon = WeaponType.Wedge, Zones = ZoneDamage.Wedge
            },
            new RobotDef
            {
                Id = "trickster_yarddog", Name = "Yard Dog", Archetype = Archetype.Trickster, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2650, Speed = 6.2f, Acceleration = 12f, Strength = 130, Armour = 46, Energy = 110, Stability = 120, WeaponCapacity = WeaponClass.Medium },
                Radius = 1.0f, Mass = 380f, BaseWeapon = WeaponType.LifterForks
            },
        };

        /// <summary>Common-tier definitions of the 5 add-on weapons (any robot whose capacity allows).</summary>
        static readonly Dictionary<WeaponType, WeaponDef> AddOnWeapons = new Dictionary<WeaponType, WeaponDef>
        {
            [WeaponType.SledgeHammer] = new WeaponDef
            {
                Id = "hammer", Name = "Sledge Hammer", Type = WeaponType.SledgeHammer, Class = WeaponClass.Heavy, Mode = DamageMode.Burst,
                Damage = 100, Cooldown = 1.8f, Windup = 0.45f, Range = 1.6f, ArcDegrees = 70, Impact = 7f
            },
            [WeaponType.Flamethrower] = new WeaponDef
            {
                Id = "flamer", Name = "Flamethrower", Type = WeaponType.Flamethrower, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 58, Range = 1.7f, ArcDegrees = 40, Impact = 0.4f, EnergyCost = 18, Effect = WeaponEffect.Burn, EffectStrength = 10, ArmourPierce = 0.2f
            },
            [WeaponType.Chainsaw] = new WeaponDef
            {
                Id = "chainsaw", Name = "Chainsaw", Type = WeaponType.Chainsaw, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 72, Range = 1.3f, ArcDegrees = 50, Impact = 1.5f, Effect = WeaponEffect.Slow, EffectStrength = 0.3f
            },
            [WeaponType.ElectricShocker] = new WeaponDef
            {
                Id = "shocker", Name = "Electric Shocker", Type = WeaponType.ElectricShocker, Class = WeaponClass.Light, Mode = DamageMode.Burst,
                Damage = 78, Cooldown = 2.0f, Windup = 0.15f, Range = 1.4f, ArcDegrees = 60, Impact = 2f, EnergyCost = 25,
                Effect = WeaponEffect.Stun, EffectStrength = 1.0f
            },
            [WeaponType.SpinningBlade] = new WeaponDef
            {
                Id = "blade", Name = "Spinning Blade", Type = WeaponType.SpinningBlade, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 67, Range = 0.6f, ArcDegrees = 360, Impact = 2.5f
            },
        };

        /// <summary>Common-tier definitions of the chassis base weapons (built into one robot design each).</summary>
        static readonly Dictionary<WeaponType, WeaponDef> BaseWeapons = new Dictionary<WeaponType, WeaponDef>
        {
            [WeaponType.ShockClaws] = new WeaponDef
            {
                Id = "shockclaws", Name = "Shock Claws", Type = WeaponType.ShockClaws, Class = WeaponClass.Light, Mode = DamageMode.Burst,
                Damage = 90, Cooldown = 1.4f, Windup = 0.15f, Range = 1.2f, ArcDegrees = 60, Impact = 2.5f, EnergyCost = 14,
                Effect = WeaponEffect.Stun, EffectStrength = 0.5f
            },
            [WeaponType.Rammer] = new WeaponDef
            {
                Id = "rammer", Name = "Piston Ram", Type = WeaponType.Rammer, Class = WeaponClass.Heavy, Mode = DamageMode.Burst,
                Damage = 98, Cooldown = 1.6f, Windup = 0.2f, Range = 1.1f, ArcDegrees = 40, Impact = 8f
            },
            [WeaponType.Wedge] = new WeaponDef
            {
                Id = "wedge", Name = "Flip Wedge", Type = WeaponType.Wedge, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 50, Cooldown = 1.6f, Windup = 0.1f, Range = 0.6f, ArcDegrees = 90, Impact = 9f,
                Effect = WeaponEffect.Stun, EffectStrength = 0.3f
            },
            [WeaponType.SpikeLance] = new WeaponDef
            {
                Id = "lance", Name = "Spike Lance", Type = WeaponType.SpikeLance, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 84, Cooldown = 1.2f, Windup = 0.12f, Range = 1.4f, ArcDegrees = 30, Impact = 4f, ArmourPierce = 0.35f
            },
            [WeaponType.SawDisc] = new WeaponDef
            {
                Id = "buzzsaw", Name = "Buzz Saw", Type = WeaponType.SawDisc, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 72, Range = 0.9f, ArcDegrees = 60, Impact = 2f, Effect = WeaponEffect.Slow, EffectStrength = 0.2f
            },
            [WeaponType.LifterForks] = new WeaponDef
            {
                Id = "forks", Name = "Lifter Forks", Type = WeaponType.LifterForks, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 76, Cooldown = 1.5f, Windup = 0.2f, Range = 1.2f, ArcDegrees = 45, Impact = 8f,
                Effect = WeaponEffect.Stun, EffectStrength = 0.5f
            },
        };

        static readonly Dictionary<ShieldType, ShieldDef> Shields = new Dictionary<ShieldType, ShieldDef>
        {
            [ShieldType.FrontShield] = new ShieldDef
            {
                Id = "shield_front", Name = "Front Shield", Type = ShieldType.FrontShield, Class = WeaponClass.Medium, Covers = ZoneMask.Front,
                Health = 1300, Absorb = 0.65f, SpeedPenalty = 0.04f
            },
            [ShieldType.WrapArmour] = new ShieldDef
            {
                Id = "shield_wrap", Name = "Wrap Armour", Type = ShieldType.WrapArmour, Class = WeaponClass.Medium, Covers = ZoneMask.Side | ZoneMask.Rear,
                Health = 2200, Absorb = 0.85f, SpeedPenalty = 0.01f
            },
        };

        /// <summary>The 5 weapons any robot can carry as add-ons (capacity permitting).</summary>
        public static IEnumerable<WeaponType> AddOnWeaponTypes => AddOnWeapons.Keys;
        public static IEnumerable<ShieldType> ShieldTypes => Shields.Keys;

        /// <summary>Every add-on at a tier: the 5 weapons, then the 2 shields.</summary>
        public static IEnumerable<AddOnDef> AllAddOns(Tier tier = Tier.Common)
        {
            foreach (var t in AddOnWeapons.Keys) yield return AddOnDef.Of(Weapon(t, tier));
            foreach (var t in Shields.Keys) yield return AddOnDef.Of(Shield(t, tier));
        }

        public static RobotDef Robot(string id)
        {
            foreach (var r in Robots)
                if (r.Id == id) return r;
            throw new KeyNotFoundException($"Unknown robot '{id}'");
        }

        /// <summary>The robot's built-in weapon, at the robot's own tier.</summary>
        public static WeaponDef BaseWeapon(RobotDef robot) => Weapon(robot.BaseWeapon, robot.Tier);

        static WeaponDef Template(WeaponType type)
        {
            if (AddOnWeapons.TryGetValue(type, out var w)) return w;
            if (BaseWeapons.TryGetValue(type, out w)) return w;
            throw new KeyNotFoundException($"Weapon type {type} is not in the catalogue");
        }

        /// <summary>
        /// Weapon definition for a type and tier. Higher tiers scale damage and impact by 12% per tier
        /// (GDD 5: more potential, not a guaranteed win).
        /// </summary>
        public static WeaponDef Weapon(WeaponType type, Tier tier = Tier.Common)
        {
            var b = Template(type);
            float m = 1f + 0.12f * (int)tier;
            return new WeaponDef
            {
                Id = $"{b.Id}_t{(int)tier}", Name = b.Name, Type = b.Type, Tier = tier, Class = b.Class, Mode = b.Mode,
                Damage = b.Damage * m, Cooldown = b.Cooldown, Windup = b.Windup, Range = b.Range, ArcDegrees = b.ArcDegrees,
                Impact = b.Impact * (1f + 0.05f * (int)tier), EnergyCost = b.EnergyCost, Effect = b.Effect,
                EffectStrength = b.EffectStrength, ArmourPierce = b.ArmourPierce
            };
        }

        /// <summary>Shield definition for a type and tier. Higher tiers soak 12% more per tier.</summary>
        public static ShieldDef Shield(ShieldType type, Tier tier = Tier.Common)
        {
            var b = Shields[type];
            return new ShieldDef
            {
                Id = $"{b.Id}_t{(int)tier}", Name = b.Name, Type = b.Type, Tier = tier, Class = b.Class, Covers = b.Covers,
                Health = b.Health * (1f + 0.12f * (int)tier), Absorb = b.Absorb, SpeedPenalty = b.SpeedPenalty
            };
        }

        static (string baseId, Tier tier) SplitId(string id)
        {
            int sep = id.LastIndexOf("_t", StringComparison.Ordinal);
            if (sep < 0 || !int.TryParse(id.Substring(sep + 2), out int tier))
                throw new KeyNotFoundException($"Bad item id '{id}'");
            return (id.Substring(0, sep), (Tier)tier);
        }

        public static WeaponDef WeaponById(string id)
        {
            var (baseId, tier) = SplitId(id);
            foreach (var kv in AddOnWeapons)
                if (kv.Value.Id == baseId) return Weapon(kv.Key, tier);
            foreach (var kv in BaseWeapons)
                if (kv.Value.Id == baseId) return Weapon(kv.Key, tier);
            throw new KeyNotFoundException($"Unknown weapon '{id}'");
        }

        /// <summary>An add-on (weapon or shield) from its id, e.g. "hammer_t0" or "shield_front_t2".</summary>
        public static AddOnDef AddOnById(string id)
        {
            var (baseId, tier) = SplitId(id);
            foreach (var kv in Shields)
                if (kv.Value.Id == baseId) return AddOnDef.Of(Shield(kv.Key, tier));
            foreach (var kv in AddOnWeapons)
                if (kv.Value.Id == baseId) return AddOnDef.Of(Weapon(kv.Key, tier));
            throw new KeyNotFoundException($"Unknown add-on '{id}'");
        }

        /// <summary>
        /// Checks an add-on set for a robot: at most 2, each within the robot's weight capacity, and no add-on twice.
        /// Returns null when valid, otherwise the reason (shown to the player; the server rejects the loadout).
        /// </summary>
        public static string ValidateAddOns(RobotDef robot, IReadOnlyList<AddOnDef> addOns)
        {
            if (addOns == null) return null;
            if (addOns.Count > RobotDef.AddOnSlots) return $"At most {RobotDef.AddOnSlots} add-ons";
            for (int i = 0; i < addOns.Count; i++)
            {
                var a = addOns[i];
                if (a == null) return "Empty add-on";
                if (!robot.CanMount(a)) return $"{a.Name} is too heavy for {robot.Name}";
                for (int j = 0; j < i; j++)
                {
                    var b = addOns[j];
                    bool same = a.Kind == b.Kind && (a.Kind == AddOnKind.Weapon ? a.Weapon.Type == b.Weapon.Type : a.Shield.Type == b.Shield.Type);
                    if (same) return $"{a.Name} is already fitted";
                }
            }
            return null;
        }
    }
}
