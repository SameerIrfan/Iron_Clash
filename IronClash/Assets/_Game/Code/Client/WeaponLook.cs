using System.Collections.Generic;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// How an add-on weapon shows its tier (workflow 3.3: trim colour, extra plating, glowing accents). The model carries
    /// the extra hardware of every tier as TIER_1 (Uncommon), TIER_2 (Rare) and TIER_3 (Epic); a weapon shows its own
    /// tier's and every lower one's. The painted trim (M_Hazard) and the tier lights (M_Glow_white) change too. The colours
    /// stay away from the rarity frames' (UI only) and the two corner colours (ArtBible 3). Legendary and Mythic, after
    /// launch, use the Epic look until they get their own.
    /// </summary>
    public static class WeaponLook
    {
        readonly struct Trim
        {
            public readonly Color Colour, Glow;
            public readonly float Metallic, Smoothness;

            public Trim(Color colour, float metallic, float smoothness, Color glow)
            {
                Colour = colour;
                Metallic = metallic;
                Smoothness = smoothness;
                Glow = glow;
            }
        }

        // Index by tier; Common keeps the model's own hazard yellow
        static readonly Trim[] Trims =
        {
            default,
            new Trim(new Color(0.80f, 0.80f, 0.77f), 0.0f, 0.45f, Color.white),                   // Uncommon: white paint
            new Trim(new Color(0.40f, 0.41f, 0.43f), 0.45f, 0.6f, Color.white),                   // Rare: brushed steel, white lights
            new Trim(new Color(0.055f, 0.055f, 0.065f), 0.85f, 0.8f, new Color(1f, 0.72f, 0f)),   // Epic: black chrome, yellow lights
        };

        static readonly Dictionary<(Material, int), Material> Made = new Dictionary<(Material, int), Material>();

        public static void Apply(GameObject weapon, Tier tier)
        {
            int t = Mathf.Clamp((int)tier, 0, Trims.Length - 1);
            Transform move = null;
            var parts = new List<Transform>();
            foreach (var c in weapon.GetComponentsInChildren<Transform>(true))
            {
                if (c.name == "MOVE") move = c;
                else if (c.name.StartsWith("TIER_")) parts.Add(c);
            }
            foreach (var p in parts)
            {
                bool shown = p.name[5] - '0' <= t;
                if (!shown) { p.gameObject.SetActive(false); continue; }
                if (p.name.EndsWith("_MOVE") && move != null) p.SetParent(move, true); // rides on the swinging or jabbing part
            }
            if (t == 0) return;
            foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool trim = mats[i].name.StartsWith("M_Hazard"), glow = mats[i].name.StartsWith("M_Glow_white");
                    if (!trim && !glow) continue;
                    mats[i] = Variant(mats[i], t, glow);
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>One shared copy of a material per tier, so equal weapons still batch together.</summary>
        static Material Variant(Material source, int tier, bool glow)
        {
            if (Made.TryGetValue((source, tier), out var m) && m != null) return m;
            var look = Trims[tier];
            m = new Material(source) { name = source.name };
            if (glow)
            {
                m.SetColor("_BaseColor", look.Glow);
                m.SetColor("_EmissionColor", look.Glow * 2.2f);
            }
            else
            {
                m.SetColor("_BaseColor", look.Colour);
                m.SetFloat("_Metallic", look.Metallic);
                m.SetFloat("_Smoothness", look.Smoothness);
            }
            Made[(source, tier)] = m;
            return m;
        }
    }
}
