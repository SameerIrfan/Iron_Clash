using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client.UI
{
    /// <summary>
    /// A dodge course's plan for its card (README 7j), drawn from the course and the arena themselves so it can never be out of
    /// date: the floor, the spikes along its walls, the hazards on it in their own colours, the way round and the gates.
    /// </summary>
    static class CoursePlan
    {
        const int Size = 336;
        static readonly Color Floor = new Color(0.16f, 0.17f, 0.19f), Rim = new Color(0.42f, 0.44f, 0.48f), Spikes = new Color(0.36f, 0.15f, 0.12f),
            Blades = new Color(0.80f, 0.26f, 0.18f), Flame = new Color(0.95f, 0.45f, 0.10f), Live = new Color(0.25f, 0.62f, 0.95f), Pit = new Color(0.03f, 0.03f, 0.04f), Gate = new Color(1f, 0.82f, 0.2f);
        static readonly Dictionary<string, Texture2D> Made = new Dictionary<string, Texture2D>();

        public static Texture2D Of(ArenaDef arena)
        {
            if (Made.TryGetValue(arena.Id, out var tex) && tex != null) return tex;
            var gates = DodgeCourse.GatesIn(arena);
            float across = arena.HalfSize * 2.1f, px = across / Size; // metres a pixel
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vec2((x + 0.5f) * px - across * 0.5f, (y + 0.5f) * px - across * 0.5f);
                    float wall = arena.EdgeDistance(p) - arena.HalfSize; // below 0: on the floor
                    var c = Floor;
                    foreach (var h in arena.Hazards)
                    {
                        float d = Outside(h, p, wall);
                        var tint = h.Type == HazardType.EdgeSpikes ? Spikes : h.Type == HazardType.FlameVent ? Flame : h.Type == HazardType.ElectricZone ? Live : h.Type == HazardType.Pit ? Pit : Blades;
                        if (h.Type != HazardType.EdgeSpikes) c = Color.Lerp(c, tint, 0.55f * In(d, px));
                        else c = Color.Lerp(c, tint, In(d, px));
                        if (h.Type != HazardType.EdgeSpikes) c = Color.Lerp(c, tint, In(Mathf.Abs(d) - 0.09f, px)); // its outline
                    }
                    // The way round, then the gates over it
                    float way = float.MaxValue, ring = float.MaxValue;
                    for (int i = 0; i < gates.Length; i++)
                    {
                        way = Mathf.Min(way, ToLine(p, gates[i], gates[(i + 1) % gates.Length]));
                        ring = Mathf.Min(ring, Mathf.Abs(Vec2.Distance(p, gates[i]) - 0.8f));
                    }
                    c = Color.Lerp(c, Gate, 0.45f * In(way - 0.07f, px));
                    c = Color.Lerp(c, Gate, In(ring - 0.16f, px));
                    c = Color.Lerp(c, Rim, In(Mathf.Abs(wall + 0.12f) - 0.14f, px));
                    c.a = In(wall, px);
                    pixels[y * Size + x] = c;
                }
            tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "CoursePlan_" + arena.Id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return Made[arena.Id] = tex;
        }

        /// <summary>1 inside, 0 outside, soft over a pixel and a half.</summary>
        static float In(float distance, float px) => Mathf.Clamp01(0.5f - distance / (1.5f * px));

        /// <summary>How far a point is outside a hazard (below 0: inside it).</summary>
        static float Outside(HazardDef h, Vec2 p, float wall)
        {
            switch (h.Shape)
            {
                case HazardShape.EdgeBand: return -h.HalfExtents.X - wall;
                case HazardShape.Rect: return Mathf.Max(Mathf.Abs(p.X - h.Center.X) - h.HalfExtents.X, Mathf.Abs(p.Y - h.Center.Y) - h.HalfExtents.Y);
                default: return Vec2.Distance(p, h.Center) - h.Radius;
            }
        }

        static float ToLine(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vec2.Dot(p - a, ab) / Mathf.Max(ab.LengthSq, 1e-6f));
            return Vec2.Distance(p, a + ab * t);
        }
    }
}
