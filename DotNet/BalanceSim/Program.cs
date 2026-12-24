using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IronClash.Core.Combat;
using IronClash.Core.Data;

namespace IronClash.BalanceSim
{
    /// <summary>
    /// Balance simulator (workflow Phase 1 "combat balance sheet", gate G3 check).
    ///
    /// 1. Roster matrix: every robot against every other with its own base weapon and no add-ons.
    /// 2. Add-on matrix: the same robot on both sides, each fitted with a different add-on. Isolates add-on strength,
    ///    the way the old weapon matrix isolated weapons. No add-on should be a must-have.
    /// 3. Hit zones: share of damage landing on the front, sides and rear, and how much shields soak.
    /// Every pairing is played from both starting sides, on both arenas, by Normal and Hard bots in an even rotation.
    /// Writes Docs/balance/balance-report.md and CSVs.
    ///
    ///   BalanceSim 20                       20 matches per side, arena and pairing
    ///   BalanceSim 20 --tuning my.txt out   try the balance numbers in a file; the report goes to the folder "out"
    ///   BalanceSim 4 --pairs                every pair of add-ons on the same robot against every other pair: pairs-report.md
    ///   BalanceSim 40 --power               is a Quick Match fair whatever is fitted: power-report.md
    ///   BalanceSim --numbers                list every number a tuning file can change
    /// </summary>
    public static class Program
    {
        sealed class Result
        {
            public int Winner;          // 0, 1 or -1 (draw)
            public WinReason Reason;
            public float FightSeconds;
            public float WinnerHealth;
            public double Front, Side, Rear, Soaked;
            public int Combos, Counters;
        }

        static readonly int MaxTicks = (int)((SimConstants.CountdownSeconds + SimConstants.MatchSeconds + SimConstants.FinalBlowSeconds + 1f) * SimConstants.TickRate);

        static Result Play(RobotLoadout a, RobotLoadout b, ArenaDef arena, uint seed, BotDifficulty d0, BotDifficulty d1)
        {
            var s = Simulation.CreateMatch(arena, a, b, seed);
            var bot0 = new BotBrain(0, d0, seed * 2654435761u);
            var bot1 = new BotBrain(1, d1, seed * 40503u + 7);
            var r = new Result();
            for (int t = 0; t < MaxTicks && !s.IsOver; t++)
            {
                Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                foreach (var e in s.Events)
                {
                    if (e.Type == SimEventType.Combo) { if (e.Zone == HitZone.Rear) r.Counters++; else r.Combos++; }
                    if (e.Type != SimEventType.WeaponHit && e.Type != SimEventType.ContinuousHit) continue;
                    double total = e.Amount + e.Absorbed;
                    if (e.Zone == HitZone.Front) r.Front += total; else if (e.Zone == HitZone.Side) r.Side += total; else r.Rear += total;
                    r.Soaked += e.Absorbed;
                }
            }
            r.Winner = s.Winner;
            r.Reason = s.Reason;
            r.FightSeconds = s.FightTime;
            r.WinnerHealth = s.Winner >= 0 ? s.Robots[s.Winner].HealthFraction : 0f;
            return r;
        }

        sealed class PairStats
        {
            public string A, B;
            public int WinsA, WinsB, Draws, Knockouts, Matches;
            public double FightSeconds, WinnerHealth, Front, Side, Rear, Soaked;
            public int Combos, Counters;
        }

        static string Key(RobotLoadout l) => l.Robot.Id + "+" + string.Join("+", l.AddOns.Select(x => x.Id));

        static PairStats RunPair(string nameA, string nameB, RobotLoadout a, RobotLoadout b, int perSide)
        {
            var ps = new PairStats { A = nameA, B = nameB };
            // Stable seed: string.GetHashCode is randomised per process, which made runs incomparable.
            uint seed = Fnv1a(Key(a) + "|" + Key(b));
            var mix = new[] { BotDifficulty.Hard, BotDifficulty.Normal };
            foreach (var arena in Arenas.All)
            {
                for (int i = 0; i < perSide; i++)
                {
                    // Mixed skill, rotated evenly: every pairing gets Hard/Hard, Hard/Normal, Normal/Hard and
                    // Normal/Normal equally often, and each side starts on each slot. Neither side gets an edge.
                    var dA = mix[i & 1];
                    var dB = mix[(i >> 1) & 1];
                    Tally(ps, Play(a, b, arena, seed + (uint)i * 2 + 1, dA, dB), aSlot: 0);
                    Tally(ps, Play(b, a, arena, seed + (uint)i * 2 + 2, dB, dA), aSlot: 1);
                }
            }
            return ps;
        }

        internal static int Winner(RobotLoadout a, RobotLoadout b, ArenaDef arena, uint seed, BotDifficulty d0, BotDifficulty d1) => Play(a, b, arena, seed, d0, d1).Winner;

        internal static uint Fnv1a(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) { h ^= c; h *= 16777619; }
            return h;
        }

        static void Tally(PairStats ps, Result r, int aSlot)
        {
            lock (ps)
            {
                ps.Matches++;
                ps.FightSeconds += r.FightSeconds;
                ps.WinnerHealth += r.WinnerHealth;
                ps.Front += r.Front; ps.Side += r.Side; ps.Rear += r.Rear; ps.Soaked += r.Soaked;
                ps.Combos += r.Combos; ps.Counters += r.Counters;
                if (r.Reason == WinReason.Destroyed) ps.Knockouts++;
                if (r.Winner < 0) ps.Draws++;
                else if (r.Winner == aSlot) ps.WinsA++;
                else ps.WinsB++;
            }
        }

        /// <summary>
        /// Two add-ons at a time: each robot fights itself with every pair it can carry against every other. A pair far below
        /// the rest is a trap for a player who likes the look of it; one far above is a must-have.
        /// </summary>
        static int Pairs(int perSide, string outDir)
        {
            var inv = CultureInfo.InvariantCulture;
            var addOns = GameData.AllAddOns().ToList();
            var jobs = new List<(RobotDef robot, AddOnDef[] a, AddOnDef[] b)>();
            foreach (var robot in GameData.Robots)
            {
                var can = addOns.Where(robot.CanMount).ToList();
                var sets = new List<AddOnDef[]>();
                for (int i = 0; i < can.Count; i++)
                    for (int j = i + 1; j < can.Count; j++) sets.Add(new[] { can[i], can[j] });
                for (int i = 0; i < sets.Count; i++)
                    for (int j = i + 1; j < sets.Count; j++) jobs.Add((robot, sets[i], sets[j]));
            }
            string Name(AddOnDef[] set) => string.Join(" + ", set.Select(x => x.Name));
            var played = new ConcurrentBag<(string robot, PairStats ps)>();
            Parallel.ForEach(jobs, j => played.Add((j.robot.Name, RunPair(Name(j.a), Name(j.b), RobotLoadout.For(j.robot, j.a), RobotLoadout.For(j.robot, j.b), perSide))));
            var rates = new Dictionary<(string robot, string pair), (double wins, int games)>();
            foreach (var (robot, ps) in played)
                foreach (var (pair, wins) in new[] { (ps.A, ps.WinsA + ps.Draws * 0.5), (ps.B, ps.WinsB + ps.Draws * 0.5) })
                {
                    rates.TryGetValue((robot, pair), out var t);
                    rates[(robot, pair)] = (t.wins + wins, t.games + ps.Matches);
                }
            var names = GameData.Robots.Select(r => r.Name).ToList();
            var md = new StringBuilder("# Add-on pairs\n\n");
            md.Append($"Generated {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", inv)} UTC by `DotNet/BalanceSim --pairs` from {played.Sum(p => p.ps.Matches).ToString("N0", inv)} AI matches: ");
            md.Append("each robot against itself, every pair of add-ons it can carry against every other pair. Win rates; a dash is a pair the robot cannot carry.\n\n");
            md.Append("| Pair | " + string.Join(" | ", names) + " | All |\n| --- |" + string.Concat(Enumerable.Repeat(" --- |", names.Count + 1)) + "\n");
            var rows = rates.GroupBy(r => r.Key.pair).Select(g => (pair: g.Key, all: g.Sum(x => x.Value.wins) / g.Sum(x => x.Value.games))).OrderByDescending(r => r.all);
            foreach (var (pair, all) in rows)
            {
                md.Append("| " + pair + " |");
                foreach (var n in names) md.Append(rates.TryGetValue((n, pair), out var t) ? $" {(t.wins / t.games * 100).ToString("0", inv)} % |" : " – |");
                md.Append($" **{(all * 100).ToString("0", inv)} %** |\n");
            }
            File.WriteAllText(Path.Combine(outDir, "pairs-report.md"), md.ToString());
            Console.Write(md);
            return 0;
        }

        public static int Main(string[] args)
        {
            int perSide = args.Length > 0 && int.TryParse(args[0], out var n) ? n : 10;
            if (args.Contains("--numbers")) { Console.Write(Tuning.Template()); return 0; }
            string repo = FindRepoRoot();
            string outDir = Path.Combine(repo, "Docs", "balance");
            int t = Array.IndexOf(args, "--tuning");
            if (t >= 0)
            {
                if (t + 2 >= args.Length) { Console.WriteLine("Use: --tuning <file> <report folder>"); return 2; }
                if (!Tuning.Apply(File.ReadAllText(args[t + 1]), out string problem)) { Console.WriteLine($"{args[t + 1]}: {problem}"); return 1; }
                outDir = args[t + 2]; // never over the real report
            }
            Directory.CreateDirectory(outDir);
            if (args.Contains("--rumble")) return RumbleSim.Run(perSide, outDir);
            if (args.Contains("--power")) return args.Contains("--fit") ? PowerSim.Fit(perSide, args.Contains("hard") ? BotDifficulty.Hard : args.Contains("normal") ? BotDifficulty.Normal : (BotDifficulty?)null) : PowerSim.Run(perSide, outDir);
            if (args.Contains("--pairs")) return Pairs(perSide, outDir);
            var started = DateTime.UtcNow;
            var robots = GameData.Robots.ToList();
            var addOns = GameData.AllAddOns().ToList();

            // ---- 1. Roster matrix: base weapons only ----
            var rosterPairs = new ConcurrentBag<PairStats>();
            var rjobs = new List<(RobotDef a, RobotDef b)>();
            foreach (var ra in robots)
                foreach (var rb in robots)
                    if (robots.IndexOf(ra) < robots.IndexOf(rb)) rjobs.Add((ra, rb));
            Parallel.ForEach(rjobs, j => rosterPairs.Add(RunPair(j.a.Name, j.b.Name, RobotLoadout.For(j.a), RobotLoadout.For(j.b), perSide)));
            var rosterMatrix = new Dictionary<(string, string), (double wins, int games)>();
            foreach (var p in rosterPairs)
            {
                Add(rosterMatrix, (p.A, p.B), p.WinsA + 0.5 * p.Draws, p.Matches);
                Add(rosterMatrix, (p.B, p.A), p.WinsB + 0.5 * p.Draws, p.Matches);
            }
            var rosterRate = robots.ToDictionary(r => r.Name, r =>
            {
                double w = 0; int g = 0;
                foreach (var o in robots)
                    if (o != r && rosterMatrix.TryGetValue((r.Name, o.Name), out var v)) { w += v.wins; g += v.games; }
                return w / Math.Max(1, g);
            });

            // ---- 2. Add-on matrix: same robot both sides, different add-on ----
            var addOnPairs = new ConcurrentBag<(string addOn, string robot, PairStats ps)>();
            var ajobs = new List<(RobotDef r, AddOnDef x, AddOnDef y)>();
            foreach (var r in robots)
                for (int i = 0; i < addOns.Count; i++)
                    for (int j = i + 1; j < addOns.Count; j++)
                        if (r.CanMount(addOns[i]) && r.CanMount(addOns[j])) ajobs.Add((r, addOns[i], addOns[j]));
            Parallel.ForEach(ajobs, j => addOnPairs.Add((j.x.Name, j.r.Name,
                RunPair(j.x.Name, j.y.Name, RobotLoadout.For(j.r, j.x), RobotLoadout.For(j.r, j.y), perSide))));
            var addOnMatrix = new Dictionary<(string, string), (double wins, int games)>();
            var addOnWins = addOns.ToDictionary(a => a.Name, _ => (wins: 0.0, games: 0));
            foreach (var (_, _, p) in addOnPairs)
            {
                double wa = p.WinsA + 0.5 * p.Draws, wb = p.WinsB + 0.5 * p.Draws;
                Add(addOnMatrix, (p.A, p.B), wa, p.Matches);
                Add(addOnMatrix, (p.B, p.A), wb, p.Matches);
                addOnWins[p.A] = (addOnWins[p.A].wins + wa, addOnWins[p.A].games + p.Matches);
                addOnWins[p.B] = (addOnWins[p.B].wins + wb, addOnWins[p.B].games + p.Matches);
            }

            // ---- 3. Hit zones ----
            var all = rosterPairs.Concat(addOnPairs.Select(x => x.ps)).ToList();
            double front = all.Sum(p => p.Front), side = all.Sum(p => p.Side), rear = all.Sum(p => p.Rear), total = Math.Max(1, front + side + rear);
            var shieldNames = new HashSet<string>(addOns.Where(a => a.Kind == AddOnKind.Shield).Select(a => a.Name));
            var shieldPairs = addOnPairs.Select(x => x.ps).Where(p => shieldNames.Contains(p.A) || shieldNames.Contains(p.B)).ToList();

            int rosterMatches = rosterPairs.Sum(p => p.Matches);
            double avgFight = rosterPairs.Sum(p => p.FightSeconds) / Math.Max(1, rosterMatches);
            double koRate = rosterPairs.Sum(p => p.Knockouts) / (double)Math.Max(1, rosterMatches);
            double winnerHealth = rosterPairs.Sum(p => p.WinnerHealth) / Math.Max(1, rosterMatches);

            // ---- Report ----
            var inv = CultureInfo.InvariantCulture;
            var md = new StringBuilder();
            int allMatches = all.Sum(p => p.Matches);
            md.AppendLine("# Balance report");
            md.AppendLine();
            md.AppendLine($"Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC by `DotNet/BalanceSim` from {allMatches:N0} AI matches (Normal and Hard mixed) " +
                          $"({perSide} per side, per arena, per pairing; {(DateTime.UtcNow - started).TotalSeconds:0} s).");
            md.AppendLine();
            md.AppendLine("Rules: each robot fights with its own base weapon; up to 2 add-ons (weapons or shields); damage depends on the zone hit " +
                          "(front, sides, rear) and a shield soaks part of the hits on its zone until it breaks.");
            md.AppendLine();
            md.AppendLine("Targets (workflow Phase 1 and gate G3): average fight 60–120 s; most fights end by knockout; robots of the same tier within 40–60% of each other; " +
                          "every add-on within 40–60% against the others on the same robot (no must-have).");
            md.AppendLine();
            md.AppendLine("## Summary");
            md.AppendLine();
            md.AppendLine($"- Average fight length (base loadouts): **{avgFight:0} s**");
            md.AppendLine($"- Fights ending by knockout: **{koRate:P0}**");
            md.AppendLine($"- Winner's remaining health: **{winnerHealth:P0}** on average (input to the economy model)");
            md.AppendLine($"- Damage by zone (all matches): front **{(front / total).ToString("P0", inv)}**, sides **{(side / total).ToString("P0", inv)}**, rear **{(rear / total).ToString("P0", inv)}**");
            if (shieldPairs.Count > 0)
            {
                double soaked = shieldPairs.Sum(p => p.Soaked), shieldTotal = Math.Max(1, shieldPairs.Sum(p => p.Front + p.Side + p.Rear));
                md.AppendLine($"- In matches with a shield fitted, shields soaked **{(soaked / shieldTotal).ToString("P0", inv)}** of all hit damage");
            }
            {
                // Combos: two weapons in quick succession, or a strike straight after a block (both robots together)
                var withWeapon = addOnPairs.Select(x => x.ps).Where(p => !shieldNames.Contains(p.A) && !shieldNames.Contains(p.B)).ToList();
                double minutes = Math.Max(1e-6, withWeapon.Sum(p => p.FightSeconds) / 60.0), shieldMinutes = Math.Max(1e-6, shieldPairs.Sum(p => p.FightSeconds) / 60.0);
                md.AppendLine($"- Combos a minute, both robots together: **{(withWeapon.Sum(p => p.Combos) / minutes).ToString("0.0", inv)}** with two add-on weapons; " +
                              $"counters **{(shieldPairs.Sum(p => p.Counters) / shieldMinutes).ToString("0.0", inv)}** with a shield fitted; none with base weapons only");
            }
            md.AppendLine();
            md.AppendLine("## Roster (base weapons, no add-ons)");
            md.AppendLine();
            md.AppendLine("| Robot | Tier | Base weapon | Win rate vs the roster |");
            md.AppendLine("| --- | --- | --- | --- |");
            foreach (var r in robots.OrderByDescending(r => rosterRate[r.Name]))
                md.AppendLine($"| {r.Name} | {r.Tier} | {GameData.BaseWeapon(r).Name} | {rosterRate[r.Name].ToString("P0", inv)} |");
            md.AppendLine();
            md.AppendLine("Row's win rate against column:");
            md.AppendLine();
            AppendMatrix(md, robots.Select(r => r.Name).ToList(), rosterMatrix, inv);
            md.AppendLine();
            md.AppendLine("## Add-ons (same robot both sides, one add-on each)");
            md.AppendLine();
            md.AppendLine("| Add-on | Kind | Win rate vs the other add-ons | Matches | Within 40–60%? |");
            md.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var a in addOns.OrderByDescending(a => addOnWins[a.Name].wins / Math.Max(1, addOnWins[a.Name].games)))
            {
                var v = addOnWins[a.Name];
                double rate = v.wins / Math.Max(1, v.games);
                md.AppendLine($"| {a.Name} | {a.Kind} | {rate.ToString("P0", inv)} | {v.games} | {(rate >= 0.4 && rate <= 0.6 ? "yes" : "**no**")} |");
            }
            md.AppendLine();
            md.AppendLine("Row's win rate against column:");
            md.AppendLine();
            AppendMatrix(md, addOns.Select(a => a.Name).ToList(), addOnMatrix, inv);

            File.WriteAllText(Path.Combine(outDir, "balance-report.md"), md.ToString());
            WriteCsv(Path.Combine(outDir, "robot-matrix.csv"), robots.Select(r => r.Name).ToList(), rosterMatrix);
            WriteCsv(Path.Combine(outDir, "addon-matrix.csv"), addOns.Select(a => a.Name).ToList(), addOnMatrix);
            foreach (var stale in new[] { "weapon-matrix.csv", "addon-value.csv" })
                if (File.Exists(Path.Combine(outDir, stale))) File.Delete(Path.Combine(outDir, stale)); // replaced by addon-matrix.csv
            Console.WriteLine(md.ToString());
            return 0;
        }

        static void Add(Dictionary<(string, string), (double wins, int games)> m, (string, string) key, double wins, int games)
        {
            m.TryGetValue(key, out var cur);
            m[key] = (cur.wins + wins, cur.games + games);
        }

        static void AppendMatrix(StringBuilder md, List<string> names, Dictionary<(string, string), (double wins, int games)> m, CultureInfo inv)
        {
            md.AppendLine("| | " + string.Join(" | ", names) + " |");
            md.AppendLine("| --- |" + string.Concat(Enumerable.Repeat(" --- |", names.Count)));
            foreach (var a in names)
            {
                var cells = names.Select(b => a == b ? "–" : m.TryGetValue((a, b), out var v) && v.games > 0 ? (v.wins / v.games).ToString("P0", inv) : "n/a");
                md.AppendLine($"| **{a}** | " + string.Join(" | ", cells) + " |");
            }
        }

        static void WriteCsv(string path, List<string> names, Dictionary<(string, string), (double wins, int games)> m)
        {
            var sb = new StringBuilder("row_vs_col," + string.Join(",", names) + "\n");
            foreach (var a in names)
                sb.AppendLine(a + "," + string.Join(",", names.Select(b => a == b ? "" :
                    m.TryGetValue((a, b), out var v) && v.games > 0 ? (v.wins / v.games).ToString("0.000", CultureInfo.InvariantCulture) : "")));
            File.WriteAllText(path, sb.ToString());
        }

        static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Core", "Runtime"))) dir = dir.Parent;
            return dir?.FullName ?? Directory.GetCurrentDirectory();
        }
    }
}
