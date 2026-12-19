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
    public sealed partial class ArenaView : MonoBehaviour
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
            public bool Furnaces, Pylons, Cage;
            public Color[] Containers;
        }

        static Style StyleFor(ArenaDef a) => a.Id == Arenas.Cage.Id ? CageStyle
            : a.Id == Arenas.Substation.Id
            ? new Style
            {
                // Substation: a cold teal night under power lines, the crowd behind the fence, transformers in the corners
                Barrier = "AK_YardBarrier", Crowd = "Crowd_ScrapYard",
                FloorTint = new Color(0.80f, 0.88f, 0.90f), ApronTint = new Color(0.12f, 0.16f, 0.17f),
                Ambient = new Color(0.44f, 0.56f, 0.60f), Equator = new Color(0.26f, 0.34f, 0.36f), Ground = new Color(0.10f, 0.12f, 0.12f),
                KeyColor = new Color(0.88f, 0.98f, 1f), KeyIntensity = 1.45f, KeyAngles = new Vector3(60f, 25f, 0f),
                Background = new Color(0.02f, 0.05f, 0.06f), PointColor = new Color(0.35f, 0.95f, 1f), Pylons = true,
                Containers = new[] { new Color(0.22f, 0.30f, 0.26f), new Color(0.32f, 0.33f, 0.35f) },
            }
            : a.Id == Arenas.FurnacePit.Id || a.Id == IronClash.Core.Combat.Meltdown.Foundry.Id // Meltdown's floor is in the foundry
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
            /// <summary>The owner's Furnace Pit: grate halves that swing open on their hinges when the vent fires.</summary>
            public readonly List<(Transform t, Quaternion shut, Quaternion open)> Flaps = new List<(Transform, Quaternion, Quaternion)>();
            public float FlapOpen;
            /// <summary>Electric hazards: the plate's middle and half size, and the phase last frame (to catch a discharge starting).</summary>
            public Vector3 Centre;
            public Vector2 Half;
            public HazardPhase Last;
            /// <summary>Parts that move and must stay out of the merged meshes: the Cage's hammer ram and pit doors.</summary>
            public readonly List<Transform> Moving = new List<Transform>();
            public Transform Ram;
            public float ArmAngle;
            public readonly List<(Transform door, Vector3 rest, float side)> Doors = new List<(Transform, Vector3, float)>();
        }

        /// <summary>The tops of the Substation's pylons: arcs jump between them, and down to the coil when it discharges.</summary>
        readonly List<Vector3> _pylonTops = new List<Vector3>();
        float _nextArc = 2f;

        readonly List<HazardVisual> _hazards = new List<HazardVisual>();
        readonly List<MeshRenderer> _casters = new List<MeshRenderer>();
        readonly Dictionary<string, Mesh> _baked = new Dictionary<string, Mesh>();
        ArenaDef _arena;
        Style _style;
        Fx _fx;
        Material _overlayWarn, _overlayDanger, _ventWarn, _ventDanger, _gridWarn, _gridLive, _coilWarn, _coilLive;
        static readonly Color Zap = new Color(0.55f, 0.95f, 1f);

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
            view.CaptureReflections();
            return view;
        }

        /// <summary>What the robots' metal reflects: the arena (the default), nothing, or the scene's default sky as before
        /// 17 Dec 2026 (autoplay's -reflect probe|none|sky, to compare).</summary>
        public enum Reflections { Probe, None, Sky }
        public static Reflections ReflectMode = AutoPlay.ReflectArg;

        ReflectionProbe _probe;
        float _oldReflection;

        /// <summary>
        /// Metal shows what is around it. With nothing set up, Unity has it reflect the scene's default sky, a bright blue and
        /// white that has nothing to do with an indoor arena: every top surface of the robots (seen from the camera above, they
        /// all face up) took a colourless white sheen, and the dark steel, black rubber and corner colour came out washed out.
        /// So each arena is photographed once into a reflection probe as it loads: its floor, walls, stands and lamps under a
        /// dim roof in the arena's own colour. The robots are not in it yet (they come after the arena).
        /// </summary>
        void CaptureReflections()
        {
            _oldReflection = RenderSettings.reflectionIntensity;
            if (ReflectMode == Reflections.Sky) return;
            if (ReflectMode == Reflections.None) { RenderSettings.reflectionIntensity = 0f; return; }
            _probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            _probe.transform.SetParent(transform, false);
            _probe.transform.localPosition = new Vector3(0f, 1.5f, 0f); // about where the robots' tops are
            _probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            _probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.resolution = 128; // the robots are small on screen: their reflections are soft anyway
            _probe.hdr = true;
            _probe.size = new Vector3(200f, 100f, 200f); // the whole venue, so every robot anywhere uses it
            _probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            // The roof: the arena's sky light, dimmed (an indoor hall, lit from its rigs, not a bright sky)
            _probe.backgroundColor = Color.Lerp(_style.Background, _style.Ambient, 0.35f);
            _probe.shadowDistance = 0f;
            _probe.importance = 10;
            _probe.RenderProbe();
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

            if (BuildVenue()) return;

            // Floor: the fighting square in tiled steel (one tile = 5 m, four plates), a darker apron outside it
            var steel = Resources.Load<Texture2D>("Arenas/T_FloorSteel");
            var floorMat = Textured(Greybox.Lit, steel, _style.FloorTint, new Vector2(h * 2f / 5f, h * 2f / 5f), 0.55f);
            var pit = _arena.Hazards.Find(z => z.Type == HazardType.Pit);
            if (pit != null) HoledFloor(h, pit.Radius, floorMat); // the Cage: a hole for the pit
            else Flat(t, "Floor", Vector3.zero, new Vector2(h * 2f, h * 2f), 0f, floorMat);
            var apron = Textured(Greybox.Lit, steel, _style.ApronTint, new Vector2(18f, 18f), 0.3f);
            if (pit == null) Flat(t, "Apron", new Vector3(0f, -0.03f, 0f), new Vector2(90f, 90f), 0f, apron);
            else
            {
                // Round the fighting square only, so the pit's shaft below the floor is not covered
                float w = 45f - h, mid = h + w * 0.5f;
                var tiled = Textured(Greybox.Lit, steel, _style.ApronTint, new Vector2(18f, 18f * w / 90f), 0.3f);
                var side = Textured(Greybox.Lit, steel, _style.ApronTint, new Vector2(18f * w / 90f, 18f * h * 2f / 90f), 0.3f);
                Flat(t, "Apron", new Vector3(0f, -0.03f, mid), new Vector2(90f, w), 0f, tiled);
                Flat(t, "Apron", new Vector3(0f, -0.03f, -mid), new Vector2(90f, w), 0f, tiled);
                Flat(t, "Apron", new Vector3(mid, -0.03f, 0f), new Vector2(w, h * 2f), 0f, side);
                Flat(t, "Apron", new Vector3(-mid, -0.03f, 0f), new Vector2(w, h * 2f), 0f, side);
            }

            // The game's logo painted on the floor, faded so it reads as paint under the robots
            var logo = Resources.Load<Texture2D>("UI/Logo");
            bool middleTaken = _arena.Hazards.Exists(z => z.Shape != HazardShape.EdgeBand && z.Center.Length < 2f); // the Substation's coil
            if (logo != null && !middleTaken)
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

        // ---------------------------------------------------------------- the owner's venues

        /// <summary>The owner's finished venues (ArtSource/blender/import_owner_arenas.py), for the arenas that have one.</summary>
        static string VenueFor(ArenaDef a) => a.Id == Arenas.ScrapYard.Id ? "AR_ScrapYard" : a.Id == Arenas.FurnacePit.Id ? "AR_FurnacePit" : null;

        Transform _venue;

        /// <summary>
        /// The whole arena as the owner built it (floor, octagon walls, stands, crowd, lights) with the game's hazards driving
        /// its moving parts. False when this arena has no venue, or it is missing: then the kit builds the arena.
        /// </summary>
        bool BuildVenue()
        {
            string name = VenueFor(_arena);
            var prefab = name != null ? Resources.Load<GameObject>("Venues/" + name) : null;
            if (prefab == null) return false;
            _venue = Instantiate(prefab, transform, false).transform;
            _venue.name = name;
            Dress(_venue, name.Substring(3));
            foreach (var hz in _arena.Hazards) _hazards.Add(BuildVenueHazard(hz));
            Merge(); // only the overlays and shadows: the venue's own materials are not merged
            return true;
        }

        /// <summary>The venue's materials are name tags; the real ones (VenueMaterials, in the editor) are found by name.</summary>
        static void Dress(Transform venue, string arenaName)
        {
            var found = new Dictionary<string, Material>();
            foreach (var r in venue.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (!found.TryGetValue(n, out var m))
                    {
                        m = Resources.Load<Material>("Venues/Materials/" + n + "_" + arenaName); // the crowd differs per arena
                        if (m == null) m = Resources.Load<Material>("Venues/Materials/" + n);
                        found[n] = m;
                    }
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        HazardVisual BuildVenueHazard(HazardDef hz)
        {
            var v = new HazardVisual { Def = hz };
            var root = new GameObject(hz.Id).transform;
            root.SetParent(transform, false);
            var parts = _venue.GetComponentsInChildren<Transform>(true);
            var c = Greybox.World(hz.Center);
            switch (hz.Shape)
            {
                case HazardShape.EdgeBand:
                {
                    // Spikes all round the eight walls, modelled sunk into the floor: they peek out in the warning, then stab up
                    foreach (var p in parts) if (p.name == "MOVE_Spikes") Riser(v, p, rise: 0.45f, peek: 0.12f);
                    float w = hz.HalfExtents.X, d = _arena.HalfSize - w * 0.5f, length = 2f * d * Mathf.Tan(22.5f * Mathf.Deg2Rad);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f;
                        var n = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                        var glow = Flat(root, "Glow", n * d + Vector3.up * 0.03f, new Vector2(length, w), -(a + 90f), _overlayWarn);
                        v.Overlays.Add(glow.GetComponent<Renderer>());
                    }
                    break;
                }
                case HazardShape.Rect:
                {
                    // The saws lie in their slot under the floor: they rise through it and spin
                    foreach (var p in parts)
                        if (p.name.StartsWith("SPIN_") && Mathf.Abs(p.position.x - c.x) < hz.HalfExtents.X + 0.3f && Mathf.Abs(p.position.z - c.z) < hz.HalfExtents.Y + 0.3f)
                        {
                            Riser(v, p, rise: 0.55f, peek: 0.15f);
                            v.Spinners.Add((p, ThinAxis(p)));
                        }
                    var glow = Flat(root, "Glow", c + Vector3.up * 0.03f, new Vector2(hz.HalfExtents.X * 2f, hz.HalfExtents.Y * 2f), 0f, _overlayWarn);
                    v.Overlays.Add(glow.GetComponent<Renderer>());
                    break;
                }
                case HazardShape.Circle:
                {
                    // A vent under two grate halves: they swing open on their hinges and the flames come up between them
                    foreach (var p in parts)
                    {
                        var flat = p.position - c;
                        flat.y = 0f;
                        if (p.name.StartsWith("FX_Vent") && flat.magnitude < hz.Radius) v.VentPoints.Add(new Vector3(p.position.x, 0f, p.position.z));
                        if (!p.name.StartsWith("MOVE_Grate") || flat.magnitude > hz.Radius + 0.5f || !p.TryGetComponent<Renderer>(out var r)) continue;
                        var reach = r.bounds.center - p.position;
                        reach.y = 0f;
                        if (reach.sqrMagnitude < 1e-4f) continue;
                        var lift = Quaternion.FromToRotation(reach.normalized, Vector3.up); // a quarter turn about the hinge
                        v.Flaps.Add((p, p.rotation, Quaternion.SlerpUnclamped(Quaternion.identity, lift, 105f / 90f) * p.rotation));
                    }
                    if (v.VentPoints.Count == 0) v.VentPoints.Add(c);
                    float d = hz.Radius * 2f;
                    var glow = Flat(root, "Glow", c + Vector3.up * 0.22f, new Vector2(d * 1.5f, d * 1.5f), 0f, _ventWarn);
                    v.Overlays.Add(glow.GetComponent<Renderer>());
                    break;
                }
            }
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }

        /// <summary>A part modelled at its lowest: active it stands rise metres higher, in the warning it shows peek of that.</summary>
        static void Riser(HazardVisual v, Transform t, float rise, float peek) =>
            v.Movers.Add(new Mover { T = t, Rest = t.position + Vector3.up * rise, Idle = -rise, Warn = -(rise - peek) });

        /// <summary>A saw's axle: its mesh's thinnest direction.</summary>
        static Vector3 ThinAxis(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return Vector3.right;
            var s = mf.sharedMesh.bounds.size;
            return s.x <= s.y && s.x <= s.z ? Vector3.right : (s.y <= s.z ? Vector3.up : Vector3.forward);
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
                foreach (var m in v.Moving) moving.Add(m);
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


        /// <summary>How high the far wall stands (the Cage's flame jets sit on it).</summary>
        float _wallTop;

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
                    if (side == 0 && i == 0)
                        foreach (var r in go.GetComponentsInChildren<Renderer>()) _wallTop = Mathf.Max(_wallTop, r.bounds.max.y);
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
            // Light towers in the four corners, aimed at the middle (the Cage has its truss towers instead)
            foreach (var c in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
            {
                if (_style.Cage) break;
                var pos = new Vector3(c.x * (h + 2.6f), 0f, c.z * (h + 2.6f));
                Place("AK_LightTower", pos, Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z)), Vector3.one, null);
            }

            if (_style.Cage) BuildCage(h);
            else if (_style.Pylons)
            {
                // Substation: a power pylon in each far corner, a transformer by each side wall, cold light from the pylons
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pos = new Vector3(sx * (h + 3.6f), 0f, h + 3.6f);
                    _pylonTops.Add(Pylon(pos));
                    PointLight(pos + new Vector3(-sx * 1.5f, 6f, -1.5f), _style.PointColor, 2.6f, 20f);
                }
                Container(new Vector3(-h - 7f, 0f, -2f), 90f, 0);
                Container(new Vector3(h + 7f, 0f, 3f), 90f, 1);
                Container(new Vector3(h + 6.5f, 0f, h + 7.5f), -30f, 0);
            }
            else if (_style.Furnaces)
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

        /// <summary>A lattice power pylon with three insulators and a glowing terminal on top; returns the terminal.</summary>
        Vector3 Pylon(Vector3 pos)
        {
            var steel = new Color(0.30f, 0.32f, 0.34f);
            var t = transform;
            Greybox.Box(t, pos + Vector3.up * 0.3f, new Vector3(1.6f, 0.6f, 1.6f), new Color(0.18f, 0.19f, 0.2f), "PylonBase");
            foreach (var c in new[] { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f) })
            {
                var leg = Greybox.Box(t, pos + new Vector3(c.x * 0.6f, 3.6f, c.y * 0.6f), new Vector3(0.14f, 6.6f, 0.14f), steel, "PylonLeg");
                leg.transform.rotation = Quaternion.Euler(-c.y * 7f, 0f, c.x * 7f); // leaning in toward the top
            }
            for (int i = 0; i < 4; i++)
                Greybox.Box(t, pos + Vector3.up * (1.6f + i * 1.5f), new Vector3(1.25f - i * 0.18f, 0.1f, 1.25f - i * 0.18f), steel, "PylonBrace");
            var arm = Greybox.Box(t, pos + Vector3.up * 6.6f, new Vector3(3.2f, 0.18f, 0.25f), steel, "PylonArm");
            arm.transform.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z)) * Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 3; i++)
                Greybox.Prim(PrimitiveType.Cylinder, t, pos + Vector3.up * (7.0f + i * 0.28f), new Vector3(0.55f - i * 0.08f, 0.1f, 0.55f - i * 0.08f), new Color(0.72f, 0.42f, 0.2f), "Insulator");
            var top = pos + Vector3.up * 8.0f;
            Greybox.Prim(PrimitiveType.Sphere, t, top, Vector3.one * 0.55f, Zap, "Terminal", unlit: true);
            return top;
        }

        static Texture2D _gridTex, _gridLines, _coilTex, _coilLines;

        /// <summary>A square texture drawn from a function of (u, v) in 0..1.</summary>
        static Texture2D Drawn(string name, int n, System.Func<float, float, Color> f)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[y * n + x] = f((x + 0.5f) / n, (y + 0.5f) / n);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        static bool GridLine(float u, float v) => Mathf.Repeat(u * 6f, 1f) < 0.09f || Mathf.Repeat(v * 6f, 1f) < 0.09f;
        static bool Frame(float u, float v) => u < 0.05f || v < 0.05f || u > 0.95f || v > 0.95f;

        /// <summary>The grid plate: dark steel crossed by copper bars, in a yellow-and-black frame.</summary>
        static Texture2D GridTexture => _gridTex != null ? _gridTex : _gridTex = Drawn("SubstationGrid", 192, (u, v) =>
        {
            if (Frame(u, v)) return Mathf.Repeat((u + v) * 10f, 1f) < 0.5f ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.08f, 0.08f, 0.09f);
            if (GridLine(u, v)) return new Color(0.78f, 0.47f, 0.22f);
            float k = 0.17f + 0.03f * Mathf.PerlinNoise(u * 24f, v * 24f);
            return new Color(k, k * 1.05f, k * 1.1f);
        });

        /// <summary>The grid's bars alone: what lights up when it crackles and discharges.</summary>
        static Texture2D GridLines => _gridLines != null ? _gridLines : _gridLines = Drawn("SubstationGridLines", 192, (u, v) =>
            new Color(1f, 1f, 1f, Frame(u, v) ? 0f : GridLine(u, v) ? 1f : 0.18f));

        static float Ring(float r) => Mathf.Repeat(r * 5f, 1f) < 0.16f ? 1f : 0f;

        /// <summary>The coil plate: copper rings round a boss, in a yellow-and-black rim.</summary>
        static Texture2D CoilTexture => _coilTex != null ? _coilTex : _coilTex = Drawn("SubstationCoil", 192, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            if (r > 1f) return Color.clear;
            if (r > 0.88f) return Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI) * 16f, 1f) < 0.5f ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.08f, 0.08f, 0.09f);
            if (r < 0.14f) return new Color(0.85f, 0.55f, 0.28f);
            if (Ring(r) > 0f) return new Color(0.78f, 0.47f, 0.22f);
            return new Color(0.16f, 0.17f, 0.18f);
        });

        static Texture2D CoilLines => _coilLines != null ? _coilLines : _coilLines = Drawn("SubstationCoilLines", 192, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            return new Color(1f, 1f, 1f, r > 0.88f ? 0f : r < 0.14f ? 1f : Ring(r) > 0f ? 1f : 0.18f);
        });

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
            if (hz.Type == HazardType.Hammer) return BuildHammer(hz, root);
            if (hz.Type == HazardType.Pit) return BuildPit(hz, root);

            if (hz.Type == HazardType.ElectricZone && hz.Shape != HazardShape.EdgeBand)
            {
                // Substation: a copper grid or the coil plate let into the floor; its bars light up as it crackles and discharges
                _gridWarn ??= Overlay(new Color(0.45f, 0.9f, 1f, 0.55f), GridLines, additive: true);
                _gridLive ??= Overlay(new Color(0.85f, 1f, 1f, 1f), GridLines, additive: true);
                _coilWarn ??= Overlay(new Color(0.45f, 0.9f, 1f, 0.55f), CoilLines, additive: true);
                _coilLive ??= Overlay(new Color(0.85f, 1f, 1f, 1f), CoilLines, additive: true);
                var c = Greybox.World(hz.Center);
                bool coil = hz.Shape == HazardShape.Circle;
                var size = coil ? new Vector2(hz.Radius * 2.2f, hz.Radius * 2.2f) : new Vector2(hz.HalfExtents.X * 2f, hz.HalfExtents.Y * 2f);
                Flat(root, "Plate", c + Vector3.up * 0.008f, size, 0f, coil ? Overlay(Color.white, CoilTexture) : Textured(Greybox.Lit, GridTexture, Color.white, Vector2.one, 0.6f));
                var glow = Flat(root, "Glow", c + Vector3.up * 0.022f, size, 0f, coil ? _coilWarn : _gridWarn);
                v.Overlays.Add(glow.GetComponent<Renderer>());
                v.Centre = c;
                v.Half = size * (coil ? 0.4f : 0.45f);
                foreach (var o in v.Overlays) o.enabled = false;
                return v;
            }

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
                    v.Spinners.Add((t, ThinAxis(t)));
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
            _rig = rig;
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
            if (ReflectMode != Reflections.Sky) RenderSettings.reflectionIntensity = _oldReflection;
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

        // ---------------------------------------------------------------- Meltdown

        // The melt: one floor-sized layer of molten metal (dark crust, glowing cracks) showing only on the molten tiles, with a
        // bright rim where it meets solid floor; the same again added on top, throbbing, for the heat; and hazard stripes
        // flashing on the tiles about to go, faster as they near it. Three quads in all, whatever melts; the masks are redrawn
        // only when a tile changes. A warm light grows over the floor as more of it melts. Made on first use.
        const int MeltPx = 32; // texture pixels a tile
        Transform _melt, _meltGlow, _meltWarn;
        Material _meltMat, _meltGlowMat, _meltWarnMat;
        Texture2D _meltTex, _meltWarnTex;
        Color32[] _lavaPx, _meltPx, _warnPx;
        Light _meltLight;
        int _meltKey = -1;

        /// <summary>Shows the melt: each tile's melt time (<paramref name="meltAt"/>, <paramref name="grid"/> by
        /// <paramref name="grid"/>, row by row from the -X, -Y corner), at fight time <paramref name="time"/>, tiles glowing
        /// <paramref name="warning"/> seconds before they go. Null hides it all.</summary>
        public void Melt(float[] meltAt, int grid, float time, float warning)
        {
            if (meltAt == null)
            {
                if (_melt != null) { _melt.gameObject.SetActive(false); _meltGlow.gameObject.SetActive(false); _meltWarn.gameObject.SetActive(false); _meltLight.enabled = false; }
                return;
            }
            float h = _arena.HalfSize;
            int n = grid * MeltPx;
            if (_melt == null)
            {
                _lavaPx = LavaPixels(n);
                _meltPx = new Color32[n * n];
                _warnPx = new Color32[n * n];
                _meltTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Melt", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                _meltWarnTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "MeltWarning", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                _meltMat = Overlay(Color.white, _meltTex);
                _meltGlowMat = Overlay(new Color(1f, 0.55f, 0.2f, 0.4f), _meltTex, additive: true);
                _meltWarnMat = Overlay(new Color(1f, 0.45f, 0.08f, 1f), _meltWarnTex, additive: true);
                _melt = Flat(transform, "Melt", new Vector3(0f, 0.027f, 0f), new Vector2(2f * h, 2f * h), 0f, _meltMat).transform;
                _meltGlow = Flat(transform, "MeltHeat", new Vector3(0f, 0.029f, 0f), new Vector2(2f * h, 2f * h), 0f, _meltGlowMat).transform;
                _meltWarn = Flat(transform, "MeltWarning", new Vector3(0f, 0.031f, 0f), new Vector2(2f * h, 2f * h), 0f, _meltWarnMat).transform;
                _meltLight = new GameObject("MeltLight").AddComponent<Light>();
                _meltLight.transform.SetParent(transform, false);
                _meltLight.transform.localPosition = new Vector3(0f, 6f, 0f);
                _meltLight.type = LightType.Point;
                _meltLight.range = h * 3f;
                _meltLight.color = new Color(1f, 0.45f, 0.15f);
                _meltLight.shadows = LightShadows.None;
            }
            int molten = 0, glowing = 0;
            float soonest = float.MaxValue;
            for (int k = 0; k < meltAt.Length; k++)
            {
                if (time >= meltAt[k]) molten++;
                else if (time >= meltAt[k] - warning) { glowing++; soonest = Mathf.Min(soonest, meltAt[k] - time); }
            }
            int key = molten * 1000 + glowing;
            if (key != _meltKey)
            {
                _meltKey = key;
                DrawMelt(meltAt, grid, time, warning);
            }
            _melt.gameObject.SetActive(molten > 0);
            _meltGlow.gameObject.SetActive(molten > 0);
            _meltWarn.gameObject.SetActive(glowing > 0);
            _meltGlowMat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f, 0.12f + 0.08f * Mathf.Sin(Time.time * 2.2f)));
            if (glowing > 0)
            {
                // Faster as the tiles near melting: from twice a second to six times
                float rate = Mathf.Lerp(6f, 2f, Mathf.Clamp01(soonest / Mathf.Max(0.1f, warning)));
                float flash = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * rate * 2f * Mathf.PI));
                _meltWarnMat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.08f, flash));
            }
            _meltLight.enabled = molten > 0;
            _meltLight.intensity = 3.5f * molten / meltAt.Length + 0.4f * Mathf.Sin(Time.time * 2.2f) * (molten > 0 ? 1f : 0f);
        }

        /// <summary>Redraws the melt's and the warning's masks: molten tiles show the lava with a bright rim against solid floor,
        /// glowing tiles hazard stripes.</summary>
        void DrawMelt(float[] meltAt, int grid, float time, float warning)
        {
            int n = grid * MeltPx;
            bool Molten(int i, int j) => i >= 0 && j >= 0 && i < grid && j < grid && time >= meltAt[j * grid + i];
            for (int j = 0; j < grid; j++)
                for (int i = 0; i < grid; i++)
                {
                    float at = meltAt[j * grid + i];
                    bool molten = time >= at, glow = !molten && time >= at - warning;
                    bool w = Molten(i - 1, j), e = Molten(i + 1, j), s = Molten(i, j - 1), nn = Molten(i, j + 1);
                    for (int y = 0; y < MeltPx; y++)
                        for (int x = 0; x < MeltPx; x++)
                        {
                            int p = (j * MeltPx + y) * n + i * MeltPx + x;
                            if (molten)
                            {
                                // How near an edge that meets solid floor: the rim glows yellow-white
                                int edge = 99;
                                if (!w) edge = Mathf.Min(edge, x);
                                if (!e) edge = Mathf.Min(edge, MeltPx - 1 - x);
                                if (!s) edge = Mathf.Min(edge, y);
                                if (!nn) edge = Mathf.Min(edge, MeltPx - 1 - y);
                                var c = _lavaPx[p];
                                if (edge < 3) c = Color32.Lerp(new Color32(255, 225, 120, 255), c, edge / 3f);
                                _meltPx[p] = c;
                            }
                            else _meltPx[p] = new Color32(0, 0, 0, 0);
                            // Diagonal hazard stripes, inset a little from the tile's edge
                            bool stripe = glow && x > 1 && y > 1 && x < MeltPx - 2 && y < MeltPx - 2 && ((x + y) / 6) % 2 == 0;
                            bool border = glow && (x <= 1 || y <= 1 || x >= MeltPx - 2 || y >= MeltPx - 2);
                            _warnPx[p] = stripe || border ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                        }
                }
            _meltTex.SetPixels32(_meltPx);
            _meltTex.Apply(false);
            _meltWarnTex.SetPixels32(_warnPx);
            _meltWarnTex.Apply(false);
        }

        /// <summary>Molten metal: a dark cooling crust broken by glowing orange cracks, hotter in the cracks' middles.</summary>
        static Color32[] LavaPixels(int n)
        {
            var px = new Color32[n * n];
            var rnd = new System.Random(7);
            // Cells of crust round random points; the cracks run where two cells meet
            const int Cells = 420;
            var pts = new Vector2[Cells];
            for (int k = 0; k < Cells; k++) pts[k] = new Vector2((float)rnd.NextDouble() * n, (float)rnd.NextDouble() * n);
            var crust = new Color(0.08f, 0.025f, 0.018f);
            var hot = new Color(0.92f, 0.27f, 0.03f);
            var white = new Color(1f, 0.85f, 0.45f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d1 = float.MaxValue, d2 = float.MaxValue;
                    for (int k = 0; k < Cells; k++)
                    {
                        float d = (pts[k].x - x) * (pts[k].x - x) + (pts[k].y - y) * (pts[k].y - y);
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
                    float crack = Mathf.Sqrt(d2) - Mathf.Sqrt(d1); // 0 on the crack
                    float t = Mathf.Clamp01(1f - crack / 3.5f);
                    var c = Color.Lerp(crust, hot, t * t);
                    if (crack < 0.8f) c = Color.Lerp(white, c, crack / 0.8f);
                    // A slow mottling across the crust, so it does not look flat
                    float mottle = 0.5f + 0.5f * Mathf.Sin(x * 0.11f + Mathf.Sin(y * 0.07f) * 2f) * Mathf.Sin(y * 0.09f + Mathf.Sin(x * 0.05f) * 2f);
                    c = Color.Lerp(c, hot * 0.6f, mottle * 0.25f * (1f - t));
                    c.a = 1f;
                    px[y * n + x] = c;
                }
            return px;
        }

        // ---------------------------------------------------------------- King of the Hill

        // The hill: a lit disc on the floor with a bright rim and a turning ring of hazard dashes, in the holder's colour
        // (white-gold while nobody holds it, flashing red and white while it is fought over), a light above it, and a dashed
        // ring pulsing where it moves next. Made on first use.
        Transform _hillFill, _hillRim, _hillDash, _hillNext;
        Material _hillFillMat, _hillRimMat, _hillDashMat, _hillNextMat;
        Light _hillLight;
        static Texture2D _discTex, _rimTex, _dashTex;

        /// <summary>The colour the hill shows while nobody holds it.</summary>
        public static readonly Color HillFree = new Color(1f, 0.86f, 0.42f);

        /// <summary>
        /// Shows the hill at <paramref name="at"/> (null hides it all) with radius <paramref name="radius"/> in
        /// <paramref name="colour"/>, flashing when <paramref name="contested"/>, and the next spot (null for none) pulsing
        /// faster as <paramref name="soon"/> goes from 0 to 1.
        /// </summary>
        public void Hill(Vector3? at, float radius, Color colour, bool contested, Vector3? next, float soon)
        {
            if (_hillFill == null)
            {
                _discTex ??= FloorPattern(128, (r, a) => r < 0.93f ? 0.55f + 0.45f * r * r : 0f);
                _rimTex ??= FloorPattern(256, (r, a) => Mathf.Exp(-(r - 0.95f) * (r - 0.95f) * 1400f) + 0.35f * Mathf.Exp(-(r - 0.9f) * (r - 0.9f) * 120f));
                _dashTex ??= FloorPattern(256, (r, a) =>
                {
                    float band = r > 0.8f && r < 0.88f ? 1f : 0f;
                    return band * (Mathf.Repeat(a / (2f * Mathf.PI) * 16f, 1f) < 0.55f ? 1f : 0f);
                });
                _hillFillMat = Overlay(new Color(1f, 1f, 1f, 0.2f), _discTex);
                _hillRimMat = Overlay(Color.white, _rimTex, additive: true);
                _hillDashMat = Overlay(Color.white, _dashTex, additive: true);
                _hillNextMat = Overlay(Color.white, _dashTex, additive: true);
                _hillFill = Flat(transform, "HillFill", Vector3.zero, Vector2.one, 0f, _hillFillMat).transform;
                _hillRim = Flat(transform, "HillRim", Vector3.zero, Vector2.one, 0f, _hillRimMat).transform;
                _hillDash = Flat(transform, "HillDash", Vector3.zero, Vector2.one, 0f, _hillDashMat).transform;
                _hillNext = Flat(transform, "HillNext", Vector3.zero, Vector2.one, 0f, _hillNextMat).transform;
                _hillLight = new GameObject("HillLight").AddComponent<Light>();
                _hillLight.transform.SetParent(transform, false);
                _hillLight.type = LightType.Point;
                _hillLight.range = radius * 3.2f;
                _hillLight.shadows = LightShadows.None;
            }
            bool on = at.HasValue;
            _hillFill.gameObject.SetActive(on);
            _hillRim.gameObject.SetActive(on);
            _hillDash.gameObject.SetActive(on);
            _hillLight.enabled = on;
            if (on)
            {
                var c = colour;
                if (contested) c = Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? new Color(1f, 0.2f, 0.12f) : Color.white;
                float d = radius * 2f;
                float breathe = 1f + 0.015f * Mathf.Sin(Time.time * 3f);
                Place(_hillFill, at.Value, 0.03f, d, 0f);
                Place(_hillRim, at.Value, 0.034f, d * 1.05f * breathe, 0f);
                Place(_hillDash, at.Value, 0.038f, d * 1.18f, Time.time * 24f);
                _hillFillMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.16f));
                _hillRimMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.95f));
                _hillDashMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.7f));
                _hillLight.transform.position = at.Value + Vector3.up * 3.2f;
                _hillLight.color = c;
                _hillLight.intensity = contested ? 3.2f : 2.4f;
            }
            _hillNext.gameObject.SetActive(next.HasValue);
            if (next.HasValue)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 14f, soon));
                Place(_hillNext, next.Value, 0.036f, radius * 2.36f * (1f + 0.04f * pulse), -Time.time * 40f);
                _hillNextMat.SetColor("_BaseColor", new Color(HillFree.r, HillFree.g, HillFree.b, 0.35f + 0.6f * pulse));
            }
        }

        // ---------------------------------------------------------------- Boss Brawl

        Transform _slamFill, _slamRim, _slamCloser;
        Material _slamFillMat, _slamRimMat, _slamCloserMat;
        static readonly Color SlamRed = new Color(1f, 0.16f, 0.06f);

        /// <summary>
        /// The Titan's slam on its way: a red zone of <paramref name="radius"/> metres at <paramref name="at"/> (null hides it),
        /// flashing faster, and a ring closing in from its edge that meets the middle as the slam lands
        /// (<paramref name="progress"/> 0 to 1). Three quads; made on first use.
        /// </summary>
        public void Slam(Vector3? at, float radius, float progress)
        {
            if (_slamFill == null)
            {
                _discTex ??= FloorPattern(128, (r, a) => r < 0.93f ? 0.55f + 0.45f * r * r : 0f);
                _rimTex ??= FloorPattern(256, (r, a) => Mathf.Exp(-(r - 0.95f) * (r - 0.95f) * 1400f) + 0.35f * Mathf.Exp(-(r - 0.9f) * (r - 0.9f) * 120f));
                _slamFillMat = Overlay(new Color(1f, 0.16f, 0.06f, 0.2f), _discTex);
                _slamRimMat = Overlay(Color.white, _rimTex, additive: true);
                _slamCloserMat = Overlay(Color.white, _rimTex, additive: true);
                _slamFill = Flat(transform, "SlamZone", Vector3.zero, Vector2.one, 0f, _slamFillMat).transform;
                _slamRim = Flat(transform, "SlamRim", Vector3.zero, Vector2.one, 0f, _slamRimMat).transform;
                _slamCloser = Flat(transform, "SlamCloser", Vector3.zero, Vector2.one, 0f, _slamCloserMat).transform;
            }
            bool on = at.HasValue;
            _slamFill.gameObject.SetActive(on);
            _slamRim.gameObject.SetActive(on);
            _slamCloser.gameObject.SetActive(on && progress < 0.98f);
            if (!on) return;
            float d = radius * 2f;
            float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 30f, progress));
            Place(_slamFill, at.Value, 0.04f, d, 0f);
            Place(_slamRim, at.Value, 0.044f, d * 1.04f, 0f);
            Place(_slamCloser, at.Value, 0.046f, Mathf.Max(0.2f, d * 1.04f * (1f - progress)), 0f);
            _slamFillMat.SetColor("_BaseColor", new Color(SlamRed.r, SlamRed.g, SlamRed.b, Mathf.Lerp(0.14f, 0.42f, progress) * (0.7f + 0.3f * flash)));
            _slamRimMat.SetColor("_BaseColor", new Color(1f, 0.3f, 0.1f, 0.75f + 0.25f * flash));
            _slamCloserMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.5f, 0.9f));
        }

        static void Place(Transform t, Vector3 at, float y, float size, float spin)
        {
            t.position = new Vector3(at.x, y, at.z);
            t.rotation = Quaternion.Euler(90f, spin, 0f);
            t.localScale = new Vector3(size, size, 1f);
        }

        /// <summary>A white floor texture whose alpha is a function of the distance from the middle (0..1) and the angle.</summary>
        static Texture2D FloorPattern(int n, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "HillPattern", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : alpha(r, Mathf.Atan2(dy, dx));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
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
                if (v.Def.Type == HazardType.Hammer) { TickHammer(v, fightTime, fighting); continue; }
                if (v.Def.Type == HazardType.Pit) { TickPit(v, fightTime, fighting); continue; }
                var phase = fighting ? v.Def.PhaseAt(fightTime) : HazardPhase.Idle;
                if (v.Def.Type == HazardType.ElectricZone && v.Def.Shape != HazardShape.EdgeBand)
                {
                    TickElectric(v, phase);
                    continue;
                }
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
                if (v.Flaps.Count > 0)
                {
                    // The grates rattle in the warning and swing wide open when the vent fires
                    float open = phase == HazardPhase.Active ? 1f : phase == HazardPhase.Warning ? 0.05f + 0.04f * Mathf.Sin(Time.time * 37f) : 0f;
                    v.FlapOpen = Mathf.MoveTowards(v.FlapOpen, open, Time.deltaTime * (phase == HazardPhase.Active ? 5f : 2f));
                    foreach (var (t, shut, wide) in v.Flaps) t.rotation = Quaternion.SlerpUnclamped(shut, wide, v.FlapOpen);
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
            TickPyro(fighting);
            if (_pylonTops.Count == 2 && fighting)
            {
                // Now and then an arc jumps between the pylons
                _nextArc -= Time.deltaTime;
                if (_nextArc <= 0f)
                {
                    _nextArc = Random.Range(3f, 7f);
                    _fx.Bolt(_pylonTops[0], _pylonTops[1], 0.18f);
                    _fx.LightFlash((_pylonTops[0] + _pylonTops[1]) * 0.5f, Zap, 2f, 14f, 0.1f);
                }
            }
        }

        Vector3 OnPlate(HazardVisual v) => v.Centre + new Vector3(Random.Range(-v.Half.x, v.Half.x), 0.08f, Random.Range(-v.Half.y, v.Half.y));

        /// <summary>
        /// A grid or the coil: in its warning the bars crackle on and off with stray sparks; live, they blaze and arcs jump
        /// across the plate. When the coil discharges both pylons arc down into it.
        /// </summary>
        void TickElectric(HazardVisual v, HazardPhase phase)
        {
            bool coil = v.Def.Shape == HazardShape.Circle;
            bool live = phase == HazardPhase.Active;
            bool show = live || (phase == HazardPhase.Warning && Random.value < 0.55f);
            foreach (var r in v.Overlays)
            {
                r.enabled = show;
                r.sharedMaterial = live ? (coil ? _coilLive : _gridLive) : (coil ? _coilWarn : _gridWarn);
            }
            if (phase == HazardPhase.Warning && Random.value < 0.12f) _fx.Electric(OnPlate(v), 3);
            if (live)
            {
                if (v.Last != HazardPhase.Active)
                {
                    _fx.LightFlash(v.Centre + Vector3.up * 1f, Zap, coil ? 4f : 2.5f, coil ? 9f : 7f, 0.2f);
                    if (coil)
                    {
                        foreach (var top in _pylonTops) _fx.Bolt(top, v.Centre + Vector3.up * 0.1f, 0.3f);
                        GameAudio.Play("zap", 0.5f, 0.8f);
                    }
                    else GameAudio.Play("zap", 0.25f, 1.15f);
                }
                if (Random.value < 0.3f) _fx.Bolt(OnPlate(v), OnPlate(v), 0.08f);
                if (Random.value < 0.25f) _fx.Electric(OnPlate(v), 4);
                if (Random.value < 0.35f) _fx.Crackle(OnPlate(v), coil ? 2.2f : 1.7f);
            }
            v.Last = phase;
        }
    }
}
