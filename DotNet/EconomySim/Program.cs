using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IronClash.Core.Economy;
using IronClash.Core.Progression;

namespace IronClash.EconomySim
{
    /// <summary>
    /// Simulates players' first 30 days to measure what persistent damage costs them in waiting and coins.
    /// Uses the real repair cost and time rules from Core (Repair.CoinCost, Repair.DurationSeconds).
    ///
    /// Player model (assumptions, documented in the spreadsheet):
    ///  - 3 sessions a day at 08:00, 13:00 and 20:00; each session wants 5 Quick Matches.
    ///  - A match cycle (queue, fight, results) takes 2.5 minutes. Win rate 50% (matchmaking accounts for condition).
    ///  - Damage in a fight: the loser is knocked out; the winner keeps a share of its health drawn around the
    ///    balance-sim average (22%). Only <c>persistence</c> of that damage stays on the robot.
    ///  - The player picks the healthiest available robot that is not Critical and not in the workshop.
    ///  - Critical robots go to the workshop at once if a slot is free; at session end every damaged robot is
    ///    queued, worst first. The starter robot repairs free in at most 2 minutes in its own bay.
    ///  - If nothing can fight, the player waits for the next repair. They watch a rewarded ad to cut it
    ///    (3 a day), wait up to 10 minutes, and otherwise end the session early.
    /// </summary>
    public static class Program
    {
        sealed class Scenario
        {
            public string Name;
            public float Persistence = 1f;
            public int Slots = 1;
            public float RepairTimeScale = 1f;
            public int StarterMaxSeconds = Repair.StarterMaxSeconds;
            /// <summary>Level, achievement, first-win and win-streak rewards (Milestones).</summary>
            public bool Rewards;
            /// <summary>Daily missions as well (DailyMissions; only their coins count in the balance).</summary>
            public bool Missions;
        }

        sealed class DayRow
        {
            public string Scenario;
            public int Day, Robots, MatchesWanted, MatchesPlayed, Wins, SessionsCutShort, AdsUsed, StarterMatches;
            public double WaitMinutes;
            public long CoinsEarned, RepairCoins, RepairDemand, RewardCoins;
            public int Level;
            public double MissionsDone;
            public long Balance;
        }

        const int Days = 30;
        const int SessionsPerDay = 3;
        const int MatchesPerSession = 5;
        const double MatchMinutes = 2.5;
        const double MaxWaitMinutes = 10;
        const int AdsPerDay = 3;
        const long DailyLoginCoins = 100;
        const long DailySpinCoins = 80;
        static readonly double[] SessionStartHours = { 8, 13, 20 };

        /// <summary>Robot unlocks: (day, robot id). Two robots in the first session, a third on day 2 (workflow Phase 6).</summary>
        static readonly (int day, string id)[] Unlocks =
        {
            (1, "brawler_bolt"), (1, "striker_dart"), (2, "jugg_anvil"), (7, "brawler_riveter"), (14, "jugg_bulwark")
        };

        public static int Main()
        {
            var scenarios = new[]
            {
                new Scenario { Name = "A: GDD as written, starter repairs in 2 min" },
                new Scenario { Name = "B: GDD as written, starter repairs in up to 10 min", StarterMaxSeconds = 600 },
                new Scenario { Name = "C: 50% of damage persists, starter up to 10 min", Persistence = 0.5f, StarterMaxSeconds = 600 },
                new Scenario { Name = "D: 50% persists, repair times halved, starter up to 10 min", Persistence = 0.5f, RepairTimeScale = 0.5f, StarterMaxSeconds = 600 },
                new Scenario { Name = "E: 35% persists, repair times halved, starter up to 10 min", Persistence = 0.35f, RepairTimeScale = 0.5f, StarterMaxSeconds = 600 },
                new Scenario { Name = "F: the game's rules (50% persists, starter 2 min)", Persistence = Persistence.Share },
                new Scenario { Name = "G: the game's rules with level, achievement, first-win and streak rewards", Persistence = Persistence.Share, Rewards = true },
                new Scenario { Name = "H: as G, with daily missions", Persistence = Persistence.Share, Rewards = true, Missions = true },
            };

            var rows = new List<DayRow>();
            const int players = 200;
            foreach (var sc in scenarios)
            {
                var perDay = Enumerable.Range(1, Days).Select(d => new List<DayRow>()).ToArray();
                for (int p = 0; p < players; p++)
                {
                    var rng = new Random(1000 + p);
                    foreach (var r in SimulatePlayer(sc, rng)) perDay[r.Day - 1].Add(r);
                }
                for (int d = 0; d < Days; d++)
                {
                    var g = perDay[d];
                    rows.Add(new DayRow
                    {
                        Scenario = sc.Name, Day = d + 1, Robots = g[0].Robots,
                        MatchesWanted = g[0].MatchesWanted,
                        MatchesPlayed = (int)Math.Round(g.Average(x => x.MatchesPlayed)),
                        Wins = (int)Math.Round(g.Average(x => x.Wins)),
                        SessionsCutShort = (int)Math.Round(g.Average(x => x.SessionsCutShort) * 100), // stored as % of players' sessions x100 below
                        AdsUsed = (int)Math.Round(g.Average(x => x.AdsUsed) * 10),
                        WaitMinutes = g.Average(x => x.WaitMinutes),
                        CoinsEarned = (long)g.Average(x => x.CoinsEarned),
                        RepairCoins = (long)g.Average(x => x.RepairCoins),
                        RepairDemand = (long)g.Average(x => x.RepairDemand),
                        StarterMatches = (int)Math.Round(g.Average(x => x.StarterMatches)),
                        RewardCoins = (long)g.Average(x => x.RewardCoins),
                        Level = (int)Math.Round(g.Average(x => x.Level)),
                        MissionsDone = g.Average(x => x.MissionsDone),
                        Balance = (long)g.Average(x => x.Balance),
                    });
                }
            }

            string repo = FindRepoRoot();
            string dir = Path.Combine(repo, "Docs", "economy");
            Directory.CreateDirectory(dir);
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("scenario,day,robots_owned,matches_wanted,matches_played,wins,wait_minutes,sessions_cut_short_per_day,ads_used,coins_earned,reward_coins,repair_coins,repair_demand,starter_matches,coin_balance,level\n");
            foreach (var r in rows)
                sb.AppendLine(string.Join(",", $"\"{r.Scenario}\"", r.Day, r.Robots, r.MatchesWanted, r.MatchesPlayed, r.Wins,
                    r.WaitMinutes.ToString("0.0", inv), (r.SessionsCutShort / 100.0).ToString("0.00", inv), (r.AdsUsed / 10.0).ToString("0.0", inv),
                    r.CoinsEarned, r.RewardCoins, r.RepairCoins, r.RepairDemand, r.StarterMatches, r.Balance, r.Level));
            File.WriteAllText(Path.Combine(dir, "repair-sim.csv"), sb.ToString());

            foreach (var sc in scenarios)
            {
                var g = rows.Where(r => r.Scenario == sc.Name).ToList();
                Console.WriteLine($"{sc.Name}\n  matches played/day {g.Average(r => r.MatchesPlayed):0.0} of {MatchesPerSession * SessionsPerDay}," +
                                  $" wait {g.Average(r => r.WaitMinutes):0} min/day, sessions cut short {g.Average(r => r.SessionsCutShort / 100.0):0.00}/day," +
                                  $" starter used in {g.Average(r => r.StarterMatches):0.0}/day,\n" +
                                  $"  repair spent {g.Average(r => r.RepairCoins):0}/day (demand {g.Average(r => r.RepairDemand):0}), earned {g.Average(r => r.CoinsEarned):0}/day, day-30 balance {g.Last().Balance}");
                if (!sc.Rewards) continue;
                if (sc.Missions) Console.WriteLine($"  daily missions finished: {g.Average(r => r.MissionsDone):0.00} of 3 a day");
                double Share(IEnumerable<DayRow> d) => d.Sum(r => r.RewardCoins) / (double)Math.Max(1, d.Sum(r => r.CoinsEarned));
                Console.WriteLine($"  new rewards: {Share(g.Take(7)):P0} of the coins in week 1, {Share(g.Skip(7)):P0} after; level {g[6].Level} on day 7, {g.Last().Level} on day 30");
            }
            Console.WriteLine($"\nWrote {Path.Combine(dir, "repair-sim.csv")} ({players} simulated players per scenario)");
            return 0;
        }

        sealed class Owned
        {
            public RobotInstance Robot;
            public RepairJob Job;
        }

        static IEnumerable<DayRow> SimulatePlayer(Scenario sc, Random rng)
        {
            var wallet = new Wallet();
            var owned = new List<Owned>();
            int txId = 0;
            int level = 1, xp = 0, streak = 0, wins = 0, repairs = 0;
            long firstWinDay = 0;
            var achieved = new HashSet<string>();
            var missions = new MissionState();
            uint missionSeed = sc.Missions ? (uint)rng.Next() : 0u; // the other scenarios keep their random numbers
            var wonWith = new HashSet<string>();
            string Tx() => "t" + txId++;
            wallet.Apply(Transaction.Grant(Tx(), Currency.Coins, 500, "starting coins"));

            for (int day = 1; day <= Days; day++)
            {
                foreach (var u in Unlocks.Where(u => u.day == day))
                    owned.Add(new Owned { Robot = new RobotInstance { InstanceId = u.id, DefId = u.id, IsStarter = u.id == "brawler_bolt", Condition = 1f } });

                var row = new DayRow { Scenario = sc.Name, Day = day, Robots = owned.Count, MatchesWanted = SessionsPerDay * MatchesPerSession };
                long balanceBefore = wallet.Get(Currency.Coins);
                long repairSpent = 0;
                wallet.Apply(Transaction.Grant(Tx(), Currency.Coins, DailyLoginCoins + DailySpinCoins, "daily"));
                long earned = DailyLoginCoins + DailySpinCoins;
                int adsLeft = AdsPerDay;

                foreach (double startHour in SessionStartHours)
                {
                    double now = ((day - 1) * 24 + startHour) * 60; // minutes
                    for (int m = 0; m < MatchesPerSession; m++)
                    {
                        Complete(owned, now);
                        var robot = Pick(owned);
                        double waited = 0;
                        while (robot == null)
                        {
                            var next = owned.Where(o => o.Job != null).OrderBy(o => EndMinutes(o)).FirstOrDefault();
                            if (next == null) break;
                            double until = EndMinutes(next) - now;
                            if (adsLeft > 0 && until > 5)
                            {
                                adsLeft--;
                                row.AdsUsed++;
                                next.Job.SkippedSeconds = Math.Min(next.Job.DurationSeconds, next.Job.SkippedSeconds + Repair.AdSpeedUpSeconds(next.Job.DurationSeconds));
                                continue;
                            }
                            until = Math.Max(until, 1.0 / 60);
                            if (waited + until > MaxWaitMinutes) { waited = -1; break; }
                            waited += until;
                            now += until;
                            Complete(owned, now);
                            robot = Pick(owned);
                        }
                        if (robot == null)
                        {
                            row.SessionsCutShort++;
                            if (waited < 0) row.WaitMinutes += MaxWaitMinutes; // the player waited, then gave up
                            break;
                        }
                        row.WaitMinutes += waited;

                        // Fight
                        bool won = rng.NextDouble() < 0.5;
                        float before = robot.Robot.Condition;
                        long costBefore = Repair.CoinCost(robot.Robot);
                        if (robot.Robot.IsStarter) row.StarterMatches++;
                        float afterFight;
                        if (won)
                        {
                            // Winner keeps on average 22% of max health in balance-sim fights between full-health robots.
                            float taken = (float)Math.Clamp(0.78 + (rng.NextDouble() - 0.5) * 0.4, 0.3, 0.98) * before;
                            afterFight = before - taken;
                        }
                        else afterFight = 0f;
                        robot.Robot.Condition = Math.Max(0.02f, before - (before - afterFight) * sc.Persistence);
                        if (!robot.Robot.IsStarter) row.RepairDemand += Repair.CoinCost(robot.Robot) - costBefore;
                        long coins = MatchRewards.Coins(MatchMode.QuickMatch, won, false, won ? FinalBlowRating.Excellent : FinalBlowRating.None);
                        wallet.Apply(Transaction.Grant(Tx(), Currency.Coins, coins, "match"));
                        earned += coins;
                        if (sc.Rewards)
                        {
                            // The same rules as the game's LocalPlayer.RecordMatch and achievements
                            long extra = 0;
                            streak = won ? Math.Max(0, streak) + 1 : Math.Min(0, streak) - 1;
                            if (won) { wins++; wonWith.Add(robot.Robot.DefId); }
                            extra += Milestones.ForMatch(MatchMode.QuickMatch, won, false, coins, streak, ref firstWinDay, (long)(now * 60)).Total;
                            xp += (int)MatchRewards.Xp(MatchMode.QuickMatch, won);
                            for (int need = 100 + 50 * (level - 1); xp >= need; need = 100 + 50 * (level - 1))
                            {
                                xp -= need;
                                level++;
                                extra += Milestones.ForLevel(level).Where(x => x.Currency == Currency.Coins).Sum(x => x.Amount);
                            }
                            var record = new PlayerRecord { TutorialDone = true, Wins = wins, Level = level, Robots = owned.Count, RosterSize = 8, RobotsWonWith = wonWith.Count, Repairs = repairs };
                            foreach (var a in Achievements.All)
                                if (a.Done(record) && achieved.Add(a.Id) && Milestones.ForAchievement(a.Id).Currency == Currency.Coins)
                                    extra += Milestones.ForAchievement(a.Id).Amount;
                            if (sc.Missions)
                            {
                                // Damage as in AI fights: about 2,300 a match, 27% to the sides, 7% to the rear; a quarter of wins Perfect
                                long nowSec = (long)(now * 60);
                                DailyMissions.Refresh(missions, nowSec, missionSeed, owned.Select(o => o.Robot.DefId).ToList(), robot.Robot.DefId);
                                float dealt = 2300f * (float)(0.6 + rng.NextDouble() * 0.8);
                                var summary = new MatchSummary
                                {
                                    Mode = MatchMode.QuickMatch, Won = won, Reason = won ? IronClash.Core.Combat.WinReason.Destroyed : IronClash.Core.Combat.WinReason.None,
                                    FinalBlow = won && rng.NextDouble() < 0.25 ? FinalBlowRating.Perfect : FinalBlowRating.Good,
                                    Damage = dealt, SideDamage = dealt * 0.27f, RearDamage = dealt * 0.07f, HealthLeft = won ? afterFight : 0f, RobotId = robot.Robot.DefId,
                                };
                                foreach (var done in DailyMissions.Record(missions, summary))
                                    if (DailyMissions.RewardFor(done.Level).Currency == Currency.Coins) extra += DailyMissions.RewardFor(done.Level).Amount;
                                if (DailyMissions.TakeAllDoneBonus(missions) && DailyMissions.AllDoneReward.Currency == Currency.Coins) extra += DailyMissions.AllDoneReward.Amount;
                            }
                            if (extra > 0) wallet.Apply(Transaction.Grant(Tx(), Currency.Coins, extra, "rewards"));
                            earned += extra;
                            row.RewardCoins += extra;
                        }
                        row.MatchesPlayed++;
                        if (won) row.Wins++;
                        now += MatchMinutes;

                        if (Condition.StateOf(robot.Robot.Condition) == ConditionState.Critical)
                            repairSpent += TryRepair(sc, owned, robot, wallet, now, Tx);
                    }

                    // End of session: queue repairs for damaged robots, worst first.
                    foreach (var o in owned.Where(o => o.Job == null && o.Robot.Condition < 0.75f).OrderBy(o => o.Robot.Condition).ToList())
                        repairSpent += TryRepair(sc, owned, o, wallet, now, Tx);
                }

                row.CoinsEarned = earned;
                row.RepairCoins = repairSpent;
                row.Level = level;
                row.MissionsDone = missions.Today.Count(x => x.Done); // the day's sessions end before midnight
                if (repairSpent > 0) repairs++;
                row.Balance = wallet.Get(Currency.Coins);
                yield return row;
            }
        }

        static double EndMinutes(Owned o) => o.Job.EndUnix / 60.0;

        static void Complete(List<Owned> owned, double nowMinutes)
        {
            foreach (var o in owned)
                // Round up so a wait that lands exactly on a repair's end always completes it.
                if (o.Job != null && o.Job.IsComplete((long)Math.Ceiling(nowMinutes * 60 - 1e-6)))
                {
                    o.Robot.Condition = 1f;
                    o.Job = null;
                }
        }

        static Owned Pick(List<Owned> owned) => owned
            .Where(o => o.Job == null && Condition.CanEnterCompetitive(o.Robot))
            .OrderByDescending(o => o.Robot.Condition)
            .FirstOrDefault();

        static long TryRepair(Scenario sc, List<Owned> owned, Owned o, Wallet wallet, double nowMinutes, Func<string> tx)
        {
            if (o.Job != null || o.Robot.Condition >= 0.999f) return 0;
            bool starter = o.Robot.IsStarter;
            if (!starter && owned.Count(x => x.Job != null && !x.Robot.IsStarter) >= sc.Slots) return 0;
            long cost = Repair.CoinCost(o.Robot);
            if (cost > 0 && wallet.Apply(Transaction.Spend(tx(), Currency.Coins, cost, "repair")) != TransactionResult.Applied) return 0;
            int seconds;
            if (starter)
            {
                o.Robot.IsStarter = false; // full duration, then this scenario's cap for the starter
                seconds = Math.Min(Repair.DurationSeconds(o.Robot), sc.StarterMaxSeconds);
                o.Robot.IsStarter = true;
            }
            else seconds = (int)(Repair.DurationSeconds(o.Robot) * sc.RepairTimeScale);
            o.Job = new RepairJob { RobotInstanceId = o.Robot.InstanceId, IsStarter = starter, StartUnix = (long)(nowMinutes * 60), DurationSeconds = seconds };
            return cost;
        }

        static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Core", "Runtime"))) dir = dir.Parent;
            return dir?.FullName ?? Directory.GetCurrentDirectory();
        }
    }
}
