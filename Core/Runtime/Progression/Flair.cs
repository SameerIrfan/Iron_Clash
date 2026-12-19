using System;
using System.Collections.Generic;

namespace IronClash.Core.Progression
{
    /// <summary>
    /// Flair (Appendix A, 7c): an underglow under the robot, a trail behind it as it drives and a flag on a mast, seen in every fight by
    /// everyone, and a horn (README 7m) heard when the robot wins and at each knockout it scores in a brawl. Cosmetic only, never sold: each is earned by playing, and the garage shows how close the next one is.
    /// The order of each list is the wire order: add at the end.
    /// </summary>
    public static class Flair
    {
        /// <summary>What earns a piece of flair.</summary>
        public enum Need
        {
            /// <summary>Everyone has it.</summary>
            Free,
            /// <summary>Player level.</summary>
            Level,
            /// <summary>Wins in all.</summary>
            Wins,
            /// <summary>Achievements unlocked.</summary>
            Achievements,
            /// <summary>Mastery rank on any one robot.</summary>
            Mastery,
            /// <summary>Stars on the Circuit.</summary>
            CircuitStars,
            /// <summary>First places in the crowd modes (Scrap Rumble, King of the Hill, Push Out, Meltdown).</summary>
            CrowdWins,
            /// <summary>Titans beaten in Boss Brawl (trophies).</summary>
            Trophies,
            /// <summary>The last goal of a weekend event (README 7k): this flag's own event.</summary>
            Event,
        }

        public sealed class Item
        {
            public readonly string Id;
            /// <summary>The glow's colour, or a trail's own tint (0 when the trail takes the robot's underglow colour or its own look).</summary>
            public readonly uint Rgba;
            public readonly Need Need;
            public readonly int Amount;
            public Item(string id, uint rgba, Need need, int amount) { Id = id; Rgba = rgba; Need = need; Amount = amount; }
        }

        public const string None = "none";

        /// <summary>Underglows. Corner red and blue are left out: they tell the robots apart.</summary>
        public static readonly Item[] Glows =
        {
            new Item(None, 0, Need.Free, 0),
            new Item("amber", 0xFFA526FF, Need.Free, 0),
            new Item("lime", 0x8CFF3AFF, Need.Level, 3),
            new Item("violet", 0xA066FFFF, Need.Wins, 10),
            new Item("magenta", 0xFF40D0FF, Need.Achievements, 5),
            new Item("ember", 0xFF7A1AFF, Need.CrowdWins, 3),
            new Item("white", 0xEAF2FFFF, Need.Mastery, 3),
            new Item("teal", 0x22E6C0FF, Need.CircuitStars, 12),
            new Item("gold", 0xFFD54AFF, Need.Trophies, 1),
        };

        /// <summary>Trails, left behind while the robot drives fast.</summary>
        public static readonly Item[] Trails =
        {
            new Item(None, 0, Need.Free, 0),
            new Item("dust", 0, Need.Free, 0),
            new Item("sparks", 0, Need.Level, 5),
            new Item("steam", 0, Need.Wins, 25),
            new Item("neon", 0, Need.Mastery, 5),
            new Item("embers", 0, Need.CrowdWins, 8),
            new Item("stardust", 0xFFE9A8FF, Need.Achievements, 10),
            new Item("flames", 0, Need.Trophies, 3),
        };

        /// <summary>Flags on a short mast at the back of the robot (the cloth's colour; the picture is Resources/Flair/Flag_id).</summary>
        public static readonly Item[] Flags =
        {
            new Item(None, 0, Need.Free, 0),
            new Item("chequered", 0xEBEBEBFF, Need.Free, 0),
            new Item("skull", 0x1A1A1EFF, Need.Level, 4),
            new Item("bolt", 0x5B2D8EFF, Need.Wins, 15),
            new Item("flame", 0x2B2F36FF, Need.CrowdWins, 5),
            new Item("gear", 0x4E5A28FF, Need.Achievements, 8),
            new Item("crown", 0x6E1420FF, Need.Mastery, 4),
            new Item("star", 0x14706AFF, Need.CircuitStars, 24),
            new Item("wings", 0x2B2F36FF, Need.Trophies, 2),
            // Weekend events' flags (Matchmaking.Weekend): each won once at its event's last goal, and kept
            new Item("target", 0x96201AFF, Need.Event, 1),
            new Item("teeth", 0xE06A1BFF, Need.Event, 1),
            new Item("saw", 0x787C84FF, Need.Event, 1),
        };

        /// <summary>
        /// Horns (README 7m): sounded when the robot wins and at each knockout it scores in a brawl (Resources/Audio/horn_id,
        /// ArtSource/audio/make_horns.py). The klaxon is everyone's from the start, and fitted to every robot until changed.
        /// </summary>
        public static readonly Item[] Horns =
        {
            new Item(None, 0, Need.Free, 0),
            new Item("klaxon", 0, Need.Free, 0),
            new Item("beep", 0, Need.Level, 6),
            new Item("steam", 0, Need.Wins, 40),
            new Item("twotone", 0, Need.CrowdWins, 12),
            new Item("foghorn", 0, Need.Achievements, 14),
            new Item("fanfare", 0, Need.CircuitStars, 36),
            new Item("titan", 0, Need.Trophies, 4),
        };

        /// <summary>The horn every robot has until the player picks another.</summary>
        public const string DefaultHorn = "klaxon";

        /// <summary>A neon trail with no underglow fitted is this colour.</summary>
        public const uint NeonDefault = 0xFFD54AFF;

        /// <summary>The numbers that earn flair, read off the player's save.</summary>
        public struct Progress
        {
            public int Level, Wins, Achievements, BestMastery, CircuitStars, CrowdWins, Trophies;
            /// <summary>Weekend event flags won (their ids).</summary>
            public ICollection<string> EventFlags;

            public int Of(Need need) => need switch
            {
                Need.Level => Level,
                Need.Wins => Wins,
                Need.Achievements => Achievements,
                Need.Mastery => BestMastery,
                Need.CircuitStars => CircuitStars,
                Need.CrowdWins => CrowdWins,
                Need.Trophies => Trophies,
                _ => 0,
            };
        }

        public static Item Glow(string id) => Array.Find(Glows, g => g.Id == id);
        public static Item Trail(string id) => Array.Find(Trails, t => t.Id == id);
        public static Item Flag(string id) => Array.Find(Flags, f => f.Id == id);
        public static Item Horn(string id) => Array.Find(Horns, h => h.Id == id);

        public static bool Unlocked(Item item, Progress p) => item != null && (item.Need == Need.Free
            || (item.Need == Need.Event ? p.EventFlags != null && p.EventFlags.Contains(item.Id) : p.Of(item.Need) >= item.Amount));

        /// <summary>How far toward <paramref name="item"/> the player is (0..1). An event's flag is won or not.</summary>
        public static float Toward(Item item, Progress p) =>
            item == null || item.Need == Need.Free || item.Amount <= 0 ? 1f
            : item.Need == Need.Event ? (Unlocked(item, p) ? 1f : 0f)
            : Math.Min(1f, Math.Max(0, p.Of(item.Need)) / (float)item.Amount);

        /// <summary>Every piece of flair unlocked, keyed "glow.id", "trail.id", "flag.id" or "horn.id" (the free ones included).</summary>
        public static List<string> AllUnlocked(Progress p)
        {
            var list = new List<string>();
            foreach (var g in Glows) if (g.Id != None && Unlocked(g, p)) list.Add("glow." + g.Id);
            foreach (var t in Trails) if (t.Id != None && Unlocked(t, p)) list.Add("trail." + t.Id);
            foreach (var f in Flags) if (f.Id != None && Unlocked(f, p)) list.Add("flag." + f.Id);
            foreach (var h in Horns) if (h.Id != None && Unlocked(h, p)) list.Add("horn." + h.Id);
            return list;
        }

        /// <summary>Flair unlocked now that is not in <paramref name="seen"/>: what to announce. Free flair is never news.</summary>
        public static List<string> NewlyUnlocked(Progress p, ICollection<string> seen)
        {
            var list = new List<string>();
            foreach (var g in Glows) if (g.Need != Need.Free && Unlocked(g, p) && !seen.Contains("glow." + g.Id)) list.Add("glow." + g.Id);
            foreach (var t in Trails) if (t.Need != Need.Free && Unlocked(t, p) && !seen.Contains("trail." + t.Id)) list.Add("trail." + t.Id);
            foreach (var f in Flags) if (f.Need != Need.Free && Unlocked(f, p) && !seen.Contains("flag." + f.Id)) list.Add("flag." + f.Id);
            foreach (var h in Horns) if (h.Need != Need.Free && Unlocked(h, p) && !seen.Contains("horn." + h.Id)) list.Add("horn." + h.Id);
            return list;
        }

        /// <summary>The next locked piece of flair nearest to being earned (for the garage's "next" line), or null.</summary>
        public static string Next(Progress p)
        {
            string best = null;
            float most = -1f;
            foreach (var g in Glows) if (!Unlocked(g, p) && Toward(g, p) > most) { most = Toward(g, p); best = "glow." + g.Id; }
            foreach (var t in Trails) if (!Unlocked(t, p) && Toward(t, p) > most) { most = Toward(t, p); best = "trail." + t.Id; }
            foreach (var f in Flags) if (f.Need != Need.Event && !Unlocked(f, p) && Toward(f, p) > most) { most = Toward(f, p); best = "flag." + f.Id; }
            foreach (var h in Horns) if (!Unlocked(h, p) && Toward(h, p) > most) { most = Toward(h, p); best = "horn." + h.Id; }
            return best;
        }

        /// <summary>The colour a robot's trail is drawn in: its own tint, else the underglow's, else gold.</summary>
        public static uint TrailColour(string trailId, string glowId)
        {
            var t = Trail(trailId);
            if (t != null && t.Rgba != 0) return t.Rgba;
            var g = Glow(glowId);
            return g != null && g.Rgba != 0 ? g.Rgba : NeonDefault;
        }

        internal static int GlowIndex(string id) => Math.Max(0, Array.FindIndex(Glows, g => g.Id == id));
        internal static int TrailIndex(string id) => Math.Max(0, Array.FindIndex(Trails, t => t.Id == id));
        internal static int FlagIndex(string id) => Math.Max(0, Array.FindIndex(Flags, f => f.Id == id));
        internal static int HornIndex(string id) => Math.Max(0, Array.FindIndex(Horns, h => h.Id == id));
    }
}
