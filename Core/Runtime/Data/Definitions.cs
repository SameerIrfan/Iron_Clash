using System;

namespace IronClash.Core.Data
{
    public enum Tier { Common = 0, Uncommon = 1, Rare = 2, Epic = 3, Legendary = 4, Mythic = 5 }

    public enum Archetype { Brawler, Juggernaut, Striker, Ripper, Vanguard, Trickster }

    /// <summary>
    /// How a robot drives. HeavyWheels: four big driven tyres on a heavy robot (Riveter, Anvil, Bulwark from 17 Dec 2026, to match the owner's
    /// models of 16 Dec 2026), as grippy as treads were, with their own drive and armour parts. New values go at the end.
    /// </summary>
    public enum DriveType { Wheels, Treads, Hover, HeavyWheels }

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

    /// <summary>
    /// The weapon's own trait. What <see cref="WeaponDef.EffectStrength"/> means depends on it:
    /// Stun: seconds frozen. Slow: share of top speed lost. Burn: fire damage per second.
    /// Interrupt: none (a hit cancels the target's wind-up and boost). WallSlam: share of the hit dealt again if the target hits a wall.
    /// Expose: seconds the target's next hit lands as a rear hit. Charge: extra damage at full speed.
    /// Unbalance: seconds the target turns at half speed. Drain: energy taken per hit (the attacker gets two thirds).
    /// Bite: extra damage after cutting the same robot for <c>BiteSeconds</c>. Gyro: share of knockback the carrier shrugs off.
    /// </summary>
    public enum WeaponEffect { None, Stun, Slow, Burn, Interrupt, WallSlam, Expose, Charge, Unbalance, Drain, Bite, Gyro }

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
        /// <summary>Rough size in metres (hazards, bots' spacing, cameras). Collisions and reach use the footprint below.</summary>
        public float Radius;
        /// <summary>Footprint of the body, measured from the model (Combat.Hull).</summary>
        public HullBox Body;
        /// <summary>Footprint of a weapon that sits low at the front (claws, wedge, lance, saw, forks); empty if none.</summary>
        public HullBox Nose;
        /// <summary>How far the robot reaches forward from its centre: where its weapons' reach is measured from.</summary>
        public float Front => Nose.HalfWidth > 0f && Nose.Front > Body.Front ? Nose.Front : Body.Front;
        /// <summary>From its centre to the end a weapon strikes from: its front, or its back.</summary>
        public float Edge(bool rear) => rear ? -Body.Back : Front;
        /// <summary>Mass in kg, used for collision response.</summary>
        public float Mass;
        /// <summary>The weapon built into the chassis (as in the robot's art). Fires with the Primary button.</summary>
        public WeaponType BaseWeapon;
        /// <summary>Damage taken by zone. Rear is the weak spot; wedge and plough fronts shrug hits off.</summary>
        public ZoneDamage Zones = ZoneDamage.Standard;
        /// <summary>Scrap Rumble only: the share of every hit it takes. A crowd suits some robots far better than a duel does: a
        /// saw has to stay on its target while everyone else hits it, and a wedge throws them all off. This evens that out.</summary>
        public float CrowdDamage = 1f;

        /// <summary>Add-on slots: each takes one add-on weapon or one shield.</summary>
        public const int AddOnSlots = 2;

        /// <summary>How much bigger than the robot as built this one is (Boss Brawl's Titan); 1 for every robot in the game.</summary>
        public float Scale = 1f;
        /// <summary>The robot as built, for a scaled copy (<see cref="Scaled"/>); null otherwise. Models and art use it.</summary>
        public RobotDef Base;

        /// <summary>The same robot <paramref name="k"/> times the size: footprint, reach and size scale, mass with the area.</summary>
        public RobotDef Scaled(float k)
        {
            var d = (RobotDef)MemberwiseClone();
            d.Base = Base ?? this;
            d.Scale = Scale * k;
            d.Radius = Radius * k;
            d.Body = new HullBox(Body.HalfWidth * k, Body.Back * k, Body.Front * k);
            d.Nose = new HullBox(Nose.HalfWidth * k, Nose.Back * k, Nose.Front * k);
            d.Mass = Mass * k * k;
            return d;
        }

        /// <summary>The robot can carry it: not too heavy, and there is a model of it made for this robot (<see cref="Fittings"/>).</summary>
        public bool CanMount(WeaponDef weapon) => weapon != null && !TooHeavy(weapon.Class) && Fittings.Has(this, weapon.Id);
        public bool CanMount(AddOnDef addOn) => addOn != null && !TooHeavy(addOn.Class) && Fittings.Has(this, addOn.Id);
        public bool TooHeavy(WeaponClass c) => c > Stats.WeaponCapacity;
    }

    /// <summary>A box in the robot's own space (metres, forward positive): half its width, and its back and front edges.</summary>
    [Serializable]
    public struct HullBox
    {
        public float HalfWidth, Back, Front;

        public HullBox(float halfWidth, float back, float front) { HalfWidth = halfWidth; Back = back; Front = front; }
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
        /// <summary>Reach in metres beyond the front of the robot carrying it (RobotDef.Front): how far its strike lands.</summary>
        public float Range;
        /// <summary>Full width of the strike in degrees, centred on the robot's heading (the target's footprint must enter it).</summary>
        public float ArcDegrees;
        /// <summary>Knockback strength (m/s added to the target at stability 100).</summary>
        public float Impact;
        /// <summary>Energy per hit (Burst) or per second (Continuous).</summary>
        public float EnergyCost;
        public WeaponEffect Effect;
        /// <summary>How strong the trait is; its meaning depends on Effect (see <see cref="WeaponEffect"/>).</summary>
        public float EffectStrength;
        /// <summary>Extra damage multiplier against armour (drill-style weapons).</summary>
        public float ArmourPierce;
        /// <summary>Mounted at the back of the robot carrying it: it strikes behind, its Range past the robot's rear.</summary>
        public bool Rear;

        /// <summary>The same weapon as one robot carries it (<see cref="Fittings.Mounted"/>).</summary>
        public WeaponDef On(float range, bool rear)
        {
            var w = (WeaponDef)MemberwiseClone();
            w.Range = range;
            w.Rear = rear;
            return w;
        }
    }
}
