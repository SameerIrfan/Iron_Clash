using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Each weapon's own trait (WeaponEffect), one test or more apiece.</summary>
    [TestFixture]
    public class TraitTests
    {
        static readonly InputCmd Fire = new InputCmd(0, 0, InputButtons.Primary);
        static readonly InputCmd FireAddOn = new InputCmd(0, 0, InputButtons.Secondary);

        /// <summary>An empty walled box: no hazards to muddy the numbers.</summary>
        static readonly ArenaDef Box = new ArenaDef { Id = "test_box", Name = "Box", HalfSize = 10f };

        static MatchState Match(WeaponType mine, WeaponType theirs, WeaponType? myAddOn = null, WeaponType? theirAddOn = null, ArenaDef arena = null,
            string me = "brawler_bolt", string them = "jugg_anvil") =>
            TestMatches.Fighting(TestMatches.Loadout(me, mine, myAddOn), TestMatches.Loadout(them, theirs, theirAddOn), arena ?? Box);

        /// <summary>Steps with robot 0 holding <paramref name="a"/> until its burst weapon lands, returning that tick's events.</summary>
        static SimEvent[] UntilHit(MatchState s, InputCmd a, Action beforeHit = null)
        {
            for (int i = 0; i < 100; i++)
            {
                var w = a.Has(InputButtons.Primary) ? s.Robots[0].Primary : s.Robots[0].AddOnWeapons[0];
                if (w.Winding && w.WindupTimer <= SimConstants.Dt * 1.01f) beforeHit?.Invoke();
                Simulation.Step(s, a, InputCmd.Idle);
                if (s.Events.Any(e => e.Type == SimEventType.WeaponHit && e.Robot == 0)) return s.Events.ToArray();
            }
            Assert.Fail("the weapon never landed");
            return null;
        }

        static bool HasTrait(SimEvent[] events, WeaponType w) => events.Any(e => e.Type == SimEventType.Trait && e.Weapon == w);

        static float Turned(MatchState s, int ticks)
        {
            var r = s.Robots[1];
            float start = r.Heading;
            for (int i = 0; i < ticks; i++)
            {
                Simulation.Step(s, InputCmd.Idle, new InputCmd(1f, 0f, InputButtons.None)); // steer hard east
                r.Pos = new Vec2(0f, 3f);
                r.Vel = r.Knock = Vec2.Zero;
            }
            return MathF.Abs(FMath.WrapAngle(r.Heading - start));
        }

        // ------------------------------------------------------------ catalogue

        [Test]
        public void Each_weapon_has_its_own_trait()
        {
            var expected = new (WeaponType w, WeaponEffect e)[]
            {
                (WeaponType.SledgeHammer, WeaponEffect.Interrupt), (WeaponType.Rammer, WeaponEffect.WallSlam),
                (WeaponType.Wedge, WeaponEffect.Expose), (WeaponType.SpikeLance, WeaponEffect.Charge),
                (WeaponType.LifterForks, WeaponEffect.Unbalance), (WeaponType.ShockClaws, WeaponEffect.Drain),
                (WeaponType.ElectricShocker, WeaponEffect.Stun), (WeaponType.SawDisc, WeaponEffect.Bite),
                (WeaponType.Chainsaw, WeaponEffect.Slow), (WeaponType.SpinningBlade, WeaponEffect.Gyro),
                (WeaponType.Flamethrower, WeaponEffect.Burn),
            };
            foreach (var (w, e) in expected)
                Assert.That(GameData.Weapon(w).Effect, Is.EqualTo(e), w.ToString());
            // Every weapon in the catalogue is in the list, so stun and slow are now one weapon's alone
            foreach (WeaponType w in Enum.GetValues(typeof(WeaponType)))
            {
                bool listed = expected.Any(x => x.w == w);
                try { GameData.Weapon(w); Assert.That(listed, w + " has no trait listed here"); }
                catch (System.Collections.Generic.KeyNotFoundException) { Assert.That(listed, Is.False); }
            }
            Assert.That(expected.Count(x => x.e == WeaponEffect.Stun), Is.EqualTo(1));
            Assert.That(expected.Count(x => x.e == WeaponEffect.Slow), Is.EqualTo(1));
        }

        // ------------------------------------------------------------ Sledge Hammer: Interrupt

        [Test]
        public void Hammer_knocks_the_target_out_of_its_wind_up()
        {
            var s = Match(WeaponType.SledgeHammer, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var foe = s.Robots[1];
            var events = UntilHit(s, Fire, () => { foe.Primary.Winding = true; foe.Primary.WindupTimer = 0.4f; });
            Assert.That(foe.Primary.Winding, Is.False);
            Assert.That(HasTrait(events, WeaponType.SledgeHammer));
        }

        [Test]
        public void Hammer_stops_a_boost_dead()
        {
            var s = Match(WeaponType.SledgeHammer, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var foe = s.Robots[1];
            UntilHit(s, Fire, () =>
            {
                foe.BoostCooldown = SimConstants.BoostCooldown; // just boosted, straight at robot 0
                foe.Knock = new Vec2(0f, -10f);
            });
            Assert.That(foe.Knock.Y, Is.GreaterThan(0f), "only the hammer's own knockback is left, away from the hammer");
        }

        [Test]
        public void Hammer_on_a_robot_doing_nothing_is_just_a_hit()
        {
            var s = Match(WeaponType.SledgeHammer, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            Assert.That(HasTrait(UntilHit(s, Fire), WeaponType.SledgeHammer), Is.False);
        }

        // ------------------------------------------------------------ Piston Ram: Wall Slam

        static (float slam, SimEvent[] events) Rammed(float wallGap)
        {
            var s = Match(WeaponType.Rammer, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var r0 = s.Robots[0];
            var r1 = s.Robots[1];
            // Slide the pair north so robot 1 stands wallGap from the north wall
            float shift = Box.HalfSize - r1.Radius - wallGap - r1.Pos.Y;
            r0.Pos += new Vec2(0f, shift);
            r1.Pos += new Vec2(0f, shift);
            var all = UntilHit(s, Fire).ToList();
            for (int i = 0; i < 40; i++) { Simulation.Step(s, InputCmd.Idle, InputCmd.Idle); all.AddRange(s.Events); }
            float slam = all.Where(e => e.Type == SimEventType.Trait && e.Weapon == WeaponType.Rammer).Sum(e => e.Amount);
            return (slam, all.ToArray());
        }

        [Test]
        public void Ram_into_a_wall_deals_extra_damage()
        {
            var (slam, _) = Rammed(0.3f);
            float hit = GameData.Weapon(WeaponType.Rammer).Damage;
            Assert.That(slam, Is.GreaterThan(0f));
            Assert.That(slam, Is.LessThan(hit * 0.25f * 1.5f + 1f), "about a quarter of the hit (zones can scale it)");
        }

        [Test]
        public void Ram_in_the_open_deals_no_slam()
        {
            Assert.That(Rammed(8f).slam, Is.EqualTo(0f));
        }

        // ------------------------------------------------------------ Flip Wedge: Expose

        [Test]
        public void Wedge_leaves_the_target_open_to_a_rear_hit()
        {
            var s = Match(WeaponType.Wedge, WeaponType.SledgeHammer, myAddOn: WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            UntilHit(s, Fire);
            Assert.That(s.Robots[1].ExposedTimer, Is.GreaterThan(0f));
            Assert.That(s.Robots[1].StunTimer, Is.EqualTo(0f), "the wedge no longer stuns");

            // Face to face again: the hammer add-on lands on the front, but it counts as the rear
            TestMatches.FaceOff(s, 0.02f);
            var hit = UntilHit(s, FireAddOn).First(e => e.Type == SimEventType.WeaponHit);
            Assert.That(hit.Zone, Is.EqualTo(HitZone.Rear));
            Assert.That(s.Robots[1].ExposedTimer, Is.EqualTo(0f), "one blow uses the opening up");
        }

        [Test]
        public void Exposure_runs_out()
        {
            var s = Match(WeaponType.Wedge, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            UntilHit(s, Fire);
            TestMatches.Run(s, (int)(GameData.Weapon(WeaponType.Wedge).EffectStrength * SimConstants.TickRate) + 1, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Robots[1].ExposedTimer, Is.EqualTo(0f));
        }

        // ------------------------------------------------------------ Spike Lance: Charge

        [Test]
        public void Lance_hits_harder_the_faster_it_is_going()
        {
            var s = Match(WeaponType.SpikeLance, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var me = s.Robots[0];
            var foe = s.Robots[1];
            Assert.That(Simulation.ChargeMultiplier(me, foe, 0.5f), Is.EqualTo(SimConstants.ChargeStandstill).Within(1e-4f));
            me.Vel = new Vec2(0f, me.Stats.Speed);
            Assert.That(Simulation.ChargeMultiplier(me, foe, 0.5f), Is.EqualTo(1.5f).Within(1e-4f));
            me.Vel = new Vec2(0f, -me.Stats.Speed); // backing away
            Assert.That(Simulation.ChargeMultiplier(me, foe, 0.5f), Is.EqualTo(SimConstants.ChargeStandstill).Within(1e-4f));
        }

        [Test]
        public void A_charging_lance_deals_more_than_a_standing_one()
        {
            float Dealt(bool charging)
            {
                var s = Match(WeaponType.SpikeLance, WeaponType.SledgeHammer);
                TestMatches.FaceOff(s, 0.02f);
                var me = s.Robots[0];
                var hit = UntilHit(s, Fire, () => { if (charging) me.Vel = new Vec2(0f, me.Stats.Speed); });
                return hit.First(e => e.Type == SimEventType.WeaponHit).Amount;
            }
            float still = Dealt(false), charging = Dealt(true);
            Assert.That(charging / still, Is.GreaterThan(1.4f));
        }

        // ------------------------------------------------------------ Lifter Forks: Unbalance

        [Test]
        public void Forks_leave_the_target_slow_to_turn()
        {
            var s = Match(WeaponType.LifterForks, WeaponType.SledgeHammer);
            float normal = Turned(s, 10);

            s = Match(WeaponType.LifterForks, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var events = UntilHit(s, Fire);
            Assert.That(HasTrait(events, WeaponType.LifterForks));
            Assert.That(s.Robots[1].UnbalanceTimer, Is.GreaterThan(1.9f));
            Assert.That(s.Robots[1].StunTimer, Is.EqualTo(0f), "the forks no longer stun");
            s.Robots[1].Heading = FMath.Pi;
            float unbalanced = Turned(s, 10);
            Assert.That(unbalanced / normal, Is.EqualTo(SimConstants.UnbalancedTurn).Within(0.02f));
        }

        // ------------------------------------------------------------ Shock Claws: Drain

        [Test]
        public void Claws_drain_energy_from_the_target_to_the_attacker()
        {
            var s = Match(WeaponType.ShockClaws, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var me = s.Robots[0];
            var foe = s.Robots[1];
            float meBefore = 0f, foeBefore = 0f;
            var events = UntilHit(s, Fire, () => { me.Energy = 40f; foe.Energy = 60f; meBefore = me.Energy; foeBefore = foe.Energy; });
            float regen = SimConstants.EnergyRegenPerSecond * SimConstants.Dt;
            float drain = GameData.Weapon(WeaponType.ShockClaws).EffectStrength;
            Assert.That(foe.Energy, Is.EqualTo(foeBefore + regen - drain).Within(0.01f));
            Assert.That(me.Energy, Is.EqualTo(meBefore + regen + drain * SimConstants.DrainKeep).Within(0.01f));
            Assert.That(HasTrait(events, WeaponType.ShockClaws));
            Assert.That(foe.StunTimer, Is.EqualTo(0f), "the claws no longer stun");
        }

        [Test]
        public void Claws_cannot_drain_an_empty_robot()
        {
            var s = Match(WeaponType.ShockClaws, WeaponType.SledgeHammer);
            TestMatches.FaceOff(s, 0.02f);
            var foe = s.Robots[1];
            var events = UntilHit(s, Fire, () => foe.Energy = 0f);
            Assert.That(foe.Energy, Is.GreaterThanOrEqualTo(0f));
            Assert.That(HasTrait(events, WeaponType.ShockClaws), Is.False);
        }

        // ------------------------------------------------------------ Buzz Saw: Bite

        [Test]
        public void Saw_bites_deeper_the_longer_it_stays_on()
        {
            var s = Match(WeaponType.SawDisc, WeaponType.SledgeHammer);
            var foe = s.Robots[1];
            float Tick()
            {
                TestMatches.FaceOff(s, 0.02f);
                float before = foe.DamageTaken;
                Simulation.Step(s, Fire, InputCmd.Idle);
                return foe.DamageTaken - before;
            }
            float first = Tick();
            float last = 0f;
            for (int i = 0; i < (int)(SimConstants.BiteSeconds * SimConstants.TickRate) + 5; i++) last = Tick();
            Assert.That(last / first, Is.EqualTo(1f + GameData.Weapon(WeaponType.SawDisc).EffectStrength).Within(0.03f));
            Assert.That(s.Robots[0].Primary.BiteTime, Is.GreaterThanOrEqualTo(SimConstants.BiteSeconds));
            Assert.That(foe.SlowTimer, Is.EqualTo(0f), "the saw no longer slows");

            // Let go for a moment and the bite starts over
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Robots[0].Primary.BiteTime, Is.EqualTo(0f));
            Assert.That(Tick() / first, Is.LessThan(1.05f));
        }

        // ------------------------------------------------------------ Spinning Blade: Gyro

        [Test]
        public void Blade_steadies_its_robot_against_knockback()
        {
            float Knocked(bool blade)
            {
                var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer),
                    TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer, blade ? WeaponType.SpinningBlade : (WeaponType?)null), Box);
                TestMatches.FaceOff(s, 0.02f);
                UntilHit(s, Fire);
                return s.Robots[1].Knock.Length;
            }
            float plain = Knocked(false), steady = Knocked(true);
            float gyro = GameData.Weapon(WeaponType.SpinningBlade).EffectStrength;
            Assert.That(steady / plain, Is.EqualTo(1f - gyro).Within(0.03f));
        }

        [Test]
        public void Blade_makes_its_robot_slower_to_turn()
        {
            var plain = Match(WeaponType.SledgeHammer, WeaponType.SledgeHammer);
            var gyro = Match(WeaponType.SledgeHammer, WeaponType.SledgeHammer, theirAddOn: WeaponType.SpinningBlade);
            Assert.That(Turned(gyro, 10) / Turned(plain, 10), Is.EqualTo(SimConstants.GyroTurn).Within(0.02f));
        }

        // ------------------------------------------------------------ online

        [Test]
        public void Trait_state_survives_a_rollback_copy()
        {
            var s = Match(WeaponType.SawDisc, WeaponType.SledgeHammer);
            var r = s.Robots[1];
            r.ExposedTimer = 1.1f; r.UnbalanceTimer = 1.7f; r.WallSlamTimer = 0.3f; r.WallSlamDamage = 24f;
            s.Robots[0].Primary.BiteTime = 0.9f;
            var c = s.Clone();
            Assert.That(c.Robots[1].ExposedTimer, Is.EqualTo(1.1f));
            Assert.That(c.Robots[1].WallSlamDamage, Is.EqualTo(24f));
            Assert.That(c.Robots[0].Primary.BiteTime, Is.EqualTo(0.9f));
        }
    }
}
