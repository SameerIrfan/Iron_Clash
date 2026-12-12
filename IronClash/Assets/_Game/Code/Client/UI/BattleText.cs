using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>The colour of a piece of battle lettering.</summary>
    public enum Tone
    {
        /// <summary>Good for you: your trait, your rear hit, the finishing move (yellow to orange, like FIGHT! and PERFECT).</summary>
        Gold,
        /// <summary>Plain hits on the opponent (warm white, like GOOD and EXCELLENT).</summary>
        Cream,
        /// <summary>Done to you (orange-red to deep red).</summary>
        Danger,
        /// <summary>Soaked by a shield (pale to steel blue).</summary>
        Steel,
    }

    /// <summary>
    /// Battle lettering in the look of the HUD banners: chunky slanted brush capitals (Bangers) with a top-to-bottom
    /// colour ramp, a thick near-black outline and a drop shadow. Used for the call-outs and the damage numbers.
    /// </summary>
    public static class BattleText
    {
        static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.Load<Font>("Fonts/Bangers-Regular") ?? UiKit.Font);

        public static (Color top, Color bottom) Colours(Tone tone) => tone switch
        {
            Tone.Gold => (new Color(1f, 0.96f, 0.5f), new Color(0.98f, 0.6f, 0.04f)),
            Tone.Danger => (new Color(1f, 0.66f, 0.52f), new Color(0.86f, 0.08f, 0.06f)),
            Tone.Steel => (new Color(0.86f, 0.96f, 1f), new Color(0.3f, 0.62f, 0.94f)),
            _ => (new Color(1f, 0.99f, 0.95f), new Color(0.88f, 0.81f, 0.68f)),
        };

        /// <summary>Dresses a Text in the banner lettering. <paramref name="outline"/> is the outline width in canvas units.</summary>
        public static BannerLettering Style(Text t, int size, float outline = 3.5f)
        {
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Italic;
            t.color = Color.white; // the colours come from the lettering; the text's own alpha still fades it
            t.supportRichText = false;
            t.raycastTarget = false;
            foreach (var e in t.GetComponents<BaseMeshEffect>()) Object.Destroy(e);
            var l = t.gameObject.AddComponent<BannerLettering>();
            l.Thickness = outline;
            return l;
        }

        public static void SetTone(Text t, Tone tone)
        {
            var l = t.GetComponent<BannerLettering>();
            if (l == null) return;
            (l.Top, l.Bottom) = Colours(tone);
            l.Refresh();
        }
    }

    /// <summary>
    /// Mesh effect for <see cref="BattleText"/>: each letter gets a top-to-bottom colour ramp, then eight outline copies
    /// round it (an even, thick outline; Unity's own Outline only draws four diagonal copies) and one shadow copy.
    /// </summary>
    public sealed class BannerLettering : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;
        public Color OutlineColour = new Color(0.07f, 0.05f, 0.05f, 1f);
        public Color ShadowColour = new Color(0f, 0f, 0f, 0.55f);
        public float Thickness = 3.5f;

        static readonly List<UIVertex> Stream = new List<UIVertex>(), Out = new List<UIVertex>();
        static readonly Vector2[] Ring =
        {
            new Vector2(1f, 0f), new Vector2(0.7071f, 0.7071f), new Vector2(0f, 1f), new Vector2(-0.7071f, 0.7071f),
            new Vector2(-1f, 0f), new Vector2(-0.7071f, -0.7071f), new Vector2(0f, -1f), new Vector2(0.7071f, -0.7071f),
        };

        public void Refresh()
        {
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;

            // The colour ramp, per letter: a Text quad's corners come top-left, top-right, bottom-right, bottom-left
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                var c = (i & 3) < 2 ? Top : Bottom;
                c.a *= v.color.a / 255f;
                v.color = c;
                vh.SetUIVertex(v, i);
            }

            vh.GetUIVertexStream(Stream);
            Out.Clear();
            Copy(new Vector2(Thickness * 1.1f, -Thickness * 1.7f), ShadowColour);
            foreach (var d in Ring) Copy(d * Thickness, OutlineColour);
            Out.AddRange(Stream);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Out);
        }

        void Copy(Vector2 offset, Color colour)
        {
            for (int i = 0; i < Stream.Count; i++)
            {
                var v = Stream[i];
                v.position += (Vector3)offset;
                var c = colour;
                c.a *= v.color.a / 255f;
                v.color = c;
                Out.Add(v);
            }
        }
    }
}
