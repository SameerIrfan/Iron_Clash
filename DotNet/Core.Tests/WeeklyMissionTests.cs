using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Weekly missions: three a week, one from each tier, counted from paid matches, paid once.</summary>
    [TestFixture]
    public class WeeklyMissionTests
    {
        const long Day = DailyRewards.SecondsPerDay;
        const long Monday = 20_003 * Day + 3600; // day 20,003 is a Monday

        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static WeeklyState Fresh(long now = Monday, uint seed = 7, int robots = 3)
        {
            var s = new WeeklyState();
            WeeklyMissions.Refresh(s, now, seed, robots);
            return s;
        }

        static WeeklyState With(params WeeklyKind[] kinds)
        {
            var s = Fresh();
            s.Missions = kinds.Select(k => new WeeklyMission { Kind = k, Goal = WeeklyMissions.GoalOf(k) }).ToList();
            return s;
        }

        static MatchSummary Match(bool won, MatchMode mode = MatchMode.QuickMatch, string robot = "brawler_bolt", float damage = 0f) => new MatchSummary
        {
            Mode = mode, Won = won, Reason = won ? WinReason.Destroyed : WinReason.None, FinalBlow = won ? FinalBlowRating.Perfect : FinalBlowRating.None,
            Damage = damage, HealthLeft = won ? 0.9f : 0f, RobotId = robot,
        };

        [Test]
        public void Each_week_brings_one_mission_from_each_tier()
        {
            for (int w = 0; w < 30; w++)
            {
                var s = Fresh(Monday + w * 7 * Day, (uint)w);
                Assert.That(s.Missions.Select(m => m.Tier), Is.EqualTo(new[] { 0, 1, 2 }));
                Assert.That(s.Missions.All(m => m.Goal == WeeklyMissions.GoalOf(m.Kind)));
            }
        }

        [Test]
        public void The_same_week_and_player_give_the_same_missions_and_they_change_on_monday()
        {
            var a = Fresh(Monday, 42); var b = Fresh(Monday + 6 * Day, 42);
            Assert.That(b.Missions.Select(m => m.Kind), Is.EqualTo(a.Missions.Select(m => m.Kind)));
            Assert.That(WeeklyMissions.Refresh(a, Monday + 6 * Day + 3000, 42, 3), Is.False, "still the same week on Sunday");
            Assert.That(WeeklyMissions.Refresh(a, Monday + 7 * Day, 42, 3), Is.True, "new on Monday");
            Assert.That(a.Week, Is.EqualTo(Gauntlet.Week(Monday) + 1));
        }

        [Test]
        public void A_player_with_fewer_than_three_robots_never_gets_win_with_three_robots()
        {
            for (uint seed = 0; seed < 200; seed++)
                Assert.That(Fresh(Monday, seed, robots: 2).Missions.Any(m => m.Kind == WeeklyKind.RobotsWon), Is.False);
            Assert.That(Enumerable.Range(0, 200).Any(seed => Fresh(Monday, (uint)seed).Missions.Any(m => m.Kind == WeeklyKind.RobotsWon)), "three robots can get it");
        }

        [Test]
        public void Practice_and_leaving_do_not_count()
        {
            var s = With(WeeklyKind.Play, WeeklyKind.Knockouts, WeeklyKind.Perfects);
            WeeklyMissions.Record(s, Match(true, MatchMode.Practice));
            var left = Match(true); left.Left = true;
            WeeklyMissions.Record(s, left);
            Assert.That(s.Missions.All(m => m.Progress == 0));
        }

        [Test]
        public void Each_mission_counts_its_own_thing_and_is_paid_once()
        {
            var s = With(WeeklyKind.Play, WeeklyKind.GauntletRounds, WeeklyKind.RobotsWon);
            for (int i = 0; i < 14; i++) Assert.That(WeeklyMissions.Record(s, Match(false)), Is.Empty);
            Assert.That(WeeklyMissions.Record(s, Match(false)).Single().Kind, Is.EqualTo(WeeklyKind.Play));
            Assert.That(WeeklyMissions.Record(s, Match(false)), Is.Empty, "never paid twice");

            for (int i = 0; i < 5; i++) WeeklyMissions.Record(s, Match(true, MatchMode.Gauntlet));
            Assert.That(s.Missions[1].Progress, Is.EqualTo(5));
            WeeklyMissions.Record(s, Match(false, MatchMode.Gauntlet));
            Assert.That(s.Missions[1].Progress, Is.EqualTo(5), "a lost round is not a cleared one");

            // Three different robots, each counted once (the Gauntlet wins above were all Bolt)
            Assert.That(s.Missions[2].Progress, Is.EqualTo(1));
            WeeklyMissions.Record(s, Match(true, robot: "brawler_bolt"));
            Assert.That(s.Missions[2].Progress, Is.EqualTo(1));
            WeeklyMissions.Record(s, Match(true, robot: "striker_dart"));
            Assert.That(WeeklyMissions.TakeAllDoneBonus(s), Is.False, "two are left");
            var done = WeeklyMissions.Record(s, Match(true, MatchMode.Gauntlet, "jugg_anvil"));
            Assert.That(done.Select(m => m.Kind), Is.EquivalentTo(new[] { WeeklyKind.GauntletRounds, WeeklyKind.RobotsWon }));
            Assert.That(WeeklyMissions.TakeAllDoneBonus(s), Is.True);
            Assert.That(WeeklyMissions.TakeAllDoneBonus(s), Is.False, "the bonus once");
        }

        [Test]
        public void Rumble_podiums_and_knockouts_count_from_the_rumble_result()
        {
            var s = With(WeeklyKind.RumblePodium, WeeklyKind.Knockouts, WeeklyKind.Damage);
            var rumble = new MatchSummary { Mode = MatchMode.Rumble, RumblePlace = 3, RumbleKnockouts = 2, Damage = 4000f };
            WeeklyMissions.Record(s, rumble);
            rumble.RumblePlace = 4;
            WeeklyMissions.Record(s, rumble);
            Assert.That(s.Missions[0].Progress, Is.EqualTo(1), "only the top three");
            Assert.That(s.Missions[1].Progress, Is.EqualTo(4), "every robot knocked out counts");
            Assert.That(s.Missions[2].Progress, Is.EqualTo(8000));
            WeeklyMissions.Record(s, Match(true));
            Assert.That(s.Missions[1].Progress, Is.EqualTo(5), "a knockout win in a duel counts one");
            Assert.That(s.Missions[1].Done);
        }

        [Test]
        public void Clean_puts_an_edited_save_right()
        {
            var s = With(WeeklyKind.Play, WeeklyKind.Knockouts, WeeklyKind.RobotsWon);
            s.Missions[0].Progress = 999;
            s.Missions[2].Progress = 2; // claims two robots but lists none
            Assert.That(WeeklyMissions.Clean(s, Monday), Is.EqualTo(2));
            Assert.That(s.Missions[0].Progress, Is.EqualTo(15));
            Assert.That(s.Missions[0].Done);
            Assert.That(s.Missions[2].Progress, Is.EqualTo(0));

            s.Missions[1].Goal = 1; // an easier goal than the catalogue's
            Assert.That(WeeklyMissions.Clean(s, Monday), Is.GreaterThan(0));
            Assert.That(s.Missions, Is.Empty, "new missions next time");

            var future = Fresh(Monday + 21 * Day);
            Assert.That(WeeklyMissions.Clean(future, Monday), Is.GreaterThan(0), "a week still to come");
            Assert.That(future.Week, Is.EqualTo(-1));
        }

        [Test]
        public void Rewards_are_currencies_and_can_be_tuned()
        {
            Assert.That(WeeklyMissions.RewardFor(0).Currency, Is.EqualTo(Currency.Coins));
            Assert.That(Tuning.Apply("weekly.tier1 = 400\nweekly.all_done = 2", out string problem), Is.True, problem);
            Assert.That(WeeklyMissions.RewardFor(0).Amount, Is.EqualTo(400));
            Assert.That(WeeklyMissions.AllDoneReward.Amount, Is.EqualTo(2));
        }
    }
}
