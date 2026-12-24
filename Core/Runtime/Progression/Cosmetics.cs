using System;
using System.Collections.Generic;
using IronClash.Core.Net;

namespace IronClash.Core.Progression
{
    /// <summary>
    /// The paint shop's catalogue (GDD 12): cosmetic only, free, seen by both players. Everything is picked from these lists,
    /// and a race number is digits only, so nothing a player makes needs moderating. The order is the wire order: add at the end.
    /// </summary>
    public static class Cosmetics
    {
        /// <summary>Colours for trim and patterns. Corner red and blue are left out: they tell the robots apart.</summary>
        public static readonly (string Id, uint Rgba)[] Colours =
        {
            ("gunmetal", 0x2B2F36FF), ("black", 0x121315FF), ("steel", 0x8A8F96FF), ("white", 0xE6E6E6FF),
            ("gold", 0xC9A227FF), ("orange", 0xE06A1BFF), ("lime", 0x7CC242FF), ("purple", 0x6B3FA0FF),
            ("bronze", 0x8C5A2BFF), ("sand", 0xC8B48AFF), ("olive", 0x5A6430FF), ("forest", 0x1F4D2CFF),
            ("teal", 0x1A8C85FF), ("pink", 0xD94F9BFF), ("maroon", 0x4A0F16FF), ("yellow", 0xF2D21BFF),
        };
        /// <summary>Body finishes. The last two are mastery finishes, worn only by a robot mastered that far
        /// (<see cref="FinishRank"/>): candy at Veteran (rank 5), chrome at Master (rank 10).</summary>
        public static readonly string[] Finishes = { "satin", "matte", "metallic", "candy", "chrome" };
        /// <summary>The finishes every robot can wear.</summary>
        public const int OpenFinishes = 3;

        /// <summary>The mastery rank a finish needs on the robot wearing it (0: none).</summary>
        public static int FinishRank(string finish) => finish == "candy" ? 5 : finish == "chrome" ? Mastery.MaxRank : 0;

        /// <summary>The paint as it goes into a fight: a copy with the robot's mastery rank on it (for the badge), and a mastery
        /// finish the robot has not earned shown as satin (README Appendix A, 7b).</summary>
        public static Customisation ForFight(Customisation paint, int rank)
        {
            var c = Clean(paint);
            c.MasteryRank = Math.Max(0, Math.Min(Mastery.MaxRank, rank));
            if (FinishRank(c.FinishId) > c.MasteryRank) c.FinishId = Finishes[0];
            return c;
        }
        public static readonly string[] Patterns = { "none", "racing", "chevrons", "hazard", "flames", "camo", "tiger", "checker", "lightning", "splatter", "hexes" };
        /// <summary>In the order of the sticker sheet (ArtSource/tools/make_paint_art.py).</summary>
        public static readonly string[] Stickers =
        {
            "skull", "bolt", "star", "flame", "gear", "crown", "wrench", "target", "teeth", "spider",
            "bomb", "radiation", "paw", "anchor", "eye", "ace", "eight", "wings", "saw", "snow",
        };
        /// <summary>Victory poses: what the winner does before the results (the base weapon's flourish, a spin on the spot,
        /// two hops, rearing up and slamming down).</summary>
        public static readonly string[] Poses = { "salute", "spin", "hop", "rearup" };
        public const int StickerSlots = 3;
        public const int NumberDigits = 3;

        /// <summary>Pale colours stay off patterns: a robot's top is most of what players see, and it must read red or blue.</summary>
        public static bool ForPattern(uint rgba) => 0.3f * (rgba >> 24) + 0.59f * ((rgba >> 16) & 0xFF) + 0.11f * ((rgba >> 8) & 0xFF) < 165f;

        static int ColourIndex(uint rgba, int fallback)
        {
            int i = Array.FindIndex(Colours, c => c.Rgba == rgba);
            return i < 0 ? fallback : i;
        }

        static string Number(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > NumberDigits) return "";
            foreach (char c in s) if (c < '0' || c > '9') return "";
            return s;
        }

        /// <summary>A copy with only known ids, whatever an old save or another version held.</summary>
        public static Customisation Clean(Customisation c)
        {
            c ??= new Customisation();
            var r = new Customisation
            {
                PrimaryColor = c.PrimaryColor,
                SecondaryColor = Colours[ColourIndex(c.SecondaryColor, 0)].Rgba,
                AccentColor = ForPattern(Colours[ColourIndex(c.AccentColor, 1)].Rgba) ? Colours[ColourIndex(c.AccentColor, 1)].Rgba : Colours[1].Rgba,
                FinishId = Array.IndexOf(Finishes, c.FinishId) >= 0 ? c.FinishId : Finishes[0],
                PatternId = Array.IndexOf(Patterns, c.PatternId) >= 0 ? c.PatternId : Patterns[0],
                NumberPlate = Number(c.NumberPlate),
                PoseId = Array.IndexOf(Poses, c.PoseId) >= 0 ? c.PoseId : Poses[0],
                GlowId = Flair.Glows[Flair.GlowIndex(c.GlowId)].Id,
                TrailId = Flair.Trails[Flair.TrailIndex(c.TrailId)].Id,
                FlagId = Flair.Flags[Flair.FlagIndex(c.FlagId)].Id,
                HornId = Flair.Horns[Flair.HornIndex(c.HornId)].Id,
                MasteryRank = Math.Max(0, Math.Min(Mastery.MaxRank, c.MasteryRank)),
            };
            for (int i = 0; i < StickerSlots; i++)
                r.DecalIds[i] = c.DecalIds != null && i < c.DecalIds.Length && Array.IndexOf(Stickers, c.DecalIds[i]) >= 0 ? c.DecalIds[i] : "";
            return r;
        }

        /// <summary>A paint job for an AI opponent. next(n) gives 0..n-1.</summary>
        public static Customisation Random(Func<int, int> next)
        {
            var c = new Customisation
            {
                SecondaryColor = Colours[next(Colours.Length)].Rgba,
                AccentColor = Colours[next(2)].Rgba, // dark, so the corner colour stays strong
                FinishId = Finishes[next(OpenFinishes)],
                PatternId = Patterns[next(Patterns.Length)],
                NumberPlate = next(3) == 0 ? "" : (1 + next(99)).ToString(),
                PoseId = Poses[next(Poses.Length)],
            };
            for (int i = 0; i < StickerSlots; i++) c.DecalIds[i] = next(2) == 0 ? "" : Stickers[next(Stickers.Length)];
            // Some bots show off flair too, so players see what can be earned. Never an underglow: round a rival it reads as a
            // power-up. (The dice are still thrown, so every bot keeps the rest of its look.)
            if (next(3) == 0) next(Flair.Glows.Length - 1);
            if (next(3) == 0) c.TrailId = Flair.Trails[1 + next(Flair.Trails.Length - 1)].Id;
            if (next(3) == 0) c.FlagId = Flair.Flags[1 + next(Flair.Flags.Length - 1)].Id;
            // and every bot has a horn, half of them one that has to be earned
            c.HornId = next(2) == 0 ? Flair.DefaultHorn : Flair.Horns[2 + next(Flair.Horns.Length - 2)].Id;
            // Half the bots have put some time into their robot (up to Veteran), and a Veteran may wear candy
            c.MasteryRank = next(2) == 0 ? 0 : 1 + next(6);
            if (c.MasteryRank >= FinishRank("candy") && next(3) == 0) c.FinishId = "candy";
            return c;
        }

        public static void Write(ByteWriter w, Customisation paint)
        {
            var c = Clean(paint);
            w.U8(ColourIndex(c.SecondaryColor, 0));
            w.U8(ColourIndex(c.AccentColor, 1));
            w.U8(FinishRank(c.FinishId) > c.MasteryRank ? 0 : Array.IndexOf(Finishes, c.FinishId));
            w.U8(Array.IndexOf(Patterns, c.PatternId));
            for (int i = 0; i < StickerSlots; i++) w.U8(Array.IndexOf(Stickers, c.DecalIds[i]) + 1);
            w.U8(c.NumberPlate.Length);
            w.U16(c.NumberPlate == "" ? 0 : int.Parse(c.NumberPlate));
            w.U8(Array.IndexOf(Poses, c.PoseId));
            w.U8(Flair.GlowIndex(c.GlowId));
            w.U8(Flair.TrailIndex(c.TrailId));
            w.U8(Flair.FlagIndex(c.FlagId));
            w.U8(c.MasteryRank);
            w.U8(Flair.HornIndex(c.HornId));
        }

        public static Customisation Read(ByteReader r)
        {
            var c = new Customisation
            {
                SecondaryColor = Colours[r.Upto(Colours.Length - 1)].Rgba,
                AccentColor = Colours[r.Upto(Colours.Length - 1)].Rgba,
                FinishId = Finishes[r.Upto(Finishes.Length - 1)],
                PatternId = Patterns[r.Upto(Patterns.Length - 1)],
            };
            if (!ForPattern(c.AccentColor)) r.Fail();
            for (int i = 0; i < StickerSlots; i++)
            {
                int s = r.Upto(Stickers.Length);
                c.DecalIds[i] = s == 0 ? "" : Stickers[s - 1];
            }
            int digits = r.Upto(NumberDigits), n = r.U16();
            string number = digits == 0 && n == 0 ? "" : n.ToString().PadLeft(digits, '0');
            if (number.Length > digits) r.Fail();
            else c.NumberPlate = number;
            c.PoseId = Poses[r.Upto(Poses.Length - 1)];
            c.GlowId = Flair.Glows[r.Upto(Flair.Glows.Length - 1)].Id;
            c.TrailId = Flair.Trails[r.Upto(Flair.Trails.Length - 1)].Id;
            c.FlagId = Flair.Flags[r.Upto(Flair.Flags.Length - 1)].Id;
            c.MasteryRank = r.Upto(Mastery.MaxRank);
            c.HornId = Flair.Horns[r.Upto(Flair.Horns.Length - 1)].Id;
            if (FinishRank(c.FinishId) > c.MasteryRank) r.Fail(); // a mastery finish on a robot not mastered that far
            return c;
        }

        /// <summary>The same paint job? (Null counts as the factory look.)</summary>
        public static string Key(Customisation paint)
        {
            var c = Clean(paint);
            return string.Join(",", new List<string> { c.SecondaryColor.ToString("x"), c.AccentColor.ToString("x"), c.FinishId, c.PatternId, string.Join("/", c.DecalIds), c.NumberPlate, c.GlowId, c.TrailId, c.FlagId, c.HornId });
        }
    }
}
