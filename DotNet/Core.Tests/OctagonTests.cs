using System;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>
    /// The owner's Scrap Yard and Furnace Pit are octagons: four more walls cut the square's corners off, each as far from the
    /// centre as the others, and the edge spikes run along all eight. Robots stay inside them whichever way they are turned.
    /// </summary>
    [TestFixture]
    public class OctagonTests
    {
        static readonly Vec2[] Normals =
        {
            new Vec2(1f, 0f), new Vec2(-1f, 0f), new Vec2(0f, 1f), new Vec2(0f, -1f),
            new Vec2(ArenaDef.Diagonal, ArenaDef.Diagonal), new Vec2(-ArenaDef.Diagonal, ArenaDef.Diagonal),
            new Vec2(ArenaDef.Diagonal, -ArenaDef.Diagonal), new Vec2(-ArenaDef.Diagonal, -ArenaDef.Diagonal),
        };

        /// <summary>How far the robot's footprint reaches past the octagon's walls (0 or less: inside).</summary>
        static float Outside(ArenaDef arena, RobotSim r)
        {
            float worst = -9f;
            for (int i = 0; i < Hull.Count(r.Def); i++)
            for (int c = 0; c < 4; c++)
                foreach (var n in Normals)
                    worst = MathF.Max(worst, Vec2.Dot(Hull.Box(r, i).Corner(c), n) - arena.HalfSize);
            return worst;
        }

        [Test]
        public void The_owner_arenas_are_octagons_and_the_others_square()
        {
            Assert.That(Arenas.ScrapYard.Octagon && Arenas.FurnacePit.Octagon, Is.True);
            Assert.That(Arenas.Substation.Octagon || Arenas.Cage.Octagon, Is.False);
            Assert.That(IronClash.Core.Matchmaking.DailyChallenge.Storm(Arenas.ScrapYard).Octagon, Is.True, "the storm copy keeps the shape");
        }

        [Test]
        public void A_robot_pushed_into_a_corner_stays_inside_the_corner_wall()
        {
            foreach (var arena in new[] { Arenas.ScrapYard, Arenas.FurnacePit })
            {
                var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("jugg_bulwark")), RobotLoadout.For(GameData.Robot("striker_dart")), arena);
                var r = s.Robots[0];
                for (int k = 0; k < 16; k++)
                {
                    r.Pos = new Vec2(arena.HalfSize - 0.5f, arena.HalfSize - 0.5f) * (k % 2 == 0 ? 1f : -1f);
                    r.Heading = k * FMath.Pi / 8f;
                    r.Vel = r.Knock = Vec2.Zero;
                    Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
                    Assert.That(Outside(arena, r), Is.LessThanOrEqualTo(1e-3f), $"{arena.Id}, heading {k * 22.5f} degrees");
                }
            }
        }

        [Test]
        public void A_square_arena_keeps_its_corners()
        {
            var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("striker_dart")), RobotLoadout.For(GameData.Robot("jugg_anvil")), Arenas.Substation);
            var r = s.Robots[0];
            r.Pos = new Vec2(8.5f, 8.5f);
            r.Heading = 0f;
            r.Vel = r.Knock = Vec2.Zero;
            Simulation.Step(s, InputCmd.Idle, InputCmd.Idle);
            Assert.That(r.Pos.X, Is.EqualTo(8.5f).Within(0.01f));
            Assert.That(r.Pos.Y, Is.EqualTo(8.5f).Within(0.01f));
        }

        [Test]
        public void Edge_spikes_line_the_corner_walls_too()
        {
            var spikes = Arenas.ScrapYard.Hazards.First(h => h.Shape == HazardShape.EdgeBand);
            var corner = new Vec2(6.6f, 6.6f); // 9.3 m out along the diagonal: against a corner wall
            Assert.That(spikes.Contains(corner, 0.9f, Arenas.ScrapYard), Is.True);
            Assert.That(spikes.Contains(corner, 0.9f, Arenas.Substation), Is.False, "a square arena has no wall there");
            Assert.That(spikes.Contains(new Vec2(0f, 9.4f), 0.9f, Arenas.ScrapYard), Is.True, "the straight walls as before");
            Assert.That(spikes.Contains(new Vec2(4f, 4f), 0.9f, Arenas.ScrapYard), Is.False, "the open floor is safe");
        }

        [Test]
        public void Bot_fights_in_the_octagons_stay_inside()
        {
            var robots = GameData.Robots.ToArray();
            float worst = -9f;
            for (int m = 0; m < 8; m++)
            {
                var arena = m % 2 == 0 ? Arenas.ScrapYard : Arenas.FurnacePit;
                var s = Simulation.CreateMatch(arena, RobotLoadout.For(robots[m]), RobotLoadout.For(robots[(m * 5 + 3) % robots.Length]), (uint)(m + 7) * 2654435761u);
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)m * 7919u + 1);
                var bot1 = new BotBrain(1, BotDifficulty.Normal, (uint)m * 7919u + 2);
                for (int t = 0; t < SimConstants.TickRate * 45 && !s.IsOver; t++)
                {
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                    foreach (var r in s.Robots) worst = MathF.Max(worst, Outside(arena, r));
                }
            }
            // A knock can leave a sliver for one tick; nothing a player could see
            Assert.That(worst, Is.LessThan(0.03f));
        }
    }
}
