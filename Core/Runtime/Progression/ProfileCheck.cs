using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>
    /// Makes a loaded profile safe to play, whatever the file held: a half-written save, one from another version, or one
    /// edited by hand. Impossible values are cut back to the rules and unknown items dropped; nothing here throws.
    /// It is not the anti-cheat: possible but unearned values pass. Only the server's own copy can refuse those.
    /// </summary>
    public static class ProfileCheck
    {
        public const string StarterRobot = "brawler_bolt";
        public const long MaxBalance = 999_999_999;

        /// <summary>Cleans the lists in place. Returns how many things were wrong.</summary>
        public static int Clean(List<RobotInstance> robots, List<AddOnInstance> addOns, List<RepairJob> repairs, DailyRewards.LoginState login, long[] balances, long now)
        {
            int wrong = 0;

            // Add-ons: known, once each, at a level that exists
            var ids = new HashSet<string>();
            wrong += addOns.RemoveAll(a => a == null || string.IsNullOrEmpty(a.InstanceId) || AddOn(a.DefId) == null || !ids.Add(a.InstanceId));
            foreach (var a in addOns) wrong += Limit(ref a.Level, 0, Upgrades.MaxLevel(AddOn(a.DefId).Tier));

            // Robots: the same, plus condition, fitted add-ons and paint
            ids.Clear();
            wrong += robots.RemoveAll(r => r == null || string.IsNullOrEmpty(r.InstanceId) || Robot(r.DefId) == null || !ids.Add(r.InstanceId));
            RobotInstance starter = robots.Find(r => r.IsStarter && r.DefId == StarterRobot) ?? robots.Find(r => r.DefId == StarterRobot);
            if (starter == null)
            {
                string id = "r_" + StarterRobot;
                for (int n = 2; ids.Contains(id); n++) id = "r_" + StarterRobot + "_" + n; // another robot may hold the usual id
                starter = new RobotInstance { InstanceId = id, DefId = StarterRobot };
                robots.Insert(0, starter);
                wrong++;
            }
            foreach (var r in robots)
            {
                // Only the one starter repairs for free
                if (r.IsStarter != (r == starter)) { r.IsStarter = r == starter; wrong++; }
                wrong += Limit(ref r.Level, 0, Upgrades.MaxLevel(Robot(r.DefId).Tier));
                if (!(r.Condition >= 0f && r.Condition <= 1f)) { r.Condition = r.Condition > 1f ? 1f : 0f; wrong++; }
                wrong += CleanFitted(r, addOns);
                Loadouts.Ensure(r);
                r.Paint = Cosmetics.Clean(r.Paint);
            }

            // Repairs: of an owned robot, once each, not from the future and no longer than the rules allow
            ids.Clear();
            wrong += repairs.RemoveAll(j => j == null || !robots.Exists(r => r.InstanceId == j.RobotInstanceId) || !ids.Add(j.RobotInstanceId));
            foreach (var j in repairs)
            {
                bool free = j.RobotInstanceId == starter.InstanceId;
                if (j.IsStarter != free) { j.IsStarter = free; wrong++; }
                wrong += Limit(ref j.DurationSeconds, 0, free ? Repair.StarterMaxSeconds : 8000); // the body and all four parts
                wrong += Limit(ref j.Areas, 0, AreaRepair.All);
                wrong += Limit(ref j.SkippedSeconds, 0, j.DurationSeconds);
                if (j.StartUnix > now) { j.StartUnix = now; wrong++; } // the clock was set back
                if (j.StartUnix < 0) { j.StartUnix = 0; wrong++; }
            }

            // Daily rewards: a claim in the future (the clock was set forward) would block every claim until then
            long today = DailyRewards.Day(now);
            if (login.LastClaimDay > today) { login.LastClaimDay = today; wrong++; }
            if (login.LastSpinDay > today) { login.LastSpinDay = today; wrong++; }
            wrong += Limit(ref login.Streak, 0, DailyRewards.Calendar.Count);

            for (int i = 0; i < balances.Length; i++)
            {
                long b = Math.Min(MaxBalance, Math.Max(0, balances[i]));
                if (b == balances[i]) continue;
                balances[i] = b;
                wrong++;
            }
            return wrong;
        }

        /// <summary>Owned add-ons only, none twice, none too heavy, in slot order.</summary>
        static int CleanFitted(RobotInstance r, List<AddOnInstance> addOns)
        {
            int wrong = 0;
            var defs = new List<AddOnDef>();
            var fitted = new string[RobotDef.AddOnSlots];
            if (r.AddOnIds != null)
                foreach (var id in r.AddOnIds)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    var a = addOns.Find(x => x.InstanceId == id);
                    if (a != null)
                    {
                        defs.Add(AddOn(a.DefId));
                        if (GameData.ValidateAddOns(Robot(r.DefId), defs) == null) { fitted[defs.Count - 1] = id; continue; }
                        defs.RemoveAt(defs.Count - 1);
                    }
                    wrong++;
                }
            r.AddOnIds = fitted;
            return wrong;
        }

        static int Limit(ref int value, int min, int max)
        {
            int v = Math.Min(max, Math.Max(min, value));
            if (v == value) return 0;
            value = v;
            return 1;
        }

        static RobotDef Robot(string id)
        {
            foreach (var r in GameData.Robots) if (r.Id == id) return r;
            return null;
        }

        static AddOnDef AddOn(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try { return GameData.AddOnById(id); }
            catch (KeyNotFoundException) { return null; }
        }
    }
}
