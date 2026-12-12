using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using IronClash.Core.Analytics;
using IronClash.Core.Data;

namespace IronClash.StatsReport
{
    /// <summary>Event files in, one dashboard page out (no scripts or pictures from elsewhere, so it opens anywhere).</summary>
    static class Program
    {
        static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            if (args.Length < 2)
            {
                Console.WriteLine("Use: StatsReport <page.html> <event file or folder> ...");
                return 2;
            }
            var files = args.Skip(1).SelectMany(a => Directory.Exists(a) ? Directory.GetFiles(a, "*events*.jsonl") : new[] { a }).Distinct().OrderBy(f => f).ToList();
            var stats = new EventStats();
            int events = 0, damaged = 0;
            foreach (var f in files)
            {
                var lines = File.ReadAllLines(f).Where(l => l.Trim() != "").ToList();
                var good = lines.Select(GameEvent.Parse).Where(e => e != null).ToList();
                events += good.Count;
                damaged += lines.Count - good.Count;
                stats.AddPlayer(good);
            }
            if (events == 0)
            {
                Console.WriteLine("No events found in " + (files.Count == 0 ? "no files" : string.Join(", ", files)));
                return 1;
            }
            File.WriteAllText(args[0], Page(stats, files.Count, events, damaged));
            Console.WriteLine($"{events} events of {stats.Players} players ({damaged} damaged lines skipped) -> {Path.GetFullPath(args[0])}");
            return 0;
        }

        // ---------------------------------------------------------------- the page

        static string H(string s) => WebUtility.HtmlEncode(s);
        static string N(double v) => v.ToString("N0");
        static string Time(double s) => s >= 3600 ? $"{s / 3600:0.0} h" : s >= 60 ? $"{s / 60:0.0} min" : $"{s:0} s";
        static string RobotName(string id) => GameData.Robots.FirstOrDefault(r => r.Id == id)?.Name ?? id;
        static string Words(string id) => id == "" ? "?" : char.ToUpperInvariant(id[0]) + id.Substring(1).Replace('_', ' ');

        static string Page(EventStats s, int files, int events, int damaged)
        {
            var b = new StringBuilder();
            b.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>IRON CLASH statistics</title><style>")
                .Append(Style).Append("</style></head><body class=\"viz-root\"><main><h1>IRON CLASH statistics</h1><p class=\"sub\">")
                .Append($"{N(events)} events from {files} player file{(files == 1 ? "" : "s")}{(damaged > 0 ? $", {damaged} damaged lines skipped" : "")}. Made {DateTime.UtcNow:d MMM yyyy HH:mm} UTC.</p>");

            b.Append("<div class=\"tiles\">");
            Tile(b, "Players", N(s.Players));
            Tile(b, "Sessions", N(s.Sessions));
            Tile(b, "Matches finished", N(s.Matches));
            Tile(b, "Time played", Time(s.PlaySeconds));
            Tile(b, "Usual match", s.MatchSeconds.Count == 0 ? "–" : Time(Median(s.MatchSeconds)));
            b.Append("</div>");

            Bars(b, "How far players get", "Players reaching each step. Days are whole days after the first event.", "Step", "Players",
                EventStats.FunnelSteps.Select((n, i) => (n, (double)s.Funnel[i], s.Players == 0 ? "" : $"{100.0 * s.Funnel[i] / s.Players:0}%")).ToList(), "Share");
            Rates(b, "Robots", "Win rate of the player's robot; draws left out. Few matches say little.", "Robot", s.Robots.Select(r => (RobotName(r.Key), r.Value)).ToList());
            Rates(b, "Arenas", "Win rate of the player.", "Arena", s.Arenas.Select(r => (Words(r.Key), r.Value)).ToList());
            Bars(b, "How matches end", null, "Ending", "Matches", Sorted(s.Endings.ToDictionary(e => e.Key, e => (double)e.Value)), "Share");
            Bars(b, "Final Blows", "Rating of the knockouts.", "Rating", "Matches", Sorted(s.FinalBlows.ToDictionary(e => e.Key, e => (double)e.Value)), "Share");
            Bars(b, "Match length", "Finished matches by fight time.", "Length", "Matches", Lengths(s.MatchSeconds), "Share");
            Bars(b, "Coins earned", "Where they came from.", "Source", "Coins", Sorted(s.Earned.ToDictionary(e => e.Key, e => (double)e.Value)), "Share");
            Bars(b, "Coins spent", "What on.", "Sink", "Coins", Sorted(s.Spent.ToDictionary(e => e.Key, e => (double)e.Value)), "Share");
            Bars(b, "What players do", "Times done by everyone together.", "Action", "Times", Sorted(s.Actions.ToDictionary(e => e.Key, e => (double)e.Value), share: false), null);
            return b.Append("</main></body></html>").ToString();
        }

        static double Median(List<double> v)
        {
            var o = v.OrderBy(x => x).ToList();
            return o.Count % 2 == 1 ? o[o.Count / 2] : (o[o.Count / 2 - 1] + o[o.Count / 2]) / 2.0;
        }

        static List<(string, double, string)> Sorted(Dictionary<string, double> from, bool share = true)
        {
            double total = from.Values.Sum();
            return from.OrderByDescending(e => e.Value).Select(e => (Words(e.Key), e.Value, share && total > 0 ? $"{100.0 * e.Value / total:0}%" : "")).ToList();
        }

        static List<(string, double, string)> Lengths(List<double> seconds)
        {
            var rows = new List<(string, double, string)>();
            if (seconds.Count == 0) return rows;
            for (int from = 0; from < 120; from += 20)
            {
                int n = seconds.Count(x => x >= from && (x < from + 20 || from == 100));
                rows.Add((from == 100 ? "100 s and over" : $"{from}–{from + 20} s", n, $"{100.0 * n / seconds.Count:0}%"));
            }
            return rows;
        }

        static void Tile(StringBuilder b, string label, string value) => b.Append($"<div class=\"tile\"><span>{label}</span><strong>{value}</strong></div>");

        static void Open(StringBuilder b, string title, string note)
        {
            b.Append($"<section><h2>{H(title)}</h2>");
            if (note != null) b.Append($"<p class=\"sub\">{H(note)}</p>");
        }

        /// <summary>A bar chart that is also its own table: name, bar, value.</summary>
        static void Bars(StringBuilder b, string title, string note, string name, string unit, List<(string name, double value, string share)> rows, string share)
        {
            Open(b, title, note);
            if (rows.Count == 0) { b.Append("<p class=\"sub\">Nothing recorded yet.</p></section>"); return; }
            double top = Math.Max(1.0, rows.Max(r => r.value));
            b.Append($"<table><thead><tr><th>{name}</th><th class=\"plot\"></th><th class=\"num\">{unit}</th>{(share != null ? $"<th class=\"num\">{share}</th>" : "")}</tr></thead><tbody>");
            foreach (var r in rows)
                b.Append($"<tr title=\"{H(r.name)}: {N(r.value)} {unit.ToLowerInvariant()}{(r.share != "" ? ", " + r.share : "")}\"><td>{H(r.name)}</td><td class=\"plot\">{Bar(r.value / top)}</td><td class=\"num\">{N(r.value)}</td>{(share != null ? $"<td class=\"num dim\">{r.share}</td>" : "")}</tr>");
            b.Append("</tbody></table></section>");
        }

        static string Bar(double fraction) => fraction <= 0 ? "" : $"<i style=\"width:{100 * fraction:0.0}%\"></i>";

        static void Rates(StringBuilder b, string title, string note, string name, List<(string name, EventStats.Tally t)> rows)
        {
            Open(b, title, note);
            if (rows.Count == 0) { b.Append("<p class=\"sub\">Nothing recorded yet.</p></section>"); return; }
            b.Append($"<table><thead><tr><th>{name}</th><th class=\"plot\">Win rate, 0 to 100% (line at 50%)</th><th class=\"num\">Win rate</th><th class=\"num\">Matches</th><th class=\"num\">Left early</th></tr></thead><tbody>");
            foreach (var (n, t) in rows.OrderByDescending(r => r.t.Matches))
            {
                string rate = t.WinRate < 0 ? "–" : $"{100 * t.WinRate:0}%";
                b.Append($"<tr title=\"{H(n)}: {t.Wins} wins, {t.Draws} draws in {t.Matches} matches\"><td>{H(n)}</td><td class=\"plot half\">{Bar(Math.Max(0, t.WinRate))}</td><td class=\"num\">{rate}</td><td class=\"num dim\">{N(t.Matches)}</td><td class=\"num dim\">{N(t.Left)}</td></tr>");
            }
            b.Append("</tbody></table></section>");
        }

        const string Style = @"
.viz-root{color-scheme:light;--page:#f5f5f4;--surface:#ffffff;--text:#191919;--dim:#666666;--line:#e4e4e2;--series:#257de0}
@media (prefers-color-scheme:dark){.viz-root{color-scheme:dark;--page:#101010;--surface:#191919;--text:#efefef;--dim:#9c9c9c;--line:#2e2e2e;--series:#338ced}}
*{box-sizing:border-box}
body{margin:0;background:var(--page);color:var(--text);font:15px/1.45 system-ui,'Segoe UI',Roboto,sans-serif}
main{max-width:1180px;margin:0 auto;padding:32px 20px 60px;display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,460px),1fr));gap:16px}
h1{font-size:26px;margin:0;grid-column:1/-1}
main>.sub{grid-column:1/-1;margin:-10px 0 0}
h2{font-size:17px;margin:0}
.sub{color:var(--dim);margin:2px 0 0;font-size:13px}
.tiles{grid-column:1/-1;display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:16px}
.tile,section{background:var(--surface);border:1px solid var(--line);border-radius:10px;padding:16px 18px}
.tile span{display:block;color:var(--dim);font-size:13px}
.tile strong{font-size:26px;font-weight:600}
section{overflow-x:auto}
table{border-collapse:collapse;width:100%;margin-top:10px;font-size:14px}
th{font-weight:500;color:var(--dim);text-align:left;font-size:12px;padding:0 8px 6px 0}
td{padding:5px 8px 5px 0;border-top:1px solid var(--line);white-space:nowrap}
.plot{width:50%;min-width:110px}
td.plot{border-left:1px solid var(--dim);padding-left:0}
td.plot i{display:block;height:14px;min-width:2px;background:var(--series);border-radius:0 4px 4px 0}
td.half{background:linear-gradient(var(--dim),var(--dim)) calc(50% - 4px) 0/1px 100% no-repeat}
.num{text-align:right;font-variant-numeric:tabular-nums}
.dim{color:var(--dim)}
tbody tr:hover td{background-color:color-mix(in srgb,var(--series) 8%,transparent)}
";
    }
}
