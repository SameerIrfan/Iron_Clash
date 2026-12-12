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
        const string RobotPrefabs = "Assets/_Game/Resources/Robots";

        /// <summary>
        /// HUD and menu art (the owner's art packs, and our own HUD art) imports as crisp UI sprites. Stretchable menu
        /// pieces get their fixed borders from Resources/UI/slices.txt (written by import_expansion_pack.py).
        /// </summary>
        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/_Game/Resources/Textures/T_Wear")) { OnPreprocessTexture_Wear((TextureImporter)assetImporter); return; }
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
                vfx.maxTextureSize = 1024;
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
            t.mipmapEnabled = false;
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
            if (material.name.StartsWith("M_Glass"))
            {
                // The arena's polycarbonate walls: see-through, scuffed, catching the light (Glass.shader)
                const string glassPath = "Assets/_Game/Shaders/Glass.shader";
                context.DependsOnSourceAsset(glassPath);
                var glass = AssetDatabase.LoadAssetAtPath<Shader>(glassPath);
                if (glass != null) { material.shader = glass; return; }
            }
            const string shaderPath = "Assets/_Game/Shaders/Robot.shader";
            context.DependsOnSourceAsset(shaderPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null) { Debug.LogWarning($"[IronClash] {shaderPath} not loaded while importing {assetPath}"); return; }
            bool emissive = material.IsKeywordEnabled("_EMISSION");
            var emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
            material.shader = shader; // same-named properties (_BaseColor, _Metallic, _Smoothness) carry over
            material.SetColor("_EmissionColor", emissive ? emission : Color.black);
            material.SetFloat("_Wear", assetPath.StartsWith(ArtRoot + "Arenas/") ? 0.55f
                : assetPath.StartsWith(ArtRoot + "Shields/") ? 0.4f : 0.3f);
            material.SetFloat("_WearScale", 2.2f);
            string n = material.name;
            material.SetFloat("_WearStrength", emissive || n.StartsWith("M_Glow") ? 0f : n.StartsWith("M_Rubber") ? 0.35f : 1f);
        }

        /// <summary>Wear masks are data, not colour: linear, tiling, mipmapped.</summary>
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
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        /// <summary>Robots also carry the pieces they break into (Final Blow).</summary>
        void OnPostprocessModel(GameObject model)
        {
            DetailBuilder.Build(model);
            if (assetPath.StartsWith(RobotArt)) WreckBuilder.Build(model, context);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                // Robots, add-on weapons and shields each get a prefab the game loads by name
                string folder = path.StartsWith(RobotArt) ? RobotPrefabs
                    : path.StartsWith(ArtRoot + "Weapons/") ? "Assets/_Game/Resources/Weapons"
                    : path.StartsWith(ArtRoot + "Shields/") ? "Assets/_Game/Resources/Shields"
                    : path.StartsWith(ArtRoot + "Arenas/") ? "Assets/_Game/Resources/Arenas/Kit" : null;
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
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { RobotPrefabs, "Assets/_Game/Resources/Weapons", "Assets/_Game/Resources/Shields", "Assets/_Game/Resources/Arenas/Kit" }))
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

        /// <summary>Re-imports every model under Art (robots, weapons, shields, arena kit), e.g. after a shader change.</summary>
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
