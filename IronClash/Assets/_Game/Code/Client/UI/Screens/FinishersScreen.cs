using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Finishing moves (README.md, Appendix A, 7d): every weapon's two finishing moves, the Final Blows still needed to
    /// earn the second, and, once it is earned, which one plays (or both, taking turns). Reached from the Profile.
    /// </summary>
    public sealed class FinishersScreen : UiScreen
    {
        public override string Background => "Bg_crew";

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "finishers.title");
            var records = LocalPlayer.Data.Finishers;
            int total = Finishers.Weapons.Count;
            Hub.Small(Root, L.T("finishers.summary", Finishers.UnlockedCount(records), total), 26, TopRight, new Vector2(-60f, -128f),
                new Vector2(900f, 50f), UiKit.Hazard, TextAnchor.MiddleRight);
            Hub.Small(Root, L.T("finishers.intro", Finishers.UnlockAt), 22, TopLeft, new Vector2(60f, -190f), new Vector2(1800f, 36f), UiKit.Muted, TextAnchor.MiddleLeft);

            for (int i = 0; i < total; i++)
            {
                var weapon = Finishers.Weapons[i];
                string key = weapon.ToString().ToLowerInvariant();
                int landed = Finishers.Landed(records, weapon);
                bool open = Finishers.Unlocked(records, weapon);
                var pick = open ? Finishers.Of(records, weapon).Pick : FinisherPick.Classic;
                var pos = new Vector2(60f + (i % 4) * 455f, -238f - (i / 4) * 262f);
                var card = Hub.Card(Root, "Weapon" + i, TopLeft, pos, new Vector2(435f, 250f), open, null).rectTransform;

                // The weapon: its add-on picture, or a robot that carries it
                var pic = UiKit.Img("Pic", card, Picture(weapon), TopLeft, new Vector2(14f, -16f), new Vector2(124f, 100f));
                pic.preserveAspect = true;
                var name = Hub.Small(card, WeaponName(weapon), 28, TopLeft, new Vector2(150f, -12f), new Vector2(272f, 40f), UiKit.TextColour, TextAnchor.MiddleLeft);
                name.fontStyle = FontStyle.Bold;
                Fit(name, 20);

                // The two moves: the ones that play are in yellow
                bool first = pick != FinisherPick.Second, second = open && pick != FinisherPick.Classic;
                Move(card, "1", L.T("finisher." + key), first ? UiKit.Hazard : UiKit.TextColour, new Vector2(150f, -56f));
                var two = Move(card, "2", L.T("finisher2." + key), !open ? UiKit.Muted : second ? UiKit.Hazard : UiKit.TextColour, new Vector2(150f, -92f));
                if (!open)
                {
                    var lockIcon = UiKit.Img("Lock", card, "Icon_lock", TopLeft, new Vector2(394f, -96f), new Vector2(26f, 26f));
                    lockIcon.preserveAspect = true;
                    lockIcon.color = UiKit.Muted;
                    two.rectTransform.sizeDelta -= new Vector2(34f, 0f);
                }

                if (open)
                {
                    // Which plays: both in turn, the first or the second
                    Hub.Small(card, L.T("finishers.landed", landed.ToString("N0")), 20, TopLeft, new Vector2(18f, -128f), new Vector2(400f, 32f), UiKit.Muted, TextAnchor.MiddleLeft);
                    var picks = new[] { FinisherPick.Both, FinisherPick.Classic, FinisherPick.Second };
                    for (int k = 0; k < picks.Length; k++)
                    {
                        var p = picks[k];
                        Choice(card, L.T("finishers.pick." + p.ToString().ToLowerInvariant()), p == pick,
                            () => { LocalPlayer.ChooseFinisher(weapon, p); Build(); }, new Vector2(14f + k * 138f, -168f), new Vector2(131f, 66f));
                    }
                }
                else
                {
                    // How far to the second move
                    Hub.Small(card, L.T("finishers.progress", landed, Finishers.UnlockAt), 22, TopLeft, new Vector2(18f, -140f), new Vector2(400f, 34f),
                        UiKit.TextColour, TextAnchor.MiddleLeft);
                    var bar = UiKit.Img("Bar", card, null, TopLeft, new Vector2(18f, -186f), new Vector2(399f, 18f));
                    bar.color = new Color(0f, 0f, 0f, 0.5f);
                    float k = Mathf.Clamp01(landed / (float)Finishers.UnlockAt);
                    if (k > 0f) UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(399f * k, 18f)).color = UiKit.Hazard;
                }
            }
        }

        static Text Move(RectTransform card, string number, string text, Color colour, Vector2 at)
        {
            Hub.Small(card, number, 20, TopLeft, at, new Vector2(24f, 32f), UiKit.Muted, TextAnchor.MiddleLeft);
            var t = Hub.Small(card, text, 22, TopLeft, at + new Vector2(26f, 0f), new Vector2(246f, 32f), colour, TextAnchor.MiddleLeft);
            t.fontStyle = FontStyle.Bold;
            Fit(t, 15);
            return t;
        }

        static void Fit(Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = t.fontSize;
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            UiKit.Clickable(img, pick);
            var l = UiKit.Label("Text", img.rectTransform, null, 21, TextAnchor.MiddleCenter, Centre, Vector2.zero, size - new Vector2(16f, 8f));
            l.resizeTextForBestFit = true;
            l.resizeTextMinSize = 14;
            l.resizeTextMaxSize = 21;
            l.text = text;
            l.color = on ? UiKit.Hazard : UiKit.TextColour;
        }

        static string WeaponName(WeaponType type)
        {
            try { return GameData.Weapon(type).Name; }
            catch (System.Exception) { return type.ToString(); }
        }

        /// <summary>The add-on's picture, or a robot that carries the weapon as its own.</summary>
        internal static string Picture(WeaponType weapon)
        {
            var addOn = GameData.AllAddOns().FirstOrDefault(a => a.Kind == AddOnKind.Weapon && a.Weapon.Type == weapon);
            if (addOn != null) return Art.AddOn(addOn);
            var robot = GameData.Robots.FirstOrDefault(r => r.BaseWeapon == weapon && r.Base == null);
            return robot != null ? Art.Robot(robot, "red") : null;
        }
    }
}
