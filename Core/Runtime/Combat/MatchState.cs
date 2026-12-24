using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    public static class SimConstants
    {
        public const int TickRate = 50;
        public const float Dt = 1f / TickRate;
        public const float CountdownSeconds = 3f;
        /// <summary>GDD 9.2 suggests 2-3 minutes.</summary>
        public const float MatchSeconds = 180f;
        /// <summary>Training: a robot left alone this long is repaired.</summary>
        public const float TrainingRepairSeconds = 3f;
        public const float FinalBlowSeconds = 3f;
        /// <summary>Taps earlier than this in the Final Blow window are ignored (intro camera move).</summary>
        public const float FinalBlowInputDelay = 0.3f;
        public const float BoostEnergy = 20f;
        public const float BoostCooldown = 4f;
        public const float EnergyRegenPerSecond = 15f;
        /// <summary>After a stun ends, the robot cannot be stunned again for this long (no stun-locks).</summary>
        public const float StunImmunitySeconds = 1.0f;
        /// <summary>Add-on weapons are smaller, auxiliary versions: they deal this share of the full weapon's damage and effects.</summary>
        public static float AddOnWeaponDamage { get; internal set; } = 0.35f;
        /// <summary>Top speed lost per add-on weapon by weight class (Light, Medium, Heavy).</summary>
        public static readonly float[] AddOnWeaponSpeedPenalty = { 0.02f, 0.04f, 0.06f };

        // Weapon traits (the strengths live on each WeaponDef; these are the fixed parts)
        /// <summary>Piston Ram: how long after a hit the target can still be slammed into a wall.</summary>
        public const float WallSlamWindow = 0.9f;
        /// <summary>Piston Ram: the target must hit the wall at least this fast (m/s) for the slam to count.</summary>
        public const float WallSlamSpeed = 1.2f;
        /// <summary>Spike Lance: damage share when it strikes from a standstill (it rises to 1 + strength at full speed).</summary>
        public const float ChargeStandstill = 0.9f;
        /// <summary>Shock Claws: share of the drained energy the attacker keeps.</summary>
        public const float DrainKeep = 2f / 3f;
        /// <summary>Buzz Saw: seconds of unbroken cutting for the full bite.</summary>
        public const float BiteSeconds = 1.5f;
        /// <summary>Lifter Forks: turning speed while unbalanced.</summary>
        public const float UnbalancedTurn = 0.5f;
        /// <summary>Spinning Blade: turning speed of a robot carrying one (the gyro resists turning).</summary>
        public const float GyroTurn = 0.8f;
        /// <summary>Sledge Hammer: a boost this recent (seconds) is still under way and can be knocked out.</summary>
        public const float BoostSeconds = 0.6f;

        // Wear and malfunctions (Combat.Malfunctions)
        /// <summary>Wear an area gains from damage: this times the share of the robot's health the hit took.</summary>
        public static float WearPerHealth { get; internal set; } = 0.9f;
        // Combos (Ideas.md): two kinds of hit in quick succession
        /// <summary>A weapon strike landing this soon (seconds) after the robot's other weapon hit, or after its shield took a
        /// blow, is a combo.</summary>
        public static float ComboWindow { get; internal set; } = 1f;
        /// <summary>A combo's extra damage, what each further link in the chain adds, and the most it can reach.</summary>
        public static float ComboBonus { get; internal set; } = 0.15f;
        public static float ComboStep { get; internal set; } = 0.05f;
        public static float ComboMaxBonus { get; internal set; } = 0.3f;

        /// <summary>Share of every hit's wear that also goes to the armour.</summary>
        public const float ArmourWearShare = 0.35f;
        /// <summary>Wear at which an area starts to misbehave, and at which it is failing.</summary>
        public const float WearDamaged = 0.4f, WearFailing = 0.75f;
    }

    [Flags]
    public enum InputButtons : byte
    {
        None = 0,
        Primary = 1,
        Secondary = 2,
        Boost = 4,
        FinalBlowTap = 8,
    }

    /// <summary>One tick of player input. This is all a phone ever sends to the server.</summary>
    [Serializable]
    public struct InputCmd
    {
        public float MoveX;
        public float MoveY;
        public InputButtons Buttons;

        public InputCmd(float x, float y, InputButtons buttons) { MoveX = x; MoveY = y; Buttons = buttons; }
        public bool Has(InputButtons b) => (Buttons & b) != 0;
        public static readonly InputCmd Idle = default;
    }

    /// <summary>What a player brings into a match. On the server this is loaded from the backend, never from the phone.</summary>
    [Serializable]
    public sealed class RobotLoadout
    {
        public RobotDef Robot;
        public int RobotLevel;
        /// <summary>Starting condition 0..1. Competitive matches start at the robot's persistent condition.</summary>
        public float Condition = 1f;
        /// <summary>The robot's base weapon (Primary button). Normally GameData.BaseWeapon(Robot); tests may swap it.</summary>
        public WeaponDef Primary;
        public int PrimaryLevel;
        /// <summary>Up to 2 add-ons: weapons fire together on the Secondary button, shields are always on.</summary>
        public List<AddOnDef> AddOns = new List<AddOnDef>();
        public int AddOnLevel;
        /// <summary>The parts in the robot's four areas (PartSlot order), with their wear. Empty: stock parts, unworn.</summary>
        public PartFit[] Parts;

        /// <summary>The standard loadout: the robot's own base weapon plus the given add-ons.</summary>
        public static RobotLoadout For(RobotDef robot, params AddOnDef[] addOns) => new RobotLoadout
        {
            Robot = robot,
            Primary = GameData.BaseWeapon(robot),
            AddOns = new List<AddOnDef>(addOns),
        };
    }

    /// <summary>What a combo is made of: the base weapon's hits, the add-on weapons' hits (one button), and a blow this
    /// robot's shield took (a strike straight after it is a counter).</summary>
    public enum HitKind { Base, AddOn, Block }

    [Serializable]
    public sealed class ShieldSim
    {
        public ShieldDef Def;
        public float Health;
        public float MaxHealth;
        public bool Broken => Health <= 0f;

        public ShieldSim Clone() => (ShieldSim)MemberwiseClone();
    }

    [Serializable]
    public sealed class WeaponSim
    {
        public WeaponDef Def;
        public float DamageMultiplier = 1f;
        /// <summary>Scales the weapon's cooldown (its mechanism part: below 1 is faster).</summary>
        public float CooldownScale = 1f;
        /// <summary>Scales stun length, slow and burn. Add-on weapons are auxiliary: half strength.</summary>
        public float EffectMultiplier = 1f;
        public float Cooldown;
        public float WindupTimer;
        public bool Winding;
        /// <summary>Continuous weapon running this tick (for effects and sound).</summary>
        public bool Firing;
        public float HitEventTimer;
        /// <summary>Continuous weapons: damage dealt and soaked since the last hit event (events go out 10 times a second).</summary>
        public float PendingDealt, PendingSoaked;
        /// <summary>Buzz Saw: seconds it has been cutting the same robot without a break.</summary>
        public float BiteTime;
        /// <summary>Continuous weapons: seconds of unbroken contact with the opponent (0 when not touching). Only the start of
        /// a cut opens a combo.</summary>
        public float Contact;
        /// <summary>Continuous weapons: the robot it is cutting (-1 none); a new one starts the cut over.</summary>
        public int Cutting = -1;

        public WeaponSim Clone() => (WeaponSim)MemberwiseClone();
    }

    [Serializable]
    public sealed class RobotSim
    {
        // Fixed for the match
        public int Slot;
        /// <summary>Robots on the same team never hurt each other. In a duel and in a rumble every robot is its own team.</summary>
        public int Team;
        public RobotDef Def;
        public RobotStats Stats;
        public float MaxHealth;
        public WeaponSim Primary;
        /// <summary>Add-on weapons (0 to 2). They all fire on the Secondary button.</summary>
        public WeaponSim[] AddOnWeapons = Array.Empty<WeaponSim>();
        /// <summary>Shield add-ons (0 to 2), each covering some hit zones.</summary>
        public ShieldSim[] Shields = Array.Empty<ShieldSim>();
        /// <summary>The match's rules (the daily challenge's twist): damage taken, knockback taken and energy regained, 1 = normal.</summary>
        public float RuleDamage = 1f, RuleKnock = 1f, RuleRegen = 1f;
        /// <summary>How hard collisions push this robot, 1 = normal (Push Out shoves harder).</summary>
        public float RuleShove = 1f;

        // Changes every tick
        public Vec2 Pos;
        /// <summary>Velocity from the drive system.</summary>
        public Vec2 Vel;
        /// <summary>Velocity from knockback and collisions; decays over time.</summary>
        public Vec2 Knock;
        /// <summary>Radians, 0 = +Y, clockwise positive.</summary>
        public float Heading;
        public float Health;
        public float Energy;
        public float StunTimer;
        public float StunImmunity;
        public float SlowTimer;
        public float SlowFraction;
        public float BurnTimer;
        public float BurnDps;
        /// <summary>A flame vent lit it, not the opponent.</summary>
        public bool BurnFromHazard;
        public float BoostCooldown;
        /// <summary>Flip Wedge: while above zero, the next weapon hit this robot takes lands as a rear hit.</summary>
        public float ExposedTimer;
        /// <summary>Lifter Forks: while above zero, this robot turns at half speed.</summary>
        public float UnbalanceTimer;
        /// <summary>Piston Ram: while above zero, hitting a wall deals <see cref="WallSlamDamage"/> more.</summary>
        public float WallSlamTimer;
        public float WallSlamDamage;
        public bool Disabled;
        public InputButtons PrevButtons;
        public float HazardEventTimer;

        // Combos
        /// <summary>Seconds since each of this robot's weapons (base, add-ons) last hit the opponent and since its shield last
        /// took a blow (<see cref="HitKind"/> order).</summary>
        public float[] SinceHit = { 99f, 99f, 99f };
        /// <summary>Links in the combo under way (0 when there is none), and how long it stays open for the next link.</summary>
        public int Combo;
        public float ComboTimer;

        // Wear and malfunctions (Combat.Malfunctions), PartSlot order
        /// <summary>How worn each area is: 0 new, 1 wrecked. Starts at the parts' wear from earlier fights.</summary>
        public float[] Wear = new float[PartDef.Count];
        /// <summary>How fast each area's part wears (better parts wear slower). Fixed for the match.</summary>
        public float[] WearRate = { 1f, 1f, 1f, 1f };
        /// <summary>Energy regeneration scale from the power part. Fixed for the match.</summary>
        public float RegenScale = 1f;
        /// <summary>Which way a damaged drive pulls: +1 right, -1 left (the side that took the hits).</summary>
        public float DriveSide = 1f;
        /// <summary>A failing drive locks a wheel or track: the robot slews round while this runs.</summary>
        public float StallTimer;
        /// <summary>A failing power pack cuts out: no drive and no weapons while this runs.</summary>
        public float PowerCutTimer;
        /// <summary>A failing weapon mechanism stutters: continuous weapons stop while this runs.</summary>
        public float WeaponCutTimer;

        // Match statistics (GDD 9.4)
        public float DamageDealt;
        public float DamageTaken;
        public float EnvironmentDamageTaken;
        public float PressureTime;
        /// <summary>Damage this robot dealt to the opponent's rear and sides (daily missions). Not sent over the network: online test matches count no missions.</summary>
        public float RearDamageDealt, SideDamageDealt;
        /// <summary>The battle statistics: damage by weapon and by side, dealt and taken. Not sent over the network.</summary>
        public BattleTally Tally = new BattleTally { Fights = 1 };

        // Fights of more than two robots (Combat.Rumble)
        /// <summary>In the arena. A rumble robot waiting to drop in is not: nothing touches it and it does nothing.</summary>
        public bool Entered = true;
        /// <summary>Fight time at which it drops in (a rumble robot not yet in).</summary>
        public float EnterAt;
        /// <summary>Knocked out of a rumble (or fallen into a pit) and taken out of play.</summary>
        public bool Out;
        /// <summary>Fell into a pit rather than being destroyed.</summary>
        public bool Fell;
        /// <summary>Where it finished: 1 for the winner, 0 while still fighting. Set in rumbles.</summary>
        public int Place;
        /// <summary>Robots this one knocked out (the last to hurt a robot within a few seconds gets the credit).</summary>
        public int Knockouts;
        /// <summary>King of the Hill: seconds it has held the hill alone (its points).</summary>
        public float HillTime;
        /// <summary>Team Brawl: how far a team-mate has got it running again while it is down (0 to 1), how often it has been
        /// got running, and how often it did that for a team-mate.</summary>
        public float RescueWork;
        public int Rescued, Rescues;
        /// <summary>Push Out: times it has fallen off the platform.</summary>
        public int Falls;
        /// <summary>Push Out: a push or a blow that hurts nothing still makes this robot's next fall the pusher's ring-out.</summary>
        public bool TouchCredit;
        /// <summary>The robot that last hurt this one (-1 none), and how long ago.</summary>
        public int LastHitBy = -1;
        /// <summary>Its drop-in spot (kept in <see cref="Home"/>) has been chosen.</summary>
        public bool Spotted;
        public float SinceHitBy = 99f;
        /// <summary>Who lit the fire it is burning in, and who rammed it towards the wall (-1 none).</summary>
        public int BurnBy = -1, WallSlamBy = -1;
        /// <summary>In the arena and still in the fight's physics (a wreck being knocked out stays until the fight ends).</summary>
        public bool InPlay => Entered && !Out;

        // Training only: where the dummy is bolted down, how often the robot was repaired, how long since it was last hurt
        public Vec2 Home;
        public float HomeHeading;
        public int Repairs;
        public float SinceHurt;
        public float HurtSeen;

        public float Radius => Def.Radius;
        public float Mass => Def.Mass;
        public float HealthFraction => MaxHealth > 0 ? Health / MaxHealth : 0f;
        public bool HasAddOnWeapon => AddOnWeapons.Length > 0;

        /// <summary>The intact shield covering a zone, or null.</summary>
        public ShieldSim ShieldFor(HitZone zone)
        {
            foreach (var sh in Shields)
                if (!sh.Broken && sh.Def.Protects(zone)) return sh;
            return null;
        }

        public RobotSim Clone()
        {
            var c = (RobotSim)MemberwiseClone();
            c.Wear = (float[])Wear.Clone();
            c.SinceHit = (float[])SinceHit.Clone();
            c.Primary = Primary?.Clone();
            c.AddOnWeapons = Array.ConvertAll(AddOnWeapons, w => w.Clone());
            c.Shields = Array.ConvertAll(Shields, sh => sh.Clone());
            c.Tally = Tally?.Clone();
            return c;
        }
    }

    public enum MatchPhase { Countdown, Fighting, FinalBlow, Ended }

    public enum WinReason { None, Destroyed, Timeout, Draw, Forfeit, Points }

    public enum SimEventType
    {
        WeaponSwing, WeaponHit, ContinuousHit, Collision, HazardHit, HazardWarning,
        Boost, Stunned, Disabled, FinalBlowStart, FinalBlowResult, MatchEnd, ShieldBroken,
        /// <summary>A weapon trait went off: Weapon says which, Robot is the attacker, Other the target, Amount how much
        /// (bonus damage, energy drained, seconds, or the charge multiplier).</summary>
        Trait,
        /// <summary>A worn area misbehaved or got worse: Robot is the robot, Amount the <see cref="Malfunction"/>.</summary>
        Malfunction,
        /// <summary>A combo: Robot struck soon after its other weapon hit, or after its shield took a blow. Amount is the links
        /// in the chain (2 or more), Absorbed the extra damage share it gave the strike, Zone Rear for a counter (a strike
        /// straight after a block), otherwise Front.</summary>
        Combo,
        /// <summary>A rumble robot is out: Robot is the robot, Other the one credited with the knockout (-1 none), Amount its
        /// place, Zone Rear when it fell into a pit. Team Brawl: it is down; Amount 1 when it is out for good.</summary>
        Eliminated,
        /// <summary>A rumble robot dropped into the arena (Robot), at Position.</summary>
        Entered,
        /// <summary>Boss Brawl: the Titan (Robot) slams the floor at Position. Other -2: the wind-up starts (Amount the ring's
        /// radius); -1: it lands (Amount the radius); a slot: that robot was caught (Amount the damage).</summary>
        BossSlam,
        /// <summary>Boss Brawl: the Titan (Robot) got angrier: Amount 1 enraged, 2 overdrive.</summary>
        BossStage,
        /// <summary>Team Brawl: a down robot (Robot) was got running by a team-mate (Other); Amount is the rescues it has left.</summary>
        Rescued,
    }

    /// <summary>What a <see cref="SimEventType.Malfunction"/> event reports.</summary>
    public enum Malfunction
    {
        /// <summary>An area passed a wear level (damaged, then failing); Malfunctions.AreaOf says which area.</summary>
        WeaponDamaged, DriveDamaged, PowerDamaged, ArmourDamaged,
        WeaponFailing, DriveFailing, PowerFailing, ArmourFailing,
        /// <summary>A burst weapon jammed instead of striking.</summary>
        Jam,
        /// <summary>A failing drive locked up for a moment.</summary>
        Stall,
        /// <summary>A failing power pack cut out for a moment.</summary>
        PowerCut,
        /// <summary>A damaged mechanism stopped a continuous weapon for a moment.</summary>
        WeaponCut,
    }

    /// <summary>Something presentation should show or play. Not part of the authoritative state.</summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public int Robot;
        public int Other;
        public float Amount;
        public Vec2 Position;
        public WeaponType Weapon;
        public HazardType Hazard;
        /// <summary>Hits: which side of the target was struck.</summary>
        public HitZone Zone;
        /// <summary>Hits: damage a shield soaked instead of the robot.</summary>
        public float Absorbed;
    }

    [Serializable]
    /// <summary>Where a robot is and which way it faces.</summary>
    public readonly struct Pose
    {
        public readonly Vec2 Pos;
        public readonly float Heading;
        public Pose(Vec2 pos, float heading) { Pos = pos; Heading = heading; }
        public static Pose Of(RobotSim r) => new Pose(r.Pos, r.Heading);
        public static Pose Between(Pose a, Pose b, float f) =>
            new Pose(a.Pos + (b.Pos - a.Pos) * f, a.Heading + FMath.WrapAngle(b.Heading - a.Heading) * f);
    }

    public sealed class MatchState
    {
        public int Tick;
        public MatchPhase Phase;
        /// <summary>Countdown remaining, fight time remaining, or Final Blow window remaining.</summary>
        public float PhaseTimer;
        /// <summary>Seconds of fighting so far. Drives hazard cycles.</summary>
        public float FightTime;
        public float FinalBlowElapsed;
        public ArenaDef Arena;
        public RobotSim[] Robots = new RobotSim[2];
        /// <summary>Winning slot, or -1 for none yet / draw.</summary>
        public int Winner = -1;
        /// <summary>The robot the Final Blow is struck on (-1 none): in a duel the other one, in a rumble the last knocked out.</summary>
        public int Loser = -1;
        /// <summary>A fight of more than two robots: its rules (drop-ins, pits). Null for a duel.</summary>
        public RumbleRules Rumble;
        /// <summary>King of the Hill (<see cref="RumbleRules.Hill"/>): where the ring is, where it goes next (chosen and shown
        /// once <see cref="HillNoticed"/>), the fight time it moves, and who holds it (a slot; -1 nobody, -2 contested).</summary>
        public Vec2 HillAt, HillNext;
        public float HillMoveAt;
        public bool HillNoticed;
        public int HillHolder = -1;
        /// <summary>Boss Brawl (<see cref="RumbleRules.Boss"/>): the fight time the Titan's slam under way lands
        /// (<see cref="float.MaxValue"/>: none), where, when the next may start, and how angry it is (0 calm, 1 enraged, 2 overdrive).</summary>
        public float BossSlamAt = float.MaxValue, BossNextSlam;
        public Vec2 BossSlamCentre;
        public int BossStage;
        /// <summary>Team Brawl (<see cref="RumbleRules.Team"/>): the robot wrecked last (-1 none yet).</summary>
        public int LastDown = -1;
        public WinReason Reason;
        public FinalBlowRating FinalBlow;
        /// <summary>Practice on a training dummy: no timer, no knockouts; both robots are repaired when left alone.</summary>
        public bool Training;
        /// <summary>Training against the dummy that strikes back (<see cref="SparringDummy"/>): it stays bolted down but turns.</summary>
        public bool Sparring;
        /// <summary>A round of a series that cannot decide it (Matchmaking.Series): a knockout ends the round at once, with no Final Blow.</summary>
        public bool SkipFinalBlow;
        /// <summary>How long the fight lasts (the daily challenge can shorten it).</summary>
        public float FightSeconds = SimConstants.MatchSeconds;
        public DetRandom Rng;

        [NonSerialized] public List<SimEvent> Events = new List<SimEvent>();

        public bool IsOver => Phase == MatchPhase.Ended;

        /// <summary>Deep copy for client prediction and rollback. Events are not copied.</summary>
        public MatchState Clone()
        {
            var c = (MatchState)MemberwiseClone();
            c.Robots = Array.ConvertAll(Robots, r => r.Clone());
            c.Events = new List<SimEvent>();
            return c;
        }

        public void Emit(SimEvent e) => Events.Add(e);
    }
}
