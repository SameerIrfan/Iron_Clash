using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Net;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    public class FlairTests
    {
        [Test]
        public void Free_flair_is_there_from_the_start_and_the_rest_is_earned()
        {
            var fresh = new Flair.Progress { Level = 1 };
            Assert.That(Flair.Unlocked(Flair.Glow("amber"), fresh));
            Assert.That(Flair.Unlocked(Flair.Trail("dust"), fresh));
            Assert.That(Flair.Unlocked(Flair.Glow("violet"), fresh), Is.False);
            Assert.That(Flair.AllUnlocked(fresh), Is.EquivalentTo(new[] { "glow.amber", "trail.dust", "flag.chequered", "horn.klaxon" }));
            Assert.That(new Customisation().HornId, Is.EqualTo(Flair.DefaultHorn), "every robot starts with the free klaxon");
            Assert.That(Flair.Unlocked(Flair.Horn(Flair.DefaultHorn), fresh));
            Assert.That(Flair.Unlocked(Flair.Horn("titan"), new Flair.Progress { Trophies = 3 }), Is.False);
            Assert.That(Flair.Unlocked(Flair.Horn("titan"), new Flair.Progress { Trophies = 4 }));
            Assert.That(Flair.Unlocked(Flair.Flag("skull"), new Flair.Progress { Level = 4 }));
            Assert.That(Flair.Unlocked(Flair.Flag("wings"), new Flair.Progress { Trophies = 1 }), Is.False);
            Assert.That(Flair.Unlocked(Flair.Glow("violet"), new Flair.Progress { Wins = 10 }));
            Assert.That(Flair.Unlocked(Flair.Glow("violet"), new Flair.Progress { Wins = 9 }), Is.False);
            Assert.That(Flair.Unlocked(Flair.Glow("gold"), new Flair.Progress { Trophies = 1 }));
            Assert.That(Flair.Unlocked(Flair.Trail("flames"), new Flair.Progress { Trophies = 2 }), Is.False);
            Assert.That(Flair.Unlocked(null, fresh), Is.False);
            Assert.That(Flair.Toward(Flair.Glow("violet"), new Flair.Progress { Wins = 5 }), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(Flair.Toward(Flair.Glow("violet"), new Flair.Progress { Wins = 50 }), Is.EqualTo(1f));
        }

        [Test]
        public void Everything_can_be_earned_and_nothing_is_for_sale()
        {
            var all = new Flair.Progress { Level = 99, Wins = 999, Achievements = 99, BestMastery = 10, CircuitStars = 72, CrowdWins = 99, Trophies = 8,
                EventFlags = IronClash.Core.Matchmaking.Weekend.Events.Select(e => e.FlagId).ToList() };
            Assert.That(Flair.AllUnlocked(all).Count, Is.EqualTo(Flair.Glows.Length - 1 + Flair.Trails.Length - 1 + Flair.Flags.Length - 1 + Flair.Horns.Length - 1));
            Assert.That(Flair.Next(all), Is.Null);
            var ids = new HashSet<string>();
            foreach (var g in Flair.Glows)
            {
                Assert.That(ids.Add("glow." + g.Id), g.Id);
                if (g.Id == Flair.None) continue;
                // the corners' own red and blue stay theirs
                uint r = g.Rgba >> 24, b = (g.Rgba >> 8) & 0xFF, gr = (g.Rgba >> 16) & 0xFF;
                Assert.That(!(r > 200 && gr < 90 && b < 90), $"{g.Id} reads as red");
                Assert.That(!(b > 200 && r < 90 && gr < 160), $"{g.Id} reads as blue");
            }
            foreach (var t in Flair.Trails) Assert.That(ids.Add("trail." + t.Id), t.Id);
            foreach (var f in Flair.Flags) Assert.That(ids.Add("flag." + f.Id), f.Id);
            foreach (var h in Flair.Horns) Assert.That(ids.Add("horn." + h.Id), h.Id);
            Assert.That(Flair.Flags[0].Id, Is.EqualTo(Flair.None));
            Assert.That(Flair.Horns[0].Id, Is.EqualTo(Flair.None));
            Assert.That(Flair.Glows[0].Id, Is.EqualTo(Flair.None));
            Assert.That(Flair.Trails[0].Id, Is.EqualTo(Flair.None));
        }

        [Test]
        public void News_of_flair_once_each_and_the_nearest_next_one()
        {
            var seen = new List<string>();
            var p = new Flair.Progress { Level = 3 };
            var news = Flair.NewlyUnlocked(p, seen);
            Assert.That(news, Is.EqualTo(new[] { "glow.lime" }), "free flair is never news");
            seen.AddRange(news);
            Assert.That(Flair.NewlyUnlocked(p, seen), Is.Empty);
            p.Wins = 10;
            p.Level = 5;
            Assert.That(Flair.NewlyUnlocked(p, seen), Is.EquivalentTo(new[] { "glow.violet", "trail.sparks", "flag.skull" }));
            // nearest: 9 of 10 wins beats 1 of 5 achievements
            Assert.That(Flair.Next(new Flair.Progress { Wins = 9, Achievements = 1 }), Is.EqualTo("glow.violet"));
        }

        [Test]
        public void Flair_crosses_the_wire_with_the_paint_and_unknown_flair_is_cleaned_or_refused()
        {
            var paint = new Customisation { GlowId = "teal", TrailId = "neon", FlagId = "crown", HornId = "foghorn" };
            var w = new ByteWriter();
            Cosmetics.Write(w, paint);
            var back = Cosmetics.Read(new ByteReader(w.ToArray()));
            Assert.That(back.GlowId, Is.EqualTo("teal"));
            Assert.That(back.TrailId, Is.EqualTo("neon"));
            Assert.That(back.FlagId, Is.EqualTo("crown"));
            Assert.That(back.HornId, Is.EqualTo("foghorn"));
            Assert.That(new Customisation { HornId = "titan" }.Clone().HornId, Is.EqualTo("titan"));
            Assert.That(Cosmetics.Clean(new Customisation { HornId = "kazoo" }).HornId, Is.EqualTo(Flair.None));
            Assert.That(Cosmetics.Key(back), Is.EqualTo(Cosmetics.Key(paint)));
            Assert.That(Cosmetics.Key(paint), Is.Not.EqualTo(Cosmetics.Key(null)), "flair counts as a paint job");

            var odd = Cosmetics.Clean(new Customisation { GlowId = "rainbow", TrailId = null, FlagId = "pirate" });
            Assert.That(odd.FlagId, Is.EqualTo(Flair.None));
            Assert.That(new Customisation { FlagId = "star" }.Clone().FlagId, Is.EqualTo("star"));
            Assert.That(odd.GlowId, Is.EqualTo(Flair.None));
            Assert.That(odd.TrailId, Is.EqualTo(Flair.None));
            Assert.That(new Customisation { GlowId = "gold" }.Clone().GlowId, Is.EqualTo("gold"));

            var bytes = w.ToArray();
            // The paint's last bytes: glow, trail, flag, mastery rank, horn
            bytes[bytes.Length - 5] = (byte)Flair.Glows.Length; // a glow that does not exist
            var r = new ByteReader(bytes);
            Cosmetics.Read(r);
            Assert.That(r.Ok, Is.False);
            bytes = w.ToArray();
            bytes[bytes.Length - 3] = (byte)Flair.Flags.Length; // nor a flag
            r = new ByteReader(bytes);
            Cosmetics.Read(r);
            Assert.That(r.Ok, Is.False);
            bytes = w.ToArray();
            bytes[bytes.Length - 1] = (byte)Flair.Horns.Length; // nor a horn
            r = new ByteReader(bytes);
            Cosmetics.Read(r);
            Assert.That(r.Ok, Is.False);
        }

        [Test]
        public void Trails_take_their_own_tint_or_the_underglow_colour()
        {
            Assert.That(Flair.TrailColour("stardust", "lime"), Is.EqualTo(Flair.Trail("stardust").Rgba));
            Assert.That(Flair.TrailColour("neon", "lime"), Is.EqualTo(Flair.Glow("lime").Rgba));
            Assert.That(Flair.TrailColour("neon", Flair.None), Is.EqualTo(Flair.NeonDefault));
        }

        [Test]
        public void Some_bots_show_off_flair()
        {
            var rnd = new Random(3);
            int glows = 0, trails = 0, flags = 0, earnedHorns = 0;
            for (int i = 0; i < 300; i++)
            {
                var c = Cosmetics.Random(rnd.Next);
                if (c.GlowId != Flair.None) glows++;
                if (c.TrailId != Flair.None) trails++;
                if (c.FlagId != Flair.None) flags++;
                Assert.That(Flair.Horn(c.HornId), Is.Not.Null, "every bot has a horn");
                Assert.That(c.HornId, Is.Not.EqualTo(Flair.None));
                if (c.HornId != Flair.DefaultHorn) earnedHorns++;
                Assert.That(Cosmetics.Key(Cosmetics.Clean(c)), Is.EqualTo(Cosmetics.Key(c)));
            }
            Assert.That(glows, Is.Zero, "never an underglow: round a rival it reads as a power-up");
            Assert.That(trails, Is.InRange(60, 140), "about one in three");
            Assert.That(flags, Is.InRange(60, 140));
            Assert.That(earnedHorns, Is.InRange(110, 190), "about half with a horn that has to be earned");
        }

        [Test]
        public void Each_rival_sounds_an_earned_horn_and_they_are_not_all_the_same()
        {
            var horns = IronClash.Core.Matchmaking.Rivals.All.Select(r => r.Paint.HornId).ToList();
            foreach (var h in horns)
            {
                Assert.That(Flair.Horn(h), Is.Not.Null, h);
                Assert.That(Flair.Horn(h).Need, Is.Not.EqualTo(Flair.Need.Free), "a seasoned driver's horn is an earned one");
            }
            Assert.That(horns.Distinct().Count(), Is.GreaterThanOrEqualTo(4));
        }
    }
}
