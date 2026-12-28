using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MyUsage
{
    public class Limit { public double Used; public long Resets; }

    public class SessionInfo { public string Id; public string Project; public DateTime Last; }

    public class Share { public string Name; public long Tokens; }

    public class Snapshot
    {
        public long TodayIn, TodayOut, TodayCacheWrite, TodayCacheRead;
        public int TodayReplies;
        public double TodaySeconds;
        public long DayAverage;
        public DateTime? PeakDay;
        public List<Share> Models = new List<Share>(), Projects = new List<Share>(); // last 30 days
        public Limit FiveHour, SevenDay;
        public DateTime? LimitsUpdated;
        public long Lifetime, Peak, Today, Month;
        public double LongestSeconds;
        public int Streak, LongestStreak;
        public long[] Last30 = new long[30];
        public List<SessionInfo> Sessions = new List<SessionInfo>();
        public bool FoundLogs;
    }

    public static class Paths
    {
        public static string ClaudeDir
        {
            get
            {
                string e = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
                if (!String.IsNullOrEmpty(e)) return e;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            }
        }
        public static string DataDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("MYUSAGE_DATA");
                if (String.IsNullOrEmpty(d))
                    d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyUsage");
                Directory.CreateDirectory(d);
                return d;
            }
        }
    }

    public static class Json
    {
        public static JavaScriptSerializer New()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }
        public static Dictionary<string, object> Obj(object parent, string key)
        {
            object v = Get(parent, key);
            return v as Dictionary<string, object>;
        }
        public static object Get(object parent, string key)
        {
            Dictionary<string, object> d = parent as Dictionary<string, object>;
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v;
            return null;
        }
        public static string Str(object parent, string key) { return Get(parent, key) as string; }
        public static double Num(object parent, string key)
        {
            object v = Get(parent, key);
            if (v == null) return 0;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch (Exception) { return 0; }
        }
        public static void WriteAtomic(string path, string text)
        {
            string tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }

    public static class Limits
    {
        static string FilePath { get { return Path.Combine(Paths.DataDir, "limits.json"); } }

        static Limit Read(object root, string key)
        {
            Dictionary<string, object> w = Json.Obj(root, key);
            if (w == null || Json.Get(w, "used_percentage") == null) return null;
            Limit l = new Limit();
            l.Used = Json.Num(w, "used_percentage");
            l.Resets = (long)Json.Num(w, "resets_at");
            return l;
        }

        public static void Load(Snapshot s)
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                object root = Json.New().DeserializeObject(File.ReadAllText(FilePath));
                s.FiveHour = Read(root, "five_hour");
                s.SevenDay = Read(root, "seven_day");
                s.LimitsUpdated = File.GetLastWriteTime(FilePath);
            }
            catch (Exception) { }
        }

        // Called with the JSON that Claude Code pipes into its status line command.
        public static string FromStatusLine(string input)
        {
            object root = Json.New().DeserializeObject(input);
            object rl = Json.Obj(root, "rate_limits");
            Limit five = Read(rl, "five_hour"), week = Read(rl, "seven_day");
            if (five == null && week == null) return "MyUsage: waiting for limits";
            Snapshot old = new Snapshot();
            Load(old);
            Dictionary<string, object> o = new Dictionary<string, object>();
            Put(o, "five_hour", five ?? old.FiveHour);
            Put(o, "seven_day", week ?? old.SevenDay);
            Json.WriteAtomic(FilePath, Json.New().Serialize(o));
            List<string> parts = new List<string>();
            if (five != null) parts.Add("5h " + Math.Round(five.Used) + "%");
            if (week != null) parts.Add("week " + Math.Round(week.Used) + "%");
            return String.Join(" | ", parts.ToArray());
        }

        static void Put(Dictionary<string, object> o, string key, Limit l)
        {
            if (l == null) return;
            Dictionary<string, object> w = new Dictionary<string, object>();
            w["used_percentage"] = l.Used;
            w["resets_at"] = l.Resets;
            o[key] = w;
        }
    }

    public class Scanner
    {
        class Msg { public string Key, Model, Project; public DateTime Time; public long Tokens, In, Out, CacheWrite, CacheRead; }
        class FileData
        {
            public long Length; public DateTime Written;
            public List<Msg> Messages = new List<Msg>();
            public List<DateTime> Times = new List<DateTime>();
            public string Session, Project;
            public bool Agent;
        }

        readonly Dictionary<string, FileData> cache = new Dictionary<string, FileData>();
        static readonly Regex TimeRx = new Regex("\"timestamp\":\"([0-9T:.\\-+Z]+)\"", RegexOptions.Compiled);
        static readonly Regex CwdRx = new Regex("\"cwd\":\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

        static bool TryTime(string text, out DateTime local)
        {
            DateTimeOffset o;
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out o))
            {
                local = o.LocalDateTime;
                return true;
            }
            local = DateTime.MinValue;
            return false;
        }

        static FileData Parse(string path)
        {
            FileData f = new FileData();
            f.Session = Path.GetFileNameWithoutExtension(path);
            f.Agent = f.Session.StartsWith("agent-") || path.Replace('\\', '/').Contains("/subagents/");
            JavaScriptSerializer js = Json.New();
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader r = new StreamReader(fs, Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    DateTime t;
                    Match m = TimeRx.Match(line);
                    if (!m.Success || !TryTime(m.Groups[1].Value, out t)) continue;
                    f.Times.Add(t);
                    if (f.Project == null)
                    {
                        Match c = CwdRx.Match(line);
                        if (c.Success) f.Project = LastPart(c.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                    if (line.IndexOf("\"usage\"", StringComparison.Ordinal) < 0) continue;
                    try
                    {
                        object root = js.DeserializeObject(line);
                        object message = Json.Obj(root, "message");
                        object u = Json.Obj(message, "usage");
                        if (u == null) continue;
                        Msg msg = new Msg();
                        msg.Time = t;
                        string id = Json.Str(message, "id");
                        msg.Key = id == null ? path + ":" + f.Messages.Count : id + "/" + Json.Str(root, "requestId");
                        msg.In = (long)Json.Num(u, "input_tokens");
                        msg.Out = (long)Json.Num(u, "output_tokens");
                        msg.CacheWrite = (long)Json.Num(u, "cache_creation_input_tokens");
                        msg.CacheRead = (long)Json.Num(u, "cache_read_input_tokens");
                        msg.Tokens = msg.In + msg.Out + msg.CacheWrite + msg.CacheRead;
                        msg.Model = Json.Str(message, "model");
                        f.Messages.Add(msg);
                    }
                    catch (Exception) { } // a half-written last line is normal
                }
            }
            return f;
        }

        static string LastPart(string p)
        {
            string[] parts = p.Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? p : parts[parts.Length - 1];
        }

        public Snapshot Scan(DateTime now)
        {
            Snapshot s = new Snapshot();
            Limits.Load(s);

            string root = Path.Combine(Paths.ClaudeDir, "projects");
            HashSet<string> seen = new HashSet<string>();
            if (Directory.Exists(root))
            {
                foreach (string path in Directory.GetFiles(root, "*.jsonl", SearchOption.AllDirectories))
                {
                    try
                    {
                        FileInfo info = new FileInfo(path);
                        FileData old;
                        if (!cache.TryGetValue(path, out old) || old.Length != info.Length || old.Written != info.LastWriteTime)
                        {
                            FileData f = Parse(path);
                            f.Length = info.Length;
                            f.Written = info.LastWriteTime;
                            cache[path] = f;
                        }
                        seen.Add(path);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            foreach (string gone in new List<string>(cache.Keys))
                if (!seen.Contains(gone)) cache.Remove(gone);
            s.FoundLogs = cache.Count > 0;

            // The same message can be logged several times, also across resumed sessions.
            Dictionary<string, Msg> unique = new Dictionary<string, Msg>();
            Dictionary<string, List<DateTime>> times = new Dictionary<string, List<DateTime>>();
            foreach (FileData f in cache.Values)
            {
                foreach (Msg m in f.Messages)
                {
                    m.Project = f.Project;
                    Msg have;
                    if (!unique.TryGetValue(m.Key, out have) || m.Tokens > have.Tokens) unique[m.Key] = m;
                }
                if (f.Agent || f.Times.Count == 0) continue;
                List<DateTime> list;
                if (!times.TryGetValue(f.Session, out list)) times[f.Session] = list = new List<DateTime>();
                list.AddRange(f.Times);
                if (now - f.Written < TimeSpan.FromHours(24))
                {
                    SessionInfo si = new SessionInfo();
                    si.Id = f.Session;
                    si.Project = f.Project ?? "unknown";
                    si.Last = f.Written;
                    s.Sessions.Add(si);
                }
            }
            s.Sessions.Sort(delegate(SessionInfo a, SessionInfo b) { return b.Last.CompareTo(a.Last); });
            if (s.Sessions.Count > 3) s.Sessions.RemoveRange(3, s.Sessions.Count - 3);

            Dictionary<string, long> days = new Dictionary<string, long>();
            foreach (Msg m in unique.Values)
            {
                string k = Day(m.Time);
                long v;
                days.TryGetValue(k, out v);
                days[k] = v + m.Tokens;
            }
            double longest = 0;
            foreach (List<DateTime> list in times.Values)
            {
                list.Sort();
                double active = 0;
                for (int i = 1; i < list.Count; i++)
                {
                    double gap = (list[i] - list[i - 1]).TotalSeconds;
                    if (gap <= 30 * 60) active += gap; // longer pauses don't count
                }
                longest = Math.Max(longest, active);
            }

            Breakdown(s, unique.Values, times.Values, now.Date);
            MergeHistory(days, ref longest);
            Summarize(s, days, now.Date);
            s.LongestSeconds = longest;
            return s;
        }

        static void Breakdown(Snapshot s, IEnumerable<Msg> messages, IEnumerable<List<DateTime>> sessions, DateTime today)
        {
            Dictionary<string, long> models = new Dictionary<string, long>(), projects = new Dictionary<string, long>();
            foreach (Msg m in messages)
            {
                if (m.Time.Date == today)
                {
                    s.TodayIn += m.In; s.TodayOut += m.Out;
                    s.TodayCacheWrite += m.CacheWrite; s.TodayCacheRead += m.CacheRead;
                    if (m.Tokens > 0) s.TodayReplies++;
                }
                if (m.Time.Date < today.AddDays(-29) || m.Tokens <= 0) continue;
                Add(models, ModelName(m.Model), m.Tokens);
                Add(projects, m.Project ?? "unknown", m.Tokens);
            }
            foreach (List<DateTime> list in sessions) // sorted by the caller
                for (int i = 1; i < list.Count; i++)
                {
                    double gap = (list[i] - list[i - 1]).TotalSeconds;
                    if (list[i].Date == today && gap <= 30 * 60) s.TodaySeconds += gap;
                }
            s.Models = Top(models);
            s.Projects = Top(projects);
        }

        static void Add(Dictionary<string, long> d, string key, long n)
        {
            long v;
            d.TryGetValue(key, out v);
            d[key] = v + n;
        }

        // "claude-opus-4-1-20250805" becomes "Opus 4.1"
        static string ModelName(string id)
        {
            if (String.IsNullOrEmpty(id)) return "unknown";
            Match m = Regex.Match(id, "^claude-([a-z]+)-([0-9]+)(?:-([0-9]{1,2}))?(?:-[0-9]{8})?$");
            if (!m.Success) return id;
            string family = m.Groups[1].Value;
            return Char.ToUpperInvariant(family[0]) + family.Substring(1) + " " + m.Groups[2].Value
                + (m.Groups[3].Success ? "." + m.Groups[3].Value : "");
        }

        static List<Share> Top(Dictionary<string, long> d)
        {
            List<Share> list = new List<Share>();
            foreach (KeyValuePair<string, long> p in d) list.Add(new Share { Name = p.Key, Tokens = p.Value });
            list.Sort(delegate(Share a, Share b) { return b.Tokens.CompareTo(a.Tokens); });
            if (list.Count > 3) list.RemoveRange(3, list.Count - 3);
            return list;
        }

        static string Day(DateTime t) { return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        // Claude Code removes old transcripts, so daily totals are kept here as well.
        static void MergeHistory(Dictionary<string, long> days, ref double longest)
        {
            string path = Path.Combine(Paths.DataDir, "history.json");
            string before = null;
            if (File.Exists(path))
            {
                try
                {
                    before = File.ReadAllText(path);
                    object root = Json.New().DeserializeObject(before);
                    Dictionary<string, object> old = Json.Obj(root, "days");
                    if (old != null)
                        foreach (string k in old.Keys)
                        {
                            long v = (long)Json.Num(old, k), cur;
                            days.TryGetValue(k, out cur);
                            days[k] = Math.Max(v, cur);
                        }
                    longest = Math.Max(longest, Json.Num(root, "longestSeconds"));
                }
                catch (Exception)
                {
                    File.Copy(path, path + ".damaged", true);
                }
            }
            Dictionary<string, object> o = new Dictionary<string, object>();
            SortedDictionary<string, long> sorted = new SortedDictionary<string, long>(days, StringComparer.Ordinal);
            o["days"] = new Dictionary<string, long>(sorted);
            o["longestSeconds"] = longest;
            string text = Json.New().Serialize(o);
            if (text != before) Json.WriteAtomic(path, text);
        }

        static void Summarize(Snapshot s, Dictionary<string, long> days, DateTime today)
        {
            List<DateTime> active = new List<DateTime>();
            foreach (KeyValuePair<string, long> d in days)
            {
                if (d.Value <= 0) continue;
                s.Lifetime += d.Value;
                DateTime date = DateTime.ParseExact(d.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (d.Value > s.Peak) { s.Peak = d.Value; s.PeakDay = date; }
                active.Add(date);
            }
            for (int i = 0; i < 30; i++)
            {
                long v;
                days.TryGetValue(Day(today.AddDays(i - 29)), out v);
                s.Last30[i] = v;
                s.Month += v;
            }
            s.Today = s.Last30[29];
            if (active.Count > 0) s.DayAverage = s.Lifetime / active.Count;
            active.Sort();
            int run = 0;
            for (int i = 0; i < active.Count; i++)
            {
                run = i > 0 && active[i - 1].AddDays(1) == active[i] ? run + 1 : 1;
                s.LongestStreak = Math.Max(s.LongestStreak, run);
            }
            if (active.Count > 0 && active[active.Count - 1] >= today.AddDays(-1)) s.Streak = run;
        }
    }
}
