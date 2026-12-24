using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronClash.EditorTools
{
    /// <summary>
    /// The lighter meshes the models bring for far away (X_LOW beside X, made by robot_common.py) become detail level 1 of
    /// X's own mesh, and their objects go. ZoneBaker carries the levels along; RobotView chooses.
    /// </summary>
    static class DetailBuilder
    {
        const string Suffix = "_LOW";

        public static void Build(GameObject model)
        {
            foreach (var low in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!low.name.EndsWith(Suffix)) continue;
                string name = low.name.Substring(0, low.name.Length - Suffix.Length);
                var full = low.transform.parent != null ? low.transform.parent.Find(name)?.GetComponent<MeshFilter>() : null;
                if (full == null) Debug.LogError($"[IronClash] {model.name}: {low.name} has no {name} beside it");
                else Join(model, full, low);
                var mesh = low.sharedMesh;
                Object.DestroyImmediate(low.gameObject);
                Object.DestroyImmediate(mesh, true);
            }
        }

        static void Join(GameObject model, MeshFilter full, MeshFilter low)
        {
            Mesh a = full.sharedMesh, b = low.sharedMesh;
            var mats = full.GetComponent<MeshRenderer>().sharedMaterials;
            var lowMats = low.GetComponent<MeshRenderer>().sharedMaterials;
            var verts = new List<Vector3>(a.vertices);
            var normals = new List<Vector3>(a.normals);
            // The swatches' UVs and the normal map's tangents come along (meshes without them get none)
            bool uv = a.uv.Length == a.vertexCount && b.uv.Length == b.vertexCount;
            bool tangent = a.tangents.Length == a.vertexCount && b.tangents.Length == b.vertexCount;
            var uvs = new List<Vector2>(uv ? a.uv : new Vector2[0]);
            var tangents = new List<Vector4>(tangent ? a.tangents : new Vector4[0]);
            // A chainsaw's links know their number (SawChain)
            bool mark = a.uv2.Length == a.vertexCount && b.uv2.Length == b.vertexCount;
            var marks = new List<Vector2>(mark ? a.uv2 : new Vector2[0]);
            var near = new List<int[]>();
            for (int i = 0; i < a.subMeshCount; i++) near.Add(a.GetTriangles(i, true));
            var far = new List<int>[a.subMeshCount];
            for (int i = 0; i < far.Length; i++) far[i] = new List<int>();

            var at = full.transform.worldToLocalMatrix * low.transform.localToWorldMatrix;
            int first = verts.Count;
            foreach (var v in b.vertices) verts.Add(at.MultiplyPoint3x4(v));
            foreach (var n in b.normals) normals.Add(at.MultiplyVector(n).normalized);
            if (uv) uvs.AddRange(b.uv);
            if (mark) marks.AddRange(b.uv2);
            if (tangent)
                foreach (var t in b.tangents)
                {
                    var d = at.MultiplyVector(t).normalized;
                    tangents.Add(new Vector4(d.x, d.y, d.z, t.w));
                }
            for (int i = 0; i < b.subMeshCount; i++)
            {
                int into = System.Array.FindIndex(mats, m => m.name == lowMats[i].name);
                if (into < 0)
                {
                    Debug.LogError($"[IronClash] {model.name}: {low.name} has the zone {lowMats[i].name}, {full.name} does not");
                    return;
                }
                foreach (int v in b.GetTriangles(i, true)) far[into].Add(first + v);
            }
            for (int i = 0; i < far.Length; i++)
                if (far[i].Count == 0) Debug.LogWarning($"[IronClash] {model.name}: {full.name} loses the zone {mats[i].name} from far away");

            a.Clear();
            if (verts.Count > 65000) a.indexFormat = IndexFormat.UInt32;
            a.SetVertices(verts);
            a.SetNormals(normals);
            if (uv) a.SetUVs(0, uvs);
            if (mark) a.SetUVs(1, marks);
            if (tangent) a.SetTangents(tangents);
            a.subMeshCount = near.Count;
            a.lodCount = 2;
            for (int i = 0; i < near.Count; i++)
            {
                a.SetIndices(near[i], MeshTopology.Triangles, i, 0, false);
                a.SetIndices(far[i], MeshTopology.Triangles, i, 1, false);
            }
            a.RecalculateBounds();
        }
    }
}
