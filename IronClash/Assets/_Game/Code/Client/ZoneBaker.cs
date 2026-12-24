using System.Collections.Generic;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Draws many paint zones in one go. The models have one material per zone (steel, rubber, trim, lights ...), and every
    /// one of them is a draw call of its own. This copies each zone's colour and shine into the vertices of one mesh, which
    /// the robot shader reads instead of its material (_ZONES). Robots are baked part by part, the arena as a few large pieces.
    /// Body paint with a pattern or stickers keeps its own material.
    /// </summary>
    public static class ZoneBaker
    {
        const string RobotShader = "IronClash/Robot";

        static Material _zones, _chain;

        /// <summary>The one material all baked zones share.</summary>
        static Material Zones(Material any)
        {
            if (_zones != null) return _zones;
            _zones = new Material(any.shader) { name = "Zones", enableInstancing = false };
            _zones.SetColor("_BaseColor", Color.white);
            _zones.SetFloat("_WearScale", any.GetFloat("_WearScale"));
            _zones.SetColor("_PrimerColor", any.GetColor("_PrimerColor"));
            _zones.EnableKeyword("_ZONES");
            return _zones;
        }

        /// <summary>The same for a chainsaw's chain, whose links the shader carries round the bar (SawChain).</summary>
        static Material Chain(Material any)
        {
            if (_chain != null) return _chain;
            _chain = new Material(Zones(any)) { name = "Chain zones" };
            _chain.DisableKeyword("_ZONES");
            _chain.EnableKeyword("_CHAIN");
            return _chain;
        }

        public static bool IsZone(Material m) => m != null && m.shader.name == RobotShader && !m.IsKeywordEnabled("_PAINTJOB") && m.GetFloat("_Chrome") <= 0f /* the vertices have no room for the mirror */ && !m.IsKeywordEnabled("_ZONES") && !m.IsKeywordEnabled("_CHAIN");

        /// <summary>A mesh in the making.</summary>
        sealed class Builder
        {
            readonly List<Vector3> _pos = new List<Vector3>(), _normal = new List<Vector3>();
            readonly List<Vector4> _colour = new List<Vector4>(), _glow = new List<Vector4>();
            readonly List<Vector4> _wear = new List<Vector4>(); // metallic, everyday wear, swatch slice + 1, chain link
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<Vector4> _tangent = new List<Vector4>();
            readonly List<List<List<int>>> _tris = new List<List<List<int>>>(); // submesh, detail level

            public bool Empty => _pos.Count == 0;

            /// <summary>Adds one submesh of a model, moved by at, to submesh number into of the new mesh, with so many detail levels.</summary>
            public void Add(Mesh mesh, int sub, Matrix4x4 at, Material mat, Color? paint, int into, int levels = 1, int links = 0)
            {
                while (_tris.Count <= into) _tris.Add(new List<List<int>>());
                while (_tris[into].Count < levels) _tris[into].Add(new List<int>());
                var verts = mesh.vertices;
                var normals = mesh.normals;
                var uvs = mesh.uv;
                var tangents = mesh.tangents;
                var marks = links > 0 ? mesh.uv2 : null;
                bool hasUv = uvs.Length == verts.Length, hasTangent = tangents.Length == verts.Length;
                var turn = at.inverse.transpose;
                bool mirrored = at.determinant < 0f;
                Vector4 colour = Vector4.one, glow = Vector4.zero;
                var wear = Vector4.zero;
                if (mat != null)
                {
                    var c = (paint ?? mat.GetColor("_BaseColor")).linear;
                    var e = mat.GetColor("_EmissionColor"); // an HDR colour: already linear
                    colour = new Vector4(c.r, c.g, c.b, mat.GetFloat("_Smoothness"));
                    glow = new Vector4(e.r, e.g, e.b, mat.GetFloat("_WearStrength"));
                    wear = new Vector4(mat.GetFloat("_Metallic"), mat.GetFloat("_Wear"), mat.HasProperty("_Swatch") ? mat.GetFloat("_Swatch") : 0f, 0f);
                }
                var index = new Dictionary<int, int>();
                for (int level = 0; level < levels; level++)
                {
                    var source = mesh.GetTriangles(sub, level, true);
                    var tris = _tris[into][level];
                    for (int i = 0; i < source.Length; i += 3)
                        for (int k = 0; k < 3; k++)
                        {
                            int v = source[i + (mirrored ? 2 - k : k)];
                            if (!index.TryGetValue(v, out int n))
                            {
                                index[v] = n = _pos.Count;
                                _pos.Add(at.MultiplyPoint3x4(verts[v]));
                                _normal.Add(turn.MultiplyVector(normals[v]).normalized);
                                _colour.Add(colour);
                                _glow.Add(glow);
                                if (marks != null) wear.w = 1 + Mathf.FloorToInt(marks[v].x * links) + (marks[v].y > 0.5f ? 0.5f : 0f);
                                _wear.Add(wear);
                                _uv.Add(hasUv ? uvs[v] : Vector2.zero);
                                if (hasTangent)
                                {
                                    var t = at.MultiplyVector(tangents[v]).normalized;
                                    _tangent.Add(new Vector4(t.x, t.y, t.z, tangents[v].w * (mirrored ? -1f : 1f)));
                                }
                                else _tangent.Add(Vector4.zero);
                            }
                            tris.Add(n);
                        }
                }
            }

            public Mesh Build(string name, Mesh like = null)
            {
                var m = new Mesh { name = name };
                if (_pos.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_pos);
                m.SetNormals(_normal);
                m.SetTangents(_tangent);
                m.SetUVs(0, _uv);
                m.SetUVs(1, _colour);
                m.SetUVs(2, _glow);
                m.SetUVs(3, _wear);
                m.subMeshCount = _tris.Count;
                int levels = like != null ? like.lodCount : 1;
                if (levels > 1) m.lodCount = levels;
                for (int i = 0; i < _tris.Count; i++)
                    for (int level = 0; level < levels; level++)
                        m.SetIndices(_tris[i][level], MeshTopology.Triangles, i, level, false);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        /// <summary>
        /// Merges a part's plain zones into one; patterned body paint stays as it is. The new mesh goes into made, for the
        /// caller to destroy. Meshes already baked for the same materials are used again.
        /// </summary>
        public static void BakePart(Renderer r, Dictionary<string, Mesh> made)
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
            var mesh = filter.sharedMesh;
            var mats = r.sharedMaterials;
            if (mats.Length != mesh.subMeshCount) return;
            int zones = 0;
            foreach (var m in mats)
            {
                if (m == null || m.shader.name != RobotShader) return; // greybox stand-ins
                if (IsZone(m)) zones++;
            }
            if (zones < 2) return;

            string key = mesh.GetInstanceID().ToString();
            foreach (var m in mats) key += "," + m.GetInstanceID();
            int links = SawChain.Links(r.name);
            if (mesh.uv2.Length != mesh.vertexCount) links = 0;
            var kept = new List<Material> { links > 0 ? Chain(mats[0]) : Zones(mats[0]) };
            foreach (var m in mats) if (!IsZone(m)) kept.Add(m);
            if (!made.TryGetValue(key, out var baked))
            {
                var b = new Builder();
                int next = 1;
                for (int i = 0; i < mats.Length; i++)
                {
                    bool zone = IsZone(mats[i]);
                    b.Add(mesh, i, Matrix4x4.identity, zone ? mats[i] : null, null, zone ? 0 : next++, mesh.lodCount, links);
                }
                made[key] = baked = b.Build(mesh.name + " zones", mesh);
            }
            filter.sharedMesh = baked;
            r.sharedMaterials = kept.ToArray();
        }

        /// <summary>
        /// Merges still parts into one mesh with a submesh for the zones and one for each other material (the glass), in
        /// the space of root, and takes the originals away. Parts with materials that cannot be merged are left alone.
        /// </summary>
        public static Mesh Merge(IEnumerable<MeshRenderer> parts, Transform root, string name)
        {
            var b = new Builder();
            var mats = new List<Material> { null };
            var block = new MaterialPropertyBlock();
            var toLocal = root.worldToLocalMatrix;
            foreach (var r in parts)
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                var own = r.sharedMaterials;
                if (mesh == null || !mesh.isReadable || own.Length != mesh.subMeshCount || !CanMerge(r)) continue;
                for (int i = 0; i < own.Length; i++)
                {
                    bool zone = IsZone(own[i]);
                    int into = 0;
                    Color? paint = null;
                    if (zone)
                    {
                        mats[0] = Zones(own[i]);
                        r.GetPropertyBlock(block, i);
                        if (block.HasColor("_BaseColor")) paint = block.GetColor("_BaseColor"); // a painted container
                        block.Clear();
                    }
                    else
                    {
                        into = mats.IndexOf(own[i]);
                        if (into < 0) { into = mats.Count; mats.Add(own[i]); }
                    }
                    b.Add(mesh, i, toLocal * r.transform.localToWorldMatrix, zone ? own[i] : null, paint, into);
                }
                Object.Destroy(r.GetComponent<MeshFilter>());
                r.enabled = false;
                Object.Destroy(r);
            }
            if (b.Empty) return null;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var baked = b.Build(name);
            go.AddComponent<MeshFilter>().sharedMesh = baked;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            return baked;
        }

        public static bool CanMerge(Renderer r)
        {
            foreach (var m in r.sharedMaterials)
                if (m == null || !IsZone(m)) return false;
            return true;
        }
    }
}
