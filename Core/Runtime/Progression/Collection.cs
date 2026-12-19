using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>
    /// The Collection book (Appendix A, 7f): everything in the game that is earned by playing, in seven sets (horns since 17 Dec 2026). Half a set and a
    /// whole set each pay once, when the player claims it; the whole book pays once more. Nothing in it is for sale: robots are
    /// bought with coins earned in fights, everything else is earned outright.
    /// </summary>
    public static class Collection
    {
        public enum Set { Robots, Glows, Trails, Flags, Moves, Trophies, Horns }

        public static readonly Set[] Sets = { Set.Robots, Set.Glows, Set.Trails, Set.Flags, Set.Horns, Set.Moves, Set.Trophies };

        /// <summary>What the player has, for working out the sets.</summary>
        public sealed class Facts
        {
            /// <summary>Robot ids owned.</summary>
            public ICollection<string> Robots = Array.Empty<string>();
            public Flair.Progress Flair;
            public List<FinisherRecord> Finishers;
            /// <summary>Robot ids whose Titan the player has beaten (Boss Brawl trophies).</summary>
            public ICollection<string> Trophies = Array.Empty<string>();
        }

        /// <summary>One entry of a set: its id (a robot, flair or weapon id), whether it is had, and how far toward it (0..1).</summary>
        public readonly struct Entry
        {
            public readonly string Id;
            public readonly bool Have;
            public readonly float Toward;
            public Entry(string id, bool have, float toward) { Id = id; Have = have; Toward = have ? 1f : toward; }
        }

        public sealed class SetState
        {
            public Set Set;
            public List<Entry> Entries = new List<Entry>();
            public int Have, Total;
            public int Half => (Total + 1) / 2;
            public bool HalfDone => Have >= Half;
            public bool Done => Have >= Total;
        }

        /// <summary>A milestone's prize: coins, and special cash for a whole set or the whole book.</summary>
        public readonly struct Prize
        {
            public readonly int Coins, SpecialCash;
            public Prize(int coins, int cash) { Coins = coins; SpecialCash = cash; }
        }

        public static readonly Prize HalfPrize = new Prize(150, 0);
        public static readonly Prize SetPrize = new Prize(400, 10);
        public static readonly Prize BookPrize = new Prize(1000, 40);
        public const string Book = "book";

        /// <summary>A milestone's key in the save: "glows.half", "glows.full", or "book".</summary>
        public static string Key(Set set, bool full) => set.ToString().ToLowerInvariant() + (full ? ".full" : ".half");

        public static SetState Of(Set set, Facts f)
        {
            var s = new SetState { Set = set };
            switch (set)
            {
                case Set.Robots:
                    foreach (var r in GameData.Robots) s.Entries.Add(new Entry(r.Id, f.Robots.Contains(r.Id), 0f));
                    break;
                case Set.Glows: AddFlair(s, Flair.Glows, f.Flair); break;
                case Set.Trails: AddFlair(s, Flair.Trails, f.Flair); break;
                case Set.Flags: AddFlair(s, Flair.Flags, f.Flair); break;
                case Set.Horns: AddFlair(s, Flair.Horns, f.Flair); break;
                case Set.Moves:
                    foreach (var w in Finishers.Weapons)
                        s.Entries.Add(new Entry(w.ToString(), Finishers.Unlocked(f.Finishers, w), Math.Min(1f, Finishers.Landed(f.Finishers, w) / (float)Finishers.UnlockAt)));
                    break;
                case Set.Trophies:
                    foreach (var r in GameData.Robots) s.Entries.Add(new Entry(r.Id, f.Trophies.Contains(r.Id), 0f));
                    break;
            }
            s.Total = s.Entries.Count;
            foreach (var e in s.Entries) if (e.Have) s.Have++;
            return s;
        }

        static void AddFlair(SetState s, Flair.Item[] items, Flair.Progress p)
        {
            foreach (var i in items)
                if (i.Id != Flair.None) s.Entries.Add(new Entry(i.Id, Flair.Unlocked(i, p), Flair.Toward(i, p)));
        }

        public static List<SetState> All(Facts f)
        {
            var list = new List<SetState>();
            foreach (var set in Sets) list.Add(Of(set, f));
            return list;
        }

        /// <summary>Everything in the book had, out of everything in it.</summary>
        public static (int have, int total) Totals(List<SetState> sets)
        {
            int have = 0, total = 0;
            foreach (var s in sets) { have += s.Have; total += s.Total; }
            return (have, total);
        }

        /// <summary>The milestones reached and not yet claimed, in the book's order.</summary>
        public static List<string> Claimable(List<SetState> sets, ICollection<string> claimed)
        {
            var list = new List<string>();
            bool all = true;
            foreach (var s in sets)
            {
                if (s.HalfDone && !claimed.Contains(Key(s.Set, false))) list.Add(Key(s.Set, false));
                if (s.Done && !claimed.Contains(Key(s.Set, true))) list.Add(Key(s.Set, true));
                all &= s.Done;
            }
            if (all && !claimed.Contains(Book)) list.Add(Book);
            return list;
        }

        public static Prize PrizeFor(string key) => key == Book ? BookPrize : key.EndsWith(".full") ? SetPrize : HalfPrize;

        /// <summary>
        /// Claims a milestone: true, with its prize, when it is reached and not claimed before (it is then marked claimed);
        /// false otherwise, and nothing changes. Each milestone pays once, ever.
        /// </summary>
        public static bool Claim(string key, List<SetState> sets, ICollection<string> claimed, out Prize prize)
        {
            prize = default;
            if (key == null || !Claimable(sets, claimed).Contains(key)) return false;
            claimed.Add(key);
            prize = PrizeFor(key);
            return true;
        }

        /// <summary>The set a milestone key belongs to (null for the book).</summary>
        public static Set? SetOf(string key)
        {
            foreach (var s in Sets) if (key == Key(s, false) || key == Key(s, true)) return s;
            return null;
        }
    }
}
