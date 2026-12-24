using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>
    /// Every save cleaner against saves filled with nonsense (extreme numbers, NaN, nulls, unknown and real ids, enums out
    /// of range): it never throws, and what it leaves is clean (a second pass finds nothing wrong).
    /// </summary>
    [TestFixture]
    public class SaveFuzzTests
    {
        const long Now = 20_003L * DailyRewards.SecondsPerDay + 3600;
        const int Seeds = 300;

        sealed class Scrambler
        {
            readonly Random _rng;
            readonly string[] _ids;
            public Scrambler(int seed)
            {
                _rng = new Random(seed);
                var ids = new List<string> { null, "", "x", "r_" + ProfileCheck.StarterRobot, "a1", "a2", "r1", "r2", "p_1" };
                ids.AddRange(GameData.Robots.Select(r => r.Id));
                foreach (Tier t in Enum.GetValues(typeof(Tier))) ids.AddRange(GameData.AllAddOns(t).Select(a => a.Id));
                ids.AddRange(Circuit.Events.Select(e => e.Id));
                ids.AddRange(Cosmetics.Finishes);
                ids.AddRange(Trials.All.Select(t => t.Id));
                _ids = ids.ToArray();
            }

            T Pick<T>(params T[] from) => from[_rng.Next(from.Length)];

            public object Value(Type t, int depth)
            {
                if (t == typeof(int)) return Pick(int.MinValue, -7, -1, 0, 1, 2, 3, 5, 7, 63, 1000, int.MaxValue);
                if (t == typeof(long)) return Pick(long.MinValue, -1L, 0L, 1L, 3L, Now / DailyRewards.SecondsPerDay, Now, Gauntlet.Week(Now), 999_999_999_999L, long.MaxValue);
                if (t == typeof(uint)) return Pick(0u, 1u, 0xD9A21BFFu, uint.MaxValue);
                if (t == typeof(float)) return Pick(float.NaN, float.NegativeInfinity, float.PositiveInfinity, -1f, 0f, 0.5f, 1f, 2f);
                if (t == typeof(bool)) return _rng.Next(2) == 0;
                if (t == typeof(string)) return Pick(_ids);
                if (t.IsEnum)
                {
                    var values = Enum.GetValues(t);
                    return _rng.Next(5) == 0 ? Enum.ToObject(t, Pick(-1, 99)) : values.GetValue(_rng.Next(values.Length));
                }
                if (t.IsArray)
                {
                    if (_rng.Next(6) == 0) return null;
                    var a = Array.CreateInstance(t.GetElementType(), Pick(0, 1, 3, 4, 9));
                    for (int i = 0; i < a.Length; i++) a.SetValue(Value(t.GetElementType(), depth + 1), i);
                    return a;
                }
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
                {
                    if (_rng.Next(8) == 0) return null;
                    var list = (IList)Activator.CreateInstance(t);
                    int n = depth > 2 ? 0 : _rng.Next(6);
                    for (int i = 0; i < n; i++) list.Add(_rng.Next(8) == 0 && !t.GetGenericArguments()[0].IsValueType ? null : Value(t.GetGenericArguments()[0], depth + 1));
                    return list;
                }
                if (t.IsClass && t.GetConstructor(Type.EmptyTypes) != null && depth < 3)
                {
                    var o = Activator.CreateInstance(t);
                    Fill(o, depth + 1);
                    return o;
                }
                return t.IsValueType ? Activator.CreateInstance(t) : null;
            }

            public T Fill<T>(T o, int depth = 0)
            {
                foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!f.IsInitOnly && _rng.Next(3) != 0) f.SetValue(o, Value(f.FieldType, depth));
                return o;
            }

            public List<T> ListOf<T>() where T : class, new()
            {
                var list = new List<T>();
                int n = _rng.Next(7);
                for (int i = 0; i < n; i++) list.Add(_rng.Next(8) == 0 ? null : Fill(new T(), 1));
                return list;
            }
        }

        static IEnumerable<int> All => Enumerable.Range(1, Seeds);

        [Test]
        public void The_gauntlet_cleaner_never_throws_and_leaves_it_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var s = new Scrambler(seed).Fill(new GauntletState());
                Assert.DoesNotThrow(() => Gauntlet.Clean(s, Now), $"seed {seed}");
                Assert.That(Gauntlet.Clean(s, Now), Is.Zero, $"seed {seed}");
            }
        }

        [Test]
        public void The_circuit_cleaner_never_throws_and_leaves_it_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var s = new Scrambler(seed).Fill(new CircuitState());
                Assert.DoesNotThrow(() => Circuit.Clean(s), $"seed {seed}");
                Assert.That(Circuit.Clean(s), Is.Zero, $"seed {seed}");
            }
        }

        [Test]
        public void The_weekend_cleaner_never_throws_and_leaves_it_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var s = new Scrambler(seed).Fill(new WeekendState());
                if (s.Flags != null) s.Flags.Add(Weekend.Events[seed % Weekend.Events.Length].FlagId);
                Assert.DoesNotThrow(() => Weekend.Clean(s, Now), $"seed {seed}");
                Assert.That(Weekend.Clean(s, Now), Is.Zero, $"seed {seed}");
                // and a weekend's fight counts after it without a fault (Now + 1 day is a Tuesday; the Friday after is a weekend)
                long friday = Weekend.StartDay(Weekend.NextWeek(Now)) * DailyRewards.SecondsPerDay + 3600;
                Assert.DoesNotThrow(() => Weekend.Count(s, friday, 5000), $"seed {seed}");
            }
        }

        [Test]
        public void The_mission_cleaners_never_throw_and_leave_them_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var sc = new Scrambler(seed);
                var d = sc.Fill(new MissionState());
                var w = sc.Fill(new WeeklyState());
                Assert.DoesNotThrow(() => DailyMissions.Clean(d, Now), $"seed {seed}");
                Assert.DoesNotThrow(() => WeeklyMissions.Clean(w, Now), $"seed {seed}");
                Assert.That(DailyMissions.Clean(d, Now), Is.Zero, $"seed {seed}");
                Assert.That(WeeklyMissions.Clean(w, Now), Is.Zero, $"seed {seed}");
            }
        }

        [Test]
        public void The_mastery_finisher_and_paint_cleaners_never_throw_and_leave_them_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var sc = new Scrambler(seed);
                var m = sc.ListOf<MasteryRecord>();
                var f = sc.ListOf<FinisherRecord>();
                var paint = sc.Fill(new Customisation());
                var trials = sc.ListOf<TrialRecord>();
                Assert.DoesNotThrow(() => Trials.Clean(trials), $"seed {seed}");
                Assert.That(Trials.Clean(trials), Is.Zero, $"seed {seed}");
                foreach (var t in trials) Assert.DoesNotThrow(() => Trials.Record(trials, t.Id, 99, new[] { 1, 2, 3 }), $"seed {seed}: a run after loading");
                var ghosts = sc.ListOf<GhostRecord>();
                Assert.DoesNotThrow(() => Trials.Clean(ghosts), $"seed {seed}");
                Assert.That(Trials.Clean(ghosts), Is.Zero, $"seed {seed}");
                Assert.DoesNotThrow(() => Mastery.Clean(m), $"seed {seed}");
                Assert.DoesNotThrow(() => Finishers.Clean(f), $"seed {seed}");
                Customisation clean = null;
                Assert.DoesNotThrow(() => clean = Cosmetics.Clean(paint), $"seed {seed}");
                Assert.That(Mastery.Clean(m), Is.Zero, $"seed {seed}");
                Assert.That(Finishers.Clean(f), Is.Zero, $"seed {seed}");
                var again = Cosmetics.Clean(clean);
                foreach (var field in typeof(Customisation).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var a = field.GetValue(clean);
                    var b = field.GetValue(again);
                    if (a is string[] x && b is string[] y) Assert.That(y, Is.EqualTo(x), $"seed {seed}: {field.Name}");
                    else Assert.That(b, Is.EqualTo(a), $"seed {seed}: {field.Name}");
                }
            }
        }

        [Test]
        public void The_profile_cleaner_never_throws_and_leaves_it_clean([ValueSource(nameof(Few))] int block)
        {
            foreach (int seed in Block(block))
            {
                var sc = new Scrambler(seed);
                var robots = sc.ListOf<RobotInstance>();
                var addOns = sc.ListOf<AddOnInstance>();
                var repairs = sc.ListOf<RepairJob>();
                var login = sc.Fill(new DailyRewards.LoginState());
                var balances = new long[Enum.GetValues(typeof(Currency)).Length];
                for (int i = 0; i < balances.Length; i++) balances[i] = (long)sc.Value(typeof(long), 0);
                Assert.DoesNotThrow(() => ProfileCheck.Clean(robots, addOns, repairs, login, balances, Now), $"seed {seed}");
                Assert.That(ProfileCheck.Clean(robots, addOns, repairs, login, balances, Now), Is.Zero, $"seed {seed}");
                Assert.That(robots.Count(r => r.IsStarter), Is.EqualTo(1), $"seed {seed}: one starter");
                foreach (var r in robots)
                {
                    Assert.That(r.AddOnIds, Is.Not.Null.And.Length.EqualTo(RobotDef.AddOnSlots), $"seed {seed}");
                    // (the parts are the client's: LocalPlayer puts PartIds right with the inventory)
                    Assert.That(r.Condition, Is.InRange(0f, 1f), $"seed {seed}");
                }
            }
        }

        // The seeds in a few blocks, so a failure names its block without hundreds of test cases
        static readonly int[] Few = { 0, 1, 2 };
        static IEnumerable<int> Block(int b) => All.Where(s => s % Few.Length == b);
    }
}
