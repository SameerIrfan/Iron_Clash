using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class MeltdownTests
    {
        static List<RobotLoadout> Entrants(int n, int shift = 0) =>
            Enumerable.Range(0, n).Select(i => RobotLoadout.For(GameData.Robots[(i + shift) % GameData.Robots.Count])).ToList();

        static MatchState Fight(int n = Meltdown.Robots, uint seed = 11, int shift = 0)
        {
            var s = Meltdown.Create(Meltdown.Foundry, Entrants(n, shift), seed);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[n]);
            return s;
        }

        static void Run(MatchState s, float seconds, InputCmd[] inputs = null)
        {
            inputs ??= new InputCmd[s.Robots.Length];
            for (int t = 0; t < seconds * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, inputs);
        }

        static List<SimEvent> Play(MatchState s, uint seed, BotDifficulty level = BotDifficulty.Hard)
        {
            var bots = s.Robots.Select((r, i) => new BotBrain(i, level, seed + (uint)i * 31u)).ToArray();
            var inputs = new InputCmd[s.Robots.Length];
            var seen = new List<SimEvent>();
            for (int t = 0; t < SimConstants.TickRate * 400 && !s.IsOver; t++)
            {
                for (int i = 0; i < bots.Length; i++) inputs[i] = bots[i].Think(s);
                Simulation.Step(s, inputs);
                seen.AddRange(s.Events);
            }
            return seen;
        }

        [Test]
        public void Six_start_together_round_the_middle_on_solid_floor()
        {
            var s = Fight();
            Assert.That(s.Robots.Length, Is.EqualTo(6));
            Assert.That(Rumble.PitWidth(s), Is.Zero, "no pits");
            Assert.That(Rumble.NextIn(s), Is.Null, "nobody waits to drop in");
            foreach (var r in s.Robots)
            {
                Assert.That(r.InPlay, Is.True);
                Assert.That(Meltdown.Molten(s, r.Pos), Is.False);
                Assert.That(Vec2.Dot(Vec2.FromHeading(r.Heading), (-r.Pos).Normalized), Is.GreaterThan(0.99f), "facing the middle");
            }
            Assert.That(s.Robots[0].Pos.Y, Is.LessThan(-6f), "the player starts nearest the camera");
            Assert.That(Meltdown.MoltenCount(s), Is.Zero);
        }

        [Test]
        public void The_floor_melts_in_waves_from_the_walls_in_but_the_middle_never_does()
        {
            var s = Fight();
            var m = s.Rumble.Melt;
            int n = m.Grid;
            Assert.That(m.MeltAt.Count(t => t == float.MaxValue), Is.EqualTo(m.SafeCore * m.SafeCore), "only the core stays");
            var waves = m.MeltAt.Where(t => t < float.MaxValue).GroupBy(t => t).OrderBy(g => g.Key).ToList();
            Assert.That(waves.Count, Is.EqualTo((n * n - 4 + m.PerWave - 1) / m.PerWave));
            Assert.That(waves[0].Key, Is.EqualTo(m.FirstMelt));
            Assert.That(waves.All(g => g.Count() <= m.PerWave), Is.True);
            Assert.That(waves.Last().Key, Is.LessThan(Meltdown.FightSeconds - 25f), "the last wave leaves a fight on the core");
            // The first wave is all on the outer ring, and the outer ring is gone before the innermost ring starts
            int Ring(int k) => new[] { k % n, k / n, n - 1 - k % n, n - 1 - k / n }.Min();
            var first = Enumerable.Range(0, n * n).Where(k => m.MeltAt[k] == waves[0].Key);
            Assert.That(first.All(k => Ring(k) == 0), Is.True);
            float outerDone = Enumerable.Range(0, n * n).Where(k => Ring(k) == 0).Max(k => m.MeltAt[k]);
            float innerStart = Enumerable.Range(0, n * n).Where(k => Ring(k) == 2).Min(k => m.MeltAt[k]);
            Assert.That(outerDone, Is.LessThanOrEqualTo(innerStart));
            Assert.That(Meltdown.SafeSpot(s, new Vec2(11f, 11f), 999f).Length, Is.LessThan(2.2f), "late on, the core is the only safe spot");

            // Another seed melts in another order; the same seed in the same one
            Assert.That(Fight(seed: 12).Rumble.Melt.MeltAt, Is.Not.EqualTo(m.MeltAt));
            Assert.That(Fight(seed: 11).Rumble.Melt.MeltAt, Is.EqualTo(m.MeltAt));
        }

        [Test]
        public void A_tile_glows_before_it_melts_and_the_melt_burns_through_armour()
        {
            var s = Fight(2);
            var m = s.Rumble.Melt;
            int tile = Enumerable.Range(0, m.MeltAt.Length).First(k => m.MeltAt[k] == m.FirstMelt);
            var r = s.Robots[1];
            r.Pos = Meltdown.TileCentre(s, tile);
            s.Robots[0].Pos = Vec2.Zero;
            Run(s, m.FirstMelt - m.Warning + 0.1f - s.FightTime);
            Assert.That(Meltdown.Glowing(s, tile), Is.True);
            Assert.That(r.Health, Is.EqualTo(r.MaxHealth), "glowing does not burn");
            Assert.That(Meltdown.NextGlow(s), Is.EqualTo(m.FirstMelt + m.WaveSeconds - m.Warning).Within(1e-3f));
            Run(s, m.Warning);
            Assert.That(Meltdown.Molten(s, r.Pos), Is.True);
            float before = r.Health;
            Run(s, 1f);
            float lost = (before - r.Health) / r.MaxHealth;
            Assert.That(lost, Is.EqualTo(m.HeatShare).Within(0.03f), "the same share for every robot, whatever its armour");
            Run(s, 12f);
            Assert.That(r.Out, Is.True, "burned out on the melt");
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Robots[0].Health, Is.EqualTo(s.Robots[0].MaxHealth), "the middle never burns");
        }

        [Test]
        public void Shoved_onto_the_melt_and_burned_out_is_the_shovers_knockout()
        {
            var s = Fight(3);
            var m = s.Rumble.Melt;
            Run(s, m.FirstMelt + 0.1f - s.FightTime);
            int tile = Enumerable.Range(0, m.MeltAt.Length).First(k => m.MeltAt[k] == m.FirstMelt);
            var victim = s.Robots[1];
            victim.Pos = Meltdown.TileCentre(s, tile);
            victim.Health = victim.MaxHealth * 0.05f;
            s.Robots[2].Pos = Vec2.Zero;
            // The shover touches it hard just before: the credit
            victim.LastHitBy = 0;
            victim.SinceHitBy = 0f;
            Run(s, 1f);
            Assert.That(victim.Out, Is.True);
            Assert.That(s.Robots[0].Knockouts, Is.EqualTo(1));
        }

        [Test]
        public void Bots_keep_off_the_melt_fight_it_out_and_it_replays_exactly()
        {
            int ended = 0, timeUps = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var s = Fight(seed: seed, shift: (int)seed);
                var events = Play(s, seed);
                Assert.That(s.IsOver, Is.True, $"seed {seed} finished");
                if (s.Reason == WinReason.Timeout) timeUps++; else ended++;
                Assert.That(s.Robots.Count(r => r.Place == 1), Is.EqualTo(1));
                Assert.That(s.Robots.Select(r => r.Place).OrderBy(p => p), Is.EqualTo(Enumerable.Range(1, s.Robots.Length)), "every place given once");
                // Hard bots mostly stay off: the melt is not where most of the damage comes from
                float melt = s.Robots.Sum(r => r.Tally.Hazards), all = s.Robots.Sum(r => r.DamageTaken);
                Assert.That(melt / all, Is.LessThan(0.6f), $"seed {seed}: melt {melt:0} of {all:0}");

                var again = Fight(seed: seed, shift: (int)seed);
                Play(again, seed);
                Assert.That(again.Winner, Is.EqualTo(s.Winner));
                Assert.That(again.FightTime, Is.EqualTo(s.FightTime));
            }
            TestContext.WriteLine($"last standing {ended}, time-up {timeUps}");
            Assert.That(ended, Is.GreaterThanOrEqualTo(3), "most end with one robot left");
        }

        [Test]
        public void Pay_by_place_and_knockouts_and_tuning()
        {
            Assert.That(Meltdown.Coins(1, 2), Is.EqualTo(65 + 16));
            Assert.That(Meltdown.Coins(4, 9), Is.EqualTo(15 + 40), "five knockouts paid at most");
            Assert.That(Meltdown.Coins(0, 3), Is.Zero, "left early");
            Assert.That(Tuning.Apply("melt.first_coins=70", out string problem), Is.True, problem);
            Assert.That(Meltdown.Coins(1, 0), Is.EqualTo(70));
            Assert.That(Tuning.Apply("melt.first_coins=65", out problem), Is.True, problem);
            Assert.That(Economy.MatchRewards.Coins(Economy.MatchMode.Meltdown, true, false, Economy.FinalBlowRating.None), Is.Zero, "paid by place instead");
        }
    }
}
