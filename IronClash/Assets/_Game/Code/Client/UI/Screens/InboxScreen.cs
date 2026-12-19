using System.Text;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The inbox (README.md, Appendix A, 7h): the letters down the left, newest first, an unread one marked and one with a
    /// gift showing a coin; the chosen letter on the right, with who wrote it and when, and its gift to claim. Reached from Home.
    /// </summary>
    public sealed class InboxScreen : UiScreen
    {
        public override string Background => "Bg_crew";
        static string _open;

        const float ListW = 640f, RowH = 112f, RowStep = 122f;

        public InboxScreen() { }
        /// <summary>Opens on one letter (autoplay's tour).</summary>
        public InboxScreen(string letterId) { _open = letterId; }

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "inbox.title");
            var box = LocalPlayer.Data.Inbox;
            if (box.Count == 0)
            {
                Hub.Small(Root, L.T("inbox.empty"), 30, Centre, Vector2.zero, new Vector2(1400f, 60f), UiKit.Muted);
                return;
            }
            var open = Inbox.Find(box, _open) ?? box[0];
            _open = open.Id;
            LocalPlayer.ReadLetter(open.Id);
            int waiting = Inbox.Waiting(box);
            Hub.Small(Root, waiting > 0 ? L.T("inbox.waiting", waiting) : L.T("inbox.all_read"), 24, TopRight, new Vector2(-60f, -128f), new Vector2(900f, 50f),
                waiting > 0 ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleRight);

            var list = UiKit.Scroll("Letters", Root, 60f, 200f, ListW, 40f, box.Count * RowStep);
            for (int i = 0; i < box.Count; i++) Row(list, box[i], i, box[i] == open);
            Letter(open);
        }

        void Row(RectTransform list, Letter l, int i, bool open)
        {
            var row = Hub.Card(list, "Letter_" + l.Id, TopLeft, new Vector2(0f, -i * RowStep), new Vector2(ListW - 24f, RowH), open, () => { _open = l.Id; Build(); }).rectTransform;
            Face(row, l, new Vector2(14f, -14f), 84f);
            var from = Hub.Small(row, From(l), 20, TopLeft, new Vector2(112f, -12f), new Vector2(300f, 30f), UiKit.Muted, TextAnchor.MiddleLeft);
            Fit(from, 14);
            Hub.Small(row, When(l.Time), 18, TopRight, new Vector2(-22f, -12f), new Vector2(160f, 30f), UiKit.Muted, TextAnchor.MiddleRight);
            var title = Hub.Small(row, Title(l), 24, TopLeft, new Vector2(112f, -46f), new Vector2(ListW - 24f - 112f - (l.GiftWaiting ? 70f : 24f), 52f),
                open ? UiKit.Hazard : l.Read ? UiKit.TextColour : Color.white, TextAnchor.MiddleLeft);
            title.fontStyle = l.Read ? FontStyle.Normal : FontStyle.Bold;
            Fit(title, 16);
            if (!l.Read)
                UiKit.Img("Unread", row, "Icon_notification-dot", new Vector2(1f, 1f), new Vector2(10f, 10f), new Vector2(36f, 36f)).preserveAspect = true;
            if (l.GiftWaiting)
                UiKit.Img("Gift", row, Hub.CurrencyIcon(l.GiftCurrency), new Vector2(1f, 0f), new Vector2(-20f, 14f), new Vector2(46f, 46f)).preserveAspect = true;
        }

        void Letter(Letter l)
        {
            var p = UiKit.Panel("Letter", Root, TopLeft, new Vector2(740f, -200f), new Vector2(1120f, 830f)).rectTransform;
            Face(p, l, new Vector2(40f, -36f), 140f);
            var from = Hub.Small(p, From(l), 30, TopLeft, new Vector2(210f, -54f), new Vector2(860f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft);
            from.fontStyle = FontStyle.Bold;
            Hub.Small(p, When(l.Time), 22, TopLeft, new Vector2(210f, -104f), new Vector2(860f, 34f), UiKit.Muted, TextAnchor.MiddleLeft);
            var title = Hub.Small(p, Title(l), 34, TopLeft, new Vector2(40f, -196f), new Vector2(1040f, 50f), UiKit.Hazard, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Fit(title, 22);
            float bodyH = l.HasGift ? 430f : 560f;
            var body = Hub.Small(p, Body(l), 25, TopLeft, new Vector2(40f, -258f), new Vector2(1040f, bodyH), UiKit.TextColour, TextAnchor.UpperLeft);
            body.lineSpacing = 1.1f;
            Fit(body, 16);
            if (!l.HasGift) return;

            // The gift
            var plate = UiKit.Img("Gift", p, l.Claimed ? "Slice_tab" : "Slice_tab-selected", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1040f, 110f)).rectTransform;
            UiKit.Img("Coin", plate, Hub.CurrencyIcon(l.GiftCurrency), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(70f, 70f)).preserveAspect = true;
            var what = Hub.Small(plate, L.T("inbox.gift", l.GiftAmount.ToString("N0"), Hub.CurrencyName(l.GiftCurrency, l.GiftAmount)), 28, new Vector2(0f, 0.5f),
                new Vector2(110f, 0f), new Vector2(560f, 50f), l.Claimed ? UiKit.Muted : UiKit.Hazard, TextAnchor.MiddleLeft);
            what.fontStyle = FontStyle.Bold;
            if (l.Claimed)
                Hub.Small(plate, L.T("inbox.claimed"), 26, new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(260f, 44f), UiKit.Muted, TextAnchor.MiddleRight);
            else
                UiKit.MakeButton("ClaimLetter", plate, "inbox.claim", () => Claim(l.Id), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(260f, 84f), primary: true);
        }

        void Claim(string id)
        {
            if (!LocalPlayer.ClaimLetter(id, out var gift)) return;
            Router.Toast(L.T("inbox.claimed_toast", gift.Amount.ToString("N0"), Hub.CurrencyName(gift.Currency, gift.Amount)), Hub.CurrencyIcon(gift.Currency));
            Build();
        }

        // ------------------------------------------------------------------ the words

        static RivalDef Rival(Letter l) => l.From == Inbox.Chief ? null : Rivals.Get(l.From);

        static string From(Letter l) => Rival(l)?.Name ?? L.T("inbox.chief");

        static string Arg(Letter l) => l.Args.Length > 0 ? l.Args[0] : "";

        static string Robot(Letter l) => l.Args.Length > 0 && GameData.Robot(l.Args[0]) != null ? GameData.Robot(l.Args[0]).Name : "";

        static string Title(Letter l)
        {
            switch (l.Kind)
            {
                case "rival_won": return L.T("inbox.rival_won.title", From(l));
                case "rival_lost": return L.T("inbox.rival_lost.title", From(l));
                case "weekend": return L.T("inbox.weekend.title", L.T("weekend.name." + Arg(l)));
                default: return L.T("inbox." + l.Kind + ".title");
            }
        }

        static string Body(Letter l)
        {
            var sb = new StringBuilder();
            switch (l.Kind)
            {
                case "rival_won":
                case "rival_lost":
                    sb.Append(L.T("inbox." + l.Kind + "." + l.From, Robot(l)));
                    break;
                case "week":
                {
                    var top = Gauntlet.MilestoneReward(Gauntlet.MilestoneCount - 1);
                    sb.Append(L.T("inbox.week.body", L.T("boss.titan_name", Robot(l)), IronClash.Core.Combat.BossBrawl.WeeklyCoins.ToString("N0"),
                        top.Amount.ToString("N0"), Hub.CurrencyName(top.Currency, top.Amount)));
                    // The week's spotlight brawls, Monday to Sunday
                    long week = long.TryParse(l.Id.Substring(l.Id.IndexOf('.') + 1), out var w) ? w : Gauntlet.Week(l.Time);
                    long monday = week * 7 - 3;
                    sb.Append("\n");
                    for (int i = 0; i < 7; i++)
                    {
                        var day = EventCalendar.For(monday + i);
                        sb.Append("\n").Append(L.T("inbox.week.spot", L.T("calendar.weekday." + day.Weekday), L.T(ModeKey(day.Spotlight))));
                    }
                    break;
                }
                case "weekend":
                {
                    // The weekend event: what counts, and its five goals
                    var e = Weekend.Get(Arg(l));
                    if (e == null) break;
                    sb.Append(L.T("inbox.weekend.body", L.T("weekend.name." + e.Id), L.T("weekend.what." + e.Id), FlairUi.Name("flag." + e.FlagId)));
                    sb.Append("\n");
                    for (int i = 0; i < e.Goals.Length; i++)
                        sb.Append("\n").Append(L.T("inbox.weekend.goal", L.T("weekend.unit." + e.Id, e.Goals[i].ToString("N0")), WeekendScreen.Prize(e, i)));
                    break;
                }
                default:
                    sb.Append(L.T("inbox." + l.Kind + ".body"));
                    break;
            }
            sb.Append("\n\n").Append(L.T("inbox.sign", Rival(l)?.Name ?? L.T("inbox.chief_short")));
            return sb.ToString();
        }

        static string ModeKey(MatchMode m) => m == MatchMode.Rumble ? "mode.rumble" : m == MatchMode.Hill ? "mode.hill" : m == MatchMode.PushOut ? "mode.push" : "mode.melt";

        static string When(long time)
        {
            long days = DailyRewards.Day(LocalPlayer.Now) - DailyRewards.Day(time);
            return days <= 0 ? L.T("inbox.today") : days == 1 ? L.T("inbox.yesterday") : L.T("inbox.days_ago", days);
        }

        /// <summary>Who wrote it: a rival's portrait, or the crew chief's wrench.</summary>
        static void Face(RectTransform parent, Letter l, Vector2 at, float size)
        {
            var rival = Rival(l);
            if (rival != null)
            {
                Art.Portrait(parent, rival.Id, TopLeft, at, size);
                return;
            }
            var rim = UiKit.Img("Rim", parent, null, TopLeft, at, new Vector2(size, size));
            rim.color = new Color(0.05f, 0.06f, 0.07f);
            var face = UiKit.Img("Face", rim.rectTransform, null, Centre, Vector2.zero, new Vector2(size - 8f, size - 8f));
            face.color = new Color(0.16f, 0.18f, 0.22f);
            UiKit.Img("Wrench", face.rectTransform, "Icon_wrench", Centre, Vector2.zero, new Vector2(size * 0.7f, size * 0.7f)).preserveAspect = true;
        }

        static void Fit(Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
