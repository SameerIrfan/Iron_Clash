using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The owner's square venues (Substation, Championship Cage, Scrapheap, Plate, Foundry; the industrial pack of 21 Dec 2026):
    /// their named parts driven by the game. Markers (FX_*) give where the effects come from; MOVE_* parts move with their
    /// hazard; the floor's rings (PIT_*, RING_*) fall away as a crowd fight's edge closes in, and a melted TILE_col_row sinks into
    /// the molten metal under the Foundry.
    /// </summary>
    public sealed partial class ArenaView
    {
        /// <summary>Venue parts that move outside a hazard (the rings, the tiles): kept out of the merged meshes.</summary>
        readonly List<Transform> _venueMoving = new List<Transform>();
        /// <summary>The Foundry's steam vents.</summary>
        readonly List<Vector3> _steam = new List<Vector3>();
        float _nextSteam = 1f;

        /// <summary>A ring of floor that falls away: how far in from the wall it reaches, and how far it drops.</summary>
        sealed class FloorRing
        {
            public Transform T;
            public Vector3 Rest;
            public float Inner; // metres in from the wall to its inner edge: it goes once the pit is this wide
            public float Fall;  // how far down it lies once gone; it is hidden when it has fallen out of sight
            public float Y;     // how far down it is now
            public Vector3 Scale;
            public bool Gone;
        }

        List<FloorRing> _rings;
        bool _ringsPlaced;

        /// <summary>A tile of the Foundry's floor, by the melt's index (row by row from the south-west corner).</summary>
        Transform[] _tiles;
        Vector3[] _tileRest;
        float[] _tileSink;
        Vector3[] _tileScale;

        /// <summary>Reads the venue's markers and its loose floor parts once it is in place.</summary>
        void FindVenueMarkers()
        {
            var jets = new List<Transform>();
            var terminals = new List<Transform>();
            var rings = new List<Transform>();
            var tiles = new Dictionary<(int, int), Transform>();
            foreach (var t in _venue.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("FX_Jet")) jets.Add(t);
                else if (n.StartsWith("FX_Terminal")) terminals.Add(t);
                else if (n.StartsWith("FX_Steam")) _steam.Add(t.position);
                else if (n.StartsWith("PIT_") || n.StartsWith("RING_")) rings.Add(t);
                else if (n.StartsWith("TILE_"))
                {
                    var bits = n.Split('_');
                    if (bits.Length == 3 && int.TryParse(bits[1], out int c) && int.TryParse(bits[2], out int r)) tiles[(c, r)] = t;
                }
            }

            // The Cage's flame jets, west to east, a little above their nozzles
            jets.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            foreach (var j in jets) _jets.Add(j.position + Vector3.up * 0.2f);

            // The Substation's pylon terminals: the arcs jump between them, and down to the coil
            terminals.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            foreach (var t in terminals) _pylonTops.Add(t.position);

            if (rings.Count > 0) _rings = RingsOf(rings);

            if (tiles.Count > 0)
            {
                int grid = Mathf.RoundToInt(Mathf.Sqrt(tiles.Count));
                if (grid * grid == tiles.Count)
                {
                    _tiles = new Transform[grid * grid];
                    _tileRest = new Vector3[grid * grid];
                    _tileSink = new float[grid * grid];
                    _tileScale = new Vector3[grid * grid];
                    foreach (var ((c, r), t) in tiles)
                    {
                        if (c >= grid || r >= grid) { _tiles = null; break; }
                        _tiles[r * grid + c] = t;
                        _tileRest[r * grid + c] = t.position;
                        _tileScale[r * grid + c] = t.localScale;
                        _venueMoving.Add(t);
                    }
                }
            }
        }

        /// <summary>
        /// The rings from the outside in, each with how far in it reaches (its width is the step to the next one in): the
        /// Scrapheap's PIT_* sink into the pit below (the owner's 1.7 m); the Plate's RING_* drop away into the void and are
        /// gone.
        /// </summary>
        List<FloorRing> RingsOf(List<Transform> parts)
        {
            var list = new List<(Transform t, float outer)>();
            foreach (var t in parts)
            {
                if (!t.TryGetComponent<Renderer>(out var r)) continue;
                var e = r.bounds.extents;
                list.Add((t, Mathf.Max(e.x, e.z)));
            }
            if (list.Count == 0) return null;
            list.Sort((a, b) => b.outer.CompareTo(a.outer));
            float h = _arena.HalfSize;
            float step = list.Count > 1 ? (list[0].outer - list[list.Count - 1].outer) / (list.Count - 1) : 0.5f;
            var rings = new List<FloorRing>();
            foreach (var (t, outer) in list)
            {
                bool sinks = t.name.StartsWith("PIT_");
                rings.Add(new FloorRing { T = t, Rest = t.position, Inner = h - (outer - step), Fall = sinks ? 1.7f : 9f, Scale = t.localScale });
                _venueMoving.Add(t);
            }
            return rings;
        }

        /// <summary>
        /// The rings the pit has taken fall away; the one it reaches next trembles in the warning. Returns how far in from the
        /// wall the floor has gone, so the dark band is drawn only over what is left of a ring the pit has started on.
        /// </summary>
        float DropRings(float width, float warnWidth)
        {
            if (_rings == null) return 0f;
            float gone = 0f;
            bool snap = !_ringsPlaced; // the rings already gone when the fight starts (the Plate's first five) just are not there
            _ringsPlaced = true;
            foreach (var ring in _rings)
            {
                bool go = width >= ring.Inner - 0.01f;
                if (go) gone = Mathf.Max(gone, ring.Inner);
                if (go && !ring.Gone)
                {
                    ring.Gone = true;
                    if (!snap)
                    {
                        // Dust along the ring's four sides (its pivot is the arena's middle)
                        float mid = _arena.HalfSize - ring.Inner + 0.25f;
                        for (int side = 0; side < 4; side++)
                            for (int k = -1; k <= 1; k++)
                                _fx.Dust(SidePoint(side, k * mid * 0.6f, mid) + Vector3.up * 0.1f, 4);
                        GameAudio.Play("wall_hit", 0.45f, 0.55f);
                    }
                }
                float target = ring.Gone ? ring.Fall : 0f;
                ring.Y = snap ? target : Mathf.MoveTowards(ring.Y, target, Time.deltaTime * (ring.Gone ? 2.4f : 4f));
                var shake = Vector3.zero;
                if (!ring.Gone && warnWidth >= ring.Inner - 0.01f) shake = new Vector3(Random.Range(-0.015f, 0.015f), Random.Range(-0.01f, 0.01f), Random.Range(-0.015f, 0.015f));
                ring.T.position = ring.Rest + Vector3.down * ring.Y + shake;
                bool shown = !(ring.Gone && ring.Y >= ring.Fall - 0.001f && ring.Fall > 3f); // the Plate's fall out of sight
                ring.T.localScale = shown ? ring.Scale : Vector3.zero; // a bone of the venue's moving mesh (VenueJoiner)
            }
            return gone;
        }

        /// <summary>
        /// The Foundry's own floor: a melted tile sinks into the molten metal below; one about to go trembles. False when this
        /// venue has no tiles to match the melt (then the drawn lava shows).
        /// </summary>
        bool MeltTiles(float[] meltAt, int grid, float time)
        {
            if (_tiles == null || _tiles.Length != meltAt.Length) return false;
            for (int k = 0; k < _tiles.Length; k++)
            {
                var t = _tiles[k];
                if (t == null) continue;
                bool molten = time >= meltAt[k];
                bool soon = !molten && time >= meltAt[k] - 1f;
                _tileSink[k] = Mathf.MoveTowards(_tileSink[k], molten ? 0.9f : 0f, Time.deltaTime * (molten ? 1.2f : 3f));
                var shake = soon ? new Vector3(Random.Range(-0.02f, 0.02f), 0f, Random.Range(-0.02f, 0.02f)) : Vector3.zero;
                t.position = _tileRest[k] + Vector3.down * _tileSink[k] + shake;
                bool shown = _tileSink[k] < 0.89f;
                t.localScale = shown ? _tileScale[k] : Vector3.zero;
                if (molten && _tileSink[k] < 0.05f && Random.value < 0.5f) _fx.Embers(_tileRest[k] + Vector3.up * 0.05f, 4);
            }
            return true;
        }

        /// <summary>The Foundry's vents breathe steam now and then.</summary>
        void TickSteam(bool fighting)
        {
            if (_steam.Count == 0 || !fighting) return;
            _nextSteam -= Time.deltaTime;
            if (_nextSteam > 0f) return;
            _nextSteam = Random.Range(0.6f, 1.8f);
            var p = _steam[Random.Range(0, _steam.Count)];
            _fx.Steam(p, Vector3.up, 3);
        }

        /// <summary>Lights the venue's own fittings: cold light at the Substation's terminals, the blue wash in the Cage.</summary>
        void VenueLights()
        {
            foreach (var top in _pylonTops) PointLight(top + Vector3.down * 2f, _style.PointColor, 2.2f, 18f);
            if (_style.Cage)
            {
                float h = _arena.HalfSize;
                PointLight(new Vector3(-h, 7f, h), SpotBlue, 2.4f, 22f);
                PointLight(new Vector3(h, 7f, h), SpotBlue, 2.4f, 22f);
            }
        }

        /// <summary>A grid's or the coil's glow, lying just over the plate of the venue's copper.</summary>
        void ElectricGlow(HazardVisual v, HazardDef hz, Transform root, float y)
        {
            _gridWarn ??= Overlay(new Color(0.45f, 0.9f, 1f, 0.55f), GridLines, additive: true);
            _gridLive ??= Overlay(new Color(0.85f, 1f, 1f, 1f), GridLines, additive: true);
            _coilWarn ??= Overlay(new Color(0.45f, 0.9f, 1f, 0.55f), CoilLines, additive: true);
            _coilLive ??= Overlay(new Color(0.85f, 1f, 1f, 1f), CoilLines, additive: true);
            var c = Greybox.World(hz.Center);
            bool coil = hz.Shape == HazardShape.Circle;
            var size = coil ? new Vector2(hz.Radius * 2.2f, hz.Radius * 2.2f) : new Vector2(hz.HalfExtents.X * 2f, hz.HalfExtents.Y * 2f);
            var glow = Flat(root, "Glow", c + Vector3.up * y, size, 0f, coil ? _coilWarn : _gridWarn);
            v.Overlays.Add(glow.GetComponent<Renderer>());
            v.Centre = c;
            v.Half = size * (coil ? 0.4f : 0.45f);
            foreach (var o in v.Overlays) o.enabled = false;
        }

        /// <summary>
        /// The Cage's hammer: the owner's MOVE_Hammer_W/E stands upright on its wall hinge and swings a quarter turn down onto
        /// its plate.
        /// </summary>
        HazardVisual VenueHammer(HazardDef hz, Transform root, Transform[] parts)
        {
            var c = Greybox.World(hz.Center);
            Transform arm = null;
            foreach (var p in parts)
                if (p.name.StartsWith("MOVE_Hammer") && Mathf.Sign(p.position.x) == Mathf.Sign(c.x)) { arm = p; break; }
            var v = new HazardVisual { Def = hz };
            if (arm == null) return v;
            float d = hz.Radius * 2f;
            _hammerWarn ??= Overlay(new Color(1f, 0.78f, 0.05f, 0.5f), CageDiscTexture);
            _hammerLive ??= Overlay(new Color(1f, 0.15f, 0.05f, 0.65f), CageDiscTexture);
            v.Overlays.Add(Flat(root, "Glow", c + Vector3.up * 0.03f, new Vector2(d * 0.82f, d * 0.82f), 0f, _hammerWarn).GetComponent<Renderer>());
            v.Moving.Add(arm);
            v.Ram = arm;
            v.RamRest = arm.rotation;
            v.Centre = c;
            v.Half = new Vector2(Mathf.Sign(c.x), 0f);
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }

        /// <summary>
        /// The Cage's pit: the owner's two MOVE_PitDoor halves slide outward 2.24 m to open it, under a flashing square rim laid
        /// over the hatch's painted stripes.
        /// </summary>
        HazardVisual VenuePit(HazardDef hz, Transform root, Transform[] parts)
        {
            var doors = new List<Transform>();
            foreach (var p in parts) if (p.name.StartsWith("MOVE_PitDoor")) doors.Add(p);
            var v = new HazardVisual { Def = hz };
            var c = Greybox.World(hz.Center);
            float r = hz.HalfExtents.X;
            _cagePitWarn ??= TwoSided(Overlay(new Color(1f, 0.78f, 0.05f, 0.7f), null));
            _cagePitLive ??= TwoSided(Overlay(new Color(1f, 0.18f, 0.05f, 0.45f), null));
            var glow = MeshObject(root, "RimGlow", SquareFrame("PitRimGlow", r, r + 0.3f, 0.04f), _cagePitWarn, c);
            v.Overlays.Add(glow.GetComponent<Renderer>());
            foreach (var door in doors)
            {
                float side = Mathf.Sign(door.position.x - c.x);
                if (side == 0f) side = door.name.EndsWith("W") ? -1f : 1f;
                v.Moving.Add(door);
                v.Doors.Add((door, door.position, side));
            }
            v.DoorTravel = 2.24f;
            v.Centre = c;
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }
    }
}
