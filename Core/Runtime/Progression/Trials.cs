using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    public enum TrialKind { Dodge, Punish, Damage, Course }

    public enum Medal { None, Bronze, Silver, Gold }

    /// <summary>One skill trial: what it scores, for how long, against which dummy, and its medal targets.</summary>
    public sealed class TrialDef
    {
        public string Id;
        public TrialKind Kind;
        /// <summary>Where it is played (an arena's id).</summary>
        public string Arena = Arenas.ScrapYard.Id;
        public float Seconds;
        /// <summary>The dummy strikes back (the sparring dummy, Appendix A 6n); else it stands still.</summary>
        public bool Sparring;
        /// <summary>Bronze, silver and gold. Null: set for each robot from what the Hard bot scores with it (<see cref="Trials.Par"/>).</summary>
        public int[] Targets;
        /// <summary>With no fixed targets: bronze, silver and gold as shares of the bot's score.</summary>
        public float[] ParShares;
        /// <summary>Targets set from the bot's score are rounded to this (tens of damage; single gates).</summary>
        public int Step = 10;
    }

    /// <summary>The player's best in a trial and the best medal won (kept in the profile).</summary>
    [Serializable]
    public sealed class TrialRecord
    {
        public string Id = "";
        public int Best;
        /// <summary>The best medal won (a <see cref="Medal"/>): each medal's reward is paid the first time only.</summary>
        public int Medal;
    }

    /// <summary>A robot's best drive on a dodge course, to race against (kept in the profile).</summary>
    [Serializable]
    public sealed class GhostRecord
    {
        public string Trial = "";
        public string Robot = "";
        /// <summary>The drive (<see cref="CourseGhost.Encode"/>).</summary>
        public string Drive = "";
    }

    /// <summary>What a trial run came to.</summary>
    public sealed class TrialResult
    {
        public string Id;
        public int Score;
        public int[] Targets;
        public Medal Medal;
        public bool NewBest;
        /// <summary>On a dodge course: the best drive with this robot, now its ghost.</summary>
        public bool RobotBest;
        public int Best;
        /// <summary>Medals won for the first time in this run (a jump from none to silver wins bronze and silver), with what each pays.</summary>
        public List<(Medal medal, Reward reward)> NewMedals = new List<(Medal, Reward)>();
    }

    /// <summary>
    /// Skill trials (README.md, 7j): short timed drills in Practice that each teach one thing (dodging,
    /// hitting back, steady damage), scored, with bronze, silver and gold medals. Each medal pays once, the first time
    /// it is won; a trial can be played again as often as wanted, for a better score. The damage race's targets are set for
    /// the robot being driven, from what the game's Hard bot scores with the very same robot in the same drill: gold comes close to it.
    /// </summary>
    public static class Trials
    {
        public static readonly TrialDef[] All =
        {
            // A strike is readied in sight for 0.8 s, about one every 2.4 s while the player stays near: 18 or 19 in 45 s
            new TrialDef { Id = "dodge", Kind = TrialKind.Dodge, Seconds = 45f, Sparring = true, Targets = new[] { 5, 10, 14 } },
            // A hit within 1.2 s of a dodge; a perfect scripted player manages 6 to 19 in 45 s, depending on the robot
            new TrialDef { Id = "punish", Kind = TrialKind.Punish, Seconds = 45f, Sparring = true, Targets = new[] { 2, 4, 6 } },
            new TrialDef { Id = "damage", Kind = TrialKind.Damage, Seconds = 30f, ParShares = new[] { 0.5f, 0.75f, 0.95f } },
            // The dodge course (Combat.DodgeCourse): gates past the floor blades and through the striking dummy's reach,
            // targets set for the robot from a plain driver that never waits for either
            new TrialDef { Id = "course", Kind = TrialKind.Course, Seconds = 45f, Sparring = true, ParShares = new[] { 0.5f, 0.75f, 1.0f }, Step = 1 },
            // The same in the other arenas, over their own hazards: the flame vents; the coil and the live floor grids; the hammers
            new TrialDef { Id = "course_furnace", Kind = TrialKind.Course, Arena = Arenas.FurnacePit.Id, Seconds = 45f, Sparring = true, ParShares = new[] { 0.5f, 0.75f, 1.0f }, Step = 1 },
            new TrialDef { Id = "course_substation", Kind = TrialKind.Course, Arena = Arenas.Substation.Id, Seconds = 45f, Sparring = true, ParShares = new[] { 0.5f, 0.75f, 1.0f }, Step = 1 },
            new TrialDef { Id = "course_cage", Kind = TrialKind.Course, Arena = Arenas.Cage.Id, Seconds = 45f, Sparring = true, ParShares = new[] { 0.5f, 0.75f, 0.95f }, Step = 1 }, // (two short hammer blows a lap: timing them gains less, so gold asks a little less)
        };

        /// <summary>What each medal pays, the first time it is won in a trial: bronze, silver, gold.</summary>
        public static readonly Reward[] MedalRewards =
        {
            new Reward(Currency.Coins, 50),
            new Reward(Currency.Coins, 100),
            new Reward(Currency.PowerCells, 2),
        };

        public static TrialDef Get(string id) => Array.Find(All, t => t.Id == id);

        /// <summary>A trial's three targets: its own, or shares of the bot's score rounded to the trial's step (each above the one before).</summary>
        public static int[] TargetsFor(TrialDef t, float par)
        {
            if (t.Targets != null) return (int[])t.Targets.Clone();
            var r = new int[3];
            for (int i = 0; i < 3; i++)
            {
                int v = (int)MathF.Round(par * t.ParShares[i] / t.Step) * t.Step;
                r[i] = Math.Max(i == 0 ? t.Step : r[i - 1] + t.Step, v);
            }
            return r;
        }

        /// <summary>The bot's score in a trial with targets set for the robot: the damage race's, or the dodge course's.</summary>
        public static float Par(TrialDef t, ArenaDef arena, RobotLoadout player, RobotLoadout dummy)
            => t.Kind == TrialKind.Course ? CoursePar(arena, player, dummy, t.Seconds) : Par(arena, player, dummy, t.Seconds);

        /// <summary>A course's par is the average of this many runs, each setting off this many seconds later than the last.</summary>
        public const int CourseRuns = 6;
        const float CourseStagger = 0.7f;

        /// <summary>
        /// A dodge course's par: gates reached in the time by <see cref="DodgeCourse.Drive"/> with the player's own robot, the
        /// sparring dummy striking at it as it passes. The driver never looks at the hazards, so where it meets them is luck: the
        /// average over several starting moments takes most of that luck out of the targets. Nothing in it is random.
        /// </summary>
        public static float CoursePar(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, float seconds)
        {
            float sum = 0f;
            for (int i = 0; i < CourseRuns; i++) sum += CourseRun(arena, player, dummy, seconds, i * CourseStagger, null);
            return sum / CourseRuns;
        }

        /// <summary>
        /// The gold pace as a ghost to race (<see cref="CourseGhost"/>), for a robot with no run of its own on the course yet: of
        /// the runs that set the targets, the slowest that still wins gold.
        /// </summary>
        public static CourseGhost PaceGhost(TrialDef t, ArenaDef arena, RobotLoadout player, RobotLoadout dummy)
        {
            var runs = new CourseGhost[CourseRuns];
            float sum = 0f;
            for (int i = 0; i < CourseRuns; i++) sum += CourseRun(arena, player, dummy, t.Seconds, i * CourseStagger, runs[i] = new CourseGhost());
            int gold = TargetsFor(t, sum / CourseRuns)[2];
            CourseGhost pick = null;
            foreach (var r in runs) if (r.Passed >= gold && (pick == null || r.Passed < pick.Passed)) pick = r;
            if (pick == null) foreach (var r in runs) if (pick == null || r.Passed > pick.Passed) pick = r; // (a very slow robot, whose gold is the least there is)
            return pick;
        }

        /// <summary>The par runs set off at different moments, up to a few seconds late: a pit that opens as the time is up must not open early for them.</summary>
        static ArenaDef PitShut(ArenaDef a) => new ArenaDef
        {
            Id = a.Id, Name = a.Name, HalfSize = a.HalfSize, Octagon = a.Octagon, Pad = a.Pad, Hazards = a.Hazards.FindAll(h => h.Type != HazardType.Pit),
        };

        static int CourseRun(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, float seconds, float wait, CourseGhost ghost)
        {
            var s = Simulation.CreateTraining(PitShut(arena), player, dummy, 7919u);
            s.Sparring = true;
            var spar = new SparringDummy();
            var course = new DodgeCourse(arena);
            seconds += wait; // the wait is not counted
            int guard = (int)((seconds + 10f) / SimConstants.Dt);
            while (course.TimeLeft(s, seconds) > 0f && guard-- > 0)
            {
                bool go = s.Phase == MatchPhase.Fighting && s.FightTime >= wait;
                Simulation.Step(s, go ? course.Drive(s) : InputCmd.Idle, spar.Think(s));
                spar.Observe(s);
                course.Observe(s);
                if (go) ghost?.Record(s.Robots[0].Pos, s.Robots[0].Heading, course.Passed, course.Clock(s) - wait);
            }
            return course.Passed;
        }

        /// <summary>Drives kept in the profile, the latest ones raced (each about 2.5 KB).</summary>
        public const int GhostsKept = 8;

        /// <summary>
        /// Keeps a drive as the robot's ghost on a course when it beats the one there: more gates, or as many and the last one
        /// sooner. Each robot has its own (a light robot's run is no race for a heavy one). True when it was kept.
        /// </summary>
        public static bool KeepGhost(List<GhostRecord> kept, string trial, string robot, CourseGhost run)
        {
            if (run == null || run.Passed == 0) return false;
            var old = GhostOf(kept, trial, robot);
            if (old != null && (run.Passed < old.Passed || run.Passed == old.Passed && run.GateAt(run.Passed) >= old.GateAt(old.Passed))) return false;
            kept.RemoveAll(g => g.Trial == trial && g.Robot == robot);
            kept.Add(new GhostRecord { Trial = trial, Robot = robot, Drive = run.Encode() });
            if (kept.Count > GhostsKept) kept.RemoveRange(0, kept.Count - GhostsKept);
            return true;
        }

        /// <summary>The robot's best drive on a course, or null.</summary>
        public static CourseGhost GhostOf(List<GhostRecord> kept, string trial, string robot)
            => CourseGhost.Decode(kept.Find(g => g.Trial == trial && g.Robot == robot)?.Drive);

        /// <summary>Drops ghosts of an edited or old save that cannot be raced. Returns how many.</summary>
        public static int Clean(List<GhostRecord> kept)
        {
            var seen = new HashSet<string>();
            int wrong = kept.RemoveAll(g => g == null || Get(g.Trial)?.Kind != TrialKind.Course || g.Robot == null || !seen.Add(g.Trial + "|" + g.Robot) || CourseGhost.Decode(g.Drive) == null);
            if (kept.Count > GhostsKept) { wrong += kept.Count - GhostsKept; kept.RemoveRange(0, kept.Count - GhostsKept); }
            return wrong;
        }

        public static Medal MedalFor(int score, int[] targets)
        {
            var m = Medal.None;
            for (int i = 0; i < targets.Length; i++) if (score >= targets[i]) m = (Medal)(i + 1);
            return m;
        }

        public static TrialRecord RecordOf(List<TrialRecord> records, string id)
        {
            var r = records.Find(x => x.Id == id);
            if (r == null) records.Add(r = new TrialRecord { Id = id });
            return r;
        }

        /// <summary>Counts a run: the best kept, and the medals won for the first time with what they pay.</summary>
        public static TrialResult Record(List<TrialRecord> records, string id, int score, int[] targets)
        {
            var rec = RecordOf(records, id);
            var res = new TrialResult { Id = id, Score = score, Targets = targets, Medal = MedalFor(score, targets) };
            res.NewBest = score > rec.Best;
            if (res.NewBest) rec.Best = score;
            res.Best = rec.Best;
            for (int m = rec.Medal + 1; m <= (int)res.Medal; m++) res.NewMedals.Add(((Medal)m, MedalRewards[m - 1]));
            rec.Medal = Math.Max(rec.Medal, (int)res.Medal);
            return res;
        }

        /// <summary>Puts an edited or old save right: unknown trials and repeats dropped, medals and bests in range. Returns how many were wrong.</summary>
        public static int Clean(List<TrialRecord> records)
        {
            int wrong = records.RemoveAll(r => r == null || Get(r.Id) == null);
            var seen = new HashSet<string>();
            wrong += records.RemoveAll(r => !seen.Add(r.Id));
            foreach (var r in records)
            {
                if (r.Best < 0) { r.Best = 0; wrong++; }
                int medal = Math.Clamp(r.Medal, (int)Medal.None, (int)Medal.Gold);
                if (medal != r.Medal) { r.Medal = medal; wrong++; } // below none, the next run would pay medals that do not exist
            }
            return wrong;
        }

        public static int Golds(List<TrialRecord> records)
        {
            int n = 0;
            foreach (var r in records) if (r.Medal >= (int)Medal.Gold && Get(r.Id) != null) n++;
            return n;
        }

        /// <summary>How many runs the damage race's par is the average of: one bot run varies a lot (Bulwark 540 to 1,440).</summary>
        public const int ParRuns = 5;

        /// <summary>
        /// The bot's score in the damage race: the Hard bot drives the player's own robot against the standing dummy in the
        /// same arena for the trial's time, in the simulation alone, the average of <see cref="ParRuns"/> runs (fixed seeds:
        /// the same robot always gets the same targets).
        /// </summary>
        public static float Par(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, float seconds)
        {
            float sum = 0f;
            for (int i = 0; i < ParRuns; i++) sum += ParRun(arena, player, dummy, seconds, 7919u * (uint)(i + 1));
            return sum / ParRuns;
        }

        static float ParRun(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, float seconds, uint seed)
        {
            var s = Simulation.CreateTraining(arena, player, dummy, seed);
            var bot = new BotBrain(0, BotDifficulty.Hard, seed);
            int guard = (int)((seconds + 10f) / SimConstants.Dt);
            while (s.FightTime < seconds && guard-- > 0)
                Simulation.Step(s, bot.Think(s), InputCmd.Idle);
            return s.Robots[0].DamageDealt;
        }
    }
}
