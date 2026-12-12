using System.Collections.Generic;
using IronClash.Client.Flow;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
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
        /// <summary>The add-on weapon's inventory picture; shields have none yet (requested in README.md, Appendix E).</summary>
        public static string AddOn(AddOnDef a) => "AddOn_" + (a.Kind == AddOnKind.Weapon ? a.Weapon.Name : a.Shield.Name).Replace(" ", "").ToLowerInvariant();
        /// <summary>A named rival's portrait.</summary>
        public static string Rival(string id) => "Rival_" + id;
        /// <summary>A daily challenge rule's icon (Bare Metal: Challenge_bare-metal).</summary>
        public static string Challenge(IronClash.Core.Matchmaking.ChallengeRule rule) => "Challenge_" + Kebab(rule.ToString());
        /// <summary>A weapon trait's icon (Wall Slam: Trait_wall-slam).</summary>
        public static string Trait(string trait) => "Trait_" + Kebab(trait);
        public static string Achievement(string id) => "Achievement_" + id;
        /// <summary>The icon of a weapon's trait for menus (the eight traits; burn, stun and slow have none here).</summary>
        public static string TraitIcon(WeaponDef w) => w.Effect == WeaponEffect.None || w.Effect == WeaponEffect.Burn || w.Effect == WeaponEffect.Stun
            || w.Effect == WeaponEffect.Slow ? null : Trait(w.Effect.ToString());

        /// <summary>A portrait with a dark rim (rivals' faces).</summary>
        public static Image Portrait(RectTransform parent, string id, Vector2 anchor, Vector2 pos, float size)
        {
            var rim = UiKit.Img("Rim", parent, null, anchor, pos, new Vector2(size, size));
            rim.color = new Color(0.05f, 0.06f, 0.07f);
            return UiKit.Img("Face", rim.rectTransform, Rival(id), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 8f, size - 8f));
        }

        /// <summary>Puts an icon just before a label's words (centred or left-aligned labels).</summary>
        public static Image IconBefore(Text label, string icon, float size)
        {
            float box = label.rectTransform.rect.width > 0f ? label.rectTransform.rect.width : label.rectTransform.sizeDelta.x;
            float words = Mathf.Min(label.preferredWidth, box);
            bool centred = label.alignment == TextAnchor.MiddleCenter || label.alignment == TextAnchor.UpperCenter || label.alignment == TextAnchor.LowerCenter;
            float left = centred ? -words * 0.5f : -box * 0.5f;
            if (centred) label.rectTransform.anchoredPosition += new Vector2((size + 8f) * 0.5f, 0f);
            else label.rectTransform.anchoredPosition += new Vector2(size + 8f, 0f);
            var img = UiKit.Img("Icon", label.rectTransform, icon, new Vector2(0.5f, 0.5f), new Vector2(left - size * 0.5f - 8f, 0f), new Vector2(size, size));
            img.preserveAspect = true;
            return img;
        }

        /// <summary>WallSlam to wall-slam.</summary>
        static string Kebab(string s)
        {
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i])) b.Append('-');
                b.Append(char.ToLowerInvariant(s[i]));
            }
            return b.ToString();
        }
        public static string Rarity(Tier t) => "Rarity_" + t.ToString().ToLowerInvariant();
        public static string TierName(Tier t) => L.T("tier." + t.ToString().ToLowerInvariant());
    }

    // ------------------------------------------------------------------------------------------ Home

    /// <summary>Home (approved layout): the selected robot in 3D centre stage, big PLAY bottom-right, every hub screen one tap away.</summary>
    public sealed class HomeScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override Vector2? Showcase => new Vector2(0.5f, 0.42f);

        /// <summary>Robots, badges and rewards may have changed on the screen above.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            UiKit.Img("Logo", Root, "Logo", new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(360f, 186f));

            // Hub screens: four down each side
            Nav(0, "nav.garage", "Icon_robots", () => Router.Push(new GarageScreen()));
            var workshop = Nav(1, "nav.workshop", "Icon_wrench", () => Router.Push(new WorkshopScreen()));
            Nav(2, "nav.inventory", "Icon_inventory", () => Router.Push(new InventoryScreen()));
            Nav(3, "nav.parts_garage", "Icon_weapons", () => Router.Push(new PartsGarageScreen()));
            Nav(4, "nav.market", "Icon_friends", () => Router.Push(new MarketScreen()));
            Nav(5, "nav.crafting", "Icon_upgrade", () => Router.Push(new CraftingScreen()));
            Nav(6, "nav.shop", "Icon_shop", () => Router.Push(new ShopScreen()));
            var daily = Nav(7, "nav.daily", "Icon_trophy", () => Router.Push(new DailyRewardsScreen()));
            Nav(8, "nav.friends", "Icon_friends", () => Router.Push(new FriendsScreen()));
            Nav(9, "nav.profile", "Icon_leaderboards", () => Router.Push(new ProfileScreen()));

            // Badges: a reward waiting, a robot being repaired
            var login = LocalPlayer.Data.Login;
            if (IronClash.Core.Economy.DailyRewards.CanClaim(login, LocalPlayer.Now) || IronClash.Core.Economy.DailyRewards.CanSpin(login, LocalPlayer.Now))
                Badge(daily, "!");
            if (LocalPlayer.Data.Repairs.Count > 0) Badge(workshop, LocalPlayer.Data.Repairs.Count.ToString());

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
            if (LocalPlayer.Data.TutorialDone && Milestones.FirstWinOpen(LocalPlayer.Data.FirstWinDay, LocalPlayer.Now))
            {
                var bonus = UiKit.Label("FirstWin", Root, "home.first_win", 26, TextAnchor.MiddleCenter, BottomRight, new Vector2(-40f, 216f), new Vector2(520f, 40f));
                bonus.color = UiKit.Hazard;
                bonus.fontStyle = FontStyle.Bold;
            }
            if (LocalPlayer.Data.TutorialDone && DailyChallenge.RewardOpen(LocalPlayer.Data.ChallengeWonDay, LocalPlayer.Now))
            {
                // Today's challenge is still there to win
                var c = DailyChallenge.Today(LocalPlayer.Now);
                var hint = UiKit.Label("Challenge", Root, "home.challenge", 24, TextAnchor.MiddleCenter, BottomRight, new Vector2(-40f, 254f), new Vector2(520f, 36f),
                    L.T("challenge.rule." + c.Rule.ToString().ToLowerInvariant()));
                hint.color = UiKit.TextColour;
                Art.IconBefore(hint, Art.Challenge(c.Rule), 40f);
            }
            GuideCard.Add(this, 700f);
        }

        RectTransform Nav(int i, string key, string icon, System.Action go)
        {
            bool right = i >= 5;
            int row = i % 5;
            var anchor = right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            return (RectTransform)UiKit.MakeButton("Nav" + i, Root, key, go, anchor, new Vector2(right ? -40f : 40f, -150f - row * 104f), new Vector2(380f, 92f), icon).transform;
        }

        /// <summary>A small red marker on a button's corner.</summary>
        static void Badge(RectTransform on, string text)
        {
            if (text == "!")
            {
                UiKit.Img("Badge", on, "Icon_notification-dot", new Vector2(1f, 1f), new Vector2(14f, 14f), new Vector2(54f, 54f)).preserveAspect = true;
                return;
            }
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
            // Five cards across: Quick Match, the daily challenge, Scrap Rumble, Practice, Ranked
            var quick = Card(-2f * Step, "mode.quick_match", "mode.quick_match.desc", "mode.quick_match.go", () => { if (GameFlow.Instance.ReadyForCompetitive()) Router.Push(new SearchingScreen()); }, true,
                Mathf.RoundToInt(MatchRewards.BotShare * 100f));
            if (Milestones.FirstWinOpen(LocalPlayer.Data.FirstWinDay, LocalPlayer.Now))
            {
                var bonus = UiKit.Label("FirstWin", quick, "mode.first_win", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 172f), new Vector2(W - 20f, 60f));
                bonus.color = UiKit.Hazard;
                bonus.fontStyle = FontStyle.Bold;
            }
            ChallengeCard(-Step);
            var rumble = Card(0f, "mode.rumble", "mode.rumble.desc", "mode.rumble.go", () => { if (GameFlow.Instance.ReadyForCompetitive()) GameFlow.Instance.Versus(GameFlow.Instance.RumbleSetup(), MatchMode.Rumble); },
                true, GameFlow.RumbleSize, Mathf.RoundToInt(new IronClash.Core.Combat.RumbleRules().EntryInterval));
            var pays = Hub.Small(rumble, L.T("mode.rumble.pays", IronClash.Core.Combat.Rumble.FirstCoins, IronClash.Core.Combat.Rumble.KnockoutCoins), 22,
                new Vector2(0.5f, 0f), new Vector2(0f, 186f), new Vector2(W - 30f, 60f), UiKit.Hazard);
            pays.fontStyle = FontStyle.Bold;
            Card(Step, "mode.practice", "mode.practice.desc", "mode.practice.go", () => Router.Push(new PracticeSetupScreen()), true);
            Card(2f * Step, "mode.ranked", "mode.ranked.desc", "mode.ranked_locked", null, false);
            if (JoinScreen.Available)
                UiKit.MakeButton("Local", Root, "mode.local", () => Router.Push(new JoinScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(560f, 100f));
        }

        /// <summary>A card's width and the distance between card centres.</summary>
        const float W = 352f, Step = 366f;

        RectTransform Card(float x, string titleKey, string descKey, string buttonKey, System.Action go, bool open, params object[] descArgs)
        {
            var card = UiKit.Panel("Card", Root, Centre, new Vector2(x, -60f), new Vector2(W, 640f)).rectTransform;
            var title = UiKit.Label("Title", card, titleKey, 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(W - 20f, 70f));
            title.fontStyle = FontStyle.Bold;
            title.color = open ? UiKit.Hazard : UiKit.Muted;
            var desc = UiKit.Label("Desc", card, descKey, 23, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(W - 40f, 300f), descArgs);
            desc.color = open ? UiKit.TextColour : UiKit.Muted;
            if (buttonKey == null) return card;
            var b = UiKit.MakeButton("Go", card, buttonKey, go, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(W - 40f, 110f), open ? "Icon_play" : "Icon_lock", primary: open);
            OneLine(b);
            if (!open) UiKit.SetEnabled(b, false);
            return card;
        }

        /// <summary>A narrow card's button keeps its label on one line, a little smaller when it is long ("Find a match").</summary>
        static void OneLine(Component button)
        {
            var t = button.GetComponentInChildren<Text>();
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = 22;
            t.verticalOverflow = VerticalWrapMode.Truncate; // best fit is skipped while text may overflow
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, t.fontSize * 1.25f); // room for one line only, so it shrinks instead of wrapping
        }

        /// <summary>Today's daily challenge: the rule, who and where, the reward (or that it is won) and when the next one comes.</summary>
        void ChallengeCard(float x)
        {
            var d = LocalPlayer.Data;
            var c = DailyChallenge.Today(LocalPlayer.Now);
            string rule = c.Rule.ToString().ToLowerInvariant();
            var card = Card(x, "mode.challenge", null, null, null, true);
            var ruleName = Hub.Small(card, L.T("challenge.rule." + rule), 28, new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(W - 40f, 44f), UiKit.TextColour);
            ruleName.fontStyle = FontStyle.Bold;
            Art.IconBefore(ruleName, Art.Challenge(c.Rule), 52f);
            Hub.Small(card, L.T("challenge.rule_desc." + rule), 21, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(W - 40f, 110f), UiKit.Muted, TextAnchor.UpperCenter);
            Hub.Small(card, L.T("challenge.versus", c.Rival.Name, GameData.Robot(c.Robot).Name, c.Arena.Name), 21, new Vector2(0.5f, 1f), new Vector2(0f, -288f),
                new Vector2(W - 40f, 64f), UiKit.TextColour, TextAnchor.UpperCenter);
            bool open = DailyChallenge.RewardOpen(d.ChallengeWonDay, LocalPlayer.Now);
            var reward = Hub.Small(card, open ? L.T("challenge.reward", DailyChallenge.RewardCoins.ToString("N0"), DailyChallenge.RewardPowerCells) : L.T("challenge.won"),
                22, new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(W - 30f, 64f), UiKit.Hazard);
            reward.fontStyle = FontStyle.Bold;
            Hub.Small(card, L.T("challenge.next", Hub.Time((int)DailyChallenge.SecondsLeft(LocalPlayer.Now))), 20, new Vector2(0.5f, 0f), new Vector2(0f, 176f),
                new Vector2(W - 30f, 34f), UiKit.Muted);
            OneLine(UiKit.MakeButton("Challenge", card, open ? "challenge.go" : "challenge.again", () => GameFlow.Instance.Versus(GameFlow.Instance.ChallengeSetup(), MatchMode.Practice),
                new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(W - 40f, 110f), "Icon_play", primary: open));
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
        static bool _dummy;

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
                string id = r.Id;
                UiKit.Clickable(card, () => { _opponent = id; Build(); });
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
                Choice(right, L.T("difficulty." + d.ToString().ToLowerInvariant()), !_dummy && d == _difficulty, () => { _difficulty = d; _dummy = false; Build(); },
                    new Vector2(40f + i * 157f, -290f), new Vector2(147f, 90f));
            }
            Choice(right, L.T("difficulty.dummy"), _dummy, () => { _dummy = true; Build(); }, new Vector2(40f + 3 * 157f, -290f), new Vector2(147f, 90f));
            var me = LocalPlayer.SelectedRobot;
            var you = UiKit.Label("You", right, "practice.you", 26, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -420f), new Vector2(620f, 100f),
                me.Def.Name, LocalPlayer.FittedTo(me).Count);
            you.color = UiKit.Muted;

            UiKit.MakeButton("Fight", Root, "practice.fight", Fight, BottomRight, new Vector2(-40f, 40f), new Vector2(520f, 160f), "Icon_play", primary: true);
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            UiKit.Clickable(img, pick);
            var l = UiKit.Label("Text", img.rectTransform, null, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            l.text = text;
            l.color = on ? UiKit.Hazard : UiKit.TextColour;
        }

        void Fight()
        {
            var opp = GameData.Robot(_opponent);
            var flow = GameFlow.Instance;
            // A dummy carries nothing, so every hit shows the bare robot's numbers
            var addOns = _dummy ? new System.Collections.Generic.List<string>() : MatchSetup.RandomAddOns(opp, n => Random.Range(0, n));
            var setup = flow.SetupFor(opp.Id, addOns, Arenas.All[_arena], _difficulty);
            setup.Training = _dummy;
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
            var rival = _setup.Rival;
            if (_setup.TestDrive)
            {
                var banner = UiKit.Label("TestDrive", Root, "versus.test_drive", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 60f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
            }
            if (_setup.Challenge != null)
            {
                // The day's twist, across the top
                var banner = UiKit.Label("Challenge", Root, null, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 60f));
                banner.text = L.T("challenge.banner", L.T("challenge.rule." + _setup.Challenge.Rule.ToString().ToLowerInvariant()));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
                Art.IconBefore(banner, Art.Challenge(_setup.Challenge.Rule), 72f);
            }
            if (_setup.Rumble)
            {
                var banner = UiKit.Label("Rumble", Root, "versus.rumble", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
                _right = LineUp();
            }
            else _right = Side(foe, "blue", rival != null ? rival.Name : L.T(_setup.Training ? "versus.dummy" : _mode == MatchMode.Practice ? "versus.ai" : "versus.bot"), 1f, rival);
            if (_setup.Rematch)
            {
                var again = UiKit.Label("Rematch", Root, "versus.rematch", 46, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -110f), new Vector2(300f, 60f));
                again.fontStyle = FontStyle.BoldAndItalic;
                again.color = new Color(1f, 0.45f, 0.38f);
                UiKit.Outline(again, 3f);
            }
            _vs = UiKit.Rect("VS", Root, Centre, new Vector2(0f, 40f), new Vector2(300f, 200f));
            var vs = UiKit.Label("Text", _vs, "versus.vs", 150, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(300f, 200f));
            vs.fontStyle = FontStyle.BoldAndItalic;
            vs.color = UiKit.Hazard;
            UiKit.Outline(vs, 4f);
            var arena = UiKit.Label("Arena", Root, "versus.arena", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 60f), _setup.Arena.Name);
            arena.fontStyle = FontStyle.Bold;
            UiKit.Outline(arena, 3f);
        }

        /// <summary>A rumble's other robots, in the order they come in: face, name, robot and when they drop in.</summary>
        RectTransform LineUp()
        {
            var root = UiKit.Rect("LineUp", Root, Centre, new Vector2(520f, 40f), new Vector2(760f, 860f));
            float interval = new IronClash.Core.Combat.RumbleRules().EntryInterval;
            int n = _setup.Rumblers.Count;
            float row = Mathf.Min(150f, 820f / n);
            for (int i = 0; i < n; i++)
            {
                var e = _setup.Rumblers[i];
                var def = GameData.Robot(e.Robot);
                var line = UiKit.Panel("Entrant" + i, root, new Vector2(0.5f, 1f), new Vector2(0f, -10f - i * row), new Vector2(740f, row - 12f)).rectTransform;
                var stripe = UiKit.Img("Corner", line, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, row - 12f));
                stripe.color = PracticeSession.CornerOf(i + 1);
                float face = row - 26f;
                if (e.Rival != null) Art.Portrait(line, e.Rival.Id, new Vector2(0f, 0.5f), new Vector2(20f, 0f), face);
                var pic = UiKit.Img("Robot", line, Art.Robot(def, "blue"), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(face * 1.3f, face));
                pic.preserveAspect = true;
                pic.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                var who = UiKit.Label("Name", line, null, 34, TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(40f + face, 4f), new Vector2(420f, 44f));
                who.text = e.Rival != null ? e.Rival.Name : def.Name;
                who.fontStyle = FontStyle.Bold;
                who.rectTransform.pivot = new Vector2(0f, 0f);
                var what = UiKit.Label("Robot", line, null, 22, TextAnchor.UpperLeft, new Vector2(0f, 0.5f), new Vector2(40f + face, -2f), new Vector2(420f, 34f));
                what.rectTransform.pivot = new Vector2(0f, 1f);
                what.text = def.Name + "  ·  " + (i == 0 ? L.T("versus.rumble_starts") : L.T("versus.rumble_drops", $"{(int)(i * interval) / 60}:{(int)(i * interval) % 60:00}"));
                what.color = i == 0 ? UiKit.Hazard : UiKit.Muted;
            }
            return root;
        }

        RectTransform Side(RobotDef r, string colour, string player, float side, IronClash.Core.Matchmaking.RivalDef rival = null)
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
            if (rival != null)
            {
                // A named rival: the name stands out, then how they fight and the record against them, then what they say
                who.fontSize = 38;
                who.fontStyle = FontStyle.Bold;
                who.color = UiKit.TextColour;
                var rec = LocalPlayer.Data.Rivals.Find(x => x.Id == rival.Id);
                string record = _setup.Challenge != null ? L.T("challenge.today")
                    : rec == null || rec.Met == 0 ? L.T("versus.first_meet", IronClash.Core.Matchmaking.Rivals.Bounty)
                    : L.T("versus.record", rec.Wins, rec.Losses);
                var how = UiKit.Label("Style", root, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(740f, 40f));
                how.text = L.T("rival.style." + rival.Style.ToString().ToLowerInvariant()) + "  ·  " + record;
                how.color = UiKit.Hazard;
                UiKit.Outline(how, 2f);
                var says = UiKit.Label("Says", root, null, 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, -26f), new Vector2(740f, 40f));
                says.text = L.T("rival." + rival.Id + ".line");
                says.fontStyle = FontStyle.Italic;
                says.color = new Color(0.85f, 0.87f, 0.9f);
                UiKit.Outline(says, 2f);
                // Their face, at the outer bottom corner of their robot
                Art.Portrait(root, rival.Id, new Vector2(side > 0f ? 1f : 0f, 0f), new Vector2(side > 0f ? -20f : 20f, 176f), 190f);
            }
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

    // ------------------------------------------------------------------------------------------ Battle

    /// <summary>Nothing: the bottom of the menus while a fight is on.</summary>
    public sealed class BattleScreen : UiScreen
    {
        public override bool TopBar => false;
        public override bool OnBack() => false;
        public override void Build() { }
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
            if (flow.Session.Online != null)
            {
                var note = UiKit.Label("Note", p, "pause.online_note", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(640f, 40f));
                note.color = UiKit.Muted;
            }
            UiKit.MakeButton("Resume", p, "pause.resume", flow.Resume, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(520f, 110f), "Icon_play", primary: true);
            UiKit.MakeButton("Settings", p, "nav.settings", () => Router.Push(new SettingsScreen()), new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(520f, 100f), "Icon_settings");
            if (flow.Tutorial) return; // the First Fight is fought to its end (ScreenFlow, approved decision 4)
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
            if (flow.LastMode == MatchMode.Practice && flow.Session.Online == null) flow.Leave();
            else Router.Confirm(L.T(flow.Session.Online != null ? "pause.leave_online" : "pause.leave_confirm"), "pause.leave", flow.Leave);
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

        const float CountSeconds = 0.8f;
        Text _coins, _level;
        RectTransform _xpFill, _levelCard;
        float _age, _nextTick, _cardAge = -1f;
        bool _counted;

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
            bool rumble = s.Rumble != null;
            if (rumble) how = L.T("results.rumble_place", L.T("rumble.place." + Mathf.Clamp(me.Place, 1, 8)), s.Robots.Length);
            var h = UiKit.Label("How", p, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1200f, 46f));
            h.text = how;
            h.color = rumble && me.Place <= 3 ? UiKit.Hazard : UiKit.Muted;
            if (rumble) h.fontStyle = FontStyle.Bold;
            int streak = LocalPlayer.Data.Streak;
            if (won && !rumble && flow.LastMode != MatchMode.Practice && streak >= 2)
            {
                h.text = (how == "" ? "" : how + "  ·  ") + L.T(streak == LocalPlayer.Data.BestStreak && streak >= 3 ? "results.streak_best" : "results.streak", streak);
                h.color = UiKit.Hazard;
            }

            // Fight numbers
            var rows = new List<(string, string)>
            {
                (L.T("results.stat.condition"), $"{me.HealthFraction * 100f:0}%"),
                (L.T("results.stat.dealt"), me.DamageDealt.ToString("N0")),
                (L.T("results.stat.received"), me.DamageTaken.ToString("N0")),
                (L.T("results.stat.duration"), $"{(int)flow.Session.MatchDuration / 60}:{(int)flow.Session.MatchDuration % 60:00}"),
            };
            if (won && s.Reason == WinReason.Destroyed) rows.Add((L.T("results.stat.final_blow"), L.T("rating." + s.FinalBlow.ToString().ToLowerInvariant())));
            if (rumble)
            {
                rows.Insert(0, (L.T("results.stat.knockouts"), me.Knockouts.ToString()));
                Standings(s);
            }
            else if (s.Reason == WinReason.Timeout || (s.Reason == WinReason.Draw && me.HealthFraction > 0f))
            {
                // On points: show how the published formula (GDD 9.3) came out, yours : theirs
                var mine = Scoring.Breakdown(me, s.Robots[1]);
                var theirs = Scoring.Breakdown(s.Robots[1], me);
                string Points(float a, float b) => $"{a * 100f:0.0} : {b * 100f:0.0}";
                rows.RemoveAt(0); // the condition is in the points
                rows.Add((L.T("results.points.condition"), Points(mine.health, theirs.health)));
                rows.Add((L.T("results.points.damage"), Points(mine.damage, theirs.damage)));
                rows.Add((L.T("results.points.pressure"), Points(mine.pressure, theirs.pressure)));
                rows.Add((L.T("results.points.total"), Points(Scoring.TimeoutScore(me, s.Robots[1]), Scoring.TimeoutScore(s.Robots[1], me))));
            }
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
            var coins = UiKit.Label("Coins", p, null, 46, TextAnchor.MiddleLeft, TopLeft, new Vector2(900f, -180f), new Vector2(170f, 70f));
            coins.fontStyle = FontStyle.Bold;
            coins.color = UiKit.Hazard;
            _coins = coins;
            var pay = flow.LastPay;
            if (pay != null && pay.FirstWin + pay.Streak + pay.Bounty + pay.Challenge > 0)
            {
                // What came on top of the match's coins
                var extra = new List<string>();
                if (pay.FirstWin > 0) extra.Add(L.T("results.first_win", pay.FirstWin.ToString("N0")));
                if (pay.Streak > 0) extra.Add(L.T("results.streak_bonus", pay.Streak.ToString("N0")));
                if (pay.Bounty > 0) extra.Add(L.T("results.bounty", pay.Bounty.ToString("N0")));
                if (pay.Challenge > 0) extra.Add(L.T("results.challenge", pay.Challenge.ToString("N0"), pay.ChallengeCells));
                var ex = UiKit.Label("Extras", p, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(1060f, -172f), new Vector2(200f, 86f));
                ex.text = string.Join("\n", extra);
                ex.color = UiKit.Hazard;
            }
            if (pay != null && pay.LevelRewards.Count > 0) _levelCard = LevelCard(pay.LevelRewards);
            var xp = UiKit.Label("Xp", p, "results.xp", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -256f), new Vector2(420f, 40f), flow.LastXp);
            var bar = UiKit.Img("XpBar", p, null, TopLeft, new Vector2(800f, -300f), new Vector2(XpWidth, 12f));
            bar.color = new Color(0f, 0f, 0f, 0.5f);
            var fill = UiKit.Img("XpFill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 12f));
            fill.color = UiKit.Hazard;
            _xpFill = fill.rectTransform;
            _level = UiKit.Label("Level", p, null, 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -314f), new Vector2(420f, 34f));
            _level.color = UiKit.Muted;
            Count(0f);
            if (rumble)
            {
                var note = UiKit.Label("Note", p, "results.note.rumble", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f),
                    IronClash.Core.Combat.Rumble.KnockoutCoins);
                note.color = UiKit.Muted;
            }
            else if (flow.LastMode == MatchMode.Practice)
            {
                var note = UiKit.Label("Note", p, flow.PlayedOnline ? "results.note.online" : flow.LastSetup?.TestDrive == true ? "results.note.test_drive"
                    : flow.LastSetup?.Challenge != null ? "results.note.challenge" : "results.note.practice", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f));
                note.color = UiKit.Muted;
            }
            else if (MatchRewards.AppliesPersistentDamage(flow.LastMode))
            {
                // Lasting damage (half of the fight's damage stays on the robot)
                var robot = LocalPlayer.SelectedRobot;
                var cond = UiKit.Label("Condition", p, "results.condition", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -346f), new Vector2(440f, 40f),
                    Mathf.RoundToInt(flow.LastConditionBefore * 100f), Mathf.RoundToInt(robot.Condition * 100f));
                cond.color = UiKit.Hazard;
                if (robot.Condition < 0.999f)
                    UiKit.MakeButton("Repair", p, "results.repair_now", () => { flow.ToHome(); Router.Push(new WorkshopScreen()); }, TopLeft, new Vector2(800f, -394f), new Vector2(260f, 70f), "Icon_wrench");
            }

            // The fight's statistics: by weapon and by side (fights against the AI; online the server will keep them)
            if (flow.Session.Online == null)
                UiKit.MakeButton("Stats", p, "results.stats", () => BattleStatsPanel.Show(Router, me.Tally, L.T("stats.title_fight")),
                    new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(280f, 72f), "Icon_info");
            UiKit.MakeButton("PlayAgain", p, "results.play_again", flow.PlayAgain, new Vector2(0f, 0f), new Vector2(60f, 40f), new Vector2(460f, 120f), "Icon_play", primary: true);
            if (flow.LastSetup?.TestDrive == true)
            {
                string tried = flow.LastSetup.PlayerRobot;
                UiKit.MakeButton("Shop", p, "results.to_shop", () => flow.ToShop(tried), new Vector2(0.5f, 0f), new Vector2(60f, 40f), new Vector2(330f, 120f), "Icon_shop");
            }
            else UiKit.MakeButton("Garage", p, "results.garage", flow.ToGarage, new Vector2(0.5f, 0f), new Vector2(60f, 40f), new Vector2(330f, 120f), "Icon_robots");
            UiKit.MakeButton("Home", p, "results.home", flow.ToHome, new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(330f, 120f), "Icon_home");
        }

        const float XpWidth = 420f;

        /// <summary>A rumble's final places, left of the banner: place, colour, who, robot and knockouts; the player's row lit.</summary>
        void Standings(MatchState s)
        {
            var setup = GameFlow.Instance.LastSetup;
            var order = new List<RobotSim>(s.Robots);
            order.Sort((a, b) => a.Place.CompareTo(b.Place));
            // Just above the results panel and clear of the HUD's top frames (8 robots still fit under them)
            float Row = order.Count > 6 ? 30f : 34f;
            var card = UiKit.Panel("Standings", Root, new Vector2(0.5f, 0f), new Vector2(-490f, 680f), new Vector2(400f, 58f + order.Count * Row)).rectTransform;
            var title = UiKit.Label("Title", card, "results.standings", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(380f, 38f));
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i];
                float y = -48f - i * Row;
                bool me = r.Slot == 0;
                var tone = me ? UiKit.Hazard : UiKit.TextColour;
                var place = UiKit.Label("Place" + i, card, null, 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(16f, y), new Vector2(56f, Row));
                place.text = L.T("rumble.place." + Mathf.Clamp(r.Place, 1, 8));
                place.fontStyle = FontStyle.Bold;
                place.color = tone;
                var dot = UiKit.Img("Corner" + i, card, null, TopLeft, new Vector2(74f, y - (Row - 16f) * 0.5f), new Vector2(16f, 16f));
                dot.color = PracticeSession.CornerOf(r.Slot);
                var who = UiKit.Label("Who" + i, card, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(98f, y), new Vector2(230f, Row));
                who.supportRichText = true;
                string name = me ? LocalPlayer.DisplayName : setup?.RivalOf(r.Slot)?.Name ?? r.Def.Name;
                who.text = name + "  <size=17><color=#9aa3ad>" + r.Def.Name + "</color></size>";
                who.color = tone;
                if (me) who.fontStyle = FontStyle.Bold;
                var ko = UiKit.Label("Ko" + i, card, null, 22, TextAnchor.MiddleRight, TopLeft, new Vector2(320f, y), new Vector2(64f, Row));
                ko.text = r.Knockouts > 0 ? L.T("results.standings_ko", r.Knockouts) : "";
                ko.color = tone;
            }
        }

        /// <summary>What the new level paid, beside the banner; shown when the XP bar reaches it.</summary>
        RectTransform LevelCard(List<Reward> rewards)
        {
            int shown = Mathf.Min(rewards.Count, 4), rows = (shown + 1) / 2;
            var card = UiKit.Panel("LevelCard", Root, new Vector2(0.5f, 0f), new Vector2(480f, 700f), new Vector2(330f, 104f + rows * 64f)).rectTransform;
            var title = UiKit.Label("Title", card, "results.level_card", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(300f, 56f), LocalPlayer.Data.Level);
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            for (int i = 0; i < shown; i++)
            {
                var at = new Vector2(shown == 1 ? 90f : 24f + (i % 2) * 150f, -86f - (i / 2) * 64f); // one reward in the middle, more in twos
                UiKit.Img("Icon" + i, card, Hub.CurrencyIcon(rewards[i].Currency), TopLeft, at, new Vector2(56f, 56f));
                var amount = UiKit.Label("Amount" + i, card, null, 28, TextAnchor.MiddleLeft, TopLeft, at + new Vector2(62f, 0f), new Vector2(90f, 56f));
                amount.text = "+" + rewards[i].Amount.ToString("N0");
                amount.fontStyle = FontStyle.Bold;
            }
            card.gameObject.SetActive(false);
            return card;
        }

        /// <summary>The coins and XP count up to what was earned, through a new level if there is one.</summary>
        void Count(float t)
        {
            var flow = GameFlow.Instance;
            _coins.text = "+" + ((long)Mathf.Round(flow.LastCoins * t)).ToString("N0");
            int level = flow.LastLevelBefore, gained = 0;
            for (int l = level; l < LocalPlayer.Data.Level; l++) gained += LocalPlayer.XpForNext(l);
            float xp = flow.LastXpBefore + (gained + LocalPlayer.Data.Xp - flow.LastXpBefore) * t;
            while (level < LocalPlayer.Data.Level && xp >= LocalPlayer.XpForNext(level)) xp -= LocalPlayer.XpForNext(level++);
            _xpFill.sizeDelta = new Vector2(XpWidth * Mathf.Clamp01(xp / LocalPlayer.XpForNext(level)), 12f);
            _level.text = L.T("profile.level_progress", level, Mathf.RoundToInt(xp), LocalPlayer.XpForNext(level));
        }

        public override void Tick()
        {
            if (_cardAge >= 0f && _cardAge < 0.3f)
            {
                // The level card pops in
                _cardAge += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_cardAge / 0.3f) - 1f;
                _levelCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, 1f + 2.7f * k * k * k + 1.7f * k * k); // a little past full size, then back
            }
            if (_counted) return;
            _age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_age / CountSeconds);
            Count(1f - (1f - t) * (1f - t));
            if (GameFlow.Instance.LastCoins > 0 && t < 1f && _age >= _nextTick)
            {
                _nextTick = _age + 0.12f;
                GameAudio.Play("ui_click", 0.4f, 1.3f + 0.4f * t, ui: true);
            }
            if (t < 1f) return;
            _counted = true;
            if (LocalPlayer.Data.Level <= GameFlow.Instance.LastLevelBefore) return;
            _level.text = L.T("results.level_up", LocalPlayer.Data.Level) + "  ·  " + _level.text.Substring(_level.text.IndexOf('·') + 1).Trim();
            _level.color = UiKit.Hazard;
            _level.fontStyle = FontStyle.Bold;
            GameAudio.Play("victory", 0.5f, 1.2f);
            Haptics.Pulse(0.5f);
            if (_levelCard == null) return;
            _levelCard.gameObject.SetActive(true);
            _levelCard.localScale = Vector3.one * 0.4f;
            _cardAge = 0f;
        }
    }
}
