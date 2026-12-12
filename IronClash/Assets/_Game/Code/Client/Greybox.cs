using System.Collections.Generic;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Shared helpers for the greybox prototype: materials by colour, primitive shapes, and the
    /// mapping from simulation space (X right, Y forward) to Unity world space (X right, Z forward).
    /// Final art replaces the primitives in Phase 3; the views keep the same structure.
    /// </summary>
    public static class Greybox
    {
        static Material _lit, _unlit, _particle, _smoke;
        static readonly Dictionary<(Color, bool), Material> Cache = new Dictionary<(Color, bool), Material>();
        static Texture2D _softDot;

        public static Material Lit => _lit ??= Load("Materials/Lit", "Universal Render Pipeline/Lit");
        public static Material Unlit => _unlit ??= Load("Materials/Unlit", "Universal Render Pipeline/Unlit");

        public static Material ParticleAdditive
        {
            get
            {
                if (_particle == null)
                {
                    _particle = new Material(Load("Materials/Particle", "Universal Render Pipeline/Particles/Unlit"));
                    _particle.SetTexture("_BaseMap", SoftDot);
                }
                return _particle;
            }
        }

        public static Material ParticleSmoke
        {
            get
            {
                if (_smoke == null)
                {
                    _smoke = new Material(Load("Materials/Smoke", "Universal Render Pipeline/Particles/Unlit"));
                    _smoke.SetTexture("_BaseMap", SoftDot);
                }
                return _smoke;
            }
        }

        static Material Load(string resource, string fallbackShader)
        {
            var m = Resources.Load<Material>(resource);
            if (m != null) return m;
            Debug.LogWarning($"[IronClash] Missing {resource}; run 'Iron Clash/Run Project Setup'. Using {fallbackShader}.");
            return new Material(Shader.Find(fallbackShader));
        }

        /// <summary>Radial soft dot used for particles, generated once at runtime.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (_softDot != null) return _softDot;
                const int n = 64;
                _softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                _softDot.SetPixels32(px);
                _softDot.Apply();
                return _softDot;
            }
        }

        public static Material Mat(Color c, bool unlit = false)
        {
            if (Cache.TryGetValue((c, unlit), out var m) && m != null) return m;
            m = new Material(unlit ? Unlit : Lit);
            m.SetColor("_BaseColor", c);
            Cache[(c, unlit)] = m;
            return m;
        }

        static readonly Dictionary<PrimitiveType, Mesh> Meshes = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>
        /// A primitive shape with no collider. GameObject.CreatePrimitive always adds one, and on phones the physics colliders are
        /// stripped from the build (the game uses none), so it logged "MeshCollider doesn't exist" about twenty times a match.
        /// </summary>
        public static GameObject Primitive(PrimitiveType type)
        {
            if (!Meshes.TryGetValue(type, out var mesh) || mesh == null)
            {
                mesh = Resources.GetBuiltinResource<Mesh>(type == PrimitiveType.Plane ? "New-Plane.fbx" : type + ".fbx");
                Meshes[type] = mesh;
            }
            if (mesh == null)
            {
                var fallback = GameObject.CreatePrimitive(type);
                Object.Destroy(fallback.GetComponent<Collider>());
                return fallback;
            }
            var go = new GameObject(type.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            return go;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color, string name = null, bool unlit = false)
        {
            var go = Primitive(type);
            go.name = name ?? type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(color, unlit);
            return go;
        }

        public static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color c, string name = null, bool unlit = false) =>
            Prim(PrimitiveType.Cube, parent, pos, size, c, name, unlit);

        public static Vector3 World(Vec2 v, float y = 0f) => new Vector3(v.X, y, v.Y);

        public static Quaternion Yaw(float simHeadingRadians) => Quaternion.Euler(0f, simHeadingRadians * Mathf.Rad2Deg, 0f);

        public static Color Hex(uint rgba) => new Color(((rgba >> 24) & 0xFF) / 255f, ((rgba >> 16) & 0xFF) / 255f, ((rgba >> 8) & 0xFF) / 255f, (rgba & 0xFF) / 255f);
    }
}
