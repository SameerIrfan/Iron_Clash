using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Measures the robot and weapon models against the simulation: each body's footprint (front, back, side) and how far
    /// each weapon reaches at rest and at the height of its strike. Writes Tools/logs/reach_report.txt.
    ///
    ///   Unity -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ReachReport.Run
    /// </summary>
    public static class ReachReport
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var def in Core.Data.GameData.Robots)
            {
                var prefab = Resources.Load<GameObject>($"Robots/RB_{def.Archetype}_{def.Name.Replace(" ", "")}");
                if (prefab == null) { sb.AppendLine($"{def.Name}: no model"); continue; }
                var inst = Object.Instantiate(prefab);
                Transform weapon = null;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "WEAPON_Base") weapon = t;
                var hull = Points(inst.transform, t => !Under(t, weapon) && !t.name.StartsWith("WRECK_") && t.gameObject.activeInHierarchy);
                sb.AppendLine($"{def.Name} r={def.Radius:0.00} weapon={def.BaseWeapon} range={Core.Data.GameData.Weapon(def.BaseWeapon).Range:0.00}");
                sb.AppendLine("  hull " + Extents(hull));
                if (weapon != null)
                {
                    sb.AppendLine("  weapon rest   " + Extents(Points(inst.transform, t => Under(t, weapon))));
                    var rest = weapon.localPosition;
                    var rot = weapon.localRotation;
                    switch (def.BaseWeapon)
                    {
                        case Core.Data.WeaponType.SledgeHammer: weapon.localRotation = rot * Quaternion.Euler(34f, 0, 0); break; // where the head meets the floor
                        case Core.Data.WeaponType.Rammer:
                        case Core.Data.WeaponType.SpikeLance:
                        case Core.Data.WeaponType.ShockClaws: weapon.localPosition = rest + Vector3.forward * 0.34f; break;
                        case Core.Data.WeaponType.Wedge:
                        case Core.Data.WeaponType.LifterForks: weapon.localRotation = rot * Quaternion.Euler(-30f, 0, 0); break;
                    }
                    sb.AppendLine("  weapon strike " + Extents(Points(inst.transform, t => Under(t, weapon))));
                    sb.AppendLine($"  weapon pivot {weapon.position}");
                }
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("SOCKET_")) sb.AppendLine($"  {t.name} {t.position}");
                foreach (var f in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.name.EndsWith("_LOW") || f.name.StartsWith("WRECK_")) continue;
                    var one = Points(inst.transform, t => t == f.transform);
                    float front = -9f; foreach (var p in one) front = Mathf.Max(front, p.z);
                    if (front > 0.6f) sb.AppendLine($"    part {f.name}: " + Extents(one));
                }
                Object.DestroyImmediate(inst);
            }
            foreach (var prefab in Resources.LoadAll<GameObject>("AddOns"))
            {
                var inst = Object.Instantiate(prefab);
                sb.AppendLine($"{prefab.name} " + Extents(Points(inst.transform, t => true)));
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("FX_")) sb.AppendLine($"  {t.name} at {t.position}");
                    else if ((t.name.StartsWith("MOVE_") || t.name.StartsWith("SPIN_")) && !t.name.EndsWith("_LOW"))
                        sb.AppendLine($"  {t.name} at {t.position} turned {t.eulerAngles} " + Extents(Points(inst.transform, x => Under(x, t))));
                Object.DestroyImmediate(inst);
            }
            Directory.CreateDirectory("../Tools/logs");
            File.WriteAllText("../Tools/logs/reach_report.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }

        static bool Under(Transform t, Transform parent)
        {
            if (parent == null) return false;
            for (var x = t; x != null; x = x.parent) if (x == parent) return true;
            return false;
        }

        static List<Vector3> Points(Transform root, System.Func<Transform, bool> keep)
        {
            var list = new List<Vector3>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!keep(f.transform) || f.sharedMesh == null) continue;
                var r = f.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;
                foreach (var v in f.sharedMesh.vertices) list.Add(f.transform.TransformPoint(v));
            }
            return list;
        }

        static string Extents(List<Vector3> pts)
        {
            if (pts.Count == 0) return "(none)";
            float minX = 1e9f, maxX = -1e9f, minZ = 1e9f, maxZ = -1e9f, minY = 1e9f, maxY = -1e9f, rad = 0f, lowFront = -1e9f;
            foreach (var p in pts)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
                rad = Mathf.Max(rad, new Vector2(p.x, p.z).magnitude);
                if (p.y < 0.7f) lowFront = Mathf.Max(lowFront, p.z);
            }
            return $"x {minX:0.00}..{maxX:0.00} y {minY:0.00}..{maxY:0.00} z {minZ:0.00}..{maxZ:0.00} radial {rad:0.00} front(y<0.7) {lowFront:0.00}";
        }
    }
}
