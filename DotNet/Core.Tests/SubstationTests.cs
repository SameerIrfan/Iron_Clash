using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class SubstationTests
    {
        static HazardDef H(string id) => Arenas.Substation.Hazards.First(h => h.Id == id);

        [Test]
        public void The_grids_power_up_in_diagonal_pairs_and_the_coil_warns_longer()
        {
            for (float t = 0f; t < 120f; t += 0.05f)
            {
                Assert.That(H("grid_ne").PhaseAt(t), Is.EqualTo(H("grid_sw").PhaseAt(t)), $"t={t}");
                Assert.That(H("grid_nw").PhaseAt(t), Is.EqualTo(H("grid_se").PhaseAt(t)), $"t={t}");
                // never all four at once: there is always a corner to fight in
                Assert.That(H("grid_ne").PhaseAt(t) == HazardPhase.Active && H("grid_nw").PhaseAt(t) == HazardPhase.Active, Is.False, $"t={t}");
            }
            Assert.That(H("coil").WarningSeconds, Is.GreaterThanOrEqualTo(1.5f));
            Assert.That(Arenas.ById("substation"), Is.SameAs(Arenas.Substation));
            Assert.That(Arenas.All.ToList().IndexOf(Arenas.Substation), Is.EqualTo(2), "added at the end: arenas cross the wire by index");
            // the robots start clear of every grid and the coil
            var s = Simulation.CreateMatch(Arenas.Substation, RobotLoadout.For(GameData.Robots[0]), RobotLoadout.For(GameData.Robots[7]), 1);
            foreach (var r in s.Robots)
                foreach (var h in Arenas.Substation.Hazards.Where(h => h.Shape != HazardShape.EdgeBand))
                    Assert.That(h.Contains(r.Pos, r.Radius, 10f), Is.False, $"{r.Slot} starts on {h.Id}");
        }

        [Test]
        public void A_live_grid_hurts_throws_and_jolts_once_a_discharge()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), Arenas.Substation);
            var grid = H("grid_ne");
            var me = s.Robots[0];
            s.Robots[1].Pos = new Vec2(-6f, -1f);
            // just before the north-east grid goes live
            s.FightTime = grid.IdleSeconds + grid.WarningSeconds - 0.05f;
            var spot = grid.Center + new Vec2(0.6f, 0.3f);
            me.Pos = spot;
            float hp = me.Health;
            int jolts = 0;
            bool wasStunned = false;
            int ticks = (int)(grid.ActiveSeconds * SimConstants.TickRate);
            for (int i = 0; i < ticks; i++)
            {
                me.Pos = spot; // held on the grid for the whole discharge
                me.Knock = Vec2.Zero;
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                bool stunned = me.StunTimer > 0f;
                if (stunned && !wasStunned) jolts++;
                wasStunned = stunned;
            }
            Assert.That(me.Health, Is.LessThan(hp), "it hurts");
            Assert.That(jolts, Is.EqualTo(1), "one jolt a discharge, never a stun-lock");

            // and a robot let go is thrown off it
            s.FightTime = grid.IdleSeconds + grid.WarningSeconds + grid.Period * 3f;
            me.Pos = spot;
            me.StunImmunity = 0f;
            TestMatches.Run(s, SimConstants.TickRate / 2, InputCmd.Idle, InputCmd.Idle);
            Assert.That(Vec2.Distance(me.Pos, grid.Center), Is.GreaterThan(Vec2.Distance(spot, grid.Center)), "thrown away from the grid");
        }

        [Test]
        public void Bots_get_off_the_coil_when_it_warns()
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), Arenas.Substation);
            var coil = H("coil");
            var bot = new BotBrain(0, BotDifficulty.Hard, 5);
            var me = s.Robots[0];
            s.Robots[1].Pos = new Vec2(0f, 7f);
            me.Pos = new Vec2(0.4f, -0.2f);
            // the coil starts warning
            s.FightTime = coil.Period - coil.OffsetSeconds + coil.IdleSeconds;
            Assert.That(coil.PhaseAt(s.FightTime), Is.EqualTo(HazardPhase.Warning));
            for (int i = 0; i < (int)(coil.WarningSeconds * SimConstants.TickRate) - 1; i++) Simulation.Step(s, bot.Think(s), InputCmd.Idle);
            Assert.That(coil.Contains(me.Pos, me.Radius, 10f), Is.False, "clear of the coil before it fires");
        }

        [Test]
        public void Bot_fights_in_the_Substation_end_and_replay_exactly()
        {
            float hazards = 0f, all = 0f;
            for (uint m = 0; m < 6; m++)
            {
                MatchState Play()
                {
                    var a = RobotLoadout.For(GameData.Robots[(int)m % GameData.Robots.Count]);
                    var b = RobotLoadout.For(GameData.Robots[(int)(m + 3) % GameData.Robots.Count]);
                    var s = Simulation.CreateMatch(Arenas.Substation, a, b, 500 + m);
                    var b0 = new BotBrain(0, m % 2 == 0 ? BotDifficulty.Hard : BotDifficulty.Easy, 10 + m);
                    var b1 = new BotBrain(1, BotDifficulty.Normal, 90 + m);
                    for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++) Simulation.Step(s, b0.Think(s), b1.Think(s));
                    return s;
                }
                var first = Play();
                var again = Play();
                Assert.That(first.IsOver, $"fight {m} ends");
                Assert.That(again.Winner, Is.EqualTo(first.Winner));
                Assert.That(again.FightTime, Is.EqualTo(first.FightTime));
                hazards += first.Robots.Sum(r => r.Tally.Hazards);
                all += first.Robots.Sum(r => r.DamageTaken);
            }
            Assert.That(hazards, Is.GreaterThan(0f), "the floor plays a part");
            Assert.That(hazards / all, Is.LessThan(0.35f), "but the robots decide the fight");
            TestContext.Out.WriteLine($"Substation: hazards did {hazards / all:P0} of the damage");
        }
    }
}
