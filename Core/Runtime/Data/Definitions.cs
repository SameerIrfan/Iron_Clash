using System;

namespace IronClash.Core.Data
{
    public enum Tier { Common = 0, Uncommon = 1, Rare = 2, Epic = 3, Legendary = 4, Mythic = 5 }

    public enum Archetype { Brawler, Juggernaut, Striker, Ripper, Vanguard, Trickster }

    public enum DriveType { Wheels, Treads, Hover }

    public enum WeaponType
    {
        SledgeHammer, Flamethrower, Chainsaw, ElectricShocker, SpinningBlade,
        Rammer, Drill, SawDisc, Crusher, MagneticClamp,
        // Base weapons that are part of a chassis (owner's robot art)
        Wedge, LifterForks, SpikeLance, ShockClaws
    }

    /// <summary>Where a hit lands, judged from the target's heading: front, either side, or rear.</summary>
    public enum HitZone { Front, Side, Rear }

    public enum ShieldType { FrontShield, WrapArmour }

    /// <summary>Zones a shield covers.</summary>
    [Flags]
    public enum ZoneMask { None = 0, Front = 1, Side = 2, Rear = 4 }

    public enum AddOnKind { Weapon, Shield }

    /// <summary>Weapon weight class. A robot's weapon capacity sets the heaviest class it can mount.</summary>
    public enum WeaponClass { Light = 0, Medium = 1, Heavy = 2 }

    /// <summary>How a weapon applies damage.</summary>
    public enum DamageMode
    {
        /// <summary>Wind-up, then one hit. Hammer, shocker, crusher.</summary>
        Burst,
        /// <summary>Damage per second while held and in contact/range. Flamethrower, chainsaw, blade.</summary>
        Continuous
    }

    /// <summary>Secondary effect a weapon can apply.</summary>
    public enum WeaponEffect { None, Stun, Slow, Burn }

    /// <summary>The eight GDD robot attributes (GDD 3.1).</summary>
    [Serializable]
    public struct RobotStats
    {
        public float Health;
        /// <summary>Top speed in m/s.</summary>
        public float Speed;
        /// <summary>m/s per second.</summary>
        public float Acceleration;
        /// <summary>Pushing and collision force (100 = average).</summary>
        public float Strength;
        /// <summary>Damage reduction rating: damage taken x 100 / (100 + armour).</summary>
        public float Armour;
        /// <summary>Energy pool for energy-using weapons and boost.</summary>
        public float Energy;
        /// <summary>Resistance to knockback (100 = average).</summary>
        public float Stability;
        /// <summary>Heaviest weapon class this robot can mount.</summary>
        public WeaponClass WeaponCapacity;
    }

    [Serializable]
    public sealed class RobotDef
    {
        public string Id;
        public string Name;
        public Archetype Archetype;
        public Tier Tier;
        public DriveType Drive;
        public RobotStats Stats;
        /// <summary>Collision radius in metres.</summary>
        public float Radius;
        /// <summary>Mass in kg, used for collision response.</summary>
        public float Mass;
        /// <summary>The weapon built into the chassis (as in the robot's art). Fires with the Primary button.</summary>
        public WeaponType BaseWeapon;
        /// <summary>Damage taken by zone. Rear is the weak spot; wedge and plough fronts shrug hits off.</summary>
        public ZoneDamage Zones = ZoneDamage.Standard;

        /// <summary>Add-on slots: each takes one add-on weapon or one shield.</summary>
        public const int AddOnSlots = 2;

        public bool CanMount(WeaponDef weapon) => weapon != null && weapon.Class <= Stats.WeaponCapacity;
        public bool CanMount(AddOnDef addOn) => addOn != null && addOn.Class <= Stats.WeaponCapacity;
    }

    /// <summary>Damage multipliers by hit zone, applied before armour and shields.</summary>
    [Serializable]
    public struct ZoneDamage
    {
        public float Front, Side, Rear;

        public ZoneDamage(float front, float side, float rear) { Front = front; Side = side; Rear = rear; }

        public static readonly ZoneDamage Standard = new ZoneDamage(1.0f, 1.2f, 1.5f);
        /// <summary>Wedge and plough fronts deflect hits.</summary>
        public static readonly ZoneDamage Wedge = new ZoneDamage(0.9f, 1.2f, 1.5f);

        public float For(HitZone zone) => zone == HitZone.Front ? Front : zone == HitZone.Side ? Side : Rear;
    }

    /// <summary>A shield add-on. It covers some zones and soaks part of every hit there until broken.</summary>
    [Serializable]
    public sealed class ShieldDef
    {
        public string Id;
        public string Name;
        public ShieldType Type;
        public Tier Tier;
        public WeaponClass Class;
        public ZoneMask Covers;
        /// <summary>Damage the shield can soak before it breaks for the rest of the match.</summary>
        public float Health;
        /// <summary>Share of each hit on its zone the shield takes instead of the robot (0..1).</summary>
        public float Absorb;
        /// <summary>Top speed lost to the extra weight (0.04 = 4%).</summary>
        public float SpeedPenalty;

        public bool Protects(HitZone zone) => (Covers & (ZoneMask)(1 << (int)zone)) != 0;
    }

    /// <summary>One add-on: either a weapon (fires with the Secondary button) or a shield.</summary>
    [Serializable]
    public sealed class AddOnDef
    {
        public AddOnKind Kind;
        public WeaponDef Weapon;
        public ShieldDef Shield;

        public static AddOnDef Of(WeaponDef w) => new AddOnDef { Kind = AddOnKind.Weapon, Weapon = w };
        public static AddOnDef Of(ShieldDef sh) => new AddOnDef { Kind = AddOnKind.Shield, Shield = sh };

        public string Id => Kind == AddOnKind.Weapon ? Weapon.Id : Shield.Id;
        public string Name => Kind == AddOnKind.Weapon ? Weapon.Name : Shield.Name;
        public WeaponClass Class => Kind == AddOnKind.Weapon ? Weapon.Class : Shield.Class;
        public Tier Tier => Kind == AddOnKind.Weapon ? Weapon.Tier : Shield.Tier;
    }

    [Serializable]
    public sealed class WeaponDef
    {
        public string Id;
        public string Name;
        public WeaponType Type;
        public Tier Tier;
        public WeaponClass Class;
        public DamageMode Mode;
        /// <summary>Damage per hit (Burst) or per second (Continuous).</summary>
        public float Damage;
        /// <summary>Seconds between attacks (Burst only).</summary>
        public float Cooldown;
        /// <summary>Seconds from button press to hit (Burst only).</summary>
        public float Windup;
        /// <summary>Reach in metres beyond the attacker's own radius.</summary>
        public float Range;
        /// <summary>Full width of the hit cone in degrees, centred on the robot's heading.</summary>
        public float ArcDegrees;
        /// <summary>Knockback strength (m/s added to the target at stability 100).</summary>
        public float Impact;
        /// <summary>Energy per hit (Burst) or per second (Continuous).</summary>
        public float EnergyCost;
        public WeaponEffect Effect;
        /// <summary>Stun seconds, slow fraction, or burn damage per second, depending on Effect.</summary>
        public float EffectStrength;
        /// <summary>Extra damage multiplier against armour (drill-style weapons).</summary>
        public float ArmourPierce;
    }
}
