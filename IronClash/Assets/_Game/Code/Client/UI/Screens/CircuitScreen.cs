using IronClash.Client.Flow;
using IronClash.Core.Combat;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>The Circuit in words and pictures, for the screens that show it: event names, goals, and the star.</summary>
    public static class CircuitUi
    {
        public static readonly Color StarLit = new Color(1f, 0.8f, 0.22f), StarDark = new Color(0.36f, 0.38f, 0.42f, 0.85f);

        public static string Name(CircuitEvent e) => L.T("circuit.event." + e.Id);
        public static string League(int league) => L.T("circuit.league." + league);

        /// <summary>What a goal asks, in words: "Win by knockout", "Finish in the top three".</summary>
        public static string Goal(CircuitEvent e, CircuitGoal g) => g switch
        {
            CircuitGoal.Win => L.T(e.Format == CircuitFormat.Duel ? "circuit.goal.win" : "circuit.goal.first"),
            CircuitGoal.Quick => L.T("circuit.goal.quick", Mathf.RoundToInt(Circuit.QuickSeconds)),
            CircuitGoal.HealthHalf => L.T("circuit.goal.healthhalf", 50),
            CircuitGoal.HillTarget => L.T("circuit.goal.hilltarget", Mathf.RoundToInt(new HillRules().Target)),
            _ => L.T("circuit.goal." + g.ToString().ToLowerInvariant()),
        };

        /// <summary>The kind of fight: "Against Sparky Mae", "Scrap Rumble", "King of the Hill".</summary>
        public static string Kind(CircuitEvent e) => e.Format switch
        {
            CircuitFormat.Rumble => L.T("mode.rumble"),
            CircuitFormat.Hill => L.T("mode.hill"),
            _ => L.T("circuit.against", e.Rival?.Name ?? ""),
        };

        /// <summary>A star, lit or dark.</summary>
        public static Image Star(RectTransform parent, Vector2 anchor, Vector2 pos, float size, bool lit)
        {
            var img = UiKit.Img("Star", parent, null, anchor, pos, new Vector2(size, size));
            img.sprite = StarSprite();
            img.preserveAspect = true;
            img.color = lit ? StarLit : StarDark;
            if (lit)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.7f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return img;
        }

        static Sprite _star;

        /// <summary>A white five-pointed star, made once (the kit has none), soft-edged by sampling each pixel 4×4 times.</summary>
        public static Sprite StarSprite()
        {
            if (_star != null) return _star;
            const int n = 64, ss = 4;
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, r = i % 2 == 0 ? 0.49f : 0.2f;
                pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.47f + Mathf.Sin(a) * r);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Star", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (Inside(pts, new Vector2((x + (sx + 0.5f) / ss) / n, (y + (sy + 0.5f) / ss) / n))) hits++;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _star = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _star;
        }

        /// <summary>Point in polygon, by counting edge crossings.</summary>
        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        /// <summary>A line of words with a star just before them.</summary>
        public static Text Starred(RectTransform parent, string name, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color colour, bool lit, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = UiKit.Label(name, parent, null, size, align, anchor, pos, box);
            t.text = text;
            t.color = colour;
            var star = Star(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(-size * 1.4f, 0f), size * 1.25f, lit);
            star.rectTransform.pivot = new Vector2(0f, 0.5f);
            return t;
        }
    }

    // ------------------------------------------------------------------------------------------ Circuit

    /// <summary>
    /// The Circuit (Appendix A, 10e): the four leagues as tabs, the league's six fights as cards with their stars, the
    /// chosen fight's goals and what a new star pays, the league's two prizes, and the button to fight.
    /// </summary>
    public sealed class CircuitScreen : UiScreen
    {
        public override string Background => "Bg_circuit";
        public override string TitleKey => "circuit.title";

        const float CardW = 280f, CardH = 400f, CardStep = 296f;
        int _league;
        string _chosen;

        public CircuitScreen(int league = -1, string chosen = null)
        {
            var c = LocalPlayer.Data.Circuit;
            var next = Circuit.Next(c);
            _league = league >= 0 ? league : next?.League ?? 0;
            _chosen = chosen ?? (next != null && next.League == _league ? next.Id : Circuit.At(_league, 0).Id);
        }

        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            var c = LocalPlayer.Data.Circuit;
            Hub.Title(Root, "circuit.title");
            var sub = UiKit.Label("Rules", Root, "circuit.rules", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -200f), new Vector2(1500f, 36f), Circuit.StarsToOpen);
            sub.color = UiKit.Muted;
            var total = CircuitUi.Starred(Root, "Total", L.T("circuit.total", Circuit.TotalStars(c), Circuit.MaxStars), 30, TopRight, new Vector2(-60f, -125f),
                new Vector2(300f, 60f), UiKit.Hazard, true, TextAnchor.MiddleRight);
            total.fontStyle = FontStyle.Bold;
            total.transform.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(300f - total.preferredWidth - 46f, 0f);

            for (int i = 0; i < Circuit.Leagues; i++) LeagueTab(c, i);
            for (int i = 0; i < Circuit.PerLeague; i++) EventCard(c, Circuit.At(_league, i));

            var chosen = Circuit.Get(_chosen) ?? Circuit.At(_league, 0);
            GoalPanel(c, chosen);
            PrizePanel(c);

            bool open = Circuit.Open(c, chosen);
            var go = UiKit.MakeButton("Fight", Root, null, () => GameFlow.Instance.FightCircuit(chosen), BottomRight, new Vector2(-40f, 130f), new Vector2(520f, 140f),
                open ? "Icon_play" : "Icon_lock", primary: open);
            var label = go.GetComponentInChildren<Text>();
            label.text = L.T(open ? "circuit.fight" : "circuit.locked");
            if (!open) UiKit.SetEnabled(go, false);
            UiKit.MakeButton("Robot", Root, "home.change_robot", () => Router.Push(new GarageScreen()), BottomRight, new Vector2(-40f, 30f), new Vector2(520f, 90f), "Icon_robots");
        }

        void LeagueTab(CircuitState c, int league)
        {
            bool open = Circuit.LeagueOpen(c, league), on = league == _league;
            var tab = UiKit.Img("League" + league, Root, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(60f + league * 450f, -252f), new Vector2(430f, 84f), raycast: true);
            UiKit.Clickable(tab, () =>
            {
                _league = league;
                var next = Circuit.Next(LocalPlayer.Data.Circuit);
                _chosen = next != null && next.League == league ? next.Id : Circuit.At(league, 0).Id;
                Build();
            });
            // The league's badge, then its name
            var badge = UiKit.Img("Badge", tab.rectTransform, "League_" + league, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(66f, 66f));
            bool hasBadge = badge.sprite != null;
            if (!hasBadge) Object.Destroy(badge.gameObject);
            else if (!open) badge.color = new Color(0.4f, 0.41f, 0.44f, 0.8f);
            var name = UiKit.Label("Name", tab.rectTransform, null, 26, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(hasBadge ? 90f : 26f, 0f), new Vector2(hasBadge ? 190f : 270f, 40f));
            name.text = CircuitUi.League(league);
            name.resizeTextForBestFit = true;
            name.resizeTextMaxSize = name.fontSize;
            name.resizeTextMinSize = 18;
            name.verticalOverflow = VerticalWrapMode.Truncate; // one line, set smaller rather than wrapped
            name.fontStyle = FontStyle.Bold;
            name.color = on ? UiKit.Hazard : open ? UiKit.TextColour : UiKit.Muted;
            if (!open)
            {
                UiKit.Img("Lock", tab.rectTransform, "Icon_lock", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(40f, 40f)).color = new Color(1f, 1f, 1f, 0.7f);
                return;
            }
            var stars = Hub.Small(tab.rectTransform, L.T("circuit.of", Circuit.LeagueStars(c, league), Circuit.StarsPerLeague), 24, new Vector2(1f, 0.5f), new Vector2(-22f, 0f),
                new Vector2(80f, 40f), on ? UiKit.Hazard : UiKit.TextColour, TextAnchor.MiddleRight);
            CircuitUi.Star(tab.rectTransform, new Vector2(1f, 0.5f), new Vector2(-108f, 0f), 30f, true);
            stars.fontStyle = FontStyle.Bold;
        }

        void EventCard(CircuitState c, CircuitEvent e)
        {
            bool open = Circuit.Open(c, e), on = e.Id == _chosen;
            int got = Circuit.StarsOf(c, e.Id);
            float x = (e.Index - (Circuit.PerLeague - 1) * 0.5f) * CardStep;
            var card = Hub.Card(Root, "Event" + e.Index, Centre, new Vector2(x, -12f), new Vector2(CardW, CardH), on, () => { _chosen = e.Id; Build(); }).rectTransform;
            if (!open && !on) card.GetComponent<Image>().color = new Color(0.62f, 0.62f, 0.66f, 1f); // shut: darker, still solid
            var tone = open ? UiKit.TextColour : UiKit.Muted;
            Hub.Small(card, L.T(e.Index == Circuit.PerLeague - 1 ? "circuit.final" : "circuit.number", e.Number), 20, new Vector2(0.5f, 1f), new Vector2(0f, -14f),
                new Vector2(CardW - 24f, 28f), e.Index == Circuit.PerLeague - 1 ? new Color(1f, 0.45f, 0.38f) : UiKit.Muted);
            var name = Hub.Small(card, CircuitUi.Name(e), 27, new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(CardW - 24f, 40f), on ? UiKit.Hazard : tone);
            name.fontStyle = FontStyle.Bold;
            name.resizeTextForBestFit = true;
            name.resizeTextMaxSize = name.fontSize;
            name.resizeTextMinSize = 18;
            name.verticalOverflow = VerticalWrapMode.Truncate;

            // Who or what: the rival's face, or the crowd fight's icon
            if (!open) UiKit.Img("Lock", card, "Icon_lock", new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(90f, 90f)).color = new Color(1f, 1f, 1f, 0.6f);
            else if (e.Format == CircuitFormat.Duel) Art.Portrait(card, e.RivalId, new Vector2(0.5f, 1f), new Vector2(0f, -86f), 108f);
            else UiKit.Img("Kind", card, e.Format == CircuitFormat.Hill ? "Icon_trophy" : "Icon_friends", new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(100f, 100f));

            Hub.Small(card, CircuitUi.Kind(e), 22, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(CardW - 20f, 30f), tone);
            if (e.Rule != null)
            {
                var rule = Hub.Small(card, L.T("challenge.rule." + e.Rule.Value.ToString().ToLowerInvariant()), 21, new Vector2(0.5f, 1f), new Vector2(0f, -232f),
                    new Vector2(CardW - 60f, 30f), open ? UiKit.Hazard : UiKit.Muted);
                Art.IconBefore(rule, Art.Challenge(e.Rule.Value), 30f);
            }
            else Hub.Small(card, e.Format == CircuitFormat.Duel ? Arenas.ById(e.ArenaId).Name : L.T("circuit.robots", e.Format == CircuitFormat.Hill ? Hill.Robots : GameFlow.RumbleSize),
                21, new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(CardW - 20f, 30f), UiKit.Muted);
            Hub.Small(card, L.T("difficulty." + e.Skill.ToString().ToLowerInvariant()), 21, new Vector2(0.5f, 1f), new Vector2(0f, -264f), new Vector2(CardW - 20f, 30f), UiKit.Muted);

            // The three stars along the bottom
            for (int i = 0; i < Circuit.StarsPerEvent; i++)
                CircuitUi.Star(card, new Vector2(0.5f, 0f), new Vector2((i - 1) * 62f, 36f), i == 1 ? 58f : 50f, (got & (1 << i)) != 0);
        }

        /// <summary>The chosen fight: its name and kind, the rule, the three goals (lit when won) and what a new star pays.</summary>
        void GoalPanel(CircuitState c, CircuitEvent e)
        {
            var p = UiKit.Panel("Goals", Root, BottomLeft, new Vector2(40f, 30f), new Vector2(900f, 270f)).rectTransform;
            var head = UiKit.Label("Head", p, null, 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -16f), new Vector2(840f, 40f));
            head.text = CircuitUi.Name(e) + "  ·  " + CircuitUi.Kind(e);
            head.fontStyle = FontStyle.Bold;
            head.color = UiKit.Hazard;
            int got = Circuit.StarsOf(c, e.Id);
            for (int i = 0; i < e.Goals.Length; i++)
            {
                bool lit = (got & (1 << i)) != 0;
                CircuitUi.Starred(p, "Goal" + i, CircuitUi.Goal(e, e.Goals[i]), 25, TopLeft, new Vector2(78f, -66f - i * 46f), new Vector2(780f, 40f),
                    lit ? UiKit.Hazard : UiKit.TextColour, lit);
            }
            string foot;
            if (!Circuit.LeagueOpen(c, e.League)) foot = L.T("circuit.league_shut", Circuit.StarsToOpen, CircuitUi.League(e.League - 1));
            else if (!Circuit.Open(c, e)) foot = L.T("circuit.event_shut", CircuitUi.Name(Circuit.At(e.League, e.Index - 1)));
            else if (e.Rule != null) foot = L.T("challenge.rule_desc." + e.Rule.Value.ToString().ToLowerInvariant());
            else foot = L.T("circuit.no_damage");
            var f = UiKit.Label("Foot", p, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(30f, -206f), new Vector2(560f, 50f));
            f.text = foot;
            f.color = UiKit.Muted;
            UiKit.Img("Coin", p, Hub.CurrencyIcon(Currency.Coins), TopLeft, new Vector2(610f, -208f), new Vector2(44f, 44f));
            var pay = UiKit.Label("Pay", p, null, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(662f, -206f), new Vector2(220f, 50f));
            pay.text = L.T("circuit.star_pays", Circuit.CoinsPerStar(e.League));
            pay.color = UiKit.Hazard;
        }

        /// <summary>The league's two prizes, at 9 and 18 stars, with a trophy once paid.</summary>
        void PrizePanel(CircuitState c)
        {
            var p = UiKit.Panel("Prizes", Root, BottomLeft, new Vector2(960f, 30f), new Vector2(380f, 270f)).rectTransform;
            var head = UiKit.Label("Head", p, "circuit.prizes", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(26f, -16f), new Vector2(330f, 40f), CircuitUi.League(_league));
            head.fontStyle = FontStyle.Bold;
            head.color = UiKit.Hazard;
            head.resizeTextForBestFit = true;
            head.resizeTextMaxSize = head.fontSize;
            head.resizeTextMinSize = 18;
            head.verticalOverflow = VerticalWrapMode.Truncate;
            for (int i = 0; i < Circuit.PrizeStars.Length; i++)
            {
                bool paid = Circuit.PrizePaid(c, _league, i);
                var r = Circuit.Prize(_league, i);
                float y = -76f - i * 86f;
                CircuitUi.Starred(p, "At" + i, Circuit.PrizeStars[i].ToString(), 26, TopLeft, new Vector2(66f, y), new Vector2(50f, 40f), paid ? UiKit.Hazard : UiKit.TextColour, true)
                    .fontStyle = FontStyle.Bold;
                UiKit.Img("Icon" + i, p, Hub.CurrencyIcon(r.Currency), TopLeft, new Vector2(122f, y + 4f), new Vector2(48f, 48f));
                var line = UiKit.Label("Prize" + i, p, null, 20, TextAnchor.MiddleLeft, TopLeft, new Vector2(178f, y + 2f), new Vector2(140f, 56f));
                line.text = r.Amount.ToString("N0") + " " + Hub.CurrencyName(r.Currency, r.Amount);
                line.color = paid ? UiKit.Hazard : UiKit.TextColour;
                var tick = UiKit.Img("Tick" + i, p, paid ? "Icon_trophy" : "Icon_lock", TopLeft, new Vector2(320f, y + 2f), new Vector2(40f, 40f));
                if (!paid) tick.color = new Color(1f, 1f, 1f, 0.45f);
            }
        }
    }
}
