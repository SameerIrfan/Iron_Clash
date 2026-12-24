using System;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// The authoritative combat simulation. Fixed 50 Hz step, no engine dependencies.
    /// The server runs it as referee; the phone runs the same code to predict its own robot.
    /// A duel is two robots; a rumble (<see cref="Rumble"/>) is up to eight, each its own team, dropping in over time.
    /// Every step works through the robots in slot order, so a duel runs exactly as it always has.
    /// </summary>
    public static class Simulation
    {
        const float Dt = SimConstants.Dt;
        /// <summary>Timers count down in float steps of Dt; this absorbs rounding so phases end on the right tick.</summary>
        const float TimerEpsilon = 1e-4f;

        public static MatchState CreateMatch(ArenaDef arena, RobotLoadout a, RobotLoadout b, uint seed)
        {
            var s = new MatchState
            {
                Arena = arena,
                Phase = MatchPhase.Countdown,
                PhaseTimer = SimConstants.CountdownSeconds,
                Rng = new DetRandom(seed),
            };
            for (int i = 0; i < 2; i++)
            {
                var at = arena.StartOf(i);
                s.Robots[i] = CreateRobot(i, i == 0 ? a : b, at, (-at).ToHeading()); // facing the other, across the middle
            }
            return s;
        }

        /// <summary>Training and trials: the dummy bolted to its post (<see cref="ArenaDef.Post"/>), the player across from it.</summary>
        public static MatchState CreateTraining(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, uint seed)
        {
            var s = CreateMatch(arena, player, dummy, seed);
            s.Training = true;
            for (int i = 0; i < 2; i++)
            {
                var r = s.Robots[i];
                r.Pos = r.Home = i == 0 ? arena.Post : -arena.Post;
                r.Heading = r.HomeHeading = (-r.Home).ToHeading();
            }
            return s;
        }

        internal static RobotSim CreateRobot(int slot, RobotLoadout l, Vec2 pos, float heading)
        {
            var stats = Upgrades.EffectiveStats(l.Robot, l.RobotLevel);
            var weapons = new System.Collections.Generic.List<WeaponSim>();
            var shields = new System.Collections.Generic.List<ShieldSim>();
            float speedPenalty = 0f;
            var fits = Fittings.For(l.Robot, l.AddOns);
            if (l.AddOns != null)
            {
                // Only the first AddOnSlots count; the server validates loadouts before a match (GameData.ValidateAddOns).
                for (int i = 0; i < l.AddOns.Count && i < RobotDef.AddOnSlots; i++)
                {
                    var a = l.AddOns[i];
                    if (a == null) continue;
                    if (a.Kind == AddOnKind.Weapon)
                    {
                        weapons.Add(new WeaponSim
                        {
                            Def = Fittings.Mounted(l.Robot, a.Weapon, fits[i]),
                            DamageMultiplier = Upgrades.WeaponDamageMultiplier(l.AddOnLevel) * SimConstants.AddOnWeaponDamage,
                            EffectMultiplier = SimConstants.AddOnWeaponDamage,
                        });
                        speedPenalty += SimConstants.AddOnWeaponSpeedPenalty[(int)a.Weapon.Class];
                    }
                    else
                    {
                        float shieldHealth = a.Shield.Health * Upgrades.WeaponDamageMultiplier(l.AddOnLevel);
                        shields.Add(new ShieldSim { Def = a.Shield, Health = shieldHealth, MaxHealth = shieldHealth });
                        speedPenalty += a.Shield.SpeedPenalty;
                    }
                }
            }
            stats.Speed *= 1f - speedPenalty;
            var parts = l.Parts != null && l.Parts.Length == PartDef.Count ? l.Parts : null;
            float damage = 0f, cooldown = 0f, regen = 0f;
            if (parts != null)
                foreach (var p in parts)
                {
                    if (p.Def == null) continue;
                    float k = p.Scale;
                    stats.Speed *= 1f + p.Def.Speed * k;
                    stats.Acceleration *= 1f + p.Def.Acceleration * k;
                    stats.Energy *= 1f + p.Def.Energy * k;
                    stats.Armour *= 1f + p.Def.Armour * k;
                    stats.Health *= 1f + p.Def.Health * k;
                    damage += p.Def.Damage * k;
                    cooldown += p.Def.Cooldown * k;
                    regen += p.Def.Regen * k;
                }
            var r = new RobotSim
            {
                Slot = slot, Team = slot, Def = l.Robot, Stats = stats, MaxHealth = stats.Health,
                Health = stats.Health * FMath.Clamp(l.Condition, 0.01f, 1f),
                Energy = stats.Energy, Pos = pos, Heading = heading, Home = pos, HomeHeading = heading,
                Primary = l.Primary != null ? new WeaponSim { Def = Fittings.MountedBase(l.Robot, l.Primary, l.AddOns), DamageMultiplier = Upgrades.WeaponDamageMultiplier(l.PrimaryLevel) * (1f + damage), CooldownScale = 1f + cooldown } : null,
                AddOnWeapons = weapons.ToArray(),
                Shields = shields.ToArray(),
                RegenScale = 1f + regen,
                DriveSide = slot == 0 ? 1f : -1f,
            };
            if (parts != null)
                for (int i = 0; i < PartDef.Count; i++)
                {
                    r.Wear[i] = FMath.Clamp01(parts[i].Wear);
                    r.WearRate[i] = parts[i].Def?.WearRate ?? 1f;
                }
            return r;
        }

        [ThreadStatic] static InputCmd[] _inputs2;
        [ThreadStatic] static Pose?[] _seen2;

        /// <summary>
        /// Advances a duel by one tick with both players' inputs. <paramref name="seen0"/> and <paramref name="seen1"/> are
        /// where that player saw the opponent (online, the server's lag compensation): weapons are judged against it. Null
        /// means where the opponent is now. Everything else, ramming included, always uses the present.
        /// </summary>
        public static void Step(MatchState s, InputCmd in0, InputCmd in1, Pose? seen0 = null, Pose? seen1 = null)
        {
            var inputs = _inputs2 ??= new InputCmd[2];
            var seen = _seen2 ??= new Pose?[2];
            inputs[0] = in0;
            inputs[1] = in1;
            seen[0] = seen0;
            seen[1] = seen1;
            Step(s, inputs, seen);
        }

        /// <summary>A duel: two robots, nobody dropping in.</summary>
        static bool Duel(MatchState s) => s.Rumble == null;

        /// <summary>
        /// Advances the match by one tick with every robot's input (slot order). <paramref name="seen"/> is, for a duel only,
        /// where each player saw the opponent (see the two-player Step); null for the present.
        /// </summary>
        public static void Step(MatchState s, InputCmd[] inputs, Pose?[] seen = null)
        {
            s.Events.Clear();
            s.Tick++;
            switch (s.Phase)
            {
                case MatchPhase.Countdown:
                    s.PhaseTimer -= Dt;
                    if (s.PhaseTimer <= TimerEpsilon)
                    {
                        s.Phase = MatchPhase.Fighting;
                        s.PhaseTimer = s.FightSeconds;
                    }
                    break;

                case MatchPhase.Fighting:
                    StepFight(s, inputs, seen);
                    break;

                case MatchPhase.FinalBlow:
                    StepFinalBlow(s, inputs);
                    break;
            }
            for (int i = 0; i < s.Robots.Length; i++) s.Robots[i].PrevButtons = inputs[i].Buttons;
        }

        static void StepFight(MatchState s, InputCmd[] inputs, Pose?[] seen)
        {
            s.FightTime += Dt;
            if (!s.Training) s.PhaseTimer -= Dt;
            var rs = s.Robots;
            if (!Duel(s)) Rumble.Arrivals(s);
            if (s.Rumble?.Boss != null) BossBrawl.Tick(s);

            foreach (var r in rs) if (r.InPlay) UpdateTimers(r);
            foreach (var r in rs) if (r.InPlay) Malfunctions.Tick(s, r);
            for (int i = 0; i < rs.Length; i++)
                if (TeamBrawl.Active(s, rs[i])) Drive(s, rs[i], inputs[i]);
                else rs[i].Vel = Vec2.Zero; // Team Brawl: a robot that is down only gets shoved about
            for (int i = 0; i < rs.Length; i++) if (TeamBrawl.Active(s, rs[i])) Weapons(s, rs[i], inputs[i], seen != null && i < seen.Length ? seen[i] : null);
            foreach (var r in rs) if (r.InPlay) Integrate(r);
            for (int i = 0; i < rs.Length; i++)
                for (int j = i + 1; j < rs.Length; j++)
                    if (rs[i].InPlay && rs[j].InPlay) CollideRobots(s, rs[i], rs[j]);
            foreach (var r in rs) if (r.InPlay) CollideWalls(s, r);
            UnstickAll(s, s.Training);
            foreach (var r in rs) if (TeamBrawl.Active(s, r)) Hazards(s, r);
            foreach (var r in rs) if (TeamBrawl.Active(s, r)) Burn(s, r);
            foreach (var r in rs) if (TeamBrawl.Active(s, r)) Pressure(s, r);

            if (!Duel(s))
            {
                Rumble.Judge(s);
                return;
            }
            var r0 = rs[0];
            var r1 = rs[1];

            if (s.Training)
            {
                // The dummy is bolted to the floor: it cannot be shoved into a hazard, so its damage is the player's own
                r1.Pos = r1.Home;
                if (!s.Sparring) r1.Heading = r1.HomeHeading; // the sparring dummy turns to face the player
                r1.Vel = r1.Knock = Vec2.Zero;
                Unstick(s.Arena, r0, r1, true);
                TrainingRepair(r0);
                TrainingRepair(r1);
                return;
            }

            bool d0 = r0.Health <= 0f, d1 = r1.Health <= 0f;
            if (d0 || d1)
            {
                if (d0 && !r0.Fell) Disable(s, r0);
                if (d1 && !r1.Fell) Disable(s, r1);
                if (d0 && d1)
                    EndMatch(s, -1, WinReason.Draw);
                else if (s.SkipFinalBlow || r0.Fell || r1.Fell) // into the pit: nothing left on the floor to finish
                {
                    s.Loser = d0 ? 0 : 1;
                    EndMatch(s, d0 ? 1 : 0, WinReason.Destroyed);
                }
                else
                {
                    s.Winner = d0 ? 1 : 0;
                    s.Loser = 1 - s.Winner;
                    s.Reason = WinReason.Destroyed;
                    s.Phase = MatchPhase.FinalBlow;
                    s.PhaseTimer = SimConstants.FinalBlowSeconds;
                    s.FinalBlowElapsed = 0f;
                    s.Emit(new SimEvent { Type = SimEventType.FinalBlowStart, Robot = s.Winner, Other = 1 - s.Winner });
                }
                return;
            }

            if (s.PhaseTimer <= TimerEpsilon)
            {
                int winner = Scoring.TimeoutWinner(r0, r1);
                EndMatch(s, winner, winner < 0 ? WinReason.Draw : WinReason.Timeout);
            }
        }

        /// <summary>
        /// Training: a robot out of health, or damaged and then left alone for a few seconds, is fully repaired (health and
        /// shields).
        /// </summary>
        static void TrainingRepair(RobotSim r)
        {
            if (r.DamageTaken > r.HurtSeen) { r.HurtSeen = r.DamageTaken; r.SinceHurt = 0f; }
            else r.SinceHurt += Dt;

            bool whole = r.Health >= r.MaxHealth;
            foreach (var sh in r.Shields) whole &= sh.Health >= sh.MaxHealth;
            bool rested = r.SinceHurt >= SimConstants.TrainingRepairSeconds;
            if (whole || (r.Health > 0f && !rested)) return;

            r.Health = r.MaxHealth;
            foreach (var sh in r.Shields) sh.Health = sh.MaxHealth;
            r.BurnTimer = r.SlowTimer = r.StunTimer = 0f;
            r.ExposedTimer = r.UnbalanceTimer = r.WallSlamTimer = 0f;
            r.SinceHurt = 0f;
            r.Repairs++;
        }

        /// <summary>Starts the Final Blow: <paramref name="winner"/> strikes it on <paramref name="loser"/>, already beaten.</summary>
        internal static void BeginFinalBlow(MatchState s, int winner, int loser)
        {
            s.Winner = winner;
            s.Loser = loser;
            s.Reason = WinReason.Destroyed;
            s.Phase = MatchPhase.FinalBlow;
            s.PhaseTimer = SimConstants.FinalBlowSeconds;
            s.FinalBlowElapsed = 0f;
            s.Emit(new SimEvent { Type = SimEventType.FinalBlowStart, Robot = winner, Other = loser });
        }

        static void StepFinalBlow(MatchState s, InputCmd[] inputs)
        {
            // The result is already decided. The finisher is celebration plus a bonus roll only (GDD 10.3).
            s.PhaseTimer -= Dt;
            s.FinalBlowElapsed += Dt;
            foreach (var r in s.Robots)
            {
                if (!r.InPlay) continue;
                r.Vel = r.Vel * 0.9f;
                r.Knock = r.Knock * 0.9f;
                r.Pos += (r.Vel + r.Knock) * Dt;
                CollideWalls(s.Arena, r);
            }
            UnstickAll(s, false);

            var winner = s.Robots[s.Winner];
            var input = inputs[s.Winner];
            bool tapped = input.Has(InputButtons.FinalBlowTap) && (winner.PrevButtons & InputButtons.FinalBlowTap) == 0;
            if (tapped && s.FinalBlowElapsed >= SimConstants.FinalBlowInputDelay)
            {
                s.FinalBlow = FinalBlowJudge.Rate(s.FinalBlowElapsed);
                s.Emit(new SimEvent { Type = SimEventType.FinalBlowResult, Robot = s.Winner, Amount = (float)s.FinalBlow });
                EndMatch(s, s.Winner, s.Reason);
            }
            else if (s.PhaseTimer <= TimerEpsilon)
            {
                s.FinalBlow = FinalBlowRating.Missed;
                s.Emit(new SimEvent { Type = SimEventType.FinalBlowResult, Robot = s.Winner, Amount = (float)s.FinalBlow });
                EndMatch(s, s.Winner, s.Reason);
            }
        }

        /// <summary>Ends the match immediately because a player left (GDD 9.3 / 19 abandonment).</summary>
        public static void Forfeit(MatchState s, int leavingSlot)
        {
            if (s.IsOver) return;
            if (s.Rumble?.Team != null)
            {
                // Team Brawl: the other team's, not the next slot's (that is a team-mate)
                int others = 1 - s.Robots[leavingSlot].Team;
                foreach (var r in s.Robots) r.Place = r.Team == others ? 1 : 2;
                EndMatch(s, others == 0 ? 0 : TeamBrawl.Best(s, 1).Slot, WinReason.Forfeit);
                return;
            }
            EndMatch(s, 1 - leavingSlot, WinReason.Forfeit);
        }

        internal static void EndMatch(MatchState s, int winner, WinReason reason)
        {
            s.Winner = winner;
            s.Reason = reason;
            s.Phase = MatchPhase.Ended;
            s.PhaseTimer = 0f;
            s.Emit(new SimEvent { Type = SimEventType.MatchEnd, Robot = winner, Amount = (float)reason });
        }

        internal static void Disable(MatchState s, RobotSim r)
        {
            r.Health = 0f;
            r.Disabled = true;
            r.Vel = Vec2.Zero;
            s.Emit(new SimEvent { Type = SimEventType.Disabled, Robot = r.Slot, Position = r.Pos });
        }

        static void UpdateTimers(RobotSim r)
        {
            r.StunTimer = MathF.Max(0f, r.StunTimer - Dt);
            r.StunImmunity = MathF.Max(0f, r.StunImmunity - Dt);
            r.SlowTimer = MathF.Max(0f, r.SlowTimer - Dt);
            r.BoostCooldown = MathF.Max(0f, r.BoostCooldown - Dt);
            r.ExposedTimer = MathF.Max(0f, r.ExposedTimer - Dt);
            r.UnbalanceTimer = MathF.Max(0f, r.UnbalanceTimer - Dt);
            r.WallSlamTimer = MathF.Max(0f, r.WallSlamTimer - Dt);
            r.HazardEventTimer = MathF.Max(0f, r.HazardEventTimer - Dt);
            r.SinceHitBy = MathF.Min(99f, r.SinceHitBy + Dt);
            for (int k = 0; k < r.SinceHit.Length; k++) r.SinceHit[k] = MathF.Min(99f, r.SinceHit[k] + Dt);
            r.ComboTimer = MathF.Max(0f, r.ComboTimer - Dt);
            if (r.ComboTimer <= 0f) r.Combo = 0;
            r.Energy = MathF.Min(r.Stats.Energy, r.Energy + SimConstants.EnergyRegenPerSecond * Malfunctions.RegenScale(r) * r.RuleRegen * Dt);
            TickWeapon(r.Primary);
            foreach (var w in r.AddOnWeapons) TickWeapon(w);
        }

        static void TickWeapon(WeaponSim w)
        {
            if (w == null) return;
            w.Cooldown = MathF.Max(0f, w.Cooldown - Dt);
            w.HitEventTimer = MathF.Max(0f, w.HitEventTimer - Dt);
            w.Firing = false;
        }

        static float TurnRate(RobotSim r)
        {
            float rate = 2.2f + r.Stats.Acceleration * 0.12f;
            if (Gyro(r) > 0f) rate *= SimConstants.GyroTurn;
            if (r.UnbalanceTimer > 0f) rate *= SimConstants.UnbalancedTurn;
            return rate;
        }

        /// <summary>Spinning Blade: the share of knockback a robot carrying one shrugs off (0 for none). The blade is
        /// always spinning, so the gyro is always working: it steadies the robot and also makes it slower to turn.</summary>
        public static float Gyro(RobotSim r)
        {
            float g = 0f;
            if (r.Primary != null && r.Primary.Def.Effect == WeaponEffect.Gyro) g = r.Primary.Def.EffectStrength;
            foreach (var w in r.AddOnWeapons)
                if (w.Def.Effect == WeaponEffect.Gyro) g = MathF.Max(g, w.Def.EffectStrength);
            return FMath.Clamp01(g);
        }

        /// <summary>True for a fraction of a second after a boost, while the robot is still being thrown forward.</summary>
        public static bool Boosting(RobotSim r) => r.BoostCooldown > SimConstants.BoostCooldown - SimConstants.BoostSeconds;

        static float Grip(RobotSim r) => r.Def.Drive switch
        {
            DriveType.Treads or DriveType.HeavyWheels => 9f, // big tyres bite like treads did
            DriveType.Hover => 3f,
            _ => 6f
        };

        static void Drive(MatchState s, RobotSim r, InputCmd input)
        {
            var move = new Vec2(input.MoveX, input.MoveY).ClampLength(1f);
            bool stunned = r.StunTimer > 0f || Malfunctions.PowerCut(r);
            if (stunned || BossBrawl.Rooted(s, r)) move = Vec2.Zero;

            float mag = move.Length;
            if (mag > 0.1f)
                r.Heading = FMath.RotateTowards(r.Heading, move.ToHeading(), TurnRate(r) * Dt);
            // A damaged drive pulls to one side as it goes; a locked wheel or track slews the robot round
            float moving = FMath.Clamp01(Vec2.Dot(r.Vel, Vec2.FromHeading(r.Heading)) / MathF.Max(1f, r.Stats.Speed));
            r.Heading = FMath.WrapAngle(r.Heading + (Malfunctions.Pull(r) * moving + Malfunctions.StallTurn(r)) * Dt);

            var fwd = Vec2.FromHeading(r.Heading);
            float align = mag > 0.1f ? MathF.Max(0f, Vec2.Dot(fwd, move.Normalized)) : 0f;
            float slow = r.SlowTimer > 0f ? 1f - r.SlowFraction : 1f;
            float targetSpeed = r.Stats.Speed * slow * Malfunctions.SpeedScale(r) * mag * (0.35f + 0.65f * align);
            if (r.StallTimer > 0f) targetSpeed *= 0.25f;

            float vForward = Vec2.Dot(r.Vel, fwd);
            var lateral = r.Vel - fwd * vForward;
            float accel = vForward > targetSpeed ? r.Stats.Acceleration * 1.5f : r.Stats.Acceleration;
            vForward = FMath.MoveTowards(vForward, targetSpeed, accel * Dt);
            lateral = lateral * MathF.Max(0f, 1f - Grip(r) * Dt);
            r.Vel = fwd * vForward + lateral;

            bool boostPressed = input.Has(InputButtons.Boost) && (r.PrevButtons & InputButtons.Boost) == 0;
            float boostEnergy = SimConstants.BoostEnergy * Malfunctions.BoostCostScale(r);
            if (boostPressed && !stunned && r.BoostCooldown <= 0f && r.Energy >= boostEnergy)
            {
                r.Knock += fwd * (r.Stats.Speed * 1.6f);
                r.Energy -= boostEnergy;
                r.BoostCooldown = SimConstants.BoostCooldown;
                s.Emit(new SimEvent { Type = SimEventType.Boost, Robot = r.Slot, Position = r.Pos });
            }
        }

        static void Integrate(RobotSim r)
        {
            r.Pos += (r.Vel + r.Knock) * Dt;
            // Knockback bleeds off quickly so pushes read as impacts, not ice.
            r.Knock = r.Knock * MathF.Max(0f, 1f - 4f * Dt);
        }

        /// <summary>True when the weapon's strike reaches some part of the target's footprint.</summary>
        public static bool InReach(RobotSim attacker, RobotSim target, WeaponDef w) => InReach(attacker, target, Pose.Of(target), w);

        /// <summary>
        /// The same for a target standing at <paramref name="at"/>: the strike lands up to the weapon's Range beyond the
        /// attacker's front (its back, for a weapon mounted there), within its arc, and hits if any of the target's footprint is
        /// there (as the models show it).
        /// </summary>
        public static bool InReach(RobotSim attacker, RobotSim target, Pose at, WeaponDef w)
        {
            float halfArc = w.ArcDegrees >= 360f ? FMath.Pi : w.ArcDegrees * 0.5f * FMath.Deg2Rad;
            return Hull.InSector(attacker.Pos, w.Rear ? attacker.Heading + FMath.Pi : attacker.Heading, attacker.Def.Edge(w.Rear) + w.Range, halfArc, target.Def, at);
        }

        static void Weapons(MatchState s, RobotSim me, InputCmd input, Pose? seen)
        {
            bool stunned = me.StunTimer > 0f || Malfunctions.PowerCut(me) || BossBrawl.Rooted(s, me);
            UseWeapon(s, me, me.Primary, !stunned && input.Has(InputButtons.Primary), seen);
            // Every add-on weapon fires on the Secondary button; each keeps its own reach, cooldown and energy cost.
            // With one at each end, only the end the opponent is at fires, so the other does not spend energy on thin air.
            bool pressed = !stunned && input.Has(InputButtons.Secondary);
            bool bothEnds = pressed && BothEnds(me);
            foreach (var w in me.AddOnWeapons)
                UseWeapon(s, me, w, pressed && (!bothEnds || w.Def.Rear == NearestIsBehind(s, me, seen) || Struck(s, me, w.Def, seen, out _) != null), seen);
        }

        /// <summary>The robot has an add-on weapon at the front and another at the back.</summary>
        static bool BothEnds(RobotSim me)
        {
            bool front = false, rear = false;
            foreach (var w in me.AddOnWeapons) { if (w.Def.Rear) rear = true; else front = true; }
            return front && rear;
        }

        /// <summary>The nearest opponent (in a duel, where this player saw it) is behind the robot rather than ahead of it.</summary>
        static bool NearestIsBehind(MatchState s, RobotSim me, Pose? seen)
        {
            var to = Vec2.Zero;
            if (Duel(s)) to = (seen ?? Pose.Of(s.Robots[1 - me.Slot])).Pos - me.Pos;
            else
            {
                float nearest = float.MaxValue;
                foreach (var r in s.Robots)
                {
                    if (r == me || !r.InPlay || r.Disabled || r.Team == me.Team) continue;
                    float d = Vec2.Distance(r.Pos, me.Pos);
                    if (d < nearest) { nearest = d; to = r.Pos - me.Pos; }
                }
            }
            return Vec2.Dot(Vec2.FromHeading(me.Heading), to) < 0f;
        }

        /// <summary>
        /// The robot a weapon strikes now, and where it stands: in a duel the opponent (where this player saw it), if in
        /// reach; in a rumble the nearest robot of another team that is in reach. Null when none is.
        /// </summary>
        static RobotSim Struck(MatchState s, RobotSim me, WeaponDef def, Pose? seen, out Pose at)
        {
            if (Duel(s))
            {
                var foe = s.Robots[1 - me.Slot];
                at = seen ?? Pose.Of(foe);
                return InReach(me, foe, at, def) ? foe : null;
            }
            RobotSim best = null;
            float nearest = float.MaxValue;
            at = default;
            foreach (var r in s.Robots)
            {
                if (r == me || !r.InPlay || r.Disabled || r.Team == me.Team) continue;
                var pose = Pose.Of(r);
                if (!InReach(me, r, pose, def)) continue;
                float d = Vec2.Distance(r.Pos, me.Pos);
                if (d >= nearest) continue;
                nearest = d;
                best = r;
                at = pose;
            }
            return best;
        }

        /// <summary>The nearest robot of another team still fighting (null when none): for bots, aim help and pressure.</summary>
        public static RobotSim NearestFoe(MatchState s, RobotSim me)
        {
            if (Duel(s)) return s.Robots[1 - me.Slot];
            RobotSim best = null;
            float nearest = float.MaxValue;
            foreach (var r in s.Robots)
            {
                if (r == me || !r.InPlay || r.Disabled || r.Team == me.Team) continue;
                float d = Vec2.Distance(r.Pos, me.Pos);
                if (d < nearest) { nearest = d; best = r; }
            }
            return best;
        }

        static void UseWeapon(MatchState s, RobotSim me, WeaponSim w, bool held, Pose? seenFoe)
        {
            if (w == null) return;
            var def = w.Def;

            if (def.Mode == DamageMode.Burst)
            {
                if (w.Winding)
                {
                    w.WindupTimer -= Dt;
                    if (w.WindupTimer <= 0f)
                    {
                        w.Winding = false;
                        if (Malfunctions.Jams(s, me, w))
                            s.Emit(new SimEvent { Type = SimEventType.Malfunction, Robot = me.Slot, Amount = (float)Malfunction.Jam, Position = me.Pos, Weapon = def.Type });
                        else if (Struck(s, me, def, seenFoe, out var seen) is RobotSim foe)
                        {
                            float blow = def.Damage * w.DamageMultiplier;
                            float charge = def.Effect == WeaponEffect.Charge ? ChargeMultiplier(me, foe, def.EffectStrength * w.EffectMultiplier) : 1f;
                            bool exposed = foe.ExposedTimer > 0f;
                            var kind = w == me.Primary ? HitKind.Base : HitKind.AddOn;
                            int links = ComboLinks(me, kind);
                            float dealt = Hit(s, me, foe, blow * charge * (1f + ComboBonusFor(links)), def.ArmourPierce, me.Pos, seen, out var zone, out float absorbed, exposed, def.Type);
                            foe.ExposedTimer = 0f; // a blow uses the opening up
                            ApplyEffect(s, me, foe, def, w.EffectMultiplier, blow); // first: an interrupted boost stops before the knockback lands
                            ApplyKnock(me, foe, def.Impact);
                            s.Emit(new SimEvent { Type = SimEventType.WeaponHit, Robot = me.Slot, Other = foe.Slot, Amount = dealt, Position = foe.Pos, Weapon = def.Type, Zone = zone, Absorbed = absorbed });
                            if (charge > 1.25f) EmitTrait(s, me, foe, def.Type, charge);
                            if (dealt + absorbed > 0f) Landed(s, me, foe, kind, links);
                        }
                    }
                }
                else if (held && w.Cooldown <= 0f && me.Energy >= def.EnergyCost + KeptBack(me, w))
                {
                    me.Energy -= def.EnergyCost;
                    w.Winding = true;
                    w.WindupTimer = def.Windup * Malfunctions.WindupScale(me, w);
                    w.Cooldown = def.Cooldown * w.CooldownScale * Malfunctions.CooldownScale(me, w);
                    s.Emit(new SimEvent { Type = SimEventType.WeaponSwing, Robot = me.Slot, Weapon = def.Type, Position = me.Pos });
                }
                return;
            }

            // Continuous weapons
            float cost = def.EnergyCost * Dt;
            if (!held || me.Energy < cost + KeptBack(me, w)) { EndCut(s, me, w, def); w.BiteTime = w.Contact = 0f; return; }
            if (Malfunctions.WeaponCut(me, w)) { EndCut(s, me, w, def); w.BiteTime = w.Contact = 0f; return; } // the mechanism has stopped for a moment
            me.Energy -= cost;
            w.Firing = true;
            var target = Struck(s, me, def, seenFoe, out var at);
            if (target == null) { EndCut(s, me, w, def); w.BiteTime = w.Contact = 0f; w.Cutting = -1; return; }
            if (target.Slot != w.Cutting)
            {
                EndCut(s, me, w, def); // what the last robot took is its own, not the next one's
                if (!Duel(s)) w.BiteTime = w.Contact = 0f; // a new robot under the saw: a new cut
            }
            w.Cutting = target.Slot;
            bool fresh = w.Contact <= 0f; // the cut begins
            w.Contact += Dt;

            float raw = def.Damage * w.DamageMultiplier * Dt;
            if (def.Effect == WeaponEffect.Bite)
            {
                // The saw bites deeper the longer it stays on the same robot; any break in contact starts it over
                bool full = w.BiteTime >= SimConstants.BiteSeconds;
                w.BiteTime += Dt;
                raw *= 1f + def.EffectStrength * w.EffectMultiplier * FMath.Clamp01(w.BiteTime / SimConstants.BiteSeconds);
                if (!full && w.BiteTime >= SimConstants.BiteSeconds) EmitTrait(s, me, target, def.Type, def.EffectStrength * w.EffectMultiplier);
            }
            // An exposed robot takes cutting and burning on its weak side until the opening closes
            float d = Hit(s, me, target, raw, def.ArmourPierce, me.Pos, at, out var hitZone, out float soaked, target.ExposedTimer > 0f, def.Type, blockCounts: fresh);
            ApplyKnock(me, target, def.Impact * Dt * 4f);
            ApplyEffect(s, me, target, def, w.EffectMultiplier, raw);
            // A saw or a flame starting to cut opens a combo for the other weapon; it gets no bonus itself, and keeping it on the
            // robot opens nothing more, so holding two weapons on together is not a string of combos
            if (fresh && d + soaked > 0f) me.SinceHit[(int)(w == me.Primary ? HitKind.Base : HitKind.AddOn)] = 0f;
            w.PendingDealt += d;
            w.PendingSoaked += soaked;
            if (w.HitEventTimer <= 0f || target.Health <= 0f)
            {
                // One event per 0.1 s carrying everything dealt since the last one (effects and damage numbers add up right);
                // at once when this cut wrecked the robot, so the finishing damage is shown
                w.HitEventTimer = 0.1f;
                s.Emit(new SimEvent { Type = SimEventType.ContinuousHit, Robot = me.Slot, Other = target.Slot, Amount = w.PendingDealt, Position = target.Pos, Weapon = def.Type, Zone = hitZone, Absorbed = w.PendingSoaked });
                w.PendingDealt = w.PendingSoaked = 0f;
            }
        }

        /// <summary>
        /// Energy an add-on must leave alone: one strike of the robot's own base weapon. Without this a flamethrower drank
        /// everything Bolt's claws live on, and fitting one made the robot far worse.
        /// </summary>
        internal static float KeptBack(RobotSim me, WeaponSim w) => w == me.Primary || me.Primary == null ? 0f : me.Primary.Def.EnergyCost;

        /// <summary>
        /// A continuous weapon's cut has ended or moved to another robot: what it dealt since its last hit event goes out now,
        /// to the robot that took it, rather than being added to the next robot's.
        /// </summary>
        static void EndCut(MatchState s, RobotSim me, WeaponSim w, WeaponDef def)
        {
            if ((w.PendingDealt > 0f || w.PendingSoaked > 0f) && w.Cutting >= 0 && w.Cutting < s.Robots.Length)
            {
                var was = s.Robots[w.Cutting];
                s.Emit(new SimEvent
                {
                    Type = SimEventType.ContinuousHit, Robot = me.Slot, Other = was.Slot, Amount = w.PendingDealt, Position = was.Pos,
                    Weapon = def.Type, Zone = ZoneOf(was, me.Pos), Absorbed = w.PendingSoaked,
                });
            }
            w.PendingDealt = w.PendingSoaked = 0f;
        }

        /// <summary>Front within 50 degrees of the heading, rear within 40 degrees of straight behind, sides in between.</summary>
        public const float FrontHalfArcDegrees = 50f, RearHalfArcDegrees = 40f;

        /// <summary>Which zone of <paramref name="target"/> faces a point (the attacker's position).</summary>
        public static HitZone ZoneOf(RobotSim target, Vec2 from) => ZoneOf(Pose.Of(target), from);

        public static HitZone ZoneOf(Pose target, Vec2 from)
        {
            var d = from - target.Pos;
            if (d.Length < 1e-4f) return HitZone.Front;
            float angle = MathF.Abs(FMath.WrapAngle(d.ToHeading() - target.Heading)) * FMath.Rad2Deg;
            if (angle <= FrontHalfArcDegrees) return HitZone.Front;
            if (angle >= 180f - RearHalfArcDegrees) return HitZone.Rear;
            return HitZone.Side;
        }

        /// <summary>
        /// A directional hit from <paramref name="from"/> on a target standing at <paramref name="at"/>: the zone multiplier applies first (rear hits hurt most), then an
        /// intact shield on that zone soaks its share until it breaks, then armour reduces what reaches the robot.
        /// Returns the damage dealt to the robot's health.
        /// </summary>
        /// <param name="blockCounts">A shield soaking this hit opens a counter for the target: weapon strikes and the start of a
        /// cut, not every moment of one, and not a ram.</param>
        static float Hit(MatchState s, RobotSim attacker, RobotSim target, float raw, float pierce, Vec2 from, Pose at, out HitZone zone, out float absorbed, bool exposed = false,
            WeaponType? weapon = null, bool blockCounts = true)
        {
            zone = exposed ? HitZone.Rear : ZoneOf(at, from);
            absorbed = 0f;
            if (target.Disabled || raw <= 0f || target.RuleDamage <= 0f) return 0f; // Push Out: nothing hurts, shields included
            raw *= target.Def.Zones.For(zone);
            var shield = target.ShieldFor(zone);
            if (shield != null)
            {
                absorbed = MathF.Min(raw * shield.Def.Absorb, shield.Health);
                shield.Health -= absorbed;
                target.Tally.Soaked += absorbed;
                if (attacker != null && weapon.HasValue && blockCounts && absorbed > 0f) target.SinceHit[(int)HitKind.Block] = 0f; // a strike straight after this is a counter
                raw -= absorbed;
                if (shield.Broken)
                {
                    shield.Health = 0f;
                    s.Emit(new SimEvent { Type = SimEventType.ShieldBroken, Robot = target.Slot, Other = attacker?.Slot ?? -1, Position = target.Pos, Zone = zone });
                }
            }
            float dealt = ApplyDamage(attacker, target, raw, pierce, false);
            Malfunctions.AddWear(s, target, zone, dealt, from);
            if (attacker != null && zone == HitZone.Rear) attacker.RearDamageDealt += dealt;
            else if (attacker != null && zone == HitZone.Side) attacker.SideDamageDealt += dealt;
            target.Tally.TakenOn[(int)zone] += dealt;
            if (attacker != null)
            {
                attacker.Tally.DealtTo[(int)zone] += dealt;
                if (weapon.HasValue) attacker.Tally.ByWeapon[(int)weapon.Value] += dealt;
                else attacker.Tally.Ramming += dealt;
            }
            return dealt;
        }

        /// <summary>A blow from <paramref name="attacker"/> that armour does not soften (the Titan's slam). Returns the damage dealt.</summary>
        internal static float Strike(RobotSim attacker, RobotSim target, float raw) => ApplyDamage(attacker, target, raw, 1f, false);

        /// <summary>Applies armour and records statistics. Returns the damage actually dealt. Undirected: burn and hazards.</summary>
        static float ApplyDamage(RobotSim attacker, RobotSim target, float raw, float pierce, bool environment)
        {
            if (target.Disabled || raw <= 0f) return 0f;
            float armour = target.Stats.Armour * Malfunctions.ArmourScale(target) * (1f - FMath.Clamp01(pierce));
            float dealt = raw * 100f / (100f + armour) * target.RuleDamage;
            target.Health -= dealt;
            target.DamageTaken += dealt;
            if (environment) target.EnvironmentDamageTaken += dealt;
            if (attacker != null)
            {
                attacker.DamageDealt += dealt;
                if (dealt > 0f) { target.LastHitBy = attacker.Slot; target.SinceHitBy = 0f; } // the knockout's credit
            }
            return dealt;
        }

        static void ApplyKnock(RobotSim from, RobotSim target, float impact)
        {
            var dir = (target.Pos - from.Pos).Normalized;
            target.Knock += dir * (impact * (1f - Gyro(target)) * target.RuleKnock * 100f / MathF.Max(1f, target.Stats.Stability * Malfunctions.StabilityScale(target)));
            if (target.TouchCredit && impact > 0f && from.Team != target.Team) { target.LastHitBy = from.Slot; target.SinceHitBy = 0f; }
        }

        /// <summary>Spike Lance: the damage share for a strike, from <see cref="SimConstants.ChargeStandstill"/> standing
        /// still up to 1 + <paramref name="bonus"/> when driving straight at the target at full speed.</summary>
        public static float ChargeMultiplier(RobotSim me, RobotSim foe, float bonus)
        {
            var to = (foe.Pos - me.Pos).Normalized;
            float closing = Vec2.Dot(me.Vel + me.Knock, to);
            float f = FMath.Clamp01(closing / MathF.Max(0.1f, me.Stats.Speed));
            return SimConstants.ChargeStandstill + (1f + bonus - SimConstants.ChargeStandstill) * f;
        }

        /// <summary>
        /// Combos (Ideas.md): a weapon strike that lands within <see cref="SimConstants.ComboWindow"/> of the robot's other
        /// weapon hitting (base and add-on, either way round), or of its shield taking a blow (a counter), is a link in a combo;
        /// one landing while a combo is still open adds a link. Only burst strikes are links: a saw, blade or flame on the robot
        /// opens a combo for the other weapon. Returns the links this strike would make: 0 for none, 2 or more for a combo.
        /// </summary>
        public static int ComboLinks(RobotSim me, HitKind kind)
        {
            if (Opens(me, kind)) return me.ComboTimer > 0f && me.Combo >= 2 ? me.Combo + 1 : 2;
            return 0;
        }

        static bool Opens(RobotSim me, HitKind kind)
        {
            for (int k = 0; k < me.SinceHit.Length; k++)
                if (k != (int)kind && me.SinceHit[k] <= SimConstants.ComboWindow) return true;
            return false;
        }

        /// <summary>A strike straight after a block, with no hit of the other weapon in the window: a counter.</summary>
        static bool Counter(RobotSim me, HitKind kind)
        {
            var other = kind == HitKind.Base ? HitKind.AddOn : HitKind.Base;
            return me.SinceHit[(int)HitKind.Block] <= SimConstants.ComboWindow && me.SinceHit[(int)other] > SimConstants.ComboWindow;
        }

        /// <summary>The extra damage share of a hit with this many links: 15% for two, 5% more for each further one, at most 30%.</summary>
        public static float ComboBonusFor(int links) =>
            links < 2 ? 0f : MathF.Min(SimConstants.ComboMaxBonus, SimConstants.ComboBonus + SimConstants.ComboStep * (links - 2));

        /// <summary>A strike landed: its kind is fresh, and a combo moves on.</summary>
        static void Landed(MatchState s, RobotSim me, RobotSim foe, HitKind kind, int links)
        {
            bool counter = links >= 2 && Counter(me, kind);
            me.SinceHit[(int)kind] = 0f;
            if (links < 2) return;
            me.Combo = links;
            me.ComboTimer = SimConstants.ComboWindow;
            me.Tally.Combos++;
            me.Tally.BestCombo = Math.Max(me.Tally.BestCombo, links);
            s.Emit(new SimEvent
            {
                Type = SimEventType.Combo, Robot = me.Slot, Other = foe.Slot, Amount = links, Absorbed = ComboBonusFor(links), Position = foe.Pos,
                Zone = counter ? HitZone.Rear : HitZone.Front,
            });
        }

        static void EmitTrait(MatchState s, RobotSim me, RobotSim foe, WeaponType weapon, float amount) =>
            s.Emit(new SimEvent { Type = SimEventType.Trait, Robot = me.Slot, Other = foe.Slot, Amount = amount, Position = foe.Pos, Weapon = weapon });

        /// <param name="raw">The hit's damage before zones, shields and armour (a wall slam deals a share of it again).</param>
        static void ApplyEffect(MatchState s, RobotSim me, RobotSim target, WeaponDef def, float strength, float raw)
        {
            switch (def.Effect)
            {
                case WeaponEffect.Stun:
                    if (target.StunImmunity > 0f) break; // recently stunned: no stun-locks
                    float stun = def.EffectStrength * strength * FMath.Clamp(100f / target.Stats.Stability, 0.5f, 1.2f);
                    s.Emit(new SimEvent { Type = SimEventType.Stunned, Robot = target.Slot, Amount = stun, Position = target.Pos });
                    target.StunTimer = MathF.Max(target.StunTimer, stun);
                    target.StunImmunity = target.StunTimer + SimConstants.StunImmunitySeconds;
                    break;
                case WeaponEffect.Slow:
                    target.SlowFraction = MathF.Max(target.SlowTimer > 0f ? target.SlowFraction : 0f, def.EffectStrength * strength);
                    target.SlowTimer = 0.3f;
                    break;
                case WeaponEffect.Burn:
                    Ignite(target, 2f, def.EffectStrength * strength, false, me.Slot);
                    break;
                case WeaponEffect.Interrupt:
                {
                    // The blow knocks the target out of whatever it was doing: wind-ups are lost (the cooldown still
                    // runs) and a boost under way stops dead before the hammer's own knockback lands
                    bool cancelled = false;
                    if (target.Primary != null && target.Primary.Winding) { target.Primary.Winding = false; cancelled = true; }
                    foreach (var w in target.AddOnWeapons)
                        if (w.Winding) { w.Winding = false; cancelled = true; }
                    if (Boosting(target))
                    {
                        target.Knock = Vec2.Zero;
                        target.BoostCooldown = SimConstants.BoostCooldown - SimConstants.BoostSeconds;
                        cancelled = true;
                    }
                    if (cancelled) EmitTrait(s, me, target, def.Type, 1f);
                    break;
                }
                case WeaponEffect.WallSlam:
                    target.WallSlamBy = me.Slot;
                    target.WallSlamTimer = SimConstants.WallSlamWindow;
                    target.WallSlamDamage = raw * def.EffectStrength * strength;
                    break;
                case WeaponEffect.Expose:
                    target.ExposedTimer = def.EffectStrength * strength;
                    EmitTrait(s, me, target, def.Type, target.ExposedTimer);
                    break;
                case WeaponEffect.Unbalance:
                    target.UnbalanceTimer = MathF.Max(target.UnbalanceTimer, def.EffectStrength * strength);
                    EmitTrait(s, me, target, def.Type, target.UnbalanceTimer);
                    break;
                case WeaponEffect.Drain:
                {
                    float taken = MathF.Min(target.Energy, def.EffectStrength * strength);
                    target.Energy -= taken;
                    me.Energy = MathF.Min(me.Stats.Energy, me.Energy + taken * SimConstants.DrainKeep);
                    if (taken >= 1f) EmitTrait(s, me, target, def.Type, taken);
                    break;
                }
            }
        }

        /// <summary>The hotter fire burns out first: a weaker one neither cools it nor takes over its damage.</summary>
        static void Ignite(RobotSim r, float seconds, float dps, bool hazard, int by = -1)
        {
            if (r.BurnTimer > 0f && r.BurnDps > dps) return;
            r.BurnTimer = seconds;
            r.BurnDps = dps;
            r.BurnFromHazard = hazard;
            r.BurnBy = by;
        }

        /// <summary>Who started a robot's fire (the other robot in a duel), or null for a flame vent.</summary>
        static RobotSim Burner(MatchState s, RobotSim r) =>
            r.BurnFromHazard ? null : Duel(s) ? s.Robots[1 - r.Slot] : r.BurnBy >= 0 ? s.Robots[r.BurnBy] : null;

        static void Burn(MatchState s, RobotSim r)
        {
            if (r.BurnTimer <= 0f) return;
            r.BurnTimer -= Dt;
            var by = Burner(s, r);
            float dealt = ApplyDamage(by, r, r.BurnDps * Dt, 1f, r.BurnFromHazard);
            if (r.BurnFromHazard) r.Tally.Hazards += dealt;
            else { if (by != null) by.Tally.Burning += dealt; r.Tally.TakenOther += dealt; }
            Malfunctions.AddWear(s, r, PartSlot.Power, dealt);
        }

        /// <summary>
        /// Robots meet where their footprints (body and low front weapon, from the models) touch, so the models never pass
        /// into each other. The deepest overlap is pushed apart first, then any that is left.
        /// </summary>
        static void CollideRobots(MatchState s, RobotSim a, RobotSim b)
        {
            float invA = 1f / a.Mass, invB = 1f / b.Mass, invSum = invA + invB;
            var n = Vec2.Zero;
            for (int pass = 0; pass < 3; pass++)
            {
                if (!Deepest(a, b, out var normal, out float overlap)) break;
                if (pass == 0) n = normal;
                a.Pos -= normal * (overlap * invA / invSum);
                b.Pos += normal * (overlap * invB / invSum);
            }
            if (n.X == 0f && n.Y == 0f) return;

            var va = a.Vel + a.Knock;
            var vb = b.Vel + b.Knock;
            float approach = Vec2.Dot(va - vb, n);
            if (approach <= 0f) return;

            const float restitution = 0.25f;
            float j = (1f + restitution) * approach / invSum;
            b.Knock += n * (j * invB * MathF.Sqrt(a.Stats.Strength / MathF.Max(1f, b.Stats.Stability)) * b.RuleShove);
            a.Knock -= n * (j * invA * MathF.Sqrt(b.Stats.Strength / MathF.Max(1f, a.Stats.Stability)) * a.RuleShove);

            // Ramming damage: each robot hurts the other in proportion to its own closing speed and strength.
            float sa = Vec2.Dot(va, n), sb = Vec2.Dot(vb, -n);
            bool foes = a.Team != b.Team; // team-mates bump but do not hurt each other
            // Push Out: whoever drove into the other gets the credit if it then goes over the edge
            if (foes && b.TouchCredit && sa > 0.5f) { b.LastHitBy = a.Slot; b.SinceHitBy = 0f; }
            if (foes && a.TouchCredit && sb > 0.5f) { a.LastHitBy = b.Slot; a.SinceHitBy = 0f; }
            float toB = foes ? MathF.Max(0f, sa - 2.5f) * a.Stats.Strength * 0.1f : 0f;
            float toA = foes ? MathF.Max(0f, sb - 2.5f) * b.Stats.Strength * 0.1f : 0f;
            if (toB > 0f) Hit(s, a, b, toB, 0f, a.Pos, Pose.Of(b), out _, out _);
            if (toA > 0f) Hit(s, b, a, toA, 0f, b.Pos, Pose.Of(a), out _, out _);
            if (approach > 1.5f)
                s.Emit(new SimEvent { Type = SimEventType.Collision, Robot = a.Slot, Other = b.Slot, Amount = approach, Position = a.Pos + n * Hull.Support(a, n) });
        }

        /// <summary>Unstick for every pair still in play (in a duel, the one pair; the training dummy is robot 1).</summary>
        static void UnstickAll(MatchState s, bool training)
        {
            var rs = s.Robots;
            for (int i = 0; i < rs.Length; i++)
                for (int j = i + 1; j < rs.Length; j++)
                    if (rs[i].InPlay && rs[j].InPlay) Unstick(s.Arena, rs[i], rs[j], training && j == 1);
        }

        /// <summary>
        /// Takes out any overlap the walls put back: a robot pinned against a wall (or the bolted-down training dummy,
        /// <paramref name="bFixed"/>) cannot give way, so the other one is moved the whole distance.
        /// </summary>
        static void Unstick(ArenaDef arena, RobotSim a, RobotSim b, bool bFixed)
        {
            bool pinA = false, pinB = bFixed;
            for (int pass = 0; pass < 4; pass++)
            {
                if (!Deepest(a, b, out var n, out float overlap)) return;
                float shareA = pinA == pinB ? b.Mass / (a.Mass + b.Mass) : pinA ? 0f : 1f;
                a.Pos -= n * (overlap * shareA);
                b.Pos += n * (overlap * (1f - shareA));
                var wasA = a.Pos;
                CollideWalls(arena, a);
                if (wasA.X != a.Pos.X || wasA.Y != a.Pos.Y) pinA = true;
                if (bFixed) continue;
                var wasB = b.Pos;
                CollideWalls(arena, b);
                if (wasB.X != b.Pos.X || wasB.Y != b.Pos.Y) pinB = true;
            }
        }

        /// <summary>The deepest overlap between any of a's footprint boxes and any of b's (normal from a towards b).</summary>
        static bool Deepest(RobotSim a, RobotSim b, out Vec2 normal, out float overlap)
        {
            normal = Vec2.Zero;
            overlap = 0f;
            for (int i = 0; i < Hull.Count(a.Def); i++)
            {
                var ba = Hull.Box(a, i);
                for (int j = 0; j < Hull.Count(b.Def); j++)
                {
                    if (!ba.Overlaps(Hull.Box(b, j), out var n, out float depth) || depth <= overlap) continue;
                    normal = n;
                    overlap = depth;
                }
            }
            return overlap > 0f;
        }

        /// <summary>Walls during the fight: a robot rammed into one by a Piston Ram takes the slam damage.</summary>
        static void CollideWalls(MatchState s, RobotSim r)
        {
            var before = r.Knock;
            var at = r.Pos;
            CollideWalls(s.Arena, r);
            if (r.WallSlamTimer <= 0f || r.Disabled) return;
            // How fast it was thrown into the wall it just met (the bounce flipped that part of its knockback)
            float into = 0f;
            if (at.X != r.Pos.X) into = MathF.Max(into, before.X * MathF.Sign(at.X - r.Pos.X));
            if (at.Y != r.Pos.Y) into = MathF.Max(into, before.Y * MathF.Sign(at.Y - r.Pos.Y));
            var pushed = at - r.Pos; // a corner wall of the octagon pushes back along its own facing
            if (s.Arena.Octagon && pushed.LengthSq > 1e-8f) into = MathF.Max(into, Vec2.Dot(before, pushed.Normalized));
            if (into < SimConstants.WallSlamSpeed) return;
            var attacker = Duel(s) ? s.Robots[1 - r.Slot] : r.WallSlamBy >= 0 ? s.Robots[r.WallSlamBy] : null;
            if (attacker == null) return;
            float dealt = ApplyDamage(attacker, r, r.WallSlamDamage, 0f, false);
            attacker.Tally.ByWeapon[(int)WeaponType.Rammer] += dealt;
            r.Tally.TakenOther += dealt;
            r.WallSlamTimer = 0f;
            EmitTrait(s, attacker, r, WeaponType.Rammer, dealt);
        }

        static void CollideWalls(ArenaDef arena, RobotSim r)
        {
            // How far the footprint reaches past the centre towards each wall, whichever way the robot is turned
            float px = 0f, nx = 0f, py = 0f, ny = 0f;
            for (int i = 0; i < Hull.Count(r.Def); i++)
            {
                var b = Hull.Box(r, i);
                float ex = b.Extent(new Vec2(1f, 0f)), ey = b.Extent(new Vec2(0f, 1f));
                var c = b.C - r.Pos;
                px = MathF.Max(px, c.X + ex); nx = MathF.Max(nx, ex - c.X);
                py = MathF.Max(py, c.Y + ey); ny = MathF.Max(ny, ey - c.Y);
            }
            float h = arena.HalfSize;
            if (r.Pos.X > h - px) { r.Pos.X = h - px; if (r.Knock.X > 0) r.Knock.X *= -0.4f; if (r.Vel.X > 0) r.Vel.X = 0; }
            if (r.Pos.X < nx - h) { r.Pos.X = nx - h; if (r.Knock.X < 0) r.Knock.X *= -0.4f; if (r.Vel.X < 0) r.Vel.X = 0; }
            if (r.Pos.Y > h - py) { r.Pos.Y = h - py; if (r.Knock.Y > 0) r.Knock.Y *= -0.4f; if (r.Vel.Y > 0) r.Vel.Y = 0; }
            if (r.Pos.Y < ny - h) { r.Pos.Y = ny - h; if (r.Knock.Y < 0) r.Knock.Y *= -0.4f; if (r.Vel.Y < 0) r.Vel.Y = 0; }
            if (!arena.Octagon) return;
            // The octagon's four corner walls, the same way: stop at the wall, bounce part of the knockback off it
            for (int k = 0; k < 4; k++)
            {
                var n = new Vec2((k & 1) == 0 ? ArenaDef.Diagonal : -ArenaDef.Diagonal, (k & 2) == 0 ? ArenaDef.Diagonal : -ArenaDef.Diagonal);
                float reach = 0f;
                for (int i = 0; i < Hull.Count(r.Def); i++)
                {
                    var b = Hull.Box(r, i);
                    reach = MathF.Max(reach, Vec2.Dot(b.C - r.Pos, n) + b.Extent(n));
                }
                float over = Vec2.Dot(r.Pos, n) - (h - reach);
                if (over <= 0f) continue;
                r.Pos = r.Pos - n * over;
                float kn = Vec2.Dot(r.Knock, n);
                if (kn > 0f) r.Knock = r.Knock - n * (kn * 1.4f);
                float vn = Vec2.Dot(r.Vel, n);
                if (vn > 0f) r.Vel = r.Vel - n * vn;
            }
        }

        static void Hazards(MatchState s, RobotSim r)
        {
            if (s.Rumble?.Melt != null)
            {
                // Meltdown: molten floor burns straight through armour, and sets the robot alight for a moment
                float heat = Meltdown.Heat(s, r);
                if (heat > 0f)
                {
                    float dealt = ApplyDamage(null, r, heat, 1f, true);
                    r.Tally.Hazards += dealt;
                    Malfunctions.AddWear(s, r, PartSlot.Drive, dealt);
                    Ignite(r, 0.8f, 10f, true);
                    if (r.HazardEventTimer <= 0f)
                    {
                        r.HazardEventTimer = 0.15f;
                        s.Emit(new SimEvent { Type = SimEventType.HazardHit, Robot = r.Slot, Amount = dealt, Position = r.Pos, Hazard = HazardType.FlameVent });
                    }
                }
            }
            foreach (var h in s.Arena.Hazards)
            {
                var phase = h.PhaseAt(s.FightTime);
                if (h.Type == HazardType.Pit)
                {
                    if (phase == HazardPhase.Active && !r.Disabled && h.Contains(r.Pos, 0f, s.Arena)) IntoThePit(s, r);
                    continue;
                }
                if (phase != HazardPhase.Active || !h.Contains(r.Pos, r.Radius, s.Arena)) continue;

                float dealt = ApplyDamage(null, r, h.DamagePerSecond * Dt, 0f, true);
                r.Tally.Hazards += dealt;
                Malfunctions.AddWear(s, r, PartSlot.Drive, dealt);
                if (h.Push > 0f)
                {
                    var away = h.Shape == HazardShape.EdgeBand ? (-r.Pos).Normalized : (r.Pos - h.Center).Normalized;
                    r.Knock += away * (h.Push * Dt * 100f / MathF.Max(1f, r.Stats.Stability));
                }
                if (h.Type == HazardType.FlameVent) Ignite(r, 1.5f, 20f, true);
                if ((h.Type == HazardType.ElectricZone || h.Type == HazardType.Hammer) && r.StunImmunity <= 0f)
                {
                    // One jolt a discharge (or a slam): still for a moment while the throw carries it off, then immune for the rest
                    float jolt = h.Type == HazardType.Hammer ? Arenas.HammerJolt : Arenas.ElectricJolt;
                    r.StunTimer = MathF.Max(r.StunTimer, jolt);
                    r.StunImmunity = jolt + h.ActiveSeconds;
                }
                if (r.HazardEventTimer <= 0f)
                {
                    r.HazardEventTimer = 0.15f;
                    s.Emit(new SimEvent { Type = SimEventType.HazardHit, Robot = r.Slot, Amount = dealt, Position = r.Pos, Hazard = h.Type });
                }
            }
        }

        /// <summary>
        /// The Cage's pit: a robot whose middle goes over the open hole falls in and is out of the fight (the other robot wins
        /// at once, with no Final Blow). In training it is lifted straight back to where it started instead; only duels have a pit.
        /// </summary>
        static void IntoThePit(MatchState s, RobotSim r)
        {
            if (s.Training)
            {
                r.Pos = r.Home;
                r.Heading = r.HomeHeading;
                r.Vel = r.Knock = Vec2.Zero;
                return;
            }
            if (!Duel(s)) return;
            r.Fell = true;
            r.Health = 0f;
            r.Disabled = true;
            r.Vel = r.Knock = Vec2.Zero;
            var other = s.Robots[1 - r.Slot];
            s.Emit(new SimEvent { Type = SimEventType.Eliminated, Robot = r.Slot, Other = other.Slot, Amount = 2, Position = r.Pos, Zone = HitZone.Rear });
        }

        /// <summary>Time spent pressing the opponent (in a rumble the nearest one): close, and driving at them. Used for timeout scoring.</summary>
        static void Pressure(MatchState s, RobotSim me)
        {
            var foe = NearestFoe(s, me);
            if (foe == null) return;
            var to = foe.Pos - me.Pos;
            float dist = to.Length;
            if (dist > 4.5f) return;
            bool attacking = me.Primary != null && (me.Primary.Winding || me.Primary.Firing);
            foreach (var w in me.AddOnWeapons) attacking |= w.Winding || w.Firing;
            bool advancing = Vec2.Dot(me.Vel, to.Normalized) > 0.5f;
            if (attacking || advancing) me.PressureTime += Dt;
        }
    }

    public static class Scoring
    {
        /// <summary>
        /// Published timeout formula (GDD 9.3): 50% remaining health, 35% share of damage dealt,
        /// 15% share of time spent pressing the opponent.
        /// </summary>
        public static float TimeoutScore(RobotSim me, RobotSim foe)
        {
            var (health, damage, pressure) = Breakdown(me, foe);
            return health + damage + pressure;
        }

        /// <summary>The three parts of the timeout score (they add up to at most 1).</summary>
        public static (float health, float damage, float pressure) Breakdown(RobotSim me, RobotSim foe)
        {
            float totalDamage = me.DamageDealt + foe.DamageDealt;
            float totalPressure = me.PressureTime + foe.PressureTime;
            float damageShare = totalDamage > 0f ? me.DamageDealt / totalDamage : 0.5f;
            float pressureShare = totalPressure > 0f ? me.PressureTime / totalPressure : 0.5f;
            return (0.50f * me.HealthFraction, 0.35f * damageShare, 0.15f * pressureShare);
        }

        /// <summary>Winning slot, or -1 for a draw.</summary>
        public static int TimeoutWinner(RobotSim r0, RobotSim r1)
        {
            float s0 = TimeoutScore(r0, r1), s1 = TimeoutScore(r1, r0);
            if (MathF.Abs(s0 - s1) < 0.001f) return -1;
            return s0 > s1 ? 0 : 1;
        }
    }

    /// <summary>
    /// Final Blow timing (GDD 10.2). A marker sweeps back and forth across a bar; the ideal zone is the
    /// middle. The rating is a pure function of when the tap lands, so the server can verify it.
    /// </summary>
    public static class FinalBlowJudge
    {
        public const float SweepPeriod = 1.2f;

        /// <summary>Marker position 0..1 at a time since the Final Blow started.</summary>
        public static float MarkerAt(float elapsed)
        {
            float phase = (elapsed % SweepPeriod) / SweepPeriod;
            return phase < 0.5f ? phase * 2f : 2f - phase * 2f;
        }

        public static FinalBlowRating Rate(float elapsed)
        {
            float off = MathF.Abs(MarkerAt(elapsed) - 0.5f);
            if (off <= 0.04f) return FinalBlowRating.Perfect;
            if (off <= 0.10f) return FinalBlowRating.Excellent;
            if (off <= 0.22f) return FinalBlowRating.Good;
            return FinalBlowRating.Missed;
        }
    }
}
