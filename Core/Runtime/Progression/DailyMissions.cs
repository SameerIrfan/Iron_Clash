using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;

namespace IronClash.Core.Progression
{
    public enum MissionKind { Play, Damage, SideDamage, Win, RearDamage, Knockout, WinWith, Perfect, CleanWin }

    public enum MissionLevel { Easy, Medium, Hard }

    /// <summary>One of today's missions and how far the player has got.</summary>
    [Serializable]
    public sealed class Mission
    {
        public MissionKind Kind;
        public int Goal;
        /// <summary>WinWith: the robot (def id) to win with.</summary>
        public string RobotId = "";
        public int Progress;
        public bool Done;
        public MissionLevel Level => DailyMissions.LevelOf(Kind);
    }

    /// <summary>A player's missions. The server keeps this once it exists; until then the profile does.</summary>
    [Serializable]
    public sealed class MissionState
    {
        /// <summary>UTC day the missions are for, or -1 before the first.</summary>
        public long Day = -1;
        public List<Mission> Today = new List<Mission>();
        /// <summary>The bonus for finishing all of today's missions has been paid.</summary>
        public bool AllPaid;
    }

    /// <summary>What a finished match did, as the missions count it.</summary>
    public struct MatchSummary
    {
        public MatchMode Mode;
        public bool Won, Left;
        public WinReason Reason;
        public FinalBlowRating FinalBlow;
        public float Damage, SideDamage, RearDamage;
        /// <summary>The player's robot's health at the end, 0..1.</summary>
        public float HealthLeft;
        public string RobotId;
        /// <summary>Scrap Rumble: the place the player finished in (1 is the winner) and the robots they knocked out; 0 otherwise.</summary>
        public int RumblePlace, RumbleKnockouts;
    }

    /// <summary>
    /// Daily missions (built 3 Dec 2026, README.md, section 9): three small goals a UTC day, one easy, one medium and one hard, each
    /// paid once when done, and a bonus for all three. Only matches that pay coins count (Quick Match, Ranked, bot matches),
    /// so Practice cannot be used to farm them. The day's missions come from the day and the player's seed, so the server
    /// can give the same ones. Goals are set from AI fights: a robot deals about 2,300 damage a match, 630 of it to the
    /// sides and 160 to the rear, and the winner keeps about 20% of its health.
    /// </summary>
    public static class DailyMissions
    {
        public const int PerDay = 3;

        static readonly (MissionKind kind, MissionLevel level, int goal)[] Catalogue =
        {
            (MissionKind.Play, MissionLevel.Easy, 3),
            (MissionKind.Damage, MissionLevel.Easy, 5000),
            (MissionKind.SideDamage, MissionLevel.Easy, 1000),
            (MissionKind.Win, MissionLevel.Medium, 2),
            (MissionKind.RearDamage, MissionLevel.Medium, 300),
            (MissionKind.Knockout, MissionLevel.Medium, 1),
            (MissionKind.WinWith, MissionLevel.Hard, 1),
            (MissionKind.Perfect, MissionLevel.Hard, 1),
            (MissionKind.CleanWin, MissionLevel.Hard, 1),
        };

        /// <summary>CleanWin: the robot keeps at least this share of its health.</summary>
        public const float CleanWinHealth = 0.4f;

        internal static readonly Reward[] LevelRewards =
        {
            new Reward(Currency.Coins, 50),
            new Reward(Currency.MetalScraps, 10),
            new Reward(Currency.Coins, 100),
        };
        internal static Reward AllDone = new Reward(Currency.PowerCells, 3);

        public static MissionLevel LevelOf(MissionKind kind)
        {
            foreach (var c in Catalogue) if (c.kind == kind) return c.level;
            return MissionLevel.Easy;
        }

        public static Reward RewardFor(MissionLevel level) => LevelRewards[(int)level];
        public static Reward AllDoneReward => AllDone;

        /// <summary>Seconds until the next day's missions.</summary>
        public static long SecondsLeft(long nowUnix) => DailyRewards.SecondsPerDay - nowUnix % DailyRewards.SecondsPerDay;

        /// <summary>
        /// Gives the day's missions when the day has changed: one of each level. Win with a robot needs a second robot
        /// (another one than <paramref name="selectedRobotId"/>), so a player with one robot gets another hard mission.
        /// Returns true when the missions are new.
        /// </summary>
        public static bool Refresh(MissionState s, long nowUnix, uint playerSeed, IReadOnlyList<string> ownedRobotIds, string selectedRobotId)
        {
            long day = DailyRewards.Day(nowUnix);
            if (s.Day == day && s.Today != null && s.Today.Count == PerDay) return false;
            s.Day = day;
            s.AllPaid = false;
            s.Today = new List<Mission>();
            var rng = new DetRandom((uint)day * 2654435761u ^ playerSeed * 40503u ^ 0x6D2B79F5u);
            rng.NextUInt();
            var others = new List<string>();
            if (ownedRobotIds != null)
                foreach (var id in ownedRobotIds)
                    if (!string.IsNullOrEmpty(id) && id != selectedRobotId && !others.Contains(id)) others.Add(id);
            for (int level = 0; level < PerDay; level++)
            {
                var choices = new List<(MissionKind kind, int goal)>();
                foreach (var c in Catalogue)
                    if ((int)c.level == level && (c.kind != MissionKind.WinWith || others.Count > 0)) choices.Add((c.kind, c.goal));
                var pick = choices[(int)(rng.NextUInt() % (uint)choices.Count)];
                var m = new Mission { Kind = pick.kind, Goal = pick.goal };
                if (m.Kind == MissionKind.WinWith) m.RobotId = others[(int)(rng.NextUInt() % (uint)others.Count)];
                s.Today.Add(m);
            }
            return true;
        }

        /// <summary>Whether a match of this kind counts.</summary>
        public static bool Counts(MatchSummary m) => !m.Left && (Milestones.PaysExtras(m.Mode) || m.Mode == MatchMode.Rumble || m.Mode == MatchMode.Hill || m.Mode == MatchMode.Gauntlet || m.Mode == MatchMode.Circuit || m.Mode == MatchMode.PushOut || m.Mode == MatchMode.Meltdown || m.Mode == MatchMode.BossBrawl || m.Mode == MatchMode.TeamBrawl);

        /// <summary>Adds a match to today's missions. Returns the missions it finished (to be paid once each).</summary>
        public static List<Mission> Record(MissionState s, MatchSummary m)
        {
            var finished = new List<Mission>();
            if (!Counts(m) || s.Today == null) return finished;
            foreach (var mission in s.Today)
            {
                if (mission.Done) continue;
                long add = mission.Kind switch
                {
                    MissionKind.Play => 1,
                    MissionKind.Damage => (long)MathF.Round(Math.Max(0f, m.Damage)),
                    MissionKind.SideDamage => (long)MathF.Round(Math.Max(0f, m.SideDamage)),
                    MissionKind.RearDamage => (long)MathF.Round(Math.Max(0f, m.RearDamage)),
                    MissionKind.Win => m.Won ? 1 : 0,
                    MissionKind.Knockout => m.Won && m.Reason == WinReason.Destroyed ? 1 : 0,
                    MissionKind.WinWith => m.Won && m.RobotId == mission.RobotId ? 1 : 0,
                    MissionKind.Perfect => m.Won && m.FinalBlow == FinalBlowRating.Perfect ? 1 : 0,
                    MissionKind.CleanWin => m.Won && m.HealthLeft >= CleanWinHealth ? 1 : 0,
                    _ => 0
                };
                mission.Progress = (int)Math.Min(mission.Goal, mission.Progress + add);
                if (mission.Progress < mission.Goal) continue;
                mission.Done = true;
                finished.Add(mission);
            }
            return finished;
        }

        /// <summary>
        /// Puts an edited or old save right: a day in the future or a mission that is not in the catalogue gives new missions,
        /// progress stays between 0 and the goal. Returns how many values were wrong.
        /// </summary>
        public static int Clean(MissionState s, long nowUnix)
        {
            int wrong = 0;
            bool valid = s.Today != null && s.Today.Count == PerDay && s.Day <= DailyRewards.Day(nowUnix);
            if (valid)
                foreach (var m in s.Today)
                {
                    if (m == null) { valid = false; break; }
                    int goal = -1;
                    foreach (var c in Catalogue) if (c.kind == m.Kind) goal = c.goal;
                    if (goal < 0 || m.Goal != goal) { valid = false; break; }
                    if (m.RobotId == null) m.RobotId = "";
                    int progress = Math.Clamp(m.Progress, 0, m.Goal);
                    if (progress != m.Progress || m.Done != (progress >= m.Goal)) wrong++;
                    m.Progress = progress;
                    m.Done = progress >= m.Goal;
                }
            if (valid) return wrong;
            if (s.Today != null && s.Today.Count > 0) wrong++;
            s.Day = -1;
            s.Today = new List<Mission>();
            s.AllPaid = false;
            return wrong;
        }

        /// <summary>True once, when all of today's missions are done: the bonus is due.</summary>
        public static bool TakeAllDoneBonus(MissionState s)
        {
            if (s.AllPaid || s.Today == null || s.Today.Count == 0) return false;
            foreach (var m in s.Today) if (!m.Done) return false;
            s.AllPaid = true;
            return true;
        }
    }
}
