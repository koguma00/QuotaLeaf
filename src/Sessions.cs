using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using D = System.Collections.Generic.Dictionary<string, object>;

public class Limit
{
    public long Minutes, Reset;
    public double Left;
    public decimal? Balance;
    public bool Unlimited;
    public void ReadCredits(D credits)
    {
        if (credits == null || Left != 0)
            return;
        object raw;
        Unlimited = credits.TryGetValue("unlimited", out raw) && true.Equals(raw);
        decimal amount;
        if (!Unlimited && credits.TryGetValue("balance", out raw) &&
            decimal.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                             NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                             CultureInfo.InvariantCulture, out amount) &&
            amount >= 0)
            Balance = amount;
    }
    public string Credits(bool compact)
    {
        if (Left != 0 || When <= DateTime.Now)
            return null;
        if (Unlimited)
            return "∞";
        if (!Balance.HasValue)
            return null;
        decimal n = Balance.Value;
        if (n > 0 && n < 0.01m)
            return "<0.01";
        if (!compact && n < 1000000000m)
            return n.ToString("N2", CultureInfo.InvariantCulture);
        if (n < 1)
            return (decimal.Truncate(n * 100) / 100).ToString("0.##", CultureInfo.InvariantCulture);
        if (n < 1000000m)
            return decimal.Truncate(n).ToString("N0", CultureInfo.InvariantCulture);
        if (n < 1000000000m)
            return (n / 1000000m).ToString("0.#", CultureInfo.InvariantCulture) + "M";
        if (n < 1000000000000m)
            return (n / 1000000000m).ToString("0.#", CultureInfo.InvariantCulture) + "B";
        return n.ToString("0.#E+0", CultureInfo.InvariantCulture);
    }
    public DateTime When
    {
        get {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Reset).ToLocalTime();
        }
    }
}
public class Record
{
    public long Week;
    public long FirstZero, FirstPositive;
    public decimal? Opening;
    public List<WeekEvent> Events = new List<WeekEvent>();
    [System.Web.Script.Serialization.ScriptIgnore]
    public WeekSplit Split = new WeekSplit();

    public void Observe(Limit limit, long ms)
    {
        if (Math.Abs(Week - limit.Reset) > 60)
        {
            Week = limit.Reset;
            Models.Clear();
            Events.Clear();
            FirstZero = FirstPositive = 0;
            Opening = null;
        }
        if (limit.Left == 0)
        {
            if (FirstZero == 0 || ms < FirstZero)
            {
                FirstZero = ms;
                Opening = limit.Unlimited ? null : limit.Balance;
            }
        }
        else if (FirstPositive == 0 || ms < FirstPositive)
            FirstPositive = ms;
    }
    public string ChatId = "", Model = "unknown", Project = "";
    public Dictionary<string, Usage> Models = new Dictionary<string, Usage>();
    [System.Web.Script.Serialization.ScriptIgnore]
    public List<Chat> Chats = new List<Chat>();
    public long Offset, Last, Longest, Write;
    public Dictionary<string, long> Days = new Dictionary<string, long>();
    public List<Limit> Limits = new List<Limit>();
    public string Plan = "", Stamp = "";
}
class Scan
{
    public static string Home =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuotaLeaf");
    public static string Root = DefaultRoot();
    static string DefaultRoot()
    {
        string p = Environment.GetEnvironmentVariable("CODEX_HOME");
        return String.IsNullOrWhiteSpace(p)
                   ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex")
                   : p;
    }
    static string CacheFile()
    {
        using (var hash = System.Security.Cryptography.SHA256.Create())
        {
            string id = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Root)))
                            .Replace("-", "")
                            .Substring(0, 16);
            return Path.Combine(Home, "counts-v3-split-" + id + ".json");
        }
    }
    static JavaScriptSerializer js = new JavaScriptSerializer() { MaxJsonLength = 32000000 };
    static object Field(D d, string k)
    {
        return d != null && d.ContainsKey(k) ? d[k] : null;
    }
    static long Num(D d, string k)
    {
        return Convert.ToInt64(Field(d, k));
    }
    static Dictionary<string, Record> db = new Dictionary<string, Record>();
    static byte[] block = new byte[262144], line = new byte[65536];
    // Fast path for compact Codex JSONL. Avoid deserializing messages and tool output.
    static void Parse(Record r, int count)
    {
        string prefix = Encoding.UTF8.GetString(line, 0, Math.Min(160, count));
        if (prefix.Contains("\"type\":\"turn_context\""))
        {
            var match = System.Text.RegularExpressions.Regex.Match(Encoding.UTF8.GetString(line, 0, count),
                                                                   "\"model\"\\s*:\\s*\"([a-zA-Z0-9_.-]+)\"");
            r.Model = match.Success ? match.Groups[1].Value : "unknown";
            return;
        }
        if (!prefix.Contains("\"type\":\"event_msg\""))
            return;
        bool complete = prefix.Contains("\"type\":\"task_complete\"");
        if (!complete && !prefix.Contains("\"type\":\"token_count\""))
            return;
        D a = js.Deserialize<D>(Encoding.UTF8.GetString(line, 0, count));
        D p = Field(a, "payload") as D;
        if (complete)
        {
            r.Longest = Math.Max(r.Longest, Num(p, "duration_ms"));
            return;
        }
        string stamp = (string)Field(a, "timestamp");
        var time = DateTimeOffset.Parse(stamp, CultureInfo.InvariantCulture);
        D q = Field(p, "rate_limits") as D;
        if (q != null && ((string)Field(q, "limit_id") ?? "codex") == "codex")
        {
            var ls = new List<Limit>();
            foreach (string key in new[] { "primary", "secondary" })
            {
                D w = Field(q, key) as D;
                if (w == null || Num(w, "resets_at") > 253402214400L || Num(w, "window_minutes") <= 0 ||
                    Field(w, "used_percent") == null || Num(w, "resets_at") <= 0)
                    continue;
                ls.Add(new Limit { Minutes = Num(w, "window_minutes"), Reset = Num(w, "resets_at"),
                                   Left = Math.Max(
                                       0, Math.Min(100, 100 - Convert.ToDouble(w["used_percent"]))) });
            }
            if (ls.Count > 0)
            {
                foreach (var limit in ls)
                    limit.ReadCredits(Field(q, "credits") as D);
                r.Limits = ls;
                r.Stamp = time.UtcDateTime.ToString("o");
                r.Plan = (string)Field(q, "plan_type") ?? "";
            }
        }
        var weekly = r.Limits.FirstOrDefault(l => l.Minutes == 10080);
        bool inWindow = weekly != null && time.ToUnixTimeSeconds() >= weekly.Reset - 604805 &&
                        time.ToUnixTimeSeconds() < weekly.Reset;
        if (inWindow)
            r.Observe(weekly, time.ToUnixTimeMilliseconds());
        D info = Field(p, "info") as D;
        long total = Num(Field(info, "total_token_usage") as D, "total_tokens");
        long last = Num(Field(info, "last_token_usage") as D, "total_tokens");
        if (total <= 0 || total == r.Last)
            return;
        r.Last = total;
        if (last <= 0)
            return;
        string day = time.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (!r.Days.ContainsKey(day))
            r.Days[day] = 0;
        r.Days[day] += last;
        if (!inWindow)
            return;
        Usage u;
        if (!r.Models.TryGetValue(r.Model, out u))
            r.Models[r.Model] = u = new Usage();
        var part = Field(info, "last_token_usage") as D;
        var piece = new Usage();
        piece.Add(Num(part, "input_tokens"), Num(part, "cached_input_tokens"), Num(part, "output_tokens"));
        u.Add(piece.Input + piece.Cached, piece.Cached, piece.Output);
        double[] prices;
        r.Events.Add(
            new WeekEvent { At = time.ToUnixTimeMilliseconds(),
                            Weight = Chat.Rates.TryGetValue(r.Model, out prices) ? piece.Cost(prices) : -1 });
    }
    static void Read(FileInfo fi, Record r)
    {
        using (var f =
                   new FileStream(fi.FullName, FileMode.Open, FileAccess.Read,
                                  FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.SequentialScan))
        {
            if (r.Offset == 0)
            {
                var first = new byte[4096];
                int len = f.Read(first, 0, first.Length);
                var id = System.Text.RegularExpressions.Regex.Match(
                    Encoding.UTF8.GetString(first, 0, len).Split('\n')[0],
                    "\"(?:session_id|id)\":\"([0-9a-f-]{36})\"");
                r.ChatId = id.Success ? id.Groups[1].Value : Path.GetFileNameWithoutExtension(fi.Name);
            }
            f.Position = r.Offset;
            long end = f.Length;
            int n, used = 0;
            while (f.Position < end &&
                   (n = f.Read(block, 0, (int)Math.Min(end - f.Position, block.Length))) > 0)
            {
                int i = 0;
                while (i < n)
                {
                    int j = Array.IndexOf(block, (byte)10, i, n - i);
                    int size = (j < 0 ? n : j) - i;
                    if (used < line.Length)
                        Buffer.BlockCopy(block, i, line, used, Math.Min(size, line.Length - used));
                    used += size;
                    if (j < 0)
                        break;
                    if (used > line.Length)
                    {
                        string head = Encoding.UTF8.GetString(line, 0, 160);
                        if (head.Contains("\"type\":\"turn_context\""))
                            r.Model = "unknown";
                        if (head.Contains("\"type\":\"token_count\""))
                            skipped++;
                    }
                    if (used <= line.Length && used > 50 && line[0] == 123)
                    {
                        try
                        {
                            Parse(r, used);
                        }
                        catch (Exception)
                        {
                            skipped++;
                        }
                    }
                    used = 0;
                    i = j + 1;
                    r.Offset = f.Position - n + i;
                }
            }
            r.Write = fi.LastWriteTimeUtc.Ticks;
        }
    }
    static int skipped;
    static string cache
    {
        get {
            return CacheFile();
        }
    }
    static string loaded;
    static IEnumerable<FileInfo> SessionFiles(DirectoryInfo root)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            FileInfo[] files;
            try
            {
                files = dir.GetFiles("*.jsonl");
                foreach (var child in dir.GetDirectories())
                    if ((child.Attributes & FileAttributes.ReparsePoint) == 0)
                        pending.Push(child);
            }
            catch (UnauthorizedAccessException)
            {
                skipped++;
                continue;
            }
            catch (IOException)
            {
                skipped++;
                continue;
            }
            foreach (var entry in files)
                if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                    yield return entry;
        }
    }
    public static Record Run(out int files, out int errors)
    {
        skipped = 0;
        if (loaded != cache)
        {
            loaded = cache;
            skipped = 0;
            db = new Dictionary<string, Record>();
            try
            {
                var parsed = js.Deserialize<Dictionary<string, Record>>(File.ReadAllText(cache));
                if (parsed != null &&
                    parsed.Values.All(v => v != null && v.Offset >= 0 && v.Week >= 0 && v.Models != null &&
                                           v.Limits != null && v.Days != null))
                    db = parsed;
            }
            catch (IOException)
            {
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        var all = new Record();
        files = errors = 0;
        bool dirty = false;
        var next = new Dictionary<string, Record>();
        foreach (var name in new[] { "sessions", "archived_sessions" })
        {
            var dir = new DirectoryInfo(Path.Combine(Root, name));
            if (!dir.Exists)
                continue;
            foreach (var fi in SessionFiles(dir))
            {
                try
                {
                    if (next.ContainsKey(fi.Name))
                        continue;
                    Record r;
                    if (!db.TryGetValue(fi.Name, out r) || fi.Length < r.Offset ||
                        (r.Offset == fi.Length && r.Write != fi.LastWriteTimeUtc.Ticks))
                        r = new Record();
                    if (r.Offset != fi.Length)
                    {
                        Read(fi, r);
                        dirty = true;
                    }
                    next[fi.Name] = r;
                    files++;
                    if (string.CompareOrdinal(r.Stamp, all.Stamp) > 0)
                    {
                        all.Stamp = r.Stamp;
                        all.Plan = r.Plan;
                        all.Limits = r.Limits;
                    }
                    all.Longest = Math.Max(all.Longest, r.Longest);
                    foreach (var pair in r.Days)
                    {
                        if (!all.Days.ContainsKey(pair.Key))
                            all.Days[pair.Key] = 0;
                        all.Days[pair.Key] += pair.Value;
                    }
                }
                catch (Exception)
                {
                    errors++;
                }
            }
        }
        all.Chats = Chat.Collect(next.Values, all.Limits.FirstOrDefault(l => l.Minutes == 10080));
        var currentLimit = all.Limits.FirstOrDefault(l => l.Minutes == 10080);
        all.Split = WeekSplit.Build(next.Values, all.Chats, currentLimit);
        if (all.Split.Cut > 0)
            all.Chats =
                all.Chats.OrderByDescending(c => c.ExtraWeight).ThenByDescending(c => c.Included).ToList();
        if (currentLimit != null)
        {
            foreach (var rec in next.Values)
                if (rec.Week < currentLimit.Reset - 60)
                    rec.Events.Clear();
        }

        dirty |= db.Count != next.Count;
        db = next;
        errors += skipped;
        if (dirty)
            try
            {
                Directory.CreateDirectory(Home);
                File.WriteAllText(cache + ".tmp", js.Serialize(db));
                if (File.Exists(cache))
                    File.Replace(cache + ".tmp", cache, null);
                else
                    File.Move(cache + ".tmp", cache);
            }
            catch
            {
                errors++;
            }
        return all;
    }
}

public sealed class WeekEvent
{
    public long At;
    public double Weight;
}

// Time order is shared by all chats. A late 99% snapshot cannot reopen a spent week.
public sealed class WeekSplit
{
    public long Cut;
    public decimal? Opening;
    public bool HasHistory;
    public bool UnknownBefore, UnknownAfter;
    public double Before, After;

    public static WeekSplit Build(IEnumerable<Record> rows, List<Chat> chats, Limit weekly)
    {
        var result = new WeekSplit();
        if (weekly == null)
            return result;
        var active = rows.Where(r => Math.Abs(r.Week - weekly.Reset) <= 60).ToList();
        var first = active.Where(r => r.FirstZero > 0).OrderBy(r => r.FirstZero).FirstOrDefault();
        if (first == null)
            return result;
        result.Cut = first.FirstZero;
        result.Opening = first.Opening;
        result.HasHistory = active.Any(r => r.FirstPositive > 0 && r.FirstPositive < result.Cut);
        var byId = chats.ToDictionary(c => c.Id);
        foreach (var r in active)
        {
            Chat c;
            if (String.IsNullOrEmpty(r.ChatId) || !byId.TryGetValue(r.ChatId, out c))
                continue;
            foreach (var item in r.Events)
            {
                if (item.At <= result.Cut)
                {
                    if (item.Weight < 0)
                        result.UnknownBefore = true;
                    else
                        c.Included += item.Weight;
                }
                else
                {
                    if (item.Weight < 0)
                        result.UnknownAfter = true;
                    else
                        c.ExtraWeight += item.Weight;
                }
            }
        }
        result.Before = chats.Sum(c => c.Included);
        result.After = chats.Sum(c => c.ExtraWeight);
        return result;
    }
    public decimal? Net(Limit weekly)
    {
        if (Cut == 0 || weekly == null || weekly.Left != 0 || weekly.Unlimited || !Opening.HasValue ||
            !weekly.Balance.HasValue || weekly.Balance.Value > Opening.Value)
            return null;
        return Opening.Value - weekly.Balance.Value;
    }
    public double? Share(Chat chat)
    {
        if (!HasHistory || Before <= 0 || UnknownBefore)
            return null;
        return 100 * chat.Included / Before;
    }
    public decimal? Extra(Chat chat, Limit weekly)
    {
        decimal? net = Net(weekly);
        if (!net.HasValue || UnknownAfter)
            return null;
        if (net.Value == 0)
            return 0m;
        if (After <= 0)
            return null;
        return net.Value * (decimal)chat.ExtraWeight / (decimal)After;
    }
}
