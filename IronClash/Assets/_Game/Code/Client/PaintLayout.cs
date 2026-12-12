using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Where the race number and the three stickers sit on each robot, seen from above (rows from
    /// ArtSource/blender/paint_layout.py), and how a paint job reaches the robot shader.
    /// </summary>
    public static class PaintLayout
    {
        // x, z (metres, forward is +Z), half width, half height, 1 = reads along the robot. Number first, then the stickers
        static readonly Dictionary<string, (float x, float z, float w, float h, int turn)[]> Spots = new()
        {
            ["Anvil"] = new[] { (-0.34f, -0.60f, 0.12f, 0.20f, 1), (0.74f, 0.58f, 0.15f, 0.15f, 0), (-0.74f, 0.58f, 0.15f, 0.15f, 0), (0.72f, -0.68f, 0.17f, 0.17f, 0) },
            ["Bolt"] = new[] { (0.12f, -0.44f, 0.24f, 0.14f, 0), (0.68f, 0.58f, 0.15f, 0.15f, 0), (-0.68f, 0.58f, 0.15f, 0.15f, 0), (0.30f, -0.18f, 0.15f, 0.15f, 0) },
            ["Bulwark"] = new[] { (0.00f, -0.72f, 0.34f, 0.20f, 0), (0.50f, -0.72f, 0.15f, 0.15f, 0), (-0.50f, -0.72f, 0.15f, 0.15f, 0), (0.50f, 0.44f, 0.11f, 0.11f, 0) },
            ["Dart"] = new[] { (0.00f, 0.46f, 0.17f, 0.10f, 0), (0.10f, -0.46f, 0.07f, 0.07f, 0), (-0.10f, -0.46f, 0.07f, 0.07f, 0), (0.00f, 0.64f, 0.09f, 0.09f, 0) },
            ["IronCrusher"] = new[] { (0.00f, 0.26f, 0.27f, 0.16f, 0), (0.36f, -0.34f, 0.17f, 0.17f, 0), (-0.36f, -0.34f, 0.17f, 0.17f, 0), (-0.20f, -0.68f, 0.17f, 0.17f, 0) },
            ["Riveter"] = new[] { (0.00f, -0.32f, 0.34f, 0.20f, 0), (0.68f, -0.20f, 0.13f, 0.13f, 0), (-0.68f, -0.20f, 0.13f, 0.13f, 0), (0.70f, 0.58f, 0.15f, 0.15f, 0) },
            ["RoboRage"] = new[] { (-0.38f, -0.70f, 0.12f, 0.20f, 1), (0.38f, 0.42f, 0.11f, 0.11f, 0), (-0.38f, 0.42f, 0.11f, 0.11f, 0), (-0.38f, 0.62f, 0.11f, 0.11f, 0) },
            ["YardDog"] = new[] { (0.00f, 0.32f, 0.34f, 0.20f, 0), (0.30f, -0.54f, 0.19f, 0.19f, 0), (-0.30f, -0.54f, 0.19f, 0.19f, 0), (-0.66f, 0.52f, 0.15f, 0.15f, 0) },
        };

        public const int SheetColumns = 8, SheetRows = 4;
        const int Cells = 6; // three digits and three stickers (the shader's _Sticker0.._Sticker5)

        public static Texture2D Pattern(string id) => id == "none" ? null : Resources.Load<Texture2D>("Paint/P_" + id);
        public static Texture2D Sheet => Resources.Load<Texture2D>("Paint/S_Stickers");
        public static int Cell(string sticker) => 10 + System.Array.IndexOf(Cosmetics.Stickers, sticker);

        /// <summary>The part of the sheet a cell takes, for showing it in a menu.</summary>
        public static Rect Uv(int cell) => new Rect((cell % SheetColumns) / (float)SheetColumns, 1f - (cell / SheetColumns + 1) / (float)SheetRows, 1f / SheetColumns, 1f / SheetRows);

        /// <summary>Puts pattern, number and stickers on a body material. toBody: from the mesh's space to the robot's.</summary>
        public static void Apply(Material m, RobotDef def, Customisation paint, Matrix4x4 toBody)
        {
            if (!m.HasProperty("_PatternMap")) return; // greybox
            var pattern = Pattern(paint.PatternId);
            var cells = new Vector4[Cells]; // x, z, half size (0 = none), cell + 64 when turned
            int n = 0;
            if (Spots.TryGetValue(def.Name.Replace(" ", ""), out var spots))
            {
                string number = paint.NumberPlate;
                for (int i = 0; i < number.Length; i++)
                {
                    var s = spots[0];
                    float h = s.turn == 1 ? s.w : s.h, along = (i - (number.Length - 1) * 0.5f) * h * 1.12f;
                    cells[n++] = new Vector4(s.x + (s.turn == 1 ? 0f : along), s.z + (s.turn == 1 ? along : 0f), h, number[i] - '0' + 64 * s.turn);
                }
                for (int i = 0; i < Cosmetics.StickerSlots; i++)
                    if (paint.DecalIds[i] != "") cells[n++] = new Vector4(spots[i + 1].x, spots[i + 1].z, spots[i + 1].h, Cell(paint.DecalIds[i]));
            }
            if (pattern == null && n == 0) return;
            m.EnableKeyword("_PAINTJOB");
            if (pattern != null) m.SetTexture("_PatternMap", pattern);
            var c = Greybox.Hex(paint.AccentColor);
            c.a = pattern != null ? 1f : 0f;
            m.SetColor("_PatternColor", c);
            m.SetTexture("_StickerMap", Sheet);
            for (int i = 0; i < Cells; i++) m.SetVector("_Sticker" + i, cells[i]);
            m.SetVector("_ToBodyX", toBody.GetRow(0));
            m.SetVector("_ToBodyY", toBody.GetRow(1));
            m.SetVector("_ToBodyZ", toBody.GetRow(2));
        }
    }
}
