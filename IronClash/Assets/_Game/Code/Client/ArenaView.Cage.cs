using System.Collections.Generic;
using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The Championship Cage (README.md, Appendix A 5 and C): from the owner's picture, white truss towers on red bases with
    /// blue spotlights, flame jets along the far wall, the red and blue corners painted on the floor; the two hammers hang
    /// from gantries off the side walls, and the pit in the middle opens through hatch doors.
    /// </summary>
    public sealed partial class ArenaView
    {
        static readonly Color TrussWhite = new Color(0.78f, 0.79f, 0.82f), TrussRed = new Color(0.62f, 0.07f, 0.05f);
        static readonly Color SpotBlue = new Color(0.35f, 0.55f, 1f), PyroColor = new Color(1f, 0.55f, 0.15f);

        static Style CageStyle => new Style
        {
            Barrier = "AK_YardBarrier", Crowd = "Crowd_Cage",
            FloorTint = new Color(0.80f, 0.82f, 0.88f), ApronTint = new Color(0.11f, 0.11f, 0.14f),
            Ambient = new Color(0.46f, 0.48f, 0.64f), Equator = new Color(0.30f, 0.28f, 0.40f), Ground = new Color(0.10f, 0.09f, 0.12f),
            KeyColor = new Color(1f, 0.96f, 0.92f), KeyIntensity = 1.5f, KeyAngles = new Vector3(62f, 15f, 0f),
            Background = new Color(0.04f, 0.03f, 0.08f), PointColor = SpotBlue, Cage = true,
            Containers = new[] { new Color(0.30f, 0.30f, 0.34f) },
        };

        /// <summary>The flame jets on the far wall: where they sit, and when each fires next.</summary>
        readonly List<Vector3> _jets = new List<Vector3>();
        float _nextPyro = 6f, _pyroUntil = -1f;
        int _pyroSweep = -1;
        float _pyroSweepNext;

        CameraRig _rig;
        Material _hammerWarn, _hammerLive, _cagePitWarn, _cagePitLive;

        // ---------------------------------------------------------------- building

        /// <summary>The fighting square with a round hole cut in the middle for the pit (same tiling as the plain floor).</summary>
        void HoledFloor(float h, float hole, Material mat)
        {
            const int n = 64; // a multiple of 8: the square's corners fall on the rays
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float reach = h / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s));
                var inner = new Vector3(c * hole, 0f, s * hole);
                var outer = new Vector3(c * reach, 0f, s * reach);
                verts.Add(inner);
                verts.Add(outer);
                uvs.Add(new Vector2(inner.x / (2f * h) + 0.5f, inner.z / (2f * h) + 0.5f));
                uvs.Add(new Vector2(outer.x / (2f * h) + 0.5f, outer.z / (2f * h) + 0.5f));
                if (i == n) break;
                int k = i * 2;
                tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "CageFloor" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);
            var go = new GameObject("Floor", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = TwoSided(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material TwoSided(Material m)
        {
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return m;
        }

        /// <summary>A ring (or a tube when <paramref name="depth"/> is set) round the middle, u running round it.</summary>
        Mesh RingMesh(string name, float inner, float outer, float y, float depth, float uRepeats)
        {
            const int n = 64;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float u = uRepeats * i / n;
                if (depth > 0f)
                {
                    verts.Add(new Vector3(c * inner, y, s * inner));
                    verts.Add(new Vector3(c * inner, y - depth, s * inner));
                }
                else
                {
                    verts.Add(new Vector3(c * inner, y, s * inner));
                    verts.Add(new Vector3(c * outer, y, s * outer));
                }
                uvs.Add(new Vector2(u, 1f));
                uvs.Add(new Vector2(u, 0f));
                cols.Add(Color.white);
                cols.Add(Color.white);
                if (i == n) break;
                int k = i * 2;
                // A flat ring faces up; a tube faces in (it is seen from inside the pit)
                tris.AddRange(depth > 0f ? new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 } : new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Keep(mesh);
            return mesh;
        }

        GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>The Cage's surroundings: truss towers with spotlights, flame jets on the far wall, the painted corners.</summary>
        void BuildCage(float h)
        {
            // Truss towers: one behind each corner and two along the far wall, like the picture
            foreach (var c in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
                Truss(new Vector3(c.x * (h + 1.4f), 0f, c.y * (h + 1.4f)), c.y > 0f ? 8f : 4.2f, c.y > 0f);
            foreach (float x in new[] { -4.5f, 4.5f }) Truss(new Vector3(x, 0f, h + 1.4f), 8f, true);

            // Blue spotlight wash from the far towers
            PointLight(new Vector3(-h, 7f, h), SpotBlue, 2.4f, 22f);
            PointLight(new Vector3(h, 7f, h), SpotBlue, 2.4f, 22f);

            // Flame jets along the top of the far wall
            float top = Mathf.Max(1f, _wallTop);
            foreach (float x in new[] { -7.5f, -2.5f, 2.5f, 7.5f })
            {
                var p = new Vector3(x, top, h + 0.35f);
                Greybox.Box(transform, p + Vector3.up * 0.12f, new Vector3(0.6f, 0.24f, 0.5f), new Color(0.16f, 0.16f, 0.18f), "JetBase");
                Greybox.Prim(PrimitiveType.Cylinder, transform, p + Vector3.up * 0.36f, new Vector3(0.28f, 0.14f, 0.28f), new Color(0.3f, 0.3f, 0.32f), "JetNozzle");
                _jets.Add(p + Vector3.up * 0.55f);
            }

            // The red corner (the player's, south) and the blue corner (north) painted on the floor
            var red = Overlay(new Color(0.85f, 0.08f, 0.06f, 0.75f), null);
            var blue = Overlay(new Color(0.10f, 0.32f, 1f, 0.75f), null);
            foreach (var (z, mat) in new[] { (-h * 0.6f, red), (h * 0.6f, blue) })
            {
                const float half = 1.9f, w = 0.14f;
                Flat(transform, "Corner", new Vector3(0f, 0.005f, z - half), new Vector2(half * 2f + w, w), 0f, mat);
                Flat(transform, "Corner", new Vector3(0f, 0.005f, z + half), new Vector2(half * 2f + w, w), 0f, mat);
                Flat(transform, "Corner", new Vector3(-half, 0.005f, z), new Vector2(w, half * 2f), 0f, mat);
                Flat(transform, "Corner", new Vector3(half, 0.005f, z), new Vector2(w, half * 2f), 0f, mat);
            }
        }

        /// <summary>A white lattice truss tower on a red base; tall ones carry a spotlight with its beam down into the cage.</summary>
        void Truss(Vector3 pos, float height, bool spot)
        {
            var t = transform;
            Greybox.Box(t, pos + Vector3.up * 0.6f, new Vector3(0.95f, 1.2f, 0.95f), TrussRed, "TrussBase");
            Greybox.Box(t, pos + new Vector3(0f, 1.0f, 0f), new Vector3(1f, 0.08f, 1f), new Color(1f, 0.25f, 0.15f), "TrussGlow", unlit: true);
            float body = height - 1.2f;
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                Greybox.Box(t, pos + new Vector3(c.x * 0.28f, 1.2f + body * 0.5f, c.y * 0.28f), new Vector3(0.08f, body, 0.08f), TrussWhite, "TrussLeg");
            for (float y = 1.8f; y < height; y += 1.1f)
            {
                Greybox.Box(t, pos + new Vector3(0f, y, -0.28f), new Vector3(0.6f, 0.05f, 0.05f), TrussWhite, "TrussBrace");
                Greybox.Box(t, pos + new Vector3(0f, y, 0.28f), new Vector3(0.6f, 0.05f, 0.05f), TrussWhite, "TrussBrace");
                Greybox.Box(t, pos + new Vector3(-0.28f, y, 0f), new Vector3(0.05f, 0.05f, 0.6f), TrussWhite, "TrussBrace");
                Greybox.Box(t, pos + new Vector3(0.28f, y, 0f), new Vector3(0.05f, 0.05f, 0.6f), TrussWhite, "TrussBrace");
            }
            if (!spot) return;
            var head = pos + Vector3.up * (height + 0.25f);
            var inward = (-new Vector3(pos.x, 0f, pos.z)).normalized;
            var lamp = Greybox.Box(t, head, new Vector3(0.7f, 0.5f, 0.5f), new Color(0.1f, 0.1f, 0.12f), "SpotHead");
            lamp.transform.rotation = Quaternion.LookRotation(inward);
            var face = Greybox.Box(t, head + inward * 0.26f, new Vector3(0.55f, 0.36f, 0.03f), new Color(0.75f, 0.85f, 1f), "SpotFace", unlit: true);
            face.transform.rotation = Quaternion.LookRotation(inward);
            if (GameSettings.GraphicsQuality == GameSettings.Quality.Low) return; // the beams are see-through: not on Low
            Beam(head + inward * 0.3f, new Vector3(pos.x * 0.35f, 0f, pos.z * 0.35f), 0.25f, 2.6f);
        }

        /// <summary>A soft cone of light from <paramref name="from"/> to <paramref name="to"/>, fading toward the floor.</summary>
        void Beam(Vector3 from, Vector3 to, float r0, float r1)
        {
            const int n = 16;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var ring = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(ring * r0);
                verts.Add(ring * r1 + Vector3.down);
                cols.Add(new Color(1f, 1f, 1f, 0.9f));
                cols.Add(new Color(1f, 1f, 1f, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                if (i == n) break;
                int k = i * 2;
                tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "Beam" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            Keep(mesh);
            var mat = TwoSided(Overlay(new Color(0.35f, 0.5f, 1f, 0.16f), Texture2D.whiteTexture, additive: true));
            var go = MeshObject(transform, "Beam", mesh, mat, from);
            var dir = to - from;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            go.transform.localScale = new Vector3(1f, dir.magnitude, 1f);
        }

        // ---------------------------------------------------------------- the hammers and the pit

        static Texture2D _anvilTex, _cageDiscTex;

        /// <summary>A hammer's plate: dented dark steel with a target cross, in a yellow-and-black rim.</summary>
        static Texture2D AnvilTexture => _anvilTex != null ? _anvilTex : _anvilTex = Drawn("CageAnvil", 192, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            if (r > 1f) return Color.clear;
            if (r > 0.84f) return Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI) * 18f, 1f) < 0.5f ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.08f, 0.08f, 0.09f);
            if (r > 0.8f) return new Color(0.06f, 0.06f, 0.07f);
            if ((Mathf.Abs(x) < 0.025f || Mathf.Abs(y) < 0.025f) && r < 0.7f) return new Color(0.62f, 0.62f, 0.64f);
            if (Mathf.Abs(r - 0.42f) < 0.02f) return new Color(0.55f, 0.55f, 0.58f);
            float k = 0.2f + 0.06f * Mathf.PerlinNoise(u * 14f, v * 14f) - 0.05f * Mathf.PerlinNoise(u * 40f + 3f, v * 40f);
            return new Color(k, k * 1.02f, k * 1.06f);
        });

        /// <summary>A plain white disc: the hammer plate's warning glow.</summary>
        static Texture2D CageDiscTexture => _cageDiscTex != null ? _cageDiscTex : _cageDiscTex = Drawn("CageDisc", 64, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            return new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 20f));
        });

        /// <summary>A hammer arm's pivot height on the wall, how far it leans back in the warning, and its head's size.</summary>
        const float ArmPivotY = 1.35f, ArmWindUp = 14f, HeadDrop = 0.68f;

        /// <summary>
        /// A hammer: a striped plate on the floor, and beside the side wall a hydraulic arm standing upright with a heavy head
        /// on top. In the warning it leans back; then it swings down through a quarter turn and the head lands on the plate.
        /// Upright, it never hangs over the fight in front of the camera.
        /// </summary>
        HazardVisual BuildHammer(HazardDef hz, Transform root)
        {
            var v = new HazardVisual { Def = hz };
            float h = _arena.HalfSize;
            var c = Greybox.World(hz.Center);
            float side = Mathf.Sign(c.x);
            var stripes = Resources.Load<Texture2D>("Arenas/T_Hazard");
            var steel = new Color(0.2f, 0.2f, 0.22f);
            var yellow = new Color(0.9f, 0.68f, 0.08f);

            // The plate on the floor and its glow
            float d = hz.Radius * 2f;
            Flat(root, "Plate", c + Vector3.up * 0.008f, new Vector2(d, d), 0f, Overlay(new Color(0.9f, 0.9f, 0.9f, 1f), AnvilTexture));
            _hammerWarn ??= Overlay(new Color(1f, 0.78f, 0.05f, 0.5f), CageDiscTexture);
            _hammerLive ??= Overlay(new Color(1f, 0.15f, 0.05f, 0.65f), CageDiscTexture);
            v.Overlays.Add(Flat(root, "Glow", c + Vector3.up * 0.02f, new Vector2(d * 0.82f, d * 0.82f), 0f, _hammerWarn).GetComponent<Renderer>());

            // The mount: a heavy block on the wall with the hinge, between two red-based uprights
            var pivot = new Vector3(side * (h + 0.55f), ArmPivotY, c.z);
            Greybox.Box(root, new Vector3(pivot.x, ArmPivotY * 0.5f, c.z), new Vector3(1.1f, ArmPivotY, 1.6f), new Color(0.16f, 0.16f, 0.18f), "ArmMount");
            foreach (float dz in new[] { -0.95f, 0.95f })
                Greybox.Box(root, new Vector3(pivot.x, ArmPivotY + 0.15f, c.z + dz), new Vector3(0.5f, 0.9f, 0.18f), TrussRed, "ArmCheek");
            Greybox.Prim(PrimitiveType.Cylinder, root, pivot, new Vector3(0.5f, 1f, 0.5f), new Color(0.75f, 0.76f, 0.8f), "Hinge").transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            // The arm turns about the hinge: upright at rest, a quarter turn in toward the plate when it slams
            float reach = Mathf.Abs(pivot.x - c.x);
            var arm = new GameObject("Arm").transform;
            arm.SetParent(root, false);
            arm.position = pivot;
            Greybox.Box(arm, new Vector3(0f, (reach - 0.5f) * 0.5f, 0f), new Vector3(0.38f, reach - 0.5f, 0.5f), yellow, "ArmBeam");
            Greybox.Box(arm, new Vector3(0f, (reach - 0.5f) * 0.5f, 0f), new Vector3(0.4f, reach * 0.55f, 0.18f), new Color(0.08f, 0.08f, 0.09f), "ArmStripe");
            Greybox.Prim(PrimitiveType.Cylinder, arm, new Vector3(-side * 0.32f, reach * 0.4f, 0f), new Vector3(0.18f, reach * 0.32f, 0.18f), new Color(0.82f, 0.84f, 0.88f), "Piston");
            // The head hangs off the arm's end on the plate's side, so it lands flat on the plate
            var head = new Vector3(-side * HeadDrop, reach, 0f); // swung down, this puts its underside on the plate
            Greybox.Box(arm, head, new Vector3(1.3f, 1.3f, 1.9f), steel, "Head");
            var band = Greybox.Box(arm, head, new Vector3(1.34f, 0.34f, 1.94f), Color.white, "HeadBand");
            if (stripes != null) band.GetComponent<MeshRenderer>().sharedMaterial = Textured(Greybox.Lit, stripes, new Color(0.9f, 0.9f, 0.9f), new Vector2(5f, 1f), 0.3f);
            Greybox.Box(arm, head + new Vector3(-side * 0.66f, 0f, 0f), new Vector3(0.06f, 1.1f, 1.7f), new Color(0.12f, 0.12f, 0.13f), "HeadFace");
            v.Moving.Add(arm);
            v.Ram = arm;
            v.Centre = c;
            v.Half = new Vector2(side, 0f); // which way it swings
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }

        HazardVisual BuildPit(HazardDef hz, Transform root)
        {
            var v = new HazardVisual { Def = hz };
            float r = hz.Radius;
            var c = Greybox.World(hz.Center);
            var stripes = Resources.Load<Texture2D>("Arenas/T_Hazard");
            var steel = Resources.Load<Texture2D>("Arenas/T_FloorSteel");

            // The shaft, its warning lights and the glow far down
            const float depth = 7f;
            var wall = Textured(Greybox.Lit, steel, new Color(0.38f, 0.38f, 0.42f), new Vector2(6f, 2f), 0.4f);
            MeshObject(root, "Shaft", RingMesh("PitShaft", r, r, 0f, depth, 1f), TwoSided(wall), c);
            MeshObject(root, "ShaftLights", RingMesh("PitLights", r - 0.01f, r - 0.01f, -0.35f, 0.08f, 1f), TwoSided(Greybox.Mat(new Color(1f, 0.2f, 0.08f), true)), c);
            Greybox.Prim(PrimitiveType.Cylinder, root, c + Vector3.down * depth, new Vector3(r * 2f, 0.02f, r * 2f), new Color(0.03f, 0.03f, 0.035f), "PitBottom");
            Flat(root, "PitGlow", c + Vector3.down * (depth - 0.1f), new Vector2(r * 2.4f, r * 2.4f), 0f, Overlay(new Color(1f, 0.32f, 0.08f, 0.9f), Greybox.SoftDot, additive: true));

            // A striped rim round the hole
            var rimMat = stripes != null ? Textured(Greybox.Lit, stripes, new Color(0.85f, 0.85f, 0.85f), Vector2.one, 0.35f) : Greybox.Mat(new Color(0.9f, 0.7f, 0.1f));
            MeshObject(root, "Rim", RingMesh("PitRim", r, r + 0.45f, 0.006f, 0f, Mathf.Round(2f * Mathf.PI * (r + 0.22f) / 0.9f)), TwoSided(rimMat), c);
            _cagePitWarn ??= TwoSided(Overlay(new Color(1f, 0.78f, 0.05f, 0.7f), null));
            _cagePitLive ??= TwoSided(Overlay(new Color(1f, 0.18f, 0.05f, 0.45f), null));
            var glow = MeshObject(root, "RimGlow", RingMesh("PitRimGlow", r, r + 0.45f, 0.02f, 0f, 1f), _cagePitWarn, c);
            v.Overlays.Add(glow.GetComponent<Renderer>());

            // The hatch doors: two steel plates just under the floor, as wide as the hole; they slide apart under the floor
            // as the pit opens
            var doorMat = Textured(Greybox.Lit, steel, new Color(0.6f, 0.6f, 0.64f), new Vector2(0.9f, 0.9f), 0.5f);
            foreach (float side in new[] { -1f, 1f })
            {
                var door = new GameObject(side < 0f ? "DoorWest" : "DoorEast").transform;
                door.SetParent(root, false);
                door.position = c + Vector3.down * 0.03f;
                var plate = Greybox.Box(door, new Vector3(side * (r + 0.1f) * 0.5f, -0.04f, 0f), new Vector3(r + 0.1f, 0.08f, r * 2f + 0.2f), Color.white, "Plate");
                plate.GetComponent<MeshRenderer>().sharedMaterial = doorMat;
                var seam = Greybox.Box(door, new Vector3(side * 0.07f, 0.002f, 0f), new Vector3(0.14f, 0.004f, r * 2f), new Color(0.9f, 0.68f, 0.08f), "Seam");
                foreach (var mr in door.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                v.Moving.Add(door);
                v.Doors.Add((door, door.position, side));
            }
            v.Centre = c;
            foreach (var o in v.Overlays) o.enabled = false;
            return v;
        }

        // ---------------------------------------------------------------- per frame

        void TickHammer(HazardVisual v, float fightTime, bool fighting)
        {
            var hz = v.Def;
            var phase = fighting ? hz.PhaseAt(fightTime) : HazardPhase.Idle;
            float t = fighting ? (Mathf.Max(0f, fightTime) + hz.OffsetSeconds) % hz.Period : 99f;
            float side = v.Half.x;
            // Degrees from upright toward the plate: leaning back through the warning, down on the plate while live
            float target = 0f, shake = 0f;
            if (phase == HazardPhase.Active) target = 90f;
            else if (phase == HazardPhase.Warning)
            {
                float u = Mathf.Clamp01((t - hz.IdleSeconds) / hz.WarningSeconds);
                target = -ArmWindUp * Mathf.SmoothStep(0f, 1f, u);
                shake = 0.6f * u;
            }
            float now = Mathf.MoveTowards(v.ArmAngle, target, Time.deltaTime * (phase == HazardPhase.Active ? 1500f : 70f));
            v.ArmAngle = now;
            v.Ram.localRotation = Quaternion.Euler(0f, 0f, side * (now + (shake > 0f ? Random.Range(-shake, shake) : 0f)));

            bool show = phase == HazardPhase.Active || (phase == HazardPhase.Warning && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f);
            foreach (var r in v.Overlays)
            {
                r.enabled = show;
                r.sharedMaterial = phase == HazardPhase.Active ? _hammerLive : _hammerWarn;
            }

            if (phase == HazardPhase.Active && v.Last != HazardPhase.Active)
            {
                // The slam: dust and sparks thrown out, a shockwave, the floor shakes
                var at = v.Centre + Vector3.up * 0.1f;
                _fx.Shockwave(at, 4.6f);
                _fx.Dust(at, 22);
                _fx.Sparks(at + Vector3.up * 0.2f, 22);
                _fx.LightFlash(at + Vector3.up * 0.8f, new Color(1f, 0.82f, 0.55f), 3f, 8f, 0.12f);
                _rig?.Shake(0.2f);
                float pan = _cam != null ? GameAudio.PanOf(at, _cam) : 0f;
                GameAudio.Play("hammer_hit", 0.9f, 0.62f, pan);
                GameAudio.Play("wall_hit", 0.6f, 0.7f, pan);
            }
            v.Last = phase;
        }

        void TickPit(HazardVisual v, float fightTime, bool fighting)
        {
            var hz = v.Def;
            var phase = hz.PhaseAt(fightTime);
            if (fighting)
            {
                // The doors: shut, sliding apart through the warning, open (and left as they are once the fight stops)
                float open = phase == HazardPhase.Active ? 1f
                    : phase == HazardPhase.Warning ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fightTime - hz.IdleSeconds) / hz.WarningSeconds)) : 0f;
                float shake = phase == HazardPhase.Warning ? 0.015f : 0f;
                foreach (var (door, rest, side) in v.Doors)
                    door.position = rest + Vector3.right * (side * open * (hz.Radius * 1.1f)) + Vector3.forward * Random.Range(-shake, shake);
            }
            bool warn = fighting && phase == HazardPhase.Warning;
            bool live = phase == HazardPhase.Active && (fighting || v.Last == HazardPhase.Active);
            foreach (var r in v.Overlays)
            {
                r.enabled = (warn && Mathf.Repeat(Time.time * 4f, 1f) < 0.55f) || live;
                r.sharedMaterial = live ? _cagePitLive : _cagePitWarn;
            }
            if (warn && v.Last != HazardPhase.Warning) Pyro(hz.WarningSeconds); // the flame jets roar as the doors part
            if (fighting && phase == HazardPhase.Active && v.Last != HazardPhase.Active)
            {
                _fx.Dust(v.Centre + Vector3.up * 0.1f, 18);
                _rig?.Shake(0.15f);
                GameAudio.Play("wall_hit", 0.7f, 0.5f);
            }
            if (fighting) v.Last = phase;
        }

        /// <summary>All the flame jets fire for <paramref name="seconds"/> (the pit opening, a robot falling in).</summary>
        public void Pyro(float seconds)
        {
            if (_jets.Count == 0) return;
            _pyroUntil = Time.time + seconds;
            GameAudio.Play("flame_hit", 0.5f, 0.8f);
        }

        /// <summary>The flame jets: a burst now and then running along the wall, and all of them at once for <see cref="Pyro"/>.</summary>
        void TickPyro(bool fighting)
        {
            if (_jets.Count == 0) return;
            bool all = Time.time < _pyroUntil;
            if (fighting && !all)
            {
                _nextPyro -= Time.deltaTime;
                if (_nextPyro <= 0f)
                {
                    _nextPyro = Random.Range(9f, 15f);
                    _pyroSweep = 0;
                    _pyroSweepNext = 0f;
                }
            }
            if (_pyroSweep >= 0)
            {
                _pyroSweepNext -= Time.deltaTime;
                if (_pyroSweepNext <= 0f)
                {
                    Jet(_jets[_pyroSweep], 6);
                    _pyroSweep++;
                    _pyroSweepNext = 0.16f;
                    if (_pyroSweep >= _jets.Count) _pyroSweep = -1;
                }
            }
            if (all && Time.frameCount % 2 == 0)
                foreach (var p in _jets) Jet(p, 1);
        }

        void Jet(Vector3 p, int puffs)
        {
            for (int i = 0; i < puffs; i++) _fx.Fire(p + Random.insideUnitSphere * 0.1f, Vector3.up * Random.Range(4f, 6.5f) + Random.insideUnitSphere * 0.4f, 1);
            if (puffs > 1) _fx.LightFlash(p + Vector3.up * 1.2f, PyroColor, 2.5f, 9f, 0.25f);
        }
    }
}
