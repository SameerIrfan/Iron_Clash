using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Pooled particle effects for the prototype: sparks, electric arcs, fire, smoke and dust.
    /// Each effect is one particle system emitted on demand, which keeps draw calls low on phones.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        ParticleSystem _sparks, _electric, _fire, _smoke, _dust, _debris;

        public static Fx Create(Transform parent)
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<Fx>();
            fx._sparks = Make(go.transform, "Sparks", Greybox.ParticleAdditive, new Color(1f, 0.85f, 0.4f), 0.15f, 0.45f, 4f, 11f, 0.04f, 0.09f, 2.0f, true);
            fx._electric = Make(go.transform, "Electric", Greybox.ParticleAdditive, new Color(0.35f, 0.85f, 1f), 0.1f, 0.3f, 2f, 7f, 0.05f, 0.12f, 0f, true);
            fx._fire = Make(go.transform, "Fire", Greybox.ParticleAdditive, new Color(1f, 0.45f, 0.1f), 0.3f, 0.6f, 0.5f, 2f, 0.4f, 0.9f, -0.3f, false);
            fx._smoke = Make(go.transform, "Smoke", Greybox.ParticleSmoke, new Color(0.15f, 0.15f, 0.15f, 0.6f), 1.2f, 2.2f, 0.4f, 1.2f, 0.8f, 1.6f, -0.15f, false);
            fx._dust = Make(go.transform, "Dust", Greybox.ParticleSmoke, new Color(0.55f, 0.5f, 0.42f, 0.4f), 0.4f, 0.8f, 1f, 3f, 0.4f, 0.8f, 0f, false);
            fx._debris = Make(go.transform, "Debris", Greybox.Mat(new Color(0.3f, 0.3f, 0.32f)), Color.white, 0.8f, 1.4f, 3f, 8f, 0.08f, 0.2f, 2.5f, false);
            var debrisRenderer = fx._debris.GetComponent<ParticleSystemRenderer>();
            debrisRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            debrisRenderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            return fx;
        }

        static ParticleSystem Make(Transform parent, string name, Material mat, Color color,
            float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, float gravity, bool stretch)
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
            main.maxParticles = 300; // workflow budget: 300 live particles in battle, across all effects
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f;
                r.lengthScale = 1.5f;
            }
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, int count, Vector3? velocity = null)
        {
            var p = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true };
            if (velocity.HasValue) p.velocity = velocity.Value;
            ps.Emit(p, count);
        }

        public void Sparks(Vector3 pos, int count = 18) => Emit(_sparks, pos, count);
        public void Electric(Vector3 pos, int count = 24) => Emit(_electric, pos, count);
        public void Fire(Vector3 pos, Vector3 velocity, int count = 2) => Emit(_fire, pos, count, velocity);
        public void Smoke(Vector3 pos, int count = 1) => Emit(_smoke, pos, count, Vector3.up * 1.2f);
        public void Dust(Vector3 pos, int count = 8) => Emit(_dust, pos, count);

        public void Explosion(Vector3 pos)
        {
            Emit(_sparks, pos, 60);
            Emit(_fire, pos, 25, Vector3.up * 2f);
            Emit(_smoke, pos, 20, Vector3.up * 1.5f);
            Emit(_debris, pos, 14);
        }
    }
}
