using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    public static class TestMatches
    {
        /// <summary>A robot with <paramref name="primary"/> in its base-weapon slot (to test weapons in isolation)
        /// and an optional add-on weapon.</summary>
        public static RobotLoadout Loadout(string robot, WeaponType primary, WeaponType? addOn = null, float condition = 1f) => new RobotLoadout
        {
            Robot = GameData.Robot(robot),
            Condition = condition,
            Primary = GameData.Weapon(primary),
            AddOns = addOn.HasValue ? new List<AddOnDef> { AddOnDef.Of(GameData.Weapon(addOn.Value)) } : new List<AddOnDef>(),
        };

        public static MatchState Fighting(RobotLoadout a, RobotLoadout b, ArenaDef arena = null)
        {
            var s = Simulation.CreateMatch(arena ?? Arenas.ScrapYard, a, b, 42);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            return s;
        }

        /// <summary>Puts robot 1 directly in front of robot 0, facing each other, in the safe middle of the arena.</summary>
        public static void FaceOff(MatchState s, float gap)
        {
            var r0 = s.Robots[0];
            var r1 = s.Robots[1];
            r0.Pos = new Vec2(0f, -0.5f * (r0.Def.Front + r1.Def.Front + gap));
            r1.Pos = new Vec2(0f, 0.5f * (r0.Def.Front + r1.Def.Front + gap));
            r0.Heading = 0f;
            r1.Heading = FMath.Pi;
            r0.Vel = r1.Vel = r0.Knock = r1.Knock = Vec2.Zero;
        }

        /// <summary>Moves robot 1 along the line so the clear space between the footprints is <paramref name="gap"/>,
        /// whichever way robot 1 is turned.</summary>
        public static void Place(MatchState s, float gap)
        {
            var r0 = s.Robots[0];
            var r1 = s.Robots[1];
            r1.Pos = r0.Pos + new Vec2(0f, 1f) * (Hull.Support(r0, new Vec2(0f, 1f)) + Hull.Support(r1, new Vec2(0f, -1f)) + gap);
        }

        public static void Run(MatchState s, int ticks, InputCmd a, InputCmd b)
        {
            for (int i = 0; i < ticks && !s.IsOver; i++) Simulation.Step(s, a, b);
        }
    }

    [TestFixture]
    public class EffectTests
    {
        [Test]
        public void An_add_on_leaves_the_energy_of_one_claw_strike()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.ShockClaws, WeaponType.Flamethrower), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            float strike = GameData.Weapon(WeaponType.ShockClaws).EnergyCost;
            Assert.That(strike, Is.GreaterThan(0f));
            s.Robots[0].Energy = strike + 20f;
            float least = float.MaxValue;
            bool burned = false;
            for (int i = 0; i < 50 * 20; i++)
            {
                TestMatches.FaceOff(s, 9f); // out of reach: only the flames cost energy
                Simulation.Step(s, new InputCmd { Buttons = InputButtons.Secondary }, InputCmd.Idle);
                least = Math.Min(least, s.Robots[0].Energy);
                burned |= s.Robots[0].AddOnWeapons[0].Firing;
            }
            Assert.That(burned, Is.True);
            Assert.That(least, Is.GreaterThanOrEqualTo(strike - 0.001f).And.LessThan(strike + 5f), "it burns down to one strike and no further");
        }

        /// <summary>Robot 1 has just been lit by a vent in Furnace Pit, with robot 0 far away.</summary>
        static MatchState Lit()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), Arenas.FurnacePit);
            HazardDef vent = null;
            foreach (var h in s.Arena.Hazards) if (h.Type == HazardType.FlameVent) { vent = h; break; }
            for (int i = 0; i < 50 * 60 && s.Robots[1].BurnTimer <= 0f; i++)
            {
                s.Robots[1].Pos = vent.Center;
                s.Robots[1].Vel = s.Robots[1].Knock = Vec2.Zero;
                s.Robots[0].Pos = new Vec2(-vent.Center.X, -vent.Center.Y);
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            }
            Assert.That(s.Robots[1].BurnTimer, Is.GreaterThan(0f));
            return s;
        }

        [Test]
        public void Fire_from_a_vent_is_nobodys_damage()
        {
            var s = Lit();
            var r = s.Robots[1];
            r.Pos = Vec2.Zero;
            float taken = r.DamageTaken;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(r.DamageTaken, Is.GreaterThan(taken));
            Assert.That(s.Robots[0].DamageDealt, Is.EqualTo(0f));
            Assert.That(r.EnvironmentDamageTaken, Is.EqualTo(r.DamageTaken).Within(0.01f));
        }

        [Test]
        public void A_slow_that_has_run_out_does_not_come_back_with_the_next_one()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.Chainsaw), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            var foe = s.Robots[1];
            foe.SlowTimer = 0f;
            foe.SlowFraction = 0.9f; // left over from an earlier, stronger slow
            for (int i = 0; i < 10; i++) Simulation.Step(s, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
            Assert.That(foe.SlowTimer, Is.GreaterThan(0f));
            Assert.That(foe.SlowFraction, Is.EqualTo(GameData.Weapon(WeaponType.Chainsaw).EffectStrength).Within(0.001f));
        }

        [Test]
        public void A_weaker_flame_does_not_cool_a_hotter_fire()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.Flamethrower), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            var foe = s.Robots[1];
            foe.BurnTimer = 1f;
            foe.BurnDps = 500f;
            foe.BurnFromHazard = true;
            Simulation.Step(s, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
            Assert.That(foe.BurnDps, Is.EqualTo(500f));
            Assert.That(foe.BurnFromHazard, Is.True);
        }
    }

    [TestFixture]
    public class SimulationTests
    {
        static readonly InputCmd Hammer = new InputCmd(0, 0, InputButtons.Primary);

        [Test]
        public void Countdown_lasts_three_seconds_then_fight_starts()
        {
            var s = Simulation.CreateMatch(Arenas.ScrapYard, TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer),
                TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), 1);
            TestMatches.Run(s, 149, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Countdown));
            TestMatches.Run(s, 1, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(s.PhaseTimer, Is.EqualTo(SimConstants.MatchSeconds).Within(0.001f));
        }

        [Test]
        public void Robot_drives_toward_joystick_direction()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("striker_dart", WeaponType.Chainsaw), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            var start = s.Robots[0].Pos;
            TestMatches.Run(s, 50, new InputCmd(1f, 0f, InputButtons.None), InputCmd.Idle);
            var r = s.Robots[0];
            Assert.That(r.Pos.X - start.X, Is.GreaterThan(2f), "should travel right");
            Assert.That(Vec2.FromHeading(r.Heading).X, Is.GreaterThan(0.95f), "should face right");
        }

        [Test]
        public void Hammer_hits_in_reach_and_armour_reduces_damage()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            var target = s.Robots[1];
            float before = target.Health;
            TestMatches.Run(s, 30, Hammer, InputCmd.Idle); // 0.45 s wind-up fits in 30 ticks
            float expected = GameData.Weapon(WeaponType.SledgeHammer).Damage * 100f / (100f + target.Stats.Armour);
            Assert.That(before - target.Health, Is.EqualTo(expected).Within(0.5f));
            Assert.That(s.Robots[0].DamageDealt, Is.EqualTo(expected).Within(0.5f));
        }

        [Test]
        public void Timeout_breakdown_follows_the_published_weights()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            RobotSim a = s.Robots[0], b = s.Robots[1];
            var (_, evenDamage, evenPressure) = Scoring.Breakdown(a, b); // nothing happened yet: shared equally
            Assert.That(evenDamage, Is.EqualTo(0.175f).Within(0.0001f));
            Assert.That(evenPressure, Is.EqualTo(0.075f).Within(0.0001f));
            a.Health = a.MaxHealth * 0.5f;
            a.DamageDealt = 300f; b.DamageDealt = 100f;
            a.PressureTime = 5f; b.PressureTime = 15f;
            var (health, damage, pressure) = Scoring.Breakdown(a, b);
            Assert.That(health, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(damage, Is.EqualTo(0.2625f).Within(0.0001f));
            Assert.That(pressure, Is.EqualTo(0.0375f).Within(0.0001f));
            Assert.That(Scoring.TimeoutScore(a, b), Is.EqualTo(0.55f).Within(0.0001f));
        }

        [Test]
        public void Hammer_misses_out_of_reach()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 5f);
            float before = s.Robots[1].Health;
            TestMatches.Run(s, 30, Hammer, InputCmd.Idle);
            Assert.That(s.Robots[1].Health, Is.EqualTo(before));
        }

        [Test]
        public void Hammer_misses_when_target_is_behind()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 0.1f);
            s.Robots[0].Heading = FMath.Pi; // turned away
            float before = s.Robots[1].Health;
            TestMatches.Run(s, 30, Hammer, InputCmd.Idle);
            Assert.That(s.Robots[1].Health, Is.EqualTo(before));
        }

        [Test]
        public void Shocker_stuns_and_stunned_robot_cannot_drive()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.ElectricShocker), TestMatches.Loadout("striker_dart", WeaponType.Chainsaw));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, 10, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
            var target = s.Robots[1];
            Assert.That(target.StunTimer, Is.GreaterThan(0f));
            var pos = target.Pos;
            TestMatches.Run(s, 5, InputCmd.Idle, new InputCmd(1f, 0f, InputButtons.None));
            Assert.That(Math.Abs(target.Pos.X - pos.X), Is.LessThan(0.2f));
        }

        [Test]
        public void Flamethrower_uses_energy_and_stops_when_empty()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.Flamethrower), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            TestMatches.FaceOff(s, 1.5f);
            var me = s.Robots[0];
            for (int second = 0; second < 40; second++)
            {
                TestMatches.FaceOff(s, 0.8f); // the flame's push slowly moves a passive target out of reach
                TestMatches.Run(s, 50, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
            }
            // Cost above regen (18/s vs 15/s) drains the 100-point pool in about 33 s, then it sputters.
            Assert.That(me.Energy, Is.LessThan(5f));
            Assert.That(s.Robots[1].DamageTaken, Is.GreaterThan(350f));
        }

        [Test]
        public void Destroying_opponent_starts_final_blow_and_result_is_already_decided()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("striker_dart", WeaponType.Chainsaw, condition: 0.01f));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, 40, Hammer, InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Reason, Is.EqualTo(WinReason.Destroyed));

            // Tap exactly when the marker crosses the middle: elapsed = SweepPeriod / 4 + n * period / 2.
            float perfectAt = FinalBlowJudge.SweepPeriod * 0.25f + FinalBlowJudge.SweepPeriod * 0.5f;
            while (s.FinalBlowElapsed + SimConstants.Dt < perfectAt - 1e-4f) Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Simulation.Step(s, new InputCmd(0, 0, InputButtons.FinalBlowTap), InputCmd.Idle);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Ended));
            Assert.That(s.FinalBlow, Is.EqualTo(FinalBlowRating.Perfect).Or.EqualTo(FinalBlowRating.Excellent));
            Assert.That(s.Winner, Is.EqualTo(0), "finisher never changes the result");
        }

        [Test]
        public void Final_blow_times_out_as_missed()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("striker_dart", WeaponType.Chainsaw, condition: 0.01f));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, 40, Hammer, InputCmd.Idle);
            TestMatches.Run(s, 200, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.IsOver);
            Assert.That(s.FinalBlow, Is.EqualTo(FinalBlowRating.Missed));
            Assert.That(s.Winner, Is.EqualTo(0));
        }

        [Test]
        public void Loser_cannot_trigger_final_blow()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("striker_dart", WeaponType.Chainsaw, condition: 0.01f));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, 40, Hammer, InputCmd.Idle);
            TestMatches.Run(s, 60, InputCmd.Idle, new InputCmd(0, 0, InputButtons.FinalBlowTap));
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
        }

        [Test]
        public void Timeout_winner_is_decided_by_published_formula()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer));
            s.Robots[1].Health = s.Robots[1].MaxHealth * 0.5f;
            s.PhaseTimer = SimConstants.Dt * 0.5f;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.IsOver);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Timeout));
            Assert.That(s.Winner, Is.EqualTo(0));
        }

        [Test]
        public void Equal_timeout_is_a_draw()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer));
            s.PhaseTimer = SimConstants.Dt * 0.5f;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Draw));
            Assert.That(s.Winner, Is.EqualTo(-1));
        }

        [Test]
        public void Edge_spikes_hurt_only_while_active()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            var spikes = s.Arena.Hazards.First(h => h.Type == HazardType.EdgeSpikes);
            var r = s.Robots[0];
            // Stand in the edge band during the idle part of the cycle.
            Assert.That(spikes.PhaseAt(s.FightTime), Is.EqualTo(HazardPhase.Idle));
            r.Pos = new Vec2(s.Arena.HalfSize - r.Radius, 0f);
            float hp = r.Health;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(r.Health, Is.EqualTo(hp));

            // Advance until active, holding position against the wall.
            while (spikes.PhaseAt(s.FightTime) != HazardPhase.Active)
            {
                r.Pos = new Vec2(s.Arena.HalfSize - r.Radius, 0f);
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            }
            r.Pos = new Vec2(s.Arena.HalfSize - r.Radius, 0f);
            hp = r.Health;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(r.Health, Is.LessThan(hp));
            Assert.That(r.EnvironmentDamageTaken, Is.GreaterThan(0f));
        }

        [Test]
        public void Hazards_always_warn_for_at_least_one_second()
        {
            foreach (var arena in Arenas.All)
                foreach (var h in arena.Hazards)
                    Assert.That(h.WarningSeconds, Is.GreaterThanOrEqualTo(1f), $"{arena.Id}/{h.Id}");
        }

        [Test]
        public void Forfeit_gives_win_to_remaining_player()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            Simulation.Forfeit(s, 1);
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Reason, Is.EqualTo(WinReason.Forfeit));
        }

        [Test]
        public void Cloned_state_replays_identically()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SpinningBlade, WeaponType.ElectricShocker), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            var botA = new BotBrain(0, BotDifficulty.Hard, 7);
            var botB = new BotBrain(1, BotDifficulty.Hard, 9);
            TestMatches.Run(s, 300, InputCmd.Idle, InputCmd.Idle);

            var copy = s.Clone();
            var inputs = new List<(InputCmd, InputCmd)>();
            for (int i = 0; i < 600 && !s.IsOver; i++)
            {
                var a = botA.Think(s);
                var b = botB.Think(s);
                inputs.Add((a, b));
                Simulation.Step(s, a, b);
            }
            foreach (var (a, b) in inputs) Simulation.Step(copy, a, b);

            for (int i = 0; i < 2; i++)
            {
                Assert.That(copy.Robots[i].Pos, Is.EqualTo(s.Robots[i].Pos));
                Assert.That(copy.Robots[i].Health, Is.EqualTo(s.Robots[i].Health));
            }
            Assert.That(copy.Tick, Is.EqualTo(s.Tick));
        }

        [Test]
        public void Clone_does_not_share_mutable_state()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer));
            var c = s.Clone();
            c.Robots[0].Health = 1f;
            c.Robots[0].Primary.Cooldown = 9f;
            Assert.That(s.Robots[0].Health, Is.Not.EqualTo(1f));
            Assert.That(s.Robots[0].Primary.Cooldown, Is.Not.EqualTo(9f));
        }
    }

    [TestFixture]
    public class BotMatchTests
    {
        static IEnumerable<(string robot, WeaponType weapon)> AllLoadouts() =>
            from r in GameData.Robots
            from w in GameData.AddOnWeaponTypes.Concat(new[] { r.BaseWeapon })
            where w == r.BaseWeapon || r.CanMount(GameData.Weapon(w))
            select (r.Id, w);

        [Test]
        public void Bot_matches_always_finish_without_invalid_numbers()
        {
            var loadouts = AllLoadouts().ToList();
            int matches = 0;
            uint seed = 1;
            foreach (var a in loadouts)
            {
                foreach (var b in loadouts.Where((_, i) => i % 3 == 0))
                {
                    var s = Simulation.CreateMatch(Arenas.All[(int)(seed % 2)], TestMatches.Loadout(a.robot, a.weapon), TestMatches.Loadout(b.robot, b.weapon), seed);
                    var bot0 = new BotBrain(0, BotDifficulty.Normal, seed);
                    var bot1 = new BotBrain(1, BotDifficulty.Normal, seed + 1000);
                    int limit = (int)((SimConstants.CountdownSeconds + SimConstants.MatchSeconds + SimConstants.FinalBlowSeconds + 1f) * SimConstants.TickRate);
                    for (int t = 0; t < limit && !s.IsOver; t++)
                        Simulation.Step(s, bot0.Think(s), bot1.Think(s));

                    Assert.That(s.IsOver, $"{a} vs {b} did not finish");
                    foreach (var r in s.Robots)
                    {
                        Assert.That(float.IsNaN(r.Pos.X) || float.IsNaN(r.Pos.Y) || float.IsNaN(r.Health), Is.False);
                        Assert.That(Math.Abs(r.Pos.X), Is.LessThanOrEqualTo(s.Arena.HalfSize + 0.01f));
                        Assert.That(Math.Abs(r.Pos.Y), Is.LessThanOrEqualTo(s.Arena.HalfSize + 0.01f));
                    }
                    matches++;
                    seed++;
                }
            }
            TestContext.Progress.WriteLine($"Ran {matches} bot matches");
            Assert.That(matches, Is.GreaterThan(50));
        }

        [Test]
        public void Final_blow_bot_lands_a_rated_tap()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("striker_dart", WeaponType.Chainsaw, condition: 0.01f));
            TestMatches.FaceOff(s, 0.1f);
            TestMatches.Run(s, 40, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
            var bot = new BotBrain(0, BotDifficulty.Hard, 3);
            while (!s.IsOver) Simulation.Step(s, bot.Think(s), InputCmd.Idle);
            Assert.That(s.FinalBlow, Is.Not.EqualTo(FinalBlowRating.Missed));
        }
    }

    [TestFixture]
    public class FinalBlowJudgeTests
    {
        [TestCase(0.3f, FinalBlowRating.Perfect)]
        [TestCase(0.9f, FinalBlowRating.Perfect)]
        [TestCase(0.0f, FinalBlowRating.Missed)]
        [TestCase(0.6f, FinalBlowRating.Missed)]
        public void Rating_depends_only_on_timing(float elapsed, FinalBlowRating expected) =>
            Assert.That(FinalBlowJudge.Rate(elapsed), Is.EqualTo(expected));
    }
}
