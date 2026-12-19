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

    /// <summary>What a trial run came to.</summary>
    public sealed class TrialResult
    {
        public string Id;
        public int Score;
        public int[] Targets;
        public Medal Medal;
        public bool NewBest;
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

        /// <summary>
        /// The dodge course's par: gates reached in the time by <see cref="DodgeCourse.Drive"/> with the player's own robot, the
        /// sparring dummy striking at it as it passes. One run: nothing in it is random.
        /// </summary>
        public static float CoursePar(ArenaDef arena, RobotLoadout player, RobotLoadout dummy, float seconds)
        {
            var s = Simulation.CreateMatch(arena, player, dummy, 7919u);
            s.Training = true;
            s.Sparring = true;
            var spar = new SparringDummy();
            var course = new DodgeCourse();
            int guard = (int)((seconds + 10f) / SimConstants.Dt);
            while (course.TimeLeft(s, seconds) > 0f && guard-- > 0)
            {
                Simulation.Step(s, course.Drive(s), spar.Think(s));
                spar.Observe(s);
                course.Observe(s);
            }
            return course.Passed;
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
            var s = Simulation.CreateMatch(arena, player, dummy, seed);
            s.Training = true;
            var bot = new BotBrain(0, BotDifficulty.Hard, seed);
            int guard = (int)((seconds + 10f) / SimConstants.Dt);
            while (s.FightTime < seconds && guard-- > 0)
                Simulation.Step(s, bot.Think(s), InputCmd.Idle);
            return s.Robots[0].DamageDealt;
        }
    }
}
