using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Localisation. Every player-facing string lives in Resources/Localization/&lt;language&gt;.json as a flat
    /// { "key": "text" } table, so adding a language is a translation job, not code. Text may hold {0}-style arguments.
    /// Missing keys fall back to English, then show the key itself in brackets so they are easy to spot.
    /// </summary>
    public static class L
    {
        static Dictionary<string, string> _table, _english;
        static string _language;
        static readonly HashSet<string> Reported = new HashSet<string>();

        public static string Language => _language ?? GameSettings.Language;

        public static void SetLanguage(string language)
        {
            _language = language;
            _table = Load(language);
        }

        public static string T(string key, params object[] args)
        {
            if (_table == null) SetLanguage(GameSettings.Language);
            if (_english == null) _english = _language == "en" ? _table : Load("en");
            if (!_table.TryGetValue(key, out var text) && !_english.TryGetValue(key, out text))
            {
                if (Reported.Add(key)) Debug.LogWarning($"[L] Missing string '{key}'");
                return "[" + key + "]";
            }
            return args != null && args.Length > 0 ? string.Format(text, args) : text;
        }

        public static bool Has(string key)
        {
            if (_table == null) SetLanguage(GameSettings.Language);
            return _table.ContainsKey(key);
        }

        static Dictionary<string, string> Load(string language)
        {
            var asset = Resources.Load<TextAsset>("Localization/" + language);
            if (asset == null && language != "en") asset = Resources.Load<TextAsset>("Localization/en");
            return asset != null ? ParseFlat(asset.text) : new Dictionary<string, string>();
        }

        /// <summary>Parses a flat JSON object of string values (the only shape string tables use).</summary>
        public static Dictionary<string, string> ParseFlat(string json)
        {
            var d = new Dictionary<string, string>();
            int i = 0;
            Skip(json, ref i);
            if (i >= json.Length || json[i] != '{') return d;
            i++;
            while (true)
            {
                Skip(json, ref i);
                if (i >= json.Length || json[i] == '}') break;
                string key = ReadString(json, ref i);
                Skip(json, ref i);
                if (i < json.Length && json[i] == ':') i++;
                Skip(json, ref i);
                string value = ReadString(json, ref i);
                d[key] = value;
                Skip(json, ref i);
                if (i < json.Length && json[i] == ',') i++;
            }
            return d;
        }

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static string ReadString(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') return "";
            i++;
            var sb = new StringBuilder();
            while (i < s.Length && s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\' || i >= s.Length) { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 <= s.Length) { sb.Append((char)System.Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; }
                        break;
                    default: sb.Append(e); break; // \" \\ \/
                }
            }
            i++; // closing quote
            return sb.ToString();
        }
    }
}
