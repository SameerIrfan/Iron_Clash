using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Scrap Rumble: a small name and health bar floating over every other robot in the arena, in its corner colour, so the
    /// player can tell five opponents apart and see who is nearly done. The one the HUD's frame follows is drawn a little
    /// larger. Nothing shows in a duel: the HUD's two frames say it all there.
    /// </summary>
    public sealed class NameTags : MonoBehaviour
    {
        const float BarWidth = 96f, BarHeight = 9f;

        sealed class Tag
        {
            public RectTransform Root, Fill;
            public Text Name;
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
                _boundTo = null;
                return;
            }
            while (_tags.Count < s.Robots.Length) _tags.Add(Make());
            bool fresh = _boundTo != s;
            _boundTo = s;
            var canvas = _root.GetComponent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f;
            for (int i = 0; i < _tags.Count; i++)
            {
                var tag = _tags[i];
                bool show = i > 0 && i < s.Robots.Length && s.Robots[i].InPlay && !s.Robots[i].Disabled
                            && views[i] != null && views[i].gameObject.activeSelf && s.Phase == MatchPhase.Fighting;
                Vector3 sp = Vector3.zero;
                if (show)
                {
                    sp = _cam.WorldToScreenPoint(views[i].transform.position + Vector3.up * 1.9f);
                    show = sp.z > 0f;
                }
                tag.Root.gameObject.SetActive(show);
                if (!show) continue;
                var r = s.Robots[i];
                if (fresh || tag.Name.text.Length == 0)
                {
                    tag.Name.text = setup?.RivalOf(i)?.Name ?? r.Def.Name;
                    var c = PracticeSession.CornerOf(i);
                    tag.FillImage.color = c;
                    tag.Name.color = Color.Lerp(c, Color.white, 0.55f);
                    tag.Shown = r.HealthFraction;
                }
                tag.Root.anchoredPosition = new Vector2(sp.x * k, sp.y * k);
                tag.Root.localScale = Vector3.one * (i == focus ? 1.15f : 0.9f);
                tag.Shown = Mathf.MoveTowards(tag.Shown, r.HealthFraction, Time.deltaTime * 1.5f);
                tag.Fill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(tag.Shown), BarHeight);
            }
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

            t.Back = UiKit.Img("Bar", t.Root, null, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(BarWidth + 4f, BarHeight + 4f));
            t.Back.color = new Color(0f, 0f, 0f, 0.7f);
            t.FillImage = UiKit.Img("Fill", t.Back.rectTransform, null, new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(BarWidth, BarHeight));
            t.Fill = t.FillImage.rectTransform;
            go.SetActive(false);
            return t;
        }
    }
}
