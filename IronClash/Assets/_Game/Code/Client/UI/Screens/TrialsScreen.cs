using IronClash.Client.Flow;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>Medal art and words shared by the trial screens.</summary>
    static class TrialUi
    {
        static readonly string[] MedalNames = { "bronze", "silver", "gold" };

        public static string Icon(Medal m) => "Icon_medal_" + MedalNames[Mathf.Clamp((int)m - 1, 0, 2)];
        public static string MedalName(Medal m) => L.T("trials.medal." + m.ToString().ToLowerInvariant());
        public static readonly Color Dim = new Color(0.32f, 0.34f, 0.38f, 0.85f);

        /// <summary>The three medals in a row, each with the score that wins it; those won lit.</summary>
        public static void Targets(RectTransform parent, int[] targets, Medal won, float y, float icon, int font)
        {
            float slot = icon + font * 3.4f, x0 = -1.5f * slot + slot * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                bool lit = i < (int)won;
                float x = x0 + i * slot;
                var img = UiKit.Img("Medal" + i, parent, "Icon_medal_" + MedalNames[i], new Vector2(0.5f, 1f), new Vector2(x - slot * 0.5f + icon * 0.5f + 6f, y), new Vector2(icon, icon));
                img.color = lit ? Color.white : Dim;
                var at = UiKit.Label("At" + i, parent, null, font, TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(x + icon * 0.5f + 7f, y), new Vector2(slot - icon - 14f, icon));
                at.text = targets[i].ToString("N0");
                at.color = lit ? UiKit.Hazard : UiKit.TextColour;
                at.resizeTextForBestFit = true;
                at.resizeTextMinSize = 14;
                at.resizeTextMaxSize = font;
            }
        }

        public static void Fit(Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }

    /// <summary>
    /// Skill trials (README.md, 7j): short timed drills against the dummy that each teach one thing, with bronze, silver and
    /// gold. Each medal pays once, the first time; a trial can be played again any time to beat the best. Reached from
    /// Choose a mode and from Practice.
    /// </summary>
    public sealed class TrialsScreen : UiScreen
    {
        public override string Background => "Bg_trials";

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "trials.title");
            var me = LocalPlayer.SelectedRobot;
            var sub = Hub.Small(Root, L.T("trials.subtitle", me.Def.Name), 24, new Vector2(0f, 1f), new Vector2(60f, -182f), new Vector2(1300f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            TrialUi.Fit(sub, 16);
            // The drills on one tab and the dodge courses on the other, three cards each
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; Build(); }, new Vector2(1275f, -126f));
            for (int k = 0; k < TabKeys.Length; k++)
            {
                // Each tab with a gold medal and how many of its golds are won
                var tab = (RectTransform)Root.Find("Tab" + k);
                int golds = 0;
                var on = On(k);
                foreach (var t in on) if (LocalPlayer.TrialOf(t.Id).Medal >= (int)Medal.Gold) golds++;
                var words = tab.Find("Text").GetComponent<Text>();
                words.rectTransform.sizeDelta = new Vector2(265f, 40f);
                words.rectTransform.anchoredPosition = new Vector2(0f, 19f);
                TrialUi.Fit(words, 18);
                UiKit.Img("Gold", tab, TrialUi.Icon(Medal.Gold), new Vector2(0.5f, 0.5f), new Vector2(-28f, -11f), new Vector2(32f, 32f));
                Hub.Small(tab, $"{golds}/{on.Count}", 24, new Vector2(0.5f, 0.5f), new Vector2(24f, -11f), new Vector2(60f, 32f), words.color);
            }
            var shown = On(_tab);
            // Three cards fill the width; four stand closer and narrower
            CardW = shown.Count > 3 ? 436f : 560f;
            float gap = shown.Count > 3 ? 16f : 30f;
            for (int i = 0; i < shown.Count; i++) Card(shown[i], (i - (shown.Count - 1) * 0.5f) * (CardW + gap));
            if (_tab == 1) GhostRow();
        }

        static readonly string[] TabKeys = { "trials.tab.drills", "trials.tab.courses" };
        static int _tab;

        public TrialsScreen() { }
        /// <summary>Opens on a tab (0 drills, 1 dodge courses), for autoplay's tour.</summary>
        public TrialsScreen(int tab) { _tab = tab; }

        static System.Collections.Generic.List<TrialDef> On(int tab)
        {
            var list = new System.Collections.Generic.List<TrialDef>();
            foreach (var t in Trials.All) if ((t.Kind == TrialKind.Course) == (tab == 1)) list.Add(t);
            return list;
        }

        /// <summary>Under the courses: what the ghost is, and whether to race it.</summary>
        void GhostRow()
        {
            bool on = GameSettings.CourseGhost;
            var words = Hub.Small(Root, L.T("trials.ghost.about"), 24, new Vector2(0.5f, 0f), new Vector2(-296f, 28f), new Vector2(1200f, 64f), UiKit.TextColour, TextAnchor.MiddleRight);
            TrialUi.Fit(words, 16);
            UiKit.MakeButton("GhostSwitch", Root, on ? "trials.ghost.on" : "trials.ghost.off", () => { GameSettings.CourseGhost = !on; Build(); }, new Vector2(0.5f, 0f), new Vector2(474f, 26f), new Vector2(290f, 68f));
        }

        float CardW = 560f;
        float Inner => CardW - 50f;

        void Card(TrialDef t, float x)
        {
            var rec = LocalPlayer.TrialOf(t.Id);
            var best = (Medal)rec.Medal;
            var card = UiKit.Img("Trial_" + t.Id, Root, best == Medal.Gold ? "Slice_tab-selected" : "Slice_tab", new Vector2(0.5f, 0.5f), new Vector2(x, -70f), new Vector2(CardW, 730f)).rectTransform;
            var top = new Vector2(0.5f, 1f);

            // A course shows its plan beside the picture: the arena's floor, what is on it and the way round
            bool course = t.Kind == TrialKind.Course;
            float picX = course ? -CardW * 0.2f : 0f;
            if (course)
            {
                var plan = UiKit.Rect("Plan", card, top, new Vector2(CardW * 0.2f, -18f), new Vector2(168f, 168f)).gameObject.AddComponent<RawImage>();
                plan.texture = CoursePlan.Of(IronClash.Core.Combat.Arenas.ById(t.Arena));
                plan.raycastTarget = false;
            }
            var pic = UiKit.Img("Picture", card, course ? "Trial_course" : "Trial_" + t.Id, top, new Vector2(picX, -22f), new Vector2(150f, 150f));
            if (pic.sprite != null)
            {
                // The owner's picture of the trial, the best medal won on its corner
                if (best != Medal.None) UiKit.Img("Medal", pic.rectTransform, TrialUi.Icon(best), new Vector2(1f, 0f), new Vector2(18f, -10f), new Vector2(64f, 64f));
            }
            else
            {
                Object.Destroy(pic.gameObject);
                var big = UiKit.Img("Medal", card, TrialUi.Icon(best == Medal.None ? Medal.Gold : best), top, new Vector2(picX, -22f), new Vector2(150f, 150f));
                if (best == Medal.None) big.color = TrialUi.Dim;
            }
            var name = Hub.Small(card, L.T("trials.name." + t.Id), 40, top, new Vector2(0f, -184f), new Vector2(Inner, 54f), UiKit.Hazard);
            name.fontStyle = FontStyle.Bold;
            TrialUi.Fit(name, 26);
            TrialUi.Fit(Hub.Small(card, L.T(t.Sparring ? "trials.setup_spar" : "trials.setup_still", (int)t.Seconds), 22, top, new Vector2(0f, -232f), new Vector2(Inner, 32f), UiKit.Muted), 16);
            var how = Hub.Small(card, L.T("trials.how." + t.Id), 22, top, new Vector2(0f, -272f), new Vector2(Inner, 136f), UiKit.TextColour, TextAnchor.UpperCenter);
            TrialUi.Fit(how, 16);

            int[] targets = GameFlow.Instance.TrialTargets(t);
            TrialUi.Targets(card, targets, best, -420f, CardW < 500f ? 44f : 52f, 24);
            if (t.Targets == null)
                TrialUi.Fit(Hub.Small(card, L.T("trials.targets_for", LocalPlayer.SelectedRobot.Def.Name), 19, top, new Vector2(0f, -486f), new Vector2(Inner, 28f), UiKit.Muted), 14);

            var bestLine = Hub.Small(card, rec.Best > 0 || best > Medal.None ? L.T("trials.best", rec.Best.ToString("N0")) : L.T("trials.not_played"), 26, top,
                new Vector2(0f, -522f), new Vector2(Inner, 40f), UiKit.TextColour);
            TrialUi.Fit(bestLine, 18);
            string next;
            if (best >= Medal.Gold) next = L.T("trials.all_won");
            else
            {
                var m = (Medal)((int)best + 1);
                var r = Trials.MedalRewards[(int)best];
                next = L.T("trials.next_medal", TrialUi.MedalName(m), r.Amount.ToString("N0"), Hub.CurrencyName(r.Currency, r.Amount));
            }
            TrialUi.Fit(Hub.Small(card, next, 22, top, new Vector2(0f, -566f), new Vector2(Inner, 34f), best >= Medal.Gold ? UiKit.Muted : UiKit.Hazard), 15);

            var def = t;
            UiKit.MakeButton("Start_" + t.Id, card, "trials.start", () => GameFlow.Instance.StartTrial(def), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(Inner - 20f, 100f), "Icon_play", primary: true);
        }
    }

    /// <summary>A trial's result, over the stopped fight: the medal, the score and the best, what was won, and on.</summary>
    public sealed class TrialResultScreen : UiScreen
    {
        public override bool TopBar => false;
        public override bool OnBack() { GameFlow.Instance.TrialAgain(false); return false; }

        readonly TrialResult _res;
        readonly TrialDef _def;
        RectTransform _medal;
        float _age;

        public TrialResultScreen(TrialResult res, TrialDef def) { _res = res; _def = def; }

        public override void Build()
        {
            var p = UiKit.Panel("Panel", Root, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1100f, 720f)).rectTransform;
            var top = new Vector2(0.5f, 1f);
            var head = Hub.Small(p, L.T("trials.panel_title", L.T("trials.name." + _def.Id)), 30, top, new Vector2(0f, -26f), new Vector2(1000f, 44f), UiKit.Hazard);
            head.fontStyle = FontStyle.Bold;

            var m = _res.Medal;
            var img = UiKit.Img("Medal", p, TrialUi.Icon(m == Medal.None ? Medal.Bronze : m), top, new Vector2(0f, -78f), new Vector2(190f, 190f));
            if (m == Medal.None) img.color = TrialUi.Dim;
            _medal = img.rectTransform;
            var title = Hub.Small(p, m == Medal.None ? L.T("trials.no_medal") : L.T("trials.medal_won", TrialUi.MedalName(m)), 44, top, new Vector2(0f, -276f), new Vector2(1000f, 60f),
                m == Medal.None ? UiKit.TextColour : UiKit.Hazard);
            title.fontStyle = FontStyle.Bold;
            Hub.Small(p, L.T("trials.score." + _def.Id, _res.Score.ToString("N0")), 32, top, new Vector2(0f, -338f), new Vector2(1000f, 46f), UiKit.TextColour);
            Hub.Small(p, _res.NewBest ? L.T("trials.new_best") : _res.RobotBest ? L.T("trials.robot_best", LocalPlayer.SelectedRobot.Def.Name) : L.T("trials.best", _res.Best.ToString("N0")),
                24, top, new Vector2(0f, -386f), new Vector2(1000f, 36f), _res.NewBest || _res.RobotBest ? UiKit.Hazard : UiKit.Muted);
            TrialUi.Targets(p, _res.Targets, m, -432f, 56f, 28);

            // What this run won: each medal reached for the first time pays once
            string paid = "";
            foreach (var (medal, reward) in _res.NewMedals)
                paid += (paid.Length > 0 ? "   " : "") + L.T("trials.paid", TrialUi.MedalName(medal), reward.Amount.ToString("N0"), Hub.CurrencyName(reward.Currency, reward.Amount));
            if (paid.Length == 0)
            {
                // What the next medal needs, or that they are all won
                int next = (int)m < 3 ? _res.Targets[(int)m] : -1;
                paid = next < 0 ? L.T("trials.all_won") : L.T("trials.to_next", (next - _res.Score).ToString("N0"), TrialUi.MedalName((Medal)((int)m + 1)));
            }
            TrialUi.Fit(Hub.Small(p, paid, 26, top, new Vector2(0f, -512f), new Vector2(1000f, 40f), _res.NewMedals.Count > 0 ? UiKit.Hazard : UiKit.Muted), 16);

            var flow = GameFlow.Instance;
            UiKit.MakeButton("Again", p, "trials.again", () => flow.TrialAgain(true), new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(380f, 116f), "Icon_play", primary: true);
            UiKit.MakeButton("Trials", p, "trials.back", () => flow.TrialAgain(false), new Vector2(0.5f, 0f), new Vector2(50f, 36f), new Vector2(300f, 116f), "Icon_medal_gold");
            UiKit.MakeButton("Home", p, "results.home", flow.ToHome, new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(300f, 116f), "Icon_home");
            if (m != Medal.None) GameAudio.Play("ui_confirm", 0.8f);
        }

        public override void Tick()
        {
            // The medal lands: a quick pop as the result comes up
            _age += Time.unscaledDeltaTime;
            if (_medal == null) return;
            float t = Mathf.Clamp01(_age / 0.35f);
            float s = UiMotion.Reduced ? 1f : t < 1f ? Mathf.Lerp(0.6f, 1.08f, t) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((_age - 0.35f) / 0.15f));
            _medal.localScale = Vector3.one * s;
        }
    }
}
