using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Joins an owner's venue into two meshes as it is imported, so each material is drawn once instead of once a piece (the
    /// Foundry's 64 loose floor tiles alone were 256 draw calls). The still pieces become one mesh; everything the
    /// game moves (tiles, rings, saws, grates, doors, hammers, gates) becomes one skinned mesh with a bone for each piece, which
    /// is the piece itself: the game moves it as before. The pieces keep their own mesh, switched off, because the game
    /// measures them. A piece is hidden by scaling it to nothing, not by switching it off.
    /// </summary>
    sealed class VenueJoiner : AssetPostprocessor
    {
        const string Venues = "Assets/_Game/Resources/Venues/AR_";
        static readonly string[] Moves = { "MOVE_", "SPIN_", "TILE_", "RING_", "PIT_" }; // what ArenaView drives
        public const string Still = "Venue_Still", Moving = "Venue_Moving";

        public override uint GetVersion() => 2; // raise it when the joining changes: the models are imported again
        public override int GetPostprocessOrder() => 10; // after ArtImporter

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Venues)) return;
            var pieces = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null).ToList();
            var still = pieces.Where(p => !Moves.Any(m => p.name.StartsWith(m))).ToList(); // the Substation's grids and coil are named, but stand still
            var moving = pieces.Except(still).ToList();
            Join(model, still, Still, false);
            Join(model, moving, Moving, true);
            foreach (var p in still)
            {
                var mesh = p.sharedMesh;
                Object.DestroyImmediate(p.gameObject);
                Object.DestroyImmediate(mesh, true);
            }
            foreach (var p in moving) p.GetComponent<MeshRenderer>().enabled = false;
        }

        void Join(GameObject model, List<MeshFilter> pieces, string name, bool bones)
        {
            if (pieces.Count == 0) return;
            var pos = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var mats = new List<Material>();
            var tris = new List<List<int>>();
            var toModel = model.transform.worldToLocalMatrix;
            for (int k = 0; k < pieces.Count; k++)
            {
                var mesh = pieces[k].sharedMesh;
                var own = pieces[k].GetComponent<MeshRenderer>().sharedMaterials;
                var at = toModel * pieces[k].transform.localToWorldMatrix;
                var turn = at.inverse.transpose;
                bool mirrored = at.determinant < 0f;
                int first = pos.Count;
                Vector3[] v = mesh.vertices, n = mesh.normals;
                var t = mesh.tangents;
                var uv = mesh.uv;
                for (int i = 0; i < v.Length; i++)
                {
                    pos.Add(at.MultiplyPoint3x4(v[i]));
                    normals.Add(turn.MultiplyVector(n[i]).normalized);
                    uvs.Add(uv.Length == v.Length ? uv[i] : Vector2.zero);
                    var along = t.Length == v.Length ? at.MultiplyVector(t[i]).normalized : Vector3.right;
                    tangents.Add(new Vector4(along.x, along.y, along.z, (t.Length == v.Length ? t[i].w : 1f) * (mirrored ? -1f : 1f)));
                    if (bones) weights.Add(new BoneWeight { boneIndex0 = k, weight0 = 1f });
                }
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = own[Mathf.Min(s, own.Length - 1)];
                    int into = mats.FindIndex(m => m == mat || (m != null && mat != null && m.name == mat.name));
                    if (into < 0) { into = mats.Count; mats.Add(mat); tris.Add(new List<int>()); }
                    var source = mesh.GetTriangles(s);
                    for (int i = 0; i < source.Length; i += 3)
                        for (int c = 0; c < 3; c++) tris[into].Add(first + source[i + (mirrored ? 2 - c : c)]);
                }
            }

            var joined = new Mesh { name = $"{model.name}_{name}" };
            if (pos.Count > 65000) joined.indexFormat = IndexFormat.UInt32;
            joined.SetVertices(pos);
            joined.SetNormals(normals);
            joined.SetTangents(tangents);
            joined.SetUVs(0, uvs);
            joined.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) joined.SetTriangles(tris[s], s);
            var go = new GameObject(name);
            go.transform.SetParent(model.transform, false);
            if (bones)
            {
                joined.boneWeights = weights.ToArray();
                joined.bindposes = pieces.Select(p => p.transform.worldToLocalMatrix * go.transform.localToWorldMatrix).ToArray();
            }
            joined.RecalculateBounds();
            MeshUtility.Optimize(joined);
            joined.UploadMeshData(true);
            context.AddObjectToAsset(joined.name, joined);
            if (bones)
            {
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = joined;
                r.bones = pieces.Select(p => p.transform).ToArray();
                r.quality = SkinQuality.Bone1;
                r.updateWhenOffscreen = false;
                r.sharedMaterials = mats.ToArray();
                // Room for a piece that rises, swings or falls: the arena is on screen all through a match anyway
                var b = joined.bounds;
                b.Expand(6f);
                r.localBounds = b;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = joined;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            }
            Debug.Log($"[IronClash] {model.name} {name}: {pieces.Count} pieces, {pos.Count} vertices, {mats.Count} materials");
        }
    }
}
