using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Progression;

namespace IronClash.Core.Matchmaking
{
    /// <summary>A named bot driver: who the player meets in a Quick Match until real players can be found.</summary>
    public sealed class RivalDef
    {
        public string Id, Name;
        public BotStyle Style;
        /// <summary>The robots (def ids) this rival drives. Every robot has three rivals who drive it.</summary>
        public string[] Robots;
        /// <summary>The rival's own paint job, the same every time.</summary>
        public Customisation Paint;
    }

    /// <summary>How the player has done against one rival (kept in the profile).</summary>
    [Serializable]
    public sealed class RivalRecord
    {
        public string Id;
        public int Wins, Losses, Draws;
        /// <summary>The bounty for the first win over this rival has been paid.</summary>
        public bool BountyPaid;
        public int Met => Wins + Losses + Draws;
    }

    /// <summary>
    /// Named rivals (Ideas.md, "best value first"): twelve bot drivers with a name, a paint job and a way of fighting, instead
    /// of a plain "Bot opponent". Each drives two robots. Beating one for the first time pays a bounty, and a rival who just
    /// beat the player may come back for a rematch.
    /// </summary>
    public static class Rivals
    {
        /// <summary>Coins for the first win over each rival (12 rivals: 720 coins in all, once). Tuning: rival.bounty.</summary>
        public static long Bounty { get; internal set; } = 60;
        /// <summary>After a Quick Match lost to a rival, how likely the next one is a rematch against them. Tuning: rival.rematch_chance.</summary>
        public static float RematchChance { get; internal set; } = 0.35f;
        /// <summary>Rivals not picked again while they are among the last few met.</summary>
        public const int RecentKept = 4;

        static Customisation Paint(string trim, string accent, string finish, string pattern, string number, params string[] stickers)
        {
            var c = new Customisation
            {
                SecondaryColor = Colour(trim),
                AccentColor = Colour(accent),
                FinishId = finish,
                PatternId = pattern,
                NumberPlate = number,
            };
            for (int i = 0; i < Cosmetics.StickerSlots; i++) c.DecalIds[i] = i < stickers.Length ? stickers[i] : "";
            return c;
        }

        static uint Colour(string id)
        {
            foreach (var c in Cosmetics.Colours) if (c.Id == id) return c.Rgba;
            throw new ArgumentException("No colour " + id);
        }

        static RivalDef R(string id, string name, BotStyle style, string a, string b, Customisation paint)
        {
            // Each fighting style celebrates its own way: rushers rear up, flankers spin, counter-punchers salute with the
            // weapon, all-rounders hop
            paint.PoseId = style switch { BotStyle.Rusher => "rearup", BotStyle.Flanker => "spin", BotStyle.Turtle => "salute", _ => "hop" };
            // Seasoned drivers: each has mastered their robots to a rank of their own, Pilot to Master
            int h = 0;
            foreach (char ch in id) h = h * 31 + ch;
            paint.MasteryRank = 4 + (h & 0x7fffffff) % 7;
            if (paint.MasteryRank >= Mastery.MaxRank) paint.FinishId = "chrome";
            // and each has earned a horn of their own (README 7m), heard at their knockouts and wins
            paint.HornId = Flair.Horns[2 + ((h & 0x7fffffff) >> 3) % (Flair.Horns.Length - 2)].Id;
            return new RivalDef { Id = id, Name = name, Style = style, Robots = new[] { a, b }, Paint = paint };
        }

        public static readonly IReadOnlyList<RivalDef> All = new[]
        {
            R("ironjaw", "Ironjaw", BotStyle.Rusher, "jugg_anvil", "jugg_bulwark", Paint("gold", "black", "metallic", "flames", "1", "skull", "teeth", "crown")),
            R("sparky", "Sparky Mae", BotStyle.Flanker, "brawler_bolt", "striker_dart", Paint("teal", "black", "satin", "lightning", "7", "bolt", "star")),
            R("torque", "Torque", BotStyle.Balanced, "vanguard_ironcrusher", "brawler_riveter", Paint("steel", "gunmetal", "metallic", "racing", "42", "gear", "wrench")),
            R("gus", "Grinder Gus", BotStyle.Rusher, "ripper_roborage", "trickster_yarddog", Paint("orange", "black", "matte", "hazard", "13", "saw", "teeth")),
            R("vex", "Nova Vex", BotStyle.Flanker, "ripper_roborage", "striker_dart", Paint("purple", "black", "metallic", "hexes", "9", "eye", "star")),
            R("brick", "Brickwall", BotStyle.Turtle, "jugg_bulwark", "jugg_anvil", Paint("sand", "olive", "matte", "camo", "", "anchor")),
            R("hal", "Hatchet Hal", BotStyle.Rusher, "brawler_bolt", "vanguard_ironcrusher", Paint("maroon", "black", "satin", "tiger", "66", "bomb", "ace")),
            R("volta", "Volta", BotStyle.Turtle, "brawler_riveter", "brawler_bolt", Paint("yellow", "black", "metallic", "chevrons", "220", "radiation", "bolt")),
            R("rosa", "Rivet Rosa", BotStyle.Balanced, "brawler_riveter", "trickster_yarddog", Paint("pink", "black", "satin", "checker", "21", "wrench", "wings")),
            R("dozer", "Dozer", BotStyle.Turtle, "vanguard_ironcrusher", "jugg_anvil", Paint("lime", "forest", "matte", "splatter", "88", "paw")),
            R("coil", "Coil", BotStyle.Flanker, "trickster_yarddog", "ripper_roborage", Paint("white", "black", "metallic", "racing", "3", "spider", "eye")),
            R("smokestack", "Smokestack", BotStyle.Balanced, "jugg_bulwark", "striker_dart", Paint("gunmetal", "black", "matte", "flames", "99", "flame", "skull")),
        };

        public static RivalDef Get(string id) => All.FirstOrDefault(r => r.Id == id);

        /// <summary>
        /// The rival driving <paramref name="robotId"/>: one of the three who drive it, leaving out those met in the last few
        /// matches when it can. next(n) gives 0..n-1.
        /// </summary>
        public static RivalDef For(string robotId, IReadOnlyCollection<string> recent, Func<int, int> next)
        {
            var drivers = All.Where(r => Array.IndexOf(r.Robots, robotId) >= 0).ToList();
            if (drivers.Count == 0) drivers = All.ToList();
            var fresh = recent == null ? drivers : drivers.Where(r => !recent.Contains(r.Id)).ToList();
            var pool = fresh.Count > 0 ? fresh : drivers;
            return pool[next(pool.Count)];
        }

        /// <summary>The player's record against a rival, made when they first meet.</summary>
        public static RivalRecord RecordOf(List<RivalRecord> records, string id)
        {
            var r = records.FirstOrDefault(x => x.Id == id);
            if (r == null) records.Add(r = new RivalRecord { Id = id });
            return r;
        }

        /// <summary>Counts a finished match against a rival and returns the bounty it pays (only the first win pays).</summary>
        public static long Count(List<RivalRecord> records, string id, bool won, bool draw)
        {
            if (Get(id) == null) return 0;
            var r = RecordOf(records, id);
            if (draw) r.Draws++;
            else if (won) r.Wins++;
            else r.Losses++;
            if (!won || draw || r.BountyPaid) return 0;
            r.BountyPaid = true;
            return Bounty;
        }

        /// <summary>Adds a rival to the most recent ones met, keeping <see cref="RecentKept"/>.</summary>
        public static void Met(List<string> recent, string id)
        {
            recent.Remove(id);
            recent.Insert(0, id);
            while (recent.Count > RecentKept) recent.RemoveAt(recent.Count - 1);
        }
    }
}
