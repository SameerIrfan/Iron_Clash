using System.Collections.Generic;
using IronClash.Client.Flow;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>Art names shared by the screens.</summary>
    public static class Art
    {
        public static string Key(RobotDef r) => r.Name.Replace(" ", "").ToLowerInvariant();
        /// <summary>The owner's 768 px selection picture of a robot in a corner colour ("red" or "blue").</summary>
        public static string Robot(RobotDef r, string colour) => $"Select_{Key(r)}_{colour}";
        /// <summary>The add-on weapon's inventory picture; shields have none yet (requested in Docs/ArtPack-Requests.md).</summary>
        public static string AddOn(AddOnDef a) => a.Kind == AddOnKind.Weapon ? "AddOn_" + a.Weapon.Name.Replace(" ", "").ToLowerInvariant() : null;
        public static string Rarity(Tier t) => "Rarity_" + t.ToString().ToLowerInvariant();
        public static string TierName(Tier t) => L.T("tier." + t.ToString().ToLowerInvariant());
    }

    // ------------------------------------------------------------------------------------------ Home

    /// <summary>Home (approved layout): the selected robot in 3D centre stage, big PLAY bottom-right, every hub screen one tap away.</summary>
    public sealed class HomeScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override Vector2? Showcase => new Vector2(0.5f, 0.42f);

        public override void Build()
        {
            UiKit.Img("Logo", Root, "Logo", new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(360f, 186f));

            // Hub screens: four down each side
            Nav(0, "nav.garage", "Icon_robots", () => Router.Push(new GarageScreen()));
            Nav(1, "nav.workshop", "Icon_wrench", () => Router.Push(new WorkshopScreen()));
            Nav(2, "nav.inventory", "Icon_inventory", () => Router.Push(new InventoryScreen()));
            Nav(3, "nav.crafting", "Icon_upgrade", () => Router.Push(new CraftingScreen()));
            Nav(4, "nav.shop", "Icon_shop", () => Router.Push(new ShopScreen()));
            var daily = Nav(5, "nav.daily", "Icon_trophy", () => Router.Push(new DailyRewardsScreen()));
            Nav(6, "nav.friends", "Icon_friends", () => Router.Push(new FriendsScreen()));
            Nav(7, "nav.profile", "Icon_leaderboards", () => Router.Push(new ProfileScreen()));

            // Badges: a reward waiting, a robot being repaired
            var login = LocalPlayer.Data.Login;
            if (IronClash.Core.Economy.DailyRewards.CanClaim(login, LocalPlayer.Now) || IronClash.Core.Economy.DailyRewards.CanSpin(login, LocalPlayer.Now))
                Badge(daily, "!");
            if (LocalPlayer.Data.Repairs.Count > 0) Badge((RectTransform)Root.Find("Nav1"), LocalPlayer.Data.Repairs.Count.ToString());

            // The robot under the spotlight
            var me = LocalPlayer.SelectedRobot;
            var info = UiKit.Label("Robot", Root, null, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(900f, 56f));
            info.text = me.Def.Name;
            info.fontStyle = FontStyle.Bold;
            if (LocalPlayer.InRepair(me))
            {
                var rep = UiKit.Label("Repair", Root, "home.in_repair", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(900f, 36f));
                rep.color = UiKit.Hazard;
            }
            var sub = UiKit.Label("RobotSub", Root, "home.robot_line", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 122f), new Vector2(900f, 40f),
                Art.TierName(me.Def.Tier), me.Level + 1, Mathf.RoundToInt(me.Condition * 100f)); // players count levels from 1
            sub.color = UiKit.Muted;
            UiKit.MakeButton("ChangeRobot", Root, "home.change_robot", () => Router.Push(new GarageScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(320f, 72f));

            UiKit.MakeButton("Play", Root, "nav.play", () => Router.Push(new ModeSelectScreen()), BottomRight, new Vector2(-40f, 40f), new Vector2(520f, 170f), "Icon_play", primary: true);
        }

        RectTransform Nav(int i, string key, string icon, System.Action go)
        {
            bool right = i >= 4;
            int row = i % 4;
            var anchor = right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            return (RectTransform)UiKit.MakeButton("Nav" + i, Root, key, go, anchor, new Vector2(right ? -40f : 40f, -150f - row * 104f), new Vector2(380f, 92f), icon).transform;
        }

        /// <summary>A small red marker on a button's corner.</summary>
        static void Badge(RectTransform on, string text)
        {
            var dot = UiKit.Img("Badge", on, null, new Vector2(1f, 1f), new Vector2(10f, 10f), new Vector2(44f, 44f));
            dot.color = new Color(0.86f, 0.16f, 0.12f);
            var t = UiKit.Label("Text", dot.rectTransform, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            t.text = text;
            t.fontStyle = FontStyle.Bold;
        }
    }

    // ------------------------------------------------------------------------------------------ Mode select

    public sealed class ModeSelectScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override string TitleKey => "mode.title";

        public override void Build()
        {
            var t = UiKit.Label("Title", Root, "mode.title", 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 70f));
            t.fontStyle = FontStyle.Bold;
            Card(-600f, "mode.quick_match", "mode.quick_match.desc", "mode.quick_match.go", () => { if (GameFlow.Instance.ReadyForCompetitive()) Router.Push(new SearchingScreen()); }, true);
            Card(0f, "mode.practice", "mode.practice.desc", "mode.practice.go", () => Router.Push(new PracticeSetupScreen()), true);
            Card(600f, "mode.ranked", "mode.ranked.desc", "mode.ranked_locked", null, false);
        }

        void Card(float x, string titleKey, string descKey, string buttonKey, System.Action go, bool open)
        {
            var card = UiKit.Panel("Card", Root, Centre, new Vector2(x, -60f), new Vector2(540f, 600f)).rectTransform;
            var title = UiKit.Label("Title", card, titleKey, 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(480f, 70f));
            title.fontStyle = FontStyle.Bold;
            title.color = open ? UiKit.Hazard : UiKit.Muted;
            var desc = UiKit.Label("Desc", card, descKey, 27, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(460f, 300f));
            desc.color = open ? UiKit.TextColour : UiKit.Muted;
            var b = UiKit.MakeButton("Go", card, buttonKey, go, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(440f, 110f), open ? "Icon_play" : null, primary: open);
            if (!open) UiKit.SetEnabled(b, false);
        }
    }

    // ------------------------------------------------------------------------------------------ Searching

    /// <summary>Matchmaking. Until the game servers are live (Phase 5), a bot at the player's level joins (GDD bot backfill).</summary>
    public sealed class SearchingScreen : UiScreen
    {
        public override string Background => "Bg_title";
        Text _status, _time;
        float _age;
        bool _done;

        public override void Build()
        {
            var p = UiKit.Panel("Panel", Root, Centre, new Vector2(0f, -40f), new Vector2(980f, 520f)).rectTransform;
            var title = UiKit.Label("Title", p, "search.title", 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 70f));
            title.fontStyle = FontStyle.Bold;
            _time = UiKit.Label("Time", p, null, 64, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(900f, 90f));
            _time.color = UiKit.Hazard;
            _status = UiKit.Label("Status", p, "search.status", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(880f, 90f));
            _status.color = UiKit.Muted;
            UiKit.MakeButton("Cancel", p, "common.cancel", () => Router.Back(), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(360f, 100f));
        }

        public override void Tick()
        {
            if (_done) return;
            _age += Time.deltaTime;
            int s = Mathf.FloorToInt(_age);
            _time.text = $"{s / 60}:{s % 60:00}";
            if (_age > 2.5f) _status.text = L.T("search.bot_joining");
            if (_age > 4f)
            {
                _done = true;
                var flow = GameFlow.Instance;
                Router.Back();
                flow.Versus(flow.QuickMatchSetup(), MatchMode.BotBackfill);
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Practice setup

    public sealed class PracticeSetupScreen : UiScreen
    {
        public override string Background => "Bg_title";
        static string _opponent = "jugg_anvil";
        static int _arena;
        static BotDifficulty _difficulty = BotDifficulty.Normal;

        public override void Build()
        {
            foreach (Transform c in Root) Object.Destroy(c.gameObject);
            var title = UiKit.Label("Title", Root, "practice.title", 50, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -130f), new Vector2(1000f, 70f));
            title.fontStyle = FontStyle.Bold;

            // Opponent: 8 robots, 2 rows
            UiKit.Label("OppLabel", Root, "practice.opponent", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -210f), new Vector2(600f, 50f));
            for (int i = 0; i < GameData.Robots.Count; i++)
            {
                var r = GameData.Robots[i];
                var pos = new Vector2(60f + (i % 4) * 270f, -270f - (i / 4) * 300f);
                bool sel = r.Id == _opponent;
                var card = UiKit.Img("Opp" + i, Root, sel ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, new Vector2(250f, 280f), raycast: true);
                var b = card.gameObject.AddComponent<Button>();
                string id = r.Id;
                b.onClick.AddListener(() => { _opponent = id; Build(); });
                UiKit.Img("Pic", card.rectTransform, Art.Robot(r, "blue"), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(220f, 200f));
                var n = UiKit.Label("Name", card.rectTransform, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(240f, 36f));
                n.text = r.Name;
                n.fontStyle = FontStyle.Bold;
                var t = UiKit.Label("Tier", card.rectTransform, null, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(240f, 30f));
                t.text = Art.TierName(r.Tier);
                t.color = sel ? UiKit.Hazard : UiKit.Muted;
            }

            // Arena and difficulty on the right
            var right = UiKit.Panel("Options", Root, TopRight, new Vector2(-40f, -200f), new Vector2(700f, 560f)).rectTransform;
            UiKit.Label("ArenaLabel", right, "practice.arena", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -40f), new Vector2(600f, 50f));
            for (int i = 0; i < Arenas.All.Count; i++)
            {
                int idx = i;
                Choice(right, Arenas.All[i].Name, i == _arena, () => { _arena = idx; Build(); }, new Vector2(40f + i * 315f, -100f), new Vector2(300f, 90f));
            }
            UiKit.Label("DiffLabel", right, "practice.difficulty", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -230f), new Vector2(600f, 50f));
            var diffs = new[] { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard };
            for (int i = 0; i < diffs.Length; i++)
            {
                var d = diffs[i];
                Choice(right, L.T("difficulty." + d.ToString().ToLowerInvariant()), d == _difficulty, () => { _difficulty = d; Build(); }, new Vector2(40f + i * 210f, -290f), new Vector2(200f, 90f));
            }
            var me = LocalPlayer.SelectedRobot;
            var you = UiKit.Label("You", right, "practice.you", 26, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -420f), new Vector2(620f, 100f),
                me.Def.Name, LocalPlayer.FittedTo(me).Count);
            you.color = UiKit.Muted;

            UiKit.MakeButton("Fight", Root, "practice.fight", Fight, BottomRight, new Vector2(-40f, 40f), new Vector2(520f, 160f), "Icon_play", primary: true);
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => pick());
            var l = UiKit.Label("Text", img.rectTransform, null, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            l.text = text;
            l.color = on ? UiKit.Hazard : UiKit.TextColour;
        }

        void Fight()
        {
            var opp = GameData.Robot(_opponent);
            var flow = GameFlow.Instance;
            var setup = flow.SetupFor(opp.Id, MatchSetup.RandomAddOns(opp, n => Random.Range(0, n)), Arenas.All[_arena], _difficulty);
            flow.Versus(setup, MatchMode.Practice);
        }
    }

    // ------------------------------------------------------------------------------------------ Versus intro

    /// <summary>Red corner against blue corner for a moment while the fight is set up.</summary>
    public sealed class VersusScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override bool TopBar => false;
        readonly MatchSetup _setup;
        readonly MatchMode _mode;
        RectTransform _left, _right, _vs;
        float _age;
        bool _started;

        public VersusScreen(MatchSetup setup, MatchMode mode) { _setup = setup; _mode = mode; }

        public override bool OnBack() => false; // the fight is about to start

        public override void Build()
        {
            var me = GameData.Robot(_setup.PlayerRobot);
            var foe = GameData.Robot(_setup.OpponentRobot);
            _left = Side(me, "red", LocalPlayer.DisplayName, -1f);
            _right = Side(foe, "blue", L.T(_mode == MatchMode.Practice ? "versus.ai" : "versus.bot"), 1f);
            _vs = UiKit.Rect("VS", Root, Centre, new Vector2(0f, 40f), new Vector2(300f, 200f));
            var vs = UiKit.Label("Text", _vs, "versus.vs", 150, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(300f, 200f));
            vs.fontStyle = FontStyle.BoldAndItalic;
            vs.color = UiKit.Hazard;
            vs.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4f, -4f);
            var arena = UiKit.Label("Arena", Root, "versus.arena", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 60f), _setup.Arena.Name);
            arena.fontStyle = FontStyle.Bold;
            arena.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        }

        RectTransform Side(RobotDef r, string colour, string player, float side)
        {
            var root = UiKit.Rect(colour, Root, Centre, new Vector2(side * 520f, 40f), new Vector2(760f, 860f));
            var pic = UiKit.Img("Robot", root, Art.Robot(r, colour), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(740f, 680f));
            if (side > 0f) pic.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // blue faces the red corner
            var name = UiKit.Label("Name", root, null, 58, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(740f, 80f));
            name.text = r.Name;
            name.fontStyle = FontStyle.Bold;
            name.color = colour == "red" ? new Color(1f, 0.45f, 0.38f) : new Color(0.45f, 0.65f, 1f);
            var who = UiKit.Label("Player", root, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(740f, 46f));
            who.text = player;
            who.color = UiKit.Muted;
            return root;
        }

        public override void Tick()
        {
            _age += Time.deltaTime;
            // Slide in from the sides, then the VS stamps down
            float s = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.35f), 3f);
            _left.anchoredPosition = new Vector2(Mathf.Lerp(-1400f, -520f, s), 40f);
            _right.anchoredPosition = new Vector2(Mathf.Lerp(1400f, 520f, s), 40f);
            float v = Mathf.Clamp01((_age - 0.35f) / 0.15f);
            _vs.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, v);
            _vs.gameObject.SetActive(_age > 0.35f);
            if (!_started && _age > 2.4f)
            {
                _started = true;
                GameFlow.Instance.StartMatch(_setup, _mode);
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Pause

    public sealed class PauseScreen : UiScreen
    {
        public override bool Modal => true;
        public override bool TopBar => false;

        public override void Build()
        {
            var flow = GameFlow.Instance;
            var p = UiKit.Panel("Panel", Root, Centre, Vector2.zero, new Vector2(720f, 620f)).rectTransform;
            var t = UiKit.Label("Title", p, "pause.title", 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(640f, 80f));
            t.fontStyle = FontStyle.Bold;
            if (flow.LastMode != MatchMode.Practice)
            {
                var note = UiKit.Label("Note", p, "pause.online_note", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(640f, 40f));
                note.color = UiKit.Muted;
            }
            UiKit.MakeButton("Resume", p, "pause.resume", flow.Resume, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(520f, 110f), "Icon_play", primary: true);
            UiKit.MakeButton("Settings", p, "nav.settings", () => Router.Push(new SettingsScreen()), new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(520f, 100f), "Icon_settings");
            UiKit.MakeButton("Leave", p, "pause.leave", Leave, new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(520f, 100f), "Icon_close");
        }

        public override bool OnBack()
        {
            GameFlow.Instance.Resume();
            return false;
        }

        void Leave()
        {
            var flow = GameFlow.Instance;
            if (flow.LastMode == MatchMode.Practice) flow.Leave();
            else Router.Confirm(L.T("pause.leave_confirm"), "pause.leave", flow.Leave);
        }
    }

    // ------------------------------------------------------------------------------------------ Results

    /// <summary>
    /// After the VICTORY / DEFEAT / DRAW banner: how it ended, the fight's numbers, rewards and the Final Blow rating,
    /// then play again, garage or home. The battle stays visible behind it.
    /// </summary>
    public sealed class ResultsScreen : UiScreen
    {
        public override bool TopBar => false;
        public override bool OnBack() { GameFlow.Instance.ToHome(); return false; }

        public override void Build()
        {
            var flow = GameFlow.Instance;
            var s = flow.Session.State;
            var me = s.Robots[0];
            bool won = s.Winner == 0;
            var p = UiKit.Panel("Panel", Root, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1280f, 640f)).rectTransform;

            string how = s.Reason switch
            {
                WinReason.Destroyed => L.T("results.by_knockout"),
                WinReason.Timeout => L.T("results.on_points"),
                WinReason.Forfeit => L.T("results.by_forfeit"),
                _ => ""
            };
            var h = UiKit.Label("How", p, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1200f, 46f));
            h.text = how;
            h.color = UiKit.Muted;

            // Fight numbers
            var rows = new List<(string, string)>
            {
                (L.T("results.stat.condition"), $"{me.HealthFraction * 100f:0}%"),
                (L.T("results.stat.dealt"), me.DamageDealt.ToString("N0")),
                (L.T("results.stat.received"), me.DamageTaken.ToString("N0")),
                (L.T("results.stat.duration"), $"{(int)flow.Session.MatchDuration / 60}:{(int)flow.Session.MatchDuration % 60:00}"),
            };
            if (won && s.Reason == WinReason.Destroyed) rows.Add((L.T("results.stat.final_blow"), L.T("rating." + s.FinalBlow.ToString().ToLowerInvariant())));
            for (int i = 0; i < rows.Count; i++)
            {
                var k = UiKit.Label("K" + i, p, null, 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(80f, -110f - i * 52f), new Vector2(420f, 46f));
                k.text = rows[i].Item1;
                k.color = UiKit.Muted;
                var v = UiKit.Label("V" + i, p, null, 30, TextAnchor.MiddleRight, TopLeft, new Vector2(500f, -110f - i * 52f), new Vector2(200f, 46f));
                v.text = rows[i].Item2;
                v.fontStyle = FontStyle.Bold;
            }

            // Rewards
            var rw = UiKit.Label("Rewards", p, "results.rewards", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -110f), new Vector2(420f, 46f));
            rw.color = UiKit.Muted;
            UiKit.Img("Coin", p, "Currency_coins", TopLeft, new Vector2(800f, -170f), new Vector2(90f, 90f));
            var coins = UiKit.Label("Coins", p, null, 46, TextAnchor.MiddleLeft, TopLeft, new Vector2(900f, -180f), new Vector2(320f, 70f));
            coins.text = "+" + flow.LastCoins.ToString("N0");
            coins.fontStyle = FontStyle.Bold;
            coins.color = UiKit.Hazard;
            var xp = UiKit.Label("Xp", p, "results.xp", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -280f), new Vector2(420f, 46f), flow.LastXp);
            var lvl = UiKit.Label("Level", p, "profile.level_progress", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -330f), new Vector2(420f, 40f),
                LocalPlayer.Data.Level, LocalPlayer.Data.Xp, LocalPlayer.XpForNext(LocalPlayer.Data.Level));
            lvl.color = UiKit.Muted;
            if (flow.LastMode == MatchMode.Practice)
            {
                var note = UiKit.Label("Note", p, "results.note.practice", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -380f), new Vector2(440f, 60f));
                note.color = UiKit.Muted;
            }
            else if (MatchRewards.AppliesPersistentDamage(flow.LastMode))
            {
                // Lasting damage (half of the fight's damage stays on the robot)
                var robot = LocalPlayer.SelectedRobot;
                var cond = UiKit.Label("Condition", p, "results.condition", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -380f), new Vector2(440f, 40f),
                    Mathf.RoundToInt(flow.LastConditionBefore * 100f), Mathf.RoundToInt(robot.Condition * 100f));
                cond.color = UiKit.Hazard;
                if (robot.Condition < 0.999f)
                    UiKit.MakeButton("Repair", p, "results.repair_now", () => { flow.ToHome(); Router.Push(new WorkshopScreen()); }, TopLeft, new Vector2(800f, -430f), new Vector2(260f, 70f), "Icon_wrench");
            }

            UiKit.MakeButton("PlayAgain", p, "results.play_again", flow.PlayAgain, new Vector2(0f, 0f), new Vector2(60f, 40f), new Vector2(460f, 120f), "Icon_play", primary: true);
            UiKit.MakeButton("Garage", p, "results.garage", flow.ToGarage, new Vector2(0.5f, 0f), new Vector2(60f, 40f), new Vector2(330f, 120f), "Icon_robots");
            UiKit.MakeButton("Home", p, "results.home", flow.ToHome, new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(330f, 120f), "Icon_home");
        }
    }
}
