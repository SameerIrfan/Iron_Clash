using System;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// The authoritative 1v1 combat simulation. Fixed 50 Hz step, no engine dependencies.
    /// The server runs it as referee; the phone runs the same code to predict its own robot.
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
            s.Robots[0] = CreateRobot(0, a, new Vec2(0f, -arena.HalfSize * 0.6f), 0f);
            s.Robots[1] = CreateRobot(1, b, new Vec2(0f, arena.HalfSize * 0.6f), FMath.Pi);
            return s;
        }

        static RobotSim CreateRobot(int slot, RobotLoadout l, Vec2 pos, float heading)
        {
            var stats = Upgrades.EffectiveStats(l.Robot, l.RobotLevel);
            var weapons = new System.Collections.Generic.List<WeaponSim>();
            var shields = new System.Collections.Generic.List<ShieldSim>();
            float speedPenalty = 0f;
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
                            Def = a.Weapon,
                            DamageMultiplier = Upgrades.WeaponDamageMultiplier(l.AddOnLevel) * SimConstants.AddOnWeaponDamage,
                            EffectMultiplier = SimConstants.AddOnWeaponDamage,
                        });
                        speedPenalty += SimConstants.AddOnWeaponSpeedPenalty[(int)a.Weapon.Class];
                    }
                    else
                    {
                        shields.Add(new ShieldSim { Def = a.Shield, Health = a.Shield.Health * Upgrades.WeaponDamageMultiplier(l.AddOnLevel) });
                        speedPenalty += a.Shield.SpeedPenalty;
                    }
                }
            }
            stats.Speed *= 1f - speedPenalty;
            var r = new RobotSim
            {
                Slot = slot, Def = l.Robot, Stats = stats, MaxHealth = stats.Health,
                Health = stats.Health * FMath.Clamp(l.Condition, 0.01f, 1f),
                Energy = stats.Energy, Pos = pos, Heading = heading,
                Primary = l.Primary != null ? new WeaponSim { Def = l.Primary, DamageMultiplier = Upgrades.WeaponDamageMultiplier(l.PrimaryLevel) } : null,
                AddOnWeapons = weapons.ToArray(),
                Shields = shields.ToArray(),
            };
            return r;
        }

        /// <summary>Advances the match by one tick with both players' inputs.</summary>
        public static void Step(MatchState s, InputCmd in0, InputCmd in1)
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
                        s.PhaseTimer = SimConstants.MatchSeconds;
                    }
                    break;

                case MatchPhase.Fighting:
                    StepFight(s, in0, in1);
                    break;

                case MatchPhase.FinalBlow:
                    StepFinalBlow(s, in0, in1);
                    break;
            }
            s.Robots[0].PrevButtons = in0.Buttons;
            s.Robots[1].PrevButtons = in1.Buttons;
        }

        static void StepFight(MatchState s, InputCmd in0, InputCmd in1)
        {
            s.FightTime += Dt;
            s.PhaseTimer -= Dt;
            var r0 = s.Robots[0];
            var r1 = s.Robots[1];

            UpdateTimers(r0);
            UpdateTimers(r1);
            Drive(s, r0, in0);
            Drive(s, r1, in1);
            Weapons(s, r0, r1, in0);
            Weapons(s, r1, r0, in1);
            Integrate(r0);
            Integrate(r1);
            CollideRobots(s, r0, r1);
            CollideWalls(s.Arena, r0);
            CollideWalls(s.Arena, r1);
            Hazards(s, r0);
            Hazards(s, r1);
            Burn(s, r0);
            Burn(s, r1);
            Pressure(r0, r1);
            Pressure(r1, r0);

            bool d0 = r0.Health <= 0f, d1 = r1.Health <= 0f;
            if (d0 || d1)
            {
                if (d0) Disable(s, r0);
                if (d1) Disable(s, r1);
                if (d0 && d1)
                    EndMatch(s, -1, WinReason.Draw);
                else
                {
                    s.Winner = d0 ? 1 : 0;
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

        static void StepFinalBlow(MatchState s, InputCmd in0, InputCmd in1)
        {
            // The result is already decided. The finisher is celebration plus a bonus roll only (GDD 10.3).
            s.PhaseTimer -= Dt;
            s.FinalBlowElapsed += Dt;
            foreach (var r in s.Robots)
            {
                r.Vel = r.Vel * 0.9f;
                r.Knock = r.Knock * 0.9f;
                r.Pos += (r.Vel + r.Knock) * Dt;
                CollideWalls(s.Arena, r);
            }

            var winner = s.Robots[s.Winner];
            var input = s.Winner == 0 ? in0 : in1;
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
            EndMatch(s, 1 - leavingSlot, WinReason.Forfeit);
        }

        static void EndMatch(MatchState s, int winner, WinReason reason)
        {
            s.Winner = winner;
            s.Reason = reason;
            s.Phase = MatchPhase.Ended;
            s.PhaseTimer = 0f;
            s.Emit(new SimEvent { Type = SimEventType.MatchEnd, Robot = winner, Amount = (float)reason });
        }

        static void Disable(MatchState s, RobotSim r)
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
            r.HazardEventTimer = MathF.Max(0f, r.HazardEventTimer - Dt);
            r.Energy = MathF.Min(r.Stats.Energy, r.Energy + SimConstants.EnergyRegenPerSecond * Dt);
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

        static float TurnRate(RobotSim r) => 2.2f + r.Stats.Acceleration * 0.12f;

        static float Grip(RobotSim r) => r.Def.Drive switch
        {
            DriveType.Treads => 9f,
            DriveType.Hover => 3f,
            _ => 6f
        };

        static void Drive(MatchState s, RobotSim r, InputCmd input)
        {
            var move = new Vec2(input.MoveX, input.MoveY).ClampLength(1f);
            bool stunned = r.StunTimer > 0f;
            if (stunned) move = Vec2.Zero;

            float mag = move.Length;
            if (mag > 0.1f)
                r.Heading = FMath.RotateTowards(r.Heading, move.ToHeading(), TurnRate(r) * Dt);

            var fwd = Vec2.FromHeading(r.Heading);
            float align = mag > 0.1f ? MathF.Max(0f, Vec2.Dot(fwd, move.Normalized)) : 0f;
            float slow = r.SlowTimer > 0f ? 1f - r.SlowFraction : 1f;
            float targetSpeed = r.Stats.Speed * slow * mag * (0.35f + 0.65f * align);

            float vForward = Vec2.Dot(r.Vel, fwd);
            var lateral = r.Vel - fwd * vForward;
            float accel = vForward > targetSpeed ? r.Stats.Acceleration * 1.5f : r.Stats.Acceleration;
            vForward = FMath.MoveTowards(vForward, targetSpeed, accel * Dt);
            lateral = lateral * MathF.Max(0f, 1f - Grip(r) * Dt);
            r.Vel = fwd * vForward + lateral;

            bool boostPressed = input.Has(InputButtons.Boost) && (r.PrevButtons & InputButtons.Boost) == 0;
            if (boostPressed && !stunned && r.BoostCooldown <= 0f && r.Energy >= SimConstants.BoostEnergy)
            {
                r.Knock += fwd * (r.Stats.Speed * 1.6f);
                r.Energy -= SimConstants.BoostEnergy;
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

        /// <summary>True when target is inside the weapon's reach and cone.</summary>
        public static bool InReach(RobotSim attacker, RobotSim target, WeaponDef w)
        {
            var d = target.Pos - attacker.Pos;
            float dist = d.Length;
            if (dist - attacker.Radius - target.Radius > w.Range) return false;
            if (w.ArcDegrees >= 360f) return true;
            float angle = MathF.Abs(FMath.WrapAngle(d.ToHeading() - attacker.Heading));
            float halfArc = w.ArcDegrees * 0.5f * FMath.Deg2Rad + MathF.Atan2(target.Radius, MathF.Max(dist, 0.01f));
            return angle <= halfArc;
        }

        static void Weapons(MatchState s, RobotSim me, RobotSim foe, InputCmd input)
        {
            bool stunned = me.StunTimer > 0f;
            UseWeapon(s, me, foe, me.Primary, !stunned && input.Has(InputButtons.Primary));
            // Every add-on weapon fires on the Secondary button; each keeps its own reach, cooldown and energy cost.
            foreach (var w in me.AddOnWeapons)
                UseWeapon(s, me, foe, w, !stunned && input.Has(InputButtons.Secondary));
        }

        static void UseWeapon(MatchState s, RobotSim me, RobotSim foe, WeaponSim w, bool held)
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
                        if (InReach(me, foe, def))
                        {
                            float dealt = Hit(s, me, foe, def.Damage * w.DamageMultiplier, def.ArmourPierce, me.Pos, out var zone, out float absorbed);
                            ApplyKnock(me, foe, def.Impact);
                            ApplyEffect(s, foe, def, w.EffectMultiplier);
                            s.Emit(new SimEvent { Type = SimEventType.WeaponHit, Robot = me.Slot, Other = foe.Slot, Amount = dealt, Position = foe.Pos, Weapon = def.Type, Zone = zone, Absorbed = absorbed });
                        }
                    }
                }
                else if (held && w.Cooldown <= 0f && me.Energy >= def.EnergyCost)
                {
                    me.Energy -= def.EnergyCost;
                    w.Winding = true;
                    w.WindupTimer = def.Windup;
                    w.Cooldown = def.Cooldown;
                    s.Emit(new SimEvent { Type = SimEventType.WeaponSwing, Robot = me.Slot, Weapon = def.Type, Position = me.Pos });
                }
                return;
            }

            // Continuous weapons
            float cost = def.EnergyCost * Dt;
            if (!held || me.Energy < cost) return;
            me.Energy -= cost;
            w.Firing = true;
            if (!InReach(me, foe, def)) return;

            float d = Hit(s, me, foe, def.Damage * w.DamageMultiplier * Dt, def.ArmourPierce, me.Pos, out var hitZone, out float soaked);
            ApplyKnock(me, foe, def.Impact * Dt * 4f);
            ApplyEffect(s, foe, def, w.EffectMultiplier);
            w.PendingDealt += d;
            w.PendingSoaked += soaked;
            if (w.HitEventTimer <= 0f)
            {
                // One event per 0.1 s carrying everything dealt since the last one (effects and damage numbers add up right).
                w.HitEventTimer = 0.1f;
                s.Emit(new SimEvent { Type = SimEventType.ContinuousHit, Robot = me.Slot, Other = foe.Slot, Amount = w.PendingDealt, Position = foe.Pos, Weapon = def.Type, Zone = hitZone, Absorbed = w.PendingSoaked });
                w.PendingDealt = w.PendingSoaked = 0f;
            }
        }

        /// <summary>Front within 50 degrees of the heading, rear within 40 degrees of straight behind, sides in between.</summary>
        public const float FrontHalfArcDegrees = 50f, RearHalfArcDegrees = 40f;

        /// <summary>Which zone of <paramref name="target"/> faces a point (the attacker's position).</summary>
        public static HitZone ZoneOf(RobotSim target, Vec2 from)
        {
            var d = from - target.Pos;
            if (d.Length < 1e-4f) return HitZone.Front;
            float angle = MathF.Abs(FMath.WrapAngle(d.ToHeading() - target.Heading)) * FMath.Rad2Deg;
            if (angle <= FrontHalfArcDegrees) return HitZone.Front;
            if (angle >= 180f - RearHalfArcDegrees) return HitZone.Rear;
            return HitZone.Side;
        }

        /// <summary>
        /// A directional hit from <paramref name="from"/>: the zone multiplier applies first (rear hits hurt most), then an
        /// intact shield on that zone soaks its share until it breaks, then armour reduces what reaches the robot.
        /// Returns the damage dealt to the robot's health.
        /// </summary>
        static float Hit(MatchState s, RobotSim attacker, RobotSim target, float raw, float pierce, Vec2 from, out HitZone zone, out float absorbed)
        {
            zone = ZoneOf(target, from);
            absorbed = 0f;
            if (target.Disabled || raw <= 0f) return 0f;
            raw *= target.Def.Zones.For(zone);
            var shield = target.ShieldFor(zone);
            if (shield != null)
            {
                absorbed = MathF.Min(raw * shield.Def.Absorb, shield.Health);
                shield.Health -= absorbed;
                raw -= absorbed;
                if (shield.Broken)
                {
                    shield.Health = 0f;
                    s.Emit(new SimEvent { Type = SimEventType.ShieldBroken, Robot = target.Slot, Other = attacker?.Slot ?? -1, Position = target.Pos, Zone = zone });
                }
            }
            return ApplyDamage(attacker, target, raw, pierce, false);
        }

        /// <summary>Applies armour and records statistics. Returns the damage actually dealt. Undirected: burn and hazards.</summary>
        static float ApplyDamage(RobotSim attacker, RobotSim target, float raw, float pierce, bool environment)
        {
            if (target.Disabled || raw <= 0f) return 0f;
            float armour = target.Stats.Armour * (1f - FMath.Clamp01(pierce));
            float dealt = raw * 100f / (100f + armour);
            target.Health -= dealt;
            target.DamageTaken += dealt;
            if (environment) target.EnvironmentDamageTaken += dealt;
            if (attacker != null) attacker.DamageDealt += dealt;
            return dealt;
        }

        static void ApplyKnock(RobotSim from, RobotSim target, float impact)
        {
            var dir = (target.Pos - from.Pos).Normalized;
            target.Knock += dir * (impact * 100f / MathF.Max(1f, target.Stats.Stability));
        }

        static void ApplyEffect(MatchState s, RobotSim target, WeaponDef def, float strength)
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
                    target.SlowTimer = 0.3f;
                    target.SlowFraction = MathF.Max(target.SlowTimer > 0f ? target.SlowFraction : 0f, def.EffectStrength * strength);
                    break;
                case WeaponEffect.Burn:
                    target.BurnTimer = 2f;
                    target.BurnDps = def.EffectStrength * strength;
                    break;
            }
        }

        static void Burn(MatchState s, RobotSim r)
        {
            if (r.BurnTimer <= 0f) return;
            r.BurnTimer -= Dt;
            var other = s.Robots[1 - r.Slot];
            ApplyDamage(other, r, r.BurnDps * Dt, 1f, false);
        }

        static void CollideRobots(MatchState s, RobotSim a, RobotSim b)
        {
            var d = b.Pos - a.Pos;
            float dist = d.Length;
            float minDist = a.Radius + b.Radius;
            if (dist >= minDist) return;

            var n = dist > 1e-4f ? d / dist : new Vec2(0f, 1f);
            float overlap = minDist - dist;
            float invA = 1f / a.Mass, invB = 1f / b.Mass, invSum = invA + invB;
            a.Pos -= n * (overlap * invA / invSum);
            b.Pos += n * (overlap * invB / invSum);

            var va = a.Vel + a.Knock;
            var vb = b.Vel + b.Knock;
            float approach = Vec2.Dot(va - vb, n);
            if (approach <= 0f) return;

            const float restitution = 0.25f;
            float j = (1f + restitution) * approach / invSum;
            b.Knock += n * (j * invB * MathF.Sqrt(a.Stats.Strength / MathF.Max(1f, b.Stats.Stability)));
            a.Knock -= n * (j * invA * MathF.Sqrt(b.Stats.Strength / MathF.Max(1f, a.Stats.Stability)));

            // Ramming damage: each robot hurts the other in proportion to its own closing speed and strength.
            float sa = Vec2.Dot(va, n), sb = Vec2.Dot(vb, -n);
            float toB = MathF.Max(0f, sa - 2.5f) * a.Stats.Strength * 0.1f;
            float toA = MathF.Max(0f, sb - 2.5f) * b.Stats.Strength * 0.1f;
            if (toB > 0f) Hit(s, a, b, toB, 0f, a.Pos, out _, out _);
            if (toA > 0f) Hit(s, b, a, toA, 0f, b.Pos, out _, out _);
            if (approach > 1.5f)
                s.Emit(new SimEvent { Type = SimEventType.Collision, Robot = a.Slot, Other = b.Slot, Amount = approach, Position = a.Pos + n * a.Radius });
        }

        static void CollideWalls(ArenaDef arena, RobotSim r)
        {
            float limit = arena.HalfSize - r.Radius;
            if (r.Pos.X > limit) { r.Pos.X = limit; if (r.Knock.X > 0) r.Knock.X *= -0.4f; if (r.Vel.X > 0) r.Vel.X = 0; }
            if (r.Pos.X < -limit) { r.Pos.X = -limit; if (r.Knock.X < 0) r.Knock.X *= -0.4f; if (r.Vel.X < 0) r.Vel.X = 0; }
            if (r.Pos.Y > limit) { r.Pos.Y = limit; if (r.Knock.Y > 0) r.Knock.Y *= -0.4f; if (r.Vel.Y > 0) r.Vel.Y = 0; }
            if (r.Pos.Y < -limit) { r.Pos.Y = -limit; if (r.Knock.Y < 0) r.Knock.Y *= -0.4f; if (r.Vel.Y < 0) r.Vel.Y = 0; }
        }

        static void Hazards(MatchState s, RobotSim r)
        {
            foreach (var h in s.Arena.Hazards)
            {
                var phase = h.PhaseAt(s.FightTime);
                if (phase != HazardPhase.Active || !h.Contains(r.Pos, r.Radius, s.Arena.HalfSize)) continue;

                float dealt = ApplyDamage(null, r, h.DamagePerSecond * Dt, 0f, true);
                if (h.Push > 0f)
                {
                    var away = h.Shape == HazardShape.EdgeBand ? (-r.Pos).Normalized : (r.Pos - h.Center).Normalized;
                    r.Knock += away * (h.Push * Dt * 100f / MathF.Max(1f, r.Stats.Stability));
                }
                if (h.Type == HazardType.FlameVent) { r.BurnTimer = 1.5f; r.BurnDps = 20f; }
                if (h.Type == HazardType.ElectricZone && r.StunTimer <= 0f) r.StunTimer = 0.3f;
                if (r.HazardEventTimer <= 0f)
                {
                    r.HazardEventTimer = 0.15f;
                    s.Emit(new SimEvent { Type = SimEventType.HazardHit, Robot = r.Slot, Amount = dealt, Position = r.Pos, Hazard = h.Type });
                }
            }
        }

        /// <summary>Time spent pressing the opponent: close, and driving at them. Used for timeout scoring.</summary>
        static void Pressure(RobotSim me, RobotSim foe)
        {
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
            float totalDamage = me.DamageDealt + foe.DamageDealt;
            float totalPressure = me.PressureTime + foe.PressureTime;
            float damageShare = totalDamage > 0f ? me.DamageDealt / totalDamage : 0.5f;
            float pressureShare = totalPressure > 0f ? me.PressureTime / totalPressure : 0.5f;
            return 0.50f * me.HealthFraction + 0.35f * damageShare + 0.15f * pressureShare;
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
