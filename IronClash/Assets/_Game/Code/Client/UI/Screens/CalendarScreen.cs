using System;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The events calendar (README.md, Appendix A, 7g): today and the six days after it, a column each: the daily challenge
    /// (its rule, the rival and where), the brawl in the spotlight, and on a Monday the new week's Titan and the Gauntlet and
    /// weekly missions starting again. Today's column can be played from. Reached from Choose a mode.
    /// </summary>
    public sealed class CalendarScreen : UiScreen
    {
        public override string Background => "Bg_title";

        const float ColW = 252f, Step = 262f, ColH = 760f;

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "calendar.title");
            long now = LocalPlayer.Now;
            Hub.Small(Root, L.T("calendar.next_day", Hub.Time((int)DailyChallenge.SecondsLeft(now))), 24, TopRight, new Vector2(-60f, -128f), new Vector2(900f, 50f),
                UiKit.Hazard, TextAnchor.MiddleRight);
            var days = EventCalendar.Ahead(now);
            for (int i = 0; i < days.Count; i++) Column(days[i], i, -3f * Step + i * Step);
            // The rules of the calendar, on a dark strip so they read over the floor's hazard stripes
            var strip = UiKit.Img("Footer", Root, null, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1840f, 56f));
            strip.color = new Color(0.05f, 0.06f, 0.08f, 0.82f);
            var foot = Hub.Small(strip.rectTransform, L.T("calendar.footer", EventCalendar.SpotlightPercent), 21, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 44f),
                UiKit.TextColour, TextAnchor.MiddleCenter);
            Fit(foot, 15);
        }

        void Column(CalendarDay day, int index, float x)
        {
            bool today = index == 0;
            var col = UiKit.Img("Day" + index, Root, today ? "Slice_tab-selected" : "Slice_tab", Centre, new Vector2(x, -40f), new Vector2(ColW, ColH)).rectTransform;

            // The day and the date
            var date = DateTimeOffset.FromUnixTimeSeconds(day.Day * DailyRewards.SecondsPerDay).UtcDateTime;
            string head = today ? L.T("calendar.today") : index == 1 ? L.T("calendar.tomorrow") : L.T("calendar.weekday." + day.Weekday);
            var h = Hub.Small(col, head, 30, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(ColW - 24f, 40f), today ? UiKit.Hazard : UiKit.TextColour);
            h.fontStyle = FontStyle.Bold;
            Fit(h, 20);
            Hub.Small(col, L.T("calendar.date", date.Day, L.T("calendar.month." + date.Month)), 20, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(ColW - 24f, 30f), UiKit.Muted);

            float y = -100f;
            // A new week starts: the Titan, the Gauntlet, the weekly missions
            if (day.WeekStarts)
            {
                var band = UiKit.Img("Week", col, "Slice_tab-selected", new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ColW - 20f, 120f)).rectTransform;
                var nw = Hub.Small(band, L.T("calendar.new_week"), 22, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(ColW - 40f, 32f), UiKit.Hazard);
                nw.fontStyle = FontStyle.Bold;
                Fit(nw, 16);
                Fit(Hub.Small(band, L.T("calendar.new_week_what", L.T("boss.titan_name", day.Titan.Name)), 17, new Vector2(0.5f, 1f), new Vector2(0f, -40f),
                    new Vector2(ColW - 40f, 72f), UiKit.TextColour, TextAnchor.UpperCenter), 12);
            }
            else if (Weekend.Live(day.Day))
            {
                // Friday to Sunday: the weekend event (README 7k), which opens its page
                var e = Weekend.For(Weekend.WeekOf(day.Day));
                var band = Hub.Card(col, "Weekend", new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ColW - 20f, 120f), true, () => Router.Push(new WeekendScreen())).rectTransform;
                var we = Hub.Small(band, L.T("calendar.weekend"), 20, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(ColW - 40f, 30f), UiKit.Hazard);
                we.fontStyle = FontStyle.Bold;
                Fit(we, 14);
                var en = Hub.Small(band, L.T("weekend.name." + e.Id), 22, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(ColW - 40f, 32f), UiKit.TextColour);
                en.fontStyle = FontStyle.Bold;
                Fit(en, 14);
                Fit(Hub.Small(band, L.T("calendar.weekend_what"), 17, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(ColW - 40f, 40f), UiKit.Muted, TextAnchor.UpperCenter), 12);
            }
            else
            {
                // The week's Titan, in small
                var t = Hub.Small(col, L.T("calendar.titan", L.T("boss.titan_name", day.Titan.Name)), 18, new Vector2(0.5f, 1f), new Vector2(0f, y - 4f), new Vector2(ColW - 30f, 56f),
                    UiKit.Muted, TextAnchor.UpperCenter);
                Fit(t, 13);
                var pic = UiKit.Img("Titan", col, Art.Robot(day.Titan, "blue"), new Vector2(0.5f, 1f), new Vector2(0f, y - 56f), new Vector2(110f, 64f));
                pic.preserveAspect = true;
                pic.color = new Color(1f, 1f, 1f, 0.8f);
            }

            // The daily challenge
            y = -232f;
            var c = day.Challenge;
            string rule = c.Rule.ToString().ToLowerInvariant();
            Hub.Small(col, L.T("calendar.challenge"), 18, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ColW - 30f, 28f), UiKit.Muted);
            var icon = UiKit.Img("Rule", col, Art.Challenge(c.Rule), new Vector2(0.5f, 1f), new Vector2(0f, y - 30f), new Vector2(64f, 64f));
            icon.preserveAspect = true;
            var rn = Hub.Small(col, L.T("challenge.rule." + rule), 24, new Vector2(0.5f, 1f), new Vector2(0f, y - 96f), new Vector2(ColW - 24f, 34f), UiKit.TextColour);
            rn.fontStyle = FontStyle.Bold;
            Fit(rn, 16);
            Fit(Hub.Small(col, L.T("challenge.versus", c.Rival.Name, GameData.Robot(c.Robot).Name, c.Arena.Name), 18, new Vector2(0.5f, 1f), new Vector2(0f, y - 132f),
                new Vector2(ColW - 30f, 76f), UiKit.TextColour, TextAnchor.UpperCenter), 13);

            // The spotlight brawl
            y = -470f;
            var sl = Hub.Small(col, L.T("calendar.spotlight"), 18, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ColW - 30f, 28f), UiKit.Muted);
            Art.IconBefore(sl, "Icon_trophy", 26f);
            var mn = Hub.Small(col, L.T(Art.ModeKey(day.Spotlight)), 24, new Vector2(0.5f, 1f), new Vector2(0f, y - 32f), new Vector2(ColW - 24f, 34f), UiKit.TextColour);
            mn.fontStyle = FontStyle.Bold;
            Fit(mn, 16);
            var bonus = Hub.Small(col, L.T("calendar.spotlight_bonus", EventCalendar.SpotlightPercent), 20, new Vector2(0.5f, 1f), new Vector2(0f, y - 68f), new Vector2(ColW - 24f, 30f), UiKit.Hazard);
            bonus.fontStyle = FontStyle.Bold;
            Fit(bonus, 14);
            Fit(Hub.Small(col, L.T("calendar.first_pays", FirstCoins(day.Spotlight) + EventCalendar.SpotlightCoins(FirstCoins(day.Spotlight))), 18, new Vector2(0.5f, 1f),
                new Vector2(0f, y - 100f), new Vector2(ColW - 24f, 28f), UiKit.TextColour), 13);

            if (!today)
            {
                // When it comes
                long wait = DailyChallenge.SecondsLeft(LocalPlayer.Now) + (index - 1) * DailyRewards.SecondsPerDay;
                var when = Hub.Small(col, index == 1 ? L.T("calendar.starts_in", Hub.Time((int)wait)) : L.T("calendar.in_days", index), 20, new Vector2(0.5f, 0f),
                    new Vector2(0f, 40f), new Vector2(ColW - 24f, 34f), UiKit.Muted);
                Art.IconBefore(when, "Icon_repair-clock", 30f);
                Fit(when, 14);
                return;
            }
            // Today's column plays: the challenge, or the brawl in the spotlight
            var cb = UiKit.MakeButton("PlayChallenge", col, "calendar.play_challenge", () => GameFlow.Instance.Versus(GameFlow.Instance.ChallengeSetup(), MatchMode.Practice),
                new Vector2(0.5f, 0f), new Vector2(0f, 86f), new Vector2(ColW - 22f, 66f), primary: false);
            OneLine(cb);
            var sb = UiKit.MakeButton("PlaySpotlight", col, "calendar.play_spotlight", () => PlayBrawl(day.Spotlight),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(ColW - 22f, 66f), "Icon_play", primary: true);
            OneLine(sb);
        }

        static long FirstCoins(MatchMode m) => m switch
        {
            MatchMode.Rumble => IronClash.Core.Combat.Rumble.FirstCoins,
            MatchMode.Hill => IronClash.Core.Combat.Hill.FirstCoins,
            MatchMode.PushOut => IronClash.Core.Combat.PushOut.FirstCoins,
            MatchMode.TeamBrawl => IronClash.Core.Combat.TeamBrawl.WinCoins,
            _ => IronClash.Core.Combat.Meltdown.FirstCoins,
        };

        static void PlayBrawl(MatchMode m)
        {
            var flow = GameFlow.Instance;
            if (!flow.ReadyForCompetitive()) return;
            flow.Versus(m switch
            {
                MatchMode.Rumble => flow.RumbleSetup(),
                MatchMode.Hill => flow.HillSetup(),
                MatchMode.PushOut => flow.PushSetup(),
                MatchMode.TeamBrawl => flow.TeamSetup(),
                _ => flow.MeltdownSetup(),
            }, m);
        }

        static void OneLine(Component button)
        {
            var t = button.GetComponentInChildren<Text>();
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = 15;
            t.verticalOverflow = VerticalWrapMode.Truncate;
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
