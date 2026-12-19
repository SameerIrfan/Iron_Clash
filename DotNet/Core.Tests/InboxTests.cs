using System.Collections.Generic;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>The inbox (Appendix A, 7h).</summary>
    [TestFixture]
    public class InboxTests
    {
        [Test]
        public void ALetterIsSentOnceEvenAfterItIsGone()
        {
            var box = new List<Letter>();
            var sent = new HashSet<string>();
            Assert.That(Inbox.Send(box, sent, Inbox.Welcome(100)), Is.True);
            Assert.That(Inbox.Send(box, sent, Inbox.Welcome(200)), Is.False);
            box.Clear();
            Assert.That(Inbox.Send(box, sent, Inbox.Welcome(300)), Is.False, "deleted letters do not come back");
            Assert.That(Inbox.Send(box, sent, Inbox.Week(2900, "brawler_bolt", 400)), Is.True);
            Assert.That(Inbox.Send(box, sent, Inbox.Week(2901, "striker_dart", 500)), Is.True);
            Assert.That(box[0].Id, Is.EqualTo("week.2901"), "newest first");
        }

        [Test]
        public void WaitingCountsUnreadAndUnclaimed()
        {
            var box = new List<Letter>();
            var sent = new HashSet<string>();
            Inbox.Send(box, sent, Inbox.Welcome(1));
            Inbox.Send(box, sent, Inbox.Rival("hal", false, "brawler_bolt", 2));
            Assert.That(Inbox.Waiting(box), Is.EqualTo(2));
            Inbox.Find(box, "rival.hal.lost").Read = true;
            Inbox.Find(box, "welcome").Read = true;
            Assert.That(Inbox.Waiting(box), Is.EqualTo(1), "read, but its gift is still there");
            Assert.That(Inbox.Claim(box, "welcome", out var gift), Is.True);
            Assert.That(gift.Currency, Is.EqualTo(Currency.Coins));
            Assert.That(gift.Amount, Is.EqualTo(Inbox.WelcomeCoins));
            Assert.That(Inbox.Waiting(box), Is.EqualTo(0));
            Assert.That(Inbox.Claim(box, "welcome", out _), Is.False, "a gift is paid once");
            Assert.That(Inbox.Claim(box, "rival.hal.lost", out _), Is.False, "a rival's letter has no gift");
        }

        [Test]
        public void OldReadLettersGoButGiftsStay()
        {
            var box = new List<Letter>();
            var sent = new HashSet<string>();
            Inbox.Send(box, sent, Inbox.Welcome(0)); // a gift, never claimed
            box[0].Read = true;
            for (int i = 0; i < Inbox.Kept + 10; i++)
            {
                Inbox.Send(box, sent, Inbox.Rival("r" + i, i % 2 == 0, "brawler_bolt", i + 1));
                box[0].Read = true;
            }
            Assert.That(box.Count, Is.EqualTo(Inbox.Kept));
            Assert.That(Inbox.Find(box, "welcome"), Is.Not.Null, "an unclaimed gift is kept");
        }

        [Test]
        public void ARivalWritesAfterTheFirstWinAndTheFirstLossOnly()
        {
            Assert.That(Inbox.RivalWrites(1, 0, true, false), Is.True);
            Assert.That(Inbox.RivalWrites(2, 0, true, false), Is.False);
            Assert.That(Inbox.RivalWrites(3, 1, false, false), Is.True);
            Assert.That(Inbox.RivalWrites(3, 2, false, false), Is.False);
            Assert.That(Inbox.RivalWrites(0, 0, false, true), Is.False, "a draw writes nothing");
            Assert.That(Inbox.Rival("vex", true, "striker_dart", 0).Id, Is.EqualTo("rival.vex.won"));
            Assert.That(Inbox.Rival("vex", false, "striker_dart", 0).Kind, Is.EqualTo("rival_lost"));
        }
    }
}
