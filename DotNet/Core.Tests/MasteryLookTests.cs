using System;
using IronClash.Core.Matchmaking;
using IronClash.Core.Net;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Mastery badges and mastery finishes (README Appendix A, 7b): shown, never bought, never power.</summary>
    public class MasteryLookTests
    {
        [Test]
        public void Each_title_has_its_badge()
        {
            int[] tiers = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 6 };
            for (int rank = 0; rank <= Mastery.MaxRank; rank++) Assert.That(Mastery.Tier(rank), Is.EqualTo(tiers[rank]), "rank " + rank);
        }

        [Test]
        public void A_mastery_finish_shows_only_on_a_robot_mastered_that_far()
        {
            var paint = new Customisation { FinishId = "chrome" };
            Assert.That(Cosmetics.ForFight(paint, 9).FinishId, Is.EqualTo("satin"));
            Assert.That(Cosmetics.ForFight(paint, 10).FinishId, Is.EqualTo("chrome"));
            Assert.That(Cosmetics.ForFight(new Customisation { FinishId = "candy" }, 4).FinishId, Is.EqualTo("satin"));
            Assert.That(Cosmetics.ForFight(new Customisation { FinishId = "candy" }, 5).FinishId, Is.EqualTo("candy"));
            Assert.That(Cosmetics.ForFight(new Customisation { FinishId = "matte" }, 0).FinishId, Is.EqualTo("matte"));
            Assert.That(Cosmetics.ForFight(paint, 99).MasteryRank, Is.EqualTo(Mastery.MaxRank));
            Assert.That(paint.MasteryRank, Is.EqualTo(0), "the saved paint is left as it was");
            Assert.That(Cosmetics.Clean(paint).FinishId, Is.EqualTo("chrome"), "the paint shop keeps the choice for when it is earned");
        }

        [Test]
        public void The_rank_crosses_the_wire_and_an_unearned_finish_is_refused()
        {
            var w = new ByteWriter();
            Cosmetics.Write(w, Cosmetics.ForFight(new Customisation { FinishId = "candy" }, 6));
            var back = Cosmetics.Read(new ByteReader(w.ToArray()));
            Assert.That(back.MasteryRank, Is.EqualTo(6));
            Assert.That(back.FinishId, Is.EqualTo("candy"));

            // Written without the rank for it, the finish goes as satin
            w = new ByteWriter();
            Cosmetics.Write(w, new Customisation { FinishId = "chrome", MasteryRank = 3 });
            Assert.That(Cosmetics.Read(new ByteReader(w.ToArray())).FinishId, Is.EqualTo("satin"));

            // A packet that claims chrome at rank 3 is refused
            var bytes = w.ToArray();
            bytes[2] = (byte)Array.IndexOf(Cosmetics.Finishes, "chrome");
            var r = new ByteReader(bytes);
            Cosmetics.Read(r);
            Assert.That(r.Ok, Is.False);
            // and so is a rank past the top
            bytes = w.ToArray();
            bytes[bytes.Length - 1] = Mastery.MaxRank + 1;
            r = new ByteReader(bytes);
            Cosmetics.Read(r);
            Assert.That(r.Ok, Is.False);
        }

        [Test]
        public void The_rank_is_never_saved_with_the_paint()
        {
            var f = typeof(Customisation).GetField(nameof(Customisation.MasteryRank));
            Assert.That(f.IsDefined(typeof(NonSerializedAttribute), false), Is.True);
            Assert.That(new Customisation { MasteryRank = 7 }.Clone().MasteryRank, Is.EqualTo(7), "but a copy for a fight keeps it");
        }

        [Test]
        public void Bots_show_ranks_up_to_Veteran_and_rivals_are_seasoned()
        {
            var rnd = new Random(5);
            int ranked = 0;
            for (int i = 0; i < 400; i++)
            {
                var c = Cosmetics.Random(rnd.Next);
                Assert.That(c.MasteryRank, Is.InRange(0, 6));
                Assert.That(Cosmetics.FinishRank(c.FinishId), Is.LessThanOrEqualTo(c.MasteryRank), c.FinishId);
                if (c.MasteryRank > 0) ranked++;
            }
            Assert.That(ranked, Is.InRange(150, 250), "about half");
            foreach (var rival in Rivals.All)
            {
                Assert.That(rival.Paint.MasteryRank, Is.InRange(4, Mastery.MaxRank), rival.Id);
                Assert.That(Cosmetics.FinishRank(rival.Paint.FinishId), Is.LessThanOrEqualTo(rival.Paint.MasteryRank), rival.Id);
            }
        }
    }
}
