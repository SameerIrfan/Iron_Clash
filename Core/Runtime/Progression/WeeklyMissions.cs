using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Numerics;

namespace IronClash.Core.Progression
{
    /// <summary>What a weekly mission asks for.</summary>
    public enum WeeklyKind { Play, Win, Damage, GauntletRounds, RumblePodium, Knockouts, Perfects, RobotsWon, CleanWins }

    /// <summary>One of this week's missions and how far the player has got.</summary>
    [Serializable]
    public sealed class WeeklyMission
    {
        public WeeklyKind Kind;
        public int Goal;
        public int Progress;
        public bool Done;
        /// <summary>RobotsWon: the robots (def ids) already won with this week, each counted once.</summary>
        public List<string> Robots = new List<string>();
        public int Tier => WeeklyMissions.TierOf(Kind);
    }

    /// <summary>A player's weekly missions. The server keeps this once it exists; until then the profile does.</summary>
    [Serializable]
    public sealed class WeeklyState
    {
        /// <summary>The week (Gauntlet.Week: weeks start on Monday, UTC) the missions are for, or -1 before the first.</summary>
        public long Week = -1;
        public List<WeeklyMission> Missions = new List<WeeklyMission>();
        /// <summary>The bonus for finishing all three has been paid.</summary>
        public bool AllPaid;
    }

    /// <summary>
    /// Weekly missions (README.md, section 9, live operations): three bigger goals a week, one from each tier: steady play,
    /// the modes (Gauntlet, Scrap Rumble, knockouts) and skill. Each pays once, with a bonus for all three. They count the
    /// same matches as the daily missions (paid ones, never Practice), reset with the Gauntlet's week on Monday 00:00 UTC, and
    /// come from the week and the player's seed so the server can give the same ones. Goals are a few evenings' play, not
    /// a chore: about 15 matches a week finishes the steady one. Rewards are currencies only, never power for sale.
    /// </summary>
    public static class WeeklyMissions
    {
        public const int PerWeek = 3;

        static readonly (WeeklyKind kind, int tier, int goal)[] Catalogue =
        {
            (WeeklyKind.Play, 0, 15),
            (WeeklyKind.Win, 0, 7),
            (WeeklyKind.Damage, 0, 30000),
            (WeeklyKind.GauntletRounds, 1, 6),
            (WeeklyKind.RumblePodium, 1, 3),
            (WeeklyKind.Knockouts, 1, 5),
            (WeeklyKind.Perfects, 2, 3),
            (WeeklyKind.RobotsWon, 2, 3),
            (WeeklyKind.CleanWins, 2, 4),
        };

        internal static readonly Reward[] TierRewards =
        {
            new Reward(Currency.Coins, 250),
            new Reward(Currency.GearComponents, 4),
            new Reward(Currency.SpecialCash, 10),
        };
        internal static Reward AllDone = new Reward(Currency.WeaponCores, 1);

        /// <summary>A Scrap Rumble finished in this place or better counts for RumblePodium.</summary>
        public const int PodiumPlace = 3;

        public static int TierOf(WeeklyKind kind)
        {
            foreach (var c in Catalogue) if (c.kind == kind) return c.tier;
            return 0;
        }

        public static int GoalOf(WeeklyKind kind)
        {
            foreach (var c in Catalogue) if (c.kind == kind) return c.goal;
            return -1;
        }

        public static Reward RewardFor(int tier) => TierRewards[Math.Clamp(tier, 0, TierRewards.Length - 1)];
        public static Reward AllDoneReward => AllDone;

        /// <summary>Seconds until next week's missions.</summary>
        public static long SecondsLeft(long nowUnix) => Gauntlet.SecondsLeftInWeek(nowUnix);

        /// <summary>
        /// Gives the week's missions when the week has changed: one from each tier. Winning with three robots needs three
        /// robots; with fewer, that tier gives another mission. Returns true when the missions are new.
        /// </summary>
        public static bool Refresh(WeeklyState s, long nowUnix, uint playerSeed, int robotsOwned)
        {
            long week = Gauntlet.Week(nowUnix);
            if (s.Week == week && s.Missions != null && s.Missions.Count == PerWeek) return false;
            s.Week = week;
            s.AllPaid = false;
            s.Missions = new List<WeeklyMission>();
            var rng = new DetRandom((uint)week * 2246822519u ^ playerSeed * 3266489917u ^ 0x27D4EB2Fu);
            rng.NextUInt();
            for (int tier = 0; tier < PerWeek; tier++)
            {
                var choices = new List<(WeeklyKind kind, int goal)>();
                foreach (var c in Catalogue)
                    if (c.tier == tier && (c.kind != WeeklyKind.RobotsWon || robotsOwned >= c.goal)) choices.Add((c.kind, c.goal));
                var pick = choices[(int)(rng.NextUInt() % (uint)choices.Count)];
                s.Missions.Add(new WeeklyMission { Kind = pick.kind, Goal = pick.goal });
            }
            return true;
        }

        /// <summary>Adds a match to this week's missions. Returns the missions it finished (to be paid once each).</summary>
        public static List<WeeklyMission> Record(WeeklyState s, MatchSummary m)
        {
            var finished = new List<WeeklyMission>();
            if (!DailyMissions.Counts(m) || s.Missions == null) return finished;
            bool rumble = m.Mode == MatchMode.Rumble;
            bool crowd = rumble || m.Mode == MatchMode.Meltdown || m.Mode == MatchMode.TeamBrawl; // wrecks decide it: its knockouts count
            foreach (var mission in s.Missions)
            {
                if (mission.Done) continue;
                long add = mission.Kind switch
                {
                    WeeklyKind.Play => 1,
                    WeeklyKind.Win => m.Won ? 1 : 0,
                    WeeklyKind.Damage => (long)MathF.Round(Math.Max(0f, m.Damage)),
                    WeeklyKind.GauntletRounds => m.Mode == MatchMode.Gauntlet && m.Won ? 1 : 0,
                    WeeklyKind.RumblePodium => rumble && m.RumblePlace >= 1 && m.RumblePlace <= PodiumPlace ? 1 : 0,
                    WeeklyKind.Knockouts => crowd ? Math.Max(0, m.RumbleKnockouts) : m.Won && m.Reason == WinReason.Destroyed ? 1 : 0,
                    WeeklyKind.Perfects => m.Won && m.FinalBlow == FinalBlowRating.Perfect ? 1 : 0,
                    WeeklyKind.RobotsWon => NewRobot(mission, m) ? 1 : 0,
                    WeeklyKind.CleanWins => m.Won && m.HealthLeft >= DailyMissions.CleanWinHealth ? 1 : 0,
                    _ => 0
                };
                mission.Progress = (int)Math.Min(mission.Goal, mission.Progress + add);
                if (mission.Progress < mission.Goal) continue;
                mission.Done = true;
                finished.Add(mission);
            }
            return finished;
        }

        static bool NewRobot(WeeklyMission mission, MatchSummary m)
        {
            if (!m.Won || string.IsNullOrEmpty(m.RobotId)) return false;
            mission.Robots ??= new List<string>();
            if (mission.Robots.Contains(m.RobotId)) return false;
            mission.Robots.Add(m.RobotId);
            return true;
        }

        /// <summary>True once, when all of this week's missions are done: the bonus is due.</summary>
        public static bool TakeAllDoneBonus(WeeklyState s)
        {
            if (s.AllPaid || s.Missions == null || s.Missions.Count == 0) return false;
            foreach (var m in s.Missions) if (!m.Done) return false;
            s.AllPaid = true;
            return true;
        }

        /// <summary>
        /// Puts an edited or old save right: a week in the future or a mission not in the catalogue gives new missions;
        /// progress stays between 0 and the goal. Returns how many values were wrong.
        /// </summary>
        public static int Clean(WeeklyState s, long nowUnix)
        {
            int wrong = 0;
            bool valid = s.Missions != null && s.Missions.Count == PerWeek && s.Week <= Gauntlet.Week(nowUnix);
            if (valid)
                foreach (var m in s.Missions)
                {
                    if (m == null || m.Goal <= 0 || GoalOf(m.Kind) != m.Goal) { valid = false; break; } // an unknown kind has no goal
                    m.Robots ??= new List<string>();
                    int progress = Math.Clamp(m.Progress, 0, m.Goal);
                    if (m.Kind == WeeklyKind.RobotsWon) progress = Math.Min(progress, m.Robots.Count);
                    if (progress != m.Progress || m.Done != (progress >= m.Goal)) wrong++;
                    m.Progress = progress;
                    m.Done = progress >= m.Goal;
                }
            if (valid) return wrong;
            if (s.Missions != null && s.Missions.Count > 0) wrong++;
            s.Week = -1;
            s.Missions = new List<WeeklyMission>();
            s.AllPaid = false;
            return wrong;
        }
    }
}
