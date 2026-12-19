using System;
using IronClash.Client.Flow;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The weekend event (README.md, 7k): the event running, or the next one, with what counts, the points so far, its five
    /// goals and what each pays, and the flag the last one wins; the weekends after it. Reached from Home.
    /// </summary>
    public sealed class WeekendScreen : UiScreen
    {
        public override string Background => "Bg_title";

        static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(0.5f, 1f);

        /// <summary>What goal <paramref name="i"/> of an event pays this player, in words.</summary>
        public static string Prize(WeekendDef e, int i)
        {
            var g = Weekend.GoalAt(LocalPlayer.Data.Weekend, e, i);
            return g.Flag != null ? FlairUi.Name("flag." + g.Flag) : L.T("weekend.reward", g.Reward.Amount.ToString("N0"), Hub.CurrencyName(g.Reward.Currency, g.Reward.Amount));
        }

        static string Span(long seconds)
        {
            long d = seconds / DailyRewards.SecondsPerDay, h = seconds % DailyRewards.SecondsPerDay / 3600;
            return d > 0 ? L.T("weekend.days_hours", d, h) : Hub.Time((int)seconds);
        }

        static string Date(long day)
        {
            var date = DateTimeOffset.FromUnixTimeSeconds(day * DailyRewards.SecondsPerDay).UtcDateTime;
            return L.T("calendar.date", date.Day, L.T("calendar.month." + date.Month));
        }

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "weekend.title");
            long now = LocalPlayer.Now;
            var live = Weekend.Now(now);
            long week = Weekend.NextWeek(now);
            var e = live ?? Weekend.For(week);
            var state = LocalPlayer.WeekendNow;
            int points = live != null ? state.Points : 0;
            int paid = live != null ? state.Paid : 0;
            Hub.Small(Root, live != null ? L.T("weekend.ends_in", Span(Weekend.SecondsLeft(now))) : L.T("weekend.starts_in", Span(Weekend.SecondsToStart(now))), 26,
                new Vector2(1f, 1f), new Vector2(-60f, -128f), new Vector2(800f, 50f), UiKit.Hazard, TextAnchor.MiddleRight);

            // ---------------- the event
            var card = UiKit.Img("Event", Root, live != null ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(60f, -200f), new Vector2(1120f, 790f)).rectTransform;
            var name = Hub.Small(card, L.T("weekend.name." + e.Id), 50, TopLeft, new Vector2(40f, -26f), new Vector2(1040f, 64f), UiKit.Hazard, TextAnchor.MiddleLeft);
            name.fontStyle = FontStyle.Bold;
            long start = Weekend.StartDay(week);
            Hub.Small(card, live != null ? L.T("weekend.this_weekend", Date(start), Date(start + 2)) : L.T("weekend.next_weekend", Date(start), Date(start + 2)), 24,
                TopLeft, new Vector2(40f, -92f), new Vector2(1040f, 36f), UiKit.TextColour, TextAnchor.MiddleLeft);
            Fit(Hub.Small(card, L.T("weekend.what." + e.Id), 28, TopLeft, new Vector2(40f, -136f), new Vector2(1040f, 84f), UiKit.TextColour, TextAnchor.UpperLeft), 18);
            Fit(Hub.Small(card, L.T("weekend.counts_from"), 22, TopLeft, new Vector2(40f, -226f), new Vector2(1040f, 34f), UiKit.Muted, TextAnchor.MiddleLeft), 15);

            int last = e.Goals[e.Goals.Length - 1];
            string unit = L.T("weekend.unit." + e.Id, points.ToString("N0"));
            string said = live == null ? L.T("weekend.not_yet") : paid >= e.Goals.Length ? L.T("weekend.all_done", unit) : L.T("weekend.points", unit, last.ToString("N0"));
            var pts = Hub.Small(card, said, 38,
                TopLeft, new Vector2(40f, -280f), new Vector2(1040f, 54f), UiKit.TextColour, TextAnchor.MiddleLeft);
            pts.fontStyle = FontStyle.Bold;

            // The track: five equal steps, one to each goal, filled as far as the points go
            const float x0 = 40f, step = 190f, barY = -380f;
            var bar = UiKit.Img("Track", card, null, TopLeft, new Vector2(x0, barY), new Vector2(step * e.Goals.Length, 22f));
            bar.color = new Color(0.06f, 0.07f, 0.09f, 0.9f);
            float fill = 0f;
            for (int i = 0; i < e.Goals.Length; i++)
            {
                int from = i == 0 ? 0 : e.Goals[i - 1];
                fill += Mathf.Clamp01((points - from) / (float)Mathf.Max(1, e.Goals[i] - from));
                if (points < e.Goals[i]) break;
            }
            if (fill > 0f)
            {
                var f = UiKit.Img("Fill", card, null, TopLeft, new Vector2(x0, barY), new Vector2(step * fill, 22f));
                f.color = UiKit.Hazard;
            }
            for (int i = 0; i < e.Goals.Length; i++)
            {
                bool done = i < paid;
                float cx = x0 + step * (i + 1);
                var node = UiKit.Img("Goal" + i, card, done ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(cx - 34f, barY + 23f), new Vector2(68f, 68f));
                var n = Hub.Small(node.rectTransform, (i + 1).ToString(), 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), done ? UiKit.Hazard : UiKit.TextColour);
                n.fontStyle = FontStyle.Bold;
                float colX = cx - (step - 8f) * 0.5f; // the goal's column, centred under its node
                var target = Hub.Small(card, L.T("weekend.unit." + e.Id, e.Goals[i].ToString("N0")), 22, TopLeft, new Vector2(colX, barY - 64f), new Vector2(step - 8f, 32f),
                    done ? UiKit.Hazard : UiKit.TextColour);
                Fit(target, 14);
                var g = Weekend.GoalAt(LocalPlayer.Data.Weekend, e, i);
                if (g.Flag != null)
                {
                    var pic = UiKit.Rect("Flag", card, TopLeft, new Vector2(cx - 50f, barY - 104f), new Vector2(100f, 62f)).gameObject.AddComponent<RawImage>();
                    pic.texture = RobotView.FlagTexture(g.Flag);
                    pic.raycastTarget = false;
                }
                else UiKit.Img("Icon", card, Hub.CurrencyIcon(g.Reward.Currency), TopLeft, new Vector2(cx - 28f, barY - 104f), new Vector2(56f, 56f)).preserveAspect = true;
                Fit(Hub.Small(card, Prize(e, i), 20, TopLeft, new Vector2(colX, barY - 172f), new Vector2(step - 8f, 56f), done ? UiKit.Muted : UiKit.Hazard,
                    TextAnchor.UpperCenter), 14);
                if (done) Hub.Small(card, L.T("weekend.reached"), 18, TopLeft, new Vector2(colX, barY - 226f), new Vector2(step - 8f, 28f), UiKit.Muted);
            }
            Fit(Hub.Small(card, L.T("weekend.comes_back"), 22, TopLeft, new Vector2(40f, -700f), new Vector2(1040f, 60f), UiKit.Muted, TextAnchor.UpperLeft), 15);

            // ---------------- the flag, and the weekends to come
            var side = UiKit.Img("Prize", Root, "Slice_tab", new Vector2(1f, 1f), new Vector2(-60f, -200f), new Vector2(640f, 790f)).rectTransform;
            Hub.Small(side, L.T("weekend.prize"), 28, Top, new Vector2(0f, -26f), new Vector2(600f, 40f), UiKit.Hazard).fontStyle = FontStyle.Bold;
            var flag = UiKit.Rect("Flag", side, Top, new Vector2(0f, -80f), new Vector2(420f, 262f)).gameObject.AddComponent<RawImage>();
            flag.texture = RobotView.FlagTexture(e.FlagId);
            flag.raycastTarget = false;
            bool had = state.Flags.Contains(e.FlagId);
            bool wonNow = live != null && had && Weekend.FlagWonNow(state);
            var fname = Hub.Small(side, FlairUi.Name("flag." + e.FlagId), 34, Top, new Vector2(0f, -360f), new Vector2(600f, 48f), UiKit.TextColour);
            fname.fontStyle = FontStyle.Bold;
            Fit(Hub.Small(side, wonNow ? L.T("weekend.flag_won_now") : had ? L.T("weekend.flag_had") : L.T("weekend.flag_how"), 22, Top, new Vector2(0f, -410f), new Vector2(580f, 60f), had ? UiKit.Hazard : UiKit.Muted), 15);
            Hub.Small(side, L.T("weekend.flags_won", state.Flags.Count, Weekend.Events.Length), 24, Top, new Vector2(0f, -480f), new Vector2(600f, 36f), UiKit.TextColour);

            Hub.Small(side, L.T("weekend.coming_up"), 26, Top, new Vector2(0f, -548f), new Vector2(600f, 38f), UiKit.Hazard).fontStyle = FontStyle.Bold;
            for (int k = 1; k <= 3; k++)
            {
                var later = Weekend.For(week + k);
                Fit(Hub.Small(side, L.T("weekend.later", Date(Weekend.StartDay(week + k)), L.T("weekend.name." + later.Id)), 22, Top, new Vector2(0f, -556f - k * 44f),
                    new Vector2(580f, 36f), UiKit.TextColour), 15);
            }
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
