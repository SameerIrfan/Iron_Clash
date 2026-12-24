using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// The owner's venues (Resources/Venues, from ArtSource/blender/import_owner_arenas.py) keep their own look: each of their
    /// Blender materials becomes a URP Lit material asset in Resources/Venues/Materials, with the owner's maps and settings
    /// (metallic, roughness turned into smoothness, normal strength, glow). ArenaView puts them on the venue by name. Built
    /// whenever the venue's textures or models are imported (ArtImporter), or from the menu.
    /// </summary>
    public static class VenueMaterials
    {
        const string Textures = "Assets/_Game/Resources/Venues/Textures/";
        public const string Folder = "Assets/_Game/Resources/Venues/Materials";
        const string Logo = "Assets/_Game/Resources/UI/Logo.png"; // the owner's venue logo is the game's own

        sealed class Spec
        {
            public string Name, Map, Normal, MetalGloss, Glow;
            /// <summary>Blender's linear colours.</summary>
            public Color Colour = Color.white, Emission = Color.black;
            public float Metallic, Roughness = 0.5f, NormalStrength, GlowStrength;
            public bool Cutout;
        }

        static Spec Painted(string name, float metallic, float roughness) => new Spec
        {
            Name = name, Map = name + ".jpg", Normal = "Normal.jpg", NormalStrength = 0.34f, Metallic = metallic, Roughness = roughness,
        };

        static Spec Lamp(string name, float r, float g, float b, float glow) => new Spec
        {
            // The owner's emission strengths are for Blender's renderer; these are what reads the same under the game's bloom
            Name = name, Colour = new Color(r, g, b), Emission = new Color(r, g, b), GlowStrength = glow,
        };

        static readonly Spec[] Specs =
        {
            new Spec { Name = "Brass", Colour = new Color(0.88f, 0.43f, 0.015f), Metallic = 0.56f, Roughness = 0.34f },
            new Spec { Name = "Copper", Colour = new Color(0.66f, 0.19f, 0.053f), Metallic = 0.56f, Roughness = 0.34f },
            new Spec { Name = "Ceramic", Colour = new Color(0.67f, 0.76f, 0.74f), Metallic = 0.56f, Roughness = 0.34f },
            new Spec { Name = "Green", Colour = new Color(0.11f, 0.24f, 0.2f), Metallic = 0.56f, Roughness = 0.34f },
            new Spec { Name = "Glass", Colour = new Color(0.23f, 0.48f, 0.6f, 0.095f), Metallic = 0.56f, Roughness = 0.34f },
            new Spec { Name = "Audience_Foundry", Map = "Crowd_Foundry.png", Glow = "Crowd_Foundry.png", Emission = Color.white, GlowStrength = 0.72f, Cutout = true },
            new Spec { Name = "Audience_Substation", Map = "Crowd_Substation.png", Glow = "Crowd_Substation.png", Emission = Color.white, GlowStrength = 0.72f, Cutout = true },
            new Spec { Name = "Audience_Scrapheap", Map = "Crowd_Scrapheap.png", Glow = "Crowd_Scrapheap.png", Emission = Color.white, GlowStrength = 0.72f, Cutout = true },
            new Spec { Name = "Audience_Cage", Map = "Crowd_Cage.png", Glow = "Crowd_Cage.png", Emission = Color.white, GlowStrength = 0.72f, Cutout = true },
            Painted("Black", 0.64f, 0.61f),
            Painted("Blue", 0.23f, 0.43f),
            Painted("Caution", 0.64f, 0.43f),
            Painted("Edge", 0.64f, 0.43f),
            Painted("Enamel", 0.23f, 0.43f),
            Painted("Iron", 0.64f, 0.43f),
            Painted("Rim", 0.64f, 0.43f),
            Painted("Stripe", 0.23f, 0.43f),
            // The fighting floor: forged plate, its roughness from the Satin map (baked into the metal-gloss map's alpha)
            new Spec { Name = "Plate", Map = "Forged.jpg", Normal = "Micro.jpg", NormalStrength = 0.91f, MetalGloss = "Plate_MetalGloss.png", Metallic = 0.745f },
            // Furnace Pit's channels of molten metal: dark cracks to orange heat (the owner's colour ramp, baked)
            new Spec { Name = "Molten", Colour = new Color(0.08f, 0.03f, 0.02f), Glow = "Molten_Emission.png", Emission = Color.white, GlowStrength = 2.6f },
            new Spec { Name = "Audience_ScrapYard", Map = "Crowd_ScrapYard.png", Glow = "Crowd_ScrapYard.png", Emission = Color.white, GlowStrength = 0.86f },
            new Spec { Name = "Audience_FurnacePit", Map = "Crowd_FurnacePit.png", Glow = "Crowd_FurnacePit.png", Emission = Color.white, GlowStrength = 0.86f },
            new Spec { Name = "IRON CLASH", Map = Logo, Glow = Logo, Emission = Color.white, GlowStrength = 0.22f, Metallic = 0.23f, Roughness = 0.43f, Cutout = true },
            Lamp("Fire", 1f, 0.088f, 0.004f, 1.6f),
            Lamp("Gold", 1f, 0.47f, 0.01f, 2.2f),
            Lamp("Ice", 0.004f, 0.182f, 1f, 2f),
            Lamp("Lamp", 0.69f, 0.84f, 1f, 4f),
            Lamp("TeamBlue", 0.001f, 0.105f, 1f, 2.2f),
            Lamp("TeamRed", 1f, 0.007f, 0.002f, 2.2f),
            Lamp("Window", 0.17f, 0.281f, 0.439f, 0.55f),
            new Spec { Name = "Visor", Colour = new Color(0.13f, 0.23f, 0.31f), Metallic = 0.65f, Roughness = 0.18f },
        };

        [MenuItem("Iron Clash/Build Venue Materials")]
        public static void Build()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogWarning("[IronClash] URP Lit not found: venue materials not built"); return; }
            Directory.CreateDirectory(Folder);
            int made = 0;
            foreach (var s in Specs)
            {
                string path = $"{Folder}/{s.Name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool fresh = m == null;
                if (fresh) m = new Material(lit);
                else m.shader = lit;
                Apply(m, s);
                if (fresh) { AssetDatabase.CreateAsset(m, path); made++; }
                else EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[IronClash] Venue materials: {Specs.Length} ({made} new)");
        }

        /// <summary>A map from the venue's textures, or any project texture given by its full path.</summary>
        static Texture2D Tex(string file) => string.IsNullOrEmpty(file) ? null
            : AssetDatabase.LoadAssetAtPath<Texture2D>(file.StartsWith("Assets/") ? file : Textures + file);

        static void Apply(Material m, Spec s)
        {
            m.shaderKeywords = new string[0];
            var map = Tex(s.Map);
            m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", map != null ? Color.white : s.Colour.gamma);
            m.SetFloat("_Metallic", s.Metallic);
            m.SetFloat("_Smoothness", 1f - s.Roughness);

            var normal = Tex(s.Normal);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", s.NormalStrength);
            if (normal != null) m.EnableKeyword("_NORMALMAP");

            var gloss = Tex(s.MetalGloss);
            m.SetTexture("_MetallicGlossMap", gloss);
            if (gloss != null)
            {
                // Metallic in red, smoothness in alpha, scaled by _Smoothness
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetFloat("_Smoothness", 1f);
            }

            var glow = Tex(s.Glow);
            bool emissive = s.GlowStrength > 0f;
            m.SetTexture("_EmissionMap", glow);
            m.SetColor("_EmissionColor", emissive ? (s.Emission * s.GlowStrength).gamma : Color.black);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            m.SetFloat("_AlphaClip", s.Cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            if (s.Name == "Glass")
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            else if (s.Cutout)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else
            {
                m.renderQueue = -1;
                m.SetOverrideTag("RenderType", "");
            }
        }
    }
}
