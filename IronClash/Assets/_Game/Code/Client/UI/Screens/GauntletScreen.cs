using IronClash.Client.Flow;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>Robot mastery in words and pictures, for the screens that show it.</summary>
    public static class MasteryUi
    {
        /// <summary>The title of a rank: Rookie, Driver, Pilot, Veteran, Ace, Champion, Master.</summary>
        public static string Title(int rank) => L.T("mastery.title." + (rank >= Mastery.MaxRank ? "master" : rank >= 9 ? "champion" : rank >= 7 ? "ace"
            : rank >= 5 ? "veteran" : rank >= 3 ? "pilot" : rank >= 1 ? "driver" : "rookie"));

        /// <summary>"Mastery 4 · Pilot".</summary>
        public static string Line(string robotId)
        {
            int rank = LocalPlayer.MasteryOf(robotId).Rank;
            return L.T("mastery.line", rank, Title(rank));
        }

        /// <summary>The badge of a rank's title (Resources/UI/Mastery_1 to 6), or null for a Rookie.</summary>
        public static Sprite BadgeSprite(int rank)
        {
            int tier = Mastery.Tier(rank);
            return tier == 0 ? null : Resources.Load<Sprite>("UI/Mastery_" + tier);
        }

        /// <summary>A mastery badge on a screen, or nothing for a Rookie.</summary>
        public static Image Badge(RectTransform parent, int rank, Vector2 anchor, Vector2 pos, float size)
        {
            var sprite = BadgeSprite(rank);
            if (sprite == null) return null;
            var img = UiKit.Img("MasteryBadge", parent, null, anchor, pos, new Vector2(size, size));
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>What a rank pays, in words ("150 Coins, 3 Power Cells").</summary>
        public static string Pay(int rank) =>
            string.Join(", ", System.Linq.Enumerable.Select(Mastery.RewardFor(rank), r => r.Amount.ToString("N0") + " " + Hub.CurrencyName(r.Currency)));

        /// <summary>A thin progress bar with its fill (0..1); returns the fill so it can be animated.</summary>
        public static RectTransform Bar(RectTransform parent, Vector2 anchor, Vector2 pos, float width, float height, float fill, Color colour)
        {
            var bar = UiKit.Img("Bar", parent, null, anchor, pos, new Vector2(width, height));
            bar.color = new Color(0f, 0f, 0f, 0.55f);
            var f = UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width * Mathf.Clamp01(fill), height));
            f.color = colour;
            return f.rectTransform;
        }
    }

    // ------------------------------------------------------------------------------------------ Gauntlet

    /// <summary>
    /// The Gauntlet's ladder: seven rounds, the rivals beaten so far, the health carried into the next fight, the pit stop,
    /// this week's best and milestones, and the button for the next round (or a new run).
    /// </summary>
    public sealed class GauntletScreen : UiScreen
    {
        public override string Background => "Bg_gauntlet";
        public override string TitleKey => "gauntlet.title";

        const float Rung = 236f, RungW = 222f, RungH = 262f;
        Text _week;
        float _refresh;

        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            var g = LocalPlayer.Gauntlet;
            bool running = Gauntlet.Running(g) && LocalPlayer.GauntletRobot != null;
            Hub.Title(Root, "gauntlet.title");
            var sub = UiKit.Label("Rules", Root, "gauntlet.rules", 26, TextAnchor.UpperLeft, TopLeft, new Vector2(60f, -205f), new Vector2(1700f, 80f),
                Gauntlet.Rounds, Mathf.RoundToInt(Gauntlet.HealBetween * 100f));
            sub.color = UiKit.Muted;

            // The ladder, left to right
            for (int i = 0; i < Gauntlet.Rounds; i++) RungCard(g, running, i);

            RunPanel(g, running);
            WeekPanel(g);

            // The big button: the next round, or a new run with the selected robot
            var me = LocalPlayer.SelectedRobot;
            if (running)
            {
                var go = UiKit.MakeButton("Fight", Root, "gauntlet.fight", () => GameFlow.Instance.NextGauntletRound(), BottomRight, new Vector2(-40f, 150f), new Vector2(560f, 170f), "Icon_play", primary: true);
                OneLine(go, L.T(g.Round == Gauntlet.Rounds ? "gauntlet.fight_final" : "gauntlet.fight", g.Round));
                UiKit.MakeButton("GiveUp", Root, "gauntlet.give_up", () => Router.Confirm(L.T("gauntlet.give_up_confirm"), "gauntlet.give_up", () => { LocalPlayer.AbandonGauntlet(); Build(); }),
                    BottomRight, new Vector2(-40f, 40f), new Vector2(560f, 90f), "Icon_close");
            }
            else
            {
                var start = UiKit.MakeButton("Start", Root, "gauntlet.start", StartRun, BottomRight, new Vector2(-40f, 150f), new Vector2(560f, 170f), "Icon_play", primary: true);
                OneLine(start, L.T("gauntlet.start", me.Def.Name));
                UiKit.MakeButton("Robot", Root, "home.change_robot", () => Router.Push(new GarageScreen()), BottomRight, new Vector2(-40f, 40f), new Vector2(560f, 90f), "Icon_robots");
            }
        }

        /// <summary>A big button's words on one line: a long robot name shrinks them rather than wrapping.</summary>
        static void OneLine(Component button, string text)
        {
            var label = button.GetComponentInChildren<Text>();
            label.text = text;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = Mathf.Min(label.fontSize, 54); // clear of the plate's bevel, even with a short name
            label.resizeTextMinSize = 28;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x - 40f, label.fontSize * 1.3f);
        }

        void StartRun()
        {
            if (!GameFlow.Instance.ReadyForCompetitive()) return;
            LocalPlayer.StartGauntlet();
            GameFlow.Instance.NextGauntletRound();
        }

        void RungCard(GauntletState g, bool running, int i)
        {
            int round = i + 1;
            bool cleared = running && round < g.Round;
            bool next = running && round == g.Round;
            bool final = round == Gauntlet.Rounds;
            var card = Hub.Card(Root, "Round" + round, Centre, new Vector2((i - (Gauntlet.Rounds - 1) * 0.5f) * Rung, 70f), new Vector2(RungW, RungH), next, null).rectTransform;
            if (!cleared && !next) card.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.55f);
            var title = Hub.Small(card, L.T(final ? "gauntlet.round_final" : "gauntlet.round", round), 26, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(RungW - 16f, 36f),
                next ? UiKit.Hazard : final ? new Color(1f, 0.45f, 0.38f) : UiKit.TextColour);
            title.fontStyle = FontStyle.Bold;
            var round_ = Gauntlet.Round(round);
            if (cleared && i < g.Met.Count)
            {
                // Who was beaten in this round
                Art.Portrait(card, g.Met[i], new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), 120f);
                var done = Hub.Small(card, L.T("gauntlet.beaten", Rivals.Get(g.Met[i])?.Name ?? ""), 20, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(RungW - 16f, 56f), UiKit.Hazard);
                done.fontStyle = FontStyle.Bold;
                return;
            }
            var skill = Hub.Small(card, L.T("difficulty." + round_.Skill.ToString().ToLowerInvariant()), 22, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(RungW - 16f, 34f),
                next ? UiKit.TextColour : UiKit.Muted);
            skill.fontStyle = next ? FontStyle.Bold : FontStyle.Normal;
            Hub.Small(card, L.T("gauntlet.power", Mathf.RoundToInt(round_.PowerScale * 100f)), 20, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(RungW - 16f, 32f), UiKit.Muted);
            UiKit.Img("Coin", card, Hub.CurrencyIcon(Currency.Coins), new Vector2(0.5f, 0f), new Vector2(-34f, 18f), new Vector2(44f, 44f));
            var pay = Hub.Small(card, "+" + round_.Coins.ToString("N0"), 26, new Vector2(0.5f, 0f), new Vector2(50f, 22f), new Vector2(110f, 36f), UiKit.Hazard, TextAnchor.MiddleLeft);
            pay.fontStyle = FontStyle.Bold;
        }

        /// <summary>The run under way: robot, health into the next round, the pit stop and the score; or the all-time record.</summary>
        void RunPanel(GauntletState g, bool running)
        {
            var p = UiKit.Panel("Run", Root, BottomLeft, new Vector2(40f, 40f), new Vector2(620f, 380f)).rectTransform;
            var head = UiKit.Label("Head", p, running ? "gauntlet.your_run" : "gauntlet.record", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -20f), new Vector2(560f, 44f));
            head.fontStyle = FontStyle.Bold;
            head.color = UiKit.Hazard;
            if (!running)
            {
                var rec = UiKit.Label("Record", p, "gauntlet.record_line", 26, TextAnchor.UpperLeft, TopLeft, new Vector2(30f, -80f), new Vector2(560f, 200f),
                    g.Runs, g.Clears, g.AllTimeRounds, g.AllTimeScore.ToString("N0"));
                rec.color = UiKit.TextColour;
                var robot = LocalPlayer.SelectedRobot;
                var m = UiKit.Label("Mastery", p, null, 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -300f), new Vector2(560f, 40f));
                m.text = robot.Def.Name + "  ·  " + MasteryUi.Line(robot.DefId);
                m.color = UiKit.Muted;
                return;
            }
            var me = LocalPlayer.GauntletRobot;
            var who = UiKit.Label("Robot", p, null, 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -72f), new Vector2(560f, 40f));
            who.text = me.Def.Name + "  ·  " + MasteryUi.Line(me.DefId);
            var hp = UiKit.Label("Health", p, "gauntlet.health", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -122f), new Vector2(560f, 40f), g.Round, Mathf.RoundToInt(g.Health * 100f));
            hp.color = g.Health < 0.35f ? new Color(1f, 0.45f, 0.38f) : UiKit.TextColour;
            MasteryUi.Bar(p, TopLeft, new Vector2(30f, -170f), 560f, 18f, g.Health, g.Health < 0.35f ? new Color(0.9f, 0.2f, 0.15f) : new Color(0.55f, 0.9f, 0.2f));
            var score = UiKit.Label("Score", p, "gauntlet.score", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -204f), new Vector2(560f, 40f), g.Score.ToString("N0"));
            score.color = UiKit.Hazard;
            if (Gauntlet.CanPitStop(g))
            {
                UiKit.MakeButton("PitStop", p, "gauntlet.pit_stop", () =>
                {
                    if (!LocalPlayer.GauntletPitStop()) return;
                    GameAudio.Play("ui_confirm", 0.8f);
                    Router.Toast(L.T("gauntlet.pit_stop_done"), "Icon_wrench");
                    Build();
                }, TopLeft, new Vector2(30f, -262f), new Vector2(560f, 90f), "Icon_wrench");
            }
            else
            {
                var used = UiKit.Label("PitStop", p, g.PitStopUsed ? "gauntlet.pit_stop_used" : "gauntlet.pit_stop_unused", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(30f, -262f), new Vector2(560f, 90f));
                used.color = UiKit.Muted;
            }
        }

        /// <summary>This week: the best run, the three milestones (ticked when paid) and the time until the week turns.</summary>
        void WeekPanel(GauntletState g)
        {
            var p = UiKit.Panel("Week", Root, BottomLeft, new Vector2(680f, 40f), new Vector2(620f, 380f)).rectTransform;
            var head = UiKit.Label("Head", p, "gauntlet.this_week", 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -20f), new Vector2(560f, 44f));
            head.fontStyle = FontStyle.Bold;
            head.color = UiKit.Hazard;
            var best = UiKit.Label("Best", p, "gauntlet.best", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -72f), new Vector2(560f, 40f), g.BestRounds, Gauntlet.Rounds, g.BestScore.ToString("N0"));
            best.color = UiKit.TextColour;
            for (int i = 0; i < Gauntlet.MilestoneCount; i++)
            {
                bool paid = Gauntlet.MilestonePaid(g, i);
                var r = Gauntlet.MilestoneReward(i);
                float y = -128f - i * 64f;
                var tick = UiKit.Img("Tick" + i, p, paid ? "Icon_trophy" : "Icon_lock", TopLeft, new Vector2(30f, y - 6f), new Vector2(44f, 44f));
                if (!paid) tick.color = new Color(1f, 1f, 1f, 0.45f);
                UiKit.Img("Icon" + i, p, Hub.CurrencyIcon(r.Currency), TopLeft, new Vector2(86f, y - 4f), new Vector2(48f, 48f));
                var line = UiKit.Label("Goal" + i, p, "gauntlet.milestone", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(146f, y), new Vector2(440f, 56f),
                    Gauntlet.MilestoneRounds(i), r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency));
                line.color = paid ? UiKit.Hazard : UiKit.TextColour;
            }
            _week = UiKit.Label("Resets", p, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -324f), new Vector2(560f, 36f));
            _week.color = UiKit.Muted;
            Countdown();
        }

        void Countdown()
        {
            int left = (int)Gauntlet.SecondsLeftInWeek(LocalPlayer.Now);
            string time = left >= 86400 ? L.T("time.days_hours", left / 86400, left % 86400 / 3600) : Hub.Time(left);
            _week.text = L.T("gauntlet.resets", time);
        }

        public override void Tick()
        {
            _refresh -= Time.unscaledDeltaTime;
            if (_refresh > 0f || _week == null) return;
            _refresh = 1f;
            Countdown();
        }
    }
}
