using System;
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    /// <summary>
    /// Content catalogue: 8 robots (the owner's roster art), each with a built-in base weapon, plus the add-ons
    /// a robot can carry in its 2 add-on slots: 5 add-on weapons and 2 shields.
    /// Starting numbers from the balance passes; all of them are expected to be tuned.
    /// These are the built-in numbers: Tuning can replace them without a new version of the app.
    /// </summary>
    public static class GameData
    {
        public static readonly IReadOnlyList<RobotDef> Robots = new List<RobotDef>
        {
            new RobotDef
            {
                Id = "brawler_bolt", Name = "Bolt", Archetype = Archetype.Brawler, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2700, Speed = 5.8f, Acceleration = 12f, Strength = 100, Armour = 45, Energy = 100, Stability = 110, WeaponCapacity = WeaponClass.Heavy },
                Radius = 0.9f, Mass = 300f, BaseWeapon = WeaponType.ShockClaws,
                Body = new HullBox(0.86f, -0.83f, 0.9f), Nose = new HullBox(0.42f, 0.71f, 1.1f)
            },
            new RobotDef
            {
                Id = "brawler_riveter", Name = "Riveter", Archetype = Archetype.Brawler, Tier = Tier.Rare, Drive = DriveType.HeavyWheels,
                Stats = new RobotStats { Health = 2750, Speed = 5.6f, Acceleration = 11f, Strength = 120, Armour = 52, Energy = 120, Stability = 120, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.0f, Mass = 360f, BaseWeapon = WeaponType.Rammer, CrowdDamage = 0.97f,
                Body = new HullBox(0.87f, -0.87f, 0.9f), Nose = new HullBox(0.4f, 0.29f, 1.21f)
            },
            new RobotDef
            {
                Id = "jugg_anvil", Name = "Anvil", Archetype = Archetype.Juggernaut, Tier = Tier.Uncommon, Drive = DriveType.HeavyWheels,
                Stats = new RobotStats { Health = 2750, Speed = 4.4f, Acceleration = 7f, Strength = 150, Armour = 47, Energy = 90, Stability = 160, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.15f, Mass = 520f, BaseWeapon = WeaponType.SledgeHammer,
                Body = new HullBox(0.92f, -0.9f, 1.07f)
            },
            new RobotDef
            {
                Id = "jugg_bulwark", Name = "Bulwark", Archetype = Archetype.Juggernaut, Tier = Tier.Epic, Drive = DriveType.HeavyWheels,
                Stats = new RobotStats { Health = 3150, Speed = 4.6f, Acceleration = 8f, Strength = 160, Armour = 60, Energy = 110, Stability = 160, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.25f, Mass = 600f, BaseWeapon = WeaponType.Wedge, CrowdDamage = 1.2f, Zones = ZoneDamage.Wedge,
                Body = new HullBox(0.94f, -0.95f, 0.87f), Nose = new HullBox(0.86f, 0.8f, 1.23f)
            },
            new RobotDef
            {
                Id = "striker_dart", Name = "Dart", Archetype = Archetype.Striker, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2400, Speed = 7.6f, Acceleration = 18f, Strength = 95, Armour = 40, Energy = 120, Stability = 70, WeaponCapacity = WeaponClass.Medium },
                Radius = 0.8f, Mass = 220f, BaseWeapon = WeaponType.SpikeLance,
                Body = new HullBox(0.66f, -0.9f, 0.83f), Nose = new HullBox(0.3f, 0.25f, 1.36f)
            },
            new RobotDef
            {
                Id = "ripper_roborage", Name = "RoboRage", Archetype = Archetype.Ripper, Tier = Tier.Rare, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2750, Speed = 6.4f, Acceleration = 13f, Strength = 110, Armour = 48, Energy = 100, Stability = 110, WeaponCapacity = WeaponClass.Medium },
                Radius = 0.95f, Mass = 320f, BaseWeapon = WeaponType.SawDisc, CrowdDamage = 0.77f,
                Body = new HullBox(0.78f, -0.89f, 1.11f), Nose = new HullBox(0.23f, 0.59f, 1.32f)
            },
            new RobotDef
            {
                Id = "vanguard_ironcrusher", Name = "IronCrusher", Archetype = Archetype.Vanguard, Tier = Tier.Uncommon, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2700, Speed = 5.6f, Acceleration = 11f, Strength = 150, Armour = 50, Energy = 90, Stability = 150, WeaponCapacity = WeaponClass.Heavy },
                Radius = 1.1f, Mass = 480f, BaseWeapon = WeaponType.Wedge, CrowdDamage = 1.2f, Zones = ZoneDamage.Wedge,
                Body = new HullBox(0.8f, -0.97f, 0.6f), Nose = new HullBox(0.52f, 0.32f, 1.2f)
            },
            new RobotDef
            {
                Id = "trickster_yarddog", Name = "Yard Dog", Archetype = Archetype.Trickster, Tier = Tier.Common, Drive = DriveType.Wheels,
                Stats = new RobotStats { Health = 2550, Speed = 6.3f, Acceleration = 12f, Strength = 130, Armour = 46, Energy = 110, Stability = 130, WeaponCapacity = WeaponClass.Medium },
                Radius = 1.0f, Mass = 380f, BaseWeapon = WeaponType.LifterForks, CrowdDamage = 0.9f,
                Body = new HullBox(0.86f, -0.92f, 0.81f), Nose = new HullBox(0.55f, 0.35f, 1.46f)
            },
        };

        /// <summary>Common-tier definitions of the 5 add-on weapons (any robot whose capacity allows).</summary>
        static readonly Dictionary<WeaponType, WeaponDef> AddOnWeapons = new Dictionary<WeaponType, WeaponDef>
        {
            [WeaponType.SledgeHammer] = new WeaponDef
            {
                Id = "hammer", Name = "Sledge Hammer", Type = WeaponType.SledgeHammer, Class = WeaponClass.Heavy, Mode = DamageMode.Burst,
                Damage = 102, Cooldown = 1.8f, Windup = 0.45f, Range = 0.45f, ArcDegrees = 36, Impact = 7f,
                Effect = WeaponEffect.Interrupt
            },
            [WeaponType.Flamethrower] = new WeaponDef
            {
                Id = "flamer", Name = "Flamethrower", Type = WeaponType.Flamethrower, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 45, Range = 2.0f, ArcDegrees = 30, Impact = 0.4f, EnergyCost = 18, Effect = WeaponEffect.Burn, EffectStrength = 10, ArmourPierce = 0.2f
            },
            [WeaponType.Chainsaw] = new WeaponDef
            {
                Id = "chainsaw", Name = "Chainsaw", Type = WeaponType.Chainsaw, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 37, Range = 0.15f, ArcDegrees = 40, Impact = 1.5f, Effect = WeaponEffect.Slow, EffectStrength = 0.25f
            },
            [WeaponType.ElectricShocker] = new WeaponDef
            {
                Id = "shocker", Name = "Electric Shocker", Type = WeaponType.ElectricShocker, Class = WeaponClass.Light, Mode = DamageMode.Burst,
                Damage = 72, Cooldown = 2.0f, Windup = 0.15f, Range = 0.4f, ArcDegrees = 40, Impact = 2f, EnergyCost = 25,
                Effect = WeaponEffect.Stun, EffectStrength = 1.0f
            },
            [WeaponType.SpinningBlade] = new WeaponDef
            {
                Id = "blade", Name = "Spinning Blade", Type = WeaponType.SpinningBlade, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 48, Range = 0.15f, ArcDegrees = 140, Impact = 2.5f, Effect = WeaponEffect.Gyro, EffectStrength = 0.4f
            },
        };

        /// <summary>Common-tier definitions of the chassis base weapons (built into one robot design each).</summary>
        static readonly Dictionary<WeaponType, WeaponDef> BaseWeapons = new Dictionary<WeaponType, WeaponDef>
        {
            [WeaponType.ShockClaws] = new WeaponDef
            {
                Id = "shockclaws", Name = "Shock Claws", Type = WeaponType.ShockClaws, Class = WeaponClass.Light, Mode = DamageMode.Burst,
                Damage = 120, Cooldown = 1.4f, Windup = 0.15f, Range = 0.45f, ArcDegrees = 40, Impact = 2.5f, EnergyCost = 14,
                Effect = WeaponEffect.Drain, EffectStrength = 20f
            },
            [WeaponType.Rammer] = new WeaponDef
            {
                Id = "rammer", Name = "Piston Ram", Type = WeaponType.Rammer, Class = WeaponClass.Heavy, Mode = DamageMode.Burst,
                Damage = 60, Cooldown = 1.6f, Windup = 0.2f, Range = 0.5f, ArcDegrees = 30, Impact = 8f,
                Effect = WeaponEffect.WallSlam, EffectStrength = 0.25f
            },
            [WeaponType.Wedge] = new WeaponDef
            {
                Id = "wedge", Name = "Flip Wedge", Type = WeaponType.Wedge, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 44, Cooldown = 1.6f, Windup = 0.1f, Range = 0.15f, ArcDegrees = 70, Impact = 9f,
                Effect = WeaponEffect.Expose, EffectStrength = 1.5f
            },
            [WeaponType.SpikeLance] = new WeaponDef
            {
                Id = "lance", Name = "Spike Lance", Type = WeaponType.SpikeLance, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 86, Cooldown = 1.2f, Windup = 0.12f, Range = 0.5f, ArcDegrees = 16, Impact = 4f, ArmourPierce = 0.35f,
                Effect = WeaponEffect.Charge, EffectStrength = 0.5f
            },
            [WeaponType.SawDisc] = new WeaponDef
            {
                Id = "buzzsaw", Name = "Buzz Saw", Type = WeaponType.SawDisc, Class = WeaponClass.Medium, Mode = DamageMode.Continuous,
                Damage = 51, Range = 0.08f, ArcDegrees = 30, Impact = 2f, Effect = WeaponEffect.Bite, EffectStrength = 0.3f
            },
            [WeaponType.LifterForks] = new WeaponDef
            {
                Id = "forks", Name = "Lifter Forks", Type = WeaponType.LifterForks, Class = WeaponClass.Medium, Mode = DamageMode.Burst,
                Damage = 98, Cooldown = 1.5f, Windup = 0.2f, Range = 0.1f, ArcDegrees = 40, Impact = 8f,
                Effect = WeaponEffect.Unbalance, EffectStrength = 2f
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
                Health = 2600, Absorb = 0.95f, SpeedPenalty = 0.01f
            },
        };

        internal static IEnumerable<WeaponDef> WeaponTemplates { get { foreach (var w in AddOnWeapons.Values) yield return w; foreach (var w in BaseWeapons.Values) yield return w; } }
        internal static IEnumerable<ShieldDef> ShieldTemplates => Shields.Values;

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
            // One digit, a tier that exists: ids arrive from phones, and tier scales damage
            int tier = sep >= 0 && id.Length == sep + 3 ? id[sep + 2] - '0' : -1;
            if (tier < (int)Tier.Common || tier > (int)Tier.Mythic)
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
                if (robot.TooHeavy(a.Class)) return $"{a.Name} is too heavy for {robot.Name}";
                if (!robot.CanMount(a)) return $"{a.Name} is not made for {robot.Name}";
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
