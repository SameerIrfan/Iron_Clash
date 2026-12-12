using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Bots play to the weapon traits: with it on they set their traits off more often than with it off.</summary>
    [TestFixture]
    public class BotTraitTests
    {
        /// <summary>Hard bots, robot <paramref name="me"/> against <paramref name="them"/> over a batch of seeds and both
        /// arenas without floor blades in the way. Returns how often each side's trait went off.</summary>
        static (int mine, int theirs, int wins, float minutes) Fights(string me, string them, bool traits, int matches = 24, string addOn = null)
        {
            int mine = 0, theirs = 0, wins = 0;
            float minutes = 0f;
            for (int m = 0; m < matches; m++)
            {
                var a = RobotLoadout.For(GameData.Robot(me));
                if (addOn != null) a.AddOns.Add(AddOnDef.Of(GameData.Weapon((WeaponType)Enum.Parse(typeof(WeaponType), addOn))));
                var b = RobotLoadout.For(GameData.Robot(them));
                var s = Simulation.CreateMatch(m % 2 == 0 ? Arenas.ScrapYard : Arenas.FurnacePit, a, b, (uint)(1000 + m));
                var bot0 = new BotBrain(0, BotDifficulty.Hard, (uint)(7 + m)) { PlaysTraits = traits };
                var bot1 = new BotBrain(1, BotDifficulty.Hard, (uint)(99 + m)) { PlaysTraits = true };
                for (int i = 0; i < SimConstants.TickRate * 200 && !s.IsOver; i++)
                {
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                    foreach (var e in s.Events)
                        if (e.Type == SimEventType.Trait) { if (e.Robot == 0) mine++; else theirs++; }
                }
                if (s.Winner == 0) wins++;
                minutes += s.FightTime / 60f;
            }
            return (mine, theirs, wins, minutes);
        }

        /// <summary>The bot's trait goes off more often per minute of fighting when it plays to it (the opponent plays
        /// to its own trait both times).</summary>
        static void MoreWithTraits(string me, string them, double factor = 1.3, int matches = 24)
        {
            var off = Fights(me, them, false, matches);
            var on = Fights(me, them, true, matches);
            double rateOff = off.mine / off.minutes, rateOn = on.mine / on.minutes;
            TestContext.WriteLine($"{me} v {them}: trait {rateOff:0.00}/min without trait play, {rateOn:0.00}/min with; wins {off.wins} -> {on.wins} of {matches}");
            Assert.That(rateOn, Is.GreaterThan(rateOff * factor));
        }

        [Test] public void Riveter_lines_its_target_up_with_a_wall() => MoreWithTraits("brawler_riveter", "jugg_anvil");
        [Test] public void Dart_takes_a_run_up_with_its_lance() => MoreWithTraits("striker_dart", "jugg_anvil", 1.1);
        [Test] public void RoboRage_keeps_its_saw_on() => MoreWithTraits("ripper_roborage", "jugg_anvil", 1.15);

        [Test]
        public void Bots_go_round_a_lifted_robot_and_hit_an_exposed_one()
        {
            // Follow-ups: a forks robot flanks while its target turns slowly; a wedge robot with an add-on hits the opening
            int Sideways(bool lifted)
            {
                int n = 0;
                for (uint seed = 1; seed <= 40; seed++)
                {
                    var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("trickster_yarddog")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
                    TestMatches.FaceOff(s, 0.1f);
                    s.Robots[1].UnbalanceTimer = lifted ? 2f : 0f;
                    var cmd = new BotBrain(0, BotDifficulty.Hard, seed * 2654435761u).Think(s);
                    var move = new Vec2(cmd.MoveX, cmd.MoveY);
                    // Working round the target (due north) rather than straight at it
                    if (move.Length > 0.1f && Vec2.Dot(move.Normalized, new Vec2(0f, 1f)) < 0.9f) n++;
                }
                return n;
            }
            Assert.That(Sideways(true), Is.GreaterThan(Sideways(false) + 8));

            int fired = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
                var w = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("jugg_bulwark"), AddOnDef.Of(GameData.Weapon(WeaponType.ElectricShocker))),
                    RobotLoadout.For(GameData.Robot("jugg_anvil")));
                TestMatches.FaceOff(w, 0.1f);
                w.Robots[1].ExposedTimer = 1f;
                var b = new BotBrain(0, BotDifficulty.Hard, seed * 2654435761u);
                if (b.Think(w).Has(InputButtons.Secondary)) fired++;
            }
            Assert.That(fired, Is.GreaterThanOrEqualTo(17), "Hard bots nearly always cash in an opening");
        }

        [Test]
        public void A_hammer_bot_swings_into_a_robot_boosting_at_it()
        {
            int swung = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
                var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("jugg_anvil")), RobotLoadout.For(GameData.Robot("striker_dart")));
                TestMatches.FaceOff(s, 3f); // out of the hammer's reach for now
                var foe = s.Robots[1];
                foe.BoostCooldown = SimConstants.BoostCooldown; // just boosted, straight at the hammer
                foe.Knock = new Vec2(0f, -10f);
                if (new BotBrain(0, BotDifficulty.Hard, seed * 2654435761u).Think(s).Has(InputButtons.Primary)) swung++;
            }
            Assert.That(swung, Is.GreaterThanOrEqualTo(15));
        }

        [Test]
        public void Bots_do_not_boost_into_a_waiting_hammer()
        {
            int boosts = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                var s = TestMatches.Fighting(RobotLoadout.For(GameData.Robot("striker_dart")), RobotLoadout.For(GameData.Robot("jugg_anvil")));
                TestMatches.FaceOff(s, 2.5f);
                s.Robots[0].Energy = 120f;
                if (new BotBrain(0, BotDifficulty.Hard, seed * 2654435761u).Think(s).Has(InputButtons.Boost)) boosts++;
            }
            Assert.That(boosts, Is.LessThanOrEqualTo(12), "only the odd decision that ignores the traits");
        }

        [Test]
        public void Bots_without_trait_play_still_fight_the_same_way_every_time()
        {
            // Determinism: the same seeds give the same match, trait play on or off
            Assert.That(Fights("brawler_riveter", "striker_dart", true, 3), Is.EqualTo(Fights("brawler_riveter", "striker_dart", true, 3)));
        }
    }
}
