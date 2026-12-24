using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IronClash.Core.Analytics
{
    /// <summary>
    /// The analytics events (workflow Phase 8): the funnel, match outcomes, currency earned and spent. The list is closed:
    /// an event or field not in it is refused, so nothing personal (a name, a device id, an address) can slip in.
    /// Nothing is sent anywhere yet; the game writes them to a file on the device in development builds.
    /// </summary>
    public static class EventSchema
    {
        /// <summary>Event name and its fields. Values are ids from the game data, whole numbers or short words.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> Fields = new Dictionary<string, string[]>
        {
            ["session_start"] = new[] { "version", "quality" },
            ["first_open"] = new string[0],
            ["tutorial_start"] = new string[0],
            ["tutorial_end"] = new[] { "seconds", "won" },
            ["named"] = new string[0],
            ["match_start"] = new[] { "mode", "robot", "level", "opponent", "arena", "online" },
            ["match_end"] = new[] { "mode", "robot", "level", "opponent", "arena", "online", "result", "reason", "final_blow", "seconds", "health", "foe_health", "place", "knockouts" },
            ["match_left"] = new[] { "mode", "robot", "opponent", "arena", "online", "seconds" },
            ["earn"] = new[] { "currency", "amount", "source" },
            ["spend"] = new[] { "currency", "amount", "sink" },
            ["robot_new"] = new[] { "robot" },
            ["upgrade"] = new[] { "robot", "level" },
            ["fuse"] = new[] { "item" },
            ["repair_start"] = new[] { "robot", "condition", "areas" },
            ["part_fit"] = new[] { "robot", "part" },
            ["equip_best"] = new[] { "robot", "changed" },
            ["loadout_switch"] = new[] { "robot", "set", "dropped" },
            ["test_drive"] = new[] { "robot", "result" },
            ["garage_buy"] = new[] { "item", "price", "deal" },
            ["market_list"] = new[] { "kind", "price", "value" },
            ["market_buy"] = new[] { "kind", "price", "used" },
            ["market_sold"] = new[] { "kind", "price" },
            ["inventory_upgrade"] = new[] { "slots" },
            ["achievement"] = new[] { "id" },
            ["flair"] = new[] { "id" },
            ["mission"] = new[] { "kind", "level" },
            ["weekly_mission"] = new[] { "kind", "tier" },
            ["welcome_back"] = new[] { "days", "tier" },
            ["rumble_left_out"] = new[] { "place" },
            ["guide_end"] = new[] { "step" },
            ["gauntlet_start"] = new[] { "robot" },
            ["gauntlet_end"] = new[] { "robot", "rounds", "score", "cleared" },
            ["pit_stop"] = new[] { "round", "health" },
            ["mastery_rank"] = new[] { "robot", "rank" },
            ["finisher_unlocked"] = new[] { "weapon", "total" },
            ["finisher_pick"] = new[] { "weapon", "pick" },
            ["replay_watched"] = new[] { "mode", "finisher" },
            ["collection_claim"] = new[] { "milestone" },
            ["letter_gift"] = new[] { "letter" },
            ["weekend_goal"] = new[] { "event", "goal", "flag" },
            ["trial_end"] = new[] { "trial", "robot", "score", "medal", "new_medals" },
            ["circuit_stars"] = new[] { "event", "stars", "total" },
            ["circuit_league"] = new[] { "league" },
            ["ad_end"] = new[] { "place", "result" },
            ["series_end"] = new[] { "mode", "rounds", "won", "lost", "result" },
        };

        /// <summary>Why this event may not be recorded, or null when it may.</summary>
        public static string Problem(GameEvent e)
        {
            if (!Fields.TryGetValue(e.Name ?? "", out var fields)) return $"unknown event '{e.Name}'";
            foreach (var key in e.Data.Keys)
                if (Array.IndexOf(fields, key) < 0) return $"{e.Name} has no field '{key}'";
            foreach (var f in fields)
                if (!e.Data.TryGetValue(f, out var v) || v == null) return $"{e.Name} needs '{f}'";
            foreach (var v in e.Data.Values)
                foreach (char c in v)
                    if (!(char.IsLetterOrDigit(c) && c < 128) && c != '_' && c != '.' && c != '-') return $"{e.Name}: '{v}' is not an id or a number";
            return null;
        }
    }

    /// <summary>One event: what, when (Unix seconds), in which session (a number made up each time the game starts) and its fields.</summary>
    public sealed class GameEvent
    {
        public string Name;
        public long Time, Session;
        public readonly Dictionary<string, string> Data = new Dictionary<string, string>();

        public string Get(string field) => Data.TryGetValue(field, out var v) ? v : "";
        public double Number(string field) => double.TryParse(Get(field), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;

        /// <summary>One line of JSON. Values are kept as text: ids and numbers need no escaping (EventSchema).</summary>
        public string ToLine()
        {
            var sb = new StringBuilder("{\"event\":\"").Append(Name).Append("\",\"time\":").Append(Time.ToString(CultureInfo.InvariantCulture))
                .Append(",\"session\":").Append(Session.ToString(CultureInfo.InvariantCulture));
            foreach (var d in Data) sb.Append(",\"").Append(d.Key).Append("\":\"").Append(d.Value).Append('"');
            return sb.Append('}').ToString();
        }

        /// <summary>Reads a line back, or null when it is damaged (the app can be closed in the middle of writing one).</summary>
        public static GameEvent Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            line = line.Trim();
            if (line.Length < 2 || line[0] != '{' || line[line.Length - 1] != '}') return null;
            var e = new GameEvent();
            foreach (var part in line.Substring(1, line.Length - 2).Split(','))
            {
                int colon = part.IndexOf(':');
                if (colon < 0) return null;
                string key = part.Substring(0, colon).Trim('"'), value = part.Substring(colon + 1).Trim('"');
                switch (key)
                {
                    case "event": e.Name = value; break;
                    case "time": if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out e.Time)) return null; break;
                    case "session": if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out e.Session)) return null; break;
                    default: e.Data[key] = value; break;
                }
            }
            return EventSchema.Problem(e) == null ? e : null;
        }
    }

    /// <summary>Records events through a writer (a file now, the analytics service once it is live).</summary>
    public sealed class EventLog
    {
        readonly Func<long> _now;
        readonly Action<string> _write;

        /// <summary>Events refused by the schema: a mistake in the game's code, never shown to the player.</summary>
        public event Action<string> Refused;
        public readonly long Session;

        public EventLog(long session, Func<long> now, Action<string> write)
        {
            Session = session;
            _now = now;
            _write = write;
        }

        public bool Track(string name, params (string field, object value)[] data)
        {
            var e = new GameEvent { Name = name, Time = _now(), Session = Session };
            foreach (var (field, value) in data) e.Data[field] = Text(value);
            string problem = EventSchema.Problem(e);
            if (problem != null) { Refused?.Invoke(problem); return false; }
            _write(e.ToLine());
            return true;
        }

        static string Text(object v) => v switch
        {
            null => null,
            bool b => b ? "1" : "0",
            float f => Math.Round(f, 2).ToString(CultureInfo.InvariantCulture),
            double d => Math.Round(d, 2).ToString(CultureInfo.InvariantCulture),
            IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
            _ => v.ToString(),
        };
    }
}
