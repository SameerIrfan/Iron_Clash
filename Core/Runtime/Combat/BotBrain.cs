using System;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    public enum BotDifficulty { Easy, Normal, Hard }

    /// <summary>
    /// How a bot likes to fight (named rivals, see Matchmaking.Rivals). Balanced is the plain bot. A rusher presses in and
    /// boosts, and does not break off when hurt; a flanker works round to the sides and rear; a turtle waits out of reach
    /// while the opponent's weapon is ready, dodges more, and strikes when it has swung.
    /// </summary>
    public enum BotStyle { Balanced, Rusher, Flanker, Turtle }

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
        /// <summary>Off: the bot fights as if no weapon had a trait (to measure what playing to them is worth).</summary>
        public bool PlaysTraits = true;
        /// <summary>How it likes to fight. Balanced leaves the bot exactly as it always was.</summary>
        public BotStyle Style = BotStyle.Balanced;
        /// <summary>Turtle: how much longer it will wait for an opening, and how long it keeps attacking once it goes in.</summary>
        float _patience = TurtlePatience, _commit;
        const float TurtlePatience = 1.1f, TurtleCommit = 1.6f;
        static bool FlankBoost = false;
        /// <summary>Spike Lance: seconds before the bot backs off for another run-up.</summary>
        float _runUpCooldown;
        /// <summary>Rumble: the robot it is going after (-1 none).</summary>
        int _target = -1;
        /// <summary>Rumble: how much it prefers a worn-down robot (metres of distance a full-health one counts as).</summary>
        public static float TargetHealthWeight = 0f;
        /// <summary>The robot it is going after now (in a duel always the opponent; -1 for none).</summary>
        public int Target => _target;

        public BotBrain(int slot, BotDifficulty difficulty, uint seed)
        {
            _slot = slot;
            Difficulty = difficulty;
            _rng = new DetRandom(seed ^ 0xA5A5A5A5u);
        }

        /// <summary>Seconds between decisions. A turtle watches closely and answers a little sooner.</summary>
        float ReactionTime => Difficulty switch
        {
            BotDifficulty.Easy => 0.35f,
            BotDifficulty.Normal => 0.2f,
            _ => 0.08f
        } * (Style == BotStyle.Turtle ? 0.75f : 1f);

        float AttackChance => Difficulty switch
        {
            BotDifficulty.Easy => 0.55f,
            BotDifficulty.Normal => 0.8f,
            _ => 0.95f
        };

        /// <summary>How often a decision plays to the weapon traits, its own and its opponent's (see <see cref="PlayTraits"/>).</summary>
        float TraitPlay => !PlaysTraits ? 0f : Difficulty switch
        {
            BotDifficulty.Easy => 0.25f,
            BotDifficulty.Normal => 0.6f,
            _ => 0.9f
        };

        enum Maneuver { Attack, Circle, Reposition, Flank }

        Maneuver _maneuver = Maneuver.Attack;
        float _maneuverTimer;

        float DodgeChance => Difficulty switch
        {
            BotDifficulty.Easy => 0f,
            BotDifficulty.Normal => 0.3f,
            _ => 0.6f
        } + Style switch { BotStyle.Turtle => 0.3f, BotStyle.Rusher => -0.3f, _ => 0f };

        /// <summary>How often it boosts in from a few metres when lined up.</summary>
        float BoostChance => Style == BotStyle.Rusher ? 0.3f : 0.15f;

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
            switch (Style)
            {
                case BotStyle.Rusher: attack += 0.08f; circle = 0.15f; flank *= 0.5f; break;
                case BotStyle.Flanker: flank += 0.3f; circle = 0.25f; break;
                case BotStyle.Turtle: attack -= 0.05f; break;
            }
            // A shielded front makes going round worth more.
            if (foe.ShieldFor(HitZone.Front) != null) flank += 0.15f;
            // A worn drive (sides) or power pack (rear) is worth working on: more hits there make it fail
            if (Malfunctions.Level(foe, Data.PartSlot.Drive) > 0 || Malfunctions.Level(foe, Data.PartSlot.Power) > 0) flank += 0.15f;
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
            if (Style == BotStyle.Rusher && _maneuver == Maneuver.Attack) _maneuverTimer *= 1.1f;
            if (Style == BotStyle.Flanker && _maneuver == Maneuver.Flank) _maneuverTimer *= 1.5f;
            if (_rng.NextFloat() < 0.5f) _strafeSign = -_strafeSign;
        }

        public InputCmd Think(MatchState s)
        {
            if (s.Phase == MatchPhase.FinalBlow) return FinalBlow(s);
            if (s.Phase != MatchPhase.Fighting) return InputCmd.Idle;
            var self = s.Robots[_slot];
            if (!self.InPlay || self.Disabled) return InputCmd.Idle;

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
            var foe = PickTarget(s, me);
            if (foe == null)
            {
                // Alone in a rumble, waiting for the next robot to drop in: idle towards the middle, clear of the pits
                var home = (-me.Pos).ClampLength(1f) * (me.Pos.Length > 2f ? 0.5f : 0f);
                return new InputCmd(home.X, home.Y, InputButtons.None);
            }
            var to = foe.Pos - me.Pos;
            float dist = to.Length;
            var dir = to.Normalized;

            // Weapon-aware spacing: flamethrowers like to sit at mid range, everything else closes in until it touches
            // (the weapons reach only a little past the robot's own front, as the models show)
            var primary = me.Primary?.Def;
            float touch = Touch(me, foe, dir);
            float preferred = primary != null && primary.Type == WeaponType.Flamethrower ? touch + primary.Range * 0.7f : touch;

            // Pick a maneuver for a short stretch, like a person would: mostly press the attack, sometimes circle
            // for an angle, sometimes break off. Robots steer like tanks and cannot reverse, so while attacking the
            // bot keeps nudging toward the target to stay facing it.
            _maneuverTimer -= ReactionTime;
            if (_maneuverTimer <= 0f) PickManeuver(me, foe);

            Vec2 desired;
            bool flankRun = false; // a flanker on its way round, far enough to boost there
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
                    // A flanker swings wider, so it comes round the target rather than into its front
                    float wide = Style == BotStyle.Flanker ? 1.5f : 0.8f;
                    var spot = foe.Pos - foeFwd * (Hull.Support(foe, -foeFwd) + me.Radius + 0.6f) + foeRight * (_strafeSign * wide);
                    var toSpot = spot - me.Pos;
                    var zone = Simulation.ZoneOf(foe, me.Pos);
                    desired = zone == HitZone.Front || toSpot.Length > 1.2f ? toSpot.Normalized : dir;
                    flankRun = Style == BotStyle.Flanker && zone == HitZone.Front && toSpot.Length > 2.5f;
                    break;
                }
                default:
                    desired = dist > preferred ? dir : dir * 0.15f;
                    if (Style == BotStyle.Turtle && TurtleWaits(me, foe, dist, touch))
                        desired = dist > touch + 1.6f ? dir * 0.35f : dir * 0.05f; // hold off, facing it
                    break;
            }

            _runUpCooldown -= ReactionTime;
            var press = InputButtons.None;   // traits say fire this now
            var hold = InputButtons.None;    // traits say not yet
            bool stand = false;              // traits say stay put, no dodging
            if (_rng.NextFloat() < TraitPlay) desired = PlayTraits(s, me, foe, dir, dist, desired, ref press, ref hold, ref stand);

            // Dodge a wind-up attack that is about to land.
            var foeBurst = foe.Primary;
            if (!stand && foeBurst != null && foeBurst.Winding && Simulation.InReach(foe, me, foeBurst.Def) && _rng.NextFloat() < DodgeChance)
                desired = RotateDir(dir, 95f * _strafeSign);

            desired = AvoidHazards(s, me, desired);
            if (_rng.NextFloat() < 0.02f) _strafeSign = -_strafeSign;

            var buttons = InputButtons.None;
            bool attackRoll = _rng.NextFloat() < AttackChance;
            if (primary != null && attackRoll && Simulation.InReach(me, foe, primary)) buttons |= InputButtons.Primary;
            // A rusher is eager: it swings as the opponent comes near, and a slow weapon can miss
            if (Style == BotStyle.Rusher && primary != null && attackRoll && dist < touch + primary.Range + 0.9f && Facing(me, foe, primary))
                buttons |= InputButtons.Primary;
            foreach (var w in me.AddOnWeapons)
                if (attackRoll && Simulation.InReach(me, foe, w.Def)) { buttons |= InputButtons.Secondary; break; }

            if (Difficulty != BotDifficulty.Easy && dist - touch > 1f && dist - touch < 5f && me.Energy > 40f && _rng.NextFloat() < BoostChance)
            {
                float facing = MathF.Abs(FMath.WrapAngle(to.ToHeading() - me.Heading));
                if (facing < 15f * FMath.Deg2Rad) buttons |= InputButtons.Boost;
            }
            if (flankRun && FlankBoost && me.Energy > 40f && me.BoostCooldown <= 0f && Vec2.Dot(Vec2.FromHeading(me.Heading), desired.Normalized) > 0.95f)
                buttons |= InputButtons.Boost;
            buttons = (buttons | press) & ~hold;

            var move = desired.ClampLength(1f);
            return new InputCmd(move.X, move.Y, buttons);
        }

        /// <summary>
        /// Rumble: who to go after. The nearest; it sticks with the one it has picked unless another is much handier, and turns
        /// on whoever has just hit it. (Preferring worn-down robots made every bot gang up on the two that started, which
        /// already have the hardest rumble: Docs/balance/rumble-report.md.) No random numbers: a duel's
        /// bot draws exactly the numbers it always did.
        /// </summary>
        RobotSim PickTarget(MatchState s, RobotSim me)
        {
            if (s.Rumble == null)
            {
                _target = 1 - _slot;
                return s.Robots[_target];
            }
            RobotSim best = null;
            float bestScore = float.MaxValue;
            foreach (var r in s.Robots)
            {
                if (r == me || !r.InPlay || r.Disabled || r.Team == me.Team) continue;
                float score = Vec2.Distance(r.Pos, me.Pos) + TargetHealthWeight * r.HealthFraction;
                if (r.Slot == _target) score -= 2.5f;
                if (me.LastHitBy == r.Slot && me.SinceHitBy < 2f) score -= 3f;
                if (score < bestScore) { bestScore = score; best = r; }
            }
            _target = best?.Slot ?? -1;
            return best;
        }

        /// <summary>
        /// Turtle: true while it should stay out of reach. It waits while the opponent has a weapon ready to land on it, for
        /// <see cref="TurtlePatience"/> seconds at most, then goes in for <see cref="TurtleCommit"/> seconds. An opponent
        /// that has just swung, is open or is lifted is taken at once.
        /// </summary>
        bool TurtleWaits(RobotSim me, RobotSim foe, float dist, float touch)
        {
            if (_commit > 0f) { _commit -= ReactionTime; return false; }
            bool opening = foe.ExposedTimer > 0f || foe.UnbalanceTimer > 0f || (foe.Primary != null && foe.Primary.Cooldown > 0.5f && !foe.Primary.Winding);
            // Its base weapon would reach us after a short drive in
            bool threat = foe.Primary != null && Hull.InSector(foe.Pos, foe.Heading, foe.Def.Front + foe.Primary.Def.Range + 1.2f,
                foe.Primary.Def.ArcDegrees >= 360f ? FMath.Pi : foe.Primary.Def.ArcDegrees * 0.5f * FMath.Deg2Rad + 0.35f, me.Def, Pose.Of(me));
            // Behind on health it cannot wait: the judges score pressure too
            bool behind = me.HealthFraction < foe.HealthFraction - 0.05f;
            if (opening || behind || _patience <= 0f)
            {
                _commit = TurtleCommit;
                _patience = TurtlePatience;
                return false;
            }
            if (!threat) return false; // nothing to wait for: come on in
            _patience -= ReactionTime;
            return dist < touch + 2.4f;
        }

        /// <summary>The robot's weapon with a trait (base weapon first, then add-ons), and the button that fires it.</summary>
        static WeaponSim WithTrait(RobotSim r, WeaponEffect effect, out InputButtons button)
        {
            button = InputButtons.Primary;
            if (r.Primary != null && r.Primary.Def.Effect == effect) return r.Primary;
            button = InputButtons.Secondary;
            foreach (var w in r.AddOnWeapons)
                if (w.Def.Effect == effect) return w;
            button = InputButtons.None;
            return null;
        }

        /// <summary>True when some weapon of ours will be ready to swing within <paramref name="seconds"/>.</summary>
        static bool CanFollowUp(RobotSim me, float seconds)
        {
            if (me.Primary != null && me.Primary.Cooldown < seconds) return true;
            foreach (var w in me.AddOnWeapons) if (w.Cooldown < seconds) return true;
            return false;
        }

        static bool Ready(WeaponSim w) => w.Cooldown <= 0f && !w.Winding;

        /// <summary>True when the attacker has a weapon ready (or already swinging) with the target in reach.</summary>
        static bool ArmedNow(RobotSim attacker, RobotSim target)
        {
            if (attacker.Primary != null && (attacker.Primary.Cooldown <= 0.1f || attacker.Primary.Winding) && Simulation.InReach(attacker, target, attacker.Primary.Def)) return true;
            foreach (var w in attacker.AddOnWeapons)
                if ((w.Cooldown <= 0.1f || w.Winding) && Simulation.InReach(attacker, target, w.Def)) return true;
            return false;
        }

        /// <summary>True when the target sits inside the weapon's cone, however far away it is.</summary>
        static bool Facing(RobotSim me, RobotSim foe, WeaponDef w)
        {
            if (w.ArcDegrees >= 360f) return true;
            var d = foe.Pos - me.Pos;
            float angle = MathF.Abs(FMath.WrapAngle(d.ToHeading() - me.Heading));
            return angle <= w.ArcDegrees * 0.5f * FMath.Deg2Rad + MathF.Atan2(foe.Radius, MathF.Max(d.Length, 0.01f));
        }

        /// <summary>The distance between centres at which my front meets the opponent (dir points from me to it).</summary>
        static float Touch(RobotSim me, RobotSim foe, Vec2 dir) => me.Def.Front + Hull.Support(foe, -dir);

        /// <summary>How far a robot is from the nearest wall, and which way that wall lies.</summary>
        static float WallGap(ArenaDef arena, RobotSim r, out Vec2 outward)
        {
            float ax = MathF.Abs(r.Pos.X), ay = MathF.Abs(r.Pos.Y);
            outward = ax > ay ? new Vec2(MathF.Sign(r.Pos.X), 0f) : new Vec2(0f, MathF.Sign(r.Pos.Y));
            return arena.HalfSize - r.Radius - MathF.Max(ax, ay);
        }

        /// <summary>
        /// Playing to the weapon traits, like a person who knows the rules would: the ram lines its target up with a wall,
        /// the lance takes a run-up, the hammer swings into an opponent who is winding up or boosting in, the saw stays
        /// on, and anyone follows up a flip or a lift. It also plays around the opponent's trait: it gets off the wall
        /// near a ram, steps aside from a charging lance, backs away while exposed
        /// and does not boost into a waiting hammer.
        /// </summary>
        Vec2 PlayTraits(MatchState s, RobotSim me, RobotSim foe, Vec2 dir, float dist, Vec2 desired,
            ref InputButtons press, ref InputButtons hold, ref bool stand)
        {
            float radii = Touch(me, foe, dir);
            var closing = Vec2.Dot(me.Vel + me.Knock, dir);
            var foeClosing = Vec2.Dot(foe.Vel + foe.Knock, -dir);

            // ---------------------------------------------------------------- the opponent is open: follow up
            if (foe.ExposedTimer > 0f && CanFollowUp(me, foe.ExposedTimer))
            {
                // A flipped robot's next hit lands as a rear hit: get in and hit it with whatever reaches
                desired = dir;
                stand = true;
                if (me.Primary != null && Simulation.InReach(me, foe, me.Primary.Def)) press |= InputButtons.Primary;
                foreach (var w in me.AddOnWeapons)
                    if (Simulation.InReach(me, foe, w.Def)) press |= InputButtons.Secondary;
            }
            if (foe.UnbalanceTimer > 0.3f && _maneuver == Maneuver.Attack && Simulation.ZoneOf(foe, me.Pos) == HitZone.Front)
            {
                // A lifted robot turns slowly: work round toward its side while still hitting it
                desired = RotateDir(dir, 35f * _strafeSign);
            }

            // ---------------------------------------------------------------- our own trait
            var ram = WithTrait(me, WeaponEffect.WallSlam, out _);
            float wallGap = WallGap(s.Arena, foe, out var outward);
            // Near a wall, drive it into that wall; out in the open, herd it outward so each hit moves it wallward
            if (wallGap >= 3.5f) outward = foe.Pos.Length > 1f ? foe.Pos.Normalized : Vec2.Zero;
            if (ram != null && _maneuver != Maneuver.Reposition && outward.Length > 0.5f)
            {
                // Come at the target from the open side so the ram drives it toward the wall
                float along = Vec2.Dot(dir, outward);
                if (along < 0.5f && dist > radii + 1.2f && dist < 7f)
                {
                    var toSpot = foe.Pos - outward * (radii + 1.2f) - me.Pos;
                    // Swing wide of the target on the way round rather than bumping it the wrong way
                    var side = new Vec2(dir.Y, -dir.X);
                    if (Vec2.Dot(side, toSpot) < 0f) side = -side;
                    desired = (toSpot.Normalized + side * 0.3f).Normalized;
                }
                else if (along >= 0.5f)
                {
                    desired = dir;
                    if (wallGap < 3.5f && dist > radii + 1.5f && dist < 6f && me.Energy >= SimConstants.BoostEnergy + 10f &&
                        me.BoostCooldown <= 0f && Facing(me, foe, ram.Def))
                        press |= InputButtons.Boost; // in at speed: the ram and the boost both drive it into the wall
                }
            }

            var lance = WithTrait(me, WeaponEffect.Charge, out var lanceButton);
            if (lance != null && Ready(lance))
            {
                float reach = lance.Def.Range + radii;
                bool fast = closing >= 0.55f * me.Stats.Speed;
                bool soon = dist - MathF.Max(0f, closing) * lance.Def.Windup <= reach && Facing(me, foe, lance.Def);
                if (soon && fast) press |= lanceButton; // strike as it arrives, at full speed
                else if (dist > reach + 1.5f && dist < reach + 3.5f && !fast && _runUpCooldown <= 0f && Facing(me, foe, lance.Def))
                {
                    // Room for a run-up: drive straight in rather than circling
                    _maneuver = Maneuver.Attack;
                    _maneuverTimer = MathF.Max(_maneuverTimer, 0.6f);
                    desired = dir;
                    _runUpCooldown = 1.5f;
                }
                else if (!soon && dist - radii > 0.6f && dist - radii < 4f && closing > 0.3f * me.Stats.Speed && Facing(me, foe, lance.Def) &&
                         me.Energy >= SimConstants.BoostEnergy && me.BoostCooldown <= 0f)
                    press |= InputButtons.Boost; // a boost adds to the charge
            }

            var hammer = WithTrait(me, WeaponEffect.Interrupt, out var hammerButton);
            if (hammer != null && Ready(hammer) && Facing(me, foe, hammer.Def))
            {
                float reach = hammer.Def.Range + radii;
                // Swing into an opponent that is boosting in: the hammer lands as it arrives and stops it dead
                bool incoming = Simulation.Boosting(foe) && foeClosing > 3f && dist > reach && dist - foeClosing * hammer.Def.Windup <= reach;
                // ...or one that has started a slow swing in reach: ours lands first and knocks it out of it
                bool slowSwing = false;
                if (dist <= reach)
                {
                    if (foe.Primary != null && foe.Primary.Winding && foe.Primary.WindupTimer > hammer.Def.Windup) slowSwing = true;
                    foreach (var w in foe.AddOnWeapons) slowSwing |= w.Winding && w.WindupTimer > hammer.Def.Windup;
                }
                if (incoming || slowSwing) press |= hammerButton;
            }

            var saw = WithTrait(me, WeaponEffect.Bite, out _);
            if (saw != null && saw.BiteTime > 0f)
            {
                // The bite grows while the saw stays on: keep pressing in, no wandering off, no dodging
                _maneuver = Maneuver.Attack;
                _maneuverTimer = MathF.Max(_maneuverTimer, 0.5f);
                desired = dir * 0.5f;
                stand = true;
            }

            var claws = WithTrait(me, WeaponEffect.Drain, out _);
            if (claws != null && foe.Energy < 15f)
            {
                // Drained dry: it cannot boost away or fire an energy weapon, so press the attack
                _maneuver = Maneuver.Attack;
                stand = true;
            }

            if (WithTrait(me, WeaponEffect.Gyro, out _) != null && _rng.NextFloat() < 0.5f)
                stand = true; // the blade steadies us: half the time, take the knock instead of dodging it

            // ---------------------------------------------------------------- the opponent's trait
            float gap = dist - radii; // clear space between us, roughly
            if (WithTrait(foe, WeaponEffect.WallSlam, out _) != null && gap < 3f && WallGap(s.Arena, me, out _) < 2.5f)
                desired = (desired + (-me.Pos).Normalized * 1.2f).Normalized; // off the wall before the ram arrives

            if (me.ExposedTimer > 0f && foe.ExposedTimer <= 0f && ArmedNow(foe, me))
            {
                // We are open to a rear hit and it has another weapon ready to land it: step out of reach for a moment
                desired = RotateDir(dir, 150f * _strafeSign);
            }

            var foeLance = WithTrait(foe, WeaponEffect.Charge, out _);
            if (foeLance != null && Ready(foeLance) && !stand && foeClosing > 0.5f * foe.Stats.Speed && gap < 3f && Facing(foe, me, foeLance.Def))
                desired = RotateDir(dir, 90f * _strafeSign); // step out of the narrow lance's line

            var foeHammer = WithTrait(foe, WeaponEffect.Interrupt, out _);
            if (foeHammer != null && Ready(foeHammer) && gap < 3f && Facing(foe, me, foeHammer.Def))
                hold |= InputButtons.Boost; // a boost straight into a waiting hammer gets stopped dead

            return desired;
        }

        Vec2 AvoidHazards(MatchState s, RobotSim me, Vec2 desired)
        {
            if (s.Rumble != null)
            {
                // The pits: keep clear of where the floor will have fallen away in a couple of seconds
                float soon = Rumble.PitWidthAt(s.Rumble, s.FightTime + 2f);
                if (soon > 0f)
                {
                    float margin = Difficulty == BotDifficulty.Easy ? 0.8f : Difficulty == BotDifficulty.Normal ? 1.6f : 2.4f;
                    var look = me.Pos + desired.Normalized * 1.8f;
                    float edge = s.Arena.HalfSize - soon - margin;
                    if (MathF.Max(MathF.Abs(me.Pos.X), MathF.Abs(me.Pos.Y)) > edge || MathF.Max(MathF.Abs(look.X), MathF.Abs(look.Y)) > edge)
                        return ((-me.Pos).Normalized + desired.Normalized * 0.3f).Normalized;
                }
            }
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
