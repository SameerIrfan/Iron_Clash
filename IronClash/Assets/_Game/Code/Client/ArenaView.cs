using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The arena, assembled from the arena kit (ArtSource/blender/build_arena_kit.py) around the exact hazard layout
    /// in Core, so the art always matches the rules. The fighting floor is walled in like a real robot-combat arena: a
    /// steel kick plate along the floor, tall scuffed polycarbonate panels in a bolted steel frame (lower on the camera
    /// side), heavy corner columns lit red at the player's end and blue at the far end, an entry gate in each corner
    /// colour. Outside the box, the venue follows the owner's pictures: Scrap Yard is Freight Night (cool light,
    /// containers), Furnace Pit is Foundry (warm light, furnaces).
    /// Hazards show idle, warning and active the same way everywhere: the striped floor glows yellow and flashes during
    /// the warning, glows red while active, and the moving parts (spikes, saws) rise. Missing kit pieces fall back to
    /// greybox boxes, so the arena always builds.
    /// </summary>
    public sealed class ArenaView : MonoBehaviour
    {
        static readonly Color Warning = new Color(1f, 0.78f, 0.05f, 0.55f);
        static readonly Color Danger = new Color(1f, 0.15f, 0.05f, 0.7f);

        /// <summary>Per-arena look: light, floor tint, the kit pieces and the crowd picture.</summary>
        sealed class Style
        {
            public string Barrier, Crowd;
            public Color FloorTint, ApronTint, Ambient, Equator, Ground, KeyColor, Background, PointColor;
            public float KeyIntensity;
            public Vector3 KeyAngles;
            public bool Furnaces;
            public Color[] Containers;
        }

        static Style StyleFor(ArenaDef a) => a.Id == Arenas.FurnacePit.Id
            ? new Style
            {
                Barrier = "AK_FoundryBarrier", Crowd = "Crowd_FurnacePit",
                FloorTint = new Color(0.78f, 0.72f, 0.66f), ApronTint = new Color(0.22f, 0.19f, 0.17f),
                Ambient = new Color(0.62f, 0.48f, 0.38f), Equator = new Color(0.40f, 0.30f, 0.24f), Ground = new Color(0.16f, 0.11f, 0.08f),
                KeyColor = new Color(1f, 0.88f, 0.74f), KeyIntensity = 1.4f, KeyAngles = new Vector3(55f, 30f, 0f),
                Background = new Color(0.10f, 0.05f, 0.03f), PointColor = new Color(1f, 0.45f, 0.12f), Furnaces = true,
                Containers = new[] { new Color(0.45f, 0.20f, 0.12f), new Color(0.30f, 0.30f, 0.32f) },
            }
            : new Style
            {
                Barrier = "AK_YardBarrier", Crowd = "Crowd_ScrapYard",
                FloorTint = new Color(0.86f, 0.9f, 0.98f), ApronTint = new Color(0.16f, 0.18f, 0.22f),
                Ambient = new Color(0.52f, 0.57f, 0.68f), Equator = new Color(0.32f, 0.34f, 0.40f), Ground = new Color(0.12f, 0.12f, 0.14f),
                KeyColor = new Color(0.93f, 0.96f, 1f), KeyIntensity = 1.5f, KeyAngles = new Vector3(58f, -35f, 0f),
                Background = new Color(0.03f, 0.045f, 0.08f), PointColor = new Color(0.35f, 0.6f, 1f), Furnaces = false,
                Containers = new[] { new Color(0.12f, 0.32f, 0.62f), new Color(0.70f, 0.14f, 0.10f), new Color(0.10f, 0.45f, 0.42f), new Color(0.55f, 0.30f, 0.12f) },
            };

        /// <summary>A part that rises with the hazard (spikes, saws): world offsets below its modelled pose per phase.</summary>
        sealed class Mover
        {
            public Transform T;
            public Vector3 Rest;
            public float Idle, Warn;
        }

        sealed class HazardVisual
        {
            public HazardDef Def;
            public readonly List<Renderer> Overlays = new List<Renderer>();
            public readonly List<Mover> Movers = new List<Mover>();
            public readonly List<(Transform t, Vector3 axis)> Spinners = new List<(Transform, Vector3)>();
            public readonly List<Vector3> VentPoints = new List<Vector3>();
        }

        readonly List<HazardVisual> _hazards = new List<HazardVisual>();
        readonly List<MeshRenderer> _casters = new List<MeshRenderer>();
        readonly Dictionary<string, Mesh> _baked = new Dictionary<string, Mesh>();
        ArenaDef _arena;
        Style _style;
        Fx _fx;
        Material _overlayWarn, _overlayDanger, _ventWarn, _ventDanger;

        // Scene lighting the arena replaces, put back when the match ends (menus use their own look)
        UnityEngine.Rendering.AmbientMode _oldMode;
        Color _oldSky, _oldEquator, _oldGround, _oldBg, _oldKeyColor;
        float _oldKeyIntensity;
        Quaternion _oldKeyRotation;
        Light _key;
        Camera _cam;

        public static ArenaView Create(ArenaDef arena, Fx fx, Transform parent)
        {
            var go = new GameObject("Arena " + arena.Name);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ArenaView>();
            view._arena = arena;
            view._style = StyleFor(arena);
            view._fx = fx;
            view.Build();
            return view;
        }

        // ---------------------------------------------------------------- building

        void Build()
        {
            float h = _arena.HalfSize;
            var t = transform;
            _overlayWarn = Overlay(Warning, null);
            _overlayDanger = Overlay(Danger, null);
            _ventWarn = Overlay(new Color(1f, 0.7f, 0.1f, 0.9f), Greybox.SoftDot, additive: true);
            _ventDanger = Overlay(new Color(1f, 0.35f, 0.05f, 1f), Greybox.SoftDot, additive: true);

            ApplyLighting();

            // Floor: the fighting square in tiled steel (one tile = 5 m, four plates), a darker apron outside it
            var steel = Resources.Load<Texture2D>("Arenas/T_FloorSteel");
            Flat(t, "Floor", Vector3.zero, new Vector2(h * 2f, h * 2f), 0f, Textured(Greybox.Lit, steel, _style.FloorTint, new Vector2(h * 2f / 5f, h * 2f / 5f), 0.55f));
            Flat(t, "Apron", new Vector3(0f, -0.03f, 0f), new Vector2(90f, 90f), 0f, Textured(Greybox.Lit, steel, _style.ApronTint, new Vector2(18f, 18f), 0.3f));

            // The game's logo painted on the floor, faded so it reads as paint under the robots
            var logo = Resources.Load<Texture2D>("UI/Logo");
            if (logo != null)
            {
                float w = h * 0.75f;
                Flat(t, "FloorLogo", new Vector3(0f, 0.006f, 0f), new Vector2(w, w * logo.height / logo.width), 0f,
                    Overlay(new Color(1f, 1f, 1f, 0.24f), logo));
            }

            BuildPerimeter(h);
            BuildCrowd(h);
            BuildProps(h);
            foreach (var hz in _arena.Hazards) _hazards.Add(BuildHazard(hz));
            Merge();
        }

        /// <summary>
        /// Far fewer draw calls: everything that never moves becomes four large meshes (one a side, so the sides out of view
        /// are skipped), a hazard's spikes become one, and a saw's zones are drawn together.
        /// </summary>
        void Merge()
        {
            var moving = new HashSet<Transform>();
            foreach (var v in _hazards)
            {
                foreach (var (saw, _) in v.Spinners)
                {
                    moving.Add(saw);
                    foreach (var r in saw.GetComponentsInChildren<MeshRenderer>()) ZoneBaker.BakePart(r, _baked);
                }
                MergeSpikes(v);
                foreach (var m in v.Movers) moving.Add(m.T);
            }
            var sides = new List<MeshRenderer>[4];
            for (int i = 0; i < 4; i++) sides[i] = new List<MeshRenderer>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                bool still = r.enabled && ZoneBaker.CanMerge(r);
                for (var t = r.transform; t != transform && still; t = t.parent) if (moving.Contains(t)) still = false;
                if (!still) continue;
                var c = r.bounds.center;
                sides[Mathf.Abs(c.z) >= Mathf.Abs(c.x) ? (c.z >= 0f ? 0 : 2) : (c.x >= 0f ? 1 : 3)].Add(r);
            }
            for (int i = 0; i < 4; i++) Keep(ZoneBaker.Merge(sides[i], transform, "Side" + i));
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) _casters.Add(r); // not the floor, not the originals
            CastShadows();
        }

        /// <summary>The arena itself throws shadows on High only: drawing it a second time is most of what shadows cost.</summary>
        void CastShadows()
        {
            var mode = GameSettings.GraphicsQuality == GameSettings.Quality.High
                ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var r in _casters) r.shadowCastingMode = mode;
        }

        void OnEnable() => GameSettings.Changed += CastShadows;
        void OnDisable() => GameSettings.Changed -= CastShadows;

        /// <summary>Plain movers of one hazard rise together, so they can be one mesh on one mover.</summary>
        void MergeSpikes(HazardVisual v)
        {
            var plain = v.Movers.FindAll(m => m.T.childCount == 0 && m.T.TryGetComponent<MeshRenderer>(out var r) && ZoneBaker.CanMerge(r));
            if (plain.Count < 2) return;
            var root = new GameObject("Spikes").transform;
            root.SetParent(transform, false);
            float idle = plain[0].Idle;
            root.position += Vector3.up * idle; // the parts lie at their idle height, and so does their new parent
            var mesh = ZoneBaker.Merge(plain.ConvertAll(m => m.T.GetComponent<MeshRenderer>()), root, "Spikes");
            Keep(mesh);
            if (mesh == null) return;
            v.Movers.RemoveAll(plain.Contains);
            v.Movers.Add(new Mover { T = root, Rest = root.position - Vector3.up * idle, Idle = idle, Warn = plain[0].Warn });
        }

        void Keep(Mesh m) { if (m != null) _baked[m.GetInstanceID().ToString()] = m; }


        void BuildPerimeter(float h)
        {
            // Wall modules (2 m each) along every side, facing the centre; the camera side (south) is one panel high so
            // it never hides a robot fighting against it. An entry gate halfway along the west (red) and east (blue) walls.
            int modules = Mathf.Max(1, Mathf.RoundToInt(h));
            float size = h * 2f / modules;
            for (int side = 0; side < 4; side++)
            {
                for (int i = 0; i < modules; i++)
                {
                    float along = -h + size * (i + 0.5f);
                    var pos = SidePoint(side, along, h + 0.06f);
                    string piece = side == 2 ? "AK_ArenaWallLow"
                        : i == modules / 2 && side == 3 ? "AK_ArenaGateRed"
                        : i == modules / 2 && side == 1 ? "AK_ArenaGateBlue" : "AK_ArenaWall";
                    var go = Place(piece, pos, ToCentre(pos, side), new Vector3(size / 2f, 1f, 1f), () =>
                        Greybox.Box(transform, Vector3.zero, new Vector3(2f, 1.2f, 0.4f), new Color(0.22f, 0.23f, 0.25f), "Barrier"));
                    if (go.name == "Barrier") go.transform.position = pos + Vector3.up * 0.6f;
                }
            }
            // Corner columns: red at the player's (south) end, blue at the far end; the near ones are short like their walls
            foreach (var c in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
            {
                var pos = new Vector3(c.x * (h + 0.12f), 0f, c.z * (h + 0.12f));
                bool near = c.z < 0f;
                Place(near ? "AK_ArenaCornerRed" : "AK_ArenaCornerBlue", pos, Quaternion.LookRotation(-new Vector3(c.x, 0f, c.z)),
                    new Vector3(1f, near ? 0.5f : 1f, 1f), () =>
                        Greybox.Box(transform, pos + Vector3.up * 0.6f, new Vector3(0.45f, 1.2f, 0.45f), new Color(0.12f, 0.12f, 0.14f), "CornerPost"));
            }
        }

        void BuildCrowd(float h)
        {
            // Stands on the far and side walls (the camera looks from the south) with the crowd picture behind them
            var crowd = Resources.Load<Texture2D>("Arenas/" + _style.Crowd);
            var crowdMat = crowd != null ? Textured(Greybox.Unlit, crowd, new Color(0.9f, 0.9f, 0.9f), Vector2.one, 0f) : null;
            foreach (int side in new[] { 0, 1, 3 })
            {
                var pos = SidePoint(side, 0f, h + 2.2f);
                var stand = Place("AK_Stand", pos, ToCentre(pos, side), new Vector3(2.6f, 1f, 1f), () =>
                    Greybox.Box(transform, pos + Vector3.up * 1.5f, new Vector3(h * 2f, 3f, 3f), new Color(0.12f, 0.12f, 0.14f), "Stand"));
                stand.transform.rotation = ToCentre(pos, side);
                if (crowdMat == null) continue;
                var back = SidePoint(side, 0f, h + 6.2f) + Vector3.up * 3.6f;
                var q = Flat(transform, "Crowd", back, new Vector2(27f, 6.75f), 0f, crowdMat);
                q.transform.rotation = Quaternion.LookRotation(-Inward(side)) * Quaternion.Euler(18f, 0f, 0f);
            }
        }

        void BuildProps(float h)
        {
            // Light towers in the four corners, aimed at the middle
            foreach (var c in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
            {
                var pos = new Vector3(c.x * (h + 2.6f), 0f, c.z * (h + 2.6f));
                Place("AK_LightTower", pos, Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z)), Vector3.one, null);
            }

            if (_style.Furnaces)
            {
                // Foundry: a crucible in each far corner, glowing, lighting the arena orange
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pos = new Vector3(sx * (h + 4.5f), 0f, h + 4.5f);
                    Place("AK_Furnace", pos, Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z)), Vector3.one, null);
                    PointLight(pos + new Vector3(-sx * 2f, 4.5f, -2f), _style.PointColor, 4f, 20f);
                }
                Container(new Vector3(-h - 7f, 0f, -2f), 90f, 0);
                Container(new Vector3(h + 7f, 0f, 3f), 90f, 1);
            }
            else
            {
                // Freight yard: stacked shipping containers behind the corners, blue floodlight wash
                Container(new Vector3(-h - 6.5f, 0f, h + 6.5f), 45f, 0);
                Container(new Vector3(-h - 6.5f, 2.6f, h + 6.5f), 50f, 1);
                Container(new Vector3(h + 6.5f, 0f, h + 6.5f), -45f, 2);
                Container(new Vector3(h + 8f, 0f, -3f), 90f, 3);
                Container(new Vector3(-h - 8f, 0f, 2f), 90f, 1);
                PointLight(new Vector3(-h, 6f, h), _style.PointColor, 2.5f, 22f);
                PointLight(new Vector3(h, 6f, h), _style.PointColor, 2.5f, 22f);
            }
        }

        void Container(Vector3 pos, float yaw, int colour)
        {
            var go = Place("AK_Container", pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one, null);
            if (go == null) return;
            var col = _style.Containers[colour % _style.Containers.Length];
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("M_Primary")) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", col);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        HazardVisual BuildHazard(HazardDef hz)
        {
            var v = new HazardVisual { Def = hz };
            var root = new GameObject(hz.Id).transform;
            root.SetParent(transform, false);
            float h = _arena.HalfSize;
            var stripes = Resources.Load<Texture2D>("Arenas/T_Hazard");

            switch (hz.Shape)
            {
                case HazardShape.EdgeBand:
                {
                    float w = hz.HalfExtents.X;
                    float length = h * 2f - w;
                    for (int side = 0; side < 4; side++)
                    {
                        // Pinwheel strips: each side runs from one corner to the next band, so no strip overlaps another
                        var mid = SidePoint(side, -w * 0.5f, h - w * 0.5f);
                        var face = ToCentre(mid, side);
                        var band = Flat(root, "Band", mid + Vector3.up * 0.004f, new Vector2(length, w), 0f,
                            Textured(Greybox.Lit, stripes, new Color(0.85f, 0.85f, 0.85f), new Vector2(length / w, 1f), 0.35f));
                        band.transform.rotation = face * Quaternion.Euler(90f, 0f, 0f);
                        var glow = Flat(root, "Glow", mid + Vector3.up * 0.02f, new Vector2(length, w), 0f, _overlayWarn);
                        glow.transform.rotation = band.transform.rotation;
                        v.Overlays.Add(glow.GetComponent<Renderer>());

                        // Spike blocks along the outer half of the band
                        int n = Mathf.RoundToInt(length);
                        float size = length / n;
                        for (int i = 0; i < n; i++)
                        {
                            float along = -h + size * (i + 0.5f);
                            var pos = SidePoint(side, along, h - 0.3f) + Vector3.down * 0.1f;
                            var block = Place("HZ_SpikeBlock", pos, face, new Vector3(size, 1f, 1f), null, root);
                            if (block != null) CollectMovers(block, v, idle: -0.55f, warn: -0.4f);
                        }
                    }
                    break;
                }
                case HazardShape.Rect:
                {
                    var c = Greybox.World(hz.Center);
                    var size = new Vector2(hz.HalfExtents.X * 2f, hz.HalfExtents.Y * 2f);
                    Flat(root, "Strip", c + Vector3.up * 0.004f, size, 0f,
                        Textured(Greybox.Lit, stripes, new Color(0.85f, 0.85f, 0.85f), new Vector2(1f, size.y / size.x), 0.35f));
                    var glow = Flat(root, "Glow", c + Vector3.up * 0.02f, size, 0f, _overlayWarn);
                    v.Overlays.Add(glow.GetComponent<Renderer>());
                    // Saw pits down the strip; each saw rises out of its pit and spins
                    float scale = size.x / 2f;
                    int pits = Mathf.Max(1, Mathf.FloorToInt(size.y / size.x));
                    for (int i = 0; i < pits; i++)
                    {
                        float z = -hz.HalfExtents.Y + size.y * (i + 0.5f) / pits;
                        var pit = Place("HZ_SawPit", c + new Vector3(0f, 0.01f, z), Quaternion.identity, Vector3.one * scale, null, root);
                        if (pit == null)
                        {
                            var blade = Greybox.Box(root, c + new Vector3(0, -0.4f, z), new Vector3(0.06f, 0.5f, 1.2f), new Color(0.85f, 0.85f, 0.88f), "Blade");
                            v.Movers.Add(new Mover { T = blade.transform, Rest = blade.transform.position + Vector3.up * 0.4f, Idle = -0.45f, Warn = -0.3f });
                            continue;
                        }
                        float r = 0.7f * scale;
                        CollectMovers(pit, v, idle: -r - 0.04f, warn: -r * 0.7f);
                    }
                    break;
                }
                case HazardShape.Circle:
                {
                    var c = Greybox.World(hz.Center);
                    float d = hz.Radius * 2f;
                    if (Place("HZ_FlameGrate", c, Quaternion.identity, Vector3.one * (d / 2.6f), null, root) == null)
                        Greybox.Prim(PrimitiveType.Cylinder, root, c + Vector3.up * 0.01f, new Vector3(d, 0.01f, d), new Color(0.16f, 0.16f, 0.17f), "Grate");
                    var glow = Flat(root, "Glow", c + Vector3.up * 0.12f, new Vector2(d * 1.5f, d * 1.5f), 0f, _ventWarn);
                    v.Overlays.Add(glow.GetComponent<Renderer>());
                    v.VentPoints.Add(c);
                    break;
                }
            }
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }

        /// <summary>Finds a hazard model's moving parts: MOVE / MOVE_* rise with the phase, SPIN_* turns about its thin axis.</summary>
        static void CollectMovers(GameObject model, HazardVisual v, float idle, float warn)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MOVE" || t.name.StartsWith("MOVE_"))
                {
                    v.Movers.Add(new Mover { T = t, Rest = t.position, Idle = idle, Warn = warn });
                    t.position = t.position + Vector3.up * idle;
                }
                else if (t.name.StartsWith("SPIN_"))
                {
                    var mf = t.GetComponent<MeshFilter>();
                    var axis = Vector3.right;
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var s = mf.sharedMesh.bounds.size;
                        axis = s.x <= s.y && s.x <= s.z ? Vector3.right : (s.y <= s.z ? Vector3.up : Vector3.forward);
                    }
                    v.Spinners.Add((t, axis));
                }
            }
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>A point on one side of the square: side 0 north (+Z), 1 east, 2 south (camera side), 3 west.</summary>
        static Vector3 SidePoint(int side, float along, float distance) => side switch
        {
            0 => new Vector3(along, 0f, distance),
            1 => new Vector3(distance, 0f, -along),
            2 => new Vector3(-along, 0f, -distance),
            _ => new Vector3(-distance, 0f, along),
        };

        /// <summary>Rotation that turns a kit piece's front (+Z) towards the arena centre from the given side.</summary>
        static Quaternion ToCentre(Vector3 pos, int side) => Quaternion.LookRotation(Inward(side));

        /// <summary>Direction from a side towards the arena centre.</summary>
        static Vector3 Inward(int side) => side switch
        {
            0 => Vector3.back,
            1 => Vector3.left,
            2 => Vector3.forward,
            _ => Vector3.right,
        };

        GameObject Place(string piece, Vector3 pos, Quaternion rot, Vector3 scale, System.Func<GameObject> fallback, Transform parent = null)
        {
            var prefab = Resources.Load<GameObject>("Arenas/Kit/" + piece);
            if (prefab == null) return fallback?.Invoke();
            var go = Instantiate(prefab, parent != null ? parent : transform, false);
            go.name = piece;
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            return go;
        }

        /// <summary>A flat quad lying on the floor (faces up), or standing when rotated afterwards.</summary>
        static GameObject Flat(Transform parent, string name, Vector3 pos, Vector2 size, float yaw, Material mat)
        {
            var go = Greybox.Primitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, yaw, 0f));
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Material Textured(Material source, Texture2D tex, Color tint, Vector2 tiling, float smoothness)
        {
            var m = new Material(source);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling);
            }
            m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.3f);
            return m;
        }

        /// <summary>See-through unlit overlay: alpha-blended (logo, hazard warning) or additive (vent glow).</summary>
        static Material Overlay(Color c, Texture2D tex, bool additive = false)
        {
            var m = new Material(additive ? Greybox.ParticleAdditive : Greybox.ParticleSmoke);
            m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
            m.SetColor("_BaseColor", c);
            return m;
        }

        void PointLight(Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        void ApplyLighting()
        {
            _oldMode = RenderSettings.ambientMode;
            _oldSky = RenderSettings.ambientSkyColor;
            _oldEquator = RenderSettings.ambientEquatorColor;
            _oldGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = _style.Ambient;
            RenderSettings.ambientEquatorColor = _style.Equator;
            RenderSettings.ambientGroundColor = _style.Ground;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { _key = l; break; }
            if (_key != null)
            {
                _oldKeyColor = _key.color;
                _oldKeyIntensity = _key.intensity;
                _oldKeyRotation = _key.transform.rotation;
                _key.color = _style.KeyColor;
                _key.intensity = _style.KeyIntensity;
                _key.transform.rotation = Quaternion.Euler(_style.KeyAngles);
            }
            var rig = FindFirstObjectByType<CameraRig>();
            _cam = rig != null ? rig.Cam : Camera.main;
            if (_cam != null)
            {
                _oldBg = _cam.backgroundColor;
                _cam.backgroundColor = _style.Background;
            }
        }

        float _dim = -1f;

        /// <summary>The Final Blow's look: the arena lights go down (0 = normal, 1 = the darkest), the robots stay lit.</summary>
        public void Dim(float amount)
        {
            if (Mathf.Abs(amount - _dim) < 0.002f) return;
            _dim = amount;
            float k = 1f - 0.5f * amount;
            RenderSettings.ambientSkyColor = _style.Ambient * k;
            RenderSettings.ambientEquatorColor = _style.Equator * k;
            RenderSettings.ambientGroundColor = _style.Ground * k;
            if (_key != null) _key.intensity = _style.KeyIntensity * (1f - 0.35f * amount);
            if (_cam != null) _cam.backgroundColor = _style.Background * (1f - 0.6f * amount);
        }

        void OnDestroy()
        {
            foreach (var m in _baked.Values) Destroy(m);
            RenderSettings.ambientMode = _oldMode;
            RenderSettings.ambientSkyColor = _oldSky;
            RenderSettings.ambientEquatorColor = _oldEquator;
            RenderSettings.ambientGroundColor = _oldGround;
            if (_key != null)
            {
                _key.color = _oldKeyColor;
                _key.intensity = _oldKeyIntensity;
                _key.transform.rotation = _oldKeyRotation;
            }
            if (_cam != null) _cam.backgroundColor = _oldBg;
        }

        // ---------------------------------------------------------------- per frame

        // ---------------------------------------------------------------- Scrap Rumble

        // The pits: four dark bands along the walls, a hot edge where the floor ends, a flashing stripe where they will
        // reach next, and a ring where the next robot will land. Made on first use, so a duel never builds them.
        Transform[] _pit, _pitEdge, _pitWarn;
        Transform _spawnMark;
        Material _spawnMat;

        /// <summary>
        /// Shows the rumble's pits at their width (metres in from each wall; 0 = none), the warning band out to
        /// <paramref name="warnWidth"/> (0 = none), and the next robot's landing spot (null = none) pulsing faster as
        /// <paramref name="soon"/> goes from 0 to 1.
        /// </summary>
        public void Rumble(float width, float warnWidth, Vector3? spot, float soon)
        {
            float h = _arena.HalfSize;
            if (_pit == null)
            {
                var pitMat = Overlay(new Color(0.01f, 0.01f, 0.012f, 0.97f), null);
                var edgeMat = Overlay(new Color(1f, 0.32f, 0.05f, 0.9f), null, additive: true);
                _pit = new Transform[4];
                _pitEdge = new Transform[4];
                _pitWarn = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    _pit[i] = Flat(transform, "Pit", Vector3.zero, Vector2.one, 0f, pitMat).transform;
                    _pitEdge[i] = Flat(transform, "PitEdge", Vector3.zero, Vector2.one, 0f, edgeMat).transform;
                    _pitWarn[i] = Flat(transform, "PitWarning", Vector3.zero, Vector2.one, 0f, _overlayWarn).transform;
                }
                _spawnMat = Overlay(new Color(1f, 0.85f, 0.3f, 1f), Greybox.SoftDot, additive: true);
                _spawnMark = Flat(transform, "DropInSpot", Vector3.zero, Vector2.one, 0f, _spawnMat).transform;
            }
            Band(_pit, width, 0.025f, h);
            Band(_pitEdge, width > 0f ? 0.18f : 0f, 0.03f, h - width + 0.09f);
            bool flash = Mathf.Repeat(Time.time * 5f, 1f) < 0.55f;
            Band(_pitWarn, warnWidth > width && flash ? warnWidth - width : 0f, 0.028f, h - width);

            _spawnMark.gameObject.SetActive(spot.HasValue);
            if (spot.HasValue)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(5f, 16f, soon));
                float size = Mathf.Lerp(3.6f, 2.4f, soon) + 0.3f * pulse;
                _spawnMark.position = new Vector3(spot.Value.x, 0.035f, spot.Value.z);
                _spawnMark.localScale = new Vector3(size, size, 1f);
                _spawnMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.3f, 0.45f + 0.55f * pulse));
            }
        }

        /// <summary>
        /// Lays four quads as a square ring of the given width whose outer edge is <paramref name="outer"/> from the centre.
        /// </summary>
        static void Band(Transform[] q, float width, float y, float outer)
        {
            bool on = width > 0.01f;
            for (int i = 0; i < 4; i++) q[i].gameObject.SetActive(on);
            if (!on) return;
            float mid = outer - width * 0.5f, len = 2f * outer, len2 = 2f * (outer - width);
            // North and south run the full length; east and west fit between them
            q[0].position = new Vector3(0f, y, mid); q[0].localScale = new Vector3(len, width, 1f);
            q[1].position = new Vector3(0f, y, -mid); q[1].localScale = new Vector3(len, width, 1f);
            q[2].position = new Vector3(mid, y, 0f); q[2].localScale = new Vector3(width, Mathf.Max(0.01f, len2), 1f);
            q[3].position = new Vector3(-mid, y, 0f); q[3].localScale = new Vector3(width, Mathf.Max(0.01f, len2), 1f);
        }

        /// <summary>Updates hazard visuals from fight time. Same pure function as the simulation, so it never disagrees.</summary>
        public void Tick(float fightTime, bool fighting)
        {
            foreach (var v in _hazards)
            {
                var phase = fighting ? v.Def.PhaseAt(fightTime) : HazardPhase.Idle;
                bool vent = v.Def.Type == HazardType.FlameVent;
                bool show = phase == HazardPhase.Active || (phase == HazardPhase.Warning && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f);
                var mat = phase == HazardPhase.Active ? (vent ? _ventDanger : _overlayDanger) : (vent ? _ventWarn : _overlayWarn);
                foreach (var r in v.Overlays)
                {
                    r.enabled = show;
                    r.sharedMaterial = mat;
                }

                foreach (var m in v.Movers)
                {
                    float target = phase == HazardPhase.Active ? 0f : (phase == HazardPhase.Warning ? m.Warn : m.Idle);
                    float y = m.T.position.y - m.Rest.y;
                    y = Mathf.MoveTowards(y, target, Time.deltaTime * (phase == HazardPhase.Active ? 6f : 1.5f));
                    m.T.position = m.Rest + Vector3.up * y;
                }
                float spin = phase == HazardPhase.Active ? 1500f : (phase == HazardPhase.Warning ? 500f : 0f);
                if (spin > 0f)
                    foreach (var (t, axis) in v.Spinners) t.Rotate(axis, spin * Time.deltaTime, Space.Self);

                if (phase == HazardPhase.Active && vent)
                    foreach (var pt in v.VentPoints)
                    {
                        // Tall flames standing on the vent, and now and then a fireball rolling up out of them
                        if (Random.value < 0.65f) _fx.Flame(pt + Random.insideUnitSphere * v.Def.Radius * 0.5f + Vector3.up * 0.5f);
                        if (Random.value < 0.2f) _fx.Fire(pt + Vector3.up * 0.8f, Vector3.up * Random.Range(2.5f, 4f), 1);
                    }
            }
        }
    }
}
