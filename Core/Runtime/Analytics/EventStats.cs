using System.Collections.Generic;
using System.Linq;

namespace IronClash.Core.Analytics
{
    /// <summary>
    /// Adds up the events of one or more players (one event file each) into what the dashboard shows (DotNet/StatsReport).
    /// </summary>
    public sealed class EventStats
    {
        public sealed class Tally
        {
            public int Matches, Wins, Draws, Left;
            /// <summary>Wins over decided matches; -1 when there were none.</summary>
            public double WinRate => Matches - Draws == 0 ? -1.0 : Wins / (double)(Matches - Draws);
        }

        /// <summary>Steps in order, each counted once a player.</summary>
        public static readonly string[] FunnelSteps =
        {
            "Opened the game", "Started the First Fight", "Finished the First Fight", "Chose a name",
            "Played a match", "Played 5 matches", "Came back the next day", "Came back on day 7",
        };

        public int Players, Sessions, Matches;
        public readonly int[] Funnel = new int[FunnelSteps.Length];
        /// <summary>Time between a session's first and last event: what the player was doing after the last one is not seen.</summary>
        public double PlaySeconds;
        public readonly List<double> MatchSeconds = new List<double>();
        public readonly SortedDictionary<string, Tally> Robots = new SortedDictionary<string, Tally>(), Arenas = new SortedDictionary<string, Tally>();
        /// <summary>How matches ended: the reason and, for knockouts, the Final Blow rating.</summary>
        public readonly Dictionary<string, int> Endings = new Dictionary<string, int>(), FinalBlows = new Dictionary<string, int>();
        public readonly Dictionary<string, long> Earned = new Dictionary<string, long>(), Spent = new Dictionary<string, long>();
        public readonly Dictionary<string, int> Actions = new Dictionary<string, int>();

        static void Count<T>(Dictionary<T, int> into, T key) => into[key] = into.TryGetValue(key, out int n) ? n + 1 : 1;
        static void Sum(Dictionary<string, long> into, string key, long amount) => into[key] = into.TryGetValue(key, out long n) ? n + amount : amount;

        static Tally Of(SortedDictionary<string, Tally> into, string key)
        {
            if (!into.TryGetValue(key, out var t)) into[key] = t = new Tally();
            return t;
        }

        /// <summary>Adds one player's events, in the order they were written.</summary>
        public void AddPlayer(IEnumerable<GameEvent> events)
        {
            var list = events.ToList();
            if (list.Count == 0) return;
            Players++;
            foreach (var session in list.GroupBy(e => e.Session))
            {
                Sessions++;
                PlaySeconds += System.Math.Max(0, session.Max(e => e.Time) - session.Min(e => e.Time));
            }

            int played = 0;
            foreach (var e in list)
                switch (e.Name)
                {
                    case "match_end":
                        played++;
                        Matches++;
                        MatchSeconds.Add(e.Number("seconds"));
                        Count(Endings, e.Get("reason"));
                        if (e.Get("reason") == "Destroyed") Count(FinalBlows, e.Get("final_blow"));
                        foreach (var t in new[] { Of(Robots, e.Get("robot")), Of(Arenas, e.Get("arena")) })
                        {
                            t.Matches++;
                            if (e.Get("result") == "win") t.Wins++;
                            else if (e.Get("result") == "draw") t.Draws++;
                        }
                        break;
                    case "match_left":
                        if (e.Get("mode") == "Training") break; // it never ends by itself: leaving is the way out
                        Of(Robots, e.Get("robot")).Left++;
                        Of(Arenas, e.Get("arena")).Left++;
                        break;
                    case "earn": if (e.Get("currency") == "Coins") Sum(Earned, e.Get("source"), (long)e.Number("amount")); break;
                    case "spend": if (e.Get("currency") == "Coins") Sum(Spent, e.Get("sink"), (long)e.Number("amount")); break;
                    case "upgrade": case "fuse": case "repair_start": case "robot_new": case "achievement":
                    case "part_fit": case "garage_buy": case "market_list": case "market_buy": case "market_sold": case "inventory_upgrade":
                        Count(Actions, e.Name); break;
                }

            long first = list.Min(e => e.Time);
            bool On(int day) => list.Any(e => e.Name == "session_start" && (e.Time - first) / 86400 == day);
            bool Has(string name) => list.Any(e => e.Name == name);
            var reached = new[]
            {
                true, Has("tutorial_start"), Has("tutorial_end"), Has("named"), played >= 1, played >= 5,
                On(1), On(7),
            };
            for (int i = 0; i < reached.Length; i++) if (reached[i]) Funnel[i]++;
        }
    }
}
