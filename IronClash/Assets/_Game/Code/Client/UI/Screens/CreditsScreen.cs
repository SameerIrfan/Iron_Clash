using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Credits and licences (Settings > About): Resources/Legal/Credits.txt, made by ArtSource/tools/make_credits.py, in a
    /// list to scroll. Licences stay in their own language, so this text is not in the string tables.
    /// </summary>
    public sealed class CreditsScreen : UiScreen
    {
        public override string Background => "Bg_title";

        const float Width = 1330f;

        public ScrollRect List { get; private set; }

        public override void Build()
        {
            var panel = UiKit.Panel("Panel", Root, Centre, new Vector2(0f, -50f), new Vector2(1500f, 820f)).rectTransform;
            var title = UiKit.Label("Title", panel, "settings.credits", 46, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -40f), new Vector2(1300f, 64f));
            title.fontStyle = FontStyle.Bold;

            var window = UiKit.Img("Window", panel, null, TopLeft, new Vector2(60f, -125f), new Vector2(1380f, 650f), raycast: true);
            window.color = new Color(0f, 0f, 0f, 0.25f); // also what a drag takes hold of
            window.gameObject.AddComponent<RectMask2D>();
            var content = UiKit.Rect("Content", window.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(1380f, 0f));
            var stack = content.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(25, 25, 10, 30);
            stack.spacing = 14f;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var text = Resources.Load<TextAsset>("Legal/Credits");
            if (text != null)
                foreach (string paragraph in text.text.Replace("\r", "").Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    bool heading = paragraph.StartsWith("# ");
                    var t = UiKit.Label("Text", content, null, heading ? 32 : 22, TextAnchor.UpperLeft, TopLeft, Vector2.zero, new Vector2(Width, 0f));
                    t.supportRichText = false; // licences hold < and >
                    t.text = heading ? "\n" + paragraph.Substring(2) : paragraph.TrimEnd('\n');
                    t.color = heading ? UiKit.Hazard : UiKit.TextColour;
                    if (heading) t.fontStyle = FontStyle.Bold;
                }

            List = window.gameObject.AddComponent<ScrollRect>();
            List.content = content;
            List.horizontal = false;
            List.movementType = ScrollRect.MovementType.Clamped;
            List.scrollSensitivity = 60f;
        }
    }
}
