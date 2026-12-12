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
            Showcase = Showcase.Create(transform, fx, cam.Cam);
            Battle.PauseRequested += Pause;
            Router.BackInBattle += Pause;
            Router.BackAtRoot += () => Router.Confirm(L.T("home.quit_confirm"), "home.quit", Application.Quit);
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
        public MatchSetup RumbleSetup()
        {
            var me = LocalPlayer.SelectedRobot;
            var fitted = LocalPlayer.FittedTo(me);
            int power = PowerRating.Of(me, fitted.ToArray());
            var skill = BotOpponent.Skill(LocalPlayer.Data.QuickMatches, 0);
            var pool = Rivals.All.ToList();
            var setup = SetupFor(me.DefId, new List<string>(), IronClash.Core.Combat.Rumble.Scrapheap, skill);
            setup.Rumblers = new List<MatchSetup.RumbleEntrant>();
            for (int i = 1; i < RumbleSize && pool.Count > 0; i++)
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
            var spec = new LoadoutSpec { Robot = me.DefId, Level = me.Level, AddOns = LocalPlayer.FittedIds(me), Paint = me.Paint };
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
            var setup = new MatchSetup
            {
                PlayerRobot = client.Mine.Robot, PlayerAddOns = client.Mine.AddOns, PlayerPaintJob = client.Mine.Paint,
                OpponentRobot = client.Theirs.Robot, OpponentAddOns = client.Theirs.AddOns, OpponentPaintJob = client.Theirs.Paint, Arena = Arenas.All[client.ArenaIndex],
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
            // and with its parts as worn as they are (Practice: as new)
            // Matches that keep damage use the parts as worn; the others use them as new unless the setup says otherwise
            if (setup.PlayerRobot == LocalPlayer.SelectedRobot.DefId)
                setup.PlayerParts = MatchRewards.AppliesPersistentDamage(mode) ? LocalPlayer.Fits(LocalPlayer.SelectedRobot, true) : setup.PlayerParts ?? LocalPlayer.Fits(LocalPlayer.SelectedRobot, false);
            LastSetup = setup;
            LastMode = mode;
            Session.Begin(setup);
            EnterBattle();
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

        public void Pause()
        {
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

        string ModeName => LastSetup.Training ? "Training" : LastSetup.TestDrive ? "TestDrive" : LastSetup.Challenge != null ? "Challenge" : LastMode.ToString();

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
            if (Session.State != null && !Session.State.IsOver && LastMode != MatchMode.Practice)
                LocalPlayer.RecordMatch(LastMode, false, false, FinalBlowRating.None, Session.State.Robots[0].HealthFraction, left: true, rival: Session.Online == null ? LastSetup?.RivalId : null);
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
            else if (LastMode == MatchMode.Practice) Versus(LastSetup, LastMode);
            else if (LastMode == MatchMode.Rumble) { if (ReadyForCompetitive()) Versus(RumbleSetup(), LastMode); }
            else if (ReadyForCompetitive()) Versus(QuickMatchSetup(), LastMode);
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
        readonly Queue<string> _news = new Queue<string>();

        /// <summary>New achievements show as a message in the menus and on the results screen, one after another.</summary>
        void Announce()
        {
            _announceIn -= Time.unscaledDeltaTime;
            if (_announceIn > 0f || Router.Current is SplashScreen || Tutorial) return;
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
            _announceIn = id == null ? 1f : 3f;
            if (id == null) return;
            var pay = string.Join(", ", Milestones.AchievementCurrencies(id).ConvertAll(r => r.Amount.ToString("N0") + " " + Hub.CurrencyName(r.Currency)));
            if (Milestones.AchievementItem(id, out var kind, out var item))
                pay += (pay.Length > 0 ? ", " : "") + (kind == ItemKind.AddOn ? GameData.AddOnById(item).Name : PartCatalogue.ById(item).Name) + " (" + Art.TierName(kind == ItemKind.AddOn ? GameData.AddOnById(item).Tier : PartCatalogue.ById(item).Tier) + ")";
            Router.Toast(pay.Length > 0 ? L.T("ach.unlocked_pay", L.T("ach." + id), pay, "") : L.T("ach.unlocked", L.T("ach." + id)), Art.Achievement(id));
            GameAudio.Play("ui_confirm", 0.8f);
        }

        void EndBattle()
        {
            _inBattle = false;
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
                if (!_resultsShown && Battle.ResultsReady)
                {
                    _resultsShown = true;
                    ForgetRejoin();
                    var s = Session.State;
                    bool won = s.Winner == 0, draw = s.Reason == WinReason.Draw;
                    LastXpBefore = LocalPlayer.Data.Xp;
                    LastLevelBefore = LocalPlayer.Data.Level;
                    LastConditionBefore = LocalPlayer.SelectedRobot.Condition;
                    bool testDrive = Session.Online == null && LastSetup != null && LastSetup.TestDrive;
                    LastPay = testDrive ? new LocalPlayer.MatchPay() // a test drive leaves no trace: no stats, XP, coins or missions
                        : LocalPlayer.RecordMatch(LastMode, won, draw, won ? s.FinalBlow : FinalBlowRating.None, s.Robots[0].HealthFraction, fight: Session.Online == null ? s : null,
                        rival: Session.Online == null ? LastSetup?.RivalId : null, challenge: Session.Online == null && LastSetup?.Challenge != null);
                    if (testDrive) Stats.Track("test_drive", ("robot", LastSetup.PlayerRobot), ("result", draw ? "draw" : won ? "win" : "loss"));
                    foreach (var m in LastPay.Missions)
                    {
                        var r = DailyMissions.RewardFor(m.Level);
                        _news.Enqueue(L.T("missions.done_toast", Hub.MissionText(m), r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency)));
                    }
                    if (LastPay.AllMissions)
                        _news.Enqueue(L.T("missions.all_toast", DailyMissions.AllDoneReward.Amount.ToString("N0"), Hub.CurrencyName(DailyMissions.AllDoneReward.Currency)));
                    _announceIn = Mathf.Min(_announceIn, 1f);
                    if (Tutorial) { FinishTutorial(); return; }
                    TrackEnd(won, draw);
                    LastXp = testDrive ? 0 : (int)MatchRewards.Xp(LastSetup?.Challenge != null && Session.Online == null ? MatchMode.QuickMatch : LastMode, won); // as RecordMatch counts it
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

        /// <summary>A horizontal drag on the right part of the screen (where the robot stands).</summary>
        bool PointerDrag(out float dx)
        {
            dx = 0f;
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p == null || !p.press.isPressed) { _dragging = false; return false; }
            var pos = p.position.ReadValue();
            if (!_dragging)
            {
                _dragging = pos.x > UnityEngine.Screen.width * 0.45f;
                _lastPointer = pos;
                return false;
            }
            dx = pos.x - _lastPointer.x;
            _lastPointer = pos;
            return true;
        }
    }
}
