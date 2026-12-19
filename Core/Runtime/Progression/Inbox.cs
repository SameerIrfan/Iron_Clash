using System;
using System.Collections.Generic;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>A letter in the inbox. Its words are looked up by kind ("inbox.week.title"...), filled with <see cref="Args"/>.</summary>
    [Serializable]
    public sealed class Letter
    {
        /// <summary>Unique: the same letter is never sent twice ("welcome", "week.2919", "rival.hal.won").</summary>
        public string Id = "";
        public string Kind = "";
        /// <summary>Who wrote it: "chief" (the crew chief) or a rival's id.</summary>
        public string From = "";
        public long Time;
        public string[] Args = new string[0];
        /// <summary>A gift with the letter (Amount 0: none), claimed with a tap.</summary>
        public Currency GiftCurrency;
        public long GiftAmount;
        public bool Read, Claimed;

        public bool HasGift => GiftAmount > 0;
        public bool GiftWaiting => HasGift && !Claimed;
    }

    /// <summary>
    /// The inbox (README.md, Appendix A, 7h): letters from the crew chief (a welcome, what is new in the game, a brief at the
    /// start of each week) and from the named rivals (after the first loss to each, a taunt; after the first win over each,
    /// their grudging respect). Some carry a small gift. Nothing here asks for money, and nothing is lost by not reading.
    /// </summary>
    public static class Inbox
    {
        public const string Chief = "chief";
        /// <summary>Letters kept; past this the oldest read ones (with no gift waiting) go.</summary>
        public const int Kept = 30;
        /// <summary>Raised when a new "What's new" letter is written for a new version of the game.</summary>
        public const int NewsEdition = 1;

        public static long WelcomeCoins { get; internal set; } = 100;
        public static long NewsCoins { get; internal set; } = 100;
        public static long WeekCoins { get; internal set; } = 50;

        /// <summary>Puts a letter at the top of the box, unless one with its id was ever sent. True when it was added.</summary>
        public static bool Send(List<Letter> box, ICollection<string> sent, Letter letter)
        {
            if (letter == null || sent.Contains(letter.Id)) return false;
            sent.Add(letter.Id);
            box.Insert(0, letter);
            for (int i = box.Count - 1; i >= 0 && box.Count > Kept; i--)
                if (box[i].Read && !box[i].GiftWaiting) box.RemoveAt(i);
            return true;
        }

        /// <summary>Letters not yet read, or with a gift not yet claimed (Home's Inbox button shows the count).</summary>
        public static int Waiting(List<Letter> box)
        {
            int n = 0;
            foreach (var l in box) if (!l.Read || l.GiftWaiting) n++;
            return n;
        }

        public static Letter Find(List<Letter> box, string id) => box.Find(l => l.Id == id);

        /// <summary>Takes a letter's gift: false when there is none waiting.</summary>
        public static bool Claim(List<Letter> box, string id, out Reward gift)
        {
            gift = default;
            var l = Find(box, id);
            if (l == null || !l.GiftWaiting) return false;
            l.Claimed = true;
            l.Read = true;
            gift = new Reward { Currency = l.GiftCurrency, Amount = l.GiftAmount };
            return true;
        }

        static Letter Make(string id, string kind, string from, long now, Currency c = Currency.Coins, long gift = 0, params string[] args) =>
            new Letter { Id = id, Kind = kind, From = from, Time = now, Args = args, GiftCurrency = c, GiftAmount = gift };

        public static Letter Welcome(long now) => Make("welcome", "welcome", Chief, now, Currency.Coins, WelcomeCoins);

        public static Letter News(long now) => Make("news." + NewsEdition, "news" + NewsEdition, Chief, now, Currency.Coins, NewsCoins);

        /// <summary>The crew chief's brief for a new week: the week's Titan, by its robot's id.</summary>
        public static Letter Week(long week, string titanRobotId, long now) => Make("week." + week, "week", Chief, now, Currency.Coins, WeekCoins, titanRobotId);

        /// <summary>The crew chief on the weekend event that has started (README 7k), by the event's id. No gift: the event pays.</summary>
        public static Letter WeekendStarts(long week, string eventId, long now) => Make("weekend." + week, "weekend", Chief, now, Currency.Coins, 0, eventId);

        /// <summary>A rival writes once after the player's first loss to them, and once after the first win over them.</summary>
        public static Letter Rival(string rivalId, bool won, string robotId, long now) =>
            Make("rival." + rivalId + (won ? ".won" : ".lost"), won ? "rival_won" : "rival_lost", rivalId, now, Currency.Coins, 0, robotId);

        /// <summary>Whether the rival letter is due after a fight: the first win over them or the first loss to them.</summary>
        public static bool RivalWrites(int winsAfter, int lossesAfter, bool won, bool draw) =>
            !draw && (won ? winsAfter == 1 : lossesAfter == 1);
    }
}
