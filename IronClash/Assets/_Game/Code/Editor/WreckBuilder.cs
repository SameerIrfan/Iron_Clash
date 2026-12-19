using System.Collections.Generic;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Cuts a robot's chassis into the pieces it breaks into (Final Blow). The models are assembled from loose shells
    /// (plates, vents, bolts), so no polygon is cut: each shell goes to one of six corners, and shells that span most of the
    /// robot stay behind as the hulk. The pieces are hidden children named WRECK_n (WRECK_Hulk for the rest) under the
    /// chassis, in its own space, so the wear shader looks the same on them.
    /// </summary>
    static class WreckBuilder
    {
        const string ChassisName = "Chassis";

        public static void Build(GameObject model, AssetImportContext context)
        {
            var filter = Find(model.transform)?.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            var mesh = filter.sharedMesh;
            var mats = filter.GetComponent<MeshRenderer>().sharedMaterials;
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var tangents = mesh.tangents;
            bool hasUv = uvs.Length == verts.Length, hasTangent = tangents.Length == verts.Length;

            // Shells: vertices at the same place belong together, however the import split them
            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            void Join(int a, int b) { a = Root(a); b = Root(b); if (a != b) parent[b] = a; }
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 1000f);
                if (at.TryGetValue(key, out int first)) Join(first, i); else at[key] = i;
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s, 0, true);
                for (int t = 0; t < tris.Length; t += 3) { Join(tris[t], tris[t + 1]); Join(tris[t], tris[t + 2]); }
            }
            var bounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < verts.Length; i++)
            {
                int r = Root(i);
                if (bounds.TryGetValue(r, out var b)) { b.Encapsulate(verts[i]); bounds[r] = b; }
                else bounds[r] = new Bounds(verts[i], Vector3.zero);
            }

            // Work in the model's space (forward is +Z there), whatever axes the mesh itself uses
            var toModel = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            Bounds InModel(Bounds b)
            {
                var m = new Bounds(toModel.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    m.Encapsulate(toModel.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1))));
                return m;
            }
            var whole = InModel(mesh.bounds);
            var cell = new Dictionary<int, int>();
            foreach (var kv in bounds)
            {
                var b = InModel(kv.Value);
                bool spans = b.size.x > whole.size.x * 0.6f && b.size.z > whole.size.z * 0.45f;
                int x = b.center.x < whole.center.x ? 0 : 1;
                int z = Mathf.Clamp((int)((b.center.z - whole.min.z) / Mathf.Max(0.01f, whole.size.z) * 3f), 0, 2);
                cell[kv.Key] = spans ? -1 : x + z * 2;
            }

            int pieces = 0;
            for (int c = -1; c < 6; c++)
            {
                var newVerts = new List<Vector3>();
                var newNormals = new List<Vector3>();
                var newUvs = new List<Vector2>();
                var newTangents = new List<Vector4>();
                var newTris = new List<List<int>>();
                var newMats = new List<Material>();
                var map = new Dictionary<int, int>();
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s, 0, true);
                    var list = new List<int>();
                    foreach (int i in tris)
                    {
                        if (cell[Root(i)] != c) continue;
                        if (!map.TryGetValue(i, out int n))
                        {
                            map[i] = n = newVerts.Count;
                            newVerts.Add(verts[i]);
                            newNormals.Add(normals[i]);
                            if (hasUv) newUvs.Add(uvs[i]);
                            if (hasTangent) newTangents.Add(tangents[i]);
                        }
                        list.Add(n);
                    }
                    if (list.Count == 0) continue;
                    newTris.Add(list);
                    newMats.Add(mats[Mathf.Min(s, mats.Length - 1)]);
                }
                if (newVerts.Count == 0) continue;
                string name = c < 0 ? "WRECK_Hulk" : "WRECK_" + c;
                var part = new Mesh { name = $"{model.name}_{name}", subMeshCount = newTris.Count };
                part.SetVertices(newVerts);
                part.SetNormals(newNormals);
                if (hasUv) part.SetUVs(0, newUvs);
                if (hasTangent) part.SetTangents(newTangents);
                for (int s = 0; s < newTris.Count; s++) part.SetTriangles(newTris[s], s);
                part.RecalculateBounds();
                part.UploadMeshData(true);
                var go = new GameObject(name);
                go.transform.SetParent(filter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = part;
                go.AddComponent<MeshRenderer>().sharedMaterials = newMats.ToArray();
                go.SetActive(false);
                context.AddObjectToAsset(part.name, part);
                pieces++;
            }
            Debug.Log($"[IronClash] {model.name}: {bounds.Count} shells, wreck of {pieces} pieces");
        }

        static Transform Find(Transform t)
        {
            if (t.name == ChassisName) return t;
            foreach (Transform c in t)
            {
                var f = Find(c);
                if (f != null) return f;
            }
            return null;
        }
    }
}
