using System;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// Wear and malfunctions. Every hit wears the area it lands on (front: weapon mechanism, sides: drive, rear: power
    /// pack) and the armour a little. An area worn past <see cref="SimConstants.WearDamaged"/> misbehaves and past
    /// <see cref="SimConstants.WearFailing"/> it is failing:
    /// <list type="bullet">
    /// <item>Drive: slower, pulls to the side that was hit; failing, a wheel or track locks for a moment and the robot slews.</item>
    /// <item>Weapon mechanism: slower wind-up and cooldown; failing, strikes can jam and continuous weapons stutter.</item>
    /// <item>Power pack: energy comes back slower and boosts cost more; failing, the power cuts out for a moment.</item>
    /// <item>Armour: plates hang loose, so less protection; failing, the robot is also knocked about more.</item>
    /// </list>
    /// The moments are picked from the tick and the robot, never from shared random state, so a predicted copy of the
    /// match plays them exactly as the server does. Wear carries over between matches like damage (half of it), on the
    /// parts themselves, until the area is repaired in the workshop.
    /// </summary>
    public static class Malfunctions
    {
        /// <summary>0 working, 1 damaged, 2 failing.</summary>
        public static int Level(float wear) => wear >= SimConstants.WearFailing ? 2 : wear >= SimConstants.WearDamaged ? 1 : 0;

        public static int Level(RobotSim r, PartSlot slot) => Level(r.Wear[(int)slot]);

        public static PartSlot AreaOf(HitZone zone) => zone == HitZone.Front ? PartSlot.Weapon : zone == HitZone.Side ? PartSlot.Drive : PartSlot.Power;

        /// <summary>The area a level event is about.</summary>
        public static PartSlot AreaOf(Malfunction m) => (PartSlot)((int)m % 4);

        // ---------------------------------------------------------------- wear

        /// <summary>Wears the area a hit landed on, and the armour. <paramref name="from"/> is where the blow came from.</summary>
        internal static void AddWear(MatchState s, RobotSim r, HitZone zone, float dealt, Vec2 from)
        {
            if (dealt <= 0f || r.MaxHealth <= 0f) return;
            float w = dealt / r.MaxHealth * SimConstants.WearPerHealth;
            var area = AreaOf(zone);
            if (area == PartSlot.Drive && Level(r, PartSlot.Drive) == 0)
            {
                // The drive pulls toward the side that keeps getting hit (its wheels or track are the bent ones)
                var right = new Vec2(MathF.Cos(r.Heading), -MathF.Sin(r.Heading));
                r.DriveSide = Vec2.Dot(from - r.Pos, right) >= 0f ? 1f : -1f;
            }
            Wear(s, r, area, w);
            Wear(s, r, PartSlot.Armour, w * SimConstants.ArmourWearShare);
        }

        /// <summary>Undirected damage (fire, hazards): fire cooks the power pack, the floor wrecks the drive.</summary>
        internal static void AddWear(MatchState s, RobotSim r, PartSlot area, float dealt)
        {
            if (dealt <= 0f || r.MaxHealth <= 0f) return;
            Wear(s, r, area, dealt / r.MaxHealth * SimConstants.WearPerHealth * 0.5f);
        }

        static void Wear(MatchState s, RobotSim r, PartSlot area, float amount)
        {
            int i = (int)area;
            int before = Level(r.Wear[i]);
            r.Wear[i] = MathF.Min(1f, r.Wear[i] + amount * r.WearRate[i]);
            int after = Level(r.Wear[i]);
            if (after > before)
                s.Emit(new SimEvent { Type = SimEventType.Malfunction, Robot = r.Slot, Amount = (float)(after == 2 ? Malfunction.WeaponFailing + i : Malfunction.WeaponDamaged + i), Position = r.Pos });
        }

        // ---------------------------------------------------------------- moments

        /// <summary>A number in [0, 1) fixed by the tick, the robot and what is being rolled.</summary>
        static float Roll(MatchState s, RobotSim r, uint salt)
        {
            uint x = (uint)s.Tick * 2654435761u ^ (uint)(r.Slot + 1) * 40503u ^ salt * 2246822519u;
            x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16;
            return (x >> 8) * (1f / 16777216f);
        }

        /// <summary>Something that happens on average once every <paramref name="seconds"/>.</summary>
        static bool Every(MatchState s, RobotSim r, uint salt, float seconds) => Roll(s, r, salt) < SimConstants.Dt / seconds;

        /// <summary>Runs the timers and starts new stalls, cut-outs and stutters. Once per tick, before driving.</summary>
        internal static void Tick(MatchState s, RobotSim r)
        {
            r.StallTimer = MathF.Max(0f, r.StallTimer - SimConstants.Dt);
            r.PowerCutTimer = MathF.Max(0f, r.PowerCutTimer - SimConstants.Dt);
            r.WeaponCutTimer = MathF.Max(0f, r.WeaponCutTimer - SimConstants.Dt);
            if (r.Disabled) return;

            if (Level(r, PartSlot.Drive) == 2 && r.StallTimer <= 0f && r.Vel.Length > 0.5f && Every(s, r, 11u, 3.5f))
            {
                r.StallTimer = 0.45f;
                s.Emit(new SimEvent { Type = SimEventType.Malfunction, Robot = r.Slot, Amount = (float)Malfunction.Stall, Position = r.Pos });
            }
            if (Level(r, PartSlot.Power) == 2 && r.PowerCutTimer <= 0f && Every(s, r, 23u, 4.5f))
            {
                r.PowerCutTimer = 0.55f;
                s.Emit(new SimEvent { Type = SimEventType.Malfunction, Robot = r.Slot, Amount = (float)Malfunction.PowerCut, Position = r.Pos });
            }
            int weapon = Level(r, PartSlot.Weapon);
            bool running = r.Primary != null && r.Primary.Def.Mode == DamageMode.Continuous && (r.PrevButtons & InputButtons.Primary) != 0;
            if (weapon == 2 && running && r.WeaponCutTimer <= 0f && Every(s, r, 37u, 2.5f))
            {
                r.WeaponCutTimer = 0.4f;
                s.Emit(new SimEvent { Type = SimEventType.Malfunction, Robot = r.Slot, Amount = (float)Malfunction.WeaponCut, Position = r.Pos });
            }
        }

        // ---------------------------------------------------------------- effects

        public static bool PowerCut(RobotSim r) => r.PowerCutTimer > 0f;

        /// <summary>Top speed share left by the drive.</summary>
        public static float SpeedScale(RobotSim r) => Level(r, PartSlot.Drive) switch { 2 => 0.8f, 1 => 0.9f, _ => 1f };

        /// <summary>How hard the drive pulls to one side while moving (radians per second at full speed), signed.</summary>
        public static float Pull(RobotSim r) => r.DriveSide * Level(r, PartSlot.Drive) switch { 2 => 0.6f, 1 => 0.3f, _ => 0f };

        /// <summary>A locked wheel or track: the robot slews toward the side of the bad drive and barely moves on.</summary>
        public static float StallTurn(RobotSim r) => r.StallTimer > 0f ? r.DriveSide * 2.4f : 0f;

        public static float WindupScale(RobotSim r, WeaponSim w) => w != r.Primary ? 1f : Level(r, PartSlot.Weapon) switch { 2 => 1.6f, 1 => 1.3f, _ => 1f };

        public static float CooldownScale(RobotSim r, WeaponSim w) => w != r.Primary ? 1f : Level(r, PartSlot.Weapon) switch { 2 => 1.3f, 1 => 1.12f, _ => 1f };

        /// <summary>Whether a strike of the base weapon jams instead of landing (failing mechanism, one strike in three).</summary>
        internal static bool Jams(MatchState s, RobotSim r, WeaponSim w) => w == r.Primary && Level(r, PartSlot.Weapon) == 2 && Roll(s, r, 51u) < 0.33f;

        /// <summary>The base weapon's continuous drive has stopped for a moment.</summary>
        public static bool WeaponCut(RobotSim r, WeaponSim w) => w == r.Primary && r.WeaponCutTimer > 0f;

        public static float RegenScale(RobotSim r) => r.RegenScale * Level(r, PartSlot.Power) switch { 2 => 0.35f, 1 => 0.65f, _ => 1f };

        public static float BoostCostScale(RobotSim r) => Level(r, PartSlot.Power) >= 1 ? 1.25f : 1f;

        public static float ArmourScale(RobotSim r) => Level(r, PartSlot.Armour) switch { 2 => 0.55f, 1 => 0.8f, _ => 1f };

        public static float StabilityScale(RobotSim r) => Level(r, PartSlot.Armour) == 2 ? 0.75f : 1f;
    }
}
