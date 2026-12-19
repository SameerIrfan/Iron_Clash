using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Development check run by autoplay after each screen it photographs: finds text that is out of place. It measures
    /// the ink each label actually draws (the text generator's glyphs, not its box) and logs labels whose ink is cut off,
    /// spills out of their own box or the plate behind them, leaves the screen, or lands on another label.
    /// Lines start "[TextAudit]" so a log can be searched.
    /// </summary>
    public static class TextAudit
    {
        const float Slack = 4f; // screen pixels at 1080p of overhang that reads as fine (glyph bearings, outlines)

        struct Ink { public Text T; public Rect R; public Rect Clip; public string Path; }

        public static int Run(string where)
        {
            Canvas.ForceUpdateCanvases(); // text changed this frame is measured as it will be drawn, not as it was
            var found = new List<Ink>();
            float px = Screen.height / 1080f;
            float slack = Slack * px;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            int problems = 0;
            var log = new StringBuilder();

            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!Visible(t)) continue;
                if (t.transform.parent != null && t.transform.parent.name == "DamageNumbers") continue; // floating hit numbers drift over everything by design
                var gen = t.cachedTextGenerator;
                if (gen == null || gen.vertexCount == 0) continue;
                Rect ink = InkRect(t, gen);
                if (ink.width <= 0f) continue;
                Rect clip = ClipRect(t);
                if (!clip.Overlaps(ink)) continue; // scrolled out of its list
                string path = PathOf(t.transform);
                string text = Short(t.text);

                // Cut off: fewer characters drawn than the text has (truncated by the box)
                int want = Visible(t.text, t.supportRichText);
                if (gen.characterCountVisible < want)
                    Report(log, ref problems, where, path, text, $"cut off ({gen.characterCountVisible}/{want} characters shown)");

                var box = ScreenRect(t.rectTransform);
                if (Spills(ink, box, slack))
                    Report(log, ref problems, where, path, text, $"spills out of its box by {Overhang(ink, box) / px:0} px");

                // The plate it sits on: the nearest parent with a picture or colour
                var plate = PlateOf(t);
                if (plate != null && Spills(ink, ScreenRect(plate.rectTransform), slack))
                    Report(log, ref problems, where, path, text, $"spills off '{plate.name}' by {Overhang(ink, ScreenRect(plate.rectTransform)) / px:0} px");

                if (Spills(ink, screen, 0f) && clip == screen)
                    Report(log, ref problems, where, path, text, "goes off the screen");

                found.Add(new Ink { T = t, R = Clipped(ink, clip), Clip = clip, Path = path });
            }

            // Labels drawn over each other
            for (int i = 0; i < found.Count; i++)
                for (int j = i + 1; j < found.Count; j++)
                {
                    var a = found[i].R; var b = found[j].R;
                    float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (w <= slack || h <= slack) continue;
                    if (Covered(found[i].T, found[j].T)) continue;
                    Report(log, ref problems, where, found[i].Path, Short(found[i].T.text), $"overlaps '{Short(found[j].T.text)}' ({found[j].Path}) by {w / px:0} x {h / px:0} px");
                }

            if (problems > 0) Debug.Log(log.ToString().TrimEnd());
            else Debug.Log($"[TextAudit] {where}: all {found.Count} labels in place");
            return problems;
        }

        static void Report(StringBuilder log, ref int problems, string where, string path, string text, string what)
        {
            problems++;
            log.Append("[TextAudit] ").Append(where).Append(": '").Append(text).Append("' ").Append(what).Append("  @ ").Append(path).Append('\n');
        }

        static bool Visible(Text t)
        {
            if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.canvas == null || !t.canvas.isActiveAndEnabled) return false;
            if (t.color.a < 0.05f || t.canvasRenderer.GetInheritedAlpha() < 0.05f || t.canvasRenderer.cull) return false;
            var root = t.canvas.rootCanvas;
            return root != null && root.isActiveAndEnabled && root.renderMode == RenderMode.ScreenSpaceOverlay;
        }

        /// <summary>The screen rectangle the glyphs cover.</summary>
        static Rect InkRect(Text t, TextGenerator gen)
        {
            var verts = gen.verts;
            float unit = 1f / Mathf.Max(0.0001f, t.pixelsPerUnit);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            int count = verts.Count;
            for (int q = 0; q + 3 < count; q += 4)
            {
                // Skip empty quads (spaces, rich-text tags)
                var p0 = verts[q].position; var p2 = verts[q + 2].position;
                if (Mathf.Abs(p2.x - p0.x) < 0.01f || Mathf.Abs(p2.y - p0.y) < 0.01f) continue;
                for (int k = 0; k < 4; k++)
                {
                    var w = (Vector2)RectTransformUtility.WorldToScreenPoint(null, t.transform.TransformPoint(verts[q + k].position * unit));
                    min = Vector2.Min(min, w);
                    max = Vector2.Max(max, w);
                }
            }
            return min.x > max.x ? Rect.zero : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static readonly Vector3[] Corners = new Vector3[4];
        static Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(Corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(null, Corners[0]), b = RectTransformUtility.WorldToScreenPoint(null, Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>The area a scrolling list or mask lets this label show in; the whole screen otherwise.</summary>
        static Rect ClipRect(Text t)
        {
            var r = new Rect(0f, 0f, Screen.width, Screen.height);
            for (var p = t.transform.parent; p != null; p = p.parent)
                if (p.GetComponent<RectMask2D>() != null || p.GetComponent<Mask>() != null)
                    r = Clipped(r, ScreenRect((RectTransform)p));
            return r;
        }

        static Rect Clipped(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));

        static bool Spills(Rect ink, Rect box, float slack) =>
            ink.xMin < box.xMin - slack || ink.xMax > box.xMax + slack || ink.yMin < box.yMin - slack || ink.yMax > box.yMax + slack;

        static float Overhang(Rect ink, Rect box) =>
            Mathf.Max(Mathf.Max(box.xMin - ink.xMin, ink.xMax - box.xMax), Mathf.Max(box.yMin - ink.yMin, ink.yMax - box.yMax));

        /// <summary>The nearest parent drawn behind the label (a card, plate or button), if any.</summary>
        static Graphic PlateOf(Text t)
        {
            for (var p = t.transform.parent; p != null; p = p.parent)
            {
                if (p.GetComponent<RectMask2D>() != null || p.GetComponent<Mask>() != null) return null; // a scrolling list: its window clips
                var g = p.GetComponent<Image>();
                if (g == null || !g.enabled) continue;
                if (g.color.a < 0.05f) continue;           // a clear hit area, not a plate
                var rt = g.rectTransform;
                if (rt.rect.width >= 1900f && rt.rect.height >= 1000f) return null; // a full-screen backdrop or dimmer
                return g;
            }
            return null;
        }

        /// <summary>True when one of the two labels sits on a plate drawn over the other (a dialog over a screen).</summary>
        static bool Covered(Text a, Text b)
        {
            var ca = a.canvas.rootCanvas; var cb = b.canvas.rootCanvas;
            if (ca == cb) return CoveredInCanvas(a, b);
            // A dimmer or panel on the upper canvas hides the lower one's label
            var top = ca.sortingOrder >= cb.sortingOrder ? ca : cb;
            var under = top == ca ? b : a;
            var at = RectTransformUtility.WorldToScreenPoint(null, under.rectTransform.TransformPoint(under.rectTransform.rect.center));
            foreach (var g in top.GetComponentsInChildren<Image>())
                if (g.isActiveAndEnabled && g.color.a > 0.5f && (g.sprite != null || g.raycastTarget) && RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, at, null)) return true;
            return false;
        }

        /// <summary>Same canvas: the label drawn later hides the other if a solid plate of its own lies over the spot.</summary>
        static bool CoveredInCanvas(Text a, Text b)
        {
            bool aLater = DrawnAfter(a.transform, b.transform);
            var top = aLater ? a : b;
            var under = aLater ? b : a;
            var at = RectTransformUtility.WorldToScreenPoint(null, under.rectTransform.TransformPoint(under.rectTransform.rect.center));
            // Any solid plate drawn after the lower label, over its spot, that is not behind it (one of its parents)
            foreach (var g in under.canvas.rootCanvas.GetComponentsInChildren<Image>())
            {
                if (!g.isActiveAndEnabled || g.color.a < 0.5f || (g.sprite == null && !g.raycastTarget)) continue;
                if (under.transform.IsChildOf(g.transform) || !DrawnAfter(g.transform, under.transform)) continue;
                if (top.transform.IsChildOf(g.transform) || DrawnAfter(top.transform, g.transform))
                    if (RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, at, null)) return true;
            }
            return false;
        }

        static readonly List<int> PathA = new List<int>(), PathB = new List<int>();
        static bool DrawnAfter(Transform a, Transform b)
        {
            Order(a, PathA); Order(b, PathB);
            for (int i = 0; i < Mathf.Min(PathA.Count, PathB.Count); i++)
                if (PathA[i] != PathB[i]) return PathA[i] > PathB[i];
            return PathA.Count > PathB.Count;
        }

        static void Order(Transform t, List<int> path)
        {
            path.Clear();
            for (; t != null; t = t.parent) path.Insert(0, t.GetSiblingIndex());
        }

        static int Visible(string s, bool rich)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (rich && c == '<') { int close = s.IndexOf('>', i); if (close > i && LooksLikeTag(s, i, close)) { i = close; continue; } }
                if (!char.IsWhiteSpace(c)) n++;
            }
            return n;
        }

        static bool LooksLikeTag(string s, int open, int close)
        {
            string inner = s.Substring(open + 1, close - open - 1).TrimStart('/');
            return inner.StartsWith("b") || inner.StartsWith("i") || inner.StartsWith("size") || inner.StartsWith("color") || inner.StartsWith("material") || inner.StartsWith("quad");
        }

        static string Short(string s)
        {
            s = s.Replace('\n', ' ');
            return s.Length > 40 ? s.Substring(0, 37) + "..." : s;
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            int depth = 0;
            for (var p = t.parent; p != null && depth < 4; p = p.parent, depth++) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}
