using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Battle statistics (Ideas.md): damage by weapon, which sides the hits landed on and which sides took them, what the
    /// shields soaked. One fight from the results, or every fight from the Profile. A pop-up over the screen.
    /// </summary>
    public static class BattleStatsPanel
    {
        static readonly Color Dealt = UiKit.Hazard, Took = new Color(1f, 0.45f, 0.38f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        public static void Show(UiRouter router, BattleTally t, string title)
        {
            var p = router.Modal(new Vector2(1560f, 860f));
            var head = UiKit.Label("Title", p, null, 40, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -36f), new Vector2(1100f, 60f));
            head.text = title;
            head.fontStyle = FontStyle.Bold;
            UiKit.MakeButton("Close", p, "common.close", router.CloseModal, new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(260f, 80f), "Icon_close");

            // Left: what did the damage
            float dealt = t.Dealt;
            Heading(p, L.T("stats.dealt"), dealt, new Vector2(60f, -130f));
            var sources = new List<(string name, float amount)>();
            for (int i = 0; i < BattleTally.WeaponCount; i++)
                if (t.ByWeapon[i] >= 0.5f) sources.Add((WeaponName((WeaponType)i), t.ByWeapon[i]));
            if (t.Ramming >= 0.5f) sources.Add((L.T("stats.ramming"), t.Ramming));
            if (t.Burning >= 0.5f) sources.Add((L.T("stats.burning"), t.Burning));
            sources = sources.OrderByDescending(s => s.amount).Take(9).ToList();
            if (sources.Count == 0) Note(p, L.T("stats.none"), new Vector2(60f, -196f));
            for (int i = 0; i < sources.Count; i++)
                Bar(p, sources[i].name, sources[i].amount, dealt, Dealt, new Vector2(60f, -196f - i * 62f));

            // Right: where the hits landed, and where this robot was hit
            float landed = t.DealtTo.Sum();
            Heading(p, L.T("stats.landed"), -1f, new Vector2(840f, -130f));
            for (int z = 0; z < BattleTally.ZoneCount; z++)
                Bar(p, Zone(z), t.DealtTo[z], landed, Dealt, new Vector2(840f, -196f - z * 62f));

            float taken = t.Taken;
            Heading(p, L.T("stats.taken"), taken, new Vector2(840f, -400f));
            var hurt = new List<(string, float)>();
            for (int z = 0; z < BattleTally.ZoneCount; z++) hurt.Add((Zone(z), t.TakenOn[z]));
            if (t.TakenOther >= 0.5f) hurt.Add((L.T("stats.fire_walls"), t.TakenOther));
            if (t.Hazards >= 0.5f) hurt.Add((L.T("stats.hazards"), t.Hazards));
            for (int i = 0; i < hurt.Count; i++)
                Bar(p, hurt[i].Item1, hurt[i].Item2, taken, Took, new Vector2(840f, -466f - i * 62f));

            if (t.Soaked >= 0.5f)
                Note(p, L.T("stats.soaked", t.Soaked.ToString("N0")), new Vector2(840f, -476f - hurt.Count * 62f)).color = UiKit.TextColour;
            // Combos: how many, and the longest chain
            Note(p, t.Combos > 0 ? L.T("stats.combos", t.Combos.ToString("N0"), t.BestCombo) : L.T("stats.combos_none"), new Vector2(60f, -740f)).color = UiKit.TextColour;
            // The lesson in the numbers: rear hits hurt most (GDD 9.1)
            if (landed > 0f)
                Note(p, L.T("stats.rear_share", Mathf.RoundToInt(100f * t.DealtTo[(int)HitZone.Rear] / landed)), new Vector2(60f, -790f));
        }

        static string WeaponName(WeaponType type)
        {
            try { return GameData.Weapon(type).Name; }
            catch (System.Exception) { return type.ToString(); }
        }

        static string Zone(int z)
        {
            string s = L.T("zone." + ((HitZone)z).ToString().ToLowerInvariant());
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        static void Heading(RectTransform p, string text, float total, Vector2 at)
        {
            var h = UiKit.Label("H", p, null, 30, TextAnchor.MiddleLeft, TopLeft, at, new Vector2(500f, 48f));
            h.text = text;
            h.fontStyle = FontStyle.Bold;
            h.color = UiKit.TextColour;
            if (total < 0f) return;
            var v = UiKit.Label("Total", p, null, 30, TextAnchor.MiddleRight, TopLeft, at + new Vector2(460f, 0f), new Vector2(200f, 48f));
            v.text = total.ToString("N0");
            v.fontStyle = FontStyle.Bold;
            v.color = UiKit.Hazard;
        }

        static Text Note(RectTransform p, string text, Vector2 at)
        {
            var n = UiKit.Label("Note", p, null, 24, TextAnchor.MiddleLeft, TopLeft, at, new Vector2(680f, 44f));
            n.text = text;
            n.color = UiKit.Muted;
            n.resizeTextForBestFit = true; // a long note shrinks to fit its row rather than spilling into the next
            n.resizeTextMinSize = 16;
            n.resizeTextMaxSize = n.fontSize;
            n.verticalOverflow = VerticalWrapMode.Truncate;
            return n;
        }

        /// <summary>A name, a bar for its share of the whole, and the amount with the share.</summary>
        static void Bar(RectTransform p, string name, float amount, float whole, Color colour, Vector2 at)
        {
            var label = UiKit.Label("Name", p, null, 24, TextAnchor.MiddleLeft, TopLeft, at, new Vector2(250f, 48f));
            label.text = name;
            label.color = UiKit.Muted;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 24;
            float share = whole > 0f ? Mathf.Clamp01(amount / whole) : 0f;
            var back = UiKit.Img("Bar", p, null, TopLeft, at + new Vector2(260f, -15f), new Vector2(230f, 18f));
            back.color = new Color(0f, 0f, 0f, 0.5f);
            var fill = UiKit.Img("Fill", back.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Mathf.Max(share > 0f ? 4f : 0f, 230f * share), 18f));
            fill.color = colour;
            var v = UiKit.Label("Value", p, null, 24, TextAnchor.MiddleRight, TopLeft, at + new Vector2(500f, 0f), new Vector2(180f, 48f));
            v.text = $"{amount:N0}  ·  {Mathf.RoundToInt(share * 100f)}%";
            v.color = UiKit.TextColour;
        }
    }
}
