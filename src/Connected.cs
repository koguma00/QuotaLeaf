using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;

using Microsoft.Win32;
using D = System.Collections.Generic.Dictionary<string, object>;

// The local Codex client owns the login. No HTTP endpoints, token files or account secrets here.
internal sealed class AccountSnapshot
{
    public List<Limit> Limits = new List<Limit>();
    public string Plan = "";
    public DateTime At;
    public Dictionary<string, long> Days = new Dictionary<string, long>();
    public long? Lifetime, Peak, Longest, Streak, Best;
    public bool Full
    {
        get {
            return Lifetime.HasValue && Peak.HasValue && Longest.HasValue && Streak.HasValue &&
                   Best.HasValue && Days.Count > 0;
        }
    }
    static object Get(D d, string k)
    {
        object v;
        return d != null && d.TryGetValue(k, out v) ? v : null;
    }
    static long? Count(D d, string k)
    {
        long n;
        return long.TryParse(Convert.ToString(Get(d, k), CultureInfo.InvariantCulture), out n) && n >= 0
                   ? (long?)n
                   : null;
    }
    public static AccountSnapshot Parse(D response, D activity)
    {
        var map = Get(response, "rateLimitsByLimitId") as D;
        var bucket = Get(map, "codex") as D;
        if (bucket == null)
        {
            bucket = Get(response, "rateLimits") as D;
            var id = Get(bucket, "limitId") as string;
            if (!String.IsNullOrEmpty(id) && id != "codex")
                return null;
        }
        var s = new AccountSnapshot { At = DateTime.Now, Plan = Get(bucket, "planType") as string ?? "" };
        foreach (string key in new[] { "primary", "secondary" })
        {
            var d = Get(bucket, key) as D;
            long mins = Count(d, "windowDurationMins") ?? 0, reset = Count(d, "resetsAt") ?? 0;
            double used;
            if (mins < 1 || mins > 525600 || reset <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ||
                reset > 253402214400L ||
                !Double.TryParse(Convert.ToString(Get(d, "usedPercent"), CultureInfo.InvariantCulture),
                                 NumberStyles.Float, CultureInfo.InvariantCulture, out used) ||
                Double.IsNaN(used) || used < 0 || used > 100)
                continue;
            s.Limits.Add(new Limit { Minutes = mins, Reset = reset, Left = 100 - used });
        }
        foreach (var limit in s.Limits)
            limit.ReadCredits(Get(bucket, "credits") as D);
        if (s.Limits.Count == 0)
            return null;
        D summary = Get(activity, "summary") as D;
        s.Lifetime = Count(summary, "lifetimeTokens");
        s.Peak = Count(summary, "peakDailyTokens");
        s.Longest = Count(summary, "longestRunningTurnSec");
        s.Streak = Count(summary, "currentStreakDays");
        s.Best = Count(summary, "longestStreakDays");
        if (s.Longest > TimeSpan.MaxValue.TotalSeconds - 1)
            s.Longest = null;
        var buckets = Get(activity, "dailyUsageBuckets") as System.Collections.IEnumerable;
        if (buckets != null)
            foreach (object value in buckets)
            {
                var day = value as D;
                string date = Get(day, "startDate") as string;
                long? tokens = Count(day, "tokens");
                DateTime parsed;
                if (tokens.HasValue &&
                    DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                           DateTimeStyles.None, out parsed))
                    s.Days[date] = tokens.Value;
            }
        return s;
    }
    public bool SameWindow(Record local)
    {
        var a = Limits.FirstOrDefault(l => l.Minutes == 10080);
        var b = local.Limits.FirstOrDefault(l => l.Minutes == 10080);
        return a != null && b != null && Math.Abs(a.Reset - b.Reset) <= 60 && a.When > DateTime.Now;
    }
}

internal static class ConnectedClient
{
    // Resolve only the installed OpenAI MSIX package under WindowsApps, including after an app update.
    public static string Locate()
    {
        string store =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        using (var packages = Registry.CurrentUser.OpenSubKey(
                   @"Software\Classes\Local " +
                   @"Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
        {
            if (packages != null)
                foreach (var name in packages.GetSubKeyNames().OrderByDescending(n => n,
                                     StringComparer.OrdinalIgnoreCase))
                {
                    if (!name.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) ||
                        !name.EndsWith("__2p2nqsd0c76g0", StringComparison.OrdinalIgnoreCase) ||
                        name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        continue;
                    string file = Path.Combine(store, name, @"app\resources\codex.exe");
                    if (File.Exists(file))
                        return file;
                }
        }
        throw new FileNotFoundException();
    }
    static D Receive(Process p, JavaScriptSerializer json, Stopwatch clock, CancellationToken cancel)
    {
        while (clock.ElapsedMilliseconds < 16000)
        {
            cancel.ThrowIfCancellationRequested();
            var read = p.StandardOutput.ReadLineAsync();
            if (!read.Wait((int)Math.Max(1, 16000 - clock.ElapsedMilliseconds), cancel))
                throw new TimeoutException();
            string line = read.Result;
            if (line == null)
                throw new EndOfStreamException();
            if (line.Length > 2000000)
                throw new InvalidDataException();
            var packet = json.Deserialize<D>(line);
            if (packet != null && packet.ContainsKey("id") && !packet.ContainsKey("method"))
                return packet;
        }
        throw new TimeoutException();
    }
    static D Result(D packet)
    {
        object v;
        return packet.TryGetValue("result", out v) ? v as D : null;
    }
    public static AccountSnapshot Read(CancellationToken cancel)
    {
        var json = new JavaScriptSerializer();
        var settings = new ProcessStartInfo(Locate(), "app-server --stdio") {
            UseShellExecute = false,      CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = new UTF8Encoding(false),
            WorkingDirectory = Scan.Home
        };
        Directory.CreateDirectory(Scan.Home);
        cancel.ThrowIfCancellationRequested();
        using (var p = new Process { StartInfo = settings })
        {
            p.Start();
            try
            {
                p.ErrorDataReceived += delegate {};
                p.BeginErrorReadLine();
                var timer = Stopwatch.StartNew();
                var input = p.StandardInput;
                input.AutoFlush = true;
                input.WriteLine(
                    @"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""quota_" +
                    @"leaf"",""title"":""Quota " +
                    @"Leaf"",""version"":""0.3.0""},""capabilities"":{""experimentalApi"":true}}}");
                var init = Receive(p, json, timer, cancel);
                if (Convert.ToString(init["id"]) != "1" || Result(init) == null)
                    throw new InvalidDataException();
                input.WriteLine(@"{""method"":""initialized""}");
                input.WriteLine(@"{""id"":2,""method"":""account/rateLimits/read""}");
                input.WriteLine(@"{""id"":3,""method"":""account/usage/read""}");
                D limits = null, activity = null;
                for (int i = 0; i < 2; i++)
                {
                    D reply;
                    try
                    {
                        reply = Receive(p, json, timer, cancel);
                    }
                    catch (TimeoutException)
                    {
                        if (limits != null)
                            break;
                        throw;
                    }
                    string id = Convert.ToString(reply["id"]);
                    if (id == "2")
                        limits = Result(reply);
                    if (id == "3")
                        activity = Result(reply);
                }
                return AccountSnapshot.Parse(limits, activity);
            }
            finally
            {
                try
                {
                    p.StandardInput.Close();
                }
                catch
                {
                }
                try
                {
                    if (!p.WaitForExit(1500))
                        p.Kill();
                }
                catch
                {
                }
            }
        }
    }
}

partial class Leaf
{
    AccountSnapshot server;
    bool syncing;
    DateTime nextSync = DateTime.MinValue;
    string syncError = "";
    CancellationTokenSource request;
    bool connected
    {
        get {
            return Prefs.Current.Connected;
        }
    }
    bool Online
    {
        get {
            return connected && server != null;
        }
    }
    List<Limit> Limits
    {
        get {
            return Online ? server.Limits : data.Limits;
        }
    }
    List<Chat> VisibleChats
    {
        get {
            return Online && !server.SameWindow(data) ? emptyChats : data.Chats;
        }
    }
    readonly List<Chat> emptyChats = new List<Chat>();
    string SourceLabel()
    {
        if (!connected)
            return I18n.T("로컬 모드", "Local mode");
        if (Online)
            return "Connected  ·  " + server.At.ToString("HH:mm:ss") +
                   (syncing ? I18n.T("  갱신 중", "  updating") : "");
        if (syncing)
            return I18n.T("계정 조회 중  ·  로컬 표시", "Connecting  ·  local data");
        return I18n.T("로컬 전환  ·  ", "Local fallback  ·  ") + syncError;
    }
    void ToggleConnection()
    {
        if (request != null)
            request.Cancel();
        request = null;
        server = null;
        syncing = false;
        syncError = "";
        Prefs.Current.Connected = !connected;
        nextSync = DateTime.MinValue;
        selectedId = null;
        firstRow = 0;
        UpdateDisplay();
        RefreshData(true);
    }
    void UpdateDisplay()
    {
        IconUpdate();
        Invalidate();
        CheckAlert();
        foreach (var bar in docks.Values)
            bar.Invalidate();
    }
    void SyncAccount(bool force)
    {
        if (!connected || syncing || preview || !IsHandleCreated || (!force && DateTime.Now < nextSync))
            return;
        if (force && Online && (DateTime.Now - server.At).TotalSeconds < 5)
            return;
        var source = new CancellationTokenSource();
        request = source;
        syncing = true;
        Invalidate();
        ThreadPool.QueueUserWorkItem(delegate {
            AccountSnapshot result = null;
            string failure = I18n.T("한도 정보 없음", "No quota data");
            try
            {
                result = ConnectedClient.Read(source.Token);
            }
            catch (FileNotFoundException)
            {
                failure = I18n.T("Codex를 찾을 수 없음", "Codex app not found");
            }
            catch (TimeoutException)
            {
                failure = I18n.T("응답 시간 초과", "Timeout");
            }
            catch (Exception)
            {
                failure = I18n.T("Codex 연결 실패", "Connection failed");
            }
            if (IsDisposed || source.IsCancellationRequested)
            {
                source.Dispose();
                return;
            }
            try
            {
                BeginInvoke((Action)delegate {
                    if (request == source && !source.IsCancellationRequested)
                    {
                        request = null;
                        syncing = false;
                        server = result;
                        syncError = result == null ? failure : "";
                        nextSync = DateTime.Now.AddMinutes(2);
                        UpdateDisplay();
                    }
                    source.Dispose();
                });
            }
            catch (InvalidOperationException)
            {
                source.Dispose();
            }
        });
    }
}
