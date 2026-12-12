using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;
using UnityEngine;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The twelve named rivals met in Quick Match: who they are, how they fight, the robots they drive and their paint,
    /// the player's record against each, and the bounty for beating them the first time.
    /// </summary>
    public sealed class RivalsScreen : UiScreen
    {
        public override string Background => "Bg_crew";

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "rivals.title");
            var d = LocalPlayer.Data;
            int beaten = d.Rivals.Count(r => r.Wins > 0 && Rivals.Get(r.Id) != null);
            long earned = d.Rivals.Count(r => r.BountyPaid && Rivals.Get(r.Id) != null) * Rivals.Bounty;
            Hub.Small(Root, L.T("rivals.summary", beaten, Rivals.All.Count, earned.ToString("N0")), 26, TopRight, new Vector2(-60f, -128f),
                new Vector2(900f, 50f), UiKit.Hazard, TextAnchor.MiddleRight);
            Hub.Small(Root, L.T("rivals.intro", Rivals.Bounty), 22, TopLeft, new Vector2(60f, -190f), new Vector2(1800f, 36f), UiKit.Muted, TextAnchor.MiddleLeft);

            for (int i = 0; i < Rivals.All.Count; i++)
            {
                var rival = Rivals.All[i];
                var rec = d.Rivals.FirstOrDefault(r => r.Id == rival.Id);
                bool met = rec != null && rec.Met > 0;
                var pos = new Vector2(60f + (i % 4) * 455f, -238f - (i / 4) * 262f);
                string style = rival.Style.ToString().ToLowerInvariant();
                var card = Hub.Card(Root, "Rival" + i, TopLeft, pos, new Vector2(435f, 250f), d.Nemesis == rival.Id,
                    () => Router.Toast(L.T("rival.style_desc." + style))).rectTransform;

                // Their paint: the trim colour with the pattern colour beside it
                UiKit.Img("Trim", card, null, TopLeft, new Vector2(14f, -14f), new Vector2(12f, 222f)).color = Items.Paint(rival.Paint.SecondaryColor);
                UiKit.Img("Accent", card, null, TopLeft, new Vector2(26f, -14f), new Vector2(6f, 222f)).color = Items.Paint(rival.Paint.AccentColor);

                // Their face, then name and style beside it
                var face = Art.Portrait(card, rival.Id, TopLeft, new Vector2(40f, -14f), 130f);
                if (!met) face.color = new Color(0.62f, 0.64f, 0.68f);
                var name = Hub.Small(card, rival.Name, 30, TopLeft, new Vector2(182f, -12f), new Vector2(240f, 42f), met ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleLeft);
                name.fontStyle = FontStyle.Bold;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 20;
                name.resizeTextMaxSize = 30;
                Hub.Small(card, L.T("rival.style." + style), 21, TopLeft, new Vector2(182f, -52f), new Vector2(240f, 30f), UiKit.Hazard, TextAnchor.MiddleLeft);

                // The two robots they drive
                for (int k = 0; k < rival.Robots.Length; k++)
                {
                    var def = GameData.Robot(rival.Robots[k]);
                    var pic = UiKit.Img("Robot" + k, card, Art.Robot(def, "blue"), TopLeft, new Vector2(178f + k * 72f, -84f), new Vector2(70f, 58f));
                    pic.preserveAspect = true;
                    pic.color = met ? Color.white : new Color(1f, 1f, 1f, 0.6f);
                }
                string robots = string.Join("\n", rival.Robots.Select(id => GameData.Robot(id).Name));
                var drives = Hub.Small(card, robots, 15, TopLeft, new Vector2(326f, -84f), new Vector2(100f, 58f), UiKit.Muted, TextAnchor.MiddleLeft);
                drives.resizeTextForBestFit = true;
                drives.resizeTextMinSize = 11;
                drives.resizeTextMaxSize = 15;

                // What they say, or that they are waiting for a rematch
                bool nemesis = d.Nemesis == rival.Id;
                var line = Hub.Small(card, nemesis ? L.T("rivals.nemesis") : L.T("rival." + rival.Id + ".line"), 19, TopLeft, new Vector2(40f, -150f),
                    new Vector2(382f, 48f), nemesis ? new Color(1f, 0.45f, 0.38f) : UiKit.Muted, TextAnchor.UpperLeft);
                if (!nemesis) line.fontStyle = FontStyle.Italic;

                // Record and bounty along the bottom
                Hub.Small(card, met ? L.T(rec.Draws > 0 ? "rivals.record_draws" : "rivals.record", rec.Wins, rec.Losses, rec.Draws) : L.T("rivals.not_met"), 22, new Vector2(0f, 0f),
                    new Vector2(40f, 14f), new Vector2(250f, 34f), met ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleLeft);
                if (rec != null && rec.BountyPaid)
                    Hub.Small(card, L.T("rivals.bounty_paid"), 20, new Vector2(1f, 0f), new Vector2(-18f, 14f), new Vector2(170f, 34f), UiKit.Muted, TextAnchor.MiddleRight);
                else
                {
                    UiKit.Img("Coin", card, Hub.CurrencyIcon(IronClash.Core.Economy.Currency.Coins), new Vector2(1f, 0f), new Vector2(-96f, 15f), new Vector2(32f, 32f));
                    Hub.Small(card, "+" + Rivals.Bounty, 24, new Vector2(1f, 0f), new Vector2(-18f, 14f), new Vector2(76f, 34f), UiKit.Hazard, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
                }
            }
        }
    }
}
