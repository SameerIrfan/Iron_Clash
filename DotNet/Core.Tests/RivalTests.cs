using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class RivalTests
    {
        [Test]
        public void Every_robot_has_three_rivals_and_every_style_three_drivers()
        {
            Assert.That(Rivals.All.Select(r => r.Id).Distinct().Count(), Is.EqualTo(Rivals.All.Count));
            foreach (var robot in GameData.Robots)
                Assert.That(Rivals.All.Count(r => r.Robots.Contains(robot.Id)), Is.EqualTo(3), robot.Id);
            foreach (BotStyle style in Enum.GetValues(typeof(BotStyle)))
                Assert.That(Rivals.All.Count(r => r.Style == style), Is.EqualTo(3), style.ToString());
            foreach (var r in Rivals.All)
            {
                Assert.That(r.Robots.All(id => GameData.Robots.Any(d => d.Id == id)), r.Id);
                // The paint job is one the paint shop could make, so it travels and shows like a player's
                var clean = Cosmetics.Clean(r.Paint);
                Assert.That(clean.SecondaryColor, Is.EqualTo(r.Paint.SecondaryColor), r.Id);
                Assert.That(clean.AccentColor, Is.EqualTo(r.Paint.AccentColor), r.Id);
                Assert.That(clean.PatternId, Is.EqualTo(r.Paint.PatternId), r.Id);
                Assert.That(clean.FinishId, Is.EqualTo(r.Paint.FinishId), r.Id);
                Assert.That(clean.NumberPlate, Is.EqualTo(r.Paint.NumberPlate), r.Id);
                Assert.That(clean.DecalIds, Is.EqualTo(r.Paint.DecalIds), r.Id);
                Assert.That(clean.PoseId, Is.EqualTo(r.Paint.PoseId), r.Id);
            }
        }

        [Test]
        public void A_rival_drives_the_robot_and_is_not_one_just_met()
        {
            var recent = new List<string>();
            for (int i = 0; i < 50; i++)
            {
                var r = Rivals.For("jugg_anvil", recent, n => i % n);
                Assert.That(r.Robots, Does.Contain("jugg_anvil"));
                if (recent.Count > 0) Assert.That(r.Id, Is.Not.EqualTo(recent[0]));
                Rivals.Met(recent, r.Id);
                Assert.That(recent.Count, Is.LessThanOrEqualTo(Rivals.RecentKept));
            }
            // All three of its drivers met lately: one of them still comes
            Assert.That(Rivals.For("jugg_anvil", new[] { "ironjaw", "brick", "dozer" }, n => 0).Robots, Does.Contain("jugg_anvil"));
        }

        [Test]
        public void Only_the_first_win_over_a_rival_pays_the_bounty()
        {
            var records = new List<RivalRecord>();
            Assert.That(Rivals.Count(records, "volta", false, false), Is.EqualTo(0));
            Assert.That(Rivals.Count(records, "volta", true, true), Is.EqualTo(0)); // a draw is not a win
            Assert.That(Rivals.Count(records, "volta", true, false), Is.EqualTo(Rivals.Bounty));
            Assert.That(Rivals.Count(records, "volta", true, false), Is.EqualTo(0));
            Assert.That(Rivals.Count(records, "nobody", true, false), Is.EqualTo(0));
            var v = Rivals.RecordOf(records, "volta");
            Assert.That((v.Wins, v.Losses, v.Draws, v.Met), Is.EqualTo((2, 1, 1, 4)));
            Assert.That(records.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_rematch_brings_one_of_the_rivals_robots()
        {
            var me = GameData.Robot("brawler_bolt");
            int power = PowerRating.Of(new RobotInstance { DefId = me.Id });
            var prefer = Rivals.Get("hal").Robots;
            for (int i = 0; i < 20; i++)
            {
                var bot = BotOpponent.Build(me, 1, power, n => i % n, prefer);
                Assert.That(prefer, Does.Contain(bot.Robot.DefId)); // Bolt itself is left out: never the player's own robot
            }
        }

        struct StyleRun
        {
            public int Wins, Matches;
            public float Pressing, Time, Flank, Dealt, Boosts, Still;
            public float StillShare => Still / Time;
            public float BoostsPerMinute => Boosts / Time * 60f;
            public float WinShare => Wins / (float)Matches;
            public float PressShare => Pressing / Time;
            public float FlankShare => Flank / Math.Max(1f, Dealt);
        }

        /// <summary>Hard bots: robot 0 fights with <paramref name="style"/>, robot 1 plainly; every pairing of robots is played
        /// both ways round. Counts robot 0's wins, its time driving at the opponent and its side and rear damage.</summary>
        static StyleRun Run(BotStyle style, int matches = 288)
        {
            var robots = new[] { "brawler_bolt", "jugg_anvil", "brawler_riveter", "ripper_roborage", "striker_dart", "vanguard_ironcrusher" };
            var run = new StyleRun { Matches = matches };
            for (int m = 0; m < matches; m++)
            {
                int pair = m / 2;
                string robot = robots[pair % robots.Length], other = robots[(pair / robots.Length + 1 + pair) % robots.Length];
                if (m % 2 == 1) (robot, other) = (other, robot);
                var s = Simulation.CreateMatch(m % 2 == 0 ? Arenas.ScrapYard : Arenas.FurnacePit,
                    RobotLoadout.For(GameData.Robot(robot)), RobotLoadout.For(GameData.Robot(other)), (uint)(500 + m));
                var styled = new BotBrain(0, BotDifficulty.Hard, (uint)(31 + m)) { Style = style };
                var plain = new BotBrain(1, BotDifficulty.Hard, (uint)(77 + m));
                for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++)
                {
                    Simulation.Step(s, styled.Think(s), plain.Think(s));
                    if (s.Phase != MatchPhase.Fighting) continue;
                    var a = s.Robots[0];
                    var b = s.Robots[1];
                    var d = b.Pos - a.Pos;
                    run.Time += SimConstants.Dt;
                    if (Numerics.Vec2.Dot(a.Vel, d.Normalized) > 0.4f * a.Stats.Speed) run.Pressing += SimConstants.Dt;
                    if (a.Vel.Length < 0.25f * a.Stats.Speed) run.Still += SimConstants.Dt;
                    foreach (var e in s.Events)
                    {
                        if (e.Robot == 0 && e.Type == SimEventType.Boost) run.Boosts++;
                        if (e.Robot != 0 || (e.Type != SimEventType.WeaponHit && e.Type != SimEventType.ContinuousHit)) continue;
                        run.Dealt += e.Amount;
                        if (e.Zone != HitZone.Front) run.Flank += e.Amount;
                    }
                }
                if (s.Winner == 0) run.Wins++;
            }
            return run;
        }

        [Test]
        public void Each_style_fights_its_own_way_and_stays_fair()
        {
            // 288 fights each, the four side by side: over 96 the share of side and rear hits still swung by a tenth
            var runs = new[] { BotStyle.Balanced, BotStyle.Rusher, BotStyle.Flanker, BotStyle.Turtle }.AsParallel().AsOrdered().Select(x => Run(x)).ToArray();
            StyleRun plain = runs[0], rusher = runs[1], flanker = runs[2], turtle = runs[3];
            foreach (var (name, r) in new[] { ("balanced", plain), ("rusher", rusher), ("flanker", flanker), ("turtle", turtle) })
                TestContext.WriteLine($"{name}: wins {r.Wins}/{r.Matches}, pressing {r.PressShare:P1}, still {r.StillShare:P1}, boosts {r.BoostsPerMinute:0.0}/min, side and rear damage {r.FlankShare:P1} ({r.Flank:0}/{r.Dealt:0})");

            Assert.That(rusher.PressShare, Is.GreaterThan(plain.PressShare * 1.04f), "a rusher keeps driving at the opponent");
            Assert.That(rusher.BoostsPerMinute, Is.GreaterThan(plain.BoostsPerMinute * 1.2f), "and boosts in more");
            Assert.That(turtle.PressShare, Is.LessThan(plain.PressShare * 0.96f), "a turtle waits for it to come");
            Assert.That(turtle.StillShare, Is.GreaterThan(plain.StillShare * 1.1f), "standing its ground");
            Assert.That(flanker.FlankShare, Is.GreaterThan(plain.FlankShare * 1.05f), "a flanker hits sides and rears more");
            // None is a walkover or hopeless against the plain bot
            foreach (var r in new[] { rusher, flanker, turtle })
                Assert.That(r.WinShare, Is.InRange(0.3f, 0.7f));
        }
    }
}
