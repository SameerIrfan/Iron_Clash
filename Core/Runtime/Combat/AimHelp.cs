using System;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// Aim help (Ideas.md, a setting for small screens): while the player attacks, a light turn towards the opponent. It only
    /// changes the player's own stick, before the command leaves the phone, so the fight's rules and an online match's server
    /// see an ordinary command; the help can do nothing a steady thumb could not.
    /// <list type="bullet">
    /// <item>Steering: the stick's direction is bent towards the opponent by <see cref="Share"/> of the gap, at most
    /// <see cref="MaxBendDegrees"/>, when the opponent is within <see cref="ConeDegrees"/> of it.</item>
    /// <item>Not steering: a robot already facing within the cone turns to face the opponent, edging forward at
    /// <see cref="Nudge"/> of its speed.</item>
    /// </list>
    /// Only within reach of the longest weapon plus <see cref="ExtraReach"/>, and only while fighting.
    /// </summary>
    public static class AimHelp
    {
        public const float ConeDegrees = 40f, MaxBendDegrees = 20f, Share = 0.6f, ExtraReach = 2f, Nudge = 0.12f;

        public static InputCmd Apply(InputCmd cmd, MatchState s, int slot)
        {
            if (s == null || s.Phase != MatchPhase.Fighting) return cmd;
            if (!cmd.Has(InputButtons.Primary) && !cmd.Has(InputButtons.Secondary)) return cmd;
            var me = s.Robots[slot];
            var foe = Simulation.NearestFoe(s, me);
            if (foe == null || !me.InPlay || me.Disabled || foe.Disabled) return cmd;

            // Nothing to aim with when the button held only fires weapons mounted at the back
            if (!cmd.Has(InputButtons.Primary) && me.AddOnWeapons.Length > 0 && Array.TrueForAll(me.AddOnWeapons, w => w.Def.Rear)) return cmd;

            var to = foe.Pos - me.Pos;
            if (to.Length > me.Def.Front + Reach(me) + ExtraReach + foe.Radius) return cmd;
            float want = to.ToHeading();
            float cone = ConeDegrees * FMath.Deg2Rad;

            var move = new Vec2(cmd.MoveX, cmd.MoveY);
            float mag = MathF.Min(1f, move.Length);
            if (mag < 0.1f)
            {
                if (MathF.Abs(FMath.WrapAngle(want - me.Heading)) > cone) return cmd;
                var at = Vec2.FromHeading(want) * Nudge;
                return new InputCmd(at.X, at.Y, cmd.Buttons);
            }

            float stick = move.ToHeading();
            float gap = FMath.WrapAngle(want - stick);
            if (MathF.Abs(gap) > cone) return cmd;
            float max = MaxBendDegrees * FMath.Deg2Rad;
            float bend = MathF.Max(-max, MathF.Min(max, gap * Share));
            var d = Vec2.FromHeading(stick + bend) * mag;
            return new InputCmd(d.X, d.Y, cmd.Buttons);
        }

        /// <summary>The reach of the robot's longest weapon beyond its front.</summary>
        static float Reach(RobotSim r)
        {
            float reach = r.Primary?.Def.Range ?? 0f;
            foreach (var w in r.AddOnWeapons) if (!w.Def.Rear) reach = MathF.Max(reach, w.Def.Range);
            return reach;
        }
    }
}
