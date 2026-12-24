using System.Collections.Generic;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Pooled particle effects: sparks, hit flares, shockwaves, electric arcs, fire, flames, embers, smoke, steam, dust,
    /// metal chips, scraps, scorch marks and explosions. Each effect is one particle system emitted on demand, which
    /// keeps draw calls low on phones. Fire, flames, smoke and explosions are flipbooks of our own gas simulations
    /// (Resources/Vfx/Sim_*, ArtSource/blender/make_vfx_sims.py); the lightning, hit glint, shockwave and blade slash are
    /// drawn as light (make_vfx_sprites.py) and the flying metal is modelled (make_vfx_scraps.py); the scorch marks are from
    /// Kenney's Particle Pack (CC0, see README.md, Appendix G). Sparks are bright points that draw their own path behind
    /// them, so they bend as they fall and bounce; those trails, the soft glow and the arcs
    /// are drawn here. The owner's art packs add twelve pictures (Resources/Vfx/Fx_*, ArtSource/tools/import_expansion_pack.py):
    /// the hit flash of heavy blows, the spark burst of collisions, the electrical short, the dust ring and floor crack of
    /// slams, the scorch mark, metal debris and smoke cloud a wreck leaves, the explosion's first burst, and the boost
    /// trail, tyre dust and flame jet, which point the way they go. <see cref="WeaponHit"/> and <see cref="WeaponGrind"/>
    /// give every weapon its own impact.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        ParticleSystem _sparks, _fine, _blueSparks, _flash, _flare, _ring, _electric, _fire, _flame, _embers, _smoke, _steam,
            _dust, _shards, _debris, _scorch, _explosion, _crackle, _slash,
            // the owner's pictures (the ones that point a way have a mirrored twin, for pointing left on screen)
            _impact, _burst, _short, _dustRing, _crack, _wreckage, _burn, _pop, _cloud,
            _boost, _boostLeft, _tyre, _tyreLeft, _jet, _jetLeft,
            _trailGlow, _trailPuff, _trailFire; // flair trails: their own particles, so a trail never takes a hit's
        Transform _ground;

        static readonly Color Warm = new Color(1f, 0.72f, 0.42f), Ember = new Color(1f, 0.56f, 0.3f), Blue = new Color(0.42f, 0.62f, 1f);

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
            var hot = Hot(Glow, 1.8f);
            var streak = Hot(Band, 1.8f);
            // Metal sparks: white-hot points drawing thin arcs that bend, bounce and cool from yellow to deep red
            fx._sparks = Make(t, "Sparks", hot, Color.white, 0.35f, 0.95f, 5f, 14f, 0.04f, 0.085f, 2.3f);
            Fade(fx._sparks, new Color(1f, 0.74f, 0.56f), new Color(1f, 0.33f, 0.07f), new Color(0.75f, 0.07f, 0.008f), holdUntil: 0.6f);
            Trail(fx._sparks, streak, 0.14f, 0.3f);
            Drag(fx._sparks, 1.3f);
            fx.Bounce(fx._sparks, 0.42f);

            // The fine spray that goes with them: many hair-thin streaks, gone in a blink
            fx._fine = Make(t, "FineSparks", hot, Color.white, 0.12f, 0.4f, 3f, 11f, 0.03f, 0.055f, 1.2f);
            Stretch(fx._fine, 0.05f, 1.5f);
            Fade(fx._fine, new Color(1f, 0.78f, 0.6f), new Color(1f, 0.38f, 0.1f), new Color(0.85f, 0.11f, 0.015f), holdUntil: 0.5f);
            Drag(fx._fine, 3f);

            // Electrical sparks: shorter, faster, blue-white
            fx._blueSparks = Make(t, "BlueSparks", hot, Color.white, 0.18f, 0.5f, 4f, 11f, 0.03f, 0.06f, 1.4f);
            Fade(fx._blueSparks, new Color(0.8f, 0.88f, 1f), new Color(0.28f, 0.42f, 1f), new Color(0.06f, 0.12f, 1f), holdUntil: 0.45f);
            Trail(fx._blueSparks, streak, 0.14f, 0.28f);
            Drag(fx._blueSparks, 1.6f);
            fx.Bounce(fx._blueSparks, 0.35f);

            fx._flash = Make(t, "Flash", glow, new Color(1f, 0.85f, 0.55f), 0.1f, 0.16f, 0f, 0f, 0.8f, 1.2f, 0f);
            Grow(fx._flash, 0.6f, 1.2f);

            // The burst of light at the moment of impact
            fx._flare = Make(t, "Flare", Hot(Sheet("Sim_Glint_2x2"), 1.5f), Color.white, 0.09f, 0.15f, 0f, 0f, 1.6f, 2.2f, 0f);
            Frames(fx._flare, 2, 2);
            Grow(fx._flare, 0.6f, 1.25f);
            Fade(fx._flare, Color.white, Color.white, Color.white, holdUntil: 0.4f);
            var flareMain = fx._flare.main;
            flareMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);

            // A shockwave racing out over the floor
            fx._ring = Make(t, "Ring", TwoSided(Hot(Sheet("Sim_Ring"), 1.05f)), Warm, 0.32f, 0.4f, 0f, 0f, 3.6f, 4.2f, 0f);
            Flat(fx._ring);
            Grow(fx._ring, 0.15f, 1f);

            // Crackling lightning: a different tangle of it in every flicker
            var lightning = Hot(Sheet("Sim_Lightning_2x2"), 1.9f);
            fx._electric = Make(t, "Electric", lightning, Color.white, 0.05f, 0.12f, 0.2f, 1f, 0.6f, 1.1f, 0f);
            Frames(fx._electric, 2, 2);
            var electricMain = fx._electric.main;
            electricMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Fade(fx._electric, new Color(0.8f, 0.88f, 1f), new Color(0.32f, 0.48f, 1f), new Color(0.14f, 0.24f, 1f), holdUntil: 0.3f);

            // The same lightning lying on a live floor (the Substation's grids and coil)
            fx._crackle = Make(t, "Crackle", TwoSided(Hot(Sheet("Sim_Lightning_2x2"), 1.7f)), Color.white, 0.08f, 0.16f, 0f, 0f, 1.5f, 2f, 0f);
            Flat(fx._crackle);
            Frames(fx._crackle, 2, 2);
            Fade(fx._crackle, new Color(0.8f, 0.88f, 1f), new Color(0.32f, 0.48f, 1f), new Color(0.14f, 0.24f, 1f), holdUntil: 0.4f);

            // The crescent a saw or blade cuts through the air as it bites
            fx._slash = Make(t, "Slash", Hot(Sheet("Sim_Slash"), 1.25f), Color.white, 0.1f, 0.14f, 0f, 0f, 1.4f, 1.8f, 0f);
            Grow(fx._slash, 0.75f, 1.25f);
            Fade(fx._slash, Color.white, new Color(1f, 0.66f, 0.38f), new Color(1f, 0.35f, 0.1f), holdUntil: 0.35f);
            var slashMain = fx._slash.main;
            slashMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            // A lick of flame that rolls over and burns out (its colours are the simulation's own)
            fx._fire = Make(t, "Fire", Burning(Sheet("Sim_Fireball_8x4")), Color.white, 0.4f, 0.7f, 0.3f, 1.2f, 0.85f, 1.3f, -0.3f);
            Flipbook(fx._fire, 8, 4, 0f, FireEnds);
            Grow(fx._fire, 0.75f, 1.3f);
            BurnOut(fx._fire, 0.7f);
            Tumbled(fx._fire);

            fx._flame = Make(t, "Flame", Burning(Sheet("Sim_Flame_8x8")), Color.white, 0.5f, 0.8f, 0.2f, 0.6f, 2.1f, 2.9f, -0.2f);
            Flipbook(fx._flame, 8, 8, 0f, 0.35f, anyStart: true); // it loops: each picks up anywhere and plays a third of it
            Grow(fx._flame, 0.8f, 1.15f);
            BurnOut(fx._flame, 0.5f);
            Upright(fx._flame);

            // Glowing embers drifting up off hot metal
            fx._embers = Make(t, "Embers", hot, Color.white, 0.9f, 1.7f, 0.4f, 1.8f, 0.03f, 0.06f, -0.12f);
            Fade(fx._embers, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.45f, 0.1f), new Color(0.8f, 0.15f, 0.03f), holdUntil: 0.6f);
            var noise = fx._embers.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var smoke = Mat(Greybox.ParticleSmoke, Sheet("Sim_Smoke_8x8"));
            fx._smoke = Make(t, "Smoke", smoke, new Color(0.27f, 0.26f, 0.25f, 0.75f), 1.4f, 2.4f, 0.3f, 1f, 0.8f, 1.25f, -0.12f);
            Billow(fx._smoke, 0.75f, 2f);

            // Hydraulic and pneumatic exhaust: quick white puffs
            fx._steam = Make(t, "Steam", smoke, new Color(0.92f, 0.94f, 0.97f, 0.5f), 0.6f, 1.0f, 1f, 3f, 0.4f, 0.6f, -0.05f);
            Billow(fx._steam, 0.7f, 2.2f);

            fx._dust = Make(t, "Dust", smoke, new Color(0.62f, 0.55f, 0.45f, 0.5f), 0.6f, 1.1f, 0.8f, 2.5f, 0.55f, 0.95f, 0f);
            Billow(fx._dust, 0.75f, 1.8f);

            fx._explosion = Make(t, "Explosion", Mat(Greybox.ParticleSmoke, Sheet("Sim_Explosion_8x8")), Color.white, 1.5f, 1.9f, 0f, 0f, 4f, 4.6f, -0.05f);
            Flipbook(fx._explosion, 8, 8, 0f, 1f);
            Grow(fx._explosion, 0.95f, 1.15f);
            Tumbled(fx._explosion);
            Fade(fx._explosion, Color.white, Color.white, Color.white, holdUntil: 0.9f);

            // Bright steel chips and slivers cut off by blades and torn off by hits
            fx._shards = Make(t, "Shards", Steel(new Color(0.78f, 0.78f, 0.8f), 0.6f), Color.white, 0.6f, 1.1f, 3f, 7f, 0.1f, 0.22f, 2.2f);
            Pieces(fx._shards, "Chip");
            fx.Bounce(fx._shards, 0.35f);

            // Heavier pieces of plate, bolts and brackets
            fx._debris = Make(t, "Debris", Steel(new Color(0.42f, 0.41f, 0.4f), 0.45f), Color.white, 1.2f, 1.8f, 3f, 8f, 0.18f, 0.4f, 2.5f);
            Pieces(fx._debris, "Scrap");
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
            Billow(fx._trailPuff, 0.7f, 1.8f);
            fx._trailFire = Make(t, "TrailFire", Burning(Sheet("Sim_Fireball_8x4")), Color.white, 0.25f, 0.4f, 0f, 0f, 0.6f, 0.8f, -0.2f);
            Flipbook(fx._trailFire, 8, 4, 0.1f, FireEnds);
            Tumbled(fx._trailFire);
            BurnOut(fx._trailFire, 0.55f);
            Grow(fx._trailFire, 1.1f, 0.7f);

            // ---- the owner's effect pictures

            // The hit flash: a white-gold burst with flying slivers at the instant of a heavy blow
            fx._impact = Make(t, "Impact", Mat(Greybox.ParticleAdditive, Sheet("Fx_HitFlash")), Color.white, 0.1f, 0.15f, 0f, 0f, 1.6f, 2f, 0f);
            Grow(fx._impact, 0.55f, 1.2f);
            Fade(fx._impact, Color.white, Color.white, new Color(1f, 0.7f, 0.4f), holdUntil: 0.35f);
            Turned(fx._impact);

            // Metal on metal: a spray of sparks round a hot point
            fx._burst = Make(t, "Burst", Mat(Greybox.ParticleAdditive, Sheet("Fx_CollisionSparks")), Color.white, 0.12f, 0.18f, 0f, 0f, 1.2f, 1.6f, 0f);
            Grow(fx._burst, 0.7f, 1.25f);
            Fade(fx._burst, Color.white, new Color(1f, 0.85f, 0.55f), new Color(1f, 0.45f, 0.15f), holdUntil: 0.3f);
            Turned(fx._burst);

            // The electrical short: a blue-white tangle round a bright point
            fx._short = Make(t, "Short", Mat(Greybox.ParticleAdditive, Sheet("Fx_ElectricShort")), Color.white, 0.08f, 0.14f, 0f, 0f, 1.2f, 1.6f, 0f);
            Grow(fx._short, 0.8f, 1.1f);
            Fade(fx._short, Color.white, Color.white, new Color(0.5f, 0.75f, 1f), holdUntil: 0.4f);
            Turned(fx._short);

            // A ring of dust thrown out over the floor by a slam or a landing
            fx._dustRing = Make(t, "DustRing", TwoSided(Mat(Greybox.ParticleSmoke, Sheet("Fx_DustRing"))), DustColour, 0.55f, 0.75f, 0f, 0f, 3f, 3.5f, 0f);
            Flat(fx._dustRing);
            Grow(fx._dustRing, 0.35f, 1.15f);
            Fade(fx._dustRing, Color.white, Color.white, Color.white, holdUntil: 0.2f);

            // Marks left on the floor for a few seconds: cracks where a hammer landed, the burn and the scattered metal of a wreck
            fx._crack = Decal(t, "Crack", "Fx_HammerCrack", 4.5f, 5.5f);
            fx._burn = Decal(t, "Burn", "Fx_ScorchMark", 5f, 6f);
            fx._wreckage = Decal(t, "Wreckage", "Fx_MetalDebris", 7f, 8f);

            // The explosion's first burst of fire and black smoke, under the simulated explosion that follows it
            fx._pop = Make(t, "Pop", Mat(Greybox.ParticleSmoke, Sheet("Fx_Explosion")), Color.white, 0.3f, 0.4f, 0f, 0f, 2.4f, 2.8f, -0.05f);
            Grow(fx._pop, 0.45f, 1.25f);
            Fade(fx._pop, Color.white, Color.white, Color.white, holdUntil: 0.3f);
            Spin(fx._pop);

            // A heavy cloud of smoke rolling up off a wreck
            fx._cloud = Make(t, "Cloud", Mat(Greybox.ParticleSmoke, Sheet("Fx_Smoke")), new Color(0.42f, 0.4f, 0.38f, 0.7f), 2.6f, 3.4f, 0f, 0f, 2f, 2.6f, -0.03f);
            Grow(fx._cloud, 0.6f, 1.9f);
            Fade(fx._cloud, Color.white, Color.white, Color.white, holdUntil: 0.25f);
            Spin(fx._cloud);

            // Pictures that point a way: the boost's exhaust streak, the dust the tyres kick up, the flamethrower's jet
            (fx._boost, fx._boostLeft) = Pointing(t, "Boost", Greybox.ParticleAdditive, "Fx_BoostTrail", Color.white, 0.22f, 0.3f);
            Grow(fx._boost, 0.9f, 1.15f);
            Grow(fx._boostLeft, 0.9f, 1.15f);
            (fx._tyre, fx._tyreLeft) = Pointing(t, "Tyre", Greybox.ParticleSmoke, "Fx_TireDust", new Color(0.8f, 0.74f, 0.64f, 0.8f), 0.6f, 0.8f);
            Grow(fx._tyre, 0.7f, 1.4f);
            Grow(fx._tyreLeft, 0.7f, 1.4f);
            (fx._jet, fx._jetLeft) = Pointing(t, "Jet", Greybox.ParticleAdditive, "Fx_FlameJet", Color.white, 0.09f, 0.13f);
            Grow(fx._jet, 0.85f, 1.1f);
            Grow(fx._jetLeft, 0.85f, 1.1f);

            fx._arcMaterial = Hot(Band, 2.4f);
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
            Set(_sparks, 70);
            Set(_fine, 60);
            Set(_fire, 28);
            Set(_flame, 18);
            Set(_smoke, 22);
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
            Set(_impact, 6);
            Set(_burst, 6);
            Set(_short, 6);
            Set(_dustRing, 4);
            Set(_crack, 4);
            Set(_burn, 4);
            Set(_wreckage, 4);
            Set(_pop, 3);
            Set(_cloud, 6);
            Set(_boost, 4);
            Set(_boostLeft, 4);
            Set(_tyre, 8);
            Set(_tyreLeft, 8);
            Set(_jet, 6);
            Set(_jetLeft, 6);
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

        /// <summary>The path a spark has just flown, drawn as a tapering thread: <paramref name="min"/> to <paramref name="max"/> of its life long.</summary>
        static void Trail(ParticleSystem ps, Material thread, float min, float max)
        {
            var tr = ps.trails;
            tr.enabled = true;
            tr.mode = ParticleSystemTrailMode.PerParticle;
            tr.ratio = 1f;
            tr.lifetime = new ParticleSystem.MinMaxCurve(min, max);
            tr.minVertexDistance = 0.07f;
            tr.worldSpace = false;
            tr.dieWithParticles = true;
            tr.sizeAffectsWidth = true;
            tr.sizeAffectsLifetime = false;
            tr.inheritParticleColor = true;
            tr.textureMode = ParticleSystemTrailTextureMode.Stretch;
            tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.8f), new Keyframe(1f, 0.05f)));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.4f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            tr.colorOverTrail = g;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.trailMaterial = thread;
        }

        /// <summary>Air holding a light spark back: it bursts out fast, then hangs and falls.</summary>
        static void Drag(ParticleSystem ps, float drag)
        {
            var l = ps.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 1000f;
            l.dampen = 0f;
            l.drag = drag;
            l.multiplyDragByParticleSize = false;
            l.multiplyDragByParticleVelocity = false;
        }

        /// <summary>
        /// Lit brighter than white: where the picture is at its strongest the light burns out to white, and only its thin edge
        /// shows the colour, as hot metal and lightning do (phones have no bloom to do it for us).
        /// </summary>
        static Material Hot(Texture texture, float times)
        {
            var m = Mat(Greybox.ParticleAdditive, texture);
            m.SetColor("_BaseColor", new Color(times, times, times, 1f));
            return m;
        }

        /// <summary>
        /// Fire: its light is added to what is behind it, and only part of that is hidden (the sheets hold the light already
        /// multiplied in, make_vfx_sims.py). Plain blending drew a dark outline round every puff in front of another; plain
        /// adding burnt the middle of a stream out to white.
        /// </summary>
        static Material Burning(Texture sheet)
        {
            var m = Mat(Greybox.ParticleSmoke, sheet);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            return m;
        }

        /// <summary>
        /// Fire dying down, for the sheets <see cref="Burning"/> draws: their light is not dimmed by the alpha, so the colour has
        /// to go dark in step with it, or a dying flame hangs there as a grey ghost. The steps are the alpha as a screen shows it
        /// (its 2.2th root), and blue and green go first, so the last of a flame is red.
        /// </summary>
        static void BurnOut(ParticleSystem ps, float from)
        {
            Color Left(float light)
            {
                float v = Mathf.Pow(light, 1f / 2.2f);
                return new Color(v, v * Mathf.Lerp(0.72f, 1f, light), v * Mathf.Lerp(0.5f, 1f, light));
            }
            float At(float k) => Mathf.Lerp(from, 1f, k);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, from), new GradientColorKey(Left(0.75f), At(0.25f)),
                              new GradientColorKey(Left(0.5f), At(0.5f)), new GradientColorKey(Left(0.25f), At(0.75f)), new GradientColorKey(Left(0.08f), At(0.92f)),
                              new GradientColorKey(Color.black, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, from), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = g;
        }

        static Material Steel(Color colour, float shine)
        {
            var m = new Material(Greybox.Lit);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", 0.75f);
            m.SetFloat("_Smoothness", shine);
            return m;
        }

        /// <summary>A puff of the simulated smoke, played once: it fades in, rolls outward and thins away.</summary>
        static void Billow(ParticleSystem ps, float from, float to)
        {
            Flipbook(ps, 8, 8, 0.06f, 1f);
            Grow(ps, from, to);
            Tumbled(ps);
            var col = ps.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        /// <summary>Leaning either way and mirrored half the time, but never upside down: the light in the pictures comes from above.</summary>
        static void Tumbled(ParticleSystem ps)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            ps.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0f, 0f);
        }

        /// <summary>Flames stand on their foot, up whichever way the camera leans, mirrored half the time.</summary>
        static void Upright(ParticleSystem ps)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.flip = new Vector3(0.5f, 0f, 0f);
            r.pivot = new Vector3(0f, 0.46f, 0f); // it stands on the point it is given
        }

        /// <summary>How far through its sheet the fireball has burnt out; the frames after it are empty.</summary>
        const float FireEnds = 0.74f;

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

        /// <summary>Turned to a random angle, so a picture never repeats the same way twice in a row.</summary>
        static void Turned(ParticleSystem ps)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        static readonly Color DustColour = new Color(0.78f, 0.72f, 0.62f, 0.8f);
        /// <summary>The scorch picture darkened: its smoky rim is a soot stain on the dark steel, not a pale disc.</summary>
        static readonly Color BurnColour = new Color(0.32f, 0.3f, 0.28f, 0.9f);

        /// <summary>A picture lying flat on the floor for <paramref name="lifeMin"/> to <paramref name="lifeMax"/> seconds, then fading.</summary>
        static ParticleSystem Decal(Transform parent, string name, string picture, float lifeMin, float lifeMax)
        {
            var ps = Make(parent, name, TwoSided(Mat(Greybox.ParticleSmoke, Sheet(picture))), Color.white, lifeMin, lifeMax, 0f, 0f, 2f, 2.4f, 0f);
            Flat(ps);
            Fade(ps, Color.white, Color.white, Color.white, holdUntil: 0.75f);
            return ps;
        }

        /// <summary>
        /// A picture that points a way (drawn pointing right): one system as drawn and a mirrored twin, so it can be turned
        /// to any direction on screen without ever showing upside down.
        /// </summary>
        static (ParticleSystem, ParticleSystem) Pointing(Transform parent, string name, Material shader, string picture, Color colour, float lifeMin, float lifeMax)
        {
            var mat = Mat(shader, Sheet(picture));
            var right = Make(parent, name, mat, colour, lifeMin, lifeMax, 0f, 0f, 1f, 1f, 0f);
            var left = Make(parent, name + "Left", mat, colour, lifeMin, lifeMax, 0f, 0f, 1f, 1f, 0f);
            left.GetComponent<ParticleSystemRenderer>().flip = new Vector3(1f, 0f, 0f);
            Fade(right, Color.white, Color.white, Color.white, holdUntil: 0.3f);
            Fade(left, Color.white, Color.white, Color.white, holdUntil: 0.3f);
            return (right, left);
        }

        /// <summary>The camera the pictures that point a way are turned for (the fight camera; the main camera if not set).</summary>
        public Camera View;

        /// <summary>
        /// One picture that points a way, its tail end at <paramref name="from"/> and pointing along <paramref name="dir"/>
        /// as seen on screen, <paramref name="size"/> metres long.
        /// </summary>
        void Pointed(ParticleSystem right, ParticleSystem left, Vector3 from, Vector3 dir, float size, Color colour)
        {
            var cam = View != null ? View : Camera.main;
            float x = 1f, y = 0f;
            if (cam != null)
            {
                var c = cam.transform;
                x = Vector3.Dot(dir, c.right);
                y = Vector3.Dot(dir, c.up);
            }
            float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg; // anticlockwise on screen from pointing right
            bool toLeft = x < 0f;
            if (toLeft) angle = Mathf.DeltaAngle(180f, angle); // the mirrored twin points left already
            (toLeft ? left : right).Emit(new ParticleSystem.EmitParams
            {
                position = from + dir.normalized * size * 0.42f, applyShapeToPosition = false,
                startSize = size, startColor = colour, rotation = -angle, // a particle's rotation turns it clockwise
            }, 1);
        }

        /// <summary>Tumbling pieces of metal: the four modelled ones whose names start with <paramref name="kind"/> (Vfx/FxScraps).</summary>
        static void Pieces(ParticleSystem ps, string kind)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            var found = new List<Mesh>();
            var model = Resources.Load<GameObject>("Vfx/FxScraps");
            if (model != null)
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                    if (f.name.StartsWith(kind) && f.sharedMesh != null && found.Count < 4) found.Add(f.sharedMesh);
            if (found.Count > 0) r.SetMeshes(found.ToArray(), found.Count);
            else { Debug.LogWarning("[Fx] Missing Resources/Vfx/FxScraps " + kind); r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); }
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
            // Solid metal cannot fade: it shrinks away at the very end
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.8f, 1f, 0f, 0f), new Keyframe(1f, 0f)));
        }

        /// <summary>
        /// Plays a flipbook sheet over each particle's life, from the share <paramref name="from"/> of the way through it to
        /// <paramref name="to"/>. A looping sheet may begin <paramref name="anyStart"/>.
        /// </summary>
        static void Flipbook(ParticleSystem ps, int columns, int rows, float from, float to, bool anyStart = false)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = columns;
            sheet.numTilesY = rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, Mathf.Min(to, 0.999f)));
            sheet.cycleCount = 1;
            if (anyStart) sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, columns * rows - 1f);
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

        static Texture2D _glow, _band;

        /// <summary>A white-hot core in a soft halo: sparks, flashes and electric glow.</summary>
        static Texture2D Glow => _glow != null ? _glow : _glow = Radial(64, r => Mathf.Clamp01(Mathf.Exp(-r * r * 9f) * 1.1f + Mathf.Exp(-r * r * 60f)));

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

        /// <summary>A white texture whose alpha is a function of the distance from the middle (0..1).</summary>
        static Texture2D Radial(int n, System.Func<float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "FxPattern", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Min(1f, Mathf.Sqrt(dx * dx + dy * dy));
                    float a = alpha(r) * Mathf.Clamp01((1f - r) * 4f); // nothing at the square's edge
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- lightning arcs

        const int ArcPool = 12, ArcPoints = 17; // 2 to a power, and one: each halving of the bolt adds its own kinks
        Material _arcMaterial;
        readonly List<Arc> _arcs = new List<Arc>();
        int _arcsAllowed = ArcPool;

        sealed class Arc
        {
            public LineRenderer Line;
            public Vector3 From, To;
            public float Until, NextJag;
        }

        /// <summary>A jagged bolt from <paramref name="from"/> to <paramref name="to"/> that flickers for a moment, often with a thinner one forking off it.</summary>
        public void Bolt(Vector3 from, Vector3 to, float seconds)
        {
            Bolt(from, to, seconds, 1f);
            if (Random.value > 0.6f) return;
            var along = to - from;
            var at = from + along * Random.Range(0.3f, 0.6f);
            Bolt(at, at + (along.normalized + Random.onUnitSphere * 0.9f).normalized * along.magnitude * Random.Range(0.3f, 0.5f), seconds * 0.8f, 0.5f);
        }

        void Bolt(Vector3 from, Vector3 to, float seconds, float width)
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
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.11f), new Keyframe(0.5f, 0.09f), new Keyframe(1f, 0.03f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(0.6f, 0.72f, 1f), 0f), new GradientColorKey(new Color(0.8f, 0.88f, 1f), 0.5f), new GradientColorKey(new Color(0.35f, 0.5f, 1f), 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                line.colorGradient = g;
                arc = new Arc { Line = line };
                _arcs.Add(arc);
            }
            if (arc == null || live >= _arcsAllowed) return; // all busy: the next call will have one
            arc.Line.widthMultiplier = width;
            arc.From = from;
            arc.To = to;
            arc.Until = Time.time + seconds;
            arc.NextJag = 0f;
            arc.Line.enabled = true;
            Jag(arc);
        }

        static readonly Vector3[] Kinks = new Vector3[ArcPoints];

        static void Jag(Arc arc)
        {
            Vector3 along = arc.To - arc.From;
            float length = along.magnitude;
            Vector3 side = Vector3.Cross(along, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, along).normalized;
            Kinks[0] = arc.From;
            Kinks[ArcPoints - 1] = arc.To;
            // Halve every stretch and push its middle aside, less each time: big bends with small ones on them
            float push = length * 0.17f;
            for (int step = ArcPoints - 1; step > 1; step /= 2, push *= 0.55f)
                for (int i = step / 2; i < ArcPoints; i += step)
                    Kinks[i] = (Kinks[i - step / 2] + Kinks[i + step / 2]) * 0.5f + side * Random.Range(-push, push) + up * Random.Range(-push, push) * 0.6f;
            arc.Line.SetPositions(Kinks);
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

        /// <summary>
        /// A flat picture facing a camera that looks down sinks its lower half into the floor, which slices it off, and hides
        /// inside the robot it goes off on. So the ones that face the camera are moved toward it along the line of sight, just
        /// far enough to clear the floor and the armour: they stay on the same spot of the screen. Never more than a quarter of
        /// the way, or a close-up (the Final Blow) would have an explosion at the lens.
        /// </summary>
        Vector3 Clear(ParticleSystem ps, Vector3 pos, float size)
        {
            if (View == null) return pos;
            bool flash = ps == _flare || ps == _flash || ps == _impact || ps == _burst || ps == _short;
            if (!flash && ps != _dust && ps != _smoke && ps != _fire && ps != _explosion && ps != _cloud) return pos;
            if (size <= 0f) size = ps.main.startSize.constantMax;
            var eye = View.transform;
            var sight = eye.position - pos;
            float far = sight.magnitude;
            if (far < 0.5f) return pos;
            sight /= far;
            if (sight.y < 0.15f) return pos;
            float low = pos.y - size * 0.55f * eye.up.y;
            return pos + sight * Mathf.Min(far * 0.25f, Mathf.Clamp((0.05f - low) / sight.y, flash ? 0.55f : 0f, 3f));
        }

        void Emit(ParticleSystem ps, Vector3 pos, int count, Vector3? velocity = null)
        {
            if (count <= 0) return;
            if (ps == _sparks) Emit(_fine, pos, count, velocity); // the big sparks never come without their fine spray
            var p = new ParticleSystem.EmitParams { position = Clear(ps, pos, 0f), applyShapeToPosition = true };
            if (velocity.HasValue) p.velocity = velocity.Value;
            ps.Emit(p, count);
        }

        /// <summary>Particles thrown along <paramref name="dir"/> in a cone <paramref name="spread"/> degrees wide.</summary>
        void Cone(ParticleSystem ps, Vector3 pos, Vector3 dir, float spread, int count, float speedMin, float speedMax)
        {
            if (count <= 0) return;
            if (ps == _sparks) Cone(_fine, pos, dir, Mathf.Min(170f, spread * 1.35f), count, speedMin * 0.5f, speedMax * 0.9f);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            float k = Mathf.Tan(Mathf.Clamp(spread, 1f, 170f) * 0.5f * Mathf.Deg2Rad);
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                var d = (dir + Random.insideUnitSphere * k).normalized;
                p.position = pos + Random.insideUnitSphere * 0.08f;
                p.velocity = d * Speed(speedMin, speedMax);
                ps.Emit(p, 1);
            }
        }

        /// <summary>Particles spraying round a vertical axis (a spinning blade): out sideways, a little up.</summary>
        void Fan(ParticleSystem ps, Vector3 pos, int count, float speedMin, float speedMax, float up)
        {
            if (ps == _sparks) Fan(_fine, pos, count, speedMin * 0.5f, speedMax * 0.9f, up * 1.3f);
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                p.position = pos;
                p.velocity = new Vector3(Mathf.Cos(a), Random.Range(0.05f, up), Mathf.Sin(a)).normalized * Speed(speedMin, speedMax);
                ps.Emit(p, 1);
            }
        }

        /// <summary>Most come off slowly and a few fly far, which is what makes a spray look like one.</summary>
        static float Speed(float min, float max)
        {
            float v = Random.value;
            return Mathf.Lerp(min, max, v * Mathf.Lerp(v, 1f, 0.35f));
        }

        void One(ParticleSystem ps, Vector3 pos, float size, Color color, Vector3 velocity = default)
        {
            ps.Emit(new ParticleSystem.EmitParams { position = Clear(ps, pos, size), applyShapeToPosition = false, startSize = size, startColor = color, velocity = velocity }, 1);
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
                    Dot(_trailFire, pos + Vector3.up * 0.12f, back * 0.8f + Vector3.up * 0.5f, Random.Range(0.65f, 0.9f), Random.Range(0.25f, 0.4f), Color.white);
                    break;
            }
        }

        /// <summary>The glint at the instant of a hit.</summary>
        public void Flare(Vector3 pos, float size = 1.8f, Color? color = null) => One(_flare, pos, size, color ?? Color.white);

        /// <summary>A ring racing out over the floor from <paramref name="pos"/>; an uncoloured one (a blow, not a charge) throws dust out with it.</summary>
        public void Shockwave(Vector3 pos, float size = 4f, Color? color = null)
        {
            One(_ring, new Vector3(pos.x, 0.06f, pos.z), size, color ?? Warm);
            if (color == null) DustRing(pos, size * 0.8f);
        }

        /// <summary>A ring of dust thrown out over the floor from <paramref name="pos"/> (slams and landings).</summary>
        public void DustRing(Vector3 pos, float size = 3f) =>
            One(_dustRing, new Vector3(pos.x, 0.05f, pos.z), size * Random.Range(0.9f, 1.1f), DustColour);

        /// <summary>The flash of a heavy blow landing.</summary>
        public void Impact(Vector3 pos, float size = 1.8f) => One(_impact, pos, size, Color.white);

        /// <summary>Cracks in the floor where something heavy came down, fading after a few seconds.</summary>
        public void Crack(Vector3 pos, float size = 2f) =>
            One(_crack, new Vector3(pos.x, 0.035f + Random.value * 0.01f, pos.z), size * Random.Range(0.9f, 1.1f), new Color(0.82f, 0.82f, 0.85f, 0.85f));

        /// <summary>Where a robot was wrecked: a burn on the floor, its metal scattered round it, a cloud of smoke rolling up.</summary>
        public void Wreck(Vector3 pos, float size = 1f)
        {
            One(_burn, new Vector3(pos.x, 0.032f + Random.value * 0.005f, pos.z), 3.2f * size * Random.Range(0.9f, 1.1f), BurnColour);
            One(_wreckage, new Vector3(pos.x, 0.042f + Random.value * 0.005f, pos.z), 2.6f * size * Random.Range(0.9f, 1.1f), Color.white);
            for (int i = 0; i < 2; i++)
                One(_cloud, pos + Vector3.up * (0.8f + i * 0.6f) * size + Random.insideUnitSphere * 0.3f, Random.Range(2f, 2.6f) * size,
                    new Color(0.42f, 0.4f, 0.38f, 0.7f), Vector3.up * Random.Range(0.6f, 1f));
        }

        /// <summary>
        /// A robot boosting: an exhaust streak out of its back and dust kicked up by its tyres. <paramref name="back"/>
        /// points out of the robot's back, <paramref name="radius"/> is its size.
        /// </summary>
        public void Boost(Vector3 pos, Vector3 back, float radius = 1f)
        {
            back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
            var side = Vector3.Cross(Vector3.up, back) * radius * 0.7f;
            var rear = new Vector3(pos.x, 0.45f * radius, pos.z) + back * radius * 0.9f;
            Pointed(_boost, _boostLeft, rear, back, 2.4f * radius, Color.white);
            var floor = new Vector3(pos.x, 0.15f, pos.z) + back * radius * 0.6f;
            Pointed(_tyre, _tyreLeft, floor + side, back, 1.6f * radius, new Color(0.8f, 0.74f, 0.64f, 0.8f));
            Pointed(_tyre, _tyreLeft, floor - side, back, 1.6f * radius, new Color(0.8f, 0.74f, 0.64f, 0.8f));
        }

        /// <summary>The core of a flame jet out of <paramref name="nozzle"/> along <paramref name="dir"/>, <paramref name="length"/> metres long.</summary>
        public void FlameJet(Vector3 nozzle, Vector3 dir, float length = 1.6f) =>
            Pointed(_jet, _jetLeft, nozzle, dir, length * Random.Range(0.9f, 1.1f), Color.white);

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
            if (count >= 10)
            {
                Emit(_flash, pos, 1);
                One(_burst, pos, Mathf.Min(2.2f, 0.8f + count * 0.04f), Color.white);
            }
        }

        /// <summary>
        /// A damaged robot spitting sparks: a short splutter that jumps out along <paramref name="dir"/> and rains to the floor,
        /// with a flicker of light at the break. <paramref name="bad"/>: a part about to give out.
        /// </summary>
        public void Sputter(Vector3 pos, Vector3 dir, bool bad)
        {
            Cone(_sparks, pos, dir.normalized + Vector3.up * 0.9f, 60f, bad ? Random.Range(9, 15) : Random.Range(6, 10), 1.5f, bad ? 6.5f : 5f);
            One(_flare, pos, bad ? Random.Range(0.8f, 1.2f) : Random.Range(0.55f, 0.8f), Ember);
            if (bad) LightFlash(pos, Warm, 1.8f, 2.6f, 0.09f);
        }

        /// <summary>Electricity: blue sparks and, for anything bigger than a crackle, lightning arcs jumping round the point.</summary>
        public void Electric(Vector3 pos, int count = 24)
        {
            Emit(_electric, pos, Mathf.Max(1, count / 3));
            if (count >= 6) Emit(_blueSparks, pos, count / 3);
            if (count >= 10) One(_short, pos, Mathf.Min(2.4f, 1f + count / 40f), Color.white);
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
        public void Flame(Vector3 pos, int count = 1) => Emit(_flame, pos + Vector3.up * 0.18f, count, Vector3.up * Random.Range(0.6f, 1.4f));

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
                    Impact(pos, 2.2f * more);
                    Fan(_sparks, pos, (int)(26 * more), 5f, 13f, 0.9f);
                    Cone(_sparks, pos, Vector3.up, 50f, (int)(10 * more), 6f, 12f);
                    Shockwave(pos, 4.5f * more);
                    Dust(floor, 12);
                    Crack(pos, 1.6f * more);
                    Shards(pos, dir, 5);
                    Emit(_debris, pos, power > 0.6f ? 3 : 1);
                    Embers(pos, 2);
                    LightFlash(pos, Warm, 5f * more);
                    break;
                case WeaponType.Rammer: // a piston punch: sparks blasted through, exhaust out of the back
                    Flare(pos, 2f * more);
                    Impact(pos, 1.9f * more);
                    Cone(_sparks, pos, dir + Vector3.up * 0.25f, 40f, (int)(28 * more), 6f, 15f);
                    Steam(pos - dir * 0.9f, -dir, 3);
                    Shards(pos, dir, 4);
                    Shockwave(pos, 2.6f * more);
                    Dust(floor, 4);
                    LightFlash(pos, Warm, 4f * more);
                    break;
                case WeaponType.Wedge: // scooped up: a low scraping spray along the floor
                    Flare(pos, 1.4f * more);
                    Impact(pos, 1.3f * more);
                    Cone(_sparks, floor, dir + Vector3.up * 0.15f, 55f, (int)(26 * more), 4f, 11f);
                    Dust(floor, 10);
                    Shards(pos, dir + Vector3.up, 3);
                    LightFlash(pos, Warm, 3f * more);
                    break;
                case WeaponType.SpikeLance: // a puncture: a narrow jet straight through and a splash back
                    Flare(pos, 1.5f * more);
                    Impact(pos, 1.4f * more);
                    Cone(_sparks, pos, dir + Vector3.up * 0.1f, 14f, (int)(18 * more), 10f, 18f);
                    Cone(_sparks, pos, -dir + Vector3.up * 0.5f, 50f, (int)(8 * more), 3f, 7f);
                    Shards(pos, dir, 4);
                    Steam(pos - dir * 0.8f, -dir, 1);
                    LightFlash(pos, Warm, 3f * more);
                    break;
                case WeaponType.LifterForks: // under and up: sparks thrown high, the hydraulics hissing
                    Flare(pos, 1.6f * more);
                    Impact(pos, 1.4f * more);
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
                    One(_short, pos, 1.3f * more, Color.white);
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
                    One(_short, pos, 1.8f * more, Color.white);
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
                Impact(pos, 2f);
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
            Wreck(pos, 1.2f);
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
            One(_pop, pos + Vector3.up * 0.7f * scale, Random.Range(2.4f, 2.8f) * scale, Color.white, Vector3.up * 0.6f);
            Impact(pos + Vector3.up * 0.5f, 2.6f * scale);
            _flash.Emit(new ParticleSystem.EmitParams { position = pos + Vector3.up * 0.4f, applyShapeToPosition = false, startSize = 3f * scale, velocity = Vector3.zero }, 1);
            Flare(pos + Vector3.up * 0.4f, 3.2f * scale);
            Shockwave(pos, 5.5f * scale);
            One(_burn, new Vector3(pos.x, 0.03f + Random.value * 0.005f, pos.z), 2.4f * scale * Random.Range(0.9f, 1.1f), BurnColour);
            Emit(_sparks, pos, 50);
            Emit(_fire, pos, 8, Vector3.up * 1.5f);
            Emit(_smoke, pos, 4, Vector3.up * 1.2f);
            Emit(_debris, pos, 12);
            LightFlash(pos, new Color(1f, 0.7f, 0.4f), 8f * scale, 9f, 0.35f);
        }
    }
}
