using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Analytics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class AnalyticsTests
    {
        readonly List<string> _lines = new List<string>();
        readonly List<string> _refused = new List<string>();
        long _time;

        EventLog Log(long session = 5)
        {
            var log = new EventLog(session, () => _time, _lines.Add);
            log.Refused += _refused.Add;
            return log;
        }

        [SetUp]
        public void Clear()
        {
            _lines.Clear();
            _refused.Clear();
            _time = 1000;
        }

        [Test]
        public void An_event_survives_the_file()
        {
            Assert.That(Log().Track("earn", ("currency", "Coins"), ("amount", 120L), ("source", "match")));
            var e = GameEvent.Parse(_lines.Single());
            Assert.That((e.Name, e.Time, e.Session, e.Get("currency"), e.Number("amount")), Is.EqualTo(("earn", 1000L, 5L, "Coins", 120.0)));
        }

        [Test]
        public void Decimals_are_written_the_same_in_every_country()
        {
            var old = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Log().Track("repair_start", ("robot", "brawler_bolt"), ("condition", 0.456f), ("areas", 31));
                Assert.That(GameEvent.Parse(_lines.Single()).Number("condition"), Is.EqualTo(0.46).Within(1e-9));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = old; }
        }

        [Test]
        public void Unknown_events_and_fields_are_refused()
        {
            var log = Log();
            Assert.That(log.Track("player_name", ("name", "Sam")), Is.False);
            Assert.That(log.Track("named", ("name", "Sam")), Is.False);
            Assert.That(log.Track("earn", ("currency", "Coins")), Is.False, "fields missing");
            Assert.That(log.Track("robot_new", ("robot", null)), Is.False);
            Assert.That(_lines, Is.Empty);
            Assert.That(_refused, Has.Count.EqualTo(4));
        }

        [Test]
        public void Only_ids_and_numbers_are_recorded()
        {
            var log = Log();
            foreach (var bad in new[] { "two words", "a@b.c", "x\",\"y\":\"z", "naïve", "a,b", "{", "a:b" })
                Assert.That(log.Track("achievement", ("id", bad)), Is.False, bad);
            Assert.That(_lines, Is.Empty);
        }

        [Test]
        public void A_line_cut_short_is_skipped()
        {
            Log().Track("robot_new", ("robot", "striker_dart"));
            for (int n = 0; n < _lines[0].Length; n++) Assert.That(GameEvent.Parse(_lines[0].Substring(0, n)), Is.Null);
            Assert.That(GameEvent.Parse("{\"event\":\"robot_new\",\"time\":x}"), Is.Null);
            Assert.That(GameEvent.Parse(null), Is.Null);
        }

        static GameEvent E(string name, long time, long session, params (string, string)[] data)
        {
            var e = new GameEvent { Name = name, Time = time, Session = session };
            foreach (var (k, v) in data) e.Data[k] = v;
            return e;
        }

        static GameEvent Match(long time, long session, string robot, string result, string reason = "Destroyed", string blow = "Perfect") =>
            E("match_end", time, session, ("mode", "QuickMatch"), ("robot", robot), ("level", "0"), ("opponent", "jugg_anvil"), ("arena", "scrap_yard"), ("online", "0"),
                ("result", result), ("reason", reason), ("final_blow", blow), ("seconds", "60"), ("health", "0.5"), ("foe_health", "0"));

        [Test]
        public void Outcomes_money_and_the_funnel_add_up()
        {
            const long day = 86400;
            var s = new EventStats();
            s.AddPlayer(new[]
            {
                E("session_start", 0, 1), E("first_open", 0, 1), E("tutorial_start", 5, 1), E("tutorial_end", 65, 1), E("named", 80, 1),
                Match(200, 1, "brawler_bolt", "win"), Match(300, 1, "brawler_bolt", "loss", "Timeout", "None"), Match(400, 1, "brawler_bolt", "draw", "Draw", "None"),
                E("earn", 200, 1, ("currency", "Coins"), ("amount", "120"), ("source", "match")),
                E("earn", 300, 1, ("currency", "Coins"), ("amount", "40"), ("source", "match")),
                E("earn", 300, 1, ("currency", "WeaponCores"), ("amount", "1"), ("source", "daily")),
                E("spend", 310, 1, ("currency", "Coins"), ("amount", "60"), ("sink", "repair")),
                E("session_start", day + 100, 2), Match(day + 200, 2, "striker_dart", "win"), E("session_start", 7 * day + 50, 3),
                E("match_left", 7 * day + 60, 3, ("mode", "Training"), ("robot", "striker_dart"), ("arena", "scrap_yard")),
                E("match_left", 7 * day + 90, 3, ("robot", "striker_dart"), ("arena", "scrap_yard")),
            });
            s.AddPlayer(new[] { E("session_start", 0, 9), E("first_open", 0, 9), E("tutorial_start", 4, 9) });
            s.AddPlayer(new GameEvent[0]);

            Assert.That((s.Players, s.Sessions, s.Matches), Is.EqualTo((2, 4, 4)));
            Assert.That(s.Funnel, Is.EqualTo(new[] { 2, 2, 1, 1, 1, 0, 1, 1 }));
            var bolt = s.Robots["brawler_bolt"];
            Assert.That((bolt.Matches, bolt.Wins, bolt.Draws, bolt.WinRate), Is.EqualTo((3, 1, 1, 0.5)));
            Assert.That(s.Robots["striker_dart"].Left, Is.EqualTo(1));
            Assert.That(s.Arenas["scrap_yard"].Matches, Is.EqualTo(4));
            Assert.That(s.Earned["match"], Is.EqualTo(160));
            Assert.That(s.Earned.ContainsKey("daily"), Is.False, "coins only");
            Assert.That(s.Spent["repair"], Is.EqualTo(60));
            Assert.That(s.Endings["Destroyed"], Is.EqualTo(2));
            Assert.That(s.FinalBlows["Perfect"], Is.EqualTo(2));
            Assert.That(s.PlaySeconds, Is.EqualTo(400 + 100 + 40 + 4));
        }
    }
}
