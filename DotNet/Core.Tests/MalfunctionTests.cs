using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Wear and malfunctions (Combat.Malfunctions): hits wear the area they land on, and worn areas misbehave.</summary>
    [TestFixture]
    public class MalfunctionTests
    {
        static RobotLoadout Worn(string robot, PartSlot slot, float wear)
        {
            var l = RobotLoadout.For(GameData.Robot(robot));
            l.Parts = new PartFit[PartDef.Count];
            for (int i = 0; i < PartDef.Count; i++) l.Parts[i] = new PartFit(PartCatalogue.Stock(l.Robot, (PartSlot)i), 0, i == (int)slot ? wear : 0f);
            return l;
        }

        static List<SimEvent> RunCollect(MatchState s, int ticks, InputCmd a, InputCmd b)
        {
            var events = new List<SimEvent>();
            for (int i = 0; i < ticks && !s.IsOver; i++) { Simulation.Step(s, a, b); events.AddRange(s.Events); }
            return events;
        }

        static int Count(List<SimEvent> events, Malfunction m) => events.Count(e => e.Type == SimEventType.Malfunction && (Malfunction)(int)e.Amount == m);

        [TestCase(0f, PartSlot.Weapon)]
        [TestCase(90f, PartSlot.Drive)]
        [TestCase(180f, PartSlot.Power)]
        public void Hits_wear_the_area_they_land_on_and_the_armour_a_little(float turnedDegrees, PartSlot area)
        {
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("jugg_anvil")), RobotLoadout.For(GameData.Robot("brawler_riveter")));
            TestMatches.FaceOff(s, 0.1f);
            var target = s.Robots[1];
            target.Heading = FMath.Pi + turnedDegrees * FMath.Deg2Rad;
            TestMatches.Place(s, 0.1f);
            TestMatches.Run(s, SimConstants.TickRate * 6, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
            Assert.That(target.Wear[(int)area], Is.GreaterThan(0.02f));
            for (int i = 0; i < 3; i++)
                if (i != (int)area) Assert.That(target.Wear[i], Is.Zero, ((PartSlot)i).ToString());
            Assert.That(target.Wear[(int)PartSlot.Armour], Is.EqualTo(target.Wear[(int)area] * SimConstants.ArmourWearShare).Within(1e-3f));
        }

        [Test]
        public void Passing_a_wear_level_is_announced_once()
        {
            var s = TestMatches.Fighting(Worn("brawler_riveter", PartSlot.Power, 0.39f), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var events = new List<SimEvent>();
            s.Robots[0].Wear[(int)PartSlot.Power] = 0.39f;
            for (int i = 0; i < 3; i++)
            {
                s.Robots[1].Pos = s.Robots[0].Pos - Vec2.FromHeading(s.Robots[0].Heading) * 2.4f; // behind it
                s.Robots[1].Heading = s.Robots[0].Heading;
                events.AddRange(RunCollect(s, SimConstants.TickRate * 2, InputCmd.Idle, new InputCmd(0f, 0f, InputButtons.Primary)));
            }
            Assert.That(Count(events, Malfunction.PowerDamaged), Is.EqualTo(1));
        }

        [Test]
        public void A_damaged_drive_is_slower_and_pulls_to_one_side()
        {
            Vec2 Drive(float wear)
            {
                var s = TestMatches.Fighting(Worn("striker_dart", PartSlot.Drive, wear), RobotLoadout.For(GameData.Robot("jugg_anvil")));
                s.Robots[0].Pos = new Vec2(0f, -8f);
                s.Robots[0].Heading = 0f;
                s.Robots[1].Pos = new Vec2(8f, 8f);
                var start = s.Robots[0].Pos;
                TestMatches.Run(s, SimConstants.TickRate * 2, new InputCmd(0f, 1f, InputButtons.None), InputCmd.Idle);
                return s.Robots[0].Pos - start;
            }
            var fine = Drive(0f);
            var bent = Drive(0.5f);
            Assert.That(bent.Y, Is.LessThan(fine.Y * 0.95f), "slower");
            Assert.That(System.MathF.Abs(bent.X), Is.GreaterThan(System.MathF.Abs(fine.X) + 0.02f), "it wanders off the line the stick holds");
        }

        [Test]
        public void A_failing_drive_locks_up_now_and_then()
        {
            var s = TestMatches.Fighting(Worn("striker_dart", PartSlot.Drive, 0.8f), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            var events = RunCollect(s, SimConstants.TickRate * 30, new InputCmd(0.6f, 0.8f, InputButtons.None), InputCmd.Idle);
            Assert.That(Count(events, Malfunction.Stall), Is.InRange(2, 20));
        }

        [Test]
        public void A_failing_power_pack_cuts_out_and_nothing_works_meanwhile()
        {
            var s = TestMatches.Fighting(Worn("brawler_bolt", PartSlot.Power, 0.8f), RobotLoadout.For(GameData.Robot("jugg_anvil")));
            int cuts = 0, swingsDuringCut = 0;
            for (int t = 0; t < SimConstants.TickRate * 40; t++)
            {
                bool cut = Malfunctions.PowerCut(s.Robots[0]);
                Simulation.Step(s, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
                foreach (var e in s.Events)
                {
                    if (e.Type == SimEventType.Malfunction && (Malfunction)(int)e.Amount == Malfunction.PowerCut) cuts++;
                    if (e.Type == SimEventType.WeaponSwing && e.Robot == 0 && cut && Malfunctions.PowerCut(s.Robots[0])) swingsDuringCut++;
                }
            }
            Assert.That(cuts, Is.InRange(3, 20));
            Assert.That(swingsDuringCut, Is.Zero);
        }

        [Test]
        public void A_failing_weapon_mechanism_jams_some_strikes_and_slows_the_rest()
        {
            var s = TestMatches.Fighting(Worn("jugg_anvil", PartSlot.Weapon, 0.8f), RobotLoadout.For(GameData.Robot("brawler_riveter")));
            TestMatches.FaceOff(s, 0.1f);
            var events = RunCollect(s, SimConstants.TickRate * 40, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
            int jams = Count(events, Malfunction.Jam), hits = events.Count(e => e.Type == SimEventType.WeaponHit && e.Robot == 0);
            int swings = events.Count(e => e.Type == SimEventType.WeaponSwing && e.Robot == 0);
            Assert.That(jams, Is.GreaterThan(0));
            Assert.That(swings - jams, Is.GreaterThan(jams), "most strikes still go off");
            Assert.That(hits, Is.GreaterThan(0));
            float cycle = GameData.BaseWeapon(GameData.Robot("jugg_anvil")).Cooldown;
            Assert.That(swings, Is.LessThan(40f / cycle * 0.85f), "slower cycle");
        }

        [Test]
        public void Worn_armour_lets_more_damage_through()
        {
            float Taken(float wear)
            {
                var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("jugg_anvil")), Worn("brawler_riveter", PartSlot.Armour, wear));
                TestMatches.FaceOff(s, 0.1f);
                TestMatches.Run(s, SimConstants.TickRate * 3, new InputCmd(0f, 0f, InputButtons.Primary), InputCmd.Idle);
                return s.Robots[1].DamageTaken;
            }
            Assert.That(Taken(0.8f), Is.GreaterThan(Taken(0f) * 1.1f));
        }

        [Test]
        public void Malfunctions_replay_exactly_from_a_copy_and_cross_the_network()
        {
            var a = Simulation.CreateMatch(Arenas.ScrapYard, Worn("brawler_bolt", PartSlot.Drive, 0.9f), Worn("jugg_anvil", PartSlot.Power, 0.9f), 9);
            var bot0 = new BotBrain(0, BotDifficulty.Hard, 3);
            var bot1 = new BotBrain(1, BotDifficulty.Hard, 4);
            for (int t = 0; t < SimConstants.TickRate * 20; t++) Simulation.Step(a, bot0.Think(a), bot1.Think(a));
            var b = a.Clone();
            var w = new ByteWriter();
            NetProtocol.WriteState(w, a);
            var c = Simulation.CreateMatch(Arenas.ScrapYard, Worn("brawler_bolt", PartSlot.Drive, 0f), Worn("jugg_anvil", PartSlot.Power, 0f), 9);
            NetProtocol.ReadState(new ByteReader(w.ToArray()), c);
            Assert.That(c.Robots[1].Wear, Is.EqualTo(a.Robots[1].Wear));
            Assert.That(c.Robots[0].DriveSide, Is.EqualTo(a.Robots[0].DriveSide));
            var input = new InputCmd(0.3f, 1f, InputButtons.Primary | InputButtons.Boost);
            for (int t = 0; t < SimConstants.TickRate * 10; t++)
            {
                Simulation.Step(a, input, input);
                Simulation.Step(b, input, input);
                Simulation.Step(c, input, input);
            }
            Assert.That(b.Robots[0].Pos.X, Is.EqualTo(a.Robots[0].Pos.X));
            Assert.That(b.Robots[1].Energy, Is.EqualTo(a.Robots[1].Energy));
            Assert.That(c.Robots[0].Pos.X, Is.EqualTo(a.Robots[0].Pos.X).Within(1e-4f));
            Assert.That(c.Robots[1].Health, Is.EqualTo(a.Robots[1].Health).Within(1e-3f));
        }

        [Test]
        public void Better_parts_change_the_robot_and_stock_parts_change_nothing()
        {
            var plain = Simulation.CreateMatch(Arenas.ScrapYard, RobotLoadout.For(GameData.Robot("brawler_bolt")), RobotLoadout.For(GameData.Robot("jugg_anvil")), 1).Robots[0];
            var stock = Simulation.CreateMatch(Arenas.ScrapYard, Worn("brawler_bolt", PartSlot.Drive, 0f), RobotLoadout.For(GameData.Robot("jugg_anvil")), 1).Robots[0];
            Assert.That(stock.Stats.Speed, Is.EqualTo(plain.Stats.Speed));
            Assert.That(stock.Stats.Armour, Is.EqualTo(plain.Stats.Armour));
            var l = Worn("brawler_bolt", PartSlot.Drive, 0f);
            l.Parts[(int)PartSlot.Drive] = new PartFit(PartCatalogue.ById("heavy_hubs_t3"), 0, 0f);
            l.Parts[(int)PartSlot.Armour] = new PartFit(PartCatalogue.ById("heavy_plating_t2"), 2, 0f);
            var better = Simulation.CreateMatch(Arenas.ScrapYard, l, RobotLoadout.For(GameData.Robot("jugg_anvil")), 1).Robots[0];
            Assert.That(better.Stats.Speed, Is.GreaterThan(plain.Stats.Speed));
            Assert.That(better.Stats.Armour, Is.GreaterThan(plain.Stats.Armour));
            Assert.That(better.WearRate[(int)PartSlot.Drive], Is.LessThan(1f), "better parts wear slower");
        }
    }
}
