using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;

namespace IronClash.BalanceSim
{
    /// <summary>
    /// Is a Quick Match fair whatever is fitted (`BalanceSim N --power`)? Every robot with nothing, one add-on and every pair
    /// meets the opponents <see cref="BotOpponent.Build"/> makes for its power rating, a Normal bot on both sides. A good
    /// rating gives every row about half; a row far below meets opponents too strong for it. Writes power-report.md.
    /// </summary>
    static class PowerSim
    {
        sealed class Fight { public string Set, Robot; public int Fitted, Level; public double Score; public float Mine, Theirs; }

        public static int Run(int count, string outDir)
        {
            var inv = CultureInfo.InvariantCulture;
            var jobs = new List<(RobotDef robot, AddOnDef[] set, int level, int seed)>();
            foreach (var robot in GameData.Robots)
            {
                var can = GameData.AllAddOns().Where(robot.CanMount).ToList();
                var sets = new List<AddOnDef[]> { new AddOnDef[0] };
                sets.AddRange(can.Select(a => new[] { a }));
                for (int i = 0; i < can.Count; i++)
                    for (int j = i + 1; j < can.Count; j++) sets.Add(new[] { can[i], can[j] });
                int max = Upgrades.MaxLevel(robot.Tier);
                foreach (var set in sets)
                    for (int k = 0; k < count * (set.Length == 0 ? 6 : set.Length == 1 ? 2 : 1); k++) jobs.Add((robot, set, k % 2 == 0 ? 0 : max / 2, k));
            }
            var fights = new ConcurrentBag<Fight>();
            Parallel.ForEach(jobs, j =>
            {
                uint seed = Program.Fnv1a($"{j.robot.Id}|{string.Join("+", j.set.Select(a => a.Id))}|{j.seed}");
                var rng = new Random((int)seed);
                var mine = new RobotInstance { DefId = j.robot.Id, Level = j.level };
                int power = PowerRating.Of(mine, j.set.Select(a => new AddOnInstance { DefId = a.Id }).ToArray());
                var bot = BotOpponent.Build(j.robot, j.set.Length, power, rng.Next);
                var a = RobotLoadout.For(j.robot, j.set);
                a.RobotLevel = a.PrimaryLevel = j.level;
                var b = RobotLoadout.For(bot.Robot.Def, bot.AddOns.Select(GameData.AddOnById).ToArray());
                b.RobotLevel = b.PrimaryLevel = bot.Robot.Level;
                b.Condition = bot.Robot.Condition;
                int slot = j.seed / 2 % 2;
                var arena = Arenas.All[rng.Next(Arenas.All.Count)];
                int winner = Program.Winner(slot == 0 ? a : b, slot == 0 ? b : a, arena, seed, BotDifficulty.Normal, BotDifficulty.Normal);
                fights.Add(new Fight
                {
                    Set = j.set.Length == 0 ? "Nothing" : string.Join(" + ", j.set.Select(x => x.Name)), Robot = j.robot.Name, Fitted = j.set.Length, Level = j.level,
                    Score = winner < 0 ? 0.5 : winner == slot ? 1 : 0, Mine = power, Theirs = bot.Power
                });
            });
            var md = new StringBuilder("# Quick Match fairness\n\n");
            md.Append($"Generated {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", inv)} UTC by `DotNet/BalanceSim {count} --power` from {fights.Count.ToString("N0", inv)} AI matches: ");
            md.Append("each robot with each set of add-ons against the opponents Quick Match builds for its power rating, a Normal bot on both sides, robots at level 0 and at half their levels. Fair is 50 %.\n\n");
            double spread = 0;
            void Table(string title, Func<Fight, string> by, Func<Fight, bool> which)
            {
                md.Append($"## {title}\n\n| | Fights | Wins | Opponent's rating against its own |\n| --- | --- | --- | --- |\n");
                foreach (var g in fights.Where(which).GroupBy(by).OrderByDescending(g => g.Average(f => f.Score)))
                    md.Append($"| {g.Key} | {g.Count().ToString("N0", inv)} | {(g.Average(f => f.Score) * 100).ToString("0", inv)} % | {(g.Average(f => f.Theirs / f.Mine) * 100).ToString("0", inv)} % |\n");
                md.Append('\n');
            }
            Table("By robot", f => f.Robot, _ => true);
            Table("By how many add-ons", f => f.Fitted.ToString(inv), _ => true);
            Table("One add-on", f => f.Set, f => f.Fitted == 1);
            Table("Two add-ons", f => f.Set, f => f.Fitted == 2);
            var pairs = fights.Where(f => f.Fitted == 2).GroupBy(f => f.Set).Select(g => g.Average(f => f.Score)).ToList();
            spread = Math.Sqrt(pairs.Average(p => (p - 0.5) * (p - 0.5)));
            var bots = fights.GroupBy(f => f.Robot).Select(g => g.Average(f => f.Score)).ToList();
            md.Append($"Typical distance from fair: {(spread * 100).ToString("0.0", inv)} points over the pairs, {(Math.Sqrt(bots.Average(p => (p - 0.5) * (p - 0.5))) * 100).ToString("0.0", inv)} over the robots.\n");
            File.WriteAllText(Path.Combine(outDir, "power-report.md"), md.ToString());
            Console.Write(md);
            return 0;
        }

        /// <summary>
        /// What things are worth in a fight (`BalanceSim N --power --fit`): N thousand fights between random loadouts, and the
        /// weights that best explain who won (a logistic fit). Prints them; <see cref="PowerRating"/>'s numbers come from here.
        /// </summary>
        public static int Fit(int thousands, BotDifficulty? only)
        {
            var addOns = GameData.AllAddOns().Select(a => a.Id.Substring(0, a.Id.LastIndexOf("_t"))).ToList();
            var names = new List<string> { "level", "ln condition" };
            names.AddRange(addOns);
            names.AddRange(new[] { "weapon tier", "shield tier" });
            int both = names.Count;
            // What each pair is worth beyond its two add-ons' own worth
            for (int i = 0; i < addOns.Count; i++) for (int k = i + 1; k < addOns.Count; k++) names.Add(addOns[i] + " + " + addOns[k]);
            int robots0 = names.Count;
            names.AddRange(GameData.Robots.Skip(1).Select(r => r.Name + " (against Bolt)"));
            int n = names.Count, count = thousands * 1000;
            var xs = new double[count][];
            var ys = new double[count];
            Parallel.For(0, count, i =>
            {
                var rng = new Random(i * 7919 + 13);
                var x = new double[n];
                var skill = only ?? (rng.Next(2) == 0 ? BotDifficulty.Normal : BotDifficulty.Hard);
                RobotLoadout Side(int sign)
                {
                    var def = GameData.Robots[rng.Next(GameData.Robots.Count)];
                    int level = rng.Next(0, 9), tier = rng.Next(0, 4), fitted = (rng.Next(0, 5) + 1) / 2; // none, one, one, two, two
                    var can = GameData.AllAddOns((Tier)tier).Where(def.CanMount).OrderBy(_ => rng.Next()).Take(fitted).ToArray();
                    var l = RobotLoadout.For(def, can);
                    l.RobotLevel = l.PrimaryLevel = level;
                    l.Condition = rng.Next(2) == 0 ? 1f : 0.6f + 0.4f * (float)rng.NextDouble();
                    x[0] += sign * level;
                    x[1] += sign * Math.Log(l.Condition);
                    foreach (var a in can)
                    {
                        x[2 + addOns.IndexOf(a.Id.Substring(0, a.Id.LastIndexOf("_t")))] += sign;
                        x[2 + addOns.Count + (a.Kind == AddOnKind.Weapon ? 0 : 1)] += sign * tier;
                    }
                    if (can.Length == 2)
                    {
                        int p = addOns.IndexOf(can[0].Id.Substring(0, can[0].Id.LastIndexOf("_t"))), q = addOns.IndexOf(can[1].Id.Substring(0, can[1].Id.LastIndexOf("_t")));
                        if (p > q) (p, q) = (q, p);
                        x[both + p * (2 * addOns.Count - p - 1) / 2 + q - p - 1] += sign;
                    }
                    int ri = GameData.Robots.ToList().IndexOf(def);
                    if (ri > 0) x[robots0 + ri - 1] += sign;
                    return l;
                }
                var a1 = Side(1);
                var b1 = Side(-1);
                int winner = Program.Winner(a1, b1, Arenas.All[i % Arenas.All.Count], (uint)i * 31u + 7u, skill, skill);
                xs[i] = x;
                ys[i] = winner < 0 ? 0.5 : winner == 0 ? 1 : 0;
            });
            // Newton's method on the logistic likelihood
            var w = new double[n];
            for (int step = 0; step < 12; step++)
            {
                var g = new double[n];
                var h = new double[n, n];
                for (int i = 0; i < count; i++)
                {
                    double z = 0;
                    for (int k = 0; k < n; k++) z += w[k] * xs[i][k];
                    double q = 1 / (1 + Math.Exp(-z)), v = q * (1 - q);
                    for (int k = 0; k < n; k++)
                    {
                        if (xs[i][k] == 0) continue;
                        g[k] += (ys[i] - q) * xs[i][k];
                        for (int m = 0; m < n; m++) h[k, m] += v * xs[i][k] * xs[i][m];
                    }
                }
                for (int k = 0; k < n; k++) h[k, k] += 1e-6;
                var d = Solve(h, g);
                for (int k = 0; k < n; k++) w[k] += d[k];
            }
            Console.WriteLine($"{count} fights; each weight in levels of the robot (its own weight {w[0]:0.000})");
            for (int k = 0; k < n; k++) Console.WriteLine($"{names[k],-32} {w[k] / w[0],7:0.00}");
            return 0;
        }

        static double[] Solve(double[,] a, double[] b)
        {
            int n = b.Length;
            var m = (double[,])a.Clone();
            var x = (double[])b.Clone();
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                for (int k = 0; k < n; k++) (m[c, k], m[p, k]) = (m[p, k], m[c, k]);
                (x[c], x[p]) = (x[p], x[c]);
                for (int r = 0; r < n; r++)
                {
                    if (r == c) continue;
                    double f = m[r, c] / m[c, c];
                    for (int k = c; k < n; k++) m[r, k] -= f * m[c, k];
                    x[r] -= f * x[c];
                }
            }
            for (int c = 0; c < n; c++) x[c] /= m[c, c];
            return x;
        }
    }
}
