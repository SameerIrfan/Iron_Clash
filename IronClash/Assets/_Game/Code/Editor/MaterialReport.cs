using System.Text;
using UnityEditor;
using UnityEngine;

namespace IronClash.EditorTools
{
    /// <summary>
    /// Writes every robot, weapon and shield model's materials with what makes them look the way they do (colour, swatch,
    /// metal, shine, glow) to Tools/logs/material_report.txt. Batch mode:
    /// Unity -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.MaterialReport.Run
    /// </summary>
    public static class MaterialReport
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var root in new[] { "Assets/_Game/Art/Robots", "Assets/_Game/Art/Weapons", "Assets/_Game/Art/Shields" })
            {
                if (!AssetDatabase.IsValidFolder(root)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { root }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    sb.AppendLine(path);
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (!(o is Material m)) continue;
                        sb.Append("  ").Append(m.name).Append(" (").Append(m.shader.name).Append(')');
                        if (m.HasProperty("_BaseColor")) sb.Append(" colour ").Append(Hex(m.GetColor("_BaseColor")));
                        if (m.HasProperty("_Swatch")) sb.Append(" swatch ").Append(m.GetFloat("_Swatch"));
                        if (m.HasProperty("_Metallic")) sb.Append($" metal {m.GetFloat("_Metallic"):0.00}");
                        if (m.HasProperty("_Smoothness")) sb.Append($" shine {m.GetFloat("_Smoothness"):0.00}");
                        if (m.HasProperty("_EmissionColor"))
                        {
                            var e = m.GetColor("_EmissionColor");
                            sb.Append($" glow ({e.r:0.00}, {e.g:0.00}, {e.b:0.00})");
                        }
                        if (m.IsKeywordEnabled("_EMISSION")) sb.Append(" [_EMISSION]");
                        sb.AppendLine();
                    }
                }
            }
            System.IO.Directory.CreateDirectory("../Tools/logs");
            System.IO.File.WriteAllText("../Tools/logs/material_report.txt", sb.ToString());
            Debug.Log("[IronClash] Material report written: Tools/logs/material_report.txt");
        }

        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
    }
}
