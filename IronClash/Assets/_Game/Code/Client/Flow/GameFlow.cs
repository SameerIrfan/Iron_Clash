using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Client.UI;
using IronClash.Client.UI.Screens;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using IronClash.Core.Net;
using IronClash.Core.Progression;
using IronClash.Core.Economy;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Runs the approved screen flow (README.md, Appendix D): Home and the hub screens, mode select, versus intro,
    /// battle, results, and back. Owns the menus (UiRouter), the menu robot (Showcase) and the battle (PracticeSession + Hud).
    /// </summary>
    public sealed class GameFlow : MonoBehaviour
    {
        public static GameFlow Instance { get; private set; }

        public UiRouter Router { get; private set; }
        public PracticeSession Session { get; private set; }
        public Hud Battle { get; private set; }
        public Showcase Showcase { get; private set; }
        public CameraRig Cam { get; private set; }

        /// <summary>The match being played (for rewards, play again and results).</summary>
        public MatchSetup LastSetup { get; private set; }
        public MatchMode LastMode { get; private set; }
        /// <summary>The coins the last match paid, its extras included.</summary>
        public long LastCoins => LastPay?.Coins ?? 0;
        public LocalPlayer.MatchPay LastPay { get; private set; }
        public float LastConditionBefore { get; private set; }
        public int LastLevelBefore { get; private set; }
        public int LastXpBefore { get; private set; }
        /// <summary>The First Fight tutorial is running.</summary>
        public bool Tutorial { get; private set; }
        public int LastXp { get; private set; }

        bool _inBattle, _resultsShown;
        /// <summary>The knockout replay is on, over the results (Appendix A, 6m).</summary>
        public bool Replaying { get; private set; }
        /// <summary>Autoplay: an AI drives the player's robot in every match.</summary>
        public System.Func<BotBrain> Autopilot;
        Vector2 _lastPointer;
        bool _dragging;

        public void Init(PracticeSession session, Hud battle, CameraRig cam, Fx fx)
        {
            // The owner's choice (6 Dec 2026): the phone's screen stays on the whole time the game is open, menus included;
            // Android lets it sleep again as soon as the game is left or closed
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Instance = this;
            Session = session;
            Battle = battle;
            Cam = cam;
            Router = UiRouter.Create(transform, cam.Cam);
            Coach = TutorialCoach.Create(transform, session);
            TrainingPanel.Create(transform, session);
            PracticeHelpers.Create(transform, session);
            CourseView.Create(transform, session);
            GhostView.Create(transform, session);
            Showcase = Showcase.Create(transform, fx, cam.Cam);
            Battle.PauseRequested += Pause;
            Router.BackInBattle += Pause;
            Router.BackAtRoot += () => Router.Confirm(L.T("home.quit_confirm"), "home.quit", Application.Quit);
            Account.Create(transform);
            Ads.Create(transform);
            GameAudio.Music("music_menu");
            Router.Reset(new SplashScreen());
        }

        // ---------- Matches ----------

        /// <summary>The player's selected robot and its fitted add-ons, against a chosen opponent.</summary>
        public MatchSetup SetupFor(string opponentId, List<string> opponentAddOns, ArenaDef arena, BotDifficulty difficulty)
        {
            var me = LocalPlayer.SelectedRobot;
            return new MatchSetup
            {
                PlayerRobot = me.DefId,
                PlayerLevel = me.Level,
                PlayerAddOns = LocalPlayer.FittedIds(me),
                PlayerParts = LocalPlayer.Fits(me, false),
                PlayerPaintJob = me.Paint,
                OpponentPaintJob = Cosmetics.Random(n => UnityEngine.Random.Range(0, n)),
                OpponentRobot = opponentId,
                OpponentAddOns = opponentAddOns,
                Arena = arena,
                Difficulty = difficulty,
            };
        }

        // ---------- Skill trials (README 7j) ----------

        /// <summary>The trials' dummy (the first robot, bare), the same for every player and every trial.</summary>
        static string TrialDummy => GameData.Robots[0].Id;

        /// <summary>A skill trial with the selected robot: the dummy standing or striking back, the trial's targets set.</summary>
        public MatchSetup TrialSetup(TrialDef t)
        {
            var setup = SetupFor(TrialDummy, new List<string>(), Arenas.ById(t.Arena), BotDifficulty.Normal);
            setup.Training = true;
            setup.Sparring = t.Sparring;
            setup.BestOf = 1;
            setup.Trial = t.Id;
            setup.TrialTargets = TrialTargets(t, setup);
            if (t.Kind == TrialKind.Course && GameSettings.CourseGhost)
            {
                setup.Ghost = Trials.GhostOf(LocalPlayer.Data.Ghosts, t.Id, setup.PlayerRobot);
                setup.GhostIsBest = setup.Ghost != null;
                if (setup.Ghost == null)
                {
                    var (me, dummy) = TrialRobots(setup);
                    setup.Ghost = Trials.PaceGhost(t, setup.Arena, me, dummy);
                }
            }
            return setup;
        }

        /// <summary>The two robots a trial's targets are worked out with: the player's at its best (a damaged robot is not made easier), and the dummy.</summary>
        static (RobotLoadout me, RobotLoadout dummy) TrialRobots(MatchSetup setup)
        {
            var a = MatchSetup.Loadout(setup.PlayerRobot, setup.PlayerAddOns);
            a.RobotLevel = a.PrimaryLevel = setup.PlayerLevel;
            a.Condition = 1f;
            a.Parts = setup.PlayerParts;
            var b = MatchSetup.Loadout(setup.OpponentRobot, setup.OpponentAddOns);
            b.RobotLevel = b.PrimaryLevel = setup.OpponentLevel;
            b.Condition = setup.OpponentCondition;
            return (a, b);
        }

        public void StartTrial(TrialDef t) => Versus(TrialSetup(t), MatchMode.Practice);

        readonly Dictionary<string, float> _trialPar = new Dictionary<string, float>();

        /// <summary>
        /// A trial's bronze, silver and gold. The damage race's come from what the Hard bot deals with the same robot, as
        /// fitted now, to the same dummy (worked out once for each robot build, in the simulation alone).
        /// </summary>
        public int[] TrialTargets(TrialDef t, MatchSetup setup = null)
        {
            if (t.Targets != null) return Trials.TargetsFor(t, 0f);
            setup ??= SetupFor(TrialDummy, new List<string>(), Arenas.ById(t.Arena), BotDifficulty.Normal);
            string key = $"{t.Id}|{setup.PlayerRobot}|{setup.PlayerLevel}|{string.Join(",", setup.PlayerAddOns)}|{(setup.PlayerParts == null ? "" : string.Join(",", setup.PlayerParts.Select(f => f.Def == null ? "-" : f.Def.Id + f.Level)))}";
            if (!_trialPar.TryGetValue(key, out float par))
            {
                var (a, b) = TrialRobots(setup);
                _trialPar[key] = par = Trials.Par(t, setup.Arena, a, b);
            }
            return Trials.TargetsFor(t, par);
        }

        /// <summary>The trial's clock ran out: its result over the stopped fight, a moment after "Time!".</summary>
        void EndTrial()
        {
            _resultsShown = true;
            var run = Session.Trial;
            LastTrial = LocalPlayer.RecordTrial(run.Def.Id, run.Score, run.Targets, Session.Setup.PlayerRobot, Session.CourseRun);
            foreach (var (medal, reward) in LastTrial.NewMedals)
                _news.Enqueue(L.T("trials.medal_toast", L.T("trials.medal." + medal.ToString().ToLowerInvariant()), L.T("trials.name." + run.Def.Id),
                    reward.Amount.ToString("N0"), Hub.CurrencyName(reward.Currency, reward.Amount)));
            _announceIn = Mathf.Min(_announceIn, 1f);
            Router.ShowMenus();
            Router.Push(new TrialResultScreen(LastTrial, run.Def));
        }

        /// <summary>The last trial's result, for its screen.</summary>
        public TrialResult LastTrial { get; private set; }

        /// <summary>From a trial's result: the same trial again (targets worked out afresh), or back to the trials.</summary>
        public void TrialAgain(bool again)
        {
            var t = Trials.Get(LastSetup?.Trial);
            EndBattle();
            Router.Reset(new HomeScreen());
            Router.Push(new ModeSelectScreen());
            Router.Push(new TrialsScreen());
            if (again && t != null) StartTrial(t);
        }

        /// <summary>A bot worth the player's power, playing as well as the player has been doing (Quick Match backfill until servers exist).</summary>
        public MatchSetup QuickMatchSetup()
        {
            var me = LocalPlayer.SelectedRobot;
            var fitted = LocalPlayer.FittedTo(me);
            // A named rival drives it. One who beat the player last time may come back for a rematch in one of their robots
            var nemesis = Rivals.Get(LocalPlayer.Data.Nemesis);
            bool rematch = nemesis != null && UnityEngine.Random.value < Rivals.RematchChance;
            var bot = BotOpponent.Build(me.Def, fitted.Count, PowerRating.Of(me, fitted.ToArray()), n => UnityEngine.Random.Range(0, n), rematch ? nemesis.Robots : null);
            rematch &= System.Array.IndexOf(nemesis?.Robots ?? new string[0], bot.Robot.DefId) >= 0;
            var rival = rematch ? nemesis : Rivals.For(bot.Robot.DefId, LocalPlayer.Data.RecentRivals, n => UnityEngine.Random.Range(0, n));
            var arena = Arenas.All[UnityEngine.Random.Range(0, Arenas.All.Count)];
            var setup = SetupFor(bot.Robot.DefId, bot.AddOns, arena, BotOpponent.Skill(LocalPlayer.Data.QuickMatches, LocalPlayer.Data.Streak));
            setup.OpponentLevel = bot.Robot.Level;
            setup.OpponentCondition = bot.Robot.Condition;
            setup.RivalId = rival.Id;
            setup.Rematch = rematch;
            setup.BestOf = rematch ? 3 : 1; // a rival back for a rematch makes it a grudge match: best of three
            setup.OpponentPaintJob = rival.Paint.Clone();
            return setup;
        }

        /// <summary>
        /// Today's daily challenge: the day's rival in the day's robot and arena, built to the player's power, at Normal skill,
        /// with the day's rule. Played as Practice (no lasting damage, no match coins); the first win of the day pays the reward.
        /// </summary>
        public MatchSetup ChallengeSetup()
        {
            var c = DailyChallenge.Today(LocalPlayer.Now);
            var me = LocalPlayer.SelectedRobot;
            bool bare = c.Rule == ChallengeRule.BareMetal;
            var fitted = bare ? new List<AddOnInstance>() : LocalPlayer.FittedTo(me);
            var bot = BotOpponent.Build(me.Def, fitted.Count, PowerRating.Of(me, fitted.ToArray()), n => UnityEngine.Random.Range(0, n), new[] { c.Robot }, force: true);
            var setup = SetupFor(c.Robot, bot.AddOns, c.Arena, BotDifficulty.Normal);
            if (bare) setup.PlayerAddOns = new List<string>();
            setup.OpponentLevel = bot.Robot.Level;
            setup.OpponentCondition = bot.Robot.Condition;
            setup.RivalId = c.RivalId;
            setup.OpponentPaintJob = c.Rival.Paint.Clone();
            setup.Challenge = c;
            return setup;
        }

        /// <summary>Robots in a Scrap Rumble against bots: the player and five rivals.</summary>
        public const int RumbleSize = 6;

        /// <summary>
        /// Scrap Rumble against bots: five different named rivals, each in one of their own robots built to the player's
        /// power, in the Scrapheap. The first starts with the player; the rest drop in. Skill follows Quick Match's, with
        /// every other bot a step easier when it would be Hard, so five at once stay fair. No lasting damage.
        /// </summary>
        public MatchSetup RumbleSetup() => CrowdSetup(RumbleSize, IronClash.Core.Combat.Rumble.Scrapheap, false);

        /// <summary>
        /// King of the Hill against bots: three named rivals, built and skilled as for a rumble, in the Scrapheap, all four
        /// starting in the corners. No lasting damage.
        /// </summary>
        public MatchSetup HillSetup() => CrowdSetup(IronClash.Core.Combat.Hill.Robots, IronClash.Core.Combat.Rumble.Scrapheap, true);

        /// <summary>
        /// Push Out against bots: three named rivals, built and skilled as for a rumble, on the Plate, all four starting in
        /// the corners. Nothing hurts, so no damage of any kind.
        /// </summary>
        public MatchSetup PushSetup() => CrowdSetup(IronClash.Core.Combat.PushOut.Robots, IronClash.Core.Combat.PushOut.Plate, false, push: true);

        /// <summary>
        /// Meltdown against bots: five named rivals, built and skilled as for a rumble, in the Foundry, all six starting
        /// together round the middle. No lasting damage.
        /// </summary>
        public MatchSetup MeltdownSetup() => CrowdSetup(IronClash.Core.Combat.Meltdown.Robots, IronClash.Core.Combat.Meltdown.Foundry, false, melt: true);

        /// <summary>
        /// Boss Brawl against bots: the player and two named rivals as the crew, against this week's Titan (BossBrawl.WeeksTitan)
        /// built to the player's power, in the Scrapheap. The Titan's skill follows Quick Match's; the allies are never Easy.
        /// No lasting damage.
        /// </summary>
        public MatchSetup BossSetup()
        {
            var me = LocalPlayer.SelectedRobot;
            var fitted = LocalPlayer.FittedTo(me);
            int power = PowerRating.Of(me, fitted.ToArray());
            var skill = BotOpponent.Skill(LocalPlayer.Data.QuickMatches, 0);
            var allies = skill == BotDifficulty.Easy ? BotDifficulty.Normal : skill;
            var pool = Rivals.All.ToList();
            var setup = SetupFor(me.DefId, new List<string>(), IronClash.Core.Combat.Rumble.Scrapheap, skill);
            setup.Rumblers = new List<MatchSetup.RumbleEntrant>();
            setup.Boss = true;
            for (int i = 1; i < IronClash.Core.Combat.BossBrawl.Crew && pool.Count > 0; i++)
            {
                var rival = pool[UnityEngine.Random.Range(0, pool.Count)];
                pool.Remove(rival);
                var ally = BotOpponent.Build(me.Def, fitted.Count, power, n => UnityEngine.Random.Range(0, n), rival.Robots, force: true);
                setup.Rumblers.Add(new MatchSetup.RumbleEntrant
                {
                    Robot = ally.Robot.DefId, AddOns = ally.AddOns, Level = ally.Robot.Level, Condition = 1f,
                    Paint = rival.Paint.Clone(), RivalId = rival.Id, Difficulty = allies,
                });
            }
            var def = IronClash.Core.Combat.BossBrawl.WeeksTitan(LocalPlayer.Now);
            var titan = BotOpponent.Build(me.Def, fitted.Count, power, n => UnityEngine.Random.Range(0, n), new[] { def.Id }, force: true);
            setup.Rumblers.Add(new MatchSetup.RumbleEntrant
            {
                Robot = def.Id, AddOns = titan.AddOns, Level = titan.Robot.Level, Condition = 1f, Difficulty = skill,
            });
            // The Opponent fields describe the Titan, for anything that shows a single opponent
            setup.OpponentRobot = def.Id;
            setup.OpponentAddOns = titan.AddOns;
            setup.OpponentLevel = titan.Robot.Level;
            setup.OpponentCondition = 1f;
            setup.OpponentPaintJob = null;
            return setup;
        }

        /// <summary>
        /// Team Brawl against bots: the player and two named rivals against three others, all built to the player's power, in
        /// the Scrapheap. The other team is skilled as in a rumble, and so are the team-mates, but never Easy: they must be
        /// worth having. No lasting damage.
        /// </summary>
        public MatchSetup TeamSetup()
        {
            int side = IronClash.Core.Combat.TeamBrawl.Side;
            var setup = CrowdSetup(side * 2, IronClash.Core.Combat.Rumble.Scrapheap, false);
            setup.Team = true;
            for (int i = 0; i < side - 1; i++)
            {
                var mate = setup.Rumblers[i];
                mate.Condition = 1f;
                if (mate.Difficulty == BotDifficulty.Easy) mate.Difficulty = BotDifficulty.Normal;
            }
            // The Opponent fields describe the other team's first robot
            var foe = setup.Rumblers[side - 1];
            setup.OpponentRobot = foe.Robot;
            setup.OpponentAddOns = foe.AddOns;
            setup.OpponentLevel = foe.Level;
            setup.OpponentCondition = foe.Condition;
            setup.OpponentPaintJob = foe.Paint;
            setup.Difficulty = foe.Difficulty;
            return setup;
        }

        MatchSetup CrowdSetup(int size, ArenaDef arena, bool hill, float powerScale = 1f, BotDifficulty? fixedSkill = null, bool push = false, bool melt = false)
        {
            var me = LocalPlayer.SelectedRobot;
            var fitted = LocalPlayer.FittedTo(me);
            int power = Mathf.RoundToInt(PowerRating.Of(me, fitted.ToArray()) * powerScale);
            var skill = fixedSkill ?? BotOpponent.Skill(LocalPlayer.Data.QuickMatches, 0);
            var pool = Rivals.All.ToList();
            var setup = SetupFor(me.DefId, new List<string>(), arena, skill);
            setup.Rumblers = new List<MatchSetup.RumbleEntrant>();
            setup.Hill = hill;
            setup.Push = push;
            setup.Melt = melt;
            for (int i = 1; i < size && pool.Count > 0; i++)
            {
                var rival = pool[UnityEngine.Random.Range(0, pool.Count)];
                pool.Remove(rival);
                var bot = BotOpponent.Build(me.Def, fitted.Count, power, n => UnityEngine.Random.Range(0, n), rival.Robots, force: true);
                setup.Rumblers.Add(new MatchSetup.RumbleEntrant
                {
                    Robot = bot.Robot.DefId, AddOns = bot.AddOns, Level = bot.Robot.Level, Condition = bot.Robot.Condition,
                    Paint = rival.Paint.Clone(), RivalId = rival.Id,
                    Difficulty = skill == BotDifficulty.Hard && i % 2 == 0 ? BotDifficulty.Normal : skill,
                });
            }
            // The Opponent fields describe the first one in, for anything that shows a single opponent
            var first = setup.Rumblers[0];
            setup.OpponentRobot = first.Robot;
            setup.OpponentAddOns = first.AddOns;
            setup.OpponentLevel = first.Level;
            setup.OpponentCondition = first.Condition;
            setup.OpponentPaintJob = first.Paint;
            setup.Difficulty = first.Difficulty;
            return setup;
        }

        /// <summary>
        /// A Circuit event (Matchmaking.Circuit): a duel against the event's rival in their own robot, in its arena, under its
        /// rule if it has one; or a rumble or hill in the Scrapheap. The bots are built to the player's power times the
        /// event's scale and play at its skill. Fought at full condition, with no lasting damage.
        /// </summary>
        public MatchSetup CircuitSetup(CircuitEvent e)
        {
            MatchSetup setup;
            if (e.Format == CircuitFormat.Duel)
            {
                var me = LocalPlayer.SelectedRobot;
                bool bare = e.Rule == ChallengeRule.BareMetal;
                var fitted = bare ? new List<AddOnInstance>() : LocalPlayer.FittedTo(me);
                int power = Mathf.RoundToInt(PowerRating.Of(me, fitted.ToArray()) * e.PowerScale);
                var bot = BotOpponent.Build(me.Def, fitted.Count, power, n => UnityEngine.Random.Range(0, n), new[] { e.Robot }, force: true);
                var arena = Arenas.ById(e.ArenaId);
                if (e.Rule == ChallengeRule.HazardStorm) arena = DailyChallenge.Storm(arena);
                setup = SetupFor(e.Robot, bot.AddOns, arena, e.Skill);
                if (bare) setup.PlayerAddOns = new List<string>();
                setup.OpponentLevel = bot.Robot.Level;
                setup.OpponentCondition = 1f;
                setup.RivalId = e.RivalId;
                setup.OpponentPaintJob = e.Rival.Paint.Clone();
            }
            else setup = CrowdSetup(e.Format == CircuitFormat.Hill ? IronClash.Core.Combat.Hill.Robots : RumbleSize, IronClash.Core.Combat.Rumble.Scrapheap,
                e.Format == CircuitFormat.Hill, e.PowerScale, e.Skill);
            setup.Rule = e.Rule;
            setup.CircuitEvent = e.Id;
            return setup;
        }

        /// <summary>Fights a Circuit event, after the ready checks, if it is open.</summary>
        public void FightCircuit(CircuitEvent e)
        {
            if (e == null || !Circuit.Open(LocalPlayer.Data.Circuit, e) || !ReadyForCompetitive()) return;
            Versus(CircuitSetup(e), MatchMode.Circuit);
        }

        /// <summary>
        /// The next round of the Gauntlet run: a named rival the run has not met, in one of their own robots built to the
        /// player's power times the round's scale, at the round's skill, in a random arena. The player fights with the run's
        /// robot, as new, starting at the health carried from the last round.
        /// </summary>
        public MatchSetup GauntletSetup()
        {
            var g = LocalPlayer.Gauntlet;
            var me = LocalPlayer.GauntletRobot;
            if (me == null) return null;
            if (me.InstanceId != LocalPlayer.SelectedRobot.InstanceId) LocalPlayer.Select(me); // the run is fought with one robot
            var fitted = LocalPlayer.FittedTo(me);
            var round = Gauntlet.Round(g.Round);
            int power = Mathf.RoundToInt(PowerRating.Of(me, fitted.ToArray()) * round.PowerScale);
            var rival = Gauntlet.NextRival(g, n => UnityEngine.Random.Range(0, n));
            LocalPlayer.Save(); // the rival is now met in this run
            var bot = BotOpponent.Build(me.Def, Mathf.Max(fitted.Count, round.Number >= 4 ? 1 : 0), power, n => UnityEngine.Random.Range(0, n), rival.Robots, force: true);
            var setup = SetupFor(bot.Robot.DefId, bot.AddOns, Arenas.All[UnityEngine.Random.Range(0, Arenas.All.Count)], round.Skill);
            setup.OpponentLevel = bot.Robot.Level;
            setup.OpponentCondition = 1f;
            setup.RivalId = rival.Id;
            setup.OpponentPaintJob = rival.Paint.Clone();
            setup.GauntletRound = round.Number;
            return setup;
        }

        /// <summary>Fights the next round of the run under way (after the ready checks).</summary>
        public void NextGauntletRound()
        {
            if (!Gauntlet.Running(LocalPlayer.Gauntlet) || LocalPlayer.GauntletRobot == null) { Router.Push(new GauntletScreen()); return; }
            if (LocalPlayer.GauntletRobot.InstanceId != LocalPlayer.SelectedRobot.InstanceId) LocalPlayer.Select(LocalPlayer.GauntletRobot);
            if (!ReadyForCompetitive()) return;
            var setup = GauntletSetup();
            if (setup != null) Versus(setup, MatchMode.Gauntlet);
        }

        /// <summary>
        /// A free test drive of a robot from the shop before buying it: new, at level 1, with stock parts and the strongest
        /// add-ons the player owns that it can carry, against a robot of its tier at Normal skill. Nothing is recorded or paid.
        /// </summary>
        public MatchSetup TestDriveSetup(RobotDef def)
        {
            var trial = new RobotInstance { InstanceId = "test_drive", DefId = def.Id };
            var best = Loadouts.Best(trial, LocalPlayer.Data.AddOns);
            var foes = GameData.Robots.Where(r => r.Tier == def.Tier && r.Id != def.Id).ToList();
            if (foes.Count == 0) foes = GameData.Robots.Where(r => r.Id != def.Id).ToList();
            var foe = foes[UnityEngine.Random.Range(0, foes.Count)];
            return new MatchSetup
            {
                PlayerRobot = def.Id,
                PlayerAddOns = best.ConvertAll(a => a.DefId),
                PlayerParts = null, // stock parts, new
                PlayerPaintJob = LocalPlayer.SelectedRobot.Paint.Clone(),
                OpponentRobot = foe.Id,
                OpponentAddOns = MatchSetup.RandomAddOns(foe, n => UnityEngine.Random.Range(0, n)),
                OpponentPaintJob = Cosmetics.Random(n => UnityEngine.Random.Range(0, n)),
                Arena = Arenas.All[UnityEngine.Random.Range(0, Arenas.All.Count)],
                Difficulty = BotDifficulty.Normal,
                TestDrive = true,
            };
        }

        /// <summary>Shows the versus intro, then starts the fight.</summary>
        public void Versus(MatchSetup setup, MatchMode mode) => Router.Push(new VersusScreen(setup, mode));

        // ---------- Online (development: the Local match screen or -connect host:port; Quick Match joins in when matchmaking goes live) ----------

        NetMatchClient _joining;
        IPacketLink _link;
        bool _launchJoin;
        float _joinTime, _joinTick;
        string _address, _room;
        int _waitReplies;

        /// <summary>The private room being waited in, or null.</summary>
        public RoomView Room => _joining?.Room;
        public bool RoomReady => _joining != null && _joining.Ready;
        public void SetRoomReady(bool ready) => _joining?.SetReady(ready);
        /// <summary>The last match was played on a match server.</summary>
        public bool PlayedOnline => _address != null;

        public bool Joining => _joining != null;
        /// <summary>Text key for what joining is doing, or why it failed; null when nothing was tried.</summary>
        public string JoinStatus { get; private set; }

        public void FailJoin(string key)
        {
            CancelJoin();
            JoinStatus = key;
        }

        /// <summary>
        /// Joins a match server ("host:port") with the selected robot. The fight starts when it has an opponent, or in a
        /// private room when both players are ready.
        /// </summary>
        public void Connect(string address, RoomMode mode = RoomMode.Anyone, string room = null, ulong token = 0)
        {
            CancelJoin();
            _address = address;
            _room = room;
            int colon = address.LastIndexOf(':');
            string host = colon > 0 ? address.Substring(0, colon) : address;
            int port = 7777;
            if (colon >= 0 && (colon == 0 || !int.TryParse(address.Substring(colon + 1), out port) || port < 1 || port > 65535))
            {
                FailJoin("join.bad_address");
                return;
            }
            try
            {
                IPacketLink link = new UdpLink(host, port);
                float lag = LaunchFlag("-netlag", 0f), loss = LaunchFlag("-netloss", 0f);
                if (lag > 0f || loss > 0f || AutoPlay.CutsLink) link = new ConditionedLink(link, () => Time.realtimeSinceStartupAsDouble, lag / 1000.0, loss / 100f, 77);
                _link = link;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Net] {address}: {e.Message}");
                FailJoin("net.unreachable");
                return;
            }
            var me = LocalPlayer.SelectedRobot;
            if (token == 0)
            {
                var id = System.Guid.NewGuid().ToByteArray();
                token = System.BitConverter.ToUInt64(id, 0) ^ System.BitConverter.ToUInt64(id, 8);
            }
            var spec = new LoadoutSpec { Robot = me.DefId, Level = me.Level, AddOns = LocalPlayer.FittedIds(me), Paint = Cosmetics.ForFight(me.Paint, LocalPlayer.MasteryOf(me.DefId)?.Rank ?? 0) };
            for (int i = 0; i < PartDef.Count; i++)
            {
                var p = LocalPlayer.PartIn(me, (PartSlot)i);
                if (p == null) continue;
                spec.Parts[i] = p.DefId;
                spec.PartLevels[i] = p.Level; // online test matches leave no wear, so the parts go in as new
            }
            _joining = new NetMatchClient(token == 0 ? 1 : token, spec,
                mode, room, LocalPlayer.DisplayName);
            _joinTime = _joinTick = 0f;
            _waitReplies = 0;
            JoinStatus = "net.connecting";
        }

        static float LaunchFlag(string name, float fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;
        }

        public void CancelJoin()
        {
            JoinStatus = null;
            if (_joining != null && _link != null) _link.Send(_joining.Goodbye());
            (_link as System.IDisposable)?.Dispose();
            _link = null;
            _joining = null;
        }

        void Join()
        {
            byte[] packet;
            while ((packet = _link.Receive()) != null) _joining.Receive(packet);
            _joinTick += Time.unscaledDeltaTime;
            for (; _joinTick >= SimConstants.Dt; _joinTick -= SimConstants.Dt) if (!_joining.Playing) _link.Send(_joining.Outgoing());
            _joinTime += Time.unscaledDeltaTime;
            if (_joining.WaitReplies != _waitReplies)
            {
                _waitReplies = _joining.WaitReplies; // the server is alive: waiting for an opponent may take any time
                _joinTime = 0f;
                JoinStatus = "net.joining";
            }
            if (_joining.Rejected != null || _joinTime > 8f)
            {
                Debug.LogWarning($"[Net] Could not join {_address}: {_joining.Rejected ?? "no answer"}");
                string why = _joining.Rejected;
                bool known = why == "room_missing" || why == "room_full" || why == "room_taken" || why == "server_full" || why == NetProtocol.MatchOver || why == NetProtocol.NumbersDiffer;
                FailJoin(why == null ? "net.unreachable" : known ? "net." + why : "net.rejected");
                return;
            }
            if (!_joining.Playing) return;
            var client = _joining;
            var link = _link;
            _joining = null;
            _link = null;
            JoinStatus = null;
            StartOnline(client, link);
        }

        void StartOnline(NetMatchClient client, IPacketLink link)
        {
            MatchSeries = Session.MatchSeries = null; // online matches are single fights
            var setup = new MatchSetup
            {
                PlayerRobot = client.Mine.Robot, PlayerAddOns = client.Mine.AddOns, PlayerPaintJob = client.Mine.Paint,
                OpponentRobot = client.Theirs.Robot, OpponentAddOns = client.Theirs.AddOns, OpponentPaintJob = client.Theirs.Paint, Arena = Arenas.All[client.ArenaIndex],
                PlayerMastery = client.Mine.Paint?.MasteryRank ?? 0,
            };
            LastSetup = setup;
            var d = LocalPlayer.Data;
            d.RejoinToken = client.Token.ToString();
            d.RejoinAddress = _address;
            d.RejoinRoom = _room ?? "";
            d.RejoinUntil = LocalPlayer.Now + (long)(SimConstants.MatchSeconds + 60f);
            LocalPlayer.Save();
            LastMode = MatchMode.Practice; // nothing is paid or damaged until the server can vouch for results
            Session.BeginOnline(setup, client, link);
            EnterBattle();
        }

        void EnterBattle()
        {
            _inBattle = true;
            _resultsShown = false;
            Session.Paused = false;
            Showcase.Hide();
            Router.SuppressBackground = true;
            Router.Reset(new BattleScreen()); // the pause menu lies over the fight, not over the menu it was started from
            Router.Hide();
            TrackStart();
            GameAudio.Music("music_battle");
            if (Autopilot != null) Session.Autopilot = Autopilot();
            Battle.Show(true);
        }

        /// <summary>The app was closed during an online match that may still be going on.</summary>
        public bool CanRejoin => !string.IsNullOrEmpty(LocalPlayer.Data.RejoinToken) && LocalPlayer.Now < LocalPlayer.Data.RejoinUntil && JoinScreen.Available;

        public void Rejoin()
        {
            var d = LocalPlayer.Data;
            if (ulong.TryParse(d.RejoinToken, out ulong token) && token != 0)
                Connect(d.RejoinAddress, RoomMode.Rejoin, d.RejoinRoom == "" ? null : d.RejoinRoom, token);
            else FailJoin("net." + NetProtocol.MatchOver);
        }

        /// <summary>The online match is finished with: nothing to come back to.</summary>
        public void ForgetRejoin()
        {
            if (string.IsNullOrEmpty(LocalPlayer.Data.RejoinToken)) return;
            LocalPlayer.Data.RejoinToken = "";
            LocalPlayer.Save();
        }

        public void StartMatch(MatchSetup setup, MatchMode mode)
        {
            CancelJoin();
            _address = _room = null;
            // Competitive matches start at the robot's lasting condition (GDD 3.3); Practice is always at full health.
            setup.PlayerCondition = MatchRewards.AppliesPersistentDamage(mode) ? LocalPlayer.SelectedRobot.Condition : 1f;
            // A Gauntlet round starts with the damage carried from the last one
            if (mode == MatchMode.Gauntlet) setup.PlayerCondition = Mathf.Clamp(LocalPlayer.Gauntlet.Health, 0.05f, 1f);
            // and with its parts as worn as they are (Practice: as new)
            // Matches that keep damage use the parts as worn; the others use them as new unless the setup says otherwise
            if (setup.PlayerRobot == LocalPlayer.SelectedRobot.DefId)
                setup.PlayerParts = MatchRewards.AppliesPersistentDamage(mode) ? LocalPlayer.Fits(LocalPlayer.SelectedRobot, true) : setup.PlayerParts ?? LocalPlayer.Fits(LocalPlayer.SelectedRobot, false);
            LastSetup = setup;
            LastMode = mode;
            // Best of three: a series of rounds, each a whole fight (never the First Fight, a test drive or the dummy)
            MatchSeries = setup.BestOf > 1 && !Tutorial && !setup.TestDrive && !setup.Training && !setup.Rumble ? Series.Start(setup.BestOf) : null;
            Session.Begin(setup);
            Session.MatchSeries = MatchSeries;
            if (MatchSeries != null) Series.Prepare(MatchSeries, Session.State);
            EnterBattle();
        }

        /// <summary>The best of three under way (null for a single fight).</summary>
        public SeriesState MatchSeries { get; private set; }

        /// <summary>The next round of the series: the same robots, arena and condition, a fresh fight.</summary>
        void NextRound()
        {
            Session.Begin(LastSetup);
            Session.MatchSeries = MatchSeries;
            Series.Prepare(MatchSeries, Session.State);
            Session.Paused = false;
            if (Autopilot != null) Session.Autopilot = Autopilot();
        }

        /// <summary>
        /// The forced First Fight (approved decision 4): the starter robot against a weakened, easy Dart in the Scrap Yard,
        /// with the coach teaching driving, attacking, rear hits, hazards and the Final Blow.
        /// </summary>
        public void StartTutorial()
        {
            Tutorial = true;
            Stats.Track("tutorial_start");
            var setup = SetupFor("striker_dart", new List<string>(), Arenas.ScrapYard, BotDifficulty.Easy);
            setup.OpponentCondition = 0.4f;
            Coach.Begin();
            StartMatch(setup, MatchMode.Practice);
        }

        void FinishTutorial()
        {
            Tutorial = false;
            Coach.End();
            if (Session.State != null) Stats.Track("tutorial_end", ("seconds", Session.State.FightTime), ("won", Session.State.Winner == 0));
            LocalPlayer.FinishFirstFight(Session.State != null ? Session.State.Robots[0].HealthFraction : 1f);
            EndBattle();
            Router.Reset(new NameScreen());
        }

        public TutorialCoach Coach { get; private set; }

        /// <summary>Is the selected robot fit for a competitive match? Shows the reason if not.</summary>
        public bool ReadyForCompetitive()
        {
            var me = LocalPlayer.SelectedRobot;
            if (LocalPlayer.InRepair(me)) { Router.Toast(L.T("play.in_repair", me.Def.Name)); return false; }
            if (!IronClash.Core.Progression.Condition.CanEnterCompetitive(me)) { Router.Toast(L.T("play.critical", me.Def.Name)); return false; }
            if (!LocalPlayer.CanFight(me)) { Router.Toast(L.T("play.missing_part", me.Def.Name)); return false; }
            return true;
        }

        /// <summary>"Replay KO" on the results: the last seconds of the knockout again, then back to the same results.
        /// Nothing is paid, counted or saved (Appendix A, 6m).</summary>
        public void WatchReplay()
        {
            if (!_inBattle || !_resultsShown || Replaying || Session.Online != null) return;
            if (!Session.BeginReplay()) return;
            Replaying = true;
            Router.Hide();
            Battle.Show(true);
            Stats.Track("replay_watched", ("mode", ModeName), ("finisher", Session.LastRecording?.FinisherVariant ?? -1));
        }

        void ReplayDone()
        {
            Replaying = false;
            Router.ShowMenus();
        }

        public void Pause()
        {
            if (Replaying) { Session.SkipReplay(); return; } // Back during a replay skips it
            if (!_inBattle || Session.State == null || Session.State.IsOver || Router.Visible) return;
            Session.Paused = true; // an online match runs on
            Router.ShowMenus();
            Router.Push(new PauseScreen());
        }

        public void Resume()
        {
            Session.Paused = false;
            Router.Reset(new BattleScreen());
            Router.Hide();
        }

        // ---------- Analytics (the First Fight has its own events) ----------

        string ModeName => LastMode == MatchMode.Gauntlet ? "Gauntlet" : LastMode == MatchMode.Circuit ? "Circuit" : LastSetup.Trial != null ? "Trial" : LastSetup.Training ? (LastSetup.Sparring ? "Sparring" : "Training") : LastSetup.TestDrive ? "TestDrive" : LastSetup.Challenge != null ? "Challenge" : LastMode.ToString();

        void TrackStart()
        {
            if (Tutorial) return;
            Stats.Track("match_start", ("mode", ModeName), ("robot", LastSetup.PlayerRobot), ("level", LastSetup.PlayerLevel),
                ("opponent", LastSetup.OpponentRobot), ("arena", LastSetup.Arena.Id), ("online", PlayedOnline));
        }

        void TrackEnd(bool won, bool draw)
        {
            var s = Session.State;
            Stats.Track("match_end", ("mode", ModeName), ("robot", LastSetup.PlayerRobot), ("level", LastSetup.PlayerLevel),
                ("opponent", LastSetup.OpponentRobot), ("arena", LastSetup.Arena.Id), ("online", PlayedOnline),
                ("result", draw ? "draw" : won ? "win" : "loss"), ("reason", s.Reason), ("final_blow", s.FinalBlow),
                ("seconds", s.FightTime), ("health", s.Robots[0].HealthFraction), ("foe_health", s.Robots[1].HealthFraction),
                ("place", s.Robots[0].Place), ("knockouts", s.Robots[0].Knockouts));
        }

        void TrackLeft()
        {
            if (Tutorial || Session.State == null || Session.State.IsOver) return;
            Stats.Track("match_left", ("mode", ModeName), ("robot", LastSetup.PlayerRobot), ("opponent", LastSetup.OpponentRobot),
                ("arena", LastSetup.Arena.Id), ("online", PlayedOnline), ("seconds", Session.State.FightTime));
        }

        void OnApplicationPause(bool away)
        {
            Stats.Away(away);
            if (away && Session.Online == null && !AutoPlay.Requested) Pause(); // a call or another app: the fight waits
        }

        /// <summary>Leaving early: a loss that pays nothing and leaves the fight's damage; in Practice nothing.</summary>
        public void Leave()
        {
            TrackLeft();
            // A series still going (even in the pause between rounds) is left as one loss
            if (Session.State != null && (!Session.State.IsOver || Session.RoundOnly) && LastMode != MatchMode.Practice)
                LocalPlayer.RecordMatch(LastMode, false, false, FinalBlowRating.None, Session.State.Robots[0].HealthFraction, left: true, rival: Session.Online == null ? LastSetup?.RivalId : null,
                    circuit: LastSetup?.CircuitEvent);
            EndBattle();
            Router.Reset(new HomeScreen());
        }

        public void PlayAgain()
        {
            string online = _address, room = _room;
            EndBattle();
            Router.Reset(new HomeScreen());
            if (online != null && room != null) { Router.Push(new FriendlyScreen(online, RoomMode.Return, room)); return; }
            if (online != null) { Router.Push(new JoinScreen(online)); return; }
            if (LastSetup?.Challenge != null) Versus(ChallengeSetup(), MatchMode.Practice); // today's, even past midnight
            else if (LastSetup?.Trial != null && Trials.Get(LastSetup.Trial) != null)
            {
                Router.Push(new ModeSelectScreen());
                Router.Push(new TrialsScreen());
                StartTrial(Trials.Get(LastSetup.Trial));
            }
            else if (LastMode == MatchMode.Practice) Versus(LastSetup, LastMode);
            else if (LastMode == MatchMode.Rumble) { if (ReadyForCompetitive()) Versus(RumbleSetup(), LastMode); }
            else if (LastMode == MatchMode.Hill) { if (ReadyForCompetitive()) Versus(HillSetup(), LastMode); }
            else if (LastMode == MatchMode.PushOut) { if (ReadyForCompetitive()) Versus(PushSetup(), LastMode); }
            else if (LastMode == MatchMode.Meltdown) { if (ReadyForCompetitive()) Versus(MeltdownSetup(), LastMode); }
            else if (LastMode == MatchMode.TeamBrawl) { if (ReadyForCompetitive()) Versus(TeamSetup(), LastMode); }
            else if (LastMode == MatchMode.BossBrawl) { if (ReadyForCompetitive()) Versus(BossSetup(), LastMode); }
            else if (LastMode == MatchMode.Circuit)
            {
                // The Circuit's ladder underneath, then the next event once this one has a star, or this one again
                var e = CircuitNext;
                Router.Push(new CircuitScreen(e?.League ?? 0, e?.Id));
                if (e != null) FightCircuit(e);
            }
            else if (LastMode == MatchMode.Gauntlet)
            {
                // Straight on to the next round; to the ladder first when the run is over or a pit stop is worth thinking about
                Router.Push(new GauntletScreen());
                var g = LocalPlayer.Gauntlet;
                if (Gauntlet.Running(g) && !(Gauntlet.CanPitStop(g) && g.Health < 0.5f)) NextGauntletRound();
            }
            else if (ReadyForCompetitive()) Versus(QuickMatchSetup(), LastMode);
        }

        /// <summary>
        /// After a Circuit fight, the one to play next: the event after it when that is open with stars still to win; else
        /// this one again while it has stars to win; else the first open event with stars to win (null when there is none).
        /// </summary>
        public CircuitEvent CircuitNext
        {
            get
            {
                var e = LastSetup?.Circuit;
                if (e == null) return null;
                var c = LocalPlayer.Data.Circuit;
                bool Unfinished(CircuitEvent x) => Circuit.Count(Circuit.StarsOf(c, x.Id)) < Circuit.StarsPerEvent;
                var after = Circuit.After(e);
                if (after != null && Circuit.Open(c, after) && Unfinished(after)) return after;
                return Unfinished(e) ? e : Circuit.Next(c);
            }
        }

        public void ToHome()
        {
            EndBattle();
            Router.Reset(new HomeScreen());
        }

        /// <summary>Back from a test drive: to the robot in the shop.</summary>
        public void ToShop(string robotId)
        {
            EndBattle();
            Router.Reset(new HomeScreen());
            Router.Push(new ShopScreen(ShopScreen.RobotsTab, robotId));
        }

        public void ToGarage()
        {
            EndBattle();
            Router.Reset(new HomeScreen());
            Router.Push(new GarageScreen());
        }

        float _announceIn = 1f;
        bool _deviceChecked;
        readonly Queue<string> _news = new Queue<string>();

        /// <summary>New achievements show as a message in the menus and on the results screen, one after another.</summary>
        void Announce()
        {
            _announceIn -= Time.unscaledDeltaTime;
            if (_announceIn > 0f || Router.Current is SplashScreen || Router.Current is VersusScreen || Router.Current is WelcomeScreen || Router.Current is AccountChoiceScreen || Tutorial) return; // (over the versus screen it would cover the fight's title, and on the account's the question)
            if (!_deviceChecked && Router.Current is HomeScreen && !AutoPlay.Requested) // autoplay photographs it on its own (-lowend)
            {
                // Once, on a phone short of what the game needs: what it lacks and what to expect
                _deviceChecked = true;
                if (DeviceCheck.ShouldWarn(out var warning)) { Router.Notice(L.T("device.warning_title"), warning, 30); _announceIn = 3f; return; }
            }
            if (LocalPlayer.Data.Repairs.Exists(j => j.IsComplete(LocalPlayer.Now)))
            {
                // A repair finished while the player was somewhere else in the menus
                var job = LocalPlayer.Data.Repairs.Find(j => j.IsComplete(LocalPlayer.Now));
                var robot = LocalPlayer.Data.Robots.Find(r => r.InstanceId == job.RobotInstanceId);
                LocalPlayer.CollectRepairs();
                if (Router.Current is HomeScreen home) home.OnShown();
                if (robot != null) Router.Toast(L.T("workshop.repaired", robot.Def.Name));
                _announceIn = 3f;
                return;
            }
            if (Router.Current is HomeScreen && LocalPlayer.Data.MyListings.Count > 0)
                foreach (var line in LocalPlayer.CollectSales()) _news.Enqueue(line); // the player's market listings that sold or ran out
            if ((Router.Current is HomeScreen || Router.Current is ShopScreen) && LocalPlayer.Data.NewRobots.Count > 0)
            {
                var found = LocalPlayer.TakeNewRobot();
                if (found != null) Router.Push(new NewRobotScreen(found));
                return;
            }
            if (_news.Count > 0)
            {
                // Daily missions the last match finished
                Router.Toast(_news.Dequeue());
                GameAudio.Play("ui_confirm", 0.8f);
                _announceIn = 3f;
                return;
            }
            string id = LocalPlayer.TakeNewAchievement();
            if (id == null)
            {
                // Flair earned by the last match or an achievement (Appendix A, 7c)
                string flair = LocalPlayer.TakeNewFlair();
                _announceIn = flair == null ? 1f : 3f;
                if (flair == null) return;
                Router.Toast(FlairUi.Unlocked(flair), "Icon_drive");
                GameAudio.Play("ui_confirm", 0.8f);
                return;
            }
            _announceIn = 3f;
            var pay = string.Join(", ", Milestones.AchievementCurrencies(id).ConvertAll(r => r.Amount.ToString("N0") + " " + Hub.CurrencyName(r.Currency)));
            if (Milestones.AchievementItem(id, out var kind, out var item))
                pay += (pay.Length > 0 ? ", " : "") + (kind == ItemKind.AddOn ? GameData.AddOnById(item).Name : PartCatalogue.ById(item).Name) + " (" + Art.TierName(kind == ItemKind.AddOn ? GameData.AddOnById(item).Tier : PartCatalogue.ById(item).Tier) + ")";
            Router.Toast(pay.Length > 0 ? L.T("ach.unlocked_pay", L.T("ach." + id), pay, "") : L.T("ach.unlocked", L.T("ach." + id)), Art.Achievement(id));
            GameAudio.Play("ui_confirm", 0.8f);
        }

        void EndBattle()
        {
            _inBattle = false;
            Replaying = false;
            Session.Paused = false;
            Session.End();
            ForgetRejoin();
            Battle.Show(false);
            Invoke(nameof(FreeMemory), 1f);
            Router.SuppressBackground = false;
            GameAudio.Music("music_menu");
            Router.ShowMenus();
        }

        /// <summary>The finished match's materials and textures; in a pause of the menus, not while a fight starts.</summary>
        void FreeMemory()
        {
            if (!_inBattle) Resources.UnloadUnusedAssets();
        }

        void Update()
        {
            if (!_launchJoin && Router.Current is HomeScreen)
            {
                _launchJoin = true; // once, on reaching Home
                var args = System.Environment.GetCommandLineArgs();
                int flag = System.Array.IndexOf(args, "-connect");
                if (CanRejoin) Router.Push(new RejoinScreen());
                else if (JoinScreen.Available && flag >= 0 && flag + 1 < args.Length && !AutoPlay.Requested) Router.Push(new JoinScreen(args[flag + 1]));
            }
            if (_joining != null) Join();
            if (!_inBattle || _resultsShown) Announce();
            if (_inBattle)
            {
                if (Replaying)
                {
                    if (Session.ReplaySkipped || Battle.ResultsReady) ReplayDone();
                    return;
                }
                if (Session.Online != null && !Session.State.IsOver && Session.Online.Gone)
                {
                    Leave();
                    Router.Toast(L.T("net.match_over"));
                    return;
                }
                if (Session.Online != null && !Session.State.IsOver && Session.Online.Silence > NetProtocol.ReconnectSeconds * SimConstants.TickRate)
                {
                    Leave();
                    Router.Toast(L.T("net.lost"));
                    return;
                }
                // A skill trial ends on its clock, not a knockout
                if (!_resultsShown && Session.Trial != null && Session.Trial.Done)
                {
                    if (Time.unscaledTime - Session.Trial.DoneAt > 1.2f) EndTrial();
                    return;
                }
                if (!_resultsShown && Battle.ResultsReady)
                {
                    var s = Session.State;
                    if (MatchSeries != null && Session.Online == null)
                    {
                        // Best of three: count the round; on to the next while the series goes on
                        bool goesOn = !Series.WouldEnd(MatchSeries, s.Reason == WinReason.Draw ? -1 : s.Winner);
                        Series.Record(MatchSeries, s);
                        if (goesOn)
                        {
                            if (!LastSetup.TestDrive) LocalPlayer.Data.Battle.Add(s.Robots[0].Tally); // the last round's is counted with the match
                            NextRound();
                            return;
                        }
                    }
                    _resultsShown = true;
                    ForgetRejoin();
                    // As the banner and the results show it: an opponent who walked out of an online match lost it (a Boss Brawl
                    // left while wrecked already goes to the crew's next robot, so it is a loss for the player)
                    bool won = s.Winner == 0, draw = s.Reason == WinReason.Draw;
                    if (MatchSeries != null && Session.Online == null)
                    {
                        int sw = Series.Winner(MatchSeries);
                        won = sw == 0;
                        draw = sw < 0;
                        Stats.Track("series_end", ("mode", ModeName), ("rounds", MatchSeries.Rounds.Count), ("won", MatchSeries.Wins[0]), ("lost", MatchSeries.Wins[1]),
                            ("result", draw ? "draw" : won ? "win" : "loss"));
                    }
                    LastXpBefore = LocalPlayer.Data.Xp;
                    LastLevelBefore = LocalPlayer.Data.Level;
                    LastConditionBefore = LocalPlayer.SelectedRobot.Condition;
                    bool testDrive = Session.Online == null && LastSetup != null && LastSetup.TestDrive;
                    LastPay = testDrive ? new LocalPlayer.MatchPay() // a test drive leaves no trace: no stats, XP, coins or missions
                        : LocalPlayer.RecordMatch(LastMode, won, draw, won ? s.FinalBlow : FinalBlowRating.None, s.Robots[0].HealthFraction, fight: Session.Online == null ? s : null,
                        rival: Session.Online == null ? LastSetup?.RivalId : null, challenge: Session.Online == null && LastSetup?.Challenge != null,
                        circuit: Session.Online == null ? LastSetup?.CircuitEvent : null, series: Session.Online == null ? MatchSeries : null,
                        finisher: Session.Online == null ? Session.PlayerFinisher : null);
                    if (testDrive) Stats.Track("test_drive", ("robot", LastSetup.PlayerRobot), ("result", draw ? "draw" : won ? "win" : "loss"));
                    foreach (var m in LastPay.Missions)
                    {
                        var r = DailyMissions.RewardFor(m.Level);
                        _news.Enqueue(L.T("missions.done_toast", Hub.MissionText(m), r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency)));
                    }
                    if (LastPay.AllMissions)
                        _news.Enqueue(L.T("missions.all_toast", DailyMissions.AllDoneReward.Amount.ToString("N0"), Hub.CurrencyName(DailyMissions.AllDoneReward.Currency)));
                    foreach (var m in LastPay.Weekly)
                    {
                        var r = WeeklyMissions.RewardFor(m.Tier);
                        _news.Enqueue(L.T("weekly.done_toast", Hub.WeeklyText(m), r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency, r.Amount)));
                    }
                    if (LastPay.AllWeekly)
                        _news.Enqueue(L.T("weekly.all_toast", WeeklyMissions.AllDoneReward.Amount.ToString("N0"), Hub.CurrencyName(WeeklyMissions.AllDoneReward.Currency, WeeklyMissions.AllDoneReward.Amount)));
                    if (LastPay.FinisherUnlocked.HasValue)
                    {
                        var w = LastPay.FinisherUnlocked.Value;
                        _news.Enqueue(L.T("finisher.unlocked_toast", L.T("finisher2." + w.ToString().ToLowerInvariant()), GameData.Weapon(w).Name));
                    }
                    foreach (int rank in LastPay.MasteryRanks)
                    {
                        _news.Enqueue(L.T("mastery.rank_toast", GameData.Robot(LastPay.MasteryRobot).Name, rank, MasteryUi.Title(rank), MasteryUi.Pay(rank)));
                        // A new badge, and at Veteran and Master a finish only this robot may wear
                        foreach (var f in Cosmetics.Finishes)
                            if (Cosmetics.FinishRank(f) == rank)
                                _news.Enqueue(L.T("mastery.finish_toast", GameData.Robot(LastPay.MasteryRobot).Name, L.T("paint.finish." + f)));
                    }
                    // The weekend event's goals reached (the last one's flag is announced as flair)
                    foreach (var g in LastPay.WeekendGoals)
                        _news.Enqueue(g.Flag != null ? L.T("weekend.done_toast", L.T("weekend.name." + LastPay.WeekendEvent))
                            : L.T("weekend.goal_toast", L.T("weekend.name." + LastPay.WeekendEvent), g.Index + 1, g.Reward.Amount.ToString("N0"), Hub.CurrencyName(g.Reward.Currency, g.Reward.Amount)));
                    // A rival wrote (the inbox)
                    if (LastPay.LetterFrom != null && Rivals.Get(LastPay.LetterFrom) != null)
                        _news.Enqueue(L.T("inbox.new_toast", Rivals.Get(LastPay.LetterFrom).Name));
                    // A Collection milestone newly reached: its prize waits in Profile > Collection
                    foreach (var key in LocalPlayer.TakeNewCollectionMilestones())
                    {
                        var set = Collection.SetOf(key);
                        _news.Enqueue(set == null ? L.T("collection.book_ready_toast")
                            : L.T(key.EndsWith(".full") ? "collection.whole_ready_toast" : "collection.half_ready_toast", L.T("collection.set." + set.Value.ToString().ToLowerInvariant())));
                    }
                    if (LastPay.CircuitRun != null)
                    {
                        foreach (var r in LastPay.CircuitRun.Prizes)
                            _news.Enqueue(L.T("circuit.prize_toast", r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency, r.Amount)));
                        if (LastPay.CircuitRun.Opened >= 0)
                            _news.Enqueue(L.T("circuit.opened_toast", L.T("circuit.league." + LastPay.CircuitRun.Opened)));
                    }
                    if (LastPay.GauntletRun != null)
                        foreach (var r in LastPay.GauntletRun.Milestones)
                            _news.Enqueue(L.T("gauntlet.milestone_toast", r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency)));
                    _announceIn = Mathf.Min(_announceIn, 1f);
                    if (Tutorial) { FinishTutorial(); return; }
                    TrackEnd(won, draw);
                    LastXp = testDrive ? 0 : (int)MatchRewards.Xp(LastSetup?.Challenge != null && Session.Online == null ? MatchMode.QuickMatch : LastMode, won); // as RecordMatch counts it
                    Ads.MatchDone(!testDrive && LastMode != MatchMode.Practice && LastMode != MatchMode.Friendly);
                    Router.ShowMenus();
                    Router.Push(new ResultsScreen());
                }
                return;
            }

            // Menu robot: shown where the current screen wants it, turned by dragging
            var at = Router.ShowcaseAt;
            if (at.HasValue)
            {
                var me = (Router.Current as NewRobotScreen)?.Robot ?? LocalPlayer.SelectedRobot;
                Showcase.Show(me.DefId, me.Level, LocalPlayer.FittedIds(me), me.Paint, me.Condition);
                bool drag = PointerDrag(out float dx);
                if (drag) Showcase.Drag(dx);
                Showcase.Tick(at.Value, autoSpin: !drag && (Router.Current is HomeScreen || Router.Current is NewRobotScreen), Router.BackgroundName);
            }
            else
            {
                Showcase.Hide();
                Cam.Overview(Vector3.zero);
            }
        }

        bool _dragRefused;
        static readonly List<UnityEngine.EventSystems.RaycastResult> _uiHits = new List<UnityEngine.EventSystems.RaycastResult>();

        /// <summary>Whether a press at <paramref name="pos"/> lands on a button, slider or scrolling list.</summary>
        static bool OverControl(Vector2 pos)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return false;
            _uiHits.Clear();
            es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = pos }, _uiHits);
            foreach (var h in _uiHits)
                if (h.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null || h.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null)
                    return true;
            return false;
        }

        /// <summary>A horizontal drag on the right part of the screen (where the robot stands).</summary>
        bool PointerDrag(out float dx)
        {
            dx = 0f;
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p == null || !p.press.isPressed) { _dragging = _dragRefused = false; return false; }
            var pos = p.position.ReadValue();
            if (!_dragging)
            {
                if (_dragRefused) return false; // this press began on a button or a list: it is theirs
                _dragging = pos.x > UnityEngine.Screen.width * 0.45f && !OverControl(pos);
                _dragRefused = !_dragging;
                _lastPointer = pos;
                return false;
            }
            dx = pos.x - _lastPointer.x;
            _lastPointer = pos;
            return true;
        }
    }
}
