using System;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    public enum BotDifficulty { Easy, Normal, Hard }

    /// <summary>
    /// AI opponent. Produces the same InputCmd a player would, so it plugs into Practice mode,
    /// bot backfill and automated balance runs without special cases.
    /// </summary>
    public sealed class BotBrain
    {
        public readonly BotDifficulty Difficulty;
        readonly int _slot;
        DetRandom _rng;
        float _decisionTimer;
        InputCmd _current;
        float _strafeSign = 1f;
        float _finalBlowTarget = -1f;

        public BotBrain(int slot, BotDifficulty difficulty, uint seed)
        {
            _slot = slot;
            Difficulty = difficulty;
            _rng = new DetRandom(seed ^ 0xA5A5A5A5u);
        }

        float ReactionTime => Difficulty switch
        {
            BotDifficulty.Easy => 0.35f,
            BotDifficulty.Normal => 0.2f,
            _ => 0.08f
        };

        float AttackChance => Difficulty switch
        {
            BotDifficulty.Easy => 0.55f,
            BotDifficulty.Normal => 0.8f,
            _ => 0.95f
        };

        enum Maneuver { Attack, Circle, Reposition, Flank }

        Maneuver _maneuver = Maneuver.Attack;
        float _maneuverTimer;

        float DodgeChance => Difficulty switch
        {
            BotDifficulty.Easy => 0f,
            BotDifficulty.Normal => 0.3f,
            _ => 0.6f
        };

        /// <summary>How often a bot goes round to its target's side or rear, where hits do more damage.</summary>
        float FlankChance => Difficulty switch
        {
            BotDifficulty.Easy => 0f,
            BotDifficulty.Normal => 0.2f,
            _ => 0.35f
        };

        void PickManeuver(RobotSim me, RobotSim foe)
        {
            float attack = Difficulty switch { BotDifficulty.Easy => 0.5f, BotDifficulty.Normal => 0.6f, _ => 0.7f };
            float circle = 0.2f;
            float flank = FlankChance;
            // A shielded front makes going round worth more.
            if (foe.ShieldFor(HitZone.Front) != null) flank += 0.15f;
            // Wounded bots that are behind on health break off more often.
            if (me.HealthFraction < 0.3f && foe.HealthFraction > me.HealthFraction) attack -= 0.2f;
            float roll = _rng.NextFloat();
            if (roll < flank) _maneuver = Maneuver.Flank;
            else
            {
                roll = _rng.NextFloat();
                _maneuver = roll < attack ? Maneuver.Attack : (roll < attack + circle ? Maneuver.Circle : Maneuver.Reposition);
            }
            _maneuverTimer = _maneuver == Maneuver.Attack ? _rng.Range(1.0f, 2.2f) :
                             _maneuver == Maneuver.Flank ? _rng.Range(1.2f, 2.0f) : _rng.Range(0.4f, 1.0f);
            if (_rng.NextFloat() < 0.5f) _strafeSign = -_strafeSign;
        }

        public InputCmd Think(MatchState s)
        {
            if (s.Phase == MatchPhase.FinalBlow) return FinalBlow(s);
            if (s.Phase != MatchPhase.Fighting) return InputCmd.Idle;

            _decisionTimer -= SimConstants.Dt;
            if (_decisionTimer > 0f)
            {
                // Hold movement, but release one-shot buttons so presses register as new presses.
                var held = _current;
                held.Buttons &= ~InputButtons.Boost;
                return held;
            }
            _decisionTimer = ReactionTime;
            _current = Decide(s);
            return _current;
        }

        InputCmd Decide(MatchState s)
        {
            var me = s.Robots[_slot];
            var foe = s.Robots[1 - _slot];
            var to = foe.Pos - me.Pos;
            float dist = to.Length;
            var dir = to.Normalized;

            // Weapon-aware spacing: flamethrowers like to sit at mid range, everything else closes in.
            var primary = me.Primary?.Def;
            float preferred = primary != null && primary.Type == WeaponType.Flamethrower
                ? me.Radius + foe.Radius + primary.Range * 0.7f
                : me.Radius + foe.Radius + 0.3f;

            // Pick a maneuver for a short stretch, like a person would: mostly press the attack, sometimes circle
            // for an angle, sometimes break off. Robots steer like tanks and cannot reverse, so while attacking the
            // bot keeps nudging toward the target to stay facing it.
            _maneuverTimer -= ReactionTime;
            if (_maneuverTimer <= 0f) PickManeuver(me, foe);

            Vec2 desired;
            switch (_maneuver)
            {
                case Maneuver.Circle:
                    desired = RotateDir(dir, 75f * _strafeSign) * 0.8f;
                    break;
                case Maneuver.Reposition:
                    desired = RotateDir(dir, 140f * _strafeSign);
                    break;
                case Maneuver.Flank:
                {
                    // Head for a point beside and behind the target, then turn in: rear hits do the most damage.
                    var foeFwd = Vec2.FromHeading(foe.Heading);
                    var foeRight = new Vec2(foeFwd.Y, -foeFwd.X);
                    var spot = foe.Pos - foeFwd * (foe.Radius + me.Radius + 0.6f) + foeRight * (_strafeSign * 0.8f);
                    var toSpot = spot - me.Pos;
                    var zone = Simulation.ZoneOf(foe, me.Pos);
                    desired = zone == HitZone.Front || toSpot.Length > 1.2f ? toSpot.Normalized : dir;
                    break;
                }
                default:
                    desired = dist > preferred ? dir : dir * 0.15f;
                    break;
            }

            // Dodge a wind-up attack that is about to land.
            var foeBurst = foe.Primary;
            if (foeBurst != null && foeBurst.Winding && Simulation.InReach(foe, me, foeBurst.Def) && _rng.NextFloat() < DodgeChance)
                desired = RotateDir(dir, 95f * _strafeSign);

            desired = AvoidHazards(s, me, desired);
            if (_rng.NextFloat() < 0.02f) _strafeSign = -_strafeSign;

            var buttons = InputButtons.None;
            bool attackRoll = _rng.NextFloat() < AttackChance;
            if (primary != null && attackRoll && Simulation.InReach(me, foe, primary)) buttons |= InputButtons.Primary;
            foreach (var w in me.AddOnWeapons)
                if (attackRoll && Simulation.InReach(me, foe, w.Def)) { buttons |= InputButtons.Secondary; break; }

            if (Difficulty != BotDifficulty.Easy && dist > 3f && dist < 7f && me.Energy > 40f && _rng.NextFloat() < 0.15f)
            {
                float facing = MathF.Abs(FMath.WrapAngle(to.ToHeading() - me.Heading));
                if (facing < 15f * FMath.Deg2Rad) buttons |= InputButtons.Boost;
            }

            var move = desired.ClampLength(1f);
            return new InputCmd(move.X, move.Y, buttons);
        }

        Vec2 AvoidHazards(MatchState s, RobotSim me, Vec2 desired)
        {
            // Look ahead along the intended path; steer toward the arena centre if a hazard is live or about to be.
            var ahead = me.Pos + desired.Normalized * 1.8f;
            foreach (var h in s.Arena.Hazards)
            {
                var phase = h.PhaseAt(s.FightTime);
                bool dangerous = phase == HazardPhase.Active || phase == HazardPhase.Warning ||
                                 (Difficulty == BotDifficulty.Hard && h.SecondsUntilActive(s.FightTime) < 1.5f);
                if (!dangerous) continue;
                if (h.Contains(me.Pos, me.Radius, s.Arena.HalfSize) || h.Contains(ahead, me.Radius, s.Arena.HalfSize))
                {
                    if (Difficulty == BotDifficulty.Easy && _rng.NextFloat() < 0.4f) continue; // easy bots get caught sometimes
                    var toCentre = (-me.Pos).Normalized;
                    return (toCentre + desired * 0.3f).Normalized;
                }
            }
            return desired;
        }

        InputCmd FinalBlow(MatchState s)
        {
            if (s.Winner != _slot) return InputCmd.Idle;
            if (_finalBlowTarget < 0f)
            {
                // Aim for the centre of the bar with an error that depends on difficulty.
                float error = Difficulty switch { BotDifficulty.Easy => 0.25f, BotDifficulty.Normal => 0.12f, _ => 0.05f };
                _finalBlowTarget = 0.5f + _rng.Range(-error, error);
            }
            if (s.FinalBlowElapsed < SimConstants.FinalBlowInputDelay) return InputCmd.Idle;
            float marker = FinalBlowJudge.MarkerAt(s.FinalBlowElapsed);
            return MathF.Abs(marker - _finalBlowTarget) < 0.03f
                ? new InputCmd(0, 0, InputButtons.FinalBlowTap)
                : InputCmd.Idle;
        }

        static Vec2 RotateDir(Vec2 v, float degrees)
        {
            float h = v.ToHeading() + degrees * FMath.Deg2Rad;
            return Vec2.FromHeading(h) * v.Length;
        }
    }
}
