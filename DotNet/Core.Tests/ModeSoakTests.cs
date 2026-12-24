using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>
    /// A soak of every crowd mode (the SoakTest tool plays duels): bots in every seat, random robots, add-ons and levels,
    /// played to the end. Every tick nothing may be NaN, out of the arena, over full health or naming a robot that is not
    /// there; every fight must end in time with each robot placed once; and the same seed must play the same fight.
    /// </summary>
    [TestFixture]
    public class ModeSoakTests
    {
        public enum Mode { Rumble, Hill, Push, Melt, Boss, Team }

        static RobotLoadout Random(ref DetRandom rng)
        {
            var robot = GameData.Robots[rng.Range(0, GameData.Robots.Count)];
            var options = GameData.AllAddOns().Where(robot.CanMount).ToList();
            var picked = new List<AddOnDef>();
            int want = rng.Range(0, RobotDef.AddOnSlots + 1);
            while (picked.Count < want && options.Count > 0)
            {
                int i = rng.Range(0, options.Count);
                var a = options[i];
                options.RemoveAt(i);
                if (GameData.ValidateAddOns(robot, picked.Concat(new[] { a }).ToList()) == null) picked.Add(a);
            }
            var l = RobotLoadout.For(robot, picked.ToArray());
            l.RobotLevel = l.PrimaryLevel = l.AddOnLevel = rng.Range(0, 6);
            return l;
        }

        static MatchState Create(Mode mode, uint seed)
        {
            var rng = new DetRandom(seed * 7919u + 13u);
            int n = mode switch { Mode.Rumble => rng.Range(Combat.Rumble.MinRobots, Combat.Rumble.MaxRobots + 1), Mode.Boss => 4, Mode.Melt => 6, Mode.Team => 6, _ => 4 };
            var all = new List<RobotLoadout>();
            for (int i = 0; i < n; i++) all.Add(Random(ref rng));
            switch (mode)
            {
                case Mode.Rumble: return Combat.Rumble.Create(Combat.Rumble.Scrapheap, all, seed);
                case Mode.Hill: return Combat.Hill.Create(Combat.Rumble.Scrapheap, all, seed);
                case Mode.Push: return PushOut.Create(PushOut.Plate, all, seed);
                case Mode.Melt: return Meltdown.Create(Meltdown.Foundry, all, seed);
                case Mode.Team: return TeamBrawl.Create(Combat.Rumble.Scrapheap, all.GetRange(0, n / 2), all.GetRange(n / 2, n / 2), seed);
                default:
                    var titan = all[n - 1];
                    all.RemoveAt(n - 1);
                    return BossBrawl.Create(Arenas.FurnacePit, all, titan, seed);
            }
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Finite(Vec2 v) => Finite(v.X) && Finite(v.Y);

        /// <summary>Plays one fight to its end, checking every tick; returns what went wrong (empty: nothing) and a fingerprint of the end.</summary>
        static (List<string> problems, string end) Play(Mode mode, uint seed)
        {
            var s = Create(mode, seed);
            int n = s.Robots.Length;
            var bots = Enumerable.Range(0, n).Select(i => new BotBrain(i, (BotDifficulty)(int)((seed + (uint)i) % 3u), seed * 31u + (uint)i)
                { Style = (BotStyle)(int)((seed / 3u + (uint)i) % 4u) }).ToArray();
            var inputs = new InputCmd[n];
            var problems = new List<string>();
            int limit = (int)((SimConstants.CountdownSeconds + s.FightSeconds + SimConstants.FinalBlowSeconds + 2f) * SimConstants.TickRate);
            int t = 0;
            for (; t < limit && !s.IsOver && problems.Count < 5; t++)
            {
                for (int i = 0; i < n; i++)
                {
                    inputs[i] = bots[i].Think(s);
                    // Someone has to tap in the Final Blow now and then
                    if (s.Phase == MatchPhase.FinalBlow && (t + i) % 37 == 0) inputs[i].Buttons |= InputButtons.FinalBlowTap;
                }
                Simulation.Step(s, inputs);
                foreach (var r in s.Robots)
                {
                    string who = $"t{t} {mode} robot {r.Slot} ({r.Def.Id})";
                    if (!Finite(r.Pos) || !Finite(r.Vel) || !Finite(r.Knock) || !Finite(r.Heading) || !Finite(r.Health) || !Finite(r.Energy))
                        problems.Add($"{who}: not a number");
                    if (r.Health > r.MaxHealth + 0.01f) problems.Add($"{who}: health {r.Health} over {r.MaxHealth}");
                    if (r.Energy < -0.01f || r.Energy > r.Stats.Energy + 0.01f) problems.Add($"{who}: energy {r.Energy}");
                    if (r.InPlay && !r.Fell && s.Arena.EdgeDistance(r.Pos) > s.Arena.HalfSize + 0.05f) problems.Add($"{who}: outside the arena at {r.Pos}");
                    foreach (var sh in r.Shields) if (sh.Health < -0.01f || sh.Health > sh.MaxHealth + 0.01f) problems.Add($"{who}: shield {sh.Health}");
                }
                foreach (var e in s.Events)
                {
                    bool robotOk = e.Type == SimEventType.MatchEnd ? e.Robot >= -1 && e.Robot < n : e.Robot >= 0 && e.Robot < n;
                    if (!robotOk || e.Other < -2 || e.Other >= n) problems.Add($"t{t} {mode}: {e.Type} names robots {e.Robot} and {e.Other}");
                    if (!Finite(e.Amount) || !Finite(e.Position)) problems.Add($"t{t} {mode}: {e.Type} carries a number that is not one");
                    if ((e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) && (e.Amount < 0f || e.Absorbed < 0f))
                        problems.Add($"t{t} {mode}: {e.Type} of {e.Amount} (soaked {e.Absorbed})");
                    if ((e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) && s.Robots[e.Robot].Team == s.Robots[e.Other].Team)
                        problems.Add($"t{t} {mode}: robot {e.Robot} hit its own team-mate {e.Other}");
                }
            }
            if (!s.IsOver) problems.Add($"{mode}: not over after {t} ticks ({s.Phase}, fight {s.FightTime:0.0} s)");
            else
            {
                if (s.Winner < -1 || s.Winner >= n) problems.Add($"{mode}: winner {s.Winner}");
                if (mode != Mode.Boss && mode != Mode.Team && s.Reason != WinReason.Forfeit && s.Winner >= 0)
                {
                    var places = s.Robots.Select(r => r.Place).OrderBy(p => p).ToArray();
                    if (!places.SequenceEqual(Enumerable.Range(1, n))) problems.Add($"{mode}: places {string.Join(",", s.Robots.Select(r => r.Place))} ({s.Reason})");
                    if (s.Robots[s.Winner].Place != 1) problems.Add($"{mode}: the winner {s.Winner} is placed {s.Robots[s.Winner].Place}");
                }
            }
            string end = $"{s.Tick}|{s.Winner}|{s.Reason}|" + string.Join(";", s.Robots.Select(r => $"{r.Pos.X:R},{r.Pos.Y:R},{r.Health:R},{r.Place},{r.Knockouts}"));
            return (problems, end);
        }

        static IEnumerable<TestCaseData> Cases()
        {
            foreach (Mode m in Enum.GetValues(typeof(Mode)))
                yield return new TestCaseData(m).SetName($"Every_{m}_fight_plays_to_a_sound_end");
        }

        [TestCaseSource(nameof(Cases))]
        public void Every_fight_plays_to_a_sound_end(Mode mode)
        {
            var all = new List<string>();
            for (uint seed = 1; seed <= 24; seed++)
            {
                var (problems, end) = Play(mode, seed);
                all.AddRange(problems.Take(3).Select(p => $"seed {seed}: {p}"));
                if (seed % 6 == 0)
                {
                    var (_, again) = Play(mode, seed);
                    if (again != end) all.Add($"seed {seed}: the same seed played a different fight");
                }
            }
            Assert.That(all, Is.Empty, string.Join("\n", all.Take(25)));
        }
    }
}
