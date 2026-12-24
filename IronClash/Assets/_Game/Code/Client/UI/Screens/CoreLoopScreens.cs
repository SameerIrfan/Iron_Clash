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
        public static string Key(RobotDef r) => (r.Base ?? r).Name.Replace(" ", "").ToLowerInvariant(); // a Titan uses its robot's art
        /// <summary>The owner's 768 px selection picture of a robot in a corner colour ("red" or "blue").</summary>
        public static string Robot(RobotDef r, string colour) => $"Select_{Key(r)}_{colour}";
        /// <summary>The add-on weapon's inventory picture; shields have none yet (requested in README.md, Appendix E).</summary>
        public static string AddOn(AddOnDef a) => "AddOn_" + (a.Kind == AddOnKind.Weapon ? a.Weapon.Name : a.Shield.Name).Replace(" ", "").ToLowerInvariant();
        /// <summary>A brawl's name (its text key).</summary>
        public static string ModeKey(IronClash.Core.Economy.MatchMode m) => m switch
        {
            IronClash.Core.Economy.MatchMode.Rumble => "mode.rumble",
            IronClash.Core.Economy.MatchMode.Hill => "mode.hill",
            IronClash.Core.Economy.MatchMode.PushOut => "mode.push",
            IronClash.Core.Economy.MatchMode.TeamBrawl => "mode.team",
            _ => "mode.melt",
        };
        /// <summary>A brawl's picture. Team Brawl has none of its own yet (Docs/ArtNeeded.md): until Mode_team is there, the rumble's.</summary>
        public static string ModePicture(IronClash.Core.Economy.MatchMode m) => m switch
        {
            IronClash.Core.Economy.MatchMode.Rumble => "Mode_rumble",
            IronClash.Core.Economy.MatchMode.Hill => "Mode_hill",
            IronClash.Core.Economy.MatchMode.PushOut => "Mode_push",
            IronClash.Core.Economy.MatchMode.TeamBrawl => UiKit.LoadSprite("Mode_team") != null ? "Mode_team" : "Mode_rumble",
            _ => "Mode_melt",
        };
        /// <summary>A named rival's portrait.</summary>
        public static string Rival(string id) => "Rival_" + id;
        /// <summary>A daily challenge rule's icon (Bare Metal: Challenge_bare-metal).</summary>
        public static string Challenge(IronClash.Core.Matchmaking.ChallengeRule rule) => "Challenge_" + Kebab(rule.ToString());
        /// <summary>A weapon trait's icon (Wall Slam: Trait_wall-slam).</summary>
        public static string Trait(string trait) => "Trait_" + Kebab(trait);
        public static string Achievement(string id) => "Achievement_" + id;
        /// <summary>The trophy for bringing down a robot's Titan (Trophy_IronCrusher), or the plain cup where there is none.</summary>
        public static string Trophy(RobotDef r)
        {
            string name = "Trophy_" + (r.Base ?? r).Name.Replace(" ", "");
            return UiKit.LoadSprite(name) != null ? name : "Icon_trophy";
        }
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
        /// <summary>
        /// The welcome-back pop-up: how long the player was away, the crew's gift with each reward's icon, and the robots
        /// the crew repaired meanwhile.
        /// </summary>
        void ShowWelcome(LocalPlayer.WelcomeGift gift)
        {
            var panel = Router.Modal(new Vector2(1040f, 600f));
            var title = UiKit.Label("Title", panel, null, 48, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(940f, 70f));
            title.text = string.IsNullOrEmpty(LocalPlayer.Data.Name) ? L.T("welcome.title_plain") : L.T("welcome.title", LocalPlayer.Data.Name);
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 30;
            title.resizeTextMaxSize = title.fontSize;
            UiKit.Label("Away", panel, null, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(940f, 44f)).text = L.T("welcome.away", gift.DaysAway);
            // The gift, side by side
            int n = gift.Rewards.Count;
            const float cell = 230f;
            for (int i = 0; i < n; i++)
            {
                var r = gift.Rewards[i];
                var card = UiKit.Img("Gift" + i, panel, "Slice_tab", new Vector2(0.5f, 1f), new Vector2((i - (n - 1) / 2f) * (cell + 16f), -200f), new Vector2(cell, 190f)).rectTransform;
                UiKit.Img("Icon", card, Hub.CurrencyIcon(r.Currency), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(80f, 80f));
                var amount = UiKit.Label("Amount", card, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(cell - 20f, 40f));
                amount.text = "+" + r.Amount.ToString("N0");
                amount.fontStyle = FontStyle.Bold;
                var what = UiKit.Label("What", card, null, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cell - 24f, 30f));
                what.text = Hub.CurrencyName(r.Currency, r.Amount);
                what.color = UiKit.Muted;
                what.resizeTextForBestFit = true;
                what.resizeTextMinSize = 14;
                what.resizeTextMaxSize = what.fontSize;
            }
            var repaired = UiKit.Label("Repaired", panel, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -404f), new Vector2(940f, 44f));
            repaired.text = gift.Repaired == 0 ? L.T("welcome.ready") : gift.Repaired == 1 ? L.T("welcome.repaired_one") : L.T("welcome.repaired", gift.Repaired);
            repaired.color = UiKit.Muted;
            UiKit.MakeButton("WelcomeOk", panel, "welcome.go", Router.CloseModal, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(420f, 100f), "Icon_play", primary: true);
            GameAudio.Play("crowd_cheer", 0.4f);
        }

        public override string Background => "Bg_title";
        public override Vector2? Showcase => new Vector2(0.5f, 0.42f);

        /// <summary>Robots, badges and rewards may have changed on the screen above.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            // Back after days away: the crew's gift (paid and the robots repaired before the screen shows them)
            var welcome = LocalPlayer.Data.TutorialDone ? LocalPlayer.Welcome() : null;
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
            var profile = Nav(9, "nav.profile", "Icon_leaderboards", () => Router.Push(new ProfileScreen()));
            if (LocalPlayer.CollectionWaiting > 0) Badge(profile, "!"); // a Collection prize to claim
            // The inbox, under the left column: letters from the crew chief and the rivals
            LocalPlayer.CheckMail();
            var inbox = (RectTransform)UiKit.MakeButton("Nav10", Root, "nav.inbox", () => Router.Push(new InboxScreen()), new Vector2(0f, 1f), new Vector2(40f, -150f - 5 * 104f),
                new Vector2(380f, 92f), "Icon_mail").transform;
            int mail = LocalPlayer.InboxWaiting;
            if (mail > 0) Badge(inbox, mail.ToString());
            // The weekend event, under the right column (README 7k): "!" while one runs with goals still to reach
            var live = IronClash.Core.Matchmaking.Weekend.Now(LocalPlayer.Now);
            var weekendButton = UiKit.MakeButton("Nav11", Root, "nav.weekend", () => Router.Push(new WeekendScreen()), new Vector2(1f, 1f), new Vector2(-40f, -150f - 5 * 104f),
                new Vector2(380f, 92f), "Icon_flag");
            UiKit.Thumb(weekendButton, "Mode_weekend");
            var weekend = (RectTransform)weekendButton.transform;
            if (live != null && LocalPlayer.WeekendNow.Paid < live.Goals.Length) Badge(weekend, "!");

            // Badges: a reward waiting, a robot being repaired
            var login = LocalPlayer.Data.Login;
            if (IronClash.Core.Economy.DailyRewards.CanClaim(login, LocalPlayer.Now) || IronClash.Core.Economy.DailyRewards.CanSpin(login, LocalPlayer.Now))
                Badge(daily, "!");
            if (LocalPlayer.Data.Repairs.Count > 0) Badge(workshop, LocalPlayer.Data.Repairs.Count.ToString());

            // The robot under the spotlight
            var me = LocalPlayer.SelectedRobot;
            var info = UiKit.Label("Robot", Root, null, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 194f), new Vector2(900f, 56f));
            info.text = me.Def.Name;
            info.fontStyle = FontStyle.Bold;
            if (LocalPlayer.InRepair(me))
            {
                var rep = UiKit.Label("Repair", Root, "home.in_repair", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 248f), new Vector2(900f, 36f));
                rep.color = UiKit.Hazard;
            }
            var sub = UiKit.Label("RobotSub", Root, "home.robot_line", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(440f, 74f),
                Art.TierName(me.Def.Tier), me.Level + 1, Mathf.RoundToInt(me.Condition * 100f), MasteryUi.Line(me.DefId)); // players count levels from 1
            sub.color = UiKit.Muted;
            // Two short lines under the name, narrow enough to stay clear of the guide card at the bottom left
            sub.resizeTextForBestFit = true;
            sub.resizeTextMinSize = 18;
            sub.resizeTextMaxSize = sub.fontSize;
            sub.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.MakeButton("ChangeRobot", Root, "home.change_robot", () => Router.Push(new GarageScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(320f, 72f));

            UiKit.Thumb(UiKit.MakeButton("Play", Root, "nav.play", () => Router.Push(new ModeSelectScreen()), BottomRight, new Vector2(-40f, 40f), new Vector2(520f, 170f), "Icon_play", primary: true), "Mode_quick");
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
            if (LocalPlayer.Data.TutorialDone)
            {
                // The Gauntlet: a run waiting for its next round, or this week's top prize still to win
                var g = LocalPlayer.Gauntlet;
                bool running = Gauntlet.Running(g) && LocalPlayer.GauntletRobot != null;
                bool prize = !Gauntlet.MilestonePaid(g, Gauntlet.MilestoneCount - 1);
                if (running || prize)
                {
                    var top = Gauntlet.MilestoneReward(Gauntlet.MilestoneCount - 1);
                    var hint = UiKit.Label("Gauntlet", Root, null, 24, TextAnchor.MiddleCenter, BottomRight, new Vector2(-40f, 292f), new Vector2(520f, 36f));
                    hint.text = running ? L.T("home.gauntlet_running", g.Round, Gauntlet.Rounds) : L.T("home.gauntlet_prize", top.Amount, Hub.CurrencyName(top.Currency));
                    hint.color = running ? UiKit.Hazard : UiKit.TextColour;
                    if (running) hint.fontStyle = FontStyle.Bold;
                }
            }
            GuideCard.Add(this, 700f);
            if (welcome != null) ShowWelcome(welcome);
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
        public override string Background => "Bg_modes";
        public override string TitleKey => _brawls ? "mode.brawls" : "mode.title";

        /// <summary>The Brawls page: the five crowd modes, a card each.</summary>
        readonly bool _brawls;

        public ModeSelectScreen(bool brawls = false) { _brawls = brawls; }

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            var t = UiKit.Label("Title", Root, _brawls ? "mode.brawls" : "mode.title", 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1200f, 70f));
            t.fontStyle = FontStyle.Bold;
            if (_brawls) { BuildBrawls(); return; }
            // Five cards across: Quick Match, the daily challenge, Brawls (the five crowd modes), Boss Brawl, the Gauntlet.
            // Ranked (after launch) is a line under the title; Practice is a button in the bottom-left corner
            var quick = Card(-2f * Step, "Mode_quick", "mode.quick_match", "mode.quick_match.desc", "mode.quick_match.go", () => { if (GameFlow.Instance.ReadyForCompetitive()) Router.Push(new SearchingScreen()); }, true,
                Mathf.RoundToInt(MatchRewards.BotShare * 100f));
            if (Milestones.FirstWinOpen(LocalPlayer.Data.FirstWinDay, LocalPlayer.Now))
            {
                var bonus = UiKit.Label("FirstWin", quick, "mode.first_win", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 172f), new Vector2(W - 20f, 60f));
                bonus.color = UiKit.Hazard;
                bonus.fontStyle = FontStyle.Bold;
            }
            ChallengeCard(-1f * Step);
            BrawlsCard(0f);
            BossCard(1f * Step);
            GauntletCard(2f * Step);
            UiKit.Thumb(UiKit.MakeButton("Practice", Root, "mode.practice", () => Router.Push(new PracticeSetupScreen()), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(420f, 100f), "Icon_play"), "Mode_practice");
            var ranked = UiKit.Label("Ranked", Root, "mode.ranked_line", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(1200f, 36f));
            ranked.color = UiKit.Muted;
            Art.IconBefore(ranked, "Icon_lock", 30f);
            CircuitBar();
            UiKit.MakeButton("Calendar", Root, "mode.calendar", () => Router.Push(new CalendarScreen()), TopRight, new Vector2(-40f, -116f), new Vector2(330f, 84f), "Icon_calendar");
            // Skill trials (README 7j), across from the calendar, with how many golds are won
            var trials = UiKit.MakeButton("Trials", Root, "mode.trials", () => Router.Push(new TrialsScreen()), TopLeft, new Vector2(40f, -116f), new Vector2(330f, 84f), "Icon_medal_gold");
            UiKit.Thumb(trials, "Mode_trials");
            trials.GetComponentInChildren<Text>().text = L.T("mode.trials_golds", IronClash.Core.Progression.Trials.Golds(LocalPlayer.Data.Trials), IronClash.Core.Progression.Trials.All.Length);
            if (JoinScreen.Available)
                UiKit.MakeButton("Local", Root, "mode.local", () => Router.Push(new JoinScreen()), new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(420f, 100f));
        }

        /// <summary>The Brawls page: Scrap Rumble, King of the Hill, Team Brawl, Push Out and Meltdown, with what each pays.</summary>
        void BuildBrawls()
        {
            var sub = UiKit.Label("Sub", Root, "mode.brawls.sub", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(1400f, 36f));
            sub.color = UiKit.Muted;
            var flow = GameFlow.Instance;
            BrawlCard(-2f, MatchMode.Rumble, flow.RumbleSetup, L.T("mode.rumble.pays", IronClash.Core.Combat.Rumble.FirstCoins, IronClash.Core.Combat.Rumble.KnockoutCoins),
                GameFlow.RumbleSize, Mathf.RoundToInt(new IronClash.Core.Combat.RumbleRules().EntryInterval));
            BrawlCard(-1f, MatchMode.Hill, flow.HillSetup, L.T("mode.hill.pays", IronClash.Core.Combat.Hill.FirstCoins, IronClash.Core.Combat.Hill.KnockoutCoins),
                IronClash.Core.Combat.Hill.Robots, Mathf.RoundToInt(new IronClash.Core.Combat.HillRules().Target));
            BrawlCard(0f, MatchMode.TeamBrawl, flow.TeamSetup, L.T("mode.team.pays", IronClash.Core.Combat.TeamBrawl.WinCoins, IronClash.Core.Combat.TeamBrawl.KnockoutCoins, IronClash.Core.Combat.TeamBrawl.RescueCoins),
                IronClash.Core.Combat.TeamBrawl.Side);
            BrawlCard(1f, MatchMode.PushOut, flow.PushSetup, L.T("mode.push.pays", IronClash.Core.Combat.PushOut.FirstCoins, IronClash.Core.Combat.PushOut.RingOutCoins),
                IronClash.Core.Combat.PushOut.Robots, new IronClash.Core.Combat.PushRules().Target);
            BrawlCard(2f, MatchMode.Meltdown, flow.MeltdownSetup, L.T("mode.melt.pays", IronClash.Core.Combat.Meltdown.FirstCoins, IronClash.Core.Combat.Meltdown.KnockoutCoins),
                IronClash.Core.Combat.Meltdown.Robots);
        }

        /// <summary>One brawl on the Brawls page, <paramref name="at"/> cards from the middle: its picture, rules, what it pays and the way in.</summary>
        void BrawlCard(float at, MatchMode mode, System.Func<MatchSetup> setup, string pays, params object[] descArgs)
        {
            string key = Art.ModeKey(mode);
            var card = Card(at * Step, Art.ModePicture(mode), key, key + ".desc", key + ".go",
                () => { if (GameFlow.Instance.ReadyForCompetitive()) GameFlow.Instance.Versus(setup(), mode); }, true, descArgs);
            var line = Hub.Small(card, pays, 22, new Vector2(0.5f, 0f), new Vector2(0f, 186f), new Vector2(W - 30f, 60f), UiKit.Hazard);
            line.fontStyle = FontStyle.Bold;
            Fit(line, 16);
            SpotlightTag(card, mode);
        }

        /// <summary>Brawls: the five crowd modes behind one card, and the most a win pays in any of them.</summary>
        void BrawlsCard(float x)
        {
            // Its picture is today's spotlight brawl's
            var spotlight = EventCalendar.SpotlightToday(LocalPlayer.Now);
            var card = Card(x, Art.ModePicture(spotlight), "mode.brawls", "mode.brawls.desc", "mode.brawls.go", () => Router.Push(new ModeSelectScreen(brawls: true)), true);
            long top = System.Math.Max(System.Math.Max(IronClash.Core.Combat.Rumble.FirstCoins, IronClash.Core.Combat.Hill.FirstCoins),
                System.Math.Max(IronClash.Core.Combat.TeamBrawl.WinCoins, System.Math.Max(IronClash.Core.Combat.PushOut.FirstCoins, IronClash.Core.Combat.Meltdown.FirstCoins)));
            var pays = Hub.Small(card, L.T("mode.brawls.pays", top), 20, new Vector2(0.5f, 0f), new Vector2(0f, 176f), new Vector2(W - 30f, 48f), UiKit.Muted);
            Fit(pays, 15);
            var spot = Hub.Small(card, L.T("mode.spotlight_line", L.T(Art.ModeKey(spotlight)), EventCalendar.SpotlightPercent), 22,
                new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(W - 30f, 64f), UiKit.Hazard);
            spot.fontStyle = FontStyle.Bold;
            Fit(spot, 15);
        }

        /// <summary>The Brawls page: the brawl in today's spotlight says so on its card.</summary>
        void SpotlightTag(RectTransform card, MatchMode m)
        {
            if (!EventCalendar.IsSpotlight(m, LocalPlayer.Now)) return;
            var t = Hub.Small(card, L.T("mode.spotlight_today", EventCalendar.SpotlightPercent), 22, new Vector2(0.5f, 0f), new Vector2(12f, 246f), new Vector2(W - 100f, 40f), UiKit.Hazard); // room for its icon on the left
            t.fontStyle = FontStyle.Bold;
            Art.IconBefore(t, "Icon_calendar", 36f);
            Fit(t, 15);
        }

        /// <summary>Boss Brawl: this week's Titan, whether it has fallen this week (and the fastest win), the week's prize and the trophies.</summary>
        void BossCard(float x)
        {
            var def = IronClash.Core.Combat.BossBrawl.WeeksTitan(LocalPlayer.Now);
            var card = Card(x, "Mode_boss", "mode.boss", "mode.boss.desc", "mode.boss.go",
                () => { if (GameFlow.Instance.ReadyForCompetitive()) GameFlow.Instance.Versus(GameFlow.Instance.BossSetup(), MatchMode.BossBrawl); }, true);
            var who = Hub.Small(card, L.T("mode.boss.week", L.T("boss.titan_name", def.Name)), 24, new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(W - 30f, 40f), UiKit.Hazard);
            who.fontStyle = FontStyle.Bold;
            int best = LocalPlayer.BossWeekBest;
            string line = LocalPlayer.BossBeatenThisWeek ? L.T("mode.boss.beaten", $"{best / 60}:{best % 60:00}", LocalPlayer.Data.Trophies.Count, GameData.Robots.Count)
                : L.T("mode.boss.prize", IronClash.Core.Combat.BossBrawl.WeeklyCoins, LocalPlayer.Data.Trophies.Count, GameData.Robots.Count);
            Fit(Hub.Small(card, line, 20, new Vector2(0.5f, 0f), new Vector2(0f, 176f), new Vector2(W - 30f, 48f), UiKit.Muted), 15);
        }

        /// <summary>The Circuit along the bottom, under the cards: its stars so far and the fight to play next.</summary>
        void CircuitBar()
        {
            var c = LocalPlayer.Data.Circuit;
            var next = Circuit.Next(c);
            var b = UiKit.MakeButton("Circuit", Root, null, () => Router.Push(new CircuitScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 110f), "Icon_trophy", primary: true);
            UiKit.Thumb(b, "Mode_circuit");
            var t = b.GetComponentInChildren<Text>();
            t.text = next != null ? L.T("mode.circuit_next", CircuitUi.Name(next)) : L.T("mode.circuit_done");
            OneLine(b);
            t.alignment = TextAnchor.MiddleLeft;
            var stars = CircuitUi.Starred((RectTransform)b.transform, "Stars", L.T("circuit.of", Circuit.TotalStars(c), Circuit.MaxStars), 30, new Vector2(1f, 0.5f), new Vector2(-30f, 0f),
                new Vector2(130f, 50f), UiKit.OnPrimary, true, TextAnchor.MiddleRight);
            stars.fontStyle = FontStyle.Bold;
            var star = stars.transform.GetChild(0).GetComponent<Image>();
            star.rectTransform.anchoredPosition = new Vector2(130f - stars.preferredWidth - 46f, 0f);
            star.color = UiKit.OnPrimary;
            Object.Destroy(star.GetComponent<Outline>());
            var rt = t.rectTransform; // the words keep clear of the stars on the right
            rt.sizeDelta = new Vector2(rt.sizeDelta.x - 200f, rt.sizeDelta.y);
            rt.anchoredPosition += new Vector2(-100f, 0f);
        }

        /// <summary>A card's width and the distance between card centres (five across, on both pages).</summary>
        const float W = 340f, Step = W + 18f;

        /// <summary>The height of the owner's mode picture across a card's top, and where the words start under it and the title.</summary>
        const float Banner = 120f, Below = Banner + 70f;

        RectTransform Card(float x, string picture, string titleKey, string descKey, string buttonKey, System.Action go, bool open, params object[] descArgs)
        {
            var card = UiKit.Panel("Card", Root, Centre, new Vector2(x, -60f), new Vector2(W, 640f)).rectTransform;
            var banner = UiKit.Cover("Picture", card, picture, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(W - 22f, Banner));
            if (banner != null && !open) banner.color = new Color(0.45f, 0.45f, 0.48f);
            var title = UiKit.Label("Title", card, titleKey, 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -(Banner + 12f)), new Vector2(W - 20f, 58f));
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true; // a long name shrinks rather than wraps
            title.resizeTextMaxSize = title.fontSize;
            title.resizeTextMinSize = 24;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.color = open ? UiKit.Hazard : UiKit.Muted;
            // Down to the lines along the card's foot (up to 286 px from its bottom)
            var desc = UiKit.Label("Desc", card, descKey, 22, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -Below), new Vector2(W - 30f, 640f - 290f - Below), descArgs);
            desc.resizeTextForBestFit = true; // a long description sets smaller rather than spill
            desc.resizeTextMaxSize = desc.fontSize;
            desc.resizeTextMinSize = 17;
            desc.verticalOverflow = VerticalWrapMode.Truncate;
            desc.color = open ? UiKit.TextColour : UiKit.Muted;
            if (buttonKey == null) return card;
            var b = UiKit.MakeButton("Go", card, buttonKey, go, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(W - 24f, 110f), open ? "Icon_play" : "Icon_lock", primary: open);
            OneLine(b);
            if (!open) UiKit.SetEnabled(b, false);
            return card;
        }

        /// <summary>A narrow card's line sets smaller, down to <paramref name="min"/>, rather than spill out of its box.</summary>
        static Text Fit(Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = min;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>A narrow card's button keeps its label on one line, a little smaller when it is long ("Find a match").</summary>
        static void OneLine(Component button)
        {
            var t = button.GetComponentInChildren<Text>();
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = Mathf.Min(t.fontSize, Mathf.RoundToInt(32 * GameSettings.TextScale)); // the same size on every card's button
            t.resizeTextMinSize = 15; // seven cards across: "Find a match" fits beside the icon
            t.verticalOverflow = VerticalWrapMode.Truncate; // best fit is skipped while text may overflow
            var rt = t.rectTransform;
            // Room for one line only, so it shrinks instead of wrapping, and clear of the plate's bevelled right end
            rt.sizeDelta = new Vector2(rt.sizeDelta.x - 24f, t.fontSize * 1.25f);
            rt.anchoredPosition += new Vector2(-6f, 0f);
        }

        /// <summary>The Gauntlet: the run under way (or that one can start), this week's best, and the week's top prize.</summary>
        void GauntletCard(float x)
        {
            var g = LocalPlayer.Gauntlet;
            bool running = Gauntlet.Running(g) && LocalPlayer.GauntletRobot != null;
            var card = Card(x, "Mode_gauntlet", "mode.gauntlet", "mode.gauntlet.desc", null, null, true, Gauntlet.Rounds);
            var state = Hub.Small(card, running ? L.T("mode.gauntlet.running", g.Round, Gauntlet.Rounds, LocalPlayer.GauntletRobot.Def.Name)
                : L.T("mode.gauntlet.best", g.BestRounds, Gauntlet.Rounds), 22, new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(W - 30f, 64f), UiKit.Hazard);
            state.fontStyle = FontStyle.Bold;
            var top = Gauntlet.MilestoneReward(Gauntlet.MilestoneCount - 1);
            Hub.Small(card, Gauntlet.MilestonePaid(g, Gauntlet.MilestoneCount - 1) ? L.T("mode.gauntlet.top_won") : L.T("mode.gauntlet.top", top.Amount, Hub.CurrencyName(top.Currency)),
                20, new Vector2(0.5f, 0f), new Vector2(0f, 176f), new Vector2(W - 30f, 40f), UiKit.Muted);
            OneLine(UiKit.MakeButton("Gauntlet", card, running ? "mode.gauntlet.continue" : "mode.gauntlet.go", () => Router.Push(new GauntletScreen()),
                new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(W - 24f, 110f), "Icon_play", primary: true));
        }

        /// <summary>Today's daily challenge: the rule, who and where, the reward (or that it is won) and when the next one comes.</summary>
        void ChallengeCard(float x)
        {
            var d = LocalPlayer.Data;
            var c = DailyChallenge.Today(LocalPlayer.Now);
            string rule = c.Rule.ToString().ToLowerInvariant();
            var card = Card(x, "Mode_challenge", "mode.challenge", null, null, null, true);
            var ruleName = Hub.Small(card, L.T("challenge.rule." + rule), 28, new Vector2(0.5f, 1f), new Vector2(0f, -Below), new Vector2(W - 40f, 44f), UiKit.TextColour);
            ruleName.fontStyle = FontStyle.Bold;
            Art.IconBefore(ruleName, Art.Challenge(c.Rule), 44f);
            Fit(Hub.Small(card, L.T("challenge.rule_desc." + rule), 21, new Vector2(0.5f, 1f), new Vector2(0f, -(Below + 46f)), new Vector2(W - 40f, 70f), UiKit.Muted, TextAnchor.UpperCenter), 15);
            Fit(Hub.Small(card, L.T("challenge.versus", c.Rival.Name, GameData.Robot(c.Robot).Name, c.Arena.Name), 21, new Vector2(0.5f, 1f), new Vector2(0f, -(Below + 116f)),
                new Vector2(W - 30f, 640f - 288f - Below - 116f), UiKit.TextColour, TextAnchor.UpperCenter), 14);
            bool open = DailyChallenge.RewardOpen(d.ChallengeWonDay, LocalPlayer.Now);
            var reward = Hub.Small(card, open ? L.T("challenge.reward", DailyChallenge.RewardCoins.ToString("N0"), DailyChallenge.RewardPowerCells) : L.T("challenge.won"),
                22, new Vector2(0.5f, 0f), new Vector2(0f, 222f), new Vector2(W - 30f, 64f), UiKit.Hazard);
            reward.fontStyle = FontStyle.Bold;
            Fit(Hub.Small(card, L.T("challenge.next", Hub.Time((int)DailyChallenge.SecondsLeft(LocalPlayer.Now))), 20, new Vector2(0.5f, 0f), new Vector2(0f, 176f),
                new Vector2(W - 20f, 34f), UiKit.Muted), 15);
            OneLine(UiKit.MakeButton("Challenge", card, open ? "challenge.go" : "challenge.again", () => GameFlow.Instance.Versus(GameFlow.Instance.ChallengeSetup(), MatchMode.Practice),
                new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(W - 24f, 110f), "Icon_play", primary: open));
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
        static bool _spar = true;
        static int _bestOf = 1;

        public PracticeSetupScreen() { }
        /// <summary>Opens with the training dummy chosen (or not), for autoplay's tour.</summary>
        public PracticeSetupScreen(bool dummy) { _dummy = dummy; }

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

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
            var right = UiKit.Panel("Options", Root, TopRight, new Vector2(-40f, -200f), new Vector2(700f, 650f)).rectTransform;
            UiKit.Label("ArenaLabel", right, "practice.arena", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -40f), new Vector2(600f, 50f));
            // As many as fit across the panel (four: 148 px each)
            float arenaW = (700f - 80f - 10f * (Arenas.All.Count - 1)) / Arenas.All.Count;
            for (int i = 0; i < Arenas.All.Count; i++)
            {
                int idx = i;
                Choice(right, Arenas.All[i].Name, i == _arena, () => { _arena = idx; Build(); }, new Vector2(40f + i * (arenaW + 10f), -100f), new Vector2(arenaW, 90f), 24);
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
            if (_dummy)
            {
                // The dummy: stands still to hit, or strikes back to learn dodging and blocking (Appendix A, 6n)
                UiKit.Label("DummyLabel", right, "practice.dummy", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -400f), new Vector2(600f, 50f));
                Choice(right, L.T("practice.dummy_still"), !_spar, () => { _spar = false; Build(); }, new Vector2(40f, -460f), new Vector2(300f, 90f));
                Choice(right, L.T("practice.dummy_spar"), _spar, () => { _spar = true; Build(); }, new Vector2(355f, -460f), new Vector2(300f, 90f));
            }
            else
            {
                // Rounds: one fight or best of three
                UiKit.Label("RoundsLabel", right, "practice.rounds", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -400f), new Vector2(600f, 50f));
                Choice(right, L.T("practice.rounds_one"), _bestOf == 1, () => { _bestOf = 1; Build(); }, new Vector2(40f, -460f), new Vector2(300f, 90f));
                Choice(right, L.T("practice.rounds_three"), _bestOf == 3, () => { _bestOf = 3; Build(); }, new Vector2(355f, -460f), new Vector2(300f, 90f));
            }
            var me = LocalPlayer.SelectedRobot;
            var you = UiKit.Label("You", right, "practice.you", 26, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -568f), new Vector2(620f, 70f),
                me.Def.Name, LocalPlayer.FittedTo(me).Count);
            you.color = UiKit.Muted;

            UiKit.MakeButton("Fight", Root, "practice.fight", Fight, BottomRight, new Vector2(-40f, 40f), new Vector2(520f, 160f), "Icon_play", primary: true);
            // Skill trials (README 7j): timed drills with medals, under the opponents
            UiKit.MakeButton("Trials", Root, "practice.trials", () => Router.Push(new TrialsScreen()), new Vector2(0f, 0f), new Vector2(60f, 60f), new Vector2(520f, 120f), "Icon_medal_gold");
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size, int font = 26)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            UiKit.Clickable(img, pick);
            var l = UiKit.Label("Text", img.rectTransform, null, font, TextAnchor.MiddleCenter, Centre, Vector2.zero, size - new Vector2(16f, 8f));
            l.resizeTextForBestFit = true;
            l.resizeTextMinSize = 16;
            l.resizeTextMaxSize = font;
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
            setup.Sparring = _dummy && _spar;
            setup.BestOf = _dummy ? 1 : _bestOf;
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
            var circuit = _setup.Circuit;
            if (_setup.Boss)
            {
                // Boss Brawl: the Titan on the blue side, and who fights beside the player
                var banner = UiKit.Label("Boss", Root, "versus.boss", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
                var allies = _setup.Rumblers.GetRange(0, _setup.Rumblers.Count - 1).ConvertAll(e => e.Rival != null ? e.Rival.Name : GameData.Robot(e.Robot).Name);
                _right = Side(foe, "blue", L.T("versus.boss_crew", string.Join(L.T("versus.boss_and"), allies)), 1f);
                var name = _right.Find("Name").GetComponent<Text>();
                name.text = L.T("boss.titan_name", foe.Name);
                var who = _right.Find("Player").GetComponent<Text>();
                who.color = UiKit.TextColour;
                who.fontStyle = FontStyle.Bold;
            }
            else if (_setup.Team)
            {
                // Team Brawl: the other team on the right, and who fights beside the player under their name
                var banner = UiKit.Label("Team", Root, "versus.team", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
                var mates = _setup.Rumblers.GetRange(0, IronClash.Core.Combat.TeamBrawl.Side - 1).ConvertAll(e => e.Rival != null ? e.Rival.Name : GameData.Robot(e.Robot).Name);
                var with = _left.Find("Player").GetComponent<Text>();
                with.text = L.T("versus.team_with", LocalPlayer.DisplayName, string.Join(L.T("versus.boss_and"), mates));
                with.color = UiKit.TextColour;
                with.fontStyle = FontStyle.Bold;
                with.resizeTextForBestFit = true;
                with.resizeTextMaxSize = with.fontSize;
                with.resizeTextMinSize = 20;
                with.verticalOverflow = VerticalWrapMode.Truncate;
                _right = LineUp();
            }
            else if (_setup.Rumble && circuit != null) _right = LineUp(); // the Circuit's banner below says which fight
            else if (_setup.Rumble)
            {
                var banner = UiKit.Label("Rumble", Root, _setup.Hill ? "versus.hill" : _setup.Push ? "versus.push" : _setup.Melt ? "versus.melt" : "versus.rumble", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(1400f, 64f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
                _right = LineUp();
            }
            else _right = Side(foe, "blue", rival != null ? rival.Name : L.T(_setup.Training ? (_setup.Sparring ? "versus.sparring" : "versus.dummy") : _mode == MatchMode.Practice ? "versus.ai" : "versus.bot"), 1f, rival);
            if (_setup.GauntletRound > 0)
            {
                // Which round of the run, and the health carried into it
                var banner = UiKit.Label("Gauntlet", Root, null, 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
                banner.text = L.T(_setup.GauntletRound == Gauntlet.Rounds ? "versus.gauntlet_final" : "versus.gauntlet", _setup.GauntletRound, Gauntlet.Rounds,
                    Mathf.RoundToInt(LocalPlayer.Gauntlet.Health * 100f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
            }
            if (circuit != null) CircuitBanner(circuit);
            if (_setup.BestOf > 1 && !_setup.Rumble)
            {
                // Best of three across the top: a grudge match when a rival is back for a rematch
                var banner = UiKit.Label("Series", Root, _setup.Rematch ? "versus.grudge" : "versus.series", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
                banner.fontStyle = FontStyle.Bold;
                banner.color = UiKit.Hazard;
                UiKit.Outline(banner, 3f);
            }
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
            foreach (string name in new[] { "TestDrive", "Challenge", "Boss", "Team", "Rumble", "Gauntlet", "Circuit", "Series" })
                if (Root.Find(name) is Transform found) Backed(found.GetComponent<Text>());
        }

        /// <summary>The kit's dark plate behind a line across the top: the painted floodlights shine right behind the words.</summary>
        void Backed(Text line)
        {
            var words = line.rectTransform;
            float width = Mathf.Min(line.preferredWidth, words.sizeDelta.x) + 110f, icon = 0f;
            if (words.Find("Icon") != null) { icon = 84f; width += icon; }
            var plate = UiKit.Img(line.name + "Plate", Root, "Slice_panel", new Vector2(0.5f, 1f), words.anchoredPosition + new Vector2(-icon * 0.5f, 9f), new Vector2(width, words.sizeDelta.y + 18f));
            plate.raycastTarget = false;
            plate.transform.SetSiblingIndex(words.GetSiblingIndex());
        }

        /// <summary>A Circuit fight: league and name across the top, its rule under that, and the three goals along the bottom.</summary>
        void CircuitBanner(CircuitEvent e)
        {
            var banner = UiKit.Label("Circuit", Root, null, 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 64f));
            banner.text = L.T("versus.circuit", CircuitUi.League(e.League).ToUpperInvariant(), CircuitUi.Name(e).ToUpperInvariant());
            banner.fontStyle = FontStyle.Bold;
            banner.color = UiKit.Hazard;
            UiKit.Outline(banner, 3f);
            if (e.Rule != null)
            {
                var rule = UiKit.Label("Rule", Root, null, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1300f, 44f));
                rule.text = L.T("challenge.rule." + e.Rule.Value.ToString().ToLowerInvariant()) + ":  " + L.T("challenge.rule_desc." + e.Rule.Value.ToString().ToLowerInvariant());
                UiKit.Outline(rule, 2f);
                Art.IconBefore(rule, Art.Challenge(e.Rule.Value), 44f);
            }
            int got = Circuit.StarsOf(LocalPlayer.Data.Circuit, e.Id);
            for (int i = 0; i < e.Goals.Length; i++)
            {
                bool lit = (got & (1 << i)) != 0;
                var g = CircuitUi.Starred(Root, "Goal" + i, CircuitUi.Goal(e, e.Goals[i]), 24, new Vector2(0.5f, 0f), new Vector2(16f, 404f - i * 44f), new Vector2(420f, 38f),
                    lit ? UiKit.Hazard : UiKit.TextColour, lit, TextAnchor.MiddleCenter);
                UiKit.Outline(g, 2f);
                g.transform.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(210f - Mathf.Min(g.preferredWidth, 420f) * 0.5f - 40f, 0f);
            }
        }

        /// <summary>A rumble's other robots, in the order they come in: face, name, robot and when they drop in. In a Team Brawl, the other team.</summary>
        RectTransform LineUp()
        {
            var root = UiKit.Rect("LineUp", Root, Centre, new Vector2(520f, 40f), new Vector2(760f, 860f));
            float interval = new IronClash.Core.Combat.RumbleRules().EntryInterval;
            int first = _setup.Team ? IronClash.Core.Combat.TeamBrawl.Side - 1 : 0, n = _setup.Rumblers.Count - first;
            float row = Mathf.Min(150f, 820f / n);
            float top = -10f - Mathf.Max(0f, 820f - n * row) * 0.5f; // a short line-up sits in the middle, clear of the banner
            for (int i = 0; i < n; i++)
            {
                var e = _setup.Rumblers[first + i];
                var def = GameData.Robot(e.Robot);
                var line = UiKit.Panel("Entrant" + i, root, new Vector2(0.5f, 1f), new Vector2(0f, top - i * row), new Vector2(740f, row - 12f)).rectTransform;
                var stripe = UiKit.Img("Corner", line, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, row - 12f));
                stripe.color = _setup.Team ? PracticeSession.TeamCorner(first + i + 1) : PracticeSession.BrawlCorner(i + 1); // (CornerOf still goes by the last fight)
                float face = row - 26f;
                if (e.Rival != null) Art.Portrait(line, e.Rival.Id, new Vector2(0f, 0.5f), new Vector2(20f, 0f), face);
                var pic = UiKit.Img("Robot", line, Art.Robot(def, "blue"), new Vector2(1f, 0.5f), new Vector2(-24f - face * 1.3f, 0f), new Vector2(face * 1.3f, face)); // turned round about its right edge, so it lands inside the panel
                pic.preserveAspect = true;
                pic.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                var who = UiKit.Label("Name", line, null, 34, TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(40f + face, 4f), new Vector2(420f, 44f));
                who.text = e.Rival != null ? e.Rival.Name : def.Name;
                who.fontStyle = FontStyle.Bold;
                who.rectTransform.pivot = new Vector2(0f, 0f);
                var what = UiKit.Label("Robot", line, null, 22, TextAnchor.UpperLeft, new Vector2(0f, 0.5f), new Vector2(40f + face, -2f), new Vector2(420f, 34f));
                what.rectTransform.pivot = new Vector2(0f, 1f);
                bool starts = i == 0 || _setup.Hill || _setup.Push || _setup.Melt; // on the hill, the Plate and in the Foundry everyone starts together
                if (_setup.Team) { what.text = def.Name; what.color = UiKit.Muted; continue; }
                what.text = def.Name + "  ·  " + (starts ? L.T("versus.rumble_starts") : L.T("versus.rumble_drops", $"{(int)(i * interval) / 60}:{(int)(i * interval) % 60:00}"));
                what.color = starts ? UiKit.Hazard : UiKit.Muted;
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
            // The robot's mastery badge just before its name (none for a Rookie or a test drive)
            int badgeRank = side < 0f ? (_setup.TestDrive ? 0 : LocalPlayer.MasteryOf(r.Id)?.Rank ?? 0) : _setup.OpponentPaintJob?.MasteryRank ?? 0;
            MasteryUi.Badge(root, badgeRank, new Vector2(0.5f, 0f), new Vector2(-Mathf.Min(name.preferredWidth, 700f) / 2f - 40f, 110f), 66f);
            var who = UiKit.Label("Player", root, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(740f, 46f));
            who.text = player;
            who.color = UiKit.Muted;
            if (side < 0f && !_setup.TestDrive)
            {
                // The player's robot: its mastery rank under the name
                var rank = UiKit.Label("Mastery", root, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(740f, 40f));
                rank.text = MasteryUi.Line(r.Id);
                rank.color = UiKit.Hazard;
                UiKit.Outline(rank, 2f);
            }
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
            if (flow.Session.PlayerOut && flow.Session.Online == null)
            {
                // Knocked out of a rumble: the place is already settled; leaving only skips the rest of the watching (with a crew it is a loss)
                var rules = flow.Session.State.Rumble;
                Router.Confirm(L.T(rules.Boss != null || rules.Team != null ? "rumble.leave_crew" : "rumble.leave_confirm"), "pause.leave", () => { flow.Resume(); flow.Session.LeaveWhileOut(); });
                return;
            }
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
        public override bool OnBack() { Ads.AfterMatch(GameFlow.Instance.ToHome); return false; }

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
                WinReason.Destroyed when s.Rumble == null && s.Loser >= 0 && s.Robots[s.Loser].Fell => L.T("results.by_pit"), // the Cage's pit
                WinReason.Destroyed => L.T("results.by_knockout"),
                WinReason.Timeout => L.T("results.on_points"),
                WinReason.Forfeit => L.T("results.by_forfeit"),
                _ => ""
            };
            bool rumble = s.Rumble != null, hill = s.Rumble?.Hill != null, push = s.Rumble?.Push != null; // hill and push fights are placed like a rumble
            bool leftOut = rumble && flow.Session.LeftWhileOut; // left while knocked out: only that they lost
            bool boss = s.Rumble?.Boss != null, team = s.Rumble?.Team != null;
            if (team)
            {
                // Team Brawl: the team's result, not a place
                won &= s.Reason != WinReason.Forfeit;
                int ours = IronClash.Core.Combat.TeamBrawl.Running(s, 0), theirs = IronClash.Core.Combat.TeamBrawl.Running(s, 1);
                how = leftOut ? L.T("results.knocked_out")
                    : s.Reason == WinReason.Draw ? L.T("results.team_draw")
                    : s.Reason == WinReason.Timeout ? L.T("results.team_time", ours, theirs)
                    : won ? L.T(ours == 1 ? "results.team_won_one" : "results.team_won", ours) : L.T("results.team_lost", theirs);
            }
            else if (boss)
            {
                // Boss Brawl: the crew's result, not a place
                won &= s.Reason != WinReason.Forfeit;
                string titan = IronClash.Core.Combat.BossBrawl.Titan(s).Def.Name;
                int secs = (int)s.FightTime; // the crew's fight, whether or not the player saw it all
                how = leftOut ? L.T("results.knocked_out")
                    : won ? L.T("results.boss_won", titan, $"{secs / 60}:{secs % 60:00}")
                    : L.T(s.Reason == WinReason.Timeout ? "results.boss_lasted" : "results.boss_lost", titan, Mathf.RoundToInt(IronClash.Core.Combat.BossBrawl.TitanDown(s) * 100f));
            }
            else if (rumble) how = leftOut ? L.T("results.knocked_out") : L.T("results.rumble_place", L.T("rumble.place." + Mathf.Clamp(me.Place, 1, 8)), s.Robots.Length);
            var series = flow.Session.Online == null ? flow.MatchSeries : null;
            if (series != null && !rumble)
            {
                // Best of three: the series decides, the last round only how
                int sw = Series.Winner(series);
                won = sw == 0;
                how = L.T(sw == 0 ? "results.series_won" : sw < 0 ? "results.series_drawn" : "results.series_lost", series.Wins[0], series.Wins[1]) + (how == "" ? "" : "  ·  " + how);
            }
            var h = UiKit.Label("How", p, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(640f, 46f));
            h.resizeTextForBestFit = true; // a long line shrinks to stay between Replay KO and Fight stats
            h.resizeTextMinSize = 18;
            h.resizeTextMaxSize = 30;
            h.verticalOverflow = VerticalWrapMode.Truncate; // without it the line wraps instead of shrinking
            h.text = how;
            h.color = (boss || team ? won : rumble && me.Place <= 3) && !leftOut ? UiKit.Hazard : UiKit.Muted;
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
            if (series != null && !rumble)
            {
                float total = 0f;
                foreach (var r in series.Rounds) total += r.Seconds;
                rows[3] = (L.T("results.stat.duration_all"), $"{(int)total / 60}:{(int)total % 60:00}");
            }
            if (won && s.Reason == WinReason.Destroyed && s.FinalBlow != FinalBlowRating.None) rows.Add((L.T("results.stat.final_blow"), L.T("rating." + s.FinalBlow.ToString().ToLowerInvariant())));
            var paid = flow.LastPay;
            if (push)
            {
                // Nothing hurts in Push Out: ring-outs and falls instead of damage
                rows.RemoveRange(0, 3);
                rows.Insert(0, (L.T("results.stat.ring_outs"), L.T("results.hill_points", me.Knockouts, s.Rumble.Push.Target)));
                rows.Insert(1, (L.T("results.stat.falls"), me.Falls.ToString()));
                if (!leftOut) Standings(s);
            }
            else if (team)
            {
                // Knockouts and rescues, and both teams; the fight's length is the team's
                rows[3] = (L.T("results.stat.duration"), $"{(int)s.FightTime / 60}:{(int)s.FightTime % 60:00}");
                rows.Insert(0, (L.T("results.stat.knockouts"), me.Knockouts.ToString()));
                rows.Insert(1, (L.T("results.stat.rescues"), me.Rescues.ToString()));
                if (!leftOut) TeamsCard(s);
            }
            else if (boss)
            {
                // The player's share of the damage done to the Titan, and the crew's line-up; the fight's length is the crew's
                rows[3] = (L.T("results.stat.duration"), $"{(int)s.FightTime / 60}:{(int)s.FightTime % 60:00}");
                rows.Insert(0, (L.T("results.stat.boss_share"), $"{IronClash.Core.Combat.BossBrawl.Share(s, me) * 100f:0}%"));
                if (!leftOut) CrewCard(s);
            }
            else if (rumble)
            {
                rows.Insert(0, (L.T("results.stat.knockouts"), me.Knockouts.ToString()));
                if (s.Rumble.Melt != null) rows.Insert(1, (L.T("results.stat.melt"), Mathf.RoundToInt(me.Tally.Hazards).ToString("N0"))); // what the melt took
                if (hill) rows.Insert(0, (L.T("results.stat.hill"), L.T("results.hill_points", Mathf.FloorToInt(me.HillTime), Mathf.RoundToInt(s.Rumble.Hill.Target))));
                if (!leftOut) Standings(s);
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
            if (series != null && !rumble)
                rows.Insert(0, (L.T("results.stat.rounds"), string.Join("  ", series.Rounds.ConvertAll(r =>
                    L.T(r.Winner == 0 ? "results.round_won" : r.Winner < 0 ? "results.round_drawn" : "results.round_lost")))));
            int masteryRow = -1;
            if (paid != null && paid.MasteryRobot != null && paid.MasteryPoints > 0)
            {
                // The robot's mastery: what this fight added, and the rank it is at now
                int rank = Mastery.RankOf(paid.MasteryBefore + paid.MasteryPoints);
                masteryRow = rows.Count;
                rows.Add((L.T(paid.MasteryRanks.Count > 0 ? "results.stat.mastery_up" : "results.stat.mastery", GameData.Robot(paid.MasteryRobot).Name, rank, MasteryUi.Title(rank)),
                    "+" + paid.MasteryPoints));
            }
            float rowStep = rows.Count > 7 ? 46f : 52f; // a long points table still clears the buttons
            for (int i = 0; i < rows.Count; i++)
            {
                var k = UiKit.Label("K" + i, p, null, 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(80f, -110f - i * rowStep), new Vector2(420f, 46f));
                k.text = rows[i].Item1;
                k.color = i == masteryRow && paid.MasteryRanks.Count > 0 ? UiKit.Hazard : UiKit.Muted;
                if (i == masteryRow) { k.resizeTextForBestFit = true; k.resizeTextMaxSize = k.fontSize; k.resizeTextMinSize = 20; k.verticalOverflow = VerticalWrapMode.Truncate; }
                var v = UiKit.Label("V" + i, p, null, 30, TextAnchor.MiddleRight, TopLeft, new Vector2(500f, -110f - i * rowStep), new Vector2(200f, 46f));
                v.text = rows[i].Item2;
                v.fontStyle = FontStyle.Bold;
                if (i == masteryRow) v.color = UiKit.Hazard;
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
            if (pay != null && (pay.FirstWin + pay.Streak + pay.Bounty + pay.Challenge + pay.Gauntlet + pay.Circuit + pay.SeriesBonus + pay.BossWeekly + pay.Spotlight > 0 || pay.BossTrophy != null || pay.BossBest || pay.BossShort || pay.WeekendPoints > 0))
            {
                // What came on top of the match's coins
                var extra = new List<string>();
                if (pay.BossWeekly > 0) extra.Add(L.T("results.boss_weekly", pay.BossWeekly.ToString("N0")));
                if (pay.BossTrophy != null) extra.Add(L.T("results.boss_trophy", LocalPlayer.Data.Trophies.Count, GameData.Robots.Count));
                else if (pay.BossBest) extra.Add(L.T("results.boss_best"));
                if (pay.BossShort) extra.Add(L.T("results.boss_short", Mathf.RoundToInt(IronClash.Core.Combat.BossBrawl.FairShare * 100f)));
                if (pay.FirstWin > 0) extra.Add(L.T("results.first_win", pay.FirstWin.ToString("N0")));
                if (pay.Streak > 0) extra.Add(L.T("results.streak_bonus", pay.Streak.ToString("N0")));
                if (pay.Bounty > 0) extra.Add(L.T("results.bounty", pay.Bounty.ToString("N0")));
                if (pay.Spotlight > 0) extra.Add(L.T("results.spotlight", pay.Spotlight.ToString("N0")));
                if (pay.WeekendPoints > 0) extra.Add(L.T("results.weekend", L.T("weekend.short." + pay.WeekendEvent), pay.WeekendPoints.ToString("N0")));
                if (pay.SeriesBonus > 0) extra.Add(L.T("results.series_bonus", pay.SeriesBonus.ToString("N0")));
                if (pay.Challenge > 0) extra.Add(L.T("results.challenge", pay.Challenge.ToString("N0"), pay.ChallengeCells));
                if (pay.Gauntlet > 0) extra.Add(L.T("results.gauntlet_round", pay.GauntletRun.Round, pay.Gauntlet.ToString("N0")));
                if (pay.Circuit > 0) extra.Add(L.T(pay.CircuitRun.NewStars == 1 ? "results.circuit_star" : "results.circuit_stars", pay.CircuitRun.NewStars, pay.Circuit.ToString("N0")));
                var ex = UiKit.Label("Extras", p, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(1060f, -172f), new Vector2(200f, 86f));
                ex.text = string.Join("\n", extra);
                ex.color = UiKit.Hazard;
                // Three or four extras at once (a first win, a bounty, a best of three) are set smaller to stay in the box
                ex.resizeTextForBestFit = true;
                ex.resizeTextMaxSize = ex.fontSize;
                ex.resizeTextMinSize = 14;
                ex.verticalOverflow = VerticalWrapMode.Truncate;
                if (pay.BossTrophy != null)
                {
                    // The trophy itself, beside the Rewards heading (clear of the Fight stats button above)
                    var cup = UiKit.Img("Trophy", p, Art.Trophy(GameData.Robot(pay.BossTrophy)), TopLeft, new Vector2(960f, -100f), new Vector2(76f, 76f));
                    cup.preserveAspect = true;
                }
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
            bool circuit = flow.LastMode == MatchMode.Circuit && flow.LastSetup?.Circuit != null;
            if (circuit)
            {
                var note = UiKit.Label("Note", p, "results.note.circuit", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f));
                note.color = UiKit.Muted;
                if (!leftOut) CircuitCard(flow.LastSetup.Circuit, pay?.CircuitRun);
            }
            else if (boss)
            {
                var note = UiKit.Label("Note", p, "results.note.boss", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f),
                    IronClash.Core.Combat.BossBrawl.ShareCoins);
                note.color = UiKit.Muted;
            }
            else if (team)
            {
                var note = UiKit.Label("Note", p, "results.note.team", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f),
                    IronClash.Core.Combat.TeamBrawl.KnockoutCoins, IronClash.Core.Combat.TeamBrawl.RescueCoins);
                note.color = UiKit.Muted;
            }
            else if (rumble)
            {
                bool meltNote = s.Rumble.Melt != null;
                var note = UiKit.Label("Note", p, push ? "results.note.push" : hill ? "results.note.hill" : "results.note.rumble", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -350f), new Vector2(440f, 60f),
                    push ? IronClash.Core.Combat.PushOut.RingOutCoins : hill ? IronClash.Core.Combat.Hill.KnockoutCoins : meltNote ? IronClash.Core.Combat.Meltdown.KnockoutCoins : IronClash.Core.Combat.Rumble.KnockoutCoins);
                note.color = UiKit.Muted;
            }
            else if (flow.LastMode == MatchMode.Gauntlet && pay?.GauntletRun != null) GauntletLines(p, pay.GauntletRun);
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
                    UiKit.MakeButton("Repair", p, "results.repair_now", () => Ads.AfterMatch(() => { flow.ToHome(); flow.Router.Push(new WorkshopScreen()); }), TopLeft, new Vector2(800f, -394f), new Vector2(260f, 70f), "Icon_wrench");
            }

            // The fight's statistics: by weapon and by side (fights against the AI; online the server will keep them)
            if (flow.Session.Online == null)
                UiKit.MakeButton("Stats", p, "results.stats", () => BattleStatsPanel.Show(Router, me.Tally, L.T("stats.title_fight")),
                    new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(280f, 72f), "Icon_info");
            // A knockout can be watched again, from a few seconds before it (Appendix A, 6m)
            if (flow.Session.Online == null && flow.Session.LastRecording != null)
                UiKit.MakeButton("Replay", p, "results.replay", flow.WatchReplay, new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(280f, 72f), "Icon_play");
            bool gauntletNext = flow.LastMode == MatchMode.Gauntlet && pay?.GauntletRun != null && pay.GauntletRun.Outcome == GauntletOutcome.NextRound;
            var again = UiKit.MakeButton("PlayAgain", p, flow.LastMode != MatchMode.Gauntlet ? "results.play_again" : gauntletNext ? "results.next_round" : "results.gauntlet",
                flow.PlayAgain, new Vector2(0f, 0f), new Vector2(60f, 40f), new Vector2(460f, 120f), "Icon_play", primary: true);
            if (circuit)
            {
                // The Circuit: on to the next fight, or this one again for the stars still to win
                var next = flow.CircuitNext;
                var t = again.GetComponentInChildren<Text>();
                t.text = next == null ? L.T("results.circuit") : next == flow.LastSetup.Circuit ? L.T("results.play_again") : L.T("results.circuit_next", CircuitUi.Name(next).ToUpperInvariant());
                t.resizeTextForBestFit = true;
                t.resizeTextMaxSize = t.fontSize;
                t.resizeTextMinSize = 22;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x - 16f, t.fontSize * 1.3f);
            }
            if (flow.LastSetup?.TestDrive == true)
            {
                string tried = flow.LastSetup.PlayerRobot;
                UiKit.MakeButton("Shop", p, "results.to_shop", () => flow.ToShop(tried), new Vector2(0.5f, 0f), new Vector2(60f, 40f), new Vector2(330f, 120f), "Icon_shop");
            }
            else UiKit.MakeButton("Garage", p, "results.garage", () => Ads.AfterMatch(flow.ToGarage), new Vector2(0.5f, 0f), new Vector2(60f, 40f), new Vector2(330f, 120f), "Icon_robots");
            UiKit.MakeButton("Home", p, "results.home", () => Ads.AfterMatch(flow.ToHome), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(330f, 120f), "Icon_home");
            // The match's coins once more, for an ad
            float adWidth = pay?.BossTrophy != null ? 210f : 250f; // a trophy stands beside the heading
            if (pay != null && pay.Match > 0)
                AdButton.Make(p, AdPrize.Coins, () => L.T("results.ad_coins", AdRules.ExtraCoins(pay.Match)), () => Ads.Watch(AdPrize.Coins, () =>
                    {
                        long more = LocalPlayer.AdCoins(pay);
                        return more > 0 ? L.T("daily.got", more.ToString("N0"), Hub.CurrencyName(Currency.Coins, more)) : null;
                    }, () => { if (Router.Current == this && _counted) Count(1f); }),
                    TopLeft, new Vector2(1250f - adWidth, -102f), new Vector2(adWidth, 64f), () => pay.Ad > 0 ? L.T("results.ad_done") : null);
        }

        const float XpWidth = 420f;

        /// <summary>A Gauntlet fight: the round won and the run's score, or how far the run got; and the week's best.</summary>
        static void GauntletLines(RectTransform p, GauntletResult run)
        {
            var g = LocalPlayer.Data.Gauntlet;
            string head = run.Outcome switch
            {
                GauntletOutcome.NextRound => L.T("results.gauntlet.cleared", run.Round, run.Score.ToString("N0")),
                GauntletOutcome.Cleared => L.T("results.gauntlet.all_cleared", run.Score.ToString("N0")),
                _ => L.T("results.gauntlet.over", run.Cleared, run.Score.ToString("N0")),
            };
            var h = UiKit.Label("Gauntlet", p, null, 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(800f, -346f), new Vector2(440f, 40f));
            h.text = head;
            h.fontStyle = FontStyle.Bold;
            h.color = run.Outcome == GauntletOutcome.Over ? new Color(1f, 0.45f, 0.38f) : UiKit.Hazard;
            string line = run.Outcome == GauntletOutcome.NextRound ? L.T("results.gauntlet.next", run.Round + 1, Mathf.RoundToInt(run.HealthNext * 100f))
                : run.NewBest ? L.T("results.gauntlet.new_best") : L.T("results.gauntlet.week_best", g.BestRounds, g.BestScore.ToString("N0"));
            var n = UiKit.Label("GauntletNext", p, null, 22, TextAnchor.UpperLeft, TopLeft, new Vector2(800f, -390f), new Vector2(440f, 70f));
            n.text = line;
            n.color = run.NewBest ? UiKit.Hazard : UiKit.Muted;
            if (run.NewBest) n.fontStyle = FontStyle.Bold;
        }

        /// <summary>A Circuit fight's goals, right of the banner: each with its star (lit once won), new ones marked.</summary>
        void CircuitCard(CircuitEvent e, CircuitResult run)
        {
            var card = UiKit.Panel("Circuit", Root, new Vector2(0.5f, 0f), new Vector2(490f, 680f), new Vector2(440f, 64f + e.Goals.Length * 50f)).rectTransform;
            var title = UiKit.Label("Title", card, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(410f, 38f));
            title.text = CircuitUi.Name(e);
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            int got = Circuit.StarsOf(LocalPlayer.Data.Circuit, e.Id);
            for (int i = 0; i < e.Goals.Length; i++)
            {
                bool lit = (got & (1 << i)) != 0, fresh = run != null && (run.New & (1 << i)) != 0;
                var line = CircuitUi.Starred(card, "Goal" + i, CircuitUi.Goal(e, e.Goals[i]), 22, TopLeft, new Vector2(64f, -52f - i * 50f), new Vector2(fresh ? 268f : 350f, 40f),
                    lit ? UiKit.Hazard : UiKit.Muted, lit);
                line.resizeTextForBestFit = true; // one line each: a long goal shrinks
                line.resizeTextMaxSize = line.fontSize;
                line.resizeTextMinSize = 15;
                line.verticalOverflow = VerticalWrapMode.Truncate;
                if (!fresh) continue;
                line.fontStyle = FontStyle.Bold;
                var plate = UiKit.Img("New" + i, card, null, TopLeft, new Vector2(346f, -56f - i * 50f), new Vector2(76f, 32f));
                plate.color = CircuitUi.StarLit;
                var tag = UiKit.Label("Text", plate.rectTransform, "results.circuit_new", 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 32f));
                tag.fontStyle = FontStyle.Bold;
                tag.color = UiKit.OnPrimary;
            }
        }

        /// <summary>Boss Brawl: the crew, left of the banner: colour, who, robot and each one's share of the damage done to the
        /// Titan, the player's row lit; a wrecked one marked.</summary>
        void CrewCard(MatchState s)
        {
            var setup = GameFlow.Instance.LastSetup;
            var titan = IronClash.Core.Combat.BossBrawl.Titan(s);
            const float Row = 40f;
            int n = s.Robots.Length - 1;
            var card = UiKit.Panel("Crew", Root, new Vector2(0.5f, 0f), new Vector2(-490f, 680f), new Vector2(400f, 62f + n * Row)).rectTransform;
            var title = UiKit.Label("Title", card, "results.crew", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(380f, 38f));
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            for (int i = 0; i < n; i++)
            {
                var r = s.Robots[i];
                float y = -50f - i * Row;
                bool me = i == 0;
                var tone = me ? UiKit.Hazard : UiKit.TextColour;
                var dot = UiKit.Img("Corner" + i, card, null, TopLeft, new Vector2(18f, y - (Row - 16f) * 0.5f), new Vector2(16f, 16f));
                dot.color = PracticeSession.CornerOf(i);
                var who = UiKit.Label("Who" + i, card, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(44f, y), new Vector2(250f, Row));
                who.supportRichText = true;
                string name = me ? LocalPlayer.DisplayName : setup?.RivalOf(i)?.Name ?? r.Def.Name;
                who.text = name + "  <size=17><color=#9aa3ad>" + (r.Out ? L.T("results.crew_down") : r.Def.Name) + "</color></size>";
                who.color = tone;
                if (me) who.fontStyle = FontStyle.Bold;
                var share = UiKit.Label("Share" + i, card, null, 22, TextAnchor.MiddleRight, TopLeft, new Vector2(296f, y), new Vector2(88f, Row));
                share.text = $"{IronClash.Core.Combat.BossBrawl.Share(s, r) * 100f:0}%";
                share.color = tone;
                share.fontStyle = FontStyle.Bold;
            }
        }

        /// <summary>Team Brawl: both teams, left of the banner, ours above theirs: colour, who, robot (or that it is out),
        /// knockouts and rescues; the player's row lit.</summary>
        void TeamsCard(MatchState s)
        {
            var setup = GameFlow.Instance.LastSetup;
            const float Row = 32f, Gap = 10f;
            int n = s.Robots.Length;
            var card = UiKit.Panel("Teams", Root, new Vector2(0.5f, 0f), new Vector2(-490f, 680f), new Vector2(430f, 66f + n * Row + Gap)).rectTransform;
            Text Head(string key, float x, float w, TextAnchor at)
            {
                var t = UiKit.Label("Head", card, key, 19, at, TopLeft, new Vector2(x, -10f), new Vector2(w, 32f));
                t.fontStyle = FontStyle.Bold;
                t.color = UiKit.Hazard;
                t.resizeTextForBestFit = true;
                t.resizeTextMaxSize = t.fontSize;
                t.resizeTextMinSize = 13;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                return t;
            }
            Head("results.teams", 24f, 200f, TextAnchor.MiddleLeft).fontSize = 24;
            Head("results.teams_ko", 246f, 60f, TextAnchor.MiddleRight);
            Head("results.teams_rescues", 312f, 90f, TextAnchor.MiddleRight);
            for (int i = 0; i < n; i++)
            {
                var r = s.Robots[i];
                float y = -46f - i * Row - (r.Team == 1 ? Gap : 0f);
                bool me = i == 0;
                var tone = me ? UiKit.Hazard : UiKit.TextColour;
                var dot = UiKit.Img("Corner" + i, card, null, TopLeft, new Vector2(24f, y - (Row - 16f) * 0.5f), new Vector2(16f, 16f));
                dot.color = PracticeSession.CornerOf(i);
                var who = UiKit.Label("Who" + i, card, null, 21, TextAnchor.MiddleLeft, TopLeft, new Vector2(48f, y), new Vector2(216f, Row));
                who.supportRichText = true;
                string name = me ? LocalPlayer.DisplayName : setup?.RivalOf(i)?.Name ?? r.Def.Name;
                who.text = name + "  <size=16><color=#9aa3ad>" + (r.Out || r.Disabled ? L.T("results.crew_down") : r.Def.Name) + "</color></size>";
                who.color = tone;
                who.resizeTextForBestFit = true;
                who.resizeTextMaxSize = who.fontSize;
                who.resizeTextMinSize = 14;
                who.verticalOverflow = VerticalWrapMode.Truncate;
                if (me) who.fontStyle = FontStyle.Bold;
                Number("Ko" + i, r.Knockouts, 262f, 44f);
                Number("Rescues" + i, r.Rescues, 342f, 60f);
                void Number(string id, int v, float x, float w)
                {
                    var t = UiKit.Label(id, card, null, 21, TextAnchor.MiddleRight, TopLeft, new Vector2(x, y), new Vector2(w, Row));
                    t.text = v.ToString();
                    t.color = v > 0 ? tone : UiKit.Muted;
                    t.fontStyle = FontStyle.Bold;
                }
            }
        }

        /// <summary>A rumble's final places, left of the banner: place, colour, who, robot and knockouts; the player's row lit.</summary>
        void Standings(MatchState s)
        {
            var setup = GameFlow.Instance.LastSetup;
            var order = new List<RobotSim>(s.Robots);
            order.Sort((a, b) => a.Place.CompareTo(b.Place));
            // Just above the results panel and clear of the HUD's top frames (8 robots still fit under them)
            float Row = order.Count > 6 ? 29f : 34f;
            var card = UiKit.Panel("Standings", Root, new Vector2(0.5f, 0f), new Vector2(-490f, 680f), new Vector2(400f, 68f + order.Count * Row)).rectTransform;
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
                ko.text = s.Rumble?.Push != null ? L.T("results.standings_pts", r.Knockouts) // ring-outs decide Push Out's places
                    : s.Rumble?.Hill != null ? L.T("results.standings_pts", Mathf.FloorToInt(r.HillTime)) // the hill's points decide its places
                    : r.Knockouts > 0 ? L.T("results.standings_ko", r.Knockouts) : "";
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
