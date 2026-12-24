using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Scrap Rumble and King of the Hill: a small name and health bar floating over every other robot in the arena, in its
    /// corner colour, so the player can tell the opponents apart and see who is nearly done. The one the HUD's frame follows
    /// is drawn a little larger. Arrows at the screen's edge point to the hill and the next drop-in spot when they are out of
    /// the picture. Nothing shows in a duel: the HUD's two frames say it all there.
    /// </summary>
    public sealed class NameTags : MonoBehaviour
    {
        const float BarWidth = 96f, BarHeight = 9f;

        sealed class Tag
        {
            public RectTransform Root, Fill;
            public Text Name;
            /// <summary>The robot's mastery badge, just left of its name (none for a Rookie).</summary>
            public Image Badge;
            public Image Back, FillImage;
            public float Shown = 1f;
        }

        Camera _cam;
        RectTransform _root;
        readonly List<Tag> _tags = new List<Tag>();
        MatchState _boundTo;

        public static NameTags Create(Transform parent, Camera cam)
        {
            var root = UiKit.MakeScreen("NameTags", 7, parent);
            var nt = root.gameObject.AddComponent<NameTags>();
            nt._cam = cam;
            nt._root = (RectTransform)root.parent; // the canvas itself, like the damage numbers
            return nt;
        }

        /// <summary>Places the tags for this frame. Null (or a duel) hides them.</summary>
        public void Tick(MatchState s, RobotView[] views, MatchSetup setup, int focus)
        {
            bool on = s != null && s.Rumble != null && !s.IsOver && views != null && _cam != null;
            if (!on)
            {
                foreach (var t in _tags) t.Root.gameObject.SetActive(false);
                Pointers(null, null);
                _boundTo = null;
                return;
            }
            while (_tags.Count < s.Robots.Length) _tags.Add(Make());
            bool fresh = _boundTo != s;
            _boundTo = s;
            var canvas = _root.GetComponent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f;
            _placed.Clear();
            for (int i = 0; i < _tags.Count; i++)
            {
                var tag = _tags[i];
                bool show = i > 0 && i < s.Robots.Length && s.Robots[i].InPlay && !s.Robots[i].Disabled
                            && views[i] != null && views[i].gameObject.activeSelf && s.Phase == MatchPhase.Fighting;
                Vector3 sp = Vector3.zero;
                if (show)
                {
                    sp = _cam.WorldToScreenPoint(views[i].transform.position + Vector3.up * (1.9f * s.Robots[i].Def.Scale)); // over a Titan's head too
                    show = sp.z > 0f;
                }
                tag.Root.gameObject.SetActive(show);
                if (!show) continue;
                var r = s.Robots[i];
                if (fresh || tag.Name.text.Length == 0)
                {
                    tag.Name.text = setup?.RivalOf(i)?.Name ?? r.Def.Name;
                    tag.Badge.sprite = IronClash.Client.UI.Screens.MasteryUi.BadgeSprite(setup?.MasteryOf(i) ?? 0);
                    tag.Badge.enabled = tag.Badge.sprite != null;
                    tag.Badge.rectTransform.anchoredPosition = new Vector2(-Mathf.Min(tag.Name.preferredWidth, 220f) / 2f - 16f, 28f);
                    var c = PracticeSession.CornerOf(i);
                    tag.FillImage.color = c;
                    tag.Name.color = Color.Lerp(c, Color.white, 0.55f);
                    tag.Shown = r.HealthFraction;
                }
                // Kept on the screen: a robot at the arena's edge has its tag pressed against the border, not cut off
                float w = Screen.width * k, h = Screen.height * k;
                tag.Root.anchoredPosition = new Vector2(Mathf.Clamp(sp.x * k, 130f, w - 130f), Mathf.Clamp(sp.y * k, 8f, h - 64f));
                tag.Root.localScale = Vector3.one * (i == focus ? 1.15f : 0.9f);
                tag.Shown = Mathf.MoveTowards(tag.Shown, r.HealthFraction, Time.deltaTime * 1.5f);
                tag.Fill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(tag.Shown), BarHeight);
                _placed.Add(tag.Root);
            }
            Unstack(Screen.width * k, Screen.height * k);
            // A call-out banner, the line in the middle, or the knockouts on the left, take the stage: a tag it covers where it ended up waits until it has gone
            if (BattleOverlay.CalloutOn || Hud.StatusOn || Hud.FeedOn)
                foreach (var t in _placed)
                {
                    var p = t.anchoredPosition;
                    var area = new Rect((p.x - TagHalfWidth) / k, p.y / k, TagHalfWidth * 2f / k, TagTall / k);
                    if (BattleOverlay.CalloutOn && BattleOverlay.CalloutArea.Overlaps(area) || Hud.StatusOn && Hud.StatusArea.Overlaps(area)
                        || Hud.FeedOn && OverFeed(t, p, k)) t.gameObject.SetActive(false);
                }
        }

        /// <summary>A tag over the list of knockouts on the left (by its own name's width, so one beside the list stays).</summary>
        static bool OverFeed(RectTransform tag, Vector2 p, float k)
        {
            var name = tag.GetComponentInChildren<Text>();
            float half = name != null ? Mathf.Min(name.preferredWidth, 220f) * 0.6f + 34f : TagHalfWidth;
            return Hud.FeedArea.Overlaps(new Rect((p.x - half) / k, p.y / k, half * 2f / k, TagTall / k));
        }

        /// <summary>A tag's reach from its anchor (the middle of its bar's foot) at the focus size, 1.15x: the mastery badge
        /// left of a long name, and the name's top.</summary>
        const float TagHalfWidth = 145f, TagTall = 52f;

        /// <summary>
        /// The highest a tag's foot may sit at this x: under the HUD's frames along the top. Beside the clock that is just the
        /// frames; under each side's frame are the wear badges, the opponent's weapon plate and the pause button.
        /// </summary>
        static float Ceiling(float x, float w, float top)
        {
            bool middle = Mathf.Abs(x - w * 0.5f) < 170f + TagHalfWidth; // the clock's frame
            return top - (middle ? 206f : 250f) - TagTall; // the middle: the clock, and the points or team board under it
        }

        readonly List<RectTransform> _placed = new List<RectTransform>();

        /// <summary>
        /// Robots bunched together would print their names over each other: from the lowest tag up, a tag that lands on one
        /// already placed moves up just clear of it; any that end up under the HUD's frames are brought down and stacked
        /// downward from there instead.
        /// </summary>
        void Unstack(float width, float top)
        {
            const float TagW = 210f, TagH = 50f; // the focus tag is drawn at 1.15x
            bool Overlap(Vector2 p, Vector2 q) => Mathf.Abs(p.x - q.x) < TagW && Mathf.Abs(p.y - q.y) < TagH - 0.5f;

            // Upward from the lowest: a tag that lands on one already placed moves up just clear of it. It only ever moves
            // up, and a whisker short of a full tag apart counts as clear (float rounding once made this loop for ever).
            _placed.Sort((a, b) => a.anchoredPosition.y.CompareTo(b.anchoredPosition.y));
            bool over = false;
            for (int i = 1; i < _placed.Count; i++)
            {
                var p = _placed[i].anchoredPosition;
                for (int pass = 0; pass < i; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var q = _placed[j].anchoredPosition;
                        if (Overlap(p, q) && q.y + TagH > p.y) { p.y = q.y + TagH; moved = true; }
                    }
                    if (!moved) break;
                }
                _placed[i].anchoredPosition = p;
                over |= p.y > Ceiling(p.x, width, top);
            }
            if (!over && (_placed.Count == 0 || _placed[0].anchoredPosition.y <= Ceiling(_placed[0].anchoredPosition.x, width, top))) return;

            // Some went past the top (robots off the screen above are pressed against it): there, downward from the highest
            _placed.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            for (int i = 0; i < _placed.Count; i++)
            {
                var p = _placed[i].anchoredPosition;
                p.y = Mathf.Min(p.y, Ceiling(p.x, width, top));
                for (int pass = 0; pass < i; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var q = _placed[j].anchoredPosition;
                        if (Overlap(p, q) && q.y - TagH < p.y) { p.y = q.y - TagH; moved = true; }
                    }
                    if (!moved) break;
                }
                _placed[i].anchoredPosition = p;
            }
        }

        // ---------------------------------------------------------------- pointers

        /// <summary>Something worth knowing about off the picture: where it is, what to call it, and its colour.</summary>
        public readonly struct Pointer
        {
            public readonly Vector3 At;
            public readonly string Label;
            public readonly Color Colour;
            public Pointer(Vector3 at, string label, Color colour) { At = at; Label = label; Colour = colour; }
        }

        sealed class Arrow
        {
            public RectTransform Root, Head;
            public Text Label;
            public Image HeadImage;
        }

        readonly Arrow[] _arrows = new Arrow[2];
        static Sprite _triangle;

        /// <summary>
        /// Arrows pressed against the screen's edge for the hill (King of the Hill) and the next drop-in spot, pointing the
        /// way to them, while they are out of the picture. Null hides one.
        /// </summary>
        public void Pointers(Pointer? hill, Pointer? drop)
        {
            ShowArrow(0, hill);
            ShowArrow(1, drop);
        }

        void ShowArrow(int i, Pointer? p)
        {
            if (_arrows[i] == null)
            {
                if (!p.HasValue) return;
                _arrows[i] = MakeArrow();
            }
            var a = _arrows[i];
            if (!p.HasValue || _cam == null) { a.Root.gameObject.SetActive(false); return; }
            var canvas = _root.GetComponent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f;
            float w = Screen.width * k, h = Screen.height * k;
            var sp = _cam.WorldToScreenPoint(p.Value.At);
            var pos = new Vector2(sp.x * k, sp.y * k);
            if (sp.z < 0f) pos = new Vector2(w, h) - pos; // behind the camera: the other way
            // In the picture (with a margin), nothing to point at
            const float Margin = 40f;
            bool inside = sp.z > 0f && pos.x > Margin && pos.x < w - Margin && pos.y > Margin && pos.y < h - 160f;
            a.Root.gameObject.SetActive(!inside);
            if (inside) return;
            // Along the line from the middle of the screen, stopped at a frame inside the edges (clear of the HUD's top bar)
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            var dir = pos - centre;
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            // Room for the head beyond the label; under the clock's frame in the middle, and lower at the sides, under the
            // wear badges, the opponent's weapon plate and the pause button
            float Reach(float top)
            {
                float left = 150f, right = w - 150f, bottom = 90f;
                float t = float.MaxValue;
                if (dir.x > 0f) t = Mathf.Min(t, (right - centre.x) / dir.x);
                if (dir.x < 0f) t = Mathf.Min(t, (left - centre.x) / dir.x);
                if (dir.y > 0f) t = Mathf.Min(t, (top - centre.y) / dir.y);
                if (dir.y < 0f) t = Mathf.Min(t, (bottom - centre.y) / dir.y);
                return t;
            }
            var spot = centre + dir * Reach(h - 250f); // under the clock and the board below it
            if (Mathf.Abs(spot.x - centre.x) > 170f + 150f && spot.y > h - 300f) spot = centre + dir * Reach(h - 300f);
            // A name tag pressed against the same edge: the arrow stops short of it, further in along its line
            for (int pass = 0; pass < 12 && Vector2.Distance(spot, centre) > 120f; pass++)
            {
                bool clear = true;
                foreach (var t in _placed)
                    if (t.gameObject.activeSelf && Mathf.Abs(t.anchoredPosition.x - spot.x) < TagHalfWidth + 110f
                        && spot.y + 40f > t.anchoredPosition.y && spot.y - 40f < t.anchoredPosition.y + TagTall) { clear = false; break; }
                if (clear) break;
                spot -= dir.normalized * 30f;
            }
            a.Root.anchoredPosition = spot;
            // Under a call-out banner it waits until the banner has gone
            if (BattleOverlay.CalloutOn)
            {
                var at = a.Root.anchoredPosition / k;
                if (BattleOverlay.CalloutArea.Overlaps(new Rect(at.x - 150f / k, at.y - 40f / k, 300f / k, 80f / k))) { a.Root.gameObject.SetActive(false); return; }
            }
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            a.Head.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            a.HeadImage.color = p.Value.Colour;
            a.Label.text = p.Value.Label;
            // The head sits just outside the label's box, on the side it points to
            var n = dir.normalized;
            float halfW = Mathf.Min(a.Label.preferredWidth, 200f) * 0.5f + 20f, halfH = 18f + 18f;
            float reach = Mathf.Min(Mathf.Abs(n.x) > 1e-3f ? halfW / Mathf.Abs(n.x) : float.MaxValue, Mathf.Abs(n.y) > 1e-3f ? halfH / Mathf.Abs(n.y) : float.MaxValue);
            a.Head.anchoredPosition = n * reach;
            a.Label.color = Color.Lerp(p.Value.Colour, Color.white, 0.45f);
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
            a.Head.localScale = new Vector3(pulse, pulse, 1f);
        }

        Arrow MakeArrow()
        {
            var a = new Arrow();
            var go = new GameObject("Pointer", typeof(RectTransform));
            a.Root = (RectTransform)go.transform;
            a.Root.SetParent(_root, false);
            a.Root.anchorMin = a.Root.anchorMax = Vector2.zero;
            a.Root.sizeDelta = new Vector2(160f, 40f);
            a.Label = UiKit.Label("Label", a.Root, null, 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 36f));
            a.Label.fontStyle = FontStyle.Bold;
            a.Label.raycastTarget = false;
            a.Label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            var head = new GameObject("Head", typeof(RectTransform), typeof(Image));
            a.Head = (RectTransform)head.transform;
            a.Head.SetParent(a.Root, false);
            a.Head.sizeDelta = new Vector2(34f, 30f);
            a.HeadImage = head.GetComponent<Image>();
            a.HeadImage.sprite = Triangle();
            a.HeadImage.raycastTarget = false;
            head.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            go.SetActive(false);
            return a;
        }

        /// <summary>A white triangle pointing up, made once.</summary>
        static Sprite Triangle()
        {
            if (_triangle != null) return _triangle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "PointerHead", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Apex at the top middle, base along the bottom; a soft edge a pixel wide
                    float fy = (y + 0.5f) / n, fx = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f;
                    float inside = (1f - fy) - fx; // > 0 inside
                    float alpha = Mathf.Clamp01(inside * n * 0.5f + 0.5f) * Mathf.Clamp01(fy * n);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _triangle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _triangle;
        }

        Tag Make()
        {
            var t = new Tag();
            var go = new GameObject("Tag", typeof(RectTransform));
            t.Root = (RectTransform)go.transform;
            t.Root.SetParent(_root, false);
            t.Root.anchorMin = t.Root.anchorMax = Vector2.zero;
            t.Root.pivot = new Vector2(0.5f, 0f);
            t.Root.sizeDelta = new Vector2(200f, 44f);

            t.Name = UiKit.Label("Name", t.Root, null, 22, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(220f, 30f));
            t.Name.fontStyle = FontStyle.Bold;
            t.Name.raycastTarget = false;
            t.Name.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            t.Badge = UiKit.Img("Mastery", t.Root, null, new Vector2(0.5f, 0f), new Vector2(-120f, 28f), new Vector2(30f, 30f));
            t.Badge.preserveAspect = true;
            t.Badge.raycastTarget = false;
            t.Badge.enabled = false;

            t.Back = UiKit.Img("Bar", t.Root, null, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(BarWidth + 4f, BarHeight + 4f));
            t.Back.color = new Color(0f, 0f, 0f, 0.7f);
            t.FillImage = UiKit.Img("Fill", t.Back.rectTransform, null, new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(BarWidth, BarHeight));
            t.Fill = t.FillImage.rectTransform;
            go.SetActive(false);
            return t;
        }
    }
}
