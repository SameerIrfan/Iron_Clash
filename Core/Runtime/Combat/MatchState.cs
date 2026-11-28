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
        public const float FinalBlowSeconds = 3f;
        /// <summary>Taps earlier than this in the Final Blow window are ignored (intro camera move).</summary>
        public const float FinalBlowInputDelay = 0.3f;
        public const float BoostEnergy = 20f;
        public const float BoostCooldown = 4f;
        public const float EnergyRegenPerSecond = 15f;
        /// <summary>After a stun ends, the robot cannot be stunned again for this long (no stun-locks).</summary>
        public const float StunImmunitySeconds = 1.0f;
        /// <summary>Add-on weapons are smaller, auxiliary versions: they deal this share of the full weapon's damage and effects.</summary>
        public const float AddOnWeaponDamage = 0.42f;
        /// <summary>Top speed lost per add-on weapon by weight class (Light, Medium, Heavy).</summary>
        public static readonly float[] AddOnWeaponSpeedPenalty = { 0.02f, 0.04f, 0.06f };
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

        /// <summary>The standard loadout: the robot's own base weapon plus the given add-ons.</summary>
        public static RobotLoadout For(RobotDef robot, params AddOnDef[] addOns) => new RobotLoadout
        {
            Robot = robot,
            Primary = GameData.BaseWeapon(robot),
            AddOns = new List<AddOnDef>(addOns),
        };
    }

    [Serializable]
    public sealed class ShieldSim
    {
        public ShieldDef Def;
        public float Health;
        public bool Broken => Health <= 0f;

        public ShieldSim Clone() => (ShieldSim)MemberwiseClone();
    }

    [Serializable]
    public sealed class WeaponSim
    {
        public WeaponDef Def;
        public float DamageMultiplier = 1f;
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

        public WeaponSim Clone() => (WeaponSim)MemberwiseClone();
    }

    [Serializable]
    public sealed class RobotSim
    {
        // Fixed for the match
        public int Slot;
        public RobotDef Def;
        public RobotStats Stats;
        public float MaxHealth;
        public WeaponSim Primary;
        /// <summary>Add-on weapons (0 to 2). They all fire on the Secondary button.</summary>
        public WeaponSim[] AddOnWeapons = Array.Empty<WeaponSim>();
        /// <summary>Shield add-ons (0 to 2), each covering some hit zones.</summary>
        public ShieldSim[] Shields = Array.Empty<ShieldSim>();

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
        public float BoostCooldown;
        public bool Disabled;
        public InputButtons PrevButtons;
        public float HazardEventTimer;

        // Match statistics (GDD 9.4)
        public float DamageDealt;
        public float DamageTaken;
        public float EnvironmentDamageTaken;
        public float PressureTime;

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
            c.Primary = Primary?.Clone();
            c.AddOnWeapons = Array.ConvertAll(AddOnWeapons, w => w.Clone());
            c.Shields = Array.ConvertAll(Shields, sh => sh.Clone());
            return c;
        }
    }

    public enum MatchPhase { Countdown, Fighting, FinalBlow, Ended }

    public enum WinReason { None, Destroyed, Timeout, Draw, Forfeit }

    public enum SimEventType
    {
        WeaponSwing, WeaponHit, ContinuousHit, Collision, HazardHit, HazardWarning,
        Boost, Stunned, Disabled, FinalBlowStart, FinalBlowResult, MatchEnd, ShieldBroken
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
        public WinReason Reason;
        public FinalBlowRating FinalBlow;
        public DetRandom Rng;

        [NonSerialized] public List<SimEvent> Events = new List<SimEvent>();

        public bool IsOver => Phase == MatchPhase.Ended;

        /// <summary>Deep copy for client prediction and rollback. Events are not copied.</summary>
        public MatchState Clone()
        {
            var c = (MatchState)MemberwiseClone();
            c.Robots = new[] { Robots[0].Clone(), Robots[1].Clone() };
            c.Events = new List<SimEvent>();
            return c;
        }

        public void Emit(SimEvent e) => Events.Add(e);
    }
}
