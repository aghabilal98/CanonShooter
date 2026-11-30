using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Event tracking. Every event is one flat JSON object: its name, a session id, a running number, seconds since
    /// the session started, the match it belongs to, and its own fields. Each one is
    ///  - written to the console as "[CC-EVENT] {...}" (CannonSettings.logEvents; one line, no stack trace),
    ///  - handed to the page in a web build: pushed to window.dataLayer when the page has one (Google Tag Manager /
    ///    GA4), kept in window.cannonCityEvents (the last 300) and sent as a "cannoncity:event" DOM event, so a
    ///    portal page or a test harness can listen without touching the game,
    ///  - and the level milestones also go to the portal's own analytics (WebPortalBridge.Measure: Poki).
    /// Call sites name what happened, not how it is shown: Track("knockout", "weapon", id, ...).
    /// </summary>
    public static class GameEvents
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void RushJS_TrackEvent(string json);
#endif

        private static string _session;
        private static int _seq;
        private static readonly StringBuilder Json = new StringBuilder(256);

        /// <summary>The match every event is stamped with: its number this session (1-based, 0 = none) and id.</summary>
        public static int Match { get; private set; }
        public static string MatchId { get; private set; } = "";

        private static string Session
        {
            get
            {
                if (_session != null) return _session;
                const string chars = "abcdefghijkmnpqrstuvwxyz23456789";
                char[] id = new char[10];
                for (int i = 0; i < id.Length; i++) id[i] = chars[Random.Range(0, chars.Length)];
                return _session = new string(id);
            }
        }

        public static void SetMatch(int number, string id)
        {
            Match = number;
            MatchId = id ?? "";
        }

        /// <summary>
        /// One event with name/value pairs after the name: Track("knockout", "weapon", "shotgun", "headshot", true).
        /// Values may be strings, bools, ints, floats (rounded to 2 places) or anything with a ToString.
        /// </summary>
        public static void Track(string name, params object[] fields)
        {
            Json.Clear();
            Json.Append("{\"event\":\"").Append(name).Append('"');
            Json.Append(",\"session\":\"").Append(Session).Append('"');
            Json.Append(",\"seq\":").Append(++_seq);
            Json.Append(",\"t\":").Append(Time.realtimeSinceStartup.ToString("0.00", CultureInfo.InvariantCulture));
            if (Match > 0)
            {
                Json.Append(",\"match\":").Append(Match);
                Json.Append(",\"match_id\":\"").Append(MatchId).Append('"');
            }
            for (int i = 0; i + 1 < fields.Length; i += 2)
            {
                Json.Append(",\"").Append(fields[i]).Append("\":");
                AppendValue(fields[i + 1]);
            }
            Json.Append('}');
            string json = Json.ToString();

            if (CannonSettings.Current.logEvents)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[CC-EVENT] {0}", json);
#if UNITY_WEBGL && !UNITY_EDITOR
            try { RushJS_TrackEvent(json); }
            catch (System.Exception) { /* a page without the bridge only loses the copy */ }
#endif
        }

        /// <summary>A match milestone for the portal's analytics too (Poki measure: "match", match number, action).</summary>
        public static void Milestone(string action) => WebPortalBridge.Measure("match", Match.ToString(), action);

        private static void AppendValue(object v)
        {
            switch (v)
            {
                case null: Json.Append("null"); break;
                case bool b: Json.Append(b ? "true" : "false"); break;
                case int n: Json.Append(n); break;
                case float f: Json.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("0.##", CultureInfo.InvariantCulture)); break;
                case double d: Json.Append(d.ToString("0.##", CultureInfo.InvariantCulture)); break;
                default:
                    Json.Append('"');
                    foreach (char c in v.ToString())
                    {
                        if (c == '"' || c == '\\') Json.Append('\\').Append(c);
                        else if (c < ' ') Json.Append(' ');
                        else Json.Append(c);
                    }
                    Json.Append('"');
                    break;
            }
        }
    }
}
