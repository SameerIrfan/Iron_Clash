using System.Collections.Generic;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client.UI
{
    /// <summary>The words for flair (Appendix A, 7c): names, what earns each piece and how far along the player is.</summary>
    public static class FlairUi
    {
        /// <summary>"Violet underglow" for "glow.violet", or just "Violet" when <paramref name="bare"/>.</summary>
        public static string Name(string key, bool bare = false)
        {
            string name = L.T("flair." + key);
            if (bare || key.EndsWith("." + Flair.None) || key.StartsWith("horn.")) return name; // a horn's name says what it is
            return L.T(key.StartsWith("glow.") ? "flair.glow_name" : key.StartsWith("flag.") ? "flair.flag_name" : "flair.trail_name", name);
        }

        static Flair.Item Item(string key) => key.StartsWith("glow.") ? Flair.Glow(key.Substring(5))
            : key.StartsWith("flag.") ? Flair.Flag(key.Substring(5)) : key.StartsWith("horn.") ? Flair.Horn(key.Substring(5)) : Flair.Trail(key.Substring(6));

        /// <summary>The news that a piece of flair has been earned, and where to fit it.</summary>
        public static string Unlocked(string key) => L.T(key.StartsWith("flag.") ? "flair.flag_unlocked_toast" : key.StartsWith("horn.") ? "flair.horn_unlocked_toast" : "flair.unlocked_toast", Name(key));

        static readonly Dictionary<string, float[]> _waves = new Dictionary<string, float[]>();

        /// <summary>
        /// How loud a horn is over its length, in <paramref name="bars"/> steps from 0 to 1, read from its sound (cached), so
        /// each horn's picture is its own: the klaxon's swell, the beep's two blips, the foghorn's long slab.
        /// </summary>
        public static float[] HornWave(string id, int bars)
        {
            string key = id + "/" + bars;
            if (_waves.TryGetValue(key, out var w)) return w;
            w = new float[bars];
            var clip = Resources.Load<AudioClip>("Audio/horn_" + id);
            if (clip != null && clip.LoadAudioData() && clip.samples > bars)
            {
                var data = new float[clip.samples * clip.channels];
                if (clip.GetData(data, 0))
                {
                    // Loudness in fine steps; the bars cover only the horn itself, not the hall's tail after it
                    const int fine = 128;
                    var level = new float[fine];
                    int step = data.Length / fine;
                    float top = 0f;
                    for (int k = 0; k < fine; k++)
                    {
                        double sum = 0;
                        for (int i = k * step; i < (k + 1) * step; i++) sum += data[i] * data[i];
                        level[k] = Mathf.Sqrt((float)(sum / step));
                        top = Mathf.Max(top, level[k]);
                    }
                    int end = fine;
                    while (end > bars && level[end - 1] < top * 0.12f) end--;
                    for (int b = 0; b < bars; b++)
                    {
                        int from = b * end / bars, to = Mathf.Max(from + 1, (b + 1) * end / bars);
                        float peak = 0f;
                        for (int k = from; k < to; k++) peak = Mathf.Max(peak, level[k]);
                        w[b] = top > 0f ? peak / top : 0f;
                    }
                }
            }
            return _waves[key] = w;
        }

        /// <summary>A horn's picture: its loudness as a row of bars, centred on <paramref name="at"/> in the parent.</summary>
        public static void HornPicture(RectTransform parent, string id, Vector2 at, Vector2 size, Color colour)
        {
            const int bars = 18;
            var wave = HornWave(id, bars);
            float step = size.x / bars;
            for (int b = 0; b < bars; b++)
            {
                float h = Mathf.Max(3f, wave[b] * size.y);
                var bar = UiKit.Img("Bar" + b, parent, null, new Vector2(0.5f, 0.5f), at + new Vector2(-size.x / 2f + (b + 0.5f) * step, 0f), new Vector2(step * 0.62f, h));
                bar.color = colour;
                bar.raycastTarget = false;
            }
        }

        /// <summary>What earns it, in full: "Violet underglow: win 10 fights."</summary>
        public static string How(string key)
        {
            var item = Item(key);
            return item == null ? "" : L.T("flair.how_toast", Name(key), Earn(item));
        }

        /// <summary>What earns a piece of flair: "win 10 fights." Empty for what everyone has from the start.</summary>
        public static string Earn(Flair.Item item) =>
            item == null || item.Need == Flair.Need.Free ? ""
            : L.T("flair.how." + item.Need, item.Need == Flair.Need.Event ? EventName(item) : (object)item.Amount);

        /// <summary>The weekend event whose last goal wins an event flag, by name.</summary>
        static string EventName(Flair.Item item)
        {
            var e = System.Array.Find(IronClash.Core.Matchmaking.Weekend.Events, w => w.FlagId == item.Id);
            return e == null ? "" : L.T("weekend.name." + e.Id);
        }

        /// <summary>Short, for a locked cell: what earns it and how far along the player is ("4/10 wins").</summary>
        public static string Need(Flair.Item item, Flair.Progress p)
            => item.Need == Flair.Need.Event ? L.T("flair.need.Event", EventName(item))
            : L.T("flair.need." + item.Need, item.Amount, System.Math.Min(p.Of(item.Need), item.Amount));
    }
}
