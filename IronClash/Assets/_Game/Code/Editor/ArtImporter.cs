using System.IO;
using UnityEditor;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Pipeline step 6 (export to Unity): fixed import settings for everything the Blender scripts write
    /// into Assets/_Game/Art, and an automatic prefab for each robot under Resources/Robots so the game
    /// can load it by name. Re-running a Blender script updates the prefab with no manual steps.
    /// </summary>
    public sealed class ArtImporter : AssetPostprocessor
    {
        const string ArtRoot = "Assets/_Game/Art/";
        const string RobotArt = "Assets/_Game/Art/Robots/";
        /// <summary>The owner's weapons and shields, one for each robot (import_owner_addons.py), in the robots' own finish.</summary>
        const string AddOnArt = "Assets/_Game/Art/AddOns/";
        /// <summary>The owner's finished venues (import_owner_arenas.py): their own maps and Lit materials (VenueMaterials).</summary>
        const string Venues = "Assets/_Game/Resources/Venues/";
        const string RobotPrefabs = "Assets/_Game/Resources/Robots";

        /// <summary>
        /// HUD and menu art (the owner's art packs, and our own HUD art) imports as crisp UI sprites. Stretchable menu
        /// pieces get their fixed borders from Resources/UI/slices.txt (written by import_expansion_pack.py).
        /// </summary>
        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/_Game/Resources/Textures/T_Wear")) { OnPreprocessTexture_Wear((TextureImporter)assetImporter); return; }
            if (assetPath.StartsWith("Assets/_Game/Resources/Textures/T_Swatch")) { OnPreprocessTexture_Swatches((TextureImporter)assetImporter); return; }
            if (assetPath.StartsWith(Venues + "Textures/")) { OnPreprocessTexture_Venue((TextureImporter)assetImporter); return; }
            if (assetPath.StartsWith("Assets/_Game/Art/AppIcon/"))
            {
                // The build scales these to every icon size
                var icon = (TextureImporter)assetImporter;
                icon.mipmapEnabled = false;
                icon.alphaIsTransparency = true;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.StartsWith("Assets/_Game/Resources/Vfx/"))
            {
                // Flipbook sheets (ArtSource/vfx): clamped so frames do not bleed, compressed for phones
                var vfx = (TextureImporter)assetImporter;
                vfx.textureType = TextureImporterType.Default;
                vfx.wrapMode = TextureWrapMode.Clamp;
                vfx.mipmapEnabled = true;
                vfx.alphaSource = TextureImporterAlphaSource.FromInput;
                vfx.alphaIsTransparency = true;
                vfx.maxTextureSize = assetPath.Contains("_8x8") || assetPath.Contains("_8x4") ? 2048 : 1024;
                if (assetPath.Contains("Sim_Fireball") || assetPath.Contains("Sim_Flame")) vfx.alphaIsTransparency = false; // light already multiplied in
                vfx.npotScale = TextureImporterNPOTScale.None; // a sheet squeezed to a power of two would blur every frame
                vfx.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            if (assetPath.StartsWith("Assets/_Game/Resources/Paint/"))
            {
                // Patterns repeat; the sticker sheet must not
                var paint = (TextureImporter)assetImporter;
                paint.textureType = TextureImporterType.Default;
                paint.wrapMode = assetPath.Contains("/P_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                paint.mipmapEnabled = true;
                paint.alphaIsTransparency = true;
                paint.anisoLevel = 4;
                paint.maxTextureSize = 1024;
                paint.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            bool hud = assetPath.StartsWith("Assets/_Game/Resources/HUD/");
            bool ui = assetPath.StartsWith("Assets/_Game/Resources/UI/");
            if (!hud && !ui) return;
            var t = (TextureImporter)assetImporter;
            if (ui)
            {
                string name = Path.GetFileNameWithoutExtension(assetPath);
                var border = SliceBorder(name);
                if (border.HasValue)
                {
                    var settings = new TextureImporterSettings();
                    t.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect; // required for sliced drawing
                    t.SetTextureSettings(settings);
                    t.spriteBorder = border.Value;
                }
                // Full-screen backgrounds stay sharp at 1080p; everything else is small.
                t.maxTextureSize = name.StartsWith("Bg_") || name == "Logo" ? 2048 : 512;
                // Photographs, not line art: the smaller blocks would double their size for nothing visible
                if (name.StartsWith("Bg_")) t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 100,
                });
            }
            t.textureType = TextureImporterType.Sprite;
            t.spriteImportMode = SpriteImportMode.Single;
            // The robots' pictures are shown from 70 to 700 pixels wide: smaller copies keep the small ones smooth
            bool robot = Path.GetFileName(assetPath).StartsWith(ui ? "Select_" : "Portrait_");
            t.mipmapEnabled = robot;
            t.ignoreMipmapLimit = robot; // sharp at the low graphics level too
            if (robot) t.mipMapBias = -0.5f;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            if (hud) t.maxTextureSize = 2048; // the broadcast pack's player frames are 1220 px wide
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>Border (left, bottom, right, top) for a stretchable sprite, from Resources/UI/slices.txt.</summary>
        static Vector4? SliceBorder(string sprite)
        {
            const string file = "Assets/_Game/Resources/UI/slices.txt";
            if (!File.Exists(file)) return null;
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split(' ');
                if (p.Length == 5 && p[0] == sprite)
                    return new Vector4(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            }
            return null;
        }

        /// <summary>
        /// Every paint-zone material on a model gets the wear-and-damage shader (IronClash/Robot, ArtBible 5). The
        /// everyday wear depends on the kind of model; glow strips never wear and rubber only a little.
        /// </summary>
        public override int GetPostprocessOrder() => 10; // after URP's own FBX material setup (order 2)

        void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            const string shaderPath = "Assets/_Game/Shaders/Robot.shader";
            context.DependsOnSourceAsset(shaderPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null) { Debug.LogWarning($"[IronClash] {shaderPath} not loaded while importing {assetPath}"); return; }
            bool emissive = material.IsKeywordEnabled("_EMISSION");
            var emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
            material.shader = shader; // same-named properties (_BaseColor, _Metallic, _Smoothness) carry over
            material.SetColor("_EmissionColor", emissive ? emission : Color.black);
            material.SetFloat("_Wear", 0.3f);
            material.SetFloat("_WearScale", 2.2f);
            string n = material.name;
            material.SetFloat("_WearStrength", emissive || n.StartsWith("M_Glow") ? 0f : n.StartsWith("M_Rubber") ? 0.35f : 1f);
            if (Finished(assetPath)) ApplySwatch(material);
        }

        /// <summary>
        /// The robots' surfaces (ArtSource/tools/make_swatches.py): the colour sheet is a texture array of 3 x 3 slices, one
        /// a zone (and the owner's red and blue enamel), and the normal map is shared. Both tile across the owner's UVs.
        /// </summary>
        void OnPreprocessTexture_Swatches(TextureImporter t)
        {
            bool normal = assetPath.Contains("Normal");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!normal)
            {
                t.textureShape = TextureImporterShape.Texture2DArray;
                var settings = new TextureImporterSettings();
                t.ReadTextureSettings(settings);
                settings.flipbookColumns = 3;
                settings.flipbookRows = 3;
                t.SetTextureSettings(settings);
            }
            t.wrapMode = TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.maxTextureSize = normal ? 1024 : 4096;
            t.textureCompression = TextureImporterCompression.Compressed;
        }

        /// <summary>
        /// The owner's robot zones (import_owner_robots.py): the slice of T_Swatches each one shows, and its metal and shine
        /// from the owner's file. Glow strips (M_Glow_*) keep the colour and light they come with.
        /// </summary>
        static readonly (string zone, int slice, float metallic, float smoothness)[] Swatches =
        {
            ("M_Black", 0, 0.40f, 0.48f), ("M_Edge", 1, 0.88f, 0.69f), ("M_Primary", 2, 0.32f, 0.48f), ("M_Iron", 3, 0.75f, 0.48f),
            ("M_Rim", 4, 0.85f, 0.64f), ("M_Stripe", 5, 0.32f, 0.48f), ("M_Rubber", 6, 0f, 0.21f),
        };

        static bool Finished(string path) => path.StartsWith(RobotArt) || path.StartsWith(AddOnArt);

        static bool ApplySwatch(Material material)
        {
            foreach (var (zone, slice, metallic, smoothness) in Swatches)
            {
                if (material.name != zone) continue;
                material.SetFloat("_Swatch", slice + 1);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Wear", 0.12f); // the owner's textures carry their own wear
                return true;
            }
            return false;
        }

        /// <summary>Wear masks are data, not colour: linear, tiling, mipmapped.</summary>
        /// <summary>The venue's maps: normal maps as such, the floor's metal-gloss map as data, the rest colour; 2048 at most.</summary>
        void OnPreprocessTexture_Venue(TextureImporter t)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = name == "Normal" || name == "Micro" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = !name.Contains("MetalGloss");
            t.mipmapEnabled = true;
            t.wrapMode = name.StartsWith("Crowd") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.anisoLevel = 8; // the floor is seen at a slant
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.Compressed;
        }

        void OnPreprocessTexture_Wear(TextureImporter t)
        {
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = false;
            t.wrapMode = TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;
            t.maxTextureSize = 512;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>Game audio (ArtSource/audio/build_audio.py): music streams compressed in stereo, effects are mono and start instantly.</summary>
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Game/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter;
            bool music = Path.GetFileName(assetPath).StartsWith("music_");
            a.forceToMono = !music; // effects are mono (panned in game); the music keeps its stereo width
            var s = a.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = 0.6f;
            a.defaultSampleSettings = s;
        }

        void OnPreprocessModel()
        {
            if (assetPath.StartsWith(Venues))
            {
                // Whole venues: the materials are only name tags here (ArenaView swaps in Venues/Materials); nothing merges them
                var v = (ModelImporter)assetImporter;
                v.globalScale = 1f;
                v.useFileScale = true;
                v.importCameras = v.importLights = v.importBlendShapes = v.importVisibility = false;
                v.animationType = ModelImporterAnimationType.None;
                v.importAnimation = false;
                v.generateMeshLods = false;
                v.isReadable = false;
                v.addCollider = false;
                v.meshCompression = ModelImporterMeshCompression.Off; // a 21 m floor shows any rounding as seams
                v.importNormals = ModelImporterNormals.Import;
                v.importTangents = ModelImporterTangents.CalculateMikk;
                v.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                return;
            }
            if (assetPath.StartsWith("Assets/_Game/Resources/Vfx/"))
            {
                // The flying bits of metal: particles read the meshes, and give them their material
                var bits = (ModelImporter)assetImporter;
                bits.globalScale = 1f;
                bits.useFileScale = true;
                bits.importCameras = bits.importLights = bits.importBlendShapes = bits.importVisibility = false;
                bits.animationType = ModelImporterAnimationType.None;
                bits.importAnimation = false;
                bits.isReadable = true;
                bits.addCollider = false;
                bits.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }
            if (!assetPath.StartsWith(ArtRoot)) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1f;
            m.useFileScale = true;
            m.importCameras = false;
            m.importLights = false;
            m.importBlendShapes = false;
            m.importVisibility = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
            m.generateMeshLods = false; // Unity's leave out whole small parts; the models bring their own (DetailBuilder)
            m.isReadable = true; // the game merges the paint zones and the arena's pieces (ZoneBaker)
            m.addCollider = false;
            m.meshCompression = ModelImporterMeshCompression.Medium;
            m.importNormals = ModelImporterNormals.Import;
            if (Finished(assetPath)) m.importTangents = ModelImporterTangents.CalculateMikk; // the swatches' normal map
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        /// <summary>Robots also carry the pieces they break into (Final Blow).</summary>
        void OnPostprocessModel(GameObject model)
        {
            if (assetPath.StartsWith(Venues)) return; // the owner's venues bring no far copies
            DetailBuilder.Build(model);
            if (assetPath.StartsWith(RobotArt)) WreckBuilder.Build(model, context);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (System.Array.Exists(imported, p => p.StartsWith(Venues) && !p.StartsWith(VenueMaterials.Folder))) VenueMaterials.Build();
            foreach (var path in imported)
            {
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                // Robots and their add-ons each get a prefab the game loads by name
                string folder = path.StartsWith(RobotArt) ? RobotPrefabs
                    : path.StartsWith(AddOnArt) ? "Assets/_Game/Resources/AddOns" : null;
                if (folder == null) continue;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) continue;
                Directory.CreateDirectory(folder);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                string prefabPath = $"{folder}/{model.name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);

                if (!path.StartsWith(RobotArt)) continue;
                var socket = model.transform.Find("SOCKET_Primary");
                Debug.Log($"[IronClash] Robot prefab {prefabPath}; SOCKET_Primary local position {(socket ? socket.localPosition.ToString("F3") : "missing")} " +
                          "(expect x≈0, y≈0.9, z≈+0.315: forward is +Z)");
            }
        }

        /// <summary>Prints every robot prefab's hierarchy with local positions (batch-mode check).</summary>
        public static void DumpRobots()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { RobotPrefabs, "Assets/_Game/Resources/AddOns" }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var sb = new System.Text.StringBuilder($"[IronClash] Hierarchy of {go.name}:\n");
                Dump(go.transform, 0, sb);
                Debug.Log(sb.ToString());
            }
        }

        static void Dump(Transform t, int depth, System.Text.StringBuilder sb)
        {
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append("  pos ").Append(t.localPosition.ToString("F3"))
              .Append("  rot ").Append(t.localEulerAngles.ToString("F0")).Append("  scale ").Append(t.localScale.ToString("F2"));
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                sb.Append("  world centre ").Append(t.localToWorldMatrix.MultiplyPoint(mf.sharedMesh.bounds.center).ToString("F2"));
            var mr = t.GetComponent<Renderer>();
            if (mr != null)
                foreach (var m in mr.sharedMaterials)
                    if (m != null) sb.Append("  [").Append(m.name).Append(": ").Append(m.shader.name)
                                     .Append(m.HasProperty("_Wear") ? $" wear {m.GetFloat("_Wear")}/{m.GetFloat("_WearStrength")}" : "").Append(']');
            sb.Append('\n');
            foreach (Transform c in t) Dump(c, depth + 1, sb);
        }

        /// <summary>Re-imports every model under Art (robots and add-ons), e.g. after a shader change.</summary>
        [MenuItem("Iron Clash/Reimport All Art")]
        public static void ReimportAllArt()
        {
            AssetDatabase.ImportAsset(ArtRoot.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        [MenuItem("Iron Clash/Reimport Robot Art")]
        public static void ReimportRobots()
        {
            AssetDatabase.ImportAsset(RobotArt.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
    }
}
