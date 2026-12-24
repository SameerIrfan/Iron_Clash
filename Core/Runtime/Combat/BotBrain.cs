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

        // A weapon mounted at the back: how close the opponent must be for the bot to keep its tail on it, and how fast it creeps
        // away meanwhile. It never turns round just to use one: hits from behind hurt it half as much again, and bots that did
        // lost most of their fights.
        const float TailRoom = 1f, TailSpeed = 0.2f;

        /// <summary>It has a weapon at its back that could strike now.</summary>
        static bool TailReady(RobotSim me)
        {
            foreach (var w in me.AddOnWeapons)
                if (w.Def.Rear && w.Cooldown <= 0.4f && me.Energy >= w.Def.EnergyCost * (w.Def.Mode == DamageMode.Burst ? 1f : 0.5f)) return true;
            return false;
        }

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
            if (s.Rumble?.Hill != null && GoForHill(s, me, foe, out var hillCmd)) return hillCmd;
            if (s.Rumble?.Push != null) return Shove(s, me, foe);
            if (s.Rumble?.Team != null && GoRescue(s, me, foe, out var rescueCmd)) return rescueCmd;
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
                    // With a weapon at its back it does not run: it turns its tail to the opponent and lets it come
                    if (TailReady(me) && dist - touch < TailRoom) desired = dir * -TailSpeed;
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

            // An opponent that has got right behind it meets the weapon there: it stays tail on instead of turning round, as long
            // as the opponent's own weapon is not ready to strike
            if (_maneuver != Maneuver.Flank && TailReady(me) && dist - touch < TailRoom &&
                Vec2.Dot(Vec2.FromHeading(me.Heading), dir) < -0.7f && (foe.Primary == null || foe.Primary.Cooldown > 0.2f))
                desired = dir * -TailSpeed;

            _runUpCooldown -= ReactionTime;
            var press = InputButtons.None;   // traits say fire this now
            var hold = InputButtons.None;    // traits say not yet
            bool stand = false;              // traits say stay put, no dodging
            bool plays = _rng.NextFloat() < TraitPlay;
            // A saw that is biting is worth staying on, with the button held: only a beginner wanders off it or lets go
            plays |= PlaysTraits && Difficulty != BotDifficulty.Easy && (WithTrait(me, WeaponEffect.Bite, out _)?.BiteTime ?? 0f) > 0f;
            if (plays) desired = PlayTraits(s, me, foe, dir, dist, desired, ref press, ref hold, ref stand);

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
            // A saw or a blade costs nothing to run: past beginner it is kept running from just before it touches
            if (Difficulty != BotDifficulty.Easy)
            {
                if (Runs(me.Primary) && Near(me, foe, primary, dist - touch)) buttons |= InputButtons.Primary;
                bool all = me.AddOnWeapons.Length > 0, any = false;
                foreach (var w in me.AddOnWeapons) { all &= Runs(w); any |= Near(me, foe, w.Def, dist - touch); }
                if (all && any) buttons |= InputButtons.Secondary; // one button fires both: never waste a hammer's swing on it
            }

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
            var hill = s.Rumble.Hill;
            foreach (var r in s.Robots)
            {
                if (r == me || !r.InPlay || r.Disabled || r.Team == me.Team) continue;
                float score = Vec2.Distance(r.Pos, me.Pos) + TargetHealthWeight * r.HealthFraction;
                // King of the Hill: whoever is on (or nearly on) the hill matters; the rest can wait
                if (hill != null && Vec2.Distance(r.Pos, s.HillAt) > hill.Radius + HillReach) score += 8f;
                if (s.Rumble.Team != null && ByTheDown(s, r)) score -= 3f; // stop their rescue, or clear the way for ours
                if (r.Slot == _target) score -= 2.5f;
                if (me.LastHitBy == r.Slot && me.SinceHitBy < 2f) score -= 3f;
                if (score < bestScore) { bestScore = score; best = r; }
            }
            _target = best?.Slot ?? -1;
            return best;
        }

        /// <summary>King of the Hill: how far outside the ring a robot still counts as fighting for it (metres).</summary>
        const float HillReach = 2.5f;

        /// <summary>
        /// King of the Hill: true (with the command) when the bot should make for the ring rather than fight where it is: it
        /// is off the ring and its target is not fighting for it, nor has just hit it. A bot that is not Easy heads for the
        /// next spot once it is shown. On the ring with nobody to fight, it sits in the middle. It still swings at anything in
        /// reach on the way.
        /// </summary>
        bool GoForHill(MatchState s, RobotSim me, RobotSim foe, out InputCmd cmd)
        {
            cmd = InputCmd.Idle;
            var hill = s.Rumble.Hill;
            var goal = Hill.Moving(s) && Difficulty != BotDifficulty.Easy && s.HillMoveAt - s.FightTime < 3f ? s.HillNext : s.HillAt;
            float mine = Vec2.Distance(me.Pos, goal);
            bool revenge = foe != null && me.LastHitBy == foe.Slot && me.SinceHitBy < 1.5f;
            bool contest = foe != null && Vec2.Distance(foe.Pos, s.HillAt) <= hill.Radius + HillReach;
            if (revenge || (contest && goal.Equals(s.HillAt))) return false; // fight for it
            if (mine < hill.Radius * 0.45f && foe != null && Vec2.Distance(foe.Pos, me.Pos) < 3.5f) return false; // on it, and someone is coming
            Vec2 desired = mine > hill.Radius * 0.35f ? (goal - me.Pos).Normalized : Vec2.Zero;
            if (desired.Length > 0f) desired = AvoidHazards(s, me, desired);
            var buttons = InputButtons.None;
            if (foe != null && _rng.NextFloat() < AttackChance)
            {
                if (me.Primary != null && Simulation.InReach(me, foe, me.Primary.Def)) buttons |= InputButtons.Primary;
                foreach (var w in me.AddOnWeapons)
                    if (Simulation.InReach(me, foe, w.Def)) { buttons |= InputButtons.Secondary; break; }
            }
            // A long way off and lined up: boost there
            if (Difficulty != BotDifficulty.Easy && mine > 7f && me.Energy > 50f && desired.Length > 0f
                && Vec2.Dot(Vec2.FromHeading(me.Heading), desired) > 0.97f && _rng.NextFloat() < BoostChance)
                buttons |= InputButtons.Boost;
            var move = desired.ClampLength(1f);
            cmd = new InputCmd(move.X, move.Y, buttons);
            return true;
        }

        /// <summary>Team Brawl: true when an opponent stands beside a robot that is down, its own team's or ours.</summary>
        static bool ByTheDown(MatchState s, RobotSim foe)
        {
            foreach (var d in s.Robots)
                if (TeamBrawl.Down(s, d) && Vec2.Distance(d.Pos, foe.Pos) <= s.Rumble.Team.RescueReach) return true;
            return false;
        }

        /// <summary>Team Brawl: how long a team-mate has been down (seconds), to stop two bots both waiting for the other to go.</summary>
        float _downFor;

        /// <summary>
        /// Team Brawl: true (with the command) when the bot should see to a team-mate that is down rather than fight. The
        /// nearest free team-mate goes; the others keep fighting, unless nobody has come after a few seconds. It fights
        /// instead while an opponent is beside the wreck (the work stands still) or on its own tail, and an Easy bot only
        /// goes when nobody is close to it. Beside the wreck it stays put, faces the nearest opponent and swings at anything
        /// in reach; nearly done, it finishes the job whatever happens.
        /// </summary>
        bool GoRescue(MatchState s, RobotSim me, RobotSim foe, out InputCmd cmd)
        {
            cmd = InputCmd.Idle;
            var team = s.Rumble.Team;
            RobotSim down = null;
            float mine = float.MaxValue;
            foreach (var r in s.Robots)
            {
                if (r.Team != me.Team || !TeamBrawl.Down(s, r)) continue;
                float d = Vec2.Distance(r.Pos, me.Pos) - 4f * r.RescueWork; // one half done first
                if (d < mine) { mine = d; down = r; }
            }
            if (down == null) { _downFor = 0f; return false; }
            _downFor += ReactionTime;
            mine = Vec2.Distance(down.Pos, me.Pos);
            bool there = mine <= team.RescueReach * 0.85f;
            bool finishing = there && down.RescueWork > 0.6f;
            foreach (var r in s.Robots)
            {
                if (r == me || r.Team != me.Team || !r.InPlay || r.Disabled) continue;
                float theirs = Vec2.Distance(r.Pos, down.Pos);
                if (theirs <= team.RescueReach && !there) return false; // somebody is on it
                if (_downFor < 4f && theirs < mine - 0.5f) return false; // somebody is nearer
            }
            if (TeamBrawl.Beside(s, down, false) > 0) return false; // clear them off first (PickTarget goes for them)
            float gap = foe != null ? Vec2.Distance(foe.Pos, me.Pos) : float.MaxValue;
            if (!finishing)
            {
                if (Difficulty == BotDifficulty.Easy && gap < 5f) return false;
                if (foe != null && me.LastHitBy == foe.Slot && me.SinceHitBy < 1.2f && gap < 3.5f) return false; // under attack
            }

            Vec2 desired;
            if (there) desired = foe != null && gap < 9f ? (foe.Pos - me.Pos).Normalized * 0.12f : Vec2.Zero;
            else desired = AvoidHazards(s, me, (down.Pos - me.Pos).Normalized);
            var buttons = InputButtons.None;
            if (foe != null && _rng.NextFloat() < AttackChance)
            {
                if (me.Primary != null && Simulation.InReach(me, foe, me.Primary.Def)) buttons |= InputButtons.Primary;
                foreach (var w in me.AddOnWeapons)
                    if (Simulation.InReach(me, foe, w.Def)) { buttons |= InputButtons.Secondary; break; }
            }
            // A long way off and lined up: boost there
            if (Difficulty != BotDifficulty.Easy && mine > 7f && me.Energy > 50f && desired.Length > 0f
                && Vec2.Dot(Vec2.FromHeading(me.Heading), desired.Normalized) > 0.97f && _rng.NextFloat() < BoostChance)
                buttons |= InputButtons.Boost;
            var move = desired.ClampLength(1f);
            cmd = new InputCmd(move.X, move.Y, buttons);
            return true;
        }

        /// <summary>
        /// Push Out: nothing hurts, so the only aim is to put the target over the edge. The bot gets round to the target's
        /// middle side (between it and the platform's centre), then drives through it toward the nearest edge and boosts into
        /// it from close in; it swings anything in reach, since every blow pushes. Off the middle line it keeps clear of the
        /// edge itself, and a bot that is not Easy steps aside from a robot charging at it near the edge.
        /// </summary>
        InputCmd Shove(MatchState s, RobotSim me, RobotSim foe)
        {
            float myGap = PushOut.EdgeGap(s, me.Pos);
            float safe = Difficulty == BotDifficulty.Easy ? 1.2f : Difficulty == BotDifficulty.Normal ? 1.8f : 2.3f;
            var toMiddle = me.Pos.Length > 0.3f ? (-me.Pos).Normalized : Vec2.Zero;
            if (foe == null)
                return new InputCmd(toMiddle.X * 0.6f, toMiddle.Y * 0.6f, InputButtons.None);

            var to = foe.Pos - me.Pos;
            float dist = to.Length;
            var dir = to.Normalized;
            float touch = Touch(me, foe, dir);
            var outward = PushOut.Outward(foe.Pos);
            float lined = Vec2.Dot(dir, outward); // 1: we are right behind it, pushing it straight off
            var buttons = InputButtons.None;
            Vec2 desired;

            // Being charged near the edge: get out of the way (the charger may go over instead)
            float foeClosing = Vec2.Dot(foe.Vel + foe.Knock, -dir);
            if (Difficulty != BotDifficulty.Easy && myGap < safe + 1f && foeClosing > 3f && dist < touch + 3f && _rng.NextFloat() < DodgeChance + 0.3f)
            {
                desired = RotateDir(dir, 90f * _strafeSign);
                if (PushOut.EdgeGap(s, me.Pos + desired.Normalized * 1.5f) < myGap) desired = -desired; // aside, but not off
            }
            else if (myGap < safe && Vec2.Dot(dir, toMiddle) < 0.3f)
            {
                // Too near the edge, and the target is not between us and the middle: back to safety
                desired = toMiddle;
            }
            else if (Difficulty != BotDifficulty.Easy && lined < 0.55f && dist > touch + 0.6f)
            {
                // Get round to its middle side first, swinging wide of it on the way
                var spot = foe.Pos - outward * (touch + 1.1f);
                var toSpot = spot - me.Pos;
                desired = toSpot.Normalized;
                if (Vec2.Dot(desired, dir) > 0.8f && dist < toSpot.Length + 0.5f) desired = RotateDir(dir, 70f * _strafeSign);
                if (PushOut.EdgeGap(s, me.Pos + desired.Normalized * 1.5f) < safe * 0.6f) desired = (desired.Normalized + toMiddle).Normalized;
            }
            else
            {
                // In line (or Easy): drive through it, aiming a little toward its edge
                desired = (dir + outward * (Difficulty == BotDifficulty.Easy ? 0f : 0.35f)).Normalized;
                float facing = MathF.Abs(FMath.WrapAngle(to.ToHeading() - me.Heading));
                if (dist - touch < 3.2f && facing < 18f * FMath.Deg2Rad && me.BoostCooldown <= 0f
                    && me.Energy >= SimConstants.BoostEnergy && _rng.NextFloat() < BoostChance * (Difficulty == BotDifficulty.Easy ? 1f : 2.5f))
                    buttons |= InputButtons.Boost;
            }

            if (_rng.NextFloat() < AttackChance)
            {
                if (me.Primary != null && Simulation.InReach(me, foe, me.Primary.Def)) buttons |= InputButtons.Primary;
                foreach (var w in me.AddOnWeapons)
                    if (Simulation.InReach(me, foe, w.Def)) { buttons |= InputButtons.Secondary; break; }
            }
            if (_rng.NextFloat() < 0.02f) _strafeSign = -_strafeSign;
            var move = desired.ClampLength(1f);
            return new InputCmd(move.X, move.Y, buttons);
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

        /// <summary>A weapon that cuts for as long as its button is held, at no cost.</summary>
        static bool Runs(WeaponSim w) => w != null && w.Def.Mode == DamageMode.Continuous && w.Def.EnergyCost <= 0f;
        static bool Near(RobotSim me, RobotSim foe, WeaponDef w, float gap) => gap < w.Range + 0.6f && Facing(me, foe, w);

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
            float angle = MathF.Abs(FMath.WrapAngle(d.ToHeading() - (w.Rear ? me.Heading + FMath.Pi : me.Heading)));
            return angle <= w.ArcDegrees * 0.5f * FMath.Deg2Rad + MathF.Atan2(foe.Radius, MathF.Max(d.Length, 0.01f));
        }

        /// <summary>The distance between centres at which my front meets the opponent (dir points from me to it).</summary>
        static float Touch(RobotSim me, RobotSim foe, Vec2 dir) => me.Def.Front + Hull.Support(foe, -dir);

        /// <summary>How far a robot is from the nearest wall, and which way that wall lies.</summary>
        static float WallGap(ArenaDef arena, RobotSim r, out Vec2 outward)
        {
            float ax = MathF.Abs(r.Pos.X), ay = MathF.Abs(r.Pos.Y);
            outward = ax > ay ? new Vec2(MathF.Sign(r.Pos.X), 0f) : new Vec2(0f, MathF.Sign(r.Pos.Y));
            float diag = (ax + ay) * ArenaDef.Diagonal;
            if (arena.Octagon && diag > MathF.Max(ax, ay))
            {
                // Nearer a corner wall of the octagon
                outward = new Vec2(MathF.Sign(r.Pos.X) * ArenaDef.Diagonal, MathF.Sign(r.Pos.Y) * ArenaDef.Diagonal);
                return arena.HalfSize - r.Radius - diag;
            }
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

            var saw = WithTrait(me, WeaponEffect.Bite, out var sawButton);
            if (saw != null && saw.BiteTime > 0f)
            {
                // The bite grows while the saw stays on: keep pressing in, no wandering off, no dodging
                // (a flanker goes round as ever, cutting as it goes)
                if (Style != BotStyle.Flanker)
                {
                    _maneuver = Maneuver.Attack;
                    _maneuverTimer = MathF.Max(_maneuverTimer, 0.5f);
                    desired = dir * 0.5f;
                    stand = true;
                }
                press |= sawButton; // let go and the bite starts again from nothing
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
            if (BossBrawl.Winding(s) && !BossBrawl.IsTitan(s, me))
            {
                // Boss Brawl: out of the slam's ring before it lands, and not back into it. An easy bot notices late.
                float margin = Difficulty == BotDifficulty.Easy ? 0.2f : Difficulty == BotDifficulty.Normal ? 0.7f : 1.2f;
                bool late = Difficulty == BotDifficulty.Easy && BossBrawl.SlamIn(s) > 1.0f;
                var look = me.Pos + desired.Normalized * 1.5f;
                if (!late && (BossBrawl.InSlam(s, me.Pos, me.Radius + margin * 2f) || BossBrawl.InSlam(s, look, me.Radius + margin * 2f)))
                {
                    var away = me.Pos - s.BossSlamCentre;
                    if (away.Length < 0.2f) away = Vec2.FromHeading(me.Heading);
                    return away.Normalized;
                }
            }
            if (s.Rumble?.Melt != null)
            {
                // Meltdown: off the melt and the glowing tiles, and never drive onto them. A better bot looks further ahead.
                float lookFor = Difficulty == BotDifficulty.Easy ? 0.6f : Difficulty == BotDifficulty.Normal ? 1.8f : 3f;
                var look = me.Pos + desired.Normalized * 1.6f;
                bool here = Meltdown.Molten(s, me.Pos, s.FightTime + lookFor), there = Meltdown.Molten(s, look, s.FightTime + lookFor);
                if (here || there)
                {
                    if (!here && Difficulty == BotDifficulty.Easy && _rng.NextFloat() < 0.3f) return desired; // easy bots wander on sometimes
                    var safe = Meltdown.SafeSpot(s, me.Pos, lookFor + 1f) - me.Pos;
                    if (here || safe.Length < 0.5f) return safe.Normalized;
                    return (safe.Normalized + desired.Normalized * 0.4f).Normalized;
                }
                return desired;
            }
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
            // The Cage's pit: from just before it opens, keep well clear of the hole and go round it, never across it (even an
            // easy bot: a fall ends the fight)
            foreach (var h in s.Arena.Hazards)
            {
                if (h.Type != HazardType.Pit || h.SecondsUntilActive(s.FightTime) > 2.5f) continue;
                float keep = h.HalfExtents.X + me.Radius + (Difficulty == BotDifficulty.Easy ? 0.5f : Difficulty == BotDifficulty.Normal ? 0.9f : 1.3f);
                var look = me.Pos + desired.Normalized * 1.8f;
                var from = me.Pos - h.Center;
                if (from.Length >= keep && Vec2.Distance(look, h.Center) >= keep) continue;
                if (from.Length < 0.01f) from = Vec2.FromHeading(me.Heading);
                var round = new Vec2(-from.Y, from.X).Normalized; // along the rim, the way it wanted to go
                if (Vec2.Dot(round, desired) < 0f) round = -round;
                return from.Length < keep ? (from.Normalized + round * 0.7f).Normalized : (round + from.Normalized * 0.35f).Normalized;
            }
            // Look ahead along the intended path; steer toward the arena centre if a hazard is live or about to be.
            var ahead = me.Pos + desired.Normalized * 1.8f;
            foreach (var h in s.Arena.Hazards)
            {
                if (h.Type == HazardType.Pit) continue;
                var phase = h.PhaseAt(s.FightTime);
                bool dangerous = phase == HazardPhase.Active || phase == HazardPhase.Warning ||
                                 (Difficulty == BotDifficulty.Hard && h.SecondsUntilActive(s.FightTime) < 1.5f);
                if (!dangerous) continue;
                if (h.Contains(me.Pos, me.Radius, s.Arena) || h.Contains(ahead, me.Radius, s.Arena))
                {
                    if (Difficulty == BotDifficulty.Easy && _rng.NextFloat() < 0.4f) continue; // easy bots get caught sometimes
                    // Away from a hazard in the middle (Substation's coil) or a hammer's plate (the Cage's middle is its pit);
                    // toward the middle from any other
                    bool middle = h.Type == HazardType.Hammer || (h.Shape != HazardShape.EdgeBand && h.Center.Length < 2f);
                    var away = middle ? (me.Pos - h.Center).Length > 0.01f ? (me.Pos - h.Center).Normalized : Vec2.FromHeading(me.Heading) : (-me.Pos).Normalized;
                    return (away + desired * 0.3f).Normalized;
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
