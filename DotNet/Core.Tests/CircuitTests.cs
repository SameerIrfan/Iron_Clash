using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The Circuit: four leagues of hand-made fights, three goals (stars) each, stars kept and paid once.</summary>
    [TestFixture]
    public class CircuitTests
    {
        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static CircuitOutcome Duel(bool won, WinReason reason = WinReason.Destroyed, float health = 0.8f, float seconds = 60f) =>
            new CircuitOutcome { Won = won, Reason = reason, HealthLeft = health, FightSeconds = seconds };

        static CircuitOutcome Crowd(int place, int knockouts, bool target = false) =>
            new CircuitOutcome { Won = place == 1, Reason = WinReason.Points, Place = place, Knockouts = knockouts, ReachedTarget = target };

        /// <summary>Every goal of an event met.</summary>
        static CircuitOutcome Perfect(CircuitEvent e) => e.Format switch
        {
            CircuitFormat.Duel => Duel(true, WinReason.Destroyed, 1f, 30f),
            _ => Crowd(1, 3, true),
        };

        [Test]
        public void Events_are_well_made()
        {
            Assert.That(Circuit.Events.Count, Is.EqualTo(Circuit.Leagues * Circuit.PerLeague));
            Assert.That(Circuit.Events.Select(e => e.Id).Distinct().Count(), Is.EqualTo(Circuit.Events.Count), "ids are unique");
            for (int league = 0; league < Circuit.Leagues; league++)
                for (int i = 0; i < Circuit.PerLeague; i++)
                    Assert.That(Circuit.At(league, i), Is.Not.Null, $"league {league} event {i}");
            foreach (var e in Circuit.Events)
            {
                Assert.That(e.Goals.Length, Is.EqualTo(Circuit.StarsPerEvent), e.Id);
                Assert.That(e.Goals.Distinct().Count(), Is.EqualTo(e.Goals.Length), e.Id);
                Assert.That(e.PowerScale, Is.InRange(0.8f, 1.3f), e.Id);
                if (e.Format == CircuitFormat.Duel)
                {
                    Assert.That(e.Rival, Is.Not.Null, e.Id);
                    Assert.That(e.Rival.Robots, Does.Contain(e.Robot), e.Id + ": a rival drives one of their own robots");
                    Assert.That(GameData.Robots.Any(r => r.Id == e.Robot), e.Id);
                    Assert.DoesNotThrow(() => Arenas.ById(e.ArenaId), e.Id);
                    Assert.That(e.Goals, Has.No.Member(CircuitGoal.Podium).And.No.Member(CircuitGoal.HillTarget), e.Id);
                    if (e.Rule == ChallengeRule.SuddenDeath)
                        Assert.That(e.Goals, Has.No.Member(CircuitGoal.HealthHalf), e.Id + ": a fight started at half health cannot end above it");
                }
                else
                {
                    Assert.That(e.Rival, Is.Null, e.Id);
                    Assert.That(e.Rule, Is.Null, e.Id);
                    Assert.That(e.Goals, Has.No.Member(CircuitGoal.Knockout).And.No.Member(CircuitGoal.HealthHalf), e.Id);
                    Assert.That(e.Goals.Contains(CircuitGoal.HillTarget), Is.EqualTo(e.Format == CircuitFormat.Hill), e.Id);
                }
            }
            Assert.That(Circuit.After(Circuit.At(0, 2)), Is.SameAs(Circuit.At(0, 3)));
            Assert.That(Circuit.After(Circuit.At(0, 5)), Is.SameAs(Circuit.At(1, 0)));
            Assert.That(Circuit.After(Circuit.At(3, 5)), Is.Null);
            // Leagues get harder: the average power scale climbs
            for (int league = 1; league < Circuit.Leagues; league++)
                Assert.That(Circuit.Events.Where(e => e.League == league).Average(e => e.PowerScale),
                    Is.GreaterThan(Circuit.Events.Where(e => e.League == league - 1).Average(e => e.PowerScale)));
        }

        [Test]
        public void Goals_judge_the_fight()
        {
            Assert.That(Circuit.Met(CircuitGoal.Win, Duel(true, WinReason.Points)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.Knockout, Duel(true, WinReason.Points)), Is.False);
            Assert.That(Circuit.Met(CircuitGoal.Knockout, Duel(false, WinReason.Destroyed)), Is.False, "losing to a knockout is no knockout");
            Assert.That(Circuit.Met(CircuitGoal.HealthHalf, Duel(true, health: 0.5f)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.HealthHalf, Duel(true, health: 0.49f)), Is.False);
            Assert.That(Circuit.Met(CircuitGoal.HealthHalf, Duel(false, health: 0.9f)), Is.False, "only a win counts");
            Assert.That(Circuit.Met(CircuitGoal.Quick, Duel(true, seconds: 45f)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.Quick, Duel(true, seconds: 46f)), Is.False);
            Assert.That(Circuit.Met(CircuitGoal.Podium, Crowd(3, 0)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.Podium, Crowd(4, 0)), Is.False);
            Assert.That(Circuit.Met(CircuitGoal.TopTwo, Crowd(2, 0)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.TopTwo, Crowd(3, 0)), Is.False);
            Assert.That(Circuit.Met(CircuitGoal.TwoKnockouts, Crowd(5, 2)), Is.True, "knockouts count even without a podium");
            Assert.That(Circuit.Met(CircuitGoal.HillTarget, Crowd(1, 0, target: true)), Is.True);
            Assert.That(Circuit.Met(CircuitGoal.HillTarget, Crowd(1, 0, target: false)), Is.False, "won at time-up");
            Assert.That(Circuit.Met(CircuitGoal.HillTarget, Crowd(2, 0, target: true)), Is.False);
        }

        [Test]
        public void Only_the_first_event_is_open_at_the_start()
        {
            var s = new CircuitState();
            Assert.That(Circuit.Open(s, Circuit.At(0, 0)), Is.True);
            Assert.That(Circuit.Open(s, Circuit.At(0, 1)), Is.False);
            Assert.That(Circuit.Open(s, Circuit.At(1, 0)), Is.False);
            Assert.That(Circuit.Next(s), Is.SameAs(Circuit.At(0, 0)));
            var shut = Circuit.Record(s, Circuit.At(0, 1).Id, Duel(true));
            Assert.That(shut.Met, Is.Zero, "a shut event records nothing");
            Assert.That(s.Events, Is.Empty);
            Assert.That(Circuit.Record(s, "no_such_event", Duel(true)).Coins, Is.Zero);
        }

        [Test]
        public void A_star_opens_the_next_event_and_stars_are_kept()
        {
            var s = new CircuitState();
            var first = Circuit.At(0, 0);
            var lost = Circuit.Record(s, first.Id, Duel(false));
            Assert.That(lost.Met, Is.Zero);
            Assert.That(Circuit.Open(s, Circuit.At(0, 1)), Is.False, "a loss opens nothing");

            var won = Circuit.Record(s, first.Id, Duel(true, WinReason.Points, 0.3f));
            Assert.That(won.Met, Is.EqualTo(0b001));
            Assert.That(won.NewStars, Is.EqualTo(1));
            Assert.That(won.Coins, Is.EqualTo(Circuit.CoinsPerStar(0)));
            Assert.That(Circuit.Open(s, Circuit.At(0, 1)), Is.True);

            var better = Circuit.Record(s, first.Id, Duel(true, WinReason.Destroyed, 0.3f));
            Assert.That(better.New, Is.EqualTo(0b010), "only the knockout star is new");
            Assert.That(better.Coins, Is.EqualTo(Circuit.CoinsPerStar(0)));

            var again = Circuit.Record(s, first.Id, Duel(true, WinReason.Destroyed, 0.3f));
            Assert.That(again.Met, Is.EqualTo(0b011));
            Assert.That(again.NewStars, Is.Zero);
            Assert.That(again.Coins, Is.Zero, "playing again for stars already earned pays nothing");

            var worse = Circuit.Record(s, first.Id, Duel(false));
            Assert.That(Circuit.StarsOf(s, first.Id), Is.EqualTo(0b011), "a loss later takes no star away");
            Assert.That(worse.Coins, Is.Zero);
            var rec = Circuit.RecordOf(s, first.Id);
            Assert.That(rec.Fights, Is.EqualTo(5));
            Assert.That(rec.Wins, Is.EqualTo(3));
            Assert.That(Circuit.Next(s), Is.SameAs(first), "the first event still has a star to win");
        }

        [Test]
        public void Leaving_counts_a_fight_and_nothing_more()
        {
            var s = new CircuitState();
            var r = Circuit.Record(s, Circuit.At(0, 0).Id, Duel(true), left: true);
            Assert.That(r.Met, Is.Zero);
            Assert.That(Circuit.RecordOf(s, Circuit.At(0, 0).Id).Fights, Is.EqualTo(1));
            Assert.That(Circuit.TotalStars(s), Is.Zero);
        }

        [Test]
        public void Leagues_open_at_ten_stars_and_pay_prizes_once()
        {
            var s = new CircuitState();
            long coins = 0;
            int opened = -1;
            var prizes = new System.Collections.Generic.List<Reward>();
            // One star in each event of the first league (6), then two more stars in two events (10)
            foreach (var e in Circuit.Events.Where(e => e.League == 0))
            {
                var o = e.Format == CircuitFormat.Duel ? Duel(true, WinReason.Points, 0.2f) : Crowd(e.Format == CircuitFormat.Hill ? 2 : 3, 0);
                coins += Circuit.Record(s, e.Id, o).Coins;
            }
            Assert.That(Circuit.LeagueStars(s, 0), Is.EqualTo(6));
            Assert.That(Circuit.LeagueOpen(s, 1), Is.False);
            for (int i = 0; i < 2; i++)
            {
                var r = Circuit.Record(s, Circuit.At(0, i).Id, Perfect(Circuit.At(0, i)));
                coins += r.Coins;
                prizes.AddRange(r.Prizes);
                if (r.Opened >= 0) opened = r.Opened;
            }
            Assert.That(Circuit.LeagueStars(s, 0), Is.EqualTo(10));
            Assert.That(opened, Is.EqualTo(1), "the fight that reached ten stars opened the next league");
            Assert.That(Circuit.LeagueOpen(s, 1), Is.True);
            Assert.That(Circuit.Open(s, Circuit.At(1, 0)), Is.True);
            Assert.That(Circuit.Open(s, Circuit.At(1, 1)), Is.False);
            Assert.That(prizes.Count, Is.EqualTo(1), "the 9-star prize");
            Assert.That(prizes[0].Currency, Is.EqualTo(Circuit.Prize(0, 0).Currency));

            // All 18: the second prize, once; playing again pays nothing more
            foreach (var e in Circuit.Events.Where(e => e.League == 0))
            {
                var r = Circuit.Record(s, e.Id, Perfect(e));
                coins += r.Coins;
                prizes.AddRange(r.Prizes);
                Assert.That(r.Opened, Is.EqualTo(-1), "the league was already open");
            }
            Assert.That(Circuit.LeagueStars(s, 0), Is.EqualTo(Circuit.StarsPerLeague));
            Assert.That(prizes.Count, Is.EqualTo(2));
            Assert.That(coins, Is.EqualTo(Circuit.StarsPerLeague * Circuit.CoinsPerStar(0)));
            foreach (var e in Circuit.Events.Where(e => e.League == 0))
            {
                var r = Circuit.Record(s, e.Id, Perfect(e));
                Assert.That(r.Coins, Is.Zero);
                Assert.That(r.Prizes, Is.Empty);
            }
        }

        [Test]
        public void The_whole_circuit_pays_a_fixed_amount()
        {
            var s = new CircuitState();
            long coins = 0;
            int prizes = 0, guard = 0;
            for (var e = Circuit.Next(s); e != null && guard < 1000; e = Circuit.Next(s), guard++)
            {
                var r = Circuit.Record(s, e.Id, Perfect(e));
                coins += r.Coins;
                prizes += r.Prizes.Count;
            }
            Assert.That(Circuit.TotalStars(s), Is.EqualTo(Circuit.MaxStars));
            Assert.That(coins, Is.EqualTo(Circuit.AllCoins()));
            Assert.That(prizes, Is.EqualTo(Circuit.Leagues * Circuit.PrizeStars.Length));
            Assert.That(Circuit.Next(s), Is.Null);
            // Fixed and finite, and less than a run of Gauntlet weeks would pay: it is a ladder, not a farm
            Assert.That(Circuit.AllCoins(), Is.LessThan(2000));
        }

        [Test]
        public void Star_coins_can_be_tuned()
        {
            Assert.That(Tuning.Apply("circuit.star_coins_2 = 30", out string problem), Is.True, problem);
            Assert.That(Circuit.CoinsPerStar(1), Is.EqualTo(30));
            Tuning.Reset();
            Assert.That(Circuit.CoinsPerStar(1), Is.EqualTo(20));
        }

        [Test]
        public void Clean_puts_a_damaged_save_right()
        {
            var s = new CircuitState();
            s.Events.Add(new CircuitRecord { Id = "opening_night", Stars = 0b1111, Fights = 0, Wins = 3 });
            s.Events.Add(new CircuitRecord { Id = "opening_night", Stars = 1, Fights = 1 });
            s.Events.Add(new CircuitRecord { Id = "gone_event", Stars = 7, Fights = 2 });
            s.Events.Add(null);
            s.Prizes = 0b1 | (1 << 30);
            int wrong = Circuit.Clean(s);
            Assert.That(wrong, Is.GreaterThan(0));
            Assert.That(s.Events.Count, Is.EqualTo(1));
            var r = s.Events[0];
            Assert.That(r.Stars, Is.EqualTo(0b111));
            Assert.That(r.Fights, Is.EqualTo(1));
            Assert.That(r.Wins, Is.EqualTo(1));
            Assert.That(s.Prizes, Is.Zero, "3 stars are not enough for the 9-star prize");
            Assert.That(Circuit.Clean(s), Is.Zero, "a clean save stays as it is");
            var empty = new CircuitState { Events = null };
            Assert.That(Circuit.Clean(empty), Is.EqualTo(1));
        }
    }
}
