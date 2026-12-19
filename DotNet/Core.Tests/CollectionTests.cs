using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The Collection book (Appendix A, 7f).</summary>
    [TestFixture]
    public class CollectionTests
    {
        static Collection.Facts NewPlayer() => new Collection.Facts
        {
            Robots = new List<string> { "brawler_bolt" },
            Flair = new Flair.Progress { Level = 1 },
            Finishers = new List<FinisherRecord>(),
            Trophies = new List<string>(),
        };

        static Collection.Facts Everything() => new Collection.Facts
        {
            Robots = GameData.Robots.Select(r => r.Id).ToList(),
            Flair = new Flair.Progress { Level = 99, Wins = 999, Achievements = 99, BestMastery = 10, CircuitStars = 99, CrowdWins = 99, Trophies = 8,
                EventFlags = IronClash.Core.Matchmaking.Weekend.Events.Select(e => e.FlagId).ToList() },
            Finishers = Finishers.Weapons.Select(w => new FinisherRecord { Weapon = w, Landed = Finishers.UnlockAt }).ToList(),
            Trophies = GameData.Robots.Select(r => r.Id).ToList(),
        };

        [Test]
        public void The_book_has_seven_sets_of_everything_earned_by_playing()
        {
            var sets = Collection.All(NewPlayer());
            Assert.That(sets.Select(s => s.Set), Is.EqualTo(Collection.Sets));
            var total = Collection.Totals(sets).total;
            Assert.That(total, Is.EqualTo(GameData.Robots.Count * 2 + 8 + 7 + 11 + 7 + Finishers.Weapons.Count)); // 8 flags earned by playing, 3 at weekend events; 7 horns
            // "None" is never an entry; the free flair is had from the start
            foreach (var s in sets) Assert.That(s.Entries.Any(e => e.Id == Flair.None), Is.False);
            var glows = sets.First(s => s.Set == Collection.Set.Glows);
            Assert.That(glows.Entries.First(e => e.Id == "amber").Have, Is.True);
            Assert.That(glows.Have, Is.EqualTo(1));
            Assert.That(sets.First(s => s.Set == Collection.Set.Robots).Have, Is.EqualTo(1));
        }

        [Test]
        public void A_new_player_has_nothing_to_claim_and_toward_shows_progress()
        {
            var f = NewPlayer();
            f.Flair.Wins = 5; // halfway to the violet underglow (10 wins)
            f.Finishers.Add(new FinisherRecord { Weapon = WeaponType.SledgeHammer, Landed = 2 });
            var sets = Collection.All(f);
            Assert.That(Collection.Claimable(sets, new HashSet<string>()), Is.Empty);
            var violet = sets.First(s => s.Set == Collection.Set.Glows).Entries.First(e => e.Id == "violet");
            Assert.That(violet.Have, Is.False);
            Assert.That(violet.Toward, Is.EqualTo(0.5f).Within(0.001f));
            var hammer = sets.First(s => s.Set == Collection.Set.Moves).Entries.First(e => e.Id == "SledgeHammer");
            Assert.That(hammer.Toward, Is.EqualTo(2f / Finishers.UnlockAt).Within(0.001f));
        }

        [Test]
        public void Half_a_set_then_the_whole_set_pay_once_each()
        {
            var f = NewPlayer();
            f.Robots = GameData.Robots.Take(4).Select(r => r.Id).ToList();
            var claimed = new HashSet<string>();
            var sets = Collection.All(f);
            Assert.That(Collection.Claimable(sets, claimed), Is.EqualTo(new[] { "robots.half" }));
            Assert.That(Collection.Claim("robots.full", sets, claimed, out _), Is.False, "not reached");
            Assert.That(Collection.Claim("robots.half", sets, claimed, out var prize), Is.True);
            Assert.That(prize.Coins, Is.EqualTo(Collection.HalfPrize.Coins));
            Assert.That(Collection.Claim("robots.half", sets, claimed, out _), Is.False, "paid once");
            Assert.That(Collection.Claimable(sets, claimed), Is.Empty);

            f.Robots = GameData.Robots.Select(r => r.Id).ToList();
            sets = Collection.All(f);
            Assert.That(Collection.Claimable(sets, claimed), Is.EqualTo(new[] { "robots.full" }));
            Assert.That(Collection.Claim("robots.full", sets, claimed, out prize), Is.True);
            Assert.That(prize.SpecialCash, Is.EqualTo(Collection.SetPrize.SpecialCash));
            Assert.That(Collection.Claimable(sets, claimed), Is.Empty);
        }

        [Test]
        public void A_set_won_whole_at_once_offers_both_its_milestones()
        {
            var f = NewPlayer();
            f.Trophies = GameData.Robots.Select(r => r.Id).ToList();
            var c = Collection.Claimable(Collection.All(f), new HashSet<string>());
            Assert.That(c, Is.EqualTo(new[] { "trophies.half", "trophies.full" }));
        }

        [Test]
        public void The_whole_book_pays_once_more_and_then_nothing_is_left()
        {
            var sets = Collection.All(Everything());
            var (have, total) = Collection.Totals(sets);
            Assert.That(have, Is.EqualTo(total));
            var claimed = new HashSet<string>();
            var all = Collection.Claimable(sets, claimed);
            Assert.That(all.Count, Is.EqualTo(Collection.Sets.Length * 2 + 1));
            Assert.That(all.Last(), Is.EqualTo(Collection.Book));
            long coins = 0, cash = 0;
            foreach (var key in all)
            {
                Assert.That(Collection.Claim(key, sets, claimed, out var p), Is.True, key);
                coins += p.Coins;
                cash += p.SpecialCash;
            }
            Assert.That(coins, Is.EqualTo(7 * Collection.HalfPrize.Coins + 7 * Collection.SetPrize.Coins + Collection.BookPrize.Coins));
            Assert.That(cash, Is.EqualTo(7 * Collection.SetPrize.SpecialCash + Collection.BookPrize.SpecialCash));
            Assert.That(Collection.Claimable(sets, claimed), Is.Empty);
            Assert.That(Collection.SetOf("flags.full"), Is.EqualTo(Collection.Set.Flags));
            Assert.That(Collection.SetOf(Collection.Book), Is.Null);
        }
    }
}
