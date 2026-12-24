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

namespace IronClash.BalanceSim
{
    /// <summary>
    /// Scrap Rumble with bots in every seat (`BalanceSim N --rumble`): how long rumbles last, how they end, whether the order
    /// robots drop in decides too much, and how each robot does. Writes Docs/balance/rumble-report.md.
    /// </summary>
    static class RumbleSim
    {
        sealed class Result
        {
            public int Robots;
            public string Winner;
            public int WinnerSlot;
            public WinReason Reason;
            public float Seconds;
            public bool FinalBlow;
            public int Destroyed, Fell, Credited;
            public string[] Names;
            public int[] Places;
        }

        static Result Play(int n, uint seed)
        {
            var rng = new Random((int)seed);
            var robots = GameData.Robots;
            var addOns = GameData.AllAddOns().ToList();
            var entrants = new List<RobotLoadout>();
            for (int i = 0; i < n; i++)
            {
                var def = robots[rng.Next(robots.Count)];
                var fits = addOns.Where(def.CanMount).ToList();
                var picked = new List<AddOnDef>();
                while (picked.Count < RobotDef.AddOnSlots && fits.Count > 0)
                {
                    int k = rng.Next(fits.Count);
                    picked.Add(fits[k]);
                    fits.RemoveAt(k);
                }
                entrants.Add(RobotLoadout.For(def, picked.ToArray()));
            }
            var rules = new RumbleRules();
            float Env(string k, float d) => float.TryParse(Environment.GetEnvironmentVariable(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
            rules.EntryInterval = Env("RUMBLE_INTERVAL", rules.EntryInterval);
            rules.OpenerBonus = Env("RUMBLE_OPENER", rules.OpenerBonus);
            rules.KnockoutRepair = Env("RUMBLE_KO", rules.KnockoutRepair);
            rules.RestRepair = Env("RUMBLE_REST", rules.RestRepair);
            rules.ArrivalRepair = Env("RUMBLE_ARRIVE", rules.ArrivalRepair);
            rules.PitMaxWidth = Env("RUMBLE_PITMAX", rules.PitMaxWidth);
            BotBrain.TargetHealthWeight = Env("RUMBLE_HW", BotBrain.TargetHealthWeight);
            var s = Rumble.Create(Rumble.Scrapheap, entrants, seed, rules);
            var bots = Enumerable.Range(0, n).Select(i => new BotBrain(i, rng.Next(2) == 0 ? BotDifficulty.Normal : BotDifficulty.Hard, seed * 31u + (uint)i)).ToArray();
            var inputs = new InputCmd[n];
            var r = new Result { Robots = n, Names = entrants.Select(e => e.Robot.Name).ToArray() };
            int limit = (int)((SimConstants.CountdownSeconds + Rumble.FightSeconds + SimConstants.FinalBlowSeconds + 2f) * SimConstants.TickRate);
            for (int t = 0; t < limit && !s.IsOver; t++)
            {
                for (int i = 0; i < n; i++) inputs[i] = bots[i].Think(s);
                Simulation.Step(s, inputs);
                foreach (var e in s.Events)
                {
                    if (e.Type == SimEventType.FinalBlowStart) r.FinalBlow = true;
                    if (e.Type != SimEventType.Eliminated) continue;
                    if (e.Zone == HitZone.Rear) r.Fell++; else r.Destroyed++;
                    if (e.Other >= 0) r.Credited++;
                }
            }
            r.Reason = s.Reason;
            r.Seconds = s.FightTime;
            r.WinnerSlot = s.Winner;
            r.Winner = s.Winner >= 0 ? r.Names[s.Winner] : null;
            r.Places = s.Robots.Select(x => x.Place).ToArray();
            return r;
        }

        public static int Run(int count, string outDir)
        {
            var inv = CultureInfo.InvariantCulture;
            var started = DateTime.UtcNow;
            var results = new ConcurrentBag<Result>();
            Parallel.For(0, count, m => results.Add(Play(3 + m % 6, (uint)(1000 + m))));
            var all = results.ToList();
            var md = new StringBuilder();
            md.AppendLine("# Scrap Rumble with bots");
            md.AppendLine();
            md.AppendLine($"Generated {started:yyyy-MM-dd HH:mm} UTC by `DotNet/BalanceSim {count} --rumble`: {all.Count} rumbles of 3 to 8 robots, random robots and add-ons, Normal and Hard bots mixed ({(DateTime.UtcNow - started).TotalSeconds:0} s).");
            md.AppendLine();
            md.AppendLine("| Robots | Rumbles | Average length | Knockout | Time up | Final Blow | Falls among the outs | Outs credited |");
            md.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var g in all.GroupBy(r => r.Robots).OrderBy(g => g.Key))
            {
                int outs = g.Sum(r => r.Destroyed + r.Fell);
                md.AppendLine(string.Format(inv, "| {0} | {1} | {2:0} s | {3:0} % | {4:0} % | {5:0} % | {6:0} % | {7:0} % |", g.Key, g.Count(), g.Average(r => r.Seconds),
                    100.0 * g.Count(r => r.Reason == WinReason.Destroyed) / g.Count(), 100.0 * g.Count(r => r.Reason == WinReason.Timeout) / g.Count(),
                    100.0 * g.Count(r => r.FinalBlow) / g.Count(), 100.0 * g.Sum(r => r.Fell) / Math.Max(1, outs), 100.0 * g.Sum(r => r.Credited) / Math.Max(1, outs)));
            }
            md.AppendLine();
            md.AppendLine("## Does the drop-in order decide too much?");
            md.AppendLine();
            md.AppendLine("Wins by the order a robot came in, against a fair share (1 in the number of robots). The first two start; the rest drop in fresh.");
            md.AppendLine();
            md.AppendLine("| Came in | Rumbles | Wins | Fair share | Average place (1 best) |");
            md.AppendLine("| --- | --- | --- | --- | --- |");
            for (int slot = 0; slot < Rumble.MaxRobots; slot++)
            {
                var with = all.Where(r => r.Robots > slot).ToList();
                if (with.Count == 0) continue;
                double fair = with.Average(r => 1.0 / r.Robots);
                double wins = (double)with.Count(r => r.WinnerSlot == slot) / with.Count;
                double place = with.Average(r => (r.Places[slot] - 1.0) / (r.Robots - 1.0)) * 100.0;
                md.AppendLine(string.Format(inv, "| {0} | {1} | {2:0} % | {3:0} % | {4:0} % of the way down |", slot + 1, with.Count, 100 * wins, 100 * fair, place));
            }
            md.AppendLine();
            md.AppendLine("## Robots");
            md.AppendLine();
            md.AppendLine("Wins against a fair share of the rumbles each robot was in.");
            md.AppendLine();
            md.AppendLine("| Robot | Entries | Wins | Fair share | Ratio |");
            md.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var def in GameData.Robots)
            {
                double entries = 0, wins = 0, fair = 0;
                foreach (var r in all)
                    for (int i = 0; i < r.Robots; i++)
                        if (r.Names[i] == def.Name) { entries++; fair += 1.0 / r.Robots; if (r.WinnerSlot == i) wins++; }
                md.AppendLine(string.Format(inv, "| {0} | {1:0} | {2:0} | {3:0} | {4:0.00} |", def.Name, entries, wins, fair, wins / Math.Max(1e-9, fair)));
            }
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "rumble-report.md"), md.ToString());
            Console.WriteLine(md.ToString());
            return 0;
        }
    }
}
