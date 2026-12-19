using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Skill trials (README 7j).</summary>
    [TestFixture]
    public class TrialTests
    {
        [Test]
        public void MedalsGoUpWithTheScore()
        {
            var t = new[] { 4, 8, 12 };
            Assert.That(Trials.MedalFor(3, t), Is.EqualTo(Medal.None));
            Assert.That(Trials.MedalFor(4, t), Is.EqualTo(Medal.Bronze));
            Assert.That(Trials.MedalFor(11, t), Is.EqualTo(Medal.Silver));
            Assert.That(Trials.MedalFor(20, t), Is.EqualTo(Medal.Gold));
        }

        [Test]
        public void EachMedalPaysOnceAndAJumpPaysEveryMedalPassed()
        {
            var records = new List<TrialRecord>();
            var t = new[] { 4, 8, 12 };
            var first = Trials.Record(records, "dodge", 9, t);
            Assert.That(first.Medal, Is.EqualTo(Medal.Silver));
            Assert.That(first.NewMedals.Select(m => m.medal), Is.EqualTo(new[] { Medal.Bronze, Medal.Silver }));
            Assert.That(first.NewBest, Is.True);
            var again = Trials.Record(records, "dodge", 10, t);
            Assert.That(again.NewMedals, Is.Empty, "silver again pays nothing");
            Assert.That(again.Best, Is.EqualTo(10));
            var worse = Trials.Record(records, "dodge", 2, t);
            Assert.That(worse.NewBest, Is.False);
            Assert.That(worse.Best, Is.EqualTo(10));
            var gold = Trials.Record(records, "dodge", 12, t);
            Assert.That(gold.NewMedals.Single().medal, Is.EqualTo(Medal.Gold));
            Assert.That(gold.NewMedals.Single().reward.Currency, Is.EqualTo(Currency.PowerCells));
            Assert.That(Trials.Golds(records), Is.EqualTo(1));
        }

        [Test]
        public void ParTargetsRiseAndAreRoundTens()
        {
            var damage = Trials.Get("damage");
            var t = Trials.TargetsFor(damage, 2000f);
            Assert.That(t, Is.EqualTo(new[] { 1000, 1500, 1900 }));
            var tiny = Trials.TargetsFor(damage, 5f);
            Assert.That(tiny[0], Is.GreaterThanOrEqualTo(10));
            Assert.That(tiny[1], Is.GreaterThan(tiny[0]));
            Assert.That(tiny[2], Is.GreaterThan(tiny[1]));
            Assert.That(Trials.TargetsFor(Trials.Get("dodge"), 0f), Is.EqualTo(new[] { 5, 10, 14 }), "fixed targets ignore the bot");
        }

        [Test]
        public void TheBotsDamageParIsRealAndTheSameEachTime()
        {
            var arena = Arenas.All[0];
            foreach (var robot in GameData.Robots)
            {
                var me = RobotLoadout.For(robot);
                var dummy = RobotLoadout.For(GameData.Robots[0]);
                float a = Trials.Par(arena, me, dummy, 30f), b = Trials.Par(arena, RobotLoadout.For(robot), RobotLoadout.For(GameData.Robots[0]), 30f);
                Assert.That(a, Is.GreaterThan(100f), robot.Id + " deals real damage in 30 s");
                Assert.That(a, Is.EqualTo(b), robot.Id + " gets the same targets every time");
                TestContext.Out.WriteLine($"{robot.Id}: par {a:0}");
            }
        }
    }
}
