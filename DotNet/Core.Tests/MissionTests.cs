using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Daily missions: three a day, counted from paid matches, paid once.</summary>
    [TestFixture]
    public class MissionTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        const long T0 = 20_000 * Day + 3600;
        static readonly string[] Owned = { "brawler_bolt", "striker_dart", "jugg_anvil" };

        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static MissionState Fresh(long now = T0, uint seed = 7, string[] owned = null)
        {
            var s = new MissionState();
            DailyMissions.Refresh(s, now, seed, owned ?? Owned, "brawler_bolt");
            return s;
        }

        static MatchSummary Match(bool won, float damage = 0f, MatchMode mode = MatchMode.QuickMatch) => new MatchSummary
        {
            Mode = mode, Won = won, Reason = won ? WinReason.Destroyed : WinReason.None, FinalBlow = won ? FinalBlowRating.Perfect : FinalBlowRating.None,
            Damage = damage, SideDamage = damage, RearDamage = damage, HealthLeft = won ? 0.9f : 0f, RobotId = "striker_dart",
        };

        [Test]
        public void Each_day_brings_one_easy_one_medium_and_one_hard_mission()
        {
            for (long d = 0; d < 30; d++)
            {
                var s = Fresh(T0 + d * Day);
                Assert.That(s.Today.Select(m => m.Level), Is.EqualTo(new[] { MissionLevel.Easy, MissionLevel.Medium, MissionLevel.Hard }));
                Assert.That(s.Today.All(m => m.Goal > 0 && m.Progress == 0 && !m.Done));
            }
        }

        [Test]
        public void The_same_day_and_player_give_the_same_missions_and_they_change_over_days()
        {
            string Key(MissionState s) => string.Join(",", s.Today.Select(m => m.Kind + m.RobotId));
            Assert.That(Key(Fresh(T0)), Is.EqualTo(Key(Fresh(T0 + 3000))), "the server can give the same ones");
            var seen = new HashSet<string>();
            for (long d = 0; d < 30; d++) seen.Add(Key(Fresh(T0 + d * Day)));
            Assert.That(seen.Count, Is.GreaterThan(5));
            var kinds = Enumerable.Range(0, 60).SelectMany(d => Fresh(T0 + d * Day).Today.Select(m => m.Kind)).Distinct().Count();
            Assert.That(kinds, Is.EqualTo(9), "every kind of mission comes up");
        }

        [Test]
        public void Refresh_keeps_the_day_and_its_progress_until_the_next_day()
        {
            var s = Fresh();
            DailyMissions.Record(s, Match(true, 100f));
            Assert.That(DailyMissions.Refresh(s, T0 + 3000, 7, Owned, "brawler_bolt"), Is.False);
            Assert.That(s.Today.Any(m => m.Progress > 0));
            Assert.That(DailyMissions.Refresh(s, T0 + Day, 7, Owned, "brawler_bolt"), Is.True);
            Assert.That(s.Today.All(m => m.Progress == 0));
        }

        [Test]
        public void Win_with_a_robot_names_another_robot_and_needs_one()
        {
            for (long d = 0; d < 60; d++)
            {
                foreach (var m in Fresh(T0 + d * Day).Today.Where(m => m.Kind == MissionKind.WinWith))
                    Assert.That(m.RobotId, Is.AnyOf("striker_dart", "jugg_anvil"));
                Assert.That(Fresh(T0 + d * Day, owned: new[] { "brawler_bolt" }).Today.Any(m => m.Kind == MissionKind.WinWith), Is.False, "only one robot");
            }
        }

        [Test]
        public void Paid_matches_count_and_finish_missions_once()
        {
            var s = new MissionState { Day = DailyRewards.Day(T0), Today = new List<Mission>
            {
                new Mission { Kind = MissionKind.Play, Goal = 3 },
                new Mission { Kind = MissionKind.Win, Goal = 2 },
                new Mission { Kind = MissionKind.WinWith, Goal = 1, RobotId = "jugg_anvil" },
            } };
            Assert.That(DailyMissions.Record(s, Match(true)), Is.Empty);
            Assert.That(DailyMissions.Record(s, Match(false)), Is.Empty);
            var done = DailyMissions.Record(s, Match(true));
            Assert.That(done.Select(m => m.Kind), Is.EquivalentTo(new[] { MissionKind.Play, MissionKind.Win }));
            Assert.That(DailyMissions.Record(s, Match(true)), Is.Empty, "never paid twice");
            Assert.That(s.Today[0].Progress, Is.EqualTo(3), "progress stops at the goal");
            Assert.That(DailyMissions.TakeAllDoneBonus(s), Is.False, "one is left");
            var win = Match(true);
            win.RobotId = "jugg_anvil";
            Assert.That(DailyMissions.Record(s, win).Single().Kind, Is.EqualTo(MissionKind.WinWith));
            Assert.That(DailyMissions.TakeAllDoneBonus(s), Is.True);
            Assert.That(DailyMissions.TakeAllDoneBonus(s), Is.False, "the bonus once");
        }

        [Test]
        public void Practice_friendly_and_leaving_count_nothing()
        {
            var s = Fresh();
            DailyMissions.Record(s, Match(true, 9999f, MatchMode.Practice));
            DailyMissions.Record(s, Match(true, 9999f, MatchMode.Friendly));
            var left = Match(false, 9999f);
            left.Left = true;
            DailyMissions.Record(s, left);
            Assert.That(s.Today.All(m => m.Progress == 0));
            DailyMissions.Record(s, Match(false, 10f, MatchMode.BotBackfill));
            Assert.That(s.Today[0].Progress, Is.GreaterThan(0), "a bot match counts");
        }

        [Test]
        public void Each_kind_counts_what_it_says()
        {
            Mission M(MissionKind k, int goal) => new Mission { Kind = k, Goal = goal };
            var s = new MissionState { Today = new List<Mission> { M(MissionKind.Damage, 5000), M(MissionKind.RearDamage, 300), M(MissionKind.CleanWin, 1) } };
            var m = new MatchSummary { Mode = MatchMode.QuickMatch, Won = true, Damage = 2400.4f, RearDamage = 120f, HealthLeft = 0.39f };
            DailyMissions.Record(s, m);
            Assert.That(s.Today.Select(x => x.Progress), Is.EqualTo(new[] { 2400, 120, 0 }), "39% is not a clean win");
            var k = new List<Mission> { M(MissionKind.Knockout, 1), M(MissionKind.Perfect, 1), M(MissionKind.SideDamage, 1000) };
            s = new MissionState { Today = k };
            DailyMissions.Record(s, new MatchSummary { Mode = MatchMode.QuickMatch, Won = true, Reason = WinReason.Timeout, FinalBlow = FinalBlowRating.Excellent, SideDamage = -5f });
            Assert.That(k.Select(x => x.Progress), Is.EqualTo(new[] { 0, 0, 0 }), "on points, not Perfect, no negative damage");
        }

        [Test]
        public void Rewards_grow_with_the_level_and_come_from_the_tuning_file()
        {
            Assert.That(DailyMissions.RewardFor(MissionLevel.Easy).Amount, Is.GreaterThan(0));
            Assert.That(DailyMissions.RewardFor(MissionLevel.Hard).Amount, Is.GreaterThan(DailyMissions.RewardFor(MissionLevel.Easy).Amount));
            Assert.That(DailyMissions.AllDoneReward.Amount, Is.GreaterThan(0));
            Assert.That(Tuning.Apply("mission.hard = 300\nmission.all_done = 5", out var problem), Is.True, problem);
            Assert.That(DailyMissions.RewardFor(MissionLevel.Hard), Is.EqualTo(new Reward(Currency.Coins, 300)));
            Assert.That(DailyMissions.AllDoneReward, Is.EqualTo(new Reward(Currency.PowerCells, 5)));
        }

        [Test]
        public void An_edited_save_is_put_right()
        {
            var s = Fresh();
            s.Today[0].Progress = 999999;
            s.Today[1].Done = true;
            Assert.That(DailyMissions.Clean(s, T0), Is.EqualTo(2));
            Assert.That(s.Today[0].Done, Is.True);
            Assert.That(s.Today[1].Done, Is.False);

            s.Today[2].Goal = 0;
            DailyMissions.Clean(s, T0);
            Assert.That(s.Day, Is.EqualTo(-1), "a made-up goal: new missions");
            Assert.That(DailyMissions.Refresh(s, T0, 7, Owned, "brawler_bolt"), Is.True);

            s.Day = DailyRewards.Day(T0) + 5;
            DailyMissions.Clean(s, T0);
            Assert.That(s.Day, Is.EqualTo(-1), "a day in the future");
            s.Today = null;
            Assert.That(() => DailyMissions.Clean(s, T0), Throws.Nothing);
        }
    }
}
