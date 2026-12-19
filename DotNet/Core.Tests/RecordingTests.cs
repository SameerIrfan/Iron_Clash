using IronClash.Core.Combat;
using IronClash.Core.Data;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The knockout replay (README Appendix A, 6m): a fight plays again exactly from its seed and inputs.</summary>
    public class RecordingTests
    {
        static (MatchState end, MatchRecording rec) Fight(uint seed)
        {
            var a = TestMatches.Loadout("brawler_bolt", WeaponType.ShockClaws, WeaponType.Chainsaw);
            var b = TestMatches.Loadout("brawler_riveter", WeaponType.SledgeHammer, condition: 0.4f);
            var s = Simulation.CreateMatch(Arenas.ScrapYard, a, b, seed);
            var rec = new MatchRecording(seed);
            var bots = new[] { new BotBrain(0, BotDifficulty.Hard, seed + 1), new BotBrain(1, BotDifficulty.Easy, seed + 2) };
            var inputs = new InputCmd[2];
            while (!s.IsOver && s.Tick < 60000)
            {
                for (int i = 0; i < 2; i++) inputs[i] = bots[i].Think(s);
                rec.Add(s, inputs);
                Simulation.Step(s, inputs);
            }
            return (s, rec);
        }

        [Test]
        public void A_knockout_plays_again_exactly_from_its_inputs()
        {
            var (end, rec) = Fight(1234);
            Assert.That(end.Reason, Is.EqualTo(WinReason.Destroyed), "the hard bot wins by a knockout");
            Assert.That(rec.Worth(end), Is.True);
            Assert.That(rec.FightStart, Is.GreaterThan(0), "after the countdown");
            Assert.That(rec.KnockoutTick, Is.GreaterThan(rec.FightStart));
            Assert.That(rec.ShowFrom, Is.InRange(rec.FightStart, rec.KnockoutTick));

            var again = Simulation.CreateMatch(Arenas.ScrapYard, TestMatches.Loadout("brawler_bolt", WeaponType.ShockClaws, WeaponType.Chainsaw),
                TestMatches.Loadout("brawler_riveter", WeaponType.SledgeHammer, condition: 0.4f), rec.Seed);
            for (int t = 0; t < rec.Count; t++) Simulation.Step(again, rec.At(t, 2));
            Assert.That(again.IsOver, Is.True);
            Assert.That(again.Tick, Is.EqualTo(end.Tick));
            Assert.That(again.Winner, Is.EqualTo(end.Winner));
            Assert.That(again.Reason, Is.EqualTo(end.Reason));
            Assert.That(again.FinalBlow, Is.EqualTo(end.FinalBlow));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(again.Robots[i].Pos, Is.EqualTo(end.Robots[i].Pos));
                Assert.That(again.Robots[i].Health, Is.EqualTo(end.Robots[i].Health));
            }
        }

        [Test]
        public void Only_knockouts_are_kept_and_the_knockout_is_slowed()
        {
            var a = TestMatches.Loadout("brawler_bolt", WeaponType.ShockClaws);
            var b = TestMatches.Loadout("jugg_anvil", WeaponType.SledgeHammer);
            var s = Simulation.CreateMatch(Arenas.ScrapYard, a, b, 5);
            var rec = new MatchRecording(5);
            var idle = new InputCmd[2];
            while (!s.IsOver) { rec.Add(s, idle); Simulation.Step(s, idle); }
            Assert.That(s.Reason, Is.Not.EqualTo(WinReason.Destroyed));
            Assert.That(rec.Worth(s), Is.False, "a fight that ran out of time has no knockout to show");

            var (end, ko) = Fight(77);
            Assume.That(ko.Worth(end));
            Assert.That(ko.SpeedAt(ko.KnockoutTick - 1), Is.EqualTo(MatchRecording.SlowSpeed));
            Assert.That(ko.SpeedAt(ko.ShowFrom), Is.EqualTo(1f).Or.EqualTo(MatchRecording.SlowSpeed));
            Assert.That(ko.SpeedAt(ko.KnockoutTick), Is.EqualTo(1f), "the Final Blow keeps its own slow motion");
            Assert.That(ko.At(ko.Count + 5, 2), Is.EqualTo(new InputCmd[2]), "idle past the end");
        }
    }
}
