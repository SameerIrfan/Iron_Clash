using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class CageTests
    {
        static HazardDef H(string id) => Arenas.Cage.Hazards.First(h => h.Id == id);

        static MatchState Fighting(float fightTime)
        {
            var s = TestMatches.Fighting(TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer), TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer), Arenas.Cage);
            s.FightTime = fightTime;
            return s;
        }

        [Test]
        public void The_pit_opens_after_a_warning_and_stays_open_and_the_hammers_take_turns()
        {
            var pit = H("pit");
            Assert.That(pit.PhaseAt(0f), Is.EqualTo(HazardPhase.Idle));
            Assert.That(pit.PhaseAt(Arenas.PitOpensAt - Arenas.PitWarning - 0.1f), Is.EqualTo(HazardPhase.Idle));
            Assert.That(pit.PhaseAt(Arenas.PitOpensAt - 0.5f), Is.EqualTo(HazardPhase.Warning));
            Assert.That(Arenas.PitWarning, Is.GreaterThanOrEqualTo(1f), "a hazard always warns for at least a second");
            foreach (float t in new[] { Arenas.PitOpensAt + 0.01f, 100f, 179f, 600f })
                Assert.That(pit.PhaseAt(t), Is.EqualTo(HazardPhase.Active), $"open at {t}");

            for (float t = 0f; t < 120f; t += 0.05f)
                Assert.That(H("hammer_west").PhaseAt(t) == HazardPhase.Active && H("hammer_east").PhaseAt(t) == HazardPhase.Active, Is.False, $"never both at t={t}");
            Assert.That(H("hammer_west").WarningSeconds, Is.GreaterThanOrEqualTo(1f));

            Assert.That(Arenas.ById("cage"), Is.SameAs(Arenas.Cage));
            Assert.That(Arenas.All.ToList().IndexOf(Arenas.Cage), Is.EqualTo(3), "added at the end: arenas cross the wire by index");
            // the robots start clear of the hammers' plates and the pit
            var s = Simulation.CreateMatch(Arenas.Cage, RobotLoadout.For(GameData.Robots[0]), RobotLoadout.For(GameData.Robots[7]), 1);
            foreach (var r in s.Robots)
                foreach (var h in Arenas.Cage.Hazards)
                    Assert.That(h.Contains(r.Pos, r.Radius + 1f, 10f), Is.False, $"{r.Slot} starts on {h.Id}");
        }

        [Test]
        public void A_robot_over_the_open_pit_falls_in_and_the_other_wins_at_once()
        {
            // Closed: the middle is just floor
            var s = Fighting(10f);
            s.Robots[0].Pos = Vec2.Zero;
            TestMatches.Run(s, SimConstants.TickRate, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.IsOver, Is.False);
            Assert.That(s.Robots[0].Fell, Is.False);

            // Open: in it goes
            s = Fighting(Arenas.PitOpensAt + 5f);
            float foeHealth = s.Robots[1].Health;
            s.Robots[0].Pos = new Vec2(0.5f, -0.4f);
            bool eliminated = false, exploded = false, finalBlow = false;
            for (int i = 0; i < 3 && !s.IsOver; i++)
            {
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                eliminated |= s.Events.Any(e => e.Type == SimEventType.Eliminated && e.Robot == 0 && e.Other == 1);
                exploded |= s.Events.Any(e => e.Type == SimEventType.Disabled);
                finalBlow |= s.Events.Any(e => e.Type == SimEventType.FinalBlowStart);
            }
            Assert.That(s.IsOver, "the fight ends at once");
            Assert.That(s.Winner, Is.EqualTo(1));
            Assert.That(s.Loser, Is.EqualTo(0));
            Assert.That(s.Reason, Is.EqualTo(WinReason.Destroyed));
            Assert.That(s.Robots[0].Fell && s.Robots[0].Health <= 0f, "fell");
            Assert.That(eliminated, "the fall is announced");
            Assert.That(exploded, Is.False, "it falls, it does not blow up");
            Assert.That(finalBlow, Is.False, "nothing left on the floor to finish");
            Assert.That(s.Robots[1].Health, Is.EqualTo(foeHealth));

            // At the rim (middle still on the floor) it does not fall
            s = Fighting(Arenas.PitOpensAt + 5f);
            s.Robots[0].Pos = new Vec2(0f, -(Arenas.PitHalf + 0.1f));
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.Robots[0].Fell, Is.False);
            Assert.That(Arenas.OverOpenPit(Arenas.Cage, s.FightTime, new Vec2(0.3f, 0f)), Is.True);
            Assert.That(Arenas.OverOpenPit(Arenas.Cage, s.FightTime, new Vec2(2f, -2f)), Is.True, "the hole is square: its corners are open too");
            Assert.That(Arenas.OverOpenPit(Arenas.Cage, 10f, new Vec2(0.3f, 0f)), Is.False);
            Assert.That(Arenas.OverOpenPit(Arenas.Substation, 100f, new Vec2(0.3f, 0f)), Is.False);
        }

        [Test]
        public void Duels_start_on_the_painted_pads_and_training_on_the_dummys_posts()
        {
            var a = TestMatches.Loadout("brawler_bolt", WeaponType.SledgeHammer);
            foreach (var arena in Arenas.All)
            {
                var s = Simulation.CreateMatch(arena, a, a, 1);
                var (me, foe) = (s.Robots[0], s.Robots[1]);
                Assert.That(Vec2.Distance(me.Pos, arena.Pad ?? arena.Post), Is.LessThan(0.01f), arena.Name);
                Assert.That(Vec2.Distance(foe.Pos, -me.Pos), Is.LessThan(0.01f), arena.Name);
                foreach (var r in s.Robots)
                {
                    Assert.That(Vec2.Dot(Vec2.FromHeading(r.Heading), (-r.Pos).Normalized), Is.GreaterThan(0.999f), "it faces the other: " + arena.Name);
                    Assert.That(Vec2.Distance(r.Home, r.Pos), Is.LessThan(0.01f));
                    Assert.That(arena.EdgeDistance(r.Pos) + r.Radius, Is.LessThan(arena.HalfSize), "clear of the wall: " + arena.Name);
                    foreach (var h in arena.Hazards)
                        if (h.Shape != HazardShape.EdgeBand) Assert.That(h.Contains(r.Pos, r.Radius, arena), Is.False, arena.Name + ": " + h.Id);
                }
                var storm = IronClash.Core.Matchmaking.DailyChallenge.Storm(arena);
                Assert.That(Vec2.Distance(storm.StartOf(0), arena.StartOf(0)), Is.LessThan(0.01f), "a hazard storm keeps the pads");
                var t = Simulation.CreateTraining(arena, a, a, 1);
                Assert.That(t.Training);
                Assert.That(Vec2.Distance(t.Robots[1].Home, new Vec2(0f, 6f)), Is.LessThan(0.01f), "the dodge courses are laid out round the dummy here");
            }
            Assert.That(Arenas.ScrapYard.StartOf(0).X, Is.LessThan(0f), "the player's red pad is on the left");
        }

        [Test]
        public void In_training_a_robot_that_falls_in_is_lifted_back()
        {
            var s = Fighting(Arenas.PitOpensAt + 5f);
            s.Training = true;
            var me = s.Robots[0];
            me.Pos = Vec2.Zero;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(s.IsOver, Is.False);
            Assert.That(me.Fell, Is.False);
            Assert.That(Vec2.Distance(me.Pos, me.Home), Is.LessThan(0.5f));
        }

        [Test]
        public void A_hammer_hurts_throws_and_dazes_once_a_slam()
        {
            var hammer = H("hammer_west");
            var s = Fighting(hammer.IdleSeconds + hammer.WarningSeconds - 0.05f - hammer.OffsetSeconds);
            var me = s.Robots[0];
            s.Robots[1].Pos = new Vec2(6f, 6f);
            var spot = hammer.Center + new Vec2(0.4f, 0.3f);
            me.Pos = spot;
            float hp = me.Health;
            int dazes = 0;
            bool was = false;
            for (int i = 0; i < (int)(hammer.ActiveSeconds * SimConstants.TickRate) + 2; i++)
            {
                me.Pos = spot;
                me.Knock = Vec2.Zero;
                Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                bool stunned = me.StunTimer > 0f;
                if (stunned && !was) dazes++;
                was = stunned;
            }
            float dealt = hp - me.Health;
            Assert.That(dealt, Is.GreaterThan(0f), "it hurts");
            Assert.That(dealt, Is.LessThan(me.MaxHealth * 0.2f), "but one slam is never most of a robot");
            Assert.That(dazes, Is.EqualTo(1), "one daze a slam");

            s = Fighting(hammer.IdleSeconds + hammer.WarningSeconds + hammer.Period * 2f - hammer.OffsetSeconds);
            me = s.Robots[0];
            s.Robots[1].Pos = new Vec2(6f, 6f);
            me.Pos = spot;
            TestMatches.Run(s, (int)(hammer.ActiveSeconds * SimConstants.TickRate), InputCmd.Idle, InputCmd.Idle);
            Assert.That(Vec2.Distance(me.Pos, hammer.Center), Is.GreaterThan(Vec2.Distance(spot, hammer.Center)), "thrown off the plate");
        }

        [Test]
        public void A_bot_goes_round_the_open_pit_not_into_it()
        {
            foreach (var level in new[] { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard })
            {
                var s = Fighting(Arenas.PitOpensAt + 1f);
                var bot = new BotBrain(0, level, 3);
                var me = s.Robots[0];
                // the foe straight across the pit
                me.Pos = new Vec2(0f, -5f);
                me.Heading = 0f;
                s.Robots[1].Pos = new Vec2(0f, 5f);
                for (int i = 0; i < SimConstants.TickRate * 8 && !s.IsOver; i++) Simulation.Step(s, bot.Think(s), InputCmd.Idle);
                Assert.That(me.Fell, Is.False, $"{level} bot fell in");
            }
        }

        [Test]
        public void Bot_fights_in_the_Cage_end_and_replay_exactly()
        {
            int pitted = 0, long_ = 0;
            float hazards = 0f, all = 0f;
            for (uint m = 0; m < 8; m++)
            {
                MatchState Play()
                {
                    var a = RobotLoadout.For(GameData.Robots[(int)m % GameData.Robots.Count]);
                    var b = RobotLoadout.For(GameData.Robots[(int)(m + 3) % GameData.Robots.Count]);
                    var s = Simulation.CreateMatch(Arenas.Cage, a, b, 700 + m);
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
                if (first.Robots.Any(r => r.Fell)) pitted++;
                if (first.FightTime > Arenas.PitOpensAt) long_++;
                hazards += first.Robots.Sum(r => r.Tally.Hazards);
                all += first.Robots.Sum(r => r.DamageTaken);
            }
            Assert.That(hazards, Is.GreaterThan(0f), "the hammers play a part");
            Assert.That(hazards / all, Is.LessThan(0.35f), "but the robots decide the fight");
            TestContext.Out.WriteLine($"Cage: hammers did {hazards / all:P0} of the damage; {pitted} of {long_} fights past {Arenas.PitOpensAt}s ended in the pit");
        }
    }
}
