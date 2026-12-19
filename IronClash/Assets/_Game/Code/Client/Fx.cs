using System.Collections.Generic;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Pooled particle effects: sparks, hit flares, shockwaves, electric arcs, fire, flames, embers, smoke, steam, dust,
    /// metal shards, debris, scorch marks and explosions. Each effect is one particle system emitted on demand, which
    /// keeps draw calls low on phones. Fire, flames, smoke, steam, dust and explosions are flipbooks from Unity Labs'
    /// free VFX image sequences (CC0, Resources/Vfx, see README.md, Appendix G); the lightning crackle, scorch marks,
    /// impact glint and blade slash are from Kenney's Particle Pack (CC0, also Resources/Vfx); sparks, rings and arcs
    /// are drawn here. <see cref="WeaponHit"/> and <see cref="WeaponGrind"/> give every weapon its own impact.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        ParticleSystem _sparks, _blueSparks, _flash, _flare, _ring, _electric, _fire, _flame, _embers, _smoke, _steam,
            _dust, _shards, _debris, _scorch, _explosion, _crackle, _slash,
            _trailGlow, _trailPuff, _trailFire; // flair trails: their own particles, so a trail never takes a hit's
        Transform _ground;

        static readonly Color Warm = new Color(1f, 0.82f, 0.55f), Blue = new Color(0.55f, 0.8f, 1f);

        public static Fx Create(Transform parent)
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<Fx>();
            var t = go.transform;

            // The floor the sparks and debris bounce on
            fx._ground = new GameObject("Ground").transform;
            fx._ground.SetParent(t, false);
            fx._ground.position = Vector3.zero;

            var glow = Mat(Greybox.ParticleAdditive, Glow);
            // Long white-hot streaks that cool to orange: big enough to read from the fight camera on a phone
            fx._sparks = Make(t, "Sparks", glow, Color.white, 0.3f, 0.7f, 5f, 14f, 0.11f, 0.18f, 2.2f);
            Stretch(fx._sparks, 0.05f, 2f);
            Fade(fx._sparks, Color.white, new Color(1f, 0.85f, 0.45f), new Color(1f, 0.4f, 0.1f), holdUntil: 0.45f);
            fx.Bounce(fx._sparks, 0.35f);

            // Electrical sparks: shorter, faster, blue-white
            fx._blueSparks = Make(t, "BlueSparks", glow, Color.white, 0.18f, 0.45f, 4f, 11f, 0.08f, 0.13f, 1.2f);
            Stretch(fx._blueSparks, 0.05f, 1.6f);
            Fade(fx._blueSparks, Color.white, new Color(0.6f, 0.9f, 1f), new Color(0.25f, 0.5f, 1f), holdUntil: 0.35f);
            fx.Bounce(fx._blueSparks, 0.3f);

            fx._flash = Make(t, "Flash", glow, new Color(1f, 0.85f, 0.55f), 0.1f, 0.16f, 0f, 0f, 0.8f, 1.2f, 0f);
            Grow(fx._flash, 0.6f, 1.2f);

            // The star-shaped glint of the moment of impact
            fx._flare = Make(t, "Flare", Mat(Greybox.ParticleAdditive, Sheet("Vfx_Glint")), Color.white, 0.09f, 0.14f, 0f, 0f, 1.6f, 2.2f, 0f);
            Grow(fx._flare, 0.5f, 1.3f);
            Fade(fx._flare, Color.white, Color.white, Color.white, holdUntil: 0.4f);
            var flareMain = fx._flare.main;
            flareMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);

            // A shockwave racing out over the floor
            fx._ring = Make(t, "Ring", TwoSided(Mat(Greybox.ParticleAdditive, Ring)), Warm, 0.32f, 0.4f, 0f, 0f, 3.6f, 4.2f, 0f);
            Flat(fx._ring);
            Grow(fx._ring, 0.15f, 1f);

            // Crackling lightning: a different tangle of it in every flicker
            var lightning = Mat(Greybox.ParticleAdditive, Sheet("Vfx_Lightning_2x2"));
            fx._electric = Make(t, "Electric", lightning, Color.white, 0.06f, 0.14f, 0.2f, 1f, 0.5f, 0.85f, 0f);
            Frames(fx._electric, 2, 2);
            var electricMain = fx._electric.main;
            electricMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Fade(fx._electric, new Color(0.85f, 0.95f, 1f), new Color(0.45f, 0.8f, 1f), new Color(0.25f, 0.5f, 1f), holdUntil: 0.3f);

            // The same lightning lying on a live floor (the Substation's grids and coil)
            fx._crackle = Make(t, "Crackle", TwoSided(Mat(Greybox.ParticleAdditive, Sheet("Vfx_Lightning_2x2"))), Color.white, 0.08f, 0.16f, 0f, 0f, 1.5f, 2f, 0f);
            Flat(fx._crackle);
            Frames(fx._crackle, 2, 2);
            Fade(fx._crackle, new Color(0.85f, 0.95f, 1f), new Color(0.45f, 0.8f, 1f), new Color(0.25f, 0.5f, 1f), holdUntil: 0.4f);

            // The crescent a saw or blade cuts through the air as it bites
            fx._slash = Make(t, "Slash", Mat(Greybox.ParticleAdditive, Sheet("Vfx_Slash")), Color.white, 0.1f, 0.14f, 0f, 0f, 1.4f, 1.8f, 0f);
            Grow(fx._slash, 0.75f, 1.25f);
            Fade(fx._slash, Color.white, new Color(1f, 0.85f, 0.55f), new Color(1f, 0.55f, 0.2f), holdUntil: 0.35f);
            var slashMain = fx._slash.main;
            slashMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            fx._fire = Make(t, "Fire", Mat(Greybox.ParticleAdditive, Sheet("Vfx_Fireball_8x8")), Color.white, 0.35f, 0.65f, 0.3f, 1.2f, 0.5f, 0.8f, -0.3f);
            Flipbook(fx._fire, 8, 8, randomStart: true);
            // Hot yellow at the nozzle, deep orange in the middle, dark red as it burns out
            Fade(fx._fire, new Color(1f, 0.78f, 0.35f), new Color(1f, 0.45f, 0.12f), new Color(0.7f, 0.12f, 0.03f));
            Grow(fx._fire, 0.7f, 1.5f);
            Spin(fx._fire);

            fx._flame = Make(t, "Flame", Mat(Greybox.ParticleAdditive, Sheet("Vfx_Flame_16x4")), Color.white, 0.5f, 0.8f, 0.2f, 0.6f, 1.4f, 2f, -0.2f);
            Flipbook(fx._flame, 16, 4, randomStart: true);
            Grow(fx._flame, 0.8f, 1.15f);
            Fade(fx._flame, new Color(1f, 0.85f, 0.5f), new Color(1f, 0.55f, 0.2f), new Color(0.85f, 0.2f, 0.05f), holdUntil: 0.5f);

            // Glowing embers drifting up off hot metal
            fx._embers = Make(t, "Embers", glow, Color.white, 0.9f, 1.7f, 0.4f, 1.8f, 0.05f, 0.09f, -0.12f);
            Fade(fx._embers, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.45f, 0.1f), new Color(0.8f, 0.15f, 0.03f), holdUntil: 0.6f);
            var noise = fx._embers.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var smoke = Mat(Greybox.ParticleSmoke, Sheet("Vfx_Smoke_8x8"));
            fx._smoke = Make(t, "Smoke", smoke, new Color(0.22f, 0.21f, 0.2f, 0.85f), 1.4f, 2.4f, 0.3f, 1f, 0.7f, 1.1f, -0.12f);
            Flipbook(fx._smoke, 8, 8, randomStart: true);
            Grow(fx._smoke, 0.6f, 2.2f);
            Spin(fx._smoke);

            // Hydraulic and pneumatic exhaust: quick white puffs
            fx._steam = Make(t, "Steam", smoke, new Color(0.88f, 0.9f, 0.93f, 0.55f), 0.6f, 1.0f, 1f, 3f, 0.35f, 0.55f, -0.05f);
            Flipbook(fx._steam, 8, 8, randomStart: true);
            Grow(fx._steam, 0.6f, 2.4f);
            Spin(fx._steam);

            fx._dust = Make(t, "Dust", smoke, new Color(0.62f, 0.56f, 0.46f, 0.55f), 0.6f, 1.1f, 0.8f, 2.5f, 0.45f, 0.8f, 0f);
            Flipbook(fx._dust, 8, 8, randomStart: true);
            Grow(fx._dust, 0.7f, 1.8f);
            Spin(fx._dust);

            fx._explosion = Make(t, "Explosion", Mat(Greybox.ParticleSmoke, Sheet("Vfx_Explosion_5x5")), Color.white, 1.3f, 1.6f, 0f, 0f, 2.6f, 3.2f, -0.05f);
            Flipbook(fx._explosion, 5, 5, randomStart: false);
            Grow(fx._explosion, 0.85f, 1.25f);
            Spin(fx._explosion);
            Fade(fx._explosion, Color.white, Color.white, Color.white, holdUntil: 0.75f);

            // Bright steel chips and slivers cut off by blades and torn off by hits
            fx._shards = Make(t, "Shards", Greybox.Mat(new Color(0.72f, 0.72f, 0.74f)), Color.white, 0.6f, 1.1f, 3f, 7f, 0.03f, 0.08f, 2.2f);
            Pieces(fx._shards, 0.25f, 1.0f);
            fx.Bounce(fx._shards, 0.35f);

            // Heavier pieces of plate, bolts and brackets
            fx._debris = Make(t, "Debris", Greybox.Mat(new Color(0.3f, 0.3f, 0.32f)), Color.white, 1.2f, 1.8f, 3f, 8f, 0.08f, 0.2f, 2.5f);
            Pieces(fx._debris, 0.3f, 1f);
            fx.Bounce(fx._debris, 0.3f);

            // Scorch and impact marks left on the floor for a few seconds
            fx._scorch = Make(t, "Scorch", TwoSided(Mat(Greybox.ParticleSmoke, Sheet("Vfx_Scorch_2x2"))), new Color(0.04f, 0.035f, 0.03f, 0.75f), 5f, 6f, 0f, 0f, 1.2f, 1.8f, 0f);
            Flat(fx._scorch);
            Frames(fx._scorch, 2, 2);
            Fade(fx._scorch, Color.white, Color.white, Color.white, holdUntil: 0.7f);
            var scorchShape = fx._scorch.shape;
            scorchShape.enabled = false;

            // Flair trails (Appendix A, 7c): glowing dots, puffs and flames left behind a robot driving fast
            fx._trailGlow = Make(t, "TrailGlow", glow, Color.white, 0.4f, 0.6f, 0f, 0f, 0.2f, 0.3f, 0f);
            Fade(fx._trailGlow, Color.white, Color.white, Color.white, holdUntil: 0.3f);
            Grow(fx._trailGlow, 1f, 0.3f);
            fx._trailPuff = Make(t, "TrailPuff", smoke, Color.white, 0.6f, 0.9f, 0f, 0f, 0.4f, 0.6f, -0.05f);
            Flipbook(fx._trailPuff, 8, 8, randomStart: true);
            Grow(fx._trailPuff, 0.6f, 1.8f);
            Spin(fx._trailPuff);
            fx._trailFire = Make(t, "TrailFire", Mat(Greybox.ParticleAdditive, Sheet("Vfx_Fireball_8x8")), Color.white, 0.25f, 0.4f, 0f, 0f, 0.35f, 0.5f, -0.2f);
            Flipbook(fx._trailFire, 8, 8, randomStart: true);
            Fade(fx._trailFire, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.45f, 0.12f), new Color(0.6f, 0.1f, 0.03f));
            Grow(fx._trailFire, 1f, 0.4f);

            fx._arcMaterial = Mat(Greybox.ParticleAdditive, Band);
            fx.Limit();
            return fx;
        }

        void OnEnable() => GameSettings.Changed += Limit;
        void OnDisable() => GameSettings.Changed -= Limit;

        /// <summary>At most 300 live particles in battle (workflow budget), shared out between the effects; fewer on Low and Medium.</summary>
        void Limit()
        {
            if (_debris == null) return;
            float share = GameSettings.GraphicsQuality switch { GameSettings.Quality.Low => 0.45f, GameSettings.Quality.Medium => 0.75f, _ => 1f };
            void Set(ParticleSystem ps, int most) { var main = ps.main; main.maxParticles = Mathf.Max(2, Mathf.RoundToInt(most * share)); }
            Set(_sparks, 80);
            Set(_fire, 42);
            Set(_flame, 30);
            Set(_smoke, 25);
            Set(_blueSparks, 25);
            Set(_dust, 16);
            Set(_electric, 14);
            Set(_shards, 14);
            Set(_debris, 12);
            Set(_steam, 10);
            Set(_flash, 8);
            Set(_flare, 6);
            Set(_embers, 6);
            Set(_ring, 4);
            Set(_scorch, 4);
            Set(_crackle, 8);
            Set(_slash, 4);
            Set(_explosion, 4);
            // Trails: up to six robots at once leave them
            Set(_trailGlow, 90);
            Set(_trailPuff, 30);
            Set(_trailFire, 30);
            _arcsAllowed = GameSettings.GraphicsQuality == GameSettings.Quality.Low ? 3 : ArcPool;
            _lightsAllowed = GameSettings.GraphicsQuality != GameSettings.Quality.Low;
        }

        // ---------------------------------------------------------------- building the systems

        static ParticleSystem Make(Transform parent, string name, Material mat, Color color,
            float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            Fade(ps, Color.white, Color.white, Color.white);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
            return ps;
        }

        /// <summary>Colour from start through middle to end; fully seen until <paramref name="holdUntil"/>, then fading out.</summary>
        static void Fade(ParticleSystem ps, Color start, Color middle, Color end, float holdUntil = 0f)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(middle, 0.4f), new GradientColorKey(end, 1f) },
                      holdUntil > 0f
                          ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) }
                          : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }

        static void Grow(ParticleSystem ps, float from, float to)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        }

        static void Spin(ParticleSystem ps)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        }

        /// <summary>Lies flat on the floor (shockwaves, scorch marks), turned at random.</summary>
        static void Flat(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.alignment = ParticleSystemRenderSpace.World;
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = Mathf.PI / 2f;
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = 0f;
            var shape = ps.shape;
            shape.enabled = false;
        }

        /// <summary>Tumbling pieces of metal: plates, slivers and blocks from a box stretched differently on each axis.</summary>
        static void Pieces(ParticleSystem ps, float thinnest, float longest)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var main = ps.main;
            var size = main.startSize;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(size.constantMin, size.constantMax);
            main.startSizeY = new ParticleSystem.MinMaxCurve(size.constantMin * thinnest, size.constantMax * thinnest * 2f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(size.constantMin * longest, size.constantMax * longest * 2.5f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            Fade(ps, Color.white, Color.white, Color.white, holdUntil: 0.8f);
        }

        /// <summary>Plays a flipbook sheet once over each particle's life; from a random frame for looping sheets.</summary>
        static void Flipbook(ParticleSystem ps, int columns, int rows, bool randomStart)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = columns;
            sheet.numTilesY = rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheet.cycleCount = 1;
            if (randomStart) sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, columns * rows - 1f);
        }

        /// <summary>One frame of a sheet, picked at random, for each particle's whole life.</summary>
        static void Frames(ParticleSystem ps, int columns, int rows)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = columns;
            sheet.numTilesY = rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, columns * rows - 0.01f);
            sheet.cycleCount = 1;
        }

        /// <summary>Bounces off the arena floor (a plane, cheap enough for phones).</summary>
        void Bounce(ParticleSystem ps, float bounce)
        {
            var c = ps.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.Planes;
            c.SetPlane(0, _ground);
            c.bounce = bounce;
            c.dampen = 0.35f;
            c.lifetimeLoss = 0.15f;
            c.radiusScale = 0.3f;
        }

        static Material Mat(Material from, Texture texture)
        {
            var m = new Material(from);
            m.SetTexture("_BaseMap", texture);
            return m;
        }

        /// <summary>Seen from both sides (flat effects on the floor).</summary>
        static Material TwoSided(Material m)
        {
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return m;
        }

        static Texture2D Sheet(string name)
        {
            var tex = Resources.Load<Texture2D>("Vfx/" + name);
            if (tex == null) Debug.LogWarning($"[Fx] Missing Resources/Vfx/{name}");
            return tex != null ? tex : Greybox.SoftDot;
        }

        static Texture2D _glow, _band, _ringTex;

        /// <summary>A white-hot core in a soft halo: sparks, flashes and electric glow.</summary>
        static Texture2D Glow => _glow != null ? _glow : _glow = Radial(64, r => Mathf.Clamp01(Mathf.Exp(-r * r * 9f) * 1.1f + Mathf.Exp(-r * r * 60f)));

        /// <summary>A thin bright ring with a soft inner glow (shockwaves).</summary>
        static Texture2D Ring => _ringTex != null ? _ringTex : _ringTex = Radial(128, r => Mathf.Exp(-(r - 0.78f) * (r - 0.78f) * 260f) + 0.25f * Mathf.Exp(-(r - 0.7f) * (r - 0.7f) * 30f));

        /// <summary>Bright along the middle and soft at the edges, for the lightning arcs (a line's width runs along v).</summary>
        static Texture2D Band
        {
            get
            {
                if (_band != null) return _band;
                const int w = 8, h = 32;
                _band = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "ArcBand", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < h; y++)
                {
                    float d = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float a = Mathf.Clamp01(Mathf.Exp(-d * d * 6f) + 0.8f * Mathf.Exp(-d * d * 80f));
                    for (int x = 0; x < w; x++) _band.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                _band.Apply();
                return _band;
            }
        }

        static Texture2D Radial(int n, System.Func<float, float> alpha) => Pattern(n, (r, a) => alpha(r));

        /// <summary>A white texture whose alpha is a function of the distance from the middle (0..1) and the angle.</summary>
        static Texture2D Pattern(int n, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "FxPattern", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Min(1f, Mathf.Sqrt(dx * dx + dy * dy));
                    float a = alpha(r, Mathf.Atan2(dy, dx)) * Mathf.Clamp01((1f - r) * 4f); // nothing at the square's edge
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- lightning arcs

        const int ArcPool = 8, ArcPoints = 10;
        Material _arcMaterial;
        readonly List<Arc> _arcs = new List<Arc>();
        int _arcsAllowed = ArcPool;

        sealed class Arc
        {
            public LineRenderer Line;
            public Vector3 From, To;
            public float Until, NextJag;
        }

        /// <summary>A jagged bolt from <paramref name="from"/> to <paramref name="to"/> that flickers for a moment.</summary>
        public void Bolt(Vector3 from, Vector3 to, float seconds)
        {
            Arc arc = null;
            int live = 0;
            foreach (var a in _arcs)
            {
                if (a.Line.enabled) live++;
                else if (arc == null) arc = a;
            }
            if (arc == null && _arcs.Count < ArcPool)
            {
                var go = new GameObject("Arc");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _arcMaterial;
                line.positionCount = ArcPoints;
                line.useWorldSpace = true;
                line.textureMode = LineTextureMode.Stretch;
                line.numCapVertices = 0;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.5f, 0.14f), new Keyframe(1f, 0.04f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(0.7f, 0.9f, 1f), 0f), new GradientColorKey(Color.white, 0.5f), new GradientColorKey(new Color(0.45f, 0.7f, 1f), 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                line.colorGradient = g;
                arc = new Arc { Line = line };
                _arcs.Add(arc);
            }
            if (arc == null || live >= _arcsAllowed) return; // all busy: the next call will have one
            arc.From = from;
            arc.To = to;
            arc.Until = Time.time + seconds;
            arc.NextJag = 0f;
            arc.Line.enabled = true;
            Jag(arc);
        }

        static void Jag(Arc arc)
        {
            Vector3 along = arc.To - arc.From;
            float length = along.magnitude;
            Vector3 side = Vector3.Cross(along, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, along).normalized;
            for (int i = 0; i < ArcPoints; i++)
            {
                float k = i / (ArcPoints - 1f);
                float wobble = (i == 0 || i == ArcPoints - 1) ? 0f : length * 0.18f * Mathf.Sin(k * Mathf.PI);
                arc.Line.SetPosition(i, arc.From + along * k + side * Random.Range(-wobble, wobble) + up * Random.Range(-wobble, wobble) * 0.6f);
            }
        }

        // ---------------------------------------------------------------- light flashes

        const int LightPool = 2;
        readonly Light[] _lights = new Light[LightPool];
        readonly float[] _lightAge = new float[LightPool], _lightLife = new float[LightPool], _lightPeak = new float[LightPool];
        bool _lightsAllowed = true;

        /// <summary>A real light that flares for a moment: hits light up the robots and the floor around them.</summary>
        public void LightFlash(Vector3 pos, Color color, float intensity, float range = 6f, float seconds = 0.12f)
        {
            if (!_lightsAllowed) return;
            int pick = 0;
            for (int i = 0; i < LightPool; i++)
            {
                if (_lights[i] == null || !_lights[i].enabled) { pick = i; break; }
                if (_lightAge[i] / _lightLife[i] > _lightAge[pick] / _lightLife[pick]) pick = i;
            }
            if (_lights[pick] == null)
            {
                _lights[pick] = new GameObject("FlashLight").AddComponent<Light>();
                _lights[pick].transform.SetParent(transform, false);
                _lights[pick].type = LightType.Point;
                _lights[pick].shadows = LightShadows.None;
            }
            var l = _lights[pick];
            l.transform.position = pos + Vector3.up * 0.6f;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.enabled = true;
            _lightAge[pick] = 0f;
            _lightLife[pick] = seconds;
            _lightPeak[pick] = intensity;
        }

        void Update()
        {
            float now = Time.time;
            foreach (var arc in _arcs)
            {
                if (!arc.Line.enabled) continue;
                if (now >= arc.Until) { arc.Line.enabled = false; continue; }
                if (now < arc.NextJag) continue;
                arc.NextJag = now + 0.035f;
                Jag(arc);
            }
            for (int i = 0; i < LightPool; i++)
            {
                var l = _lights[i];
                if (l == null || !l.enabled) continue;
                _lightAge[i] += Time.deltaTime;
                float k = _lightAge[i] / _lightLife[i];
                if (k >= 1f) { l.enabled = false; continue; }
                l.intensity = _lightPeak[i] * (1f - k) * (1f - k);
            }
        }

        // ---------------------------------------------------------------- effects

        static void Emit(ParticleSystem ps, Vector3 pos, int count, Vector3? velocity = null)
        {
            if (count <= 0) return;
            var p = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true };
            if (velocity.HasValue) p.velocity = velocity.Value;
            ps.Emit(p, count);
        }

        /// <summary>Particles thrown along <paramref name="dir"/> in a cone <paramref name="spread"/> degrees wide.</summary>
        static void Cone(ParticleSystem ps, Vector3 pos, Vector3 dir, float spread, int count, float speedMin, float speedMax)
        {
            if (count <= 0) return;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            float k = Mathf.Tan(Mathf.Clamp(spread, 1f, 170f) * 0.5f * Mathf.Deg2Rad);
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                var d = (dir + Random.insideUnitSphere * k).normalized;
                p.position = pos + Random.insideUnitSphere * 0.08f;
                p.velocity = d * Random.Range(speedMin, speedMax);
                ps.Emit(p, 1);
            }
        }

        /// <summary>Particles spraying round a vertical axis (a spinning blade): out sideways, a little up.</summary>
        static void Fan(ParticleSystem ps, Vector3 pos, int count, float speedMin, float speedMax, float up)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                p.position = pos;
                p.velocity = new Vector3(Mathf.Cos(a), Random.Range(0.05f, up), Mathf.Sin(a)).normalized * Random.Range(speedMin, speedMax);
                ps.Emit(p, 1);
            }
        }

        void One(ParticleSystem ps, Vector3 pos, float size, Color color, Vector3 velocity = default)
        {
            ps.Emit(new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = false, startSize = size, startColor = color, velocity = velocity }, 1);
        }

        /// <summary>Trail puffs left since autoplay last looked (its check that trails show).</summary>
        public static int TrailPuffs;

        /// <summary>
        /// One puff of a flair trail (Appendix A, 7c) at <paramref name="pos"/> behind a robot heading away along
        /// <paramref name="back"/>'s opposite; <paramref name="size"/> scales it with the robot (a Titan's is bigger).
        /// </summary>
        public void Trail(string kind, Vector3 pos, Vector3 back, Color colour, float size = 1f)
        {
            TrailPuffs++;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            void Dot(ParticleSystem ps, Vector3 at, Vector3 vel, float sz, float life, Color c)
            {
                p.position = at;
                p.velocity = vel;
                p.startSize = sz * size;
                p.startLifetime = life;
                p.startColor = c;
                ps.Emit(p, 1);
            }
            switch (kind)
            {
                case "dust":
                    Dot(_trailPuff, pos, back * 0.6f + Vector3.up * 0.3f, Random.Range(0.55f, 0.8f), Random.Range(0.6f, 0.9f), new Color(0.72f, 0.64f, 0.5f, 0.7f));
                    break;
                case "steam":
                    Dot(_trailPuff, pos + Vector3.up * 0.15f, back * 0.4f + Vector3.up * 0.8f, Random.Range(0.4f, 0.55f), Random.Range(0.6f, 0.8f), new Color(0.9f, 0.92f, 0.95f, 0.5f));
                    break;
                case "sparks":
                    for (int i = 0; i < 2; i++)
                        Dot(_trailGlow, pos, (back + Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f).normalized * Random.Range(2f, 4.5f),
                            Random.Range(0.07f, 0.11f), Random.Range(0.18f, 0.3f), new Color(1f, Random.Range(0.6f, 0.9f), 0.35f));
                    break;
                case "neon":
                    Dot(_trailGlow, pos + Vector3.up * 0.08f, back * 0.2f, 0.42f, 0.55f, colour);
                    break;
                case "embers":
                    Dot(_trailGlow, pos + Vector3.up * 0.1f, back * 0.4f + Vector3.up * Random.Range(0.5f, 1.4f) + Random.insideUnitSphere * 0.3f,
                        Random.Range(0.07f, 0.12f), Random.Range(0.7f, 1.1f), new Color(1f, Random.Range(0.45f, 0.75f), 0.12f));
                    break;
                case "stardust":
                    Dot(_trailGlow, pos + Vector3.up * Random.Range(0.05f, 0.4f) + Random.insideUnitSphere * 0.15f, back * 0.3f + Vector3.up * 0.25f,
                        Random.Range(0.12f, 0.2f), Random.Range(0.6f, 0.9f), colour);
                    if (Random.value < 0.25f) One(_flare, pos + Vector3.up * 0.3f, 0.45f * size, colour);
                    break;
                case "flames":
                    Dot(_trailFire, pos + Vector3.up * 0.12f, back * 0.8f + Vector3.up * 0.5f, Random.Range(0.4f, 0.55f), Random.Range(0.25f, 0.4f), Color.white);
                    break;
            }
        }

        /// <summary>The glint at the instant of a hit.</summary>
        public void Flare(Vector3 pos, float size = 1.8f, Color? color = null) => One(_flare, pos, size, color ?? Color.white);

        /// <summary>A ring racing out over the floor from <paramref name="pos"/>.</summary>
        public void Shockwave(Vector3 pos, float size = 4f, Color? color = null) =>
            One(_ring, new Vector3(pos.x, 0.06f, pos.z), size, color ?? Warm);

        /// <summary>Lightning crawling over a live floor at <paramref name="pos"/>, <paramref name="size"/> across.</summary>
        public void Crackle(Vector3 pos, float size = 1.8f) =>
            One(_crackle, new Vector3(pos.x, 0.05f + Random.value * 0.01f, pos.z), size * Random.Range(0.85f, 1.15f), Color.white);

        /// <summary>A dark mark on the floor that fades after a few seconds.</summary>
        public void Scorch(Vector3 pos, float size = 1.5f) =>
            One(_scorch, new Vector3(pos.x, 0.03f + Random.value * 0.01f, pos.z), size * Random.Range(0.85f, 1.15f), new Color(0.04f, 0.035f, 0.03f, 0.75f));

        /// <summary>A puff of white exhaust blown along <paramref name="dir"/>.</summary>
        public void Steam(Vector3 pos, Vector3 dir, int count = 3) => Cone(_steam, pos, dir + Vector3.up * 0.3f, 40f, count, 1.2f, 3f);

        public void Embers(Vector3 pos, int count = 3) => Cone(_embers, pos, Vector3.up, 120f, count, 0.4f, 1.8f);

        /// <summary>Metal on metal: sparks, and a flash for the harder hits.</summary>
        public void Sparks(Vector3 pos, int count = 18)
        {
            Emit(_sparks, pos, count);
            if (count >= 10) Emit(_flash, pos, 1);
        }

        /// <summary>Electricity: blue sparks and, for anything bigger than a crackle, lightning arcs jumping round the point.</summary>
        public void Electric(Vector3 pos, int count = 24)
        {
            Emit(_electric, pos, Mathf.Max(1, count / 3));
            if (count >= 6) Emit(_blueSparks, pos, count / 3);
            int bolts = count >= 30 ? 3 : count >= 10 ? 2 : Random.value < 0.35f ? 1 : 0;
            for (int i = 0; i < bolts; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) * 0.6f;
                float reach = Mathf.Lerp(0.5f, 1.4f, Mathf.Clamp01(count / 60f));
                Bolt(pos + Random.insideUnitSphere * 0.1f, pos + d * Random.Range(reach * 0.5f, reach), Random.Range(0.08f, 0.18f));
            }
            if (count >= 30) { Emit(_flash, pos, 1); Flare(pos, 1.6f, Blue); }
        }

        /// <summary>Rolling fireballs (flamethrower, burning wrecks), thrown with <paramref name="velocity"/>.</summary>
        public void Fire(Vector3 pos, Vector3 velocity, int count = 2) => Emit(_fire, pos, count, velocity);

        /// <summary>Tall flames standing up from a point (flame vents).</summary>
        public void Flame(Vector3 pos, int count = 1) => Emit(_flame, pos, count, Vector3.up * Random.Range(0.6f, 1.4f));

        public void Smoke(Vector3 pos, int count = 1) => Emit(_smoke, pos, count, Vector3.up * 1.0f);
        public void Dust(Vector3 pos, int count = 8) => Emit(_dust, pos, Mathf.Max(1, count / 2));
        public void Shards(Vector3 pos, Vector3 dir, int count = 4) => Cone(_shards, pos, dir + Vector3.up * 0.6f, 70f, count, 2.5f, 6f);

        /// <summary>
        /// A weapon's hit, as only that weapon makes it. <paramref name="dir"/> runs from the attacker to the target,
        /// <paramref name="power"/> is 0..1 (a light tap to the hardest hit), <paramref name="rear"/> a hit to the weak spot.
        /// </summary>
        public void WeaponHit(WeaponType weapon, Vector3 pos, Vector3 dir, float power, bool rear)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            power = Mathf.Clamp01(power);
            float more = 0.7f + 0.6f * power;
            var floor = new Vector3(pos.x, 0.1f, pos.z);
            switch (weapon)
            {
                case WeaponType.SledgeHammer: // straight down: a crater of sparks, a shockwave, the floor cracking
                    Flare(pos, 2.4f * more);
                    Fan(_sparks, pos, (int)(26 * more), 5f, 13f, 0.9f);
                    Cone(_sparks, pos, Vector3.up, 50f, (int)(10 * more), 6f, 12f);
                    Shockwave(pos, 4.5f * more);
                    Dust(floor, 12);
                    Scorch(pos, 1.3f);
                    Shards(pos, dir, 5);
                    Emit(_debris, pos, power > 0.6f ? 3 : 1);
                    Embers(pos, 2);
                    LightFlash(pos, Warm, 5f * more);
                    break;
                case WeaponType.Rammer: // a piston punch: sparks blasted through, exhaust out of the back
                    Flare(pos, 2f * more);
                    Cone(_sparks, pos, dir + Vector3.up * 0.25f, 40f, (int)(28 * more), 6f, 15f);
                    Steam(pos - dir * 0.9f, -dir, 3);
                    Shards(pos, dir, 4);
                    Shockwave(pos, 2.6f * more);
                    Dust(floor, 4);
                    LightFlash(pos, Warm, 4f * more);
                    break;
                case WeaponType.Wedge: // scooped up: a low scraping spray along the floor
                    Flare(pos, 1.4f * more);
                    Cone(_sparks, floor, dir + Vector3.up * 0.15f, 55f, (int)(26 * more), 4f, 11f);
                    Dust(floor, 10);
                    Shards(pos, dir + Vector3.up, 3);
                    LightFlash(pos, Warm, 3f * more);
                    break;
                case WeaponType.SpikeLance: // a puncture: a narrow jet straight through and a splash back
                    Flare(pos, 1.5f * more);
                    Cone(_sparks, pos, dir + Vector3.up * 0.1f, 14f, (int)(18 * more), 10f, 18f);
                    Cone(_sparks, pos, -dir + Vector3.up * 0.5f, 50f, (int)(8 * more), 3f, 7f);
                    Shards(pos, dir, 4);
                    Steam(pos - dir * 0.8f, -dir, 1);
                    LightFlash(pos, Warm, 3f * more);
                    break;
                case WeaponType.LifterForks: // under and up: sparks thrown high, the hydraulics hissing
                    Flare(pos, 1.6f * more);
                    Cone(_sparks, pos, dir + Vector3.up * 1.4f, 50f, (int)(22 * more), 5f, 12f);
                    Steam(pos - dir * 0.7f + Vector3.up * 0.2f, Vector3.up - dir, 3);
                    Dust(floor, 6);
                    Shards(pos, Vector3.up, 2);
                    LightFlash(pos, Warm, 3f * more);
                    break;
                case WeaponType.ShockClaws: // two prongs: arcs from each claw into the armour
                {
                    var side = Vector3.Cross(Vector3.up, dir) * 0.35f;
                    Flare(pos, 1.6f * more, Blue);
                    Bolt(pos - dir * 0.3f + side, pos + Random.insideUnitSphere * 0.15f, 0.16f);
                    Bolt(pos - dir * 0.3f - side, pos + Random.insideUnitSphere * 0.15f, 0.16f);
                    Fan(_blueSparks, pos, (int)(14 * more), 3f, 9f, 0.8f);
                    Emit(_electric, pos, 3);
                    Cone(_sparks, pos, dir, 60f, 5, 4f, 8f);
                    LightFlash(pos, Blue, 4f * more);
                    break;
                }
                case WeaponType.ElectricShocker: // a high-voltage discharge: bolts all over, a blue shockwave, ozone smoke
                    Flare(pos, 2.2f * more, Blue);
                    for (int i = 0; i < 3; i++)
                    {
                        var d = Random.onUnitSphere;
                        d.y = Mathf.Abs(d.y) * 0.7f;
                        Bolt(pos, pos + d * Random.Range(0.8f, 1.6f), Random.Range(0.12f, 0.22f));
                    }
                    Fan(_blueSparks, pos, (int)(22 * more), 4f, 11f, 1f);
                    Emit(_electric, pos, 4);
                    Crackle(pos, 2.2f * more);
                    Shockwave(pos, 3.2f * more, Blue);
                    Smoke(pos, 1);
                    LightFlash(pos, Blue, 5f * more);
                    break;
                case WeaponType.Flamethrower:
                    Fire(pos, Vector3.up * 2f + dir, 3);
                    Embers(pos, 3);
                    break;
                default: // the saws and blades bite rather than strike
                    WeaponGrind(weapon, pos, dir, true);
                    Flare(pos, 1.3f * more);
                    One(_slash, pos + Vector3.up * 0.15f, 1.5f * more, Color.white);
                    break;
            }
            if (rear) // the weak spot: a second burst from inside the armour
            {
                Flare(pos, 2.6f, new Color(1f, 0.6f, 0.3f));
                Fan(_sparks, pos, 14, 4f, 10f, 1f);
                Embers(pos, 2);
            }
        }

        /// <summary>
        /// A continuous weapon cutting into armour, called every few ticks while it touches: the buzz saw throws a
        /// rooster tail of sparks up behind it, the chainsaw sprays chips and oily smoke, the spinning blade fans sparks
        /// out all round, the flamethrower blooms fire and leaves scorch.
        /// </summary>
        public void WeaponGrind(WeaponType weapon, Vector3 pos, Vector3 dir, bool strong = false)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            int n = strong ? 2 : 1;
            switch (weapon)
            {
                case WeaponType.SawDisc:
                    Cone(_sparks, pos, -dir + Vector3.up * 1.3f, 28f, 6 * n, 6f, 13f);
                    if (Random.value < 0.35f * n) Shards(pos, -dir + Vector3.up, 1);
                    if (Random.value < 0.25f) Emit(_flash, pos, 1);
                    break;
                case WeaponType.Chainsaw:
                    Cone(_sparks, pos, dir + Vector3.down * 0.3f + Vector3.up * 0.6f, 45f, 5 * n, 4f, 10f);
                    if (Random.value < 0.5f * n) Shards(pos, Vector3.up - dir, 1);
                    if (Random.value < 0.15f * n) Emit(_smoke, pos, 1, Vector3.up * 0.8f);
                    break;
                case WeaponType.SpinningBlade:
                    Fan(_sparks, pos, 7 * n, 6f, 14f, 0.35f);
                    if (Random.value < 0.3f * n) Fan(_shards, pos, 1, 4f, 8f, 0.4f);
                    if (Random.value < 0.25f) Emit(_flash, pos, 1);
                    break;
                case WeaponType.Flamethrower:
                    Fire(pos, Vector3.up * 1.5f + dir * 0.5f, 1);
                    if (Random.value < 0.4f) Embers(pos, 1);
                    if (Random.value < 0.08f) Scorch(pos, 1.2f);
                    if (Random.value < 0.15f) Emit(_smoke, pos + Vector3.up * 0.4f, 1, Vector3.up * 1.2f);
                    break;
                default:
                    Sparks(pos, 6 * n);
                    break;
            }
        }

        /// <summary>A shield takes the hit: a cold blue-white glint and a ring of sparks off the plate.</summary>
        public void ShieldHit(Vector3 pos, Vector3 dir)
        {
            Flare(pos, 1.7f, new Color(0.75f, 0.9f, 1f));
            Cone(_blueSparks, pos, -dir + Vector3.up * 0.5f, 90f, 10, 3f, 8f);
            Emit(_sparks, pos, 6);
        }

        /// <summary>A robot blowing apart: a bigger explosion with flames thrown outwards.</summary>
        public void BigExplosion(Vector3 pos, int flames)
        {
            Explosion(pos, 1.5f);
            for (int i = 0; i < flames; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Emit(_fire, pos + d * Random.Range(0.1f, 0.6f), 2, d * Random.Range(1.5f, 5f));
            }
            Emit(_sparks, pos, 50);
            Embers(pos, 6);
            Fan(_shards, pos, 10, 4f, 9f, 1f);
        }

        public void Explosion(Vector3 pos) => Explosion(pos, 1f);

        void Explosion(Vector3 pos, float scale)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = pos + Vector3.up * 0.6f * scale, applyShapeToPosition = false,
                startSize = Random.Range(2.6f, 3.2f) * scale, velocity = Vector3.up * 0.4f,
            };
            _explosion.Emit(p, 1);
            _flash.Emit(new ParticleSystem.EmitParams { position = pos + Vector3.up * 0.4f, applyShapeToPosition = false, startSize = 3f * scale, velocity = Vector3.zero }, 1);
            Flare(pos + Vector3.up * 0.4f, 3.2f * scale);
            Shockwave(pos, 5.5f * scale);
            Scorch(pos, 2.2f * scale);
            Emit(_sparks, pos, 50);
            Emit(_fire, pos, 8, Vector3.up * 1.5f);
            Emit(_smoke, pos, 4, Vector3.up * 1.2f);
            Emit(_debris, pos, 12);
            LightFlash(pos, new Color(1f, 0.7f, 0.4f), 8f * scale, 9f, 0.35f);
        }
    }
}
