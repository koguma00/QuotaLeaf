using System;
using System.IO;
using System.Linq;
using D = System.Collections.Generic.Dictionary<string, object>;
class Checks
{
    static void Verify(bool c, string test)
    {
        if (!c)
            throw new Exception(test);
        Console.WriteLine("PASS " + test);
    }
    [STAThread]
    static void Main()
    {
        Prefs.Current = new Prefs();
        Scan.Root = Path.GetFullPath("build/fixture-" + Guid.NewGuid().ToString("N"));
        Scan.Home = Path.Combine(Scan.Root, "cache");
        int n, e;
        Verify(Scan.Run(out n, out e).Chats.Count == 0 && n == 0, "missing session folder");
        Verify(!Prefs.Current.Titles && !Prefs.Current.Alerts,
               "privacy defaults");
        Prefs.Current.Korean = false;
        Prefs.Current.Disabled.Add("display-test");
        Prefs.Save();
        Prefs.Current = new Prefs();
        Prefs.Load();
        Verify(!Prefs.Current.Display("display-test") && !Prefs.Current.Korean, "settings round trip");
        Verify(I18n.T("가", "a") == "a", "English labels");
        Prefs.Current.Korean = true;
        Verify(I18n.T("가", "a") == "가", "Korean labels");
        Directory.CreateDirectory(Path.Combine(Scan.Root, "sessions"));
        string f = Path.Combine(Scan.Root, "sessions", "sample.jsonl");
        string a = "{\"timestamp\":\"2026-12-29T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":" +
                   "\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":9999},\"last_token_" +
                   "usage\":{\"total_tokens\":123}},\"rate_limits\":{\"limit_id\":\"codex\",\"primary\":{" +
                   "\"used_percent\":30,\"window_minutes\":300,\"resets_at\":1800000000},\"secondary\":{" +
                   "\"used_percent\":90,\"window_minutes\":10080,\"resets_at\":1800000001}}}}\n";
        File.WriteAllText(f, a + a);
        Record r = Scan.Run(out n, out e);
        Verify(r.Limits.Count == 2 && r.Limits[0].Left == 70 && r.Limits[1].Left == 10, "two windows");
        Verify(r.Days.Values.Sum() == 123, "repeat and inherited baseline");
        File.AppendAllText(f, a.Replace("9999", "10122").TrimEnd());
        Verify(Scan.Run(out n, out e).Days.Values.Sum() == 123, "ignore incomplete record");
        File.AppendAllText(f, "\n");
        Verify(Scan.Run(out n, out e).Days.Values.Sum() == 246, "incremental read");
        File.WriteAllText(f, a.Replace("1800000001", "1000000000"));
        r = Scan.Run(out n, out e);
        Verify(r.Limits[1].When < DateTime.Now && r.Days.Values.Sum() == 123, "expired and truncated file");
        Verify(e == 0, "zero errors");
        string ctx = "{\"timestamp\":\"2026-12-30T07:00:00Z\",\"type\":\"turn_context\",\"payload\":{" +
                     "\"model\":\"gpt-6.3-astra\"}}\n";
        string tok =
            a.Replace("2026-12-29T10:00:00Z", "2026-12-30T07:00:01Z")
                .Replace("1800000001", "1799212339")
                .Replace("\"total_tokens\":123", "\"total_tokens\":123,\"input_tokens\":100," +
                                                     "\"cached_input_tokens\":90,\"output_tokens\":23");
        File.WriteAllText(f, "");
        Scan.Run(out n, out e);
        File.WriteAllText(f, ctx + tok + tok);
        r = Scan.Run(out n, out e);
        Verify(r.Chats.Count == 1 && Math.Abs(r.Chats[0].Cost - 0.0259) < 1e-9,
               "Astra standard credit weighting, no double counting");
        File.AppendAllText(f, ctx.Replace("6.3-astra", "6.2-sol") + tok.Replace("9999", "10122"));
        r = Scan.Run(out n, out e);
        Verify(r.Chats[0].Models.Count == 2 && Math.Abs(r.Chats[0].Cost - 0.032375) < 1e-9, "model switch");
        File.AppendAllText(f, ctx.Replace("gpt-6.3-astra", "unknown") + tok.Replace("9999", "10245"));
        r = Scan.Run(out n, out e);
        Verify(r.Chats[0].Unknown, "unsupported price");
        File.AppendAllText(f, ctx + tok.Replace("9999", "10368")
                                        .Replace("2026-12-30", "2027-01-06")
                                        .Replace("1799212339", "1799817139"));
        r = Scan.Run(out n, out e);
        Verify(!r.Chats[0].Unknown && r.Chats[0].Models.Count == 1 &&
                   Math.Abs(r.Chats[0].Cost - 0.0259) < 1e-9,
               "weekly reset");
        Verify(r.Chats[0].Name == "" && r.Chats[0].Project == "", "hidden metadata");
        var archived = Directory.CreateDirectory(Path.Combine(Scan.Root, "archived_sessions"));
        File.Copy(f, Path.Combine(archived.FullName, "sample.jsonl"));
        r = Scan.Run(out n, out e);
        Verify(n == 1, "archived copy deduplication");
        string cache = Directory.GetFiles(Scan.Home, "counts-*.json").Single();
        Verify(!File.ReadAllText(cache).Contains("turn_context"), "aggregate cache excludes raw events");
        Scan.Root = Path.Combine(Scan.Root, "empty");
        Verify(Scan.Run(out n, out e).Chats.Count == 0 && n == 0, "different Codex home");
        Verify(Directory.GetFiles(Scan.Home, "counts-*.json").Length == 1, "read-only empty scan");
        var chat = new Chat { Id = "sample-123456", Name = "Review navigation", Project = "Atlas" };
        chat.Models["sample-model"] = new Usage();
        Verify(Leaf.ChatLabel(chat).EndsWith("123456") && Leaf.ChatSubtitle(chat) == "sample-model",
               "hidden titles use alias and model even with loaded metadata");
        Prefs.Current.Titles = true;
        Verify(Leaf.ChatLabel(chat) == chat.Name && Leaf.ChatSubtitle(chat) == chat.Project,
               "chat first and project second");
        chat.Name = " ";
        Verify(Leaf.ChatLabel(chat).EndsWith("123456"), "empty title uses chat alias");
        Prefs.Current.Titles = false;
        long reset = DateTimeOffset.UtcNow.AddDays(2).ToUnixTimeSeconds();
        var w = new D { { "usedPercent", 98.5 }, { "resetsAt", reset }, { "windowDurationMins", 10080 } };
        var bucket = new D { { "primary", w }, { "planType", "pro" } };
        var response = new D { { "rateLimitsByLimitId", new D { { "codex", bucket } } } };
        var activity =
            new D { { "summary",
                      new D { { "lifetimeTokens", 9876543210L }, { "longestRunningTurnSec", 42 } } },
                    { "dailyUsageBuckets",
                      new object[] { new D { { "startDate", "2026-12-30" }, { "tokens", 31 } } } } };
        var account = AccountSnapshot.Parse(response, activity);
        Verify(account.Limits.Single().Left == 1.5 && account.Plan == "pro", "Codex account limit");
        Verify(account.Lifetime == 9876543210L && account.Longest == 42 && account.Peak == null &&
                   account.Days["2026-12-30"] == 31,
               "partial account summary");
        var local = new Record();
        local.Limits.Add(new Limit { Minutes = 10080, Reset = reset - 4 });
        Verify(account.SameWindow(local), "reset rounding");
        local.Limits[0].Reset -= 604800;
        Verify(!account.SameWindow(local), "no cross-week allocation");
        Verify(AccountSnapshot.Parse(new D { { "rateLimits", bucket } }, null).Limits.Count == 1,
               "limits without statistics");
        Verify(AccountSnapshot.Parse(null, activity) == null, "no limits uses local");
        bucket["limitId"] = "other";
        Verify(AccountSnapshot.Parse(new D { { "rateLimits", bucket } }, null) == null,
               "reject unrelated bucket");
        w["usedPercent"] = 100;
        Verify(AccountSnapshot.Parse(response, null).Limits[0].Left == 0, "zero remaining is valid");
        bucket["credits"] = new D { { "balance", "12345.678900" }, { "unlimited", false } };
        var zero = AccountSnapshot.Parse(response, null).Limits.Single();
        Verify(zero.Credits(false) == "12,345.68" && zero.Credits(true) == "12,345",
               "credit balance at exhaustion");
        zero.Left = 1;
        Verify(zero.Credits(false) == null, "percentage restored after reset");
        zero.Left = 0;
        zero.Reset = 1;
        Verify(zero.Credits(true) == null, "expired credits hidden");
        bucket["credits"] = new D { { "balance", null }, { "unlimited", true } };
        Verify(AccountSnapshot.Parse(response, null).Limits.Single().Credits(false) == "∞",
               "unlimited credits");
        bucket["credits"] = new D { { "balance", "0.00" } };
        Verify(AccountSnapshot.Parse(response, null).Limits.Single().Credits(true) == "0", "zero balance");
        bucket["credits"] = new D { { "balance", "not a number" } };
        Verify(AccountSnapshot.Parse(response, null).Limits.Single().Credits(true) == null,
               "unknown balance hidden");
        w["resetsAt"] = 1;
        Verify(AccountSnapshot.Parse(response, null) == null, "expired account snapshot");
        File.WriteAllText(Path.Combine(Scan.Home, "settings.json"), "{\"Connected\":false,\"Titles\":false}");
        Prefs.Load();
        Verify(!Prefs.Current.Titles, "accept older preferences");
        string scratchLink = Path.Combine(Scan.Home, "test-only.lnk");
        Verify(Startup.ManageAt(scratchLink, true), "create isolated shortcut");
        Verify(Startup.ManageAt(scratchLink), "read isolated shortcut");
        Verify(!Startup.ManageAt(scratchLink, false), "remove isolated shortcut");
        using (var app = new Leaf(true, false))
        {
            using (var img = new System.Drawing.Bitmap(app.Width, app.Height))
            {
                app.DrawToBitmap(img, app.ClientRectangle);
                Verify(img.Width > 0, "dashboard with no sessions");
                Verify(app.VerifyAccountView(), "no local fallback for limits, daily tokens or chats");
                app.DrawToBitmap(img, app.ClientRectangle);
            }
        }
        Verify(!ConnectedClient.HasLogin(new D { { "account", null } }), "signed out");
        Verify(!ConnectedClient.HasLogin(new D { { "account", new D { { "type", "apiKey" } } } }), "API key cannot supply account data");
        Verify(ConnectedClient.HasLogin(new D { { "account", new D { { "type", "chatgpt" } } } }), "Codex sign-in recognized");
        CheckSplit();
    }
    static string MakeEvent(int second, int used, int balance, int total, int tokens, int week = 0)
    {
        var json = new System.Web.Script.Serialization.JavaScriptSerializer();
        string stamp =
            new DateTime(2026, 12, 31, 3, 0, second, DateTimeKind.Utc).AddDays(7 * week).ToString("o");
        return json.Serialize(new {
            timestamp = stamp, type = "event_msg",
            payload =
                new { type = "token_count",
                      info = new { total_token_usage = new { total_tokens = total },
                                   last_token_usage = new { total_tokens = tokens, output_tokens = tokens } },
                      rate_limits =
                          new { limit_id = "codex",
                                primary = new { window_minutes = 10080, used_percent = used,
                                                resets_at = 1799212339 + week * 604800 },
                                credits = new { balance = balance.ToString(), unlimited = false } } }
        }) + "\n";
    }
    static void CheckSplit()
    {
        int files, errors;
        Scan.Root = Path.Combine(Scan.Root, "credit-fixture");
        Scan.Home = Path.Combine(Scan.Root, "cache");
        var dir = Directory.CreateDirectory(Path.Combine(Scan.Root, "sessions"));
        string a = Path.Combine(dir.FullName, "a.jsonl"), b = Path.Combine(dir.FullName, "b.jsonl");
        string ctx = "{\"timestamp\":\"2026-12-31T02:55:00Z\",\"type\":\"turn_context\",\"payload\":{" +
                     "\"model\":\"gpt-6.3-astra\"}}\n";
        File.WriteAllText(a, ctx + MakeEvent(1, 99, 1000, 30, 30) + MakeEvent(3, 100, 1000, 50, 20));
        File.WriteAllText(b, ctx + MakeEvent(2, 99, 1000, 50, 50) + MakeEvent(4, 99, 1000, 80, 30));
        var result = Scan.Run(out files, out errors);
        var ledger = result.Split;
        Verify(errors == 0 && ledger.Cut > 0 && ledger.Opening == 1000m,
               "first zero across simultaneous chats");
        Verify(result.Chats.All(c => Math.Abs(ledger.Share(c).Value - 50) < 0.00001),
               "stale 99% cannot reopen quota");
        File.AppendAllText(a, MakeEvent(5, 100, 975, 60, 10) + MakeEvent(6, 100, 990, 60, 10) +
                                  MakeEvent(7, 100, 920, 60, 10));
        result = Scan.Run(out files, out errors);
        var limit = result.Limits.Single();
        var ca = result.Chats.Single(c => c.Id == "a");
        var cb = result.Chats.Single(c => c.Id == "b");
        ledger = result.Split;
        Verify(ledger.Net(limit) == 80m, "net drop avoids counting stale balances twice");
        Verify(ledger.Extra(ca, limit) == 20m && ledger.Extra(cb, limit) == 60m,
               "post-cutoff weights and token deduplication");
        Verify(ledger.Share(ca) == 50 && ledger.Share(cb) == 50, "weekly estimates remain frozen");
        File.WriteAllText(Path.Combine(dir.FullName, "late.jsonl"), ctx + MakeEvent(8, 100, 880, 20, 20));
        result = Scan.Run(out files, out errors);
        limit = result.Limits.Single();
        ledger = result.Split;
        var late = result.Chats.Single(c => c.Id == "late");
        Verify(ledger.Share(late) == 0 && ledger.Extra(late, limit) == 40m, "new chat only consumes credits");
        Verify(result.Chats.Sum(c => ledger.Extra(c, limit)) == 120m, "credit allocations reconcile");
        limit.Balance = null;
        Verify(ledger.Extra(late, limit) == null, "missing balance is not zero");
        limit.Balance = 1100;
        Verify(ledger.Net(limit) == null, "balance above opening");
        File.AppendAllText(a, ctx.Replace("gpt-6.3-astra", "other") + MakeEvent(9, 100, 875, 80, 20));
        result = Scan.Run(out files, out errors);
        Verify(result.Split.UnknownAfter && !result.Split.UnknownBefore &&
                   result.Split.Share(result.Chats.First()).HasValue,
               "unknown post-quota rate preserves frozen shares");
        File.AppendAllText(a, MakeEvent(10, 2, 875, 100, 20, 1));
        result = Scan.Run(out files, out errors);
        Verify(result.Split.Cut == 0 && result.Chats.Count == 1, "new week clears cutoff and old credits");
    }
}

partial class Leaf
{
    public bool VerifyAccountView()
    {
        var now = DateTimeOffset.Now;
        var local = new Limit { Minutes = 10080, Reset = now.AddDays(1).ToUnixTimeSeconds(), Left = 0,
                                Balance = 99m };
        data.Limits.Add(local);
        data.Chats.Add(new Chat { Id = "test" });
        data.Days[DayKey(DateTime.Today)] = 600;
        if (Online || MainLimit() != null || Day(DateTime.Today) != 0 || VisibleChats.Count != 0)
            return false;
        server = new AccountSnapshot { At = DateTime.Now };
        var reported = new Limit { Minutes = 10080, Reset = local.Reset, Left = 12 };
        server.Limits.Add(reported);
        if (!Online || MainLimit() != reported || VisibleChats.Count != 1 ||
            Day(DateTime.Today) != 0 || DayLabel(DateTime.Today) == "0")
            return false;
        server.Days[DayKey(DateTime.Today)] = 0;
        if (DayLabel(DateTime.Today) != "0") return false;
        reported.Reset = now.AddMinutes(-1).ToUnixTimeSeconds();
        if (Online || MainLimit() != null || VisibleChats.Count != 0) return false;
        server = null;
        loginRequired = true;
        syncError = "Sign in to Codex";
        return MainLimit() == null && VisibleChats.Count == 0 && DayLabel(DateTime.Today) == "—";
    }
}
