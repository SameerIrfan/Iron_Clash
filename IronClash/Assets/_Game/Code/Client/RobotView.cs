using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Robot view: the finished model when one exists, otherwise a greybox chassis shaped by archetype, plus the
    /// base weapon, add-on weapons (smaller, on the side sockets) and shield plates that fall away when broken.
    /// Reads simulation state; never changes it.
    /// </summary>
    public sealed class RobotView : MonoBehaviour
    {
        RobotSim _sim;
        Fx _fx;
        Transform _body, _weaponPivot, _spinner;
        WeaponSim _spinnerOwner;
        Transform[] _addOnPivots = new Transform[0];
        // Add-on weapon models: the part that moves (MOVE), the part that spins (SPIN_*), and the move's rest pose
        Transform[] _addOnMove = new Transform[0], _addOnSpin = new Transform[0];
        Vector3[] _addOnRest = new Vector3[0];
        float[] _addOnSwing = new float[0];
        bool[] _addOnWasWinding = new bool[0];
        GameObject[] _shieldParts = new GameObject[0];
        bool[] _shieldDropped = new bool[0];
        Transform[] _wheels = new Transform[0];
        Vector3 _wheelAxis = Vector3.up; // greybox cylinders spin about their own up axis
        Vector3? _primarySocket, _secondarySocket, _addOn1Socket, _addOn2Socket;
        /// <summary>The model's own base weapon (WEAPON_Base in the FBX), animated by weapon type.</summary>
        Transform _modelWeapon, _modelSpin;
        Vector3 _modelWeaponRest;
        bool _wasWinding;
        float _swing;          // 0..1 visual swing progress for burst weapons
        float _smokeTimer, _wearTimer;
        Color _paint;
        float _flash, _flashTime, _flashStrength;
        Renderer[] _renderers;
        readonly System.Collections.Generic.List<Renderer> _detailed = new System.Collections.Generic.List<Renderer>(); // with a lighter mesh for far away
        short _detail = -1;
        // Wear and scorch (IronClash/Robot shader): damage = 1 - health, and health starts at the robot's condition
        MaterialPropertyBlock _wearBlock;
        float _shownDamage = -1f;
        readonly System.Collections.Generic.Dictionary<string, Mesh> _baked = new System.Collections.Generic.Dictionary<string, Mesh>();
        // Side armour (ArtBible 5): one plate comes off below 50% health, the other below 25%. The torn mounts spark.
        Transform[] _plates = new Transform[0];
        Vector3[] _plateMounts = new Vector3[0];
        Vector3[] _smokeSockets = new Vector3[0];
        int _platesOff;
        bool _rendered;
        float _sparkTimer;
        readonly System.Collections.Generic.List<GameObject> _debris = new System.Collections.Generic.List<GameObject>();
        // Final Blow: where the finisher has put this robot, what its weapon is doing, and the pieces it can break into
        bool _staged, _wrecked;
        Vector3 _stagePos, _stageTilt, _stageTiltDir;
        float _stageHeading, _stageLift, _poseWindup, _poseStrike, _poseSpin, _hulkDrop;
        int _poseAddOn = -1; // the add-on weapon the finishing move uses; -1 = the base weapon
        Transform[] _wreck = new Transform[0];
        Renderer _chassis;
        // Reach (Combat.Hull): the body's surface for seating add-ons, the striking ends of the weapons, and how far the
        // strike under way may travel before it meets the other robot or the floor
        readonly List<Vector3> _hullPoints = new List<Vector3>();
        Vector3[] _tips = new Vector3[0];
        Vector3[][] _addOnTips = new Vector3[0][];
        float _jab, _strikeReach = 1f;
        float[] _addOnReach = new float[0];
        // Jabbing weapons punch out on a steel rod that slides out of the body behind them (base weapon, shocker prongs)
        Transform _rod;
        float _rodFrom, _restBack;
        Transform[] _addOnRod = new Transform[0];
        float[] _addOnRodFrom = new float[0], _addOnBack = new float[0];
        const float AddOnJab = 0.3f;

        /// <summary>The robot it is fighting: a strike stops where it meets it instead of passing into it.</summary>
        public RobotView Opponent;
        int _held = -2; // check sheets: the weapon held at the end of its strike (-1 base, 0.. add-on), -2 none

        /// <summary>Check sheets (ReachPreview): hold a weapon (-1 the base weapon, 0.. an add-on) at the end of its strike.</summary>
        public void HoldStrike(int weapon) => _held = weapon;
        /// <summary>The top of the body above the floor.</summary>
        public float Height { get; private set; } = 0.9f;
        /// <summary>The top of the low front weapon (wedge, forks, lance, saw, claws) above the floor, for the nose footprint.</summary>
        public float NoseHeight { get; private set; } = 0.5f;

        /// <summary>How high footprint box <paramref name="i"/> (Combat.Hull: 0 the body, 1 the nose) stands.</summary>
        public float BoxHeight(int i) => i == 0 ? Height : NoseHeight;

        public float Radius => _sim.Def.Radius;
        /// <summary>How far the robot reaches forward from its centre (its footprint, Combat.Hull).</summary>
        public float Front => _sim.Def.Front;

        /// <summary>How far the robot's footprint reaches from its centre in a world direction (as it stands now).</summary>
        public float Extent(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude < 1e-6f ? Radius : Hull.Support(_sim, new Vec2(dir.normalized.x, dir.normalized.z));
        }
        /// <summary>Half the arena's width: debris stays inside the walls.</summary>
        public float ArenaHalf = 20f;
        /// <summary>The arena's corners are cut off by four more walls (ArenaDef.Octagon).</summary>
        public bool ArenaOctagon;

        /// <summary>The robot's paint job (trim, finish, pattern, number, stickers). Null = the factory look.</summary>
        IronClash.Core.Progression.Customisation _custom;

        public static RobotView Create(RobotSim sim, Color paint, Fx fx, Transform parent, IronClash.Core.Progression.Customisation custom = null)
        {
            var go = new GameObject($"Robot {sim.Slot} {sim.Def.Name}");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RobotView>();
            view._sim = sim;
            view._fx = fx;
            view._paint = paint;
            view._custom = custom;
            view.Build();
            // A Titan (Boss Brawl) is the robot as built, scaled up as a whole: everything above is in the robot's own size
            if (sim.Def.Scale != 1f) go.transform.localScale = Vector3.one * sim.Def.Scale;
            return view;
        }

        public void Bind(RobotSim sim) => _sim = sim;

        /// <summary>The robot as built (a Titan's own robot): the model is made at this size, then scaled as a whole.</summary>
        RobotDef Built => _sim.Def.Base ?? _sim.Def;

        void Build()
        {
            var def = Built;
            float r = def.Radius;
            var dark = new Color(0.16f, 0.17f, 0.19f);
            var metal = new Color(0.62f, 0.63f, 0.66f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            // Finished art replaces the greybox as soon as the Blender pipeline has produced it.
            var model = Resources.Load<GameObject>($"Robots/RB_{def.Archetype}_{def.Name.Replace(" ", "")}");
            if (model != null) BuildFromModel(model);
            else BuildGreyboxChassis(def, r, dark, metal);

            // The model carries its own base weapon (it is part of the robot's design); greybox robots get a stand-in
            if (_modelWeapon != null && _sim.Primary != null && _sim.Primary.Def.Type == def.BaseWeapon)
            {
                _weaponPivot = _modelWeapon;
                _modelWeaponRest = _modelWeapon.localPosition;
                _tips = StrikingEnd(_modelWeapon, 0.5f, out float restFront);
                // A jab reaches exactly as far as the weapon does in the rules: its Range past the robot's front
                _jab = Mathf.Max(0.1f, def.Front + _sim.Primary.Def.Range - restFront);
                if (MotionOf(_sim.Primary.Def.Type) == BaseMotion.Jab) BuildRod(def);
                NoseHeight = TopBeyond(def.Body.Front - 0.1f, _modelWeapon, _modelSpin);
                if (_modelSpin != null) { _spinner = _modelSpin; _spinnerOwner = _sim.Primary; }
            }
            else
            {
                if (_modelWeapon != null) _modelWeapon.gameObject.SetActive(false); // tests may swap the base weapon
                _modelWeapon = null;
                if (_sim.Primary != null) _weaponPivot = BuildWeapon(_sim.Primary, -1);
            }
            int n = _sim.AddOnWeapons.Length;
            _addOnPivots = new Transform[n];
            _addOnMove = new Transform[n];
            _addOnSpin = new Transform[n];
            _addOnRest = new Vector3[n];
            _addOnSwing = new float[n];
            _addOnWasWinding = new bool[n];
            _addOnTips = new Vector3[n][];
            _addOnReach = new float[n];
            _addOnRod = new Transform[n];
            _addOnRodFrom = new float[n];
            _addOnBack = new float[n];
            for (int i = 0; i < _sim.AddOnWeapons.Length; i++) _addOnPivots[i] = BuildWeapon(_sim.AddOnWeapons[i], i);
            BuildShields(r, metal);
            if (_custom != null) ApplyPaint(_custom);
            // One draw a part instead of one a paint zone; the hulk stays as it is, because burning out recolours it
            foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
                if (part.name != "WRECK_Hulk") ZoneBaker.BakePart(part, _baked);
            _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var part in _renderers)
                if (part.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && f.sharedMesh.lodCount > 1) _detailed.Add(part);
            BuildFlair(); // after the parts are gathered: the glow takes no wear, flash or damage
        }

        // ---------------------------------------------------------------- flair (Appendix A, 7c)

        Renderer _glow;
        Color _glowColour;
        string _trailKind;
        Color _trailColour;
        float _trailDist;
        Vector3 _trailLast;
        bool _trailSide;
        static Texture2D _glowTex;

        /// <summary>The underglow's shape, for the garage's swatches.</summary>
        public static Texture2D UnderglowTexture => GlowTexture();

        /// <summary>A soft rounded oblong of light: brightest under the middle, fading out past the hull.</summary>
        static Texture2D GlowTexture()
        {
            if (_glowTex != null) return _glowTex;
            const int n = 96;
            _glowTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Underglow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 4f) + Mathf.Pow(Mathf.Abs(dy), 4f), 0.25f); // a rounded square
                    float a = d >= 1f ? 0f : Mathf.Pow(1f - d * d, 1.3f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            _glowTex.SetPixels32(px);
            _glowTex.Apply(true);
            return _glowTex;
        }

        /// <summary>The underglow on the floor under the robot, and which trail it leaves (both from its paint job).</summary>
        void BuildFlair()
        {
            if (_custom == null) return;
            var glow = IronClash.Core.Progression.Flair.Glow(_custom.GlowId);
            if (glow != null && glow.Rgba != 0)
            {
                var r = Built.Radius;
                var go = Greybox.Primitive(PrimitiveType.Quad);
                go.name = "Underglow";
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.035f, 0f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.transform.localScale = new Vector3(r * 3.7f, r * 4.3f, 1f); // well past the hull, which hides the middle
                _glow = go.GetComponent<MeshRenderer>();
                var m = new Material(Greybox.ParticleAdditive);
                m.SetTexture("_BaseMap", GlowTexture());
                // Every colour about as bright as the next: a pale one would wash the floor out, a deep one would hardly show
                var hue = Greybox.Hex(glow.Rgba);
                float luma = 0.3f * hue.r + 0.59f * hue.g + 0.11f * hue.b;
                _glowColour = hue * Mathf.Clamp(0.62f / Mathf.Max(0.05f, luma), 0.5f, 1.25f);
                _glowColour.a = 1f;
                m.SetColor("_BaseColor", _glowColour);
                _glow.sharedMaterial = m;
                _glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _glow.receiveShadows = false;
                _glow.sortingOrder = 10; // after the garage's background picture, as the robot's shadow
                m.renderQueue = 3100;
            }
            var trail = IronClash.Core.Progression.Flair.Trail(_custom.TrailId);
            if (trail != null && trail.Id != IronClash.Core.Progression.Flair.None)
            {
                _trailKind = trail.Id;
                _trailColour = Greybox.Hex(IronClash.Core.Progression.Flair.TrailColour(trail.Id, _custom.GlowId));
            }
            _trailLast = transform.position;
            BuildFlag();
        }

        // ---------------------------------------------------------------- the flag

        Transform _flagMast;
        Mesh _flagMesh;
        Vector3[] _flagVerts;
        Vector3 _flagStream = Vector3.back, _flagLast;
        float _flagLength, _flagHeight, _flagPhase;
        const int FlagCols = 11, FlagRows = 5;
        /// <summary>The garage's breeze (0..1) for the flag, as if the robot were driving.</summary>
        public float PreviewWind;

        /// <summary>A flag's picture (Resources/Flair/Flag_id), or null.</summary>
        public static Texture2D FlagTexture(string id) => id == null || id == IronClash.Core.Progression.Flair.None ? null : Resources.Load<Texture2D>("Flair/Flag_" + id);

        /// <summary>A short mast at the back of the body with the flag on it, the cloth both sides (Appendix A, 7c).</summary>
        void BuildFlag()
        {
            var tex = FlagTexture(_custom.FlagId);
            if (tex == null || IronClash.Core.Progression.Flair.Flag(_custom.FlagId) == null) return;
            const float scale = 1f; // the robot itself is scaled up for a Titan, and the flag with it
            // The highest point of the body over its back third, a little off the middle (clear of a rear weapon)
            var body = Built.Body;
            var foot = new Vector3(-body.HalfWidth * 0.35f, Height, -body.Back * 0.6f);
            if (_hullPoints.Count > 0 && _body != null)
            {
                float minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (var p in _hullPoints) { minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
                float best = float.MinValue;
                foreach (var p in _hullPoints)
                {
                    if (p.z > minZ + 0.35f * (maxZ - minZ) || p.x > 0f || p.x < -body.HalfWidth * 0.6f) continue;
                    if (p.y > best) { best = p.y; foot = transform.InverseTransformPoint(_body.TransformPoint(p)); }
                }
            }
            float mastHeight = 0.8f * scale;
            _flagLength = 0.66f * scale;
            _flagHeight = 0.4f * scale;
            _flagMast = new GameObject("FlagMast").transform;
            _flagMast.SetParent(transform, false);
            _flagMast.localPosition = foot;
            var steel = new Material(Greybox.Lit) { name = "FlagMast" };
            steel.SetColor("_BaseColor", new Color(0.22f, 0.23f, 0.25f));
            if (steel.HasProperty("_Metallic")) steel.SetFloat("_Metallic", 0.7f);
            if (steel.HasProperty("_Smoothness")) steel.SetFloat("_Smoothness", 0.55f);
            var pole = Greybox.Primitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(_flagMast, false);
            pole.transform.localPosition = new Vector3(0f, mastHeight * 0.5f, 0f);
            pole.transform.localScale = new Vector3(0.045f * scale, mastHeight * 0.5f, 0.045f * scale);
            pole.GetComponent<MeshRenderer>().sharedMaterial = steel;
            var knob = Greybox.Primitive(PrimitiveType.Sphere);
            knob.name = "Finial";
            knob.transform.SetParent(_flagMast, false);
            knob.transform.localPosition = new Vector3(0f, mastHeight + 0.03f * scale, 0f);
            knob.transform.localScale = Vector3.one * 0.08f * scale;
            var gold = new Material(steel) { name = "Finial" };
            gold.SetColor("_BaseColor", new Color(0.85f, 0.66f, 0.18f));
            knob.GetComponent<MeshRenderer>().sharedMaterial = gold;
            foreach (var c in _flagMast.GetComponentsInChildren<Collider>()) Destroy(c);

            // The cloth: a grid, twice over (one side facing each way, so both are lit), moved every frame
            var cloth = new GameObject("Flag");
            cloth.transform.SetParent(_flagMast, false);
            cloth.transform.localPosition = new Vector3(0f, mastHeight - 0.02f * scale, 0f);
            int n = FlagCols * FlagRows;
            _flagVerts = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var tris = new int[(FlagCols - 1) * (FlagRows - 1) * 12];
            int t = 0;
            for (int side = 0; side < 2; side++)
                for (int j = 0; j < FlagRows; j++)
                    for (int i = 0; i < FlagCols; i++)
                    {
                        int k = side * n + j * FlagCols + i;
                        uv[k] = new Vector2(i / (FlagCols - 1f), 1f - j / (FlagRows - 1f));
                        if (i == FlagCols - 1 || j == FlagRows - 1) continue;
                        int a = k, b = k + 1, c = k + FlagCols, d = k + FlagCols + 1;
                        if (side == 0) { tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = b; tris[t++] = d; tris[t++] = c; }
                        else { tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d; }
                    }
            _flagMesh = new Mesh { name = "Flag" };
            _flagMesh.MarkDynamic();
            ShapeFlag(Vector3.back, 0.3f, 0f);
            _flagMesh.vertices = _flagVerts;
            _flagMesh.uv = uv;
            _flagMesh.triangles = tris;
            _flagMesh.RecalculateNormals();
            _flagMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3f * scale);
            cloth.AddComponent<MeshFilter>().sharedMesh = _flagMesh;
            var r = cloth.AddComponent<MeshRenderer>();
            var m = new Material(Greybox.Lit) { name = "Flag" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            _flagLast = transform.position;
            _flagPhase = _sim.Slot * 1.7f;
        }

        /// <summary>The cloth streaming along <paramref name="stream"/> (the robot's own space): it flaps faster and lies
        /// flatter in a stronger wind, and hangs a little when there is hardly any. In the wind it twists about the line it
        /// streams along, as cloth does, so its face shows to the camera above the arena rather than only its edge.</summary>
        void ShapeFlag(Vector3 stream, float wind, float time)
        {
            int n = FlagCols * FlagRows;
            float freq = 4f + 9f * wind, amp = 0.035f + 0.05f * wind;
            float droop = (1f - wind) * 0.55f;
            for (int j = 0; j < FlagRows; j++)
                for (int i = 0; i < FlagCols; i++)
                {
                    float u = i / (FlagCols - 1f), v = j / (FlagRows - 1f);
                    float x = u * _flagLength;
                    // Twisting further along the cloth, more in a stronger wind
                    float twist = (50f + 22f * wind) * (0.7f + 0.3f * u) + 8f * Mathf.Sin(time * freq * 0.5f - u * 3f) * wind;
                    var hang = Quaternion.AngleAxis(twist, stream) * Vector3.down;
                    var face = Vector3.Cross(stream, hang).normalized;
                    var p = stream * (x * (1f - 0.25f * droop * u)) + hang * (v * _flagHeight) + Vector3.down * (droop * u * u * _flagLength * 0.6f);
                    p += face * (Mathf.Sin(time * freq - u * 5.5f + v * 0.6f) * amp * u);
                    p += Vector3.up * (Mathf.Sin(time * freq * 0.7f - u * 4f) * amp * 0.35f * u);
                    _flagVerts[j * FlagCols + i] = p;
                    _flagVerts[n + j * FlagCols + i] = p;
                }
        }

        /// <summary>The flag streams away from where the robot is going, harder the faster it drives.</summary>
        void UpdateFlag()
        {
            if (_flagMesh == null) return;
            float dt = Time.deltaTime;
            var here = transform.position;
            var moved = here - _flagLast;
            _flagLast = here;
            var local = dt > 0f && moved.sqrMagnitude < 9f ? transform.InverseTransformDirection(moved / dt) : Vector3.zero;
            local.y = 0f;
            float speed = local.magnitude;
            float wind = Mathf.Clamp01(Mathf.Max(PreviewWind, 0.25f + speed / 5f)); // always a breeze in the arena
            var want = speed > 0.4f ? -local.normalized : Vector3.back;
            want = Vector3.Slerp(Vector3.back, want, Mathf.Clamp01(speed / 2f)); // a little sideways at most when turning
            if (want.z > -0.2f) { want.z = -0.2f; want.Normalize(); }
            _flagStream = Vector3.Slerp(_flagStream, want, 1f - Mathf.Exp(-dt * 6f)).normalized;
            _flagPhase += dt;
            ShapeFlag(_flagStream, wind * (_sim.Disabled ? 0.2f : 1f), _flagPhase);
            _flagMesh.vertices = _flagVerts;
            _flagMesh.RecalculateNormals();
        }

        /// <summary>The underglow breathes a little, and goes out when the robot is wrecked or knocked out of play.</summary>
        void UpdateGlow()
        {
            if (_glow == null) return;
            bool on = !_wrecked && _sim.InPlay;
            if (_glow.enabled != on) _glow.enabled = on;
            if (!on) return;
            float k = 1f + 0.15f * Mathf.Sin(Time.time * 3.1f + _sim.Slot);
            if (_sim.Disabled) k *= 0.4f;
            _glow.sharedMaterial.SetColor("_BaseColor", _glowColour * new Color(k, k, k, 1f));
        }

        /// <summary>Where a trail comes from: behind one rear corner and then the other.</summary>
        Vector3 TrailFrom()
        {
            _trailSide = !_trailSide;
            float r = Built.Radius;
            return transform.TransformPoint(new Vector3((_trailSide ? 0.55f : -0.55f) * r, 0.06f, -0.9f * r));
        }

        float TrailStep => (_trailKind == "neon" ? 0.16f : _trailKind == "sparks" ? 0.35f : 0.3f) * _sim.Def.Scale;

        /// <summary>The trail, left behind only while the robot drives fast (more than about half its top speed).</summary>
        void UpdateTrail()
        {
            var here = transform.position;
            var moved = here - _trailLast;
            moved.y = 0f;
            _trailLast = here;
            if (_trailKind == null || _staged || _wrecked || _sim.Disabled || !_sim.InPlay || Time.deltaTime <= 0f) { _trailDist = 0f; return; }
            float dist = moved.magnitude;
            if (dist > 3f || dist / Time.deltaTime < Mathf.Max(1f, _sim.Stats.Speed * 0.45f)) { _trailDist = 0f; return; }
            _trailDist += dist;
            var back = -moved.normalized;
            for (int i = 0; i < 3 && _trailDist >= TrailStep; i++)
            {
                _trailDist -= TrailStep;
                _fx.Trail(_trailKind, TrailFrom(), back, _trailColour, _sim.Def.Scale);
            }
        }

        /// <summary>The garage's look at a trail: puffs as if the robot were driving forward.</summary>
        public void PreviewTrail(float dt)
        {
            if (_trailKind == null || _fx == null) return;
            _trailDist += 5f * dt;
            for (int i = 0; i < 3 && _trailDist >= TrailStep; i++)
            {
                _trailDist -= TrailStep;
                _fx.Trail(_trailKind, TrailFrom(), -transform.forward * 2.5f, _trailColour, _sim.Def.Scale);
            }
        }

        static readonly string[] TrimParts = { "Top", "Deck", "Spoiler", "Nose", "FrontPlate", "Wedge" };

        /// <summary>The mastery finishes must read as something earned, even where there is little to reflect: chrome mirrors a
        /// studio the robot shader fakes, candy deepens the colour and lets it glow faintly from under the lacquer. The colour stays the
        /// corner's, so both players still tell the robots apart.</summary>
        static void MasteryFinish(Material body, string finish)
        {
            if (!body.HasProperty("_BaseColor") || (finish != "chrome" && finish != "candy")) return;
            var b = body.GetColor("_BaseColor");
            if (finish == "chrome")
            {
                // a mirror goes dark in an arena with little to reflect: the robot shader fakes a studio for it to mirror
                if (body.HasProperty("_Chrome")) body.SetFloat("_Chrome", 1f);
                else body.SetColor("_BaseColor", Color.Lerp(b, new Color(0.9f, 0.92f, 0.95f), 0.4f)); // greybox: just lighter
                return;
            }
            Color.RGBToHSV(b, out float h, out float s, out float v);
            var deep = Color.HSVToRGB(h, Mathf.Min(1f, s * 1.15f), v * 0.78f);
            body.SetColor("_BaseColor", deep);
            if (body.HasProperty("_EmissionColor")) body.SetColor("_EmissionColor", deep * 0.28f);
        }

        /// <summary>
        /// Paint (GDD 12, cosmetic only): the trim colour goes on the trim parts (the models' M_Accent zone, the greybox
        /// deck and plates), the finish sets how the body paint shines, and pattern, number and stickers go over it
        /// (PaintLayout). The body stays the corner colour in battle.
        /// </summary>
        void ApplyPaint(IronClash.Core.Progression.Customisation c)
        {
            c = IronClash.Core.Progression.Cosmetics.Clean(c);
            var trim = Greybox.Hex(c.SecondaryColor);
            // candy: a deep wet gloss; chrome: a mirror (the mastery finishes, Appendix A 7b)
            (float smooth, float metal) finish = c.FinishId switch { "matte" => (0.12f, 0f), "metallic" => (0.78f, 0.85f), "candy" => (0.93f, 0.35f), "chrome" => (0.95f, 0.8f), _ => (0.45f, 0.1f) };
            Material trimMat = null;
            var bodies = new List<(Matrix4x4 at, Material mat)>(); // one per place on the robot: the pattern runs on across the parts
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    bool isBody = m.name.StartsWith("M_Primary") || (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor") == _paint);
                    // Trim: the models' steel accent zone (M_Secondary is most of the body on some models and would hide the corner colour)
                    bool isTrim = m.name.StartsWith("M_Accent") || System.Array.IndexOf(TrimParts, r.gameObject.name) >= 0;
                    if (isBody)
                    {
                        var at = _body.worldToLocalMatrix * r.transform.localToWorldMatrix;
                        var body = bodies.Find(b => b.at == at).mat;
                        if (body == null)
                        {
                            body = new Material(m);
                            if (body.HasProperty("_Smoothness")) body.SetFloat("_Smoothness", finish.smooth);
                            if (body.HasProperty("_Metallic")) body.SetFloat("_Metallic", finish.metal);
                            MasteryFinish(body, c.FinishId);
                            PaintLayout.Apply(body, Built, c, at);
                            bodies.Add((at, body));
                        }
                        mats[i] = body;
                        changed = true;
                    }
                    else if (isTrim)
                    {
                        if (trimMat == null)
                        {
                            trimMat = new Material(m);
                            trimMat.SetColor("_BaseColor", trim);
                        }
                        mats[i] = trimMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Hit flash: the robot's own colours brighten for a moment and it kicks, so every hit reads.</summary>
        public void Flash(float strength = 1f)
        {
            _flash = _flashTime = 0.07f + 0.05f * strength;
            _flashStrength = 0.08f + 0.08f * strength; // linear light: 0.16 already looks like 40% white
            SetOnAll("_Flash", _flashStrength);
            _body.localScale = Vector3.one * (1f + 0.06f * strength);
        }

        void UpdateFlash()
        {
            if (_body.localScale.x > 1f) _body.localScale = Vector3.MoveTowards(_body.localScale, Vector3.one, Time.deltaTime * 0.8f);
            if (_flash <= 0f) return;
            _flash -= Time.deltaTime;
            SetOnAll("_Flash", _flashStrength * Mathf.Max(0f, _flash / _flashTime));
        }

        const float DetailLines = 85f;

        /// <summary>
        /// The lighter meshes (ArtBible 6) when a metre is drawn smaller than DetailLines lines high: always in the fight on
        /// Low and Medium, at the far side on High, never close up. It changes back a little later, so it does not flicker.
        /// </summary>
        void UpdateDetail()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float lines = cam.pixelHeight * (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp ? urp.renderScale : 1f);
            float metre = lines / (2f * Vector3.Distance(cam.transform.position, transform.position) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            short detail = (short)(metre < DetailLines * (_detail == 1 ? 1.1f : 1f) ? 1 : 0);
            if (detail == _detail) return;
            _detail = detail;
            foreach (var r in _detailed) if (r != null) r.forceMeshLod = detail;
        }

        void SetOnAll(string property, float value)
        {
            foreach (var r in _renderers)
                if (r != null && !(r is ParticleSystemRenderer)) Set(r, property, value);
        }

        void Set(Renderer r, string property, float value)
        {
            _wearBlock ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_wearBlock);
            _wearBlock.SetFloat(property, value);
            r.SetPropertyBlock(_wearBlock);
        }

        /// <summary>Shield plates: hazard-striped steel on the zones each shield covers.</summary>
        void BuildShields(float r, Color metal)
        {
            _shieldParts = new GameObject[_sim.Shields.Length];
            _shieldDropped = new bool[_sim.Shields.Length];
            var stripe = new Color(0.95f, 0.75f, 0.1f);
            for (int i = 0; i < _sim.Shields.Length; i++)
            {
                var def = _sim.Shields[i].Def;
                var root = new GameObject("Shield_" + def.Type).transform;
                root.SetParent(_body, false);
                _shieldParts[i] = root.gameObject;
                if (BuildShieldModel(def, root, r)) continue;
                // Sized to sit snugly on the robot: low, thin plates just outside the wheels and bumpers
                if (def.Protects(HitZone.Front))
                {
                    var plate = Greybox.Box(root, new Vector3(0, 0.34f, r * 0.98f), new Vector3(r * 1.4f, 0.42f, 0.07f), metal, "ShieldFront");
                    plate.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
                    Greybox.Box(root, new Vector3(0, 0.44f, r * 1.0f), new Vector3(r * 1.1f, 0.06f, 0.03f), stripe, "Stripe");
                }
                if (def.Protects(HitZone.Side))
                    foreach (var x in new[] { -1f, 1f })
                    {
                        Greybox.Box(root, new Vector3(x * r * 0.97f, 0.28f, 0), new Vector3(0.05f, 0.3f, r * 1.3f), metal, "ShieldSide");
                        Greybox.Box(root, new Vector3(x * r * 1.0f, 0.3f, 0), new Vector3(0.02f, 0.06f, r * 1.0f), stripe, "Stripe");
                    }
                if (def.Protects(HitZone.Rear))
                    Greybox.Box(root, new Vector3(0, 0.36f, -r * 0.92f), new Vector3(r * 1.3f, 0.36f, 0.07f), metal, "ShieldRear");
                _shieldParts[i] = root.gameObject;
            }
        }

        /// <summary>
        /// Shield models (built for a 1 m robot, scaled to this one): the Front Shield across the nose; Wrap Armour as a
        /// skirt down each side (mirrored for the far side) and a plate across the back.
        /// </summary>
        bool BuildShieldModel(ShieldDef def, Transform root, float r)
        {
            var model = Resources.Load<GameObject>("Shields/SH_" + def.Type);
            if (model == null) return false;
            if (def.Type == ShieldType.FrontShield)
            {
                var inst = Instantiate(model, root, false);
                inst.transform.localPosition = new Vector3(0f, 0.12f, r * 0.98f);
                inst.transform.localScale = new Vector3(r, 1f, 1f);
                inst.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                return true;
            }
            foreach (var side in new[] { 1f, -1f })
            {
                // One instance per side: the skirt runs the robot's length; the rear plate is kept on the first only
                var inst = Instantiate(model, root, false);
                var skirt = inst.transform.Find("Side");
                var rear = inst.transform.Find("Rear");
                // Turn the skirt's outer (striped) face outwards, whichever way the export mirrored X
                var mf = skirt != null ? skirt.GetComponent<MeshFilter>() : null;
                float outward = mf != null && mf.sharedMesh.bounds.center.x < 0f ? -1f : 1f;
                float sx = side * outward;
                inst.transform.localPosition = new Vector3(side * r * 0.92f, 0.12f, 0f);
                inst.transform.localScale = new Vector3(sx, 1f, r);
                if (rear == null) continue;
                if (side < 0f) { rear.gameObject.SetActive(false); continue; }
                rear.localPosition = new Vector3(-side * r * 0.92f / sx, 0f, -0.9f);
                rear.localScale = new Vector3(r, 1f, 1f / r);
            }
            return true;
        }

        void BuildFromModel(GameObject model)
        {
            var inst = Instantiate(model, _body, false);
            inst.name = model.name;
            _wheelAxis = Vector3.right;
            var wheels = new System.Collections.Generic.List<Transform>();
            var plates = new System.Collections.Generic.List<Transform>();
            var smoke = new System.Collections.Generic.List<Vector3>();
            var wreck = new System.Collections.Generic.List<Transform>();
            foreach (var child in inst.GetComponentsInChildren<Transform>(true))
            {
                // Sockets are read in the body's space, whatever nesting the FBX import produced.
                if (child.name.StartsWith("Wheel_")) wheels.Add(child);
                else if (child.name == "Plate_L" || child.name == "Plate_R") plates.Add(child);
                else if (child.name.StartsWith("WRECK_")) wreck.Add(child);
                else if (child.name == "Chassis") _chassis = child.GetComponent<Renderer>();
                else if (child.name.StartsWith("FX_Smoke")) smoke.Add(_body.InverseTransformPoint(child.position));
                else if (child.name == "SOCKET_Primary") _primarySocket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_Secondary") _secondarySocket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_AddOn1") _addOn1Socket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_AddOn2") _addOn2Socket = _body.InverseTransformPoint(child.position);
                else if (child.name == "WEAPON_Base") _modelWeapon = child;
                else if (child.name.StartsWith("SPIN_")) _modelSpin = child;
            }
            _wheels = wheels.ToArray();
            _wreck = wreck.ToArray();
            // The body's surface (no weapon, wreck pieces, distant copies or the plates that come off)
            foreach (var f in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || !IsHull(f.transform, inst.transform)) continue;
                var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var verts = f.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i += 2) _hullPoints.Add(toBody.MultiplyPoint3x4(verts[i]));
            }
            foreach (var p in _hullPoints) Height = Mathf.Max(Height, p.y);
            _smokeSockets = smoke.ToArray();
            if (plates.Count == 2 && Random.value < 0.5f) plates.Reverse(); // either side can go first
            _plates = plates.ToArray();
            _plateMounts = new Vector3[_plates.Length];
            for (int i = 0; i < _plates.Length; i++) _plateMounts[i] = _body.InverseTransformPoint(_plates[i].position);

            // Recolour the primary paint zone (customisation stays cosmetic: GDD 12).
            Material painted = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("M_Primary")) continue;
                    if (painted == null)
                    {
                        painted = new Material(mats[i]);
                        painted.SetColor("_BaseColor", _paint);
                    }
                    mats[i] = painted;
                }
                r.sharedMaterials = mats;
            }
        }

        void BuildGreyboxChassis(RobotDef def, float r, Color dark, Color metal)
        {
            // Chassis by archetype: shape language from the art bible.
            switch (def.Archetype)
            {
                case Archetype.Juggernaut:
                case Archetype.Vanguard:
                    Greybox.Box(_body, new Vector3(0, 0.35f, 0), new Vector3(r * 1.9f, 0.5f, r * 1.7f), _paint, "Hull");
                    var wedge = Greybox.Box(_body, new Vector3(0, 0.45f, r * 0.75f), new Vector3(r * 1.9f, 0.12f, r * 0.7f), metal, "Wedge");
                    wedge.transform.localRotation = Quaternion.Euler(25f, 0, 0);
                    Greybox.Box(_body, new Vector3(0, 0.7f, -r * 0.2f), new Vector3(r * 1.2f, 0.25f, r * 0.9f), dark, "Deck");
                    break;
                case Archetype.Striker:
                case Archetype.Ripper:
                    Greybox.Box(_body, new Vector3(0, 0.35f, 0), new Vector3(r * 1.3f, 0.35f, r * 1.9f), _paint, "Hull");
                    var nose = Greybox.Box(_body, new Vector3(0, 0.32f, r * 0.95f), new Vector3(r * 0.9f, 0.25f, r * 0.5f), metal, "Nose");
                    nose.transform.localRotation = Quaternion.Euler(15f, 0, 0);
                    Greybox.Box(_body, new Vector3(0, 0.62f, -r * 0.4f), new Vector3(r * 0.7f, 0.2f, r * 0.6f), dark, "Spoiler");
                    break;
                default: // Brawler
                    Greybox.Box(_body, new Vector3(0, 0.45f, 0), new Vector3(r * 1.6f, 0.6f, r * 1.6f), _paint, "Hull");
                    Greybox.Box(_body, new Vector3(0, 0.82f, -r * 0.1f), new Vector3(r * 1.1f, 0.18f, r * 1.0f), dark, "Top");
                    Greybox.Box(_body, new Vector3(0, 0.45f, r * 0.82f), new Vector3(r * 1.5f, 0.45f, 0.08f), metal, "ShieldFront");
                    break;
            }

            // Drive
            if (def.Drive == DriveType.Treads)
            {
                Greybox.Box(_body, new Vector3(-r * 0.95f, 0.25f, 0), new Vector3(0.3f, 0.5f, r * 1.9f), dark, "TreadL");
                Greybox.Box(_body, new Vector3(r * 0.95f, 0.25f, 0), new Vector3(0.3f, 0.5f, r * 1.9f), dark, "TreadR");
            }
            else
            {
                _wheels = new Transform[4];
                int i = 0;
                foreach (var x in new[] { -1f, 1f })
                foreach (var z in new[] { -1f, 1f })
                {
                    var w = Greybox.Prim(PrimitiveType.Cylinder, _body, new Vector3(x * r * 0.88f, 0.28f, z * r * 0.55f),
                        new Vector3(0.56f, 0.1f, 0.56f), dark, "Wheel");
                    w.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    _wheels[i++] = w.transform;
                }
            }
        }

        /// <summary>Builds a weapon: slot -1 is the base weapon, 0 and 1 are add-ons (right and left side, smaller).</summary>
        Transform BuildWeapon(WeaponSim sim, int slot)
        {
            var w = sim.Def;
            float r = Built.Radius;
            var metal = new Color(0.72f, 0.73f, 0.76f);
            var dark = new Color(0.2f, 0.2f, 0.22f);
            var accent = new Color(0.95f, 0.55f, 0.1f);
            bool primary = slot < 0;
            var pivot = new GameObject(primary ? "BaseWeapon" : "AddOn" + slot).transform;
            pivot.SetParent(_body, false);
            float side = slot == 1 ? -1f : 1f;
            pivot.localPosition = primary
                ? _primarySocket ?? new Vector3(0, 0.9f, r * 0.35f)
                : (slot == 0 ? _addOn1Socket ?? _secondarySocket : _addOn2Socket) ?? new Vector3(side * r * 0.62f, 0.75f, r * 0.5f);
            if (!primary)
            {
                // The owner's add-on weapon modules (ArtSource/blender/build_addons.py), bolted on the socket
                var model = Resources.Load<GameObject>("Weapons/WP_" + w.Type);
                if (model != null)
                {
                    var inst = Instantiate(model, pivot, false);
                    inst.name = model.name;
                    WeaponLook.Apply(inst, w.Tier); // trim, extra plating and lights of the weapon's tier
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "MOVE") { _addOnMove[slot] = t; _addOnRest[slot] = t.localPosition; }
                        else if (t.name.StartsWith("SPIN_")) _addOnSpin[slot] = t;
                    }
                    if (_hullPoints.Count > 0) MountAtFront(pivot, w, side, slot, inst);
                    if (_addOnMove[slot] != null) _addOnTips[slot] = StrikingEnd(_addOnMove[slot], 0.25f, out _);
                    if (w.Type == WeaponType.ElectricShocker && _addOnMove[slot] != null && _addOnMove[slot].TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    {
                        var mv = _addOnMove[slot];
                        _addOnBack[slot] = mf.sharedMesh.bounds.min.z + 0.03f;
                        _addOnRodFrom[slot] = _addOnRest[slot].z + _addOnBack[slot] - 0.06f;
                        var rod = Greybox.Box(mv.parent, new Vector3(_addOnRest[slot].x, _addOnRest[slot].y, _addOnRodFrom[slot]), new Vector3(0.07f, 0.07f, 0.01f), new Color(0.55f, 0.56f, 0.6f), "JabRod");
                        rod.SetActive(false);
                        _addOnRod[slot] = rod.transform;
                    }
                    return pivot;
                }
                pivot.localScale = Vector3.one * 0.7f; // greybox stand-in: a smaller auxiliary version
            }

            float reach = r + w.Range;
            switch (w.Type)
            {
                case WeaponType.SledgeHammer:
                    Greybox.Box(pivot, new Vector3(0, 0, reach * 0.45f), new Vector3(0.14f, 0.14f, reach * 0.9f), dark, "Shaft");
                    Greybox.Box(pivot, new Vector3(0, -0.1f, reach * 0.9f), new Vector3(0.7f, 0.45f, 0.45f), metal, "Head");
                    break;
                case WeaponType.Flamethrower:
                    var nozzle = Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.2f, r * 0.8f), new Vector3(0.22f, r * 0.45f, 0.22f), dark, "Nozzle");
                    nozzle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.05f, -r * 0.2f), new Vector3(0.4f, 0.3f, 0.4f), accent, "Tank");
                    break;
                case WeaponType.Chainsaw:
                    Greybox.Box(pivot, new Vector3(0, -0.3f, r * 0.75f + w.Range * 0.5f), new Vector3(0.08f, 0.28f, w.Range + r * 0.5f), metal, "Bar");
                    Greybox.Box(pivot, new Vector3(0, -0.3f, r * 0.3f), new Vector3(0.3f, 0.35f, 0.4f), accent, "Motor");
                    break;
                case WeaponType.ElectricShocker:
                    Greybox.Box(pivot, new Vector3(-0.15f, -0.3f, r * 0.7f + w.Range * 0.4f), new Vector3(0.06f, 0.06f, w.Range * 0.8f + r * 0.4f), dark, "ProngL");
                    Greybox.Box(pivot, new Vector3(0.15f, -0.3f, r * 0.7f + w.Range * 0.4f), new Vector3(0.06f, 0.06f, w.Range * 0.8f + r * 0.4f), dark, "ProngR");
                    Greybox.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, -0.2f, r * 0.4f), Vector3.one * 0.35f, new Color(0.3f, 0.8f, 1f), "Coil", unlit: true);
                    break;
                case WeaponType.ShockClaws:
                    foreach (var x in new[] { -0.28f, 0.28f })
                    {
                        var claw = Greybox.Box(pivot, new Vector3(x, -0.45f, r * 0.75f + w.Range * 0.35f), new Vector3(0.12f, 0.16f, w.Range * 0.7f), metal, "Claw");
                        claw.transform.localRotation = Quaternion.Euler(12f, -x * 30f, 0);
                        Greybox.Prim(PrimitiveType.Sphere, pivot, new Vector3(x, -0.5f, r * 0.75f + w.Range * 0.7f), Vector3.one * 0.14f, new Color(0.35f, 0.8f, 1f), "ClawTip", unlit: true);
                    }
                    break;
                case WeaponType.Rammer:
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.35f, r * 0.6f), new Vector3(0.22f, r * 0.4f, 0.22f), metal, "Piston").transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    Greybox.Box(pivot, new Vector3(0, -0.35f, r * 0.75f + w.Range * 0.5f), new Vector3(0.55f, 0.4f, 0.25f), dark, "RamHead");
                    break;
                case WeaponType.Wedge:
                    var wedge = Greybox.Box(pivot, new Vector3(0, -0.6f, r * 0.85f), new Vector3(r * 1.9f, 0.08f, r * 0.8f), metal, "Wedge");
                    wedge.transform.localRotation = Quaternion.Euler(18f, 0, 0);
                    break;
                case WeaponType.SpikeLance:
                    foreach (var x in new[] { -0.18f, 0.18f })
                        Greybox.Box(pivot, new Vector3(x, -0.45f, r * 0.7f + w.Range * 0.5f), new Vector3(0.08f, 0.08f, w.Range + r * 0.4f), metal, "Spike");
                    break;
                case WeaponType.SawDisc:
                    _spinner = new GameObject("Saw").transform;
                    _spinnerOwner = sim;
                    _spinner.SetParent(pivot, false);
                    _spinner.localPosition = new Vector3(0, -0.35f, r * 0.75f + w.Range * 0.4f);
                    var disc = Greybox.Prim(PrimitiveType.Cylinder, _spinner, Vector3.zero, new Vector3(0.75f, 0.03f, 0.75f), metal, "Disc");
                    disc.transform.localRotation = Quaternion.Euler(0, 0, 90f); // vertical saw
                    break;
                case WeaponType.LifterForks:
                    foreach (var x in new[] { -0.3f, 0.3f })
                        Greybox.Box(pivot, new Vector3(x, -0.62f, r * 0.75f + w.Range * 0.45f), new Vector3(0.14f, 0.06f, w.Range + r * 0.3f), accent, "Fork");
                    break;
                case WeaponType.SpinningBlade:
                    // Horizontal bar spinner; its tips trace the weapon's full 360° reach.
                    _spinnerOwner = sim;
                    _spinner = new GameObject("Spinner").transform;
                    _spinner.SetParent(pivot, false);
                    _spinner.localPosition = new Vector3(0, -0.05f, -r * 0.35f);
                    Greybox.Box(_spinner, Vector3.zero, new Vector3((r + w.Range) * 1.9f, 0.08f, 0.32f), metal, "Bar");
                    Greybox.Box(_spinner, new Vector3((r + w.Range) * 0.9f, 0, 0), new Vector3(0.2f, 0.12f, 0.42f), accent, "TipA");
                    Greybox.Box(_spinner, new Vector3(-(r + w.Range) * 0.9f, 0, 0), new Vector3(0.2f, 0.12f, 0.42f), accent, "TipB");
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.12f, -r * 0.35f), new Vector3(0.35f, 0.1f, 0.35f), dark, "Hub");
                    break;
                default:
                    Greybox.Box(pivot, new Vector3(0, -0.2f, r * 0.8f), new Vector3(0.3f, 0.3f, w.Range), metal, w.Type.ToString());
                    break;
            }
            return pivot;
        }

        /// <summary>Final Blow: the finisher places the robot. <paramref name="tilt"/> leans it, x about the axis across <paramref name="along"/>.</summary>
        public void Stage(Vector3 pos, float heading, float lift, Vector3 tilt, Vector3? along = null)
        {
            _staged = true;
            float limit = ArenaHalf - Radius; // a finisher beside the wall stays inside it
            _stagePos = new Vector3(Mathf.Clamp(pos.x, -limit, limit), pos.y, Mathf.Clamp(pos.z, -limit, limit));
            float diag = (Mathf.Abs(_stagePos.x) + Mathf.Abs(_stagePos.z)) * 0.70710678f;
            if (ArenaOctagon && diag > limit)
            {
                // Back off a corner wall along its facing
                var n = new Vector3(Mathf.Sign(_stagePos.x), 0f, Mathf.Sign(_stagePos.z)) * 0.70710678f;
                _stagePos -= n * (diag - limit);
            }
            _stageHeading = heading;
            _stageLift = lift;
            _stageTilt = tilt;
            _stageTiltDir = along ?? Vector3.zero;
        }

        /// <summary>Back to where the simulation has it (the garage's victory pose preview is over).</summary>
        public void Unstage()
        {
            _staged = false;
            Pose(0f, 0f, 0f);
        }

        /// <summary>Final Blow: what the base weapon is doing (0..1 each).</summary>
        public void Pose(float windup, float strike, float spin)
        {
            _poseAddOn = -1;
            _poseWindup = windup;
            _poseStrike = strike;
            _poseSpin = spin;
        }

        /// <summary>Final Blow with an add-on weapon: what add-on <paramref name="index"/> is doing; the base weapon rests.</summary>
        public void PoseAddOn(int index, float windup, float strike, float spin)
        {
            _poseAddOn = index;
            _poseWindup = windup;
            _poseStrike = strike;
            _poseSpin = spin;
        }

        /// <summary>
        /// Worn areas show it: a failing area trails smoke and spits sparks now and then; a stalled drive scrapes, a power
        /// cut crackles, a jammed weapon smokes. Damaged (not yet failing) areas give the odd spark.
        /// </summary>
        void WornAreas()
        {
            if (_sim.Disabled || _sim.Wear == null) return;
            var fwd = transform.forward;
            var right = transform.right;
            var body = _sim.Def.Body;
            Vector3 At(int area) => area switch
            {
                0 => transform.position + fwd * (body.Front * 0.8f) + Vector3.up * 0.6f,
                1 => transform.position + right * (body.HalfWidth * 0.9f * _sim.DriveSide) + Vector3.up * 0.15f,
                2 => transform.position - fwd * (body.Back * 0.7f) + Vector3.up * 0.75f,
                _ => transform.position + Vector3.up * 0.85f + Random.insideUnitSphere * 0.3f,
            };
            _wearTimer -= Time.deltaTime;
            if (_wearTimer <= 0f)
            {
                _wearTimer = 0.35f;
                for (int i = 0; i < _sim.Wear.Length; i++)
                {
                    int level = Malfunctions.Level(_sim.Wear[i]);
                    if (level == 2) { _fx.Smoke(At(i)); if (Random.value < 0.3f) _fx.Sparks(At(i), 3); }
                    else if (level == 1 && Random.value < 0.12f) _fx.Sparks(At(i), 2);
                }
            }
            if (_sim.StallTimer > 0f && Random.value < 0.4f) _fx.Sparks(At(1), 2);
            if (_sim.PowerCutTimer > 0f && Random.value < 0.35f) _fx.Electric(At(2) + Random.insideUnitSphere * 0.25f, 2);
            if (_sim.WeaponCutTimer > 0f && Random.value < 0.25f) _fx.Smoke(At(0));
        }

        /// <summary>The working end of a weapon (add-on <paramref name="addOn"/>, or the base weapon for -1), in the world.</summary>
        public Vector3 WeaponTip(int addOn)
        {
            var fwd = transform.forward;
            if (addOn >= 0 && addOn < _addOnPivots.Length && _addOnPivots[addOn] != null)
                return _addOnPivots[addOn].position + fwd * 0.45f + Vector3.up * 0.1f;
            // The base weapon lands just past the robot's front
            return transform.position + fwd * (_sim.Def.Front + 0.15f) + Vector3.up * 0.5f;
        }

        /// <summary>Places the robot between two simulation snapshots and animates parts.</summary>
        public void Render(Vec2 prevPos, float prevHeading, float alpha)
        {
            var pos = Vector3.Lerp(Greybox.World(prevPos), Greybox.World(_sim.Pos), alpha);
            float heading = Mathf.LerpAngle(prevHeading * Mathf.Rad2Deg, _sim.Heading * Mathf.Rad2Deg, alpha);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, heading, 0));
            if (_staged)
            {
                var turn = Quaternion.Euler(0f, _stageHeading, 0f);
                // Lean about the robot's middle, in the direction of the blow
                var lean = _stageTiltDir == Vector3.zero
                    ? turn * Quaternion.Euler(_stageTilt)
                    : Quaternion.AngleAxis(-_stageTilt.x, Vector3.Cross(Vector3.up, _stageTiltDir)) * turn * Quaternion.Euler(0f, 0f, _stageTilt.z);
                var middle = Vector3.up * 0.45f;
                transform.SetPositionAndRotation(_stagePos + Vector3.up * (_stageLift - _hulkDrop) + middle - lean * middle, lean);
            }

            float forwardSpeed = Vector3.Dot(Greybox.World(_sim.Vel + _sim.Knock), transform.forward);
            foreach (var w in _wheels) w.Rotate(_wheelAxis, forwardSpeed * 190f * Time.deltaTime, Space.Self);

            AnimateWeapon();
            DropBrokenShields();
            UpdateFlash();
            UpdateDetail();
            UpdateGlow();
            UpdateTrail();
            UpdateFlag();

            // Damage read-out: wear and scorch on the paint, smoke once badly hurt, tilt when disabled.
            float hp = _sim.HealthFraction;
            ShowDamage(1f - hp);
            UpdatePlates(hp);
            _smokeTimer -= Time.deltaTime;
            if (hp < 0.35f && _smokeTimer <= 0f)
            {
                _fx.Smoke(_smokeSockets.Length > 0 ? _body.TransformPoint(_smokeSockets[Random.Range(0, _smokeSockets.Length)])
                                                   : transform.position + Vector3.up * 0.9f);
                _smokeTimer = Mathf.Lerp(0.05f, 0.3f, hp / 0.35f);
            }
            if (_wrecked) _hulkDrop = Mathf.MoveTowards(_hulkDrop, 0.22f, Time.deltaTime * 1.5f); // off its wheels, onto the floor
            if (_sim.Disabled && (!_staged || _wrecked))
                _body.localRotation = Quaternion.Slerp(_body.localRotation, _wrecked ? Quaternion.Euler(4f, 0f, 6f) : Quaternion.Euler(12f, 0, 18f), Time.deltaTime * 4f);
            WornAreas();
            if (_sim.StunTimer > 0f && Random.value < 0.3f)
                _fx.Electric(transform.position + Vector3.up * 0.6f + Random.insideUnitSphere * 0.5f, 2);
            _rendered = true;
        }

        /// <summary>
        /// Side plates come off as health drops: one at Heavily Damaged (below 50%), both at Critical (below 25%).
        /// In a fight the plate is thrown off and lands in the arena; a robot that starts below the line (low
        /// condition, the garage, the check sheet) is shown without it. Torn mounts spark from then on.
        /// </summary>
        void UpdatePlates(float hp)
        {
            int want = Mathf.Min(_plates.Length, hp < 0.25f ? 2 : hp < 0.5f ? 1 : 0);
            while (_platesOff < want)
            {
                var plate = _plates[_platesOff++];
                if (_rendered) ThrowPlate(plate);
                else plate.gameObject.SetActive(false);
            }
            if (_platesOff == 0 || _fx == null) return;
            _sparkTimer -= Time.deltaTime;
            if (_sparkTimer > 0f) return;
            _sparkTimer = Random.Range(0.3f, 1.1f) * (hp < 0.25f ? 0.6f : 1f);
            _fx.Sparks(_body.TransformPoint(_plateMounts[Random.Range(0, _platesOff)]) + Random.insideUnitSphere * 0.12f, 6);
        }

        /// <summary>
        /// The loser of a Final Blow comes apart. Level 1: plates, shields and two wheels. Level 2: every wheel, the weapons
        /// and half the bodywork. Level 3: everything but the burnt-out hulk.
        /// </summary>
        public void Wreck(int level, Vector3 blow)
        {
            if (_wrecked) return;
            _wrecked = true;
            _flash = Mathf.Min(_flash, 0.0001f);
            UpdateFlash();
            float power = 0.75f + 0.2f * level;
            for (; _platesOff < _plates.Length; _platesOff++) ThrowPart(_plates[_platesOff], blow, power);
            for (int i = 0; i < _shieldParts.Length; i++)
            {
                if (_shieldDropped[i]) continue;
                _shieldDropped[i] = true;
                ThrowPart(_shieldParts[i].transform, blow, power);
            }
            int wheels = level == 1 ? Mathf.Min(2, _wheels.Length) : _wheels.Length;
            var kept = new System.Collections.Generic.List<Transform>();
            int skip = Random.Range(0, 2);
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (level == 1 && (i % 2 != skip || wheels <= 0)) { kept.Add(_wheels[i]); continue; }
                wheels--;
                ThrowPart(_wheels[i], blow, power);
            }
            _wheels = kept.ToArray();
            if (level >= 2)
            {
                if (_weaponPivot != null) ThrowPart(_weaponPivot, blow, power);
                if (_flagMast != null) { ThrowPart(_flagMast, blow, power); _flagMast = null; _flagMesh = null; } // the flag goes with the weapons
                foreach (var a in _addOnPivots) if (a != null) ThrowPart(a, blow, power);
                _weaponPivot = _modelWeapon = null;
                _spinner = null;
                _addOnPivots = new Transform[0];
                if (_wreck.Length > 0 && _chassis != null)
                {
                    _chassis.enabled = false;
                    int off = level == 2 ? _wreck.Length / 2 : _wreck.Length;
                    for (int i = 0; i < _wreck.Length; i++)
                    {
                        var piece = _wreck[i];
                        piece.gameObject.SetActive(true);
                        if (piece.name != "WRECK_Hulk") { if (off-- > 0) ThrowPart(piece, blow, power); }
                        else if (level == 3)
                        {
                            // Burnt out
                            var r = piece.GetComponent<Renderer>();
                            _wearBlock ??= new MaterialPropertyBlock();
                            r.GetPropertyBlock(_wearBlock);
                            _wearBlock.SetColor("_BaseColor", new Color(0.09f, 0.08f, 0.075f));
                            r.SetPropertyBlock(_wearBlock);
                            _wearBlock.Clear();
                        }
                    }
                }
            }
            Debug.Log($"[IronClash] {name} wrecked at level {level}: {_debris.Count} loose parts");
        }

        const int DebrisLayer = 2; // Ignore Raycast: pieces hit the floor and walls, not each other

        void ThrowPart(Transform part, Vector3 blow, float power)
        {
            Detach(part);
            var rb = part.gameObject.AddComponent<Rigidbody>();
            rb.mass = 4f;
            var b = new Bounds(part.position, Vector3.zero);
            foreach (var r in part.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            var outward = b.center - transform.position;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Random.onUnitSphere;
            var v = (outward * Random.Range(2.2f, 4.4f) + blow * Random.Range(1f, 2.6f)) * power;
            v.y = Random.Range(2.5f, 5.5f) * power;
            rb.linearVelocity = v;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            if (_fx != null) _fx.Sparks(b.center, 10);
        }

        /// <summary>A part leaves the robot: no more hit flashes or wear updates for it; it lands on the arena floor.</summary>
        void Detach(Transform plate)
        {
            foreach (var r in plate.GetComponentsInChildren<Renderer>(true))
            {
                int i = System.Array.IndexOf(_renderers, r);
                if (i < 0) continue;
                Set(r, "_Flash", 0f);
                _renderers[i] = null;
            }
            var arena = transform.parent;
            plate.SetParent(arena, true);
            _debris.Add(plate.gameObject);

            // Tumbles off on simple physics and settles on an invisible floor at the robot's ground level
            var floor = arena != null ? arena.Find("Debris Floor") : null;
            if (floor == null)
            {
                Physics.IgnoreLayerCollision(DebrisLayer, DebrisLayer, true);
                floor = new GameObject("Debris Floor").transform;
                floor.SetParent(arena, false);
                floor.position = new Vector3(0f, (_staged ? _stagePos.y : transform.position.y) - 0.5f, 0f);
                floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(400f, 1f, 400f);
                for (int i = 0; i < 4; i++)
                {
                    var wall = floor.gameObject.AddComponent<BoxCollider>();
                    bool x = i < 2;
                    float s = i % 2 == 0 ? 1f : -1f;
                    wall.center = new Vector3(x ? s * (ArenaHalf + 1f) : 0f, 10f, x ? 0f : s * (ArenaHalf + 1f));
                    wall.size = new Vector3(x ? 2f : 400f, 20f, x ? 400f : 2f);
                }
                for (int i = 0; ArenaOctagon && i < 4; i++)
                {
                    // The octagon's corner walls, turned to face the middle
                    var corner = new GameObject("Corner Wall").transform;
                    corner.SetParent(floor, false);
                    corner.localRotation = Quaternion.Euler(0f, 45f + 90f * i, 0f);
                    var wall = corner.gameObject.AddComponent<BoxCollider>();
                    wall.center = new Vector3(0f, 10f, ArenaHalf + 1f);
                    wall.size = new Vector3(400f, 20f, 2f);
                }
            }
            foreach (var mf in plate.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var box = mf.gameObject.AddComponent<BoxCollider>();
                var b = mf.sharedMesh.bounds;
                box.center = b.center;
                box.size = Vector3.Max(b.size, Vector3.one * 0.05f);
                mf.gameObject.layer = DebrisLayer;
            }
        }

        void ThrowPlate(Transform plate)
        {
            Detach(plate);
            var rb = plate.gameObject.AddComponent<Rigidbody>();
            rb.mass = 4f;
            var outward = plate.position - transform.position;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.001f ? outward.normalized : transform.right;
            rb.linearVelocity = outward * Random.Range(2.2f, 3.6f) + Vector3.up * Random.Range(3f, 4.2f);
            rb.angularVelocity = Random.insideUnitSphere * 9f;
            Debug.Log($"[IronClash] {name} lost {plate.name} at {_sim.HealthFraction:P0} health");
            if (_fx != null)
            {
                _fx.Sparks(plate.position, 26);
                _fx.Dust(plate.position, 6);
            }
        }

        void OnDestroy()
        {
            foreach (var d in _debris) if (d != null) Destroy(d);
            foreach (var m in _baked.Values) Destroy(m);
        }

        enum BaseMotion { Swing, Jab, Lift, None }

        static BaseMotion MotionOf(WeaponType t) => t switch
        {
            WeaponType.SledgeHammer => BaseMotion.Swing,
            WeaponType.Rammer or WeaponType.SpikeLance or WeaponType.ShockClaws => BaseMotion.Jab,
            WeaponType.Wedge or WeaponType.LifterForks => BaseMotion.Lift,
            _ => BaseMotion.None,
        };

        /// <summary>
        /// The models' base weapons: the hammer arm rears back and slams down, rams, lances and claws pull back and
        /// punch forward, wedges, ploughs and forks snap up and settle. Saws spin (see the spinner below).
        /// </summary>
        void AnimateModelWeapon(WeaponSim w)
        {
            if (_wasWinding && !w.Winding)
            {
                _swing = 0.0001f;
                _strikeReach = StrikeReach(_modelWeapon, _tips, t => PoseBase(w.Def.Type, 0f, t), MotionOf(w.Def.Type) == BaseMotion.Lift);
            }
            _wasWinding = w.Winding;
            float windup = w.Winding ? 1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup) : 0f;
            float strike = 0f;
            if (_swing > 0f)
            {
                _swing += Time.deltaTime * 3.5f;
                strike = _swing < 0.25f ? _swing / 0.25f : Mathf.Lerp(1f, 0f, (_swing - 0.25f) / 0.75f); // fast out, slower back
                if (_swing >= 1f) _swing = 0f;
            }
            if (_staged) { windup = _poseAddOn < 0 ? _poseWindup : 0f; strike = _poseAddOn < 0 ? _poseStrike : 0f; }
            else strike *= _strikeReach;
            if (_held == -1)
            {
                windup = 0f;
                strike = StrikeReach(_modelWeapon, _tips, t => PoseBase(w.Def.Type, 0f, t), MotionOf(w.Def.Type) == BaseMotion.Lift);
            }
            PoseBase(w.Def.Type, windup, strike);
        }

        /// <summary>The base weapon at a point of its swing: the hammer comes down from on high, jabs punch out exactly
        /// their reach, wedges and forks snap up.</summary>
        void PoseBase(WeaponType type, float windup, float strike)
        {
            switch (MotionOf(type))
            {
                case BaseMotion.Swing:
                    _modelWeapon.localRotation = Quaternion.Euler(-22f * windup + 45f * strike, 0f, 0f);
                    break;
                case BaseMotion.Jab:
                    _modelWeapon.localPosition = _modelWeaponRest + Vector3.forward * (-0.08f * windup + _jab * strike);
                    if (_rod != null) Extend(_rod, _rodFrom, _restBack + 0.05f + (-0.08f * windup + _jab * strike));
                    break;
                case BaseMotion.Lift:
                    _modelWeapon.localRotation = Quaternion.Euler(4f * windup - 30f * strike, 0f, 0f);
                    break;
            }
        }

        /// <summary>The highest point of these parts (at rest) ahead of <paramref name="z"/>, in the body's space.</summary>
        float TopBeyond(float z, params Transform[] parts)
        {
            float top = 0f;
            foreach (var part in parts)
            {
                if (part == null) continue;
                foreach (var f in part.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name.EndsWith("_LOW")) continue;
                    var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    foreach (var v in f.sharedMesh.vertices)
                    {
                        var p = toBody.MultiplyPoint3x4(v);
                        if (p.z > z) top = Mathf.Max(top, p.y);
                    }
                }
            }
            return top > 0f ? top : 0.5f;
        }

        /// <summary>The rod a jabbing base weapon rides out on: from inside the body's front to the weapon's back.</summary>
        void BuildRod(RobotDef def)
        {
            float back = 99f;
            foreach (var f in _modelWeapon.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name.EndsWith("_LOW")) continue;
                var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices) back = Mathf.Min(back, toBody.MultiplyPoint3x4(v).z);
            }
            if (back > 90f) return;
            _restBack = back;
            _rodFrom = Mathf.Min(back, def.Body.Front - 0.15f);
            var at = _body.InverseTransformPoint(_modelWeapon.position);
            _rod = Greybox.Box(_body, new Vector3(at.x, at.y, _rodFrom), new Vector3(0.12f, 0.12f, 0.01f), new Color(0.55f, 0.56f, 0.6f), "JabRod").transform;
            _rod.gameObject.SetActive(false);
        }

        /// <summary>Stretches a rod (a box along z) from <paramref name="from"/> to <paramref name="to"/>; hidden when there is nothing to show.</summary>
        static void Extend(Transform rod, float from, float to)
        {
            bool show = to - from > 0.02f;
            if (rod.gameObject.activeSelf != show) rod.gameObject.SetActive(show);
            if (!show) return;
            var p = rod.localPosition;
            p.z = (from + to) * 0.5f;
            rod.localPosition = p;
            var s = rod.localScale;
            s.z = to - from;
            rod.localScale = s;
        }

        static bool IsHull(Transform t, Transform root)
        {
            for (var x = t; x != null && x != root; x = x.parent)
            {
                string n = x.name;
                if (n == "WEAPON_Base" || n.StartsWith("SPIN_") || n.StartsWith("WRECK_") || n.StartsWith("Plate_") || n.EndsWith("_LOW") || n.StartsWith("FX_"))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// The striking end of a moving weapon part, in the part's own space: its points within <paramref name="depth"/>
        /// of its front (the hammer head, the claw and lance tips, the ram face, the shocker's prongs).
        /// </summary>
        Vector3[] StrikingEnd(Transform part, float depth, out float front)
        {
            var points = new List<Vector3>();
            front = -9f;
            var filters = part.GetComponentsInChildren<MeshFilter>(true);
            foreach (var f in filters)
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name.EndsWith("_LOW")) continue;
                var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices) front = Mathf.Max(front, toBody.MultiplyPoint3x4(v).z);
            }
            foreach (var f in filters)
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name.EndsWith("_LOW")) continue;
                var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var toPart = part.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices)
                    if (toBody.MultiplyPoint3x4(v).z >= front - depth) points.Add(toPart.MultiplyPoint3x4(v));
            }
            // A few dozen points are plenty to find where it meets something
            int step = Mathf.Max(1, points.Count / 64);
            var picked = new List<Vector3>();
            for (int i = 0; i < points.Count; i += step) picked.Add(points[i]);
            return picked.ToArray();
        }

        /// <summary>
        /// How much of a strike (0..1) the weapon travels before its striking end meets the other robot's footprint (below
        /// its top) or the floor: a hammer lands on the robot under it, a lance stops at the armour. <paramref name="pose"/>
        /// puts the part at a point of the strike; the part is put back at rest afterwards.
        /// </summary>
        float StrikeReach(Transform part, Vector3[] tips, System.Action<float> pose, bool lifts = false)
        {
            if (lifts || part == null || tips == null || tips.Length == 0) return 1f; // wedges and forks lift what they meet
            var foe = Opponent != null ? Opponent._sim : null;
            float reach = 1f;
            // A swinging hammer stops short of the floor rather than chopping into its own robot's front
            float floor = MotionOf(_sim.Primary?.Def.Type ?? WeaponType.Wedge) == BaseMotion.Swing && part == _modelWeapon ? 0.42f : 0.03f;
            // Measured in the arena's space (the robots' parent), where the simulation's footprints live
            var space = transform.parent != null ? transform.parent.worldToLocalMatrix : Matrix4x4.identity;
            // Heights are taken from the floor the robot stands on (its root), wherever the arena sits in the scene
            float ground = space.MultiplyPoint3x4(transform.position).y;
            for (int k = 1; k <= 24 && reach >= 1f; k++)
            {
                float t = k / 24f;
                pose(t);
                var m = space * part.localToWorldMatrix;
                foreach (var tip in tips)
                {
                    var p = m.MultiplyPoint3x4(tip);
                    float height = p.y - ground;
                    bool blocked = height < floor;
                    if (!blocked && foe != null)
                        for (int i = 0; i < Hull.Count(foe.Def) && !blocked; i++)
                            blocked = height < Opponent.BoxHeight(i) + 0.05f && Hull.Box(foe, i).Contains(new Vec2(p.x, p.z));
                    if (blocked) { reach = t; break; }
                }
            }
            pose(0f);
            return Mathf.Max(reach, 0.15f); // already touching: still a visible shove
        }

        /// <summary>
        /// Add-on modules sit at the front corners of the robot, on the body's top (or on a steel bracket over a lance, a
        /// wedge or forks), placed and angled so their strike lands where the rules say it does: the weapon's Range past
        /// the robot's front, at a height every robot's body reaches (0.62 m). The hammer rests raised and comes down onto
        /// that point; the flamer's nozzle sits at the front, aimed a little down, and its flame carries the reach.
        /// </summary>
        void MountAtFront(Transform pivot, WeaponDef w, float side, int slot, GameObject module)
        {
            var def = Built;
            bool flamer = w.Type == WeaponType.Flamethrower;
            float aimY = flamer ? 0.75f : 0.62f;
            float wantZ = flamer ? def.Front : def.Front + w.Range;
            float x = (pivot.localPosition.x != 0f ? Mathf.Sign(pivot.localPosition.x) : side) * Mathf.Min(0.5f, def.Body.HalfWidth - 0.28f);

            // The module's points, at the end of its strike (the always-on weapons as they are)
            var points = new List<(MeshFilter f, Vector3[] v)>();
            foreach (var f in module.GetComponentsInChildren<MeshFilter>(false))
                if (f.sharedMesh != null && f.sharedMesh.isReadable && !f.name.EndsWith("_LOW")) points.Add((f, f.sharedMesh.vertices));
            PoseAddOnPart(slot, w.Type, 0f, 1f);

            float z = def.Front, y = Height, pitch = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                float onBody = Mathf.Min(z, def.Body.Front - 0.12f);
                y = 0f;
                foreach (var p in _hullPoints)
                    if (Mathf.Abs(p.x - x) < 0.16f && Mathf.Abs(p.z - onBody) < 0.14f) y = Mathf.Max(y, p.y);
                if (y <= 0f) y = Height;
                // Tip it forward until its working end comes down to the aiming height (or as far as looks right)
                Vector3 tip = Vector3.zero;
                for (pitch = 0f; pitch <= 50f; pitch += 2.5f)
                {
                    pivot.localPosition = new Vector3(x, y, 0f);
                    pivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                    tip = FrontMost(points);
                    if (tip.y <= aimY) break;
                }
                pitch = Mathf.Min(pitch, 50f);
                pivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                tip = FrontMost(points);
                z = wantZ - tip.z;
            }
            pivot.localPosition = new Vector3(x, y, z);
            PoseAddOnPart(slot, w.Type, 0f, 0f);
            if (z > def.Body.Front - 0.1f)
            {
                // A steel bracket from the body's top out under the module
                float from = def.Body.Front - 0.35f, to = z + 0.12f;
                Greybox.Box(_body, new Vector3(x, y - 0.05f, (from + to) * 0.5f), new Vector3(0.2f, 0.1f, to - from), new Color(0.24f, 0.25f, 0.27f), "AddOnBracket");
                Greybox.Box(_body, new Vector3(x, y - 0.05f, from + 0.08f), new Vector3(0.3f, 0.14f, 0.16f), new Color(0.16f, 0.17f, 0.19f), "AddOnClamp");
            }
        }

        /// <summary>The front-most point of a module's meshes, in the body's space.</summary>
        Vector3 FrontMost(List<(MeshFilter f, Vector3[] v)> points)
        {
            var best = new Vector3(0f, 0f, -99f);
            foreach (var (f, verts) in points)
            {
                var m = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i += 3)
                {
                    var p = m.MultiplyPoint3x4(verts[i]);
                    if (p.z > best.z) best = p;
                }
            }
            return best;
        }

        void AnimateWeapon()
        {
            var primary = _sim.Primary;
            if (_modelWeapon != null && primary != null && primary.Def.Mode == DamageMode.Burst)
                AnimateModelWeapon(primary);
            else if (_weaponPivot != null && primary != null)
            {
                switch (primary.Def.Mode)
                {
                    case DamageMode.Burst:
                        // Raise during wind-up, slam down when it releases, then recover.
                        if (_wasWinding && !primary.Winding) _swing = 0.0001f;
                        _wasWinding = primary.Winding;
                        float angle = 0f;
                        if (_staged) angle = _poseAddOn < 0 ? -90f * _poseWindup + 35f * _poseStrike : 0f;
                        else if (primary.Winding)
                            angle = -80f * (1f - primary.WindupTimer / Mathf.Max(0.01f, primary.Def.Windup));
                        else if (_swing > 0f)
                        {
                            _swing += Time.deltaTime * 4f;
                            angle = Mathf.Lerp(30f, 0f, _swing);
                            if (_swing >= 1f) _swing = 0f;
                        }
                        _weaponPivot.localRotation = Quaternion.Euler(angle, 0, 0);
                        break;

                    case DamageMode.Continuous:
                        if (primary.Firing) Continuous(primary.Def.Type, _weaponPivot);
                        break;
                }
            }

            if (_spinner != null)
            {
                bool firing = (_poseSpin > 0f && _poseAddOn < 0) || (_spinnerOwner != null && _spinnerOwner.Firing);
                bool vertical = _spinnerOwner != null && _spinnerOwner.Def.Type == WeaponType.SawDisc;
                _spinner.Rotate(vertical ? Vector3.right : Vector3.up, (firing ? 1800f : 360f) * Time.deltaTime, Space.Self);
            }

            for (int i = 0; i < _addOnPivots.Length && i < _sim.AddOnWeapons.Length; i++)
            {
                if (_addOnMove[i] != null || _addOnSpin[i] != null) { AnimateAddOnModel(i, _sim.AddOnWeapons[i]); continue; }
                var w = _sim.AddOnWeapons[i];
                if (_staged) _addOnPivots[i].localRotation = Quaternion.Euler(i == _poseAddOn ? -50f * _poseWindup + 20f * _poseStrike : 0f, 0, 0);
                else if (w.Firing) Continuous(w.Def.Type, _addOnPivots[i]);
                else if (w.Def.Mode == DamageMode.Burst)
                    _addOnPivots[i].localRotation = Quaternion.Euler(w.Winding ? -50f * (1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup)) : 0f, 0, 0);
            }
        }

        void PoseAddOnPart(int i, WeaponType type, float windup, float strike)
        {
            var move = _addOnMove[i];
            if (move == null) return;
            // The hammer rests raised and comes down; the shocker's prongs shoot out on their rod
            if (type == WeaponType.SledgeHammer) move.localRotation = Quaternion.Euler(-35f - 15f * windup + 90f * strike, 0f, 0f);
            else move.localPosition = _addOnRest[i] + Vector3.forward * (-0.05f * windup + AddOnJab * strike);
            if (_addOnRod != null && i < _addOnRod.Length && _addOnRod[i] != null) Extend(_addOnRod[i], _addOnRodFrom[i], move.localPosition.z + _addOnBack[i]);
        }

        /// <summary>Add-on weapon modules: the hammer swings, the shocker's prongs jab, the blade spins, the chainsaw buzzes, flames pour.</summary>
        void AnimateAddOnModel(int i, WeaponSim w)
        {
            if (_addOnWasWinding[i] && !w.Winding)
            {
                _addOnSwing[i] = 0.0001f;
                _addOnReach[i] = StrikeReach(_addOnMove[i], _addOnTips[i], t => PoseAddOnPart(i, w.Def.Type, 0f, t));
            }
            _addOnWasWinding[i] = w.Winding;
            float windup = w.Winding ? 1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup) : 0f;
            float strike = 0f;
            if (_addOnSwing[i] > 0f)
            {
                _addOnSwing[i] += Time.deltaTime * 3.5f;
                strike = _addOnSwing[i] < 0.25f ? _addOnSwing[i] / 0.25f : Mathf.Lerp(1f, 0f, (_addOnSwing[i] - 0.25f) / 0.75f);
                if (_addOnSwing[i] >= 1f) _addOnSwing[i] = 0f;
            }
            bool posed = _staged && i == _poseAddOn;
            if (_staged) { windup = posed ? _poseWindup : 0f; strike = posed ? Mathf.Min(1.05f, _poseStrike * 1.3f) : 0f; }
            else strike *= _addOnReach[i];
            if (_held == i) { windup = 0f; strike = StrikeReach(_addOnMove[i], _addOnTips[i], t => PoseAddOnPart(i, w.Def.Type, 0f, t)); }
            PoseAddOnPart(i, w.Def.Type, windup, strike);
            if (_addOnSpin[i] != null)
                _addOnSpin[i].Rotate(Vector3.forward, ((posed ? _poseSpin > 0f : w.Firing) ? 1600f : 240f) * Time.deltaTime, Space.Self);
            if (w.Firing) Continuous(w.Def.Type, _addOnPivots[i]);
        }

        /// <summary>Feeds the robot shader's _Damage (ArtBible 5): scratches and stripped paint grow, scorch from 25% damage on.</summary>
        void ShowDamage(float damage)
        {
            // eases towards the new value so a big hit spreads the scorch over a moment instead of popping
            float d = _shownDamage < 0f ? damage : Mathf.MoveTowards(_shownDamage, damage, Time.deltaTime * 1.5f);
            if (Mathf.Abs(d - _shownDamage) < 0.005f) return;
            _shownDamage = d;
            SetOnAll("_Damage", d);
        }

        /// <summary>A broken shield falls off the robot (the debris burst comes from the ShieldBroken event).</summary>
        void DropBrokenShields()
        {
            for (int i = 0; i < _shieldParts.Length && i < _sim.Shields.Length; i++)
            {
                if (_shieldDropped[i] || !_sim.Shields[i].Broken) continue;
                _shieldDropped[i] = true;
                _shieldParts[i].SetActive(false);
            }
        }

        void Continuous(WeaponType type, Transform pivot)
        {
            if (_staged) return; // the fight is over: only the finishing move's own weapon runs
            var fwd = transform.forward;
            var tip = pivot.position + fwd * 0.35f + Vector3.up * 0.16f; // the add-on flamer's nozzle
            switch (type)
            {
                case WeaponType.Flamethrower:
                    // The flame reaches as far as the weapon does in the rules (about Range past the nozzle at the front)
                    _fx.Fire(tip, fwd * 4f + Random.insideUnitSphere * 0.5f, 3); // 4 m/s over its ~0.5 s life
                    break;
                case WeaponType.Chainsaw:
                    pivot.localRotation = Quaternion.Euler(Random.Range(-2f, 2f), Random.Range(-1.5f, 1.5f), 0);
                    break;
            }
        }
    }
}
