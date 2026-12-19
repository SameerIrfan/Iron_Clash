using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class BossBrawlTests
    {
        static List<RobotLoadout> Crew(int shift = 0) =>
            Enumerable.Range(0, BossBrawl.Crew).Select(i => RobotLoadout.For(GameData.Robots[(i * 2 + 1 + shift) % GameData.Robots.Count])).ToList();

        static MatchState Fight(uint seed = 5, int titan = 2, int shift = 0)
        {
            var s = BossBrawl.Create(Rumble.Scrapheap, Crew(shift), RobotLoadout.For(GameData.Robots[titan]), seed);
            while (s.Phase == MatchPhase.Countdown) Simulation.Step(s, new InputCmd[s.Robots.Length]);
            return s;
        }

        static void Run(MatchState s, float seconds, InputCmd[] inputs = null)
        {
            inputs ??= new InputCmd[s.Robots.Length];
            for (int t = 0; t < seconds * SimConstants.TickRate && !s.IsOver; t++) Simulation.Step(s, inputs);
        }

        static void Play(MatchState s, uint seed, BotDifficulty crew, BotDifficulty titan)
        {
            var bots = s.Robots.Select((r, i) => new BotBrain(i, BossBrawl.IsTitan(s, r) ? titan : crew, seed + (uint)i * 31u)).ToArray();
            var inputs = new InputCmd[s.Robots.Length];
            for (int t = 0; t < SimConstants.TickRate * 400 && !s.IsOver; t++)
            {
                for (int i = 0; i < bots.Length; i++) inputs[i] = bots[i].Think(s);
                Simulation.Step(s, inputs);
            }
        }

        [Test]
        public void The_crew_faces_a_Titan_half_as_big_again_and_many_times_as_tough()
        {
            var s = Fight();
            var titan = BossBrawl.Titan(s);
            var def = GameData.Robots[2];
            Assert.That(s.Robots.Length, Is.EqualTo(BossBrawl.Crew + 1));
            Assert.That(s.Robots.Take(3).All(r => r.Team == 0 && r.Pos.Y < -5f), Is.True, "the crew together at the near end");
            Assert.That(titan.Team, Is.EqualTo(1));
            Assert.That(titan.Def.Base, Is.SameAs(def), "the art knows which robot it is");
            Assert.That(titan.Def.Id, Is.EqualTo(def.Id));
            Assert.That(titan.Radius, Is.EqualTo(def.Radius * 1.7f).Within(1e-4f));
            Assert.That(titan.Def.Front, Is.EqualTo(def.Front * 1.7f).Within(1e-4f), "its reach grows with it");
            Assert.That(titan.MaxHealth, Is.GreaterThan(def.Stats.Health * 2.5f));
            Assert.That(Vec2.Dot(Vec2.FromHeading(titan.Heading), (s.Robots[0].Pos - titan.Pos).Normalized), Is.GreaterThan(0.95f), "facing the crew");
            Assert.That(GameData.Robots[2].Scale, Is.EqualTo(1f), "the robot itself is untouched");
            // Every week's Titan is about as hard to wear down, whatever its armour
            var ehp = GameData.Robots.Select(d =>
            {
                var t = BossBrawl.Titan(BossBrawl.Create(Rumble.Scrapheap, Crew(), RobotLoadout.For(d), 1));
                return t.MaxHealth * (100f + t.Stats.Armour);
            }).ToList();
            Assert.That(ehp.Max() / ehp.Min(), Is.LessThan(1.01f));
        }

        [Test]
        public void The_slam_shows_its_ring_then_hurts_throws_and_stuns_whoever_is_inside()
        {
            var s = Fight();
            var titan = BossBrawl.Titan(s);
            titan.Pos = Vec2.Zero;
            var near = s.Robots[1];
            var far = s.Robots[2];
            near.Pos = new Vec2(2.5f, 0f);
            far.Pos = new Vec2(-10f, -10f);
            s.Robots[0].Pos = new Vec2(10f, -10f);
            var b = s.Rumble.Boss;
            var events = new List<SimEvent>();
            for (int t = 0; t < (b.FirstSlam + 0.2f) * SimConstants.TickRate && !BossBrawl.Winding(s); t++) { Simulation.Step(s, new InputCmd[4]); events.AddRange(s.Events); }
            Assert.That(BossBrawl.Winding(s), Is.True, "someone is near: it winds up");
            Assert.That(events.Any(e => e.Type == SimEventType.BossSlam && e.Other == -2), Is.True);
            // It stands its ground while winding up, whatever it is told
            var at = titan.Pos;
            var push = new InputCmd[4];
            push[3] = new InputCmd(1f, 0f, InputButtons.Primary);
            near.Pos = new Vec2(2.5f, 0f);
            float before = near.Health;
            Run(s, b.SlamWindup * 0.5f, push);
            Assert.That(Vec2.Distance(titan.Pos, at), Is.LessThan(0.05f));
            Assert.That(near.Health, Is.EqualTo(before), "no blows while it winds up");
            events.Clear();
            for (int t = 0; t < b.SlamWindup * SimConstants.TickRate && BossBrawl.Winding(s); t++) { near.Pos = new Vec2(2.5f, 0f); Simulation.Step(s, new InputCmd[4]); events.AddRange(s.Events); }
            Assert.That(BossBrawl.Winding(s), Is.False);
            Assert.That(events.Any(e => e.Type == SimEventType.BossSlam && e.Other == -1), Is.True, "it lands");
            Assert.That(events.Any(e => e.Type == SimEventType.BossSlam && e.Other == near.Slot), Is.True);
            Assert.That((before - near.Health) / near.MaxHealth, Is.EqualTo(b.SlamShare).Within(0.01f), "the same share whatever the armour");
            Assert.That(near.StunTimer, Is.GreaterThan(0f));
            Assert.That(near.Knock.X, Is.GreaterThan(3f), "thrown out of the ring");
            Assert.That(far.Health, Is.EqualTo(far.MaxHealth), "outside the ring: untouched");
            Assert.That(s.BossNextSlam, Is.EqualTo(s.FightTime + b.SlamEvery).Within(0.05f));
            Assert.That(titan.DamageDealt, Is.GreaterThan(0f), "the slam is the Titan's");
        }

        [Test]
        public void Nobody_near_no_slam()
        {
            var s = Fight();
            Run(s, s.Rumble.Boss.FirstSlam + 3f);
            Assert.That(BossBrawl.Winding(s), Is.False, "the crew stayed at the far end");
            Assert.That(s.Robots.Take(3).All(r => r.Health == r.MaxHealth), Is.True);
        }

        [Test]
        public void Worn_down_it_gets_angrier_faster_and_its_slam_wider()
        {
            var s = Fight();
            var titan = BossBrawl.Titan(s);
            var b = s.Rumble.Boss;
            float speed = titan.Stats.Speed, radius = BossBrawl.SlamRadius(s);
            titan.Health = titan.MaxHealth * 0.45f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(BossBrawl.Stage(s), Is.EqualTo(1));
            Assert.That(s.Events.Any(e => e.Type == SimEventType.BossStage && e.Amount == 1f), Is.True);
            Assert.That(titan.Stats.Speed, Is.EqualTo(speed * b.EnragedSpeed).Within(1e-3f));
            Assert.That(s.BossNextSlam, Is.LessThanOrEqualTo(s.FightTime + 2f));
            titan.Health = titan.MaxHealth * 0.2f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(BossBrawl.Stage(s), Is.EqualTo(2));
            Assert.That(BossBrawl.SlamRadius(s), Is.EqualTo(radius * b.OverdriveRadius).Within(1e-3f));
            Assert.That(titan.Stats.Speed, Is.EqualTo(speed * b.EnragedSpeed).Within(1e-3f), "sped up once");
        }

        [Test]
        public void The_Titan_wrecked_wins_it_for_the_crew_and_the_player_strikes_the_Final_Blow()
        {
            var s = Fight();
            var titan = BossBrawl.Titan(s);
            titan.LastHitBy = 1;
            titan.SinceHitBy = 0f;
            titan.Health = 0f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(titan.Out, Is.True);
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.FinalBlow));
            Assert.That(s.Winner, Is.EqualTo(0));
            Assert.That(s.Loser, Is.EqualTo(titan.Slot));
            Assert.That(BossBrawl.CrewWon(s), Is.True);
            Assert.That(s.Robots[1].Knockouts, Is.EqualTo(1), "the last to hurt it has the knockout");
            Assert.That(s.Robots.Take(3).All(r => r.Place == 1) && titan.Place == 2, Is.True);

            // With the player already wrecked the crew still wins, with no Final Blow
            s = Fight();
            titan = BossBrawl.Titan(s);
            s.Robots[0].Health = 0f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(s.Robots[0].Out, Is.True);
            titan.LastHitBy = 2;
            titan.SinceHitBy = 0f;
            titan.Health = 0f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(s.IsOver, Is.True);
            Assert.That(BossBrawl.CrewWon(s), Is.True);
            Assert.That(s.Winner, Is.EqualTo(0), "the crew's win is the player's too");
            Assert.That(s.Robots[2].Knockouts, Is.EqualTo(1));
        }

        [Test]
        public void The_crew_wrecked_or_time_up_and_the_Titan_wins()
        {
            var s = Fight();
            foreach (var r in s.Robots.Take(3)) r.Health = 0f;
            Simulation.Step(s, new InputCmd[4]);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Winner, Is.EqualTo(3));
            Assert.That(BossBrawl.CrewWon(s), Is.False);

            s = Fight();
            Run(s, BossBrawl.FightSeconds + 1f);
            Assert.That(s.IsOver, Is.True);
            Assert.That(s.Reason, Is.EqualTo(WinReason.Timeout));
            Assert.That(s.Winner, Is.EqualTo(3), "lasting is the Titan's win");
            Assert.That(BossBrawl.CrewWon(s), Is.False);
        }

        [Test]
        public void Bots_dodge_the_slam_fight_it_out_and_it_replays_exactly()
        {
            int won = 0;
            float caughtShare = 0f;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var s = Fight(seed, titan: (int)seed % GameData.Robots.Count, shift: (int)seed);
                Play(s, seed, BotDifficulty.Hard, BotDifficulty.Normal);
                Assert.That(s.IsOver || s.Phase == MatchPhase.FinalBlow, Is.True, $"seed {seed} finished");
                if (BossBrawl.CrewWon(s)) won++;
                var titan = BossBrawl.Titan(s);
                caughtShare += titan.Tally.Ramming / s.Robots.Take(3).Sum(r => r.MaxHealth);
                Assert.That(s.Robots.Take(3).Sum(r => BossBrawl.Share(s, r)), Is.EqualTo(1f).Within(1e-3f));

                var again = Fight(seed, titan: (int)seed % GameData.Robots.Count, shift: (int)seed);
                Play(again, seed, BotDifficulty.Hard, BotDifficulty.Normal);
                Assert.That(again.Winner, Is.EqualTo(s.Winner));
                Assert.That(again.FightTime, Is.EqualTo(s.FightTime));
            }
            TestContext.WriteLine($"crew won {won} of 6; slams took {caughtShare / 6:P0} of the crew's health");
            Assert.That(won, Is.GreaterThanOrEqualTo(4), "a good crew mostly brings it down");
        }

        [Test]
        public void Shares_of_the_damage_and_a_fair_share_for_the_trophy()
        {
            var s = Fight(1);
            s.Robots[0].DamageDealt = 50f;
            s.Robots[1].DamageDealt = 450f;
            s.Robots[2].DamageDealt = 500f;
            BossBrawl.Titan(s).DamageDealt = 900f; // the Titan's own damage counts for nobody's share
            Assert.That(BossBrawl.Share(s, s.Robots[0]), Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(BossBrawl.Share(s, s.Robots[2]), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(BossBrawl.Helped(s, s.Robots[0]), Is.False, "5% is carried by the others");
            s.Robots[0].DamageDealt = 120f;
            Assert.That(BossBrawl.Helped(s, s.Robots[0]), Is.True);
        }

        [Test]
        public void A_new_Titan_each_week_round_every_robot()
        {
            long week = 7 * 86400L;
            var seen = new HashSet<string>();
            long start = 1_800_000_000L;
            for (int w = 0; w < GameData.Robots.Count; w++) seen.Add(BossBrawl.WeeksTitan(start + w * week).Id);
            Assert.That(seen.Count, Is.EqualTo(GameData.Robots.Count));
            Assert.That(BossBrawl.WeeksTitan(start).Id, Is.EqualTo(BossBrawl.WeeksTitan(start + 3600).Id), "the same all week");
        }

        [Test]
        public void Pay_by_result_share_and_the_weekly_first_win_and_tuning()
        {
            Assert.That(BossBrawl.Coins(true, 0.5f, 1f, false), Is.EqualTo(70 + 20));
            Assert.That(BossBrawl.Coins(true, 1f, 1f, true), Is.EqualTo(70 + 40 + 150));
            Assert.That(BossBrawl.Coins(false, 0.5f, 0.5f, true), Is.EqualTo(15 + 10), "a loss pays for how far down it was; no weekly prize");
            Assert.That(Tuning.Apply("boss.win_coins=80", out string problem), Is.True, problem);
            Assert.That(BossBrawl.Coins(true, 0f, 1f, false), Is.EqualTo(80));
            Assert.That(Tuning.Apply("boss.win_coins=70", out problem), Is.True, problem);
            Assert.That(Economy.MatchRewards.Coins(Economy.MatchMode.BossBrawl, true, false, Economy.FinalBlowRating.None), Is.Zero, "paid by its own rules");
        }
    }
}
